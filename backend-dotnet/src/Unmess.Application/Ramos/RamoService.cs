using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Modulos;
using Unmess.Application.Usuarios;
using Unmess.Domain.Crm;

namespace Unmess.Application.Ramos;

public sealed record RamoResposta(
    [property: JsonPropertyName("key")] string Chave,
    [property: JsonPropertyName("label")] string Rotulo,
    [property: JsonPropertyName("description")] string Descricao,
    [property: JsonPropertyName("icon")] string Icone,
    [property: JsonPropertyName("modules")] IReadOnlyList<string> Modulos,
    [property: JsonPropertyName("vocabulary")] IReadOnlyDictionary<string, string> Vocabulario,
    [property: JsonPropertyName("funnel")] string? Funil)
{
    public static RamoResposta De(DefinicaoDeRamo ramo) =>
        new(ramo.Chave, ramo.Rotulo, ramo.Descricao, ramo.Icone, ramo.Ativar, ramo.Vocabulario, ramo.Funil?.Nome);
}

public sealed record RamoAtual(
    [property: JsonPropertyName("key")] string? Chave,
    [property: JsonPropertyName("label")] string? Rotulo,
    [property: JsonPropertyName("vocabulary")] IReadOnlyDictionary<string, string> Vocabulario);

public sealed record RamoAplicado(
    [property: JsonPropertyName("segment")] RamoAtual Ramo,
    [property: JsonPropertyName("boardCreated")] bool QuadroCriado);

public sealed class RamoService(IUnmessDbContext db, IUsuarioAtual usuarioAtual, ModuloService modulos, IRealtimePublisher realtime)
{
    public const string ErroNaoEncontrado = "ERR_SEGMENT_NOT_FOUND";

    public static IReadOnlyList<RamoResposta> Listar() => CatalogoDeRamos.Todos.Select(RamoResposta.De).ToList();

    public async Task<RamoAtual> AtualAsync(CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var chave = await db.Empresas.AsNoTracking().Where(empresa => empresa.Id == empresaId).Select(empresa => empresa.Ramo).FirstOrDefaultAsync(cancellationToken);
        return Atual(CatalogoDeRamos.Buscar(chave));
    }

    public async Task<DefinicaoDeRamo?> DefinicaoAtualAsync(int empresaId, CancellationToken cancellationToken)
    {
        var chave = await db.Empresas.AsNoTracking().Where(empresa => empresa.Id == empresaId).Select(empresa => empresa.Ramo).FirstOrDefaultAsync(cancellationToken);
        return CatalogoDeRamos.Buscar(chave);
    }

    public async Task<RamoAplicado> AplicarAsync(string chave, CancellationToken cancellationToken)
    {
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var ramo = CatalogoDeRamos.Buscar(chave) ?? throw AppException.NotFound(ErroNaoEncontrado);
        var empresa = await db.Empresas.FirstAsync(item => item.Id == empresaId, cancellationToken);

        await using var transacao = await db.Database.BeginTransactionAsync(cancellationToken);
        empresa.Ramo = ramo.Chave;
        var quadroCriado = ramo.Funil is not null && await CriarFunilAsync(ramo, empresaId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await modulos.AplicarAsync(empresaId, ramo.Ativar, ramo.Desativar, cancellationToken);
        await transacao.CommitAsync(cancellationToken);

        var atual = Atual(ramo);
        await realtime.ToCompanyAsync(empresaId, "segment", new { action = "update", segment = atual }, cancellationToken);
        return new RamoAplicado(atual, quadroCriado);
    }

    private async Task<bool> CriarFunilAsync(DefinicaoDeRamo ramo, int empresaId, CancellationToken cancellationToken)
    {
        var modelo = ramo.Funil!;
        if (await db.Quadros.AnyAsync(quadro => quadro.EmpresaId == empresaId && quadro.Nome == modelo.Nome, cancellationToken))
        {
            return false;
        }

        var ordem = await db.Quadros.Where(quadro => quadro.EmpresaId == empresaId).Select(quadro => (int?)quadro.Ordem).MaxAsync(cancellationToken) ?? -1;
        var jaTemFunil = await db.Quadros.AnyAsync(quadro => quadro.EmpresaId == empresaId && quadro.EhFunilDeVendas, cancellationToken);
        db.Quadros.Add(new Quadro
        {
            Nome = modelo.Nome,
            Cor = modelo.Cor,
            Ordem = ordem + 1,
            EmpresaId = empresaId,
            EhFunilDeVendas = !jaTemFunil,
            Etapas = modelo.Etapas.Select((etapa, posicao) => new EtapaDoFunil
            {
                Nome = etapa.Nome,
                Cor = etapa.Cor,
                Tipo = etapa.Tipo,
                EhInicial = etapa.Inicial,
                EhFinal = etapa.Final,
                EhGanho = etapa.Final,
                Ordem = posicao,
                EmpresaId = empresaId
            }).ToList()
        });
        return true;
    }

    private static RamoAtual Atual(DefinicaoDeRamo? ramo) =>
        new(ramo?.Chave, ramo?.Rotulo, ramo?.Vocabulario ?? new Dictionary<string, string>());
}
