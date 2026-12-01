using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Usuarios;
using Unmess.Domain.Usuarios;

namespace Unmess.Application.Permissoes;

public sealed record CargoResposta(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("slug")] string? Slug,
    [property: JsonPropertyName("description")] string? Descricao,
    [property: JsonPropertyName("isSystem")] bool Sistema,
    [property: JsonPropertyName("permissions")] IReadOnlyList<string> Permissoes,
    [property: JsonPropertyName("scopes")] IReadOnlyDictionary<string, EscopoDoCargo> Escopos)
{
    public static CargoResposta De(Cargo cargo) => new(
        cargo.Id, cargo.Nome, cargo.Slug, cargo.Descricao, cargo.Sistema,
        RegrasDeAcesso.PermissoesDoCargo(cargo), RegrasDeAcesso.EscoposDoCargo(cargo));
}

public sealed record CargoListado(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("slug")] string? Slug,
    [property: JsonPropertyName("description")] string? Descricao,
    [property: JsonPropertyName("isSystem")] bool Sistema,
    [property: JsonPropertyName("permissions")] IReadOnlyList<string> Permissoes,
    [property: JsonPropertyName("scopes")] IReadOnlyDictionary<string, EscopoDoCargo> Escopos,
    [property: JsonPropertyName("userCount")] int Pessoas);

public sealed record DadosDoCargo
{
    [JsonPropertyName("name")] public string? Nome { get; init; }
    [JsonPropertyName("description")] public string? Descricao { get; init; }
    [JsonPropertyName("permissions")] public JsonElement Permissoes { get; init; }
    [JsonPropertyName("scopes")] public JsonElement Escopos { get; init; }
}

public sealed record DadosDoAcessoDoUsuario
{
    [JsonPropertyName("roleId")] public JsonElement CargoId { get; init; }
    [JsonPropertyName("exceptions")] public JsonElement Excecoes { get; init; }
    [JsonPropertyName("scopeExceptions")] public JsonElement ExcecoesDeEscopo { get; init; }
}

public sealed record PessoaDoAcesso(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Nome,
    [property: JsonPropertyName("email")] string Email);

public sealed record AcessoDaPessoa(
    [property: JsonPropertyName("user")] PessoaDoAcesso Pessoa,
    [property: JsonPropertyName("permissions")] IReadOnlyList<string> Permissoes,
    [property: JsonPropertyName("scopes")] IReadOnlyDictionary<string, EscopoResolvido> Escopos,
    [property: JsonPropertyName("role")] CargoDoAcesso? Cargo,
    [property: JsonPropertyName("exceptions")] ExcecoesDeAcesso Excecoes,
    [property: JsonPropertyName("scopeExceptions")] IReadOnlyDictionary<string, ExcecaoDeEscopo> ExcecoesDeEscopo,
    [property: JsonPropertyName("isSuper")] bool EhSuper);

public sealed record ModeloDeCargoResposta(
    [property: JsonPropertyName("slug")] string Slug,
    [property: JsonPropertyName("nome")] string Nome,
    [property: JsonPropertyName("descricao")] string Descricao,
    [property: JsonPropertyName("permissions")] IReadOnlyList<string> Permissoes);

public sealed record CatalogoResposta(
    [property: JsonPropertyName("modules")] JsonElement Modulos,
    [property: JsonPropertyName("levels")] IReadOnlyList<string> Niveis,
    [property: JsonPropertyName("templates")] IReadOnlyList<ModeloDeCargoResposta> Modelos,
    [property: JsonPropertyName("scopes")] JsonElement Escopos);

public sealed class AcessoService(
    IUnmessDbContext db,
    IUsuarioAtual usuarioAtual,
    ResolvedorDePermissoes resolvedor,
    IRealtimePublisher realtime)
{
    public const string DescricaoDoAdministrador =
        "Acesso total ao sistema. Mantido pelo sistema: não pode ser editado nem excluído, e toda permissão criada daqui para a frente já nasce incluída.";

    public static CatalogoResposta Catalogo() => new(
        CatalogoDePermissoes.Modulos,
        CatalogoDePermissoes.Niveis,
        CatalogoDePermissoes.Modelos.Select(modelo => new ModeloDeCargoResposta(modelo.Slug, modelo.Nome, modelo.Descricao, modelo.Permissoes)).ToList(),
        CatalogoDePermissoes.DimensoesDeEscopo);

    public static Cargo NovoAdministrador(int empresaId) => new()
    {
        Nome = "Administrador",
        Slug = CatalogoDePermissoes.SlugDoAdministrador,
        Descricao = DescricaoDoAdministrador,
        Permissoes = JsonSerializer.Serialize(CatalogoDePermissoes.Todas),
        Sistema = true,
        EmpresaId = empresaId
    };

    public Task<AcessoResolvido> MeuAsync(CancellationToken cancellationToken) =>
        resolvedor.ResolverAsync(usuarioAtual.Exigir().Id, cancellationToken);

    public Task<IReadOnlyList<CargoListado>> ListarCargosAsync(CancellationToken cancellationToken) =>
        ListarCargosDaEmpresaAsync(usuarioAtual.EmpresaIdObrigatoria(), cancellationToken);

    public async Task<IReadOnlyList<CargoListado>> ListarCargosDaEmpresaAsync(int empresaId, CancellationToken cancellationToken)
    {
        await GarantirAdministradorAsync(empresaId, cancellationToken);
        var cargos = await db.Cargos.AsNoTracking().Where(cargo => cargo.EmpresaId == empresaId)
            .OrderByDescending(cargo => cargo.Sistema).ThenBy(cargo => cargo.Nome)
            .ToListAsync(cancellationToken);
        var ids = cargos.Select(cargo => cargo.Id).ToList();
        var ocupantes = await db.Usuarios.AsNoTracking().Where(usuario => usuario.CargoId != null && ids.Contains(usuario.CargoId.Value))
            .GroupBy(usuario => usuario.CargoId!.Value)
            .Select(grupo => new { CargoId = grupo.Key, Total = grupo.Count() })
            .ToDictionaryAsync(item => item.CargoId, item => item.Total, cancellationToken);

        return cargos.Select(cargo =>
        {
            var resposta = CargoResposta.De(cargo);
            return new CargoListado(resposta.Id, resposta.Nome, resposta.Slug, resposta.Descricao, resposta.Sistema, resposta.Permissoes, resposta.Escopos,
                ocupantes.GetValueOrDefault(cargo.Id));
        }).ToList();
    }

    public async Task<CargoResposta> MostrarCargoAsync(int id, CancellationToken cancellationToken) =>
        CargoResposta.De(await BuscarCargoAsync(id, usuarioAtual.EmpresaIdObrigatoria(), cancellationToken));

    public async Task<CargoResposta> CriarCargoAsync(DadosDoCargo dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var ator = await AtorAsync(cancellationToken);
        var nome = ValidarNome(dados.Nome, obrigatorio: true)!;
        await ExigirNomeLivreAsync(nome, empresaId, null, cancellationToken);

        var permissoes = CatalogoDePermissoes.ComDependencias(CatalogoDePermissoes.Sanitizar(dados.Permissoes));
        GuardasDeAcesso.PodeConceder(ator, permissoes);
        var escopos = EscoposDeAcesso.LerDoCargo(Objeto(dados.Escopos));
        GuardasDeAcesso.PodeConcederEscopos(ator, EscoposDeAcesso.Resolver(false, escopos, new Dictionary<string, ExcecaoDeEscopo>()));

        var cargo = new Cargo
        {
            Nome = nome,
            Descricao = Vazio(dados.Descricao),
            Permissoes = JsonSerializer.Serialize(permissoes),
            Escopos = EscoposDeAcesso.GravarDoCargo(escopos),
            Sistema = false,
            EmpresaId = empresaId
        };
        db.Cargos.Add(cargo);
        await db.SaveChangesAsync(cancellationToken);
        await AvisarAsync(empresaId, new { action = "roleCreated", roleId = cargo.Id }, cancellationToken);
        return CargoResposta.De(cargo);
    }

    public async Task<CargoResposta> AtualizarCargoAsync(int id, DadosDoCargo dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var ator = await AtorAsync(cancellationToken);
        var cargo = await BuscarCargoAsync(id, empresaId, cancellationToken);
        if (cargo.Sistema)
        {
            throw AppException.Forbidden(
                "O cargo de Administrador é mantido pelo sistema e não pode ser editado. Para dar acesso parcial a alguém, crie um cargo novo.");
        }
        GuardasDeAcesso.PodeConceder(ator, RegrasDeAcesso.PermissoesDoCargo(cargo));

        if (dados.Nome is not null)
        {
            var nome = dados.Nome.Trim();
            if (nome.Length < 2)
            {
                throw new AppException("O nome do cargo precisa de ao menos 2 letras.");
            }
            await ExigirNomeLivreAsync(nome, empresaId, cargo.Id, cancellationToken);
            cargo.Nome = nome;
        }
        if (dados.Descricao is not null)
        {
            cargo.Descricao = Vazio(dados.Descricao);
        }
        if (dados.Permissoes.ValueKind != JsonValueKind.Undefined)
        {
            var permissoes = CatalogoDePermissoes.ComDependencias(CatalogoDePermissoes.Sanitizar(dados.Permissoes));
            GuardasDeAcesso.PodeConceder(ator, permissoes);
            cargo.Permissoes = JsonSerializer.Serialize(permissoes);
        }
        if (dados.Escopos.ValueKind != JsonValueKind.Undefined)
        {
            var escopos = EscoposDeAcesso.LerDoCargo(Objeto(dados.Escopos));
            GuardasDeAcesso.PodeConcederEscopos(ator, EscoposDeAcesso.Resolver(false, escopos, new Dictionary<string, ExcecaoDeEscopo>()));
            cargo.Escopos = EscoposDeAcesso.GravarDoCargo(escopos);
        }

        await db.SaveChangesAsync(cancellationToken);
        await AvisarAsync(empresaId, new { action = "roleUpdated", roleId = cargo.Id }, cancellationToken);
        return CargoResposta.De(cargo);
    }

    public async Task RemoverCargoAsync(int id, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var ator = await AtorAsync(cancellationToken);
        var cargo = await BuscarCargoAsync(id, empresaId, cancellationToken);
        if (cargo.Sistema)
        {
            throw AppException.Forbidden("O cargo de Administrador é mantido pelo sistema e não pode ser excluído.");
        }
        GuardasDeAcesso.PodeConceder(ator, RegrasDeAcesso.PermissoesDoCargo(cargo));

        var ocupantes = await db.Usuarios.CountAsync(usuario => usuario.CargoId == cargo.Id, cancellationToken);
        if (ocupantes > 0)
        {
            throw new AppException($"{ocupantes} pessoa(s) estão neste cargo. Mova-as para outro cargo antes de excluí-lo.");
        }

        db.Cargos.Remove(cargo);
        await db.SaveChangesAsync(cancellationToken);
        await AvisarAsync(empresaId, new { action = "roleDeleted", roleId = id }, cancellationToken);
    }

    public async Task<AcessoDaPessoa> AcessoDoUsuarioAsync(int usuarioId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var alvo = await db.Usuarios.AsNoTracking().Include(usuario => usuario.Cargo)
            .FirstOrDefaultAsync(usuario => usuario.Id == usuarioId && usuario.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("Usuário não encontrado.");
        return Da(alvo, RegrasDeAcesso.Resolver(alvo));
    }

    public async Task<AcessoResolvido> DefinirAcessoDoUsuarioAsync(int usuarioId, DadosDoAcessoDoUsuario dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var atorId = usuarioAtual.Exigir().Id;
        var ator = await AtorAsync(cancellationToken);
        var alvo = await db.Usuarios.Include(usuario => usuario.Cargo)
            .FirstOrDefaultAsync(usuario => usuario.Id == usuarioId && usuario.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound("Usuário não encontrado.");

        GuardasDeAcesso.NaoEhSiMesmo(atorId, alvo.Id);
        var atual = RegrasDeAcesso.Resolver(alvo);
        GuardasDeAcesso.PodeMexerEm(ator, atual);

        var cargoNovo = alvo.Cargo;
        if (dados.CargoId.ValueKind == JsonValueKind.Null)
        {
            cargoNovo = null;
        }
        else if (dados.CargoId.ValueKind != JsonValueKind.Undefined)
        {
            var cargoId = dados.CargoId.ValueKind switch
            {
                JsonValueKind.Number when dados.CargoId.TryGetInt32(out var numero) => numero,
                JsonValueKind.String when int.TryParse(dados.CargoId.GetString(), out var texto) => texto,
                _ => throw AppException.NotFound("Cargo não encontrado.")
            };
            cargoNovo = await BuscarCargoAsync(cargoId, empresaId, cancellationToken);
        }

        var excecoes = dados.Excecoes.ValueKind == JsonValueKind.Undefined
            ? atual.Excecoes
            : new ExcecoesDeAcesso(
                CatalogoDePermissoes.Sanitizar(Propriedade(dados.Excecoes, "allow")),
                CatalogoDePermissoes.Sanitizar(Propriedade(dados.Excecoes, "deny")));
        GuardasDeAcesso.PodeConceder(ator, RegrasDeAcesso.AplicarExcecoes(RegrasDeAcesso.PermissoesDoCargo(cargoNovo), excecoes));

        var excecoesDeEscopo = dados.ExcecoesDeEscopo.ValueKind == JsonValueKind.Undefined
            ? atual.ExcecoesDeEscopo
            : EscoposDeAcesso.LerExcecoes(Objeto(dados.ExcecoesDeEscopo));
        GuardasDeAcesso.PodeConcederEscopos(ator, EscoposDeAcesso.Resolver(false, RegrasDeAcesso.EscoposDoCargo(cargoNovo), excecoesDeEscopo));

        var eraAdministrador = alvo.Cargo is { } anterior && RegrasDeAcesso.EhAdministrador(anterior);
        var continuaAdministrador = cargoNovo is not null && RegrasDeAcesso.EhAdministrador(cargoNovo);
        if (eraAdministrador && !continuaAdministrador && !ator.EhSuper)
        {
            var administradores = await db.Usuarios.CountAsync(usuario => usuario.EmpresaId == empresaId && usuario.CargoId == alvo.CargoId, cancellationToken);
            GuardasDeAcesso.SobraAdministrador(administradores - 1);
        }

        alvo.CargoId = cargoNovo?.Id;
        alvo.Cargo = cargoNovo;
        alvo.ExcecoesDeAcesso = RegrasDeAcesso.GravarExcecoes(excecoes);
        alvo.ExcecoesDeEscopo = EscoposDeAcesso.GravarExcecoes(excecoesDeEscopo);
        await db.SaveChangesAsync(cancellationToken);
        resolvedor.Esquecer(alvo.Id);

        await AvisarAsync(empresaId, new { action = "userAccessChanged", userId = alvo.Id }, cancellationToken);
        return RegrasDeAcesso.Resolver(alvo);
    }

    public async Task<Cargo> GarantirAdministradorAsync(int empresaId, CancellationToken cancellationToken)
    {
        var existente = await db.Cargos.FirstOrDefaultAsync(cargo => cargo.EmpresaId == empresaId && cargo.Slug == CatalogoDePermissoes.SlugDoAdministrador, cancellationToken);
        if (existente is not null)
        {
            return existente;
        }

        var cargo = NovoAdministrador(empresaId);
        db.Cargos.Add(cargo);
        await db.SaveChangesAsync(cancellationToken);
        return cargo;
    }

    public async Task<Cargo> BuscarCargoAsync(int id, int empresaId, CancellationToken cancellationToken) =>
        await db.Cargos.FirstOrDefaultAsync(cargo => cargo.Id == id && cargo.EmpresaId == empresaId, cancellationToken)
        ?? throw AppException.NotFound("Cargo não encontrado.");

    private Task<AcessoResolvido> AtorAsync(CancellationToken cancellationToken) =>
        resolvedor.ResolverAsync(usuarioAtual.Exigir().Id, cancellationToken);

    private async Task ExigirNomeLivreAsync(string nome, int empresaId, int? ignorar, CancellationToken cancellationToken)
    {
        if (await db.Cargos.AnyAsync(cargo => cargo.EmpresaId == empresaId && cargo.Nome == nome && cargo.Id != ignorar, cancellationToken))
        {
            throw new AppException($"Já existe um cargo chamado \"{nome}\".");
        }
    }

    private Task AvisarAsync(int empresaId, object payload, CancellationToken cancellationToken) =>
        realtime.ToCompanyAsync(empresaId, "access", payload, cancellationToken);

    private static string? ValidarNome(string? nome, bool obrigatorio)
    {
        if (string.IsNullOrWhiteSpace(nome))
        {
            return obrigatorio ? throw new AppException("O cargo precisa de um nome.") : null;
        }
        if (nome.Length < 2)
        {
            throw new AppException("name must be at least 2 characters");
        }
        if (nome.Length > 60)
        {
            throw new AppException("name must be at most 60 characters");
        }
        return nome.Trim();
    }

    private static AcessoDaPessoa Da(Usuario usuario, AcessoResolvido acesso) => new(
        new PessoaDoAcesso(usuario.Id, usuario.Nome, usuario.Email),
        acesso.Permissoes, acesso.Escopos, acesso.Cargo, acesso.Excecoes, acesso.ExcecoesDeEscopo, acesso.EhSuper);

    private static string? Vazio(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private static JsonElement? Objeto(JsonElement valor) => valor.ValueKind == JsonValueKind.Object ? valor : null;

    private static JsonElement? Propriedade(JsonElement objeto, string nome) =>
        objeto.ValueKind == JsonValueKind.Object && objeto.TryGetProperty(nome, out var valor) ? valor : null;
}
