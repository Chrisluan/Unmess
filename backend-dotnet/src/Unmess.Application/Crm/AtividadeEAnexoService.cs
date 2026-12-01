using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Usuarios;
using Unmess.Domain.Crm;

namespace Unmess.Application.Crm;

public sealed class AtividadeService(IUnmessDbContext db, IUsuarioAtual usuarioAtual, IRealtimePublisher realtime)
{
    private static readonly string[] TiposManuais = ["note", "task"];

    public async Task<JsonObject> CriarAsync(int negocioId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var texto = NegocioService.Texto(corpo, "body");
        if (corpo["body"] is null || corpo["body"]!.GetValueKind() == JsonValueKind.Null || texto == string.Empty) throw new AppException("body is a required field");
        var tipoInformado = corpo["type"];
        if (tipoInformado is not null && tipoInformado.GetValueKind() != JsonValueKind.Null && !TiposManuais.Contains(NegocioService.Texto(corpo, "type")))
            throw new AppException("type must be one of the following values: note, task");
        var tipo = NegocioService.Texto(corpo, "type") ?? "note";

        var negocio = await db.Negocios.AsNoTracking().FirstOrDefaultAsync(item => item.Id == negocioId && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_NO_DEAL_FOUND");
        var tipoDeTarefa = NegocioService.Texto(corpo, "taskKind");
        if (!string.IsNullOrEmpty(tipoDeTarefa) && NegocioService.TiposDeTarefa.All(item => item.Id != tipoDeTarefa)) throw new AppException("ERR_INVALID_TASK_KIND");

        var atividade = new AtividadeDoNegocio
        {
            Tipo = tipo,
            Corpo = texto,
            VenceEm = tipo == "task" ? NegocioService.Data(corpo, "dueAt") : null,
            TipoDeTarefa = tipo == "task" && !string.IsNullOrEmpty(tipoDeTarefa) ? tipoDeTarefa : null,
            NegocioId = negocio.Id,
            UsuarioId = usuarioAtual.Exigir().Id,
            EmpresaId = empresaId
        };
        db.AtividadesDeNegocio.Add(atividade);
        await db.SaveChangesAsync(cancellationToken);
        return await PublicarAsync("create", atividade, empresaId, cancellationToken);
    }

    public async Task<JsonObject> AtualizarAsync(int atividadeId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var atividade = await EditavelAsync(atividadeId, empresaId, cancellationToken);
        if (corpo.ContainsKey("body")) atividade.Corpo = NegocioService.Texto(corpo, "body");
        if (corpo.ContainsKey("dueAt")) atividade.VenceEm = NegocioService.Data(corpo, "dueAt");
        if (corpo.ContainsKey("done")) atividade.FeitaEm = Verdadeiro(corpo["done"]) ? DateTimeOffset.UtcNow : null;
        await db.SaveChangesAsync(cancellationToken);
        return await PublicarAsync("update", atividade, empresaId, cancellationToken);
    }

    public async Task RemoverAsync(int atividadeId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var atividade = await EditavelAsync(atividadeId, empresaId, cancellationToken);
        db.AtividadesDeNegocio.Remove(atividade);
        await db.SaveChangesAsync(cancellationToken);
        await realtime.ToGroupAsync(RealtimeRooms.Company(empresaId), "dealActivity",
            new { action = "delete", activityId = atividadeId.ToString(CultureInfo.InvariantCulture) }, cancellationToken);
    }

    private static bool Verdadeiro(JsonNode? valor) => valor switch
    {
        null => false,
        JsonValue v when v.GetValueKind() == JsonValueKind.True => true,
        JsonValue v when v.GetValueKind() == JsonValueKind.Number => v.GetValue<double>() != 0,
        JsonValue v when v.GetValueKind() == JsonValueKind.String => v.GetValue<string>().Length > 0,
        JsonObject or JsonArray => true,
        _ => false
    };

    private async Task<AtividadeDoNegocio> EditavelAsync(int atividadeId, int empresaId, CancellationToken cancellationToken)
    {
        var atividade = await db.AtividadesDeNegocio.FirstOrDefaultAsync(item => item.Id == atividadeId && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_NO_DEAL_ACTIVITY_FOUND");
        if (!TiposManuais.Contains(atividade.Tipo)) throw new AppException("ERR_DEAL_ACTIVITY_NOT_EDITABLE");
        return atividade;
    }

    private async Task<JsonObject> PublicarAsync(string acao, AtividadeDoNegocio atividade, int empresaId, CancellationToken cancellationToken)
    {
        var salva = await db.AtividadesDeNegocio.AsNoTracking().FirstAsync(item => item.Id == atividade.Id, cancellationToken);
        var usuario = salva.UsuarioId is { } id ? await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, cancellationToken) : null;
        var json = SerializadorDoCrm.Atividade(salva, usuario);
        await realtime.ToGroupAsync(RealtimeRooms.Company(empresaId), "dealActivity", new JsonObject { ["action"] = acao, ["activity"] = json.DeepClone() }, cancellationToken);
        return json;
    }
}

public sealed class AnexoService(IUnmessDbContext db, IUsuarioAtual usuarioAtual, IFileStorage arquivos, NegocioService negocios, TimeProvider relogio)
{
    private static readonly Dictionary<string, string> TiposPorExtensao = new()
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".gif"] = "image/gif", [".webp"] = "image/webp",
        [".pdf"] = "application/pdf", [".mp4"] = "video/mp4", [".ogg"] = "audio/ogg", [".mp3"] = "audio/mpeg"
    };

    private async Task<Negocio> NegocioAsync(int negocioId, int empresaId, CancellationToken cancellationToken) =>
        await db.Negocios.AsNoTracking().FirstOrDefaultAsync(item => item.Id == negocioId && item.EmpresaId == empresaId, cancellationToken)
        ?? throw AppException.NotFound("ERR_NO_DEAL_FOUND");

    private async Task AvisarQuadroAsync(int negocioId, int empresaId, CancellationToken cancellationToken)
    {
        var json = await negocios.MostrarJsonAsync(negocioId, empresaId, cancellationToken);
        await negocios.EmitirAsync(empresaId, new JsonObject { ["action"] = "update", ["deal"] = json }, cancellationToken);
    }

    public async Task<JsonObject> ListarAsync(int negocioId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var negocio = await NegocioAsync(negocioId, empresaId, cancellationToken);
        var anexos = await db.AnexosDeNegocio.AsNoTracking().Where(item => item.NegocioId == negocio.Id && item.EmpresaId == empresaId)
            .OrderByDescending(item => item.Capa).ThenByDescending(item => item.CriadoEm).ThenByDescending(item => item.Id).ToListAsync(cancellationToken);
        var ids = anexos.Select(item => item.EnviadoPorId).OfType<int>().Distinct().ToList();
        var pessoas = await db.Usuarios.AsNoTracking().Where(item => ids.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
        return new JsonObject
        {
            ["attachments"] = new JsonArray(anexos.Select(anexo =>
            {
                var json = SerializadorDoCrm.Anexo(anexo);
                json["uploadedBy"] = anexo.EnviadoPorId is { } id && pessoas.TryGetValue(id, out var pessoa) ? SerializadorDoCrm.Pessoa(pessoa) : null;
                return (JsonNode)json;
            }).ToArray())
        };
    }

    public async Task<JsonObject> EnviarAsync(int negocioId, IReadOnlyList<ArquivoEnviado> enviados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var negocio = await NegocioAsync(negocioId, empresaId, cancellationToken);
        if (enviados.Count == 0) throw new AppException("ERR_NO_FILE_UPLOADED");
        foreach (var arquivo in enviados) arquivos.ExigirTipoPermitido(arquivo.TipoDeConteudo);
        var salvos = new List<(ArquivoEnviado Arquivo, string Nome)>();
        foreach (var arquivo in enviados) salvos.Add((arquivo, await arquivos.SalvarAsync(arquivo, cancellationToken)));
        var criados = await CriarAsync(negocio.Id, empresaId, salvos.Select(item => (item.Arquivo.NomeOriginal, item.Nome, item.Arquivo.TipoDeConteudo, (int)item.Arquivo.Tamanho)).ToList(), null, cancellationToken);
        await AvisarQuadroAsync(negocio.Id, empresaId, cancellationToken);
        return new JsonObject { ["attachments"] = new JsonArray(criados.Select(item => (JsonNode)SerializadorDoCrm.Anexo(item)).ToArray()) };
    }

    private async Task<List<AnexoDoNegocio>> CriarAsync(int negocioId, int empresaId, IReadOnlyList<(string Original, string Nome, string Tipo, int Tamanho)> lista, string? mensagemId,
        CancellationToken cancellationToken)
    {
        var capaPendente = !await db.AnexosDeNegocio.AnyAsync(item => item.NegocioId == negocioId && item.EmpresaId == empresaId && item.Capa, cancellationToken);
        var criados = new List<AnexoDoNegocio>();
        foreach (var (original, nome, tipo, tamanho) in lista)
        {
            var viraCapa = capaPendente && tipo.StartsWith("image/", StringComparison.Ordinal);
            if (viraCapa) capaPendente = false;
            var anexo = new AnexoDoNegocio
            {
                NegocioId = negocioId, EmpresaId = empresaId, EnviadoPorId = usuarioAtual.Exigir().Id, Nome = original, NomeDoArquivo = nome,
                TipoDeConteudo = tipo, Tamanho = tamanho, Capa = viraCapa, MensagemDeOrigemId = mensagemId
            };
            db.AnexosDeNegocio.Add(anexo);
            await db.SaveChangesAsync(cancellationToken);
            criados.Add(anexo);
        }
        return criados;
    }

    public async Task<JsonObject> MidiasDaConversaAsync(int negocioId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var negocio = await NegocioAsync(negocioId, empresaId, cancellationToken);
        var tickets = await db.NegociosTickets.AsNoTracking().Where(item => item.NegocioId == negocio.Id).Select(item => item.TicketId).ToListAsync(cancellationToken);
        if (tickets.Count == 0) return new JsonObject { ["midias"] = new JsonArray() };
        var importadas = (await db.AnexosDeNegocio.AsNoTracking().Where(item => item.NegocioId == negocio.Id && item.MensagemDeOrigemId != null)
            .Select(item => item.MensagemDeOrigemId!).ToListAsync(cancellationToken)).ToHashSet();
        var mensagens = await db.Mensagens.AsNoTracking().Where(item => tickets.Contains(item.TicketId) && item.ArquivoDeMidia != null)
            .OrderByDescending(item => item.CriadoEm).Take(60).ToListAsync(cancellationToken);
        return new JsonObject
        {
            ["midias"] = new JsonArray(mensagens.Select(mensagem => (JsonNode)new JsonObject
            {
                ["id"] = mensagem.Id,
                ["mediaUrl"] = SerializadorDoCrm.Arquivo(mensagem.ArquivoDeMidia),
                ["mediaType"] = mensagem.TipoDeMidia,
                ["body"] = mensagem.Corpo,
                ["fromMe"] = mensagem.DeMim,
                ["createdAt"] = SerializadorDoCrm.Data(mensagem.CriadoEm),
                ["jaImportada"] = importadas.Contains(mensagem.Id)
            }).ToArray())
        };
    }

    public async Task<JsonObject> ImportarAsync(int negocioId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var negocio = await NegocioAsync(negocioId, empresaId, cancellationToken);
        var mensagemId = NegocioService.Texto(corpo, "messageId");
        var mensagem = mensagemId is null ? null : await db.Mensagens.AsNoTracking().Include(item => item.Ticket).FirstOrDefaultAsync(item => item.Id == mensagemId, cancellationToken);
        if (mensagem is null || mensagem.Ticket?.EmpresaId != empresaId) throw AppException.NotFound("ERR_NO_MESSAGE_FOUND");
        if (string.IsNullOrEmpty(mensagem.ArquivoDeMidia)) throw new AppException("ERR_MESSAGE_HAS_NO_MEDIA");
        var nomeEmDisco = Path.GetFileName(mensagem.ArquivoDeMidia.Replace('\\', '/'));
        if (string.IsNullOrEmpty(nomeEmDisco)) throw new AppException("ERR_INVALID_MEDIA_PATH");
        var origem = arquivos.CaminhoCompleto(nomeEmDisco);
        if (!File.Exists(origem)) throw AppException.NotFound("ERR_MEDIA_FILE_MISSING");
        var extensao = Path.GetExtension(nomeEmDisco).ToLowerInvariant();
        var destino = $"{relogio.GetUtcNow().ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture)}-{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16))}{extensao}";
        File.Copy(origem, arquivos.CaminhoCompleto(destino));
        var tipo = mensagem.TipoDeMidia?.Contains('/') == true ? mensagem.TipoDeMidia : TiposPorExtensao.GetValueOrDefault(extensao, "application/octet-stream");
        var original = mensagem.Corpo?.Trim() is { Length: > 0 } corpoDaMensagem ? corpoDaMensagem : nomeEmDisco;
        var criado = (await CriarAsync(negocio.Id, empresaId, [(original, destino, tipo, (int)new FileInfo(origem).Length)], mensagem.Id, cancellationToken))[0];
        await AvisarQuadroAsync(negocio.Id, empresaId, cancellationToken);
        return new JsonObject { ["attachment"] = SerializadorDoCrm.Anexo(criado) };
    }

    public async Task<JsonObject> DefinirCapaAsync(int negocioId, int anexoId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var anexo = await db.AnexosDeNegocio.FirstOrDefaultAsync(item => item.Id == anexoId && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_NO_ATTACHMENT_FOUND");
        await db.AnexosDeNegocio.Where(item => item.NegocioId == anexo.NegocioId && item.EmpresaId == empresaId && item.Capa)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Capa, false), cancellationToken);
        anexo.Capa = true;
        await db.SaveChangesAsync(cancellationToken);
        await AvisarQuadroAsync(negocioId, empresaId, cancellationToken);
        return new JsonObject { ["attachment"] = SerializadorDoCrm.Anexo(anexo) };
    }

    public async Task RemoverAsync(int negocioId, int anexoId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var anexo = await db.AnexosDeNegocio.FirstOrDefaultAsync(item => item.Id == anexoId && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("ERR_NO_ATTACHMENT_FOUND");
        var (dono, eraCapa) = (anexo.NegocioId, anexo.Capa);
        db.AnexosDeNegocio.Remove(anexo);
        await db.SaveChangesAsync(cancellationToken);
        arquivos.Remover(Path.GetFileName(anexo.NomeDoArquivo));
        if (eraCapa)
        {
            var proxima = await db.AnexosDeNegocio.Where(item => item.NegocioId == dono && item.EmpresaId == empresaId)
                .OrderByDescending(item => item.CriadoEm).ThenByDescending(item => item.Id).FirstOrDefaultAsync(cancellationToken);
            if (proxima is not null && proxima.TipoDeConteudo.StartsWith("image/", StringComparison.Ordinal))
            {
                proxima.Capa = true;
                await db.SaveChangesAsync(cancellationToken);
            }
        }
        await AvisarQuadroAsync(negocioId, empresaId, cancellationToken);
    }
}
