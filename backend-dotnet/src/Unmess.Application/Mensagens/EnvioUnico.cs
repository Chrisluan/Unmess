using System.Collections.Concurrent;

namespace Unmess.Application.Mensagens;

public sealed class EnvioUnico(TimeProvider timeProvider)
{
    public static readonly TimeSpan Validade = TimeSpan.FromMinutes(5);
    public const int Limite = 5000;

    private sealed record Registro(Lazy<Task<MensagensEnviadas>> Envio, DateTimeOffset CriadoEm);

    private readonly ConcurrentDictionary<string, Registro> registros = new(StringComparer.Ordinal);

    public async Task<MensagensEnviadas> ExecutarAsync(string? chave, Func<Task<MensagensEnviadas>> acao)
    {
        if (string.IsNullOrEmpty(chave))
        {
            return await acao();
        }

        Limpar();
        var registro = registros.GetOrAdd(chave, _ => new Registro(new Lazy<Task<MensagensEnviadas>>(acao), timeProvider.GetUtcNow()));
        try
        {
            return await registro.Envio.Value;
        }
        catch
        {
            registros.TryRemove(new KeyValuePair<string, Registro>(chave, registro));
            throw;
        }
    }

    private void Limpar()
    {
        var limite = timeProvider.GetUtcNow() - Validade;
        foreach (var item in registros.Where(item => item.Value.CriadoEm < limite))
        {
            registros.TryRemove(item);
        }

        var excedente = registros.Count - Limite;
        if (excedente > 0)
        {
            foreach (var item in registros.OrderBy(item => item.Value.CriadoEm).Take(excedente))
            {
                registros.TryRemove(item);
            }
        }
    }
}
