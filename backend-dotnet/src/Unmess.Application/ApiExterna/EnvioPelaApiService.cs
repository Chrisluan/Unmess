using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Unmess.Application.Common;
using Unmess.Application.Conexoes;
using Unmess.Application.Configuracoes;
using Unmess.Application.Contatos;
using Unmess.Application.Mensagens;
using Unmess.Application.Setores;
using Unmess.Application.Tickets;
using Unmess.Application.WhatsappGateway;
using Unmess.Domain.Mensagens;

namespace Unmess.Application.ApiExterna;

public sealed record PedidoDaApi(string? Numero, string? Corpo, string? ConexaoId, string? FilaId, string? CitadaId, IReadOnlyList<ArquivoEnviado> Midias);

public sealed class EnvioPelaApiService(
    IUnmessDbContext db,
    IWhatsappGateway gateway,
    IFileStorage arquivos,
    SeletorDeConexao seletorDeConexao,
    ResolvedorDeSetor setores,
    RegistroDeContatos contatos,
    AberturaDeTickets abertura,
    TicketService tickets,
    EnvioPeloWhatsapp envio,
    ILogger<EnvioPelaApiService> logger)
{
    public const string ErroDeToken = "Invalid token. We'll try to assign a new one on next request";
    public const string ErroDeNumeroObrigatorio = "number is a required field";
    public const string ErroDeFormato = "Invalid number format. Only numbers is allowed.";
    public const string ErroDeVerificacao = "ERR_WAPP_CHECK_CONTACT";
    public const string ErroDeContato = "ERR_WAPP_INVALID_CONTACT";
    public const string ErroDeQuantidade = "Too many files";
    public const int TamanhoMinimoDoToken = 32;
    public const int MaximoDeMidias = 10;

    public async Task<int> EmpresaDoTokenAsync(string? cabecalho, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(cabecalho)) throw AppException.Unauthorized(ErrorCodes.SessionExpired);

        var token = cabecalho.Split(' ').ElementAtOrDefault(1) ?? string.Empty;
        if (token.Length < TamanhoMinimoDoToken) throw AppException.Forbidden(ErroDeToken);

        var configuracao = await db.Configuracoes.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Chave == ConfiguracaoService.ChaveDoTokenDeApi && item.Valor == token, cancellationToken);
        if (configuracao is null || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(configuracao.Valor), Encoding.UTF8.GetBytes(token)))
        {
            throw AppException.Forbidden(ErroDeToken);
        }
        return configuracao.EmpresaId is > 0 and var empresaId ? (int)empresaId : throw AppException.Forbidden(ErrorCodes.CompanyRequired);
    }

    public async Task EnviarAsync(int empresaId, PedidoDaApi pedido, CancellationToken cancellationToken)
    {
        var numero = NumeroLimpo(pedido.Numero);
        if (pedido.Midias.Count > MaximoDeMidias) throw new AppException(ErroDeQuantidade);
        foreach (var midia in pedido.Midias) arquivos.ExigirTipoPermitido(midia.TipoDeConteudo);
        if (pedido.Midias.Count == 0 && pedido.Corpo is null) throw new AppException(EnvioPeloWhatsapp.ErroAoEnviar);

        var conexaoPedida = Id(pedido.ConexaoId, ConexaoService.ErroNaoEncontrada);
        var filaId = Id(pedido.FilaId, ResolvedorDeSetor.ErroFilaNaoEncontrada);
        var conexaoId = await NumeroAsync(empresaId, conexaoPedida, filaId, cancellationToken);
        var padrao = await seletorDeConexao.PadraoAsync(empresaId, null, null, cancellationToken);
        var jid = await VerificarAsync(Sessao(padrao.Id), numero, cancellationToken);
        var verificado = jid.Split('@')[0];
        var foto = await FotoAsync(Sessao(padrao.Id), jid, cancellationToken);
        var citada = await CitadaAsync(pedido.CitadaId, empresaId, cancellationToken);

        var contato = await contatos.CriarOuAtualizarAsync(new GatewayParticipant(jid, verificado, null, verificado, foto), empresaId, cancellationToken);
        var ticket = await abertura.ObterOuCriarAsync(contato, conexaoId, ContagemDeNaoLidas.Zerar, null, cancellationToken);
        if (filaId is not null && ticket.FilaId is null)
        {
            ticket.FilaId = filaId;
            await db.SaveChangesAsync(cancellationToken);
            ticket = await tickets.CarregarAsync(ticket.Id, null, cancellationToken);
        }
        await tickets.MarcarMensagensComoLidasAsync(ticket, cancellationToken);

        foreach (var arquivo in pedido.Midias)
        {
            var legenda = string.IsNullOrEmpty(pedido.Corpo) ? null : FormatadorDeMensagem.Formatar(pedido.Corpo, ticket.Contato);
            var midia = await envio.PrepararUploadAsync(arquivo, legenda, cancellationToken);
            await envio.EnviarMidiaAsync(ticket, midia, EnvioPeloWhatsapp.Previa(midia, pedido.Corpo, arquivo.NomeOriginal), null, cancellationToken);
        }
        if (pedido.Midias.Count > 0) return;

        var corpo = pedido.Corpo ?? string.Empty;
        await envio.EnviarTextoAsync(ticket, FormatadorDeMensagem.Formatar(corpo, ticket.Contato), citada, corpo, null, cancellationToken);
    }

    public static string NumeroLimpo(string? numero)
    {
        var limpo = SemPrimeiro(SemPrimeiro(numero ?? string.Empty, "-"), " ");
        if (limpo.Length == 0) throw new AppException(ErroDeNumeroObrigatorio);
        return limpo.All(char.IsAsciiDigit) ? limpo : throw new AppException(ErroDeFormato);
    }

    private static string SemPrimeiro(string texto, string trecho)
    {
        var indice = texto.IndexOf(trecho, StringComparison.Ordinal);
        return indice < 0 ? texto : texto.Remove(indice, trecho.Length);
    }

    private static int? Id(string? valor, string erro)
    {
        if (string.IsNullOrEmpty(valor)) return null;
        return int.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0 ? id : throw AppException.NotFound(erro);
    }

    private async Task<int> NumeroAsync(int empresaId, int? conexaoId, int? filaId, CancellationToken cancellationToken)
    {
        if (filaId is not null)
        {
            if (!await db.Filas.AnyAsync(fila => fila.Id == filaId && fila.EmpresaId == empresaId, cancellationToken))
            {
                throw AppException.NotFound(ResolvedorDeSetor.ErroFilaNaoEncontrada);
            }
            return (await setores.NumeroAsync(empresaId, filaId, ModoDeEscolha.Criacao, null, conexaoId, null, cancellationToken)).ConexaoId;
        }

        var conexao = conexaoId is null
            ? await seletorDeConexao.PadraoAsync(empresaId, null, null, cancellationToken)
            : await db.ConexoesWhatsapp.AsNoTracking().FirstOrDefaultAsync(item => item.Id == conexaoId && item.EmpresaId == empresaId, cancellationToken)
              ?? throw new AppException($"whatsapp #{conexaoId} not found");
        return conexao.Situacao == SituacaoDaConexao.Conectada ? conexao.Id : throw new AppException(SeletorDeConexao.ErroConexaoNaoIniciada);
    }

    private async Task<Mensagem?> CitadaAsync(string? id, int empresaId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(id)) return null;
        return await db.Mensagens.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id && item.Ticket!.EmpresaId == empresaId, cancellationToken)
               ?? throw AppException.NotFound(MensagemService.ErroNaoEncontradaParaEncaminhar);
    }

    private async Task<string> VerificarAsync(string sessao, string numero, CancellationToken cancellationToken)
    {
        GatewayNumberCheck resultado;
        try
        {
            resultado = await gateway.CheckNumberAsync(sessao, numero, cancellationToken);
        }
        catch (Exception exception) when (exception is GatewaySessionUnavailableException or HttpRequestException)
        {
            logger.LogWarning(exception, "Could not check number on WhatsApp");
            throw new AppException(ErroDeVerificacao);
        }
        return resultado is { Exists: true, Jid: { } jid } ? jid : throw new AppException(ErroDeContato);
    }

    private async Task<string?> FotoAsync(string sessao, string jid, CancellationToken cancellationToken)
    {
        try
        {
            return await gateway.GetProfilePictureAsync(sessao, jid, cancellationToken);
        }
        catch (Exception exception) when (exception is GatewaySessionUnavailableException or HttpRequestException)
        {
            logger.LogDebug(exception, "Could not get profile picture");
            return null;
        }
    }

    private static string Sessao(int conexaoId) => conexaoId.ToString(CultureInfo.InvariantCulture);
}
