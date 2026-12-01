using System.Globalization;
using System.Text.Json;
using Unmess.Application.Common;

namespace Unmess.Application.Configuracoes;

public sealed record DefinicaoDeConfiguracao(
    string Tipo,
    string Padrao,
    int? Minimo = null,
    int? Maximo = null,
    int? TamanhoMaximo = null,
    IReadOnlyList<string>? Opcoes = null);

public static class CatalogoDeConfiguracoes
{
    public const string Booleano = "booleano";
    public const string Inteiro = "inteiro";
    public const string Texto = "texto";
    public const string Segredo = "segredo";
    public const string Opcao = "opcao";

    public const string ErroDesconhecida = "ERR_CONFIGURACAO_DESCONHECIDA";
    public const string ErroValorInvalido = "ERR_CONFIGURACAO_VALOR_INVALIDO";
    public const string ErroSomenteServidor = "ERR_CONFIGURACAO_SOMENTE_SERVIDOR";

    public static readonly IReadOnlyDictionary<string, DefinicaoDeConfiguracao> Todas = new Dictionary<string, DefinicaoDeConfiguracao>
    {
        ["autoAssignTickets"] = new(Booleano, "disabled"),
        ["requireClosingStatus"] = new(Booleano, "disabled"),
        ["allowAgentSeeAllTickets"] = new(Booleano, "disabled"),
        ["autoCloseInactiveHours"] = new(Inteiro, "0", 0, 8760),
        ["reopenTicketWindowHours"] = new(Inteiro, "2", 0, 8760),
        ["signMessages"] = new(Booleano, "enabled"),
        ["notificationSound"] = new(Booleano, "enabled"),
        ["transferMessageEnabled"] = new(Booleano, "disabled"),
        ["transferMessage"] = new(Texto, string.Empty, TamanhoMaximo: 4000),
        ["outOfHoursMessageEnabled"] = new(Booleano, "disabled"),
        ["outOfHoursMessage"] = new(Texto, string.Empty, TamanhoMaximo: 4000),
        ["validadePropostaDias"] = new(Inteiro, "15", 0, 365),
        ["precoModo"] = new(Opcao, "markup", Opcoes: ["markup", "lucro"]),
        ["precoPercentual"] = new(Inteiro, "100", 0, 1000),
        ["margemMinima"] = new(Inteiro, "0", 0, 99),
        ["userApiToken"] = new(Segredo, string.Empty)
    };

    public static DefinicaoDeConfiguracao Definicao(string chave) =>
        Todas.GetValueOrDefault(chave) ?? throw new AppException(ErroDesconhecida);

    public static string Padrao(string chave) => Todas.GetValueOrDefault(chave)?.Padrao ?? string.Empty;

    public static string Normalizar(string chave, JsonElement valor)
    {
        var definicao = Definicao(chave);
        switch (definicao.Tipo)
        {
            case Booleano:
                if (valor.ValueKind == JsonValueKind.True || TextoDe(valor) is "true" or "enabled") return "enabled";
                if (valor.ValueKind == JsonValueKind.False || TextoDe(valor) is "false" or "disabled") return "disabled";
                throw new AppException(ErroValorInvalido);
            case Inteiro:
            {
                var texto = (TextoDe(valor) ?? string.Empty).Trim();
                var numero = texto.Length == 0 ? double.Parse(definicao.Padrao, CultureInfo.InvariantCulture) : ParaNumero(texto);
                if (double.IsNaN(numero) || numero != Math.Floor(numero) || double.IsInfinity(numero)
                    || numero < definicao.Minimo || numero > definicao.Maximo)
                {
                    throw new AppException(ErroValorInvalido);
                }
                return ((long)numero).ToString(CultureInfo.InvariantCulture);
            }
            case Texto:
            {
                var texto = TextoDe(valor) ?? string.Empty;
                if (definicao.TamanhoMaximo is { } maximo && texto.Length > maximo)
                {
                    throw new AppException(ErroValorInvalido);
                }
                return texto;
            }
            case Opcao:
            {
                var texto = (TextoDe(valor) ?? string.Empty).Trim();
                return definicao.Opcoes?.Contains(texto) == true ? texto : throw new AppException(ErroValorInvalido);
            }
            default:
                throw new AppException(ErroSomenteServidor);
        }
    }

    private static string? TextoDe(JsonElement valor) => valor.ValueKind switch
    {
        JsonValueKind.String => valor.GetString(),
        JsonValueKind.Number => valor.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        _ => valor.GetRawText()
    };

    private static double ParaNumero(string texto) =>
        double.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out var numero) ? numero : double.NaN;
}
