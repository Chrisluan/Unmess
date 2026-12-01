using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Contatos;
using Unmess.Application.Usuarios;
using Unmess.Domain.Crm;
using Unmess.Domain.Financeiro;

namespace Unmess.Application.Crm;

public sealed record SituacaoFinanceira(string Situacao, double Total, double Faturado, double Recebido);

public sealed class PedidoService(
    IUnmessDbContext db,
    IUsuarioAtual usuarioAtual,
    NegocioService negocios,
    ItensDoNegocioService itens,
    DocumentosDoCrm documentos,
    TimeProvider relogio)
{
    private static double Arredondar(double valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);

    public async Task<int?> NegocioDoPedidoAsync(int pedidoId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var pedido = await db.Pedidos.AsNoTracking().Where(item => item.Id == pedidoId && item.EmpresaId == empresaId)
            .Select(item => new { item.NegocioId }).FirstOrDefaultAsync(cancellationToken)
            ?? throw AppException.NotFound("ERR_PEDIDO_NAO_ENCONTRADO");
        return pedido.NegocioId;
    }

    public static JsonObject PedidoCompleto(Pedido p) => new()
    {
        ["id"] = p.Id,
        ["number"] = p.Numero,
        ["quoteNumber"] = p.NumeroDoOrcamento,
        ["dealId"] = p.NegocioId,
        ["rootDealId"] = p.RaizId,
        ["title"] = p.Titulo,
        ["customerId"] = p.ClienteId,
        ["contactId"] = p.ContatoId,
        ["responsibleUserId"] = p.ResponsavelId,
        ["value"] = p.Valor,
        ["discount"] = p.Desconto,
        ["discountType"] = p.TipoDeDesconto,
        ["paymentTermId"] = p.CondicaoDePagamentoId,
        ["installments"] = p.Parcelas,
        ["paymentCondition"] = p.CondicaoDePagamento,
        ["deliveryAt"] = SerializadorDoCrm.Data(p.EntregaEm),
        ["deliveryToArrange"] = p.EntregaACombinar,
        ["deliveryMode"] = p.ModoDeEntrega,
        ["carrier"] = p.Transportadora,
        ["notes"] = p.Observacoes,
        ["status"] = p.Situacao,
        ["approvedAt"] = SerializadorDoCrm.Data(p.AprovadoEm),
        ["canceledAt"] = SerializadorDoCrm.Data(p.CanceladoEm),
        ["canceledReason"] = p.MotivoDoCancelamento,
        ["createdAt"] = SerializadorDoCrm.Data(p.CriadoEm),
        ["updatedAt"] = SerializadorDoCrm.Data(p.AtualizadoEm),
        ["companyId"] = p.EmpresaId
    };

    private static JsonObject Condicao(CondicaoDePagamento c) => new()
    {
        ["id"] = c.Id,
        ["name"] = c.Nome,
        ["dayOffsets"] = SerializadorDoCrm.JsonOuVazio(c.Prazos, new JsonArray()),
        ["percentages"] = string.IsNullOrWhiteSpace(c.Percentuais) ? null : SerializadorDoCrm.JsonOuVazio(c.Percentuais, new JsonArray()),
        ["active"] = c.Ativa,
        ["companyId"] = c.EmpresaId,
        ["createdAt"] = SerializadorDoCrm.Data(c.CriadoEm),
        ["updatedAt"] = SerializadorDoCrm.Data(c.AtualizadoEm)
    };

    private async Task<double> FaturadoAsync(int pedidoId, int empresaId, CancellationToken cancellationToken) =>
        (double)(await db.ContasAReceber.Where(item => item.PedidoId == pedidoId && item.EmpresaId == empresaId && item.CanceladaEm == null)
            .SumAsync(item => (decimal?)item.Valor, cancellationToken) ?? 0);

    public async Task<SituacaoFinanceira> SituacaoAsync(Pedido pedido, int empresaId, CancellationToken cancellationToken)
    {
        var total = ItensDoNegocioService.ValorLiquido((double)pedido.Valor, pedido.Desconto, pedido.TipoDeDesconto);
        var faturado = await FaturadoAsync(pedido.Id, empresaId, cancellationToken);
        var recebido = (double)await itens.ValorRecebidoDoPedidoAsync(pedido.Id, empresaId, cancellationToken);
        var situacao = pedido.CanceladoEm is not null ? "cancelado"
            : recebido + 0.005 >= total && total > 0 ? "pago"
            : recebido > 0.005 ? "parcial"
            : faturado > 0.005 ? "cobrado"
            : "a_cobrar";
        return new SituacaoFinanceira(situacao, total, Arredondar(faturado), Arredondar(recebido));
    }

    private static JsonObject Financeiro(SituacaoFinanceira s) => new()
    {
        ["situacao"] = s.Situacao, ["total"] = s.Total, ["faturado"] = s.Faturado, ["recebido"] = s.Recebido
    };

    public async Task<JsonNode?> MostrarAsync(int pedidoId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var pedido = await db.Pedidos.AsNoTracking().FirstOrDefaultAsync(item => item.Id == pedidoId && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_PEDIDO_NAO_ENCONTRADO");
        var json = PedidoCompleto(pedido);
        var cliente = pedido.ClienteId is { } c ? await db.Clientes.AsNoTracking().FirstOrDefaultAsync(item => item.Id == c, cancellationToken) : null;
        var contato = pedido.ContatoId is { } ct ? await db.Contatos.AsNoTracking().FirstOrDefaultAsync(item => item.Id == ct, cancellationToken) : null;
        var condicao = pedido.CondicaoDePagamentoId is { } pt ? await db.CondicoesDePagamento.AsNoTracking().FirstOrDefaultAsync(item => item.Id == pt, cancellationToken) : null;
        json["customer"] = cliente is null ? null : SerializadorDoCrm.Cliente(cliente);
        json["contact"] = contato is null ? null : JsonSerializer.SerializeToNode(ContatoResposta.De(contato));
        json["paymentTerm"] = condicao is null ? null : Condicao(condicao);
        var lista = await db.ItensDePedido.AsNoTracking().Where(item => item.PedidoId == pedido.Id && item.EmpresaId == empresaId)
            .OrderBy(item => item.Posicao).ThenBy(item => item.Id).ToListAsync(cancellationToken);
        return await negocios.ResponderAsync(new JsonObject
        {
            ["pedido"] = json,
            ["items"] = new JsonArray(lista.Select(item => (JsonNode)SerializadorDoCrm.ItemDePedido(item)).ToArray()),
            ["financeiro"] = Financeiro(await SituacaoAsync(pedido, empresaId, cancellationToken))
        }, cancellationToken);
    }

    public async Task<JsonNode?> GerarAsync(int negocioId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var usuarioId = usuarioAtual.Exigir().Id;
        var negocio = await db.Negocios.AsNoTracking().FirstOrDefaultAsync(item => item.Id == negocioId && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_NO_DEAL_FOUND");
        var quadro = await db.Quadros.AsNoTracking().FirstOrDefaultAsync(item => item.Id == negocio.QuadroId && item.EmpresaId == empresaId, cancellationToken);
        if (quadro is not { EhFunilDeVendas: true }) throw new AppException("ERR_PEDIDO_FORA_DO_FUNIL");
        var final = await db.EtapasDoFunil.AsNoTracking().Where(item => item.QuadroId == quadro.Id && item.EmpresaId == empresaId && item.EhFinal && item.Ativa)
            .OrderByDescending(item => item.EhGanho).ThenBy(item => item.Ordem).FirstOrDefaultAsync(cancellationToken);

        JsonObject? avancado = null;
        if (final is not null && negocio.Situacao == "open")
        {
            var movido = await negocios.MoverSemConferirAsync(negocio.Id, final.Id, null, string.Empty, true, empresaId, usuarioId, cancellationToken);
            avancado = movido["advancedTo"] as JsonObject;
        }
        else
        {
            await negocios.GerarPedidoAsync(negocio.Id, empresaId, usuarioId, false, cancellationToken);
        }
        var atualizado = await negocios.MostrarJsonAsync(negocio.Id, empresaId, cancellationToken);
        await negocios.EmitirAsync(empresaId, new JsonObject { ["action"] = "update", ["deal"] = atualizado.DeepClone() }, cancellationToken);
        if (avancado is not null) await negocios.EmitirAsync(empresaId, new JsonObject { ["action"] = "create", ["deal"] = avancado.DeepClone() }, cancellationToken);
        return await negocios.ResponderAsync(new JsonObject
        {
            ["deal"] = atualizado,
            ["advancedTo"] = avancado?.DeepClone(),
            ["pedido"] = atualizado["pedido"]?.DeepClone()
        }, cancellationToken);
    }

    public async Task<JsonObject> CancelarAsync(int pedidoId, JsonObject? corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var pedido = await db.Pedidos.FirstOrDefaultAsync(item => item.Id == pedidoId && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_PEDIDO_NAO_ENCONTRADO");
        if (pedido.CanceladoEm is not null) throw new AppException("ERR_PEDIDO_CANCELADO", 409);
        var recebido = (double)await itens.ValorRecebidoDoPedidoAsync(pedido.Id, empresaId, cancellationToken);
        if (recebido > 0.005) throw new AppException("ERR_PEDIDO_COM_RECEBIMENTO", 409, new { recebido = Arredondar(recebido) });

        var informado = corpo is null ? null : NegocioService.Texto(corpo, "motivo");
        var texto = (informado ?? string.Empty).Trim();
        var razao = texto.Length > 250 ? texto[..250] : texto;
        var motivo = razao.Length == 0 ? null : razao;
        var agora = relogio.GetUtcNow();
        var descricao = $"Pedido nº {pedido.Numero} cancelado{(motivo is null ? "" : $": {motivo}")}";
        await using (var transacao = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            await db.ContasAReceber.Where(item => item.PedidoId == pedido.Id && item.EmpresaId == empresaId && item.CanceladaEm == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.CanceladaEm, agora)
                    .SetProperty(item => item.MotivoDoCancelamento, $"Pedido nº {pedido.Numero} cancelado"), cancellationToken);
            pedido.CanceladoEm = agora;
            pedido.MotivoDoCancelamento = motivo;
            pedido.Situacao = "canceled";
            var dono = pedido.NegocioId ?? 0;
            var cards = await db.Negocios.Where(item => item.PedidoId == pedido.Id && item.EmpresaId == empresaId && item.Id != dono && item.Situacao == "open").ToListAsync(cancellationToken);
            foreach (var card in cards)
            {
                card.Situacao = "lost";
                card.EncerradoEm = agora;
                card.MotivoDaPerda = descricao;
            }
            if (pedido.NegocioId is { } negocioId && negocioId != 0)
            {
                db.AtividadesDeNegocio.Add(new AtividadeDoNegocio { Tipo = "order_canceled", Corpo = descricao, NegocioId = negocioId, UsuarioId = usuarioAtual.Exigir().Id, EmpresaId = empresaId });
            }
            await db.SaveChangesAsync(cancellationToken);
            await transacao.CommitAsync(cancellationToken);
        }

        var afetados = await db.Negocios.AsNoTracking().Where(item => item.PedidoId == pedido.Id && item.EmpresaId == empresaId).Select(item => item.Id).ToListAsync(cancellationToken);
        foreach (var id in afetados)
        {
            await negocios.EmitirAsync(empresaId, new JsonObject { ["action"] = "update", ["deal"] = await negocios.MostrarJsonAsync(id, empresaId, cancellationToken) }, cancellationToken);
        }
        return new JsonObject { ["pedido"] = PedidoCompleto(pedido) };
    }

    public async Task<string> PropostaAsync(int negocioId, CancellationToken cancellationToken)
    {
        var acesso = await negocios.AcessoAsync(cancellationToken);
        return await documentos.PropostaAsync(negocioId, usuarioAtual.EmpresaIdObrigatoria(), acesso.Permissoes.Contains("crm:viewValues"), cancellationToken);
    }

    public async Task<string> OrdemDeProducaoAsync(int pedidoId, bool pedirValores, CancellationToken cancellationToken)
    {
        var acesso = await negocios.AcessoAsync(cancellationToken);
        return await documentos.OrdemDeProducaoAsync(pedidoId, usuarioAtual.EmpresaIdObrigatoria(), pedirValores && acesso.Permissoes.Contains("crm:viewValues"), cancellationToken);
    }

    public async Task<string> DocumentoDoCardAsync(int negocioId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var negocio = await db.Negocios.AsNoTracking().FirstOrDefaultAsync(item => item.Id == negocioId && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_NO_DEAL_FOUND");
        var mostrarValores = (await negocios.AcessoAsync(cancellationToken)).Permissoes.Contains("crm:viewValues");
        if (await negocios.PedidoAtivoAsync(negocio.PedidoId, empresaId, cancellationToken) is { } pedido)
            return await documentos.OrdemDeProducaoAsync(pedido.Id, empresaId, false, cancellationToken);
        if (await db.Quadros.AnyAsync(item => item.Id == negocio.QuadroId && item.EhFunilDeVendas, cancellationToken))
            return await documentos.PropostaAsync(negocio.Id, empresaId, mostrarValores, cancellationToken);
        return await documentos.OrdemDeServicoAsync(negocio.Id, empresaId, mostrarValores, cancellationToken);
    }

    public async Task<JsonNode?> TrilhaAsync(int? negocioId, int? pedidoId, int? ticketId, int? clienteInformado, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var raizes = new List<int>();
        var clienteId = clienteInformado;
        int? contatoId = null;
        if (negocioId is { } nid)
        {
            var negocio = await db.Negocios.AsNoTracking().FirstOrDefaultAsync(item => item.Id == nid && item.EmpresaId == empresaId, cancellationToken)
                ?? throw AppException.NotFound("ERR_NO_DEAL_FOUND");
            raizes = [negocio.RaizId is { } r && r != 0 ? r : negocio.Id];
            clienteId ??= NaoZero(negocio.ClienteId);
            contatoId = NaoZero(negocio.ContatoId);
        }
        else if (pedidoId is { } pid)
        {
            var pedido = await db.Pedidos.AsNoTracking().FirstOrDefaultAsync(item => item.Id == pid && item.EmpresaId == empresaId, cancellationToken)
                ?? throw AppException.NotFound("ERR_PEDIDO_NAO_ENCONTRADO");
            raizes = new[] { NaoZero(pedido.RaizId) ?? NaoZero(pedido.NegocioId) }.OfType<int>().ToList();
            clienteId ??= NaoZero(pedido.ClienteId);
            contatoId = NaoZero(pedido.ContatoId);
        }
        else if (ticketId is { } tid)
        {
            var ticket = await db.Tickets.AsNoTracking().FirstOrDefaultAsync(item => item.Id == tid && item.EmpresaId == empresaId, cancellationToken)
                ?? throw AppException.NotFound("ERR_NO_TICKET_FOUND");
            contatoId = ticket.ContatoId;
            var vinculados = await db.NegociosTickets.AsNoTracking().Where(item => item.TicketId == tid).Select(item => item.NegocioId).ToListAsync(cancellationToken);
            var cards = vinculados.Count == 0 ? [] : await db.Negocios.AsNoTracking().Where(item => vinculados.Contains(item.Id) && item.EmpresaId == empresaId)
                .OrderBy(item => item.Id).Select(item => new { item.Id, item.RaizId, item.ClienteId }).ToListAsync(cancellationToken);
            raizes = cards.Select(card => NaoZero(card.RaizId) ?? card.Id).Distinct().ToList();
            clienteId ??= cards.Select(card => NaoZero(card.ClienteId)).FirstOrDefault(id => id is not null);
        }

        var cliente = clienteId is { } cid
            ? await db.Clientes.AsNoTracking().FirstOrDefaultAsync(item => item.Id == cid && item.EmpresaId == empresaId, cancellationToken)
            : contatoId is { } doContato
                ? await db.Clientes.AsNoTracking().FirstOrDefaultAsync(item => item.ContatoId == doContato && item.EmpresaId == empresaId, cancellationToken)
                : null;
        contatoId ??= NaoZero(cliente?.ContatoId);
        if (clienteInformado is { } filtro)
        {
            raizes = (await db.Negocios.AsNoTracking().Where(item => item.EmpresaId == empresaId && item.ClienteId == filtro).OrderBy(item => item.Id)
                .Select(item => new { item.Id, item.RaizId }).ToListAsync(cancellationToken)).Select(card => NaoZero(card.RaizId) ?? card.Id).Distinct().ToList();
        }
        var contato = contatoId is { } ctid ? await db.Contatos.AsNoTracking().FirstOrDefaultAsync(item => item.Id == ctid && item.EmpresaId == empresaId, cancellationToken) : null;

        var orcamentos = raizes.Count == 0 ? [] : await db.Negocios.AsNoTracking().Where(item => raizes.Contains(item.Id) && item.EmpresaId == empresaId)
            .OrderByDescending(item => item.CriadoEm).ToListAsync(cancellationToken);
        var pedidos = raizes.Count == 0 ? [] : await db.Pedidos.AsNoTracking()
            .Where(item => item.EmpresaId == empresaId && ((item.RaizId != null && raizes.Contains(item.RaizId.Value)) || (item.NegocioId != null && raizes.Contains(item.NegocioId.Value))))
            .OrderByDescending(item => item.CriadoEm).ToListAsync(cancellationToken);
        var idsDePedido = pedidos.Select(item => item.Id).ToList();
        var producao = idsDePedido.Count == 0 ? [] : await db.Negocios.AsNoTracking()
            .Where(item => item.EmpresaId == empresaId && item.PedidoId != null && idsDePedido.Contains(item.PedidoId.Value) && !raizes.Contains(item.Id))
            .OrderByDescending(item => item.CriadoEm).ToListAsync(cancellationToken);
        var conversas = contatoId is { } conversaDe ? await db.Tickets.AsNoTracking().Where(item => item.EmpresaId == empresaId && item.ContatoId == conversaDe)
            .OrderByDescending(item => item.AtualizadoEm).Take(10).ToListAsync(cancellationToken) : [];
        var cobrancas = idsDePedido.Count == 0 && raizes.Count == 0 ? [] : await db.ContasAReceber.AsNoTracking()
            .Where(item => item.EmpresaId == empresaId && ((item.PedidoId != null && idsDePedido.Contains(item.PedidoId.Value)) || (item.NegocioId != null && raizes.Contains(item.NegocioId.Value))))
            .OrderBy(item => item.Vencimento).ToListAsync(cancellationToken);
        var idsDeCobranca = cobrancas.Select(item => item.Id).ToList();
        var pagos = (await db.LancamentosFinanceiros.AsNoTracking().Where(item => item.ContaAReceberId != null && idsDeCobranca.Contains(item.ContaAReceberId.Value))
            .Select(item => new { item.ContaAReceberId, item.Valor }).ToListAsync(cancellationToken))
            .GroupBy(item => item.ContaAReceberId!.Value).ToDictionary(grupo => grupo.Key, grupo => grupo.Sum(item => (double)item.Valor));

        var idsDeQuadro = orcamentos.Concat(producao).Select(item => item.QuadroId).OfType<int>().Distinct().ToList();
        var idsDeEtapa = orcamentos.Concat(producao).Select(item => item.EtapaId).OfType<int>().Distinct().ToList();
        var quadros = await db.Quadros.AsNoTracking().Where(item => idsDeQuadro.Contains(item.Id)).ToDictionaryAsync(item => item.Id, item => item.Nome, cancellationToken);
        var etapas = await db.EtapasDoFunil.AsNoTracking().Where(item => idsDeEtapa.Contains(item.Id)).ToDictionaryAsync(item => item.Id, item => item.Nome, cancellationToken);
        string? Nome(Dictionary<int, string> mapa, int? id) => id is { } i && mapa.TryGetValue(i, out var nome) && nome.Length > 0 ? nome : null;

        var listaDePedidos = new JsonArray();
        foreach (var pedido in pedidos)
        {
            var financeiro = await SituacaoAsync(pedido, empresaId, cancellationToken);
            var card = producao.FirstOrDefault(item => item.PedidoId == pedido.Id && item.Situacao == "open") ?? producao.FirstOrDefault(item => item.PedidoId == pedido.Id);
            listaDePedidos.Add(new JsonObject
            {
                ["id"] = pedido.Id,
                ["number"] = pedido.Numero,
                ["quoteNumber"] = pedido.NumeroDoOrcamento,
                ["dealId"] = pedido.NegocioId,
                ["title"] = pedido.Titulo,
                ["total"] = financeiro.Total,
                ["faturado"] = financeiro.Faturado,
                ["recebido"] = financeiro.Recebido,
                ["situacao"] = financeiro.Situacao,
                ["canceledAt"] = SerializadorDoCrm.Data(pedido.CanceladoEm),
                ["producao"] = card is null ? null : new JsonObject { ["dealId"] = card.Id, ["quadro"] = Nome(quadros, card.QuadroId), ["etapa"] = Nome(etapas, card.EtapaId) }
            });
        }

        return await negocios.ResponderAsync(new JsonObject
        {
            ["contato"] = contato is null ? null : new JsonObject { ["id"] = contato.Id, ["name"] = contato.Nome, ["number"] = contato.Numero },
            ["cliente"] = cliente is null ? null : new JsonObject
            {
                ["id"] = cliente.Id,
                ["name"] = string.IsNullOrEmpty(cliente.NomeFantasia) ? cliente.Nome : cliente.NomeFantasia,
                ["document"] = cliente.Documento,
                ["status"] = cliente.Situacao
            },
            ["conversas"] = new JsonArray(conversas.Select(ticket => (JsonNode)new JsonObject
            {
                ["id"] = ticket.Id, ["status"] = ticket.Situacao, ["updatedAt"] = SerializadorDoCrm.Data(ticket.AtualizadoEm)
            }).ToArray()),
            ["orcamentos"] = new JsonArray(orcamentos.Select(o => (JsonNode)new JsonObject
            {
                ["id"] = o.Id,
                ["number"] = NaoZero(o.NumeroDoOrcamento),
                ["title"] = o.Titulo,
                ["value"] = ItensDoNegocioService.ValorLiquido((double)o.Valor, o.Desconto, o.TipoDeDesconto),
                ["status"] = o.Situacao,
                ["wonAt"] = SerializadorDoCrm.Data(o.GanhoEm),
                ["validUntil"] = SerializadorDoCrm.Data(o.ValidoAte),
                ["etapa"] = Nome(etapas, o.EtapaId),
                ["quadro"] = Nome(quadros, o.QuadroId),
                ["orderId"] = NaoZero(o.PedidoId)
            }).ToArray()),
            ["pedidos"] = listaDePedidos,
            ["cobrancas"] = new JsonArray(cobrancas.Select(r =>
            {
                var pago = pagos.GetValueOrDefault(r.Id);
                var situacao = r.CanceladaEm is not null ? "canceled" : pago >= (double)r.Valor - 0.005 ? "paid" : pago > 0 ? "partial" : "open";
                return (JsonNode)new JsonObject
                {
                    ["id"] = r.Id,
                    ["orderId"] = r.PedidoId,
                    ["installment"] = r.Parcela,
                    ["installments"] = r.Parcelas,
                    ["dueDate"] = r.Vencimento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["amount"] = r.Valor,
                    ["paidAmount"] = pago,
                    ["status"] = situacao
                };
            }).ToArray())
        }, cancellationToken);
    }

    private static int? NaoZero(int? valor) => valor is 0 ? null : valor;
}
