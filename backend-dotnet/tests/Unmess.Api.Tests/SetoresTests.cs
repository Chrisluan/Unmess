using Unmess.Application.Permissoes;
using Unmess.Application.Setores;
using Unmess.Application.Tickets;
using Unmess.Domain.Contatos;
using Unmess.Domain.Tickets;

namespace Unmess.Api.Tests;

public sealed class SetoresTests
{
    private static NumeroDoSetor On(int id) => new(id, "CONNECTED");
    private static NumeroDoSetor Off(int id) => new(id, "DISCONNECTED");

    [Theory]
    [InlineData(new[] { 7 }, 1, true, 7, false)]
    [InlineData(new int[0], 1, true, 1, false)]
    [InlineData(new int[0], null, true, null, false)]
    [InlineData(new[] { 2, 3 }, 2, true, null, true)]
    [InlineData(new[] { 2, 3 }, 3, false, 3, false)]
    [InlineData(new[] { 2, 3 }, 9, false, null, false)]
    public void Entry_sector_follows_the_number(int[] setores, int? padrao, bool menu, int? esperado, bool aguarda) =>
        Assert.Equal(new SetorDeEntrada(esperado, aguarda), RegrasDeSetor.Entrada(setores, padrao, menu));

    [Fact]
    public void Transfer_changes_number_only_when_needed()
    {
        Assert.Equal(20, RegrasDeSetor.EscolherNumero([On(20)], ModoDeEscolha.Transferencia, atualId: 10).ConexaoId);
        Assert.Equal(20, RegrasDeSetor.EscolherNumero([On(10), On(20)], ModoDeEscolha.Transferencia, atualId: 20, padraoId: 10).ConexaoId);
        Assert.Equal(20, RegrasDeSetor.EscolherNumero([Off(10), On(20)], ModoDeEscolha.Transferencia, atualId: 10).ConexaoId);
        Assert.Equal(new EscolhaDeNumero(10, RegrasDeSetor.AvisoNumeroDesconectado), RegrasDeSetor.EscolherNumero([Off(20)], ModoDeEscolha.Transferencia, atualId: 10));
        Assert.Equal(new EscolhaDeNumero(), RegrasDeSetor.EscolherNumero([], ModoDeEscolha.Transferencia, atualId: 10));
    }

    [Fact]
    public void Creation_prefers_agent_then_default_then_lowest()
    {
        NumeroDoSetor[] numeros = [On(30), On(10), On(20)];
        Assert.Equal(20, RegrasDeSetor.EscolherNumero(numeros, ModoDeEscolha.Criacao, preferidoId: 20, padraoId: 30).ConexaoId);
        Assert.Equal(30, RegrasDeSetor.EscolherNumero(numeros, ModoDeEscolha.Criacao, preferidoId: 99, padraoId: 30).ConexaoId);
        Assert.Equal(10, RegrasDeSetor.EscolherNumero(numeros, ModoDeEscolha.Criacao).ConexaoId);
        Assert.Equal(20, RegrasDeSetor.EscolherNumero([Off(10), On(20), Off(30)], ModoDeEscolha.Criacao, preferidoId: 10, padraoId: 30).ConexaoId);
        Assert.Equal(RegrasDeSetor.ErroSetorSemNumeroConectado, RegrasDeSetor.EscolherNumero([Off(20)], ModoDeEscolha.Criacao).Erro);
    }

    [Fact]
    public void Explicit_number_must_serve_the_sector_unless_all_are_down()
    {
        Assert.Equal(RegrasDeSetor.ErroNumeroForaDoSetor, RegrasDeSetor.EscolherNumero([On(20)], ModoDeEscolha.Criacao, explicitoId: 10).Erro);
        Assert.Equal(10, RegrasDeSetor.EscolherNumero([On(10), On(20)], ModoDeEscolha.Criacao, explicitoId: 10).ConexaoId);
        Assert.Equal(10, RegrasDeSetor.EscolherNumero([Off(20)], ModoDeEscolha.Criacao, explicitoId: 10).ConexaoId);
    }

    [Fact]
    public void Visibility_combines_connection_and_sector()
    {
        var contexto = new ContextoDeVisibilidade(false, false, 5, [1], new EscopoResolvido(false, [10], []));
        Ticket Novo(int? fila, int? conexao = 10, int? usuario = null, bool grupo = false, bool conhecido = false) =>
            new() { FilaId = fila, ConexaoWhatsappId = conexao, UsuarioId = usuario, EhGrupo = grupo, Contato = new Contato { Conhecido = conhecido } };
        Ticket[] todos = [Novo(1), Novo(null), Novo(2), Novo(2, usuario: 5), Novo(2, grupo: true), Novo(2, conhecido: true), Novo(1, conexao: 11), Novo(1, conexao: null)];
        MotivoDeBloqueio[] esperados =
        [
            MotivoDeBloqueio.Nenhum, MotivoDeBloqueio.Nenhum, MotivoDeBloqueio.Setor, MotivoDeBloqueio.Nenhum,
            MotivoDeBloqueio.Nenhum, MotivoDeBloqueio.Nenhum, MotivoDeBloqueio.Conexao, MotivoDeBloqueio.Nenhum
        ];

        Assert.Equal(esperados, todos.Select(contexto.Bloqueio));
        Assert.Equal(todos.Where(ticket => contexto.Bloqueio(ticket) == MotivoDeBloqueio.Nenhum), contexto.Restringir(todos.AsQueryable()));
        Assert.Equal(MotivoDeBloqueio.Conexao, (contexto with { VeTudo = true }).Bloqueio(todos[6]));
        Assert.Equal(MotivoDeBloqueio.Nenhum, (contexto with { EhSuper = true }).Bloqueio(todos[6]));
    }
}
