using Unmess.Application.Common;
using Unmess.Application.Modulos;
using Unmess.Application.Permissoes;
using Unmess.Application.Usuarios;
using Unmess.Domain.Usuarios;

namespace Unmess.Api.Authentication;

public sealed record PermissaoExigida(string Permissao);

public static class AccessFilters
{
    public static void AuditarPermissoes(IEnumerable<EndpointDataSource> fontes)
    {
        var desconhecidas = fontes.SelectMany(fonte => fonte.Endpoints)
            .SelectMany(endpoint => endpoint.Metadata.GetOrderedMetadata<PermissaoExigida>()
                .Select(exigida => (Rota: endpoint.DisplayName, exigida.Permissao)))
            .Where(item => !CatalogoDePermissoes.Existe(item.Permissao))
            .ToList();
        if (desconhecidas.Count > 0)
        {
            throw new InvalidOperationException(
                "Permissões fora do catálogo: " + string.Join("; ", desconhecidas.Select(item => $"{item.Permissao} em {item.Rota}")));
        }
    }

    public static TBuilder RequireCompany<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.RequestServices.GetRequiredService<IUsuarioAtual>().EmpresaIdObrigatoria();
            return await next(context);
        });

    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, string permission) where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new PermissaoExigida(permission)).AddEndpointFilter(async (context, next) =>
        {
            var services = context.HttpContext.RequestServices;
            var usuario = services.GetRequiredService<IUsuarioAtual>().Exigir();
            if (!await services.GetRequiredService<ResolvedorDePermissoes>().PossuiAsync(usuario.Id, permission, context.HttpContext.RequestAborted))
            {
                throw AppException.Forbidden();
            }
            return await next(context);
        });

    public static TBuilder RequireSuper<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            if (context.HttpContext.RequestServices.GetRequiredService<IUsuarioAtual>().Exigir().Perfil != Perfil.Super)
            {
                throw AppException.Forbidden();
            }
            return await next(context);
        });

    public static TBuilder RequireAdmin<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            if (context.HttpContext.RequestServices.GetRequiredService<IUsuarioAtual>().Exigir().Perfil == Perfil.Usuario)
            {
                throw AppException.Forbidden();
            }
            return await next(context);
        });

    public static TBuilder RequireModule<TBuilder>(this TBuilder builder, string module) where TBuilder : IEndpointConventionBuilder =>
        builder.RequireCompany().AddEndpointFilter(async (context, next) =>
        {
            await context.HttpContext.RequestServices.GetRequiredService<ModuloService>().ExigirAsync(module, context.HttpContext.RequestAborted);
            return await next(context);
        });

    public static TBuilder RequireCompanyPermission<TBuilder>(this TBuilder builder, string permission) where TBuilder : IEndpointConventionBuilder =>
        builder.RequireCompany().RequirePermission(permission);
}
