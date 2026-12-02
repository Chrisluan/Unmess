using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Unmess.Application.Canais;
using Unmess.Application.Common;
using Unmess.Application.Setores;
using Unmess.Application.Usuarios;
using Unmess.Application.WhatsappGateway;
using Unmess.Domain.Conexoes;

namespace Unmess.Application.Conexoes;

public sealed record FilaDaConexao(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("color")] string Cor,
    [property: JsonPropertyName("greetingMessage")] string? MensagemDeSaudacao,
    [property: JsonPropertyName("isDefault")] bool Padrao);

public sealed record ConexaoResposta(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("number")] string? Numero,
    [property: JsonPropertyName("status")] string? Situacao,
    [property: JsonPropertyName("battery")] string? Bateria,
    [property: JsonPropertyName("plugged")] bool? Carregando,
    [property: JsonPropertyName("retries")] int Tentativas,
    [property: JsonPropertyName("greetingMessage")] string? MensagemDeSaudacao,
    [property: JsonPropertyName("farewellMessage")] string? MensagemDeDespedida,
    [property: JsonPropertyName("isDefault")] bool Padrao,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CriadoEm,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset AtualizadoEm,
    [property: JsonPropertyName("companyId")] int? EmpresaId)
{
    [JsonPropertyName("queues")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<FilaDaConexao>? Filas { get; init; }

    [JsonPropertyName("qrcode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public JsonElement? QrCode { get; init; }

    [JsonPropertyName("channelType")]
    public string Canal { get; init; } = CanaisDeWhatsapp.Unmess;

    [JsonPropertyName("externalId")]
    public string? IdExterno { get; init; }

    [JsonPropertyName("businessAccountId")]
    public string? ContaComercialId { get; init; }

    [JsonPropertyName("capabilities")]
    public CapacidadesDoCanal Capacidades => CapacidadesDoCanal.Do(Canal);

    public static ConexaoResposta De(ConexaoWhatsapp conexao, bool comFilas = true, bool comQrCode = true) => new(
        conexao.Id, conexao.Nome, conexao.Numero, conexao.Situacao, conexao.Bateria, conexao.Carregando,
        conexao.Tentativas, conexao.MensagemDeSaudacao, conexao.MensagemDeDespedida, conexao.Padrao, conexao.CriadoEm, conexao.AtualizadoEm, conexao.EmpresaId)
    {
        Canal = conexao.Canal,
        QrCode = comQrCode ? JsonSerializer.SerializeToElement(conexao.QrCode) : null,
        IdExterno = conexao.IdExterno,
        ContaComercialId = conexao.ContaComercialId,
        Filas = comFilas
            ? conexao.Filas.OrderBy(fila => fila.Nome).Select(fila => new FilaDaConexao(fila.Id, fila.Nome, fila.Cor, fila.MensagemDeSaudacao, fila.Padrao)).ToList()
            : null
    };
}

public sealed record DadosDaConexao
{
    [JsonPropertyName("name")] public string? Nome { get; init; }
    [JsonPropertyName("isDefault")] public bool? Padrao { get; init; }
    [JsonPropertyName("greetingMessage")] public JsonElement MensagemDeSaudacao { get; init; }
    [JsonPropertyName("farewellMessage")] public JsonElement MensagemDeDespedida { get; init; }
    [JsonPropertyName("queueIds")] public List<int>? FilaIds { get; init; }
}

public sealed record DadosDaConexaoOficial
{
    [JsonPropertyName("name")] public string? Nome { get; init; }
    [JsonPropertyName("phoneNumberId")] public string? IdDoNumero { get; init; }
    [JsonPropertyName("businessAccountId")] public string? ContaComercialId { get; init; }
    [JsonPropertyName("accessToken")] public string? TokenDeAcesso { get; init; }
    [JsonPropertyName("appSecret")] public string? SegredoDoApp { get; init; }
    [JsonPropertyName("verifyToken")] public string? TokenDeVerificacao { get; init; }
    [JsonPropertyName("greetingMessage")] public string? MensagemDeSaudacao { get; init; }
    [JsonPropertyName("farewellMessage")] public string? MensagemDeDespedida { get; init; }
    [JsonPropertyName("queueIds")] public List<int>? FilaIds { get; init; }
}

public static class SituacoesDaConexao
{
    public const string Abrindo = "OPENING";
    public const string QrCode = "qrcode";
    public const string Conectada = "CONNECTED";
    public const string Desconectada = "DISCONNECTED";
    public const string Duplicada = "DUPLICATED";
}

public sealed class ConexaoService(
    IUnmessDbContext db,
    IUsuarioAtual usuarioAtual,
    IWhatsappGateway gateway,
    IRealtimePublisher realtime,
    ResolvedorDeSetor setores,
    IOptions<OpcoesDosCanais> canais,
    ILogger<ConexaoService> logger)
{
    public const string ErroCredenciaisOficiais = "ERR_CLOUD_CREDENTIALS_REQUIRED";
    public const string ErroConfiguracaoOficial = "ERR_CLOUD_CONFIG_FAILED";
    public const string ErroRecursoDoCanal = JanelaDeAtendimento.ErroRecursoIndisponivel;

    public const string ErroNaoEncontrada = "ERR_NO_WAPP_FOUND";
    public const string ErroSaudacaoObrigatoria = "ERR_WAPP_GREETING_REQUIRED";
    public const string ErroNomeEmUso = "This whatsapp name is already used.";

    public async Task<IReadOnlyList<ConexaoResposta>> ListarAsync(CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var conexoes = await db.ConexoesWhatsapp.AsNoTracking().Include(conexao => conexao.Filas).Where(conexao => conexao.EmpresaId == empresaId).ToListAsync(cancellationToken);
        return conexoes.Select(conexao => ConexaoResposta.De(conexao)).ToList();
    }

    public async Task<ConexaoResposta> MostrarAsync(int id, CancellationToken cancellationToken) =>
        ConexaoResposta.De(await BuscarAsync(id, usuarioAtual.EmpresaIdObrigatoria(), cancellationToken));

    public async Task<ConexaoResposta> CriarAsync(DadosDaConexao dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        Validation.Required(dados.Nome, "name");
        Validation.MinLength(dados.Nome, "name", 2);
        if (await db.ConexoesWhatsapp.AnyAsync(conexao => conexao.Nome == dados.Nome && conexao.EmpresaId == empresaId, cancellationToken))
        {
            throw new AppException(ErroNomeEmUso);
        }

        var primeira = !await db.ConexoesWhatsapp.AnyAsync(conexao => conexao.EmpresaId == empresaId, cancellationToken);
        var filas = await setores.ValidarSetoresAsync(dados.FilaIds ?? [], empresaId, cancellationToken);
        var saudacao = Texto(dados.MensagemDeSaudacao)?.Trim();
        ExigirSaudacao(filas.Count, saudacao);
        var padrao = primeira || dados.Padrao == true;
        var antigaPadrao = padrao ? await DesmarcarPadraoAsync(empresaId, null, cancellationToken) : null;

        var conexao = new ConexaoWhatsapp
        {
            Nome = dados.Nome!,
            Situacao = SituacoesDaConexao.Abrindo,
            MensagemDeSaudacao = saudacao,
            MensagemDeDespedida = Texto(dados.MensagemDeDespedida),
            Padrao = padrao,
            EmpresaId = empresaId,
            Filas = filas
        };
        db.ConexoesWhatsapp.Add(conexao);
        await db.SaveChangesAsync(cancellationToken);

        var resposta = await AvisarAsync(conexao, antigaPadrao, empresaId, cancellationToken);
        await IniciarSessaoAsync(conexao, cancellationToken);
        return resposta;
    }

    public async Task<ConexaoResposta> CriarOficialAsync(DadosDaConexaoOficial dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        Validation.Required(dados.Nome, "name");
        Validation.MinLength(dados.Nome, "name", 2);
        ExigirCredenciais(dados);
        if (await db.ConexoesWhatsapp.AnyAsync(conexao => conexao.Nome == dados.Nome && conexao.EmpresaId == empresaId, cancellationToken))
        {
            throw new AppException(ErroNomeEmUso);
        }

        var filas = await setores.ValidarSetoresAsync(dados.FilaIds ?? [], empresaId, cancellationToken);
        ExigirSaudacao(filas.Count, dados.MensagemDeSaudacao);

        var conexao = new ConexaoWhatsapp
        {
            Nome = dados.Nome!,
            Canal = CanaisDeWhatsapp.Oficial,
            IdExterno = dados.IdDoNumero!.Trim(),
            ContaComercialId = dados.ContaComercialId?.Trim(),
            Situacao = SituacoesDaConexao.Abrindo,
            MensagemDeSaudacao = dados.MensagemDeSaudacao?.Trim(),
            MensagemDeDespedida = dados.MensagemDeDespedida,
            Padrao = !await db.ConexoesWhatsapp.AnyAsync(item => item.EmpresaId == empresaId, cancellationToken),
            EmpresaId = empresaId,
            Filas = filas
        };
        db.ConexoesWhatsapp.Add(conexao);
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            await gateway.ConfigureCloudAsync(Sessao(conexao.Id), Configuracao(dados), cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or GatewaySessionUnavailableException or TaskCanceledException)
        {
            logger.LogError(exception, "Cloud API configuration failed for session {WhatsappId}", conexao.Id);
            db.ConexoesWhatsapp.Remove(conexao);
            await db.SaveChangesAsync(cancellationToken);
            throw new AppException(ErroConfiguracaoOficial);
        }

        var resposta = await AvisarAsync(conexao, null, empresaId, cancellationToken);
        await IniciarSessaoAsync(conexao, cancellationToken);
        return resposta;
    }

    public async Task<ConexaoResposta> AtualizarCredenciaisAsync(int id, DadosDaConexaoOficial dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var conexao = await BuscarAsync(id, empresaId, cancellationToken);
        if (conexao.Canal != CanaisDeWhatsapp.Oficial)
        {
            throw new AppException(ErroRecursoDoCanal);
        }
        ExigirCredenciais(dados);

        try
        {
            await gateway.ConfigureCloudAsync(Sessao(conexao.Id), Configuracao(dados), cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or GatewaySessionUnavailableException or TaskCanceledException)
        {
            logger.LogError(exception, "Cloud API configuration failed for session {WhatsappId}", conexao.Id);
            throw new AppException(ErroConfiguracaoOficial);
        }

        conexao.IdExterno = dados.IdDoNumero!.Trim();
        conexao.ContaComercialId = dados.ContaComercialId?.Trim();
        await db.SaveChangesAsync(cancellationToken);
        await IniciarSessaoAsync(conexao, cancellationToken);
        return ConexaoResposta.De(conexao);
    }

    public async Task<ConexaoResposta> AtualizarAsync(int id, DadosDaConexao dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        Validation.MinLength(dados.Nome, "name", 2);
        var conexao = await BuscarAsync(id, empresaId, cancellationToken);
        var filas = dados.FilaIds is null ? null : await setores.ValidarSetoresAsync(dados.FilaIds, empresaId, cancellationToken);
        var saudacaoInformada = dados.MensagemDeSaudacao.ValueKind != JsonValueKind.Undefined;
        var saudacao = saudacaoInformada ? Texto(dados.MensagemDeSaudacao)?.Trim() : conexao.MensagemDeSaudacao;
        if (filas is not null || saudacaoInformada)
        {
            ExigirSaudacao((filas ?? conexao.Filas).Count, saudacao);
        }

        var antigaPadrao = dados.Padrao == true ? await DesmarcarPadraoAsync(empresaId, id, cancellationToken) : null;
        if (dados.Nome is not null) conexao.Nome = dados.Nome;
        conexao.MensagemDeSaudacao = saudacao;
        if (dados.MensagemDeDespedida.ValueKind != JsonValueKind.Undefined) conexao.MensagemDeDespedida = Texto(dados.MensagemDeDespedida);
        if (dados.Padrao is not null) conexao.Padrao = dados.Padrao.Value;
        if (filas is not null)
        {
            conexao.Filas.Clear();
            conexao.Filas.AddRange(filas);
        }
        await db.SaveChangesAsync(cancellationToken);
        return await AvisarAsync(conexao, antigaPadrao, empresaId, cancellationToken);
    }

    public async Task RemoverAsync(int id, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var conexao = await BuscarAsync(id, empresaId, cancellationToken);
        db.ConexoesWhatsapp.Remove(conexao);
        await db.SaveChangesAsync(cancellationToken);
        await ComandoSemFalharAsync(() => gateway.DisconnectAsync(Sessao(id), true, cancellationToken), id);
        if (conexao.Canal == CanaisDeWhatsapp.Oficial)
        {
            await ComandoSemFalharAsync(() => gateway.RemoveCloudAsync(Sessao(id), cancellationToken), id);
        }
        await realtime.ToCompanyAsync(empresaId, "whatsapp", new { action = "delete", whatsappId = id }, cancellationToken);
    }

    public async Task IniciarSessaoAsync(int id, CancellationToken cancellationToken) =>
        await IniciarSessaoAsync(await BuscarAsync(id, usuarioAtual.EmpresaIdObrigatoria(), cancellationToken), cancellationToken);

    public async Task NovoQrCodeAsync(int id, CancellationToken cancellationToken)
    {
        var conexao = await BuscarAsync(id, usuarioAtual.EmpresaIdObrigatoria(), cancellationToken);
        if (!CapacidadesDoCanal.Do(conexao.Canal).QrCode)
        {
            throw new AppException(ErroRecursoDoCanal);
        }
        conexao.Sessao = string.Empty;
        await db.SaveChangesAsync(cancellationToken);
        await ComandoSemFalharAsync(() => gateway.DisconnectAsync(Sessao(id), true, cancellationToken), id);
        await IniciarSessaoAsync(conexao, cancellationToken);
    }

    public async Task DesconectarAsync(int id, CancellationToken cancellationToken)
    {
        await BuscarAsync(id, usuarioAtual.EmpresaIdObrigatoria(), cancellationToken);
        await ComandoSemFalharAsync(() => gateway.DisconnectAsync(Sessao(id), true, cancellationToken), id);
    }

    public async Task IniciarSessaoAsync(ConexaoWhatsapp conexao, CancellationToken cancellationToken)
    {
        conexao.Situacao = SituacoesDaConexao.Abrindo;
        await db.SaveChangesAsync(cancellationToken);
        await AvisarSessaoAsync(conexao, cancellationToken);
        await ComandoSemFalharAsync(() => gateway.ConnectAsync(Sessao(conexao.Id), cancellationToken), conexao.Id);
    }

    public async Task RetomarTodasAsync(CancellationToken cancellationToken)
    {
        var conexoes = await db.ConexoesWhatsapp.ToListAsync(cancellationToken);
        foreach (var conexao in conexoes.Where(item => canais.Value.Atende(item.Canal)))
        {
            try
            {
                var sessao = await gateway.GetSessionAsync(Sessao(conexao.Id), cancellationToken);
                if (sessao.Status == "connected")
                {
                    conexao.Situacao = SituacoesDaConexao.Conectada;
                    conexao.Numero = sessao.PhoneNumber ?? conexao.Numero;
                    conexao.QrCode = string.Empty;
                    await db.SaveChangesAsync(cancellationToken);
                    continue;
                }
            }
            catch (Exception exception) when (exception is HttpRequestException or GatewaySessionUnavailableException)
            {
                logger.LogWarning(exception, "Gateway unavailable while resuming session {WhatsappId}", conexao.Id);
            }

            await IniciarSessaoAsync(conexao, cancellationToken);
        }
    }

    public async Task AplicarSituacaoDoGatewayAsync(int id, string situacao, string? numero, CancellationToken cancellationToken)
    {
        var conexao = await db.ConexoesWhatsapp.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (conexao is null)
        {
            return;
        }

        switch (situacao)
        {
            case "connecting":
                conexao.Situacao = SituacoesDaConexao.Abrindo;
                break;
            case "connected":
                if (await RecusouDuplicadoAsync(conexao, numero ?? string.Empty, cancellationToken))
                {
                    return;
                }
                conexao.Situacao = SituacoesDaConexao.Conectada;
                conexao.QrCode = string.Empty;
                conexao.Numero = numero ?? conexao.Numero;
                conexao.Tentativas = 0;
                break;
            case "needs_qr":
            case "disconnected":
                conexao.Situacao = SituacoesDaConexao.Desconectada;
                conexao.QrCode = string.Empty;
                conexao.Tentativas = 0;
                break;
            default:
                return;
        }

        await db.SaveChangesAsync(cancellationToken);
        await AvisarSessaoAsync(conexao, cancellationToken);
    }

    public async Task AplicarQrCodeAsync(int id, string qr, CancellationToken cancellationToken)
    {
        var conexao = await db.ConexoesWhatsapp.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (conexao is null)
        {
            return;
        }

        conexao.QrCode = qr;
        conexao.Situacao = SituacoesDaConexao.QrCode;
        await db.SaveChangesAsync(cancellationToken);
        await AvisarSessaoAsync(conexao, cancellationToken);
    }

    private async Task<bool> RecusouDuplicadoAsync(ConexaoWhatsapp conexao, string numero, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(numero))
        {
            return false;
        }

        var duplicada = await db.ConexoesWhatsapp.FirstOrDefaultAsync(outra => outra.Numero == numero && outra.EmpresaId == conexao.EmpresaId && outra.Id != conexao.Id, cancellationToken);
        if (duplicada is null)
        {
            return false;
        }

        var recusada = conexao.Id > duplicada.Id ? conexao : duplicada;
        logger.LogWarning("Refused duplicate pairing: number already in use by {Conflicting}", recusada == conexao ? duplicada.Id : conexao.Id);
        recusada.Situacao = SituacoesDaConexao.Duplicada;
        recusada.QrCode = string.Empty;
        recusada.Sessao = string.Empty;
        recusada.Numero = null;
        recusada.Tentativas = 0;
        await db.SaveChangesAsync(cancellationToken);
        await AvisarSessaoAsync(recusada, cancellationToken);
        await ComandoSemFalharAsync(() => gateway.DisconnectAsync(Sessao(recusada.Id), true, cancellationToken), recusada.Id);
        return recusada == conexao;
    }

    private async Task AvisarSessaoAsync(ConexaoWhatsapp conexao, CancellationToken cancellationToken)
    {
        if (conexao.EmpresaId is { } empresaId)
        {
            await realtime.ToCompanyAsync(empresaId, "whatsappSession", new { action = "update", session = ConexaoResposta.De(conexao, comFilas: false) }, cancellationToken);
        }
    }

    private async Task ComandoSemFalharAsync(Func<Task> comando, int id)
    {
        try
        {
            await comando();
        }
        catch (Exception exception) when (exception is HttpRequestException or GatewaySessionUnavailableException or TaskCanceledException)
        {
            logger.LogError(exception, "Gateway command failed for session {WhatsappId}", id);
        }
    }

    private async Task<ConexaoWhatsapp> BuscarAsync(int id, int empresaId, CancellationToken cancellationToken) =>
        await db.ConexoesWhatsapp.Include(conexao => conexao.Filas).FirstOrDefaultAsync(conexao => conexao.Id == id && conexao.EmpresaId == empresaId, cancellationToken)
        ?? throw AppException.NotFound(ErroNaoEncontrada);

    private async Task<ConexaoWhatsapp?> DesmarcarPadraoAsync(int empresaId, int? exceto, CancellationToken cancellationToken)
    {
        var padroes = await db.ConexoesWhatsapp.Include(conexao => conexao.Filas)
            .Where(conexao => conexao.Padrao && conexao.EmpresaId == empresaId && conexao.Id != exceto).OrderBy(conexao => conexao.Id).ToListAsync(cancellationToken);
        foreach (var conexao in padroes) conexao.Padrao = false;
        return padroes.FirstOrDefault();
    }

    private async Task<ConexaoResposta> AvisarAsync(ConexaoWhatsapp conexao, ConexaoWhatsapp? antigaPadrao, int empresaId, CancellationToken cancellationToken)
    {
        var resposta = ConexaoResposta.De(conexao, comQrCode: false);
        await realtime.ToCompanyAsync(empresaId, "whatsapp", new { action = "update", whatsapp = resposta }, cancellationToken);
        if (antigaPadrao is not null)
        {
            await realtime.ToCompanyAsync(empresaId, "whatsapp", new { action = "update", whatsapp = ConexaoResposta.De(antigaPadrao, comQrCode: false) }, cancellationToken);
        }
        return resposta;
    }

    private static void ExigirSaudacao(int setoresDoNumero, string? saudacao)
    {
        if (setoresDoNumero > 1 && string.IsNullOrWhiteSpace(saudacao)) throw new AppException(ErroSaudacaoObrigatoria);
    }

    private static string? Texto(JsonElement valor) => valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;

    private static void ExigirCredenciais(DadosDaConexaoOficial dados)
    {
        if (string.IsNullOrWhiteSpace(dados.IdDoNumero) || string.IsNullOrWhiteSpace(dados.TokenDeAcesso)
            || string.IsNullOrWhiteSpace(dados.SegredoDoApp) || string.IsNullOrWhiteSpace(dados.TokenDeVerificacao))
        {
            throw new AppException(ErroCredenciaisOficiais);
        }
    }

    private static GatewayCloudConfig Configuracao(DadosDaConexaoOficial dados) => new(
        dados.IdDoNumero!.Trim(),
        string.IsNullOrWhiteSpace(dados.ContaComercialId) ? null : dados.ContaComercialId.Trim(),
        dados.TokenDeAcesso!.Trim(),
        dados.SegredoDoApp!.Trim(),
        dados.TokenDeVerificacao!.Trim());

    private static string Sessao(int id) => id.ToString(CultureInfo.InvariantCulture);
}
