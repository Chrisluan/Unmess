using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Conexoes;
using Unmess.Domain.Filas;

namespace Unmess.Application.Setores;

public sealed record SetorDeEntradaResolvido(int? FilaId, bool AguardaEscolha, IReadOnlyList<Fila> SetoresDoNumero);

public sealed record NumeroResolvido(int ConexaoId, string? Aviso = null);

public sealed class ResolvedorDeSetor(IUnmessDbContext db, SeletorDeConexao seletorDeConexao)
{
    public const string ErroFilaNaoEncontrada = "ERR_QUEUE_NOT_FOUND";

    public async Task<IReadOnlyList<Fila>> SetoresDoNumeroAsync(int conexaoId, int empresaId, CancellationToken cancellationToken) =>
        await db.Filas.AsNoTracking()
            .Where(fila => fila.EmpresaId == empresaId && fila.Conexoes.Any(conexao => conexao.Id == conexaoId))
            .OrderBy(fila => fila.Nome).ThenBy(fila => fila.Id)
            .ToListAsync(cancellationToken);

    public async Task<int?> SetorPadraoAsync(int empresaId, CancellationToken cancellationToken) =>
        await db.Filas.AsNoTracking().Where(fila => fila.Padrao && fila.EmpresaId == empresaId)
            .OrderBy(fila => fila.Id).Select(fila => (int?)fila.Id).FirstOrDefaultAsync(cancellationToken);

    public async Task<SetorDeEntradaResolvido> EntradaAsync(int conexaoId, int empresaId, bool permiteMenu, CancellationToken cancellationToken)
    {
        var setores = await SetoresDoNumeroAsync(conexaoId, empresaId, cancellationToken);
        var entrada = RegrasDeSetor.Entrada(setores.Select(setor => setor.Id).ToList(), await SetorPadraoAsync(empresaId, cancellationToken), permiteMenu);
        return new SetorDeEntradaResolvido(entrada.FilaId, entrada.AguardaEscolha, setores);
    }

    public async Task<NumeroResolvido> NumeroAsync(int empresaId, int? filaId, ModoDeEscolha modo, int? atualId, int? explicitoId, int? usuarioId, CancellationToken cancellationToken)
    {
        if (explicitoId is not null)
        {
            var explicita = await db.ConexoesWhatsapp.AsNoTracking()
                .FirstOrDefaultAsync(conexao => conexao.Id == explicitoId && conexao.EmpresaId == empresaId, cancellationToken)
                ?? throw AppException.NotFound(ConexaoService.ErroNaoEncontrada);
            if (explicita.Situacao != SituacaoDaConexao.Conectada) throw new AppException(SeletorDeConexao.ErroConexaoNaoIniciada);
        }

        if (filaId is not null)
        {
            var numeros = await db.ConexoesWhatsapp.AsNoTracking()
                .Where(conexao => conexao.EmpresaId == empresaId && conexao.Filas.Any(fila => fila.Id == filaId))
                .OrderBy(conexao => conexao.Id)
                .Select(conexao => new NumeroDoSetor(conexao.Id, conexao.Situacao))
                .ToListAsync(cancellationToken);
            var preferido = usuarioId is null
                ? null
                : await db.Usuarios.Where(usuario => usuario.Id == usuarioId && usuario.EmpresaId == empresaId)
                    .Select(usuario => usuario.ConexaoWhatsappId).FirstOrDefaultAsync(cancellationToken);
            var padrao = await db.ConexoesWhatsapp.Where(conexao => conexao.EmpresaId == empresaId && conexao.Padrao)
                .OrderBy(conexao => conexao.Id).Select(conexao => (int?)conexao.Id).FirstOrDefaultAsync(cancellationToken);

            var escolha = RegrasDeSetor.EscolherNumero(numeros, modo, atualId, explicitoId, preferido, padrao);
            if (escolha.Erro is not null) throw new AppException(escolha.Erro);
            if (escolha.ConexaoId is { } escolhida) return new NumeroResolvido(escolhida, escolha.Aviso);
        }

        return new NumeroResolvido(explicitoId ?? atualId ?? (await seletorDeConexao.PadraoAsync(empresaId, usuarioId, null, cancellationToken)).Id);
    }

    public async Task<int> NumeroComContingenciaAsync(int empresaId, int? filaId, int? explicitoId, int? usuarioId, CancellationToken cancellationToken)
    {
        try
        {
            return (await NumeroAsync(empresaId, filaId, ModoDeEscolha.Criacao, null, explicitoId, usuarioId, cancellationToken)).ConexaoId;
        }
        catch (AppException exception) when (explicitoId is null && exception.Message == RegrasDeSetor.ErroSetorSemNumeroConectado)
        {
            return (await seletorDeConexao.PadraoAsync(empresaId, usuarioId, null, cancellationToken)).Id;
        }
    }

    public async Task<List<Fila>> ValidarSetoresAsync(IReadOnlyCollection<int> ids, int empresaId, CancellationToken cancellationToken)
    {
        var unicos = ids.Distinct().ToList();
        if (unicos.Count == 0) return [];
        var setores = await db.Filas.Where(fila => unicos.Contains(fila.Id) && fila.EmpresaId == empresaId).ToListAsync(cancellationToken);
        return setores.Count == unicos.Count ? setores : throw new AppException(ErroFilaNaoEncontrada);
    }
}
