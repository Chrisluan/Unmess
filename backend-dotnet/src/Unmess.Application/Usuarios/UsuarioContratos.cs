using System.Text.Json;
using System.Text.Json.Serialization;

namespace Unmess.Application.Usuarios;

public sealed record FilaResumo(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("color")] string Cor);

public sealed record ConexaoResumo(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Nome);

public sealed record UsuarioSerializado(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("profile")] string Perfil,
    [property: JsonPropertyName("companyId")] int? EmpresaId,
    [property: JsonPropertyName("roleId")] int? CargoId,
    [property: JsonPropertyName("roleName")] string? NomeDoCargo,
    [property: JsonPropertyName("maxSimultaneousTickets")] int MaximoDeTicketsSimultaneos,
    [property: JsonPropertyName("online")] bool Online,
    [property: JsonPropertyName("lastSeenAt")] DateTimeOffset? VistoPorUltimoEm,
    [property: JsonPropertyName("whatsappId")] int? ConexaoWhatsappId,
    [property: JsonPropertyName("queues")] IReadOnlyList<FilaResumo> Filas,
    [property: JsonPropertyName("whatsapp")] ConexaoResumo? Conexao);

public sealed record UsuarioDetalhado(
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("profile")] string Perfil,
    [property: JsonPropertyName("tokenVersion")] int VersaoDoToken,
    [property: JsonPropertyName("whatsappId")] int? ConexaoWhatsappId,
    [property: JsonPropertyName("companyId")] int? EmpresaId,
    [property: JsonPropertyName("queues")] IReadOnlyList<FilaResumo> Filas,
    [property: JsonPropertyName("whatsapp")] ConexaoResumo? Conexao)
{
    [JsonPropertyName("companyName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NomeEmpresa { get; init; }
}

public sealed record UsuarioDaLista(
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("profile")] string Perfil,
    [property: JsonPropertyName("roleId")] int? CargoId,
    [property: JsonPropertyName("accessExceptions")] string? ExcecoesDeAcesso,
    [property: JsonPropertyName("role")] CargoResumo? Cargo,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CriadoEm,
    [property: JsonPropertyName("maxSimultaneousTickets")] int MaximoDeTicketsSimultaneos,
    [property: JsonPropertyName("online")] bool Online,
    [property: JsonPropertyName("lastSeenAt")] DateTimeOffset? VistoPorUltimoEm,
    [property: JsonPropertyName("queues")] IReadOnlyList<FilaResumo> Filas,
    [property: JsonPropertyName("whatsapp")] ConexaoResumo? Conexao);

public sealed record CargoResumo(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("isSystem")] bool Sistema);

public sealed record ListaDeUsuarios(
    [property: JsonPropertyName("users")] IReadOnlyList<UsuarioDaLista> Usuarios,
    [property: JsonPropertyName("count")] int Total,
    [property: JsonPropertyName("hasMore")] bool TemMais);

public sealed record DadosDoUsuario
{
    [JsonPropertyName("email")] public string? Email { get; init; }
    [JsonPropertyName("password")] public string? Senha { get; init; }
    [JsonPropertyName("name")] public string? Nome { get; init; }
    [JsonPropertyName("queueIds")] public List<int>? FilaIds { get; init; }
    [JsonPropertyName("whatsappId")] public JsonElement ConexaoWhatsappId { get; init; }
    [JsonPropertyName("roleId")] public int? CargoId { get; init; }
    [JsonPropertyName("maxSimultaneousTickets")] public int? MaximoDeTicketsSimultaneos { get; init; }
}
