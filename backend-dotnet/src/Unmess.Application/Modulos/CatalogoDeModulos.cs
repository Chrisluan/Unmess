namespace Unmess.Application.Modulos;

public sealed record DefinicaoDeModulo(
    string Chave,
    string Rotulo,
    string Descricao,
    string Icone,
    int Ordem,
    bool Essencial,
    bool AtivoPorPadrao,
    IReadOnlyList<string> DependeDe,
    IReadOnlyList<string> Permissoes);

public static class CatalogoDeModulos
{
    public const string Atendimento = "atendimento";
    public const string Painel = "painel";
    public const string Equipe = "equipe";
    public const string Crm = "crm";
    public const string Clientes = "clientes";
    public const string Produtos = "produtos";
    public const string Producao = "producao";
    public const string Financeiro = "financeiro";
    public const string Veiculos = "veiculos";

    public static readonly IReadOnlyList<DefinicaoDeModulo> Todos =
    [
        new(Atendimento, "Atendimento", "Conversas no WhatsApp, contatos, filas, etiquetas e respostas rápidas.", "ForumOutlined", 1,
            Essencial: true, AtivoPorPadrao: true, DependeDe: [], Permissoes: ["tickets", "contacts", "queues", "tags", "quickAnswers", "stickers", "connections"]),
        new(Painel, "Painel", "A tela inicial montada com widgets.", "InsertChartOutlined", 2,
            Essencial: true, AtivoPorPadrao: true, DependeDe: [], Permissoes: ["dashboard"]),
        new(Equipe, "Chat de equipe", "Canais de texto e rádio entre a equipe.", "HeadsetMicOutlined", 3,
            Essencial: false, AtivoPorPadrao: true, DependeDe: [], Permissoes: ["teamChat"]),
        new(Crm, "Funil de vendas", "Quadros, etapas, negócios, orçamentos e pedidos.", "ViewKanbanOutlined", 10,
            Essencial: false, AtivoPorPadrao: true, DependeDe: [], Permissoes: ["crm"]),
        new(Clientes, "Clientes", "Carteira de clientes com dados cadastrais e fiscais.", "GroupWorkOutlined", 11,
            Essencial: false, AtivoPorPadrao: true, DependeDe: [], Permissoes: ["clients"]),
        new(Produtos, "Catálogo de produtos", "Produtos e serviços com preço, custo e unidade.", "Inventory2Outlined", 12,
            Essencial: false, AtivoPorPadrao: true, DependeDe: [], Permissoes: ["products"]),
        new(Producao, "Produção gráfica", "Insumos, acabamentos, preço por m² e ordem de produção.", "PrecisionManufacturingOutlined", 13,
            Essencial: false, AtivoPorPadrao: true, DependeDe: [Crm, Produtos], Permissoes: []),
        new(Financeiro, "Financeiro", "Contas a receber e a pagar, caixa, PDV e cobrança.", "AccountBalanceWalletOutlined", 20,
            Essencial: false, AtivoPorPadrao: true, DependeDe: [Clientes], Permissoes: ["finance"]),
        new(Veiculos, "Estoque de veículos", "Veículos à venda e o interesse de cada cliente, direto na conversa.", "DirectionsCarOutlined", 30,
            Essencial: false, AtivoPorPadrao: false, DependeDe: [], Permissoes: ["vehicles"])
    ];

    private static readonly Dictionary<string, DefinicaoDeModulo> PorChave = Todos.ToDictionary(modulo => modulo.Chave);

    public static DefinicaoDeModulo? Buscar(string chave) => PorChave.GetValueOrDefault(chave);

    public static bool Existe(string chave) => PorChave.ContainsKey(chave);

    public static IEnumerable<DefinicaoDeModulo> QueDependemDe(string chave) =>
        Todos.Where(modulo => modulo.DependeDe.Contains(chave));
}
