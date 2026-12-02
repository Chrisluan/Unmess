using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Permissoes;
using Unmess.Domain.Tickets;

namespace Unmess.Application.Tickets;

public enum MotivoDeBloqueio
{
    Nenhum,
    Conexao,
    Setor
}

public sealed record ContextoDeVisibilidade(
    [property: JsonPropertyName("viewAll")] bool VeTudo,
    [property: JsonPropertyName("isSuper")] bool EhSuper,
    [property: JsonPropertyName("userId")] int UsuarioId,
    [property: JsonPropertyName("queueIds")] IReadOnlyList<int> FilaIds,
    [property: JsonPropertyName("connection")] EscopoResolvido Conexao)
{
    [JsonPropertyName("setores")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ReferenciaComCor>? Setores { get; init; }

    [JsonIgnore]
    public bool VisaoTotal => EhSuper || VeTudo;

    public MotivoDeBloqueio Bloqueio(Ticket ticket)
    {
        if (EhSuper) return MotivoDeBloqueio.Nenhum;
        if (!Conexao.Alcanca(ticket.ConexaoWhatsappId)) return MotivoDeBloqueio.Conexao;
        return VeTudo || ticket.UsuarioId == UsuarioId || ticket.FilaId is null || ticket.EhGrupo
               || ticket.Contato?.Conhecido == true || FilaIds.Contains(ticket.FilaId.Value)
            ? MotivoDeBloqueio.Nenhum
            : MotivoDeBloqueio.Setor;
    }

    public IQueryable<Ticket> Restringir(IQueryable<Ticket> consulta)
    {
        if (EhSuper) return consulta;
        if (!Conexao.SemRestricao)
        {
            var negados = Conexao.Negados.ToList();
            var ids = Conexao.Ids.ToList();
            consulta = Conexao.Irrestrito
                ? consulta.Where(ticket => ticket.ConexaoWhatsappId == null || !negados.Contains(ticket.ConexaoWhatsappId.Value))
                : consulta.Where(ticket => ticket.ConexaoWhatsappId == null || ids.Contains(ticket.ConexaoWhatsappId.Value));
        }
        if (VeTudo) return consulta;

        var usuarioId = UsuarioId;
        var filas = FilaIds.ToList();
        return consulta.Where(ticket => ticket.UsuarioId == usuarioId || ticket.FilaId == null || ticket.EhGrupo
            || (ticket.Contato != null && ticket.Contato.Conhecido) || filas.Contains(ticket.FilaId.Value));
    }
}

public sealed class VisibilidadeDeTickets(IUnmessDbContext db, ResolvedorDePermissoes permissoes)
{
    public async Task<ContextoDeVisibilidade> MontarAsync(int usuarioId, CancellationToken cancellationToken)
    {
        var acesso = await permissoes.ResolverAsync(usuarioId, cancellationToken);
        var filas = await db.Usuarios.Where(usuario => usuario.Id == usuarioId)
            .SelectMany(usuario => usuario.Filas.Select(fila => fila.Id)).OrderBy(id => id).ToListAsync(cancellationToken);
        return new ContextoDeVisibilidade(acesso.Permissoes.Contains("tickets:viewAll"), acesso.EhSuper, usuarioId, filas,
            acesso.Escopos.GetValueOrDefault(Escopos.Conexao) ?? EscopoResolvido.Nenhum);
    }

    public async Task<IReadOnlyDictionary<string, object>> RegrasDasAbasAsync(int usuarioId, int empresaId, CancellationToken cancellationToken)
    {
        var contexto = await MontarAsync(usuarioId, cancellationToken);
        var visaoTotal = contexto.VisaoTotal;
        var ids = contexto.FilaIds.ToList();
        var setores = await db.Filas.AsNoTracking()
            .Where(fila => fila.EmpresaId == empresaId && (visaoTotal || ids.Contains(fila.Id)))
            .OrderBy(fila => fila.Nome).ThenBy(fila => fila.Id)
            .Select(fila => new ReferenciaComCor(fila.Id, fila.Nome, fila.Cor))
            .ToListAsync(cancellationToken);
        var resposta = RegrasDasAbas.Todas.ToDictionary(item => item.Key, item => (object)item.Value);
        resposta["visibilidade"] = contexto with { Setores = setores };
        return resposta;
    }
}

public static class TicketsAbertos
{
    public const string ErroOutroTicketAberto = "ERR_OTHER_OPEN_TICKET";

    public static async Task ExigirSemOutroAbertoAsync(this IUnmessDbContext db, int contatoId, int conexaoId, int? ignorarId, CancellationToken cancellationToken)
    {
        var ignorado = ignorarId ?? 0;
        var outro = await db.Tickets.Where(ticket => ticket.ContatoId == contatoId && ticket.ConexaoWhatsappId == conexaoId && ticket.Id != ignorado &&
                                                     (ticket.Situacao == SituacoesDoTicket.Aberto || ticket.Situacao == SituacoesDoTicket.Pendente))
            .Select(ticket => (int?)ticket.Id).FirstOrDefaultAsync(cancellationToken);
        if (outro is not null) throw new AppException(ErroOutroTicketAberto, 400, new { ticketId = outro });
    }
}
