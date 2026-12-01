using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Crm;
using Unmess.Application.Usuarios;
using Unmess.Domain.Financeiro;
using static Unmess.Application.Produtos.CorpoDoCatalogo;

namespace Unmess.Application.Financeiro;

public sealed class ContasAPagarService(
    IUnmessDbContext db,
    IUsuarioAtual usuarioAtual,
    ContasAReceberService receber,
    TimeProvider relogio)
{
    public async Task<JsonObject> ListarAsync(FiltrosDeContas filtros, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var pagina = ContasAReceberService.Paginacao(filtros.Pagina, 1);
        var porPagina = ContasAReceberService.Paginacao(filtros.PorPagina, 50);
        var hoje = Calendario.DiaLocal(relogio.GetUtcNow());

        var consulta = db.ContasAPagar.AsNoTracking().Where(item => item.EmpresaId == empresaId);
        if (!string.IsNullOrEmpty(filtros.Pessoa)) consulta = int.TryParse(filtros.Pessoa, out var fornecedor) ? consulta.Where(item => item.FornecedorId == fornecedor) : consulta.Where(_ => false);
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
        var totais = await comPago.Where(x => x.Conta.CanceladaEm == null).GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Sum(x => x.Conta.Valor),
                Pago = g.Sum(x => x.Pago),
                Vencido = g.Sum(x => x.Conta.Vencimento < hoje ? x.Conta.Valor - x.Pago : 0)
            })
            .FirstOrDefaultAsync(cancellationToken);

        var contas = linhas.Select(x => x.Conta).ToList();
        var ids = contas.Select(item => item.Id).ToList();
        var idsDeFornecedor = contas.Select(item => item.FornecedorId).OfType<int>().Distinct().ToList();
        var idsDeCategoria = contas.Select(item => item.CategoriaId).OfType<int>().Distinct().ToList();
        var fornecedores = await db.Fornecedores.AsNoTracking().Where(item => idsDeFornecedor.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
        var categorias = await db.CategoriasFinanceiras.AsNoTracking().Where(item => idsDeCategoria.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
        var lancamentos = (await db.LancamentosFinanceiros.AsNoTracking().Where(item => item.ContaAPagarId != null && ids.Contains(item.ContaAPagarId.Value))
                .OrderBy(item => item.OcorreuEm).ThenBy(item => item.Id).ToListAsync(cancellationToken))
            .ToLookup(item => item.ContaAPagarId!.Value);

        var lista = new JsonArray();
        foreach (var linha in linhas)
        {
            var c = linha.Conta;
            var json = Json(c);
            json["paidAmount"] = (double)linha.Pago;
            json["supplier"] = c.FornecedorId is { } fi && fornecedores.GetValueOrDefault(fi) is { } f
                ? new JsonObject { ["id"] = f.Id, ["name"] = f.Nome, ["document"] = f.Documento }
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
        var pago = (double)(totais?.Pago ?? 0);
        return new JsonObject
        {
            ["payables"] = lista,
            ["count"] = count,
            ["hasMore"] = count > pagina * porPagina,
            ["totais"] = new JsonObject { ["total"] = total, ["pago"] = pago, ["aberto"] = total - pago, ["vencido"] = (double)(totais?.Vencido ?? 0) }
        };
    }

    public async Task<JsonObject> CriarAsync(JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var descricao = Texto(corpo["description"])?.Trim();
        if (string.IsNullOrEmpty(descricao)) throw new AppException("ERR_DESCRIPTION_REQUIRED");
        if (!Verdadeiro(corpo["dueDate"])) throw new AppException("ERR_DUE_DATE_REQUIRED");
        var valor = (corpo["amount"] is { } quantia ? Numero(quantia) : double.NaN);
        if (!(valor > 0)) throw new AppException("ERR_INVALID_AMOUNT");
        var vencimento = Calendario.Ler(Texto(corpo["dueDate"])) ?? throw new AppException("ERR_DUE_DATE_REQUIRED");
        var meses = (corpo["repetirMeses"] is { } repetir ? Numero(repetir) : double.NaN);
        var repeticoes = (int)Math.Max(1, Math.Min(double.IsFinite(meses) && meses != 0 ? Math.Floor(meses) : 1, 60));

        var documento = Verdadeiro(corpo["document"]) ? Texto(corpo["document"]) : null;
        var observacoes = Verdadeiro(corpo["notes"]) ? Texto(corpo["notes"]) : null;
        var fornecedorId = Verdadeiro(corpo["supplierId"]) ? ContasAReceberService.Inteiro(corpo["supplierId"]) : null;
        var categoriaId = Verdadeiro(corpo["categoryId"]) ? ContasAReceberService.Inteiro(corpo["categoryId"]) : null;

        await using var transacao = await db.Database.BeginTransactionAsync(cancellationToken);
        var criadas = new List<ContaAPagar>();
        for (var i = 0; i < repeticoes; i++)
        {
            var conta = new ContaAPagar
            {
                Descricao = descricao,
                Parcela = i + 1,
                Parcelas = repeticoes,
                Vencimento = SomarMeses(vencimento, i),
                Valor = Math.Round((decimal)valor, 2, MidpointRounding.AwayFromZero),
                Documento = documento,
                Observacoes = observacoes,
                FornecedorId = fornecedorId,
                CategoriaId = categoriaId,
                EmpresaId = empresaId
            };
            db.ContasAPagar.Add(conta);
            criadas.Add(conta);
        }
        await db.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);

        return new JsonObject
        {
            ["payables"] = new JsonArray(criadas.Select(c => (JsonNode?)new JsonObject
            {
                ["id"] = c.Id,
                ["description"] = c.Descricao,
                ["installment"] = c.Parcela,
                ["installments"] = c.Parcelas,
                ["dueDate"] = Calendario.Texto(c.Vencimento),
                ["amount"] = valor,
                ["document"] = c.Documento,
                ["notes"] = c.Observacoes,
                ["supplierId"] = c.FornecedorId,
                ["categoryId"] = c.CategoriaId,
                ["companyId"] = c.EmpresaId,
                ["createdAt"] = SerializadorDoCrm.Data(c.CriadoEm),
                ["updatedAt"] = SerializadorDoCrm.Data(c.AtualizadoEm)
            }).ToArray())
        };
    }

    public async Task<JsonObject> PagarAsync(int contaId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var contaFinanceiraId = await receber.ExigirContaNoEscopoAsync(corpo["accountId"], cancellationToken);
        var pagar = await db.ContasAPagar.AsNoTracking().Include(item => item.Lancamentos)
                        .FirstOrDefaultAsync(item => item.Id == contaId && item.EmpresaId == empresaId, cancellationToken)
                    ?? throw AppException.NotFound("ERR_NO_PAYABLE_FOUND");
        if (pagar.CanceladaEm is not null) throw new AppException("ERR_PAYABLE_CANCELED", 409);
        if (!corpo.ContainsKey("method")) corpo["method"] = "transfer";
        var lancamento = await receber.BaixarAsync(empresaId, "out", contaFinanceiraId, pagar.Valor, pagar.Lancamentos, pagar.Descricao, corpo,
            "ERR_PAYABLE_ALREADY_PAID", l => { l.ContaAPagarId = pagar.Id; l.CategoriaId = pagar.CategoriaId is { } k && k != 0 ? k : null; }, cancellationToken);
        return new JsonObject { ["entry"] = lancamento };
    }

    public async Task<JsonObject> CancelarAsync(int contaId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var conta = await db.ContasAPagar.FirstOrDefaultAsync(item => item.Id == contaId && item.EmpresaId == empresaId, cancellationToken)
                    ?? throw AppException.NotFound("ERR_NO_PAYABLE_FOUND");
        if (await db.LancamentosFinanceiros.AnyAsync(item => item.ContaAPagarId == conta.Id && item.EmpresaId == empresaId, cancellationToken))
            throw new AppException("ERR_PAYABLE_HAS_ENTRIES", 409);
        conta.CanceladaEm = relogio.GetUtcNow();
        conta.MotivoDoCancelamento = Verdadeiro(corpo["reason"]) ? Texto(corpo["reason"]) : null;
        await db.SaveChangesAsync(cancellationToken);
        return new JsonObject { ["payable"] = Json(conta) };
    }

    public static DateOnly SomarMeses(DateOnly dia, int meses)
    {
        var alvo = new DateOnly(dia.Year, dia.Month, 1).AddMonths(meses);
        return new DateOnly(alvo.Year, alvo.Month, Math.Min(dia.Day, DateTime.DaysInMonth(alvo.Year, alvo.Month)));
    }

    public static JsonObject Json(ContaAPagar c) => new()
    {
        ["id"] = c.Id,
        ["description"] = c.Descricao,
        ["installment"] = c.Parcela,
        ["installments"] = c.Parcelas,
        ["dueDate"] = Calendario.Texto(c.Vencimento),
        ["amount"] = Valor(c.Valor),
        ["document"] = c.Documento,
        ["canceledAt"] = SerializadorDoCrm.Data(c.CanceladaEm),
        ["canceledReason"] = c.MotivoDoCancelamento,
        ["notes"] = c.Observacoes,
        ["createdAt"] = SerializadorDoCrm.Data(c.CriadoEm),
        ["updatedAt"] = SerializadorDoCrm.Data(c.AtualizadoEm),
        ["supplierId"] = c.FornecedorId,
        ["categoryId"] = c.CategoriaId,
        ["companyId"] = c.EmpresaId
    };
}
