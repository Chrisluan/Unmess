using Unmess.Domain.Comum;

namespace Unmess.Domain.Produtos;

public sealed class Acabamento : Entidade
{
    public string Nome { get; set; } = string.Empty;
    public string Base { get; set; } = "unidade";
    public decimal Custo { get; set; }
    public decimal CustoMinimo { get; set; }
    public string FormacaoDePreco { get; set; } = "calculado";
    public decimal Preco { get; set; }
    public decimal PrecoMinimo { get; set; }
    public bool Ativo { get; set; } = true;
    public int EmpresaId { get; set; }
}
