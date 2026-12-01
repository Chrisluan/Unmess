using Unmess.Domain.Comum;

namespace Unmess.Domain.Crm;

public sealed class Negocio : Entidade
{
    public string Titulo { get; set; } = string.Empty;
    public decimal Valor { get; set; }
    public string? Situacao { get; set; }
    public int EmpresaId { get; set; }
    public int? EtapaId { get; set; }
    public int? QuadroId { get; set; }
    public int? ResponsavelId { get; set; }
    public int? ContatoId { get; set; }
    public DateTimeOffset? GanhoEm { get; set; }
    public DateTimeOffset? EncerradoEm { get; set; }
    public DateTimeOffset? ArquivadoEm { get; set; }
}
