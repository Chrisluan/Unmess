using System.Globalization;
using System.Text.Json.Nodes;
using Unmess.Application.Common;
using Unmess.Application.Usuarios;

namespace Unmess.Application.Dashboard;

public sealed class DashboardService(IConsultasSql sql, IUsuarioAtual usuarioAtual, TimeProvider relogio)
{
    public const string ErroDeData = "ERR_INVALID_DATE";

    private static readonly TimeSpan Fuso = TimeSpan.FromHours(-3);

    public async Task<JsonObject> MetricasAsync(string? inicio, string? fim, CancellationToken cancellationToken)
    {
        var parametros = new Dictionary<string, object?>
        {
            ["empresa"] = usuarioAtual.EmpresaIdObrigatoria(),
            ["envelhecida"] = NoBanco(relogio.GetUtcNow().AddMinutes(-30))
        };
        var temPeriodo = !string.IsNullOrEmpty(inicio) && !string.IsNullOrEmpty(fim);
        if (temPeriodo)
        {
            parametros["inicio"] = NoBanco(Instante(inicio!));
            parametros["fim"] = NoBanco(Instante(fim!));
        }
        var filtro = "t.companyId = @empresa" + (temPeriodo ? " AND t.createdAt BETWEEN @inicio AND @fim" : string.Empty);
        var filtroDosContatos = "c.companyId = @empresa" + (temPeriodo ? " AND c.createdAt BETWEEN @inicio AND @fim" : string.Empty);

        Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> Consultar(string consulta) => sql.ConsultarAsync(consulta, parametros, cancellationToken);

        var totais = (await Consultar($"""
            SELECT COALESCE(SUM(t.status = 'open'), 0) AS abertos,
                   COALESCE(SUM(t.status = 'pending'), 0) AS pendentes,
                   COALESCE(SUM(t.status = 'closed'), 0) AS encerrados,
                   COALESCE(SUM(t.status = 'pending' AND t.userId IS NULL AND t.updatedAt < @envelhecida), 0) AS envelhecidos
              FROM Tickets t WHERE {filtro}
            """))[0];
        var encerramentos = (await Consultar($"""
            SELECT t.userId, t.createdAt, t.firstResponseAt, t.closedAt
              FROM Tickets t WHERE {filtro} AND t.status = 'closed' AND t.firstResponseAt IS NOT NULL
            """)).Select(Encerramento.De).ToList();
        var contatos = await Consultar($"SELECT COUNT(*) AS total FROM Contacts c WHERE {filtroDosContatos}");
        var atendentes = await Consultar($"""
            SELECT t.userId AS id, COUNT(t.id) AS total, u.name AS nome
              FROM Tickets t LEFT JOIN Users u ON u.id = t.userId
             WHERE {filtro} AND t.userId IS NOT NULL GROUP BY t.userId, u.id
            """);
        var filas = await Consultar($"""
            SELECT t.queueId AS id, COUNT(t.id) AS total, q.name AS nome, q.color AS cor
              FROM Tickets t LEFT JOIN Queues q ON q.id = t.queueId
             WHERE {filtro} AND t.queueId IS NOT NULL GROUP BY t.queueId, q.id
            """);
        var motivos = await Consultar($"""
            SELECT t.closingStatusId AS id, COUNT(t.id) AS total, s.name AS nome
              FROM Tickets t LEFT JOIN TicketStatuses s ON s.id = t.closingStatusId
             WHERE {filtro} AND t.status = 'closed' GROUP BY t.closingStatusId, s.id
            """);
        var conexoes = await Consultar($"""
            SELECT t.whatsappId AS id, COUNT(t.id) AS total, w.name AS nome
              FROM Tickets t LEFT JOIN Whatsapps w ON w.id = t.whatsappId
             WHERE {filtro} AND t.whatsappId IS NOT NULL GROUP BY t.whatsappId, w.id
            """);
        var dias = await Consultar($"""
            SELECT DATE_FORMAT(t.createdAt, '%Y-%m-%d') AS dia, COUNT(t.id) AS total
              FROM Tickets t WHERE {filtro} GROUP BY dia ORDER BY dia ASC
            """);
        var horas = (await Consultar($"SELECT HOUR(t.createdAt) AS hora, COUNT(t.id) AS total FROM Tickets t WHERE {filtro} GROUP BY hora"))
            .ToDictionary(linha => Inteiro(linha["hora"]), linha => Inteiro(linha["total"]));

        int abertos = Inteiro(totais["abertos"]), pendentes = Inteiro(totais["pendentes"]), encerrados = Inteiro(totais["encerrados"]);
        var total = abertos + pendentes + encerrados;
        return new JsonObject
        {
            ["totals"] = new JsonObject { ["open"] = abertos, ["pending"] = pendentes, ["closed"] = encerrados, ["totalPeriod"] = total },
            ["avgFirstResponseSeconds"] = Media(encerramentos.Select(item => item.PrimeiraResposta)),
            ["avgHandlingSeconds"] = Media(encerramentos.Select(item => item.Atendimento)),
            ["avgResolutionSeconds"] = Media(encerramentos.Select(item => item.Resolucao)),
            ["resolutionRate"] = total > 0 ? (double)encerrados / total * 100 : null,
            ["stalePending"] = Inteiro(totais["envelhecidos"]),
            ["newContacts"] = Inteiro(contatos[0]["total"]),
            ["byAgent"] = Lista(atendentes, linha =>
            {
                var id = Inteiro(linha["id"]);
                var dele = encerramentos.Where(item => item.UsuarioId == id).ToList();
                return new JsonObject
                {
                    ["userId"] = id,
                    ["name"] = Nome(linha, "—"),
                    ["totalChats"] = Inteiro(linha["total"]),
                    ["avgFirstResponseSeconds"] = Media(dele.Select(item => item.PrimeiraResposta)),
                    ["avgHandlingSeconds"] = Media(dele.Select(item => item.Atendimento))
                };
            }),
            ["byQueue"] = Lista(filas, linha => new JsonObject
            {
                ["queueId"] = Inteiro(linha["id"]),
                ["name"] = Nome(linha, "—"),
                ["color"] = linha["cor"] is string { Length: > 0 } cor ? cor : "#666",
                ["totalChats"] = Inteiro(linha["total"])
            }),
            ["byClosingStatus"] = Lista(motivos, linha => new JsonObject
            {
                ["closingStatusId"] = linha["id"] is null ? null : Inteiro(linha["id"]),
                ["name"] = Nome(linha, "Sem status definido"),
                ["total"] = Inteiro(linha["total"])
            }),
            ["byConnection"] = Lista(conexoes, linha => new JsonObject
            {
                ["whatsappId"] = Inteiro(linha["id"]),
                ["name"] = Nome(linha, "—"),
                ["totalChats"] = Inteiro(linha["total"])
            }),
            ["byDay"] = Lista(dias, linha => new JsonObject { ["label"] = Convert.ToString(linha["dia"], CultureInfo.InvariantCulture), ["total"] = Inteiro(linha["total"]) }),
            ["byHour"] = new JsonArray(Enumerable.Range(0, 24)
                .Select(hora => (JsonNode?)new JsonObject { ["label"] = $"{hora:D2}h", ["total"] = horas.GetValueOrDefault(hora) }).ToArray())
        };
    }

    public static DateTimeOffset Instante(string texto)
    {
        if (DateTime.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia))
        {
            return new DateTimeOffset(dia, TimeSpan.Zero);
        }
        if (!DateTime.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var lido))
        {
            throw new AppException(ErroDeData);
        }
        return lido.Kind == DateTimeKind.Unspecified ? new DateTimeOffset(lido, Fuso) : new DateTimeOffset(lido);
    }

    private static string NoBanco(DateTimeOffset instante) => instante.ToOffset(Fuso).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    private static double? Media(IEnumerable<double?> valores)
    {
        var presentes = valores.OfType<double>().ToList();
        return presentes.Count == 0 ? null : presentes.Sum() / presentes.Count;
    }

    private static JsonArray Lista(IEnumerable<IReadOnlyDictionary<string, object?>> linhas, Func<IReadOnlyDictionary<string, object?>, JsonObject> montar) =>
        new(linhas.Select(linha => (JsonNode?)montar(linha)).ToArray());

    private static string Nome(IReadOnlyDictionary<string, object?> linha, string vazio) => linha["nome"] is string { Length: > 0 } nome ? nome : vazio;

    private static int Inteiro(object? valor) => Convert.ToInt32(valor, CultureInfo.InvariantCulture);

    private sealed record Encerramento(int? UsuarioId, double? PrimeiraResposta, double? Atendimento, double? Resolucao)
    {
        public static Encerramento De(IReadOnlyDictionary<string, object?> linha)
        {
            var criado = (DateTime)linha["createdAt"]!;
            var respondido = (DateTime)linha["firstResponseAt"]!;
            var encerrado = linha["closedAt"] as DateTime?;
            return new Encerramento(
                linha["userId"] is null ? null : Inteiro(linha["userId"]),
                (respondido - criado).TotalSeconds,
                (encerrado - criado)?.TotalSeconds,
                (encerrado - respondido)?.TotalSeconds);
        }
    }
}
