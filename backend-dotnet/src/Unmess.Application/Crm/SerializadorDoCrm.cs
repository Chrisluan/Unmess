using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Unmess.Domain.Clientes;
using Unmess.Domain.Contatos;
using Unmess.Domain.Crm;
using Unmess.Domain.Tickets;
using Unmess.Domain.Usuarios;

namespace Unmess.Application.Crm;

public static class SerializadorDoCrm
{
    public static JsonNode? Data(DateTimeOffset? valor) =>
        valor is { } data ? JsonValue.Create(data.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)) : null;

    public static JsonNode? Numero(decimal? valor) => valor is { } numero ? JsonValue.Create(numero) : null;

    public static JsonNode JsonOuVazio(string? texto, JsonNode vazio)
    {
        if (string.IsNullOrWhiteSpace(texto)) return vazio;
        try
        {
            return JsonNode.Parse(texto) ?? vazio;
        }
        catch (JsonException)
        {
            return vazio;
        }
    }

    public static JsonObject Negocio(Negocio n) => new()
    {
        ["id"] = n.Id,
        ["title"] = n.Titulo,
        ["value"] = n.Valor,
        ["expectedCloseAt"] = Data(n.PrevisaoDeFechamento),
        ["status"] = n.Situacao,
        ["lostReason"] = n.MotivoDaPerda,
        ["closedAt"] = Data(n.EncerradoEm),
        ["order"] = n.Ordem,
        ["notes"] = n.Observacoes,
        ["stageId"] = n.EtapaId,
        ["customerId"] = n.ClienteId,
        ["contactId"] = n.ContatoId,
        ["responsibleUserId"] = n.ResponsavelId,
        ["companyId"] = n.EmpresaId,
        ["createdAt"] = Data(n.CriadoEm),
        ["updatedAt"] = Data(n.AtualizadoEm),
        ["boardId"] = n.QuadroId,
        ["rootDealId"] = n.RaizId,
        ["previousDealId"] = n.AnteriorId,
        ["archivedAt"] = Data(n.ArquivadoEm),
        ["deliveryAt"] = Data(n.EntregaEm),
        ["deliveryToArrange"] = n.EntregaACombinar,
        ["deliveryMode"] = n.ModoDeEntrega,
        ["carrier"] = n.Transportadora,
        ["paymentCondition"] = n.CondicaoDePagamento,
        ["installments"] = n.Parcelas,
        ["discount"] = n.Desconto,
        ["discountType"] = n.TipoDeDesconto,
        ["origin"] = n.Origem,
        ["quoteNumber"] = n.NumeroDoOrcamento,
        ["priority"] = n.Prioridade,
        ["serviceStatus"] = n.SituacaoDoServico,
        ["lastInteractionAt"] = Data(n.UltimaInteracaoEm),
        ["nextFollowUpAt"] = Data(n.ProximoRetornoEm),
        ["lossReasonId"] = n.MotivoDaPerdaId,
        ["reopenedAt"] = Data(n.ReabertoEm),
        ["wonAt"] = Data(n.GanhoEm),
        ["paymentTermId"] = n.CondicaoDePagamentoId,
        ["orderNumber"] = n.NumeroDoPedido,
        ["orderId"] = n.PedidoId,
        ["validUntil"] = Data(n.ValidoAte)
    };

    public static JsonObject Item(ItemDoNegocio i) => new()
    {
        ["id"] = i.Id,
        ["dealId"] = i.NegocioId,
        ["description"] = i.Descricao,
        ["quantity"] = i.Quantidade,
        ["unit"] = i.Unidade,
        ["unitPrice"] = i.PrecoUnitario,
        ["discount"] = i.Desconto,
        ["width"] = i.Largura,
        ["height"] = i.Altura,
        ["pricingMode"] = i.ModoDeCobranca,
        ["minMeasure"] = i.MedidaMinima,
        ["notes"] = i.Observacoes,
        ["position"] = i.Posicao,
        ["unitCost"] = Numero(i.CustoUnitario),
        ["finishes"] = JsonOuVazio(i.Acabamentos, new JsonArray()),
        ["companyId"] = i.EmpresaId,
        ["productId"] = i.ProdutoId,
        ["createdAt"] = Data(i.CriadoEm),
        ["updatedAt"] = Data(i.AtualizadoEm)
    };

    public static JsonObject ItemDePedido(ItemDoPedido i) => new()
    {
        ["id"] = i.Id,
        ["description"] = i.Descricao,
        ["quantity"] = i.Quantidade,
        ["unit"] = i.Unidade,
        ["unitPrice"] = i.PrecoUnitario,
        ["discount"] = i.Desconto,
        ["width"] = i.Largura,
        ["height"] = i.Altura,
        ["pricingMode"] = i.ModoDeCobranca,
        ["minMeasure"] = i.MedidaMinima,
        ["notes"] = i.Observacoes,
        ["position"] = i.Posicao,
        ["unitCost"] = Numero(i.CustoUnitario),
        ["finishes"] = JsonOuVazio(i.Acabamentos, new JsonArray()),
        ["orderId"] = i.PedidoId,
        ["productId"] = i.ProdutoId,
        ["companyId"] = i.EmpresaId,
        ["createdAt"] = Data(i.CriadoEm),
        ["updatedAt"] = Data(i.AtualizadoEm)
    };

    public static JsonObject Atividade(AtividadeDoNegocio a, Usuario? usuario) => new()
    {
        ["id"] = a.Id,
        ["type"] = a.Tipo,
        ["body"] = a.Corpo,
        ["dueAt"] = Data(a.VenceEm),
        ["doneAt"] = Data(a.FeitaEm),
        ["taskKind"] = a.TipoDeTarefa,
        ["dealId"] = a.NegocioId,
        ["userId"] = a.UsuarioId,
        ["companyId"] = a.EmpresaId,
        ["createdAt"] = Data(a.CriadoEm),
        ["updatedAt"] = Data(a.AtualizadoEm),
        ["user"] = usuario is null ? null : Pessoa(usuario)
    };

    public static JsonObject AnexoResumido(AnexoDoNegocio a) => new()
    {
        ["id"] = a.Id,
        ["fileName"] = Arquivo(a.NomeDoArquivo),
        ["mimetype"] = a.TipoDeConteudo,
        ["name"] = a.Nome
    };

    public static JsonObject Anexo(AnexoDoNegocio a) => new()
    {
        ["id"] = a.Id,
        ["dealId"] = a.NegocioId,
        ["name"] = a.Nome,
        ["fileName"] = Arquivo(a.NomeDoArquivo),
        ["mimetype"] = a.TipoDeConteudo,
        ["size"] = a.Tamanho,
        ["isPreview"] = a.Capa,
        ["sourceMessageId"] = a.MensagemDeOrigemId,
        ["uploadedByUserId"] = a.EnviadoPorId,
        ["companyId"] = a.EmpresaId,
        ["createdAt"] = Data(a.CriadoEm),
        ["updatedAt"] = Data(a.AtualizadoEm)
    };

    public static string? Arquivo(string? nome) => string.IsNullOrEmpty(nome) ? null : $"/public/{nome}";

    public static JsonObject Pessoa(Usuario u) => new() { ["id"] = u.Id, ["name"] = u.Nome };

    public static JsonObject Cliente(Cliente c) => new()
    {
        ["id"] = c.Id,
        ["name"] = c.Nome,
        ["tradeName"] = c.NomeFantasia,
        ["personType"] = c.TipoDePessoa,
        ["document"] = c.Documento,
        ["stateRegistration"] = c.InscricaoEstadual,
        ["email"] = c.Email,
        ["phone"] = c.Telefone,
        ["whatsapp"] = c.Whatsapp,
        ["zipCode"] = c.Cep,
        ["street"] = c.Logradouro,
        ["addressNumber"] = c.Numero,
        ["complement"] = c.Complemento,
        ["neighborhood"] = c.Bairro,
        ["city"] = c.Cidade,
        ["state"] = c.Estado,
        ["segment"] = c.Segmento,
        ["origin"] = c.Origem,
        ["status"] = c.Situacao,
        ["notes"] = c.Observacoes,
        ["gatewayIds"] = JsonOuVazio(c.IdsNoGateway, new JsonObject()),
        ["createdAt"] = Data(c.CriadoEm),
        ["updatedAt"] = Data(c.AtualizadoEm),
        ["contactId"] = c.ContatoId,
        ["responsibleUserId"] = c.ResponsavelId,
        ["companyId"] = c.EmpresaId
    };

    public static JsonObject Contato(Contato c, bool comFoto) => comFoto
        ? new JsonObject { ["id"] = c.Id, ["name"] = c.Nome, ["number"] = c.Numero, ["profilePicUrl"] = c.FotoDePerfil }
        : new JsonObject { ["id"] = c.Id, ["name"] = c.Nome, ["number"] = c.Numero };

    public static JsonObject TicketDoNegocio(Ticket t) => new()
    {
        ["id"] = t.Id,
        ["status"] = t.Situacao,
        ["protocol"] = t.Protocolo,
        ["lastMessage"] = t.UltimaMensagem,
        ["updatedAt"] = Data(t.AtualizadoEm),
        ["contact"] = t.Contato is null ? null : new JsonObject { ["id"] = t.Contato.Id, ["name"] = t.Contato.Nome, ["number"] = t.Contato.Numero },
        ["user"] = t.Usuario is null ? null : Pessoa(t.Usuario)
    };

    public static JsonObject Subconjunto(JsonObject origem, params string[] campos)
    {
        var saida = new JsonObject();
        foreach (var campo in campos)
        {
            saida[campo] = origem[campo]?.DeepClone();
        }
        return saida;
    }

    public static JsonObject Etapa(EtapaDoFunil e) => JsonSerializer.SerializeToNode(EtapaResposta.De(e))!.AsObject();

    public static JsonObject Quadro(Quadro q) => new()
    {
        ["id"] = q.Id,
        ["name"] = q.Nome,
        ["color"] = q.Cor,
        ["order"] = q.Ordem,
        ["isSalesFunnel"] = q.EhFunilDeVendas
    };

    public static JsonObject Pedido(Pedido p) => new()
    {
        ["id"] = p.Id,
        ["number"] = p.Numero,
        ["quoteNumber"] = p.NumeroDoOrcamento,
        ["status"] = p.Situacao,
        ["dealId"] = p.NegocioId,
        ["approvedAt"] = Data(p.AprovadoEm),
        ["canceledAt"] = Data(p.CanceladoEm)
    };
}

public static class SigiloDeValores
{
    public static readonly HashSet<string> CamposDeValor =
    [
        "value", "discount", "total", "subtotal", "unitPrice", "installmentValue", "faturado", "recebido", "restante", "amount", "paidAmount",
        "totalValue", "paidValue", "pipelineValue", "inProgressValue", "billedValue", "valorTotal", "valorPonderado", "valorGanho", "ticketMedio"
    ];

    public static readonly HashSet<string> CamposDeCusto = ["cost", "minCost", "unitCost", "custo", "margem", "margin", "wastePercent"];

    public static JsonNode? Mascarar(JsonNode? valor, HashSet<string> campos)
    {
        switch (valor)
        {
            case JsonArray lista:
                return new JsonArray(lista.Select(item => Mascarar(item, campos)).ToArray());
            case JsonObject objeto:
            {
                var saida = new JsonObject();
                foreach (var (chave, filho) in objeto)
                {
                    saida[chave] = campos.Contains(chave) ? null : Mascarar(filho, campos);
                }
                return saida;
            }
            default:
                return valor?.DeepClone();
        }
    }

    public static JsonNode? Aplicar(JsonNode? valor, bool podeVerValores, bool podeVerCustos)
    {
        var saida = podeVerCustos ? valor : Mascarar(valor, CamposDeCusto);
        return podeVerValores ? saida : Mascarar(saida, CamposDeValor);
    }
}
