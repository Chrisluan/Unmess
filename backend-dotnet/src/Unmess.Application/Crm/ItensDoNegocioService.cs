using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Usuarios;
using Unmess.Domain.Crm;

namespace Unmess.Application.Crm;

public sealed record AcabamentoEscolhido(int AcabamentoId, double Preco, double PrecoMinimo);

public sealed record ItemLimpo(
    int? Id, string Descricao, double Quantidade, string Unidade, double PrecoUnitario, double Desconto, string? Observacoes, int? ProdutoId,
    double Largura, double Altura, string ModoDeCobranca, double MedidaMinima, IReadOnlyList<AcabamentoEscolhido> Acabamentos, int Posicao);

public sealed record ItemPrecificado(ItemLimpo Item, int? ProdutoId, double? CustoUnitario, JsonArray Acabamentos);

public sealed record ItemAnterior(int Id, int? ProdutoId, decimal PrecoUnitario, decimal? CustoUnitario, string? Acabamentos);

public sealed class ItensDoNegocioService(
    IUnmessDbContext db,
    IUsuarioAtual usuarioAtual,
    NegocioService negocios)
{
    private const double Tolerancia = 0.005;

    public static double Numero(JsonNode? valor, double padrao = 0)
    {
        double bruto = valor switch
        {
            null => double.NaN,
            JsonValue v when v.GetValueKind() == JsonValueKind.Null => 0,
            JsonValue v when v.GetValueKind() == JsonValueKind.True => 1,
            JsonValue v when v.GetValueKind() == JsonValueKind.False => 0,
            JsonValue v when v.GetValueKind() == JsonValueKind.Number => v.GetValue<double>(),
            JsonValue v when v.GetValueKind() == JsonValueKind.String => string.IsNullOrWhiteSpace(v.GetValue<string>())
                ? 0
                : double.TryParse(v.GetValue<string>().Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : double.NaN,
            _ => double.NaN
        };
        return double.IsFinite(bruto) && bruto >= 0 ? bruto : padrao;
    }

    private static string? TextoDe(JsonNode? valor) => valor is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() : null;

    private static int? InteiroDe(JsonNode? valor) => valor switch
    {
        JsonValue v when v.GetValueKind() == JsonValueKind.Number && v.TryGetValue<double>(out var n) && n != 0 => (int)n,
        JsonValue v when v.GetValueKind() == JsonValueKind.String && int.TryParse(v.GetValue<string>(), out var n) && n != 0 => n,
        _ => null
    };

    public static List<ItemLimpo> Limpar(JsonArray itens)
    {
        var limpos = new List<ItemLimpo>();
        foreach (var bruto in itens)
        {
            if (bruto is not JsonObject item || TextoDe(item["description"]) is not { } descricao || descricao.Trim().Length == 0) continue;
            var texto = descricao.Trim();
            var unidade = (TextoDe(item["unit"]) is { Length: > 0 } u ? u : "un").Trim();
            unidade = unidade.Length > 12 ? unidade[..12] : unidade;
            var modo = TextoDe(item["pricingMode"]) is "area" or "linear" ? TextoDe(item["pricingMode"])! : "unit";
            var acabamentos = (item["finishes"] as JsonArray ?? [])
                .OfType<JsonObject>()
                .Where(acabamento => Numero(acabamento["finishId"], -1) > 0)
                .Select(acabamento => new AcabamentoEscolhido((int)Numero(acabamento["finishId"]), Numero(acabamento["price"]), Numero(acabamento["minPrice"])))
                .ToList();
            limpos.Add(new ItemLimpo(
                InteiroDe(item["id"]),
                texto.Length > 255 ? texto[..255] : texto,
                Numero(item["quantity"], 1),
                unidade.Length == 0 ? "un" : unidade,
                Numero(item["unitPrice"]),
                Numero(item["discount"]),
                TextoDe(item["notes"])?.Trim() is { Length: > 0 } nota ? nota : null,
                InteiroDe(item["productId"]),
                Numero(item["width"]),
                Numero(item["height"]),
                modo,
                Numero(item["minMeasure"]),
                acabamentos,
                limpos.Count));
        }
        return limpos;
    }

    public async Task<List<ItemPrecificado>> PrecificarAsync(int empresaId, IReadOnlyList<ItemLimpo> itens, IReadOnlyList<ItemAnterior> anteriores, bool podeBaixarPreco,
        CancellationToken cancellationToken)
    {
        var idsDeProduto = itens.Select(item => item.ProdutoId).OfType<int>().Distinct().ToList();
        var idsDeAcabamento = itens.SelectMany(item => item.Acabamentos.Select(acabamento => acabamento.AcabamentoId)).Distinct().ToList();
        var produtos = idsDeProduto.Count == 0 ? [] : await db.Produtos.AsNoTracking().Where(item => item.EmpresaId == empresaId && idsDeProduto.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
        var catalogo = idsDeAcabamento.Count == 0 ? [] : await db.Acabamentos.AsNoTracking().Where(item => item.EmpresaId == empresaId && idsDeAcabamento.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
        var anteriorPorId = anteriores.ToDictionary(item => item.Id);
        var abaixo = new List<string>();
        var resultado = new List<ItemPrecificado>();

        foreach (var item in itens)
        {
            var anterior = item.Id is { } id ? anteriorPorId.GetValueOrDefault(id) : null;
            var mesmoProduto = anterior is not null && anterior.ProdutoId == item.ProdutoId;
            var produto = item.ProdutoId is { } produtoId ? produtos.GetValueOrDefault(produtoId) : null;
            var produtoFinal = produto is not null ? produto.Id : mesmoProduto ? item.ProdutoId : null;
            double? custo = mesmoProduto && anterior is not null ? (double?)anterior.CustoUnitario : produto is not null ? (double)produto.Custo : null;

            if (!podeBaixarPreco && produto is not null)
            {
                var precoMudou = !mesmoProduto || Math.Abs((double)(anterior?.PrecoUnitario ?? 0) - item.PrecoUnitario) > Tolerancia;
                if (precoMudou && item.PrecoUnitario + Tolerancia < (double)produto.Preco) abaixo.Add(item.Descricao);
            }

            var acabamentosAnteriores = mesmoProduto ? CalculoDeItem.Json(anterior!.Acabamentos) : null;
            var acabamentos = new JsonArray();
            foreach (var escolhido in item.Acabamentos)
            {
                JsonElement? antes = null;
                if (acabamentosAnteriores is { ValueKind: JsonValueKind.Array } lista)
                {
                    foreach (var elemento in lista.EnumerateArray())
                    {
                        if (elemento.ValueKind == JsonValueKind.Object && elemento.TryGetProperty("finishId", out var fid) && NumeroDe(fid) == escolhido.AcabamentoId)
                        {
                            antes = elemento;
                            break;
                        }
                    }
                }
                var doCatalogo = catalogo.GetValueOrDefault(escolhido.AcabamentoId);
                if (antes is null && (doCatalogo is null || !doCatalogo.Ativo)) continue;

                if (!podeBaixarPreco && doCatalogo is not null)
                {
                    var mudou = antes is null
                        || Math.Abs(Campo(antes.Value, "price") - escolhido.Preco) > 0.00005
                        || Math.Abs(Campo(antes.Value, "minPrice") - escolhido.PrecoMinimo) > Tolerancia;
                    if (mudou && (escolhido.Preco + 0.00005 < (double)doCatalogo.Preco || escolhido.PrecoMinimo + Tolerancia < (double)doCatalogo.PrecoMinimo))
                        abaixo.Add($"{item.Descricao} — {doCatalogo.Nome}");
                }

                acabamentos.Add(new JsonObject
                {
                    ["finishId"] = escolhido.AcabamentoId,
                    ["name"] = antes is { } a ? TextoDoCampo(a, "name") : doCatalogo!.Nome,
                    ["base"] = antes is { } b ? TextoDoCampo(b, "base") : doCatalogo!.Base,
                    ["price"] = escolhido.Preco,
                    ["minPrice"] = escolhido.PrecoMinimo,
                    ["cost"] = antes is { } c ? Campo(c, "cost") : (double)doCatalogo!.Custo,
                    ["minCost"] = antes is { } d ? Campo(d, "minCost") : (double)doCatalogo!.CustoMinimo
                });
            }
            resultado.Add(new ItemPrecificado(item, produtoFinal, custo, acabamentos));
        }

        if (abaixo.Count > 0) throw new AppException("ERR_PRECO_ABAIXO_DO_CATALOGO", 403, new { itens = abaixo });
        return resultado;
    }

    private static double NumeroDe(JsonElement elemento) => elemento.ValueKind switch
    {
        JsonValueKind.Number => elemento.GetDouble(),
        JsonValueKind.String when double.TryParse(elemento.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) => n,
        _ => double.NaN
    };

    private static double Campo(JsonElement elemento, string nome) =>
        elemento.TryGetProperty(nome, out var valor) && NumeroDe(valor) is var n && double.IsFinite(n) ? n : 0;

    private static string? TextoDoCampo(JsonElement elemento, string nome) =>
        elemento.TryGetProperty(nome, out var valor) && valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;

    private static string? AcabamentosParaGravar(JsonArray acabamentos) => acabamentos.Count == 0 ? null : acabamentos.ToJsonString();

    public async Task<JsonNode?> ListarAsync(int negocioId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var negocio = await db.Negocios.AsNoTracking().FirstOrDefaultAsync(item => item.Id == negocioId && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_NO_DEAL_FOUND");
        var pedido = await negocios.PedidoAtivoAsync(negocio.PedidoId, empresaId, cancellationToken);
        var itens = pedido is not null && pedido.NegocioId != negocio.Id
            ? await ItensDoPedidoJsonAsync(pedido.Id, empresaId, cancellationToken)
            : await ItensJsonAsync(negocio.Id, empresaId, cancellationToken);
        return await negocios.ResponderAsync(new JsonObject { ["items"] = itens }, cancellationToken);
    }

    private async Task<JsonArray> ItensJsonAsync(int negocioId, int empresaId, CancellationToken cancellationToken) =>
        new((await db.ItensDeNegocio.AsNoTracking().Where(item => item.NegocioId == negocioId && item.EmpresaId == empresaId).OrderBy(item => item.Posicao).ThenBy(item => item.Id).ToListAsync(cancellationToken))
            .Select(item => (JsonNode)SerializadorDoCrm.Item(item)).ToArray());

    private async Task<JsonArray> ItensDoPedidoJsonAsync(int pedidoId, int empresaId, CancellationToken cancellationToken) =>
        new((await db.ItensDePedido.AsNoTracking().Where(item => item.PedidoId == pedidoId && item.EmpresaId == empresaId).OrderBy(item => item.Posicao).ThenBy(item => item.Id).ToListAsync(cancellationToken))
            .Select(item => (JsonNode)SerializadorDoCrm.ItemDePedido(item)).ToArray());

    public async Task<JsonNode?> SincronizarAsync(int negocioId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var acesso = await negocios.AcessoAsync(cancellationToken);
        var entrada = corpo["items"] as JsonArray;
        if (entrada is not null && entrada.OfType<JsonObject>().Any(item => item["discount"] is { } d && Numero(d, -1) > 0) && !acesso.Permissoes.Contains("crm:discount"))
            throw AppException.Forbidden("Você não tem permissão para dar desconto. Peça a quem administra o sistema.");

        var negocio = await db.Negocios.FirstOrDefaultAsync(item => item.Id == negocioId && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_NO_DEAL_FOUND");
        var podeBaixarPreco = acesso.Permissoes.Contains("crm:overridePrice");
        var pedido = await negocios.PedidoAtivoAsync(negocio.PedidoId, empresaId, cancellationToken);
        if (pedido is not null && pedido.NegocioId != negocio.Id)
        {
            if (!acesso.Permissoes.Contains("crm:editOrder"))
                throw AppException.Forbidden("Você não tem permissão para alterar um pedido já gerado. Peça a quem administra o sistema.");
            var itensDoPedido = await AlterarItensDoPedidoAsync(pedido, empresaId, entrada, podeBaixarPreco, cancellationToken);
            var atualizado = await negocios.MostrarJsonAsync(negocio.Id, empresaId, cancellationToken);
            await negocios.EmitirAsync(empresaId, new JsonObject { ["action"] = "update", ["deal"] = atualizado.DeepClone() }, cancellationToken);
            return await negocios.ResponderAsync(new JsonObject { ["deal"] = atualizado, ["items"] = itensDoPedido }, cancellationToken);
        }

        if (entrada is null) throw new AppException("ERR_INVALID_ITEMS");
        if (pedido is not null) throw new AppException("ERR_ORCAMENTO_TRAVADO_POR_PEDIDO", 409, new { orderId = pedido.Id, number = pedido.Numero });

        var anteriores = await db.ItensDeNegocio.Where(item => item.NegocioId == negocio.Id && item.EmpresaId == empresaId).ToListAsync(cancellationToken);
        var precificados = await PrecificarAsync(empresaId, Limpar(entrada),
            anteriores.Select(item => new ItemAnterior(item.Id, item.ProdutoId, item.PrecoUnitario, item.CustoUnitario, item.Acabamentos)).ToList(), podeBaixarPreco, cancellationToken);
        var mantidos = precificados.Select(item => item.Item.Id).OfType<int>().ToHashSet();
        db.ItensDeNegocio.RemoveRange(anteriores.Where(item => !mantidos.Contains(item.Id)));
        foreach (var precificado in precificados)
        {
            var existente = precificado.Item.Id is { } id ? anteriores.FirstOrDefault(item => item.Id == id) : null;
            if (precificado.Item.Id is not null && existente is null) continue;
            var item = existente ?? new ItemDoNegocio { NegocioId = negocio.Id, EmpresaId = empresaId };
            Preencher(item, precificado);
            if (existente is null) db.ItensDeNegocio.Add(item);
        }
        await db.SaveChangesAsync(cancellationToken);

        var salvos = await db.ItensDeNegocio.AsNoTracking().Where(item => item.NegocioId == negocio.Id && item.EmpresaId == empresaId)
            .OrderBy(item => item.Posicao).ThenBy(item => item.Id).ToListAsync(cancellationToken);
        negocio.Valor = (decimal)Math.Round(salvos.Sum(CalculoDeItem.Total), 2, MidpointRounding.AwayFromZero);
        await db.SaveChangesAsync(cancellationToken);

        var json = SerializadorDoCrm.Negocio(negocio);
        await negocios.EmitirAsync(empresaId, new JsonObject { ["action"] = "update", ["deal"] = json.DeepClone() }, cancellationToken);
        return await negocios.ResponderAsync(new JsonObject
        {
            ["deal"] = json,
            ["items"] = new JsonArray(salvos.Select(item => (JsonNode)SerializadorDoCrm.Item(item)).ToArray())
        }, cancellationToken);
    }

    private static void Preencher(ItemDoNegocio item, ItemPrecificado p)
    {
        item.Descricao = p.Item.Descricao;
        item.Quantidade = (decimal)p.Item.Quantidade;
        item.Unidade = p.Item.Unidade;
        item.PrecoUnitario = (decimal)p.Item.PrecoUnitario;
        item.Desconto = (decimal)p.Item.Desconto;
        item.Observacoes = p.Item.Observacoes;
        item.ProdutoId = p.ProdutoId;
        item.Largura = (decimal)p.Item.Largura;
        item.Altura = (decimal)p.Item.Altura;
        item.ModoDeCobranca = p.Item.ModoDeCobranca;
        item.MedidaMinima = (decimal)p.Item.MedidaMinima;
        item.Posicao = p.Item.Posicao;
        item.CustoUnitario = p.CustoUnitario is { } custo ? (decimal)custo : null;
        item.Acabamentos = AcabamentosParaGravar(p.Acabamentos);
    }

    private static void Preencher(ItemDoPedido item, ItemPrecificado p)
    {
        item.Descricao = p.Item.Descricao;
        item.Quantidade = (decimal)p.Item.Quantidade;
        item.Unidade = p.Item.Unidade;
        item.PrecoUnitario = (decimal)p.Item.PrecoUnitario;
        item.Desconto = (decimal)p.Item.Desconto;
        item.Observacoes = p.Item.Observacoes;
        item.ProdutoId = p.ProdutoId;
        item.Largura = (decimal)p.Item.Largura;
        item.Altura = (decimal)p.Item.Altura;
        item.ModoDeCobranca = p.Item.ModoDeCobranca;
        item.MedidaMinima = (decimal)p.Item.MedidaMinima;
        item.Posicao = p.Item.Posicao;
        item.CustoUnitario = p.CustoUnitario is { } custo ? (decimal)custo : null;
        item.Acabamentos = AcabamentosParaGravar(p.Acabamentos);
    }

    public static double ValorLiquido(double valor, decimal desconto, string? tipo)
    {
        var abatimento = tipo == "percent" ? valor * (double)desconto / 100 : (double)desconto;
        return Math.Max(0, Math.Round(valor - abatimento, 2, MidpointRounding.AwayFromZero));
    }

    public async Task<decimal> ValorRecebidoDoPedidoAsync(int pedidoId, int empresaId, CancellationToken cancellationToken) =>
        await db.LancamentosFinanceiros.Where(lancamento => db.ContasAReceber.Any(conta => conta.Id == lancamento.ContaAReceberId && conta.PedidoId == pedidoId
                && conta.EmpresaId == empresaId && conta.CanceladaEm == null))
            .SumAsync(lancamento => (decimal?)lancamento.Valor, cancellationToken) ?? 0;

    public async Task<JsonArray> AlterarItensDoPedidoAsync(Pedido pedido, int empresaId, JsonArray? entrada, bool podeBaixarPreco, CancellationToken cancellationToken)
    {
        if (pedido.CanceladoEm is not null) throw new AppException("ERR_PEDIDO_CANCELADO", 409);
        if (entrada is null) throw new AppException("ERR_INVALID_ITEMS");
        var limpos = Limpar(entrada);
        if (limpos.Count == 0) throw new AppException("ERR_PEDIDO_SEM_ITENS");
        var anteriores = await db.ItensDePedido.Where(item => item.PedidoId == pedido.Id && item.EmpresaId == empresaId).ToListAsync(cancellationToken);
        var precificados = await PrecificarAsync(empresaId, limpos,
            anteriores.Select(item => new ItemAnterior(item.Id, item.ProdutoId, item.PrecoUnitario, item.CustoUnitario, item.Acabamentos)).ToList(), podeBaixarPreco, cancellationToken);
        var bruto = precificados.Sum(p => CalculoDeItem.Calcular(p.Item.Quantidade, p.Item.Largura, p.Item.Altura, p.Item.PrecoUnitario, p.Item.Desconto, p.Item.ModoDeCobranca,
            p.Item.MedidaMinima, p.CustoUnitario, CalculoDeItem.Json(AcabamentosParaGravar(p.Acabamentos))).Total);
        var liquido = ValorLiquido(bruto, pedido.Desconto, pedido.TipoDeDesconto);
        var recebido = (double)await ValorRecebidoDoPedidoAsync(pedido.Id, empresaId, cancellationToken);
        if (liquido + 0.005 < recebido)
            throw new AppException("ERR_PEDIDO_ABAIXO_DO_RECEBIDO", 409, new { recebido = Math.Round(recebido, 2, MidpointRounding.AwayFromZero), novoTotal = liquido });

        await using (var transacao = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            var mantidos = precificados.Select(item => item.Item.Id).OfType<int>().ToHashSet();
            db.ItensDePedido.RemoveRange(anteriores.Where(item => !mantidos.Contains(item.Id)));
            foreach (var precificado in precificados)
            {
                var existente = precificado.Item.Id is { } id ? anteriores.FirstOrDefault(item => item.Id == id) : null;
                if (precificado.Item.Id is not null && existente is null) continue;
                var item = existente ?? new ItemDoPedido { PedidoId = pedido.Id, EmpresaId = empresaId };
                Preencher(item, precificado);
                if (existente is null) db.ItensDePedido.Add(item);
            }
            var valor = (decimal)Math.Round(bruto, 2, MidpointRounding.AwayFromZero);
            pedido.Valor = valor;
            await db.SaveChangesAsync(cancellationToken);
            var dono = pedido.NegocioId ?? 0;
            await db.Negocios.Where(item => item.PedidoId == pedido.Id && item.EmpresaId == empresaId && item.Id != dono)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Valor, valor), cancellationToken);
            await transacao.CommitAsync(cancellationToken);
        }
        return await ItensDoPedidoJsonAsync(pedido.Id, empresaId, cancellationToken);
    }
}
