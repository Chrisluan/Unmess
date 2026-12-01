using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Permissoes;
using Unmess.Application.Ramos;
using Unmess.Application.Usuarios;
using Unmess.Domain.Layouts;

namespace Unmess.Application.Layouts;

public sealed record LayoutResposta(
    [property: JsonPropertyName("slot")] string Slot,
    [property: JsonPropertyName("items")] IReadOnlyList<ItemDeLayout> Itens,
    [property: JsonPropertyName("source")] string Origem,
    [property: JsonPropertyName("locked")] bool Travado,
    [property: JsonPropertyName("editable")] bool Editavel,
    [property: JsonPropertyName("canManage")] bool PodeGerenciar,
    [property: JsonPropertyName("roleId")] int? CargoId);

public sealed record DadosDoLayout
{
    [JsonPropertyName("scope")] public string? Escopo { get; init; }
    [JsonPropertyName("roleId")] public int? CargoId { get; init; }
    [JsonPropertyName("items")] public List<ItemDeLayout>? Itens { get; init; }
    [JsonPropertyName("locked")] public bool? Travado { get; init; }
}

public static class OrigensDeLayout
{
    public const string Usuario = "user";
    public const string Cargo = "role";
    public const string Empresa = "company";
    public const string Ramo = "segment";
    public const string Padrao = "default";
}

public sealed partial class LayoutService(IUnmessDbContext db, IUsuarioAtual usuarioAtual, RamoService ramos, ResolvedorDePermissoes permissoes)
{
    public const string ErroSlotInvalido = "ERR_LAYOUT_SLOT_INVALID";
    public const string ErroEscopoInvalido = "ERR_LAYOUT_SCOPE_INVALID";
    public const string ErroItensInvalidos = "ERR_LAYOUT_ITEMS_INVALID";
    public const string ErroTravado = "ERR_LAYOUT_LOCKED";
    public const string ErroCargoNaoEncontrado = "ERR_ROLE_NOT_FOUND";
    public const int MaximoDeItens = 40;
    public const int MaximoDaConfiguracao = 4096;

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public async Task<LayoutResposta> ObterAsync(string slot, CancellationToken cancellationToken)
    {
        ExigirSlot(slot);
        var usuario = usuarioAtual.Exigir();
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var cargoId = await CargoDoUsuarioAsync(usuario.Id, cancellationToken);
        var registros = await db.Layouts.AsNoTracking().Where(item => item.EmpresaId == empresaId && item.Slot == slot).ToListAsync(cancellationToken);

        var daEmpresa = registros.FirstOrDefault(item => item.Escopo == EscoposDeLayout.Empresa);
        var doCargo = cargoId is null ? null : registros.FirstOrDefault(item => item.Escopo == EscoposDeLayout.Cargo && item.CargoId == cargoId);
        var doUsuario = registros.FirstOrDefault(item => item.Escopo == EscoposDeLayout.Usuario && item.UsuarioId == usuario.Id);
        var travado = daEmpresa?.Travado == true || doCargo?.Travado == true;
        var gerencia = await GerenciaAsync(usuario.Id, cancellationToken);

        var (itens, origem) = Escolher(daEmpresa, doCargo, doUsuario) switch
        {
            { } escolhido => (Ler(escolhido.Itens), escolhido.Escopo),
            null => await PadraoAsync(slot, empresaId, cancellationToken)
        };

        return new LayoutResposta(slot, itens, origem, travado, !travado || gerencia, gerencia, cargoId);
    }

    public async Task<LayoutResposta> SalvarAsync(string slot, DadosDoLayout dados, CancellationToken cancellationToken)
    {
        ExigirSlot(slot);
        var usuario = usuarioAtual.Exigir();
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var escopo = dados.Escopo ?? EscoposDeLayout.Usuario;
        if (!EscoposDeLayout.Valido(escopo))
        {
            throw new AppException(ErroEscopoInvalido);
        }

        var itens = Validar(dados.Itens);
        var registro = await RegistroParaGravarAsync(slot, escopo, dados.CargoId, usuario.Id, await GerenciaAsync(usuario.Id, cancellationToken), empresaId, cancellationToken);
        registro.Itens = JsonSerializer.Serialize(itens);
        registro.Travado = escopo != EscoposDeLayout.Usuario && dados.Travado == true;
        await db.SaveChangesAsync(cancellationToken);
        return await ObterAsync(slot, cancellationToken);
    }

    public async Task<LayoutResposta> RemoverAsync(string slot, string? escopo, int? cargoId, CancellationToken cancellationToken)
    {
        ExigirSlot(slot);
        var usuario = usuarioAtual.Exigir();
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        escopo ??= EscoposDeLayout.Usuario;
        if (!EscoposDeLayout.Valido(escopo))
        {
            throw new AppException(ErroEscopoInvalido);
        }
        if (escopo != EscoposDeLayout.Usuario && !await GerenciaAsync(usuario.Id, cancellationToken))
        {
            throw AppException.Forbidden();
        }

        var consulta = db.Layouts.Where(item => item.EmpresaId == empresaId && item.Slot == slot && item.Escopo == escopo);
        consulta = escopo switch
        {
            EscoposDeLayout.Usuario => consulta.Where(item => item.UsuarioId == usuario.Id),
            EscoposDeLayout.Cargo => consulta.Where(item => item.CargoId == cargoId),
            _ => consulta
        };

        db.Layouts.RemoveRange(await consulta.ToListAsync(cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
        return await ObterAsync(slot, cancellationToken);
    }

    public static IReadOnlyList<ItemDeLayout> Validar(IReadOnlyList<ItemDeLayout>? itens)
    {
        if (itens is null || itens.Count > MaximoDeItens)
        {
            throw new AppException(ErroItensInvalidos);
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in itens)
        {
            var valido = item is not null && !string.IsNullOrWhiteSpace(item.Id) && item.Id.Length <= 64 && ids.Add(item.Id)
                && item.Widget is { Length: <= 80 } && ChaveDeWidget().IsMatch(item.Widget)
                && item.X is >= 0 and <= 200 && item.Y is >= 0 and <= 1000
                && item.W is >= 1 and <= 24 && item.H is >= 1 and <= 40
                && ConfiguracaoValida(item.Configuracao);
            if (!valido)
            {
                throw new AppException(ErroItensInvalidos);
            }
        }

        return itens;
    }

    private static bool ConfiguracaoValida(JsonElement? configuracao) =>
        configuracao is null
        || configuracao.Value.ValueKind == JsonValueKind.Null
        || (configuracao.Value.ValueKind == JsonValueKind.Object && configuracao.Value.GetRawText().Length <= MaximoDaConfiguracao);

    private static LayoutDeTela? Escolher(LayoutDeTela? daEmpresa, LayoutDeTela? doCargo, LayoutDeTela? doUsuario)
    {
        if (daEmpresa?.Travado == true) return daEmpresa;
        if (doCargo?.Travado == true) return doCargo;
        return doUsuario ?? doCargo ?? daEmpresa;
    }

    private async Task<(IReadOnlyList<ItemDeLayout>, string)> PadraoAsync(string slot, int empresaId, CancellationToken cancellationToken)
    {
        var ramo = await ramos.DefinicaoAtualAsync(empresaId, cancellationToken);
        return ramo?.Layouts.TryGetValue(slot, out var doRamo) == true
            ? (doRamo, OrigensDeLayout.Ramo)
            : (LayoutsPadrao.Do(slot), OrigensDeLayout.Padrao);
    }

    private async Task<LayoutDeTela> RegistroParaGravarAsync(string slot, string escopo, int? cargoId, int usuarioId, bool ehAdmin, int empresaId, CancellationToken cancellationToken)
    {
        var registros = await db.Layouts.Where(item => item.EmpresaId == empresaId && item.Slot == slot).ToListAsync(cancellationToken);

        if (escopo == EscoposDeLayout.Usuario)
        {
            var cargoDoUsuario = await CargoDoUsuarioAsync(usuarioId, cancellationToken);
            var travado = registros.Any(item => item.Travado && (item.Escopo == EscoposDeLayout.Empresa || (item.Escopo == EscoposDeLayout.Cargo && item.CargoId == cargoDoUsuario)));
            if (travado && !ehAdmin)
            {
                throw AppException.Forbidden(ErroTravado);
            }
            return registros.FirstOrDefault(item => item.Escopo == escopo && item.UsuarioId == usuarioId)
                ?? Novo(new LayoutDeTela { EmpresaId = empresaId, Slot = slot, Escopo = escopo, UsuarioId = usuarioId });
        }

        if (!ehAdmin)
        {
            throw AppException.Forbidden();
        }

        if (escopo == EscoposDeLayout.Cargo)
        {
            if (cargoId is null || !await db.Cargos.AnyAsync(cargo => cargo.Id == cargoId && cargo.EmpresaId == empresaId, cancellationToken))
            {
                throw AppException.NotFound(ErroCargoNaoEncontrado);
            }
            return registros.FirstOrDefault(item => item.Escopo == escopo && item.CargoId == cargoId)
                ?? Novo(new LayoutDeTela { EmpresaId = empresaId, Slot = slot, Escopo = escopo, CargoId = cargoId });
        }

        return registros.FirstOrDefault(item => item.Escopo == escopo)
            ?? Novo(new LayoutDeTela { EmpresaId = empresaId, Slot = slot, Escopo = escopo });
    }

    private Task<bool> GerenciaAsync(int usuarioId, CancellationToken cancellationToken) =>
        permissoes.PossuiAsync(usuarioId, "settings:edit", cancellationToken);

    private LayoutDeTela Novo(LayoutDeTela registro)
    {
        db.Layouts.Add(registro);
        return registro;
    }

    private async Task<int?> CargoDoUsuarioAsync(int usuarioId, CancellationToken cancellationToken) =>
        await db.Usuarios.AsNoTracking().Where(usuario => usuario.Id == usuarioId).Select(usuario => usuario.CargoId).FirstOrDefaultAsync(cancellationToken);

    private static IReadOnlyList<ItemDeLayout> Ler(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<ItemDeLayout>>(json, Json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static void ExigirSlot(string slot)
    {
        if (!SlotsDeLayout.Existe(slot))
        {
            throw AppException.NotFound(ErroSlotInvalido);
        }
    }

    [GeneratedRegex("^[a-z0-9]+(\\.[a-z0-9-]+)+$")]
    private static partial Regex ChaveDeWidget();
}
