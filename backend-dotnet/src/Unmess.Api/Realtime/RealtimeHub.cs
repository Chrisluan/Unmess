using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Equipe;
using Unmess.Application.Usuarios;
using Unmess.Infrastructure.Database;

namespace Unmess.Api.Realtime;

[Authorize]
public sealed class RealtimeHub(
    IUsuarioAtual usuarioAtual,
    PresenceTracker presence,
    RoomMembership membership,
    RadioDaEquipe radio,
    IServiceScopeFactory scopeFactory,
    ILogger<RealtimeHub> logger) : Hub
{
    public const string Path = "/socket";

    public override async Task OnConnectedAsync()
    {
        var usuario = usuarioAtual.Obter();
        if (usuario?.EmpresaId is { } empresaId)
        {
            await JoinAsync(RealtimeRooms.Company(empresaId));
            await JoinAsync(RealtimeRooms.User(empresaId, usuario.Id));
            await JoinAsync(await PodeVerValoresAsync(usuario.Id) ? RealtimeRooms.ComValores(empresaId) : RealtimeRooms.SemValores(empresaId));
            if (presence.Connect(usuario.Id, Context.ConnectionId))
            {
                await SetPresenceAsync(usuario.Id, empresaId, true);
            }
        }

        logger.LogInformation("Client connected");
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        radio.Sair(Context.ConnectionId);
        membership.Disconnect(Context.ConnectionId);
        var usuario = usuarioAtual.Obter();
        if (usuario?.EmpresaId is { } empresaId && presence.Disconnect(usuario.Id, Context.ConnectionId))
        {
            await SetPresenceAsync(usuario.Id, empresaId, false);
        }

        logger.LogInformation("Client disconnected");
        await base.OnDisconnectedAsync(exception);
    }

    public Task JoinChatBox(string ticketId) =>
        usuarioAtual.Obter()?.EmpresaId is { } empresaId ? JoinAsync(RealtimeRooms.Ticket(empresaId, ticketId)) : Task.CompletedTask;

    public async Task LeaveChatBox(string ticketId)
    {
        if (usuarioAtual.Obter()?.EmpresaId is { } empresaId)
        {
            var room = RealtimeRooms.Ticket(empresaId, ticketId);
            membership.Leave(Context.ConnectionId, room);
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, room);
        }
    }

    public Task JoinNotification() =>
        usuarioAtual.Obter()?.EmpresaId is { } empresaId ? JoinAsync(RealtimeRooms.Notification(empresaId)) : Task.CompletedTask;

    public Task JoinTickets(string status) =>
        usuarioAtual.Obter()?.EmpresaId is { } empresaId ? JoinAsync(RealtimeRooms.Status(empresaId, status)) : Task.CompletedTask;

    [HubMethodName("radio:join")]
    public async Task<object> RadioEntrar(int canalId)
    {
        var invalido = new { ok = false, erro = "canal-invalido" };
        if (canalId <= 0 || usuarioAtual.Obter() is not { EmpresaId: { } empresaId } usuario) return invalido;

        Unmess.Domain.Equipe.CanalDaEquipe canal;
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            canal = await scope.ServiceProvider.GetRequiredService<ChatDaEquipeService>().CanalAcessivelAsync(canalId, empresaId, usuario.Id, Context.ConnectionAborted);
        }
        catch (AppException)
        {
            return invalido;
        }

        var participantes = canal.Tipo == "direct" ? ChatDaEquipeService.Participantes(canal) : null;
        var nome = string.IsNullOrEmpty(usuario.Nome) ? $"#{usuario.Id}" : usuario.Nome;
        var sala = radio.Entrar(Context.ConnectionId, new PessoaDoRadio(usuario.Id, empresaId, nome), canalId, participantes);
        if (Context.ConnectionAborted.IsCancellationRequested) radio.Sair(Context.ConnectionId);
        return new { ok = true, sala };
    }

    [HubMethodName("radio:leave")]
    public object RadioSair()
    {
        radio.Sair(Context.ConnectionId);
        return new { ok = true };
    }

    [HubMethodName("radio:ptt:start")]
    public RespostaDoAperto RadioFalar() => radio.Falar(Context.ConnectionId);

    [HubMethodName("radio:ptt:stop")]
    public void RadioSoltar() => radio.Soltar(Context.ConnectionId);

    [HubMethodName("radio:audio")]
    public void RadioAudio(byte[]? pacote) => radio.Audio(Context.ConnectionId, pacote);

    [HubMethodName("radio:state")]
    public void RadioEstado(EstadoDoOuvinte? estado) => radio.Estado(Context.ConnectionId, estado?.Mudo ?? false, estado?.Surdo ?? false);

    [HubMethodName("radio:rosters")]
    public object RadioSalas() => new
    {
        ok = true,
        salas = usuarioAtual.Obter() is { EmpresaId: { } empresaId } usuario ? radio.Visiveis(empresaId, usuario.Id) : []
    };

    private Task JoinAsync(string room)
    {
        membership.Join(Context.ConnectionId, room);
        return Groups.AddToGroupAsync(Context.ConnectionId, room);
    }

    private async Task<bool> PodeVerValoresAsync(int usuarioId)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var acesso = await scope.ServiceProvider.GetRequiredService<Unmess.Application.Permissoes.ResolvedorDePermissoes>().ResolverAsync(usuarioId, Context.ConnectionAborted);
            return acesso.Permissoes.Contains("crm:viewValues");
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not resolve value visibility");
            return false;
        }
    }

    private async Task SetPresenceAsync(int usuarioId, int empresaId, bool online)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<UnmessDbContext>();
            var clock = scope.ServiceProvider.GetRequiredService<DatabaseClock>();
            var usuario = await db.Usuarios.FirstOrDefaultAsync(item => item.Id == usuarioId);
            if (usuario is not null)
            {
                usuario.Online = online;
                usuario.VistoPorUltimoEm = clock.UtcNow();
                await db.SaveChangesAsync();
            }

            await Clients.Group(RealtimeRooms.Company(empresaId)).SendAsync("userPresence", new { userId = usuarioId, online });
        }
        catch (Exception exception) when (exception is DbUpdateException or InvalidOperationException)
        {
            logger.LogError(exception, "Error updating presence for user {UserId}", usuarioId);
        }
    }
}

public sealed class PresenceTracker
{
    private readonly ConcurrentDictionary<int, HashSet<string>> connections = new();

    public bool Connect(int userId, string connectionId)
    {
        var set = connections.GetOrAdd(userId, _ => []);
        lock (set)
        {
            var wasOffline = set.Count == 0;
            set.Add(connectionId);
            return wasOffline;
        }
    }

    public bool Disconnect(int userId, string connectionId)
    {
        if (!connections.TryGetValue(userId, out var set))
        {
            return false;
        }

        lock (set)
        {
            set.Remove(connectionId);
            if (set.Count > 0)
            {
                return false;
            }

            connections.TryRemove(userId, out _);
            return true;
        }
    }
}
