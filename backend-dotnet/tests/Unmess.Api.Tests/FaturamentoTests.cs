using System.Text.Json.Nodes;
using Unmess.Application.Cobranca;
using Unmess.Application.Empresas;
using Unmess.Infrastructure.Cobranca;

namespace Unmess.Api.Tests;

public sealed class FaturamentoTests
{
    [Theory]
    [InlineData(10, "2026-12-05", "2026-12-10")]
    [InlineData(5, "2026-12-05", "2027-01-05")]
    [InlineData(31, "2026-12-01", "2026-12-28")]
    [InlineData(0, "2026-12-01", "2026-12-10")]
    [InlineData(-4, "2026-12-01", "2027-01-01")]
    public void Proximo_vencimento_pula_para_o_mes_seguinte_quando_o_dia_ja_passou(int dia, string hoje, string esperado)
    {
        Assert.Equal(esperado, FaturamentoService.ProximoVencimento(dia, DateOnly.Parse(hoje)));
    }

    [Theory]
    [InlineData("RECEIVED", "paid")]
    [InlineData("CONFIRMED", "paid")]
    [InlineData("OVERDUE", "overdue")]
    [InlineData("REFUNDED", "canceled")]
    [InlineData("DELETED", "canceled")]
    [InlineData("QUALQUER", "pending")]
    [InlineData(null, "pending")]
    public void Situacao_do_asaas_vira_a_do_sistema(string? status, string esperado)
    {
        Assert.Equal(esperado, SituacoesDoAsaas.Situacao(status));
    }

    [Fact]
    public void Documento_vai_so_com_digitos()
    {
        Assert.Equal("12345678000190", SituacoesDoAsaas.SomenteDigitos("12.345.678/0001-90"));
        Assert.Null(SituacoesDoAsaas.SomenteDigitos("abc"));
        Assert.Null(SituacoesDoAsaas.SomenteDigitos(null));
    }

    [Fact]
    public void Cobranca_do_asaas_e_traduzida()
    {
        var cobranca = AsaasGateway.Traduzir(JsonNode.Parse("""
            {"id":"pay_9","status":"REFUNDED","billingType":"CREDIT_CARD","netValue":95.5,"value":100,"dueDate":"2026-12-10",
             "paymentDate":"2026-12-09","bankSlipUrl":"","invoiceUrl":"https://f","identificationField":"123"}
            """)!.AsObject());
        Assert.Equal("pay_9", cobranca.Id);
        Assert.Equal("canceled", cobranca.Situacao);
        Assert.True(cobranca.Estornada);
        Assert.Equal("cartao", cobranca.Forma);
        Assert.Equal(95.5, cobranca.ValorPago);
        Assert.Null(cobranca.UrlBoleto);
        Assert.Equal("123", cobranca.LinhaDigitavel);
        Assert.Equal(new DateTimeOffset(2026, 12, 9, 15, 0, 0, TimeSpan.Zero), cobranca.PagoEm);
    }
}
