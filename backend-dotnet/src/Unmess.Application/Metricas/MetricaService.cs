using System.Globalization;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Unmess.Application.Common;
using Unmess.Application.Modulos;
using Unmess.Application.Permissoes;
using Unmess.Application.Usuarios;
using Unmess.Domain.Veiculos;

namespace Unmess.Application.Metricas;

public sealed record ConsultaDeMetrica(int EmpresaId, string Chave, string Periodo, string? Agrupamento);

public sealed record LinhaDeMetrica(string? Chave, decimal Valor);

public sealed record ResultadoBrutoDeMetrica(decimal Valor, IReadOnlyList<LinhaDeMetrica> Linhas);

public interface IFonteDeMetricas
{
    Task<ResultadoBrutoDeMetrica> ConsultarAsync(ConsultaDeMetrica consulta, CancellationToken cancellationToken);
}

public sealed record DadosDaConsultaDeMetrica
{
    [JsonPropertyName("metric")] public string? Metrica { get; init; }
    [JsonPropertyName("period")] public string? Periodo { get; init; }
    [JsonPropertyName("groupBy")] public string? Agrupamento { get; init; }
}

public sealed record PontoDeMetrica(
    [property: JsonPropertyName("key")] string? Chave,
    [property: JsonPropertyName("label")] string Rotulo,
    [property: JsonPropertyName("value")] decimal Valor);

public sealed record ResultadoDeMetrica(
    [property: JsonPropertyName("metric")] string Metrica,
    [property: JsonPropertyName("label")] string Rotulo,
    [property: JsonPropertyName("format")] string Formato,
    [property: JsonPropertyName("period")] string Periodo,
    [property: JsonPropertyName("groupBy")] string? Agrupamento,
    [property: JsonPropertyName("value")] decimal Valor,
    [property: JsonPropertyName("series")] IReadOnlyList<PontoDeMetrica> Serie);

public sealed record MetricaDisponivel(
    [property: JsonPropertyName("key")] string Chave,
    [property: JsonPropertyName("label")] string Rotulo,
    [property: JsonPropertyName("module")] string Modulo,
    [property: JsonPropertyName("format")] string Formato,
    [property: JsonPropertyName("usesPeriod")] bool UsaPeriodo,
    [property: JsonPropertyName("groupBy")] IReadOnlyList<string> Agrupamentos);

public sealed class MetricaService(
    IUnmessDbContext db,
    IUsuarioAtual usuarioAtual,
    ModuloService modulos,
    ResolvedorDePermissoes permissoes,
    IFonteDeMetricas fonte)
{
    public const string ErroNaoEncontrada = "ERR_METRIC_NOT_FOUND";
    public const string ErroPeriodoInvalido = "ERR_METRIC_PERIOD_INVALID";
    public const string ErroAgrupamentoInvalido = "ERR_METRIC_GROUP_INVALID";

    private static readonly IReadOnlyDictionary<string, string> RotulosDeSituacao = new Dictionary<string, string>
    {
        ["open"] = "Em atendimento",
        ["pending"] = "Aguardando",
        ["closed"] = "Encerrada",
        [SituacoesDoVeiculo.Disponivel] = "Disponível",
        [SituacoesDoVeiculo.Reservado] = "Reservado",
        [SituacoesDoVeiculo.Vendido] = "Vendido"
    };

    public async Task<IReadOnlyList<MetricaDisponivel>> ListarAsync(CancellationToken cancellationToken)
    {
        var usuario = usuarioAtual.Exigir();
        var ativos = await modulos.AtivosAsync(usuarioAtual.EmpresaIdObrigatoria(), cancellationToken);
        var minhas = (await permissoes.ResolverAsync(usuario.Id, cancellationToken)).Permissoes.ToHashSet();
        return CatalogoDeMetricas.Todas
            .Where(metrica => ativos.Contains(metrica.Modulo) && minhas.Contains(metrica.Permissao))
            .Select(metrica => new MetricaDisponivel(metrica.Chave, metrica.Rotulo, metrica.Modulo, metrica.Formato, metrica.UsaPeriodo, metrica.Agrupamentos))
            .ToList();
    }

    public async Task<ResultadoDeMetrica> ConsultarAsync(DadosDaConsultaDeMetrica dados, CancellationToken cancellationToken)
    {
        var usuario = usuarioAtual.Exigir();
        var empresaId = usuarioAtual.EmpresaIdObrigatoria();
        var definicao = CatalogoDeMetricas.Buscar(dados.Metrica) ?? throw AppException.NotFound(ErroNaoEncontrada);
        var periodo = definicao.UsaPeriodo ? dados.Periodo ?? Periodos.SeteDias : Periodos.Tudo;
        if (!Periodos.Todos.Contains(periodo))
        {
            throw new AppException(ErroPeriodoInvalido);
        }
        var agrupamento = string.IsNullOrEmpty(dados.Agrupamento) ? null : dados.Agrupamento;
        if (agrupamento is not null && !definicao.Agrupamentos.Contains(agrupamento))
        {
            throw new AppException(ErroAgrupamentoInvalido);
        }

        await modulos.ExigirAsync(definicao.Modulo, cancellationToken);
        if (!await permissoes.PossuiAsync(usuario.Id, definicao.Permissao, cancellationToken))
        {
            throw AppException.Forbidden();
        }

        var bruto = await fonte.ConsultarAsync(new ConsultaDeMetrica(empresaId, definicao.Chave, periodo, agrupamento), cancellationToken);
        var rotulos = await RotulosAsync(agrupamento, bruto.Linhas, empresaId, cancellationToken);
        var serie = bruto.Linhas
            .Select(linha => new PontoDeMetrica(linha.Chave, Rotulo(agrupamento, linha.Chave, rotulos), Math.Round(linha.Valor, 2)))
            .ToList();

        return new ResultadoDeMetrica(definicao.Chave, definicao.Rotulo, definicao.Formato, periodo, agrupamento, Math.Round(bruto.Valor, 2), serie);
    }

    private async Task<IReadOnlyDictionary<string, string>> RotulosAsync(string? agrupamento, IReadOnlyList<LinhaDeMetrica> linhas, int empresaId, CancellationToken cancellationToken)
    {
        var ids = linhas
            .Select(linha => int.TryParse(linha.Chave, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) ? id : (int?)null)
            .OfType<int>()
            .Distinct()
            .ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<string, string>();
        }

        return agrupamento switch
        {
            Agrupamentos.Fila => await db.Filas.AsNoTracking().Where(item => item.EmpresaId == empresaId && ids.Contains(item.Id))
                .ToDictionaryAsync(item => Texto(item.Id), item => item.Nome, cancellationToken),
            Agrupamentos.Usuario => await db.Usuarios.AsNoTracking().Where(item => item.EmpresaId == empresaId && ids.Contains(item.Id))
                .ToDictionaryAsync(item => Texto(item.Id), item => item.Nome, cancellationToken),
            Agrupamentos.Etapa => await db.EtapasDoFunil.AsNoTracking().Where(item => item.EmpresaId == empresaId && ids.Contains(item.Id))
                .ToDictionaryAsync(item => Texto(item.Id), item => item.Nome, cancellationToken),
            Agrupamentos.Quadro => await db.Quadros.AsNoTracking().Where(item => item.EmpresaId == empresaId && ids.Contains(item.Id))
                .ToDictionaryAsync(item => Texto(item.Id), item => item.Nome, cancellationToken),
            Agrupamentos.Veiculo => await db.Veiculos.AsNoTracking().Where(item => item.EmpresaId == empresaId && ids.Contains(item.Id))
                .ToDictionaryAsync(item => Texto(item.Id), item => item.Marca + " " + item.Modelo, cancellationToken),
            _ => new Dictionary<string, string>()
        };
    }

    private static string Rotulo(string? agrupamento, string? chave, IReadOnlyDictionary<string, string> rotulos)
    {
        if (chave is null)
        {
            return agrupamento switch
            {
                Agrupamentos.Fila => "Sem fila",
                Agrupamentos.Usuario => "Sem responsável",
                Agrupamentos.Etapa => "Sem etapa",
                Agrupamentos.Quadro => "Sem quadro",
                null => "Total",
                _ => "Não informado"
            };
        }

        return agrupamento switch
        {
            Agrupamentos.Dia => DateOnly.TryParseExact(chave, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia)
                ? dia.ToString("dd/MM", CultureInfo.InvariantCulture)
                : chave,
            Agrupamentos.Situacao => RotulosDeSituacao.GetValueOrDefault(chave, chave),
            _ => rotulos.GetValueOrDefault(chave, $"#{chave}")
        };
    }

    private static string Texto(int id) => id.ToString(CultureInfo.InvariantCulture);
}
