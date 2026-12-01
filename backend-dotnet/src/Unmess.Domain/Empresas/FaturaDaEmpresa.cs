using Unmess.Domain.Comum;

namespace Unmess.Domain.Empresas;

public sealed class FaturaDaEmpresa : Entidade
{
    public int EmpresaId { get; set; }
    public Empresa? Empresa { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal Valor { get; set; }
    public DateOnly Vencimento { get; set; }
    public string Situacao { get; set; } = "pending";
    public DateTimeOffset? PagaEm { get; set; }
    public decimal? ValorPago { get; set; }
    public string TipoDeCobranca { get; set; } = "boleto";
    public string Provedor { get; set; } = "manual";
    public string? CobrancaNoProvedor { get; set; }
    public string? UrlDoBoleto { get; set; }
    public string? LinhaDigitavel { get; set; }
    public string? PixCopiaECola { get; set; }
    public string? UrlDaFatura { get; set; }
    public string? UltimoErro { get; set; }
    public string? Observacoes { get; set; }
}
