using Unmess.Domain.Comum;

namespace Unmess.Domain.Crm;

public sealed class Negocio : Entidade
{
    public string Titulo { get; set; } = string.Empty;
    public decimal Valor { get; set; }
    public DateTimeOffset? PrevisaoDeFechamento { get; set; }
    public string? Situacao { get; set; } = "open";
    public string? MotivoDaPerda { get; set; }
    public DateTimeOffset? EncerradoEm { get; set; }
    public int Ordem { get; set; }
    public string? Observacoes { get; set; }
    public int? EtapaId { get; set; }
    public int? ClienteId { get; set; }
    public int? ContatoId { get; set; }
    public int? ResponsavelId { get; set; }
    public int EmpresaId { get; set; }
    public int? QuadroId { get; set; }
    public int? RaizId { get; set; }
    public int? AnteriorId { get; set; }
    public DateTimeOffset? ArquivadoEm { get; set; }
    public DateTimeOffset? EntregaEm { get; set; }
    public bool EntregaACombinar { get; set; }
    public string? ModoDeEntrega { get; set; } = "pickup";
    public string? Transportadora { get; set; }
    public string? CondicaoDePagamento { get; set; }
    public int? Parcelas { get; set; } = 1;
    public decimal Desconto { get; set; }
    public string? TipoDeDesconto { get; set; } = "value";
    public string? Origem { get; set; }
    public int? NumeroDoOrcamento { get; set; }
    public string? Prioridade { get; set; } = "normal";
    public string? SituacaoDoServico { get; set; } = "open";
    public DateTimeOffset? UltimaInteracaoEm { get; set; }
    public DateTimeOffset? ProximoRetornoEm { get; set; }
    public string? MotivoDaPerdaId { get; set; }
    public DateTimeOffset? ReabertoEm { get; set; }
    public DateTimeOffset? GanhoEm { get; set; }
    public int? CondicaoDePagamentoId { get; set; }
    public int? NumeroDoPedido { get; set; }
    public int? PedidoId { get; set; }
    public DateTimeOffset? ValidoAte { get; set; }
}

public sealed class ItemDoNegocio : Entidade
{
    public int NegocioId { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal Quantidade { get; set; } = 1;
    public string Unidade { get; set; } = "un";
    public decimal PrecoUnitario { get; set; }
    public decimal Desconto { get; set; }
    public string? Observacoes { get; set; }
    public int Posicao { get; set; }
    public int EmpresaId { get; set; }
    public int? ProdutoId { get; set; }
    public decimal Largura { get; set; }
    public decimal Altura { get; set; }
    public string ModoDeCobranca { get; set; } = "unit";
    public decimal MedidaMinima { get; set; }
    public decimal? CustoUnitario { get; set; }
    public string? Acabamentos { get; set; }
}

public sealed class AtividadeDoNegocio : Entidade
{
    public string Tipo { get; set; } = "note";
    public string? Corpo { get; set; }
    public DateTimeOffset? VenceEm { get; set; }
    public DateTimeOffset? FeitaEm { get; set; }
    public int NegocioId { get; set; }
    public int? UsuarioId { get; set; }
    public int EmpresaId { get; set; }
    public string? TipoDeTarefa { get; set; }
}

public sealed class AnexoDoNegocio : Entidade
{
    public int NegocioId { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string NomeDoArquivo { get; set; } = string.Empty;
    public string TipoDeConteudo { get; set; } = "application/octet-stream";
    public int Tamanho { get; set; }
    public bool Capa { get; set; }
    public string? MensagemDeOrigemId { get; set; }
    public int? EnviadoPorId { get; set; }
    public int EmpresaId { get; set; }
}

public sealed class NegocioTicket
{
    public int NegocioId { get; set; }
    public int TicketId { get; set; }
    public DateTimeOffset CriadoEm { get; set; }
    public DateTimeOffset AtualizadoEm { get; set; }
}

public sealed class EtiquetaDoNegocio : Entidade
{
    public int NegocioId { get; set; }
    public int EtiquetaId { get; set; }
}

public sealed class Pedido : Entidade
{
    public int Numero { get; set; }
    public int? NumeroDoOrcamento { get; set; }
    public int? NegocioId { get; set; }
    public decimal Valor { get; set; }
    public string Situacao { get; set; } = "open";
    public int EmpresaId { get; set; }
    public string? Titulo { get; set; }
    public int? ClienteId { get; set; }
    public int? ContatoId { get; set; }
    public int? ResponsavelId { get; set; }
    public int? RaizId { get; set; }
    public int? CondicaoDePagamentoId { get; set; }
    public decimal Desconto { get; set; }
    public string? TipoDeDesconto { get; set; }
    public int? Parcelas { get; set; }
    public string? CondicaoDePagamento { get; set; }
    public DateTimeOffset? EntregaEm { get; set; }
    public bool EntregaACombinar { get; set; }
    public string? ModoDeEntrega { get; set; }
    public string? Transportadora { get; set; }
    public string? Observacoes { get; set; }
    public DateTimeOffset? AprovadoEm { get; set; }
    public DateTimeOffset? CanceladoEm { get; set; }
    public string? MotivoDoCancelamento { get; set; }
}

public sealed class ItemDoPedido : Entidade
{
    public string Descricao { get; set; } = string.Empty;
    public decimal Quantidade { get; set; } = 1;
    public string Unidade { get; set; } = "un";
    public decimal PrecoUnitario { get; set; }
    public decimal Desconto { get; set; }
    public decimal Largura { get; set; }
    public decimal Altura { get; set; }
    public string ModoDeCobranca { get; set; } = "unit";
    public decimal MedidaMinima { get; set; }
    public string? Observacoes { get; set; }
    public int Posicao { get; set; }
    public int PedidoId { get; set; }
    public int? ProdutoId { get; set; }
    public int EmpresaId { get; set; }
    public decimal? CustoUnitario { get; set; }
    public string? Acabamentos { get; set; }
}

public sealed class CondicaoDePagamento : Entidade
{
    public string Nome { get; set; } = string.Empty;
    public string? Prazos { get; set; }
    public string? Percentuais { get; set; }
    public bool Ativa { get; set; } = true;
    public int EmpresaId { get; set; }
}

public sealed class Sequencia : Entidade
{
    public int EmpresaId { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public int Ultimo { get; set; }
}
