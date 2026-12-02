using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Unmess.Application.Common;
using Unmess.Domain.Atendimento;
using Unmess.Domain.Clientes;
using Unmess.Domain.Comum;
using Unmess.Domain.Contatos;
using Unmess.Domain.Figurinhas;
using Unmess.Domain.Mensagens;
using Unmess.Domain.Produtos;
using Unmess.Domain.Configuracoes;
using Unmess.Domain.Etiquetas;
using Unmess.Domain.RespostasRapidas;
using Unmess.Domain.Conexoes;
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

namespace Unmess.Infrastructure.Database;

public sealed class UnmessDbContext(DbContextOptions<UnmessDbContext> options, DatabaseClock clock)
    : DbContext(options), IUnmessDbContext
{
    public const string CreatedAtShadow = "CriadoEm";
    public const string UpdatedAtShadow = "AtualizadoEm";

    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<FaturaDaEmpresa> FaturasDeEmpresas => Set<FaturaDaEmpresa>();
    public DbSet<CanalDaEquipe> CanaisDaEquipe => Set<CanalDaEquipe>();
    public DbSet<MembroDoCanal> MembrosDosCanais => Set<MembroDoCanal>();
    public DbSet<MensagemDaEquipe> MensagensDaEquipe => Set<MensagemDaEquipe>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<GrupoDePermissao> GruposDePermissao => Set<GrupoDePermissao>();
    public DbSet<Cargo> Cargos => Set<Cargo>();
    public DbSet<Fila> Filas => Set<Fila>();
    public DbSet<ConexaoWhatsapp> ConexoesWhatsapp => Set<ConexaoWhatsapp>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<Quadro> Quadros => Set<Quadro>();
    public DbSet<EtapaDoFunil> EtapasDoFunil => Set<EtapaDoFunil>();
    public DbSet<Configuracao> Configuracoes => Set<Configuracao>();
    public DbSet<Etiqueta> Etiquetas => Set<Etiqueta>();
    public DbSet<RespostaRapida> RespostasRapidas => Set<RespostaRapida>();
    public DbSet<SituacaoDeTicket> SituacoesDeTicket => Set<SituacaoDeTicket>();
    public DbSet<HorarioDeAtendimento> HorariosDeAtendimento => Set<HorarioDeAtendimento>();
    public DbSet<Feriado> Feriados => Set<Feriado>();
    public DbSet<Contato> Contatos => Set<Contato>();
    public DbSet<CampoDoContato> CamposDosContatos => Set<CampoDoContato>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Produto> Produtos => Set<Produto>();
    public DbSet<Figurinha> Figurinhas => Set<Figurinha>();
    public DbSet<Mensagem> Mensagens => Set<Mensagem>();
    public DbSet<Negocio> Negocios => Set<Negocio>();
    public DbSet<ItemDoNegocio> ItensDeNegocio => Set<ItemDoNegocio>();
    public DbSet<ItemDoPedido> ItensDePedido => Set<ItemDoPedido>();
    public DbSet<AtividadeDoNegocio> AtividadesDeNegocio => Set<AtividadeDoNegocio>();
    public DbSet<AnexoDoNegocio> AnexosDeNegocio => Set<AnexoDoNegocio>();
    public DbSet<NegocioTicket> NegociosTickets => Set<NegocioTicket>();
    public DbSet<EtiquetaDoNegocio> EtiquetasDeNegocio => Set<EtiquetaDoNegocio>();
    public DbSet<Pedido> Pedidos => Set<Pedido>();
    public DbSet<CondicaoDePagamento> CondicoesDePagamento => Set<CondicaoDePagamento>();
    public DbSet<Sequencia> Sequencias => Set<Sequencia>();
    public DbSet<ContaFinanceira> ContasFinanceiras => Set<ContaFinanceira>();
    public DbSet<ContaAReceber> ContasAReceber => Set<ContaAReceber>();
    public DbSet<LancamentoFinanceiro> LancamentosFinanceiros => Set<LancamentoFinanceiro>();
    public DbSet<ContaAPagar> ContasAPagar => Set<ContaAPagar>();
    public DbSet<CategoriaFinanceira> CategoriasFinanceiras => Set<CategoriaFinanceira>();
    public DbSet<Fornecedor> Fornecedores => Set<Fornecedor>();
    public DbSet<SessaoDeCaixa> SessoesDeCaixa => Set<SessaoDeCaixa>();
    public DbSet<MovimentoDeCaixa> MovimentosDeCaixa => Set<MovimentoDeCaixa>();
    public DbSet<VendaDeBalcao> VendasDeBalcao => Set<VendaDeBalcao>();
    public DbSet<ItemDaVendaDeBalcao> ItensDeVendaDeBalcao => Set<ItemDaVendaDeBalcao>();
    public DbSet<Acabamento> Acabamentos => Set<Acabamento>();
    public DbSet<IntegracaoDeCobranca> IntegracoesDeCobranca => Set<IntegracaoDeCobranca>();
    public DbSet<Insumo> Insumos => Set<Insumo>();
    public DbSet<ComposicaoDoProduto> ComposicoesDeProduto => Set<ComposicaoDoProduto>();
    public DbSet<AcabamentoDoProduto> AcabamentosDeProduto => Set<AcabamentoDoProduto>();
    public DbSet<ModuloDaEmpresa> ModulosDaEmpresa => Set<ModuloDaEmpresa>();
    public DbSet<LayoutDeTela> Layouts => Set<LayoutDeTela>();
    public DbSet<Veiculo> Veiculos => Set<Veiculo>();
    public DbSet<InteresseEmVeiculo> InteressesEmVeiculos => Set<InteresseEmVeiculo>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<LocalDateTimeOffsetConverter>().HaveColumnType("datetime");
        configurationBuilder.Properties<DateTimeOffset?>().HaveConversion<LocalDateTimeOffsetConverter>().HaveColumnType("datetime");
        configurationBuilder.Properties<DateOnly>().HaveConversion<DateOnlyComoDateTime>().HaveColumnType("date");
        configurationBuilder.Properties<DateOnly?>().HaveConversion<DateOnlyComoDateTime>().HaveColumnType("date");
    }

    private sealed class DateOnlyComoDateTime() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateOnly, DateTime>(
        dia => dia.ToDateTime(TimeOnly.MinValue), data => DateOnly.FromDateTime(data));

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Empresa>(entity =>
        {
            Table(entity, "Companies");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Documento).HasColumnName("document");
            entity.Property(item => item.Email).HasColumnName("email");
            entity.Property(item => item.Telefone).HasColumnName("phone");
            entity.Property(item => item.Plano).HasColumnName("plan");
            entity.Property(item => item.Situacao).HasColumnName("status");
            entity.Property(item => item.Vencimento).HasColumnName("dueDate");
            entity.Property(item => item.Logo).HasColumnName("logo");
            entity.Property(item => item.Ramo).HasColumnName("segment");
            entity.Property(item => item.RazaoSocial).HasColumnName("legalName");
            entity.Property(item => item.Endereco).HasColumnName("address");
            entity.Property(item => item.MotivoDaSituacao).HasColumnName("statusReason");
            entity.Property(item => item.SituacaoAlteradaEm).HasColumnName("statusChangedAt");
            entity.Property(item => item.ClienteNoGateway).HasColumnName("billingCustomerId");
            entity.Property(item => item.Mensalidade).HasColumnName("monthlyFee").HasPrecision(15, 2);
            entity.Property(item => item.DiaDeVencimento).HasColumnName("billingDay");
            entity.Property(item => item.BloquearSeInadimplente).HasColumnName("blockWhenOverdue");
            entity.Property(item => item.DiasDeTolerancia).HasColumnName("overdueGraceDays");
        });

        modelBuilder.Entity<FaturaDaEmpresa>(entity =>
        {
            Table(entity, "CompanyInvoices");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.Descricao).HasColumnName("description");
            entity.Property(item => item.Valor).HasColumnName("amount").HasPrecision(15, 2);
            entity.Property(item => item.Vencimento).HasColumnName("dueDate");
            entity.Property(item => item.Situacao).HasColumnName("status");
            entity.Property(item => item.PagaEm).HasColumnName("paidAt");
            entity.Property(item => item.ValorPago).HasColumnName("paidAmount").HasPrecision(15, 2);
            entity.Property(item => item.TipoDeCobranca).HasColumnName("billingType");
            entity.Property(item => item.Provedor).HasColumnName("provider");
            entity.Property(item => item.CobrancaNoProvedor).HasColumnName("providerChargeId");
            entity.Property(item => item.UrlDoBoleto).HasColumnName("bankSlipUrl");
            entity.Property(item => item.LinhaDigitavel).HasColumnName("digitableLine");
            entity.Property(item => item.PixCopiaECola).HasColumnName("pixPayload");
            entity.Property(item => item.UrlDaFatura).HasColumnName("invoiceUrl");
            entity.Property(item => item.UltimoErro).HasColumnName("lastError");
            entity.Property(item => item.Observacoes).HasColumnName("notes");
            entity.HasOne(item => item.Empresa).WithMany().HasForeignKey(item => item.EmpresaId);
        });

        modelBuilder.Entity<CanalDaEquipe>(entity =>
        {
            Table(entity, "TeamChannels");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.Tipo).HasColumnName("kind");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Topico).HasColumnName("topic");
            entity.Property(item => item.ChaveDaConversa).HasColumnName("directKey");
            entity.Property(item => item.Posicao).HasColumnName("position");
            entity.Property(item => item.Arquivado).HasColumnName("archived");
            entity.Property(item => item.CriadoPorId).HasColumnName("createdById");
        });

        modelBuilder.Entity<MembroDoCanal>(entity =>
        {
            Table(entity, "TeamChannelMembers");
            entity.Property(item => item.CanalId).HasColumnName("channelId");
            entity.Property(item => item.UsuarioId).HasColumnName("userId");
            entity.Property(item => item.UltimaMensagemLida).HasColumnName("lastReadMessageId");
        });

        modelBuilder.Entity<MensagemDaEquipe>(entity =>
        {
            Table(entity, "TeamMessages");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.CanalId).HasColumnName("channelId");
            entity.Property(item => item.UsuarioId).HasColumnName("userId");
            entity.Property(item => item.Texto).HasColumnName("body");
            entity.Property(item => item.EditadaEm).HasColumnName("editedAt");
            entity.Property(item => item.ApagadaEm).HasColumnName("deletedAt");
            entity.HasOne(item => item.Canal).WithMany().HasForeignKey(item => item.CanalId);
            entity.HasOne(item => item.Usuario).WithMany().HasForeignKey(item => item.UsuarioId);
        });

        modelBuilder.Entity<GrupoDePermissao>(entity =>
        {
            Table(entity, "PermissionGroups");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Permissoes).HasColumnName("permissions");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<Cargo>(entity =>
        {
            Table(entity, "Roles");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Slug).HasColumnName("slug");
            entity.Property(item => item.Descricao).HasColumnName("description");
            entity.Property(item => item.Permissoes).HasColumnName("permissions");
            entity.Property(item => item.Sistema).HasColumnName("isSystem");
            entity.Property(item => item.Escopos).HasColumnName("scopes");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<Fila>(entity =>
        {
            Table(entity, "Queues");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Cor).HasColumnName("color");
            entity.Property(item => item.MensagemDeSaudacao).HasColumnName("greetingMessage");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.Padrao).HasColumnName("isDefault");
        });

        modelBuilder.Entity<ConexaoWhatsapp>(entity =>
        {
            Table(entity, "Whatsapps");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Sessao).HasColumnName("session");
            entity.Property(item => item.QrCode).HasColumnName("qrcode");
            entity.Property(item => item.Situacao).HasColumnName("status");
            entity.Property(item => item.Bateria).HasColumnName("battery");
            entity.Property(item => item.Carregando).HasColumnName("plugged");
            entity.Property(item => item.Padrao).HasColumnName("isDefault");
            entity.Property(item => item.Tentativas).HasColumnName("retries");
            entity.Property(item => item.MensagemDeSaudacao).HasColumnName("greetingMessage");
            entity.Property(item => item.MensagemDeDespedida).HasColumnName("farewellMessage");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.Numero).HasColumnName("number");
            entity.Property(item => item.Canal).HasColumnName("channelType");
            entity.Property(item => item.IdExterno).HasColumnName("externalId");
            entity.Property(item => item.ContaComercialId).HasColumnName("businessAccountId");
            entity.HasMany(item => item.Filas).WithMany(fila => fila.Conexoes).UsingEntity("WhatsappQueues",
                right => right.HasOne(typeof(Fila)).WithMany().HasForeignKey("queueId"),
                left => left.HasOne(typeof(ConexaoWhatsapp)).WithMany().HasForeignKey("whatsappId"),
                join => JoinTimestamps(join));
        });

        modelBuilder.Entity<Usuario>(entity =>
        {
            Table(entity, "Users");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Email).HasColumnName("email");
            entity.Property(item => item.HashDaSenha).HasColumnName("passwordHash");
            entity.Property(item => item.Perfil).HasColumnName("profile");
            entity.Property(item => item.VersaoDoToken).HasColumnName("tokenVersion");
            entity.Property(item => item.ConexaoWhatsappId).HasColumnName("whatsappId");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.GrupoDePermissaoId).HasColumnName("permissionGroupId");
            entity.Property(item => item.PermissoesPersonalizadas).HasColumnName("customPermissions");
            entity.Property(item => item.CargoId).HasColumnName("roleId");
            entity.Property(item => item.ExcecoesDeEscopo).HasColumnName("scopeExceptions");
            entity.Property(item => item.ExcecoesDeAcesso).HasColumnName("accessExceptions");
            entity.Property(item => item.Preferencias).HasColumnName("preferences");
            entity.HasOne(item => item.Cargo).WithMany().HasForeignKey(item => item.CargoId).OnDelete(DeleteBehavior.SetNull);
            entity.Property(item => item.Online).HasColumnName("online");
            entity.Property(item => item.MaximoDeTicketsSimultaneos).HasColumnName("maxSimultaneousTickets");
            entity.Property(item => item.VistoPorUltimoEm).HasColumnName("lastSeenAt");
            entity.HasOne(item => item.ConexaoWhatsapp).WithMany().HasForeignKey(item => item.ConexaoWhatsappId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(item => item.Empresa).WithMany().HasForeignKey(item => item.EmpresaId);
            entity.HasOne(item => item.GrupoDePermissao).WithMany().HasForeignKey(item => item.GrupoDePermissaoId).OnDelete(DeleteBehavior.SetNull);
            entity.HasMany(item => item.Filas).WithMany(fila => fila.Usuarios).UsingEntity("UserQueues",
                right => right.HasOne(typeof(Fila)).WithMany().HasForeignKey("queueId"),
                left => left.HasOne(typeof(Usuario)).WithMany().HasForeignKey("userId"),
                join => JoinTimestamps(join));
        });

        modelBuilder.Entity<Ticket>(entity =>
        {
            Table(entity, "Tickets", precision: 6);
            entity.Property(item => item.Situacao).HasColumnName("status");
            entity.Property(item => item.UltimaMensagem).HasColumnName("lastMessage");
            entity.Property(item => item.UltimaMensagemNossa).HasColumnName("lastMessageFromMe");
            entity.Property(item => item.ContatoId).HasColumnName("contactId");
            entity.Property(item => item.UsuarioId).HasColumnName("userId");
            entity.Property(item => item.ConexaoWhatsappId).HasColumnName("whatsappId");
            entity.Property(item => item.EhGrupo).HasColumnName("isGroup");
            entity.Property(item => item.MensagensNaoLidas).HasColumnName("unreadMessages");
            entity.Property(item => item.FilaId).HasColumnName("queueId");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.SituacaoDeEncerramentoId).HasColumnName("closingStatusId");
            entity.Property(item => item.PrimeiraRespostaEm).HasColumnName("firstResponseAt");
            entity.Property(item => item.EncerradoEm).HasColumnName("closedAt");
            entity.Property(item => item.Protocolo).HasColumnName("protocol");
            entity.Property(item => item.SaudacaoEnviada).HasColumnName("greetingSent");
            entity.Property(item => item.MenuEnviadoEm).HasColumnName("menuEnviadoEm");
            entity.Property(item => item.MenuTentativas).HasColumnName("menuTentativas");
            entity.Property(item => item.UltimaMensagemEm).HasColumnName("lastMessageAt");
            entity.HasOne(item => item.Contato).WithMany().HasForeignKey(item => item.ContatoId);
            entity.HasOne(item => item.Usuario).WithMany().HasForeignKey(item => item.UsuarioId);
            entity.HasOne(item => item.Fila).WithMany().HasForeignKey(item => item.FilaId);
            entity.HasOne(item => item.ConexaoWhatsapp).WithMany().HasForeignKey(item => item.ConexaoWhatsappId);
            entity.HasOne(item => item.SituacaoDeEncerramento).WithMany().HasForeignKey(item => item.SituacaoDeEncerramentoId);
            entity.HasMany(item => item.Etiquetas).WithMany().UsingEntity("TicketTags",
                right => right.HasOne(typeof(Etiqueta)).WithMany().HasForeignKey("tagId"),
                left => left.HasOne(typeof(Ticket)).WithMany().HasForeignKey("ticketId"),
                join => JoinTimestamps(join));
        });

        modelBuilder.Entity<Mensagem>(entity =>
        {
            entity.ToTable("Messages");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.Corpo).HasColumnName("body");
            entity.Property(item => item.Ack).HasColumnName("ack");
            entity.Property(item => item.Lida).HasColumnName("read");
            entity.Property(item => item.TipoDeMidia).HasColumnName("mediaType");
            entity.Property(item => item.ArquivoDeMidia).HasColumnName("mediaUrl");
            entity.Property(item => item.TicketId).HasColumnName("ticketId");
            entity.Property(item => item.DeMim).HasColumnName("fromMe");
            entity.Property(item => item.Excluida).HasColumnName("isDeleted");
            entity.Property(item => item.ContatoId).HasColumnName("contactId");
            entity.Property(item => item.CitadaId).HasColumnName("quotedMsgId");
            entity.Property(item => item.Interna).HasColumnName("isInternal");
            entity.Property(item => item.UsuarioId).HasColumnName("userId");
            entity.Property(item => item.DoAplicativo).HasColumnName("fromApp");
            entity.Property(item => item.Editada).HasColumnName("isEdited");
            entity.Property(item => item.Momento).HasColumnName("timestamp");
            entity.Property(item => item.CriadoEm).HasColumnName("createdAt").HasColumnType("datetime(6)");
            entity.Property(item => item.AtualizadoEm).HasColumnName("updatedAt").HasColumnType("datetime(6)");
            entity.HasOne(item => item.Ticket).WithMany().HasForeignKey(item => item.TicketId);
            entity.HasOne(item => item.Contato).WithMany().HasForeignKey(item => item.ContatoId);
            entity.HasOne(item => item.Usuario).WithMany().HasForeignKey(item => item.UsuarioId);
            entity.HasOne(item => item.Citada).WithMany().HasForeignKey(item => item.CitadaId);
        });

        modelBuilder.Entity<Contato>(entity =>
        {
            Table(entity, "Contacts");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Numero).HasColumnName("number");
            entity.Property(item => item.Lid).HasColumnName("lid");
            entity.Property(item => item.Email).HasColumnName("email");
            entity.Property(item => item.FotoDePerfil).HasColumnName("profilePicUrl");
            entity.Property(item => item.EhGrupo).HasColumnName("isGroup");
            entity.Property(item => item.Conhecido).HasColumnName("isKnown");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.HasMany(item => item.CamposExtras).WithOne().HasForeignKey(campo => campo.ContatoId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CampoDoContato>(entity =>
        {
            Table(entity, "ContactCustomFields");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Valor).HasColumnName("value");
            entity.Property(item => item.ContatoId).HasColumnName("contactId");
        });

        modelBuilder.Entity<Cliente>(entity =>
        {
            Table(entity, "Customers");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.NomeFantasia).HasColumnName("tradeName");
            entity.Property(item => item.TipoDePessoa).HasColumnName("personType");
            entity.Property(item => item.Documento).HasColumnName("document");
            entity.Property(item => item.InscricaoEstadual).HasColumnName("stateRegistration");
            entity.Property(item => item.Email).HasColumnName("email");
            entity.Property(item => item.Telefone).HasColumnName("phone");
            entity.Property(item => item.Whatsapp).HasColumnName("whatsapp");
            entity.Property(item => item.Cep).HasColumnName("zipCode");
            entity.Property(item => item.Logradouro).HasColumnName("street");
            entity.Property(item => item.Numero).HasColumnName("addressNumber");
            entity.Property(item => item.Complemento).HasColumnName("complement");
            entity.Property(item => item.Bairro).HasColumnName("neighborhood");
            entity.Property(item => item.Cidade).HasColumnName("city");
            entity.Property(item => item.Estado).HasColumnName("state");
            entity.Property(item => item.Segmento).HasColumnName("segment");
            entity.Property(item => item.Origem).HasColumnName("origin");
            entity.Property(item => item.Situacao).HasColumnName("status");
            entity.Property(item => item.Observacoes).HasColumnName("notes");
            entity.Property(item => item.IdsNoGateway).HasColumnName("gatewayIds");
            entity.Property(item => item.ContatoId).HasColumnName("contactId");
            entity.Property(item => item.ResponsavelId).HasColumnName("responsibleUserId");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.HasOne(item => item.Contato).WithMany().HasForeignKey(item => item.ContatoId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(item => item.Responsavel).WithMany().HasForeignKey(item => item.ResponsavelId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Produto>(entity =>
        {
            Table(entity, "Products");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Codigo).HasColumnName("code");
            entity.Property(item => item.Descricao).HasColumnName("description");
            entity.Property(item => item.Unidade).HasColumnName("unit");
            entity.Property(item => item.Preco).HasColumnName("price").HasPrecision(15, 2);
            entity.Property(item => item.Custo).HasColumnName("cost").HasPrecision(15, 2);
            entity.Property(item => item.ModoDePreco).HasColumnName("pricingMode");
            entity.Property(item => item.FormacaoDePreco).HasColumnName("priceMode");
            entity.Property(item => item.MedidaMinima).HasColumnName("minMeasure").HasPrecision(10, 3);
            entity.Property(item => item.PercentualDeMarkup).HasColumnName("markupPercent").HasPrecision(7, 2);
            entity.HasMany(item => item.Composicao).WithOne().HasForeignKey(item => item.ProdutoId);
            entity.HasMany(item => item.Acabamentos).WithOne().HasForeignKey(item => item.ProdutoId);
            entity.Property(item => item.Categoria).HasColumnName("category");
            entity.Property(item => item.Ativo).HasColumnName("active");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<Figurinha>(entity =>
        {
            Table(entity, "Stickers");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.NomeDoArquivo).HasColumnName("fileName");
            entity.Property(item => item.Animada).HasColumnName("animated");
            entity.Property(item => item.Tamanho).HasColumnName("size");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<Configuracao>(entity =>
        {
            Table(entity, "Settings");
            entity.Property(item => item.Chave).HasColumnName("key");
            entity.Property(item => item.Valor).HasColumnName("value");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<Etiqueta>(entity =>
        {
            Table(entity, "Tags");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Cor).HasColumnName("color");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<RespostaRapida>(entity =>
        {
            Table(entity, "QuickAnswers");
            entity.Property(item => item.Atalho).HasColumnName("shortcut");
            entity.Property(item => item.Mensagem).HasColumnName("message");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<SituacaoDeTicket>(entity =>
        {
            Table(entity, "TicketStatuses");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Cor).HasColumnName("color");
            entity.Property(item => item.Tipo).HasColumnName("type");
            entity.Property(item => item.Padrao).HasColumnName("isDefault");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<HorarioDeAtendimento>(entity =>
        {
            Table(entity, "BusinessHours");
            entity.Property(item => item.DiaDaSemana).HasColumnName("weekDay");
            entity.Property(item => item.Ativo).HasColumnName("enabled");
            entity.Property(item => item.Inicio).HasColumnName("startTime");
            entity.Property(item => item.Fim).HasColumnName("endTime");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<Feriado>(entity =>
        {
            Table(entity, "Holidays");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Data).HasColumnName("date").HasColumnType("date")
                .HasConversion(value => value.ToDateTime(TimeOnly.MinValue), value => DateOnly.FromDateTime(value));
            entity.Property(item => item.Recorrente).HasColumnName("recurring");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<Quadro>(entity =>
        {
            Table(entity, "Boards");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Cor).HasColumnName("color");
            entity.Property(item => item.Ordem).HasColumnName("order");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.EhFunilDeVendas).HasColumnName("isSalesFunnel");
            entity.HasMany(item => item.Etapas).WithOne().HasForeignKey(etapa => etapa.QuadroId);
        });

        modelBuilder.Entity<EtapaDoFunil>(entity =>
        {
            Table(entity, "PipelineStages");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Cor).HasColumnName("color");
            entity.Property(item => item.Ordem).HasColumnName("order");
            entity.Property(item => item.Tipo).HasColumnName("type");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.QuadroId).HasColumnName("boardId");
            entity.Property(item => item.EhFinal).HasColumnName("isFinal");
            entity.Property(item => item.EhInicial).HasColumnName("isInitial");
            entity.Property(item => item.QuadroDestinoId).HasColumnName("targetBoardId");
            entity.Property(item => item.EtapaDestinoId).HasColumnName("targetStageId");
            entity.Property(item => item.Probabilidade).HasColumnName("probability");
            entity.Property(item => item.EhGanho).HasColumnName("isWon");
            entity.Property(item => item.Ativa).HasColumnName("active");
        });

        modelBuilder.Entity<Negocio>(entity =>
        {
            Table(entity, "Deals");
            entity.Property(item => item.Titulo).HasColumnName("title");
            entity.Property(item => item.Valor).HasColumnName("value").HasPrecision(15, 2);
            entity.Property(item => item.PrevisaoDeFechamento).HasColumnName("expectedCloseAt");
            entity.Property(item => item.Situacao).HasColumnName("status");
            entity.Property(item => item.MotivoDaPerda).HasColumnName("lostReason");
            entity.Property(item => item.EncerradoEm).HasColumnName("closedAt");
            entity.Property(item => item.Ordem).HasColumnName("order");
            entity.Property(item => item.Observacoes).HasColumnName("notes");
            entity.Property(item => item.EtapaId).HasColumnName("stageId");
            entity.Property(item => item.ClienteId).HasColumnName("customerId");
            entity.Property(item => item.ContatoId).HasColumnName("contactId");
            entity.Property(item => item.ResponsavelId).HasColumnName("responsibleUserId");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.QuadroId).HasColumnName("boardId");
            entity.Property(item => item.RaizId).HasColumnName("rootDealId");
            entity.Property(item => item.AnteriorId).HasColumnName("previousDealId");
            entity.Property(item => item.ArquivadoEm).HasColumnName("archivedAt");
            entity.Property(item => item.EntregaEm).HasColumnName("deliveryAt");
            entity.Property(item => item.EntregaACombinar).HasColumnName("deliveryToArrange");
            entity.Property(item => item.ModoDeEntrega).HasColumnName("deliveryMode");
            entity.Property(item => item.Transportadora).HasColumnName("carrier");
            entity.Property(item => item.CondicaoDePagamento).HasColumnName("paymentCondition");
            entity.Property(item => item.Parcelas).HasColumnName("installments");
            entity.Property(item => item.Desconto).HasColumnName("discount").HasPrecision(15, 2);
            entity.Property(item => item.TipoDeDesconto).HasColumnName("discountType");
            entity.Property(item => item.Origem).HasColumnName("origin");
            entity.Property(item => item.NumeroDoOrcamento).HasColumnName("quoteNumber");
            entity.Property(item => item.Prioridade).HasColumnName("priority");
            entity.Property(item => item.SituacaoDoServico).HasColumnName("serviceStatus");
            entity.Property(item => item.UltimaInteracaoEm).HasColumnName("lastInteractionAt");
            entity.Property(item => item.ProximoRetornoEm).HasColumnName("nextFollowUpAt");
            entity.Property(item => item.MotivoDaPerdaId).HasColumnName("lossReasonId");
            entity.Property(item => item.ReabertoEm).HasColumnName("reopenedAt");
            entity.Property(item => item.GanhoEm).HasColumnName("wonAt");
            entity.Property(item => item.CondicaoDePagamentoId).HasColumnName("paymentTermId");
            entity.Property(item => item.NumeroDoPedido).HasColumnName("orderNumber");
            entity.Property(item => item.PedidoId).HasColumnName("orderId");
            entity.Property(item => item.ValidoAte).HasColumnName("validUntil");
        });

        modelBuilder.Entity<ItemDoNegocio>(entity =>
        {
            Table(entity, "DealItems");
            entity.Property(item => item.NegocioId).HasColumnName("dealId");
            entity.Property(item => item.Descricao).HasColumnName("description");
            entity.Property(item => item.Quantidade).HasColumnName("quantity").HasPrecision(12, 3);
            entity.Property(item => item.Unidade).HasColumnName("unit");
            entity.Property(item => item.PrecoUnitario).HasColumnName("unitPrice").HasPrecision(15, 2);
            entity.Property(item => item.Desconto).HasColumnName("discount").HasPrecision(15, 2);
            entity.Property(item => item.Observacoes).HasColumnName("notes");
            entity.Property(item => item.Posicao).HasColumnName("position");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.ProdutoId).HasColumnName("productId");
            entity.Property(item => item.Largura).HasColumnName("width").HasPrecision(10, 3);
            entity.Property(item => item.Altura).HasColumnName("height").HasPrecision(10, 3);
            entity.Property(item => item.ModoDeCobranca).HasColumnName("pricingMode");
            entity.Property(item => item.MedidaMinima).HasColumnName("minMeasure").HasPrecision(10, 3);
            entity.Property(item => item.CustoUnitario).HasColumnName("unitCost").HasPrecision(15, 4);
            entity.Property(item => item.Acabamentos).HasColumnName("finishes");
        });

        modelBuilder.Entity<ItemDoPedido>(entity =>
        {
            Table(entity, "OrderItems");
            entity.Property(item => item.PedidoId).HasColumnName("orderId");
            entity.Property(item => item.Descricao).HasColumnName("description");
            entity.Property(item => item.Quantidade).HasColumnName("quantity").HasPrecision(12, 3);
            entity.Property(item => item.Unidade).HasColumnName("unit");
            entity.Property(item => item.PrecoUnitario).HasColumnName("unitPrice").HasPrecision(15, 2);
            entity.Property(item => item.Desconto).HasColumnName("discount").HasPrecision(15, 2);
            entity.Property(item => item.Observacoes).HasColumnName("notes");
            entity.Property(item => item.Posicao).HasColumnName("position");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.ProdutoId).HasColumnName("productId");
            entity.Property(item => item.Largura).HasColumnName("width").HasPrecision(10, 3);
            entity.Property(item => item.Altura).HasColumnName("height").HasPrecision(10, 3);
            entity.Property(item => item.ModoDeCobranca).HasColumnName("pricingMode");
            entity.Property(item => item.MedidaMinima).HasColumnName("minMeasure").HasPrecision(10, 3);
            entity.Property(item => item.CustoUnitario).HasColumnName("unitCost").HasPrecision(15, 4);
            entity.Property(item => item.Acabamentos).HasColumnName("finishes");
        });

        modelBuilder.Entity<AtividadeDoNegocio>(entity =>
        {
            Table(entity, "DealActivities");
            entity.Property(item => item.Tipo).HasColumnName("type");
            entity.Property(item => item.Corpo).HasColumnName("body");
            entity.Property(item => item.VenceEm).HasColumnName("dueAt");
            entity.Property(item => item.FeitaEm).HasColumnName("doneAt");
            entity.Property(item => item.NegocioId).HasColumnName("dealId");
            entity.Property(item => item.UsuarioId).HasColumnName("userId");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.TipoDeTarefa).HasColumnName("taskKind");
        });

        modelBuilder.Entity<AnexoDoNegocio>(entity =>
        {
            Table(entity, "DealAttachments");
            entity.Property(item => item.NegocioId).HasColumnName("dealId");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.NomeDoArquivo).HasColumnName("fileName");
            entity.Property(item => item.TipoDeConteudo).HasColumnName("mimetype");
            entity.Property(item => item.Tamanho).HasColumnName("size");
            entity.Property(item => item.Capa).HasColumnName("isPreview");
            entity.Property(item => item.MensagemDeOrigemId).HasColumnName("sourceMessageId");
            entity.Property(item => item.EnviadoPorId).HasColumnName("uploadedByUserId");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<NegocioTicket>(entity =>
        {
            entity.ToTable("DealTickets");
            entity.HasKey(item => new { item.NegocioId, item.TicketId });
            entity.Property(item => item.NegocioId).HasColumnName("dealId");
            entity.Property(item => item.TicketId).HasColumnName("ticketId");
            entity.Property(item => item.CriadoEm).HasColumnName("createdAt");
            entity.Property(item => item.AtualizadoEm).HasColumnName("updatedAt");
        });

        modelBuilder.Entity<EtiquetaDoNegocio>(entity =>
        {
            Table(entity, "DealTags");
            entity.Property(item => item.NegocioId).HasColumnName("dealId");
            entity.Property(item => item.EtiquetaId).HasColumnName("tagId");
        });

        modelBuilder.Entity<Pedido>(entity =>
        {
            Table(entity, "Orders");
            entity.Property(item => item.Numero).HasColumnName("number");
            entity.Property(item => item.NumeroDoOrcamento).HasColumnName("quoteNumber");
            entity.Property(item => item.NegocioId).HasColumnName("dealId");
            entity.Property(item => item.Valor).HasColumnName("value").HasPrecision(15, 2);
            entity.Property(item => item.Situacao).HasColumnName("status");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.Titulo).HasColumnName("title");
            entity.Property(item => item.ClienteId).HasColumnName("customerId");
            entity.Property(item => item.ContatoId).HasColumnName("contactId");
            entity.Property(item => item.ResponsavelId).HasColumnName("responsibleUserId");
            entity.Property(item => item.RaizId).HasColumnName("rootDealId");
            entity.Property(item => item.CondicaoDePagamentoId).HasColumnName("paymentTermId");
            entity.Property(item => item.Desconto).HasColumnName("discount").HasPrecision(15, 2);
            entity.Property(item => item.TipoDeDesconto).HasColumnName("discountType");
            entity.Property(item => item.Parcelas).HasColumnName("installments");
            entity.Property(item => item.CondicaoDePagamento).HasColumnName("paymentCondition");
            entity.Property(item => item.EntregaEm).HasColumnName("deliveryAt");
            entity.Property(item => item.EntregaACombinar).HasColumnName("deliveryToArrange");
            entity.Property(item => item.ModoDeEntrega).HasColumnName("deliveryMode");
            entity.Property(item => item.Transportadora).HasColumnName("carrier");
            entity.Property(item => item.Observacoes).HasColumnName("notes");
            entity.Property(item => item.AprovadoEm).HasColumnName("approvedAt");
            entity.Property(item => item.CanceladoEm).HasColumnName("canceledAt");
            entity.Property(item => item.MotivoDoCancelamento).HasColumnName("canceledReason");
        });

        modelBuilder.Entity<CondicaoDePagamento>(entity =>
        {
            Table(entity, "PaymentTerms");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Prazos).HasColumnName("dayOffsets");
            entity.Property(item => item.Percentuais).HasColumnName("percentages");
            entity.Property(item => item.Ativa).HasColumnName("active");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<Sequencia>(entity =>
        {
            Table(entity, "Sequences");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.Tipo).HasColumnName("kind");
            entity.Property(item => item.Ultimo).HasColumnName("lastNumber");
        });

        modelBuilder.Entity<ContaFinanceira>(entity =>
        {
            Table(entity, "FinancialAccounts");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Tipo).HasColumnName("kind");
            entity.Property(item => item.SaldoInicial).HasColumnName("openingBalance").HasPrecision(15, 2);
            entity.Property(item => item.Ativa).HasColumnName("active");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<ContaAReceber>(entity =>
        {
            Table(entity, "Receivables");
            entity.Property(item => item.Descricao).HasColumnName("description");
            entity.Property(item => item.Parcela).HasColumnName("installment");
            entity.Property(item => item.Parcelas).HasColumnName("installments");
            entity.Property(item => item.Vencimento).HasColumnName("dueDate");
            entity.Property(item => item.Valor).HasColumnName("amount").HasPrecision(15, 2);
            entity.Property(item => item.CanceladaEm).HasColumnName("canceledAt");
            entity.Property(item => item.MotivoDoCancelamento).HasColumnName("canceledReason");
            entity.Property(item => item.Observacoes).HasColumnName("notes");
            entity.Property(item => item.NegocioId).HasColumnName("dealId");
            entity.Property(item => item.PedidoId).HasColumnName("orderId");
            entity.Property(item => item.ClienteId).HasColumnName("customerId");
            entity.Property(item => item.CondicaoDePagamentoId).HasColumnName("paymentTermId");
            entity.Property(item => item.CategoriaId).HasColumnName("categoryId");
            entity.Property(item => item.GatewayProvedor).HasColumnName("gatewayProvider");
            entity.Property(item => item.GatewayAmbiente).HasColumnName("gatewayEnvironment");
            entity.Property(item => item.GatewayCobrancaId).HasColumnName("gatewayChargeId");
            entity.Property(item => item.GatewaySituacao).HasColumnName("gatewayStatus");
            entity.Property(item => item.GatewayFormaDeCobranca).HasColumnName("gatewayBillingType");
            entity.Property(item => item.GatewayValor).HasColumnName("gatewayAmount").HasPrecision(15, 2);
            entity.Property(item => item.GatewayVencimento).HasColumnName("gatewayDueDate");
            entity.Property(item => item.BoletoUrl).HasColumnName("boletoUrl");
            entity.Property(item => item.FaturaUrl).HasColumnName("invoiceUrl");
            entity.Property(item => item.LinhaDigitavel).HasColumnName("linhaDigitavel");
            entity.Property(item => item.PixCopiaECola).HasColumnName("pixCopiaECola");
            entity.Property(item => item.PixQrCode).HasColumnName("pixQrCode");
            entity.Property(item => item.EmitidaEm).HasColumnName("emittedAt");
            entity.Property(item => item.GatewayConferidaEm).HasColumnName("gatewayCheckedAt");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.HasMany(item => item.Lancamentos).WithOne().HasForeignKey(item => item.ContaAReceberId);
        });

        modelBuilder.Entity<ContaAPagar>(entity =>
        {
            Table(entity, "Payables");
            entity.Property(item => item.Descricao).HasColumnName("description");
            entity.Property(item => item.Parcela).HasColumnName("installment");
            entity.Property(item => item.Parcelas).HasColumnName("installments");
            entity.Property(item => item.Vencimento).HasColumnName("dueDate");
            entity.Property(item => item.Valor).HasColumnName("amount").HasPrecision(15, 2);
            entity.Property(item => item.Documento).HasColumnName("document");
            entity.Property(item => item.CanceladaEm).HasColumnName("canceledAt");
            entity.Property(item => item.MotivoDoCancelamento).HasColumnName("canceledReason");
            entity.Property(item => item.Observacoes).HasColumnName("notes");
            entity.Property(item => item.FornecedorId).HasColumnName("supplierId");
            entity.Property(item => item.CategoriaId).HasColumnName("categoryId");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.HasMany(item => item.Lancamentos).WithOne().HasForeignKey(item => item.ContaAPagarId);
        });

        modelBuilder.Entity<LancamentoFinanceiro>(entity =>
        {
            Table(entity, "FinancialEntries");
            entity.Property(item => item.Direcao).HasColumnName("direction");
            entity.Property(item => item.Valor).HasColumnName("amount").HasPrecision(15, 2);
            entity.Property(item => item.OcorreuEm).HasColumnName("occurredAt");
            entity.Property(item => item.Forma).HasColumnName("method");
            entity.Property(item => item.Descricao).HasColumnName("description");
            entity.Property(item => item.Transferencia).HasColumnName("isTransfer");
            entity.Property(item => item.IdExterno).HasColumnName("externalId");
            entity.Property(item => item.ContaId).HasColumnName("accountId");
            entity.Property(item => item.ContaAReceberId).HasColumnName("receivableId");
            entity.Property(item => item.ContaAPagarId).HasColumnName("payableId");
            entity.Property(item => item.CategoriaId).HasColumnName("categoryId");
            entity.Property(item => item.UsuarioId).HasColumnName("userId");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<SessaoDeCaixa>(entity =>
        {
            Table(entity, "CashSessions");
            entity.Property(item => item.Situacao).HasColumnName("status");
            entity.Property(item => item.AbertaEm).HasColumnName("openedAt");
            entity.Property(item => item.ValorDeAbertura).HasColumnName("openingAmount").HasPrecision(15, 2);
            entity.Property(item => item.FechadaEm).HasColumnName("closedAt");
            entity.Property(item => item.ValorContado).HasColumnName("closingAmount").HasPrecision(15, 2);
            entity.Property(item => item.ValorEsperado).HasColumnName("expectedAmount").HasPrecision(15, 2);
            entity.Property(item => item.Diferenca).HasColumnName("difference").HasPrecision(15, 2);
            entity.Property(item => item.Observacoes).HasColumnName("notes");
            entity.Property(item => item.ContaId).HasColumnName("accountId");
            entity.Property(item => item.AbertaPorId).HasColumnName("openedById");
            entity.Property(item => item.FechadaPorId).HasColumnName("closedById");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<MovimentoDeCaixa>(entity =>
        {
            Table(entity, "CashMovements");
            entity.Property(item => item.Direcao).HasColumnName("direction");
            entity.Property(item => item.Valor).HasColumnName("amount").HasPrecision(15, 2);
            entity.Property(item => item.Motivo).HasColumnName("reason");
            entity.Property(item => item.SessaoId).HasColumnName("sessionId");
            entity.Property(item => item.LancamentoId).HasColumnName("entryId");
            entity.Property(item => item.UsuarioId).HasColumnName("userId");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<VendaDeBalcao>(entity =>
        {
            Table(entity, "CashSales");
            entity.Property(item => item.Numero).HasColumnName("number");
            entity.Property(item => item.Total).HasColumnName("total").HasPrecision(15, 2);
            entity.Property(item => item.Desconto).HasColumnName("discount").HasPrecision(15, 2);
            entity.Property(item => item.Forma).HasColumnName("method");
            entity.Property(item => item.SessaoId).HasColumnName("sessionId");
            entity.Property(item => item.ClienteId).HasColumnName("customerId");
            entity.Property(item => item.ContaAReceberId).HasColumnName("receivableId");
            entity.Property(item => item.LancamentoId).HasColumnName("entryId");
            entity.Property(item => item.UsuarioId).HasColumnName("userId");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<ItemDaVendaDeBalcao>(entity =>
        {
            Table(entity, "CashSaleItems");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Quantidade).HasColumnName("quantity").HasPrecision(12, 3);
            entity.Property(item => item.PrecoUnitario).HasColumnName("unitPrice").HasPrecision(15, 2);
            entity.Property(item => item.Total).HasColumnName("total").HasPrecision(15, 2);
            entity.Property(item => item.VendaId).HasColumnName("saleId");
            entity.Property(item => item.ProdutoId).HasColumnName("productId");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<CategoriaFinanceira>(entity =>
        {
            Table(entity, "FinancialCategories");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Tipo).HasColumnName("kind");
            entity.Property(item => item.Ativa).HasColumnName("active");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<Fornecedor>(entity =>
        {
            Table(entity, "Suppliers");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Documento).HasColumnName("document");
            entity.Property(item => item.Telefone).HasColumnName("phone");
            entity.Property(item => item.Email).HasColumnName("email");
            entity.Property(item => item.Observacoes).HasColumnName("notes");
            entity.Property(item => item.Ativo).HasColumnName("active");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<Acabamento>(entity =>
        {
            Table(entity, "Finishes");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Base).HasColumnName("base");
            entity.Property(item => item.Custo).HasColumnName("cost").HasPrecision(15, 4);
            entity.Property(item => item.CustoMinimo).HasColumnName("minCost").HasPrecision(15, 2);
            entity.Property(item => item.FormacaoDePreco).HasColumnName("priceMode");
            entity.Property(item => item.Preco).HasColumnName("price").HasPrecision(15, 4);
            entity.Property(item => item.PrecoMinimo).HasColumnName("minPrice").HasPrecision(15, 2);
            entity.Property(item => item.Ativo).HasColumnName("active");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<IntegracaoDeCobranca>(entity =>
        {
            Table(entity, "CompanyIntegrations");
            entity.Property(item => item.Ativa).HasColumnName("active");
            entity.Property(item => item.ChaveCifrada).HasColumnName("apiKeyEncrypted");
            entity.Property(item => item.ContaId).HasColumnName("accountId");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<Insumo>(entity =>
        {
            Table(entity, "Supplies");
            entity.Property(item => item.Nome).HasColumnName("name");
            entity.Property(item => item.Unidade).HasColumnName("unit");
            entity.Property(item => item.Custo).HasColumnName("cost").HasPrecision(15, 4);
            entity.Property(item => item.PercentualDePerda).HasColumnName("wastePercent").HasPrecision(5, 2);
            entity.Property(item => item.Ativo).HasColumnName("active");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
        });

        modelBuilder.Entity<ComposicaoDoProduto>(entity =>
        {
            Table(entity, "ProductSupplies");
            entity.Property(item => item.ProdutoId).HasColumnName("productId");
            entity.Property(item => item.InsumoId).HasColumnName("supplyId");
            entity.Property(item => item.Quantidade).HasColumnName("quantity").HasPrecision(12, 4);
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.HasOne(item => item.Insumo).WithMany().HasForeignKey(item => item.InsumoId);
        });

        modelBuilder.Entity<AcabamentoDoProduto>(entity =>
        {
            Table(entity, "ProductFinishes");
            entity.Property(item => item.ProdutoId).HasColumnName("productId");
            entity.Property(item => item.AcabamentoId).HasColumnName("finishId");
            entity.Property(item => item.Padrao).HasColumnName("isDefault");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.HasOne(item => item.Acabamento).WithMany().HasForeignKey(item => item.AcabamentoId);
        });

        modelBuilder.Entity<ModuloDaEmpresa>(entity =>
        {
            Table(entity, "CompanyModules");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.Chave).HasColumnName("moduleKey");
            entity.Property(item => item.Ativo).HasColumnName("enabled");
            entity.Property(item => item.Configuracao).HasColumnName("config");
        });

        modelBuilder.Entity<LayoutDeTela>(entity =>
        {
            Table(entity, "Layouts");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.Slot).HasColumnName("slot");
            entity.Property(item => item.Escopo).HasColumnName("scope");
            entity.Property(item => item.CargoId).HasColumnName("roleId");
            entity.Property(item => item.UsuarioId).HasColumnName("userId");
            entity.Property(item => item.Itens).HasColumnName("items");
            entity.Property(item => item.Travado).HasColumnName("locked");
        });

        modelBuilder.Entity<Veiculo>(entity =>
        {
            Table(entity, "Vehicles");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.Marca).HasColumnName("brand");
            entity.Property(item => item.Modelo).HasColumnName("model");
            entity.Property(item => item.Versao).HasColumnName("version");
            entity.Property(item => item.AnoModelo).HasColumnName("modelYear");
            entity.Property(item => item.AnoFabricacao).HasColumnName("manufactureYear");
            entity.Property(item => item.Placa).HasColumnName("plate");
            entity.Property(item => item.Cor).HasColumnName("color");
            entity.Property(item => item.Quilometragem).HasColumnName("mileage");
            entity.Property(item => item.Combustivel).HasColumnName("fuel");
            entity.Property(item => item.Cambio).HasColumnName("transmission");
            entity.Property(item => item.Preco).HasColumnName("price").HasPrecision(15, 2);
            entity.Property(item => item.Situacao).HasColumnName("status");
            entity.Property(item => item.Observacoes).HasColumnName("notes");
            entity.Property(item => item.Foto).HasColumnName("photoUrl");
        });

        modelBuilder.Entity<InteresseEmVeiculo>(entity =>
        {
            Table(entity, "VehicleInterests");
            entity.Property(item => item.EmpresaId).HasColumnName("companyId");
            entity.Property(item => item.VeiculoId).HasColumnName("vehicleId");
            entity.Property(item => item.ContatoId).HasColumnName("contactId");
            entity.Property(item => item.TicketId).HasColumnName("ticketId");
            entity.HasOne(item => item.Veiculo).WithMany().HasForeignKey(item => item.VeiculoId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(item => item.Contato).WithMany().HasForeignKey(item => item.ContatoId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow();
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is IRegistroComDatas registro)
            {
                if (entry.State == EntityState.Added)
                {
                    registro.CriadoEm = now;
                    registro.AtualizadoEm = now;
                }
                else if (entry.State == EntityState.Modified)
                {
                    registro.AtualizadoEm = now;
                }
            }
            else if (entry.State == EntityState.Added && entry.Metadata.FindProperty(CreatedAtShadow) is not null)
            {
                entry.Property(CreatedAtShadow).CurrentValue = now;
                entry.Property(UpdatedAtShadow).CurrentValue = now;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }

    private static void Table<T>(EntityTypeBuilder<T> entity, string table, int? precision = null) where T : Entidade
    {
        entity.ToTable(table);
        entity.HasKey(item => item.Id);
        entity.Property(item => item.Id).HasColumnName("id");
        var createdAt = entity.Property(item => item.CriadoEm).HasColumnName("createdAt");
        var updatedAt = entity.Property(item => item.AtualizadoEm).HasColumnName("updatedAt");
        if (precision is { } value)
        {
            createdAt.HasColumnType($"datetime({value})");
            updatedAt.HasColumnType($"datetime({value})");
        }
    }

    private static void JoinTimestamps(EntityTypeBuilder join)
    {
        join.Property<DateTimeOffset>(CreatedAtShadow).HasColumnName("createdAt");
        join.Property<DateTimeOffset>(UpdatedAtShadow).HasColumnName("updatedAt");
    }
}

public sealed class LocalDateTimeOffsetConverter() : ValueConverter<DateTimeOffset, DateTime>(
    value => value.ToOffset(DatabaseClock.Offset).DateTime,
    value => new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Unspecified), DatabaseClock.Offset).ToUniversalTime());
