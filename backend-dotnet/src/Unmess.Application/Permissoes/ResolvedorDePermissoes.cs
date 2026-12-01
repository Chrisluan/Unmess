using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Domain.Usuarios;

namespace Unmess.Application.Permissoes;

public sealed record ExcecoesDeAcesso(
    [property: JsonPropertyName("allow")] IReadOnlyList<string> Permitir,
    [property: JsonPropertyName("deny")] IReadOnlyList<string> Negar)
{
    public static readonly ExcecoesDeAcesso Nenhuma = new([], []);
}

public sealed record CargoDoAcesso(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("isSystem")] bool Sistema,
    [property: JsonPropertyName("permissions")] IReadOnlyList<string> Permissoes);

public sealed record AcessoResolvido(
    [property: JsonPropertyName("permissions")] IReadOnlyList<string> Permissoes,
    [property: JsonPropertyName("scopes")] IReadOnlyDictionary<string, EscopoResolvido> Escopos,
    [property: JsonPropertyName("role")] CargoDoAcesso? Cargo,
    [property: JsonPropertyName("exceptions")] ExcecoesDeAcesso Excecoes,
    [property: JsonPropertyName("scopeExceptions")] IReadOnlyDictionary<string, ExcecaoDeEscopo> ExcecoesDeEscopo,
    [property: JsonPropertyName("isSuper")] bool EhSuper)
{
    public static AcessoResolvido Nenhum() =>
        new([], EscoposDeAcesso.Vazios(), null, ExcecoesDeAcesso.Nenhuma, new Dictionary<string, ExcecaoDeEscopo>(), false);

    public static AcessoResolvido DoSuper() =>
        new(CatalogoDePermissoes.Todas, EscoposDeAcesso.Resolver(true, new Dictionary<string, EscopoDoCargo>(), new Dictionary<string, ExcecaoDeEscopo>()),
            null, ExcecoesDeAcesso.Nenhuma, new Dictionary<string, ExcecaoDeEscopo>(), true);
}

public static class RegrasDeAcesso
{
    public static bool EhAdministrador(Cargo cargo) =>
        cargo.Sistema && cargo.Slug == CatalogoDePermissoes.SlugDoAdministrador;

    public static IReadOnlyList<string> PermissoesDoCargo(Cargo? cargo)
    {
        if (cargo is null)
        {
            return [];
        }
        if (EhAdministrador(cargo))
        {
            return CatalogoDePermissoes.Todas;
        }

        try
        {
            using var documento = JsonDocument.Parse(string.IsNullOrWhiteSpace(cargo.Permissoes) ? "[]" : cargo.Permissoes);
            return CatalogoDePermissoes.Sanitizar(documento.RootElement.Clone());
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static IReadOnlyDictionary<string, EscopoDoCargo> EscoposDoCargo(Cargo? cargo) =>
        cargo is not null && EhAdministrador(cargo)
            ? CatalogoDePermissoes.ChavesDeEscopo.ToDictionary(chave => chave, _ => new EscopoDoCargo { Todos = true, Ids = null })
            : EscoposDeAcesso.LerDoCargo(cargo?.Escopos);

    public static ExcecoesDeAcesso LerExcecoes(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return ExcecoesDeAcesso.Nenhuma;
        }

        try
        {
            using var documento = JsonDocument.Parse(json);
            var raiz = documento.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object)
            {
                return ExcecoesDeAcesso.Nenhuma;
            }
            return new ExcecoesDeAcesso(
                CatalogoDePermissoes.Sanitizar(Lista(raiz, "allow") ?? Lista(raiz, "add")),
                CatalogoDePermissoes.Sanitizar(Lista(raiz, "deny") ?? Lista(raiz, "remove")));
        }
        catch (JsonException)
        {
            return ExcecoesDeAcesso.Nenhuma;
        }
    }

    public static string? GravarExcecoes(ExcecoesDeAcesso excecoes)
    {
        var permitir = CatalogoDePermissoes.Sanitizar(excecoes.Permitir);
        var negar = CatalogoDePermissoes.Sanitizar(excecoes.Negar);
        return permitir.Count == 0 && negar.Count == 0 ? null : JsonSerializer.Serialize(new { allow = permitir, deny = negar });
    }

    public static IReadOnlyList<string> AplicarExcecoes(IReadOnlyList<string> doCargo, ExcecoesDeAcesso excecoes)
    {
        var resultado = CatalogoDePermissoes.ComDependencias(doCargo.Concat(excecoes.Permitir));
        foreach (var negada in excecoes.Negar)
        {
            resultado = CatalogoDePermissoes.SemDependentes(resultado, negada);
        }
        return resultado;
    }

    public static AcessoResolvido Resolver(Usuario usuario)
    {
        if (string.Equals(usuario.Perfil, PerfilConversor.Super, StringComparison.OrdinalIgnoreCase))
        {
            return AcessoResolvido.DoSuper();
        }

        var doCargo = PermissoesDoCargo(usuario.Cargo);
        var excecoes = LerExcecoes(usuario.ExcecoesDeAcesso);
        var excecoesDeEscopo = EscoposDeAcesso.LerExcecoes(usuario.ExcecoesDeEscopo);
        return new AcessoResolvido(
            AplicarExcecoes(doCargo, excecoes),
            EscoposDeAcesso.Resolver(false, EscoposDoCargo(usuario.Cargo), excecoesDeEscopo),
            usuario.Cargo is { } cargo ? new CargoDoAcesso(cargo.Id, cargo.Nome, cargo.Sistema, doCargo) : null,
            excecoes,
            excecoesDeEscopo,
            false);
    }

    private static List<string?>? Lista(JsonElement raiz, string nome) =>
        raiz.TryGetProperty(nome, out var lista) && lista.ValueKind == JsonValueKind.Array
            ? lista.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()).ToList()
            : null;
}

public sealed class ResolvedorDePermissoes(IUnmessDbContext db)
{
    private readonly Dictionary<int, AcessoResolvido> _cache = [];

    public async Task<AcessoResolvido> ResolverAsync(int usuarioId, CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(usuarioId, out var guardado))
        {
            return guardado;
        }

        var usuario = await db.Usuarios.AsNoTracking()
            .Include(item => item.Cargo)
            .FirstOrDefaultAsync(item => item.Id == usuarioId, cancellationToken);
        var acesso = usuario is null ? AcessoResolvido.Nenhum() : RegrasDeAcesso.Resolver(usuario);
        _cache[usuarioId] = acesso;
        return acesso;
    }

    public void Esquecer(int usuarioId) => _cache.Remove(usuarioId);

    public async Task<bool> PossuiAsync(int usuarioId, string permissao, CancellationToken cancellationToken) =>
        (await ResolverAsync(usuarioId, cancellationToken)).Permissoes.Contains(permissao);
}
