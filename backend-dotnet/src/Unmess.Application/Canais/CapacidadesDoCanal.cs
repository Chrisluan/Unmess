using System.Text.Json.Serialization;
using Unmess.Domain.Conexoes;

namespace Unmess.Application.Canais;

public sealed record CapacidadesDoCanal(
    [property: JsonPropertyName("qrCode")] bool QrCode,
    [property: JsonPropertyName("editMessage")] bool EditarMensagem,
    [property: JsonPropertyName("deleteMessage")] bool ApagarMensagem,
    [property: JsonPropertyName("templates")] bool Modelos,
    [property: JsonPropertyName("serviceWindow")] bool JanelaDeAtendimento,
    [property: JsonPropertyName("groups")] bool Grupos,
    [property: JsonPropertyName("importContacts")] bool ImportarContatos,
    [property: JsonPropertyName("profilePicture")] bool FotoDePerfil)
{
    public static readonly CapacidadesDoCanal Unmess = new(true, true, true, false, false, true, true, true);

    public static readonly CapacidadesDoCanal Oficial = new(false, false, false, true, true, false, false, false);

    public static CapacidadesDoCanal Do(string? canal) => canal == CanaisDeWhatsapp.Oficial ? Oficial : Unmess;
}

public sealed class OpcoesDosCanais
{
    public const string SectionName = "WhatsappGateway";

    public string Channels { get; set; } = $"{CanaisDeWhatsapp.Unmess},{CanaisDeWhatsapp.Oficial}";

    public bool Atende(string? canal) =>
        Channels.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Contains(canal ?? CanaisDeWhatsapp.Unmess, StringComparer.OrdinalIgnoreCase);
}
