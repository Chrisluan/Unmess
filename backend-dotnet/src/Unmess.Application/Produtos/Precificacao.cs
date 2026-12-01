using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Configuracoes;

namespace Unmess.Application.Produtos;

public sealed record RegraDePreco(string Modo, double Percentual);

public sealed record LinhaDeComposicao(double Quantidade, double? Custo, double? PercentualDePerda);

public static class Precificacao
{
    public static double Arredondar(double valor, int casas = 2) =>
        double.Parse(valor.ToString("F" + casas, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    public static decimal Gravavel(double valor, int casas) =>
        Math.Round((decimal)valor, casas, MidpointRounding.AwayFromZero);

    public static double? PrecoPeloCusto(double custo, RegraDePreco regra, int casas = 2)
    {
        var c = Math.Max(0, double.IsFinite(custo) ? custo : 0);
        var p = Math.Max(0, double.IsFinite(regra.Percentual) ? regra.Percentual : 0);
        if (regra.Modo == "lucro")
        {
            if (p >= 100) return null;
            return Arredondar(c / (1 - p / 100), casas);
        }
        return Arredondar(c * (1 + p / 100), casas);
    }

    public static double CustoDaComposicao(IEnumerable<LinhaDeComposicao> linhas) =>
        Arredondar(linhas.Aggregate(0d, (soma, linha) =>
            linha.Custo is not { } custo ? soma : soma + linha.Quantidade * custo * (1 + (linha.PercentualDePerda ?? 0) / 100)), 4);
}

public sealed class RecalculoDePrecos(IUnmessDbContext db, LeitorDeConfiguracoes configuracoes)
{
    public async Task<RegraDePreco> RegraDaEmpresaAsync(int empresaId, CancellationToken cancellationToken)
    {
        var modo = await configuracoes.LerAsync("precoModo", empresaId, "markup", cancellationToken);
        var percentual = await configuracoes.LerNumeroAsync("precoPercentual", empresaId, 100, cancellationToken);
        return new RegraDePreco(modo == "lucro" ? "lucro" : "markup", percentual);
    }

    public async Task RecalcularAsync(int empresaId, IReadOnlyList<int>? produtoIds, bool acabamentos, CancellationToken cancellationToken)
    {
        var regraDaEmpresa = await RegraDaEmpresaAsync(empresaId, cancellationToken);
        if (produtoIds is { Count: 0 } && !acabamentos) return;

        var consulta = db.Produtos.Include(produto => produto.Composicao).ThenInclude(linha => linha.Insumo)
            .Where(produto => produto.EmpresaId == empresaId && produto.FormacaoDePreco == "calculado");
        if (produtoIds is not null)
        {
            consulta = consulta.Where(produto => produtoIds.Contains(produto.Id));
        }

        foreach (var produto in await consulta.ToListAsync(cancellationToken))
        {
            var custo = Precificacao.CustoDaComposicao(produto.Composicao.Select(linha => new LinhaDeComposicao(
                (double)linha.Quantidade, linha.Insumo is null ? null : (double)linha.Insumo.Custo, linha.Insumo is null ? null : (double)linha.Insumo.PercentualDePerda)));
            var percentual = produto.PercentualDeMarkup is { } proprio ? (double)proprio : regraDaEmpresa.Percentual;
            var preco = Precificacao.PrecoPeloCusto(custo, regraDaEmpresa with { Percentual = percentual });
            var mudou = Math.Abs((double)produto.Custo - custo) > 0.004 || (preco is { } p && Math.Abs((double)produto.Preco - p) > 0.004);
            if (!mudou) continue;
            produto.Custo = Precificacao.Gravavel(custo, 2);
            if (preco is { } novo) produto.Preco = Precificacao.Gravavel(novo, 2);
        }

        if (acabamentos)
        {
            var lista = await db.Acabamentos.Where(item => item.EmpresaId == empresaId && item.FormacaoDePreco == "calculado").ToListAsync(cancellationToken);
            foreach (var acabamento in lista)
            {
                var preco = Precificacao.PrecoPeloCusto((double)acabamento.Custo, regraDaEmpresa, 4);
                var minimo = Precificacao.PrecoPeloCusto((double)acabamento.CustoMinimo, regraDaEmpresa);
                if (preco is not { } p || minimo is not { } m) continue;
                if (Math.Abs((double)acabamento.Preco - p) < 0.00005 && Math.Abs((double)acabamento.PrecoMinimo - m) < 0.005) continue;
                acabamento.Preco = Precificacao.Gravavel(p, 4);
                acabamento.PrecoMinimo = Precificacao.Gravavel(m, 2);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
