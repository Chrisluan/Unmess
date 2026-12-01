using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Unmess.Application.Cobranca;
using Unmess.Application.Common;
using Unmess.Application.Crm;
using Unmess.Application.Financeiro;
using Unmess.Application.Produtos;
using Unmess.Domain.Empresas;

namespace Unmess.Application.Empresas;

public sealed class FaturamentoService(IUnmessDbContext db, IGatewaysDeCobranca gateways, TimeProvider relogio, ILogger<FaturamentoService> logger)
{
    public const string MotivoAutomatico = "Fatura em atraso";

    private static readonly string[] EmAberto = ["pending", "overdue"];

    private static readonly Dictionary<string, string> EventosDoAsaas = new()
    {
        ["PAYMENT_CONFIRMED"] = "paid",
        ["PAYMENT_RECEIVED"] = "paid",
        ["PAYMENT_RECEIVED_IN_CASH"] = "paid",
        ["PAYMENT_OVERDUE"] = "overdue",
        ["PAYMENT_DELETED"] = "canceled",
        ["PAYMENT_RESTORED"] = "pending",
        ["PAYMENT_REFUNDED"] = "canceled",
        ["PAYMENT_UPDATED"] = "pending"
    };

    private DateTimeOffset Agora => relogio.GetUtcNow();

    private DateOnly HojeUtc => Calendario.DiaUtc(Agora);

    public static JsonObject Json(FaturaDaEmpresa fatura) => new()
    {
        ["id"] = fatura.Id,
        ["companyId"] = fatura.EmpresaId,
        ["description"] = fatura.Descricao,
        ["amount"] = (double)fatura.Valor,
        ["dueDate"] = Calendario.Texto(fatura.Vencimento),
        ["status"] = fatura.Situacao,
        ["paidAt"] = SerializadorDoCrm.Data(fatura.PagaEm),
        ["paidAmount"] = CorpoDoCatalogo.Valor(fatura.ValorPago),
        ["billingType"] = fatura.TipoDeCobranca,
        ["provider"] = fatura.Provedor,
        ["providerChargeId"] = fatura.CobrancaNoProvedor,
        ["bankSlipUrl"] = fatura.UrlDoBoleto,
        ["digitableLine"] = fatura.LinhaDigitavel,
        ["pixPayload"] = fatura.PixCopiaECola,
        ["invoiceUrl"] = fatura.UrlDaFatura,
        ["lastError"] = fatura.UltimoErro,
        ["notes"] = fatura.Observacoes,
        ["createdAt"] = SerializadorDoCrm.Data(fatura.CriadoEm),
        ["updatedAt"] = SerializadorDoCrm.Data(fatura.AtualizadoEm)
    };

    public static async Task<Dictionary<int, int>> VencidasPorEmpresaAsync(IUnmessDbContext db, IReadOnlyCollection<int> empresaIds, DateOnly hoje, CancellationToken cancellationToken)
    {
        if (empresaIds.Count == 0) return [];
        return await db.FaturasDeEmpresas.AsNoTracking()
            .Where(fatura => empresaIds.Contains(fatura.EmpresaId) && EmAberto.Contains(fatura.Situacao) && fatura.Vencimento < hoje)
            .GroupBy(fatura => fatura.EmpresaId)
            .Select(grupo => new { Id = grupo.Key, Total = grupo.Count() })
            .ToDictionaryAsync(item => item.Id, item => item.Total, cancellationToken);
    }

    public Task<List<FaturaDaEmpresa>> FaturasVencidasAsync(int empresaId, int diasDeTolerancia, CancellationToken cancellationToken)
    {
        var limite = HojeUtc.AddDays(-diasDeTolerancia);
        return db.FaturasDeEmpresas.AsNoTracking()
            .Where(fatura => fatura.EmpresaId == empresaId && EmAberto.Contains(fatura.Situacao) && fatura.Vencimento < limite)
            .OrderBy(fatura => fatura.Vencimento)
            .ToListAsync(cancellationToken);
    }

    public async Task ReavaliarBloqueioAsync(int empresaId, CancellationToken cancellationToken)
    {
        var empresa = await db.Empresas.FirstOrDefaultAsync(item => item.Id == empresaId, cancellationToken);
        if (empresa is null) return;

        var pendentes = await FaturasVencidasAsync(empresaId, empresa.DiasDeTolerancia, cancellationToken);
        if (pendentes.Count == 0 && empresa.MotivoDaSituacao == MotivoAutomatico)
        {
            empresa.Situacao = "active";
            empresa.MotivoDaSituacao = null;
            empresa.SituacaoAlteradaEm = Agora;
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Empresa {CompanyId} reativada: nada vencido em aberto.", empresaId);
        }
    }

    public async Task<JsonObject> ListarAsync(int empresaId, CancellationToken cancellationToken)
    {
        var faturas = await db.FaturasDeEmpresas.AsNoTracking()
            .Where(fatura => fatura.EmpresaId == empresaId)
            .OrderByDescending(fatura => fatura.Vencimento).ThenByDescending(fatura => fatura.Id)
            .Take(60)
            .ToListAsync(cancellationToken);

        var hoje = HojeUtc;
        var inicioDoAno = new DateOnly(Agora.ToOffset(Calendario.Fuso).Year, 1, 1);
        var abertas = faturas.Where(fatura => EmAberto.Contains(fatura.Situacao)).ToList();
        var vencidas = abertas.Where(fatura => fatura.Vencimento < hoje).ToList();
        var aVencer = abertas.Where(fatura => fatura.Vencimento >= hoje).OrderBy(fatura => fatura.Vencimento).ToList();
        var pagas = faturas.Where(fatura => fatura.Situacao == "paid" && fatura.Vencimento >= inicioDoAno);
        static double Somar(IEnumerable<FaturaDaEmpresa> lista) => lista.Aggregate(0d, (total, fatura) => total + (double)fatura.Valor);

        return new JsonObject
        {
            ["invoices"] = new JsonArray(faturas.Select(fatura => (JsonNode?)Json(fatura)).ToArray()),
            ["resumo"] = new JsonObject
            {
                ["vencidas"] = vencidas.Count,
                ["valorVencido"] = Somar(vencidas),
                ["emAberto"] = abertas.Count,
                ["valorEmAberto"] = Somar(abertas),
                ["proximoVencimento"] = aVencer.Count > 0 ? Calendario.Texto(aVencer[0].Vencimento) : null,
                ["pagoNoAno"] = pagas.Aggregate(0d, (total, fatura) => total + (double)(fatura.ValorPago ?? fatura.Valor))
            },
            ["emissaoAutomatica"] = gateways.DaPlataforma().Configurado
        };
    }

    public static string ProximoVencimento(int dia, DateOnly hoje)
    {
        var seguro = Math.Min(Math.Max(dia == 0 ? 10 : dia, 1), 28);
        var alvo = new DateOnly(hoje.Year, hoje.Month, seguro);
        if (seguro <= hoje.Day)
        {
            alvo = alvo.AddMonths(1);
        }
        return Calendario.Texto(alvo);
    }

    private static bool Informado(JsonObject corpo, string campo, out JsonNode? valor) =>
        corpo.TryGetPropertyValue(campo, out valor) && !(valor is JsonValue texto && texto.TryGetValue<string>(out var conteudo) && conteudo.Length == 0);

    private static string? Preenchido(JsonNode? valor) => CorpoDoCatalogo.Texto(valor) is { Length: > 0 } texto ? texto : null;

    public async Task<JsonObject> EmitirAsync(int empresaId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresa = await db.Empresas.FirstOrDefaultAsync(item => item.Id == empresaId, cancellationToken)
                      ?? throw AppException.NotFound(EmpresaService.ErroEmpresaNaoEncontrada);

        var informado = Informado(corpo, "amount", out var bruto);
        var valor = informado ? CorpoDoCatalogo.Numero(bruto) : (double)empresa.Mensalidade;
        if (!double.IsFinite(valor) || valor <= 0)
        {
            throw new AppException("ERR_INVOICE_AMOUNT_REQUIRED");
        }

        var vencimentoTexto = Preenchido(corpo["dueDate"]) ?? ProximoVencimento(empresa.DiaDeVencimento, Calendario.DiaLocal(Agora));
        var vencimento = Calendario.Ler(vencimentoTexto) ?? throw new AppException("ERR_INVALID_DATE");
        var tipo = corpo["billingType"] is null ? "boleto" : CorpoDoCatalogo.Texto(corpo["billingType"]) ?? "boleto";
        var gateway = gateways.DaPlataforma();
        var automatica = !CorpoDoCatalogo.Verdadeiro(corpo["manual"]) && gateway.Configurado;

        var fatura = new FaturaDaEmpresa
        {
            EmpresaId = empresaId,
            Descricao = Preenchido(corpo["description"]) ?? $"Mensalidade {vencimentoTexto[5..7]}/{vencimentoTexto[..4]}",
            Valor = Precificacao.Gravavel(valor, 2),
            Vencimento = vencimento,
            Situacao = "pending",
            TipoDeCobranca = tipo,
            Provedor = automatica ? gateway.Nome : "manual",
            LinhaDigitavel = Preenchido(corpo["digitableLine"]),
            UrlDoBoleto = Preenchido(corpo["bankSlipUrl"]),
            Observacoes = Preenchido(corpo["notes"])
        };
        db.FaturasDeEmpresas.Add(fatura);
        await db.SaveChangesAsync(cancellationToken);

        if (!automatica)
        {
            return new JsonObject
            {
                ["id"] = fatura.Id,
                ["companyId"] = fatura.EmpresaId,
                ["description"] = fatura.Descricao,
                ["amount"] = valor,
                ["dueDate"] = vencimentoTexto,
                ["status"] = fatura.Situacao,
                ["billingType"] = fatura.TipoDeCobranca,
                ["provider"] = fatura.Provedor,
                ["digitableLine"] = fatura.LinhaDigitavel,
                ["bankSlipUrl"] = fatura.UrlDoBoleto,
                ["notes"] = fatura.Observacoes,
                ["createdAt"] = SerializadorDoCrm.Data(fatura.CriadoEm),
                ["updatedAt"] = SerializadorDoCrm.Data(fatura.AtualizadoEm)
            };
        }

        try
        {
            var clienteId = await gateway.GarantirClienteAsync(
                new DadosDoClienteNoGateway(empresa.Nome, empresa.Documento, empresa.Email, empresa.Telefone), empresa.ClienteNoGateway, cancellationToken);
            if (clienteId != empresa.ClienteNoGateway)
            {
                empresa.ClienteNoGateway = clienteId;
                await db.SaveChangesAsync(cancellationToken);
            }

            var cobranca = await gateway.EmitirAsync(new PedidoDeCobranca(clienteId, valor, vencimentoTexto, fatura.Descricao, tipo), cancellationToken);
            fatura.CobrancaNoProvedor = cobranca.Id;
            fatura.Situacao = cobranca.Situacao;
            fatura.UrlDoBoleto = Vazio(cobranca.UrlBoleto);
            fatura.LinhaDigitavel = Vazio(cobranca.LinhaDigitavel);
            fatura.PixCopiaECola = Vazio(cobranca.PixCopiaECola);
            fatura.UrlDaFatura = Vazio(cobranca.UrlFatura);
            fatura.UltimoErro = null;
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            var motivo = string.IsNullOrEmpty(erro.Message) ? "Falha desconhecida" : erro.Message[..Math.Min(500, erro.Message.Length)];
            logger.LogError("Falha ao emitir cobranca da empresa {CompanyId}: {Motivo}", empresaId, motivo);
            fatura.Situacao = "failed";
            fatura.UltimoErro = motivo;
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }

        return Json(fatura);
    }

    private static string? Vazio(string? valor) => string.IsNullOrEmpty(valor) ? null : valor;

    private async Task<FaturaDaEmpresa> BuscarAsync(int faturaId, CancellationToken cancellationToken) =>
        await db.FaturasDeEmpresas.FirstOrDefaultAsync(fatura => fatura.Id == faturaId, cancellationToken)
        ?? throw AppException.NotFound("ERR_NO_INVOICE_FOUND");

    private async Task<JsonObject> ComEmpresaAsync(FaturaDaEmpresa fatura, CancellationToken cancellationToken)
    {
        var json = Json(fatura);
        var empresa = await db.Empresas.AsNoTracking().FirstOrDefaultAsync(item => item.Id == fatura.EmpresaId, cancellationToken);
        json["company"] = empresa is null ? null : EmpresaJson.De(empresa);
        return json;
    }

    private static DateTimeOffset? Momento(string? texto)
    {
        if (string.IsNullOrEmpty(texto)) return null;
        if (DateOnly.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia))
        {
            return new DateTimeOffset(dia.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        }
        return DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var momento) ? momento : null;
    }

    public async Task<JsonObject> BaixarAsync(int faturaId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var fatura = await BuscarAsync(faturaId, cancellationToken);
        if (fatura.Situacao == "canceled")
        {
            throw new AppException("ERR_INVOICE_CANCELED");
        }

        var valorPago = Informado(corpo, "paidAmount", out var bruto) ? CorpoDoCatalogo.Numero(bruto) : (double?)null;
        fatura.Situacao = "paid";
        fatura.PagaEm = Momento(Preenchido(corpo["paidAt"])) ?? Agora;
        fatura.ValorPago = valorPago is { } pago && double.IsFinite(pago) ? Precificacao.Gravavel(pago, 2) : fatura.Valor;
        if (corpo["notes"] is not null) fatura.Observacoes = CorpoDoCatalogo.Texto(corpo["notes"]);
        await db.SaveChangesAsync(cancellationToken);

        await ReavaliarBloqueioAsync(fatura.EmpresaId, cancellationToken);
        return await ComEmpresaAsync(fatura, cancellationToken);
    }

    public async Task<JsonObject> EstornarAsync(int faturaId, CancellationToken cancellationToken)
    {
        var fatura = await BuscarAsync(faturaId, cancellationToken);
        fatura.Situacao = "pending";
        fatura.PagaEm = null;
        fatura.ValorPago = null;
        await db.SaveChangesAsync(cancellationToken);
        return await ComEmpresaAsync(fatura, cancellationToken);
    }

    public async Task<JsonObject> CancelarAsync(int faturaId, CancellationToken cancellationToken)
    {
        var fatura = await BuscarAsync(faturaId, cancellationToken);
        if (fatura.Situacao == "paid")
        {
            throw new AppException("ERR_INVOICE_ALREADY_PAID");
        }

        if (!string.IsNullOrEmpty(fatura.CobrancaNoProvedor))
        {
            var gateway = gateways.DaPlataforma();
            if (gateway.Configurado)
            {
                try
                {
                    await gateway.CancelarAsync(fatura.CobrancaNoProvedor, cancellationToken);
                }
                catch (AppException erro)
                {
                    fatura.UltimoErro = string.IsNullOrEmpty(erro.Message) ? null : erro.Message[..Math.Min(500, erro.Message.Length)];
                }
            }
        }

        fatura.Situacao = "canceled";
        await db.SaveChangesAsync(cancellationToken);
        await ReavaliarBloqueioAsync(fatura.EmpresaId, cancellationToken);
        return await ComEmpresaAsync(fatura, cancellationToken);
    }

    public async Task<JsonObject> SincronizarAsync(int faturaId, CancellationToken cancellationToken)
    {
        var fatura = await BuscarAsync(faturaId, cancellationToken);
        if (string.IsNullOrEmpty(fatura.CobrancaNoProvedor))
        {
            throw new AppException("ERR_INVOICE_NOT_FROM_PROVIDER");
        }

        var gateway = gateways.DaPlataforma();
        if (!gateway.Configurado)
        {
            throw new AppException("ERR_BILLING_NOT_CONFIGURED");
        }

        var cobranca = await gateway.ConsultarAsync(fatura.CobrancaNoProvedor, cancellationToken);
        fatura.Situacao = cobranca.Situacao;
        fatura.PagaEm = cobranca.PagoEm ?? fatura.PagaEm;
        fatura.ValorPago = cobranca.ValorPago is { } pago ? Precificacao.Gravavel(pago, 2) : fatura.ValorPago;
        fatura.UrlDoBoleto = Vazio(cobranca.UrlBoleto) ?? fatura.UrlDoBoleto;
        fatura.LinhaDigitavel = Vazio(cobranca.LinhaDigitavel) ?? fatura.LinhaDigitavel;
        fatura.PixCopiaECola = Vazio(cobranca.PixCopiaECola) ?? fatura.PixCopiaECola;
        fatura.UrlDaFatura = Vazio(cobranca.UrlFatura) ?? fatura.UrlDaFatura;
        fatura.UltimoErro = null;
        await db.SaveChangesAsync(cancellationToken);

        await ReavaliarBloqueioAsync(fatura.EmpresaId, cancellationToken);
        return await ComEmpresaAsync(fatura, cancellationToken);
    }

    public void ConferirTokenDoWebhook(string? recebido)
    {
        var esperado = gateways.TokenDoWebhookDaPlataforma;
        if (string.IsNullOrEmpty(esperado))
        {
            logger.LogWarning("Webhook do Asaas recebido sem ASAAS_WEBHOOK_TOKEN definido.");
            throw new AppException("ERR_WEBHOOK_NOT_CONFIGURED", 503);
        }

        if (!string.Equals(recebido, esperado, StringComparison.Ordinal))
        {
            throw new AppException("ERR_NO_PERMISSION", 401);
        }
    }

    public async Task ProcessarWebhookAsync(JsonObject? evento, CancellationToken cancellationToken)
    {
        var nome = CorpoDoCatalogo.Texto(evento?["event"]);
        var pagamento = evento?["payment"] as JsonObject;
        var cobrancaId = CorpoDoCatalogo.Texto(pagamento?["id"]);

        if (string.IsNullOrEmpty(nome) || string.IsNullOrEmpty(cobrancaId))
        {
            logger.LogWarning("Webhook do Asaas sem evento ou sem id de cobranca.");
            return;
        }

        if (!EventosDoAsaas.TryGetValue(nome, out var novaSituacao))
        {
            logger.LogInformation("Webhook do Asaas ignorado: evento {Evento}.", nome);
            return;
        }

        var fatura = await db.FaturasDeEmpresas.FirstOrDefaultAsync(item => item.CobrancaNoProvedor == cobrancaId, cancellationToken);
        if (fatura is null)
        {
            logger.LogWarning("Webhook do Asaas para cobranca {Cobranca}, que nao existe aqui.", cobrancaId);
            return;
        }

        if (fatura.Situacao == "canceled" && novaSituacao != "paid")
        {
            return;
        }

        var paga = novaSituacao == "paid";
        fatura.Situacao = novaSituacao;
        fatura.PagaEm = paga ? Momento(Preenchido(pagamento!["paymentDate"])) ?? Agora : null;
        if (paga)
        {
            var liquido = pagamento!["netValue"] ?? pagamento["value"];
            fatura.ValorPago = liquido is null ? fatura.Valor : Precificacao.Gravavel(CorpoDoCatalogo.Numero(liquido), 2);
        }
        else
        {
            fatura.ValorPago = null;
        }
        fatura.UrlDoBoleto = Preenchido(pagamento!["bankSlipUrl"]) ?? fatura.UrlDoBoleto;
        fatura.UrlDaFatura = Preenchido(pagamento["invoiceUrl"]) ?? fatura.UrlDaFatura;
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Fatura {Fatura} da empresa {CompanyId}: {Evento} -> {Situacao}.", fatura.Id, fatura.EmpresaId, nome, novaSituacao);
        await ReavaliarBloqueioAsync(fatura.EmpresaId, cancellationToken);
    }

    public async Task RodarBloqueioPorInadimplenciaAsync(CancellationToken cancellationToken)
    {
        var hoje = HojeUtc;
        var empresas = await db.Empresas.Where(empresa => empresa.BloquearSeInadimplente).ToListAsync(cancellationToken);

        foreach (var empresa in empresas)
        {
            var vencidas = await FaturasVencidasAsync(empresa.Id, empresa.DiasDeTolerancia, cancellationToken);
            if (vencidas.Count > 0 && empresa.Situacao == "active")
            {
                empresa.Situacao = "suspended";
                empresa.MotivoDaSituacao = MotivoAutomatico;
                empresa.SituacaoAlteradaEm = Agora;
                await db.SaveChangesAsync(cancellationToken);
                await db.Usuarios.Where(usuario => usuario.EmpresaId == empresa.Id)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(usuario => usuario.VersaoDoToken, usuario => usuario.VersaoDoToken + 1).SetProperty(usuario => usuario.AtualizadoEm, Agora), cancellationToken);
                logger.LogInformation("Empresa {CompanyId} ({Nome}) suspensa: {Total} fatura(s) vencida(s).", empresa.Id, empresa.Nome, vencidas.Count);
                continue;
            }

            if (vencidas.Count == 0 && empresa.Situacao != "active" && empresa.MotivoDaSituacao == MotivoAutomatico)
            {
                empresa.Situacao = "active";
                empresa.MotivoDaSituacao = null;
                empresa.SituacaoAlteradaEm = Agora;
                await db.SaveChangesAsync(cancellationToken);
                logger.LogInformation("Empresa {CompanyId} ({Nome}) reativada: nada vencido em aberto.", empresa.Id, empresa.Nome);
            }
        }

        await db.FaturasDeEmpresas.Where(fatura => fatura.Situacao == "pending" && fatura.Vencimento < hoje)
            .ExecuteUpdateAsync(setters => setters.SetProperty(fatura => fatura.Situacao, "overdue").SetProperty(fatura => fatura.AtualizadoEm, Agora), cancellationToken);
    }
}

public sealed class BloqueioPorInadimplencia(IServiceScopeFactory scopeFactory, TimeProvider relogio, ILogger<BloqueioPorInadimplencia> logger) : BackgroundService
{
    public static TimeSpan Atraso { get; set; } = TimeSpan.FromSeconds(30);
    public static TimeSpan Intervalo { get; set; } = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(Atraso, relogio, stoppingToken);
        await RodarAsync(stoppingToken);

        using var temporizador = new PeriodicTimer(Intervalo, relogio);
        while (await temporizador.WaitForNextTickAsync(stoppingToken))
        {
            await RodarAsync(stoppingToken);
        }
    }

    private async Task RodarAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<FaturamentoService>().RodarBloqueioPorInadimplenciaAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError("Falha no job de bloqueio por inadimplencia: {Mensagem}", exception.Message);
        }
    }
}
