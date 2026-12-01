using System.Text.Json;
using System.Text.Json.Serialization;

namespace Unmess.Application.Layouts;

public sealed record ItemDeLayout
{
    [JsonPropertyName("i")] public string Id { get; init; } = string.Empty;
    [JsonPropertyName("widget")] public string Widget { get; init; } = string.Empty;
    [JsonPropertyName("x")] public int X { get; init; }
    [JsonPropertyName("y")] public int Y { get; init; }
    [JsonPropertyName("w")] public int W { get; init; } = 4;
    [JsonPropertyName("h")] public int H { get; init; } = 3;
    [JsonPropertyName("settings")] public JsonElement? Configuracao { get; init; }

    public static ItemDeLayout Novo(string id, string widget, int x, int y, int w, int h, object? configuracao = null) => new()
    {
        Id = id,
        Widget = widget,
        X = x,
        Y = y,
        W = w,
        H = h,
        Configuracao = configuracao is null ? null : JsonSerializer.SerializeToElement(configuracao)
    };
}

public static class SlotsDeLayout
{
    public const string Painel = "dashboard";
    public const string LateralDoTicket = "ticket.lateral";

    public static readonly IReadOnlyList<string> Todos = [Painel, LateralDoTicket];

    public static bool Existe(string slot) => Todos.Contains(slot);
}

public static class LayoutsPadrao
{
    public static readonly IReadOnlyList<ItemDeLayout> Painel =
    [
        ItemDeLayout.Novo("resumo", "atendimento.resumo", 0, 0, 12, 2),
        ItemDeLayout.Novo("novos-por-dia", "nucleo.grafico", 0, 2, 8, 4,
            new { title = "Conversas novas por dia", metric = "tickets.novos", groupBy = "dia", period = "7d", chart = "bar" }),
        ItemDeLayout.Novo("primeira-resposta", "nucleo.indicador", 8, 2, 4, 2,
            new { title = "Primeira resposta (média)", metric = "atendimento.primeira-resposta", period = "7d" }),
        ItemDeLayout.Novo("recebidas", "nucleo.indicador", 8, 4, 4, 2,
            new { title = "Mensagens recebidas", metric = "mensagens.recebidas", period = "7d" }),
        ItemDeLayout.Novo("desempenho", "atendimento.desempenho", 0, 6, 12, 8)
    ];

    public static readonly IReadOnlyList<ItemDeLayout> LateralDoTicket =
    [
        ItemDeLayout.Novo("negocios", "atendimento.negocios", 0, 0, 1, 1),
        ItemDeLayout.Novo("etiquetas", "atendimento.etiquetas", 0, 1, 1, 1),
        ItemDeLayout.Novo("cliente", "clientes.ficha", 0, 2, 1, 1),
        ItemDeLayout.Novo("campos", "atendimento.campos-extras", 0, 3, 1, 1),
        ItemDeLayout.Novo("protocolo", "atendimento.protocolo", 0, 4, 1, 1)
    ];

    public static IReadOnlyList<ItemDeLayout> Do(string slot) => slot switch
    {
        SlotsDeLayout.Painel => Painel,
        SlotsDeLayout.LateralDoTicket => LateralDoTicket,
        _ => []
    };
}
