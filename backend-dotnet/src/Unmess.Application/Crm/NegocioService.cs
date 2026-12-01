using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Configuracoes;
using Unmess.Application.Permissoes;
using Unmess.Application.Usuarios;
using Unmess.Domain.Crm;

namespace Unmess.Application.Crm;

public interface ISequenciador
{
    Task<int> ProximoAsync(int empresaId, string tipo, CancellationToken cancellationToken);
}

public sealed record FiltrosDeNegocios
{
    public string? SearchParam { get; init; }
    public string? ResponsibleUserId { get; init; }
    public string? CustomerId { get; init; }
    public string? IncludeClosed { get; init; }
    public string? BoardId { get; init; }
}

public sealed class NegocioService(
    IUnmessDbContext db,
    IUsuarioAtual usuarioAtual,
    ResolvedorDePermissoes permissoes,
    LeitorDeConfiguracoes configuracoes,
    ISequenciador sequenciador,
    IRealtimePublisher realtime,
    TimeProvider relogio)
{
    public static readonly IReadOnlyList<(string Id, string Rotulo)> MotivosDePerda =
    [
        ("preco", "Preço acima do orçamento do cliente"),
        ("prazo", "Prazo de entrega não atendia"),
        ("concorrencia", "Fechou com concorrente"),
        ("sem_retorno", "Cliente parou de responder"),
        ("desistiu", "Cliente desistiu do projeto"),
        ("fora_escopo", "Fora do que atendemos"),
        ("duplicado", "Pedido duplicado ou engano"),
        ("outro", "Outro motivo")
    ];

    public const string ForaDoQuadro = "Este quadro não está no seu acesso. Peça a quem administra o sistema para incluí-lo.";
    public const string DeOutraPessoa = "Esta oportunidade é de outra pessoa. Peça a quem administra o sistema acesso a todas as oportunidades, ou ao responsável que a repasse.";

    private DateTimeOffset Agora => relogio.GetUtcNow();

    public async Task<AcessoResolvido> AcessoAsync(CancellationToken cancellationToken) =>
        await permissoes.ResolverAsync(usuarioAtual.Exigir().Id, cancellationToken);

    public async Task<JsonNode?> ResponderAsync(JsonNode? corpo, CancellationToken cancellationToken)
    {
        var acesso = await AcessoAsync(cancellationToken);
        return SigiloDeValores.Aplicar(corpo, acesso.Permissoes.Contains("crm:viewValues"), acesso.Permissoes.Contains("products:viewCost"));
    }

    public async Task EmitirAsync(int empresaId, JsonObject payload, CancellationToken cancellationToken)
    {
        var semCusto = SigiloDeValores.Mascarar(payload, SigiloDeValores.CamposDeCusto);
        await realtime.ToGroupAsync(RealtimeRooms.ComValores(empresaId), "deal", semCusto!, cancellationToken);
        await realtime.ToGroupAsync(RealtimeRooms.SemValores(empresaId), "deal", SigiloDeValores.Mascarar(semCusto, SigiloDeValores.CamposDeValor)!, cancellationToken);
    }

    public async Task ExigirNoEscopoAsync(int negocioId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var negocio = await db.Negocios.AsNoTracking().Where(item => item.Id == negocioId && item.EmpresaId == empresaId)
            .Select(item => new { item.QuadroId, item.ResponsavelId }).FirstOrDefaultAsync(cancellationToken);
        if (negocio is null)
        {
            return;
        }
        var acesso = await AcessoAsync(cancellationToken);
        if (acesso.Escopos.GetValueOrDefault("board") is not { } escopo || !escopo.Alcanca(negocio.QuadroId))
        {
            throw AppException.Forbidden(ForaDoQuadro);
        }
        if (negocio.ResponsavelId is { } responsavel && responsavel != usuarioAtual.Exigir().Id && !acesso.Permissoes.Contains("crm:viewAll"))
        {
            throw AppException.Forbidden(DeOutraPessoa);
        }
    }

    private async Task<string?> ResponsavelDoFiltroAsync(string? informado, CancellationToken cancellationToken) =>
        (await AcessoAsync(cancellationToken)).Permissoes.Contains("crm:viewAll") ? informado : usuarioAtual.Exigir().Id.ToString(CultureInfo.InvariantCulture);

    private async Task<IQueryable<Negocio>> NoEscopoAsync(IQueryable<Negocio> consulta, string? quadroId, CancellationToken cancellationToken)
    {
        var escopo = (await AcessoAsync(cancellationToken)).Escopos.GetValueOrDefault("board") ?? EscopoResolvido.Nenhum;
        if (!string.IsNullOrEmpty(quadroId))
        {
            var id = int.TryParse(quadroId, out var numero) ? numero : -1;
            return escopo.Alcanca(id) ? consulta.Where(item => item.QuadroId == id) : consulta.Where(_ => false);
        }
        if (escopo.SemRestricao) return consulta;
        var negados = escopo.Negados.ToList();
        var ids = escopo.Ids.ToList();
        return escopo.Irrestrito
            ? consulta.Where(item => item.QuadroId == null || !negados.Contains(item.QuadroId.Value))
            : consulta.Where(item => item.QuadroId == null || ids.Contains(item.QuadroId.Value));
    }

    public async Task<JsonNode?> ListarAsync(FiltrosDeNegocios filtros, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var consulta = db.Negocios.AsNoTracking().Where(item => item.EmpresaId == empresaId);
        if (filtros.IncludeClosed != "true") consulta = consulta.Where(item => item.Situacao != "lost");
        consulta = await NoEscopoAsync(consulta, filtros.BoardId, cancellationToken);
        var busca = (filtros.SearchParam ?? string.Empty).ToLowerInvariant().Trim();
        if (busca.Length > 0)
        {
            var padrao = $"%{busca}%";
            consulta = consulta.Where(item => EF.Functions.Like(item.Titulo.ToLower(), padrao)
                || db.Clientes.Any(cliente => cliente.Id == item.ClienteId && (EF.Functions.Like(cliente.Nome.ToLower(), padrao) || (cliente.NomeFantasia != null && EF.Functions.Like(cliente.NomeFantasia.ToLower(), padrao)))));
        }
        if (await ResponsavelDoFiltroAsync(filtros.ResponsibleUserId, cancellationToken) is { Length: > 0 } responsavel && int.TryParse(responsavel, out var responsavelId))
            consulta = consulta.Where(item => item.ResponsavelId == responsavelId);
        if (int.TryParse(filtros.CustomerId, out var clienteId)) consulta = consulta.Where(item => item.ClienteId == clienteId);

        var negocios = await consulta.OrderBy(item => item.Ordem).ThenByDescending(item => item.Id).ToListAsync(cancellationToken);
        var contexto = await ContextoAsync(negocios, cancellationToken);
        var lista = new JsonArray();
        foreach (var negocio in negocios)
        {
            var json = SerializadorDoCrm.Negocio(negocio);
            json["customer"] = contexto.Cliente(negocio.ClienteId) is { } cliente ? SerializadorDoCrm.Subconjunto(cliente, "id", "name", "tradeName", "document") : null;
            json["contact"] = contexto.Contato(negocio.ContatoId, comFoto: true);
            json["responsibleUser"] = contexto.Pessoa(negocio.ResponsavelId);
            json["attachments"] = new JsonArray(contexto.Capas(negocio.Id).Select(anexo => (JsonNode)SerializadorDoCrm.AnexoResumido(anexo)).ToArray());
            json["salesOrder"] = contexto.PedidoDoNegocio(negocio.Id) is { } pedido ? SerializadorDoCrm.Subconjunto(SerializadorDoCrm.Pedido(pedido), "id", "number", "quoteNumber", "status") : null;
            json["stage"] = contexto.Etapa(negocio.EtapaId) is { } etapa ? SerializadorDoCrm.Subconjunto(etapa, "id", "name", "color", "type", "isFinal", "isWon") : null;
            lista.Add(json);
        }
        return await ResponderAsync(lista, cancellationToken);
    }

    public async Task<JsonNode?> BuscarAsync(IReadOnlyDictionary<string, string?> q, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var acesso = await AcessoAsync(cancellationToken);
        var verValores = acesso.Permissoes.Contains("crm:viewValues");
        bool Booleano(string chave) => q.GetValueOrDefault(chave) is "true" or "1";
        int? Inteiro(string chave) => int.TryParse(q.GetValueOrDefault(chave), out var n) ? n : null;
        decimal? Decimal(string chave) => decimal.TryParse(q.GetValueOrDefault(chave), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : null;

        var consulta = db.Negocios.AsNoTracking().Where(item => item.EmpresaId == empresaId);
        if (!Booleano("includeClosed")) consulta = consulta.Where(item => item.Situacao != "lost");
        consulta = await NoEscopoAsync(consulta, q.GetValueOrDefault("boardId"), cancellationToken);
        if (Inteiro("stageId") is { } etapaId) consulta = consulta.Where(item => item.EtapaId == etapaId);
        if (Inteiro("customerId") is { } clienteId) consulta = consulta.Where(item => item.ClienteId == clienteId);
        if (q.GetValueOrDefault("origin") is { Length: > 0 } origem) consulta = consulta.Where(item => item.Origem == origem);
        if (q.GetValueOrDefault("priority") is { Length: > 0 } prioridade) consulta = consulta.Where(item => item.Prioridade == prioridade);
        if (q.GetValueOrDefault("serviceStatus") is { Length: > 0 } servico) consulta = consulta.Where(item => item.SituacaoDoServico == servico);
        if (Booleano("semResponsavel")) consulta = consulta.Where(item => item.ResponsavelId == null);
        else if (await ResponsavelDoFiltroAsync(q.GetValueOrDefault("responsibleUserId"), cancellationToken) is { Length: > 0 } r && int.TryParse(r, out var responsavelId))
            consulta = consulta.Where(item => item.ResponsavelId == responsavelId);
        if (verValores && Decimal("valorMinimo") is { } minimo) consulta = consulta.Where(item => item.Valor >= minimo);
        if (verValores && Decimal("valorMaximo") is { } maximo) consulta = consulta.Where(item => item.Valor <= maximo);
        if (DateTimeOffset.TryParse(q.GetValueOrDefault("criadoDe"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var de)) consulta = consulta.Where(item => item.CriadoEm >= de);
        if (DateOnly.TryParse(q.GetValueOrDefault("criadoAte"), CultureInfo.InvariantCulture, out var ate))
        {
            var limite = new DateTimeOffset(ate.ToDateTime(new TimeOnly(23, 59, 59)), TimeSpan.FromHours(-3));
            consulta = consulta.Where(item => item.CriadoEm <= limite);
        }
        var agora = Agora;
        if (Booleano("atrasadas")) consulta = consulta.Where(item => item.ProximoRetornoEm < agora);
        if (Booleano("followUpHoje"))
        {
            var local = agora.ToOffset(TimeSpan.FromHours(-3));
            var inicio = new DateTimeOffset(local.Date, local.Offset);
            var fim = inicio.AddDays(1).AddMilliseconds(-1);
            consulta = consulta.Where(item => item.ProximoRetornoEm >= inicio && item.ProximoRetornoEm <= fim);
        }
        var termo = q.GetValueOrDefault("searchParam")?.Trim();
        if (!string.IsNullOrEmpty(termo))
        {
            var padrao = $"%{termo}%";
            var numero = int.TryParse(termo, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : (int?)null;
            var digitos = new string(termo.Where(char.IsAsciiDigit).ToArray());
            var padraoDeDigitos = $"%{digitos}%";
            consulta = consulta.Where(item => EF.Functions.Like(item.Titulo, padrao) || (item.Observacoes != null && EF.Functions.Like(item.Observacoes, padrao))
                || (numero != null && (item.NumeroDoOrcamento == numero || item.NumeroDoPedido == numero || item.Id == numero))
                || db.Clientes.Any(cliente => cliente.Id == item.ClienteId && (EF.Functions.Like(cliente.Nome, padrao) || (cliente.Email != null && EF.Functions.Like(cliente.Email, padrao))))
                || (digitos.Length >= 4 && db.Contatos.Any(contato => contato.Id == item.ContatoId && contato.Numero != null && EF.Functions.Like(contato.Numero, padraoDeDigitos))));
        }
        else if (Inteiro("semInteracaoDias") is { } dias && dias > 0)
        {
            var limite = agora.AddDays(-dias);
            consulta = consulta.Where(item => item.UltimaInteracaoEm == null || item.UltimaInteracaoEm < limite);
        }
        if (q.GetValueOrDefault("tagIds") is { Length: > 0 } etiquetas)
        {
            var ids = etiquetas.Split(',').Select(item => int.TryParse(item, out var id) ? id : (int?)null).OfType<int>().Distinct().ToList();
            var quantidade = etiquetas.Split(',').Length;
            consulta = consulta.Where(item => db.EtiquetasDeNegocio.Where(vinculo => vinculo.NegocioId == item.Id && ids.Contains(vinculo.EtiquetaId)).Select(vinculo => vinculo.EtiquetaId).Distinct().Count() == quantidade);
        }

        var ordenacao = q.GetValueOrDefault("ordenacao") ?? "posicao";
        if (!verValores && ordenacao.Contains("valor", StringComparison.OrdinalIgnoreCase)) ordenacao = "posicao";
        consulta = ordenacao switch
        {
            "recentes" => consulta.OrderByDescending(item => item.CriadoEm),
            "antigas" => consulta.OrderBy(item => item.CriadoEm),
            "interacao" => consulta.OrderByDescending(item => item.UltimaInteracaoEm),
            "followup" => consulta.OrderBy(item => item.ProximoRetornoEm),
            "maior_valor" => consulta.OrderByDescending(item => item.Valor),
            "menor_valor" => consulta.OrderBy(item => item.Valor),
            "prioridade" => consulta.OrderBy(item => item.Prioridade == "urgent" ? 1 : item.Prioridade == "high" ? 2 : item.Prioridade == "normal" ? 3 : item.Prioridade == "low" ? 4 : 0),
            _ => consulta.OrderBy(item => item.Ordem).ThenByDescending(item => item.Id)
        };

        var total = await consulta.CountAsync(cancellationToken);
        var pagina = Inteiro("pagina");
        var porPagina = Inteiro("porPagina");
        var paginado = pagina is > 0 && porPagina is > 0;
        if (paginado) consulta = consulta.Skip((pagina!.Value - 1) * porPagina!.Value).Take(porPagina.Value);
        var negocios = await consulta.ToListAsync(cancellationToken);
        var contexto = await ContextoAsync(negocios, cancellationToken, comItens: true, comEtiquetas: true);
        var lista = new JsonArray();
        foreach (var negocio in negocios)
        {
            var json = SerializadorDoCrm.Negocio(negocio);
            json["customer"] = contexto.Cliente(negocio.ClienteId) is { } cliente ? SerializadorDoCrm.Subconjunto(cliente, "id", "name", "email", "phone") : null;
            json["contact"] = contexto.Contato(negocio.ContatoId, comFoto: false);
            json["responsibleUser"] = contexto.Pessoa(negocio.ResponsavelId);
            json["stage"] = contexto.Etapa(negocio.EtapaId) is { } etapa ? SerializadorDoCrm.Subconjunto(etapa, "id", "name", "color", "probability", "type", "isWon", "isFinal") : null;
            json["board"] = contexto.Quadro(negocio.QuadroId) is { } quadro ? SerializadorDoCrm.Subconjunto(quadro, "id", "name", "isSalesFunnel") : null;
            json["salesOrder"] = contexto.PedidoDoNegocio(negocio.Id) is { } pedido ? SerializadorDoCrm.Subconjunto(SerializadorDoCrm.Pedido(pedido), "id", "number", "quoteNumber", "status") : null;
            json["tags"] = contexto.Etiquetas(negocio.Id);
            json["attachments"] = new JsonArray(contexto.Capas(negocio.Id).Select(anexo => (JsonNode)SerializadorDoCrm.AnexoResumido(anexo)).ToArray());
            json["items"] = new JsonArray(contexto.Itens(negocio.Id).Select(item => (JsonNode)SerializadorDoCrm.Item(item)).ToArray());
            lista.Add(json);
        }
        return await ResponderAsync(new JsonObject { ["deals"] = lista, ["count"] = total, ["hasMore"] = paginado && pagina!.Value * porPagina!.Value < total }, cancellationToken);
    }

    public async Task<JsonNode?> ResumoAsync(string? responsavelInformado, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var consulta = await NoEscopoAsync(db.Negocios.AsNoTracking().Where(item => item.EmpresaId == empresaId), null, cancellationToken);
        if (await ResponsavelDoFiltroAsync(responsavelInformado, cancellationToken) is { Length: > 0 } r && int.TryParse(r, out var responsavelId))
            consulta = consulta.Where(item => item.ResponsavelId == responsavelId);
        var primeiro = await db.Quadros.AsNoTracking().Where(item => item.EmpresaId == empresaId).OrderBy(item => item.Ordem).Select(item => (int?)item.Id).FirstOrDefaultAsync(cancellationToken);
        var negocios = await consulta.Select(item => new { item.Id, item.Valor, item.Situacao, item.QuadroId, item.RaizId, item.GanhoEm }).ToListAsync(cancellationToken);

        var jornadas = new Dictionary<int, (decimal Valor, string? Situacao, bool SaiuDoFunil)>();
        var faturadoValor = 0m;
        var faturadoQtd = 0;
        foreach (var negocio in negocios)
        {
            if (negocio.GanhoEm is not null)
            {
                faturadoValor += negocio.Valor;
                faturadoQtd++;
                continue;
            }
            var chave = negocio.RaizId ?? negocio.Id;
            var saiu = primeiro is not null && negocio.QuadroId is not null && negocio.QuadroId != primeiro;
            if (!jornadas.TryGetValue(chave, out var atual)
                || (atual.Situacao == "moved" && negocio.Situacao != "moved")
                || (negocio.Situacao != "moved" && saiu && !atual.SaiuDoFunil))
            {
                jornadas[chave] = (negocio.Valor, negocio.Situacao, saiu);
            }
        }
        decimal pipelineValue = 0, inProgressValue = 0;
        int pipelineCount = 0, inProgressCount = 0, lostCount = 0;
        foreach (var jornada in jornadas.Values)
        {
            if (jornada.Situacao == "lost") lostCount++;
            else if (jornada.SaiuDoFunil) { inProgressValue += jornada.Valor; inProgressCount++; }
            else { pipelineValue += jornada.Valor; pipelineCount++; }
        }
        var encerradas = faturadoQtd + lostCount;
        return await ResponderAsync(new JsonObject
        {
            ["pipelineValue"] = pipelineValue,
            ["pipelineCount"] = pipelineCount,
            ["inProgressValue"] = inProgressValue,
            ["inProgressCount"] = inProgressCount,
            ["billedValue"] = faturadoValor,
            ["billedCount"] = faturadoQtd,
            ["lostCount"] = lostCount,
            ["conversionRate"] = encerradas > 0 ? (int)Math.Round((double)faturadoQtd / encerradas * 100, MidpointRounding.AwayFromZero) : 0
        }, cancellationToken);
    }

    public async Task<JsonNode?> IndicadoresAsync(string? quadroId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var consulta = await NoEscopoAsync(db.Negocios.AsNoTracking().Where(item => item.EmpresaId == empresaId), quadroId, cancellationToken);
        var linhas = await consulta.Select(item => new
        {
            item.Valor, item.Situacao, item.GanhoEm, item.ProximoRetornoEm, item.ResponsavelId,
            Probabilidade = db.EtapasDoFunil.Where(etapa => etapa.Id == item.EtapaId).Select(etapa => (int?)etapa.Probabilidade).FirstOrDefault()
        }).ToListAsync(cancellationToken);

        var agora = Agora;
        var hoje = DateOnly.FromDateTime(agora.ToOffset(TimeSpan.FromHours(-3)).DateTime);
        var abertas = linhas.Where(item => item.Situacao is not ("won" or "lost") && item.GanhoEm is null).ToList();
        var ganhas = linhas.Count(item => item.GanhoEm is not null);
        var valorGanho = linhas.Where(item => item.GanhoEm is not null).Sum(item => item.Valor);
        var perdidas = linhas.Count(item => item.Situacao == "lost");
        var decididas = ganhas + perdidas;
        double Fixo(double valor, int casas) => Math.Round(valor, casas, MidpointRounding.AwayFromZero);
        return await ResponderAsync(new JsonObject
        {
            ["total"] = abertas.Count,
            ["valorTotal"] = Fixo((double)abertas.Sum(item => item.Valor), 2),
            ["valorPonderado"] = Fixo((double)abertas.Sum(item => item.Valor * (item.Probabilidade ?? 0) / 100), 2),
            ["ganhas"] = ganhas,
            ["valorGanho"] = Fixo((double)valorGanho, 2),
            ["perdidas"] = perdidas,
            ["taxaConversao"] = decididas > 0 ? Fixo((double)ganhas / decididas * 100, 1) : 0,
            ["ticketMedio"] = ganhas > 0 ? Fixo((double)valorGanho / ganhas, 2) : 0,
            ["atrasadas"] = abertas.Count(item => item.ProximoRetornoEm is { } retorno && retorno < agora),
            ["followUpsHoje"] = abertas.Count(item => item.ProximoRetornoEm is { } retorno && DateOnly.FromDateTime(retorno.ToOffset(TimeSpan.FromHours(-3)).DateTime) == hoje),
            ["semResponsavel"] = abertas.Count(item => item.ResponsavelId is null)
        }, cancellationToken);
    }

    public async Task<JsonObject> MostrarJsonAsync(int id, int empresaId, CancellationToken cancellationToken)
    {
        var negocio = await db.Negocios.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_NO_DEAL_FOUND");
        var contexto = await ContextoAsync([negocio], cancellationToken, comItens: true, completo: true);
        var json = SerializadorDoCrm.Negocio(negocio);
        json["customer"] = contexto.Cliente(negocio.ClienteId);
        json["contact"] = contexto.Contato(negocio.ContatoId, comFoto: true);
        json["responsibleUser"] = contexto.Pessoa(negocio.ResponsavelId);
        json["salesOrder"] = contexto.PedidoDoNegocio(negocio.Id) is { } doNegocio ? SerializadorDoCrm.Subconjunto(SerializadorDoCrm.Pedido(doNegocio), "id", "number", "quoteNumber", "status", "canceledAt") : null;
        var pedido = negocio.PedidoId is { } pedidoId ? await db.Pedidos.AsNoTracking().FirstOrDefaultAsync(item => item.Id == pedidoId, cancellationToken) : null;
        json["pedido"] = pedido is null ? null : SerializadorDoCrm.Pedido(pedido);
        json["stage"] = contexto.Etapa(negocio.EtapaId) is { } etapa ? SerializadorDoCrm.Subconjunto(etapa, "id", "name", "color", "type", "isFinal", "isWon", "boardId") : null;
        json["board"] = contexto.Quadro(negocio.QuadroId);
        json["activities"] = contexto.Atividades(negocio.Id);
        json["tickets"] = contexto.Tickets(negocio.Id);

        var ativo = pedido is { CanceladoEm: null } ? pedido : null;
        var ehProducao = ativo is not null && ativo.NegocioId != negocio.Id;
        json["items"] = ehProducao
            ? new JsonArray((await db.ItensDePedido.AsNoTracking().Where(item => item.PedidoId == ativo!.Id && item.EmpresaId == empresaId).OrderBy(item => item.Posicao).ThenBy(item => item.Id).ToListAsync(cancellationToken))
                .Select(item => (JsonNode)SerializadorDoCrm.ItemDePedido(item)).ToArray())
            : new JsonArray(contexto.Itens(negocio.Id).Select(item => (JsonNode)SerializadorDoCrm.Item(item)).ToArray());
        json["papel"] = ehProducao ? "producao" : ativo is not null ? "orcamento_aprovado" : "orcamento";
        return json;
    }

    public async Task<JsonNode?> MostrarAsync(int id, CancellationToken cancellationToken) =>
        await ResponderAsync(await MostrarJsonAsync(id, usuarioAtual.EmpresaIdObrigatoria(), cancellationToken), cancellationToken);

    public async Task<JsonNode?> CriarAsync(JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var usuarioId = usuarioAtual.Exigir().Id;
        var acesso = await AcessoAsync(cancellationToken);
        var titulo = Texto(corpo, "title");
        if (string.IsNullOrEmpty(titulo)) throw new AppException("title is a required field");
        if (Decimal(corpo, "value") is < 0) throw new AppException("value must be greater than or equal to 0");
        var quadroId = Inteiro(corpo, "boardId");
        if (quadroId is { } q && q != 0 && (acesso.Escopos.GetValueOrDefault("board") is not { } escopo || !escopo.Alcanca(q)))
            throw AppException.Forbidden(ForaDoQuadro);
        if (!acesso.Permissoes.Contains("crm:viewValues"))
        {
            corpo.Remove("value");
            corpo.Remove("discount");
            corpo.Remove("discountType");
        }

        var ticketId = Inteiro(corpo, "ticketId");
        var ticket = ticketId is { } t && t != 0 ? await db.Tickets.AsNoTracking().FirstOrDefaultAsync(item => item.Id == t && item.EmpresaId == empresaId, cancellationToken) : null;
        var (contatoDoTicket, clienteDoTicket) = ticket is null ? (null, null) : await ClienteDoTicketAsync(ticket.ContatoId, empresaId, cancellationToken);

        EtapaDoFunil? etapa;
        if (Inteiro(corpo, "stageId") is { } etapaInformada && etapaInformada != 0)
        {
            etapa = await db.EtapasDoFunil.AsNoTracking().FirstOrDefaultAsync(item => item.Id == etapaInformada && item.EmpresaId == empresaId, cancellationToken);
        }
        else
        {
            var quadros = await db.Quadros.AsNoTracking().Where(item => item.EmpresaId == empresaId).OrderBy(item => item.Ordem).ThenBy(item => item.Id).ToListAsync(cancellationToken);
            if (quadros.Count == 0)
            {
                Empresas.EmpresaService.CriarQuadrosPadrao(db, empresaId);
                await db.SaveChangesAsync(cancellationToken);
                quadros = await db.Quadros.AsNoTracking().Where(item => item.EmpresaId == empresaId).OrderBy(item => item.Ordem).ThenBy(item => item.Id).ToListAsync(cancellationToken);
            }
            var quadro = quadroId is { } qid && qid != 0 ? quadros.FirstOrDefault(item => item.Id == qid) : quadros.FirstOrDefault();
            etapa = quadro is null ? null : await PrimeiraEtapaAsync(quadro.Id, empresaId, cancellationToken);
        }
        if (etapa is null) throw AppException.NotFound("ERR_NO_PIPELINE_STAGE_FOUND");
        var destino = etapa.EhFinal ? await PrimeiraEtapaAsync(etapa.QuadroId ?? 0, empresaId, cancellationToken) ?? etapa : etapa;

        await db.Negocios.Where(item => item.EtapaId == destino.Id && item.EmpresaId == empresaId && item.Situacao == "open")
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Ordem, item => item.Ordem + 1), cancellationToken);
        var noFunil = await db.Quadros.AnyAsync(item => item.Id == destino.QuadroId && item.EmpresaId == empresaId && item.EhFunilDeVendas, cancellationToken);
        var dias = noFunil ? await configuracoes.LerNumeroAsync("validadePropostaDias", empresaId, 15, cancellationToken) : 0;

        var negocio = new Negocio
        {
            NumeroDoOrcamento = noFunil ? await sequenciador.ProximoAsync(empresaId, "quote", cancellationToken) : null,
            NumeroDoPedido = noFunil ? null : await sequenciador.ProximoAsync(empresaId, "order", cancellationToken),
            ValidoAte = dias > 0 ? Agora.AddDays(dias) : null,
            Titulo = titulo,
            Valor = Decimal(corpo, "value") ?? 0,
            PrevisaoDeFechamento = Data(corpo, "expectedCloseAt"),
            Observacoes = Texto(corpo, "notes"),
            EtapaId = destino.Id,
            QuadroId = destino.QuadroId,
            ClienteId = NaoZero(Inteiro(corpo, "customerId")) ?? clienteDoTicket,
            ContatoId = NaoZero(Inteiro(corpo, "contactId")) ?? contatoDoTicket,
            ResponsavelId = NaoZero(Inteiro(corpo, "responsibleUserId")),
            Situacao = destino.Tipo == "lost" ? "lost" : "open",
            Ordem = 0,
            EmpresaId = empresaId
        };
        db.Negocios.Add(negocio);
        await db.SaveChangesAsync(cancellationToken);
        db.AtividadesDeNegocio.Add(new AtividadeDoNegocio { Tipo = "created", Corpo = destino.Nome, NegocioId = negocio.Id, UsuarioId = usuarioId, EmpresaId = empresaId });
        if (ticket is not null && !await db.NegociosTickets.AnyAsync(item => item.NegocioId == negocio.Id && item.TicketId == ticket.Id, cancellationToken))
        {
            db.NegociosTickets.Add(new NegocioTicket { NegocioId = negocio.Id, TicketId = ticket.Id, CriadoEm = Agora, AtualizadoEm = Agora });
        }
        await db.SaveChangesAsync(cancellationToken);

        var json = await MostrarJsonAsync(negocio.Id, empresaId, cancellationToken);
        await EmitirAsync(empresaId, new JsonObject { ["action"] = "create", ["deal"] = json.DeepClone() }, cancellationToken);
        return await ResponderAsync(json, cancellationToken);
    }

    private static readonly string[] CamposEditaveis =
    [
        "title", "value", "expectedCloseAt", "notes", "customerId", "contactId", "responsibleUserId", "lostReason", "deliveryAt", "deliveryToArrange",
        "deliveryMode", "carrier", "paymentCondition", "installments", "discount", "discountType", "origin", "paymentTermId", "validUntil"
    ];

    private static readonly string[] CamposDoPedido = ["value", "discount", "discountType", "paymentCondition", "installments", "paymentTermId", "customerId"];

    public async Task<JsonNode?> AtualizarAsync(int id, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var acesso = await AcessoAsync(cancellationToken);
        if (corpo["title"] is { } tituloNode && tituloNode.GetValueKind() is not (JsonValueKind.String or JsonValueKind.Null))
            throw new AppException("title must be a `string` type, but the final value was: `" + tituloNode.ToJsonString() + "`.");
        if (Decimal(corpo, "value") is < 0) throw new AppException("value must be greater than or equal to 0");
        if (!acesso.Permissoes.Contains("crm:viewValues"))
        {
            corpo.Remove("value");
            corpo.Remove("discount");
            corpo.Remove("discountType");
        }
        if (corpo.ContainsKey("responsibleUserId") && !acesso.Permissoes.Contains("crm:assign"))
            throw AppException.Forbidden("Você não tem permissão para definir o responsável. Peça a quem administra o sistema.");
        if ((corpo.ContainsKey("discount") || corpo.ContainsKey("discountType")) && !acesso.Permissoes.Contains("crm:discount"))
            throw AppException.Forbidden("Você não tem permissão para dar desconto. Peça a quem administra o sistema.");

        var negocio = await db.Negocios.FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_NO_DEAL_FOUND");
        var alteracoes = CamposEditaveis.Where(corpo.ContainsKey).ToList();

        async Task Conferir(string campo, Func<int, Task<bool>> existe, string erro)
        {
            if (alteracoes.Contains(campo) && Inteiro(corpo, campo) is { } valor && !await existe(valor)) throw AppException.NotFound(erro);
        }
        await Conferir("customerId", valor => db.Clientes.AnyAsync(item => item.Id == valor && item.EmpresaId == empresaId, cancellationToken), "ERR_NO_CUSTOMER_FOUND");
        await Conferir("contactId", valor => db.Contatos.AnyAsync(item => item.Id == valor && item.EmpresaId == empresaId, cancellationToken), "ERR_NO_CONTACT_FOUND");
        await Conferir("responsibleUserId", valor => db.Usuarios.AnyAsync(item => item.Id == valor && item.EmpresaId == empresaId, cancellationToken), "ERR_NO_USER_FOUND");
        await Conferir("paymentTermId", valor => db.CondicoesDePagamento.AnyAsync(item => item.Id == valor && item.EmpresaId == empresaId, cancellationToken), "ERR_PAYMENT_TERM_NOT_FOUND");

        var pedido = await PedidoAtivoAsync(negocio.PedidoId, empresaId, cancellationToken);
        if (pedido is not null && CamposDoPedido.Any(campo => alteracoes.Contains(campo) && Mudou(negocio, corpo, campo)))
        {
            throw new AppException("ERR_ORCAMENTO_TRAVADO_POR_PEDIDO", 409, new { orderId = pedido.Id, number = pedido.Numero });
        }

        foreach (var campo in alteracoes) Aplicar(negocio, corpo, campo);
        await db.SaveChangesAsync(cancellationToken);

        var json = await MostrarJsonAsync(negocio.Id, empresaId, cancellationToken);
        await EmitirAsync(empresaId, new JsonObject { ["action"] = "update", ["deal"] = json.DeepClone() }, cancellationToken);
        return await ResponderAsync(json, cancellationToken);
    }

    public async Task<JsonNode?> MoverAsync(int id, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var usuarioId = usuarioAtual.Exigir().Id;
        var acesso = await AcessoAsync(cancellationToken);
        var etapaId = Inteiro(corpo, "stageId");
        if (etapaId is null or 0) throw AppException.NotFound("ERR_NO_PIPELINE_STAGE_FOUND");
        var gerarProximo = corpo["gerarProximo"]?.GetValueKind() != JsonValueKind.False;
        var etapa = await db.EtapasDoFunil.AsNoTracking().FirstOrDefaultAsync(item => item.Id == etapaId && item.EmpresaId == empresaId, cancellationToken);
        if (etapa is { EhFinal: true } && gerarProximo
            && await db.Quadros.AnyAsync(item => item.Id == etapa.QuadroId && item.EmpresaId == empresaId && item.EhFunilDeVendas, cancellationToken)
            && !acesso.Permissoes.Contains("crm:generateOrder"))
        {
            throw AppException.Forbidden("Você pode concluir o orçamento, mas não gerar o pedido. Use \"Só concluir\" ou peça a quem administra o sistema.");
        }
        if ((etapa?.EhFinal == true || etapa?.Tipo == "lost") && !acesso.Permissoes.Contains("crm:close"))
        {
            throw AppException.Forbidden(etapa!.Tipo == "lost" ? "Você pode mover o card, mas não dar a oportunidade por perdida." : "Você pode mover o card, mas não fechar a venda.");
        }

        var resultado = await MoverSemConferirAsync(id, etapaId.Value, Inteiro(corpo, "order"), DescreverMotivo(Texto(corpo, "lostReason"), Texto(corpo, "lostReasonDetail")),
            gerarProximo, empresaId, usuarioId, cancellationToken);
        await EmitirAsync(empresaId, new JsonObject { ["action"] = "update", ["deal"] = resultado["deal"]!.DeepClone() }, cancellationToken);
        if (resultado["advancedTo"] is JsonObject avancado)
        {
            await EmitirAsync(empresaId, new JsonObject { ["action"] = "create", ["deal"] = avancado.DeepClone() }, cancellationToken);
        }
        return await ResponderAsync(resultado, cancellationToken);
    }

    public async Task<JsonObject> MoverSemConferirAsync(int id, int etapaId, int? ordem, string motivo, bool gerarProximo, int empresaId, int usuarioId,
        CancellationToken cancellationToken)
    {
        var etapa = await db.EtapasDoFunil.AsNoTracking().FirstOrDefaultAsync(item => item.Id == etapaId && item.EmpresaId == empresaId, cancellationToken);
        var negocio = await db.Negocios.FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_NO_DEAL_FOUND");
        var copiaAdiante = negocio.Situacao == "moved"
            ? await db.Negocios.AsNoTracking().Where(item => item.AnteriorId == negocio.Id && item.EmpresaId == empresaId)
                .Select(item => new { item.Id, Quadro = db.Quadros.Where(quadro => quadro.Id == item.QuadroId).Select(quadro => quadro.Nome).FirstOrDefault() }).FirstOrDefaultAsync(cancellationToken)
            : null;
        if (etapa is null) throw AppException.NotFound("ERR_NO_PIPELINE_STAGE_FOUND");
        if (etapa.QuadroId != negocio.QuadroId) throw new AppException("ERR_DEAL_CROSS_BOARD_MOVE");
        if (etapa.Tipo == "lost" && string.IsNullOrEmpty(motivo)) throw new AppException("ERR_LOST_REASON_REQUIRED");
        if (negocio.Situacao == "moved" && !etapa.EhFinal)
        {
            negocio.Situacao = "open";
            negocio.ArquivadoEm = null;
            await db.SaveChangesAsync(cancellationToken);
        }

        var anterior = await db.EtapasDoFunil.AsNoTracking().FirstOrDefaultAsync(item => item.Id == negocio.EtapaId, cancellationToken);
        var mudou = negocio.EtapaId != etapa.Id;
        var posicaoAntiga = negocio.Ordem;
        JsonObject resultado;

        if (etapa.EhFinal)
        {
            await DeslocarAsync(empresaId, negocio.EtapaId, -1, item => item.Ordem > posicaoAntiga, cancellationToken);
            if (mudou) Atividade("stage_change", $"{anterior?.Nome ?? "?"} → {etapa.Nome}", negocio.Id, usuarioId, empresaId);
            await db.SaveChangesAsync(cancellationToken);
            var quadroDaVez = await db.Quadros.AsNoTracking().FirstOrDefaultAsync(item => item.Id == negocio.QuadroId && item.EmpresaId == empresaId, cancellationToken);
            var previsto = await ResolverDestinoAsync(etapa, quadroDaVez, empresaId, cancellationToken);
            if (previsto?.Coluna.Tipo == "lost" && string.IsNullOrEmpty(motivo)) throw new AppException("ERR_LOST_REASON_REQUIRED");
            var (novo, proximoQuadro) = await AvancarAsync(negocio, etapa, quadroDaVez, previsto, gerarProximo, motivo, usuarioId, empresaId, cancellationToken);
            resultado = new JsonObject
            {
                ["deal"] = await MostrarJsonAsync(negocio.Id, empresaId, cancellationToken),
                ["advancedTo"] = novo is null ? null : await MostrarJsonAsync(novo.Id, empresaId, cancellationToken),
                ["nextBoardName"] = novo is not null && proximoQuadro is not null ? proximoQuadro.Nome : null
            };
        }
        else
        {
            var posicaoNova = ordem ?? await NovaPosicaoAsync(etapa.Id, empresaId, mudou, cancellationToken);
            await using (var transacao = await db.Database.BeginTransactionAsync(cancellationToken))
            {
                if (mudou)
                {
                    await DeslocarAsync(empresaId, negocio.EtapaId, -1, item => item.Ordem > posicaoAntiga, cancellationToken);
                    await DeslocarAsync(empresaId, etapa.Id, 1, item => item.Ordem >= posicaoNova, cancellationToken);
                }
                else if (posicaoNova != posicaoAntiga)
                {
                    var subiu = posicaoNova < posicaoAntiga;
                    await DeslocarAsync(empresaId, etapa.Id, subiu ? 1 : -1,
                        subiu ? item => item.Id != negocio.Id && item.Ordem >= posicaoNova && item.Ordem < posicaoAntiga
                              : item => item.Id != negocio.Id && item.Ordem > posicaoAntiga && item.Ordem <= posicaoNova, cancellationToken);
                }
                var perdido = etapa.Tipo == "lost";
                negocio.EtapaId = etapa.Id;
                negocio.Ordem = posicaoNova;
                negocio.Situacao = perdido ? "lost" : "open";
                negocio.EncerradoEm = perdido ? negocio.EncerradoEm ?? Agora : null;
                negocio.MotivoDaPerda = perdido ? (string.IsNullOrEmpty(motivo) ? negocio.MotivoDaPerda : motivo) : null;
                await db.SaveChangesAsync(cancellationToken);
                await transacao.CommitAsync(cancellationToken);
            }
            if (mudou)
            {
                Atividade(etapa.Tipo == "lost" ? "lost" : "stage_change", $"{anterior?.Nome ?? "?"} → {etapa.Nome}", negocio.Id, usuarioId, empresaId);
                await db.SaveChangesAsync(cancellationToken);
            }
            if (etapa.EhGanho && etapa.Tipo != "lost") await MarcarGanhoAsync(negocio, usuarioId, empresaId, etapa.Nome, cancellationToken);
            resultado = new JsonObject
            {
                ["deal"] = await MostrarJsonAsync(negocio.Id, empresaId, cancellationToken),
                ["avisoCopia"] = copiaAdiante is null ? null : new JsonObject { ["boardName"] = copiaAdiante.Quadro ?? "outro quadro", ["dealId"] = copiaAdiante.Id },
                ["advancedTo"] = null,
                ["nextBoardName"] = null
            };
        }

        return resultado;
    }

    public async Task<JsonNode?> VincularTicketAsync(int id, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var negocio = await db.Negocios.FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_NO_DEAL_FOUND");
        var ticketId = Inteiro(corpo, "ticketId");
        var ticket = ticketId is null ? null : await db.Tickets.AsNoTracking().FirstOrDefaultAsync(item => item.Id == ticketId && item.EmpresaId == empresaId, cancellationToken);
        if (ticket is null) throw AppException.NotFound("ERR_NO_TICKET_FOUND");
        var vincular = corpo["link"]?.GetValueKind() != JsonValueKind.False;
        var vinculo = await db.NegociosTickets.FirstOrDefaultAsync(item => item.NegocioId == negocio.Id && item.TicketId == ticket.Id, cancellationToken);
        if (vincular)
        {
            if (vinculo is null) db.NegociosTickets.Add(new NegocioTicket { NegocioId = negocio.Id, TicketId = ticket.Id, CriadoEm = Agora, AtualizadoEm = Agora });
            if (negocio.ContatoId is null && negocio.ClienteId is null)
            {
                var (contato, cliente) = await ClienteDoTicketAsync(ticket.ContatoId, empresaId, cancellationToken);
                if (contato is not null || cliente is not null)
                {
                    negocio.ContatoId = contato;
                    negocio.ClienteId = cliente;
                }
            }
        }
        else if (vinculo is not null)
        {
            db.NegociosTickets.Remove(vinculo);
        }
        await db.SaveChangesAsync(cancellationToken);

        var json = await MostrarJsonAsync(negocio.Id, empresaId, cancellationToken);
        await EmitirAsync(empresaId, new JsonObject { ["action"] = "update", ["deal"] = json.DeepClone() }, cancellationToken);
        return await ResponderAsync(json, cancellationToken);
    }

    public async Task RemoverAsync(int id, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var negocio = await db.Negocios.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_NO_DEAL_FOUND");
        var raiz = negocio.RaizId ?? negocio.Id;
        var cadeia = await db.Negocios.Where(item => item.EmpresaId == empresaId && (item.Id == raiz || item.RaizId == raiz)).ToListAsync(cancellationToken);
        var ids = cadeia.Select(item => item.Id).ToList();
        var pedidos = cadeia.Select(item => item.PedidoId).OfType<int>().ToList();
        var ativo = await db.Pedidos.AsNoTracking().Where(item => item.EmpresaId == empresaId && item.CanceladoEm == null
                && ((item.NegocioId != null && ids.Contains(item.NegocioId.Value)) || item.RaizId == raiz || pedidos.Contains(item.Id)))
            .Select(item => new { item.Id, item.Numero }).FirstOrDefaultAsync(cancellationToken);
        if (ativo is not null) throw new AppException("ERR_NEGOCIO_COM_PEDIDO", 409, new { orderId = ativo.Id, number = ativo.Numero });

        var restante = cadeia.FirstOrDefault(item => item.Situacao != "moved");
        db.NegociosTickets.RemoveRange(await db.NegociosTickets.Where(item => ids.Contains(item.NegocioId)).ToListAsync(cancellationToken));
        db.Negocios.RemoveRange(cadeia.Where(item => item.Id != raiz));
        await db.SaveChangesAsync(cancellationToken);
        db.Negocios.RemoveRange(cadeia.Where(item => item.Id == raiz));
        await db.SaveChangesAsync(cancellationToken);
        if (restante is not null)
        {
            await DeslocarAsync(empresaId, restante.EtapaId, -1, item => item.Ordem > restante.Ordem, cancellationToken);
        }
        await EmitirAsync(empresaId, new JsonObject { ["action"] = "delete", ["dealId"] = id.ToString(CultureInfo.InvariantCulture) }, cancellationToken);
    }

    public async Task<JsonNode?> DoTicketAsync(int ticketId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var ids = await db.NegociosTickets.AsNoTracking().Where(item => item.TicketId == ticketId).Select(item => item.NegocioId).ToListAsync(cancellationToken);
        var negocios = ids.Count == 0 ? [] : await db.Negocios.AsNoTracking().Where(item => ids.Contains(item.Id) && item.EmpresaId == empresaId)
            .OrderBy(item => item.ArquivadoEm).ThenByDescending(item => item.CriadoEm).ToListAsync(cancellationToken);
        var usuarioId = usuarioAtual.Exigir().Id;
        if (!(await AcessoAsync(cancellationToken)).Permissoes.Contains("crm:viewAll"))
            negocios = negocios.Where(item => item.ResponsavelId is null || item.ResponsavelId == usuarioId).ToList();
        var contexto = await ContextoAsync(negocios, cancellationToken, comItens: true);
        var lista = new JsonArray();
        foreach (var negocio in negocios)
        {
            var json = SerializadorDoCrm.Negocio(negocio);
            json["items"] = new JsonArray(contexto.Itens(negocio.Id).Select(item => (JsonNode)SerializadorDoCrm.Item(item)).ToArray());
            json["stage"] = contexto.Etapa(negocio.EtapaId) is { } etapa ? SerializadorDoCrm.Subconjunto(etapa, "id", "name", "color") : null;
            json["board"] = contexto.Quadro(negocio.QuadroId) is { } quadro ? SerializadorDoCrm.Subconjunto(quadro, "id", "name", "isSalesFunnel") : null;
            json["customer"] = contexto.Cliente(negocio.ClienteId) is { } cliente ? SerializadorDoCrm.Subconjunto(cliente, "id", "name") : null;
            json["salesOrder"] = contexto.PedidoDoNegocio(negocio.Id) is { } pedido ? SerializadorDoCrm.Subconjunto(SerializadorDoCrm.Pedido(pedido), "id", "number", "quoteNumber", "status") : null;
            lista.Add(json);
        }
        return await ResponderAsync(new JsonObject { ["deals"] = lista }, cancellationToken);
    }

    public async Task<(Pedido Pedido, bool Criado)> GerarPedidoAsync(int negocioId, int empresaId, int? usuarioId, bool reaproveitar, CancellationToken cancellationToken)
    {
        var negocio = await db.Negocios.FirstOrDefaultAsync(item => item.Id == negocioId && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_NO_DEAL_FOUND");
        var existente = await PedidoAtivoAsync(negocio.PedidoId, empresaId, cancellationToken);
        if (existente is not null)
        {
            return reaproveitar ? (existente, false) : throw new AppException("ERR_PEDIDO_JA_GERADO", 409, new { orderId = existente.Id, number = existente.Numero });
        }
        if (!await db.Quadros.AnyAsync(item => item.Id == negocio.QuadroId && item.EhFunilDeVendas, cancellationToken)) throw new AppException("ERR_PEDIDO_FORA_DO_FUNIL");
        var itens = await db.ItensDeNegocio.AsNoTracking().Where(item => item.NegocioId == negocio.Id).OrderBy(item => item.Posicao).ThenBy(item => item.Id).ToListAsync(cancellationToken);
        if (itens.Count == 0) throw new AppException("ERR_PEDIDO_SEM_ITENS");
        var clienteId = negocio.ClienteId;
        if (clienteId is null && negocio.ContatoId is { } contato)
            clienteId = await db.Clientes.Where(item => item.ContatoId == contato && item.EmpresaId == empresaId).Select(item => (int?)item.Id).FirstOrDefaultAsync(cancellationToken);
        if (clienteId is null) throw new AppException("ERR_PEDIDO_SEM_CLIENTE", 400, new { contactId = negocio.ContatoId });

        var numero = await sequenciador.ProximoAsync(empresaId, "order", cancellationToken);
        var transacaoPropria = db.Database.CurrentTransaction is null;
        await using var transacao = transacaoPropria ? await db.Database.BeginTransactionAsync(cancellationToken) : null;
        var pedido = new Pedido
        {
            Numero = numero,
            NumeroDoOrcamento = negocio.NumeroDoOrcamento,
            NegocioId = negocio.Id,
            RaizId = negocio.RaizId ?? negocio.Id,
            Titulo = negocio.Titulo,
            ClienteId = clienteId,
            ContatoId = negocio.ContatoId,
            ResponsavelId = negocio.ResponsavelId,
            Valor = (decimal)itens.Sum(CalculoDeItem.Total),
            Desconto = negocio.Desconto,
            TipoDeDesconto = string.IsNullOrEmpty(negocio.TipoDeDesconto) ? "value" : negocio.TipoDeDesconto,
            CondicaoDePagamentoId = negocio.CondicaoDePagamentoId,
            Parcelas = negocio.Parcelas is 0 ? null : negocio.Parcelas,
            CondicaoDePagamento = string.IsNullOrEmpty(negocio.CondicaoDePagamento) ? null : negocio.CondicaoDePagamento,
            EntregaEm = negocio.EntregaEm,
            EntregaACombinar = negocio.EntregaACombinar,
            ModoDeEntrega = string.IsNullOrEmpty(negocio.ModoDeEntrega) ? null : negocio.ModoDeEntrega,
            Transportadora = string.IsNullOrEmpty(negocio.Transportadora) ? null : negocio.Transportadora,
            Observacoes = string.IsNullOrEmpty(negocio.Observacoes) ? null : negocio.Observacoes,
            Situacao = "open",
            AprovadoEm = Agora,
            EmpresaId = empresaId
        };
        db.Pedidos.Add(pedido);
        await db.SaveChangesAsync(cancellationToken);
        for (var posicao = 0; posicao < itens.Count; posicao++)
        {
            var item = itens[posicao];
            db.ItensDePedido.Add(new ItemDoPedido
            {
                Descricao = item.Descricao, Quantidade = item.Quantidade, Unidade = item.Unidade, PrecoUnitario = item.PrecoUnitario, Desconto = item.Desconto,
                Largura = item.Largura, Altura = item.Altura, ModoDeCobranca = item.ModoDeCobranca, MedidaMinima = item.MedidaMinima, CustoUnitario = item.CustoUnitario,
                Acabamentos = SemAcabamentos(item.Acabamentos) ? null : item.Acabamentos, Observacoes = item.Observacoes, Posicao = posicao, ProdutoId = item.ProdutoId,
                PedidoId = pedido.Id, EmpresaId = empresaId
            });
        }
        negocio.PedidoId = pedido.Id;
        negocio.ClienteId = clienteId;
        var cliente = await db.Clientes.FirstOrDefaultAsync(item => item.Id == clienteId && item.EmpresaId == empresaId && item.Situacao == "lead", cancellationToken);
        if (cliente is not null) cliente.Situacao = "active";
        Atividade("order_created", $"Pedido nº {numero}", negocio.Id, usuarioId, empresaId);
        await db.SaveChangesAsync(cancellationToken);
        if (transacao is not null) await transacao.CommitAsync(cancellationToken);
        return (pedido, true);
    }

    public async Task<JsonObject> CondicoesDePagamentoAsync(CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var condicoes = await db.CondicoesDePagamento.AsNoTracking().Where(item => item.EmpresaId == empresaId && item.Ativa)
            .OrderBy(item => item.Nome).Select(item => new { item.Id, item.Nome }).ToListAsync(cancellationToken);
        return new JsonObject { ["condicoes"] = new JsonArray(condicoes.Select(item => (JsonNode)new JsonObject { ["id"] = item.Id, ["name"] = item.Nome }).ToArray()) };
    }

    public static readonly IReadOnlyList<(string Id, string Rotulo, string Cor)> TiposDeTarefa =
    [
        ("contato", "Contato com cliente", "#2f6fb0"),
        ("orcamento", "Orçamento", "#7a5bd0"),
        ("arte", "Arte e aprovação", "#c2568f"),
        ("producao", "Produção", "#96690a"),
        ("compra", "Compra de material", "#0e7a70"),
        ("entrega", "Entrega ou retirada", "#1a7a55"),
        ("financeiro", "Financeiro", "#b23b30"),
        ("outro", "Outro", "#5c6675")
    ];

    public static string DescreverMotivo(string? motivo, string? detalhe)
    {
        var item = MotivosDePerda.FirstOrDefault(m => m.Id == motivo);
        var baseDoTexto = item.Id is not null ? item.Rotulo : (motivo ?? string.Empty).Trim();
        var extra = (detalhe ?? string.Empty).Trim();
        if (baseDoTexto.Length > 0 && extra.Length > 0) return $"{baseDoTexto} — {extra}";
        return baseDoTexto.Length > 0 ? baseDoTexto : extra;
    }

    private async Task<(Negocio? Novo, Quadro? Proximo)> AvancarAsync(
        Negocio negocio, EtapaDoFunil etapa, Quadro? quadroAtual, (Quadro Quadro, EtapaDoFunil Coluna)? destino, bool gerarProximo, string motivo, int usuarioId, int empresaId,
        CancellationToken cancellationToken)
    {
        var raiz = negocio.RaizId ?? negocio.Id;
        var saindoDoFunil = quadroAtual?.EhFunilDeVendas == true;
        var pedido = saindoDoFunil && destino is not null && gerarProximo
            ? (await GerarPedidoAsync(negocio.Id, empresaId, usuarioId, true, cancellationToken)).Pedido
            : null;
        if (etapa.EhGanho)
            await MarcarGanhoAsync(negocio, usuarioId, empresaId, quadroAtual is not null ? $"{quadroAtual.Nome} → {etapa.Nome}" : etapa.Nome, cancellationToken);

        if (destino is null)
        {
            negocio.EtapaId = etapa.Id;
            negocio.Situacao = "won";
            negocio.EncerradoEm = Agora;
            await db.SaveChangesAsync(cancellationToken);
            await MarcarGanhoAsync(negocio, usuarioId, empresaId, quadroAtual?.Nome ?? etapa.Nome, cancellationToken);
            return (null, null);
        }
        if (!gerarProximo)
        {
            negocio.EtapaId = etapa.Id;
            negocio.Situacao = "moved";
            negocio.ArquivadoEm = Agora;
            Atividade("board_done", quadroAtual?.Nome ?? etapa.Nome, negocio.Id, usuarioId, empresaId);
            await db.SaveChangesAsync(cancellationToken);
            return (null, null);
        }

        var (proximo, coluna) = destino.Value;
        Negocio novo;
        await using (var transacao = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            negocio.EtapaId = etapa.Id;
            negocio.Situacao = "moved";
            negocio.ArquivadoEm = Agora;
            await db.SaveChangesAsync(cancellationToken);
            await DeslocarAsync(empresaId, coluna.Id, 1, _ => true, cancellationToken);
            var perdido = coluna.Tipo == "lost";
            novo = new Negocio
            {
                Titulo = negocio.Titulo, Valor = negocio.Valor, PrevisaoDeFechamento = negocio.PrevisaoDeFechamento, Observacoes = negocio.Observacoes,
                ClienteId = negocio.ClienteId, ContatoId = negocio.ContatoId, ResponsavelId = negocio.ResponsavelId,
                NumeroDoOrcamento = negocio.NumeroDoOrcamento, NumeroDoPedido = pedido?.Numero ?? negocio.NumeroDoPedido, PedidoId = pedido?.Id ?? negocio.PedidoId,
                EtapaId = coluna.Id, QuadroId = proximo.Id, RaizId = raiz, AnteriorId = negocio.Id,
                Situacao = perdido ? "lost" : "open", MotivoDaPerda = perdido && motivo.Length > 0 ? motivo : null, EncerradoEm = perdido ? Agora : null,
                Ordem = 0, EmpresaId = empresaId
            };
            db.Negocios.Add(novo);
            await db.SaveChangesAsync(cancellationToken);
            await transacao.CommitAsync(cancellationToken);
        }
        var vinculos = await db.NegociosTickets.AsNoTracking().Where(item => item.NegocioId == negocio.Id).Select(item => item.TicketId).ToListAsync(cancellationToken);
        foreach (var ticketId in vinculos) db.NegociosTickets.Add(new NegocioTicket { NegocioId = novo.Id, TicketId = ticketId, CriadoEm = Agora, AtualizadoEm = Agora });
        var texto = $"{quadroAtual?.Nome ?? "?"} → {proximo.Nome}";
        Atividade("board_out", texto, negocio.Id, usuarioId, empresaId);
        Atividade("board_in", texto, novo.Id, usuarioId, empresaId);
        await db.SaveChangesAsync(cancellationToken);
        return (novo, proximo);
    }

    private async Task<(Quadro Quadro, EtapaDoFunil Coluna)?> ResolverDestinoAsync(EtapaDoFunil etapa, Quadro? quadroAtual, int empresaId, CancellationToken cancellationToken)
    {
        async Task<EtapaDoFunil?> Entrada(int quadroId) =>
            await db.EtapasDoFunil.AsNoTracking().Where(item => item.QuadroId == quadroId && item.EmpresaId == empresaId)
                .OrderByDescending(item => item.EhInicial).ThenBy(item => item.Ordem).ThenBy(item => item.Id).FirstOrDefaultAsync(cancellationToken);

        if (etapa.EtapaDestinoId is { } alvoId && alvoId != 0
            && await db.EtapasDoFunil.AsNoTracking().FirstOrDefaultAsync(item => item.Id == alvoId && item.EmpresaId == empresaId, cancellationToken) is { } coluna
            && await db.Quadros.AsNoTracking().FirstOrDefaultAsync(item => item.Id == coluna.QuadroId && item.EmpresaId == empresaId, cancellationToken) is { } quadroDaColuna)
        {
            return (quadroDaColuna, coluna);
        }
        if (etapa.QuadroDestinoId is { } quadroAlvo && quadroAlvo != 0
            && await db.Quadros.AsNoTracking().FirstOrDefaultAsync(item => item.Id == quadroAlvo && item.EmpresaId == empresaId, cancellationToken) is { } quadro
            && await Entrada(quadro.Id) is { } entrada)
        {
            return (quadro, entrada);
        }
        if (quadroAtual is null) return null;
        var proximo = await db.Quadros.AsNoTracking().Where(item => item.EmpresaId == empresaId && item.Ordem > quadroAtual.Ordem).OrderBy(item => item.Ordem).FirstOrDefaultAsync(cancellationToken);
        if (proximo is null) return null;
        return await Entrada(proximo.Id) is { } colunaDoProximo ? (proximo, colunaDoProximo) : null;
    }

    private async Task MarcarGanhoAsync(Negocio negocio, int? usuarioId, int empresaId, string? origem, CancellationToken cancellationToken)
    {
        if (negocio.GanhoEm is not null) return;
        negocio.GanhoEm = Agora;
        Atividade("won", origem, negocio.Id, usuarioId, empresaId);
        await db.SaveChangesAsync(cancellationToken);
    }

    private void Atividade(string tipo, string? corpo, int negocioId, int? usuarioId, int empresaId) =>
        db.AtividadesDeNegocio.Add(new AtividadeDoNegocio { Tipo = tipo, Corpo = corpo, NegocioId = negocioId, UsuarioId = usuarioId, EmpresaId = empresaId });

    private async Task<int> NovaPosicaoAsync(int etapaId, int empresaId, bool mudou, CancellationToken cancellationToken)
    {
        var total = await db.Negocios.CountAsync(item => item.EtapaId == etapaId && item.EmpresaId == empresaId && item.Situacao == "open", cancellationToken);
        return mudou ? total : Math.Max(total - 1, 0);
    }

    private Task DeslocarAsync(int empresaId, int? etapaId, int passo, System.Linq.Expressions.Expression<Func<Negocio, bool>> filtro, CancellationToken cancellationToken) =>
        db.Negocios.Where(item => item.EmpresaId == empresaId && item.EtapaId == etapaId && item.Situacao == "open").Where(filtro)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Ordem, item => item.Ordem + passo), cancellationToken);

    private Task<EtapaDoFunil?> PrimeiraEtapaAsync(int quadroId, int empresaId, CancellationToken cancellationToken) =>
        db.EtapasDoFunil.AsNoTracking().Where(item => item.QuadroId == quadroId && item.EmpresaId == empresaId)
            .OrderBy(item => item.Ordem).ThenBy(item => item.Id).FirstOrDefaultAsync(cancellationToken);

    public async Task<Pedido?> PedidoAtivoAsync(int? pedidoId, int empresaId, CancellationToken cancellationToken)
    {
        if (pedidoId is null) return null;
        var pedido = await db.Pedidos.FirstOrDefaultAsync(item => item.Id == pedidoId && item.EmpresaId == empresaId, cancellationToken);
        return pedido is { CanceladoEm: null } ? pedido : null;
    }

    private async Task<(int? Contato, int? Cliente)> ClienteDoTicketAsync(int? contatoId, int empresaId, CancellationToken cancellationToken)
    {
        if (contatoId is null or 0) return (null, null);
        var cliente = await db.Clientes.AsNoTracking().Where(item => item.ContatoId == contatoId && item.EmpresaId == empresaId).Select(item => (int?)item.Id).FirstOrDefaultAsync(cancellationToken);
        return (contatoId, cliente);
    }

    private static bool SemAcabamentos(string? texto) =>
        string.IsNullOrWhiteSpace(texto) || CalculoDeItem.Json(texto) is not { ValueKind: JsonValueKind.Array } lista || lista.GetArrayLength() == 0;

    private static bool Mudou(Negocio negocio, JsonObject corpo, string campo)
    {
        var atual = SerializadorDoCrm.Negocio(negocio)[campo];
        var novo = corpo[campo];
        if (novo is null || atual is null) return (novo?.ToJsonString() ?? "null") != (atual?.ToJsonString() ?? "null");
        double? ComoNumero(JsonNode valor) => valor.GetValueKind() switch
        {
            JsonValueKind.Number => valor.GetValue<double>(),
            JsonValueKind.String when double.TryParse(valor.GetValue<string>(), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) => n,
            _ => null
        };
        if (ComoNumero(novo) is { } n1 && ComoNumero(atual) is { } n2) return Math.Abs(n1 - n2) > 0.0001;
        return Bruto(novo) != Bruto(atual);
    }

    private static string Bruto(JsonNode valor) => valor.GetValueKind() == JsonValueKind.String ? valor.GetValue<string>() : valor.ToJsonString();

    private static void Aplicar(Negocio n, JsonObject corpo, string campo)
    {
        switch (campo)
        {
            case "title": n.Titulo = Texto(corpo, campo) ?? string.Empty; break;
            case "value": n.Valor = Decimal(corpo, campo) ?? 0; break;
            case "expectedCloseAt": n.PrevisaoDeFechamento = Data(corpo, campo); break;
            case "notes": n.Observacoes = Texto(corpo, campo); break;
            case "customerId": n.ClienteId = Inteiro(corpo, campo); break;
            case "contactId": n.ContatoId = Inteiro(corpo, campo); break;
            case "responsibleUserId": n.ResponsavelId = Inteiro(corpo, campo); break;
            case "lostReason": n.MotivoDaPerda = Texto(corpo, campo); break;
            case "deliveryAt": n.EntregaEm = Data(corpo, campo); break;
            case "deliveryToArrange": n.EntregaACombinar = corpo[campo]?.GetValueKind() == JsonValueKind.True; break;
            case "deliveryMode": n.ModoDeEntrega = Texto(corpo, campo); break;
            case "carrier": n.Transportadora = Texto(corpo, campo); break;
            case "paymentCondition": n.CondicaoDePagamento = Texto(corpo, campo); break;
            case "installments": n.Parcelas = Inteiro(corpo, campo); break;
            case "discount": n.Desconto = Decimal(corpo, campo) ?? 0; break;
            case "discountType": n.TipoDeDesconto = Texto(corpo, campo); break;
            case "origin": n.Origem = Texto(corpo, campo); break;
            case "paymentTermId": n.CondicaoDePagamentoId = Inteiro(corpo, campo); break;
            case "validUntil": n.ValidoAte = Data(corpo, campo); break;
        }
    }

    public static string? Texto(JsonObject corpo, string campo) => corpo[campo] switch
    {
        null => null,
        JsonValue valor when valor.GetValueKind() == JsonValueKind.String => valor.GetValue<string>(),
        JsonValue valor when valor.GetValueKind() == JsonValueKind.Null => null,
        var outro => outro.ToJsonString()
    };

    public static int? Inteiro(JsonObject corpo, string campo) => corpo[campo] switch
    {
        JsonValue valor when valor.GetValueKind() == JsonValueKind.Number && valor.TryGetValue<double>(out var n) => (int)n,
        JsonValue valor when valor.GetValueKind() == JsonValueKind.String && int.TryParse(valor.GetValue<string>(), out var n) => n,
        _ => null
    };

    public static decimal? Decimal(JsonObject corpo, string campo) => corpo[campo] switch
    {
        JsonValue valor when valor.GetValueKind() == JsonValueKind.Number => valor.GetValue<decimal>(),
        JsonValue valor when valor.GetValueKind() == JsonValueKind.String && decimal.TryParse(valor.GetValue<string>(), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) => n,
        _ => null
    };

    public static DateTimeOffset? Data(JsonObject corpo, string campo) =>
        Texto(corpo, campo) is { Length: > 0 } texto && DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var data) ? data : null;

    private static int? NaoZero(int? valor) => valor is 0 ? null : valor;

    private async Task<ContextoDoCrm> ContextoAsync(IReadOnlyList<Negocio> negocios, CancellationToken cancellationToken, bool comItens = false, bool comEtiquetas = false, bool completo = false)
    {
        var ids = negocios.Select(item => item.Id).ToList();
        var clientes = negocios.Select(item => item.ClienteId).OfType<int>().Distinct().ToList();
        var contatos = negocios.Select(item => item.ContatoId).OfType<int>().Distinct().ToList();
        var etapas = negocios.Select(item => item.EtapaId).OfType<int>().Distinct().ToList();
        var quadros = negocios.Select(item => item.QuadroId).OfType<int>().Distinct().ToList();
        var contexto = new ContextoDoCrm
        {
            Clientes = await db.Clientes.AsNoTracking().Where(item => clientes.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken),
            Contatos = await db.Contatos.AsNoTracking().Where(item => contatos.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken),
            Etapas = await db.EtapasDoFunil.AsNoTracking().Where(item => etapas.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken),
            Quadros = await db.Quadros.AsNoTracking().Where(item => quadros.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken),
            PedidosPorNegocio = (await db.Pedidos.AsNoTracking().Where(item => item.NegocioId != null && ids.Contains(item.NegocioId.Value)).OrderBy(item => item.Id).ToListAsync(cancellationToken))
                .GroupBy(item => item.NegocioId!.Value).ToDictionary(grupo => grupo.Key, grupo => grupo.First()),
            Anexos = (await db.AnexosDeNegocio.AsNoTracking().Where(item => ids.Contains(item.NegocioId) && item.Capa).OrderBy(item => item.Id).ToListAsync(cancellationToken))
                .GroupBy(item => item.NegocioId).ToDictionary(grupo => grupo.Key, grupo => (IReadOnlyList<Domain.Crm.AnexoDoNegocio>)grupo.ToList())
        };
        if (comItens)
        {
            contexto.ItensPorNegocio = (await db.ItensDeNegocio.AsNoTracking().Where(item => ids.Contains(item.NegocioId)).OrderBy(item => item.Posicao).ThenBy(item => item.Id).ToListAsync(cancellationToken))
                .GroupBy(item => item.NegocioId).ToDictionary(grupo => grupo.Key, grupo => (IReadOnlyList<ItemDoNegocio>)grupo.ToList());
        }
        if (comEtiquetas)
        {
            var vinculos = await db.EtiquetasDeNegocio.AsNoTracking().Where(item => ids.Contains(item.NegocioId)).ToListAsync(cancellationToken);
            var etiquetas = vinculos.Select(item => item.EtiquetaId).Distinct().ToList();
            var porId = await db.Etiquetas.AsNoTracking().Where(item => etiquetas.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
            contexto.EtiquetasPorNegocio = vinculos.GroupBy(item => item.NegocioId).ToDictionary(grupo => grupo.Key,
                grupo => grupo.Where(item => porId.ContainsKey(item.EtiquetaId)).Select(item => porId[item.EtiquetaId]).Select(etiqueta => new JsonObject { ["id"] = etiqueta.Id, ["name"] = etiqueta.Nome, ["color"] = etiqueta.Cor }).ToList());
        }
        if (completo)
        {
            var atividades = await db.AtividadesDeNegocio.AsNoTracking().Where(item => ids.Contains(item.NegocioId)).OrderByDescending(item => item.CriadoEm).ThenBy(item => item.Id).ToListAsync(cancellationToken);
            var vinculos = await db.NegociosTickets.AsNoTracking().Where(item => ids.Contains(item.NegocioId)).ToListAsync(cancellationToken);
            var tickets = vinculos.Select(item => item.TicketId).Distinct().ToList();
            var porTicket = await db.Tickets.AsNoTracking().Include(item => item.Contato).Include(item => item.Usuario).Where(item => tickets.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
            contexto.AtividadesPorNegocio = atividades.GroupBy(item => item.NegocioId).ToDictionary(grupo => grupo.Key, grupo => (IReadOnlyList<AtividadeDoNegocio>)grupo.ToList());
            contexto.TicketsPorNegocio = vinculos.GroupBy(item => item.NegocioId).ToDictionary(grupo => grupo.Key,
                grupo => (IReadOnlyList<Domain.Tickets.Ticket>)grupo.Where(item => porTicket.ContainsKey(item.TicketId)).Select(item => porTicket[item.TicketId]).ToList());
        }
        var pessoas = negocios.Select(item => item.ResponsavelId).OfType<int>()
            .Concat(contexto.AtividadesPorNegocio.Values.SelectMany(lista => lista).Select(item => item.UsuarioId).OfType<int>()).Distinct().ToList();
        contexto.Pessoas = await db.Usuarios.AsNoTracking().Where(item => pessoas.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
        return contexto;
    }

    private sealed class ContextoDoCrm
    {
        public Dictionary<int, Domain.Clientes.Cliente> Clientes { get; init; } = [];
        public Dictionary<int, Domain.Contatos.Contato> Contatos { get; init; } = [];
        public Dictionary<int, EtapaDoFunil> Etapas { get; init; } = [];
        public Dictionary<int, Quadro> Quadros { get; init; } = [];
        public Dictionary<int, Pedido> PedidosPorNegocio { get; init; } = [];
        public Dictionary<int, IReadOnlyList<AnexoDoNegocio>> Anexos { get; init; } = [];
        public Dictionary<int, IReadOnlyList<ItemDoNegocio>> ItensPorNegocio { get; set; } = [];
        public Dictionary<int, List<JsonObject>> EtiquetasPorNegocio { get; set; } = [];
        public Dictionary<int, IReadOnlyList<AtividadeDoNegocio>> AtividadesPorNegocio { get; set; } = [];
        public Dictionary<int, IReadOnlyList<Domain.Tickets.Ticket>> TicketsPorNegocio { get; set; } = [];
        public Dictionary<int, Domain.Usuarios.Usuario> Pessoas { get; set; } = [];

        public JsonObject? Cliente(int? id) => id is { } i && Clientes.TryGetValue(i, out var c) ? SerializadorDoCrm.Cliente(c) : null;
        public JsonObject? Contato(int? id, bool comFoto) => id is { } i && Contatos.TryGetValue(i, out var c) ? SerializadorDoCrm.Contato(c, comFoto) : null;
        public JsonObject? Pessoa(int? id) => id is { } i && Pessoas.TryGetValue(i, out var p) ? SerializadorDoCrm.Pessoa(p) : null;
        public JsonObject? Etapa(int? id) => id is { } i && Etapas.TryGetValue(i, out var e) ? SerializadorDoCrm.Etapa(e) : null;
        public JsonObject? Quadro(int? id) => id is { } i && Quadros.TryGetValue(i, out var q) ? SerializadorDoCrm.Quadro(q) : null;
        public Pedido? PedidoDoNegocio(int id) => PedidosPorNegocio.GetValueOrDefault(id);
        public IReadOnlyList<AnexoDoNegocio> Capas(int id) => Anexos.GetValueOrDefault(id) ?? [];
        public IReadOnlyList<ItemDoNegocio> Itens(int id) => ItensPorNegocio.GetValueOrDefault(id) ?? [];
        public JsonArray Etiquetas(int id) => new((EtiquetasPorNegocio.GetValueOrDefault(id) ?? []).Select(item => (JsonNode)item.DeepClone()).ToArray());
        public JsonArray Atividades(int id) => new((AtividadesPorNegocio.GetValueOrDefault(id) ?? [])
            .Select(item => (JsonNode)SerializadorDoCrm.Atividade(item, item.UsuarioId is { } u ? Pessoas.GetValueOrDefault(u) : null)).ToArray());
        public JsonArray Tickets(int id) => new((TicketsPorNegocio.GetValueOrDefault(id) ?? []).Select(item => (JsonNode)SerializadorDoCrm.TicketDoNegocio(item)).ToArray());
    }
}
