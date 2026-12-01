using Unmess.Domain.Comum;

namespace Unmess.Domain.Produtos;

public sealed class Insumo : Entidade
{
    public string Nome { get; set; } = string.Empty;
    public string Unidade { get; set; } = "un";
    public decimal Custo { get; set; }
    public decimal PercentualDePerda { get; set; }
    public bool Ativo { get; set; } = true;
    public int EmpresaId { get; set; }
}

public sealed class ComposicaoDoProduto : Entidade
{
    public int ProdutoId { get; set; }
    public int InsumoId { get; set; }
    public Insumo? Insumo { get; set; }
    public decimal Quantidade { get; set; } = 1;
    public int EmpresaId { get; set; }
}

public sealed class AcabamentoDoProduto : Entidade
{
    public int ProdutoId { get; set; }
    public int AcabamentoId { get; set; }
    public Acabamento? Acabamento { get; set; }
    public bool Padrao { get; set; }
    public int EmpresaId { get; set; }
}
