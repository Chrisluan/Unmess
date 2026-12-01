using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Unmess.Application.Common;

namespace Unmess.Infrastructure.Database;

public sealed class ConsultasSql(UnmessDbContext db) : IConsultasSql
{
    public async Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> ConsultarAsync(string sql, IReadOnlyDictionary<string, object?> parametros, CancellationToken cancellationToken)
    {
        var conexao = db.Database.GetDbConnection();
        var abriu = conexao.State != System.Data.ConnectionState.Open;
        if (abriu) await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var comando = conexao.CreateCommand();
            comando.CommandText = sql;
            comando.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
            foreach (var (nome, valor) in parametros)
            {
                var parametro = comando.CreateParameter();
                parametro.ParameterName = "@" + nome;
                parametro.Value = valor ?? DBNull.Value;
                comando.Parameters.Add(parametro);
            }

            var linhas = new List<IReadOnlyDictionary<string, object?>>();
            await using var leitor = await comando.ExecuteReaderAsync(cancellationToken);
            while (await leitor.ReadAsync(cancellationToken))
            {
                var linha = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < leitor.FieldCount; i++)
                {
                    linha[leitor.GetName(i)] = await leitor.IsDBNullAsync(i, cancellationToken) ? null : leitor.GetValue(i);
                }
                linhas.Add(linha);
            }
            return linhas;
        }
        finally
        {
            if (abriu) await db.Database.CloseConnectionAsync();
        }
    }
}
