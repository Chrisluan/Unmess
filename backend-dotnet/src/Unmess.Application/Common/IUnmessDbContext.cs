using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Unmess.Domain.Atendimento;
using Unmess.Domain.Clientes;
using Unmess.Domain.Conexoes;
using Unmess.Domain.Contatos;
using Unmess.Domain.Figurinhas;
using Unmess.Domain.Mensagens;
using Unmess.Domain.Produtos;
using Unmess.Domain.Configuracoes;
using Unmess.Domain.Etiquetas;
using Unmess.Domain.RespostasRapidas;
using Unmess.Domain.Crm;
using Unmess.Domain.Empresas;
using Unmess.Domain.Equipe;
using Unmess.Domain.Filas;
using Unmess.Domain.Financeiro;
using Unmess.Domain.Layouts;
using Unmess.Domain.Modulos;
using Unmess.Domain.Veiculos;
using Unmess.Domain.Tickets;
using Unmess.Domain.Usuarios;

namespace Unmess.Application.Common;

public interface IUnmessDbContext
{
    DbSet<Empresa> Empresas { get; }
    DbSet<FaturaDaEmpresa> FaturasDeEmpresas { get; }
    DbSet<CanalDaEquipe> CanaisDaEquipe { get; }
    DbSet<MembroDoCanal> MembrosDosCanais { get; }
    DbSet<MensagemDaEquipe> MensagensDaEquipe { get; }
    DbSet<Usuario> Usuarios { get; }
    DbSet<GrupoDePermissao> GruposDePermissao { get; }
    DbSet<Cargo> Cargos { get; }
    DbSet<Fila> Filas { get; }
    DbSet<ConexaoWhatsapp> ConexoesWhatsapp { get; }
    DbSet<Ticket> Tickets { get; }
    DbSet<Quadro> Quadros { get; }
    DbSet<EtapaDoFunil> EtapasDoFunil { get; }
    DbSet<Configuracao> Configuracoes { get; }
    DbSet<Etiqueta> Etiquetas { get; }
    DbSet<RespostaRapida> RespostasRapidas { get; }
    DbSet<SituacaoDeTicket> SituacoesDeTicket { get; }
    DbSet<HorarioDeAtendimento> HorariosDeAtendimento { get; }
    DbSet<Feriado> Feriados { get; }
    DbSet<Contato> Contatos { get; }
    DbSet<CampoDoContato> CamposDosContatos { get; }
    DbSet<Cliente> Clientes { get; }
    DbSet<Produto> Produtos { get; }
    DbSet<Figurinha> Figurinhas { get; }
    DbSet<Mensagem> Mensagens { get; }
    DbSet<Negocio> Negocios { get; }
    DbSet<ItemDoNegocio> ItensDeNegocio { get; }
    DbSet<ItemDoPedido> ItensDePedido { get; }
    DbSet<AtividadeDoNegocio> AtividadesDeNegocio { get; }
    DbSet<AnexoDoNegocio> AnexosDeNegocio { get; }
    DbSet<NegocioTicket> NegociosTickets { get; }
    DbSet<EtiquetaDoNegocio> EtiquetasDeNegocio { get; }
    DbSet<Pedido> Pedidos { get; }
    DbSet<CondicaoDePagamento> CondicoesDePagamento { get; }
    DbSet<Sequencia> Sequencias { get; }
    DbSet<ContaFinanceira> ContasFinanceiras { get; }
    DbSet<ContaAReceber> ContasAReceber { get; }
    DbSet<LancamentoFinanceiro> LancamentosFinanceiros { get; }
    DbSet<ContaAPagar> ContasAPagar { get; }
    DbSet<CategoriaFinanceira> CategoriasFinanceiras { get; }
    DbSet<Fornecedor> Fornecedores { get; }
    DbSet<SessaoDeCaixa> SessoesDeCaixa { get; }
    DbSet<MovimentoDeCaixa> MovimentosDeCaixa { get; }
    DbSet<VendaDeBalcao> VendasDeBalcao { get; }
    DbSet<ItemDaVendaDeBalcao> ItensDeVendaDeBalcao { get; }
    DbSet<Unmess.Domain.Produtos.Acabamento> Acabamentos { get; }
    DbSet<IntegracaoDeCobranca> IntegracoesDeCobranca { get; }
    DbSet<Insumo> Insumos { get; }
    DbSet<ComposicaoDoProduto> ComposicoesDeProduto { get; }
    DbSet<AcabamentoDoProduto> AcabamentosDeProduto { get; }
    DbSet<ModuloDaEmpresa> ModulosDaEmpresa { get; }
    DbSet<LayoutDeTela> Layouts { get; }
    DbSet<Veiculo> Veiculos { get; }
    DbSet<InteresseEmVeiculo> InteressesEmVeiculos { get; }
    DatabaseFacade Database { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
