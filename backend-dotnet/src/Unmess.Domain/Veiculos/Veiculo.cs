using Unmess.Domain.Comum;
using Unmess.Domain.Contatos;

namespace Unmess.Domain.Veiculos;

public sealed class Veiculo : Entidade
{
    public int EmpresaId { get; set; }
    public string Marca { get; set; } = string.Empty;
    public string Modelo { get; set; } = string.Empty;
    public string? Versao { get; set; }
    public int? AnoModelo { get; set; }
    public int? AnoFabricacao { get; set; }
    public string? Placa { get; set; }
    public string? Cor { get; set; }
    public int? Quilometragem { get; set; }
    public string? Combustivel { get; set; }
    public string? Cambio { get; set; }
    public decimal Preco { get; set; }
    public string Situacao { get; set; } = SituacoesDoVeiculo.Disponivel;
    public string? Observacoes { get; set; }
    public string? Foto { get; set; }
}

public sealed class InteresseEmVeiculo : Entidade
{
    public int EmpresaId { get; set; }
    public int VeiculoId { get; set; }
    public Veiculo? Veiculo { get; set; }
    public int ContatoId { get; set; }
    public Contato? Contato { get; set; }
    public int? TicketId { get; set; }
}

public static class SituacoesDoVeiculo
{
    public const string Disponivel = "disponivel";
    public const string Reservado = "reservado";
    public const string Vendido = "vendido";

    public static readonly IReadOnlyList<string> Todas = [Disponivel, Reservado, Vendido];
}
