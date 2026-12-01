using Unmess.Application.Produtos;

namespace Unmess.Api.Tests;

public sealed class PrecificacaoTests
{
    [Theory]
    [InlineData("markup", 100, 10, 20)]
    [InlineData("markup", 0, 10, 10)]
    [InlineData("lucro", 50, 10, 20)]
    [InlineData("lucro", 40, 17.74, 29.57)]
    public void Preco_sai_do_custo_pela_regra(string modo, double percentual, double custo, double esperado)
    {
        Assert.Equal(esperado, Precificacao.PrecoPeloCusto(custo, new RegraDePreco(modo, percentual)));
    }

    [Fact]
    public void Lucro_de_100_por_cento_nao_tem_preco()
    {
        Assert.Null(Precificacao.PrecoPeloCusto(10, new RegraDePreco("lucro", 100)));
    }

    [Fact]
    public void Custo_negativo_conta_como_zero()
    {
        Assert.Equal(0, Precificacao.PrecoPeloCusto(-5, new RegraDePreco("markup", 100)));
    }

    [Fact]
    public void Arredonda_como_o_tofixed_do_javascript()
    {
        Assert.Equal(1, Precificacao.Arredondar(1.005));
        Assert.Equal(0.9167, Precificacao.Arredondar(0.55 / 0.6, 4));
    }

    [Fact]
    public void Composicao_soma_consumo_com_perda_e_ignora_insumo_sumido()
    {
        var custo = Precificacao.CustoDaComposicao(
        [
            new LinhaDeComposicao(1.1, 12.5, 10),
            new LinhaDeComposicao(0.25, 3.2, 0),
            new LinhaDeComposicao(3, null, null)
        ]);
        Assert.Equal(15.925, custo);
    }
}
