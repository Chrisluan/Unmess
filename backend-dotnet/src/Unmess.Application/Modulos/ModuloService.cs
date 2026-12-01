using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Unmess.Application.Common;
using Unmess.Application.Usuarios;
using Unmess.Domain.Modulos;

namespace Unmess.Application.Modulos;

public sealed record ModuloResposta(
    [property: JsonPropertyName("key")] string Chave,
    [property: JsonPropertyName("label")] string Rotulo,
    [property: JsonPropertyName("description")] string Descricao,
    [property: JsonPropertyName("icon")] string Icone,
    [property: JsonPropertyName("order")] int Ordem,
    [property: JsonPropertyName("essential")] bool Essencial,
    [property: JsonPropertyName("dependsOn")] IReadOnlyList<string> DependeDe,
    [property: JsonPropertyName("enabled")] bool Ativo,
    [property: JsonPropertyName("config")] JsonElement? Configuracao);

public sealed record DadosDoModulo
{
    [JsonPropertyName("enabled")] public bool? Ativo { get; init; }
    [JsonPropertyName("config")] public JsonElement? Configuracao { get; init; }
}

public sealed class ModuloService(IUnmessDbContext db, IUsuarioAtual usuarioAtual, IMemoryCache cache, IRealtimePublisher realtime)
{
    public const string ErroNaoEncontrado = "ERR_MODULE_NOT_FOUND";
    public const string ErroEssencial = "ERR_MODULE_ESSENTIAL";
    public const string ErroExigidoPorOutro = "ERR_MODULE_REQUIRED_BY";
    public const string ErroDesativado = "ERR_MODULE_DISABLED";
    public const string ErroConfiguracaoInvalida = "ERR_MODULE_CONFIG_INVALID";
    public const int TamanhoMaximoDaConfiguracao = 16 * 1024;

    public async Task<IReadOnlyList<ModuloResposta>> ListarAsync(CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var registros = await RegistrosAsync(empresaId, cancellationToken);
        return CatalogoDeModulos.Todos
            .OrderBy(modulo => modulo.Ordem)
            .Select(modulo => Resposta(modulo, registros.GetValueOrDefault(modulo.Chave)))
            .ToList();
    }

    public async Task<bool> EstaAtivoAsync(string chave, CancellationToken cancellationToken) =>
        (await AtivosAsync(usuarioAtual.EmpresaIdObrigatoria(), cancellationToken)).Contains(chave);

    public async Task ExigirAsync(string chave, CancellationToken cancellationToken)
    {
        if (!await EstaAtivoAsync(chave, cancellationToken))
        {
            throw AppException.NotFound(ErroDesativado);
        }
    }

    public async Task<IReadOnlySet<string>> AtivosAsync(int empresaId, CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(ChaveDoCache(empresaId), out IReadOnlySet<string>? ativos) && ativos is not null)
        {
            return ativos;
        }

        var registros = await RegistrosAsync(empresaId, cancellationToken);
        ativos = CatalogoDeModulos.Todos
            .Where(modulo => Ativo(modulo, registros.GetValueOrDefault(modulo.Chave)))
            .Select(modulo => modulo.Chave)
            .ToHashSet();
        cache.Set(ChaveDoCache(empresaId), ativos, TimeSpan.FromMinutes(5));
        return ativos;
    }

    public async Task<ModuloResposta> AlterarAsync(string chave, DadosDoModulo dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var definicao = CatalogoDeModulos.Buscar(chave) ?? throw AppException.NotFound(ErroNaoEncontrado);
        var registros = await RegistrosRastreadosAsync(empresaId, cancellationToken);

        if (dados.Ativo is { } ativo)
        {
            if (ativo)
            {
                Ativar(definicao, registros, empresaId);
            }
            else
            {
                Desativar(definicao, registros, empresaId);
            }
        }

        if (dados.Configuracao is { } configuracao)
        {
            Registro(definicao, registros, empresaId).Configuracao = SerializarConfiguracao(configuracao);
        }

        await db.SaveChangesAsync(cancellationToken);
        await AvisarAsync(empresaId, cancellationToken);
        return Resposta(definicao, registros.GetValueOrDefault(chave));
    }

    public async Task AplicarAsync(int empresaId, IEnumerable<string> ativar, IEnumerable<string> desativar, CancellationToken cancellationToken)
    {
        var registros = await RegistrosRastreadosAsync(empresaId, cancellationToken);
        foreach (var chave in desativar)
        {
            if (CatalogoDeModulos.Buscar(chave) is { Essencial: false } definicao)
            {
                Registro(definicao, registros, empresaId).Ativo = false;
            }
        }
        foreach (var chave in ativar)
        {
            if (CatalogoDeModulos.Buscar(chave) is { } definicao)
            {
                Ativar(definicao, registros, empresaId);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await AvisarAsync(empresaId, cancellationToken);
    }

    private void Ativar(DefinicaoDeModulo definicao, Dictionary<string, ModuloDaEmpresa> registros, int empresaId)
    {
        foreach (var dependencia in definicao.DependeDe)
        {
            if (CatalogoDeModulos.Buscar(dependencia) is { } outra)
            {
                Ativar(outra, registros, empresaId);
            }
        }
        Registro(definicao, registros, empresaId).Ativo = true;
    }

    private void Desativar(DefinicaoDeModulo definicao, Dictionary<string, ModuloDaEmpresa> registros, int empresaId)
    {
        if (definicao.Essencial)
        {
            throw new AppException(ErroEssencial);
        }

        var dependente = CatalogoDeModulos.QueDependemDe(definicao.Chave)
            .FirstOrDefault(outro => Ativo(outro, registros.GetValueOrDefault(outro.Chave)));
        if (dependente is not null)
        {
            throw new AppException($"{ErroExigidoPorOutro}:{dependente.Chave}");
        }

        Registro(definicao, registros, empresaId).Ativo = false;
    }

    private ModuloDaEmpresa Registro(DefinicaoDeModulo definicao, Dictionary<string, ModuloDaEmpresa> registros, int empresaId)
    {
        if (registros.TryGetValue(definicao.Chave, out var existente))
        {
            return existente;
        }

        var novo = new ModuloDaEmpresa { EmpresaId = empresaId, Chave = definicao.Chave, Ativo = definicao.AtivoPorPadrao };
        db.ModulosDaEmpresa.Add(novo);
        registros[definicao.Chave] = novo;
        return novo;
    }

    public static bool Ativo(DefinicaoDeModulo definicao, ModuloDaEmpresa? registro) =>
        definicao.Essencial || (registro?.Ativo ?? definicao.AtivoPorPadrao);

    private static ModuloResposta Resposta(DefinicaoDeModulo definicao, ModuloDaEmpresa? registro) => new(
        definicao.Chave, definicao.Rotulo, definicao.Descricao, definicao.Icone, definicao.Ordem, definicao.Essencial, definicao.DependeDe,
        Ativo(definicao, registro), LerConfiguracao(registro?.Configuracao));

    private static JsonElement? LerConfiguracao(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var documento = JsonDocument.Parse(json);
            return documento.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? SerializarConfiguracao(JsonElement configuracao)
    {
        if (configuracao.ValueKind == JsonValueKind.Null)
        {
            return null;
        }
        if (configuracao.ValueKind != JsonValueKind.Object)
        {
            throw new AppException(ErroConfiguracaoInvalida);
        }

        var texto = configuracao.GetRawText();
        return texto.Length > TamanhoMaximoDaConfiguracao ? throw new AppException(ErroConfiguracaoInvalida) : texto;
    }

    private async Task<Dictionary<string, ModuloDaEmpresa>> RegistrosAsync(int empresaId, CancellationToken cancellationToken) =>
        await db.ModulosDaEmpresa.AsNoTracking().Where(item => item.EmpresaId == empresaId).ToDictionaryAsync(item => item.Chave, cancellationToken);

    private async Task<Dictionary<string, ModuloDaEmpresa>> RegistrosRastreadosAsync(int empresaId, CancellationToken cancellationToken) =>
        await db.ModulosDaEmpresa.Where(item => item.EmpresaId == empresaId).ToDictionaryAsync(item => item.Chave, cancellationToken);

    private async Task AvisarAsync(int empresaId, CancellationToken cancellationToken)
    {
        cache.Remove(ChaveDoCache(empresaId));
        await realtime.ToCompanyAsync(empresaId, "modules", new { action = "update" }, cancellationToken);
    }

    private static string ChaveDoCache(int empresaId) => $"modulos:{empresaId}";
}
