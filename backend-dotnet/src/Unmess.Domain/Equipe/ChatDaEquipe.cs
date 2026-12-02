using Unmess.Domain.Comum;
using Unmess.Domain.Usuarios;

namespace Unmess.Domain.Equipe;

public sealed class CanalDaEquipe : Entidade
{
    public int EmpresaId { get; set; }
    public string Tipo { get; set; } = "channel";
    public string? Nome { get; set; }
    public string? Topico { get; set; }
    public string? ChaveDaConversa { get; set; }
    public int Posicao { get; set; }
    public bool Arquivado { get; set; }
    public int? CriadoPorId { get; set; }
}

public sealed class MembroDoCanal : Entidade
{
    public int CanalId { get; set; }
    public int UsuarioId { get; set; }
    public int UltimaMensagemLida { get; set; }
}

public sealed class MensagemDaEquipe : Entidade
{
    public int EmpresaId { get; set; }
    public int CanalId { get; set; }
    public CanalDaEquipe? Canal { get; set; }
    public int? UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public string Texto { get; set; } = string.Empty;
    public DateTimeOffset? EditadaEm { get; set; }
    public DateTimeOffset? ApagadaEm { get; set; }
}
