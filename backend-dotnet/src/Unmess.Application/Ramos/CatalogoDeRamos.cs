using Unmess.Application.Empresas;
using Unmess.Application.Layouts;
using Unmess.Application.Modulos;

namespace Unmess.Application.Ramos;

public sealed record DefinicaoDeRamo(
    string Chave,
    string Rotulo,
    string Descricao,
    string Icone,
    IReadOnlyList<string> Ativar,
    IReadOnlyList<string> Desativar,
    IReadOnlyDictionary<string, string> Vocabulario,
    ModeloDeQuadro? Funil,
    IReadOnlyDictionary<string, IReadOnlyList<ItemDeLayout>> Layouts);

public static class CatalogoDeRamos
{
    public const string Generico = "generico";
    public const string ComunicacaoVisual = "comunicacao-visual";
    public const string Veiculos = "veiculos";
    public const string Imobiliaria = "imobiliaria";
    public const string Contabilidade = "contabilidade";

    private static readonly IReadOnlyDictionary<string, string> SemVocabulario = new Dictionary<string, string>();

    private static readonly ItemDeLayout Resumo = ItemDeLayout.Novo("resumo", "atendimento.resumo", 0, 0, 12, 2);

    private static readonly ItemDeLayout NegociosPorEtapa = ItemDeLayout.Novo("funil", "crm.negocios-por-etapa", 0, 2, 8, 5);

    private static readonly ItemDeLayout Aviso = ItemDeLayout.Novo("aviso", "nucleo.nota", 8, 2, 4, 3,
        new { title = "Recado da equipe", text = "Use este espaço para avisos rápidos." });

    public static readonly IReadOnlyList<DefinicaoDeRamo> Todos =
    [
        new(Generico, "Genérico", "Atendimento e funil de vendas, sem nada específico de um ramo.", "StorefrontOutlined",
            Ativar: [CatalogoDeModulos.Crm, CatalogoDeModulos.Clientes],
            Desativar: [CatalogoDeModulos.Producao, CatalogoDeModulos.Veiculos],
            Vocabulario: SemVocabulario,
            Funil: null,
            Layouts: new Dictionary<string, IReadOnlyList<ItemDeLayout>>()),

        new(ComunicacaoVisual, "Comunicação visual", "Gráficas e brindes: orçamento por m², acabamentos, insumos e ordem de produção.", "PrintOutlined",
            Ativar: [CatalogoDeModulos.Crm, CatalogoDeModulos.Clientes, CatalogoDeModulos.Produtos, CatalogoDeModulos.Producao, CatalogoDeModulos.Financeiro],
            Desativar: [CatalogoDeModulos.Veiculos],
            Vocabulario: new Dictionary<string, string> { ["deal"] = "Orçamento", ["deals"] = "Orçamentos" },
            Funil: null,
            Layouts: new Dictionary<string, IReadOnlyList<ItemDeLayout>>
            {
                [SlotsDeLayout.Painel] =
                [
                    Resumo,
                    NegociosPorEtapa,
                    ItemDeLayout.Novo("ganhos", "nucleo.indicador", 8, 2, 4, 2,
                        new { title = "Vendido no mês", metric = "negocios.ganhos-valor", period = "month", format = "currency" }),
                    ItemDeLayout.Novo("abertos", "nucleo.indicador", 8, 4, 4, 3,
                        new { title = "Em negociação", metric = "negocios.abertos-valor", period = "all", format = "currency" }),
                    ItemDeLayout.Novo("desempenho", "atendimento.desempenho", 0, 7, 12, 8)
                ]
            }),

        new(Veiculos, "Revenda de veículos", "Estoque de veículos, interesse do cliente na conversa, test drive e financiamento.", "DirectionsCarOutlined",
            Ativar: [CatalogoDeModulos.Crm, CatalogoDeModulos.Clientes, CatalogoDeModulos.Veiculos],
            Desativar: [CatalogoDeModulos.Producao],
            Vocabulario: new Dictionary<string, string>
            {
                ["deal"] = "Negociação",
                ["deals"] = "Negociações",
                ["product"] = "Veículo",
                ["products"] = "Veículos"
            },
            Funil: new ModeloDeQuadro("Vendas de veículos", "#1e88e5",
            [
                new("Lead", "#90a4ae", "open", Inicial: true),
                new("Em atendimento", "#42a5f5", "open"),
                new("Test drive", "#26a69a", "open"),
                new("Proposta", "#ab47bc", "open"),
                new("Financiamento", "#ffa726", "open"),
                new("Vendido", "#66bb6a", "open", Final: true),
                new("Perdido", "#ef5350", "lost")
            ]),
            Layouts: new Dictionary<string, IReadOnlyList<ItemDeLayout>>
            {
                [SlotsDeLayout.Painel] =
                [
                    Resumo,
                    ItemDeLayout.Novo("estoque", "veiculos.estoque", 0, 2, 12, 2),
                    ItemDeLayout.Novo("funil", "crm.negocios-por-etapa", 0, 4, 7, 5),
                    ItemDeLayout.Novo("recentes", "veiculos.recentes", 7, 4, 5, 5),
                    ItemDeLayout.Novo("desempenho", "atendimento.desempenho", 0, 9, 12, 8)
                ],
                [SlotsDeLayout.LateralDoTicket] =
                [
                    ItemDeLayout.Novo("interesse", "veiculos.interesse", 0, 0, 1, 1),
                    ItemDeLayout.Novo("negocios", "atendimento.negocios", 0, 1, 1, 1),
                    ItemDeLayout.Novo("etiquetas", "atendimento.etiquetas", 0, 2, 1, 1),
                    ItemDeLayout.Novo("cliente", "clientes.ficha", 0, 3, 1, 1),
                    ItemDeLayout.Novo("protocolo", "atendimento.protocolo", 0, 4, 1, 1)
                ]
            }),

        new(Imobiliaria, "Imobiliária", "Captação, visitas, propostas e fechamento de locação ou venda.", "HomeWorkOutlined",
            Ativar: [CatalogoDeModulos.Crm, CatalogoDeModulos.Clientes, CatalogoDeModulos.Financeiro],
            Desativar: [CatalogoDeModulos.Producao, CatalogoDeModulos.Veiculos],
            Vocabulario: new Dictionary<string, string>
            {
                ["deal"] = "Proposta",
                ["deals"] = "Propostas",
                ["product"] = "Imóvel",
                ["products"] = "Imóveis"
            },
            Funil: new ModeloDeQuadro("Locação e venda", "#6d4c41",
            [
                new("Lead", "#90a4ae", "open", Inicial: true),
                new("Visita agendada", "#42a5f5", "open"),
                new("Visita realizada", "#26a69a", "open"),
                new("Proposta", "#ab47bc", "open"),
                new("Documentação", "#ffa726", "open"),
                new("Fechado", "#66bb6a", "open", Final: true),
                new("Perdido", "#ef5350", "lost")
            ]),
            Layouts: new Dictionary<string, IReadOnlyList<ItemDeLayout>>
            {
                [SlotsDeLayout.Painel] =
                [
                    Resumo,
                    NegociosPorEtapa,
                    Aviso,
                    ItemDeLayout.Novo("desempenho", "atendimento.desempenho", 0, 7, 12, 8)
                ]
            }),

        new(Contabilidade, "Contabilidade", "Escritórios contábeis: captação de clientes, documentos pelo WhatsApp e atendimento por setor.", "CalculateOutlined",
            Ativar: [CatalogoDeModulos.Crm, CatalogoDeModulos.Clientes, CatalogoDeModulos.Financeiro],
            Desativar: [CatalogoDeModulos.Producao, CatalogoDeModulos.Veiculos, CatalogoDeModulos.Produtos],
            Vocabulario: new Dictionary<string, string>
            {
                ["deal"] = "Contratação",
                ["deals"] = "Contratações",
                ["customer"] = "Empresa cliente",
                ["customers"] = "Empresas clientes"
            },
            Funil: new ModeloDeQuadro("Novos clientes", "#00897b",
            [
                new("Primeiro contato", "#90a4ae", "open", Inicial: true),
                new("Diagnóstico", "#42a5f5", "open"),
                new("Proposta de honorários", "#ab47bc", "open"),
                new("Contrato", "#ffa726", "open"),
                new("Onboarding", "#26a69a", "open"),
                new("Ativo", "#66bb6a", "open", Final: true),
                new("Perdido", "#ef5350", "lost")
            ]),
            Layouts: new Dictionary<string, IReadOnlyList<ItemDeLayout>>
            {
                [SlotsDeLayout.Painel] =
                [
                    Resumo,
                    ItemDeLayout.Novo("por-fila", "nucleo.grafico", 0, 2, 8, 5,
                        new { title = "Conversas por setor", metric = "tickets.novos", groupBy = "fila", period = "30d", chart = "bar" }),
                    Aviso,
                    ItemDeLayout.Novo("desempenho", "atendimento.desempenho", 0, 7, 12, 8)
                ]
            })
    ];

    private static readonly Dictionary<string, DefinicaoDeRamo> PorChave = Todos.ToDictionary(ramo => ramo.Chave);

    public static DefinicaoDeRamo? Buscar(string? chave) => chave is null ? null : PorChave.GetValueOrDefault(chave);
}
