using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Unmess.Application.Common;
using Unmess.Application.Configuracoes;
using Unmess.Application.Permissoes;
using Unmess.Application.Setores;
using Unmess.Domain.Contatos;
using Unmess.Domain.Tickets;

namespace Unmess.Application.Tickets;

public enum ContagemDeNaoLidas
{
    Somar,
    Zerar,
    Manter
}

public sealed class AberturaDeTickets(
    IUnmessDbContext db,
    TicketService tickets,
    LeitorDeConfiguracoes configuracoes,
    ResolvedorDeSetor setores,
    ResolvedorDePermissoes permissoes,
    TimeProvider timeProvider,
    ILogger<AberturaDeTickets> logger)
{
    public async Task<Ticket> ObterOuCriarAsync(Contato contato, int conexaoId, ContagemDeNaoLidas contagem, Contato? contatoDoGrupo, CancellationToken cancellationToken)
    {
        var contatoDoTicket = contatoDoGrupo ?? contato;
        var empresaId = contatoDoTicket.EmpresaId ?? 0;

        var ticket = await db.Tickets.Where(item =>
                (item.Situacao == SituacoesDoTicket.Aberto || item.Situacao == SituacoesDoTicket.Pendente) &&
                item.ContatoId == contatoDoTicket.Id && item.ConexaoWhatsappId == conexaoId)
            .FirstOrDefaultAsync(cancellationToken);
        if (ticket is not null)
        {
            ticket.MensagensNaoLidas = NaoLidas(ticket, contagem);
            await db.SaveChangesAsync(cancellationToken);
            return await tickets.CarregarAsync(ticket.Id, null, cancellationToken);
        }

        if (contatoDoGrupo is not null)
        {
            ticket = await db.Tickets.Where(item => item.ContatoId == contatoDoGrupo.Id && item.ConexaoWhatsappId == conexaoId)
                .OrderByDescending(item => item.AtualizadoEm).FirstOrDefaultAsync(cancellationToken);
        }
        else
        {
            var janela = await configuracoes.LerNumeroAsync("reopenTicketWindowHours", empresaId, 2, cancellationToken);
            var agora = timeProvider.GetUtcNow();
            var limite = agora.AddHours(-janela);
            ticket = await db.Tickets.Where(item => item.AtualizadoEm >= limite && item.AtualizadoEm <= agora && item.ContatoId == contato.Id && item.ConexaoWhatsappId == conexaoId)
                .OrderByDescending(item => item.AtualizadoEm).FirstOrDefaultAsync(cancellationToken);
        }

        var ehGrupo = contatoDoGrupo is not null || contato.EhGrupo;
        var conhecido = contatoDoTicket.Conhecido;
        var somar = contagem == ContagemDeNaoLidas.Somar;
        var entrada = await setores.EntradaAsync(conexaoId, empresaId, !ehGrupo && !conhecido && somar, cancellationToken);

        var criado = ticket is null;
        if (ticket is null)
        {
            ticket = new Ticket { ContatoId = contatoDoTicket.Id, EhGrupo = ehGrupo, ConexaoWhatsappId = conexaoId, EmpresaId = empresaId };
            db.Tickets.Add(ticket);
        }
        ticket.Situacao = conhecido ? SituacoesDoTicket.Aberto : SituacoesDoTicket.Pendente;
        ticket.UsuarioId = null;
        ticket.SituacaoDeEncerramentoId = null;
        ticket.FilaId = entrada.FilaId;
        ticket.SaudacaoEnviada = !somar;
        ticket.MenuEnviadoEm = null;
        ticket.MenuTentativas = 0;
        ticket.MensagensNaoLidas = NaoLidasIniciais(contagem);

        await db.SaveChangesAsync(cancellationToken);
        if (criado)
        {
            await tickets.GarantirProtocoloAsync(ticket, cancellationToken);
        }
        if (!conhecido && !entrada.AguardaEscolha && contagem != ContagemDeNaoLidas.Manter)
        {
            await DistribuirAsync(ticket, cancellationToken);
        }

        return await tickets.CarregarAsync(ticket.Id, null, cancellationToken);
    }

    public static int NaoLidasIniciais(ContagemDeNaoLidas contagem) => contagem == ContagemDeNaoLidas.Somar ? 1 : 0;

    public static int NaoLidas(Ticket ticket, ContagemDeNaoLidas contagem) => contagem switch
    {
        ContagemDeNaoLidas.Somar => (ticket.MensagensNaoLidas ?? 0) + 1,
        ContagemDeNaoLidas.Zerar => 0,
        _ => ticket.MensagensNaoLidas ?? 0
    };

    public async Task DistribuirAsync(Ticket ticket, CancellationToken cancellationToken)
    {
        if (ticket.UsuarioId is not null || ticket.EhGrupo || ticket.EmpresaId is not { } empresaId ||
            !await configuracoes.LerBooleanoAsync("autoAssignTickets", empresaId, false, cancellationToken))
        {
            return;
        }

        if (ticket.FilaId is null && ticket.ConexaoWhatsappId is { } numeroId && (await setores.SetoresDoNumeroAsync(numeroId, empresaId, cancellationToken)).Count > 0)
        {
            return;
        }

        var candidatos = db.Usuarios.AsNoTracking().Where(usuario => usuario.EmpresaId == empresaId && usuario.Online);
        if (ticket.FilaId is { } filaId)
        {
            candidatos = candidatos.Where(usuario => usuario.Filas.Any(fila => fila.Id == filaId));
        }

        var pontuados = new List<(int UsuarioId, string Nome, int Abertos, DateTimeOffset UltimoEm)>();
        foreach (var usuario in await candidatos.ToListAsync(cancellationToken))
        {
            var acesso = await permissoes.ResolverAsync(usuario.Id, cancellationToken);
            if (!acesso.EhSuper && acesso.Escopos.GetValueOrDefault(Escopos.Conexao)?.Alcanca(ticket.ConexaoWhatsappId) != true)
            {
                continue;
            }

            var abertos = await db.Tickets.CountAsync(item => item.UsuarioId == usuario.Id && item.EmpresaId == empresaId &&
                                                              (item.Situacao == SituacoesDoTicket.Aberto || item.Situacao == SituacoesDoTicket.Pendente), cancellationToken);
            if (usuario.MaximoDeTicketsSimultaneos > 0 && abertos >= usuario.MaximoDeTicketsSimultaneos)
            {
                continue;
            }

            var ultimo = await db.Tickets.Where(item => item.UsuarioId == usuario.Id && item.EmpresaId == empresaId)
                .OrderByDescending(item => item.AtualizadoEm).Select(item => (DateTimeOffset?)item.AtualizadoEm).FirstOrDefaultAsync(cancellationToken);
            pontuados.Add((usuario.Id, usuario.Nome, abertos, ultimo ?? DateTimeOffset.MinValue));
        }

        if (pontuados.Count == 0)
        {
            logger.LogInformation("AutoAssign: no available agent for ticket {TicketId}", ticket.Id);
            return;
        }

        var escolhido = pontuados.OrderBy(item => item.Abertos).ThenBy(item => item.UltimoEm).First();
        ticket.UsuarioId = escolhido.UsuarioId;
        ticket.Situacao = SituacoesDoTicket.Aberto;
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("AutoAssign: ticket {TicketId} assigned to {Agent} ({Open} open chats)", ticket.Id, escolhido.Nome, escolhido.Abertos);
    }
}
