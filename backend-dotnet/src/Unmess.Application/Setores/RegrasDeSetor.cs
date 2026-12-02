using Unmess.Application.Conexoes;

namespace Unmess.Application.Setores;

public enum ModoDeEscolha
{
    Criacao,
    Transferencia
}

public sealed record SetorDeEntrada(int? FilaId, bool AguardaEscolha);

public sealed record NumeroDoSetor(int Id, string? Situacao);

public sealed record EscolhaDeNumero(int? ConexaoId = null, string? Aviso = null, string? Erro = null);

public static class RegrasDeSetor
{
    public const string ErroNumeroForaDoSetor = "ERR_WAPP_NOT_IN_QUEUE";
    public const string ErroSetorSemNumeroConectado = "ERR_QUEUE_NO_CONNECTED_WAPP";
    public const string AvisoNumeroDesconectado = "AVISO_NUMERO_DO_SETOR_DESCONECTADO";

    public static SetorDeEntrada Entrada(IReadOnlyList<int> setoresDoNumero, int? setorPadraoId, bool permiteMenu)
    {
        if (setoresDoNumero.Count == 1) return new SetorDeEntrada(setoresDoNumero[0], false);
        if (setoresDoNumero.Count == 0) return new SetorDeEntrada(setorPadraoId, false);
        if (permiteMenu) return new SetorDeEntrada(null, true);
        return new SetorDeEntrada(setorPadraoId is { } padrao && setoresDoNumero.Contains(padrao) ? padrao : null, false);
    }

    public static EscolhaDeNumero EscolherNumero(IReadOnlyList<NumeroDoSetor> numeros, ModoDeEscolha modo, int? atualId = null, int? explicitoId = null, int? preferidoId = null, int? padraoId = null)
    {
        var conectados = numeros.Where(numero => numero.Situacao == SituacaoDaConexao.Conectada).Select(numero => numero.Id).ToList();
        bool Atende(int? id) => id is not null && numeros.Any(numero => numero.Id == id);
        bool Conectado(int? id) => id is { } valor && conectados.Contains(valor);

        if (explicitoId is not null)
        {
            return conectados.Count > 0 && !Atende(explicitoId)
                ? new EscolhaDeNumero(Erro: ErroNumeroForaDoSetor)
                : new EscolhaDeNumero(explicitoId);
        }
        if (numeros.Count == 0) return new EscolhaDeNumero();
        if (Atende(atualId) && (Conectado(atualId) || conectados.Count == 0)) return new EscolhaDeNumero(atualId);
        if (conectados.Count == 0)
        {
            return modo == ModoDeEscolha.Transferencia && atualId is not null
                ? new EscolhaDeNumero(atualId, AvisoNumeroDesconectado)
                : new EscolhaDeNumero(Erro: ErroSetorSemNumeroConectado);
        }
        if (Conectado(preferidoId)) return new EscolhaDeNumero(preferidoId);
        return Conectado(padraoId) ? new EscolhaDeNumero(padraoId) : new EscolhaDeNumero(conectados.Min());
    }
}
