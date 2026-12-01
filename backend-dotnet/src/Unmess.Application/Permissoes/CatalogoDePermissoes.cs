using System.Text.Json;

namespace Unmess.Application.Permissoes;

public sealed record AcaoDoCatalogo(string Modulo, string Acao, string Nivel, IReadOnlyList<string> Requer);

public sealed record ModeloDeCargo(string Slug, string Nome, string Descricao, IReadOnlyList<string> Permissoes);

public static class CatalogoDePermissoes
{
    public const string Recurso = "Unmess.Application.Permissoes.catalogo-de-permissoes.json";
    public static readonly IReadOnlyList<string> Niveis = ["ver", "operar", "gerenciar"];

    private static readonly JsonDocument Documento = Carregar();

    public static JsonElement Modulos => Documento.RootElement.GetProperty("modules");

    public static JsonElement DimensoesDeEscopo => Documento.RootElement.GetProperty("scopes");

    public static string SlugDoAdministrador => Documento.RootElement.GetProperty("adminSlug").GetString()!;

    public static readonly IReadOnlyList<string> Todas =
        Documento.RootElement.GetProperty("all").EnumerateArray().Select(item => item.GetString()!).ToList();

    public static readonly IReadOnlyList<string> ChavesDeEscopo =
        DimensoesDeEscopo.EnumerateObject().Select(item => item.Name).ToList();

    public static readonly IReadOnlyList<ModeloDeCargo> Modelos =
        Documento.RootElement.GetProperty("templates").EnumerateArray()
            .Select(item => new ModeloDeCargo(
                item.GetProperty("slug").GetString()!,
                item.GetProperty("nome").GetString()!,
                item.GetProperty("descricao").GetString()!,
                item.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()!).ToList()))
            .ToList();

    private static readonly Dictionary<string, int> Posicao = Todas.Select((permissao, indice) => (permissao, indice)).ToDictionary(par => par.permissao, par => par.indice);

    private static readonly Dictionary<string, AcaoDoCatalogo> Indice = MontarIndice();

    private static readonly Dictionary<string, string> Renomeadas =
        Documento.RootElement.GetProperty("renamed").EnumerateObject().ToDictionary(item => item.Name, item => item.Value.GetString()!);

    public static bool Existe(string permissao) => Posicao.ContainsKey(permissao);

    public static AcaoDoCatalogo? Acao(string permissao) => Indice.GetValueOrDefault(permissao);

    public static string Normalizar(string permissao) => Renomeadas.GetValueOrDefault(permissao, permissao);

    public static IReadOnlyList<string> Ordenar(IEnumerable<string> permissoes) =>
        permissoes.Distinct().OrderBy(permissao => Posicao.GetValueOrDefault(permissao, int.MaxValue)).ToList();

    public static IReadOnlyList<string> Sanitizar(IEnumerable<string?>? permissoes) =>
        permissoes is null
            ? []
            : Ordenar(permissoes.Where(item => item is not null).Select(item => Normalizar(item!.Trim())).Where(Existe));

    public static IReadOnlyList<string> Sanitizar(JsonElement? lista) =>
        lista is { ValueKind: JsonValueKind.Array } valor
            ? Sanitizar(valor.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()))
            : [];

    public static IReadOnlyList<string> ComDependencias(IEnumerable<string> permissoes)
    {
        var resultado = new HashSet<string>();
        void Incluir(string permissao)
        {
            if (!Existe(permissao) || !resultado.Add(permissao))
            {
                return;
            }
            foreach (var dependencia in Indice[permissao].Requer)
            {
                Incluir(dependencia);
            }
        }

        foreach (var permissao in permissoes)
        {
            Incluir(Normalizar(permissao));
        }
        return Ordenar(resultado);
    }

    public static IReadOnlyList<string> SemDependentes(IEnumerable<string> permissoes, string removida)
    {
        var restantes = new HashSet<string>(permissoes.Where(permissao => permissao != removida));
        var mudou = true;
        while (mudou)
        {
            mudou = false;
            foreach (var permissao in restantes.ToList())
            {
                if (Indice.TryGetValue(permissao, out var acao) && acao.Requer.Any(dependencia => !restantes.Contains(dependencia)))
                {
                    restantes.Remove(permissao);
                    mudou = true;
                }
            }
        }
        return Ordenar(restantes);
    }

    private static JsonDocument Carregar()
    {
        using var fluxo = typeof(CatalogoDePermissoes).Assembly.GetManifestResourceStream(Recurso)
            ?? throw new InvalidOperationException($"Recurso {Recurso} não encontrado.");
        return JsonDocument.Parse(fluxo);
    }

    private static Dictionary<string, AcaoDoCatalogo> MontarIndice()
    {
        var indice = new Dictionary<string, AcaoDoCatalogo>();
        foreach (var modulo in Modulos.EnumerateObject())
        {
            foreach (var acao in modulo.Value.GetProperty("acoes").EnumerateObject())
            {
                var requer = acao.Value.TryGetProperty("requer", out var lista)
                    ? lista.EnumerateArray().Select(item => item.GetString()!).ToList()
                    : [];
                indice[$"{modulo.Name}:{acao.Name}"] = new AcaoDoCatalogo(modulo.Name, acao.Name, acao.Value.GetProperty("nivel").GetString()!, requer);
            }
        }
        return indice;
    }
}
