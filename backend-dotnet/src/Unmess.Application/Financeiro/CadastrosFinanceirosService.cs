using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Crm;
using Unmess.Application.Permissoes;
using Unmess.Application.Usuarios;
using Unmess.Domain.Crm;
using Unmess.Domain.Financeiro;
using static Unmess.Application.Produtos.CorpoDoCatalogo;

namespace Unmess.Application.Financeiro;

public sealed class CadastrosFinanceirosService(IUnmessDbContext db, IUsuarioAtual usuarioAtual, ResolvedorDePermissoes permissoes)
{
    public async Task<JsonObject> ListarAsync(CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        return new JsonObject
        {
            ["paymentTerms"] = Lista(await CondicoesAsync(empresaId, cancellationToken), Json),
            ["accounts"] = Lista(await ContasNoEscopoAsync(empresaId, cancellationToken), Json),
            ["categories"] = Lista(await db.CategoriasFinanceiras.AsNoTracking().Where(item => item.EmpresaId == empresaId)
                .OrderBy(item => item.Tipo).ThenBy(item => item.Nome).ToListAsync(cancellationToken), Json),
            ["suppliers"] = Lista(await FornecedoresAsync(empresaId, cancellationToken), Json)
        };
    }

    public async Task<JsonObject> ListarFornecedoresAsync(CancellationToken cancellationToken) =>
        new() { ["suppliers"] = Lista(await FornecedoresAsync(usuarioAtual.EmpresaIdObrigatoria(), cancellationToken), Json) };

    public async Task<IReadOnlyList<ContaFinanceira>> ContasNoEscopoAsync(int empresaId, CancellationToken cancellationToken)
    {
        var contas = await db.ContasFinanceiras.AsNoTracking().Where(item => item.EmpresaId == empresaId).OrderBy(item => item.Nome).ToListAsync(cancellationToken);
        var acesso = await permissoes.ResolverAsync(usuarioAtual.Exigir().Id, cancellationToken);
        return acesso.Escopos.GetValueOrDefault("account") is { } escopo ? contas.Where(conta => escopo.Alcanca(conta.Id)).ToList() : contas;
    }

    public async Task<JsonObject> SalvarCondicaoAsync(JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var prazos = (corpo["dayOffsets"] as JsonArray ?? []).Select(Numero).Where(n => double.IsFinite(n) && n >= 0).ToList();
        if (prazos.Count == 0) throw new AppException("ERR_PAYMENT_TERM_NEEDS_OFFSETS");

        List<double>? percentuais = corpo["percentages"] is JsonArray { Count: > 0 } lista ? lista.Select(Numero).ToList() : null;
        if (percentuais is not null)
        {
            if (percentuais.Count != prazos.Count) throw new AppException("ERR_PAYMENT_TERM_PERCENT_COUNT");
            if (Math.Abs(percentuais.Sum() - 100) > 0.01) throw new AppException("ERR_PAYMENT_TERM_PERCENT_SUM");
        }

        var condicao = await ExistenteAsync(corpo, id => db.CondicoesDePagamento.FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken), "ERR_NO_PAYMENT_TERM_FOUND")
                       ?? db.CondicoesDePagamento.Add(new CondicaoDePagamento { EmpresaId = empresaId }).Entity;
        condicao.Nome = Texto(corpo["name"]) ?? string.Empty;
        condicao.Prazos = new JsonArray(prazos.Select(n => (JsonNode?)JsonValue.Create(n)).ToArray()).ToJsonString();
        condicao.Percentuais = percentuais is null ? null : new JsonArray(percentuais.Select(n => (JsonNode?)JsonValue.Create(n)).ToArray()).ToJsonString();
        condicao.Ativa = Ativo(corpo);
        await db.SaveChangesAsync(cancellationToken);
        return Json(condicao);
    }

    public async Task RemoverCondicaoAsync(int id, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var condicao = await db.CondicoesDePagamento.FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken)
                       ?? throw AppException.NotFound("ERR_NO_PAYMENT_TERM_FOUND");
        if (await db.ContasAReceber.AnyAsync(item => item.CondicaoDePagamentoId == condicao.Id, cancellationToken)) condicao.Ativa = false;
        else db.CondicoesDePagamento.Remove(condicao);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<JsonObject> SalvarContaAsync(JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var conta = await ExistenteAsync(corpo, id => db.ContasFinanceiras.FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken), "ERR_NO_ACCOUNT_FOUND")
                    ?? db.ContasFinanceiras.Add(new ContaFinanceira { EmpresaId = empresaId }).Entity;
        conta.Nome = Texto(corpo["name"]) ?? string.Empty;
        conta.Tipo = Texto(corpo["kind"]) is { Length: > 0 } tipo ? tipo : "cash";
        var saldo = corpo.ContainsKey("openingBalance") ? Numero(corpo["openingBalance"]) : 0;
        conta.SaldoInicial = Math.Round((decimal)(double.IsFinite(saldo) ? saldo : 0), 2, MidpointRounding.AwayFromZero);
        conta.Ativa = Ativo(corpo);
        await db.SaveChangesAsync(cancellationToken);
        return Json(conta);
    }

    public async Task RemoverContaAsync(int id, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var conta = await db.ContasFinanceiras.FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken)
                    ?? throw AppException.NotFound("ERR_NO_ACCOUNT_FOUND");
        if (await db.LancamentosFinanceiros.AnyAsync(item => item.ContaId == conta.Id, cancellationToken)) conta.Ativa = false;
        else db.ContasFinanceiras.Remove(conta);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<JsonObject> SalvarCategoriaAsync(JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var tipo = Texto(corpo["kind"]);
        if (tipo is not ("income" or "expense")) throw new AppException("ERR_INVALID_CATEGORY_KIND");
        var categoria = await ExistenteAsync(corpo, id => db.CategoriasFinanceiras.FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken), "ERR_NO_CATEGORY_FOUND")
                        ?? db.CategoriasFinanceiras.Add(new CategoriaFinanceira { EmpresaId = empresaId }).Entity;
        categoria.Nome = Texto(corpo["name"]) ?? string.Empty;
        categoria.Tipo = tipo;
        categoria.Ativa = Ativo(corpo);
        await db.SaveChangesAsync(cancellationToken);
        return Json(categoria);
    }

    public async Task RemoverCategoriaAsync(int id, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var categoria = await db.CategoriasFinanceiras.FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken)
                        ?? throw AppException.NotFound("ERR_NO_CATEGORY_FOUND");
        var emUso = await db.ContasAReceber.AnyAsync(item => item.CategoriaId == categoria.Id, cancellationToken)
                    || await db.LancamentosFinanceiros.AnyAsync(item => item.CategoriaId == categoria.Id, cancellationToken);
        if (emUso) categoria.Ativa = false;
        else db.CategoriasFinanceiras.Remove(categoria);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<JsonObject> SalvarFornecedorAsync(JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var nome = Texto(corpo["name"])?.Trim();
        if (string.IsNullOrEmpty(nome)) throw new AppException("ERR_NAME_REQUIRED");
        var fornecedor = await ExistenteAsync(corpo, id => db.Fornecedores.FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken), "ERR_NO_SUPPLIER_FOUND")
                         ?? db.Fornecedores.Add(new Fornecedor { EmpresaId = empresaId }).Entity;
        fornecedor.Nome = nome;
        fornecedor.Documento = OuNulo(corpo["document"]);
        fornecedor.Telefone = OuNulo(corpo["phone"]);
        fornecedor.Email = OuNulo(corpo["email"]);
        fornecedor.Observacoes = OuNulo(corpo["notes"]);
        fornecedor.Ativo = Ativo(corpo);
        await db.SaveChangesAsync(cancellationToken);
        return Json(fornecedor);
    }

    public async Task RemoverFornecedorAsync(int id, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var fornecedor = await db.Fornecedores.FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken)
                         ?? throw AppException.NotFound("ERR_NO_SUPPLIER_FOUND");
        if (await db.ContasAPagar.AnyAsync(item => item.FornecedorId == fornecedor.Id, cancellationToken)) fornecedor.Ativo = false;
        else db.Fornecedores.Remove(fornecedor);
        await db.SaveChangesAsync(cancellationToken);
    }

    public static JsonObject Json(CondicaoDePagamento c) => new()
    {
        ["id"] = c.Id,
        ["name"] = c.Nome,
        ["dayOffsets"] = SerializadorDoCrm.JsonOuVazio(c.Prazos, new JsonArray()),
        ["percentages"] = string.IsNullOrEmpty(c.Percentuais) ? null : JsonNode.Parse(c.Percentuais),
        ["active"] = c.Ativa,
        ["createdAt"] = SerializadorDoCrm.Data(c.CriadoEm),
        ["updatedAt"] = SerializadorDoCrm.Data(c.AtualizadoEm),
        ["companyId"] = c.EmpresaId
    };

    public static JsonObject Json(ContaFinanceira c) => new()
    {
        ["id"] = c.Id,
        ["name"] = c.Nome,
        ["kind"] = c.Tipo,
        ["openingBalance"] = Valor(c.SaldoInicial),
        ["active"] = c.Ativa,
        ["createdAt"] = SerializadorDoCrm.Data(c.CriadoEm),
        ["updatedAt"] = SerializadorDoCrm.Data(c.AtualizadoEm),
        ["companyId"] = c.EmpresaId
    };

    public static JsonObject Json(CategoriaFinanceira c) => new()
    {
        ["id"] = c.Id,
        ["name"] = c.Nome,
        ["kind"] = c.Tipo,
        ["active"] = c.Ativa,
        ["createdAt"] = SerializadorDoCrm.Data(c.CriadoEm),
        ["updatedAt"] = SerializadorDoCrm.Data(c.AtualizadoEm),
        ["companyId"] = c.EmpresaId
    };

    public static JsonObject Json(Fornecedor f) => new()
    {
        ["id"] = f.Id,
        ["name"] = f.Nome,
        ["document"] = f.Documento,
        ["phone"] = f.Telefone,
        ["email"] = f.Email,
        ["notes"] = f.Observacoes,
        ["active"] = f.Ativo,
        ["createdAt"] = SerializadorDoCrm.Data(f.CriadoEm),
        ["updatedAt"] = SerializadorDoCrm.Data(f.AtualizadoEm),
        ["companyId"] = f.EmpresaId
    };

    public static JsonArray Lista<T>(IEnumerable<T> itens, Func<T, JsonObject> json) => new(itens.Select(item => (JsonNode?)json(item)).ToArray());

    private Task<List<CondicaoDePagamento>> CondicoesAsync(int empresaId, CancellationToken cancellationToken) =>
        db.CondicoesDePagamento.AsNoTracking().Where(item => item.EmpresaId == empresaId).OrderBy(item => item.Nome).ToListAsync(cancellationToken);

    private Task<List<Fornecedor>> FornecedoresAsync(int empresaId, CancellationToken cancellationToken) =>
        db.Fornecedores.AsNoTracking().Where(item => item.EmpresaId == empresaId).OrderBy(item => item.Nome).ToListAsync(cancellationToken);

    private static bool Ativo(JsonObject corpo) => !(corpo["active"] is JsonValue valor && valor.GetValueKind() == System.Text.Json.JsonValueKind.False);

    private static string? OuNulo(JsonNode? valor) => Verdadeiro(valor) ? Texto(valor) : null;

    private static async Task<T?> ExistenteAsync<T>(JsonObject corpo, Func<int, Task<T?>> buscar, string erro) where T : class
    {
        if (!Verdadeiro(corpo["id"])) return null;
        var id = Numero(corpo["id"]);
        var encontrado = id == Math.Floor(id) && id is > 0 and <= int.MaxValue ? await buscar((int)id) : null;
        return encontrado ?? throw AppException.NotFound(erro);
    }
}
