using System.Text.Json.Serialization;

namespace Unmess.Application.Consistencia;

public static class Severidades
{
    public const string Bloqueia = "bloqueia";
    public const string Aviso = "aviso";
}

public static class Gatilhos
{
    public const string Configuracao = "configuracao";
    public const string StatusDeTicket = "statusDeTicket";
    public const string Fila = "fila";
    public const string Horario = "horario";
    public const string Quadro = "quadro";
    public const string Etapa = "etapa";
    public const string Conexao = "conexao";
    public const string Financeiro = "financeiro";
    public const string Empresa = "empresa";
    public const string Produto = "produto";
    public const string Insumo = "insumo";
    public const string Integracao = "integracao";
}

public sealed record Atalho(
    [property: JsonPropertyName("rota")] string Rota,
    [property: JsonPropertyName("rotulo")] string Rotulo);

public sealed record Problema(
    [property: JsonPropertyName("regra")] string Regra,
    [property: JsonPropertyName("titulo")] string Titulo,
    [property: JsonPropertyName("mensagem")] string Mensagem,
    [property: JsonPropertyName("severidade")] string Severidade,
    [property: JsonPropertyName("resolver")] Atalho Resolver);

public sealed record StatusDoTicket(int Id, string Nome, string Tipo, bool Padrao);

public sealed record FilaVerificada(int Id, string Nome, bool Padrao, int Usuarios, IReadOnlyList<int> Conexoes);

public sealed record DiaVerificado(int DiaDaSemana, bool Ativo, string Inicio, string Fim);

public sealed record QuadroVerificado(int Id, string Nome, bool FunilDeVendas);

public sealed record EtapaVerificada(int Id, string Nome, int? QuadroId, string Tipo, bool Inicial, bool Final, bool Ganho, bool Ativa, int? QuadroDestinoId, int? EtapaDestinoId);

public sealed record ConexaoVerificada(int Id, string Nome, string? Situacao, string Saudacao, IReadOnlyList<int> Filas);

public sealed record ContaVerificada(int Id, string Nome, string Tipo, bool Ativa);

public sealed record EmpresaVerificada(string Nome, string? RazaoSocial, string? Documento, string? Endereco);

public sealed record ProdutoCalculado(int Id, string Nome, bool Ativo, int Componentes, IReadOnlyList<string> InsumosInativos);

public sealed record IntegracaoVerificada(bool Ativa, bool Configurada, int? ContaId);

public interface IFonteDeConsistencia
{
    Task<string> ConfiguracaoAsync(string chave);
    Task<IReadOnlyList<StatusDoTicket>> StatusDeTicketAsync();
    Task<IReadOnlyList<FilaVerificada>> FilasAsync();
    Task<IReadOnlyList<DiaVerificado>> HorariosAsync();
    Task<IReadOnlyList<QuadroVerificado>> QuadrosAsync();
    Task<IReadOnlyList<EtapaVerificada>> EtapasAsync();
    Task<IReadOnlyList<ConexaoVerificada>> ConexoesAsync();
    Task<IReadOnlyList<ContaVerificada>> ContasFinanceirasAsync();
    Task<EmpresaVerificada?> EmpresaAsync();
    Task<IReadOnlyList<ProdutoCalculado>> ProdutosCalculadosAsync();
    Task<IntegracaoVerificada?> IntegracaoDeCobrancaAsync();
}

public sealed record Regra(
    string Id,
    string Titulo,
    string Severidade,
    IReadOnlyList<string> Gatilhos,
    Atalho Resolver,
    Func<IFonteDeConsistencia, Task<IReadOnlyList<string>>> Verificar);
