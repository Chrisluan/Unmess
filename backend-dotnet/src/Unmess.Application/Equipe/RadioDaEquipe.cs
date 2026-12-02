using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using Unmess.Application.Common;

namespace Unmess.Application.Equipe;

public interface ITransporteDoRadio
{
    void ParaSalas(IReadOnlyList<string> salas, string evento, object dados);
    void ParaConexoes(IReadOnlyList<string> conexoes, string evento, object dados);
}

public sealed record PessoaDoRadio(int UsuarioId, int EmpresaId, string Nome);

public sealed record EstadoDoOuvinte
{
    [JsonPropertyName("muted")] public bool Mudo { get; init; }
    [JsonPropertyName("deaf")] public bool Surdo { get; init; }
}

public sealed record MembroDoRadio(
    [property: JsonPropertyName("userId")] int UsuarioId,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("muted")] bool Mudo,
    [property: JsonPropertyName("deaf")] bool Surdo);

public sealed record FalandoNoRadio(
    [property: JsonPropertyName("userId")] int UsuarioId,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("desde")] long Desde);

public sealed record RetratoDaSala(
    [property: JsonPropertyName("channelId")] int CanalId,
    [property: JsonPropertyName("falando")] FalandoNoRadio? Falando,
    [property: JsonPropertyName("membros")] IReadOnlyList<MembroDoRadio> Membros);

public sealed record RespostaDoAperto(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("erro"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Erro = null,
    [property: JsonPropertyName("por"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Por = null,
    [property: JsonPropertyName("limiteMs"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? LimiteMs = null);

public sealed class RadioDaEquipe(ITransporteDoRadio transporte, TimeProvider relogio)
{
    public static readonly TimeSpan TempoMaximo = TimeSpan.FromSeconds(60);
    public const int PacoteMaximo = 4096;

    private readonly Lock trava = new();
    private readonly Dictionary<(int EmpresaId, int CanalId), Sala> salas = [];
    private readonly Dictionary<string, Sala> salaDaConexao = [];

    private sealed class Ouvinte(string conexao, PessoaDoRadio pessoa)
    {
        public string Conexao { get; } = conexao;
        public PessoaDoRadio Pessoa { get; } = pessoa;
        public bool Mudo { get; set; }
        public bool Surdo { get; set; }
    }

    private sealed class Transmissao(Ouvinte ouvinte, long desde)
    {
        public Ouvinte Ouvinte { get; } = ouvinte;
        public long Desde { get; } = desde;
        public ITimer? Corte { get; set; }
    }

    private sealed class Sala(int empresaId, int canalId, IReadOnlyList<int>? participantes)
    {
        public int EmpresaId { get; } = empresaId;
        public int CanalId { get; } = canalId;
        public IReadOnlyList<int>? Participantes { get; } = participantes;
        public IReadOnlyList<string> Avisar { get; } = participantes is null
            ? [RealtimeRooms.Company(empresaId)]
            : participantes.Select(id => RealtimeRooms.User(empresaId, id)).ToList();
        public List<Ouvinte> Ouvintes { get; } = [];
        public Transmissao? Falando { get; set; }

        public Ouvinte? De(string conexao) => Ouvintes.FirstOrDefault(item => item.Conexao == conexao);

        public IReadOnlyList<string> Conexoes(string? exceto = null) =>
            Ouvintes.Where(item => item.Conexao != exceto).Select(item => item.Conexao).ToList();

        public RetratoDaSala Retrato() => new(
            CanalId,
            Falando is { } fala ? new FalandoNoRadio(fala.Ouvinte.Pessoa.UsuarioId, fala.Ouvinte.Pessoa.Nome, fala.Desde) : null,
            Ouvintes.Select(item => new MembroDoRadio(item.Pessoa.UsuarioId, item.Pessoa.Nome, item.Mudo, item.Surdo)).ToList());
    }

    public RetratoDaSala Entrar(string conexao, PessoaDoRadio pessoa, int canalId, IReadOnlyList<int>? participantes)
    {
        lock (trava)
        {
            SairDaSala(conexao);
            var outras = salaDaConexao
                .Where(item => item.Value.EmpresaId == pessoa.EmpresaId && item.Value.De(item.Key)?.Pessoa.UsuarioId == pessoa.UsuarioId)
                .Select(item => item.Key).ToList();
            foreach (var outra in outras)
            {
                SairDaSala(outra);
                transporte.ParaConexoes([outra], "radio:kicked", new { motivo = "outra-conexao" });
            }

            var chave = (pessoa.EmpresaId, canalId);
            if (!salas.TryGetValue(chave, out var sala))
            {
                salas[chave] = sala = new Sala(pessoa.EmpresaId, canalId, participantes);
            }
            sala.Ouvintes.Add(new Ouvinte(conexao, pessoa));
            salaDaConexao[conexao] = sala;
            Anunciar(sala);
            return sala.Retrato();
        }
    }

    public void Sair(string conexao)
    {
        lock (trava) SairDaSala(conexao);
    }

    public RespostaDoAperto Falar(string conexao)
    {
        lock (trava)
        {
            if (!Achar(conexao, out var sala, out var eu)) return new RespostaDoAperto(false, "fora-do-canal");
            if (eu.Mudo) return new RespostaDoAperto(false, "mudo");
            if (sala.Falando is { } atual && atual.Ouvinte != eu) return new RespostaDoAperto(false, "ocupado", atual.Ouvinte.Pessoa.Nome);
            if (sala.Falando is null)
            {
                var fala = new Transmissao(eu, relogio.GetUtcNow().ToUnixTimeMilliseconds());
                sala.Falando = fala;
                fala.Corte = relogio.CreateTimer(_ => Cortar(sala, fala), null, TempoMaximo, Timeout.InfiniteTimeSpan);
                transporte.ParaConexoes(sala.Conexoes(conexao), "radio:ptt",
                    new { channelId = sala.CanalId, userId = eu.Pessoa.UsuarioId, name = eu.Pessoa.Nome, falando = true });
                Anunciar(sala);
            }
            return new RespostaDoAperto(true, LimiteMs: (int)TempoMaximo.TotalMilliseconds);
        }
    }

    public void Soltar(string conexao)
    {
        lock (trava)
        {
            if (Achar(conexao, out var sala, out var eu) && sala.Falando?.Ouvinte == eu) Encerrar(sala, "solto");
        }
    }

    public void Audio(string conexao, byte[]? pacote)
    {
        if (pacote is null || pacote.Length is 0 or > PacoteMaximo) return;
        lock (trava)
        {
            if (!Achar(conexao, out var sala, out var eu) || sala.Falando?.Ouvinte != eu) return;
            transporte.ParaConexoes(sala.Conexoes(conexao), "radio:audio", new { u = eu.Pessoa.UsuarioId, d = pacote });
        }
    }

    public void Estado(string conexao, bool mudo, bool surdo)
    {
        lock (trava)
        {
            if (!Achar(conexao, out var sala, out var eu)) return;
            eu.Mudo = mudo;
            eu.Surdo = surdo;
            if (mudo && sala.Falando?.Ouvinte == eu) Encerrar(sala, "solto");
            Anunciar(sala);
        }
    }

    public IReadOnlyList<RetratoDaSala> Visiveis(int empresaId, int usuarioId)
    {
        lock (trava)
        {
            return salas.Values
                .Where(sala => sala.EmpresaId == empresaId && (sala.Participantes is null || sala.Participantes.Contains(usuarioId)))
                .Select(sala => sala.Retrato()).ToList();
        }
    }

    private void Cortar(Sala sala, Transmissao fala)
    {
        lock (trava)
        {
            if (sala.Falando == fala) Encerrar(sala, "tempo");
        }
    }

    private bool Achar(string conexao, [NotNullWhen(true)] out Sala? sala, [NotNullWhen(true)] out Ouvinte? ouvinte)
    {
        ouvinte = salaDaConexao.TryGetValue(conexao, out sala) ? sala.De(conexao) : null;
        return sala is not null && ouvinte is not null;
    }

    private void SairDaSala(string conexao)
    {
        if (!salaDaConexao.Remove(conexao, out var sala)) return;
        if (sala.De(conexao) is { } eu)
        {
            sala.Ouvintes.Remove(eu);
            if (sala.Falando?.Ouvinte == eu) Encerrar(sala, "saiu");
        }
        Anunciar(sala);
        if (sala.Ouvintes.Count == 0) salas.Remove((sala.EmpresaId, sala.CanalId));
    }

    private void Encerrar(Sala sala, string motivo)
    {
        if (sala.Falando is not { } fala) return;
        fala.Corte?.Dispose();
        sala.Falando = null;
        transporte.ParaConexoes(sala.Conexoes(), "radio:ptt",
            new { channelId = sala.CanalId, userId = fala.Ouvinte.Pessoa.UsuarioId, falando = false, motivo });
        if (motivo == "tempo") transporte.ParaConexoes([fala.Ouvinte.Conexao], "radio:tot", new { channelId = sala.CanalId });
        Anunciar(sala);
    }

    private void Anunciar(Sala sala) => transporte.ParaSalas(sala.Avisar, "radio:roster", sala.Retrato());
}
