using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Configuracoes;

namespace Unmess.Application.Consistencia;

public sealed class FonteDoBanco(IUnmessDbContext db, int empresaId) : IFonteDeConsistencia
{
    private readonly Dictionary<string, object> _memoria = [];

    private async Task<T> Lembrar<T>(string chave, Func<Task<T>> ler)
    {
        if (_memoria.TryGetValue(chave, out var guardado))
        {
            return (T)guardado;
        }
        var valor = await ler();
        _memoria[chave] = valor!;
        return valor;
    }

    public async Task<string> ConfiguracaoAsync(string chave)
    {
        var valores = await Lembrar("configuracoes", async () =>
            (await db.Configuracoes.AsNoTracking().Where(item => item.EmpresaId == empresaId).ToListAsync())
                .GroupBy(item => item.Chave).ToDictionary(grupo => grupo.Key, grupo => grupo.First().Valor));
        return valores.GetValueOrDefault(chave) ?? CatalogoDeConfiguracoes.Padrao(chave);
    }

    public Task<IReadOnlyList<StatusDoTicket>> StatusDeTicketAsync() =>
        Lembrar<IReadOnlyList<StatusDoTicket>>("status", async () =>
            await db.SituacoesDeTicket.AsNoTracking().Where(item => item.EmpresaId == empresaId)
                .Select(item => new StatusDoTicket(item.Id, item.Nome, item.Tipo, item.Padrao)).ToListAsync());

    public Task<IReadOnlyList<FilaVerificada>> FilasAsync() =>
        Lembrar<IReadOnlyList<FilaVerificada>>("filas", async () =>
        {
            var filas = await db.Filas.AsNoTracking().Where(fila => fila.EmpresaId == empresaId)
                .Select(fila => new { fila.Id, fila.Nome, fila.Padrao, Usuarios = fila.Usuarios.Count(usuario => usuario.EmpresaId == empresaId) }).ToListAsync();
            var conexoes = await ConexoesAsync();
            return filas.Select(fila => new FilaVerificada(fila.Id, fila.Nome, fila.Padrao, fila.Usuarios,
                conexoes.Where(conexao => conexao.Filas.Contains(fila.Id)).Select(conexao => conexao.Id).ToList())).ToList();
        });

    public Task<IReadOnlyList<DiaVerificado>> HorariosAsync() =>
        Lembrar<IReadOnlyList<DiaVerificado>>("horarios", async () =>
            await db.HorariosDeAtendimento.AsNoTracking().Where(item => item.EmpresaId == empresaId)
                .Select(item => new DiaVerificado(item.DiaDaSemana, item.Ativo, item.Inicio ?? "", item.Fim ?? "")).ToListAsync());

    public Task<IReadOnlyList<QuadroVerificado>> QuadrosAsync() =>
        Lembrar<IReadOnlyList<QuadroVerificado>>("quadros", async () =>
            await db.Quadros.AsNoTracking().Where(item => item.EmpresaId == empresaId)
                .Select(item => new QuadroVerificado(item.Id, item.Nome, item.EhFunilDeVendas)).ToListAsync());

    public Task<IReadOnlyList<EtapaVerificada>> EtapasAsync() =>
        Lembrar<IReadOnlyList<EtapaVerificada>>("etapas", async () =>
            await db.EtapasDoFunil.AsNoTracking().Where(item => item.EmpresaId == empresaId)
                .Select(item => new EtapaVerificada(item.Id, item.Nome, item.QuadroId, item.Tipo, item.EhInicial, item.EhFinal, item.EhGanho, item.Ativa,
                    item.QuadroDestinoId, item.EtapaDestinoId)).ToListAsync());

    public Task<IReadOnlyList<ConexaoVerificada>> ConexoesAsync() =>
        Lembrar<IReadOnlyList<ConexaoVerificada>>("conexoes", async () =>
            (await db.ConexoesWhatsapp.AsNoTracking().Where(item => item.EmpresaId == empresaId)
                .Select(item => new { item.Id, item.Nome, item.Situacao, item.MensagemDeSaudacao, Filas = item.Filas.Where(fila => fila.EmpresaId == empresaId).Select(fila => fila.Id).ToList() }).ToListAsync())
            .Select(item => new ConexaoVerificada(item.Id, item.Nome, item.Situacao, item.MensagemDeSaudacao ?? string.Empty, item.Filas)).ToList());

    public Task<IReadOnlyList<ContaVerificada>> ContasFinanceirasAsync() =>
        Lembrar<IReadOnlyList<ContaVerificada>>("contas", async () =>
            await db.ContasFinanceiras.AsNoTracking().Where(item => item.EmpresaId == empresaId)
                .Select(item => new ContaVerificada(item.Id, item.Nome, item.Tipo, item.Ativa)).ToListAsync());

    public Task<EmpresaVerificada?> EmpresaAsync() =>
        Lembrar("empresa", async () =>
            await db.Empresas.AsNoTracking().Where(item => item.Id == empresaId)
                .Select(item => new EmpresaVerificada(item.Nome, item.RazaoSocial, item.Documento, item.Endereco)).FirstOrDefaultAsync());

    public Task<IReadOnlyList<ProdutoCalculado>> ProdutosCalculadosAsync() =>
        Lembrar<IReadOnlyList<ProdutoCalculado>>("produtosCalculados", async () =>
        {
            var produtos = await db.Produtos.AsNoTracking().Where(item => item.EmpresaId == empresaId && item.FormacaoDePreco == "calculado")
                .Select(item => new { item.Id, item.Nome, item.Ativo }).ToListAsync();
            var ids = produtos.Select(produto => produto.Id).ToList();
            var composicao = await db.ComposicoesDeProduto.AsNoTracking().Where(item => ids.Contains(item.ProdutoId))
                .Select(item => new { item.ProdutoId, Nome = item.Insumo != null ? item.Insumo.Nome : null, Ativo = item.Insumo == null || item.Insumo.Ativo })
                .ToListAsync();
            return produtos.Select(produto =>
            {
                var itens = composicao.Where(item => item.ProdutoId == produto.Id).ToList();
                return new ProdutoCalculado(produto.Id, produto.Nome, produto.Ativo, itens.Count,
                    itens.Where(item => !item.Ativo && item.Nome is not null).Select(item => item.Nome!).ToList());
            }).ToList();
        });

    public Task<IntegracaoVerificada?> IntegracaoDeCobrancaAsync() =>
        Lembrar("integracao", async () =>
            await db.IntegracoesDeCobranca.AsNoTracking().Where(item => item.EmpresaId == empresaId)
                .Select(item => new IntegracaoVerificada(item.Ativa, item.ChaveCifrada != null && item.ChaveCifrada != "", item.ContaId)).FirstOrDefaultAsync());
}

public sealed class MotorDeConsistencia(IUnmessDbContext db)
{
    public const string ErroInconsistente = "ERR_CONFIGURACAO_INCONSISTENTE";

    public static async Task<IReadOnlyList<Problema>> VerificarAsync(IFonteDeConsistencia dados, IEnumerable<Regra> regras)
    {
        var problemas = new List<Problema>();
        foreach (var regra in regras)
        {
            foreach (var mensagem in await regra.Verificar(dados))
            {
                problemas.Add(new Problema(regra.Id, regra.Titulo, mensagem, regra.Severidade, regra.Resolver));
            }
        }
        return problemas;
    }

    public Task<IReadOnlyList<Problema>> SaudeAsync(int empresaId) =>
        VerificarAsync(new FonteDoBanco(db, empresaId), RegrasDeConsistencia.Todas);

    public async Task<T> ComConsistenciaAsync<T>(int empresaId, string gatilho, Func<Task<T>> alteracao, CancellationToken cancellationToken)
    {
        var regras = RegrasDeConsistencia.Todas.Where(regra => regra.Gatilhos.Contains(gatilho) && regra.Severidade == Severidades.Bloqueia).ToList();
        var transacaoPropria = db.Database.CurrentTransaction is null;
        await using var transacao = transacaoPropria ? await db.Database.BeginTransactionAsync(cancellationToken) : null;

        var antes = await VerificarAsync(new FonteDoBanco(db, empresaId), regras);
        var resultado = await alteracao();
        var depois = await VerificarAsync(new FonteDoBanco(db, empresaId), regras);
        var novos = depois.Where(problema => !antes.Any(anterior => anterior.Regra == problema.Regra && anterior.Mensagem == problema.Mensagem)).ToList();
        if (novos.Count > 0)
        {
            throw new AppException(ErroInconsistente, 409, new { problemas = novos });
        }

        if (transacao is not null)
        {
            await transacao.CommitAsync(cancellationToken);
        }
        return resultado;
    }

    public async Task ComConsistenciaAsync(int empresaId, string gatilho, Func<Task> alteracao, CancellationToken cancellationToken) =>
        await ComConsistenciaAsync(empresaId, gatilho, async () =>
        {
            await alteracao();
            return true;
        }, cancellationToken);
}
