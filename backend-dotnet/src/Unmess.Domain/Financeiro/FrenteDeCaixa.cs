using Unmess.Domain.Comum;

namespace Unmess.Domain.Financeiro;

public sealed class SessaoDeCaixa : Entidade
{
    public string Situacao { get; set; } = "open";
    public DateTimeOffset AbertaEm { get; set; }
    public decimal ValorDeAbertura { get; set; }
    public DateTimeOffset? FechadaEm { get; set; }
    public decimal? ValorContado { get; set; }
    public decimal? ValorEsperado { get; set; }
    public decimal? Diferenca { get; set; }
    public string? Observacoes { get; set; }
    public int ContaId { get; set; }
    public int AbertaPorId { get; set; }
    public int? FechadaPorId { get; set; }
    public int EmpresaId { get; set; }
}

public sealed class MovimentoDeCaixa : Entidade
{
    public string Direcao { get; set; } = "in";
    public decimal Valor { get; set; }
    public string Motivo { get; set; } = string.Empty;
    public int SessaoId { get; set; }
    public int? LancamentoId { get; set; }
    public int UsuarioId { get; set; }
    public int EmpresaId { get; set; }
}

public sealed class VendaDeBalcao : Entidade
{
    public int Numero { get; set; }
    public decimal Total { get; set; }
    public decimal Desconto { get; set; }
    public string Forma { get; set; } = "cash";
    public int SessaoId { get; set; }
    public int? ClienteId { get; set; }
    public int? ContaAReceberId { get; set; }
    public int? LancamentoId { get; set; }
    public int UsuarioId { get; set; }
    public int EmpresaId { get; set; }
}

public sealed class ItemDaVendaDeBalcao : Entidade
{
    public string Nome { get; set; } = string.Empty;
    public decimal Quantidade { get; set; } = 1;
    public decimal PrecoUnitario { get; set; }
    public decimal Total { get; set; }
    public int VendaId { get; set; }
    public int? ProdutoId { get; set; }
    public int EmpresaId { get; set; }
}
