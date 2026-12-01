using Unmess.Api.Authentication;
using Unmess.Application.Layouts;
using Unmess.Application.Metricas;
using Unmess.Application.Modulos;
using Unmess.Application.Ramos;

namespace Unmess.Api.Endpoints;

public static class PlataformaEndpoints
{
    public static IEndpointRouteBuilder MapPlataformaEndpoints(this IEndpointRouteBuilder endpoints)
    {
        MapModulos(endpoints.MapGroup("/modules").RequireAuthorization().RequireCompany());
        MapRamos(endpoints.MapGroup("/segments").RequireAuthorization().RequireCompany());
        MapLayouts(endpoints.MapGroup("/layouts").RequireAuthorization().RequireCompany());
        MapMetricas(endpoints.MapGroup("/metrics").RequireAuthorization().RequireCompany());
        return endpoints;
    }

    private static void MapModulos(RouteGroupBuilder grupo)
    {
        grupo.MapGet("/", async (ModuloService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.ListarAsync(cancellationToken)));

        grupo.MapPut("/{moduleKey}", async (string moduleKey, DadosDoModulo dados, ModuloService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.AlterarAsync(moduleKey, dados, cancellationToken)))
            .RequirePermission("settings:edit");
    }

    private static void MapRamos(RouteGroupBuilder grupo)
    {
        grupo.MapGet("/", () => Results.Ok(RamoService.Listar()));

        grupo.MapGet("/current", async (RamoService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.AtualAsync(cancellationToken)));

        grupo.MapPost("/{segmentKey}/apply", async (string segmentKey, RamoService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.AplicarAsync(segmentKey, cancellationToken)))
            .RequirePermission("settings:edit");
    }

    private static void MapLayouts(RouteGroupBuilder grupo)
    {
        grupo.MapGet("/{slot}", async (string slot, LayoutService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.ObterAsync(slot, cancellationToken)));

        grupo.MapPut("/{slot}", async (string slot, DadosDoLayout dados, LayoutService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.SalvarAsync(slot, dados, cancellationToken)));

        grupo.MapDelete("/{slot}", async (string slot, string? scope, int? roleId, LayoutService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.RemoverAsync(slot, scope, roleId, cancellationToken)));
    }

    private static void MapMetricas(RouteGroupBuilder grupo)
    {
        grupo.MapGet("/", async (MetricaService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.ListarAsync(cancellationToken)));

        grupo.MapPost("/query", async (DadosDaConsultaDeMetrica dados, MetricaService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.ConsultarAsync(dados, cancellationToken)));
    }
}
