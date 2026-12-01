using Unmess.Domain.Comum;

namespace Unmess.Domain.Usuarios;

public sealed class Cargo : Entidade
{
    public string Nome { get; set; } = string.Empty;
    public string? Slug { get; set; }
    public string? Descricao { get; set; }
    public string Permissoes { get; set; } = "[]";
    public string? Escopos { get; set; }
    public bool Sistema { get; set; }
    public int EmpresaId { get; set; }
}
