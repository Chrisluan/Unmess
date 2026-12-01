using Unmess.Api.Authentication;
using Unmess.Application.Crm;

namespace Unmess.Api.Endpoints;

public static class CrmEndpoints
{
    public static IEndpointRouteBuilder MapCrmEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var quadros = endpoints.MapGroup("/boards").RequireAuthorization();
        quadros.MapGet("/", async (QuadroService servico, CancellationToken ct) => Results.Ok(await servico.ListarAsync(true, ct)))
            .RequireCompanyPermission("crm:view");
        quadros.MapPost("/", async (DadosDoQuadro dados, QuadroService servico, CancellationToken ct) => Results.Ok(await servico.CriarAsync(dados, ct)))
            .RequireCompanyPermission("crm:manageBoards");
        quadros.MapPut("/reorder", async (DadosDaOrdem dados, QuadroService servico, CancellationToken ct) => Results.Ok(await servico.ReordenarAsync(dados, ct)))
            .RequireCompanyPermission("crm:manageBoards");
        quadros.MapPut("/{boardId:int}", async (int boardId, DadosDoQuadro dados, QuadroService servico, CancellationToken ct) =>
                Results.Ok(await servico.AtualizarAsync(boardId, dados, ct)))
            .RequireCompanyPermission("crm:manageBoards");
        quadros.MapDelete("/{boardId:int}", async (int boardId, QuadroService servico, CancellationToken ct) =>
            {
                await servico.RemoverAsync(boardId, ct);
                return Results.Ok(new { message = "Board deleted" });
            })
            .RequireCompanyPermission("crm:manageBoards");

        var etapas = endpoints.MapGroup("/pipeline-stages").RequireAuthorization();
        etapas.MapGet("/", async (string? boardId, QuadroService servico, CancellationToken ct) => Results.Ok(await servico.ListarEtapasAsync(boardId, ct)))
            .RequireCompanyPermission("crm:view");
        etapas.MapPost("/", async (DadosDaEtapa dados, QuadroService servico, CancellationToken ct) => Results.Ok(await servico.CriarEtapaAsync(dados, ct)))
            .RequireCompanyPermission("crm:manageStages");
        etapas.MapPut("/reorder", async (DadosDaOrdem dados, QuadroService servico, CancellationToken ct) => Results.Ok(await servico.ReordenarEtapasAsync(dados, ct)))
            .RequireCompanyPermission("crm:manageStages");
        etapas.MapPut("/{stageId:int}", async (int stageId, DadosDaEtapa dados, QuadroService servico, CancellationToken ct) =>
                Results.Ok(await servico.AtualizarEtapaAsync(stageId, dados, ct)))
            .RequireCompanyPermission("crm:manageStages");
        etapas.MapDelete("/{stageId:int}", async (int stageId, QuadroService servico, CancellationToken ct) =>
            {
                await servico.RemoverEtapaAsync(stageId, ct);
                return Results.Ok(new { message = "Pipeline stage deleted" });
            })
            .RequireCompanyPermission("crm:manageStages");

        return endpoints;
    }
}
