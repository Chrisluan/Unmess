using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Unmess.Application.Common;

namespace Unmess.Application.Produtos;

public static class CorpoDoCatalogo
{
    public static bool Tem(JsonObject corpo, string campo) => corpo.ContainsKey(campo);

    public static double Numero(JsonNode? valor) => valor switch
    {
        null => 0,
        JsonValue v when v.GetValueKind() == JsonValueKind.Number => double.Parse(v.ToJsonString(), CultureInfo.InvariantCulture),
        JsonValue v when v.GetValueKind() == JsonValueKind.True => 1,
        JsonValue v when v.GetValueKind() == JsonValueKind.False => 0,
        JsonValue v when v.GetValueKind() == JsonValueKind.String => DeTexto(v.GetValue<string>()),
        _ => double.NaN
    };

    private static double DeTexto(string texto)
    {
        var limpo = texto.Trim();
        if (limpo.Length == 0) return 0;
        return double.TryParse(limpo, NumberStyles.Float, CultureInfo.InvariantCulture, out var numero) ? numero : double.NaN;
    }

    public static bool Verdadeiro(JsonNode? valor) => valor switch
    {
        null => false,
        JsonValue v when v.GetValueKind() == JsonValueKind.True => true,
        JsonValue v when v.GetValueKind() == JsonValueKind.False => false,
        JsonValue v when v.GetValueKind() == JsonValueKind.Number => Numero(v) is var n && n != 0 && !double.IsNaN(n),
        JsonValue v when v.GetValueKind() == JsonValueKind.String => v.GetValue<string>().Length > 0,
        _ => true
    };

    public static string? Texto(JsonNode? valor) => valor switch
    {
        null => null,
        JsonValue v when v.GetValueKind() == JsonValueKind.String => v.GetValue<string>(),
        var outro => outro.ToJsonString()
    };

    public static void ValidarTexto(JsonObject dados, string campo, bool obrigatorio = false, int? minimo = null, int? maximo = null, bool aparar = false)
    {
        if (!dados.TryGetPropertyValue(campo, out var valor) || valor is null)
        {
            if (obrigatorio) throw new AppException($"{campo} is a required field");
            return;
        }
        var texto = Texto(valor) ?? string.Empty;
        if (aparar) texto = texto.Trim();
        if (obrigatorio && texto.Length == 0) throw new AppException($"{campo} is a required field");
        if (minimo is { } min && texto.Length < min) throw new AppException($"{campo} must be at least {min} characters");
        if (maximo is { } max && texto.Length > max) throw new AppException($"{campo} must be at most {max} characters");
    }

    public static void ValidarNumero(JsonObject dados, string campo, double? minimo = null, double? maximo = null)
    {
        if (!dados.TryGetPropertyValue(campo, out var valor)) return;
        var numero = valor switch
        {
            JsonValue v when v.GetValueKind() == JsonValueKind.Number => Numero(v),
            JsonValue v when v.GetValueKind() == JsonValueKind.String && v.GetValue<string>().Trim() is { Length: > 0 } t
                && double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) => n,
            _ => double.NaN
        };
        if (double.IsNaN(numero))
        {
            var final = valor is null ? "null" : "NaN";
            var cru = valor is null ? null : valor.ToJsonString();
            throw new AppException($"{campo} must be a `number` type, but the final value was: `{final}`" + (cru is null ? "" : $" (cast from the value `{cru}`)") + ".");
        }
        if (minimo is { } min && numero < min) throw new AppException($"{campo} must be greater than or equal to {Formatar(min)}");
        if (maximo is { } max && numero > max) throw new AppException($"{campo} must be less than or equal to {Formatar(max)}");
    }

    public static void ValidarOpcao(JsonObject dados, string campo, IReadOnlyList<string> opcoes)
    {
        if (!dados.TryGetPropertyValue(campo, out var valor) || valor is null) return;
        if (!opcoes.Contains(Texto(valor))) throw new AppException($"{campo} must be one of the following values: {string.Join(", ", opcoes)}");
    }

    public static JsonObject Escolher(JsonObject corpo, IEnumerable<string> campos)
    {
        var saida = new JsonObject();
        foreach (var campo in campos)
        {
            if (corpo.TryGetPropertyValue(campo, out var valor)) saida[campo] = valor?.DeepClone();
        }
        return saida;
    }

    public static JsonObject Juntar(JsonObject baseDosDados, JsonObject por)
    {
        var saida = (JsonObject)baseDosDados.DeepClone();
        foreach (var (campo, valor) in por) saida[campo] = valor?.DeepClone();
        return saida;
    }

    public static JsonNode Valor(decimal valor) => JsonValue.Create((double)valor);

    public static JsonNode? Valor(decimal? valor) => valor is { } v ? JsonValue.Create((double)v) : null;

    private static string Formatar(double numero) => numero.ToString(CultureInfo.InvariantCulture);
}
