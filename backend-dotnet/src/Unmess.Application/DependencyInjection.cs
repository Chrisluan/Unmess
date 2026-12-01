using Microsoft.Extensions.DependencyInjection;
using Unmess.Application.Atendimento;
using Unmess.Application.Authentication;
using Unmess.Application.Canais;
using Unmess.Application.Clientes;
using Unmess.Application.Conexoes;
using Unmess.Application.Configuracoes;
using Unmess.Application.Contatos;
using Unmess.Application.Figurinhas;
using Unmess.Application.Layouts;
using Unmess.Application.Metricas;
using Unmess.Application.Modulos;
using Unmess.Application.Ramos;
using Unmess.Application.Veiculos;
using Unmess.Application.Mensagens;
using Unmess.Application.Tickets;
using Unmess.Application.WhatsappGateway;
using Unmess.Application.Produtos;
using Unmess.Application.Etiquetas;
using Unmess.Application.Filas;
using Unmess.Application.RespostasRapidas;
using Unmess.Application.Empresas;
using Unmess.Application.Permissoes;
using Unmess.Application.Usuarios;

namespace Unmess.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ResolvedorDePermissoes>();
        services.AddScoped<ResolvedorDeEscopos>();
        services.AddScoped<SessionService>();
        services.AddScoped<UsuarioService>();
        services.AddScoped<AcessoService>();
        services.AddScoped<Crm.QuadroService>();
        services.AddScoped<Crm.NegocioService>();
        services.AddScoped<Crm.ItensDoNegocioService>();
        services.AddScoped<Crm.AtividadeService>();
        services.AddScoped<Crm.AnexoService>();
        services.AddScoped<Crm.DocumentosDoCrm>();
        services.AddScoped<Crm.PedidoService>();
        services.AddScoped<Consistencia.MotorDeConsistencia>();
        services.AddScoped<EmpresaService>();
        services.AddScoped<LeitorDeConfiguracoes>();
        services.AddScoped<ConfiguracaoService>();
        services.AddScoped<FilaService>();
        services.AddScoped<EtiquetaService>();
        services.AddScoped<RespostaRapidaService>();
        services.AddScoped<SituacaoDeTicketService>();
        services.AddScoped<HorarioDeAtendimentoService>();
        services.AddScoped<SeletorDeConexao>();
        services.AddScoped<ContatoService>();
        services.AddScoped<ClienteService>();
        services.AddScoped<ProdutoService>();
        services.AddScoped<RecalculoDePrecos>();
        services.AddScoped<CatalogoDePrecoService>();
        services.AddScoped<Financeiro.CadastrosFinanceirosService>();
        services.AddScoped<Financeiro.ContasAReceberService>();
        services.AddScoped<Financeiro.ContasAPagarService>();
        services.AddScoped<Financeiro.FluxoEMetricasService>();
        services.AddScoped<Financeiro.FrenteDeCaixaService>();
        services.AddScoped<FigurinhaService>();
        services.AddScoped<RegistroDeContatos>();
        services.AddScoped<RegistroDeMensagens>();
        services.AddScoped<EnvioPeloWhatsapp>();
        services.AddScoped<TicketService>();
        services.AddScoped<AberturaDeTickets>();
        services.AddScoped<MensagemService>();
        services.AddScoped<MensagensDoSistema>();
        services.AddScoped<HorarioDeFuncionamento>();
        services.AddScoped<RecebimentoDeMensagens>();
        services.AddScoped<ConexaoService>();
        services.AddScoped<EncerramentoDeInativos>();
        services.AddScoped<IGatewayEventHandler, TratadorDeEventosDoGateway>();
        services.AddScoped<ModuloService>();
        services.AddScoped<RamoService>();
        services.AddScoped<LayoutService>();
        services.AddScoped<MetricaService>();
        services.AddScoped<VeiculoService>();
        services.AddScoped<JanelaDeAtendimento>();
        services.AddScoped<ModeloDeMensagemService>();
        services.AddHostedService<TarefasEmSegundoPlano>();
        return services;
    }
}
