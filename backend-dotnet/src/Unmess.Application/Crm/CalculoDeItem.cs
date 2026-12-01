using System.Text.Json;

namespace Unmess.Application.Crm;

public sealed record AcabamentoCalculado(string Nome, string Base, double Quantidade, double Total, double Custo);

public sealed record ResultadoDoCalculo(
    double MedidaUnitaria,
    double MedidaCobrada,
    double MedidaTotal,
    bool AplicouMinimo,
    double Materiais,
    IReadOnlyList<AcabamentoCalculado> Acabamentos,
    double Total,
    double? Custo,
    double? Margem);

public static class CalculoDeItem
{
    private static double Numero(JsonElement? valor, double padrao = 0)
    {
        if (valor is not { } elemento) return padrao;
        var numero = elemento.ValueKind switch
        {
            JsonValueKind.Number => elemento.GetDouble(),
            JsonValueKind.String when double.TryParse(elemento.GetString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var n) => n,
            JsonValueKind.String when string.IsNullOrWhiteSpace(elemento.GetString()) => 0,
            JsonValueKind.Null => 0,
            _ => double.NaN
        };
        return double.IsFinite(numero) && numero >= 0 ? numero : padrao;
    }

    private static double Numero(double? valor, double padrao = 0) =>
        valor is { } numero && double.IsFinite(numero) && numero >= 0 ? numero : padrao;

    private static double Arredondar(double valor, int casas = 2) => Math.Round(valor, casas, MidpointRounding.AwayFromZero);

    public static ResultadoDoCalculo Calcular(
        double? quantidade, double? largura, double? altura, double? precoUnitario, double? desconto,
        string? modoDeCobranca, double? medidaMinima, double? custoUnitario, JsonElement? acabamentos)
    {
        var modo = string.IsNullOrEmpty(modoDeCobranca) ? "unit" : modoDeCobranca;
        var pecas = Numero(quantidade, 1);
        var preco = Numero(precoUnitario);
        var abatimento = Numero(desconto);
        var minimo = Numero(medidaMinima);
        var l = Numero(largura);
        var a = Numero(altura);

        var medidaUnitaria = modo switch
        {
            "area" => Arredondar(l * a, 3),
            "linear" => Arredondar(l, 3),
            _ => 1
        };
        var aplicouMinimo = modo != "unit" && minimo > 0 && medidaUnitaria > 0 && medidaUnitaria < minimo;
        var medidaCobrada = aplicouMinimo ? minimo : medidaUnitaria;
        var medidaTotal = Arredondar(medidaCobrada * pecas, 3);
        var materiais = Arredondar(modo == "unit" ? pecas * preco : medidaTotal * preco);

        double PorPeca(string baseDoCalculo) => baseDoCalculo switch
        {
            "area" => l * a,
            "perimetro" => 2 * (l + a),
            "linear" => l,
            _ => 1
        };

        var calculados = new List<AcabamentoCalculado>();
        if (acabamentos is { ValueKind: JsonValueKind.Array } lista)
        {
            foreach (var item in lista.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("name", out var nome) || nome.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(nome.GetString()))
                {
                    continue;
                }
                var baseDoCalculo = item.TryGetProperty("base", out var b) && b.ValueKind == JsonValueKind.String ? b.GetString()! : string.Empty;
                var fixo = baseDoCalculo == "fixo";
                var quantidadeDoAcabamento = fixo ? 1 : Arredondar(PorPeca(baseDoCalculo) * pecas, 3);
                JsonElement? Campo(string chave) => item.TryGetProperty(chave, out var valor) ? valor : null;
                double Cobrar(string unitario, string piso) =>
                    fixo ? Numero(Campo(unitario)) : Math.Max(Numero(Campo(piso)), quantidadeDoAcabamento * Numero(Campo(unitario)));
                calculados.Add(new AcabamentoCalculado(nome.GetString()!, baseDoCalculo, quantidadeDoAcabamento,
                    Arredondar(Cobrar("price", "minPrice")), Arredondar(Cobrar("cost", "minCost"))));
            }
        }

        var total = Arredondar(Math.Max(0, materiais + calculados.Sum(item => item.Total) - abatimento));
        var consumo = modo == "unit" ? pecas : medidaUnitaria * pecas;
        double? custo = custoUnitario is null ? null : Arredondar(consumo * Numero(custoUnitario) + calculados.Sum(item => item.Custo));
        double? margem = custo is null || total <= 0 ? null : Arredondar((total - custo.Value) / total * 100, 1);
        return new ResultadoDoCalculo(medidaUnitaria, medidaCobrada, medidaTotal, aplicouMinimo, materiais, calculados, total, custo, margem);
    }

    public static double Total(Domain.Crm.ItemDoNegocio item) =>
        Calcular((double)item.Quantidade, (double)item.Largura, (double)item.Altura, (double)item.PrecoUnitario, (double)item.Desconto,
            item.ModoDeCobranca, (double)item.MedidaMinima, (double?)item.CustoUnitario, Json(item.Acabamentos)).Total;

    public static JsonElement? Json(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        try
        {
            using var documento = JsonDocument.Parse(texto);
            return documento.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
