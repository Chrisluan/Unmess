using Unmess.Domain.Comum;

namespace Unmess.Domain.Layouts;

public sealed class LayoutDeTela : Entidade
{
    public int EmpresaId { get; set; }
    public string Slot { get; set; } = string.Empty;
    public string Escopo { get; set; } = EscoposDeLayout.Usuario;
    public int? CargoId { get; set; }
    public int? UsuarioId { get; set; }
    public string Itens { get; set; } = "[]";
    public bool Travado { get; set; }
}

public static class EscoposDeLayout
{
    public const string Usuario = "user";
    public const string Cargo = "role";
    public const string Empresa = "company";

    public static bool Valido(string? escopo) => escopo is Usuario or Cargo or Empresa;
}
