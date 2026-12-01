using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Usuarios;
using Unmess.Domain.Conexoes;
using Unmess.Domain.Tickets;

namespace Unmess.Application.Canais;

public sealed record JanelaResposta(
    [property: JsonPropertyName("ticketId")] int TicketId,
    [property: JsonPropertyName("whatsappId")] int? ConexaoId,
    [property: JsonPropertyName("channelType")] string Canal,
    [property: JsonPropertyName("capabilities")] CapacidadesDoCanal Capacidades,
    [property: JsonPropertyName("open")] bool Aberta,
    [property: JsonPropertyName("lastInboundAt")] DateTimeOffset? UltimaRecebidaEm,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset? FechaEm);

public sealed class JanelaDeAtendimento(IUnmessDbContext db, IUsuarioAtual usuarioAtual, TimeProvider relogio)
{
    public const string ErroJanelaFechada = "ERR_WHATSAPP_WINDOW_CLOSED";
    public const string ErroRecursoIndisponivel = "ERR_CHANNEL_NOT_SUPPORTED";
    public const string ErroTicketNaoEncontrado = "ERR_NO_TICKET_FOUND";

    public static readonly TimeSpan Duracao = TimeSpan.FromHours(24);

    public async Task<JanelaResposta> ObterAsync(int ticketId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var ticket = await db.Tickets.AsNoTracking().FirstOrDefaultAsync(item => item.Id == ticketId && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound(ErroTicketNaoEncontrado);
        return await CalcularAsync(ticket, cancellationToken);
    }

    public async Task<JanelaResposta> CalcularAsync(Ticket ticket, CancellationToken cancellationToken)
    {
        var canal = await CanalAsync(ticket.ConexaoWhatsappId, cancellationToken);
        var capacidades = CapacidadesDoCanal.Do(canal);
        if (!capacidades.JanelaDeAtendimento)
        {
            return new JanelaResposta(ticket.Id, ticket.ConexaoWhatsappId, canal, capacidades, true, null, null);
        }

        var ultima = await db.Mensagens.AsNoTracking()
            .Where(mensagem => mensagem.TicketId == ticket.Id && !mensagem.DeMim)
            .OrderByDescending(mensagem => mensagem.CriadoEm)
            .Select(mensagem => (DateTimeOffset?)mensagem.CriadoEm)
            .FirstOrDefaultAsync(cancellationToken);
        var fecha = ultima + Duracao;
        return new JanelaResposta(ticket.Id, ticket.ConexaoWhatsappId, canal, capacidades, fecha > relogio.GetUtcNow(), ultima, fecha);
    }

    public async Task ExigirAbertaAsync(Ticket ticket, CancellationToken cancellationToken)
    {
        if (!(await CalcularAsync(ticket, cancellationToken)).Aberta)
        {
            throw new AppException(ErroJanelaFechada);
        }
    }

    public async Task ExigirAsync(Ticket ticket, Func<CapacidadesDoCanal, bool> recurso, CancellationToken cancellationToken)
    {
        if (!recurso(CapacidadesDoCanal.Do(await CanalAsync(ticket.ConexaoWhatsappId, cancellationToken))))
        {
            throw new AppException(ErroRecursoIndisponivel);
        }
    }

    private async Task<string> CanalAsync(int? conexaoId, CancellationToken cancellationToken) =>
        conexaoId is null
            ? CanaisDeWhatsapp.Unmess
            : await db.ConexoesWhatsapp.AsNoTracking().Where(conexao => conexao.Id == conexaoId).Select(conexao => conexao.Canal).FirstOrDefaultAsync(cancellationToken)
              ?? CanaisDeWhatsapp.Unmess;
}
