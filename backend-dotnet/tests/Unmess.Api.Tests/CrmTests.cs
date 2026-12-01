using System.Text.Json;
using System.Text.Json.Nodes;
using Unmess.Application.Crm;

namespace Unmess.Api.Tests;

public sealed class CrmTests
{
    private static JsonElement Json(string valor) => JsonDocument.Parse(valor).RootElement;

    private static ResultadoDoCalculo Banner(double quantidade = 3, double largura = 2, double altura = 1, double? custo = 14, double desconto = 0, double minimo = 0, string? acabamentos = null) =>
        CalculoDeItem.Calcular(quantidade, largura, altura, 50, desconto, "area", minimo, custo, acabamentos is null ? null : Json(acabamentos));

    [Fact]
    public void Sem_acabamentos_o_total_e_o_de_sempre_e_a_margem_sai_do_custo()
    {
        var resultado = Banner();
        Assert.Equal(300, resultado.Total);
        Assert.Equal(84, resultado.Custo);
        Assert.Equal(72, resultado.Margem);
    }

    [Fact]
    public void Acabamento_por_perimetro_mede_a_peca_real_e_aplica_o_minimo_na_linha()
    {
        var resultado = Banner(acabamentos: """
            [{"name":"Bainha","base":"perimetro","price":2,"minPrice":10,"cost":0.5,"minCost":0},
             {"name":"Arte","base":"fixo","price":80,"cost":0},
             {"name":"Ilhós","base":"unidade","price":1,"minPrice":15,"cost":0.2}]
            """);
        Assert.Equal([36d, 80d, 15d], resultado.Acabamentos.Select(item => item.Total));
        Assert.Equal(300 + 36 + 80 + 15, resultado.Total);
        Assert.Equal(84 + 9 + 0 + 0.6, resultado.Custo!.Value, 6);
    }

    [Fact]
    public void O_minimo_do_material_nao_vira_consumo_no_custo()
    {
        var resultado = Banner(quantidade: 1, largura: 0.1, altura: 0.1, minimo: 1);
        Assert.Equal(50, resultado.Total);
        Assert.Equal(0.14, resultado.Custo);
    }

    [Fact]
    public void Custo_desconhecido_nao_inventa_margem()
    {
        var resultado = Banner(custo: null);
        Assert.Null(resultado.Custo);
        Assert.Null(resultado.Margem);
    }

    [Fact]
    public void Desconto_sai_do_total_com_acabamentos_nunca_abaixo_de_zero()
    {
        var resultado = Banner(desconto: 1000, acabamentos: """[{"name":"Arte","base":"fixo","price":80}]""");
        Assert.Equal(0, resultado.Total);
        Assert.Null(resultado.Margem);
    }

    [Theory]
    [InlineData("preco", "pediu 20% menos", "Preço acima do orçamento do cliente — pediu 20% menos")]
    [InlineData("preco", "", "Preço acima do orçamento do cliente")]
    [InlineData("motivo livre", null, "motivo livre")]
    [InlineData(null, " só o detalhe ", "só o detalhe")]
    [InlineData(null, null, "")]
    public void Descreve_o_motivo_da_perda_por_extenso(string? motivo, string? detalhe, string esperado)
    {
        Assert.Equal(esperado, NegocioService.DescreverMotivo(motivo, detalhe));
    }

    [Theory]
    [InlineData(1234.5, "R$ 1.234,50")]
    [InlineData(0, "R$ 0,00")]
    [InlineData(-3, "-R$ 3,00")]
    public void Dinheiro_sai_como_no_intl_do_node(double valor, string esperado)
    {
        Assert.Equal(esperado, FormatoBrasileiro.Dinheiro(valor));
    }

    [Theory]
    [InlineData(2, "2")]
    [InlineData(1.5, "1,50")]
    [InlineData(1.2345, "1,235")]
    [InlineData(1234.5, "1.234,50")]
    public void Quantidade_inteira_sem_casas_e_fracionada_com_duas_a_tres(double valor, string esperado)
    {
        Assert.Equal(esperado, FormatoBrasileiro.Quantidade(valor));
    }

    [Fact]
    public void Medida_mostra_o_minimo_quando_aplicado()
    {
        var item = new ItemDoDocumento("Adesivo", 1, "un", 80, 0, 0.5, 0.4, "area", 1, null, null, null);
        Assert.Equal("0,5 × 0,4 m = 0,2 m² (min. 1 m²)", DocumentosDoCrm.DescreverMedida(item));
        Assert.Equal("", DocumentosDoCrm.DescreverMedida(item with { ModoDeCobranca = "unit" }));
        Assert.Equal("0,4 m (min. 1 m)", DocumentosDoCrm.DescreverMedida(item with { ModoDeCobranca = "linear", Largura = 0.4 }));
    }

    [Fact]
    public void Sigilo_esconde_valores_e_custos_em_qualquer_profundidade()
    {
        var corpo = JsonNode.Parse("""{"deal":{"title":"A","value":10,"items":[{"unitPrice":5,"unitCost":2,"description":"x"}]}}""");
        var semNada = SigiloDeValores.Aplicar(corpo, false, false)!;
        Assert.Null(semNada["deal"]!["value"]);
        Assert.Null(semNada["deal"]!["items"]![0]!["unitPrice"]);
        Assert.Null(semNada["deal"]!["items"]![0]!["unitCost"]);
        Assert.Equal("x", semNada["deal"]!["items"]![0]!["description"]!.GetValue<string>());

        var soValores = SigiloDeValores.Aplicar(corpo, true, false)!;
        Assert.Equal(10, soValores["deal"]!["value"]!.GetValue<int>());
        Assert.Null(soValores["deal"]!["items"]![0]!["unitCost"]);
    }
}
