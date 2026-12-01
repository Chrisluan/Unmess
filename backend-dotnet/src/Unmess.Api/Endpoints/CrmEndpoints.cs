using Unmess.Api.Authentication;
using System.Text.Json.Nodes;
using Unmess.Application.Common;
using Unmess.Application.Crm;

namespace Unmess.Api.Endpoints;

public static class CrmEndpoints
{
    public static IEndpointRouteBuilder MapCrmEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var quadros = endpoints.MapGroup("/boards").RequireAuthorization();
        quadros.MapGet("/", async (QuadroService servico, CancellationToken ct) => Results.Ok(await servico.ListarAsync(true, ct)))
            .RequireCompanyPermission("crm:view");
        quadros.MapPost("/", async (DadosDoQuadro dados, QuadroService servico, CancellationToken ct) => Results.Ok(await servico.CriarAsync(dados, ct)))
            .RequireCompanyPermission("crm:manageBoards");
        quadros.MapPut("/reorder", async (DadosDaOrdem dados, QuadroService servico, CancellationToken ct) => Results.Ok(await servico.ReordenarAsync(dados, ct)))
            .RequireCompanyPermission("crm:manageBoards");
        quadros.MapPut("/{boardId:int}", async (int boardId, DadosDoQuadro dados, QuadroService servico, CancellationToken ct) =>
                Results.Ok(await servico.AtualizarAsync(boardId, dados, ct)))
            .RequireCompanyPermission("crm:manageBoards");
        quadros.MapDelete("/{boardId:int}", async (int boardId, QuadroService servico, CancellationToken ct) =>
            {
                await servico.RemoverAsync(boardId, ct);
                return Results.Ok(new { message = "Board deleted" });
            })
            .RequireCompanyPermission("crm:manageBoards");

        var etapas = endpoints.MapGroup("/pipeline-stages").RequireAuthorization();
        etapas.MapGet("/", async (string? boardId, QuadroService servico, CancellationToken ct) => Results.Ok(await servico.ListarEtapasAsync(boardId, ct)))
            .RequireCompanyPermission("crm:view");
        etapas.MapPost("/", async (DadosDaEtapa dados, QuadroService servico, CancellationToken ct) => Results.Ok(await servico.CriarEtapaAsync(dados, ct)))
            .RequireCompanyPermission("crm:manageStages");
        etapas.MapPut("/reorder", async (DadosDaOrdem dados, QuadroService servico, CancellationToken ct) => Results.Ok(await servico.ReordenarEtapasAsync(dados, ct)))
            .RequireCompanyPermission("crm:manageStages");
        etapas.MapPut("/{stageId:int}", async (int stageId, DadosDaEtapa dados, QuadroService servico, CancellationToken ct) =>
                Results.Ok(await servico.AtualizarEtapaAsync(stageId, dados, ct)))
            .RequireCompanyPermission("crm:manageStages");
        etapas.MapDelete("/{stageId:int}", async (int stageId, QuadroService servico, CancellationToken ct) =>
            {
                await servico.RemoverEtapaAsync(stageId, ct);
                return Results.Ok(new { message = "Pipeline stage deleted" });
            })
            .RequireCompanyPermission("crm:manageStages");

        var negocios = endpoints.MapGroup("/deals").RequireAuthorization();
        negocios.MapGet("/", async (string? searchParam, string? responsibleUserId, string? customerId, string? includeClosed, string? boardId, NegocioService servico, CancellationToken ct) =>
                Results.Ok(await servico.ListarAsync(new FiltrosDeNegocios
                {
                    SearchParam = searchParam, ResponsibleUserId = responsibleUserId, CustomerId = customerId, IncludeClosed = includeClosed, BoardId = boardId
                }, ct)))
            .RequireCompanyPermission("crm:view");
        negocios.MapGet("/buscar", async (HttpRequest requisicao, NegocioService servico, CancellationToken ct) =>
                Results.Ok(await servico.BuscarAsync(requisicao.Query.ToDictionary(item => item.Key, item => (string?)item.Value.ToString()), ct)))
            .RequireCompanyPermission("crm:view");
        negocios.MapGet("/indicadores", async (string? boardId, NegocioService servico, CancellationToken ct) => Results.Ok(await servico.IndicadoresAsync(boardId, ct)))
            .RequireCompanyPermission("crm:view");
        negocios.MapGet("/summary", async (string? responsibleUserId, NegocioService servico, CancellationToken ct) => Results.Ok(await servico.ResumoAsync(responsibleUserId, ct)))
            .RequireCompanyPermission("crm:view");
        negocios.MapGet("/{dealId:int}", async (int dealId, NegocioService servico, CancellationToken ct) => Results.Ok(await servico.MostrarAsync(dealId, ct)))
            .RequireCompanyPermission("crm:view").NoEscopoDoQuadro();
        negocios.MapPost("/", async (JsonObject? corpo, NegocioService servico, CancellationToken ct) => Results.Ok(await servico.CriarAsync(corpo ?? [], ct)))
            .RequireCompanyPermission("crm:create");
        negocios.MapPut("/{dealId:int}/move", async (int dealId, JsonObject? corpo, NegocioService servico, CancellationToken ct) =>
                Results.Ok(await servico.MoverAsync(dealId, corpo ?? [], ct)))
            .RequireCompanyPermission("crm:move").NoEscopoDoQuadro();
        negocios.MapPut("/{dealId:int}/ticket", async (int dealId, JsonObject? corpo, NegocioService servico, CancellationToken ct) =>
                Results.Ok(await servico.VincularTicketAsync(dealId, corpo ?? [], ct)))
            .RequireCompanyPermission("crm:edit").NoEscopoDoQuadro();
        negocios.MapPut("/{dealId:int}", async (int dealId, JsonObject? corpo, NegocioService servico, CancellationToken ct) =>
                Results.Ok(await servico.AtualizarAsync(dealId, corpo ?? [], ct)))
            .RequireCompanyPermission("crm:edit").NoEscopoDoQuadro();
        negocios.MapDelete("/{dealId:int}", async (int dealId, NegocioService servico, CancellationToken ct) =>
            {
                await servico.RemoverAsync(dealId, ct);
                return Results.Ok(new { message = "Deal deleted" });
            })
            .RequireCompanyPermission("crm:delete").NoEscopoDoQuadro();

        negocios.MapGet("/{dealId:int}/items", async (int dealId, ItensDoNegocioService servico, CancellationToken ct) => Results.Ok(await servico.ListarAsync(dealId, ct)))
            .RequireCompanyPermission("crm:view").NoEscopoDoQuadro();
        negocios.MapPut("/{dealId:int}/items", async (int dealId, JsonObject? corpo, ItensDoNegocioService servico, CancellationToken ct) =>
                Results.Ok(await servico.SincronizarAsync(dealId, corpo ?? [], ct)))
            .RequireCompanyPermission("crm:editItems").NoEscopoDoQuadro();

        negocios.MapPost("/{dealId:int}/activities", async (int dealId, JsonObject? corpo, AtividadeService servico, CancellationToken ct) =>
                Results.Ok(await servico.CriarAsync(dealId, corpo ?? [], ct)))
            .RequireCompanyPermission("crm:edit").NoEscopoDoQuadro();
        var atividades = endpoints.MapGroup("/deal-activities").RequireAuthorization();
        atividades.MapPut("/{activityId:int}", async (int activityId, JsonObject? corpo, AtividadeService servico, CancellationToken ct) =>
                Results.Ok(await servico.AtualizarAsync(activityId, corpo ?? [], ct)))
            .RequireCompanyPermission("crm:edit");
        atividades.MapDelete("/{activityId:int}", async (int activityId, AtividadeService servico, CancellationToken ct) =>
            {
                await servico.RemoverAsync(activityId, ct);
                return Results.Ok(new { message = "Deal activity deleted" });
            })
            .RequireCompanyPermission("crm:edit");

        negocios.MapGet("/{dealId:int}/attachments", async (int dealId, AnexoService servico, CancellationToken ct) => Results.Ok(await servico.ListarAsync(dealId, ct)))
            .RequireCompanyPermission("crm:view").NoEscopoDoQuadro();
        negocios.MapPost("/{dealId:int}/attachments", async (int dealId, HttpRequest requisicao, AnexoService servico, CancellationToken ct) =>
            {
                var formulario = requisicao.HasFormContentType ? await requisicao.ReadFormAsync(ct) : null;
                var enviados = formulario?.Files.GetFiles("files").Select(arquivo => new ArquivoEnviado(arquivo.FileName, arquivo.ContentType, arquivo.Length, arquivo.OpenReadStream)).ToList() ?? [];
                return Results.Json(await servico.EnviarAsync(dealId, enviados, ct), statusCode: StatusCodes.Status201Created);
            })
            .RequireCompanyPermission("crm:manageAttachments").NoEscopoDoQuadro().DisableAntiforgery();
        negocios.MapGet("/{dealId:int}/midias-da-conversa", async (int dealId, AnexoService servico, CancellationToken ct) => Results.Ok(await servico.MidiasDaConversaAsync(dealId, ct)))
            .RequireCompanyPermission("crm:view").NoEscopoDoQuadro();
        negocios.MapPost("/{dealId:int}/attachments/da-conversa", async (int dealId, JsonObject? corpo, AnexoService servico, CancellationToken ct) =>
                Results.Json(await servico.ImportarAsync(dealId, corpo ?? [], ct), statusCode: StatusCodes.Status201Created))
            .RequireCompanyPermission("crm:manageAttachments").NoEscopoDoQuadro();
        negocios.MapPut("/{dealId:int}/attachments/{attachmentId:int}/capa", async (int dealId, int attachmentId, AnexoService servico, CancellationToken ct) =>
                Results.Ok(await servico.DefinirCapaAsync(dealId, attachmentId, ct)))
            .RequireCompanyPermission("crm:manageAttachments").NoEscopoDoQuadro();
        negocios.MapDelete("/{dealId:int}/attachments/{attachmentId:int}", async (int dealId, int attachmentId, AnexoService servico, CancellationToken ct) =>
            {
                await servico.RemoverAsync(dealId, attachmentId, ct);
                return Results.Ok(new { message = "Attachment deleted" });
            })
            .RequireCompanyPermission("crm:manageAttachments").NoEscopoDoQuadro();

        var crm = endpoints.MapGroup("/").RequireAuthorization();
        crm.MapGet("/motivos-de-perda", () => Results.Ok(new { motivos = NegocioService.MotivosDePerda.Select(item => new { id = item.Id, label = item.Rotulo }) }))
            .RequireCompanyPermission("crm:view");
        crm.MapGet("/tipos-de-tarefa", () => Results.Ok(new { tipos = NegocioService.TiposDeTarefa.Select(item => new { id = item.Id, label = item.Rotulo, cor = item.Cor }) }))
            .RequireCompanyPermission("crm:view");
        crm.MapGet("/condicoes-de-pagamento", async (NegocioService servico, CancellationToken ct) => Results.Ok(await servico.CondicoesDePagamentoAsync(ct)))
            .RequireCompanyPermission("crm:view");
        crm.MapGet("/tickets/{ticketId:int}/deals", async (int ticketId, NegocioService servico, CancellationToken ct) => Results.Ok(await servico.DoTicketAsync(ticketId, ct)))
            .RequireCompanyPermission("crm:view");

        return endpoints;
    }

    public static TBuilder NoEscopoDoQuadro<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (contexto, proximo) =>
        {
            if (contexto.HttpContext.Request.RouteValues.TryGetValue("dealId", out var valor) && int.TryParse(valor?.ToString(), out var negocioId))
            {
                await contexto.HttpContext.RequestServices.GetRequiredService<NegocioService>().ExigirNoEscopoAsync(negocioId, contexto.HttpContext.RequestAborted);
            }
            return await proximo(contexto);
        });
}
