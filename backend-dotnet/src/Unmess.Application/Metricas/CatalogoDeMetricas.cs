using Unmess.Application.Modulos;

namespace Unmess.Application.Metricas;

public sealed record DefinicaoDeMetrica(
    string Chave,
    string Rotulo,
    string Modulo,
    string Permissao,
    string Formato,
    bool UsaPeriodo,
    IReadOnlyList<string> Agrupamentos);

public static class FormatosDeMetrica
{
    public const string Numero = "number";
    public const string Moeda = "currency";
    public const string Minutos = "minutes";
}

public static class Agrupamentos
{
    public const string Dia = "dia";
    public const string Fila = "fila";
    public const string Usuario = "usuario";
    public const string Situacao = "situacao";
    public const string Etapa = "etapa";
    public const string Quadro = "quadro";
    public const string Veiculo = "veiculo";
}

public static class Periodos
{
    public const string Hoje = "today";
    public const string SeteDias = "7d";
    public const string TrintaDias = "30d";
    public const string NoventaDias = "90d";
    public const string Mes = "month";
    public const string Ano = "year";
    public const string Tudo = "all";

    public static readonly IReadOnlyList<string> Todos = [Hoje, SeteDias, TrintaDias, NoventaDias, Mes, Ano, Tudo];
}

public static class CatalogoDeMetricas
{
    private const string Painel = "dashboard:view";
    private const string Negocios = "crm:viewAll";
    private const string Veiculos = "vehicles:view";

    public static readonly IReadOnlyList<DefinicaoDeMetrica> Todas =
    [
        new("tickets.abertos", "Conversas em atendimento", CatalogoDeModulos.Painel, Painel, FormatosDeMetrica.Numero, false,
            [Agrupamentos.Fila, Agrupamentos.Usuario]),
        new("tickets.pendentes", "Conversas aguardando", CatalogoDeModulos.Painel, Painel, FormatosDeMetrica.Numero, false,
            [Agrupamentos.Fila]),
        new("tickets.novos", "Conversas novas", CatalogoDeModulos.Painel, Painel, FormatosDeMetrica.Numero, true,
            [Agrupamentos.Dia, Agrupamentos.Fila, Agrupamentos.Usuario, Agrupamentos.Situacao]),
        new("tickets.encerrados", "Conversas encerradas", CatalogoDeModulos.Painel, Painel, FormatosDeMetrica.Numero, true,
            [Agrupamentos.Dia, Agrupamentos.Fila, Agrupamentos.Usuario]),
        new("mensagens.recebidas", "Mensagens recebidas", CatalogoDeModulos.Painel, Painel, FormatosDeMetrica.Numero, true,
            [Agrupamentos.Dia, Agrupamentos.Fila]),
        new("mensagens.enviadas", "Mensagens enviadas", CatalogoDeModulos.Painel, Painel, FormatosDeMetrica.Numero, true,
            [Agrupamentos.Dia, Agrupamentos.Fila, Agrupamentos.Usuario]),
        new("contatos.novos", "Contatos novos", CatalogoDeModulos.Painel, Painel, FormatosDeMetrica.Numero, true,
            [Agrupamentos.Dia]),
        new("atendimento.primeira-resposta", "Tempo até a primeira resposta", CatalogoDeModulos.Painel, Painel, FormatosDeMetrica.Minutos, true,
            [Agrupamentos.Dia, Agrupamentos.Fila, Agrupamentos.Usuario]),
        new("negocios.abertos", "Negócios em aberto", CatalogoDeModulos.Crm, Negocios, FormatosDeMetrica.Numero, false,
            [Agrupamentos.Etapa, Agrupamentos.Usuario, Agrupamentos.Quadro]),
        new("negocios.abertos-valor", "Valor em negociação", CatalogoDeModulos.Crm, Negocios, FormatosDeMetrica.Moeda, false,
            [Agrupamentos.Etapa, Agrupamentos.Usuario, Agrupamentos.Quadro]),
        new("negocios.ganhos", "Negócios ganhos", CatalogoDeModulos.Crm, Negocios, FormatosDeMetrica.Numero, true,
            [Agrupamentos.Dia, Agrupamentos.Usuario]),
        new("negocios.ganhos-valor", "Valor ganho", CatalogoDeModulos.Crm, Negocios, FormatosDeMetrica.Moeda, true,
            [Agrupamentos.Dia, Agrupamentos.Usuario]),
        new("veiculos.estoque", "Veículos cadastrados", CatalogoDeModulos.Veiculos, Veiculos, FormatosDeMetrica.Numero, false,
            [Agrupamentos.Situacao]),
        new("veiculos.disponiveis", "Veículos disponíveis", CatalogoDeModulos.Veiculos, Veiculos, FormatosDeMetrica.Numero, false,
            []),
        new("veiculos.valor-estoque", "Valor do estoque disponível", CatalogoDeModulos.Veiculos, Veiculos, FormatosDeMetrica.Moeda, false,
            []),
        new("veiculos.interesses", "Interesses registrados", CatalogoDeModulos.Veiculos, Veiculos, FormatosDeMetrica.Numero, true,
            [Agrupamentos.Dia, Agrupamentos.Veiculo])
    ];

    private static readonly Dictionary<string, DefinicaoDeMetrica> PorChave = Todas.ToDictionary(metrica => metrica.Chave);

    public static DefinicaoDeMetrica? Buscar(string? chave) => chave is null ? null : PorChave.GetValueOrDefault(chave);
}
