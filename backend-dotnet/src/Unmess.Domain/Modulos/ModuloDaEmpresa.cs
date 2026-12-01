using Unmess.Domain.Comum;

namespace Unmess.Domain.Modulos;

public sealed class ModuloDaEmpresa : Entidade
{
    public int EmpresaId { get; set; }
    public string Chave { get; set; } = string.Empty;
    public bool Ativo { get; set; } = true;
    public string? Configuracao { get; set; }
}
