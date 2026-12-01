using Unmess.Domain.Comum;

namespace Unmess.Domain.Produtos;

public sealed class Insumo : Entidade
{
    public string Nome { get; set; } = string.Empty;
    public bool Ativo { get; set; } = true;
    public int EmpresaId { get; set; }
}

public sealed class ComposicaoDoProduto : Entidade
{
    public int ProdutoId { get; set; }
    public int InsumoId { get; set; }
    public Insumo? Insumo { get; set; }
    public int EmpresaId { get; set; }
}
