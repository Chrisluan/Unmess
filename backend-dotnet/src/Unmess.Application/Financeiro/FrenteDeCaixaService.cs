using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Crm;
using Unmess.Application.Permissoes;
using Unmess.Application.Usuarios;
using Unmess.Domain.Financeiro;
using static Unmess.Application.Produtos.CorpoDoCatalogo;

namespace Unmess.Application.Financeiro;

public sealed class FrenteDeCaixaService(
    IUnmessDbContext db,
    IConsultasSql sql,
    IUsuarioAtual usuarioAtual,
    ResolvedorDePermissoes permissoes,
    CadastrosFinanceirosService cadastros,
    ContasAReceberService receber,
    TimeProvider relogio)
{
    private const string EmEspecie = "cash";
    private const string TurnoNaoEncontrado = "Turno de caixa não encontrado.";

    private static double Arredondar(double valor) => Math.Round(valor * 100, MidpointRounding.AwayFromZero) / 100;

    private static double Positivo(JsonNode? valor, double padrao = 0)
    {
        var numero = valor is null ? double.NaN : Numero(valor);
        return double.IsFinite(numero) && numero >= 0 ? numero : padrao;
    }

    private static double Finito(JsonNode? valor)
    {
        var numero = valor is null ? double.NaN : Numero(valor);
        return double.IsFinite(numero) ? numero : 0;
    }

    public async Task<JsonObject> CaixasAsync(CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var contas = await cadastros.ContasNoEscopoAsync(empresaId, cancellationToken);
        return new JsonObject { ["accounts"] = CadastrosFinanceirosService.Lista(contas.Where(conta => conta.Tipo == EmEspecie), CadastrosFinanceirosService.Json) };
    }

    public async Task<JsonObject> AtualAsync(string? contaInformada, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var consulta = db.SessoesDeCaixa.AsNoTracking().Where(item => item.EmpresaId == empresaId && item.Situacao == "open");
        if (!string.IsNullOrEmpty(contaInformada))
        {
            var numero = Numero(JsonValue.Create(contaInformada));
            if (double.IsFinite(numero) && numero != 0)
                consulta = numero == Math.Floor(numero) && Math.Abs(numero) <= int.MaxValue ? consulta.Where(item => item.ContaId == (int)numero) : consulta.Where(_ => false);
        }
        var sessao = await consulta.OrderByDescending(item => item.AbertaEm).ThenByDescending(item => item.Id).FirstOrDefaultAsync(cancellationToken);
        if (sessao is null) return new JsonObject { ["session"] = null };

        var acesso = await permissoes.ResolverAsync(usuarioAtual.Exigir().Id, cancellationToken);
        if (acesso.Escopos.GetValueOrDefault("account") is not { } escopo || !escopo.Alcanca(sessao.ContaId)) return new JsonObject { ["session"] = null };

        var resumo = await ResumoAsync(sessao, true, cancellationToken);
        resumo["sales"] = await VendasDaSessaoAsync(empresaId, sessao.Id, cancellationToken);
        return resumo;
    }

    public async Task<JsonObject> AbrirAsync(JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        if (!Verdadeiro(corpo["accountId"])) throw new AppException("Escolha o caixa a abrir.");
        var contaId = await receber.ExigirContaNoEscopoAsync(corpo["accountId"], cancellationToken, "Este caixa");
        var abertura = Finito(corpo["openingAmount"]);

        var conta = contaId is { } id ? await db.ContasFinanceiras.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken) : null;
        if (conta is null) throw AppException.NotFound("Caixa não encontrado.");
        if (conta.Tipo != EmEspecie) throw new AppException($"\"{conta.Nome}\" não é um caixa em dinheiro. A frente de caixa abre turno apenas sobre contas do tipo Caixa.");
        if (abertura < 0) throw new AppException("O valor de abertura não pode ser negativo.");
        if (await db.SessoesDeCaixa.AnyAsync(item => item.ContaId == conta.Id && item.Situacao == "open", cancellationToken))
            throw new AppException("Este caixa já tem um turno aberto. Recarregue a tela para vê-lo.", 409);

        var sessao = new SessaoDeCaixa
        {
            EmpresaId = empresaId,
            ContaId = conta.Id,
            AbertaPorId = usuarioAtual.Exigir().Id,
            AbertaEm = relogio.GetUtcNow(),
            ValorDeAbertura = Math.Round((decimal)abertura, 2, MidpointRounding.AwayFromZero),
            Situacao = "open"
        };
        db.SessoesDeCaixa.Add(sessao);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new AppException("Este caixa já tem um turno aberto. Recarregue a tela para vê-lo.", 409);
        }

        var recarregada = await db.SessoesDeCaixa.AsNoTracking().FirstAsync(item => item.Id == sessao.Id, cancellationToken);
        return await ResumoAsync(recarregada, true, cancellationToken);
    }

    public async Task<JsonObject> MovimentarAsync(int sessaoId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var direcao = Texto(corpo["direction"]);
        if (direcao is not ("in" or "out")) throw new AppException("O movimento precisa ser suprimento (in) ou sangria (out).");
        var sessao = await TurnoNoEscopoAsync(sessaoId, empresaId, cancellationToken);
        var contraparteId = await receber.ExigirContaNoEscopoAsync(corpo["counterAccountId"], cancellationToken, "A conta de contrapartida");

        if (sessao.Situacao != "open") throw new AppException("Este turno já foi fechado. Abra um novo para registrar movimentos.");
        var valor = Finito(corpo["amount"]);
        if (!(valor > 0)) throw new AppException("O valor precisa ser maior que zero.");
        var motivo = (Texto(corpo["reason"]) ?? string.Empty).Trim();
        if (motivo.Length < 3)
            throw new AppException(direcao == "out" ? "Diga o motivo da sangria. Retirada sem motivo é dinheiro sumido com carimbo." : "Diga o motivo do suprimento.");
        var contraparte = contraparteId is { } cid ? await db.ContasFinanceiras.AsNoTracking().FirstOrDefaultAsync(item => item.Id == cid && item.EmpresaId == empresaId, cancellationToken) : null;
        if (contraparte is null)
            throw new AppException(direcao == "out"
                ? "Diga para onde vai o dinheiro. Se ainda não existe uma conta para o cofre ou o banco, cadastre-a em Configuração financeira."
                : "Diga de onde vem o dinheiro.");
        if (contraparte.Id == sessao.ContaId) throw new AppException("A origem e o destino não podem ser o mesmo caixa.");

        var esperado = (await CalcularAsync(sessao, cancellationToken)).Esperado;
        if (direcao == "out" && valor > esperado)
            throw new AppException($"A gaveta tem R$ {esperado.ToString("F2", CultureInfo.InvariantCulture)}. Não é possível sangrar mais do que isso.");

        var hoje = Calendario.DiaUtc(relogio.GetUtcNow());
        var descricao = direcao == "out" ? $"Sangria para {contraparte.Nome}: {motivo}" : $"Suprimento de {contraparte.Nome}: {motivo}";
        var usuarioId = usuarioAtual.Exigir().Id;
        var quantia = Math.Round((decimal)valor, 2, MidpointRounding.AwayFromZero);

        await using (var transacao = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            var naGaveta = new LancamentoFinanceiro
            {
                EmpresaId = empresaId, ContaId = sessao.ContaId, Direcao = direcao, Valor = quantia, OcorreuEm = hoje, Forma = EmEspecie,
                Transferencia = true, Descricao = descricao, UsuarioId = usuarioId
            };
            db.LancamentosFinanceiros.Add(naGaveta);
            db.LancamentosFinanceiros.Add(new LancamentoFinanceiro
            {
                EmpresaId = empresaId, ContaId = contraparte.Id, Direcao = direcao == "out" ? "in" : "out", Valor = quantia, OcorreuEm = hoje, Forma = EmEspecie,
                Transferencia = true, Descricao = descricao, UsuarioId = usuarioId
            });
            await db.SaveChangesAsync(cancellationToken);
            db.MovimentosDeCaixa.Add(new MovimentoDeCaixa
            {
                EmpresaId = empresaId, SessaoId = sessao.Id, UsuarioId = usuarioId, Direcao = direcao, Valor = quantia, Motivo = motivo, LancamentoId = naGaveta.Id
            });
            await db.SaveChangesAsync(cancellationToken);
            await transacao.CommitAsync(cancellationToken);
        }

        return await ResumoAsync(sessao, false, cancellationToken);
    }

    public async Task<JsonObject> VenderAsync(int sessaoId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var sessao = await TurnoNoEscopoAsync(sessaoId, empresaId, cancellationToken);
        var desconto = Finito(corpo["discount"]);
        if (desconto > 0)
        {
            var acesso = await permissoes.ResolverAsync(usuarioAtual.Exigir().Id, cancellationToken);
            if (!acesso.Permissoes.Contains("crm:discount"))
                throw AppException.Forbidden("Você não tem permissão para dar desconto. Peça a quem administra o sistema.");
        }

        if (sessao.Situacao != "open") throw new AppException("Este turno já foi fechado. Abra o caixa para registrar vendas.");
        if (corpo["items"] is not JsonArray { Count: > 0 } itens) throw new AppException("A venda precisa de ao menos um item.");

        var idsDeProduto = itens.OfType<JsonObject>().Select(item => item["productId"] is { } p ? Numero(p) : double.NaN)
            .Where(id => double.IsFinite(id) && id == Math.Floor(id) && id > 0 && id <= int.MaxValue).Select(id => (int)id).Distinct().ToList();
        var produtos = await db.Produtos.AsNoTracking().Where(item => item.EmpresaId == empresaId && idsDeProduto.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);

        var linhas = new List<(int? ProdutoId, string Nome, double Quantidade, double Preco, double Total)>();
        foreach (var no in itens)
        {
            var item = no as JsonObject ?? [];
            var quantidade = Positivo(item["quantity"]);
            if (!(quantidade > 0)) throw new AppException("Toda linha da venda precisa de quantidade.");
            Domain.Produtos.Produto? produto = null;
            if (Verdadeiro(item["productId"]))
            {
                var id = Numero(item["productId"]);
                produto = double.IsFinite(id) && id == Math.Floor(id) && id > 0 && id <= int.MaxValue ? produtos.GetValueOrDefault((int)id) : null;
                if (produto is null) throw AppException.NotFound("Produto não encontrado no catálogo.");
            }
            var nome = (!string.IsNullOrEmpty(produto?.Nome) ? produto.Nome : Verdadeiro(item["name"]) ? Texto(item["name"]) ?? "" : "").Trim();
            if (nome.Length == 0) throw new AppException("Toda linha da venda precisa de uma descrição.");
            var preco = produto is not null ? (double)produto.Preco : Positivo(item["unitPrice"]);
            linhas.Add((produto?.Id, nome, quantidade, preco, Arredondar(quantidade * preco)));
        }

        var bruto = Arredondar(linhas.Sum(linha => linha.Total));
        var abatimento = Positivo(corpo["discount"]);
        if (abatimento > bruto) throw new AppException("O desconto não pode ser maior que a venda.");
        var total = Arredondar(bruto - abatimento);
        if (!(total > 0)) throw new AppException("O total da venda precisa ser maior que zero.");

        var forma = Verdadeiro(corpo["method"]) ? Texto(corpo["method"]) ?? EmEspecie : EmEspecie;
        var clienteId = Verdadeiro(corpo["customerId"]) ? ContasAReceberService.Inteiro(corpo["customerId"]) : null;
        var hoje = Calendario.DiaUtc(relogio.GetUtcNow());
        var usuarioId = usuarioAtual.Exigir().Id;

        VendaDeBalcao venda;
        await using (var transacao = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            var numero = (await db.VendasDeBalcao.Where(item => item.EmpresaId == empresaId).MaxAsync(item => (int?)item.Numero, cancellationToken) ?? 0) + 1;
            var conta = new ContaAReceber
            {
                EmpresaId = empresaId, ClienteId = clienteId, Descricao = $"Venda no balcão #{numero}", Vencimento = hoje,
                Valor = (decimal)total, Parcela = 1, Parcelas = 1
            };
            db.ContasAReceber.Add(conta);
            await db.SaveChangesAsync(cancellationToken);
            var lancamento = new LancamentoFinanceiro
            {
                EmpresaId = empresaId, ContaId = sessao.ContaId, ContaAReceberId = conta.Id, Direcao = "in", Valor = (decimal)total, OcorreuEm = hoje,
                Forma = forma, Transferencia = false, Descricao = $"Venda no balcão #{numero}", UsuarioId = usuarioId
            };
            db.LancamentosFinanceiros.Add(lancamento);
            await db.SaveChangesAsync(cancellationToken);
            venda = new VendaDeBalcao
            {
                EmpresaId = empresaId, SessaoId = sessao.Id, UsuarioId = usuarioId, Numero = numero, Total = (decimal)total,
                Desconto = Math.Round((decimal)abatimento, 2, MidpointRounding.AwayFromZero), Forma = forma, ClienteId = clienteId,
                ContaAReceberId = conta.Id, LancamentoId = lancamento.Id
            };
            db.VendasDeBalcao.Add(venda);
            await db.SaveChangesAsync(cancellationToken);
            db.ItensDeVendaDeBalcao.AddRange(linhas.Select(linha => new ItemDaVendaDeBalcao
            {
                EmpresaId = empresaId, VendaId = venda.Id, ProdutoId = linha.ProdutoId, Nome = linha.Nome,
                Quantidade = Math.Round((decimal)linha.Quantidade, 3, MidpointRounding.AwayFromZero),
                PrecoUnitario = Math.Round((decimal)linha.Preco, 2, MidpointRounding.AwayFromZero), Total = (decimal)linha.Total
            }));
            await db.SaveChangesAsync(cancellationToken);
            await transacao.CommitAsync(cancellationToken);
        }

        var resumo = await ResumoAsync(await db.SessoesDeCaixa.AsNoTracking().FirstAsync(item => item.Id == sessao.Id, cancellationToken), true, cancellationToken);
        return new JsonObject { ["sale"] = Json(venda), ["resumo"] = resumo };
    }

    public async Task<JsonObject> FecharAsync(int sessaoId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        await TurnoNoEscopoAsync(sessaoId, empresaId, cancellationToken);
        if (corpo["closingAmount"] is null) throw new AppException("Informe quanto foi contado na gaveta.");
        var contado = Finito(corpo["closingAmount"]);

        var sessao = await db.SessoesDeCaixa.FirstAsync(item => item.Id == sessaoId && item.EmpresaId == empresaId, cancellationToken);
        if (sessao.Situacao != "open") throw new AppException("Este turno já foi fechado.");
        if (contado < 0) throw new AppException("O valor contado não pode ser negativo.");

        var esperado = (await CalcularAsync(sessao, cancellationToken)).Esperado;
        sessao.Situacao = "closed";
        sessao.FechadaPorId = usuarioAtual.Exigir().Id;
        sessao.FechadaEm = relogio.GetUtcNow();
        sessao.ValorContado = Math.Round((decimal)contado, 2, MidpointRounding.AwayFromZero);
        sessao.ValorEsperado = (decimal)esperado;
        sessao.Diferenca = (decimal)Arredondar(contado - esperado);
        sessao.Observacoes = Texto(corpo["notes"])?.Trim() is { Length: > 0 } notas ? notas : null;
        await db.SaveChangesAsync(cancellationToken);

        return await ResumoAsync(sessao, false, cancellationToken);
    }

    public async Task<JsonObject> HistoricoAsync(string? contaInformada, string? de, string? ate, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var consulta = db.SessoesDeCaixa.AsNoTracking().Where(item => item.EmpresaId == empresaId);
        if (!string.IsNullOrEmpty(contaInformada) && int.TryParse(contaInformada, out var contaId) && contaId != 0) consulta = consulta.Where(item => item.ContaId == contaId);
        if (Calendario.Ler(de) is { } inicio)
        {
            var desde = new DateTimeOffset(inicio.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            consulta = consulta.Where(item => item.AbertaEm >= desde);
        }
        if (Calendario.Ler(ate) is { } fim)
        {
            var limite = new DateTimeOffset(fim.ToDateTime(new TimeOnly(23, 59, 59)), Calendario.Fuso);
            consulta = consulta.Where(item => item.AbertaEm <= limite);
        }
        var sessoes = await consulta.OrderByDescending(item => item.AbertaEm).ThenByDescending(item => item.Id).Take(50).ToListAsync(cancellationToken);

        var acesso = await permissoes.ResolverAsync(usuarioAtual.Exigir().Id, cancellationToken);
        var escopo = acesso.Escopos.GetValueOrDefault("account");
        sessoes = sessoes.Where(item => escopo is not null && escopo.Alcanca(item.ContaId)).ToList();

        var contas = await PorIdAsync(db.ContasFinanceiras, sessoes.Select(item => (int?)item.ContaId), cancellationToken);
        var usuarios = await UsuariosAsync(sessoes.Select(item => (int?)item.AbertaPorId).Concat(sessoes.Select(item => item.FechadaPorId)), cancellationToken);
        return new JsonObject
        {
            ["sessions"] = new JsonArray(sessoes.Select(s =>
            {
                var json = Json(s);
                json["account"] = contas.GetValueOrDefault(s.ContaId) is { } c ? new JsonObject { ["id"] = c.Id, ["name"] = c.Nome } : null;
                json["openedBy"] = Pessoa(usuarios, s.AbertaPorId);
                json["closedBy"] = s.FechadaPorId is { } f ? Pessoa(usuarios, f) : null;
                return (JsonNode?)json;
            }).ToArray())
        };
    }

    private async Task<SessaoDeCaixa> TurnoNoEscopoAsync(int sessaoId, int empresaId, CancellationToken cancellationToken)
    {
        var sessao = await db.SessoesDeCaixa.AsNoTracking().FirstOrDefaultAsync(item => item.Id == sessaoId && item.EmpresaId == empresaId, cancellationToken)
                     ?? throw AppException.NotFound(TurnoNaoEncontrado);
        await receber.ExigirContaNoEscopoAsync(JsonValue.Create(sessao.ContaId), cancellationToken, "Este caixa");
        return sessao;
    }

    private sealed record Calculo(double Especie, double Outros, double Suprimentos, double Sangrias, double Esperado, List<MovimentoDeCaixa> Movimentos);

    private async Task<Calculo> CalcularAsync(SessaoDeCaixa sessao, CancellationToken cancellationToken)
    {
        var vendas = (await sql.ConsultarAsync("""
            SELECT COALESCE(SUM(CASE WHEN fe.method = 'cash' THEN fe.amount ELSE 0 END), 0) AS especie,
                   COALESCE(SUM(CASE WHEN fe.method <> 'cash' THEN fe.amount ELSE 0 END), 0) AS outros
              FROM FinancialEntries fe
              JOIN CashSessions s ON s.id = @sessionId
             WHERE fe.companyId = s.companyId AND fe.accountId = s.accountId AND fe.direction = 'in' AND fe.isTransfer = false
               AND fe.createdAt >= s.openedAt AND (s.closedAt IS NULL OR fe.createdAt <= s.closedAt)
            """, new Dictionary<string, object?> { ["sessionId"] = sessao.Id }, cancellationToken)).FirstOrDefault();

        var movimentos = await db.MovimentosDeCaixa.AsNoTracking().Where(item => item.SessaoId == sessao.Id)
            .OrderBy(item => item.CriadoEm).ThenBy(item => item.Id).ToListAsync(cancellationToken);
        var suprimentos = movimentos.Where(m => m.Direcao == "in").Aggregate(0d, (soma, m) => soma + (double)m.Valor);
        var sangrias = movimentos.Where(m => m.Direcao == "out").Aggregate(0d, (soma, m) => soma + (double)m.Valor);
        var especie = FluxoEMetricasService.Numero(vendas?["especie"]);
        return new Calculo(especie, FluxoEMetricasService.Numero(vendas?["outros"]), suprimentos, sangrias,
            Arredondar((double)sessao.ValorDeAbertura + especie + suprimentos - sangrias), movimentos);
    }

    private async Task<JsonObject> ResumoAsync(SessaoDeCaixa sessao, bool completo, CancellationToken cancellationToken)
    {
        var calculo = await CalcularAsync(sessao, cancellationToken);
        var json = Json(sessao);
        if (completo)
        {
            var conta = await db.ContasFinanceiras.AsNoTracking().FirstOrDefaultAsync(item => item.Id == sessao.ContaId, cancellationToken);
            json["account"] = conta is null ? null : new JsonObject { ["id"] = conta.Id, ["name"] = conta.Nome, ["kind"] = conta.Tipo };
            json["openedBy"] = Pessoa(await UsuariosAsync([sessao.AbertaPorId], cancellationToken), sessao.AbertaPorId);
        }
        var usuarios = await UsuariosAsync(calculo.Movimentos.Select(m => (int?)m.UsuarioId), cancellationToken);
        return new JsonObject
        {
            ["session"] = json,
            ["vendasEmEspecie"] = calculo.Especie,
            ["vendasPorOutrosMeios"] = calculo.Outros,
            ["suprimentos"] = calculo.Suprimentos,
            ["sangrias"] = calculo.Sangrias,
            ["esperado"] = calculo.Esperado,
            ["movements"] = new JsonArray(calculo.Movimentos.Select(m => (JsonNode?)new JsonObject
            {
                ["id"] = m.Id, ["direction"] = m.Direcao, ["amount"] = Valor(m.Valor), ["reason"] = m.Motivo, ["sessionId"] = m.SessaoId,
                ["entryId"] = m.LancamentoId, ["userId"] = m.UsuarioId, ["companyId"] = m.EmpresaId,
                ["createdAt"] = SerializadorDoCrm.Data(m.CriadoEm), ["updatedAt"] = SerializadorDoCrm.Data(m.AtualizadoEm),
                ["user"] = Pessoa(usuarios, m.UsuarioId)
            }).ToArray())
        };
    }

    private async Task<JsonArray> VendasDaSessaoAsync(int empresaId, int sessaoId, CancellationToken cancellationToken)
    {
        var vendas = await db.VendasDeBalcao.AsNoTracking().Where(item => item.EmpresaId == empresaId && item.SessaoId == sessaoId)
            .OrderByDescending(item => item.Numero).ToListAsync(cancellationToken);
        var ids = vendas.Select(item => item.Id).ToList();
        var itens = (await db.ItensDeVendaDeBalcao.AsNoTracking().Where(item => ids.Contains(item.VendaId)).OrderBy(item => item.Id).ToListAsync(cancellationToken))
            .ToLookup(item => item.VendaId);
        var usuarios = await UsuariosAsync(vendas.Select(item => (int?)item.UsuarioId), cancellationToken);
        return new JsonArray(vendas.Select(v =>
        {
            var json = Json(v);
            json["items"] = new JsonArray(itens[v.Id].Select(i => (JsonNode?)new JsonObject
            {
                ["id"] = i.Id, ["name"] = i.Nome, ["quantity"] = Valor(i.Quantidade), ["unitPrice"] = Valor(i.PrecoUnitario), ["total"] = Valor(i.Total),
                ["saleId"] = i.VendaId, ["productId"] = i.ProdutoId, ["companyId"] = i.EmpresaId,
                ["createdAt"] = SerializadorDoCrm.Data(i.CriadoEm), ["updatedAt"] = SerializadorDoCrm.Data(i.AtualizadoEm)
            }).ToArray());
            json["user"] = Pessoa(usuarios, v.UsuarioId);
            return (JsonNode?)json;
        }).ToArray());
    }

    private static JsonObject Json(SessaoDeCaixa s) => new()
    {
        ["id"] = s.Id,
        ["status"] = s.Situacao,
        ["openedAt"] = SerializadorDoCrm.Data(s.AbertaEm),
        ["openingAmount"] = Valor(s.ValorDeAbertura),
        ["closedAt"] = SerializadorDoCrm.Data(s.FechadaEm),
        ["closingAmount"] = Valor(s.ValorContado),
        ["expectedAmount"] = Valor(s.ValorEsperado),
        ["difference"] = Valor(s.Diferenca),
        ["notes"] = s.Observacoes,
        ["accountId"] = s.ContaId,
        ["openedById"] = s.AbertaPorId,
        ["closedById"] = s.FechadaPorId,
        ["companyId"] = s.EmpresaId,
        ["createdAt"] = SerializadorDoCrm.Data(s.CriadoEm),
        ["updatedAt"] = SerializadorDoCrm.Data(s.AtualizadoEm)
    };

    private static JsonObject Json(VendaDeBalcao v) => new()
    {
        ["id"] = v.Id,
        ["number"] = v.Numero,
        ["total"] = Valor(v.Total),
        ["discount"] = Valor(v.Desconto),
        ["method"] = v.Forma,
        ["sessionId"] = v.SessaoId,
        ["customerId"] = v.ClienteId,
        ["receivableId"] = v.ContaAReceberId,
        ["entryId"] = v.LancamentoId,
        ["userId"] = v.UsuarioId,
        ["companyId"] = v.EmpresaId,
        ["createdAt"] = SerializadorDoCrm.Data(v.CriadoEm),
        ["updatedAt"] = SerializadorDoCrm.Data(v.AtualizadoEm)
    };

    private static JsonNode? Pessoa(IReadOnlyDictionary<int, string> usuarios, int id) =>
        usuarios.TryGetValue(id, out var nome) ? new JsonObject { ["id"] = id, ["name"] = nome } : null;

    private async Task<Dictionary<int, string>> UsuariosAsync(IEnumerable<int?> ids, CancellationToken cancellationToken)
    {
        var lista = ids.OfType<int>().Distinct().ToList();
        if (lista.Count == 0) return [];
        return await db.Usuarios.AsNoTracking().Where(item => lista.Contains(item.Id)).ToDictionaryAsync(item => item.Id, item => item.Nome, cancellationToken);
    }

    private static async Task<Dictionary<int, ContaFinanceira>> PorIdAsync(IQueryable<ContaFinanceira> consulta, IEnumerable<int?> ids, CancellationToken cancellationToken)
    {
        var lista = ids.OfType<int>().Distinct().ToList();
        if (lista.Count == 0) return [];
        return await consulta.AsNoTracking().Where(item => lista.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
    }
}
