using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using Unmess.Application.Cobranca;
using Unmess.Application.Common;

namespace Unmess.Infrastructure.Cobranca;

public sealed class OpcoesDoAsaas
{
    public const string SectionName = "Asaas";

    public string? ApiKey { get; set; }
    public string? Environment { get; set; }
    public string? WebhookToken { get; set; }
    public string? SandboxUrl { get; set; }
    public string? ProductionUrl { get; set; }
}

public sealed class GatewaysDeCobranca(IHttpClientFactory httpClientFactory, IConfiguration configuration) : IGatewaysDeCobranca
{
    public const string NomeDoCliente = "asaas";

    private OpcoesDoAsaas Opcoes()
    {
        var opcoes = configuration.GetSection(OpcoesDoAsaas.SectionName).Get<OpcoesDoAsaas>() ?? new OpcoesDoAsaas();
        opcoes.ApiKey = Preenchido(opcoes.ApiKey) ?? Preenchido(configuration["ASAAS_API_KEY"]);
        opcoes.Environment = Preenchido(opcoes.Environment) ?? Preenchido(configuration["ASAAS_ENV"]);
        opcoes.WebhookToken = Preenchido(opcoes.WebhookToken) ?? Preenchido(configuration["ASAAS_WEBHOOK_TOKEN"]);
        return opcoes;
    }

    public string? TokenDoWebhookDaPlataforma => Opcoes().WebhookToken;

    public IGatewayDeCobranca DaPlataforma()
    {
        var opcoes = Opcoes();
        return new AsaasGateway(httpClientFactory.CreateClient(NomeDoCliente), opcoes.ApiKey, Base(opcoes, opcoes.Environment));
    }

    public IGatewayDeCobranca DaEmpresa(CredencialDoGateway credencial) =>
        new AsaasGateway(httpClientFactory.CreateClient(NomeDoCliente), credencial.Chave, Base(Opcoes(), credencial.Ambiente));

    private static string Base(OpcoesDoAsaas opcoes, string? ambiente) => ambiente == "production"
        ? Preenchido(opcoes.ProductionUrl) ?? "https://api.asaas.com/v3"
        : Preenchido(opcoes.SandboxUrl) ?? "https://api-sandbox.asaas.com/v3";

    private static string? Preenchido(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor;
}

public sealed class AsaasGateway(HttpClient http, string? chave, string baseUrl) : IGatewayDeCobranca
{
    public string Nome => "asaas";

    public bool Configurado => !string.IsNullOrEmpty(chave);

    private async Task<JsonObject> ChamarAsync(string caminho, HttpMethod? metodo, object? corpo, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(chave))
        {
            throw new AppException("ERR_BILLING_NOT_CONFIGURED");
        }

        HttpResponseMessage resposta;
        try
        {
            using var requisicao = new HttpRequestMessage(metodo ?? HttpMethod.Get, baseUrl.TrimEnd('/') + caminho);
            requisicao.Headers.TryAddWithoutValidation("access_token", chave);
            if (corpo is not null)
            {
                var json = JsonSerializer.Serialize(corpo, new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull });
                requisicao.Content = new StringContent(json, Encoding.UTF8, "application/json");
            }
            resposta = await http.SendAsync(requisicao, cancellationToken);
        }
        catch (Exception erro) when (erro is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new AppException($"Não foi possível falar com o Asaas: {erro.Message}", 502);
        }

        using (resposta)
        {
            var texto = await resposta.Content.ReadAsStringAsync(cancellationToken);
            JsonObject dados;
            try
            {
                dados = string.IsNullOrEmpty(texto) ? [] : JsonNode.Parse(texto) as JsonObject ?? [];
            }
            catch (JsonException)
            {
                dados = [];
            }

            if (resposta.StatusCode == HttpStatusCode.Unauthorized)
            {
                throw new AppException("ERR_INTEGRACAO_CHAVE_RECUSADA");
            }

            if (!resposta.IsSuccessStatusCode)
            {
                var descricoes = (dados["errors"] as JsonArray)?.Select(erro => erro?["description"]?.ToString()).Where(item => item is not null).ToList();
                var descricao = descricoes is { Count: > 0 } ? string.Join(" ", descricoes) : $"Asaas respondeu {(int)resposta.StatusCode}";
                throw new AppException(descricao);
            }

            return dados;
        }
    }

    private static string? Texto(JsonObject dados, string campo) => dados[campo] is JsonValue valor && valor.TryGetValue<string>(out var texto) && texto.Length > 0 ? texto : null;

    private static double? Numero(JsonObject dados, string campo) =>
        dados[campo] is JsonValue valor && double.TryParse(valor.ToJsonString().Trim('"'), NumberStyles.Float, CultureInfo.InvariantCulture, out var numero) ? numero : null;

    private static DateTimeOffset? Dia(string? texto) =>
        DateOnly.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia)
            ? new DateTimeOffset(dia.ToDateTime(new TimeOnly(12, 0)), TimeSpan.FromHours(-3))
            : null;

    public static CobrancaEmitida Traduzir(JsonObject cobranca)
    {
        var status = Texto(cobranca, "status");
        return new CobrancaEmitida(
            Texto(cobranca, "id") ?? string.Empty,
            SituacoesDoAsaas.Situacao(status),
            Texto(cobranca, "bankSlipUrl"),
            Texto(cobranca, "identificationField"),
            Texto(cobranca, "payload"),
            Texto(cobranca, "encodedImage"),
            Texto(cobranca, "invoiceUrl"),
            Numero(cobranca, "netValue"),
            Numero(cobranca, "value"),
            Texto(cobranca, "dueDate"),
            Dia(Texto(cobranca, "paymentDate")) ?? Dia(Texto(cobranca, "clientPaymentDate")),
            SituacoesDoAsaas.Forma(Texto(cobranca, "billingType")),
            SituacoesDoAsaas.Estornada(status));
    }

    private static object CorpoDoCliente(DadosDoClienteNoGateway dados) => new
    {
        name = dados.Nome,
        cpfCnpj = SituacoesDoAsaas.SomenteDigitos(dados.Documento),
        email = string.IsNullOrEmpty(dados.Email) ? null : dados.Email,
        mobilePhone = SituacoesDoAsaas.SomenteDigitos(dados.Telefone)
    };

    public async Task<string> GarantirClienteAsync(DadosDoClienteNoGateway dados, string? clienteIdExistente, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(clienteIdExistente))
        {
            await ChamarAsync($"/customers/{clienteIdExistente}", HttpMethod.Post, CorpoDoCliente(dados), cancellationToken);
            return clienteIdExistente;
        }

        var criado = await ChamarAsync("/customers", HttpMethod.Post, CorpoDoCliente(dados), cancellationToken);
        return Texto(criado, "id") ?? string.Empty;
    }

    public async Task<CobrancaEmitida> EmitirAsync(PedidoDeCobranca pedido, CancellationToken cancellationToken)
    {
        var cobranca = await ChamarAsync("/payments", HttpMethod.Post, new
        {
            customer = pedido.ClienteId,
            billingType = SituacoesDoAsaas.Tipos.GetValueOrDefault(pedido.Tipo, "BOLETO"),
            value = pedido.Valor,
            dueDate = pedido.Vencimento,
            description = pedido.Descricao,
            externalReference = string.IsNullOrEmpty(pedido.ReferenciaExterna) ? null : pedido.ReferenciaExterna
        }, cancellationToken);
        var id = Texto(cobranca, "id");

        if (Texto(cobranca, "billingType") is "BOLETO" or "UNDEFINED")
        {
            try
            {
                var boleto = await ChamarAsync($"/payments/{id}/identificationField", null, null, cancellationToken);
                cobranca["identificationField"] = boleto["identificationField"]?.DeepClone();
            }
            catch (AppException)
            {
            }
        }

        try
        {
            var pix = await ChamarAsync($"/payments/{id}/pixQrCode", null, null, cancellationToken);
            cobranca["payload"] = pix["payload"]?.DeepClone();
            cobranca["encodedImage"] = pix["encodedImage"]?.DeepClone();
        }
        catch (AppException)
        {
        }

        return Traduzir(cobranca);
    }

    public async Task<CobrancaEmitida> ConsultarAsync(string cobrancaId, CancellationToken cancellationToken) =>
        Traduzir(await ChamarAsync($"/payments/{cobrancaId}", null, null, cancellationToken));

    public async Task CancelarAsync(string cobrancaId, CancellationToken cancellationToken)
    {
        try
        {
            await ChamarAsync($"/payments/{cobrancaId}", HttpMethod.Delete, null, cancellationToken);
        }
        catch (AppException)
        {
            CobrancaEmitida? situacao = null;
            try
            {
                situacao = await ConsultarAsync(cobrancaId, cancellationToken);
            }
            catch (AppException)
            {
            }
            if (situacao?.Situacao == "canceled") return;
            throw;
        }
    }

    public async Task<string?> TestarAsync(CancellationToken cancellationToken)
    {
        JsonObject? conta;
        try
        {
            conta = await ChamarAsync("/myAccount/commercialInfo", null, null, cancellationToken);
        }
        catch (AppException erro) when (erro.Message != "ERR_INTEGRACAO_CHAVE_RECUSADA")
        {
            await ChamarAsync("/customers?limit=1", null, null, cancellationToken);
            conta = null;
        }
        return conta is null ? null : Texto(conta, "companyName") ?? Texto(conta, "name");
    }
}
