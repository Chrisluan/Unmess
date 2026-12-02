using System.Text.Json.Nodes;
using Unmess.Api.Authentication;
using Unmess.Application.ApiExterna;
using Unmess.Application.Common;
using Unmess.Application.Dashboard;
using Unmess.Application.Produtos;
using Unmess.Application.Usuarios;

namespace Unmess.Api.Endpoints;

public static class PainelEApiEndpoints
{
    public static IEndpointRouteBuilder MapPainelEApiEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/preferences", async (PreferenciasService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.MostrarAsync(cancellationToken))).RequireAuthorization();

        endpoints.MapPut("/preferences", async (HttpRequest request, PreferenciasService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.AtualizarAsync(await CorpoAsync(request, cancellationToken), cancellationToken))).RequireAuthorization();

        endpoints.MapGet("/dashboard/metrics", async (string? startDate, string? endDate, DashboardService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.MetricasAsync(startDate, endDate, cancellationToken))).RequireAuthorization().RequireCompanyPermission("dashboard:view");

        endpoints.MapPost("/api/messages/send", async (HttpRequest request, EnvioPelaApiService servico, CancellationToken cancellationToken) =>
        {
            var empresaId = await servico.EmpresaDoTokenAsync(request.Headers.Authorization.FirstOrDefault(), cancellationToken);
            await servico.EnviarAsync(empresaId, await PedidoAsync(request, cancellationToken), cancellationToken);
            return Results.Ok();
        }).AllowAnonymous().DisableAntiforgery();

        return endpoints;
    }

    private static async Task<PedidoDaApi> PedidoAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (request.HasFormContentType)
        {
            var formulario = await request.ReadFormAsync(cancellationToken);
            var midias = formulario.Files.GetFiles("medias")
                .Select(arquivo => new ArquivoEnviado(arquivo.FileName, arquivo.ContentType, arquivo.Length, arquivo.OpenReadStream)).ToList();
            return new PedidoDaApi(formulario["number"].FirstOrDefault(), formulario["body"].FirstOrDefault(),
                formulario["whatsappId"].FirstOrDefault(), formulario["queueId"].FirstOrDefault(), formulario["quotedMsg[id]"].FirstOrDefault(), midias);
        }

        var corpo = await CorpoAsync(request, cancellationToken) as JsonObject ?? [];
        var citadaId = corpo["quotedMsg"] is JsonObject citada ? CorpoDoCatalogo.Texto(citada["id"]) : null;
        return new PedidoDaApi(CorpoDoCatalogo.Texto(corpo["number"]), CorpoDoCatalogo.Texto(corpo["body"]),
            CorpoDoCatalogo.Texto(corpo["whatsappId"]), CorpoDoCatalogo.Texto(corpo["queueId"]), citadaId, []);
    }

    private static async Task<JsonNode?> CorpoAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        using var leitor = new StreamReader(request.Body);
        var texto = await leitor.ReadToEndAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(texto) ? null : JsonNode.Parse(texto);
    }
}
