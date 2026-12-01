using System.Text.Json.Nodes;
using Unmess.Api.Authentication;
using Unmess.Application.Financeiro;

namespace Unmess.Api.Endpoints;

public static class FinanceiroEndpoints
{
    public static IEndpointRouteBuilder MapFinanceiroEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var financeiro = endpoints.MapGroup("/finance").RequireAuthorization();

        financeiro.MapGet("/cadastros", async (CadastrosFinanceirosService servico, CancellationToken ct) => Results.Ok(await servico.ListarAsync(ct)))
            .RequireCompanyPermission("finance:view");
        financeiro.MapGet("/suppliers", async (CadastrosFinanceirosService servico, CancellationToken ct) => Results.Ok(await servico.ListarFornecedoresAsync(ct)))
            .RequireCompanyPermission("finance:view");

        financeiro.MapPost("/payment-terms", async (JsonObject? corpo, CadastrosFinanceirosService servico, CancellationToken ct) =>
                Results.Ok(await servico.SalvarCondicaoAsync(corpo ?? [], ct)))
            .RequireCompanyPermission("finance:manage");
        financeiro.MapDelete("/payment-terms/{id:int}", async (int id, CadastrosFinanceirosService servico, CancellationToken ct) =>
            {
                await servico.RemoverCondicaoAsync(id, ct);
                return Results.Ok(new { message = "Payment term removed" });
            })
            .RequireCompanyPermission("finance:manage");

        financeiro.MapPost("/accounts", async (JsonObject? corpo, CadastrosFinanceirosService servico, CancellationToken ct) =>
                Results.Ok(await servico.SalvarContaAsync(corpo ?? [], ct)))
            .RequireCompanyPermission("finance:manage");
        financeiro.MapDelete("/accounts/{id:int}", async (int id, CadastrosFinanceirosService servico, CancellationToken ct) =>
            {
                await servico.RemoverContaAsync(id, ct);
                return Results.Ok(new { message = "Account removed" });
            })
            .RequireCompanyPermission("finance:manage");

        financeiro.MapPost("/categories", async (JsonObject? corpo, CadastrosFinanceirosService servico, CancellationToken ct) =>
                Results.Ok(await servico.SalvarCategoriaAsync(corpo ?? [], ct)))
            .RequireCompanyPermission("finance:manage");
        financeiro.MapDelete("/categories/{id:int}", async (int id, CadastrosFinanceirosService servico, CancellationToken ct) =>
            {
                await servico.RemoverCategoriaAsync(id, ct);
                return Results.Ok(new { message = "Category removed" });
            })
            .RequireCompanyPermission("finance:manage");

        financeiro.MapPost("/suppliers", async (JsonObject? corpo, CadastrosFinanceirosService servico, CancellationToken ct) =>
                Results.Ok(await servico.SalvarFornecedorAsync(corpo ?? [], ct)))
            .RequireCompanyPermission("finance:manage");
        financeiro.MapDelete("/suppliers/{id:int}", async (int id, CadastrosFinanceirosService servico, CancellationToken ct) =>
            {
                await servico.RemoverFornecedorAsync(id, ct);
                return Results.Ok(new { message = "Supplier removed" });
            })
            .RequireCompanyPermission("finance:manage");

        financeiro.MapGet("/receivables", async (string? situacao, string? vencimentoDe, string? vencimentoAte, string? customerId, string? searchParam, string? pagina, string? porPagina,
                ContasAReceberService servico, CancellationToken ct) =>
                Results.Ok(await servico.ListarAsync(new FiltrosDeContas(situacao, vencimentoDe, vencimentoAte, customerId, searchParam, pagina, porPagina), ct)))
            .RequireCompanyPermission("finance:view");
        financeiro.MapGet("/pendentes", async (ContasAReceberService servico, CancellationToken ct) => Results.Ok(await servico.PendentesAsync(ct)))
            .RequireCompanyPermission("finance:view");
        financeiro.MapGet("/propor/{dealId:int}", async (int dealId, string? paymentTermId, ContasAReceberService servico, CancellationToken ct) =>
                Results.Ok(await servico.ProporAsync(dealId, paymentTermId, ct)))
            .RequireCompanyPermission("finance:bill");
        financeiro.MapPost("/receivables", async (JsonObject? corpo, ContasAReceberService servico, CancellationToken ct) =>
                Results.Json(await servico.GerarAsync(corpo ?? [], ct), statusCode: StatusCodes.Status201Created))
            .RequireCompanyPermission("finance:bill");
        financeiro.MapPost("/receivables/{receivableId:int}/receber", async (int receivableId, JsonObject? corpo, ContasAReceberService servico, CancellationToken ct) =>
                Results.Json(await servico.ReceberAsync(receivableId, corpo ?? [], ct), statusCode: StatusCodes.Status201Created))
            .RequireCompanyPermission("finance:settle");
        financeiro.MapPut("/receivables/{receivableId:int}/cancelar", async (int receivableId, JsonObject? corpo, ContasAReceberService servico, CancellationToken ct) =>
                Results.Ok(await servico.CancelarAsync(receivableId, corpo ?? [], ct)))
            .RequireCompanyPermission("finance:bill");
        financeiro.MapDelete("/entries/{entryId:int}", async (int entryId, ContasAReceberService servico, CancellationToken ct) =>
            {
                await servico.EstornarAsync(entryId, ct);
                return Results.Ok(new { message = "Entry reversed" });
            })
            .RequireCompanyPermission("finance:settle");

        financeiro.MapGet("/payables", async (string? situacao, string? vencimentoDe, string? vencimentoAte, string? supplierId, string? searchParam, string? pagina, string? porPagina,
                ContasAPagarService servico, CancellationToken ct) =>
                Results.Ok(await servico.ListarAsync(new FiltrosDeContas(situacao, vencimentoDe, vencimentoAte, supplierId, searchParam, pagina, porPagina), ct)))
            .RequireCompanyPermission("finance:view");
        financeiro.MapPost("/payables", async (JsonObject? corpo, ContasAPagarService servico, CancellationToken ct) =>
                Results.Json(await servico.CriarAsync(corpo ?? [], ct), statusCode: StatusCodes.Status201Created))
            .RequireCompanyPermission("finance:bill");
        financeiro.MapPost("/payables/{payableId:int}/pagar", async (int payableId, JsonObject? corpo, ContasAPagarService servico, CancellationToken ct) =>
                Results.Json(await servico.PagarAsync(payableId, corpo ?? [], ct), statusCode: StatusCodes.Status201Created))
            .RequireCompanyPermission("finance:settle");
        financeiro.MapPut("/payables/{payableId:int}/cancelar", async (int payableId, JsonObject? corpo, ContasAPagarService servico, CancellationToken ct) =>
                Results.Ok(await servico.CancelarAsync(payableId, corpo ?? [], ct)))
            .RequireCompanyPermission("finance:bill");

        financeiro.MapGet("/fluxo", async (string? de, string? ate, FluxoEMetricasService servico, CancellationToken ct) => Results.Ok(await servico.FluxoAsync(de, ate, ct)))
            .RequireCompanyPermission("finance:cashflow");
        financeiro.MapGet("/metricas", async (string? de, string? ate, FluxoEMetricasService servico, CancellationToken ct) => Results.Ok(await servico.MetricasAsync(de, ate, ct)))
            .RequireCompanyPermission("finance:cashflow");

        var pdv = endpoints.MapGroup("/pdv").RequireAuthorization();
        pdv.MapGet("/caixas", async (FrenteDeCaixaService servico, CancellationToken ct) => Results.Ok(await servico.CaixasAsync(ct)))
            .RequireCompanyPermission("finance:pos");
        pdv.MapGet("/atual", async (string? accountId, FrenteDeCaixaService servico, CancellationToken ct) => Results.Ok(await servico.AtualAsync(accountId, ct)))
            .RequireCompanyPermission("finance:pos");
        pdv.MapPost("/abrir", async (JsonObject? corpo, FrenteDeCaixaService servico, CancellationToken ct) =>
                Results.Json(await servico.AbrirAsync(corpo ?? [], ct), statusCode: StatusCodes.Status201Created))
            .RequireCompanyPermission("finance:pos");
        pdv.MapGet("/historico", async (string? accountId, string? de, string? ate, FrenteDeCaixaService servico, CancellationToken ct) =>
                Results.Ok(await servico.HistoricoAsync(accountId, de, ate, ct)))
            .RequireCompanyPermission("finance:posAudit");
        pdv.MapPost("/{sessionId:int}/movimentos", async (int sessionId, JsonObject? corpo, FrenteDeCaixaService servico, CancellationToken ct) =>
                Results.Json(await servico.MovimentarAsync(sessionId, corpo ?? [], ct), statusCode: StatusCodes.Status201Created))
            .RequireCompanyPermission("finance:pos");
        pdv.MapPost("/{sessionId:int}/vendas", async (int sessionId, JsonObject? corpo, FrenteDeCaixaService servico, CancellationToken ct) =>
                Results.Json(await servico.VenderAsync(sessionId, corpo ?? [], ct), statusCode: StatusCodes.Status201Created))
            .RequireCompanyPermission("finance:pos");
        pdv.MapPut("/{sessionId:int}/fechar", async (int sessionId, JsonObject? corpo, FrenteDeCaixaService servico, CancellationToken ct) =>
                Results.Ok(await servico.FecharAsync(sessionId, corpo ?? [], ct)))
            .RequireCompanyPermission("finance:pos");

        return endpoints;
    }
}
