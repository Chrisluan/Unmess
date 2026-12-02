using System.Text.Json;
using Unmess.Application.Equipe;
using Unmess.Domain.Equipe;

namespace Unmess.Api.Tests;

public sealed class EquipeTests
{
    private readonly TransporteGravado transporte = new();
    private readonly RelogioManual relogio = new();
    private readonly RadioDaEquipe radio;

    public EquipeTests()
    {
        radio = new RadioDaEquipe(transporte, relogio);
        radio.Entrar("ana", new PessoaDoRadio(1, 10, "Ana"), 5, null);
        radio.Entrar("bia", new PessoaDoRadio(2, 10, "Bia"), 5, null);
    }

    [Fact]
    public void Chave_da_conversa_nao_depende_de_quem_abre()
    {
        Assert.Equal("3:12", ChatDaEquipeService.ChaveDaConversa(12, 3));
        Assert.Equal("3:12", ChatDaEquipeService.ChaveDaConversa(3, 12));
        Assert.Equal([3, 12], ChatDaEquipeService.Participantes(new CanalDaEquipe { ChaveDaConversa = "3:12" }));
        Assert.Empty(ChatDaEquipeService.Participantes(new CanalDaEquipe()));
    }

    [Fact]
    public void So_um_fala_por_vez()
    {
        Assert.True(radio.Falar("ana").Ok);
        var resposta = radio.Falar("bia");
        Assert.Equal("ocupado", resposta.Erro);
        Assert.Equal("Ana", resposta.Por);

        radio.Soltar("bia");
        Assert.Equal("ocupado", radio.Falar("bia").Erro);
        radio.Soltar("ana");
        Assert.True(radio.Falar("bia").Ok);
    }

    [Fact]
    public void Corta_quem_passa_do_tempo()
    {
        radio.Falar("ana");
        relogio.Disparar();

        Assert.Null(radio.Visiveis(10, 1).Single().Falando);
        Assert.Contains(transporte.Envios, envio => envio.Evento == "radio:tot" && envio.Destinos.SequenceEqual(["ana"]));
        Assert.Contains(transporte.Envios, envio => envio.Evento == "radio:ptt" && envio.Dados.Contains("\"motivo\":\"tempo\""));
        Assert.True(radio.Falar("bia").Ok);
    }

    [Fact]
    public void Corte_antigo_nao_derruba_a_fala_seguinte()
    {
        radio.Falar("ana");
        var corteDaAna = relogio.Ultimo;
        radio.Soltar("ana");
        radio.Falar("bia");
        corteDaAna!();

        Assert.Equal(2, radio.Visiveis(10, 1).Single().Falando?.UsuarioId);
    }

    [Fact]
    public void Audio_so_passa_de_quem_tem_a_vez_e_dentro_do_limite()
    {
        radio.Audio("ana", [1]);
        radio.Falar("ana");
        radio.Audio("bia", [2]);
        radio.Audio("ana", []);
        radio.Audio("ana", null);
        radio.Audio("ana", new byte[RadioDaEquipe.PacoteMaximo + 1]);
        Assert.DoesNotContain(transporte.Envios, envio => envio.Evento == "radio:audio");

        radio.Audio("ana", new byte[RadioDaEquipe.PacoteMaximo]);
        Assert.Equal(["bia"], transporte.Envios.Single(envio => envio.Evento == "radio:audio").Destinos);
    }

    [Fact]
    public void Sair_falando_libera_o_canal_e_sala_vazia_some()
    {
        radio.Falar("ana");
        radio.Sair("ana");
        Assert.True(radio.Falar("bia").Ok);
        radio.Sair("bia");
        Assert.Empty(radio.Visiveis(10, 1));
    }

    [Fact]
    public void Conversa_a_dois_so_aparece_para_os_dois()
    {
        transporte.Envios.Clear();
        radio.Entrar("ana", new PessoaDoRadio(1, 10, "Ana"), 7, [1, 2]);

        Assert.Contains(radio.Visiveis(10, 2), sala => sala.CanalId == 7);
        Assert.DoesNotContain(radio.Visiveis(10, 3), sala => sala.CanalId == 7);
        Assert.Empty(radio.Visiveis(11, 1));
        Assert.Equal(["company-10-user-1", "company-10-user-2"], transporte.Envios.Last().Destinos);
    }

    private sealed record Envio(IReadOnlyList<string> Destinos, string Evento, string Dados);

    private sealed class TransporteGravado : ITransporteDoRadio
    {
        public List<Envio> Envios { get; } = [];
        public void ParaSalas(IReadOnlyList<string> salas, string evento, object dados) => Envios.Add(new Envio(salas, evento, JsonSerializer.Serialize(dados)));
        public void ParaConexoes(IReadOnlyList<string> conexoes, string evento, object dados) => Envios.Add(new Envio(conexoes, evento, JsonSerializer.Serialize(dados)));
    }

    private sealed class RelogioManual : TimeProvider
    {
        public Action? Ultimo { get; private set; }

        public void Disparar() => Ultimo!();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Assert.Equal(RadioDaEquipe.TempoMaximo, dueTime);
            Ultimo = () => callback(state);
            return new TimerParado();
        }
    }

    private sealed class TimerParado : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;
        public void Dispose() { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
