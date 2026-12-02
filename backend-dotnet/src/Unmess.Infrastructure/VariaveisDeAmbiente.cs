using System.Data.Common;
using Microsoft.Extensions.Configuration;
using Unmess.Infrastructure.Database;
using Unmess.Infrastructure.Media;
using Unmess.Infrastructure.Storage;
using Unmess.Infrastructure.WhatsappGateway;

namespace Unmess.Infrastructure;

public static class VariaveisDeAmbiente
{
    public static void Completar(DatabaseOptions options, IConfiguration configuration)
    {
        if (!string.IsNullOrWhiteSpace(options.ConnectionString) || Valor(configuration, "DB_HOST") is not { } servidor) return;
        options.ConnectionString = new DbConnectionStringBuilder
        {
            ["Server"] = servidor,
            ["Port"] = Valor(configuration, "DB_PORT") ?? "3306",
            ["Database"] = Valor(configuration, "DB_NAME") ?? string.Empty,
            ["User ID"] = Valor(configuration, "DB_USER") ?? string.Empty,
            ["Password"] = configuration["DB_PASS"] ?? string.Empty
        }.ConnectionString;
    }

    public static void Completar(UploadOptions options, IConfiguration configuration)
    {
        if (Valor(configuration, $"{UploadOptions.SectionName}:Directory") is not null) return;
        if (Valor(configuration, "UPLOADS_DIR") is { } pasta) options.Directory = pasta;
        else if (Valor(configuration, "DATA_DIR") is { } dados) options.Directory = Path.Combine(dados, "public");
    }

    public static void Completar(WhatsappGatewayOptions options, IConfiguration configuration)
    {
        if (Valor(configuration, "GATEWAY_URL") is { } url && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WhatsappGateway__BaseUrl"))) options.BaseUrl = url;
        if (string.IsNullOrWhiteSpace(options.ApiToken)) options.ApiToken = configuration["GATEWAY_API_TOKEN"] ?? string.Empty;
        if (string.IsNullOrWhiteSpace(options.WebhookSecret)) options.WebhookSecret = configuration["GATEWAY_WEBHOOK_SECRET"] ?? string.Empty;
    }

    public static void Completar(MediaOptions options, IConfiguration configuration)
    {
        if (Valor(configuration, $"{MediaOptions.SectionName}:FfmpegPath") is null && Valor(configuration, "FFMPEG_PATH") is { } caminho) options.FfmpegPath = caminho;
    }

    private static string? Valor(IConfiguration configuration, string chave) =>
        string.IsNullOrWhiteSpace(configuration[chave]) ? null : configuration[chave]!.Trim();
}
