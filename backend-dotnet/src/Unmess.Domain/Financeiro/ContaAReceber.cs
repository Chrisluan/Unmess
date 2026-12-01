using Unmess.Domain.Comum;

namespace Unmess.Domain.Financeiro;

public sealed class ContaAReceber : Entidade
{
    public string Descricao { get; set; } = string.Empty;
    public int Parcela { get; set; } = 1;
    public int Parcelas { get; set; } = 1;
    public DateOnly Vencimento { get; set; }
    public decimal Valor { get; set; }
    public DateTimeOffset? CanceladaEm { get; set; }
    public string? MotivoDoCancelamento { get; set; }
    public string? Observacoes { get; set; }
    public int? NegocioId { get; set; }
    public int? PedidoId { get; set; }
    public int? ClienteId { get; set; }
    public int? CondicaoDePagamentoId { get; set; }
    public int? CategoriaId { get; set; }
    public string? GatewayProvedor { get; set; }
    public string? GatewayAmbiente { get; set; }
    public string? GatewayCobrancaId { get; set; }
    public string? GatewaySituacao { get; set; }
    public string? GatewayFormaDeCobranca { get; set; }
    public decimal? GatewayValor { get; set; }
    public DateOnly? GatewayVencimento { get; set; }
    public string? BoletoUrl { get; set; }
    public string? FaturaUrl { get; set; }
    public string? LinhaDigitavel { get; set; }
    public string? PixCopiaECola { get; set; }
    public string? PixQrCode { get; set; }
    public DateTimeOffset? EmitidaEm { get; set; }
    public DateTimeOffset? GatewayConferidaEm { get; set; }
    public int EmpresaId { get; set; }
    public List<LancamentoFinanceiro> Lancamentos { get; set; } = [];
}

public sealed class ContaAPagar : Entidade
{
    public string Descricao { get; set; } = string.Empty;
    public int Parcela { get; set; } = 1;
    public int Parcelas { get; set; } = 1;
    public DateOnly Vencimento { get; set; }
    public decimal Valor { get; set; }
    public string? Documento { get; set; }
    public DateTimeOffset? CanceladaEm { get; set; }
    public string? MotivoDoCancelamento { get; set; }
    public string? Observacoes { get; set; }
    public int? FornecedorId { get; set; }
    public int? CategoriaId { get; set; }
    public int EmpresaId { get; set; }
    public List<LancamentoFinanceiro> Lancamentos { get; set; } = [];
}

public sealed class LancamentoFinanceiro : Entidade
{
    public string Direcao { get; set; } = "in";
    public decimal Valor { get; set; }
    public DateOnly OcorreuEm { get; set; }
    public string Forma { get; set; } = "cash";
    public string? Descricao { get; set; }
    public bool Transferencia { get; set; }
    public string? IdExterno { get; set; }
    public int ContaId { get; set; }
    public int? ContaAReceberId { get; set; }
    public int? ContaAPagarId { get; set; }
    public int? CategoriaId { get; set; }
    public int? UsuarioId { get; set; }
    public int EmpresaId { get; set; }
}

public sealed class CategoriaFinanceira : Entidade
{
    public string Nome { get; set; } = string.Empty;
    public string Tipo { get; set; } = string.Empty;
    public bool Ativa { get; set; } = true;
    public int EmpresaId { get; set; }
}

public sealed class Fornecedor : Entidade
{
    public string Nome { get; set; } = string.Empty;
    public string? Documento { get; set; }
    public string? Telefone { get; set; }
    public string? Email { get; set; }
    public string? Observacoes { get; set; }
    public bool Ativo { get; set; } = true;
    public int EmpresaId { get; set; }
}
