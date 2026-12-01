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
    public int? NegocioId { get; set; }
    public int? PedidoId { get; set; }
    public int? ClienteId { get; set; }
    public int EmpresaId { get; set; }
}

public sealed class LancamentoFinanceiro : Entidade
{
    public string Direcao { get; set; } = "in";
    public decimal Valor { get; set; }
    public int? ContaAReceberId { get; set; }
    public int EmpresaId { get; set; }
}
