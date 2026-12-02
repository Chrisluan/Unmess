using System.Text.Json;
using Unmess.Application.Atendimento;
using Unmess.Application.Common;
using Unmess.Application.Configuracoes;
using Unmess.Application.Consistencia;
using Unmess.Application.Mensagens;
using Unmess.Domain.Contatos;
using Unmess.Domain.Tickets;

namespace Unmess.Api.Tests;

public sealed class Fase2Tests
{
    private static JsonElement Json(string valor) => JsonDocument.Parse(valor).RootElement;

    [Theory]
    [InlineData("autoAssignTickets", "true", "enabled")]
    [InlineData("autoAssignTickets", "\"disabled\"", "disabled")]
    [InlineData("autoCloseInactiveHours", "\"\"", "0")]
    [InlineData("autoCloseInactiveHours", "\" 12 \"", "12")]
    [InlineData("precoModo", "\"lucro\"", "lucro")]
    [InlineData("transferMessage", "null", "")]
    public void Normaliza_os_valores_como_o_node(string chave, string valor, string esperado)
    {
        Assert.Equal(esperado, CatalogoDeConfiguracoes.Normalizar(chave, Json(valor)));
    }

    [Theory]
    [InlineData("autoAssignTickets", "\"sim\"", CatalogoDeConfiguracoes.ErroValorInvalido)]
    [InlineData("autoCloseInactiveHours", "\"1.5\"", CatalogoDeConfiguracoes.ErroValorInvalido)]
    [InlineData("autoCloseInactiveHours", "9000", CatalogoDeConfiguracoes.ErroValorInvalido)]
    [InlineData("precoModo", "\"desconto\"", CatalogoDeConfiguracoes.ErroValorInvalido)]
    [InlineData("userApiToken", "\"abc\"", CatalogoDeConfiguracoes.ErroSomenteServidor)]
    [InlineData("naoExiste", "\"x\"", CatalogoDeConfiguracoes.ErroDesconhecida)]
    public void Recusa_valores_fora_do_catalogo(string chave, string valor, string erro)
    {
        Assert.Equal(erro, Assert.Throws<AppException>(() => CatalogoDeConfiguracoes.Normalizar(chave, Json(valor))).Message);
    }

    private sealed class FonteFalsa : IFonteDeConsistencia
    {
        public Dictionary<string, string> Configuracoes { get; } = [];
        public List<StatusDoTicket> Status { get; } = [];
        public List<FilaVerificada> Filas { get; } = [];
        public List<DiaVerificado> Horarios { get; } = [];
        public List<QuadroVerificado> Quadros { get; } = [];
        public List<EtapaVerificada> Etapas { get; } = [];
        public List<ConexaoVerificada> Conexoes { get; } = [];
        public List<ContaVerificada> Contas { get; } = [];
        public EmpresaVerificada? Empresa { get; set; }
        public List<ProdutoCalculado> Produtos { get; } = [];
        public IntegracaoVerificada? Integracao { get; set; }

        public Task<string> ConfiguracaoAsync(string chave) => Task.FromResult(Configuracoes.GetValueOrDefault(chave) ?? CatalogoDeConfiguracoes.Padrao(chave));
        public Task<IReadOnlyList<StatusDoTicket>> StatusDeTicketAsync() => Task.FromResult<IReadOnlyList<StatusDoTicket>>(Status);
        public Task<IReadOnlyList<FilaVerificada>> FilasAsync() => Task.FromResult<IReadOnlyList<FilaVerificada>>(Filas);
        public Task<IReadOnlyList<DiaVerificado>> HorariosAsync() => Task.FromResult<IReadOnlyList<DiaVerificado>>(Horarios);
        public Task<IReadOnlyList<QuadroVerificado>> QuadrosAsync() => Task.FromResult<IReadOnlyList<QuadroVerificado>>(Quadros);
        public Task<IReadOnlyList<EtapaVerificada>> EtapasAsync() => Task.FromResult<IReadOnlyList<EtapaVerificada>>(Etapas);
        public Task<IReadOnlyList<ConexaoVerificada>> ConexoesAsync() => Task.FromResult<IReadOnlyList<ConexaoVerificada>>(Conexoes);
        public Task<IReadOnlyList<ContaVerificada>> ContasFinanceirasAsync() => Task.FromResult<IReadOnlyList<ContaVerificada>>(Contas);
        public Task<EmpresaVerificada?> EmpresaAsync() => Task.FromResult(Empresa);
        public Task<IReadOnlyList<ProdutoCalculado>> ProdutosCalculadosAsync() => Task.FromResult<IReadOnlyList<ProdutoCalculado>>(Produtos);
        public Task<IntegracaoVerificada?> IntegracaoDeCobrancaAsync() => Task.FromResult(Integracao);
    }

    private static async Task<List<string>> Regras(FonteFalsa fonte) =>
        (await MotorDeConsistencia.VerificarAsync(fonte, RegrasDeConsistencia.Todas)).Select(problema => problema.Regra).ToList();

    [Fact]
    public async Task Empresa_vazia_nao_tem_problema()
    {
        Assert.Empty(await Regras(new FonteFalsa()));
    }

    [Fact]
    public async Task Fechamento_automatico_exige_motivo_padrao_quando_motivo_e_obrigatorio()
    {
        var fonte = new FonteFalsa();
        fonte.Configuracoes["autoCloseInactiveHours"] = "24";
        fonte.Configuracoes["requireClosingStatus"] = "enabled";
        fonte.Status.Add(new StatusDoTicket(1, "Resolvido", "closed", false));

        var problemas = await MotorDeConsistencia.VerificarAsync(fonte, RegrasDeConsistencia.Todas);

        var problema = Assert.Single(problemas);
        Assert.Equal("fechamento-automatico-sem-motivo-padrao", problema.Regra);
        Assert.Contains("(após 24 h)", problema.Mensagem);
        Assert.Equal("/Settings?aba=status", problema.Resolver.Rota);
    }

    [Fact]
    public async Task Horario_invalido_e_mensagem_fora_do_horario_sem_horario()
    {
        var fonte = new FonteFalsa();
        fonte.Configuracoes["outOfHoursMessageEnabled"] = "enabled";
        fonte.Configuracoes["outOfHoursMessage"] = "Voltamos amanhã";
        fonte.Horarios.Add(new DiaVerificado(1, true, "18:00", "08:00"));

        var problemas = await MotorDeConsistencia.VerificarAsync(fonte, RegrasDeConsistencia.Todas);

        Assert.Contains(problemas, problema => problema.Regra == "fora-do-horario-sem-horario" && problema.Mensagem.Contains("nenhum dia tem horário válido"));
        Assert.Contains(problemas, problema => problema.Regra == "horario-com-inicio-depois-do-fim" && problema.Mensagem.StartsWith("segunda:"));
    }

    [Fact]
    public async Task Funil_destino_e_fila_padrao()
    {
        var fonte = new FonteFalsa();
        fonte.Quadros.Add(new QuadroVerificado(1, "Vendas", true));
        fonte.Etapas.Add(new EtapaVerificada(10, "Fechado", 1, "open", false, true, false, true, 99, null));
        fonte.Filas.Add(new FilaVerificada(5, "Geral", true, 0, []));
        fonte.Conexoes.Add(new ConexaoVerificada(7, "Loja", "DISCONNECTED", "", [5, 6]));
        fonte.Configuracoes["autoAssignTickets"] = "enabled";

        var regras = await Regras(fonte);

        Assert.Contains("funil-sem-etapa-de-ganho", regras);
        Assert.Contains("destino-de-etapa-invalido", regras);
        Assert.Contains("distribuicao-sem-atendente-na-fila-padrao", regras);
        Assert.Contains("setor-sem-numero", regras);
        Assert.Contains("numero-com-varios-setores-sem-saudacao", regras);
        Assert.Contains("nenhuma-conexao-conectada", regras);
        Assert.DoesNotContain("quadro-sem-saida", regras);
    }

    [Fact]
    public async Task Produtos_empresa_e_cobranca()
    {
        var fonte = new FonteFalsa
        {
            Empresa = new EmpresaVerificada("Loja", null, "123", null),
            Integracao = new IntegracaoVerificada(true, true, 3)
        };
        fonte.Contas.Add(new ContaVerificada(3, "Banco", "bank", false));
        fonte.Produtos.Add(new ProdutoCalculado(1, "Banner", true, 0, []));
        fonte.Produtos.Add(new ProdutoCalculado(2, "Adesivo", true, 2, ["Vinil"]));
        fonte.Configuracoes["precoModo"] = "lucro";
        fonte.Configuracoes["precoPercentual"] = "100";

        var problemas = await MotorDeConsistencia.VerificarAsync(fonte, RegrasDeConsistencia.Todas);

        Assert.Contains(problemas, problema => problema.Regra == "documentos-sem-dados-da-empresa" && problema.Mensagem.Contains("sem endereço da empresa"));
        Assert.Contains(problemas, problema => problema.Regra == "pdv-sem-conta-caixa");
        Assert.Contains(problemas, problema => problema.Regra == "integracao-sem-conta-de-baixa" && problema.Mensagem.Contains("\"Banco\""));
        Assert.Contains(problemas, problema => problema.Regra == "produto-calculado-sem-composicao");
        Assert.Contains(problemas, problema => problema.Regra == "produto-com-insumo-inativo" && problema.Mensagem.Contains("Vinil"));
        Assert.Contains(problemas, problema => problema.Regra == "preco-lucro-impossivel");
    }

    [Theory]
    [InlineData(7, "08:00", "18:00", HorarioDeAtendimentoService.ErroHorariosInvalidos)]
    [InlineData(1, "8:00", "18:00", HorarioDeAtendimentoService.ErroHoraInvalida)]
    [InlineData(1, "08:00", "24:00", HorarioDeAtendimentoService.ErroHoraInvalida)]
    public void Horarios_invalidos_sao_recusados(int dia, string inicio, string fim, string erro)
    {
        var dias = new List<DiaDeAtendimento> { new() { DiaDaSemana = dia, Inicio = inicio, Fim = fim, Ativo = true } };

        Assert.Equal(erro, Assert.Throws<AppException>(() => HorarioDeAtendimentoService.ValidarDias(dias)).Message);
    }

    [Fact]
    public void Horarios_validos_passam_inclusive_com_segundos()
    {
        HorarioDeAtendimentoService.ValidarDias([new() { DiaDaSemana = 0, Inicio = "08:00:00", Fim = "23:59" }]);
        Assert.Throws<AppException>(() => HorarioDeAtendimentoService.ValidarDias(null));
    }

    [Theory]
    [InlineData("5511999990000", "123456@lid", false, "5511999990000@c.us")]
    [InlineData("123456", "123456:7@lid", false, "123456@lid")]
    [InlineData(null, "123456@lid", false, "123456@lid")]
    [InlineData("1203630@g", null, true, "1203630@g@g.us")]
    public void ChatId_usa_lid_quando_o_numero_e_o_proprio_lid(string? numero, string? lid, bool grupo, string esperado)
    {
        var ticket = new Ticket { EhGrupo = grupo, Contato = new Contato { Numero = numero, Lid = lid } };

        Assert.Equal(esperado, EnvioPeloWhatsapp.ChatId(ticket));
    }
}
