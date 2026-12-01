using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Usuarios;
using Unmess.Domain.Configuracoes;

namespace Unmess.Application.Configuracoes;

public sealed record ConfiguracaoResposta(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("key")] string Chave,
    [property: JsonPropertyName("value")] string Valor,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CriadoEm,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset AtualizadoEm,
    [property: JsonPropertyName("companyId")] int? EmpresaId)
{
    public static ConfiguracaoResposta De(Configuracao configuracao) => new(
        configuracao.Id, configuracao.Chave, configuracao.Valor, configuracao.CriadoEm, configuracao.AtualizadoEm, configuracao.EmpresaId);
}

public sealed record DadosDaConfiguracao
{
    [JsonPropertyName("value")] public JsonElement Valor { get; init; }
}

public sealed class LeitorDeConfiguracoes(IUnmessDbContext db)
{
    public async Task<string> LerAsync(string chave, int empresaId, string padrao, CancellationToken cancellationToken)
    {
        var valor = await db.Configuracoes.AsNoTracking()
            .Where(item => item.Chave == chave && item.EmpresaId == empresaId)
            .Select(item => item.Valor)
            .FirstOrDefaultAsync(cancellationToken);
        return valor ?? padrao;
    }

    public async Task<bool> LerBooleanoAsync(string chave, int empresaId, bool padrao, CancellationToken cancellationToken)
    {
        var valor = await LerAsync(chave, empresaId, padrao ? "enabled" : "disabled", cancellationToken);
        return valor is "enabled" or "true";
    }

    public async Task<double> LerNumeroAsync(string chave, int empresaId, double padrao, CancellationToken cancellationToken)
    {
        var valor = await LerAsync(chave, empresaId, padrao.ToString(CultureInfo.InvariantCulture), cancellationToken);
        return double.TryParse(valor, NumberStyles.Float, CultureInfo.InvariantCulture, out var numero) && double.IsFinite(numero) ? numero : padrao;
    }
}

public sealed class ConfiguracaoService(
    IUnmessDbContext db,
    IUsuarioAtual usuarioAtual,
    LeitorDeConfiguracoes leitor,
    IRealtimePublisher realtime,
    Consistencia.MotorDeConsistencia consistencia,
    Produtos.RecalculoDePrecos recalculo)
{
    private static readonly string[] ChavesDePreco = ["precoModo", "precoPercentual"];

    public const string ChaveDoTokenDeApi = "userApiToken";

    private static readonly IReadOnlyList<(string Chave, string Padrao)> ConfiguracoesDeAtendimento =
    [
        ("signMessages", "enabled"),
        ("notificationSound", "enabled"),
        ("allowAgentSeeAllTickets", "disabled"),
        ("requireClosingStatus", "disabled"),
        ("autoAssignTickets", "disabled")
    ];

    public async Task<IReadOnlyList<ConfiguracaoResposta>> ListarAsync(CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var configuracoes = await db.Configuracoes.AsNoTracking().Where(item => item.EmpresaId == empresaId).ToListAsync(cancellationToken);
        return configuracoes.Select(ConfiguracaoResposta.De).ToList();
    }

    public async Task<IReadOnlyDictionary<string, string>> AtendimentoAsync(CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var resultado = new Dictionary<string, string>();
        foreach (var (chave, padrao) in ConfiguracoesDeAtendimento)
        {
            resultado[chave] = await leitor.LerAsync(chave, empresaId, padrao, cancellationToken);
        }
        return resultado;
    }

    public async Task<ConfiguracaoResposta> AtualizarAsync(string chave, DadosDaConfiguracao dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var valor = CatalogoDeConfiguracoes.Normalizar(chave, dados.Valor);
        var configuracao = await consistencia.ComConsistenciaAsync(empresaId, Consistencia.Gatilhos.Configuracao,
            async () =>
            {
                var gravada = await GravarAsync(empresaId, chave, valor, cancellationToken);
                if (ChavesDePreco.Contains(chave)) await recalculo.RecalcularAsync(empresaId, null, true, cancellationToken);
                return gravada;
            }, cancellationToken);
        var resposta = ConfiguracaoResposta.De(configuracao);
        await realtime.ToCompanyAsync(empresaId, "settings", new { action = "update", setting = resposta }, cancellationToken);
        return resposta;
    }

    public async Task<ConfiguracaoResposta> GerarTokenDeApiAsync(CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var configuracao = await GravarAsync(empresaId, ChaveDoTokenDeApi, Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)), cancellationToken);
        var resposta = ConfiguracaoResposta.De(configuracao);
        await realtime.ToCompanyAsync(empresaId, "settings", new { action = "update", setting = resposta }, cancellationToken);
        return resposta;
    }

    public async Task<object> SaudeAsync(CancellationToken cancellationToken) =>
        new { problemas = await consistencia.SaudeAsync(usuarioAtual.EmpresaIdObrigatoria()) };

    private async Task<Configuracao> GravarAsync(int empresaId, string chave, string valor, CancellationToken cancellationToken)
    {
        var configuracao = await db.Configuracoes.FirstOrDefaultAsync(item => item.Chave == chave && item.EmpresaId == empresaId, cancellationToken);
        if (configuracao is null)
        {
            configuracao = new Configuracao { Chave = chave, Valor = valor, EmpresaId = empresaId };
            db.Configuracoes.Add(configuracao);
        }
        else
        {
            configuracao.Valor = valor;
        }

        await db.SaveChangesAsync(cancellationToken);
        return configuracao;
    }
}
