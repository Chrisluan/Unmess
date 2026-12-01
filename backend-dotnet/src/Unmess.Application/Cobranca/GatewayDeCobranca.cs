namespace Unmess.Application.Cobranca;

public sealed record DadosDoClienteNoGateway(string Nome, string? Documento, string? Email, string? Telefone);

public sealed record PedidoDeCobranca(string ClienteId, double Valor, string Vencimento, string Descricao, string Tipo = "boleto", string? ReferenciaExterna = null);

public sealed record CobrancaEmitida(
    string Id,
    string Situacao,
    string? UrlBoleto = null,
    string? LinhaDigitavel = null,
    string? PixCopiaECola = null,
    string? PixQrCode = null,
    string? UrlFatura = null,
    double? ValorPago = null,
    double? Valor = null,
    string? Vencimento = null,
    DateTimeOffset? PagoEm = null,
    string? Forma = null,
    bool Estornada = false);

public sealed record CredencialDoGateway(string Chave, string Ambiente);

public interface IGatewayDeCobranca
{
    string Nome { get; }
    bool Configurado { get; }
    Task<string> GarantirClienteAsync(DadosDoClienteNoGateway dados, string? clienteIdExistente, CancellationToken cancellationToken);
    Task<CobrancaEmitida> EmitirAsync(PedidoDeCobranca pedido, CancellationToken cancellationToken);
    Task<CobrancaEmitida> ConsultarAsync(string cobrancaId, CancellationToken cancellationToken);
    Task CancelarAsync(string cobrancaId, CancellationToken cancellationToken);
    Task<string?> TestarAsync(CancellationToken cancellationToken);
}

public interface IGatewaysDeCobranca
{
    IGatewayDeCobranca DaPlataforma();
    IGatewayDeCobranca DaEmpresa(CredencialDoGateway credencial);
    string? TokenDoWebhookDaPlataforma { get; }
}

public static class SituacoesDoAsaas
{
    private static readonly Dictionary<string, string> Situacoes = new()
    {
        ["PENDING"] = "pending",
        ["AWAITING_RISK_ANALYSIS"] = "pending",
        ["CONFIRMED"] = "paid",
        ["RECEIVED"] = "paid",
        ["RECEIVED_IN_CASH"] = "paid",
        ["OVERDUE"] = "overdue",
        ["REFUNDED"] = "canceled",
        ["CHARGEBACK_REQUESTED"] = "paid",
        ["DELETED"] = "canceled",
        ["CANCELED"] = "canceled"
    };

    private static readonly HashSet<string> Estornos = ["REFUNDED", "REFUND_REQUESTED", "REFUND_IN_PROGRESS", "CHARGEBACK_REQUESTED"];

    public static readonly IReadOnlyDictionary<string, string> Tipos = new Dictionary<string, string>
    {
        ["boleto"] = "BOLETO",
        ["pix"] = "PIX",
        ["indefinido"] = "UNDEFINED"
    };

    public static string Situacao(string? status) => status is not null && Situacoes.TryGetValue(status, out var situacao) ? situacao : "pending";

    public static bool Estornada(string? status) => status is not null && Estornos.Contains(status);

    public static string? Forma(string? tipo) => tipo switch
    {
        "PIX" => "pix",
        "BOLETO" => "boleto",
        "CREDIT_CARD" or "DEBIT_CARD" => "cartao",
        _ => null
    };

    public static string? SomenteDigitos(string? valor)
    {
        if (string.IsNullOrEmpty(valor)) return null;
        var limpo = new string(valor.Where(char.IsAsciiDigit).ToArray());
        return limpo.Length == 0 ? null : limpo;
    }
}
