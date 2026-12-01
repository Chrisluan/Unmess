using Unmess.Api.Authentication;
using Unmess.Application.Modulos;
using Unmess.Application.Veiculos;

namespace Unmess.Api.Endpoints;

public static class VeiculoEndpoints
{
    public static IEndpointRouteBuilder MapVeiculoEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var veiculos = endpoints.MapGroup("/vehicles").RequireAuthorization().RequireModule(CatalogoDeModulos.Veiculos);

        veiculos.MapGet("/", async (string? searchParam, string? status, string? pageNumber, VeiculoService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.ListarAsync(searchParam, status, pageNumber, cancellationToken)))
            .RequirePermission("vehicles:view");

        veiculos.MapGet("/{vehicleId:int}", async (int vehicleId, VeiculoService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.MostrarAsync(vehicleId, cancellationToken)))
            .RequirePermission("vehicles:view");

        veiculos.MapPost("/", async (DadosDoVeiculo dados, VeiculoService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.CriarAsync(dados, cancellationToken)))
            .RequirePermission("vehicles:manage");

        veiculos.MapPut("/{vehicleId:int}", async (int vehicleId, DadosDoVeiculo dados, VeiculoService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.AtualizarAsync(vehicleId, dados, cancellationToken)))
            .RequirePermission("vehicles:manage");

        veiculos.MapDelete("/{vehicleId:int}", async (int vehicleId, VeiculoService servico, CancellationToken cancellationToken) =>
            {
                await servico.RemoverAsync(vehicleId, cancellationToken);
                return Results.Ok();
            })
            .RequirePermission("vehicles:manage");

        var interesses = endpoints.MapGroup("/vehicle-interests").RequireAuthorization().RequireModule(CatalogoDeModulos.Veiculos);

        interesses.MapGet("/", async (int? contactId, int? vehicleId, VeiculoService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.InteressesAsync(contactId, vehicleId, cancellationToken)))
            .RequirePermission("vehicles:view");

        interesses.MapPost("/", async (DadosDoInteresse dados, VeiculoService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.RegistrarInteresseAsync(dados, cancellationToken)))
            .RequirePermission("vehicles:interest");

        interesses.MapDelete("/{interestId:int}", async (int interestId, VeiculoService servico, CancellationToken cancellationToken) =>
            {
                await servico.RemoverInteresseAsync(interestId, cancellationToken);
                return Results.Ok();
            })
            .RequirePermission("vehicles:interest");

        return endpoints;
    }
}
