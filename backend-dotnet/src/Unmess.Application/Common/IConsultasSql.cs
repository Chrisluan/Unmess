namespace Unmess.Application.Common;

public interface IConsultasSql
{
    Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> ConsultarAsync(string sql, IReadOnlyDictionary<string, object?> parametros, CancellationToken cancellationToken);
}
