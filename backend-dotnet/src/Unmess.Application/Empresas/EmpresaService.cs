using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Unmess.Application.Crm;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Usuarios;
using Unmess.Domain.Crm;
using Unmess.Domain.Empresas;
using Unmess.Domain.Usuarios;

namespace Unmess.Application.Empresas;

public static class EmpresaJson
{
    public static JsonObject De(Empresa empresa) => new()
    {
        ["logo"] = string.IsNullOrEmpty(empresa.Logo) ? null : $"/public/{empresa.Logo}",
        ["id"] = empresa.Id,
        ["name"] = empresa.Nome,
        ["document"] = empresa.Documento,
        ["legalName"] = empresa.RazaoSocial,
        ["address"] = empresa.Endereco,
        ["email"] = empresa.Email,
        ["phone"] = empresa.Telefone,
        ["plan"] = empresa.Plano,
        ["status"] = empresa.Situacao,
        ["dueDate"] = SerializadorDoCrm.Data(empresa.Vencimento),
        ["statusReason"] = empresa.MotivoDaSituacao,
        ["statusChangedAt"] = SerializadorDoCrm.Data(empresa.SituacaoAlteradaEm),
        ["billingCustomerId"] = empresa.ClienteNoGateway,
        ["monthlyFee"] = (double)empresa.Mensalidade,
        ["billingDay"] = empresa.DiaDeVencimento,
        ["blockWhenOverdue"] = empresa.BloquearSeInadimplente,
        ["overdueGraceDays"] = empresa.DiasDeTolerancia,
        ["createdAt"] = SerializadorDoCrm.Data(empresa.CriadoEm),
        ["updatedAt"] = SerializadorDoCrm.Data(empresa.AtualizadoEm)
    };

    public static JsonObject Criada(Empresa empresa, DadosDaEmpresa dados)
    {
        var json = new JsonObject
        {
            ["logo"] = null,
            ["id"] = empresa.Id,
            ["name"] = empresa.Nome
        };
        if (dados.Documento is not null) json["document"] = dados.Documento;
        if (dados.Email is not null) json["email"] = dados.Email;
        if (dados.Telefone is not null) json["phone"] = dados.Telefone;
        json["plan"] = empresa.Plano;
        json["status"] = empresa.Situacao;
        if (dados.Vencimento is not null) json["dueDate"] = SerializadorDoCrm.Data(empresa.Vencimento);
        json["monthlyFee"] = 0;
        json["billingDay"] = 10;
        json["blockWhenOverdue"] = false;
        json["overdueGraceDays"] = 5;
        json["createdAt"] = SerializadorDoCrm.Data(empresa.CriadoEm);
        json["updatedAt"] = SerializadorDoCrm.Data(empresa.AtualizadoEm);
        return json;
    }
}

public sealed record AdministradorCriado(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("profile")] string Perfil,
    [property: JsonPropertyName("companyId")] int? EmpresaId);

public sealed record EmpresaCriada(
    [property: JsonPropertyName("company")] JsonObject Empresa,
    [property: JsonPropertyName("adminUser")] AdministradorCriado Administrador);

public sealed record DadosDaEmpresa
{
    [JsonPropertyName("name")] public string? Nome { get; init; }
    [JsonPropertyName("document")] public string? Documento { get; init; }
    [JsonPropertyName("email")] public string? Email { get; init; }
    [JsonPropertyName("phone")] public string? Telefone { get; init; }
    [JsonPropertyName("plan")] public string? Plano { get; init; }
    [JsonPropertyName("status")] public string? Situacao { get; init; }
    [JsonPropertyName("dueDate")] public DateTimeOffset? Vencimento { get; init; }
    [JsonPropertyName("monthlyFee")] public JsonElement Mensalidade { get; init; }
    [JsonPropertyName("billingDay")] public JsonElement DiaDeVencimento { get; init; }
    [JsonPropertyName("blockWhenOverdue")] public JsonElement BloquearSeInadimplente { get; init; }
    [JsonPropertyName("overdueGraceDays")] public JsonElement DiasDeTolerancia { get; init; }
    [JsonPropertyName("adminName")] public string? NomeDoAdministrador { get; init; }
    [JsonPropertyName("adminEmail")] public string? EmailDoAdministrador { get; init; }
    [JsonPropertyName("adminPassword")] public string? SenhaDoAdministrador { get; init; }
}

public sealed record IdentidadeVisual(
    [property: JsonPropertyName("name")] string? Nome,
    [property: JsonPropertyName("logo")] string? Logo);

public sealed record DadosParaDocumentos(
    [property: System.Text.Json.Serialization.JsonPropertyName("id")] int Id,
    [property: System.Text.Json.Serialization.JsonPropertyName("name")] string Nome,
    [property: System.Text.Json.Serialization.JsonPropertyName("legalName")] string? RazaoSocial,
    [property: System.Text.Json.Serialization.JsonPropertyName("document")] string? Documento,
    [property: System.Text.Json.Serialization.JsonPropertyName("address")] string? Endereco,
    [property: System.Text.Json.Serialization.JsonPropertyName("phone")] string? Telefone,
    [property: System.Text.Json.Serialization.JsonPropertyName("email")] string? Email)
{
    public static DadosParaDocumentos De(Empresa empresa) =>
        new(empresa.Id, empresa.Nome, empresa.RazaoSocial, empresa.Documento, empresa.Endereco, empresa.Telefone, empresa.Email);
}

public sealed partial class EmpresaService(
    IUnmessDbContext db,
    IUsuarioAtual usuarioAtual,
    IPasswordHasher passwordHasher,
    IFileStorage arquivos,
    IRealtimePublisher realtime)
{
    public const string ErroEmpresaNaoEncontrada = "ERR_NO_COMPANY_FOUND";
    public const string ErroEmailInvalido = "ERR_INVALID_EMAIL";

    private static readonly string[] CamposDosDocumentos = ["legalName", "document", "address", "phone", "email"];

    public static readonly IReadOnlyList<(string Nome, string Cor, bool Padrao)> MotivosPadrao =
    [
        ("Atendimento concluído", "#66bb6a", true),
        ("Sem resposta do cliente", "#90a4ae", false),
        ("Venda realizada", "#2576d2", false),
        ("Não tivemos interesse do cliente", "#ef5350", false)
    ];

    [System.Text.RegularExpressions.GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]+$")]
    private static partial System.Text.RegularExpressions.Regex EmailSimples();

    public async Task<DadosParaDocumentos> DadosParaDocumentosAsync(CancellationToken cancellationToken) =>
        DadosParaDocumentos.De(await BuscarAsync(usuarioAtual.EmpresaIdObrigatoria(), cancellationToken));

    public async Task<DadosParaDocumentos> AtualizarDadosParaDocumentosAsync(System.Text.Json.JsonElement corpo, CancellationToken cancellationToken)
    {
        var empresa = await BuscarAsync(usuarioAtual.EmpresaIdObrigatoria(), cancellationToken);
        var valores = new Dictionary<string, string?>();
        foreach (var campo in CamposDosDocumentos)
        {
            if (corpo.ValueKind != System.Text.Json.JsonValueKind.Object || !corpo.TryGetProperty(campo, out var valor))
            {
                continue;
            }
            var texto = valor.ValueKind switch
            {
                System.Text.Json.JsonValueKind.Null => string.Empty,
                System.Text.Json.JsonValueKind.String => valor.GetString() ?? string.Empty,
                _ => valor.GetRawText()
            };
            texto = texto.Trim();
            texto = texto.Length > 255 ? texto[..255] : texto;
            valores[campo] = texto.Length == 0 ? null : texto;
        }

        if (valores.GetValueOrDefault("email") is { } email && !EmailSimples().IsMatch(email))
        {
            throw new AppException(ErroEmailInvalido);
        }

        if (valores.TryGetValue("legalName", out var razao)) empresa.RazaoSocial = razao;
        if (valores.TryGetValue("document", out var documento)) empresa.Documento = documento;
        if (valores.TryGetValue("address", out var endereco)) empresa.Endereco = endereco;
        if (valores.TryGetValue("phone", out var telefone)) empresa.Telefone = telefone;
        if (valores.TryGetValue("email", out var novoEmail)) empresa.Email = novoEmail;
        await db.SaveChangesAsync(cancellationToken);
        return DadosParaDocumentos.De(empresa);
    }
    public const string ErroDocumentoDuplicado = "ERR_DUPLICATED_COMPANY_DOCUMENT";
    public const string ErroEmpresaComUsuarios = "ERR_COMPANY_HAS_USERS";
    public const string ErroNomeObrigatorio = "ERR_COMPANY_NAME_REQUIRED";

    public async Task<JsonObject> ListarAsync(string? busca, string? pagina, string? situacao, CancellationToken cancellationToken)
    {
        var padrao = $"%{(busca ?? string.Empty).ToLowerInvariant().Trim()}%";
        var consulta = db.Empresas.AsNoTracking().Where(empresa =>
            EF.Functions.Like(empresa.Nome.ToLower(), padrao) ||
            EF.Functions.Like(empresa.Email, padrao) ||
            EF.Functions.Like(empresa.Documento, padrao));
        if (!string.IsNullOrEmpty(situacao) && situacao != "overdue")
        {
            consulta = consulta.Where(empresa => empresa.Situacao == situacao);
        }

        var total = await consulta.CountAsync(cancellationToken);
        var deslocamento = Paging.Offset(pagina);
        var empresas = await consulta.OrderBy(empresa => empresa.Nome).Skip(deslocamento).Take(Paging.PageSize).ToListAsync(cancellationToken);
        var ids = empresas.Select(empresa => empresa.Id).ToList();
        var usuarios = await db.Usuarios.AsNoTracking().Where(usuario => usuario.EmpresaId != null && ids.Contains(usuario.EmpresaId.Value))
            .GroupBy(usuario => usuario.EmpresaId!.Value).Select(grupo => new { Id = grupo.Key, Total = grupo.Count() })
            .ToDictionaryAsync(item => item.Id, item => item.Total, cancellationToken);
        var vencidas = await FaturamentoService.VencidasPorEmpresaAsync(db, ids, Financeiro.Calendario.DiaUtc(DateTimeOffset.UtcNow), cancellationToken);

        var lista = empresas.Select(empresa =>
        {
            var json = EmpresaJson.De(empresa);
            json["resumo"] = new JsonObject { ["usuarios"] = usuarios.GetValueOrDefault(empresa.Id), ["faturasVencidas"] = vencidas.GetValueOrDefault(empresa.Id) };
            return json;
        }).ToList();
        if (situacao == "overdue")
        {
            lista = lista.Where(json => vencidas.GetValueOrDefault((int)json["id"]!) > 0).ToList();
        }

        return new JsonObject
        {
            ["companies"] = new JsonArray(lista.ToArray<JsonNode?>()),
            ["count"] = total,
            ["hasMore"] = total > deslocamento + empresas.Count
        };
    }

    public async Task<JsonObject> MostrarAsync(int id, CancellationToken cancellationToken) =>
        EmpresaJson.De(await BuscarAsync(id, cancellationToken));

    public async Task<EmpresaCriada> CriarAsync(DadosDaEmpresa dados, CancellationToken cancellationToken)
    {
        Validation.Required(dados.Nome, "name");
        Validation.Required(dados.NomeDoAdministrador, "adminName");
        Validation.MinLength(dados.NomeDoAdministrador, "adminName", 2);
        Validation.Required(dados.EmailDoAdministrador, "adminEmail");
        Validation.Email(dados.EmailDoAdministrador, "adminEmail");
        Validation.Required(dados.SenhaDoAdministrador, "adminPassword");
        Validation.MinLength(dados.SenhaDoAdministrador, "adminPassword", 5);

        if (!string.IsNullOrEmpty(dados.Documento) &&
            await db.Empresas.AnyAsync(empresa => empresa.Documento == dados.Documento, cancellationToken))
        {
            throw new AppException(ErroDocumentoDuplicado);
        }

        await using var transacao = await db.Database.BeginTransactionAsync(cancellationToken);
        var empresa = new Empresa
        {
            Nome = dados.Nome!,
            Documento = dados.Documento,
            Email = dados.Email,
            Telefone = dados.Telefone,
            Plano = dados.Plano ?? "basic",
            Situacao = dados.Situacao ?? "active",
            Vencimento = dados.Vencimento
        };
        db.Empresas.Add(empresa);
        await db.SaveChangesAsync(cancellationToken);

        var cargoDeAdministrador = Permissoes.AcessoService.NovoAdministrador(empresa.Id);
        db.Cargos.Add(cargoDeAdministrador);
        await db.SaveChangesAsync(cancellationToken);

        var administrador = new Usuario
        {
            Nome = dados.NomeDoAdministrador!,
            Email = dados.EmailDoAdministrador!,
            HashDaSenha = passwordHasher.Hash(dados.SenhaDoAdministrador!),
            Perfil = PerfilConversor.Membro,
            EmpresaId = empresa.Id,
            CargoId = cargoDeAdministrador.Id
        };
        db.Usuarios.Add(administrador);
        CriarQuadrosPadrao(db, empresa.Id);
        foreach (var (nome, cor, padrao) in MotivosPadrao)
        {
            db.SituacoesDeTicket.Add(new Domain.Atendimento.SituacaoDeTicket { Nome = nome, Cor = cor, Tipo = "closed", Padrao = padrao, EmpresaId = empresa.Id });
        }
        await db.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);

        var resposta = EmpresaJson.Criada(empresa, dados);
        await realtime.ToAllAsync("company", new { action = "create", company = resposta }, cancellationToken);
        return new EmpresaCriada(resposta, new AdministradorCriado(administrador.Id, administrador.Nome, administrador.Email, administrador.Perfil, administrador.EmpresaId));
    }

    public async Task<JsonObject> AtualizarAsync(int id, DadosDaEmpresa dados, CancellationToken cancellationToken)
    {
        var empresa = await BuscarAsync(id, cancellationToken);
        if (dados.Nome is not null) empresa.Nome = dados.Nome;
        if (dados.Documento is not null) empresa.Documento = dados.Documento;
        if (dados.Email is not null) empresa.Email = dados.Email;
        if (dados.Telefone is not null) empresa.Telefone = dados.Telefone;
        if (dados.Plano is not null) empresa.Plano = dados.Plano;
        if (dados.Vencimento is not null) empresa.Vencimento = dados.Vencimento;
        if (NumeroDoCorpo(dados.Mensalidade) is { } mensalidade) empresa.Mensalidade = Math.Round((decimal)mensalidade, 2, MidpointRounding.AwayFromZero);
        if (NumeroDoCorpo(dados.DiaDeVencimento) is { } dia) empresa.DiaDeVencimento = (int)dia;
        if (NumeroDoCorpo(dados.DiasDeTolerancia) is { } tolerancia) empresa.DiasDeTolerancia = (int)tolerancia;
        if (dados.BloquearSeInadimplente.ValueKind is JsonValueKind.True or JsonValueKind.False) empresa.BloquearSeInadimplente = dados.BloquearSeInadimplente.GetBoolean();
        else if (NumeroDoCorpo(dados.BloquearSeInadimplente) is { } flag) empresa.BloquearSeInadimplente = flag != 0;
        await db.SaveChangesAsync(cancellationToken);

        var resposta = EmpresaJson.De(empresa);
        await realtime.ToAllAsync("company", new { action = "update", company = resposta }, cancellationToken);
        return resposta;
    }

    public async Task RemoverAsync(int id, CancellationToken cancellationToken)
    {
        var empresa = await BuscarAsync(id, cancellationToken);
        if (await db.Usuarios.AnyAsync(usuario => usuario.EmpresaId == id, cancellationToken))
        {
            throw new AppException(ErroEmpresaComUsuarios);
        }

        db.Empresas.Remove(empresa);
        await db.SaveChangesAsync(cancellationToken);
        await realtime.ToAllAsync("company", new { action = "delete", companyId = id.ToString(System.Globalization.CultureInfo.InvariantCulture) }, cancellationToken);
    }

    public async Task<IdentidadeVisual> IdentidadeVisualAsync(CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var empresa = await db.Empresas.AsNoTracking().FirstOrDefaultAsync(item => item.Id == empresaId, cancellationToken);
        return empresa is null ? new IdentidadeVisual(null, null) : new IdentidadeVisual(empresa.Nome, empresa.Logo);
    }

    public async Task<IdentidadeVisual> AtualizarIdentidadeVisualAsync(string? nome, ArquivoEnviado? logo, bool removerLogo, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var empresa = await BuscarAsync(empresaId, cancellationToken);

        if (nome is not null)
        {
            var limpo = nome.Trim();
            if (limpo.Length == 0)
            {
                throw new AppException(ErroNomeObrigatorio);
            }
            empresa.Nome = limpo;
        }

        var logoAtual = empresa.Logo;
        if (logo is not null)
        {
            empresa.Logo = await arquivos.SalvarAsync(logo, cancellationToken);
            arquivos.Remover(logoAtual);
        }
        else if (removerLogo)
        {
            empresa.Logo = null;
            arquivos.Remover(logoAtual);
        }

        await db.SaveChangesAsync(cancellationToken);
        var resposta = new IdentidadeVisual(empresa.Nome, empresa.Logo);
        await realtime.ToCompanyAsync(empresaId, "branding", new { action = "update", branding = resposta }, cancellationToken);
        return resposta;
    }

    private static double? NumeroDoCorpo(JsonElement valor) => valor.ValueKind switch
    {
        JsonValueKind.Number => valor.GetDouble(),
        JsonValueKind.String when double.TryParse(valor.GetString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var numero) => numero,
        _ => null
    };

    private async Task<Empresa> BuscarAsync(int id, CancellationToken cancellationToken) =>
        await db.Empresas.FirstOrDefaultAsync(empresa => empresa.Id == id, cancellationToken)
        ?? throw AppException.NotFound(ErroEmpresaNaoEncontrada);

    public static void CriarQuadrosPadrao(IUnmessDbContext db, int empresaId)
    {
        foreach (var (modelo, indice) in QuadrosPadrao.Todos.Select((modelo, indice) => (modelo, indice)))
        {
            db.Quadros.Add(new Quadro
            {
                Nome = modelo.Nome,
                Cor = modelo.Cor,
                Ordem = indice,
                EhFunilDeVendas = modelo.FunilDeVendas,
                EmpresaId = empresaId,
                Etapas = modelo.Etapas.Select((etapa, posicao) => new EtapaDoFunil
                {
                    Nome = etapa.Nome,
                    Cor = etapa.Cor,
                    Tipo = etapa.Tipo,
                    EhInicial = etapa.Inicial,
                    EhFinal = etapa.Final,
                    EhGanho = etapa.Ganho,
                    Ordem = posicao,
                    EmpresaId = empresaId
                }).ToList()
            });
        }
    }
}
