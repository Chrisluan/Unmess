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

        return endpoints;
    }
}
