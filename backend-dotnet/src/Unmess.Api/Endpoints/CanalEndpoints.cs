using Unmess.Api.Authentication;
using Unmess.Application.Canais;
using Unmess.Application.Conexoes;

namespace Unmess.Api.Endpoints;

public static class CanalEndpoints
{
    public static IEndpointRouteBuilder MapCanalEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var oficiais = endpoints.MapGroup("/channels/cloud").RequireAuthorization();

        oficiais.MapPost("/", async (DadosDaConexaoOficial dados, ConexaoService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.CriarOficialAsync(dados, cancellationToken)))
            .RequireCompanyPermission("connections:create");

        oficiais.MapPut("/{whatsappId:int}", async (int whatsappId, DadosDaConexaoOficial dados, ConexaoService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.AtualizarCredenciaisAsync(whatsappId, dados, cancellationToken)))
            .RequireCompanyPermission("connections:edit");

        endpoints.MapGet("/whatsapp/{whatsappId:int}/templates", async (int whatsappId, ModeloDeMensagemService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.ListarAsync(whatsappId, cancellationToken)))
            .RequireAuthorization()
            .RequireCompanyPermission("tickets:view");

        endpoints.MapGet("/tickets/{ticketId:int}/window", async (int ticketId, JanelaDeAtendimento servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.ObterAsync(ticketId, cancellationToken)))
            .RequireAuthorization()
            .RequireCompanyPermission("tickets:view");

        endpoints.MapPost("/messages/{ticketId:int}/template", async (int ticketId, DadosDoEnvioDeModelo dados, ModeloDeMensagemService servico, CancellationToken cancellationToken) =>
            {
                await servico.EnviarAsync(ticketId, dados, cancellationToken);
                return Results.Ok();
            })
            .RequireAuthorization()
            .RequireCompanyPermission("tickets:edit");

        return endpoints;
    }
}
