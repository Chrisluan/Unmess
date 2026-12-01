using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Metricas;
using Unmess.Infrastructure.Database;

namespace Unmess.Infrastructure.Metricas;

public sealed record EspecificacaoDeMetrica(
    string Origem,
    string Empresa,
    string? Data,
    string Valor,
    string? Filtro,
    IReadOnlyDictionary<string, string> Grupos);

public sealed class FonteDeMetricasMySql(UnmessDbContext db, TimeProvider relogio) : IFonteDeMetricas
{
    private const int MaximoDeLinhas = 20;

    private const string Contagem = "COUNT(*)";

    private static readonly IReadOnlyDictionary<string, string> GruposDeTicket = new Dictionary<string, string>
    {
        [Agrupamentos.Fila] = "t.queueId",
        [Agrupamentos.Usuario] = "t.userId",
        [Agrupamentos.Situacao] = "t.status"
    };

    public static readonly IReadOnlyDictionary<string, EspecificacaoDeMetrica> Especificacoes = new Dictionary<string, EspecificacaoDeMetrica>
    {
        ["tickets.abertos"] = new("Tickets t", "t.companyId", null, Contagem, "t.status = 'open' AND t.isGroup = 0", GruposDeTicket),
        ["tickets.pendentes"] = new("Tickets t", "t.companyId", null, Contagem, "t.status = 'pending' AND t.isGroup = 0", GruposDeTicket),
        ["tickets.novos"] = new("Tickets t", "t.companyId", "t.createdAt", Contagem, "t.isGroup = 0", GruposDeTicket),
        ["tickets.encerrados"] = new("Tickets t", "t.companyId", "t.closedAt", Contagem, "t.status = 'closed' AND t.isGroup = 0", GruposDeTicket),
        ["mensagens.recebidas"] = new("Messages m JOIN Tickets t ON t.id = m.ticketId", "t.companyId", "m.createdAt", Contagem,
            "m.fromMe = 0 AND COALESCE(m.isInternal, 0) = 0", new Dictionary<string, string> { [Agrupamentos.Fila] = "t.queueId" }),
        ["mensagens.enviadas"] = new("Messages m JOIN Tickets t ON t.id = m.ticketId", "t.companyId", "m.createdAt", Contagem,
            "m.fromMe = 1 AND COALESCE(m.isInternal, 0) = 0",
            new Dictionary<string, string> { [Agrupamentos.Fila] = "t.queueId", [Agrupamentos.Usuario] = "m.userId" }),
        ["contatos.novos"] = new("Contacts c", "c.companyId", "c.createdAt", Contagem, "c.isGroup = 0", new Dictionary<string, string>()),
        ["atendimento.primeira-resposta"] = new("Tickets t", "t.companyId", "t.createdAt", "AVG(TIMESTAMPDIFF(MINUTE, t.createdAt, t.firstResponseAt))",
            "t.firstResponseAt IS NOT NULL AND t.isGroup = 0", GruposDeTicket),
        ["negocios.abertos"] = new("Deals d", "d.companyId", null, Contagem, "d.status = 'open' AND d.archivedAt IS NULL", GruposDeNegocio()),
        ["negocios.abertos-valor"] = new("Deals d", "d.companyId", null, "SUM(d.value)", "d.status = 'open' AND d.archivedAt IS NULL", GruposDeNegocio()),
        ["negocios.ganhos"] = new("Deals d", "d.companyId", "d.wonAt", Contagem, "d.wonAt IS NOT NULL", GruposDeNegocio()),
        ["negocios.ganhos-valor"] = new("Deals d", "d.companyId", "d.wonAt", "SUM(d.value)", "d.wonAt IS NOT NULL", GruposDeNegocio()),
        ["veiculos.estoque"] = new("Vehicles v", "v.companyId", null, Contagem, null,
            new Dictionary<string, string> { [Agrupamentos.Situacao] = "v.status" }),
        ["veiculos.disponiveis"] = new("Vehicles v", "v.companyId", null, Contagem, "v.status = 'disponivel'", new Dictionary<string, string>()),
        ["veiculos.valor-estoque"] = new("Vehicles v", "v.companyId", null, "SUM(v.price)", "v.status = 'disponivel'", new Dictionary<string, string>()),
        ["veiculos.interesses"] = new("VehicleInterests vi", "vi.companyId", "vi.createdAt", Contagem, null,
            new Dictionary<string, string> { [Agrupamentos.Veiculo] = "vi.vehicleId" })
    };

    public async Task<ResultadoBrutoDeMetrica> ConsultarAsync(ConsultaDeMetrica consulta, CancellationToken cancellationToken)
    {
        var especificacao = Especificacoes[consulta.Chave];
        var intervalo = especificacao.Data is null ? null : Intervalo(consulta.Periodo, relogio.GetUtcNow());

        var total = await ExecutarAsync(especificacao, null, consulta.EmpresaId, intervalo, cancellationToken);
        var valor = total.FirstOrDefault()?.Valor ?? 0;
        if (consulta.Agrupamento is null)
        {
            return new ResultadoBrutoDeMetrica(valor, []);
        }

        var linhas = await ExecutarAsync(especificacao, consulta.Agrupamento, consulta.EmpresaId, intervalo, cancellationToken);
        return new ResultadoBrutoDeMetrica(valor, consulta.Agrupamento == Agrupamentos.Dia ? PreencherDias(linhas, intervalo) : Ordenar(linhas));
    }

    public static string MontarSql(EspecificacaoDeMetrica especificacao, string? agrupamento, bool comIntervalo)
    {
        var grupo = agrupamento switch
        {
            null => null,
            Agrupamentos.Dia => $"DATE({especificacao.Data})",
            _ => especificacao.Grupos[agrupamento]
        };

        var condicoes = new List<string> { $"{especificacao.Empresa} = {{0}}" };
        if (comIntervalo)
        {
            condicoes.Add($"{especificacao.Data} >= {{1}}");
            condicoes.Add($"{especificacao.Data} < {{2}}");
        }
        if (especificacao.Filtro is not null)
        {
            condicoes.Add(especificacao.Filtro);
        }

        var chave = grupo is null ? "CAST(NULL AS CHAR)" : $"CAST({grupo} AS CHAR)";
        var sql = $"SELECT {chave} AS Chave, CAST(COALESCE({especificacao.Valor}, 0) AS DECIMAL(20,2)) AS Valor FROM {especificacao.Origem} WHERE {string.Join(" AND ", condicoes)}";
        return grupo is null ? sql : $"{sql} GROUP BY Chave";
    }

    public static (DateTime Inicio, DateTime Fim)? Intervalo(string periodo, DateTimeOffset agoraUtc)
    {
        var agora = agoraUtc.ToOffset(DatabaseClock.Offset).DateTime;
        var hoje = agora.Date;
        return periodo switch
        {
            Periodos.Hoje => (hoje, hoje.AddDays(1)),
            Periodos.SeteDias => (hoje.AddDays(-6), hoje.AddDays(1)),
            Periodos.TrintaDias => (hoje.AddDays(-29), hoje.AddDays(1)),
            Periodos.NoventaDias => (hoje.AddDays(-89), hoje.AddDays(1)),
            Periodos.Mes => (new DateTime(hoje.Year, hoje.Month, 1), new DateTime(hoje.Year, hoje.Month, 1).AddMonths(1)),
            Periodos.Ano => (new DateTime(hoje.Year, 1, 1), new DateTime(hoje.Year + 1, 1, 1)),
            _ => null
        };
    }

    public static IReadOnlyList<LinhaDeMetrica> PreencherDias(IReadOnlyList<LinhaDeMetrica> linhas, (DateTime Inicio, DateTime Fim)? intervalo)
    {
        if (intervalo is null)
        {
            return linhas.OrderBy(linha => linha.Chave, StringComparer.Ordinal).ToList();
        }

        var porDia = linhas.Where(linha => linha.Chave is not null).ToDictionary(linha => linha.Chave!, linha => linha.Valor);
        var dias = new List<LinhaDeMetrica>();
        for (var dia = intervalo.Value.Inicio.Date; dia < intervalo.Value.Fim; dia = dia.AddDays(1))
        {
            var chave = dia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            dias.Add(new LinhaDeMetrica(chave, porDia.GetValueOrDefault(chave)));
        }
        return dias;
    }

    private static IReadOnlyList<LinhaDeMetrica> Ordenar(IReadOnlyList<LinhaDeMetrica> linhas) =>
        linhas.OrderByDescending(linha => linha.Valor).Take(MaximoDeLinhas).ToList();

    private async Task<IReadOnlyList<LinhaDeMetrica>> ExecutarAsync(
        EspecificacaoDeMetrica especificacao,
        string? agrupamento,
        int empresaId,
        (DateTime Inicio, DateTime Fim)? intervalo,
        CancellationToken cancellationToken)
    {
        var sql = MontarSql(especificacao, agrupamento, intervalo is not null);
        object[] parametros = intervalo is { } valor ? [empresaId, valor.Inicio, valor.Fim] : [empresaId];
        var linhas = await db.Database.SqlQueryRaw<LinhaBruta>(sql, parametros).ToListAsync(cancellationToken);
        return linhas.Select(linha => new LinhaDeMetrica(linha.Chave, linha.Valor ?? 0)).ToList();
    }

    private static Dictionary<string, string> GruposDeNegocio() => new()
    {
        [Agrupamentos.Etapa] = "d.stageId",
        [Agrupamentos.Usuario] = "d.responsibleUserId",
        [Agrupamentos.Quadro] = "d.boardId"
    };

    private sealed class LinhaBruta
    {
        public string? Chave { get; set; }
        public decimal? Valor { get; set; }
    }
}
