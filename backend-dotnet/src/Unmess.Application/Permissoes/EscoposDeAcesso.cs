using System.Text.Json;
using System.Text.Json.Serialization;

namespace Unmess.Application.Permissoes;

public sealed record EscopoDoCargo
{
    [JsonPropertyName("todos")] public bool Todos { get; init; }
    [JsonPropertyName("ids")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<int>? Ids { get; init; } = [];
}

public sealed record ExcecaoDeEscopo
{
    [JsonPropertyName("allow")] public IReadOnlyList<int> Permitir { get; init; } = [];
    [JsonPropertyName("deny")] public IReadOnlyList<int> Negar { get; init; } = [];
}

public static class EscoposDeAcesso
{
    public static IReadOnlyDictionary<string, EscopoDoCargo> LerDoCargo(string? json) =>
        LerPorDimensao(json, item => new EscopoDoCargo
        {
            Todos = item.TryGetProperty("todos", out var todos) && todos.ValueKind == JsonValueKind.True,
            Ids = Ids(item, "ids")
        });

    public static IReadOnlyDictionary<string, EscopoDoCargo> LerDoCargo(JsonElement? valor) =>
        LerDoCargo(Texto(valor));

    public static IReadOnlyDictionary<string, ExcecaoDeEscopo> LerExcecoes(string? json) =>
        LerPorDimensao(json, item => new ExcecaoDeEscopo { Permitir = Ids(item, "allow"), Negar = Ids(item, "deny") });

    public static IReadOnlyDictionary<string, ExcecaoDeEscopo> LerExcecoes(JsonElement? valor) =>
        LerExcecoes(Texto(valor));

    public static string? GravarDoCargo(IReadOnlyDictionary<string, EscopoDoCargo> escopos)
    {
        var saida = new Dictionary<string, object>();
        foreach (var chave in CatalogoDePermissoes.ChavesDeEscopo)
        {
            if (!escopos.TryGetValue(chave, out var item))
            {
                continue;
            }
            if (item.Todos)
            {
                saida[chave] = new { todos = true };
            }
            else if (item.Ids is { Count: > 0 })
            {
                saida[chave] = new { ids = item.Ids };
            }
        }
        return saida.Count == 0 ? null : JsonSerializer.Serialize(saida);
    }

    public static string? GravarExcecoes(IReadOnlyDictionary<string, ExcecaoDeEscopo> excecoes)
    {
        var saida = new Dictionary<string, Dictionary<string, IReadOnlyList<int>>>();
        foreach (var chave in CatalogoDePermissoes.ChavesDeEscopo)
        {
            if (!excecoes.TryGetValue(chave, out var item))
            {
                continue;
            }
            var valor = new Dictionary<string, IReadOnlyList<int>>();
            if (item.Permitir.Count > 0) valor["allow"] = item.Permitir;
            if (item.Negar.Count > 0) valor["deny"] = item.Negar;
            if (valor.Count > 0) saida[chave] = valor;
        }
        return saida.Count == 0 ? null : JsonSerializer.Serialize(saida);
    }

    public static EscopoResolvido ResolverDimensao(EscopoDoCargo? doCargo, ExcecaoDeEscopo? excecao)
    {
        var negar = excecao?.Negar ?? [];
        if (doCargo?.Todos == true)
        {
            return new EscopoResolvido(true, [], negar);
        }

        var ids = new SortedSet<int>(doCargo?.Ids ?? []);
        ids.UnionWith(excecao?.Permitir ?? []);
        ids.ExceptWith(negar);
        return new EscopoResolvido(false, ids.ToList(), negar);
    }

    public static IReadOnlyDictionary<string, EscopoResolvido> Resolver(
        bool ehSuper,
        IReadOnlyDictionary<string, EscopoDoCargo> doCargo,
        IReadOnlyDictionary<string, ExcecaoDeEscopo> excecoes) =>
        CatalogoDePermissoes.ChavesDeEscopo.ToDictionary(
            chave => chave,
            chave => ehSuper ? EscopoResolvido.Total : ResolverDimensao(doCargo.GetValueOrDefault(chave), excecoes.GetValueOrDefault(chave)));

    public static IReadOnlyDictionary<string, EscopoResolvido> Vazios() =>
        CatalogoDePermissoes.ChavesDeEscopo.ToDictionary(chave => chave, _ => EscopoResolvido.Nenhum);

    private static IReadOnlyDictionary<string, T> LerPorDimensao<T>(string? json, Func<JsonElement, T> ler)
    {
        var saida = new Dictionary<string, T>();
        if (string.IsNullOrWhiteSpace(json))
        {
            return saida;
        }

        try
        {
            using var documento = JsonDocument.Parse(json);
            if (documento.RootElement.ValueKind != JsonValueKind.Object)
            {
                return saida;
            }
            foreach (var chave in CatalogoDePermissoes.ChavesDeEscopo)
            {
                if (documento.RootElement.TryGetProperty(chave, out var item) && item.ValueKind == JsonValueKind.Object)
                {
                    saida[chave] = ler(item);
                }
            }
        }
        catch (JsonException)
        {
        }
        return saida;
    }

    private static IReadOnlyList<int> Ids(JsonElement objeto, string nome)
    {
        if (!objeto.TryGetProperty(nome, out var lista) || lista.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var saida = new SortedSet<int>();
        foreach (var item in lista.EnumerateArray())
        {
            var valor = item.ValueKind switch
            {
                JsonValueKind.Number when item.TryGetInt32(out var n) => n,
                JsonValueKind.String when int.TryParse(item.GetString(), out var n) => n,
                _ => 0
            };
            if (valor > 0)
            {
                saida.Add(valor);
            }
        }
        return saida.ToList();
    }

    private static string? Texto(JsonElement? valor) =>
        valor is { ValueKind: JsonValueKind.Object } objeto ? objeto.GetRawText() : null;
}
