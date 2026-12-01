using Unmess.Api.Authentication;
using Unmess.Application.Permissoes;

namespace Unmess.Api.Endpoints;

public static class AcessoEndpoints
{
    public static IEndpointRouteBuilder MapAcessoEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var acesso = endpoints.MapGroup("/access").RequireAuthorization();

        acesso.MapGet("/me", async (AcessoService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.MeuAsync(cancellationToken)));

        acesso.MapGet("/catalog", () => Results.Ok(AcessoService.Catalogo()));

        acesso.MapGet("/roles", async (AcessoService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.ListarCargosAsync(cancellationToken)))
            .RequireCompanyPermission("roles:view");

        acesso.MapPost("/roles", async (DadosDoCargo dados, AcessoService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.CriarCargoAsync(dados, cancellationToken)))
            .RequireCompanyPermission("roles:manage");

        acesso.MapGet("/roles/{roleId:int}", async (int roleId, AcessoService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.MostrarCargoAsync(roleId, cancellationToken)))
            .RequireCompanyPermission("roles:view");

        acesso.MapPut("/roles/{roleId:int}", async (int roleId, DadosDoCargo dados, AcessoService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.AtualizarCargoAsync(roleId, dados, cancellationToken)))
            .RequireCompanyPermission("roles:manage");

        acesso.MapDelete("/roles/{roleId:int}", async (int roleId, AcessoService servico, CancellationToken cancellationToken) =>
            {
                await servico.RemoverCargoAsync(roleId, cancellationToken);
                return Results.Ok(new { message = "Cargo excluído." });
            })
            .RequireCompanyPermission("roles:manage");

        acesso.MapGet("/users/{userId:int}", async (int userId, AcessoService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.AcessoDoUsuarioAsync(userId, cancellationToken)))
            .RequireCompanyPermission("roles:view");

        acesso.MapPut("/users/{userId:int}", async (int userId, DadosDoAcessoDoUsuario dados, AcessoService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.DefinirAcessoDoUsuarioAsync(userId, dados, cancellationToken)))
            .RequireCompanyPermission("roles:assign");

        return endpoints;
    }
}
