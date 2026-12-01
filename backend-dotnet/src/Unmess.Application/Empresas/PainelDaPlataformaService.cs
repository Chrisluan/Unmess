using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Unmess.Application.Common;
using Unmess.Application.Crm;
using Unmess.Application.Permissoes;
using Unmess.Application.Produtos;
using Unmess.Application.Usuarios;
using Unmess.Domain.Usuarios;

namespace Unmess.Application.Empresas;

public sealed class PainelDaPlataformaService(
    IUnmessDbContext db,
    IConsultasSql sql,
    AcessoService acesso,
    ResolvedorDePermissoes resolvedor,
    TimeProvider relogio,
    ILogger<PainelDaPlataformaService> logger)
{
    private static readonly string[] Situacoes = ["active", "suspended", "canceled"];

    private async Task ExigirEmpresaAsync(int empresaId, CancellationToken cancellationToken)
    {
        if (!await db.Empresas.AnyAsync(empresa => empresa.Id == empresaId, cancellationToken))
        {
            throw AppException.NotFound(EmpresaService.ErroEmpresaNaoEncontrada);
        }
    }

    public async Task<JsonArray> UsuariosAsync(int empresaId, CancellationToken cancellationToken)
    {
        await ExigirEmpresaAsync(empresaId, cancellationToken);

        var usuarios = await db.Usuarios.AsNoTracking().Include(usuario => usuario.Cargo)
            .Where(usuario => usuario.EmpresaId == empresaId)
            .ToListAsync(cancellationToken);
        var ids = usuarios.Select(usuario => usuario.Id).ToList();
        var filas = ids.Count == 0
            ? []
            : await sql.ConsultarAsync(
                $"SELECT q.id, q.name, uq.userId, uq.queueId, uq.createdAt, uq.updatedAt FROM UserQueues uq JOIN Queues q ON q.id = uq.queueId WHERE uq.userId IN ({string.Join(",", ids)}) ORDER BY q.id",
                new Dictionary<string, object?>(), cancellationToken);

        var ordenados = usuarios
            .OrderBy(usuario => usuario.Cargo is null ? 1 : 0)
            .ThenByDescending(usuario => usuario.Cargo?.Sistema ?? false)
            .ThenBy(usuario => usuario.Nome, StringComparer.Ordinal);

        return new JsonArray(ordenados.Select(usuario => (JsonNode?)new JsonObject
        {
            ["id"] = usuario.Id,
            ["name"] = usuario.Nome,
            ["email"] = usuario.Email,
            ["profile"] = usuario.Perfil,
            ["roleId"] = usuario.CargoId,
            ["accessExceptions"] = usuario.ExcecoesDeAcesso,
            ["online"] = usuario.Online,
            ["lastSeenAt"] = SerializadorDoCrm.Data(usuario.VistoPorUltimoEm),
            ["createdAt"] = SerializadorDoCrm.Data(usuario.CriadoEm),
            ["queues"] = new JsonArray(filas.Where(fila => Convert.ToInt32(fila["userId"]) == usuario.Id).Select(fila => (JsonNode?)new JsonObject
            {
                ["id"] = Convert.ToInt32(fila["id"]),
                ["name"] = fila["name"]?.ToString(),
                ["UserQueue"] = new JsonObject
                {
                    ["userId"] = Convert.ToInt32(fila["userId"]),
                    ["queueId"] = Convert.ToInt32(fila["queueId"]),
                    ["createdAt"] = Momento(fila["createdAt"]),
                    ["updatedAt"] = Momento(fila["updatedAt"])
                }
            }).ToArray()),
            ["role"] = usuario.Cargo is { } cargo
                ? new JsonObject { ["id"] = cargo.Id, ["name"] = cargo.Nome, ["slug"] = cargo.Slug, ["isSystem"] = cargo.Sistema }
                : null
        }).ToArray());
    }

    private static JsonNode? Momento(object? valor) => valor switch
    {
        DateTime data => SerializadorDoCrm.Data(new DateTimeOffset(DateTime.SpecifyKind(data, DateTimeKind.Unspecified), TimeSpan.FromHours(-3))),
        _ => null
    };

    public async Task<IReadOnlyList<CargoListado>> CargosAsync(int empresaId, CancellationToken cancellationToken)
    {
        await ExigirEmpresaAsync(empresaId, cancellationToken);
        return await acesso.ListarCargosDaEmpresaAsync(empresaId, cancellationToken);
    }

    public async Task<JsonObject> AlterarUsuarioAsync(int empresaId, int usuarioId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var usuario = await db.Usuarios.Include(item => item.Cargo).FirstOrDefaultAsync(item => item.Id == usuarioId, cancellationToken)
                      ?? throw AppException.NotFound("ERR_NO_USER_FOUND");
        if (usuario.EmpresaId != empresaId)
        {
            throw AppException.Forbidden();
        }
        if (usuario.Perfil == PerfilConversor.Super)
        {
            throw new AppException("ERR_CANNOT_CHANGE_SUPER");
        }

        if (corpo.TryGetPropertyValue("roleId", out var roleId))
        {
            var texto = CorpoDoCatalogo.Texto(roleId);
            if (roleId is null || texto == string.Empty)
            {
                usuario.CargoId = null;
                usuario.Cargo = null;
            }
            else
            {
                var numero = CorpoDoCatalogo.Numero(roleId);
                var cargo = double.IsFinite(numero) && numero == Math.Floor(numero)
                    ? await db.Cargos.FirstOrDefaultAsync(item => item.Id == (int)numero && item.EmpresaId == empresaId, cancellationToken)
                    : null;
                if (cargo is null)
                {
                    throw AppException.NotFound("Cargo não encontrado nesta empresa.");
                }
                usuario.CargoId = cargo.Id;
                usuario.Cargo = cargo;
            }
        }

        if (corpo["exceptions"] is JsonObject excecoes)
        {
            usuario.ExcecoesDeAcesso = RegrasDeAcesso.GravarExcecoes(new ExcecoesDeAcesso(
                CatalogoDePermissoes.Sanitizar(Elemento(excecoes["allow"])),
                CatalogoDePermissoes.Sanitizar(Elemento(excecoes["deny"]))));
        }

        if (corpo.TryGetPropertyValue("scopeExceptions", out var escopos))
        {
            usuario.ExcecoesDeEscopo = EscoposDeAcesso.GravarExcecoes(EscoposDeAcesso.LerExcecoes(escopos is JsonObject ? Elemento(escopos) : null));
        }

        await db.SaveChangesAsync(cancellationToken);
        resolvedor.Esquecer(usuario.Id);

        var resolvido = await resolvedor.ResolverAsync(usuario.Id, cancellationToken);
        var json = new JsonObject
        {
            ["id"] = usuario.Id,
            ["name"] = usuario.Nome,
            ["email"] = usuario.Email,
            ["profile"] = usuario.Perfil,
            ["roleId"] = usuario.CargoId
        };
        foreach (var (chave, valor) in JsonSerializer.SerializeToNode(resolvido, new JsonSerializerOptions(JsonSerializerDefaults.Web))!.AsObject().ToList())
        {
            json[chave] = valor?.DeepClone();
        }
        return json;
    }

    private static JsonElement? Elemento(JsonNode? valor) => valor is null ? null : JsonSerializer.SerializeToElement(valor);

    public async Task<JsonObject> AlterarAcessoAsync(int empresaId, JsonObject corpo, CancellationToken cancellationToken)
    {
        var situacao = CorpoDoCatalogo.Texto(corpo["status"]);
        if (situacao is null || !Situacoes.Contains(situacao))
        {
            throw new AppException("ERR_INVALID_COMPANY_STATUS");
        }

        var empresa = await db.Empresas.FirstOrDefaultAsync(item => item.Id == empresaId, cancellationToken)
                      ?? throw AppException.NotFound(EmpresaService.ErroEmpresaNaoEncontrada);
        var bloqueando = situacao != "active";
        var motivo = CorpoDoCatalogo.Texto(corpo["reason"]);
        empresa.Situacao = situacao;
        empresa.MotivoDaSituacao = bloqueando && !string.IsNullOrEmpty(motivo) ? motivo : null;
        empresa.SituacaoAlteradaEm = relogio.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);

        var encerrar = !corpo.ContainsKey("encerrarSessoes") || CorpoDoCatalogo.Verdadeiro(corpo["encerrarSessoes"]);
        if (bloqueando && encerrar)
        {
            var agora = relogio.GetUtcNow();
            await db.Usuarios.Where(usuario => usuario.EmpresaId == empresaId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(usuario => usuario.VersaoDoToken, usuario => usuario.VersaoDoToken + 1).SetProperty(usuario => usuario.AtualizadoEm, agora), cancellationToken);
            logger.LogInformation("Empresa {CompanyId} ({Nome}) passou a \"{Situacao}\"; sessões encerradas.", empresaId, empresa.Nome, situacao);
        }
        else
        {
            logger.LogInformation("Empresa {CompanyId} ({Nome}) passou a \"{Situacao}\".", empresaId, empresa.Nome, situacao);
        }

        return EmpresaJson.De(empresa);
    }
}
