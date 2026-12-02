using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Tickets;
using Unmess.Application.Usuarios;
using Unmess.Domain.Filas;

namespace Unmess.Application.Filas;

public sealed record NumeroDaFila(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("status")] string? Situacao);

public sealed record FilaResposta(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("color")] string Cor,
    [property: JsonPropertyName("greetingMessage")] string? MensagemDeSaudacao,
    [property: JsonPropertyName("isDefault")] bool Padrao,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CriadoEm,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset AtualizadoEm,
    [property: JsonPropertyName("companyId")] int? EmpresaId)
{
    [JsonPropertyName("whatsapps")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<NumeroDaFila>? Numeros { get; init; }

    [JsonPropertyName("users")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ReferenciaSimples>? Usuarios { get; init; }

    public static FilaResposta De(Fila fila) => new(
        fila.Id, fila.Nome, fila.Cor, fila.MensagemDeSaudacao, fila.Padrao, fila.CriadoEm, fila.AtualizadoEm, fila.EmpresaId);

    public static FilaResposta ComVinculos(Fila fila) => De(fila) with
    {
        Numeros = fila.Conexoes.Where(conexao => conexao.EmpresaId == fila.EmpresaId).OrderBy(conexao => conexao.Nome, StringComparer.OrdinalIgnoreCase)
            .Select(conexao => new NumeroDaFila(conexao.Id, conexao.Nome, conexao.Situacao)).ToList(),
        Usuarios = fila.Usuarios.Where(usuario => usuario.EmpresaId == fila.EmpresaId).OrderBy(usuario => usuario.Nome, StringComparer.OrdinalIgnoreCase)
            .Select(usuario => new ReferenciaSimples(usuario.Id, usuario.Nome)).ToList()
    };
}

public sealed record DadosDaFila
{
    [JsonPropertyName("name")] public JsonElement Nome { get; init; }
    [JsonPropertyName("color")] public JsonElement Cor { get; init; }
    [JsonPropertyName("greetingMessage")] public JsonElement MensagemDeSaudacao { get; init; }
    [JsonPropertyName("isDefault")] public JsonElement Padrao { get; init; }
}

public sealed partial class FilaService(
    IUnmessDbContext db,
    IUsuarioAtual usuarioAtual,
    IRealtimePublisher realtime,
    Consistencia.MotorDeConsistencia consistencia,
    TimeProvider timeProvider)
{
    public const string ErroNomeInvalido = "ERR_QUEUE_INVALID_NAME";
    public const string ErroNomeDuplicado = "ERR_QUEUE_NAME_ALREADY_EXISTS";
    public const string ErroCorInvalida = "ERR_QUEUE_INVALID_COLOR";
    public const string ErroNaoEncontrada = "ERR_QUEUE_NOT_FOUND";
    public const string ErroDestinoInvalido = "ERR_QUEUE_INVALID_TARGET";

    [GeneratedRegex("^#([0-9a-f]{3}|[0-9a-f]{6})$", RegexOptions.IgnoreCase)]
    private static partial Regex CorValida();

    public async Task<IReadOnlyList<FilaResposta>> ListarAsync(CancellationToken cancellationToken) =>
        await ListarAsync(usuarioAtual.EmpresaIdObrigatoria(), null, cancellationToken);

    public async Task<FilaResposta> MostrarAsync(int id, CancellationToken cancellationToken) =>
        FilaResposta.De(await BuscarAsync(id, usuarioAtual.EmpresaIdObrigatoria(), cancellationToken));

    public async Task<FilaResposta> CriarAsync(DadosDaFila dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var (fila, anteriores) = await consistencia.ComConsistenciaAsync(empresaId, Consistencia.Gatilhos.Fila, async () =>
        {
            var nome = await NomeAsync(dados.Nome, empresaId, 0, cancellationToken);
            var cor = Cor(dados.Cor);
            var padrao = dados.Padrao.ValueKind == JsonValueKind.True;
            List<int> padroes = padrao ? await DesmarcarPadraoAsync(empresaId, 0, cancellationToken) : [];
            var nova = new Fila { Nome = nome, Cor = cor, MensagemDeSaudacao = Texto(dados.MensagemDeSaudacao), Padrao = padrao, EmpresaId = empresaId };
            db.Filas.Add(nova);
            await db.SaveChangesAsync(cancellationToken);
            return (nova, padroes);
        }, cancellationToken);
        return await AvisarAsync(fila, anteriores, empresaId, cancellationToken);
    }

    public async Task<FilaResposta> AtualizarAsync(int id, DadosDaFila dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var (fila, anteriores) = await consistencia.ComConsistenciaAsync(empresaId, Consistencia.Gatilhos.Fila, async () =>
        {
            var encontrada = await BuscarAsync(id, empresaId, cancellationToken);
            var nome = Informado(dados.Nome) ? await NomeAsync(dados.Nome, empresaId, id, cancellationToken) : encontrada.Nome;
            var cor = Informado(dados.Cor) ? Cor(dados.Cor) : encontrada.Cor;
            List<int> padroes = dados.Padrao.ValueKind == JsonValueKind.True ? await DesmarcarPadraoAsync(empresaId, id, cancellationToken) : [];
            encontrada.Nome = nome;
            encontrada.Cor = cor;
            if (Informado(dados.MensagemDeSaudacao)) encontrada.MensagemDeSaudacao = Texto(dados.MensagemDeSaudacao);
            if (Informado(dados.Padrao)) encontrada.Padrao = dados.Padrao.ValueKind == JsonValueKind.True;
            await db.SaveChangesAsync(cancellationToken);
            return (encontrada, padroes);
        }, cancellationToken);
        return await AvisarAsync(fila, anteriores, empresaId, cancellationToken);
    }

    public async Task RemoverAsync(int id, string? destino, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        await consistencia.ComConsistenciaAsync(empresaId, Consistencia.Gatilhos.Fila, async () =>
        {
            var fila = await db.Filas.Include(item => item.Usuarios).Include(item => item.Conexoes)
                           .FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken)
                       ?? throw new AppException(ErroNaoEncontrada);
            var destinoId = await DestinoAsync(fila, destino, empresaId, cancellationToken);
            var agora = timeProvider.GetUtcNow();
            await db.Tickets.Where(ticket => ticket.EmpresaId == empresaId && ticket.FilaId == id &&
                                             (ticket.Situacao == SituacoesDoTicket.Aberto || ticket.Situacao == SituacoesDoTicket.Pendente))
                .ExecuteUpdateAsync(campos => campos.SetProperty(ticket => ticket.FilaId, destinoId).SetProperty(ticket => ticket.AtualizadoEm, agora), cancellationToken);
            await db.Tickets.Where(ticket => ticket.EmpresaId == empresaId && ticket.FilaId == id)
                .ExecuteUpdateAsync(campos => campos.SetProperty(ticket => ticket.FilaId, (int?)null).SetProperty(ticket => ticket.AtualizadoEm, agora), cancellationToken);
            fila.Usuarios.Clear();
            fila.Conexoes.Clear();
            db.Filas.Remove(fila);
            await db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
        await realtime.ToCompanyAsync(empresaId, "queue", new { action = "delete", queueId = id }, cancellationToken);
    }

    private async Task<IReadOnlyList<FilaResposta>> ListarAsync(int empresaId, List<int>? ids, CancellationToken cancellationToken)
    {
        var consulta = db.Filas.AsNoTracking().Include(fila => fila.Conexoes).Include(fila => fila.Usuarios).Where(fila => fila.EmpresaId == empresaId);
        if (ids is not null) consulta = consulta.Where(fila => ids.Contains(fila.Id));
        return (await consulta.OrderBy(fila => fila.Nome).ThenBy(fila => fila.Id).ToListAsync(cancellationToken)).Select(FilaResposta.ComVinculos).ToList();
    }

    private async Task<FilaResposta> AvisarAsync(Fila fila, List<int> anteriores, int empresaId, CancellationToken cancellationToken)
    {
        var alteradas = await ListarAsync(empresaId, [fila.Id, .. anteriores], cancellationToken);
        foreach (var alterada in alteradas)
        {
            await realtime.ToCompanyAsync(empresaId, "queue", new { action = "update", queue = alterada }, cancellationToken);
        }
        return alteradas.First(item => item.Id == fila.Id);
    }

    private async Task<string> NomeAsync(JsonElement valor, int empresaId, int ignorarId, CancellationToken cancellationToken)
    {
        var nome = Texto(valor) ?? string.Empty;
        if (nome.Length is < 2 or > 50) throw new AppException(ErroNomeInvalido);
        var minusculo = nome.ToLowerInvariant();
        return await db.Filas.AnyAsync(fila => fila.EmpresaId == empresaId && fila.Nome.ToLower() == minusculo && fila.Id != ignorarId, cancellationToken)
            ? throw new AppException(ErroNomeDuplicado)
            : nome;
    }

    private static string Cor(JsonElement valor)
    {
        var cor = Texto(valor) ?? string.Empty;
        return CorValida().IsMatch(cor) ? cor : throw new AppException(ErroCorInvalida);
    }

    private async Task<List<int>> DesmarcarPadraoAsync(int empresaId, int exceto, CancellationToken cancellationToken)
    {
        var padroes = await db.Filas.Where(fila => fila.EmpresaId == empresaId && fila.Padrao && fila.Id != exceto).ToListAsync(cancellationToken);
        foreach (var fila in padroes) fila.Padrao = false;
        await db.SaveChangesAsync(cancellationToken);
        return padroes.Select(fila => fila.Id).ToList();
    }

    private async Task<int?> DestinoAsync(Fila fila, string? destino, int empresaId, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(destino))
        {
            if (!int.TryParse(destino, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var destinoId) || destinoId == fila.Id)
            {
                throw new AppException(ErroDestinoInvalido);
            }
            return (await BuscarAsync(destinoId, empresaId, cancellationToken)).Id;
        }
        return await db.Filas.Where(item => item.EmpresaId == empresaId && item.Padrao && item.Id != fila.Id).Select(item => (int?)item.Id).FirstOrDefaultAsync(cancellationToken);
    }

    private static bool Informado(JsonElement valor) => valor.ValueKind != JsonValueKind.Undefined;

    private static string? Texto(JsonElement valor) => valor.ValueKind == JsonValueKind.String ? valor.GetString()!.Trim() : null;

    private async Task<Fila> BuscarAsync(int id, int empresaId, CancellationToken cancellationToken) =>
        await db.Filas.FirstOrDefaultAsync(fila => fila.Id == id && fila.EmpresaId == empresaId, cancellationToken)
        ?? throw new AppException(ErroNaoEncontrada);
}
