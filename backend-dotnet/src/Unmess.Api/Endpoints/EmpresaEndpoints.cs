using Unmess.Api.Authentication;
using Unmess.Application.Common;
using Unmess.Application.Empresas;

namespace Unmess.Api.Endpoints;

public static class EmpresaEndpoints
{
    public static IEndpointRouteBuilder MapEmpresaEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var identidade = endpoints.MapGroup("/company/branding").RequireAuthorization();

        identidade.MapGet("/", async (EmpresaService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.IdentidadeVisualAsync(cancellationToken)))
            .RequireCompany();

        identidade.MapPut("/", async (HttpRequest request, EmpresaService servico, CancellationToken cancellationToken) =>
            {
                var formulario = request.HasFormContentType ? await request.ReadFormAsync(cancellationToken) : null;
                var logo = formulario?.Files.GetFile("logo");
                var arquivo = logo is null ? null : new ArquivoEnviado(logo.FileName, logo.ContentType, logo.Length, logo.OpenReadStream);
                var nome = formulario?["name"].FirstOrDefault();
                var remover = formulario?["removeLogo"].FirstOrDefault() == "true";
                return Results.Ok(await servico.AtualizarIdentidadeVisualAsync(nome, arquivo, remover, cancellationToken));
            })
            .RequireCompanyPermission("settings:edit")
            .DisableAntiforgery();

        var dados = endpoints.MapGroup("/company/dados").RequireAuthorization();
        dados.MapGet("/", async (EmpresaService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.DadosParaDocumentosAsync(cancellationToken)))
            .RequireCompanyPermission("settings:view");
        dados.MapPut("/", async (System.Text.Json.JsonElement corpo, EmpresaService servico, CancellationToken cancellationToken) =>
                Results.Ok(await servico.AtualizarDadosParaDocumentosAsync(corpo, cancellationToken)))
            .RequireCompanyPermission("settings:edit");

        var empresas = endpoints.MapGroup("/companies").RequireAuthorization().RequireSuper();

        empresas.MapGet("/", async (string? searchParam, string? pageNumber, string? status, EmpresaService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.ListarAsync(searchParam, pageNumber, status, cancellationToken)));

        empresas.MapGet("/{companyId:int}", async (int companyId, EmpresaService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.MostrarAsync(companyId, cancellationToken)));

        empresas.MapPost("/", async (DadosDaEmpresa dados, EmpresaService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.CriarAsync(dados, cancellationToken)));

        empresas.MapPut("/{companyId:int}", async (int companyId, DadosDaEmpresa dados, EmpresaService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.AtualizarAsync(companyId, dados, cancellationToken)));

        empresas.MapDelete("/{companyId:int}", async (int companyId, EmpresaService servico, CancellationToken cancellationToken) =>
        {
            await servico.RemoverAsync(companyId, cancellationToken);
            return Results.Ok(new { message = "Company deleted" });
        });

        empresas.MapGet("/{companyId:int}/users", async (int companyId, PainelDaPlataformaService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.UsuariosAsync(companyId, cancellationToken)));
        empresas.MapGet("/{companyId:int}/roles", async (int companyId, PainelDaPlataformaService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.CargosAsync(companyId, cancellationToken)));
        empresas.MapPut("/{companyId:int}/users/{userId:int}", async (int companyId, int userId, System.Text.Json.Nodes.JsonObject? corpo, PainelDaPlataformaService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.AlterarUsuarioAsync(companyId, userId, corpo ?? [], cancellationToken)));
        empresas.MapPut("/{companyId:int}/access", async (int companyId, System.Text.Json.Nodes.JsonObject? corpo, PainelDaPlataformaService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.AlterarAcessoAsync(companyId, corpo ?? [], cancellationToken)));
        empresas.MapGet("/{companyId:int}/invoices", async (int companyId, FaturamentoService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.ListarAsync(companyId, cancellationToken)));
        empresas.MapPost("/{companyId:int}/invoices", async (int companyId, System.Text.Json.Nodes.JsonObject? corpo, FaturamentoService servico, CancellationToken cancellationToken) =>
            Results.Json(await servico.EmitirAsync(companyId, corpo ?? [], cancellationToken), statusCode: StatusCodes.Status201Created));

        var faturas = endpoints.MapGroup("/invoices").RequireAuthorization().RequireSuper();
        faturas.MapPut("/{invoiceId:int}/pay", async (int invoiceId, System.Text.Json.Nodes.JsonObject? corpo, FaturamentoService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.BaixarAsync(invoiceId, corpo ?? [], cancellationToken)));
        faturas.MapPut("/{invoiceId:int}/unpay", async (int invoiceId, FaturamentoService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.EstornarAsync(invoiceId, cancellationToken)));
        faturas.MapPut("/{invoiceId:int}/cancel", async (int invoiceId, FaturamentoService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.CancelarAsync(invoiceId, cancellationToken)));
        faturas.MapPut("/{invoiceId:int}/sync", async (int invoiceId, FaturamentoService servico, CancellationToken cancellationToken) =>
            Results.Ok(await servico.SincronizarAsync(invoiceId, cancellationToken)));

        endpoints.MapPost("/billing/webhook/asaas", async (HttpContext context, FaturamentoService servico, CancellationToken cancellationToken) =>
        {
            servico.ConferirTokenDoWebhook(context.Request.Headers["asaas-access-token"].FirstOrDefault());
            System.Text.Json.Nodes.JsonObject? evento = null;
            try
            {
                evento = await System.Text.Json.Nodes.JsonNode.ParseAsync(context.Request.Body, cancellationToken: cancellationToken) as System.Text.Json.Nodes.JsonObject;
            }
            catch (System.Text.Json.JsonException)
            {
            }
            await servico.ProcessarWebhookAsync(evento, cancellationToken);
            return Results.Ok(new { ok = true });
        });

        return endpoints;
    }
}
