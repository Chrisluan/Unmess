using Unmess.Domain.Comum;

namespace Unmess.Domain.Financeiro;

public sealed class ContaFinanceira : Entidade
{
    public string Nome { get; set; } = string.Empty;
    public string Tipo { get; set; } = "cash";
    public decimal SaldoInicial { get; set; }
    public bool Ativa { get; set; } = true;
    public int EmpresaId { get; set; }
}

public sealed class IntegracaoDeCobranca : Entidade
{
    public bool Ativa { get; set; }
    public string? ChaveCifrada { get; set; }
    public int? ContaId { get; set; }
    public int EmpresaId { get; set; }
}
