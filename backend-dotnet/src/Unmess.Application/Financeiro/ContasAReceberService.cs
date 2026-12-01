using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Crm;
using Unmess.Application.Permissoes;
using Unmess.Application.Produtos;
using Unmess.Application.Usuarios;
using Unmess.Domain.Crm;
using Unmess.Domain.Financeiro;
using static Unmess.Application.Produtos.CorpoDoCatalogo;

namespace Unmess.Application.Financeiro;

public sealed record FiltrosDeContas(string? Situacao, string? VencimentoDe, string? VencimentoAte, string? Pessoa, string? Busca, string? Pagina, string? PorPagina);

public sealed class ContasAReceberService(
    IUnmessDbContext db,
    IUsuarioAtual usuarioAtual,
    ResolvedorDePermissoes permissoes,
    TimeProvider relogio)
{
    public const string ForaDoEscopoDaConta = "Esta conta não está no seu acesso. Peça a quem administra o sistema para incluí-lo.";

    private DateOnly Hoje => Calendario.DiaLocal(relogio.GetUtcNow());

    public async Task<JsonObject> ListarAsync(FiltrosDeContas filtros, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var pagina = Paginacao(filtros.Pagina, 1);
        var porPagina = Paginacao(filtros.PorPagina, 50);
        var hoje = Hoje;

        var consulta = db.ContasAReceber.AsNoTracking().Where(item => item.EmpresaId == empresaId);
        if (!string.IsNullOrEmpty(filtros.Pessoa)) consulta = int.TryParse(filtros.Pessoa, out var cliente) ? consulta.Where(item => item.ClienteId == cliente) : consulta.Where(_ => false);
        if (Calendario.Ler(filtros.VencimentoDe) is { } de) consulta = consulta.Where(item => item.Vencimento >= de);
        if (Calendario.Ler(filtros.VencimentoAte) is { } ate) consulta = consulta.Where(item => item.Vencimento <= ate);
        var termo = filtros.Busca?.Trim();
        if (!string.IsNullOrEmpty(termo)) consulta = consulta.Where(item => EF.Functions.Like(item.Descricao, $"%{termo}%"));

        var comPago = consulta.Select(item => new { Conta = item, Pago = item.Lancamentos.Sum(l => (decimal?)l.Valor) ?? 0 });
        comPago = (filtros.Situacao ?? "all") switch
        {
            "canceled" => comPago.Where(x => x.Conta.CanceladaEm != null),
            "paid" => comPago.Where(x => x.Conta.CanceladaEm == null && x.Pago >= x.Conta.Valor - 0.005m),
            "open" => comPago.Where(x => x.Conta.CanceladaEm == null && x.Pago == 0),
            "partial" => comPago.Where(x => x.Conta.CanceladaEm == null && x.Pago > 0 && x.Pago < x.Conta.Valor - 0.005m),
            "overdue" => comPago.Where(x => x.Conta.CanceladaEm == null && x.Pago < x.Conta.Valor - 0.005m && x.Conta.Vencimento < hoje),
            _ => comPago
        };

        var count = await comPago.CountAsync(cancellationToken);
        var linhas = await comPago.OrderBy(x => x.Conta.Vencimento).ThenBy(x => x.Conta.Id)
            .Skip((pagina - 1) * porPagina).Take(porPagina).ToListAsync(cancellationToken);
        var totais = await comPago.Where(x => x.Conta.CanceladaEm == null)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Sum(x => x.Conta.Valor),
                Recebido = g.Sum(x => x.Pago),
                Vencido = g.Sum(x => x.Conta.Vencimento < hoje ? x.Conta.Valor - x.Pago : 0)
            })
            .FirstOrDefaultAsync(cancellationToken);

        var contas = linhas.Select(x => x.Conta).ToList();
        var ids = contas.Select(item => item.Id).ToList();
        var clientes = await PorIdAsync(db.Clientes.AsNoTracking(), contas.Select(item => item.ClienteId), cancellationToken);
        var pedidos = await PorIdAsync(db.Pedidos.AsNoTracking(), contas.Select(item => item.PedidoId), cancellationToken);
        var categorias = await PorIdAsync(db.CategoriasFinanceiras.AsNoTracking(), contas.Select(item => item.CategoriaId), cancellationToken);
        var lancamentos = (await db.LancamentosFinanceiros.AsNoTracking().Where(item => item.ContaAReceberId != null && ids.Contains(item.ContaAReceberId.Value))
                .OrderBy(item => item.OcorreuEm).ThenBy(item => item.Id).ToListAsync(cancellationToken))
            .ToLookup(item => item.ContaAReceberId!.Value);

        var lista = new JsonArray();
        foreach (var linha in linhas)
        {
            var c = linha.Conta;
            var json = Json(c);
            json["paidAmount"] = (double)linha.Pago;
            json["customer"] = c.ClienteId is { } ci && clientes.GetValueOrDefault(ci) is { } cliente
                ? new JsonObject { ["id"] = cliente.Id, ["name"] = cliente.Nome, ["tradeName"] = cliente.NomeFantasia, ["document"] = cliente.Documento, ["phone"] = cliente.Telefone }
                : null;
            json["order"] = c.PedidoId is { } pi && pedidos.GetValueOrDefault(pi) is { } pedido
                ? new JsonObject { ["id"] = pedido.Id, ["number"] = pedido.Numero, ["quoteNumber"] = pedido.NumeroDoOrcamento, ["dealId"] = pedido.NegocioId }
                : null;
            json["category"] = c.CategoriaId is { } k && categorias.GetValueOrDefault(k) is { } categoria
                ? new JsonObject { ["id"] = categoria.Id, ["name"] = categoria.Nome }
                : null;
            json["entries"] = new JsonArray(lancamentos[c.Id].Select(l => (JsonNode?)new JsonObject
            {
                ["id"] = l.Id, ["amount"] = Valor(l.Valor), ["occurredAt"] = Calendario.Texto(l.OcorreuEm), ["method"] = l.Forma, ["accountId"] = l.ContaId
            }).ToArray());
            lista.Add(json);
        }

        var total = (double)(totais?.Total ?? 0);
        var recebido = (double)(totais?.Recebido ?? 0);
        return new JsonObject
        {
            ["receivables"] = lista,
            ["count"] = count,
            ["hasMore"] = count > pagina * porPagina,
            ["totais"] = new JsonObject { ["total"] = total, ["recebido"] = recebido, ["aberto"] = total - recebido, ["vencido"] = (double)(totais?.Vencido ?? 0) }
        };
    }

    public async Task<JsonObject> PendentesAsync(CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var negocios = await db.Negocios.AsNoTracking()
            .Where(item => item.EmpresaId == empresaId && item.GanhoEm != null && item.Situacao != null && item.Situacao != "lost" && item.PedidoId == null
                && !db.ContasAReceber.Any(conta => conta.NegocioId == item.Id && conta.CanceladaEm == null))
            .OrderBy(item => item.GanhoEm).ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        var pedidos = await db.Pedidos.AsNoTracking().Where(item => item.EmpresaId == empresaId && item.CanceladoEm == null)
            .OrderBy(item => item.AprovadoEm).ThenBy(item => item.Id).ToListAsync(cancellationToken);

        var clientes = await PorIdAsync(db.Clientes.AsNoTracking(), negocios.Select(n => n.ClienteId).Concat(pedidos.Select(p => p.ClienteId)), cancellationToken);
        var contatos = await PorIdAsync(db.Contatos.AsNoTracking(), negocios.Select(n => n.ContatoId).Concat(pedidos.Select(p => p.ContatoId)), cancellationToken);
        var condicoes = await PorIdAsync(db.CondicoesDePagamento.AsNoTracking(), negocios.Select(n => n.CondicaoDePagamentoId).Concat(pedidos.Select(p => p.CondicaoDePagamentoId)), cancellationToken);
        var idsDosNegocios = negocios.Select(n => n.Id).ToList();
        var pedidosDosNegocios = (await db.Pedidos.AsNoTracking().Where(item => item.NegocioId != null && idsDosNegocios.Contains(item.NegocioId.Value))
            .OrderBy(item => item.Id).ToListAsync(cancellationToken)).GroupBy(item => item.NegocioId!.Value).ToDictionary(g => g.Key, g => g.First());

        JsonNode? Cliente(int? id) => id is { } i && clientes.GetValueOrDefault(i) is { } c ? new JsonObject { ["id"] = c.Id, ["name"] = c.Nome, ["tradeName"] = c.NomeFantasia } : null;
        JsonNode? Contato(int? id) => id is { } i && contatos.GetValueOrDefault(i) is { } c ? new JsonObject { ["id"] = c.Id, ["name"] = c.Nome, ["number"] = c.Numero } : null;
        JsonNode? Condicao(int? id) => id is { } i && condicoes.GetValueOrDefault(i) is { } c
            ? new JsonObject { ["id"] = c.Id, ["name"] = c.Nome, ["dayOffsets"] = SerializadorDoCrm.JsonOuVazio(c.Prazos, new JsonArray()), ["percentages"] = string.IsNullOrWhiteSpace(c.Percentuais) ? null : JsonNode.Parse(c.Percentuais) }
            : null;

        var resultado = new JsonArray();
        foreach (var pedido in pedidos)
        {
            var restante = await RestanteAsync(pedido, empresaId, cancellationToken);
            if (restante <= 0.005) continue;
            resultado.Add(new JsonObject
            {
                ["id"] = pedido.NegocioId,
                ["orderId"] = pedido.Id,
                ["title"] = pedido.Titulo,
                ["wonAt"] = SerializadorDoCrm.Data(pedido.AprovadoEm ?? pedido.CriadoEm),
                ["valorBruto"] = Valor(pedido.Valor),
                ["total"] = restante,
                ["customer"] = Cliente(pedido.ClienteId),
                ["contact"] = Contato(pedido.ContatoId),
                ["salesOrder"] = new JsonObject { ["id"] = pedido.Id, ["number"] = pedido.Numero, ["quoteNumber"] = pedido.NumeroDoOrcamento },
                ["paymentTerm"] = Condicao(pedido.CondicaoDePagamentoId)
            });
        }

        foreach (var negocio in negocios)
        {
            var doNegocio = pedidosDosNegocios.GetValueOrDefault(negocio.Id);
            resultado.Add(new JsonObject
            {
                ["id"] = negocio.Id,
                ["orderId"] = null,
                ["title"] = negocio.Titulo,
                ["wonAt"] = SerializadorDoCrm.Data(negocio.GanhoEm),
                ["valorBruto"] = Valor(negocio.Valor),
                ["total"] = Liquido(negocio.Valor, negocio.Desconto, negocio.TipoDeDesconto),
                ["customer"] = Cliente(negocio.ClienteId),
                ["contact"] = Contato(negocio.ContatoId),
                ["salesOrder"] = doNegocio is null ? null : new JsonObject { ["id"] = doNegocio.Id, ["number"] = doNegocio.Numero, ["quoteNumber"] = doNegocio.NumeroDoOrcamento },
                ["paymentTerm"] = Condicao(negocio.CondicaoDePagamentoId)
            });
        }

        return new JsonObject { ["deals"] = resultado };
    }

    public async Task<JsonObject> ProporAsync(int negocioId, string? condicaoInformada, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var negocio = await db.Negocios.AsNoTracking().FirstOrDefaultAsync(item => item.Id == negocioId && item.EmpresaId == empresaId, cancellationToken)
                      ?? throw AppException.NotFound("ERR_NO_DEAL_FOUND");
        var pedido = await PedidoAtivoAsync(negocio, empresaId, cancellationToken);
        var agora = relogio.GetUtcNow();

        if (pedido is not null)
        {
            var termo = await CondicaoAsync(string.IsNullOrEmpty(condicaoInformada) ? pedido.CondicaoDePagamentoId?.ToString() : condicaoInformada, empresaId, cancellationToken);
            var cliente = pedido.ClienteId is { } ci ? await db.Clientes.AsNoTracking().FirstOrDefaultAsync(item => item.Id == ci && item.EmpresaId == empresaId, cancellationToken) : null;
            var restante = await RestanteAsync(pedido, empresaId, cancellationToken);
            var liquido = Liquido(pedido.Valor, pedido.Desconto, pedido.TipoDeDesconto);
            var aCobrar = Math.Max(0, restante);
            return new JsonObject
            {
                ["dealId"] = pedido.NegocioId is { } n && n != 0 ? n : negocio.Id,
                ["orderId"] = pedido.Id,
                ["customerId"] = pedido.ClienteId is { } c && c != 0 ? c : null,
                ["customerName"] = string.IsNullOrEmpty(cliente?.Nome) ? null : cliente.Nome,
                ["descricao"] = $"Pedido nº {pedido.Numero} — {(string.IsNullOrEmpty(pedido.Titulo) ? negocio.Titulo : pedido.Titulo)}",
                ["valorBruto"] = Valor(pedido.Valor),
                ["desconto"] = Precificacao.Arredondar((double)pedido.Valor - liquido),
                ["total"] = aCobrar,
                ["paymentTermId"] = termo?.Id,
                ["paymentTermName"] = string.IsNullOrEmpty(termo?.Nome) ? "À vista" : termo.Nome,
                ["parcelas"] = Parcelas(aCobrar, termo, Calendario.DiaLocal(pedido.AprovadoEm ?? pedido.CriadoEm)),
                ["jaTemCobranca"] = restante <= 0.005
            };
        }

        var escolhida = await CondicaoAsync(string.IsNullOrEmpty(condicaoInformada) ? negocio.CondicaoDePagamentoId?.ToString() : condicaoInformada, empresaId, cancellationToken);
        var total = Liquido(negocio.Valor, negocio.Desconto, negocio.TipoDeDesconto);
        var salesOrder = await db.Pedidos.AsNoTracking().Where(item => item.NegocioId == negocio.Id).OrderBy(item => item.Id).FirstOrDefaultAsync(cancellationToken);
        var jaTem = await db.ContasAReceber.AnyAsync(item => item.NegocioId == negocio.Id && item.EmpresaId == empresaId && item.CanceladaEm == null, cancellationToken);
        var clienteDoNegocio = negocio.ClienteId is { } cn ? await db.Clientes.AsNoTracking().FirstOrDefaultAsync(item => item.Id == cn, cancellationToken) : null;
        var bruto = (double)negocio.Valor;
        return new JsonObject
        {
            ["dealId"] = negocio.Id,
            ["orderId"] = salesOrder?.Id,
            ["customerId"] = negocio.ClienteId is { } c2 && c2 != 0 ? c2 : null,
            ["customerName"] = string.IsNullOrEmpty(clienteDoNegocio?.Nome) ? null : clienteDoNegocio.Nome,
            ["descricao"] = salesOrder is { Numero: > 0 } ? $"Pedido nº {salesOrder.Numero} — {negocio.Titulo}" : negocio.Titulo,
            ["valorBruto"] = bruto,
            ["desconto"] = Precificacao.Arredondar(bruto - total),
            ["total"] = total,
            ["paymentTermId"] = escolhida?.Id,
            ["paymentTermName"] = string.IsNullOrEmpty(escolhida?.Nome) ? "À vista" : escolhida.Nome,
            ["parcelas"] = Parcelas(total, escolhida, Calendario.DiaLocal(negocio.GanhoEm ?? negocio.EncerradoEm ?? agora)),
            ["jaTemCobranca"] = jaTem
        };
    }

    public async Task<JsonObject> GerarAsync(JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        if (corpo["parcelas"] is not JsonArray { Count: > 0 } parcelas) throw new AppException("ERR_NO_INSTALLMENTS");

        Negocio? negocio = null;
        Pedido? pedido = null;
        int? pedidoId = null;
        if (Verdadeiro(corpo["dealId"]))
        {
            var id = Inteiro(corpo["dealId"]);
            negocio = id is { } i ? await db.Negocios.AsNoTracking().FirstOrDefaultAsync(item => item.Id == i && item.EmpresaId == empresaId, cancellationToken) : null;
            if (negocio is null) throw AppException.NotFound("ERR_NO_DEAL_FOUND");
            pedido = await PedidoAtivoAsync(negocio, empresaId, cancellationToken);
            if (pedido is not null)
            {
                var restante = await RestanteAsync(pedido, empresaId, cancellationToken);
                var agora = parcelas.Sum(p => p is JsonObject o && Numero(o["amount"]) is var n && double.IsFinite(n) ? n : 0);
                if (restante <= 0.005) throw new AppException("ERR_RECEIVABLE_ALREADY_EXISTS", 409);
                if (agora > restante + 0.01) throw new AppException("ERR_COBRANCA_ACIMA_DO_PEDIDO", 409, new { restante = Precificacao.Arredondar(restante) });
                pedidoId = pedido.Id;
            }
            else
            {
                if (await db.ContasAReceber.AnyAsync(item => item.NegocioId == negocio.Id && item.EmpresaId == empresaId && item.CanceladaEm == null, cancellationToken))
                    throw new AppException("ERR_RECEIVABLE_ALREADY_EXISTS", 409);
                pedidoId = (await db.Pedidos.AsNoTracking().Where(item => item.NegocioId == negocio.Id).OrderBy(item => item.Id).FirstOrDefaultAsync(cancellationToken))?.Id;
            }
        }

        var descricao = Texto(corpo["descricao"]) is { Length: > 0 } d ? d
            : pedido is not null ? $"Pedido nº {pedido.Numero} — {(string.IsNullOrEmpty(pedido.Titulo) ? negocio?.Titulo ?? "" : pedido.Titulo)}"
            : string.IsNullOrEmpty(negocio?.Titulo) ? "Cobrança avulsa" : negocio.Titulo;
        var clienteId = Opcional(corpo, "customerId") ?? pedido?.ClienteId ?? negocio?.ClienteId;
        var condicaoId = Opcional(corpo, "paymentTermId") ?? pedido?.CondicaoDePagamentoId ?? negocio?.CondicaoDePagamentoId;
        var categoriaId = Verdadeiro(corpo["categoryId"]) ? Inteiro(corpo["categoryId"]) : null;
        var observacoes = Verdadeiro(corpo["notes"]) ? Texto(corpo["notes"]) : null;
        var negocioDaCobranca = pedido?.NegocioId is { } pn && pn != 0 ? pn : negocio?.Id;

        await using var transacao = await db.Database.BeginTransactionAsync(cancellationToken);
        var criadas = new List<(ContaAReceber Conta, JsonNode? Parcela, JsonNode? Vencimento)>();
        for (var i = 0; i < parcelas.Count; i++)
        {
            var parcela = parcelas[i] as JsonObject ?? [];
            var valor = Numero(parcela["amount"]);
            var conta = new ContaAReceber
            {
                Descricao = descricao,
                Parcela = Verdadeiro(parcela["installment"]) && Inteiro(parcela["installment"]) is { } p ? p : i + 1,
                Parcelas = parcelas.Count,
                Vencimento = Calendario.Ler(Texto(parcela["dueDate"])) ?? throw new AppException("ERR_INVALID_DUE_DATE"),
                Valor = Math.Round((decimal)(double.IsFinite(valor) ? valor : 0), 2, MidpointRounding.AwayFromZero),
                NegocioId = negocioDaCobranca,
                PedidoId = pedidoId,
                ClienteId = clienteId,
                CondicaoDePagamentoId = condicaoId,
                CategoriaId = categoriaId,
                Observacoes = observacoes,
                EmpresaId = empresaId
            };
            db.ContasAReceber.Add(conta);
            criadas.Add((conta, Verdadeiro(parcela["installment"]) ? parcela["installment"]!.DeepClone() : JsonValue.Create(i + 1), parcela["dueDate"]?.DeepClone()));
        }
        await db.SaveChangesAsync(cancellationToken);

        if (pedidoId is { } idDoPedido)
        {
            var doPedido = await db.Pedidos.FirstAsync(item => item.Id == idDoPedido && item.EmpresaId == empresaId, cancellationToken);
            doPedido.Situacao = "billed";
            await db.SaveChangesAsync(cancellationToken);
        }
        await transacao.CommitAsync(cancellationToken);

        return new JsonObject
        {
            ["receivables"] = new JsonArray(criadas.Select(x => (JsonNode?)new JsonObject
            {
                ["id"] = x.Conta.Id,
                ["description"] = x.Conta.Descricao,
                ["installment"] = x.Parcela,
                ["installments"] = x.Conta.Parcelas,
                ["dueDate"] = x.Vencimento,
                ["amount"] = (double)x.Conta.Valor,
                ["gatewayAmount"] = null,
                ["dealId"] = x.Conta.NegocioId,
                ["orderId"] = x.Conta.PedidoId,
                ["customerId"] = x.Conta.ClienteId,
                ["paymentTermId"] = x.Conta.CondicaoDePagamentoId,
                ["categoryId"] = x.Conta.CategoriaId,
                ["notes"] = x.Conta.Observacoes,
                ["companyId"] = x.Conta.EmpresaId,
                ["createdAt"] = SerializadorDoCrm.Data(x.Conta.CriadoEm),
                ["updatedAt"] = SerializadorDoCrm.Data(x.Conta.AtualizadoEm)
            }).ToArray())
        };
    }

    public async Task<JsonObject> ReceberAsync(int contaId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var contaFinanceiraId = await ExigirContaNoEscopoAsync(corpo["accountId"], cancellationToken);
        var receber = await db.ContasAReceber.AsNoTracking().Include(item => item.Lancamentos)
                          .FirstOrDefaultAsync(item => item.Id == contaId && item.EmpresaId == empresaId, cancellationToken)
                      ?? throw AppException.NotFound("ERR_NO_RECEIVABLE_FOUND");
        if (receber.CanceladaEm is not null) throw new AppException("ERR_RECEIVABLE_CANCELED", 409);
        var lancamento = await BaixarAsync(empresaId, "in", contaFinanceiraId, receber.Valor, receber.Lancamentos, receber.Descricao, corpo,
            "ERR_RECEIVABLE_ALREADY_PAID", l => { l.ContaAReceberId = receber.Id; l.CategoriaId = receber.CategoriaId is { } k && k != 0 ? k : null; }, cancellationToken);
        return new JsonObject { ["entry"] = lancamento };
    }

    public async Task<int?> ExigirContaNoEscopoAsync(JsonNode? valor, CancellationToken cancellationToken, string oQue = "Esta conta")
    {
        var numero = valor is null ? double.NaN : Numero(valor);
        int? id = double.IsFinite(numero) && numero == Math.Floor(numero) && Math.Abs(numero) <= int.MaxValue ? (int)numero : null;
        var acesso = await permissoes.ResolverAsync(usuarioAtual.Exigir().Id, cancellationToken);
        var escopo = acesso.Escopos.GetValueOrDefault("account");
        var alcanca = escopo is not null && (id is { } i ? escopo.Alcanca(i) : !double.IsNaN(numero) || escopo.Irrestrito);
        if (!alcanca) throw AppException.Forbidden($"{oQue} não está no seu acesso. Peça a quem administra o sistema para incluí-lo.");
        return id;
    }

    public async Task<JsonObject> BaixarAsync(int empresaId, string direcao, int? contaFinanceiraId, decimal valorDaConta, IEnumerable<LancamentoFinanceiro> anteriores,
        string descricaoPadrao, JsonObject corpo, string erroQuitada, Action<LancamentoFinanceiro> vincular, CancellationToken cancellationToken)
    {
        var conta = contaFinanceiraId is { } cfi ? await db.ContasFinanceiras.AsNoTracking().FirstOrDefaultAsync(item => item.Id == cfi && item.EmpresaId == empresaId, cancellationToken) : null;
        if (conta is null) throw AppException.NotFound("ERR_NO_ACCOUNT_FOUND");

        var restante = Precificacao.Arredondar((double)valorDaConta - anteriores.Sum(item => (double)item.Valor));
        if (restante <= 0) throw new AppException(erroQuitada, 409);
        var valor = corpo["amount"] is null ? restante : Numero(corpo["amount"]);
        if (!(valor > 0)) throw new AppException("ERR_INVALID_AMOUNT");
        if (valor > restante + 0.005) throw new AppException("ERR_AMOUNT_EXCEEDS_BALANCE");

        var forma = corpo.ContainsKey("method") ? Texto(corpo["method"]) ?? "cash" : "cash";
        var ocorreu = Verdadeiro(corpo["occurredAt"]) ? Texto(corpo["occurredAt"]) : Calendario.Texto(Calendario.DiaUtc(relogio.GetUtcNow()));
        var lancamento = new LancamentoFinanceiro
        {
            Direcao = direcao,
            Valor = Math.Round((decimal)valor, 2, MidpointRounding.AwayFromZero),
            OcorreuEm = Calendario.Ler(ocorreu) ?? throw new AppException("ERR_INVALID_DATE"),
            Forma = forma,
            Descricao = Verdadeiro(corpo["description"]) ? Texto(corpo["description"]) : descricaoPadrao,
            ContaId = conta.Id,
            UsuarioId = usuarioAtual.Exigir().Id,
            EmpresaId = empresaId
        };
        vincular(lancamento);
        db.LancamentosFinanceiros.Add(lancamento);
        await db.SaveChangesAsync(cancellationToken);

        var json = new JsonObject
        {
            ["id"] = lancamento.Id,
            ["direction"] = lancamento.Direcao,
            ["amount"] = valor,
            ["occurredAt"] = ocorreu,
            ["method"] = lancamento.Forma,
            ["description"] = lancamento.Descricao,
            ["isTransfer"] = false,
            ["accountId"] = lancamento.ContaId,
            ["categoryId"] = lancamento.CategoriaId,
            ["userId"] = lancamento.UsuarioId,
            ["companyId"] = lancamento.EmpresaId,
            ["createdAt"] = SerializadorDoCrm.Data(lancamento.CriadoEm),
            ["updatedAt"] = SerializadorDoCrm.Data(lancamento.AtualizadoEm)
        };
        if (lancamento.ContaAReceberId is { } r) json["receivableId"] = r;
        if (lancamento.ContaAPagarId is { } p) json["payableId"] = p;
        return json;
    }

    public async Task EstornarAsync(int lancamentoId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var lancamento = await db.LancamentosFinanceiros.FirstOrDefaultAsync(item => item.Id == lancamentoId && item.EmpresaId == empresaId, cancellationToken)
                         ?? throw AppException.NotFound("ERR_NO_ENTRY_FOUND");
        var parcela = lancamento.ContaAReceberId is { } r
            ? await db.ContasAReceber.AsNoTracking().FirstOrDefaultAsync(item => item.Id == r && item.EmpresaId == empresaId, cancellationToken)
            : null;
        db.LancamentosFinanceiros.Remove(lancamento);
        await db.SaveChangesAsync(cancellationToken);

        if (parcela?.NegocioId is { } negocioId && negocioId != 0)
        {
            db.AtividadesDeNegocio.Add(new AtividadeDoNegocio
            {
                Tipo = "note",
                Corpo = $"Estorno de {FormatoBrasileiro.Dinheiro((double)lancamento.Valor)} na parcela {parcela.Parcela}/{parcela.Parcelas} ({parcela.Descricao})",
                NegocioId = negocioId,
                UsuarioId = usuarioAtual.Exigir().Id,
                EmpresaId = empresaId
            });
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<JsonObject> CancelarAsync(int contaId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var conta = await db.ContasAReceber.FirstOrDefaultAsync(item => item.Id == contaId && item.EmpresaId == empresaId, cancellationToken)
                    ?? throw AppException.NotFound("ERR_NO_RECEIVABLE_FOUND");
        if (await db.LancamentosFinanceiros.AnyAsync(item => item.ContaAReceberId == conta.Id && item.EmpresaId == empresaId, cancellationToken))
            throw new AppException("ERR_RECEIVABLE_HAS_ENTRIES", 409);
        conta.CanceladaEm = relogio.GetUtcNow();
        conta.MotivoDoCancelamento = Verdadeiro(corpo["reason"]) ? Texto(corpo["reason"]) : null;
        await db.SaveChangesAsync(cancellationToken);
        return new JsonObject { ["receivable"] = Json(conta) };
    }

    public static JsonObject Json(ContaAReceber c) => new()
    {
        ["id"] = c.Id,
        ["description"] = c.Descricao,
        ["installment"] = c.Parcela,
        ["installments"] = c.Parcelas,
        ["dueDate"] = Calendario.Texto(c.Vencimento),
        ["amount"] = Valor(c.Valor),
        ["canceledAt"] = SerializadorDoCrm.Data(c.CanceladaEm),
        ["canceledReason"] = c.MotivoDoCancelamento,
        ["notes"] = c.Observacoes,
        ["gatewayProvider"] = c.GatewayProvedor,
        ["gatewayEnvironment"] = c.GatewayAmbiente,
        ["gatewayChargeId"] = c.GatewayCobrancaId,
        ["gatewayStatus"] = c.GatewaySituacao,
        ["gatewayBillingType"] = c.GatewayFormaDeCobranca,
        ["gatewayAmount"] = Valor(c.GatewayValor),
        ["gatewayDueDate"] = c.GatewayVencimento is { } v ? Calendario.Texto(v) : null,
        ["boletoUrl"] = c.BoletoUrl,
        ["invoiceUrl"] = c.FaturaUrl,
        ["linhaDigitavel"] = c.LinhaDigitavel,
        ["pixCopiaECola"] = c.PixCopiaECola,
        ["pixQrCode"] = c.PixQrCode,
        ["emittedAt"] = SerializadorDoCrm.Data(c.EmitidaEm),
        ["gatewayCheckedAt"] = SerializadorDoCrm.Data(c.GatewayConferidaEm),
        ["createdAt"] = SerializadorDoCrm.Data(c.CriadoEm),
        ["updatedAt"] = SerializadorDoCrm.Data(c.AtualizadoEm),
        ["dealId"] = c.NegocioId,
        ["orderId"] = c.PedidoId,
        ["customerId"] = c.ClienteId,
        ["paymentTermId"] = c.CondicaoDePagamentoId,
        ["categoryId"] = c.CategoriaId,
        ["companyId"] = c.EmpresaId
    };

    public static int Paginacao(string? texto, int padrao) =>
        double.TryParse(texto, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var n) && n != 0 && double.IsFinite(n) ? (int)n : padrao;

    public static int? Inteiro(JsonNode? valor) => Numero(valor) is var n && double.IsFinite(n) && n == Math.Floor(n) && Math.Abs(n) <= int.MaxValue ? (int)n : null;

    private static int? Opcional(JsonObject corpo, string campo) => corpo[campo] is { } valor ? Inteiro(valor) : null;

    private static double Liquido(decimal valor, decimal desconto, string? tipo) => ItensDoNegocioService.ValorLiquido((double)valor, desconto, tipo);

    private static JsonArray Parcelas(double total, CondicaoDePagamento? condicao, DateOnly base_) =>
        new(CalculoDeParcelas.Calcular(total, condicao is null ? [0] : CalculoDeParcelas.Numeros(condicao.Prazos), condicao is null ? null : CalculoDeParcelas.Numeros(condicao.Percentuais), base_)
            .Select(p => (JsonNode?)p.Json()).ToArray());

    private async Task<CondicaoDePagamento?> CondicaoAsync(string? id, int empresaId, CancellationToken cancellationToken) =>
        int.TryParse(id, out var i) ? await db.CondicoesDePagamento.AsNoTracking().FirstOrDefaultAsync(item => item.Id == i && item.EmpresaId == empresaId, cancellationToken) : null;

    private async Task<Pedido?> PedidoAtivoAsync(Negocio negocio, int empresaId, CancellationToken cancellationToken)
    {
        if (negocio.PedidoId is not { } pedidoId || pedidoId == 0) return null;
        var pedido = await db.Pedidos.AsNoTracking().FirstOrDefaultAsync(item => item.Id == pedidoId && item.EmpresaId == empresaId, cancellationToken);
        return pedido is { CanceladoEm: null } ? pedido : null;
    }

    public async Task<double> RestanteAsync(Pedido pedido, int empresaId, CancellationToken cancellationToken)
    {
        var faturado = (double)(await db.ContasAReceber.Where(item => item.PedidoId == pedido.Id && item.EmpresaId == empresaId && item.CanceladaEm == null)
            .SumAsync(item => (decimal?)item.Valor, cancellationToken) ?? 0);
        return Precificacao.Arredondar(Liquido(pedido.Valor, pedido.Desconto, pedido.TipoDeDesconto) - faturado);
    }

    private static async Task<Dictionary<int, T>> PorIdAsync<T>(IQueryable<T> consulta, IEnumerable<int?> ids, CancellationToken cancellationToken) where T : Domain.Comum.Entidade
    {
        var lista = ids.OfType<int>().Distinct().ToList();
        if (lista.Count == 0) return [];
        return await consulta.Where(item => lista.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
    }
}
