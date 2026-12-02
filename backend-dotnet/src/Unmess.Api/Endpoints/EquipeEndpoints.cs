using System.Text.Json.Nodes;
using Unmess.Api.Authentication;
using Unmess.Application.Equipe;

namespace Unmess.Api.Endpoints;

public static class EquipeEndpoints
{
    public static IEndpointRouteBuilder MapEquipeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var chat = endpoints.MapGroup("/team-chat").RequireAuthorization().RequireCompany();

        chat.MapGet("/channels", async (ChatDaEquipeService servico, CancellationToken ct) => Results.Ok(await servico.ListarCanaisAsync(ct)));
        chat.MapGet("/people", async (ChatDaEquipeService servico, CancellationToken ct) => Results.Ok(await servico.ListarPessoasAsync(ct)));
        chat.MapPost("/channels", async (JsonObject? corpo, ChatDaEquipeService servico, CancellationToken ct) =>
                Results.Json(await servico.CriarCanalAsync(corpo ?? [], ct), statusCode: StatusCodes.Status201Created))
            .RequireCompanyPermission("teamChat:manage");
        chat.MapPut("/channels/{channelId:int}", async (int channelId, JsonObject? corpo, ChatDaEquipeService servico, CancellationToken ct) =>
                Results.Ok(await servico.EditarCanalAsync(channelId, corpo ?? [], ct)))
            .RequireCompanyPermission("teamChat:manage");
        chat.MapDelete("/channels/{channelId:int}", async (int channelId, ChatDaEquipeService servico, CancellationToken ct) =>
            {
                await servico.ArquivarCanalAsync(channelId, ct);
                return Results.NoContent();
            })
            .RequireCompanyPermission("teamChat:manage");
        chat.MapPost("/direct/{userId}", async (string userId, ChatDaEquipeService servico, CancellationToken ct) =>
            Results.Ok(await servico.AbrirConversaAsync(userId, ct)));
        chat.MapGet("/channels/{channelId:int}/messages", async (int channelId, string? before, ChatDaEquipeService servico, CancellationToken ct) =>
            Results.Ok(await servico.ListarMensagensAsync(channelId, before, ct)));
        chat.MapPost("/channels/{channelId:int}/messages", async (int channelId, JsonObject? corpo, ChatDaEquipeService servico, CancellationToken ct) =>
            Results.Json(await servico.EnviarAsync(channelId, corpo ?? [], ct), statusCode: StatusCodes.Status201Created));
        chat.MapPost("/channels/{channelId:int}/read", async (int channelId, ChatDaEquipeService servico, CancellationToken ct) =>
            Results.Ok(await servico.MarcarLidoAsync(channelId, ct)));
        chat.MapPut("/messages/{messageId:int}", async (int messageId, JsonObject? corpo, ChatDaEquipeService servico, CancellationToken ct) =>
            Results.Ok(await servico.EditarMensagemAsync(messageId, corpo ?? [], ct)));
        chat.MapDelete("/messages/{messageId:int}", async (int messageId, ChatDaEquipeService servico, CancellationToken ct) =>
        {
            await servico.ApagarMensagemAsync(messageId, ct);
            return Results.NoContent();
        });

        return endpoints;
    }
}
