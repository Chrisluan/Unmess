using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Unmess.Application.Atendimento;
using Unmess.Application.Common;
using Unmess.Application.Configuracoes;
using Unmess.Application.Contatos;
using Unmess.Application.Setores;
using Unmess.Application.Tickets;
using Unmess.Application.WhatsappGateway;
using Unmess.Domain.Contatos;
using Unmess.Domain.Conexoes;
using Unmess.Domain.Mensagens;
using Unmess.Domain.Tickets;

namespace Unmess.Application.Mensagens;

public sealed class RecebimentoDeMensagens(
    IUnmessDbContext db,
    RegistroDeContatos contatos,
    AberturaDeTickets abertura,
    TicketService tickets,
    RegistroDeMensagens registro,
    ResolvedorDeSetor setores,
    TimeProvider timeProvider,
    MensagensDoSistema sistema,
    LeitorDeConfiguracoes configuracoes,
    HorarioDeFuncionamento horario,
    ILogger<RecebimentoDeMensagens> logger)
{
    public const int LimiteDeEnviosDoMenu = 3;

    public async Task ProcessarAsync(int conexaoId, GatewayInboundMessage mensagem, CancellationToken cancellationToken)
    {
        var conexao = await db.ConexoesWhatsapp.AsNoTracking().FirstOrDefaultAsync(item => item.Id == conexaoId, cancellationToken);
        if (conexao?.EmpresaId is not { } empresaId)
        {
            logger.LogWarning("Message {MessageId} arrived for unknown connection {WhatsappId}", mensagem.Id, conexaoId);
            return;
        }

        var contato = await contatos.CriarOuAtualizarAsync(mensagem.Sender, empresaId, cancellationToken, ehGrupo: mensagem.IsGroup && mensagem.FromMe);
        var contatoDoGrupo = mensagem.IsGroup && !mensagem.FromMe && mensagem.Group is { } grupo
            ? await contatos.CriarOuAtualizarAsync(grupo, empresaId, cancellationToken, ehGrupo: true)
            : null;

        var corpo = mensagem.Text ?? string.Empty;
        if (!string.IsNullOrEmpty(conexao.MensagemDeDespedida) && mensagem.FromMe &&
            FormatadorDeMensagem.Formatar(conexao.MensagemDeDespedida, contato) == corpo)
        {
            return;
        }

        var jaExiste = await db.Mensagens.AsNoTracking().AnyAsync(item => item.Id == mensagem.Id, cancellationToken);
        var contagem = mensagem.FromMe ? ContagemDeNaoLidas.Zerar : jaExiste ? ContagemDeNaoLidas.Manter : ContagemDeNaoLidas.Somar;
        var ticket = await abertura.ObterOuCriarAsync(contato, conexaoId, contagem, contatoDoGrupo, cancellationToken);
        var tipo = TipoDaMensagem(mensagem.Kind);

        if (!mensagem.FromMe && ticket.MensagensNaoLidas == 1 && tipo != "vcard")
        {
            await EnviarForaDoHorarioAsync(empresaId, conexaoId, ticket, cancellationToken);
        }

        var dados = new Mensagem
        {
            Id = mensagem.Id,
            TicketId = ticket.Id,
            ContatoId = mensagem.FromMe ? null : contato.Id,
            Corpo = corpo,
            DeMim = mensagem.FromMe,
            Lida = mensagem.FromMe,
            TipoDeMidia = tipo,
            CitadaId = await CitadaConhecidaAsync(mensagem.QuotedMessageId, cancellationToken),
            Ack = mensagem.FromMe ? 1 : 0,
            DoAplicativo = mensagem.FromApp,
            Momento = DateTimeOffset.FromUnixTimeSeconds(mensagem.Timestamp > 100_000_000_000 ? mensagem.Timestamp / 1000 : mensagem.Timestamp)
        };
        if (mensagem.Media is { } midia)
        {
            dados.ArquivoDeMidia = midia.Ref;
            dados.TipoDeMidia = tipo == "sticker" ? "sticker" : midia.Mimetype.Split('/')[0];
            dados.Corpo = dados.TipoDeMidia is "sticker" or "audio" ? corpo : string.IsNullOrEmpty(corpo) ? midia.Filename ?? midia.Ref : corpo;
        }

        var rastreado = await db.Tickets.FirstAsync(item => item.Id == ticket.Id, cancellationToken);
        rastreado.UltimaMensagem = tipo == "location"
            ? (corpo.Contains("Localization", StringComparison.Ordinal) ? corpo : "Localization")
            : dados.TipoDeMidia is "audio" or "ptt" ? EnvioPeloWhatsapp.RotuloDeAudio
            : string.IsNullOrEmpty(corpo) ? mensagem.Media?.Filename ?? string.Empty : corpo;
        rastreado.UltimaMensagemNossa = mensagem.FromMe;
        rastreado.UltimaMensagemEm = dados.Momento;
        await registro.GravarAsync(dados, cancellationToken);

        if (tipo == "vcard")
        {
            await contatos.CriarDoVcardAsync(corpo, empresaId, cancellationToken);
        }

        var recebida = !mensagem.FromMe && contatoDoGrupo is null && contagem != ContagemDeNaoLidas.Manter;
        if (recebida && rastreado is { FilaId: null, EhGrupo: false, UsuarioId: null } && ticket.Contato?.Conhecido != true
            && !(rastreado.SaudacaoEnviada && rastreado.MenuEnviadoEm is null))
        {
            await EscolherSetorAsync(ticket.Id, empresaId, corpo, conexao.MensagemDeSaudacao, cancellationToken);
        }

        if (recebida)
        {
            await sistema.SaudacaoDaFilaAsync(ticket.Id, cancellationToken);
        }
    }

    private async Task EnviarForaDoHorarioAsync(int empresaId, int conexaoId, Ticket ticket, CancellationToken cancellationToken)
    {
        if (!await configuracoes.LerBooleanoAsync("outOfHoursMessageEnabled", empresaId, false, cancellationToken) ||
            await horario.EstaAbertoAsync(empresaId, cancellationToken))
        {
            return;
        }

        var texto = await configuracoes.LerAsync("outOfHoursMessage", empresaId, string.Empty, cancellationToken);
        if (!string.IsNullOrEmpty(texto))
        {
            var completo = await tickets.CarregarAsync(ticket.Id, null, cancellationToken);
            await sistema.EnviarAsync(conexaoId, EnvioPeloWhatsapp.ChatId(completo), FormatadorDeMensagem.Formatar($"‎{texto}", completo), cancellationToken);
        }
    }

    private async Task EscolherSetorAsync(int ticketId, int empresaId, string corpo, string? saudacao, CancellationToken cancellationToken)
    {
        var ticket = await tickets.CarregarAsync(ticketId, null, cancellationToken);
        if (ticket.ConexaoWhatsappId is not { } conexaoId)
        {
            return;
        }

        var entrada = await setores.EntradaAsync(conexaoId, empresaId, true, cancellationToken);
        if (entrada.FilaId is { } filaId)
        {
            await GravarSetorAsync(ticket, filaId, cancellationToken);
            return;
        }
        if (!entrada.AguardaEscolha)
        {
            return;
        }

        var opcoes = string.Join('\n', entrada.SetoresDoNumero.Select((setor, indice) => string.Create(CultureInfo.InvariantCulture, $"*{indice + 1}* - {setor.Nome}")));
        var cabecalho = saudacao?.Trim();
        var texto = FormatadorDeMensagem.Formatar($"\u200e{(string.IsNullOrEmpty(cabecalho) ? opcoes : $"{cabecalho}\n{opcoes}")}", ticket);

        if (ticket.MenuEnviadoEm is null)
        {
            var agora = timeProvider.GetUtcNow();
            var marcados = await db.Tickets.Where(item => item.Id == ticketId && item.MenuEnviadoEm == null)
                .ExecuteUpdateAsync(campos => campos.SetProperty(item => item.MenuEnviadoEm, agora).SetProperty(item => item.MenuTentativas, 1).SetProperty(item => item.AtualizadoEm, agora), cancellationToken);
            if (marcados > 0)
            {
                await sistema.EnviarAsync(conexaoId, EnvioPeloWhatsapp.ChatId(ticket), texto, cancellationToken);
            }
            return;
        }

        var escolhido = int.TryParse(corpo.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var opcao) && opcao >= 1 && opcao <= entrada.SetoresDoNumero.Count
            ? entrada.SetoresDoNumero[opcao - 1]
            : null;
        if (escolhido is not null)
        {
            await GravarSetorAsync(ticket, escolhido.Id, cancellationToken);
            return;
        }

        if (ticket.MenuTentativas < LimiteDeEnviosDoMenu)
        {
            ticket.MenuTentativas++;
            await db.SaveChangesAsync(cancellationToken);
            sistema.EnviarComAtraso(ticketId, conexaoId, EnvioPeloWhatsapp.ChatId(ticket), texto);
        }
    }

    private async Task GravarSetorAsync(Ticket ticket, int filaId, CancellationToken cancellationToken)
    {
        var situacaoAnterior = ticket.Situacao;
        var usuarioAnterior = ticket.UsuarioId;
        MensagensDoSistema.CancelarPendente(ticket.Id);
        ticket.FilaId = filaId;
        await db.SaveChangesAsync(cancellationToken);
        await abertura.DistribuirAsync(ticket, cancellationToken);
        var atualizado = await tickets.CarregarAsync(ticket.Id, null, cancellationToken);
        await tickets.AvisarAtualizacaoAsync(atualizado, situacaoAnterior, usuarioAnterior, cancellationToken);
    }

    private async Task<string?> CitadaConhecidaAsync(string? citadaId, CancellationToken cancellationToken) =>
        string.IsNullOrEmpty(citadaId) || !await db.Mensagens.AnyAsync(item => item.Id == citadaId, cancellationToken) ? null : citadaId;

    private static string TipoDaMensagem(string tipoDoGateway) => tipoDoGateway switch
    {
        "text" => "chat",
        "voice" => "ptt",
        "contact" => "vcard",
        "unknown" => "chat",
        _ => tipoDoGateway
    };
}

public sealed class MensagensDoSistema(
    IUnmessDbContext db,
    IWhatsappGateway gateway,
    IServiceScopeFactory scopeFactory,
    ILogger<MensagensDoSistema> logger)
{
    private static readonly ConcurrentDictionary<int, CancellationTokenSource> Pendentes = new();
    public static TimeSpan AtrasoDasOpcoes { get; set; } = TimeSpan.FromSeconds(3);

    public async Task EnviarAsync(int conexaoId, string chatId, string texto, CancellationToken cancellationToken)
    {
        try
        {
            await gateway.SendAsync(conexaoId.ToString(CultureInfo.InvariantCulture), new GatewaySendCommand(chatId, texto), cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or GatewaySessionUnavailableException)
        {
            logger.LogError(exception, "Error sending system message to {ChatId}", chatId);
        }
    }

    public static void CancelarPendente(int ticketId)
    {
        if (Pendentes.TryRemove(ticketId, out var pendente))
        {
            pendente.Cancel();
        }
    }

    public void EnviarComAtraso(int ticketId, int conexaoId, string chatId, string texto)
    {
        var cancelamento = new CancellationTokenSource();
        Pendentes.AddOrUpdate(ticketId, cancelamento, (_, anterior) =>
        {
            anterior.Cancel();
            return cancelamento;
        });

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(AtrasoDasOpcoes, cancelamento.Token);
                Pendentes.TryRemove(new KeyValuePair<int, CancellationTokenSource>(ticketId, cancelamento));
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<MensagensDoSistema>().EnviarAsync(conexaoId, chatId, texto, CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                cancelamento.Dispose();
            }
        });
    }

    public async Task SaudacaoDaFilaAsync(int ticketId, CancellationToken cancellationToken)
    {
        var ticket = await db.Tickets.Include(item => item.Fila).Include(item => item.Contato).Include(item => item.Usuario)
            .FirstOrDefaultAsync(item => item.Id == ticketId, cancellationToken);
        if (ticket is null || ticket.SaudacaoEnviada || ticket.Fila is null || ticket.EhGrupo || ticket.Contato?.Conhecido == true || ticket.ConexaoWhatsappId is not { } conexaoId)
        {
            return;
        }

        var saudacao = ticket.Fila.MensagemDeSaudacao?.Trim();
        ticket.SaudacaoEnviada = true;
        await db.SaveChangesAsync(cancellationToken);
        if (!string.IsNullOrEmpty(saudacao))
        {
            await EnviarAsync(conexaoId, EnvioPeloWhatsapp.ChatId(ticket), FormatadorDeMensagem.Formatar($"‎{saudacao}", ticket), cancellationToken);
        }
    }
}

public sealed class HorarioDeFuncionamento(IUnmessDbContext db, TimeProvider timeProvider)
{
    public static TimeSpan Fuso { get; set; } = TimeSpan.FromHours(-3);

    public async Task<bool> EstaAbertoAsync(int empresaId, CancellationToken cancellationToken)
    {
        var horarios = await db.HorariosDeAtendimento.AsNoTracking().Where(item => item.EmpresaId == empresaId).ToListAsync(cancellationToken);
        if (horarios.Count == 0)
        {
            return true;
        }

        var agora = timeProvider.GetUtcNow().ToOffset(Fuso);
        var hoje = DateOnly.FromDateTime(agora.DateTime);
        var feriados = await db.Feriados.AsNoTracking().Where(item => item.EmpresaId == empresaId).ToListAsync(cancellationToken);
        if (feriados.Any(feriado => feriado.Recorrente ? feriado.Data.Month == hoje.Month && feriado.Data.Day == hoje.Day : feriado.Data == hoje))
        {
            return false;
        }

        var dia = horarios.FirstOrDefault(item => item.DiaDaSemana == (int)agora.DayOfWeek);
        if (dia is null || !dia.Ativo || !TimeOnly.TryParse(dia.Inicio, CultureInfo.InvariantCulture, out var inicio) || !TimeOnly.TryParse(dia.Fim, CultureInfo.InvariantCulture, out var fim))
        {
            return false;
        }

        var hora = TimeOnly.FromDateTime(agora.DateTime);
        return hora >= inicio && hora <= fim;
    }
}
