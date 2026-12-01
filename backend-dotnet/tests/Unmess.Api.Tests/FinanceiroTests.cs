using Unmess.Application.Financeiro;
using Unmess.Application.Permissoes;

namespace Unmess.Api.Tests;

public sealed class FinanceiroTests
{
    private static readonly DateOnly Base = new(2026, 1, 31);

    [Fact]
    public void Parcelas_iguais_deixam_a_sobra_dos_centavos_na_ultima()
    {
        var parcelas = CalculoDeParcelas.Calcular(100, [0, 30, 60], null, Base);
        Assert.Equal([33.33, 33.33, 33.34], parcelas.Select(p => p.Valor));
        Assert.Equal(["2026-01-31", "2026-03-02", "2026-04-01"], parcelas.Select(p => p.Vencimento));
        Assert.All(parcelas, p => Assert.Equal(3, p.Parcelas));
    }

    [Fact]
    public void Percentuais_dividem_o_total_e_a_ultima_fecha_a_conta()
    {
        var parcelas = CalculoDeParcelas.Calcular(900.01, [0, 30], [30, 70], Base);
        Assert.Equal([270d, 630.01], parcelas.Select(p => p.Valor));
    }

    [Fact]
    public void Percentuais_em_numero_errado_sao_ignorados()
    {
        var parcelas = CalculoDeParcelas.Calcular(10, [0, 30], [100], Base);
        Assert.Equal([5d, 5d], parcelas.Select(p => p.Valor));
    }

    [Fact]
    public void Sem_prazos_vira_a_vista()
    {
        var parcela = Assert.Single(CalculoDeParcelas.Calcular(50, null, null, Base));
        Assert.Equal("2026-01-31", parcela.Vencimento);
        Assert.Equal(50, parcela.Valor);
    }

    [Theory]
    [InlineData(0, "2026-01-31")]
    [InlineData(1, "2026-02-28")]
    [InlineData(2, "2026-03-31")]
    [InlineData(13, "2027-02-28")]
    public void Recorrencia_mensal_respeita_o_fim_do_mes(int meses, string esperado)
    {
        Assert.Equal(esperado, Calendario.Texto(ContasAPagarService.SomarMeses(Base, meses)));
    }

    [Fact]
    public void Filtro_de_escopo_em_sql_segue_a_regra_de_alcance()
    {
        Assert.Equal("accountId IS NULL", FluxoEMetricasService.CondicaoSql(null, "accountId"));
        Assert.Equal("1=1", FluxoEMetricasService.CondicaoSql(EscopoResolvido.Total, "accountId"));
        Assert.Equal("(accountId IS NULL OR accountId NOT IN (3,4))", FluxoEMetricasService.CondicaoSql(new EscopoResolvido(true, [], [3, 4]), "accountId"));
        Assert.Equal("(a.id IS NULL OR a.id IN (7))", FluxoEMetricasService.CondicaoSql(new EscopoResolvido(false, [7], []), "a.id"));
        Assert.Equal("accountId IS NULL", FluxoEMetricasService.CondicaoSql(EscopoResolvido.Nenhum, "accountId"));
    }

    [Theory]
    [InlineData("1500.45", 1500.45)]
    [InlineData("abc", 0)]
    [InlineData(null, 0)]
    public void Numero_do_sql_aceita_texto_e_nulo(string? valor, double esperado)
    {
        Assert.Equal(esperado, FluxoEMetricasService.Numero(valor));
    }
}
