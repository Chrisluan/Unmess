using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Crm;
using Unmess.Application.Permissoes;
using Unmess.Application.Produtos;
using Unmess.Application.Usuarios;
using Unmess.Domain.Equipe;

namespace Unmess.Application.Equipe;

public sealed partial class ChatDaEquipeService(
    IUnmessDbContext db,
    IConsultasSql sql,
    IUsuarioAtual usuarioAtual,
    ResolvedorDePermissoes resolvedor,
    IRealtimePublisher realtime,
    TimeProvider relogio)
{
    private const int TamanhoMaximo = 4000;
    private const int PorPagina = 50;
    private const string CanalNaoEncontrado = "ERR_TEAM_CHANNEL_NOT_FOUND";

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacos();

    private int EmpresaId => usuarioAtual.EmpresaIdObrigatoria();

    private int Eu => usuarioAtual.Exigir().Id;

    public static string ChaveDaConversa(int a, int b) => a < b ? $"{a}:{b}" : $"{b}:{a}";

    public static IReadOnlyList<int> Participantes(CanalDaEquipe canal) =>
        (canal.ChaveDaConversa ?? string.Empty).Split(':')
            .Select(parte => int.TryParse(parte, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0)
            .Where(id => id > 0).ToList();

    public static JsonObject Json(MensagemDaEquipe mensagem) => new()
    {
        ["id"] = mensagem.Id,
        ["channelId"] = mensagem.CanalId,
        ["userId"] = mensagem.UsuarioId,
        ["user"] = mensagem.Usuario is { } usuario ? new JsonObject { ["id"] = usuario.Id, ["name"] = usuario.Nome } : null,
        ["body"] = mensagem.ApagadaEm is null ? mensagem.Texto : string.Empty,
        ["editedAt"] = SerializadorDoCrm.Data(mensagem.EditadaEm),
        ["deletedAt"] = SerializadorDoCrm.Data(mensagem.ApagadaEm),
        ["createdAt"] = SerializadorDoCrm.Data(mensagem.CriadoEm)
    };

    private static JsonObject Json(CanalDaEquipe canal) => new()
    {
        ["id"] = canal.Id,
        ["companyId"] = canal.EmpresaId,
        ["kind"] = canal.Tipo,
        ["name"] = canal.Nome,
        ["topic"] = canal.Topico,
        ["position"] = canal.Posicao,
        ["archived"] = canal.Arquivado,
        ["createdById"] = canal.CriadoPorId,
        ["createdAt"] = SerializadorDoCrm.Data(canal.CriadoEm),
        ["updatedAt"] = SerializadorDoCrm.Data(canal.AtualizadoEm)
    };

    private async Task EmitirAsync(CanalDaEquipe canal, string evento, object dados, CancellationToken cancellationToken)
    {
        if (canal.Tipo != "direct")
        {
            await realtime.ToCompanyAsync(canal.EmpresaId, evento, dados, cancellationToken);
            return;
        }
        foreach (var id in Participantes(canal))
        {
            await realtime.ToGroupAsync(RealtimeRooms.User(canal.EmpresaId, id), evento, dados, cancellationToken);
        }
    }

    public async Task<CanalDaEquipe> CanalAcessivelAsync(int canalId, int empresaId, int usuarioId, CancellationToken cancellationToken)
    {
        var canal = await db.CanaisDaEquipe.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == canalId && item.EmpresaId == empresaId && !item.Arquivado, cancellationToken);
        if (canal is null || canal.Tipo == "direct" && !Participantes(canal).Contains(usuarioId))
        {
            throw AppException.NotFound(CanalNaoEncontrado);
        }
        return canal;
    }

    private Task<CanalDaEquipe> MeuCanalAsync(int canalId, CancellationToken cancellationToken) =>
        CanalAcessivelAsync(canalId, EmpresaId, Eu, cancellationToken);

    private async Task<CanalDaEquipe> CanalAbertoAsync(int canalId, CancellationToken cancellationToken)
    {
        var empresaId = EmpresaId;
        return await db.CanaisDaEquipe.FirstOrDefaultAsync(
                   item => item.Id == canalId && item.EmpresaId == empresaId && item.Tipo == "channel" && !item.Arquivado, cancellationToken)
               ?? throw AppException.NotFound(CanalNaoEncontrado);
    }

    private async Task GarantirCanalGeralAsync(int empresaId, CancellationToken cancellationToken)
    {
        if (await db.CanaisDaEquipe.AnyAsync(item => item.EmpresaId == empresaId && item.Tipo == "channel", cancellationToken)) return;
        db.CanaisDaEquipe.Add(new CanalDaEquipe { EmpresaId = empresaId, Nome = "Geral", Topico = "Avisos e conversa de toda a equipe" });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<JsonArray> ListarCanaisAsync(CancellationToken cancellationToken)
    {
        var empresaId = EmpresaId;
        var eu = Eu;
        await GarantirCanalGeralAsync(empresaId, cancellationToken);

        var abertos = await db.CanaisDaEquipe.AsNoTracking()
            .Where(item => item.EmpresaId == empresaId && item.Tipo == "channel" && !item.Arquivado)
            .OrderBy(item => item.Posicao).ThenBy(item => item.Nome)
            .ToListAsync(cancellationToken);
        var inicio = $"{eu}:%";
        var fim = $"%:{eu}";
        var conversas = await db.CanaisDaEquipe.AsNoTracking()
            .Where(item => item.EmpresaId == empresaId && item.Tipo == "direct" && !item.Arquivado
                           && (EF.Functions.Like(item.ChaveDaConversa, inicio) || EF.Functions.Like(item.ChaveDaConversa, fim)))
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);

        List<CanalDaEquipe> canais = [.. abertos, .. conversas];
        if (canais.Count == 0) return [];

        var resumo = await sql.ConsultarAsync(
            $"""
             SELECT m.channelId AS channelId,
                    SUM(CASE WHEN m.id > COALESCE(mb.lastReadMessageId, 0)
                              AND (m.userId IS NULL OR m.userId <> @userId)
                              AND m.deletedAt IS NULL THEN 1 ELSE 0 END) AS unread,
                    MAX(m.id) AS lastId,
                    MAX(m.createdAt) AS lastAt
               FROM TeamMessages m
               LEFT JOIN TeamChannelMembers mb ON mb.channelId = m.channelId AND mb.userId = @userId
              WHERE m.companyId = @companyId AND m.channelId IN ({string.Join(",", canais.Select(item => item.Id))})
              GROUP BY m.channelId
             """,
            new Dictionary<string, object?> { ["userId"] = eu, ["companyId"] = empresaId }, cancellationToken);
        var porCanal = resumo.ToDictionary(linha => Convert.ToInt32(linha["channelId"], CultureInfo.InvariantCulture));

        var idsDosPares = conversas.Select(item => Outro(item, eu)).Where(id => id > 0).ToList();
        var pares = await db.Usuarios.AsNoTracking()
            .Where(item => item.EmpresaId == empresaId && idsDosPares.Contains(item.Id))
            .Select(item => new { item.Id, item.Nome, item.Online })
            .ToDictionaryAsync(item => item.Id, cancellationToken);

        var lista = new JsonArray();
        foreach (var canal in canais)
        {
            JsonObject? par = null;
            if (canal.Tipo == "direct")
            {
                if (!pares.TryGetValue(Outro(canal, eu), out var outro)) continue;
                par = new JsonObject { ["id"] = outro.Id, ["name"] = outro.Nome, ["online"] = outro.Online };
            }
            var linha = porCanal.GetValueOrDefault(canal.Id);
            lista.Add(new JsonObject
            {
                ["id"] = canal.Id,
                ["kind"] = canal.Tipo,
                ["name"] = canal.Nome,
                ["topic"] = canal.Topico,
                ["position"] = canal.Posicao,
                ["unread"] = Convert.ToInt32(linha?["unread"] ?? 0, CultureInfo.InvariantCulture),
                ["lastMessageId"] = Convert.ToInt32(linha?["lastId"] ?? 0, CultureInfo.InvariantCulture),
                ["lastMessageAt"] = linha?["lastAt"] is DateTime data
                    ? SerializadorDoCrm.Data(new DateTimeOffset(DateTime.SpecifyKind(data, DateTimeKind.Unspecified), Financeiro.Calendario.Fuso))
                    : null,
                ["peer"] = par
            });
        }
        return lista;
    }

    private static int Outro(CanalDaEquipe canal, int eu) => Participantes(canal).FirstOrDefault(id => id != eu);

    public async Task<JsonArray> ListarPessoasAsync(CancellationToken cancellationToken)
    {
        var empresaId = EmpresaId;
        var pessoas = await db.Usuarios.AsNoTracking().Where(item => item.EmpresaId == empresaId)
            .OrderBy(item => item.Nome)
            .Select(item => new { item.Id, item.Nome, item.Online, item.VistoPorUltimoEm })
            .ToListAsync(cancellationToken);
        return new JsonArray(pessoas.Select(item => (JsonNode?)new JsonObject
        {
            ["id"] = item.Id,
            ["name"] = item.Nome,
            ["online"] = item.Online,
            ["lastSeenAt"] = SerializadorDoCrm.Data(item.VistoPorUltimoEm)
        }).ToArray());
    }

    private static string ValidarNome(JsonNode? valor)
    {
        var limpo = Espacos().Replace((CorpoDoCatalogo.Texto(valor) ?? string.Empty).Trim(), " ");
        if (limpo.Length == 0) throw new AppException("ERR_TEAM_CHANNEL_NAME_REQUIRED");
        if (limpo.Length > 60) throw new AppException("ERR_TEAM_CHANNEL_NAME_TOO_LONG");
        return limpo;
    }

    private static string? ValidarTopico(JsonNode? valor)
    {
        var limpo = (CorpoDoCatalogo.Texto(valor) ?? string.Empty).Trim();
        return limpo.Length == 0 ? null : limpo[..Math.Min(200, limpo.Length)];
    }

    private static int? Posicao(JsonObject corpo) =>
        corpo.TryGetPropertyValue("position", out var valor) && CorpoDoCatalogo.Numero(valor) is var numero && double.IsFinite(numero)
            ? (int)Math.Round(numero, MidpointRounding.AwayFromZero)
            : null;

    private async Task ExigirNomeLivreAsync(string nome, int? ignorar, CancellationToken cancellationToken)
    {
        var empresaId = EmpresaId;
        if (await db.CanaisDaEquipe.AnyAsync(
                item => item.EmpresaId == empresaId && item.Tipo == "channel" && !item.Arquivado && item.Nome == nome && item.Id != (ignorar ?? 0), cancellationToken))
        {
            throw new AppException("ERR_TEAM_CHANNEL_DUPLICATED");
        }
    }

    public async Task<JsonObject> CriarCanalAsync(JsonObject corpo, CancellationToken cancellationToken)
    {
        var empresaId = EmpresaId;
        var nome = ValidarNome(corpo["name"]);
        await ExigirNomeLivreAsync(nome, null, cancellationToken);
        var ultima = await db.CanaisDaEquipe.Where(item => item.EmpresaId == empresaId && item.Tipo == "channel")
            .MaxAsync(item => (int?)item.Posicao, cancellationToken);

        var canal = new CanalDaEquipe
        {
            EmpresaId = empresaId,
            Nome = nome,
            Topico = ValidarTopico(corpo["topic"]),
            Posicao = Posicao(corpo) ?? (ultima ?? 0) + 1,
            CriadoPorId = Eu
        };
        db.CanaisDaEquipe.Add(canal);
        await db.SaveChangesAsync(cancellationToken);
        await EmitirAsync(canal, "teamChat:channel", new { action = "create", channelId = canal.Id }, cancellationToken);
        return Json(canal);
    }

    public async Task<JsonObject> EditarCanalAsync(int canalId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var canal = await CanalAbertoAsync(canalId, cancellationToken);
        if (corpo.TryGetPropertyValue("name", out var bruto))
        {
            var nome = ValidarNome(bruto);
            await ExigirNomeLivreAsync(nome, canal.Id, cancellationToken);
            canal.Nome = nome;
        }
        if (corpo.TryGetPropertyValue("topic", out var topico)) canal.Topico = ValidarTopico(topico);
        if (Posicao(corpo) is { } posicao) canal.Posicao = posicao;
        await db.SaveChangesAsync(cancellationToken);

        await EmitirAsync(canal, "teamChat:channel", new { action = "update", channelId = canal.Id }, cancellationToken);
        var json = Json(canal);
        json["directKey"] = canal.ChaveDaConversa;
        return json;
    }

    public async Task ArquivarCanalAsync(int canalId, CancellationToken cancellationToken)
    {
        var empresaId = EmpresaId;
        var canal = await CanalAbertoAsync(canalId, cancellationToken);
        if (await db.CanaisDaEquipe.CountAsync(item => item.EmpresaId == empresaId && item.Tipo == "channel" && !item.Arquivado, cancellationToken) <= 1)
        {
            throw new AppException("ERR_TEAM_CHANNEL_LAST");
        }
        canal.Arquivado = true;
        await db.SaveChangesAsync(cancellationToken);
        await EmitirAsync(canal, "teamChat:channel", new { action = "delete", channelId = canal.Id }, cancellationToken);
    }

    public async Task<JsonObject> AbrirConversaAsync(string outroTexto, CancellationToken cancellationToken)
    {
        var empresaId = EmpresaId;
        var eu = Eu;
        if (!int.TryParse(outroTexto, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var outroId) || outroId == 0 || outroId == eu)
        {
            throw new AppException("ERR_TEAM_DIRECT_INVALID");
        }
        if (!await db.Usuarios.AnyAsync(item => item.Id == outroId && item.EmpresaId == empresaId, cancellationToken))
        {
            throw AppException.NotFound("ERR_TEAM_DIRECT_INVALID");
        }

        var chave = ChaveDaConversa(eu, outroId);
        Task<CanalDaEquipe?> Procurar() =>
            db.CanaisDaEquipe.FirstOrDefaultAsync(item => item.EmpresaId == empresaId && item.ChaveDaConversa == chave, cancellationToken);

        var canal = await Procurar();
        if (canal is null)
        {
            canal = new CanalDaEquipe { EmpresaId = empresaId, Tipo = "direct", ChaveDaConversa = chave };
            db.CanaisDaEquipe.Add(canal);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                db.CanaisDaEquipe.Remove(canal);
                canal = await Procurar();
                if (canal is null) throw;
            }
        }
        if (canal.Arquivado)
        {
            canal.Arquivado = false;
            await db.SaveChangesAsync(cancellationToken);
        }
        await EmitirAsync(canal, "teamChat:channel", new { action = "create", channelId = canal.Id }, cancellationToken);
        return new JsonObject { ["id"] = canal.Id };
    }

    public async Task<JsonArray> ListarMensagensAsync(int canalId, string? antesDe, CancellationToken cancellationToken)
    {
        var canal = await MeuCanalAsync(canalId, cancellationToken);
        var consulta = db.MensagensDaEquipe.AsNoTracking().Include(item => item.Usuario).Where(item => item.CanalId == canal.Id);
        var limite = CorpoDoCatalogo.Numero(JsonValue.Create(antesDe));
        if (double.IsFinite(limite) && limite != 0)
        {
            var teto = (long)Math.Ceiling(limite);
            consulta = consulta.Where(item => item.Id < teto);
        }
        var mensagens = await consulta.OrderByDescending(item => item.Id).Take(PorPagina).ToListAsync(cancellationToken);
        mensagens.Reverse();
        return new JsonArray(mensagens.Select(item => (JsonNode?)Json(item)).ToArray());
    }

    private static string ValidarTexto(JsonNode? valor)
    {
        var limpo = (CorpoDoCatalogo.Texto(valor) ?? string.Empty).Replace("\r\n", "\n").Trim();
        if (limpo.Length == 0) throw new AppException("ERR_TEAM_MESSAGE_EMPTY");
        if (limpo.Length > TamanhoMaximo) throw new AppException("ERR_TEAM_MESSAGE_TOO_LONG");
        return limpo;
    }

    public async Task<JsonObject> EnviarAsync(int canalId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var canal = await MeuCanalAsync(canalId, cancellationToken);
        var eu = Eu;
        var mensagem = new MensagemDaEquipe { EmpresaId = canal.EmpresaId, CanalId = canal.Id, UsuarioId = eu, Texto = ValidarTexto(corpo["body"]) };
        db.MensagensDaEquipe.Add(mensagem);
        await db.SaveChangesAsync(cancellationToken);
        await MarcarLidoAteAsync(canal.Id, eu, mensagem.Id, cancellationToken);

        mensagem.Usuario = await db.Usuarios.FirstOrDefaultAsync(item => item.Id == eu, cancellationToken);
        var json = Json(mensagem);
        await EmitirAsync(canal, "teamChat:message", new { action = "create", message = json }, cancellationToken);
        return json;
    }

    private async Task<MensagemDaEquipe> MensagemAsync(int mensagemId, CancellationToken cancellationToken)
    {
        var empresaId = EmpresaId;
        var mensagem = await db.MensagensDaEquipe.Include(item => item.Usuario).Include(item => item.Canal)
            .FirstOrDefaultAsync(item => item.Id == mensagemId && item.EmpresaId == empresaId, cancellationToken);
        return mensagem is null || mensagem.ApagadaEm is not null ? throw AppException.NotFound("ERR_TEAM_MESSAGE_NOT_FOUND") : mensagem;
    }

    public async Task<JsonObject> EditarMensagemAsync(int mensagemId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var mensagem = await MensagemAsync(mensagemId, cancellationToken);
        if (mensagem.UsuarioId != Eu) throw AppException.Forbidden("ERR_TEAM_MESSAGE_NOT_YOURS");
        mensagem.Texto = ValidarTexto(corpo["body"]);
        mensagem.EditadaEm = relogio.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);

        var json = Json(mensagem);
        await EmitirAsync(mensagem.Canal!, "teamChat:message", new { action = "update", message = json }, cancellationToken);
        return json;
    }

    public async Task ApagarMensagemAsync(int mensagemId, CancellationToken cancellationToken)
    {
        var eu = Eu;
        var mensagem = await MensagemAsync(mensagemId, cancellationToken);
        var pode = mensagem.UsuarioId == eu
                   || mensagem.Canal!.Tipo == "channel" && await resolvedor.PossuiAsync(eu, "teamChat:manage", cancellationToken);
        if (!pode) throw AppException.Forbidden("ERR_TEAM_MESSAGE_NOT_YOURS");
        mensagem.ApagadaEm = relogio.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
        await EmitirAsync(mensagem.Canal!, "teamChat:message", new { action = "update", message = Json(mensagem) }, cancellationToken);
    }

    public async Task<JsonObject> MarcarLidoAsync(int canalId, CancellationToken cancellationToken)
    {
        var canal = await MeuCanalAsync(canalId, cancellationToken);
        var eu = Eu;
        var ultima = await db.MensagensDaEquipe.Where(item => item.CanalId == canal.Id).MaxAsync(item => (int?)item.Id, cancellationToken) ?? 0;
        var ate = await MarcarLidoAteAsync(canal.Id, eu, ultima, cancellationToken);
        await realtime.ToGroupAsync(RealtimeRooms.User(canal.EmpresaId, eu), "teamChat:read", new { channelId = canal.Id, lastReadMessageId = ate }, cancellationToken);
        return new JsonObject { ["lastReadMessageId"] = ate };
    }

    private async Task<int> MarcarLidoAteAsync(int canalId, int usuarioId, int ate, CancellationToken cancellationToken)
    {
        Task<int?> Lida() => db.MembrosDosCanais.AsNoTracking()
            .Where(item => item.CanalId == canalId && item.UsuarioId == usuarioId)
            .Select(item => (int?)item.UltimaMensagemLida).FirstOrDefaultAsync(cancellationToken);

        var lida = await Lida();
        if (lida is null)
        {
            var membro = new MembroDoCanal { CanalId = canalId, UsuarioId = usuarioId, UltimaMensagemLida = ate };
            db.MembrosDosCanais.Add(membro);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return ate;
            }
            catch (DbUpdateException)
            {
                db.MembrosDosCanais.Remove(membro);
                lida = await Lida();
                if (lida is null) throw;
            }
        }

        var agora = relogio.GetUtcNow();
        await db.MembrosDosCanais
            .Where(item => item.CanalId == canalId && item.UsuarioId == usuarioId && item.UltimaMensagemLida < ate)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.UltimaMensagemLida, ate).SetProperty(item => item.AtualizadoEm, agora), cancellationToken);
        return Math.Max(lida.Value, ate);
    }
}
