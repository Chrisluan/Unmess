using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Consistencia;
using Unmess.Application.Empresas;
using Unmess.Application.Permissoes;
using Unmess.Application.Usuarios;
using Unmess.Domain.Crm;

namespace Unmess.Application.Crm;

public sealed record EtapaResposta(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("color")] string Cor,
    [property: JsonPropertyName("order")] int Ordem,
    [property: JsonPropertyName("type")] string Tipo,
    [property: JsonPropertyName("isFinal")] bool Final,
    [property: JsonPropertyName("isInitial")] bool Inicial,
    [property: JsonPropertyName("targetBoardId")] int? QuadroDestinoId,
    [property: JsonPropertyName("targetStageId")] int? EtapaDestinoId,
    [property: JsonPropertyName("probability")] int Probabilidade,
    [property: JsonPropertyName("isWon")] bool Ganho,
    [property: JsonPropertyName("active")] bool Ativa,
    [property: JsonPropertyName("boardId")] int? QuadroId,
    [property: JsonPropertyName("companyId")] int EmpresaId,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CriadoEm,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset AtualizadoEm)
{
    public static EtapaResposta De(EtapaDoFunil etapa) => new(
        etapa.Id, etapa.Nome, etapa.Cor, etapa.Ordem, etapa.Tipo, etapa.EhFinal, etapa.EhInicial, etapa.QuadroDestinoId, etapa.EtapaDestinoId,
        etapa.Probabilidade, etapa.EhGanho, etapa.Ativa, etapa.QuadroId, etapa.EmpresaId, etapa.CriadoEm, etapa.AtualizadoEm);
}

public sealed record QuadroResposta(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("color")] string Cor,
    [property: JsonPropertyName("order")] int Ordem,
    [property: JsonPropertyName("isSalesFunnel")] bool FunilDeVendas,
    [property: JsonPropertyName("companyId")] int EmpresaId,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CriadoEm,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset AtualizadoEm,
    [property: JsonPropertyName("stages")] IReadOnlyList<EtapaResposta> Etapas)
{
    public static QuadroResposta De(Quadro quadro) => new(
        quadro.Id, quadro.Nome, quadro.Cor, quadro.Ordem, quadro.EhFunilDeVendas, quadro.EmpresaId, quadro.CriadoEm, quadro.AtualizadoEm,
        quadro.Etapas.OrderBy(etapa => etapa.Ordem).ThenBy(etapa => etapa.Id).Select(EtapaResposta.De).ToList());
}

public sealed record DadosDoQuadro
{
    [JsonPropertyName("name")] public string? Nome { get; init; }
    [JsonPropertyName("color")] public string? Cor { get; init; }
    [JsonPropertyName("isSalesFunnel")] public bool? FunilDeVendas { get; init; }
}

public sealed record DadosDaEtapa
{
    [JsonPropertyName("name")] public string? Nome { get; init; }
    [JsonPropertyName("color")] public string? Cor { get; init; }
    [JsonPropertyName("type")] public string? Tipo { get; init; }
    [JsonPropertyName("isFinal")] public bool? Final { get; init; }
    [JsonPropertyName("isInitial")] public bool? Inicial { get; init; }
    [JsonPropertyName("targetBoardId")] public JsonElement QuadroDestinoId { get; init; }
    [JsonPropertyName("targetStageId")] public JsonElement EtapaDestinoId { get; init; }
    [JsonPropertyName("probability")] public int? Probabilidade { get; init; }
    [JsonPropertyName("isWon")] public bool? Ganho { get; init; }
    [JsonPropertyName("active")] public bool? Ativa { get; init; }
    [JsonPropertyName("boardId")] public JsonElement QuadroId { get; init; }
}

public sealed record DadosDaOrdem
{
    [JsonPropertyName("boardIds")] public JsonElement Quadros { get; init; }
    [JsonPropertyName("stageIds")] public JsonElement Etapas { get; init; }
    [JsonPropertyName("boardId")] public JsonElement QuadroId { get; init; }
}

public sealed class QuadroService(
    IUnmessDbContext db,
    IUsuarioAtual usuarioAtual,
    ResolvedorDePermissoes permissoes,
    MotorDeConsistencia consistencia,
    IRealtimePublisher realtime)
{
    public async Task<IReadOnlyList<QuadroResposta>> ListarAsync(bool comEscopo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var quadros = await CarregarComSementeAsync(empresaId, cancellationToken);
        if (comEscopo)
        {
            var escopo = (await permissoes.ResolverAsync(usuarioAtual.Exigir().Id, cancellationToken)).Escopos.GetValueOrDefault("board");
            quadros = quadros.Where(quadro => escopo is not null && escopo.Alcanca(quadro.Id)).ToList();
        }
        return quadros.Select(QuadroResposta.De).ToList();
    }

    public async Task<QuadroResposta> CriarAsync(DadosDoQuadro dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        Validation.Required(dados.Nome, "name");
        if (await db.Quadros.AnyAsync(quadro => quadro.Nome == dados.Nome && quadro.EmpresaId == empresaId, cancellationToken))
        {
            throw new AppException("ERR_DUPLICATED_BOARD");
        }

        var ultimo = await db.Quadros.Where(quadro => quadro.EmpresaId == empresaId).OrderByDescending(quadro => quadro.Ordem)
            .Select(quadro => (int?)quadro.Ordem).FirstOrDefaultAsync(cancellationToken);
        var quadro = new Quadro
        {
            Nome = dados.Nome!,
            Cor = dados.Cor ?? "#2576d2",
            Ordem = ultimo is null ? 0 : ultimo.Value + 1,
            EmpresaId = empresaId,
            Etapas =
            [
                new EtapaDoFunil { Nome = "A fazer", Cor = "#90a4ae", Tipo = "open", EhInicial = true, Ordem = 0, EmpresaId = empresaId },
                new EtapaDoFunil { Nome = "Concluído", Cor = "#66bb6a", Tipo = "open", EhFinal = true, Ordem = 1, EmpresaId = empresaId }
            ]
        };
        db.Quadros.Add(quadro);
        await db.SaveChangesAsync(cancellationToken);

        var resposta = QuadroResposta.De(quadro);
        await realtime.ToCompanyAsync(empresaId, "board", new { action = "create", board = resposta }, cancellationToken);
        return resposta;
    }

    public async Task<QuadroResposta> AtualizarAsync(int id, DadosDoQuadro dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var quadro = await consistencia.ComConsistenciaAsync(empresaId, Gatilhos.Quadro, async () =>
        {
            var encontrado = await db.Quadros.Include(item => item.Etapas).FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken)
                ?? throw AppException.NotFound("ERR_NO_BOARD_FOUND");
            if (!string.IsNullOrEmpty(dados.Nome) && dados.Nome != encontrado.Nome
                && await db.Quadros.AnyAsync(item => item.Nome == dados.Nome && item.EmpresaId == empresaId && item.Id != id, cancellationToken))
            {
                throw new AppException("ERR_DUPLICATED_BOARD");
            }
            if (dados.FunilDeVendas == true)
            {
                await db.Quadros.Where(item => item.EmpresaId == empresaId && item.Id != id)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.EhFunilDeVendas, false), cancellationToken);
            }

            if (dados.Nome is not null) encontrado.Nome = dados.Nome;
            if (dados.Cor is not null) encontrado.Cor = dados.Cor;
            if (dados.FunilDeVendas is not null) encontrado.EhFunilDeVendas = dados.FunilDeVendas.Value;
            if (dados.FunilDeVendas == true)
            {
                var ativas = encontrado.Etapas.Where(etapa => etapa.Ativa).OrderBy(etapa => etapa.Ordem).ToList();
                if (!ativas.Any(etapa => etapa.EhGanho) && ativas.FirstOrDefault(etapa => etapa.EhFinal && etapa.Tipo != "lost") is { } fechamento)
                {
                    fechamento.EhGanho = true;
                }
            }
            await db.SaveChangesAsync(cancellationToken);
            return encontrado;
        }, cancellationToken);

        var resposta = QuadroResposta.De(quadro);
        await realtime.ToCompanyAsync(empresaId, "board", new { action = "update", board = resposta }, cancellationToken);
        return resposta;
    }

    public async Task<IReadOnlyList<QuadroResposta>> ReordenarAsync(DadosDaOrdem dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        if (dados.Quadros.ValueKind != JsonValueKind.Array)
        {
            throw new AppException("ERR_INVALID_BOARD_ORDER");
        }
        var ids = Ids(dados.Quadros);
        var quadros = await db.Quadros.Where(quadro => quadro.EmpresaId == empresaId).ToListAsync(cancellationToken);
        if (ids.Any(id => quadros.All(quadro => quadro.Id != id)))
        {
            throw AppException.NotFound("ERR_NO_BOARD_FOUND");
        }
        for (var indice = 0; indice < ids.Count; indice++)
        {
            quadros.First(quadro => quadro.Id == ids[indice]).Ordem = indice;
        }
        await db.SaveChangesAsync(cancellationToken);

        var resposta = await ListarAsync(comEscopo: false, cancellationToken);
        await realtime.ToCompanyAsync(empresaId, "board", new { action = "reorder", boards = resposta }, cancellationToken);
        return resposta;
    }

    public async Task RemoverAsync(int id, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        await consistencia.ComConsistenciaAsync(empresaId, Gatilhos.Quadro, async () =>
        {
            var quadro = await db.Quadros.FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken)
                ?? throw AppException.NotFound("ERR_NO_BOARD_FOUND");
            if (await db.Quadros.CountAsync(item => item.EmpresaId == empresaId, cancellationToken) <= 1)
            {
                throw new AppException("ERR_LAST_BOARD");
            }
            if (await db.Negocios.AnyAsync(negocio => negocio.QuadroId == id && negocio.EmpresaId == empresaId && negocio.Situacao == "open", cancellationToken))
            {
                throw new AppException("ERR_BOARD_NOT_EMPTY");
            }
            db.EtapasDoFunil.RemoveRange(await db.EtapasDoFunil.Where(etapa => etapa.QuadroId == id).ToListAsync(cancellationToken));
            db.Quadros.Remove(quadro);
            await db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
        await realtime.ToCompanyAsync(empresaId, "board", new { action = "delete", boardId = id.ToString(System.Globalization.CultureInfo.InvariantCulture) }, cancellationToken);
    }

    public async Task<IReadOnlyList<EtapaResposta>> ListarEtapasAsync(string? quadroId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        await CarregarComSementeAsync(empresaId, cancellationToken);
        var consulta = db.EtapasDoFunil.AsNoTracking().Where(etapa => etapa.EmpresaId == empresaId);
        if (!string.IsNullOrEmpty(quadroId) && int.TryParse(quadroId, out var quadro))
        {
            consulta = consulta.Where(etapa => etapa.QuadroId == quadro);
        }
        return (await consulta.OrderBy(etapa => etapa.QuadroId).ThenBy(etapa => etapa.Ordem).ThenBy(etapa => etapa.Id).ToListAsync(cancellationToken))
            .Select(EtapaResposta.De).ToList();
    }

    public async Task<EtapaResposta> CriarEtapaAsync(DadosDaEtapa dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        Validation.Required(dados.Nome, "name");
        var tipo = dados.Tipo ?? "open";
        if (tipo is not ("open" or "lost"))
        {
            throw new AppException("type must be one of the following values: open, lost");
        }
        if (Inteiro(dados.QuadroId) is not { } quadroId)
        {
            throw new AppException("boardId is a required field");
        }
        if (!await db.Quadros.AnyAsync(quadro => quadro.Id == quadroId && quadro.EmpresaId == empresaId, cancellationToken))
        {
            throw AppException.NotFound("ERR_NO_BOARD_FOUND");
        }
        if (await db.EtapasDoFunil.AnyAsync(etapa => etapa.Nome == dados.Nome && etapa.QuadroId == quadroId, cancellationToken))
        {
            throw new AppException("ERR_DUPLICATED_PIPELINE_STAGE");
        }

        var ultima = await db.EtapasDoFunil.Where(etapa => etapa.QuadroId == quadroId).OrderByDescending(etapa => etapa.Ordem)
            .Select(etapa => (int?)etapa.Ordem).FirstOrDefaultAsync(cancellationToken);
        var etapa = new EtapaDoFunil
        {
            Nome = dados.Nome!,
            Cor = dados.Cor ?? "#2576d2",
            Tipo = tipo,
            Ordem = ultima is null ? 0 : ultima.Value + 1,
            QuadroId = quadroId,
            EmpresaId = empresaId
        };
        db.EtapasDoFunil.Add(etapa);
        await db.SaveChangesAsync(cancellationToken);

        var resposta = EtapaResposta.De(etapa);
        await realtime.ToCompanyAsync(empresaId, "pipelineStage", new { action = "create", stage = resposta }, cancellationToken);
        return resposta;
    }

    public async Task<EtapaResposta> AtualizarEtapaAsync(int id, DadosDaEtapa dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        if (dados.Tipo is not null and not ("open" or "lost"))
        {
            throw new AppException("type must be one of the following values: open, lost");
        }

        var etapa = await consistencia.ComConsistenciaAsync(empresaId, Gatilhos.Etapa, async () =>
        {
            var encontrada = await db.EtapasDoFunil.FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken)
                ?? throw AppException.NotFound("ERR_NO_PIPELINE_STAGE_FOUND");
            if (!string.IsNullOrEmpty(dados.Nome) && dados.Nome != encontrada.Nome
                && await db.EtapasDoFunil.AnyAsync(item => item.Nome == dados.Nome && item.QuadroId == encontrada.QuadroId && item.Id != id, cancellationToken))
            {
                throw new AppException("ERR_DUPLICATED_PIPELINE_STAGE");
            }
            if ((dados.Final ?? encontrada.EhFinal) && (dados.Tipo ?? encontrada.Tipo) == "lost")
            {
                throw new AppException("ERR_FINAL_STAGE_CANNOT_BE_LOST");
            }
            if (dados.Inicial == true)
            {
                await db.EtapasDoFunil.Where(item => item.QuadroId == encontrada.QuadroId && item.Id != id)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.EhInicial, false), cancellationToken);
            }

            var etapaDestino = Inteiro(dados.EtapaDestinoId);
            if (etapaDestino is { } alvoId && alvoId != 0)
            {
                var alvo = await db.EtapasDoFunil.AsNoTracking().FirstOrDefaultAsync(item => item.Id == alvoId && item.EmpresaId == empresaId, cancellationToken)
                    ?? throw AppException.NotFound("ERR_NO_PIPELINE_STAGE_FOUND");
                if (alvo.QuadroId == encontrada.QuadroId)
                {
                    throw new AppException("ERR_STAGE_TARGET_SAME_BOARD");
                }
            }
            var quadroDestino = Inteiro(dados.QuadroDestinoId);
            if (quadroDestino is { } quadroAlvo && quadroAlvo != 0)
            {
                if (quadroAlvo == encontrada.QuadroId)
                {
                    throw new AppException("ERR_STAGE_TARGET_SAME_BOARD");
                }
                if (!await db.Quadros.AnyAsync(item => item.Id == quadroAlvo && item.EmpresaId == empresaId, cancellationToken))
                {
                    throw AppException.NotFound("ERR_NO_BOARD_FOUND");
                }
            }

            var tipoAntigo = encontrada.Tipo;
            if (dados.Nome is not null) encontrada.Nome = dados.Nome;
            if (dados.Cor is not null) encontrada.Cor = dados.Cor;
            if (dados.Tipo is not null) encontrada.Tipo = dados.Tipo;
            if (dados.Final is not null) encontrada.EhFinal = dados.Final.Value;
            if (dados.Inicial is not null) encontrada.EhInicial = dados.Inicial.Value;
            if (dados.QuadroDestinoId.ValueKind != JsonValueKind.Undefined) encontrada.QuadroDestinoId = quadroDestino;
            if (dados.EtapaDestinoId.ValueKind != JsonValueKind.Undefined) encontrada.EtapaDestinoId = etapaDestino;
            if (dados.Probabilidade is not null) encontrada.Probabilidade = dados.Probabilidade.Value;
            if (dados.Ganho is not null) encontrada.EhGanho = dados.Ganho.Value;
            if (dados.Ativa is not null) encontrada.Ativa = dados.Ativa.Value;
            await db.SaveChangesAsync(cancellationToken);

            if (dados.Tipo is not null && dados.Tipo != tipoAntigo)
            {
                var perdido = dados.Tipo == "lost";
                DateTimeOffset? encerradoEm = perdido ? DateTimeOffset.UtcNow : null;
                var negocios = await db.Negocios.Where(negocio => negocio.EtapaId == id && negocio.EmpresaId == empresaId && negocio.Situacao != "moved").ToListAsync(cancellationToken);
                foreach (var negocio in negocios)
                {
                    negocio.Situacao = perdido ? "lost" : "open";
                    negocio.EncerradoEm = encerradoEm;
                }
                await db.SaveChangesAsync(cancellationToken);
            }
            return encontrada;
        }, cancellationToken);

        var resposta = EtapaResposta.De(etapa);
        await realtime.ToCompanyAsync(empresaId, "pipelineStage", new { action = "update", stage = resposta }, cancellationToken);
        return resposta;
    }

    public async Task<IReadOnlyList<EtapaResposta>> ReordenarEtapasAsync(DadosDaOrdem dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        if (dados.Etapas.ValueKind != JsonValueKind.Array || Inteiro(dados.QuadroId) is not { } quadroId || quadroId == 0)
        {
            throw new AppException("ERR_INVALID_STAGE_ORDER");
        }
        var ids = Ids(dados.Etapas);
        var etapas = await db.EtapasDoFunil.Where(etapa => etapa.EmpresaId == empresaId && etapa.QuadroId == quadroId).ToListAsync(cancellationToken);
        if (ids.Any(id => etapas.All(etapa => etapa.Id != id)))
        {
            throw AppException.NotFound("ERR_NO_PIPELINE_STAGE_FOUND");
        }
        for (var indice = 0; indice < ids.Count; indice++)
        {
            etapas.First(etapa => etapa.Id == ids[indice]).Ordem = indice;
        }
        await db.SaveChangesAsync(cancellationToken);

        var resposta = etapas.OrderBy(etapa => etapa.Ordem).ThenBy(etapa => etapa.Id).Select(EtapaResposta.De).ToList();
        await realtime.ToCompanyAsync(empresaId, "pipelineStage", new { action = "reorder", stages = resposta }, cancellationToken);
        return resposta;
    }

    public async Task RemoverEtapaAsync(int id, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        await consistencia.ComConsistenciaAsync(empresaId, Gatilhos.Etapa, async () =>
        {
            var etapa = await db.EtapasDoFunil.FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken)
                ?? throw AppException.NotFound("ERR_NO_PIPELINE_STAGE_FOUND");
            if (await db.Negocios.AnyAsync(negocio => negocio.EtapaId == id && negocio.EmpresaId == empresaId && negocio.Situacao != "moved", cancellationToken))
            {
                throw new AppException("ERR_PIPELINE_STAGE_NOT_EMPTY");
            }
            if (await db.EtapasDoFunil.CountAsync(item => item.QuadroId == etapa.QuadroId, cancellationToken) <= 1)
            {
                throw new AppException("ERR_LAST_STAGE_IN_BOARD");
            }
            if (etapa.EhFinal && !await db.EtapasDoFunil.AnyAsync(item => item.QuadroId == etapa.QuadroId && item.EhFinal && item.Id != id, cancellationToken))
            {
                throw new AppException("ERR_CANNOT_DELETE_LAST_FINAL_STAGE");
            }
            if (etapa.EhInicial)
            {
                throw new AppException("ERR_CANNOT_DELETE_INITIAL_STAGE");
            }
            db.EtapasDoFunil.Remove(etapa);
            await db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
        await realtime.ToCompanyAsync(empresaId, "pipelineStage", new { action = "delete", stageId = id.ToString(System.Globalization.CultureInfo.InvariantCulture) }, cancellationToken);
    }

    private async Task<List<Quadro>> CarregarComSementeAsync(int empresaId, CancellationToken cancellationToken)
    {
        var quadros = await Carregar(empresaId, cancellationToken);
        if (quadros.Count > 0)
        {
            return quadros;
        }
        EmpresaService.CriarQuadrosPadrao(db, empresaId);
        await db.SaveChangesAsync(cancellationToken);
        return await Carregar(empresaId, cancellationToken);
    }

    private Task<List<Quadro>> Carregar(int empresaId, CancellationToken cancellationToken) =>
        db.Quadros.AsNoTracking().Include(quadro => quadro.Etapas).Where(quadro => quadro.EmpresaId == empresaId)
            .OrderBy(quadro => quadro.Ordem).ThenBy(quadro => quadro.Id).ToListAsync(cancellationToken);

    private static List<int> Ids(JsonElement lista) =>
        lista.EnumerateArray().Select(item => Inteiro(item) ?? -1).ToList();

    private static int? Inteiro(JsonElement valor) => valor.ValueKind switch
    {
        JsonValueKind.Number when valor.TryGetInt32(out var numero) => numero,
        JsonValueKind.String when int.TryParse(valor.GetString(), out var numero) => numero,
        _ => null
    };
}
