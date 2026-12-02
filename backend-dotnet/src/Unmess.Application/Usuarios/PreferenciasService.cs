using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Produtos;

namespace Unmess.Application.Usuarios;

public sealed class PreferenciasService(IUnmessDbContext db, IUsuarioAtual usuarioAtual)
{
    public const string ErroSemUsuario = "ERR_NO_USER_FOUND";
    public const int MaximoDeFavoritos = 20;
    public const int TamanhoDoFavorito = 60;

    private const string Favoritos = "favoritos";
    private const string SugestaoDeNulo = "\n If \"null\" is intended as an empty value be sure to mark the schema as `.nullable()`";
    private static readonly JsonSerializerOptions Gravacao = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public async Task<JsonObject> MostrarAsync(CancellationToken cancellationToken)
    {
        var id = usuarioAtual.Exigir().Id;
        var usuario = await db.Usuarios.AsNoTracking().Where(item => item.Id == id).Select(item => new { item.Preferencias }).FirstOrDefaultAsync(cancellationToken)
                      ?? throw AppException.NotFound(ErroSemUsuario);
        return Ler(usuario.Preferencias);
    }

    public async Task<JsonObject> AtualizarAsync(JsonNode? corpo, CancellationToken cancellationToken)
    {
        var id = usuarioAtual.Exigir().Id;
        var usuario = await db.Usuarios.FirstOrDefaultAsync(item => item.Id == id, cancellationToken) ?? throw AppException.NotFound(ErroSemUsuario);
        var dados = corpo switch
        {
            null => [],
            JsonObject objeto => objeto,
            _ => throw TipoErrado("this", "object", corpo)
        };
        Validar(dados);

        var preferencias = Ler(usuario.Preferencias);
        if (dados.TryGetPropertyValue(Favoritos, out var favoritos)) preferencias[Favoritos] = favoritos!.DeepClone();
        usuario.Preferencias = preferencias.ToJsonString(Gravacao);
        await db.SaveChangesAsync(cancellationToken);
        return preferencias;
    }

    public static JsonObject Ler(string? bruto)
    {
        if (string.IsNullOrEmpty(bruto)) return [];
        try
        {
            return JsonNode.Parse(bruto) as JsonObject ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static void Validar(JsonObject dados)
    {
        if (!dados.TryGetPropertyValue(Favoritos, out var valor)) return;
        if (valor is not JsonArray lista) throw TipoErrado(Favoritos, "array", valor);
        if (lista.Count > MaximoDeFavoritos) throw new AppException($"{Favoritos} field must have less than or equal to {MaximoDeFavoritos} items");
        for (var i = 0; i < lista.Count; i++)
        {
            var campo = $"{Favoritos}[{i}]";
            if (lista[i] is not JsonValue item) throw TipoErrado(campo, "string", lista[i]);
            var texto = (CorpoDoCatalogo.Texto(item) ?? string.Empty).Trim();
            if (texto.Length == 0) throw new AppException($"{campo} is a required field");
            if (texto.Length > TamanhoDoFavorito) throw new AppException($"{campo} must be at most {TamanhoDoFavorito} characters");
        }
    }

    private static AppException TipoErrado(string campo, string tipo, JsonNode? valor)
    {
        var origem = valor is null ? string.Empty : $" (cast from the value `{valor.ToJsonString(Gravacao)}`)";
        return new AppException($"{campo} must be a `{tipo}` type, but the final value was: `null`{origem}.{SugestaoDeNulo}");
    }
}
