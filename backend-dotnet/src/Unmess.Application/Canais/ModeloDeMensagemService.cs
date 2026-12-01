using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Mensagens;
using Unmess.Application.Tickets;
using Unmess.Application.Usuarios;
using Unmess.Application.WhatsappGateway;
using Unmess.Domain.Conexoes;

namespace Unmess.Application.Canais;

public sealed record ModeloResposta(
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("language")] string Idioma,
    [property: JsonPropertyName("status")] string Situacao,
    [property: JsonPropertyName("category")] string? Categoria,
    [property: JsonPropertyName("body")] string? Corpo,
    [property: JsonPropertyName("variables")] int Variaveis);

public sealed record DadosDoEnvioDeModelo
{
    [JsonPropertyName("name")] public string? Nome { get; init; }
    [JsonPropertyName("language")] public string? Idioma { get; init; }
    [JsonPropertyName("variables")] public List<string>? Variaveis { get; init; }
}

public sealed partial class ModeloDeMensagemService(
    IUnmessDbContext db,
    IUsuarioAtual usuarioAtual,
    IWhatsappGateway gateway,
    TicketService tickets,
    EnvioPeloWhatsapp envio,
    JanelaDeAtendimento janela)
{
    public const string ErroConexaoNaoEncontrada = "ERR_NO_WAPP_FOUND";
    public const string ErroModeloNaoEncontrado = "ERR_TEMPLATE_NOT_FOUND";
    public const string ErroVariaveis = "ERR_TEMPLATE_VARIABLES";
    public const string ErroGateway = "ERR_TEMPLATES_UNAVAILABLE";

    public async Task<IReadOnlyList<ModeloResposta>> ListarAsync(int conexaoId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var conexao = await db.ConexoesWhatsapp.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == conexaoId && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound(ErroConexaoNaoEncontrada);
        if (conexao.Canal != CanaisDeWhatsapp.Oficial)
        {
            return [];
        }

        return (await BuscarAsync(conexaoId, cancellationToken))
            .Select(modelo => new ModeloResposta(modelo.Name, modelo.Language, modelo.Status, modelo.Category, Corpo(modelo.Components), ContarVariaveis(Corpo(modelo.Components))))
            .OrderBy(modelo => modelo.Nome, StringComparer.Ordinal)
            .ToList();
    }

    public async Task EnviarAsync(int ticketId, DadosDoEnvioDeModelo dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        Validation.Required(dados.Nome, "name");
        var ticket = await tickets.CarregarAsync(ticketId, empresaId, cancellationToken);
        await janela.ExigirAsync(ticket, capacidades => capacidades.Modelos, cancellationToken);
        var conexaoId = ticket.ConexaoWhatsappId ?? throw new AppException(EnvioPeloWhatsapp.ErroSemConexao);

        var modelo = (await BuscarAsync(conexaoId, cancellationToken))
            .FirstOrDefault(item => item.Name == dados.Nome && (dados.Idioma is null || item.Language == dados.Idioma) && item.Status == "APPROVED")
            ?? throw AppException.NotFound(ErroModeloNaoEncontrado);

        var variaveis = dados.Variaveis ?? [];
        var corpo = Corpo(modelo.Components) ?? string.Empty;
        if (variaveis.Count != ContarVariaveis(corpo) || variaveis.Any(string.IsNullOrWhiteSpace))
        {
            throw new AppException(ErroVariaveis);
        }

        var componentes = variaveis.Count == 0
            ? (JsonElement?)null
            : JsonSerializer.SerializeToElement(new[]
            {
                new { type = "body", parameters = variaveis.Select(valor => new { type = "text", text = valor }).ToArray() }
            });

        await envio.EnviarModeloAsync(ticket, new GatewayTemplateSend(modelo.Name, modelo.Language, componentes), Preencher(corpo, variaveis, modelo.Name), null, cancellationToken);
    }

    public static string Preencher(string corpo, IReadOnlyList<string> variaveis, string nome)
    {
        if (string.IsNullOrWhiteSpace(corpo))
        {
            return $"[{nome}]";
        }

        return Variavel().Replace(corpo, encontrado =>
        {
            var indice = int.Parse(encontrado.Groups[1].Value, CultureInfo.InvariantCulture) - 1;
            return indice >= 0 && indice < variaveis.Count ? variaveis[indice] : encontrado.Value;
        });
    }

    public static int ContarVariaveis(string? corpo) =>
        string.IsNullOrEmpty(corpo) ? 0 : Variavel().Matches(corpo).Select(item => item.Groups[1].Value).Distinct().Count();

    public static string? Corpo(JsonElement? componentes)
    {
        if (componentes is not { ValueKind: JsonValueKind.Array } lista)
        {
            return null;
        }

        foreach (var componente in lista.EnumerateArray())
        {
            if (componente.TryGetProperty("type", out var tipo) && string.Equals(tipo.GetString(), "BODY", StringComparison.OrdinalIgnoreCase)
                && componente.TryGetProperty("text", out var texto))
            {
                return texto.GetString();
            }
        }
        return null;
    }

    private async Task<IReadOnlyList<GatewayTemplate>> BuscarAsync(int conexaoId, CancellationToken cancellationToken)
    {
        try
        {
            return await gateway.ListTemplatesAsync(conexaoId.ToString(CultureInfo.InvariantCulture), cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or GatewaySessionUnavailableException)
        {
            throw new AppException(ErroGateway);
        }
    }

    [GeneratedRegex(@"\{\{(\d+)\}\}")]
    private static partial Regex Variavel();
}
