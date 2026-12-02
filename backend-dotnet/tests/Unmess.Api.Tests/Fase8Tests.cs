using System.Text.Json.Nodes;
using Unmess.Application.ApiExterna;
using Unmess.Application.Common;
using Unmess.Application.Dashboard;
using Unmess.Application.Mensagens;
using Unmess.Application.Tickets;
using Unmess.Application.Usuarios;
using Unmess.Domain.Tickets;

namespace Unmess.Api.Tests;

public sealed class Fase8Tests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{quebrado")]
    [InlineData("[1]")]
    [InlineData("null")]
    public void Preferencia_corrompida_vira_vazio(string? bruto)
    {
        Assert.Empty(PreferenciasService.Ler(bruto));
    }

    [Theory]
    [InlineData("""{"favoritos":["a"," b "]}""", null)]
    [InlineData("""{"favoritos":[]}""", null)]
    [InlineData("""{"outra":1}""", null)]
    [InlineData("""{"favoritos":["a","  "]}""", "favoritos[1] is a required field")]
    [InlineData("""{"favoritos":[null]}""", "favoritos[0] must be a `string` type")]
    [InlineData("""{"favoritos":null}""", "favoritos must be a `array` type")]
    [InlineData("""{"favoritos":"x"}""", "favoritos must be a `array` type")]
    public void Valida_os_favoritos(string corpo, string? erro)
    {
        var excecao = Record.Exception(() => PreferenciasService.Validar(JsonNode.Parse(corpo)!.AsObject()));
        if (erro is null) Assert.Null(excecao);
        else Assert.StartsWith(erro, Assert.IsType<AppException>(excecao).Message);
    }

    [Theory]
    [InlineData("2026-12-01", "2026-12-01T00:00:00Z")]
    [InlineData("2026-12-01T00:00:00", "2026-12-01T03:00:00Z")]
    [InlineData("2026-12-01T03:00:00.000Z", "2026-12-01T03:00:00Z")]
    [InlineData("2026-12-01T00:00:00+02:00", "2026-11-30T22:00:00Z")]
    public void Data_do_dashboard_segue_o_javascript(string texto, string esperado)
    {
        Assert.Equal(DateTimeOffset.Parse(esperado), DashboardService.Instante(texto));
    }

    [Fact]
    public void Data_invalida_do_dashboard_e_recusada()
    {
        Assert.Equal(DashboardService.ErroDeData, Assert.Throws<AppException>(() => DashboardService.Instante("ontem")).Message);
    }

    [Theory]
    [InlineData("55 11999-9999", "55119999999", null)]
    [InlineData("5-5-1", null, EnvioPelaApiService.ErroDeFormato)]
    [InlineData("+5511", null, EnvioPelaApiService.ErroDeFormato)]
    [InlineData("- ", null, EnvioPelaApiService.ErroDeNumeroObrigatorio)]
    [InlineData(null, null, EnvioPelaApiService.ErroDeNumeroObrigatorio)]
    public void Numero_da_api(string? numero, string? limpo, string? erro)
    {
        if (erro is null) Assert.Equal(limpo, EnvioPelaApiService.NumeroLimpo(numero));
        else Assert.Equal(erro, Assert.Throws<AppException>(() => EnvioPelaApiService.NumeroLimpo(numero)).Message);
    }

    [Theory]
    [InlineData(ContagemDeNaoLidas.Somar, 5, 1)]
    [InlineData(ContagemDeNaoLidas.Zerar, 0, 0)]
    [InlineData(ContagemDeNaoLidas.Manter, 4, 0)]
    public void Contagem_de_nao_lidas(ContagemDeNaoLidas contagem, int existente, int inicial)
    {
        Assert.Equal(existente, AberturaDeTickets.NaoLidas(new Ticket { MensagensNaoLidas = 4 }, contagem));
        Assert.Equal(inicial, AberturaDeTickets.NaoLidasIniciais(contagem));
    }

    [Theory]
    [InlineData("audio", "legenda", EnvioPeloWhatsapp.RotuloDeAudio)]
    [InlineData("image", "legenda", "legenda")]
    [InlineData("image", "", "foto.png")]
    public void Previa_da_midia(string tipo, string corpo, string esperado)
    {
        var midia = new MidiaParaEnvio("x", "y/z", "foto.png", null, false, false, false, tipo);
        Assert.Equal(esperado, EnvioPeloWhatsapp.Previa(midia, corpo, "foto.png"));
    }
}
