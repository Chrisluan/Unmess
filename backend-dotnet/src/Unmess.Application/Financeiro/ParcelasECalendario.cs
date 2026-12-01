using System.Globalization;
using System.Text.Json.Nodes;
using Unmess.Application.Produtos;

namespace Unmess.Application.Financeiro;

public sealed record ParcelaCalculada(int Parcela, int Parcelas, string Vencimento, double Valor)
{
    public JsonObject Json() => new()
    {
        ["installment"] = Parcela, ["installments"] = Parcelas, ["dueDate"] = Vencimento, ["amount"] = Valor
    };
}

public static class Calendario
{
    public static TimeSpan Fuso { get; set; } = TimeSpan.FromHours(-3);

    public static DateOnly DiaLocal(DateTimeOffset momento) => DateOnly.FromDateTime(momento.ToOffset(Fuso).DateTime);

    public static DateOnly DiaUtc(DateTimeOffset momento) => DateOnly.FromDateTime(momento.UtcDateTime);

    public static string Texto(DateOnly dia) => dia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static DateOnly? Ler(string? texto) =>
        DateOnly.TryParseExact(texto?.Length >= 10 ? texto[..10] : texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia) ? dia : null;
}

public static class CalculoDeParcelas
{
    public static IReadOnlyList<ParcelaCalculada> Calcular(double total, IReadOnlyList<double>? prazos, IReadOnlyList<double>? percentuais, DateOnly base_)
    {
        var dias = prazos is { Count: > 0 } ? prazos : [0];
        var quantidade = dias.Count;
        var totalEmCentavos = Math.Round(total * 100, MidpointRounding.AwayFromZero);
        var usarPercentuais = percentuais is not null && percentuais.Count == quantidade;
        var parcelas = new List<ParcelaCalculada>();
        double distribuido = 0;

        for (var i = 0; i < quantidade; i++)
        {
            var ultima = i == quantidade - 1;
            var centavos = ultima
                ? totalEmCentavos - distribuido
                : Math.Round(usarPercentuais ? totalEmCentavos * (double.IsFinite(percentuais![i]) ? percentuais[i] : 0) / 100 : totalEmCentavos / quantidade, MidpointRounding.AwayFromZero);
            distribuido += centavos;
            var deslocamento = double.IsFinite(dias[i]) ? dias[i] : 0;
            parcelas.Add(new ParcelaCalculada(i + 1, quantidade, Calendario.Texto(base_.AddDays((int)deslocamento)), centavos / 100));
        }

        return parcelas;
    }

    public static IReadOnlyList<double>? Numeros(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonNode.Parse(json) is JsonArray lista ? lista.Select(CorpoDoCatalogo.Numero).ToList() : null;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }
}
