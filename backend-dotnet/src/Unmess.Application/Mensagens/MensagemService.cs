using System.Globalization;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Unmess.Application.Common;
using Unmess.Application.Contatos;
using Unmess.Application.Tickets;
using Unmess.Application.Usuarios;
using Unmess.Application.WhatsappGateway;
using Unmess.Domain.Mensagens;
using Unmess.Domain.Tickets;

namespace Unmess.Application.Mensagens;

public sealed record ListaDeMensagens(
    [property: JsonPropertyName("count")] int Total,
    [property: JsonPropertyName("messages")] IReadOnlyList<MensagemResposta> Mensagens,
    [property: JsonPropertyName("ticket")] TicketResposta Ticket,
    [property: JsonPropertyName("hasMore")] bool TemMais);

public sealed record MensagemCitada
{
    [JsonPropertyName("id")] public string? Id { get; init; }
    [JsonPropertyName("fromMe")] public bool? DeMim { get; init; }
}

public sealed record DadosDaMensagem
{
    [JsonPropertyName("body")] public string? Corpo { get; init; }
    [JsonPropertyName("quotedMsg")] public MensagemCitada? Citada { get; init; }
    [JsonPropertyName("clientId")] public string? IdDoCliente { get; init; }
    [JsonPropertyName("caption")] public string? Legenda { get; init; }
}

public sealed record MensagemEnviada([property: JsonPropertyName("id")] string Id, [property: JsonPropertyName("ack")] int Ack);

public sealed record MensagensEnviadas([property: JsonPropertyName("messages")] IReadOnlyList<MensagemEnviada> Mensagens);

public sealed record DadosDeEncaminhamento
{
    [JsonPropertyName("toTicketId")] public int? TicketDestinoId { get; init; }
    [JsonPropertyName("toContactId")] public int? ContatoDestinoId { get; init; }
}

public sealed class MensagemService(
    IUnmessDbContext db,
    IUsuarioAtual usuarioAtual,
    TicketService tickets,
    EnvioPeloWhatsapp envio,
    EnvioUnico envioUnico,
    RegistroDeMensagens registro,
    IWhatsappGateway gateway,
    IFileStorage arquivos,
    IRealtimePublisher realtime,
    Unmess.Application.Canais.JanelaDeAtendimento janela,
    ILogger<MensagemService> logger)
{
    public const string ErroNaoEncontrada = "No message found with this ID.";
    public const string ErroNaoEncontradaParaEncaminhar = "ERR_NO_MESSAGE_FOUND";
    public const int TamanhoDaPagina = 20;

    private static readonly IReadOnlyDictionary<string, string> TiposPorExtensao = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".gif"] = "image/gif", [".webp"] = "image/webp",
        [".mp4"] = "video/mp4", [".3gp"] = "video/3gpp", [".mp3"] = "audio/mpeg", [".ogg"] = "audio/ogg", [".opus"] = "audio/ogg",
        [".m4a"] = "audio/mp4", [".pdf"] = "application/pdf", [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xls"] = "application/vnd.ms-excel", [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".zip"] = "application/zip", [".txt"] = "text/plain"
    };

    public async Task<ListaDeMensagens> ListarAsync(int ticketId, string? pagina, string? busca, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var ticket = await tickets.CarregarAsync(ticketId, empresaId, cancellationToken);

        var consulta = db.Mensagens.AsNoTracking().Where(mensagem => mensagem.TicketId == ticketId);
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var padrao = $"%{busca.Trim()}%";
            consulta = consulta.Where(mensagem => EF.Functions.Like(mensagem.Corpo, padrao));
        }

        var total = await consulta.CountAsync(cancellationToken);
        var deslocamento = TamanhoDaPagina * (Math.Max(1, int.TryParse(pagina, out var numero) ? numero : 1) - 1);
        var mensagens = await consulta.ComDetalhes()
            .OrderByDescending(mensagem => mensagem.Momento ?? mensagem.CriadoEm)
            .Skip(deslocamento)
            .Take(TamanhoDaPagina)
            .ToListAsync(cancellationToken);
        mensagens.Reverse();

        var resposta = new ListaDeMensagens(total, mensagens.Select(MensagemResposta.De).ToList(), TicketResposta.De(ticket, comCamposDoContato: true), total > deslocamento + mensagens.Count);
        if (string.IsNullOrWhiteSpace(busca))
        {
            await tickets.MarcarMensagensComoLidasAsync(ticket, cancellationToken);
        }

        return resposta;
    }

    public async Task<MensagensEnviadas> EnviarAsync(int ticketId, DadosDaMensagem dados, IReadOnlyList<ArquivoEnviado> midias, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var ticket = await tickets.CarregarAsync(ticketId, empresaId, cancellationToken);
        await tickets.MarcarMensagensComoLidasAsync(ticket, cancellationToken);

        var chave = string.IsNullOrEmpty(dados.IdDoCliente) ? null : $"{empresaId}:{ticketId}:{dados.IdDoCliente}";
        var enviadas = await envioUnico.ExecutarAsync(chave, () => EnviarAoContatoAsync(ticket, dados, midias, CancellationToken.None));
        logger.LogInformation("Mensagem enviada ao WhatsApp: ticket {TicketId}, conexão {WhatsappId}, mensagens {MessageIds}",
            ticket.Id, ticket.ConexaoWhatsappId, string.Join(",", enviadas.Mensagens.Select(mensagem => mensagem.Id)));
        return enviadas;
    }

    private async Task<MensagensEnviadas> EnviarAoContatoAsync(Ticket ticket, DadosDaMensagem dados, IReadOnlyList<ArquivoEnviado> midias, CancellationToken cancellationToken)
    {
        if (midias.Count > 0)
        {
            var enviadas = new List<MensagemEnviada>();
            foreach (var (arquivo, indice) in midias.Select((arquivo, indice) => (arquivo, indice)))
            {
                var texto = indice == 0 && !string.IsNullOrWhiteSpace(dados.Legenda) ? dados.Legenda.Trim() : null;
                var legenda = texto is null ? null : FormatadorDeMensagem.Formatar(texto, ticket.Contato);
                var midia = await envio.PrepararUploadAsync(arquivo, legenda, cancellationToken);
                var mensagem = await envio.EnviarMidiaAsync(ticket, midia, EnvioPeloWhatsapp.Previa(midia, texto, arquivo.NomeOriginal), null, cancellationToken);
                enviadas.Add(new MensagemEnviada(mensagem.Id, mensagem.Ack));
            }
            return new MensagensEnviadas(enviadas);
        }

        var corpo = dados.Corpo ?? string.Empty;
        Mensagem? citada = null;
        if (!string.IsNullOrEmpty(dados.Citada?.Id))
        {
            citada = await db.Mensagens.AsNoTracking().FirstOrDefaultAsync(mensagem => mensagem.Id == dados.Citada.Id, cancellationToken)
                     ?? new Mensagem { Id = dados.Citada.Id, DeMim = dados.Citada.DeMim == true };
        }

        var enviada = await envio.EnviarTextoAsync(ticket, FormatadorDeMensagem.Formatar(corpo, ticket.Contato), citada, corpo, null, cancellationToken);
        return new MensagensEnviadas([new MensagemEnviada(enviada.Id, enviada.Ack)]);
    }

    public async Task RegistrarRecadoDeTransferenciaAsync(int ticketId, string recado, CancellationToken cancellationToken)
    {
        try
        {
            await CriarNotaInternaAsync(ticketId, new DadosDaMensagem { Corpo = recado.Length > 2000 ? recado[..2000] : recado }, cancellationToken);
        }
        catch (AppException exception)
        {
            logger.LogError(exception, "Erro ao gravar o recado da transferência do ticket {TicketId}", ticketId);
        }
    }

    public async Task<MensagemResposta> CriarNotaInternaAsync(int ticketId, DadosDaMensagem dados, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(dados.Corpo))
        {
            throw new AppException("ERR_EMPTY_INTERNAL_NOTE");
        }

        var usuario = usuarioAtual.Exigir();
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var ticket = await tickets.CarregarAsync(ticketId, empresaId, cancellationToken);
        var nota = new Mensagem
        {
            Id = $"note_{Guid.NewGuid()}",
            TicketId = ticket.Id,
            Corpo = dados.Corpo.Trim(),
            DeMim = true,
            Lida = true,
            Interna = true,
            UsuarioId = usuario.Id
        };
        db.Mensagens.Add(nota);
        await db.SaveChangesAsync(cancellationToken);

        var mensagem = await db.Mensagens.AsNoTracking().ComDetalhes().FirstAsync(item => item.Id == nota.Id, cancellationToken);
        var resposta = MensagemResposta.De(mensagem);
        await AvisarNotaAsync(empresaId, ticket, resposta, cancellationToken);
        return resposta;
    }

    public async Task<object> EncaminharAsync(string mensagemId, DadosDeEncaminhamento dados, CancellationToken cancellationToken)
    {
        var usuario = usuarioAtual.Exigir();
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var mensagem = await db.Mensagens.AsNoTracking().Include(item => item.Ticket).FirstOrDefaultAsync(item => item.Id == mensagemId, cancellationToken);
        if (mensagem is null || mensagem.Ticket?.EmpresaId != empresaId)
        {
            throw AppException.NotFound(ErroNaoEncontradaParaEncaminhar);
        }
        await tickets.ExigirNoEscopoAsync(mensagem.Ticket, cancellationToken);
        if (mensagem.Interna)
        {
            throw new AppException("ERR_CANNOT_FORWARD_INTERNAL_NOTE");
        }

        Ticket destino;
        if (dados.TicketDestinoId is { } ticketDestinoId)
        {
            destino = await tickets.CarregarAsync(ticketDestinoId, empresaId, cancellationToken);
        }
        else if (dados.ContatoDestinoId is { } contatoDestinoId)
        {
            var contato = await db.Contatos.AsNoTracking().FirstOrDefaultAsync(item => item.Id == contatoDestinoId && item.EmpresaId == empresaId, cancellationToken)
                          ?? throw AppException.NotFound(ContatoService.ErroNaoEncontrado);
            var existente = await db.Tickets.AsNoTracking().Where(ticket => ticket.ContatoId == contato.Id && ticket.EmpresaId == empresaId &&
                    (ticket.Situacao == SituacoesDoTicket.Aberto || ticket.Situacao == SituacoesDoTicket.Pendente))
                .OrderByDescending(ticket => ticket.AtualizadoEm).FirstOrDefaultAsync(cancellationToken);
            destino = existente is not null
                ? await tickets.CarregarAsync(existente.Id, empresaId, cancellationToken)
                : await tickets.CriarParaContatoAsync(contato.Id, SituacoesDoTicket.Aberto, usuario.Id, null, null, empresaId, cancellationToken);
        }
        else
        {
            throw new AppException("ERR_FORWARD_NO_TARGET");
        }

        if (!string.IsNullOrEmpty(mensagem.ArquivoDeMidia))
        {
            var caminho = arquivos.CaminhoCompleto(mensagem.ArquivoDeMidia);
            if (!File.Exists(caminho))
            {
                logger.LogWarning("Forward: media {File} is no longer on disk; forwarding only the text", mensagem.ArquivoDeMidia);
                if (!string.IsNullOrEmpty(mensagem.Corpo))
                {
                    await envio.EnviarTextoAsync(destino, FormatadorDeMensagem.Formatar(mensagem.Corpo, destino.Contato), null, mensagem.Corpo, null, cancellationToken);
                }
                return new { ticketId = destino.Id };
            }

            var tipo = TiposPorExtensao.GetValueOrDefault(Path.GetExtension(caminho), "application/octet-stream");
            var legenda = mensagem.Corpo == Path.GetFileName(mensagem.ArquivoDeMidia) ? null : mensagem.Corpo;
            await envio.EnviarMidiaAsync(destino,
                new MidiaParaEnvio(mensagem.ArquivoDeMidia, tipo, Path.GetFileName(mensagem.ArquivoDeMidia), legenda,
                    mensagem.TipoDeMidia == "audio", mensagem.TipoDeMidia == "document", mensagem.TipoDeMidia == "sticker", mensagem.TipoDeMidia ?? tipo.Split('/')[0]),
                string.IsNullOrEmpty(mensagem.Corpo) ? mensagem.ArquivoDeMidia : mensagem.Corpo, null, cancellationToken);
            return new { ticketId = destino.Id };
        }

        if (string.IsNullOrEmpty(mensagem.Corpo))
        {
            throw new AppException("ERR_EMPTY_MESSAGE_TO_FORWARD");
        }

        await envio.EnviarTextoAsync(destino, FormatadorDeMensagem.Formatar(mensagem.Corpo, destino.Contato), null, mensagem.Corpo, null, cancellationToken);
        return new { ticketId = destino.Id };
    }

    public async Task<MensagemResposta> EditarAsync(string mensagemId, DadosDaMensagem dados, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(dados.Corpo))
        {
            throw new AppException("ERR_EDIT_EMPTY_BODY");
        }

        var (mensagem, ticket) = await CarregarComTicketAsync(mensagemId, cancellationToken);
        if (mensagem.Interna) throw new AppException("ERR_EDIT_INTERNAL_NOTE");
        if (!mensagem.DeMim) throw new AppException("ERR_EDIT_ONLY_OWN_MESSAGE");
        if (mensagem.Excluida) throw new AppException("ERR_EDIT_DELETED_MESSAGE");
        if (!string.IsNullOrEmpty(mensagem.ArquivoDeMidia)) throw new AppException("ERR_EDIT_MEDIA_MESSAGE");

        await janela.ExigirAsync(ticket, capacidades => capacidades.EditarMensagem, cancellationToken);
        var corpo = dados.Corpo.Trim();
        await ComandoNoWhatsappAsync(() => gateway.EditMessageAsync(Sessao(ticket), mensagem.Id, EnvioPeloWhatsapp.ChatId(ticket), corpo, cancellationToken));
        mensagem.Corpo = corpo;
        mensagem.Editada = true;
        await db.SaveChangesAsync(cancellationToken);
        await registro.AvisarAtualizacaoAsync(mensagem.Id, cancellationToken);
        return MensagemResposta.De(await db.Mensagens.AsNoTracking().ComDetalhes().FirstAsync(item => item.Id == mensagem.Id, cancellationToken));
    }

    public async Task ExcluirAsync(string mensagemId, CancellationToken cancellationToken)
    {
        var (mensagem, ticket) = await CarregarComTicketAsync(mensagemId, cancellationToken);
        await janela.ExigirAsync(ticket, capacidades => capacidades.ApagarMensagem, cancellationToken);
        await ComandoNoWhatsappAsync(() => gateway.DeleteMessageAsync(Sessao(ticket), mensagem.Id, EnvioPeloWhatsapp.ChatId(ticket), mensagem.DeMim, cancellationToken));
        mensagem.Excluida = true;
        await db.SaveChangesAsync(cancellationToken);
        await registro.AvisarAtualizacaoAsync(mensagem.Id, cancellationToken);
    }

    private async Task<(Mensagem Mensagem, Ticket Ticket)> CarregarComTicketAsync(string mensagemId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var mensagem = await db.Mensagens.Include(item => item.Ticket!).ThenInclude(ticket => ticket.Contato)
            .FirstOrDefaultAsync(item => item.Id == mensagemId, cancellationToken);
        if (mensagem?.Ticket is null || mensagem.Ticket.EmpresaId != empresaId)
        {
            throw new AppException(ErroNaoEncontrada);
        }
        await tickets.ExigirNoEscopoAsync(mensagem.Ticket, cancellationToken);

        return (mensagem, mensagem.Ticket);
    }

    private static string Sessao(Ticket ticket) =>
        ticket.ConexaoWhatsappId?.ToString(CultureInfo.InvariantCulture) ?? throw new AppException(EnvioPeloWhatsapp.ErroSemConexao);

    private static async Task ComandoNoWhatsappAsync(Func<Task> comando)
    {
        try
        {
            await comando();
        }
        catch (Exception exception) when (exception is GatewaySessionUnavailableException or HttpRequestException)
        {
            throw new AppException(EnvioPeloWhatsapp.ErroAoEnviar);
        }
    }

    private Task AvisarNotaAsync(int empresaId, Ticket ticket, MensagemResposta resposta, CancellationToken cancellationToken) =>
        realtime.ToRoomsAsync([RealtimeRooms.Company(empresaId), RealtimeRooms.Ticket(empresaId, ticket.Id)], "appMessage",
            new { action = "create", message = resposta, ticket = TicketResposta.De(ticket, comCamposDoContato: true), contact = ticket.Contato is { } contato ? ContatoResposta.De(contato) : null },
            cancellationToken);
}
