using System.Text.Json;
using Unmess.Application.Canais;
using Unmess.Application.Common;
using Unmess.Application.Veiculos;
using Unmess.Domain.Conexoes;
using Unmess.Domain.Veiculos;

namespace Unmess.Api.Tests;

public sealed class CanaisTests
{
    [Fact]
    public void Canal_oficial_tem_janela_e_modelos_mas_nao_edita_nem_apaga()
    {
        var oficial = CapacidadesDoCanal.Do(CanaisDeWhatsapp.Oficial);
        var unmess = CapacidadesDoCanal.Do(CanaisDeWhatsapp.Unmess);

        Assert.True(oficial.JanelaDeAtendimento);
        Assert.True(oficial.Modelos);
        Assert.False(oficial.EditarMensagem);
        Assert.False(oficial.ApagarMensagem);
        Assert.False(oficial.QrCode);
        Assert.False(unmess.JanelaDeAtendimento);
        Assert.True(unmess.QrCode);
        Assert.Equal(unmess, CapacidadesDoCanal.Do(null));
    }

    [Fact]
    public void Backend_pode_atender_so_parte_dos_canais()
    {
        var soOficial = new OpcoesDosCanais { Channels = "cloud" };
        var todos = new OpcoesDosCanais();

        Assert.True(soOficial.Atende(CanaisDeWhatsapp.Oficial));
        Assert.False(soOficial.Atende(CanaisDeWhatsapp.Unmess));
        Assert.False(soOficial.Atende(null));
        Assert.True(todos.Atende(CanaisDeWhatsapp.Unmess));
        Assert.True(todos.Atende(CanaisDeWhatsapp.Oficial));
    }

    [Fact]
    public void Modelo_conta_e_preenche_variaveis_do_corpo()
    {
        var componentes = JsonSerializer.SerializeToElement(new object[]
        {
            new { type = "HEADER", format = "TEXT", text = "Oi" },
            new { type = "BODY", text = "Olá {{1}}, seu pedido {{2}} saiu. {{1}}, obrigado!" }
        });

        var corpo = ModeloDeMensagemService.Corpo(componentes);

        Assert.Equal(2, ModeloDeMensagemService.ContarVariaveis(corpo));
        Assert.Equal("Olá Ana, seu pedido 42 saiu. Ana, obrigado!", ModeloDeMensagemService.Preencher(corpo!, ["Ana", "42"], "pedido"));
        Assert.Equal("[boas_vindas]", ModeloDeMensagemService.Preencher("", [], "boas_vindas"));
    }

    [Fact]
    public void Veiculo_recusa_situacao_e_preco_invalidos()
    {
        var veiculo = new Veiculo();

        Assert.Equal(VeiculoService.ErroSituacaoInvalida,
            Assert.Throws<AppException>(() => VeiculoService.Aplicar(veiculo, new DadosDoVeiculo { Situacao = "alugado" })).Message);
        Assert.Equal(VeiculoService.ErroPrecoInvalido,
            Assert.Throws<AppException>(() => VeiculoService.Aplicar(veiculo, new DadosDoVeiculo { Preco = -1 })).Message);
    }

    [Fact]
    public void Veiculo_normaliza_placa_e_campos_vazios()
    {
        var veiculo = new Veiculo { Versao = "1.0" };

        VeiculoService.Aplicar(veiculo, new DadosDoVeiculo { Marca = " Fiat ", Modelo = "Argo", Placa = "abc1d23", Versao = "  " });

        Assert.Equal("Fiat", veiculo.Marca);
        Assert.Equal("ABC1D23", veiculo.Placa);
        Assert.Null(veiculo.Versao);
        Assert.Equal(SituacoesDoVeiculo.Disponivel, veiculo.Situacao);
    }
}
