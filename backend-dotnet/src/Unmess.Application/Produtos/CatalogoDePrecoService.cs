using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Configuracoes;
using Unmess.Application.Consistencia;
using Unmess.Application.Crm;
using Unmess.Application.Permissoes;
using Unmess.Application.Usuarios;
using Unmess.Domain.Produtos;
using static Unmess.Application.Produtos.CorpoDoCatalogo;

namespace Unmess.Application.Produtos;

public sealed record Gravado(int Status, JsonNode Corpo);

public sealed class CatalogoDePrecoService(
    IUnmessDbContext db,
    IUsuarioAtual usuarioAtual,
    ResolvedorDePermissoes permissoes,
    LeitorDeConfiguracoes configuracoes,
    MotorDeConsistencia consistencia,
    RecalculoDePrecos recalculo)
{
    public const string ErroInsumoNaoEncontrado = "ERR_INSUMO_NAO_ENCONTRADO";
    public const string ErroAcabamentoNaoEncontrado = "ERR_ACABAMENTO_NAO_ENCONTRADO";

    public static readonly IReadOnlyList<string> UnidadesDeInsumo = ["m2", "m", "un", "kg", "l", "h"];
    public static readonly IReadOnlyList<string> BasesDeAcabamento = ["area", "perimetro", "linear", "unidade", "fixo"];

    private static readonly string[] CamposDoInsumo = ["name", "unit", "cost", "wastePercent", "active"];
    private static readonly string[] CamposDoAcabamento = ["name", "base", "cost", "minCost", "priceMode", "price", "minPrice", "active"];

    public async Task<JsonNode> ListarInsumosAsync(string? incluirInativos, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var consulta = db.Insumos.AsNoTracking().Where(item => item.EmpresaId == empresaId);
        if (incluirInativos != "true") consulta = consulta.Where(item => item.Ativo);
        var insumos = await consulta.OrderBy(item => item.Nome).ToListAsync(cancellationToken);
        var regra = await recalculo.RegraDaEmpresaAsync(empresaId, cancellationToken);
        return new JsonObject
        {
            ["insumos"] = new JsonArray(insumos.Select(item => (JsonNode?)Json(item)).ToArray()),
            ["regra"] = new JsonObject { ["modo"] = regra.Modo, ["percentual"] = regra.Percentual }
        };
    }

    public async Task<Gravado> SalvarInsumoAsync(int? id, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var dados = Escolher(corpo, CamposDoInsumo);
        var existente = id is { } procurado
            ? await db.Insumos.FirstOrDefaultAsync(item => item.Id == procurado && item.EmpresaId == empresaId, cancellationToken)
              ?? throw AppException.NotFound(ErroInsumoNaoEncontrado)
            : null;

        var final = Juntar(existente is null ? new JsonObject() : Json(existente), dados);
        ValidarTexto(final, "name", obrigatorio: true, maximo: 255, aparar: true);
        ValidarOpcao(final, "unit", UnidadesDeInsumo);
        ValidarNumero(final, "cost", minimo: 0);
        ValidarNumero(final, "wastePercent", minimo: 0, maximo: 99);

        var insumo = await consistencia.ComConsistenciaAsync(empresaId, Gatilhos.Insumo, async () =>
        {
            var gravado = existente ?? new Insumo { EmpresaId = empresaId };
            Aplicar(gravado, dados);
            if (existente is null) db.Insumos.Add(gravado);
            await db.SaveChangesAsync(cancellationToken);
            await recalculo.RecalcularAsync(empresaId, null, false, cancellationToken);
            return gravado;
        }, cancellationToken);

        return new Gravado(id is null ? 201 : 200, Json(insumo));
    }

    public Task<Gravado> DesativarInsumoAsync(int id, CancellationToken cancellationToken) =>
        SalvarInsumoAsync(id, new JsonObject { ["active"] = false }, cancellationToken);

    public async Task<JsonNode?> ListarAcabamentosAsync(string? incluirInativos, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var consulta = db.Acabamentos.AsNoTracking().Where(item => item.EmpresaId == empresaId);
        if (incluirInativos != "true") consulta = consulta.Where(item => item.Ativo);
        var acabamentos = await consulta.OrderBy(item => item.Nome).ToListAsync(cancellationToken);
        var margemMinima = await configuracoes.LerNumeroAsync("margemMinima", empresaId, 0, cancellationToken);
        var corpo = new JsonObject
        {
            ["acabamentos"] = new JsonArray(acabamentos.Select(item => (JsonNode?)Json(item)).ToArray()),
            ["margemMinima"] = margemMinima
        };
        var acesso = await permissoes.ResolverAsync(usuarioAtual.Exigir().Id, cancellationToken);
        return acesso.Permissoes.Contains("products:viewCost") ? corpo : SigiloDeValores.Mascarar(corpo, SigiloDeValores.CamposDeCusto);
    }

    public async Task<Gravado> SalvarAcabamentoAsync(int? id, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var dados = Escolher(corpo, CamposDoAcabamento);
        var existente = id is { } procurado
            ? await db.Acabamentos.FirstOrDefaultAsync(item => item.Id == procurado && item.EmpresaId == empresaId, cancellationToken)
              ?? throw AppException.NotFound(ErroAcabamentoNaoEncontrado)
            : null;

        var final = Juntar(existente is null ? new JsonObject { ["priceMode"] = "calculado" } : Json(existente), dados);
        ValidarTexto(final, "name", obrigatorio: true, maximo: 255, aparar: true);
        ValidarOpcao(final, "base", BasesDeAcabamento);
        ValidarNumero(final, "cost", minimo: 0);
        ValidarNumero(final, "minCost", minimo: 0);
        ValidarOpcao(final, "priceMode", ["manual", "calculado"]);
        ValidarNumero(final, "price", minimo: 0);
        ValidarNumero(final, "minPrice", minimo: 0);

        if (Texto(final["priceMode"]) == "calculado")
        {
            var regra = await recalculo.RegraDaEmpresaAsync(empresaId, cancellationToken);
            var preco = Precificacao.PrecoPeloCusto(OuZero(final["cost"]), regra, 4);
            var minimo = Precificacao.PrecoPeloCusto(OuZero(final["minCost"]), regra);
            if (preco is { } p) dados["price"] = p;
            if (minimo is { } m) dados["minPrice"] = m;
        }

        var acabamento = existente ?? new Acabamento { EmpresaId = empresaId };
        Aplicar(acabamento, dados);
        if (existente is null) db.Acabamentos.Add(acabamento);
        await db.SaveChangesAsync(cancellationToken);

        return new Gravado(id is null ? 201 : 200, Json(acabamento));
    }

    public Task<Gravado> DesativarAcabamentoAsync(int id, CancellationToken cancellationToken) =>
        SalvarAcabamentoAsync(id, new JsonObject { ["active"] = false }, cancellationToken);

    public static JsonObject Json(Insumo i) => new()
    {
        ["id"] = i.Id,
        ["name"] = i.Nome,
        ["unit"] = i.Unidade,
        ["cost"] = Valor(i.Custo),
        ["wastePercent"] = Valor(i.PercentualDePerda),
        ["active"] = i.Ativo,
        ["createdAt"] = SerializadorDoCrm.Data(i.CriadoEm),
        ["updatedAt"] = SerializadorDoCrm.Data(i.AtualizadoEm),
        ["companyId"] = i.EmpresaId
    };

    public static JsonObject Json(Acabamento a) => new()
    {
        ["id"] = a.Id,
        ["name"] = a.Nome,
        ["base"] = a.Base,
        ["cost"] = Valor(a.Custo),
        ["minCost"] = Valor(a.CustoMinimo),
        ["priceMode"] = a.FormacaoDePreco,
        ["price"] = Valor(a.Preco),
        ["minPrice"] = Valor(a.PrecoMinimo),
        ["active"] = a.Ativo,
        ["createdAt"] = SerializadorDoCrm.Data(a.CriadoEm),
        ["updatedAt"] = SerializadorDoCrm.Data(a.AtualizadoEm),
        ["companyId"] = a.EmpresaId
    };

    private static double OuZero(JsonNode? valor) => Numero(valor) is var n && double.IsFinite(n) ? n : 0;

    private static void Aplicar(Insumo insumo, JsonObject dados)
    {
        foreach (var (campo, valor) in dados)
        {
            switch (campo)
            {
                case "name": insumo.Nome = Texto(valor) ?? string.Empty; break;
                case "unit": insumo.Unidade = Texto(valor) ?? "un"; break;
                case "cost": insumo.Custo = Precificacao.Gravavel(Numero(valor), 4); break;
                case "wastePercent": insumo.PercentualDePerda = Precificacao.Gravavel(Numero(valor), 2); break;
                case "active": insumo.Ativo = Verdadeiro(valor); break;
            }
        }
    }

    private static void Aplicar(Acabamento acabamento, JsonObject dados)
    {
        foreach (var (campo, valor) in dados)
        {
            switch (campo)
            {
                case "name": acabamento.Nome = Texto(valor) ?? string.Empty; break;
                case "base": acabamento.Base = Texto(valor) ?? "unidade"; break;
                case "cost": acabamento.Custo = Precificacao.Gravavel(Numero(valor), 4); break;
                case "minCost": acabamento.CustoMinimo = Precificacao.Gravavel(Numero(valor), 2); break;
                case "priceMode": acabamento.FormacaoDePreco = Texto(valor) ?? "calculado"; break;
                case "price": acabamento.Preco = Precificacao.Gravavel(Numero(valor), 4); break;
                case "minPrice": acabamento.PrecoMinimo = Precificacao.Gravavel(Numero(valor), 2); break;
                case "active": acabamento.Ativo = Verdadeiro(valor); break;
            }
        }
    }
}
