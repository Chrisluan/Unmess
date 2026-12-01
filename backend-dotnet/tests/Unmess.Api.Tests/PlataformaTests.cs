using System.Net;
using System.Text.Json;
using Unmess.Api.Tests.Support;
using Unmess.Application.Common;
using Unmess.Application.Layouts;
using Unmess.Application.Metricas;
using Unmess.Application.Modulos;
using Unmess.Application.Ramos;
using Unmess.Infrastructure.Metricas;

namespace Unmess.Api.Tests;

public sealed class PlataformaTests
{
    [Fact]
    public void Dependencias_dos_modulos_existem_e_nao_dependem_de_si()
    {
        foreach (var modulo in CatalogoDeModulos.Todos)
        {
            Assert.DoesNotContain(modulo.Chave, modulo.DependeDe);
            Assert.All(modulo.DependeDe, dependencia => Assert.True(CatalogoDeModulos.Existe(dependencia), $"{modulo.Chave} -> {dependencia}"));
        }
    }

    [Fact]
    public void Ramos_so_citam_modulos_existentes_e_layouts_validos()
    {
        foreach (var ramo in CatalogoDeRamos.Todos)
        {
            Assert.All(ramo.Ativar.Concat(ramo.Desativar), chave => Assert.True(CatalogoDeModulos.Existe(chave), $"{ramo.Chave}: {chave}"));
            Assert.Empty(ramo.Ativar.Intersect(ramo.Desativar));
            foreach (var (slot, itens) in ramo.Layouts)
            {
                Assert.True(SlotsDeLayout.Existe(slot));
                LayoutService.Validar(itens);
            }
        }
    }

    [Fact]
    public void Layouts_padrao_passam_na_validacao()
    {
        foreach (var slot in SlotsDeLayout.Todos)
        {
            LayoutService.Validar(LayoutsPadrao.Do(slot));
        }
    }

    [Theory]
    [InlineData("""[{"i":"a","widget":"nucleo.indicador","x":0,"y":0,"w":0,"h":2}]""")]
    [InlineData("""[{"i":"a","widget":"Nucleo Indicador","x":0,"y":0,"w":4,"h":2}]""")]
    [InlineData("""[{"i":"a","widget":"nucleo.indicador","x":0,"y":0,"w":4,"h":2},{"i":"a","widget":"nucleo.nota","x":4,"y":0,"w":4,"h":2}]""")]
    [InlineData("""[{"i":"a","widget":"nucleo.indicador","x":0,"y":0,"w":4,"h":2,"settings":[1,2]}]""")]
    [InlineData("""[null]""")]
    public void Layout_invalido_e_recusado(string json)
    {
        var itens = JsonSerializer.Deserialize<List<ItemDeLayout>>(json)!;
        var erro = Assert.Throws<AppException>(() => LayoutService.Validar(itens));
        Assert.Equal(LayoutService.ErroItensInvalidos, erro.Message);
    }

    [Fact]
    public void Layout_com_mais_itens_que_o_limite_e_recusado()
    {
        var itens = Enumerable.Range(0, LayoutService.MaximoDeItens + 1)
            .Select(indice => ItemDeLayout.Novo($"w{indice}", "nucleo.nota", 0, indice, 4, 2))
            .ToList();
        Assert.Throws<AppException>(() => LayoutService.Validar(itens));
    }

    [Fact]
    public void Toda_metrica_tem_consulta_e_os_agrupamentos_declarados()
    {
        foreach (var metrica in CatalogoDeMetricas.Todas)
        {
            Assert.True(FonteDeMetricasMySql.Especificacoes.TryGetValue(metrica.Chave, out var especificacao), metrica.Chave);
            Assert.True(CatalogoDeModulos.Existe(metrica.Modulo));
            Assert.Equal(metrica.UsaPeriodo, especificacao!.Data is not null);
            foreach (var agrupamento in metrica.Agrupamentos)
            {
                Assert.True(agrupamento == Agrupamentos.Dia ? especificacao.Data is not null : especificacao.Grupos.ContainsKey(agrupamento),
                    $"{metrica.Chave} por {agrupamento}");
            }
        }
    }

    [Fact]
    public void Sql_da_metrica_usa_parametros_e_agrupa()
    {
        var especificacao = FonteDeMetricasMySql.Especificacoes["tickets.novos"];

        var sql = FonteDeMetricasMySql.MontarSql(especificacao, Agrupamentos.Fila, comIntervalo: true);

        Assert.Contains("t.companyId = {0}", sql);
        Assert.Contains("t.createdAt >= {1}", sql);
        Assert.Contains("t.createdAt < {2}", sql);
        Assert.Contains("CAST(t.queueId AS CHAR) AS Chave", sql);
        Assert.EndsWith("GROUP BY Chave", sql);
    }

    [Fact]
    public void Intervalo_de_sete_dias_inclui_hoje_no_fuso_do_negocio()
    {
        var agora = new DateTimeOffset(2026, 11, 30, 2, 0, 0, TimeSpan.Zero);

        var intervalo = FonteDeMetricasMySql.Intervalo(Periodos.SeteDias, agora);

        Assert.Equal(new DateTime(2026, 11, 23), intervalo!.Value.Inicio);
        Assert.Equal(new DateTime(2026, 11, 30), intervalo.Value.Fim);
        Assert.Null(FonteDeMetricasMySql.Intervalo(Periodos.Tudo, agora));
    }

    [Fact]
    public void Dias_sem_movimento_aparecem_zerados()
    {
        var linhas = new[] { new LinhaDeMetrica("2026-11-02", 5) };

        var dias = FonteDeMetricasMySql.PreencherDias(linhas, (new DateTime(2026, 11, 1), new DateTime(2026, 11, 4)));

        Assert.Equal(["2026-11-01", "2026-11-02", "2026-11-03"], dias.Select(dia => dia.Chave));
        Assert.Equal([0m, 5m, 0m], dias.Select(dia => dia.Valor));
    }

    [Theory]
    [InlineData("/modules")]
    [InlineData("/segments")]
    [InlineData("/layouts/dashboard")]
    [InlineData("/metrics")]
    [InlineData("/vehicles")]
    [InlineData("/tickets/1/window")]
    public async Task Rotas_da_plataforma_exigem_login(string rota)
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var resposta = await client.GetAsync(rota);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }
}
