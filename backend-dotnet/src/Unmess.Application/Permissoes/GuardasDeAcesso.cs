using Unmess.Application.Common;

namespace Unmess.Application.Permissoes;

public static class GuardasDeAcesso
{
    public static void PodeConceder(AcessoResolvido ator, IEnumerable<string> concedidas)
    {
        if (ator.EhSuper)
        {
            return;
        }

        var faltantes = concedidas.Where(permissao => !ator.Permissoes.Contains(permissao)).ToList();
        if (faltantes.Count > 0)
        {
            throw AppException.Forbidden($"Você não pode conceder permissões que não possui: {string.Join(", ", faltantes)}.");
        }
    }

    public static void PodeConcederEscopos(AcessoResolvido ator, IReadOnlyDictionary<string, EscopoResolvido> concedidos)
    {
        if (ator.EhSuper)
        {
            return;
        }

        foreach (var (dimensao, concedido) in concedidos)
        {
            var doAtor = ator.Escopos.GetValueOrDefault(dimensao);
            if (doAtor is { Irrestrito: true, Negados.Count: 0 })
            {
                continue;
            }
            if (concedido.Irrestrito)
            {
                throw AppException.Forbidden("Você não pode conceder acesso irrestrito a algo que o seu próprio acesso restringe.");
            }

            var fora = concedido.Ids.Where(id => doAtor is null || !doAtor.Alcanca(id)).ToList();
            if (fora.Count > 0)
            {
                throw AppException.Forbidden($"Você não pode conceder acesso a itens que não alcança ({dimensao}: {string.Join(", ", fora)}).");
            }
        }
    }

    public static void NaoEhSiMesmo(int atorId, int alvoId)
    {
        if (atorId == alvoId)
        {
            throw AppException.Forbidden("Você não pode alterar o próprio cargo nem as próprias permissões. Peça a outro administrador.");
        }
    }

    public static void PodeMexerEm(AcessoResolvido ator, AcessoResolvido alvo)
    {
        if (ator.EhSuper)
        {
            return;
        }
        if (alvo.EhSuper)
        {
            throw AppException.Forbidden("O acesso do super-admin da plataforma não é gerenciado pela empresa.");
        }
        if (alvo.Permissoes.Any(permissao => !ator.Permissoes.Contains(permissao)))
        {
            throw AppException.Forbidden(
                "Esta pessoa tem permissões que você não tem, então o acesso dela só pode ser alterado por alguém com acesso igual ou maior.");
        }
    }

    public static void SobraAdministrador(int restantes)
    {
        if (restantes < 1)
        {
            throw new AppException(
                "Esta é a única pessoa no cargo de Administrador. Dê o cargo a outra pessoa antes de tirá-lo desta, senão a empresa fica sem ninguém capaz de gerenciar acessos.");
        }
    }
}
