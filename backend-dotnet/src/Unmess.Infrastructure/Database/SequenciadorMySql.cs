using Microsoft.EntityFrameworkCore;
using Unmess.Application.Crm;

namespace Unmess.Infrastructure.Database;

public sealed class SequenciadorMySql(UnmessDbContext db, TimeProvider relogio) : ISequenciador
{
    public async Task<int> ProximoAsync(int empresaId, string tipo, CancellationToken cancellationToken)
    {
        var agora = relogio.GetUtcNow().UtcDateTime;
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO Sequences (companyId, kind, lastNumber, createdAt, updatedAt) VALUES ({empresaId}, {tipo}, 0, {agora}, {agora}) ON DUPLICATE KEY UPDATE id = id",
                cancellationToken);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE Sequences SET lastNumber = LAST_INSERT_ID(lastNumber + 1), updatedAt = {agora} WHERE companyId = {empresaId} AND kind = {tipo}",
                cancellationToken);
            var numero = await db.Database.SqlQueryRaw<ulong>("SELECT LAST_INSERT_ID() AS Value").ToListAsync(cancellationToken);
            return (int)numero[0];
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
