using Unmess.Domain.Comum;

namespace Unmess.Domain.Empresas;

public sealed class Empresa : Entidade
{
    public string Nome { get; set; } = string.Empty;
    public string? Documento { get; set; }
    public string? Email { get; set; }
    public string? Telefone { get; set; }
    public string Plano { get; set; } = "basic";
    public string Situacao { get; set; } = "active";
    public DateTimeOffset? Vencimento { get; set; }
    public string? Logo { get; set; }
    public string? Ramo { get; set; }
    public string? RazaoSocial { get; set; }
    public string? Endereco { get; set; }
    public string? MotivoDaSituacao { get; set; }
    public DateTimeOffset? SituacaoAlteradaEm { get; set; }
    public string? ClienteNoGateway { get; set; }
    public decimal Mensalidade { get; set; }
    public int DiaDeVencimento { get; set; } = 10;
    public bool BloquearSeInadimplente { get; set; }
    public int DiasDeTolerancia { get; set; } = 5;
}
