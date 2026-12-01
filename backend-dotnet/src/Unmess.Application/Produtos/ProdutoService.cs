using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Consistencia;
using Unmess.Application.Crm;
using Unmess.Application.Permissoes;
using Unmess.Application.Usuarios;
using Unmess.Domain.Produtos;
using static Unmess.Application.Produtos.CorpoDoCatalogo;

namespace Unmess.Application.Produtos;

public sealed class ProdutoService(
    IUnmessDbContext db,
    IUsuarioAtual usuarioAtual,
    ResolvedorDePermissoes permissoes,
    MotorDeConsistencia consistencia,
    RecalculoDePrecos recalculo)
{
    public const string ErroNaoEncontrado = "ERR_NO_PRODUCT_FOUND";
    public const string ErroInsumoInvalido = "ERR_INSUMO_INVALIDO";
    public const string ErroAcabamentoInvalido = "ERR_ACABAMENTO_INVALIDO";

    private static readonly string[] Campos =
        ["name", "code", "description", "unit", "price", "cost", "pricingMode", "minMeasure", "category", "active", "priceMode", "markupPercent"];

    public async Task<JsonNode?> ListarAsync(string? busca, string? categoria, string? incluirInativos, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var consulta = Completo().Where(produto => produto.EmpresaId == empresaId);
        if (incluirInativos != "true") consulta = consulta.Where(produto => produto.Ativo);
        if (!string.IsNullOrEmpty(categoria)) consulta = consulta.Where(produto => produto.Categoria == categoria);

        var termo = busca?.Trim();
        if (!string.IsNullOrEmpty(termo))
        {
            var padrao = $"%{termo}%";
            consulta = consulta.Where(produto => EF.Functions.Like(produto.Nome, padrao) || EF.Functions.Like(produto.Codigo, padrao));
        }

        var produtos = await consulta.OrderBy(produto => produto.Nome).Take(string.IsNullOrEmpty(termo) ? 300 : 30).ToListAsync(cancellationToken);
        return await SemCustoParaQuemNaoPodeAsync(new JsonObject { ["products"] = new JsonArray(produtos.Select(produto => (JsonNode?)Json(produto)).ToArray()) }, cancellationToken);
    }

    public async Task<object> CategoriasAsync(CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var categorias = await db.Produtos.AsNoTracking()
            .Where(produto => produto.EmpresaId == empresaId && produto.Ativo && produto.Categoria != null && produto.Categoria != "")
            .Select(produto => produto.Categoria!)
            .Distinct()
            .OrderBy(categoria => categoria)
            .ToListAsync(cancellationToken);
        return new { categories = categorias };
    }

    public async Task<JsonNode?> CriarAsync(JsonObject corpo, CancellationToken cancellationToken)
    {
        Validar(corpo);
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var produto = await SalvarAsync(empresaId, corpo, null, cancellationToken);
        return await ResponderAsync(produto.Id, cancellationToken);
    }

    public async Task<JsonNode?> AtualizarAsync(int id, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var produto = await BuscarAsync(id, empresaId, cancellationToken);
        Validar(Juntar(Json(produto), corpo));
        await SalvarAsync(empresaId, corpo, produto, cancellationToken);
        return await ResponderAsync(produto.Id, cancellationToken);
    }

    public async Task DesativarAsync(int id, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var produto = await BuscarAsync(id, empresaId, cancellationToken);
        await consistencia.ComConsistenciaAsync(empresaId, Gatilhos.Produto, async () =>
        {
            produto.Ativo = false;
            await db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
    }

    public static JsonObject Json(Produto p) => new()
    {
        ["id"] = p.Id,
        ["name"] = p.Nome,
        ["code"] = p.Codigo,
        ["description"] = p.Descricao,
        ["unit"] = p.Unidade,
        ["price"] = Valor(p.Preco),
        ["cost"] = Valor(p.Custo),
        ["pricingMode"] = p.ModoDePreco,
        ["minMeasure"] = Valor(p.MedidaMinima),
        ["category"] = p.Categoria,
        ["active"] = p.Ativo,
        ["priceMode"] = p.FormacaoDePreco,
        ["markupPercent"] = Valor(p.PercentualDeMarkup),
        ["createdAt"] = SerializadorDoCrm.Data(p.CriadoEm),
        ["updatedAt"] = SerializadorDoCrm.Data(p.AtualizadoEm),
        ["companyId"] = p.EmpresaId,
        ["composicao"] = new JsonArray(p.Composicao.OrderBy(linha => linha.Id).Select(linha => (JsonNode?)new JsonObject
        {
            ["id"] = linha.Id,
            ["supplyId"] = linha.InsumoId,
            ["quantity"] = Valor(linha.Quantidade),
            ["supply"] = linha.Insumo is not { } i ? null : new JsonObject
            {
                ["id"] = i.Id, ["name"] = i.Nome, ["unit"] = i.Unidade, ["cost"] = Valor(i.Custo), ["wastePercent"] = Valor(i.PercentualDePerda), ["active"] = i.Ativo
            }
        }).ToArray()),
        ["acabamentos"] = new JsonArray(p.Acabamentos.OrderBy(linha => linha.Id).Select(linha => (JsonNode?)new JsonObject
        {
            ["id"] = linha.Id,
            ["finishId"] = linha.AcabamentoId,
            ["isDefault"] = linha.Padrao,
            ["finish"] = linha.Acabamento is not { } a ? null : new JsonObject
            {
                ["id"] = a.Id, ["name"] = a.Nome, ["base"] = a.Base, ["price"] = Valor(a.Preco), ["minPrice"] = Valor(a.PrecoMinimo),
                ["cost"] = Valor(a.Custo), ["minCost"] = Valor(a.CustoMinimo), ["active"] = a.Ativo
            }
        }).ToArray())
    };

    private IQueryable<Produto> Completo() => db.Produtos.AsNoTracking()
        .Include(produto => produto.Composicao).ThenInclude(linha => linha.Insumo)
        .Include(produto => produto.Acabamentos).ThenInclude(linha => linha.Acabamento);

    private async Task<JsonNode?> ResponderAsync(int id, CancellationToken cancellationToken)
    {
        var produto = await Completo().FirstAsync(item => item.Id == id, cancellationToken);
        return await SemCustoParaQuemNaoPodeAsync(Json(produto), cancellationToken);
    }

    private async Task<JsonNode?> SemCustoParaQuemNaoPodeAsync(JsonNode corpo, CancellationToken cancellationToken)
    {
        var acesso = await permissoes.ResolverAsync(usuarioAtual.Exigir().Id, cancellationToken);
        return acesso.Permissoes.Contains("products:viewCost") ? corpo : SigiloDeValores.Mascarar(corpo, SigiloDeValores.CamposDeCusto);
    }

    private async Task<Produto> BuscarAsync(int id, int empresaId, CancellationToken cancellationToken) =>
        await db.Produtos.FirstOrDefaultAsync(produto => produto.Id == id && produto.EmpresaId == empresaId, cancellationToken)
        ?? throw AppException.NotFound(ErroNaoEncontrado);

    private static void Validar(JsonObject dados)
    {
        ValidarTexto(dados, "name", obrigatorio: true, minimo: 1, maximo: 255);
        ValidarTexto(dados, "unit", maximo: 12);
        ValidarNumero(dados, "price", minimo: 0);
        ValidarNumero(dados, "cost", minimo: 0);
    }

    private Task<Produto> SalvarAsync(int empresaId, JsonObject corpo, Produto? existente, CancellationToken cancellationToken) =>
        consistencia.ComConsistenciaAsync(empresaId, Gatilhos.Produto, async () =>
        {
            var produto = existente ?? new Produto { EmpresaId = empresaId };
            Aplicar(produto, Escolher(corpo, Campos));
            if (existente is null) db.Produtos.Add(produto);
            await db.SaveChangesAsync(cancellationToken);
            await GravarComposicaoAsync(produto, corpo, empresaId, cancellationToken);
            await recalculo.RecalcularAsync(empresaId, [produto.Id], false, cancellationToken);
            return produto;
        }, cancellationToken);

    private static void Aplicar(Produto produto, JsonObject dados)
    {
        foreach (var (campo, valor) in dados)
        {
            switch (campo)
            {
                case "name": produto.Nome = Texto(valor) ?? string.Empty; break;
                case "code": produto.Codigo = Texto(valor); break;
                case "description": produto.Descricao = Texto(valor); break;
                case "unit": produto.Unidade = Texto(valor) ?? "un"; break;
                case "price": produto.Preco = Precificacao.Gravavel(Numero(valor), 2); break;
                case "cost": produto.Custo = Precificacao.Gravavel(Numero(valor), 2); break;
                case "pricingMode": produto.ModoDePreco = Texto(valor) ?? "unit"; break;
                case "minMeasure": produto.MedidaMinima = Precificacao.Gravavel(Numero(valor), 3); break;
                case "category": produto.Categoria = Texto(valor); break;
                case "active": produto.Ativo = Verdadeiro(valor); break;
                case "priceMode": produto.FormacaoDePreco = Texto(valor) == "calculado" ? "calculado" : "manual"; break;
                case "markupPercent":
                    var n = Numero(valor);
                    produto.PercentualDeMarkup = valor is null || Texto(valor) == "" || !double.IsFinite(n) ? null : Precificacao.Gravavel(Math.Max(0, n), 2);
                    break;
            }
        }
    }

    private static double Campo(JsonNode? item, string campo) =>
        item is JsonObject objeto && objeto.TryGetPropertyValue(campo, out var valor) ? Numero(valor) : double.NaN;

    private static List<int> IdsInteiros(IEnumerable<double> ids, string erro)
    {
        var lista = ids.Distinct().ToList();
        if (lista.Any(id => id != Math.Floor(id) || id > int.MaxValue)) throw new AppException(erro);
        return lista.Select(id => (int)id).ToList();
    }

    private async Task GravarComposicaoAsync(Produto produto, JsonObject corpo, int empresaId, CancellationToken cancellationToken)
    {
        if (corpo["composicao"] is JsonArray composicao)
        {
            var linhas = composicao
                .Select(linha => (InsumoId: Campo(linha, "supplyId"), Quantidade: Campo(linha, "quantity")))
                .Where(linha => linha.InsumoId > 0 && double.IsFinite(linha.Quantidade) && linha.Quantidade > 0)
                .ToList();
            var ids = IdsInteiros(linhas.Select(linha => linha.InsumoId), ErroInsumoInvalido);
            var validos = await db.Insumos.CountAsync(insumo => insumo.EmpresaId == empresaId && ids.Contains(insumo.Id), cancellationToken);
            if (validos != ids.Count) throw new AppException(ErroInsumoInvalido);
            db.ComposicoesDeProduto.RemoveRange(await db.ComposicoesDeProduto.Where(linha => linha.ProdutoId == produto.Id && linha.EmpresaId == empresaId).ToListAsync(cancellationToken));
            db.ComposicoesDeProduto.AddRange(linhas.Select(linha => new ComposicaoDoProduto
            {
                ProdutoId = produto.Id, InsumoId = (int)linha.InsumoId, Quantidade = Precificacao.Gravavel(linha.Quantidade, 4), EmpresaId = empresaId
            }));
            await db.SaveChangesAsync(cancellationToken);
        }

        if (corpo["acabamentos"] is JsonArray acabamentos)
        {
            var porId = new Dictionary<double, bool>();
            foreach (var item in acabamentos)
            {
                var id = Campo(item, "finishId");
                if (id > 0) porId[id] = item is JsonObject objeto && Verdadeiro(objeto["isDefault"]);
            }
            var ids = IdsInteiros(porId.Keys, ErroAcabamentoInvalido);
            var validos = await db.Acabamentos.CountAsync(acabamento => acabamento.EmpresaId == empresaId && ids.Contains(acabamento.Id), cancellationToken);
            if (validos != ids.Count) throw new AppException(ErroAcabamentoInvalido);
            db.AcabamentosDeProduto.RemoveRange(await db.AcabamentosDeProduto.Where(linha => linha.ProdutoId == produto.Id && linha.EmpresaId == empresaId).ToListAsync(cancellationToken));
            db.AcabamentosDeProduto.AddRange(porId.Select(par => new AcabamentoDoProduto
            {
                ProdutoId = produto.Id, AcabamentoId = (int)par.Key, Padrao = par.Value, EmpresaId = empresaId
            }));
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
