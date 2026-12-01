using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Usuarios;
using Unmess.Domain.Veiculos;

namespace Unmess.Application.Veiculos;

public sealed record VeiculoResposta(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("brand")] string Marca,
    [property: JsonPropertyName("model")] string Modelo,
    [property: JsonPropertyName("version")] string? Versao,
    [property: JsonPropertyName("modelYear")] int? AnoModelo,
    [property: JsonPropertyName("manufactureYear")] int? AnoFabricacao,
    [property: JsonPropertyName("plate")] string? Placa,
    [property: JsonPropertyName("color")] string? Cor,
    [property: JsonPropertyName("mileage")] int? Quilometragem,
    [property: JsonPropertyName("fuel")] string? Combustivel,
    [property: JsonPropertyName("transmission")] string? Cambio,
    [property: JsonPropertyName("price")] decimal Preco,
    [property: JsonPropertyName("status")] string Situacao,
    [property: JsonPropertyName("notes")] string? Observacoes,
    [property: JsonPropertyName("photoUrl")] string? Foto,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CriadoEm,
    [property: JsonPropertyName("updatedAt")] DateTimeOffset AtualizadoEm)
{
    [JsonPropertyName("title")]
    public string Titulo => string.Join(" ", new[] { Marca, Modelo, Versao }.Where(parte => !string.IsNullOrWhiteSpace(parte)));

    public static VeiculoResposta De(Veiculo veiculo) => new(
        veiculo.Id, veiculo.Marca, veiculo.Modelo, veiculo.Versao, veiculo.AnoModelo, veiculo.AnoFabricacao, veiculo.Placa, veiculo.Cor,
        veiculo.Quilometragem, veiculo.Combustivel, veiculo.Cambio, veiculo.Preco, veiculo.Situacao, veiculo.Observacoes, veiculo.Foto,
        veiculo.CriadoEm, veiculo.AtualizadoEm);
}

public sealed record DadosDoVeiculo
{
    [JsonPropertyName("brand")] public string? Marca { get; init; }
    [JsonPropertyName("model")] public string? Modelo { get; init; }
    [JsonPropertyName("version")] public string? Versao { get; init; }
    [JsonPropertyName("modelYear")] public int? AnoModelo { get; init; }
    [JsonPropertyName("manufactureYear")] public int? AnoFabricacao { get; init; }
    [JsonPropertyName("plate")] public string? Placa { get; init; }
    [JsonPropertyName("color")] public string? Cor { get; init; }
    [JsonPropertyName("mileage")] public int? Quilometragem { get; init; }
    [JsonPropertyName("fuel")] public string? Combustivel { get; init; }
    [JsonPropertyName("transmission")] public string? Cambio { get; init; }
    [JsonPropertyName("price")] public decimal? Preco { get; init; }
    [JsonPropertyName("status")] public string? Situacao { get; init; }
    [JsonPropertyName("notes")] public string? Observacoes { get; init; }
    [JsonPropertyName("photoUrl")] public string? Foto { get; init; }
}

public sealed record ListaDeVeiculos(
    [property: JsonPropertyName("vehicles")] IReadOnlyList<VeiculoResposta> Veiculos,
    [property: JsonPropertyName("count")] int Total,
    [property: JsonPropertyName("hasMore")] bool TemMais);

public sealed record InteresseResposta(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("vehicleId")] int VeiculoId,
    [property: JsonPropertyName("contactId")] int ContatoId,
    [property: JsonPropertyName("ticketId")] int? TicketId,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CriadoEm,
    [property: JsonPropertyName("vehicle")] VeiculoResposta? Veiculo);

public sealed record DadosDoInteresse
{
    [JsonPropertyName("vehicleId")] public int? VeiculoId { get; init; }
    [JsonPropertyName("contactId")] public int? ContatoId { get; init; }
    [JsonPropertyName("ticketId")] public int? TicketId { get; init; }
}

public sealed class VeiculoService(IUnmessDbContext db, IUsuarioAtual usuarioAtual, IRealtimePublisher realtime)
{
    public const string ErroNaoEncontrado = "ERR_VEHICLE_NOT_FOUND";
    public const string ErroSituacaoInvalida = "ERR_VEHICLE_STATUS_INVALID";
    public const string ErroPrecoInvalido = "ERR_VEHICLE_PRICE_INVALID";
    public const string ErroContatoNaoEncontrado = "ERR_NO_CONTACT_FOUND";
    public const string ErroInteresseNaoEncontrado = "ERR_VEHICLE_INTEREST_NOT_FOUND";
    public const string ErroInteresseDuplicado = "ERR_VEHICLE_INTEREST_DUPLICATED";
    public const int TamanhoDaPagina = 40;

    public async Task<ListaDeVeiculos> ListarAsync(string? busca, string? situacao, string? pagina, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var consulta = db.Veiculos.AsNoTracking().Where(veiculo => veiculo.EmpresaId == empresaId);
        if (!string.IsNullOrWhiteSpace(situacao))
        {
            consulta = consulta.Where(veiculo => veiculo.Situacao == situacao);
        }
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = $"%{busca.Trim()}%";
            consulta = consulta.Where(veiculo =>
                EF.Functions.Like(veiculo.Marca, termo) || EF.Functions.Like(veiculo.Modelo, termo) ||
                (veiculo.Versao != null && EF.Functions.Like(veiculo.Versao, termo)) ||
                (veiculo.Placa != null && EF.Functions.Like(veiculo.Placa, termo)));
        }

        var total = await consulta.CountAsync(cancellationToken);
        var deslocamento = Paging.Offset(pagina, TamanhoDaPagina);
        var veiculos = await consulta
            .OrderBy(veiculo => veiculo.Situacao == SituacoesDoVeiculo.Vendido)
            .ThenByDescending(veiculo => veiculo.CriadoEm)
            .Skip(deslocamento)
            .Take(TamanhoDaPagina)
            .ToListAsync(cancellationToken);
        return new ListaDeVeiculos(veiculos.Select(VeiculoResposta.De).ToList(), total, total > deslocamento + veiculos.Count);
    }

    public async Task<VeiculoResposta> MostrarAsync(int id, CancellationToken cancellationToken) =>
        VeiculoResposta.De(await BuscarAsync(id, usuarioAtual.EmpresaIdObrigatoria(), rastrear: false, cancellationToken));

    public async Task<VeiculoResposta> CriarAsync(DadosDoVeiculo dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        Validation.Required(dados.Marca, "brand");
        Validation.Required(dados.Modelo, "model");
        var veiculo = new Veiculo { EmpresaId = empresaId };
        Aplicar(veiculo, dados);
        db.Veiculos.Add(veiculo);
        await db.SaveChangesAsync(cancellationToken);
        return await AvisarAsync(empresaId, "create", veiculo, cancellationToken);
    }

    public async Task<VeiculoResposta> AtualizarAsync(int id, DadosDoVeiculo dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var veiculo = await BuscarAsync(id, empresaId, rastrear: true, cancellationToken);
        if (dados.Marca is not null) Validation.Required(dados.Marca, "brand");
        if (dados.Modelo is not null) Validation.Required(dados.Modelo, "model");
        Aplicar(veiculo, dados);
        await db.SaveChangesAsync(cancellationToken);
        return await AvisarAsync(empresaId, "update", veiculo, cancellationToken);
    }

    public async Task RemoverAsync(int id, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var veiculo = await BuscarAsync(id, empresaId, rastrear: true, cancellationToken);
        db.InteressesEmVeiculos.RemoveRange(await db.InteressesEmVeiculos.Where(item => item.VeiculoId == id).ToListAsync(cancellationToken));
        db.Veiculos.Remove(veiculo);
        await db.SaveChangesAsync(cancellationToken);
        await realtime.ToCompanyAsync(empresaId, "vehicle", new { action = "delete", vehicleId = id }, cancellationToken);
    }

    public async Task<IReadOnlyList<InteresseResposta>> InteressesAsync(int? contatoId, int? veiculoId, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var consulta = db.InteressesEmVeiculos.AsNoTracking().Include(item => item.Veiculo).Where(item => item.EmpresaId == empresaId);
        if (contatoId is not null) consulta = consulta.Where(item => item.ContatoId == contatoId);
        if (veiculoId is not null) consulta = consulta.Where(item => item.VeiculoId == veiculoId);
        var interesses = await consulta.OrderByDescending(item => item.CriadoEm).Take(100).ToListAsync(cancellationToken);
        return interesses.Select(Interesse).ToList();
    }

    public async Task<InteresseResposta> RegistrarInteresseAsync(DadosDoInteresse dados, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        if (dados.VeiculoId is not { } veiculoId || dados.ContatoId is not { } contatoId)
        {
            throw new AppException("vehicleId and contactId are required fields");
        }

        var veiculo = await BuscarAsync(veiculoId, empresaId, rastrear: false, cancellationToken);
        if (!await db.Contatos.AnyAsync(contato => contato.Id == contatoId && contato.EmpresaId == empresaId, cancellationToken))
        {
            throw AppException.NotFound(ErroContatoNaoEncontrado);
        }
        if (await db.InteressesEmVeiculos.AnyAsync(item => item.VeiculoId == veiculoId && item.ContatoId == contatoId, cancellationToken))
        {
            throw new AppException(ErroInteresseDuplicado);
        }

        var ticketId = dados.TicketId is { } informado && await db.Tickets.AnyAsync(ticket => ticket.Id == informado && ticket.EmpresaId == empresaId, cancellationToken)
            ? informado
            : (int?)null;
        var interesse = new InteresseEmVeiculo { EmpresaId = empresaId, VeiculoId = veiculoId, ContatoId = contatoId, TicketId = ticketId };
        db.InteressesEmVeiculos.Add(interesse);
        await db.SaveChangesAsync(cancellationToken);
        interesse.Veiculo = veiculo;

        var resposta = Interesse(interesse);
        await realtime.ToCompanyAsync(empresaId, "vehicleInterest", new { action = "create", interest = resposta }, cancellationToken);
        return resposta;
    }

    public async Task RemoverInteresseAsync(int id, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var interesse = await db.InteressesEmVeiculos.FirstOrDefaultAsync(item => item.Id == id && item.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound(ErroInteresseNaoEncontrado);
        db.InteressesEmVeiculos.Remove(interesse);
        await db.SaveChangesAsync(cancellationToken);
        await realtime.ToCompanyAsync(empresaId, "vehicleInterest", new { action = "delete", interestId = id, contactId = interesse.ContatoId }, cancellationToken);
    }

    public static void Aplicar(Veiculo veiculo, DadosDoVeiculo dados)
    {
        if (dados.Situacao is not null && !SituacoesDoVeiculo.Todas.Contains(dados.Situacao))
        {
            throw new AppException(ErroSituacaoInvalida);
        }
        if (dados.Preco is < 0)
        {
            throw new AppException(ErroPrecoInvalido);
        }

        if (dados.Marca is not null) veiculo.Marca = dados.Marca.Trim();
        if (dados.Modelo is not null) veiculo.Modelo = dados.Modelo.Trim();
        if (dados.Versao is not null) veiculo.Versao = Vazio(dados.Versao);
        if (dados.AnoModelo is not null) veiculo.AnoModelo = dados.AnoModelo;
        if (dados.AnoFabricacao is not null) veiculo.AnoFabricacao = dados.AnoFabricacao;
        if (dados.Placa is not null) veiculo.Placa = Vazio(dados.Placa)?.ToUpperInvariant();
        if (dados.Cor is not null) veiculo.Cor = Vazio(dados.Cor);
        if (dados.Quilometragem is not null) veiculo.Quilometragem = dados.Quilometragem;
        if (dados.Combustivel is not null) veiculo.Combustivel = Vazio(dados.Combustivel);
        if (dados.Cambio is not null) veiculo.Cambio = Vazio(dados.Cambio);
        if (dados.Preco is not null) veiculo.Preco = dados.Preco.Value;
        if (dados.Situacao is not null) veiculo.Situacao = dados.Situacao;
        if (dados.Observacoes is not null) veiculo.Observacoes = Vazio(dados.Observacoes);
        if (dados.Foto is not null) veiculo.Foto = Vazio(dados.Foto);
    }

    private static string? Vazio(string valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private static InteresseResposta Interesse(InteresseEmVeiculo interesse) => new(
        interesse.Id, interesse.VeiculoId, interesse.ContatoId, interesse.TicketId, interesse.CriadoEm,
        interesse.Veiculo is null ? null : VeiculoResposta.De(interesse.Veiculo));

    private async Task<VeiculoResposta> AvisarAsync(int empresaId, string acao, Veiculo veiculo, CancellationToken cancellationToken)
    {
        var resposta = VeiculoResposta.De(veiculo);
        await realtime.ToCompanyAsync(empresaId, "vehicle", new { action = acao, vehicle = resposta }, cancellationToken);
        return resposta;
    }

    private async Task<Veiculo> BuscarAsync(int id, int empresaId, bool rastrear, CancellationToken cancellationToken)
    {
        var consulta = rastrear ? db.Veiculos : db.Veiculos.AsNoTracking();
        return await consulta.FirstOrDefaultAsync(veiculo => veiculo.Id == id && veiculo.EmpresaId == empresaId, cancellationToken)
            ?? throw AppException.NotFound(ErroNaoEncontrado);
    }
}
