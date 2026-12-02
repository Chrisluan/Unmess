using Microsoft.Extensions.Configuration;
using Unmess.Infrastructure;
using Unmess.Infrastructure.Database;
using Unmess.Infrastructure.Storage;
using Unmess.Infrastructure.WhatsappGateway;

namespace Unmess.Api.Tests;

public sealed class VariaveisDeAmbienteTests
{
    private static IConfiguration Config(params (string Chave, string Valor)[] itens) =>
        new ConfigurationBuilder().AddInMemoryCollection(itens.ToDictionary(item => item.Chave, item => (string?)item.Valor)).Build();

    [Fact]
    public void Platform_variables_fill_what_is_missing()
    {
        var config = Config(("DB_HOST", "127.0.0.1"), ("DB_NAME", "banco"), ("DB_USER", "app"), ("DB_PASS", "a;b=\"c"),
            ("DATA_DIR", "dados"), ("GATEWAY_API_TOKEN", "t"), ("GATEWAY_WEBHOOK_SECRET", "s"));
        var banco = new DatabaseOptions();
        var uploads = new UploadOptions();
        var gateway = new WhatsappGatewayOptions();
        VariaveisDeAmbiente.Completar(banco, config);
        VariaveisDeAmbiente.Completar(uploads, config);
        VariaveisDeAmbiente.Completar(gateway, config);

        var lida = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = banco.ConnectionString };
        Assert.Equal("a;b=\"c", lida["Password"]);
        Assert.Equal("3306", lida["Port"]);
        Assert.Equal(Path.Combine("dados", "public"), uploads.Directory);
        Assert.Equal(("t", "s"), (gateway.ApiToken, gateway.WebhookSecret));
    }

    [Fact]
    public void Explicit_settings_win()
    {
        var config = Config(("DB_HOST", "x"), ("DATA_DIR", "dados"), ("UPLOADS_DIR", "outros"));
        var banco = new DatabaseOptions { ConnectionString = "Server=y" };
        var uploads = new UploadOptions();
        VariaveisDeAmbiente.Completar(banco, config);
        VariaveisDeAmbiente.Completar(uploads, config);

        Assert.Equal("Server=y", banco.ConnectionString);
        Assert.Equal("outros", uploads.Directory);
    }
}
