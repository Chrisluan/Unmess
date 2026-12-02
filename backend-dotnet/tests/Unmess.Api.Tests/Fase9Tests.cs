using Unmess.Application.Mensagens;

namespace Unmess.Api.Tests;

public sealed class Fase9Tests
{
    private static MensagensEnviadas Resultado(string id) => new([new MensagemEnviada(id, 1)]);

    [Fact]
    public async Task Same_client_key_sends_only_once()
    {
        var envios = 0;
        var unico = new EnvioUnico(TimeProvider.System);
        async Task<MensagensEnviadas> Enviar()
        {
            var numero = Interlocked.Increment(ref envios);
            await Task.Delay(50);
            return Resultado(numero.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        var resultados = await Task.WhenAll(unico.ExecutarAsync("a", Enviar), unico.ExecutarAsync("a", Enviar));
        await unico.ExecutarAsync("a", Enviar);

        Assert.Equal(1, envios);
        Assert.Same(resultados[0], resultados[1]);
    }

    [Fact]
    public async Task Different_or_missing_keys_send_again()
    {
        var envios = 0;
        var unico = new EnvioUnico(TimeProvider.System);
        Task<MensagensEnviadas> Enviar()
        {
            envios++;
            return Task.FromResult(Resultado("x"));
        }

        await unico.ExecutarAsync("a", Enviar);
        await unico.ExecutarAsync("b", Enviar);
        await unico.ExecutarAsync(null, Enviar);
        await unico.ExecutarAsync(null, Enviar);

        Assert.Equal(4, envios);
    }

    [Fact]
    public async Task Failed_send_can_be_retried_with_the_same_key()
    {
        var unico = new EnvioUnico(TimeProvider.System);
        await Assert.ThrowsAsync<InvalidOperationException>(() => unico.ExecutarAsync("a", () => Task.FromException<MensagensEnviadas>(new InvalidOperationException())));

        var resultado = await unico.ExecutarAsync("a", () => Task.FromResult(Resultado("ok")));

        Assert.Equal("ok", resultado.Mensagens[0].Id);
    }

    [Theory]
    [InlineData(1, 2, true)]
    [InlineData(3, 2, false)]
    [InlineData(2, 2, false)]
    [InlineData(0, -1, true)]
    [InlineData(1, -1, false)]
    public void Ack_only_moves_forward(int atual, int novo, bool esperado) =>
        Assert.Equal(esperado, AckDaMensagem.Avanca(atual, novo));
}
