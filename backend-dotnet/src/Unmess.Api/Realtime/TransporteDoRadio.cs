using Microsoft.AspNetCore.SignalR;
using Unmess.Application.Equipe;

namespace Unmess.Api.Realtime;

public sealed class TransporteDoRadio(IHubContext<RealtimeHub> hub, ILogger<TransporteDoRadio> logger) : ITransporteDoRadio
{
    public void ParaSalas(IReadOnlyList<string> salas, string evento, object dados) =>
        Acompanhar(hub.Clients.Groups(salas).SendAsync(evento, dados), evento);

    public void ParaConexoes(IReadOnlyList<string> conexoes, string evento, object dados)
    {
        if (conexoes.Count > 0) Acompanhar(hub.Clients.Clients(conexoes).SendAsync(evento, dados), evento);
    }

    private void Acompanhar(Task envio, string evento)
    {
        if (envio.IsCompletedSuccessfully) return;
        envio.ContinueWith(
            falha => logger.LogWarning(falha.Exception, "radio: falha ao enviar {Evento}", evento),
            CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
    }
}
