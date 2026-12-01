using System.Net;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Unmess.Api.Authentication;
using Unmess.Api.Tests.Support;
using Unmess.Application.Common;
using Unmess.Application.Permissoes;
using Unmess.Domain.Usuarios;

namespace Unmess.Api.Tests;

public sealed class AcessoTests
{
    [Fact]
    public void Catalogo_vem_do_node_com_modelos_e_escopos()
    {
        Assert.Contains("roles:assign", CatalogoDePermissoes.Todas);
        Assert.Contains("vehicles:interest", CatalogoDePermissoes.Todas);
        Assert.Equal(["board", "account", "connection"], CatalogoDePermissoes.ChavesDeEscopo);
        Assert.Equal("administrador", CatalogoDePermissoes.SlugDoAdministrador);
        Assert.All(CatalogoDePermissoes.Modelos, modelo => Assert.All(modelo.Permissoes, p => Assert.True(CatalogoDePermissoes.Existe(p))));
    }

    [Fact]
    public void Toda_dependencia_declarada_existe()
    {
        foreach (var permissao in CatalogoDePermissoes.Todas)
        {
            Assert.All(CatalogoDePermissoes.Acao(permissao)!.Requer, dependencia => Assert.True(CatalogoDePermissoes.Existe(dependencia), $"{permissao} -> {dependencia}"));
        }
    }

    [Fact]
    public void Conceder_uma_acao_concede_o_que_ela_requer()
    {
        var resultado = CatalogoDePermissoes.ComDependencias(["vehicles:manage"]);

        Assert.Equal(["vehicles:view", "vehicles:manage"], resultado);
    }

    [Fact]
    public void Bloquear_derruba_quem_dependia()
    {
        var resultado = CatalogoDePermissoes.SemDependentes(["vehicles:view", "vehicles:manage", "vehicles:interest"], "vehicles:view");

        Assert.Empty(resultado);
    }

    [Fact]
    public void Sanitizar_descarta_desconhecidas_e_renomeia_as_antigas()
    {
        var resultado = CatalogoDePermissoes.Sanitizar(["permissionGroups:view", "nada:feito", " tickets:access ", null]);

        Assert.Equal(["tickets:view", "roles:view"], resultado);
    }

    [Fact]
    public void Excecoes_liberam_com_dependencias_e_negam_com_dependentes()
    {
        var excecoes = new ExcecoesDeAcesso(["vehicles:manage"], ["tickets:view"]);

        var resultado = RegrasDeAcesso.AplicarExcecoes(["tickets:view", "tickets:delete"], excecoes);

        Assert.Contains("vehicles:view", resultado);
        Assert.Contains("vehicles:manage", resultado);
        Assert.DoesNotContain("tickets:view", resultado);
        Assert.DoesNotContain("tickets:delete", resultado);
    }

    [Fact]
    public void Excecoes_no_formato_antigo_add_remove_ainda_sao_lidas()
    {
        var excecoes = RegrasDeAcesso.LerExcecoes("""{"add":["crm:view"],"remove":["tags:view"]}""");

        Assert.Equal(["crm:view"], excecoes.Permitir);
        Assert.Equal(["tags:view"], excecoes.Negar);
        Assert.Null(RegrasDeAcesso.GravarExcecoes(ExcecoesDeAcesso.Nenhuma));
    }

    [Fact]
    public void Administrador_de_sistema_tem_tudo_e_cargo_comum_so_o_que_grava()
    {
        var administrador = new Cargo { Sistema = true, Slug = "administrador", Permissoes = "[]" };
        var comum = new Cargo { Sistema = false, Slug = "administrador", Permissoes = """["vehicles:view","x:y"]""" };

        Assert.Equal(CatalogoDePermissoes.Todas, RegrasDeAcesso.PermissoesDoCargo(administrador));
        Assert.Equal(["vehicles:view"], RegrasDeAcesso.PermissoesDoCargo(comum));
        Assert.Empty(RegrasDeAcesso.PermissoesDoCargo(null));
    }

    [Fact]
    public void Perfil_admin_sem_cargo_nao_tem_atalho()
    {
        var usuario = new Usuario { Perfil = "admin", Cargo = null };

        var acesso = RegrasDeAcesso.Resolver(usuario);

        Assert.Empty(acesso.Permissoes);
        Assert.False(acesso.EhSuper);
        Assert.All(acesso.Escopos.Values, escopo => Assert.False(escopo.Irrestrito));
    }

    [Fact]
    public void Super_tem_tudo_e_escopo_irrestrito()
    {
        var acesso = RegrasDeAcesso.Resolver(new Usuario { Perfil = "super" });

        Assert.True(acesso.EhSuper);
        Assert.Equal(CatalogoDePermissoes.Todas, acesso.Permissoes);
        Assert.All(acesso.Escopos.Values, escopo => Assert.True(escopo.SemRestricao));
    }

    [Fact]
    public void Escopo_do_cargo_com_excecoes()
    {
        var usuario = new Usuario
        {
            Perfil = "member",
            Cargo = new Cargo { Id = 3, Nome = "Vendedor", Permissoes = "[]", Escopos = """{"connection":{"ids":[1,2]},"board":{"todos":true}}""" },
            ExcecoesDeEscopo = """{"connection":{"allow":[5],"deny":[2]},"board":{"deny":[9]}}"""
        };

        var acesso = RegrasDeAcesso.Resolver(usuario);

        Assert.Equal([1, 5], acesso.Escopos["connection"].Ids);
        Assert.True(acesso.Escopos["board"].Irrestrito);
        Assert.False(acesso.Escopos["board"].Alcanca(9));
        Assert.False(acesso.Escopos["account"].Alcanca(1));
        Assert.Equal("Vendedor", acesso.Cargo!.Nome);
    }

    [Fact]
    public void Gravar_escopos_descarta_vazios_e_resume_todos()
    {
        var escopos = EscoposDeAcesso.LerDoCargo("""{"board":{"todos":true,"ids":[1]},"connection":{"ids":[]},"lixo":{"ids":[1]}}""");

        Assert.Equal("""{"board":{"todos":true}}""", EscoposDeAcesso.GravarDoCargo(escopos));
    }

    private static AcessoResolvido Ator(IReadOnlyList<string> permissoes, string? escopos = null) =>
        RegrasDeAcesso.Resolver(new Usuario
        {
            Perfil = "member",
            Cargo = new Cargo { Nome = "X", Permissoes = System.Text.Json.JsonSerializer.Serialize(permissoes), Escopos = escopos }
        });

    [Fact]
    public void Nao_concede_o_que_nao_tem()
    {
        var ator = Ator(["vehicles:view"]);

        var erro = Assert.Throws<AppException>(() => GuardasDeAcesso.PodeConceder(ator, ["vehicles:view", "vehicles:manage"]));

        Assert.Equal(403, erro.StatusCode);
        Assert.Contains("vehicles:manage", erro.Message);
    }

    [Fact]
    public void Nao_concede_escopo_alem_do_proprio()
    {
        var ator = Ator([], """{"connection":{"ids":[1]}}""");
        var irrestrito = EscoposDeAcesso.Resolver(false, EscoposDeAcesso.LerDoCargo("""{"connection":{"todos":true}}"""), new Dictionary<string, ExcecaoDeEscopo>());
        var alheio = EscoposDeAcesso.Resolver(false, EscoposDeAcesso.LerDoCargo("""{"connection":{"ids":[1,7]}}"""), new Dictionary<string, ExcecaoDeEscopo>());
        var proprio = EscoposDeAcesso.Resolver(false, EscoposDeAcesso.LerDoCargo("""{"connection":{"ids":[1]}}"""), new Dictionary<string, ExcecaoDeEscopo>());

        Assert.Throws<AppException>(() => GuardasDeAcesso.PodeConcederEscopos(ator, irrestrito));
        Assert.Contains("connection: 7", Assert.Throws<AppException>(() => GuardasDeAcesso.PodeConcederEscopos(ator, alheio)).Message);
        GuardasDeAcesso.PodeConcederEscopos(ator, proprio);
    }

    [Fact]
    public void Nao_mexe_em_quem_tem_mais_nem_em_si_nem_deixa_empresa_sem_administrador()
    {
        Assert.Throws<AppException>(() => GuardasDeAcesso.PodeMexerEm(Ator(["tags:view"]), Ator(["tags:view", "crm:view"])));
        Assert.Throws<AppException>(() => GuardasDeAcesso.NaoEhSiMesmo(4, 4));
        Assert.Equal(400, Assert.Throws<AppException>(() => GuardasDeAcesso.SobraAdministrador(0)).StatusCode);
        GuardasDeAcesso.PodeMexerEm(AcessoResolvido.DoSuper(), AcessoResolvido.DoSuper());
    }

    [Fact]
    public async Task Toda_rota_cita_permissao_que_existe()
    {
        await using var factory = new ApiFactory();
        var fontes = factory.Services.GetRequiredService<IEnumerable<EndpointDataSource>>();

        AccessFilters.AuditarPermissoes(fontes);
        var exigidas = fontes.SelectMany(fonte => fonte.Endpoints).SelectMany(endpoint => endpoint.Metadata.GetOrderedMetadata<PermissaoExigida>()).ToList();
        Assert.Contains(exigidas, item => item.Permissao == "roles:assign");
    }

    [Theory]
    [InlineData("/access/me")]
    [InlineData("/access/catalog")]
    [InlineData("/access/roles")]
    [InlineData("/access/users/1")]
    public async Task Rotas_de_acesso_exigem_login(string rota)
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(rota)).StatusCode);
    }

    [Fact]
    public async Task Catalogo_responde_no_formato_do_node_para_qualquer_logado()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", ApiFactory.CreateLegacyToken(new Dictionary<string, object?>
        {
            ["id"] = 1, ["username"] = "x", ["profile"] = "member", ["companyId"] = 1
        }));

        var json = System.Text.Json.JsonDocument.Parse(await client.GetStringAsync("/access/catalog")).RootElement;

        Assert.True(json.GetProperty("modules").GetProperty("tickets").GetProperty("acoes").TryGetProperty("view", out _));
        Assert.Equal(3, json.GetProperty("levels").GetArrayLength());
        Assert.Equal("atendente", json.GetProperty("templates")[0].GetProperty("slug").GetString());
        Assert.Equal("/boards", json.GetProperty("scopes").GetProperty("board").GetProperty("fonte").GetString());
    }
}
