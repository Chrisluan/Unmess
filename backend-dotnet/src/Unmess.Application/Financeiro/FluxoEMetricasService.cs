using System.Globalization;
using System.Text.Json.Nodes;
using Unmess.Application.Common;
using Unmess.Application.Permissoes;
using Unmess.Application.Produtos;
using Unmess.Application.Usuarios;

namespace Unmess.Application.Financeiro;

public sealed class FluxoEMetricasService(
    IConsultasSql sql,
    IUsuarioAtual usuarioAtual,
    ResolvedorDePermissoes permissoes,
    TimeProvider relogio)
{
    private const string PagoReceber = "COALESCE((SELECT SUM(fe.amount) FROM FinancialEntries fe WHERE fe.receivableId = r.id), 0)";
    private const string PagoPagar = "COALESCE((SELECT SUM(fe.amount) FROM FinancialEntries fe WHERE fe.payableId = p.id), 0)";

    public static string CondicaoSql(EscopoResolvido? escopo, string coluna)
    {
        if (escopo is null) return $"{coluna} IS NULL";
        if (escopo.Irrestrito)
        {
            return escopo.Negados.Count == 0 ? "1=1" : $"({coluna} IS NULL OR {coluna} NOT IN ({string.Join(",", escopo.Negados)}))";
        }
        return escopo.Ids.Count == 0 ? $"{coluna} IS NULL" : $"({coluna} IS NULL OR {coluna} IN ({string.Join(",", escopo.Ids)}))";
    }

    public async Task<JsonObject> FluxoAsync(string? de, string? ate, CancellationToken cancellationToken)
    {
        var (escopo, parametros) = await PrepararAsync(de, ate, cancellationToken);
        var conta = CondicaoSql(escopo, "accountId");

        var inicial = await sql.ConsultarAsync($"""
            SELECT
              (SELECT COALESCE(SUM(openingBalance), 0) FROM FinancialAccounts WHERE companyId = @companyId AND {CondicaoSql(escopo, "id")})
            + (SELECT COALESCE(SUM(CASE WHEN direction = 'in' THEN amount ELSE -amount END), 0)
                 FROM FinancialEntries WHERE companyId = @companyId AND occurredAt < @de AND {conta}) AS saldo
            """, parametros, cancellationToken);

        var dias = await sql.ConsultarAsync($"""
            SELECT DATE_FORMAT(occurredAt, '%Y-%m-%d') AS dia,
                   COALESCE(SUM(CASE WHEN direction = 'in'  THEN amount ELSE 0 END), 0) AS entradas,
                   COALESCE(SUM(CASE WHEN direction = 'out' THEN amount ELSE 0 END), 0) AS saidas
              FROM FinancialEntries
             WHERE companyId = @companyId AND occurredAt BETWEEN @de AND @ate AND {conta}
             GROUP BY occurredAt
             ORDER BY occurredAt ASC
            """, parametros, cancellationToken);

        var contas = await sql.ConsultarAsync($"""
            SELECT a.id, a.name, a.kind,
                   a.openingBalance
                 + COALESCE((SELECT SUM(CASE WHEN e.direction = 'in' THEN e.amount ELSE -e.amount END)
                               FROM FinancialEntries e WHERE e.accountId = a.id AND e.occurredAt <= @ate), 0) AS saldo
              FROM FinancialAccounts a
             WHERE a.companyId = @companyId AND a.active = true AND {CondicaoSql(escopo, "a.id")}
             ORDER BY a.name ASC
            """, parametros, cancellationToken);

        var previsto = await sql.ConsultarAsync("""
            SELECT COALESCE(SUM(r.amount - COALESCE((SELECT SUM(fe.amount) FROM FinancialEntries fe WHERE fe.receivableId = r.id), 0)), 0) AS valor
              FROM Receivables r
             WHERE r.companyId = @companyId AND r.canceledAt IS NULL AND r.dueDate BETWEEN @de AND @ate
            """, parametros, cancellationToken);

        var saldoInicial = Numero(inicial.FirstOrDefault()?["saldo"]);
        var corrente = saldoInicial;
        double entradas = 0, saidas = 0;
        var linhas = new JsonArray();
        foreach (var linha in dias)
        {
            var dentro = Numero(linha["entradas"]);
            var fora = Numero(linha["saidas"]);
            entradas += dentro;
            saidas += fora;
            corrente += dentro - fora;
            linhas.Add(new JsonObject { ["dia"] = Convert.ToString(linha["dia"], CultureInfo.InvariantCulture), ["entradas"] = dentro, ["saidas"] = fora, ["saldo"] = Precificacao.Arredondar(corrente) });
        }

        return new JsonObject
        {
            ["saldoInicial"] = Precificacao.Arredondar(saldoInicial),
            ["entradas"] = Precificacao.Arredondar(entradas),
            ["saidas"] = Precificacao.Arredondar(saidas),
            ["saldoFinal"] = Precificacao.Arredondar(corrente),
            ["dias"] = linhas,
            ["contas"] = new JsonArray(contas.Select(c => (JsonNode?)new JsonObject
            {
                ["id"] = (int)Numero(c["id"]), ["name"] = Convert.ToString(c["name"]), ["kind"] = Convert.ToString(c["kind"]), ["saldo"] = Numero(c["saldo"])
            }).ToArray()),
            ["previsto"] = Numero(previsto.FirstOrDefault()?["valor"])
        };
    }

    public async Task<JsonObject> MetricasAsync(string? de, string? ate, CancellationToken cancellationToken)
    {
        var (escopo, parametros) = await PrepararAsync(de, ate, cancellationToken);
        var conta = CondicaoSql(escopo, "accountId");
        var contaE = CondicaoSql(escopo, "e.accountId");

        var totais = (await sql.ConsultarAsync($"""
            SELECT COALESCE(SUM(CASE WHEN direction = 'in'  THEN amount ELSE 0 END), 0) AS receitas,
                   COALESCE(SUM(CASE WHEN direction = 'out' THEN amount ELSE 0 END), 0) AS despesas
              FROM FinancialEntries
             WHERE companyId = @companyId AND occurredAt BETWEEN @de AND @ate AND {conta} AND isTransfer = false
            """, parametros, cancellationToken)).FirstOrDefault();

        async Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> PorCategoriaAsync(string direcao) =>
            await sql.ConsultarAsync($"""
                SELECT COALESCE(c.name, 'Sem categoria') AS rotulo, COALESCE(SUM(e.amount), 0) AS valor, COUNT(*) AS quantidade
                  FROM FinancialEntries e
                  LEFT JOIN FinancialCategories c ON c.id = e.categoryId
                 WHERE e.companyId = @companyId AND e.direction = @direcao AND e.occurredAt BETWEEN @de AND @ate AND {contaE} AND e.isTransfer = false
                 GROUP BY rotulo
                 ORDER BY valor DESC
                """, new Dictionary<string, object?>(parametros) { ["direcao"] = direcao }, cancellationToken);

        var receitasPorCategoria = await PorCategoriaAsync("in");
        var despesasPorCategoria = await PorCategoriaAsync("out");

        var formas = await sql.ConsultarAsync($"""
            SELECT method AS rotulo, COALESCE(SUM(amount), 0) AS valor, COUNT(*) AS quantidade
              FROM FinancialEntries
             WHERE companyId = @companyId AND direction = 'in' AND occurredAt BETWEEN @de AND @ate AND {conta} AND isTransfer = false
             GROUP BY method
             ORDER BY valor DESC
            """, parametros, cancellationToken);

        var receber = (await sql.ConsultarAsync($"""
            SELECT COALESCE(SUM(r.amount - {PagoReceber}), 0) AS emAberto,
                   COALESCE(SUM(CASE WHEN r.dueDate < @hoje THEN r.amount - {PagoReceber} ELSE 0 END), 0) AS vencido
              FROM Receivables r
             WHERE r.companyId = @companyId AND r.canceledAt IS NULL AND {PagoReceber} < r.amount - 0.005
            """, parametros, cancellationToken)).FirstOrDefault();

        var envelhecimento = await sql.ConsultarAsync($"""
            SELECT CASE
                     WHEN r.dueDate >= @hoje THEN 'A vencer'
                     WHEN DATEDIFF(@hoje, r.dueDate) <= 15 THEN '1 a 15 dias'
                     WHEN DATEDIFF(@hoje, r.dueDate) <= 30 THEN '16 a 30 dias'
                     WHEN DATEDIFF(@hoje, r.dueDate) <= 60 THEN '31 a 60 dias'
                     ELSE 'Mais de 60 dias'
                   END AS rotulo,
                   COALESCE(SUM(r.amount - {PagoReceber}), 0) AS valor,
                   COUNT(*) AS quantidade,
                   MIN(CASE
                         WHEN r.dueDate >= @hoje THEN 0
                         WHEN DATEDIFF(@hoje, r.dueDate) <= 15 THEN 1
                         WHEN DATEDIFF(@hoje, r.dueDate) <= 30 THEN 2
                         WHEN DATEDIFF(@hoje, r.dueDate) <= 60 THEN 3
                         ELSE 4
                       END) AS ordem
              FROM Receivables r
             WHERE r.companyId = @companyId AND r.canceledAt IS NULL AND {PagoReceber} < r.amount - 0.005
             GROUP BY rotulo
             ORDER BY ordem ASC
            """, parametros, cancellationToken);

        var pagar = (await sql.ConsultarAsync($"""
            SELECT COALESCE(SUM(p.amount - {PagoPagar}), 0) AS emAberto,
                   COALESCE(SUM(CASE WHEN p.dueDate < @hoje THEN p.amount - {PagoPagar} ELSE 0 END), 0) AS vencido
              FROM Payables p
             WHERE p.companyId = @companyId AND p.canceledAt IS NULL AND {PagoPagar} < p.amount - 0.005
            """, parametros, cancellationToken)).FirstOrDefault();

        var topClientes = await sql.ConsultarAsync($"""
            SELECT COALESCE(cu.tradeName, cu.name, 'Sem cliente') AS rotulo, COALESCE(SUM(e.amount), 0) AS valor, COUNT(DISTINCT e.receivableId) AS quantidade
              FROM FinancialEntries e
              JOIN Receivables r ON r.id = e.receivableId
              LEFT JOIN Customers cu ON cu.id = r.customerId
             WHERE e.companyId = @companyId AND e.direction = 'in' AND e.occurredAt BETWEEN @de AND @ate AND {contaE} AND e.isTransfer = false
             GROUP BY rotulo
             ORDER BY valor DESC
             LIMIT 10
            """, parametros, cancellationToken);

        var mensal = await sql.ConsultarAsync($"""
            SELECT DATE_FORMAT(occurredAt, '%Y-%m') AS mes,
                   COALESCE(SUM(CASE WHEN direction = 'in'  THEN amount ELSE 0 END), 0) AS receitas,
                   COALESCE(SUM(CASE WHEN direction = 'out' THEN amount ELSE 0 END), 0) AS despesas
              FROM FinancialEntries
             WHERE companyId = @companyId
               AND occurredAt > DATE_SUB(DATE_FORMAT(@ate, '%Y-%m-01'), INTERVAL 11 MONTH)
               AND occurredAt <= LAST_DAY(@ate)
               AND {conta} AND isTransfer = false
             GROUP BY mes
             ORDER BY mes ASC
            """, parametros, cancellationToken);

        var cobrancas = (await sql.ConsultarAsync("""
            SELECT COUNT(*) AS quantidade, COALESCE(SUM(amount), 0) AS valor
              FROM Receivables
             WHERE companyId = @companyId AND canceledAt IS NULL AND dueDate BETWEEN @de AND @ate
            """, parametros, cancellationToken)).FirstOrDefault();

        var receitas = Numero(totais?["receitas"]);
        var despesas = Numero(totais?["despesas"]);
        var recebidoPorCliente = topClientes.Sum(l => Numero(l["valor"]));
        var quantidadeDeCobrancas = Numero(cobrancas?["quantidade"]);
        var valorDasCobrancas = Numero(cobrancas?["valor"]);

        return new JsonObject
        {
            ["resultado"] = new JsonObject
            {
                ["receitas"] = receitas,
                ["despesas"] = despesas,
                ["resultado"] = receitas - despesas,
                ["margem"] = receitas > 0 ? (receitas - despesas) / receitas * 100 : null
            },
            ["receitasPorCategoria"] = Fatias(receitasPorCategoria),
            ["despesasPorCategoria"] = Fatias(despesasPorCategoria),
            ["recebimentoPorForma"] = Fatias(formas),
            ["aReceber"] = new JsonObject
            {
                ["emAberto"] = Numero(receber?["emAberto"]),
                ["vencido"] = Numero(receber?["vencido"]),
                ["envelhecimento"] = Fatias(envelhecimento)
            },
            ["aPagar"] = new JsonObject { ["emAberto"] = Numero(pagar?["emAberto"]), ["vencido"] = Numero(pagar?["vencido"]) },
            ["topClientes"] = new JsonArray(topClientes.Select(l =>
            {
                var fatia = Fatia(l);
                fatia["participacao"] = recebidoPorCliente > 0 ? Numero(l["valor"]) / recebidoPorCliente * 100 : 0;
                return (JsonNode?)fatia;
            }).ToArray()),
            ["mensal"] = new JsonArray(mensal.Select(l => (JsonNode?)new JsonObject
            {
                ["mes"] = Convert.ToString(l["mes"], CultureInfo.InvariantCulture), ["receitas"] = Numero(l["receitas"]), ["despesas"] = Numero(l["despesas"])
            }).ToArray()),
            ["cobrancas"] = new JsonObject
            {
                ["quantidade"] = quantidadeDeCobrancas,
                ["valor"] = valorDasCobrancas,
                ["ticketMedio"] = quantidadeDeCobrancas > 0 ? valorDasCobrancas / quantidadeDeCobrancas : null
            }
        };
    }

    private async Task<(EscopoResolvido? Escopo, Dictionary<string, object?> Parametros)> PrepararAsync(string? de, string? ate, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var acesso = await permissoes.ResolverAsync(usuarioAtual.Exigir().Id, cancellationToken);
        var hoje = Calendario.DiaLocal(relogio.GetUtcNow());
        var primeiro = new DateOnly(hoje.Year, hoje.Month, 1);
        var ultimo = primeiro.AddMonths(1).AddDays(-1);
        return (acesso.Escopos.GetValueOrDefault("account"), new Dictionary<string, object?>
        {
            ["companyId"] = empresaId,
            ["de"] = string.IsNullOrEmpty(de) ? Calendario.Texto(primeiro) : de,
            ["ate"] = string.IsNullOrEmpty(ate) ? Calendario.Texto(ultimo) : ate,
            ["hoje"] = Calendario.Texto(hoje)
        });
    }

    private static JsonObject Fatia(IReadOnlyDictionary<string, object?> linha) => new()
    {
        ["rotulo"] = Convert.ToString(linha["rotulo"] ?? "Sem categoria", CultureInfo.InvariantCulture),
        ["valor"] = Numero(linha["valor"]),
        ["quantidade"] = Numero(linha["quantidade"])
    };

    private static JsonArray Fatias(IEnumerable<IReadOnlyDictionary<string, object?>> linhas) => new(linhas.Select(l => (JsonNode?)Fatia(l)).ToArray());

    public static double Numero(object? valor)
    {
        try
        {
            var numero = valor switch
            {
                null => 0,
                string texto => double.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : double.NaN,
                _ => Convert.ToDouble(valor, CultureInfo.InvariantCulture)
            };
            return double.IsFinite(numero) ? numero : 0;
        }
        catch (InvalidCastException)
        {
            return 0;
        }
    }
}
