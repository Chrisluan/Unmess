using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;

namespace Unmess.Api.Realtime;

public sealed class PresencaNoBoot(IServiceScopeFactory scopeFactory, ILogger<PresencaNoBoot> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IUnmessDbContext>();
            await db.Usuarios.Where(usuario => usuario.Online)
                .ExecuteUpdateAsync(setters => setters.SetProperty(usuario => usuario.Online, false), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Error resetting user presence");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
