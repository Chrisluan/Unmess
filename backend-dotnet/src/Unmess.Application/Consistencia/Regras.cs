using System.Globalization;

namespace Unmess.Application.Consistencia;

public static class RegrasDeConsistencia
{
    private static readonly string[] NomesDosDias = ["domingo", "segunda", "terça", "quarta", "quinta", "sexta", "sábado"];

    private static bool Ligado(string valor) => valor is "enabled" or "true";

    private static double Minutos(string hora)
    {
        var partes = (hora ?? string.Empty).Split(':');
        return partes.Length >= 2
               && double.TryParse(partes[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var h)
               && double.TryParse(partes[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var m)
            ? h * 60 + m
            : double.NaN;
    }

    private static bool InicioAntesDoFim(DiaVerificado dia) => Minutos(dia.Inicio) < Minutos(dia.Fim);

    private static string Ajustes(string aba) => $"/Settings?aba={aba}";

    private static double Numero(string valor) =>
        double.TryParse(valor, NumberStyles.Float, CultureInfo.InvariantCulture, out var numero) ? numero : double.NaN;

    private static string Texto(double numero) => numero.ToString(CultureInfo.InvariantCulture);

    private static IReadOnlyList<string> Nenhum => [];

    public static readonly IReadOnlyList<Regra> Todas =
    [
        new("fechamento-automatico-sem-motivo-padrao", "Fechamento automático sem motivo padrão", Severidades.Bloqueia,
            [Gatilhos.Configuracao, Gatilhos.StatusDeTicket], new(Ajustes("status"), "Marcar um motivo como padrão"),
            async dados =>
            {
                var horas = Numero(await dados.ConfiguracaoAsync("autoCloseInactiveHours"));
                if (!(horas > 0)) return Nenhum;
                if (!Ligado(await dados.ConfiguracaoAsync("requireClosingStatus"))) return Nenhum;
                if ((await dados.StatusDeTicketAsync()).Any(status => status.Tipo == "closed" && status.Padrao)) return Nenhum;
                return [$"O fechamento automático (após {Texto(horas)} h) precisa de um motivo de encerramento padrão, porque a empresa exige motivo ao encerrar. Sem ele, nenhum chat é fechado."];
            }),

        new("motivo-obrigatorio-sem-motivos", "Motivo de encerramento obrigatório sem motivos cadastrados", Severidades.Bloqueia,
            [Gatilhos.Configuracao, Gatilhos.StatusDeTicket], new(Ajustes("status"), "Cadastrar motivos"),
            async dados =>
            {
                if (!Ligado(await dados.ConfiguracaoAsync("requireClosingStatus"))) return Nenhum;
                if ((await dados.StatusDeTicketAsync()).Any(status => status.Tipo == "closed")) return Nenhum;
                return ["A empresa exige motivo ao encerrar, mas não há nenhum motivo do tipo \"encerrado\". Ninguém consegue encerrar uma conversa."];
            }),

        new("fora-do-horario-sem-texto", "Mensagem fora do horário sem texto", Severidades.Bloqueia,
            [Gatilhos.Configuracao], new(Ajustes("mensagens"), "Escrever a mensagem"),
            async dados =>
            {
                if (!Ligado(await dados.ConfiguracaoAsync("outOfHoursMessageEnabled"))) return Nenhum;
                if (!string.IsNullOrWhiteSpace(await dados.ConfiguracaoAsync("outOfHoursMessage"))) return Nenhum;
                return ["A mensagem fora do horário está ligada, mas sem texto: nada é enviado ao cliente."];
            }),

        new("fora-do-horario-sem-horario", "Mensagem fora do horário sem horário de atendimento", Severidades.Bloqueia,
            [Gatilhos.Configuracao, Gatilhos.Horario], new(Ajustes("horarios"), "Definir o horário"),
            async dados =>
            {
                if (!Ligado(await dados.ConfiguracaoAsync("outOfHoursMessageEnabled"))) return Nenhum;
                var dias = await dados.HorariosAsync();
                if (dias.Any(dia => dia.Ativo && InicioAntesDoFim(dia))) return Nenhum;
                return
                [
                    dias.Count == 0
                        ? "A mensagem fora do horário está ligada, mas não há horário de atendimento: o sistema considera a empresa sempre aberta e a mensagem nunca sai."
                        : "A mensagem fora do horário está ligada, mas nenhum dia tem horário válido (aberto, com início antes do fim): a mensagem sairia em toda conversa nova."
                ];
            }),

        new("horario-com-inicio-depois-do-fim", "Dia com início depois do fim", Severidades.Bloqueia,
            [Gatilhos.Horario], new(Ajustes("horarios"), "Corrigir o horário"),
            async dados => (await dados.HorariosAsync())
                .Where(dia => dia.Ativo && !InicioAntesDoFim(dia))
                .Select(dia =>
                    $"{(dia.DiaDaSemana is >= 0 and < 7 ? NomesDosDias[dia.DiaDaSemana] : $"Dia {dia.DiaDaSemana}")}: o horário de início ({dia.Inicio}) não é anterior ao de fim ({dia.Fim}). Nesse dia a empresa ficaria sempre fechada.")
                .ToList()),

        new("transferencia-sem-texto", "Mensagem de transferência sem texto", Severidades.Bloqueia,
            [Gatilhos.Configuracao], new(Ajustes("mensagens"), "Escrever a mensagem"),
            async dados =>
            {
                if (!Ligado(await dados.ConfiguracaoAsync("transferMessageEnabled"))) return Nenhum;
                if (!string.IsNullOrWhiteSpace(await dados.ConfiguracaoAsync("transferMessage"))) return Nenhum;
                return ["A mensagem de transferência está ligada, mas sem texto: nada é enviado ao cliente."];
            }),

        new("distribuicao-sem-atendente-na-fila-padrao", "Distribuição automática com fila padrão vazia", Severidades.Bloqueia,
            [Gatilhos.Configuracao, Gatilhos.Fila], new("/Queues", "Pôr atendentes na fila"),
            async dados =>
            {
                if (!Ligado(await dados.ConfiguracaoAsync("autoAssignTickets"))) return Nenhum;
                var padrao = (await dados.FilasAsync()).FirstOrDefault(fila => fila.Padrao);
                if (padrao is null || padrao.Usuarios > 0) return Nenhum;
                return [$"A distribuição automática está ligada e toda conversa nova entra na fila padrão \"{padrao.Nome}\", que não tem nenhum atendente. Nenhuma conversa é distribuída."];
            }),

        new("fila-padrao-desliga-menu", "Fila padrão impede o menu de filas", Severidades.Aviso,
            [Gatilhos.Fila, Gatilhos.Conexao], new("/Queues", "Rever a fila padrão"),
            async dados =>
            {
                var padrao = (await dados.FilasAsync()).FirstOrDefault(fila => fila.Padrao);
                if (padrao is null) return Nenhum;
                return (await dados.ConexoesAsync())
                    .Where(conexao => conexao.Filas.Count > 1)
                    .Select(conexao => $"A conexão \"{conexao.Nome}\" tem {conexao.Filas.Count} filas e saudação com menu, mas toda conversa nova já entra na fila padrão \"{padrao.Nome}\": o cliente nunca vê o menu.")
                    .ToList();
            }),

        new("nenhuma-conexao-conectada", "Nenhum número de WhatsApp conectado", Severidades.Aviso,
            [Gatilhos.Conexao], new(Ajustes("conexoes"), "Ver conexões"),
            async dados =>
            {
                var conexoes = await dados.ConexoesAsync();
                if (conexoes.Count == 0 || conexoes.Any(conexao => conexao.Situacao == "CONNECTED")) return Nenhum;
                return ["Nenhum número está conectado: mensagens não chegam nem saem."];
            }),

        new("sem-quadro-de-vendas", "Nenhum quadro marcado como funil de vendas", Severidades.Bloqueia,
            [Gatilhos.Quadro], new("/crm", "Configurar quadros"),
            async dados =>
            {
                var quadros = await dados.QuadrosAsync();
                if (quadros.Count == 0 || quadros.Any(quadro => quadro.FunilDeVendas)) return Nenhum;
                return ["Nenhum quadro é o funil de vendas: cards novos ganham número de pedido em vez de orçamento, e concluir uma venda não gera pedido."];
            }),

        new("funil-sem-etapa-de-ganho", "Funil de vendas sem etapa de ganho", Severidades.Bloqueia,
            [Gatilhos.Quadro, Gatilhos.Etapa], new("/crm", "Marcar a etapa de ganho"),
            async dados =>
            {
                var funil = (await dados.QuadrosAsync()).FirstOrDefault(quadro => quadro.FunilDeVendas);
                if (funil is null) return Nenhum;
                if ((await dados.EtapasAsync()).Any(etapa => etapa.QuadroId == funil.Id && etapa.Ganho && etapa.Ativa)) return Nenhum;
                return [$"O funil \"{funil.Nome}\" não tem etapa ativa marcada como ganho: a venda só conta como ganha no fim de todo o processo, e a cobrança fica para depois da entrega."];
            }),

        new("quadro-sem-saida", "Quadro sem etapa final", Severidades.Bloqueia,
            [Gatilhos.Quadro, Gatilhos.Etapa], new("/crm", "Configurar etapas"),
            async dados =>
            {
                var etapas = await dados.EtapasAsync();
                return (await dados.QuadrosAsync())
                    .Where(quadro => !etapas.Any(etapa => etapa.QuadroId == quadro.Id && etapa.Final && etapa.Ativa))
                    .Select(quadro => $"O quadro \"{quadro.Nome}\" não tem etapa final ativa: nenhum card consegue sair dele.")
                    .ToList();
            }),

        new("destino-de-etapa-invalido", "Etapa final aponta para destino inutilizável", Severidades.Bloqueia,
            [Gatilhos.Quadro, Gatilhos.Etapa], new("/crm", "Corrigir o destino"),
            async dados =>
            {
                var etapas = await dados.EtapasAsync();
                var quadros = await dados.QuadrosAsync();
                var problemas = new List<string>();
                foreach (var etapa in etapas.Where(etapa => etapa.Final && etapa.Ativa))
                {
                    if (etapa.EtapaDestinoId is { } destino && destino != 0)
                    {
                        var alvo = etapas.FirstOrDefault(item => item.Id == destino);
                        if (alvo is null || !alvo.Ativa)
                        {
                            problemas.Add($"A etapa \"{etapa.Nome}\" manda os cards para uma etapa {(alvo is not null ? "desativada" : "que não existe mais")}.");
                        }
                        continue;
                    }
                    if (etapa.QuadroDestinoId is { } quadroDestino && quadroDestino != 0)
                    {
                        var quadro = quadros.FirstOrDefault(item => item.Id == quadroDestino);
                        var temEntrada = etapas.Any(item => item.QuadroId == quadroDestino && item.Ativa && item.Inicial);
                        if (quadro is null || !temEntrada)
                        {
                            problemas.Add($"A etapa \"{etapa.Nome}\" manda os cards para o quadro {(quadro is not null ? $"\"{quadro.Nome}\", que não tem etapa de entrada ativa" : "que não existe mais")}.");
                        }
                    }
                }
                return problemas;
            }),

        new("documentos-sem-dados-da-empresa", "Documentos sem os dados da empresa", Severidades.Aviso,
            [Gatilhos.Empresa], new(Ajustes("marca"), "Preencher os dados da empresa"),
            async dados =>
            {
                var empresa = await dados.EmpresaAsync();
                if (empresa is null) return Nenhum;
                var faltando = new[]
                {
                    string.IsNullOrEmpty(empresa.Documento) ? "CNPJ/CPF" : null,
                    string.IsNullOrEmpty(empresa.Endereco) ? "endereço" : null
                }.OfType<string>().ToList();
                if (faltando.Count == 0) return Nenhum;
                return [$"A proposta, a ordem de produção e a cobrança saem sem {string.Join(" e ", faltando)} da empresa no cabeçalho."];
            }),

        new("pdv-sem-conta-caixa", "Frente de caixa sem conta do tipo caixa", Severidades.Aviso,
            [Gatilhos.Financeiro], new("/finance/configuracao", "Cadastrar conta caixa"),
            async dados =>
            {
                var contas = await dados.ContasFinanceirasAsync();
                if (contas.Count == 0 || contas.Any(conta => conta.Tipo == "cash" && conta.Ativa)) return Nenhum;
                return ["Não há conta financeira ativa do tipo caixa: o PDV não abre."];
            }),

        new("preco-lucro-impossivel", "Percentual de lucro de 100% ou mais", Severidades.Bloqueia,
            [Gatilhos.Configuracao], new("/settings", "Ajustar a formação de preço"),
            async dados =>
            {
                if (await dados.ConfiguracaoAsync("precoModo") != "lucro") return Nenhum;
                var percentual = Numero(await dados.ConfiguracaoAsync("precoPercentual"));
                if (percentual < 100) return Nenhum;
                return [$"No modo lucro o percentual é a fatia do preço que fica para a empresa: {Texto(percentual)}% não deixa espaço para o custo, e nenhum preço calculado pode ser atualizado."];
            }),

        new("produto-calculado-sem-composicao", "Produto de preço calculado sem insumos", Severidades.Bloqueia,
            [Gatilhos.Produto, Gatilhos.Insumo], new("/products", "Montar a composição"),
            async dados => (await dados.ProdutosCalculadosAsync())
                .Where(produto => produto.Ativo && produto.Componentes == 0)
                .Select(produto => $"\"{produto.Nome}\" calcula o preço pelo custo, mas não tem nenhum insumo: o custo é zero e o preço também.")
                .ToList()),

        new("produto-com-insumo-inativo", "Produto usa insumo desativado", Severidades.Aviso,
            [Gatilhos.Produto, Gatilhos.Insumo], new("/products", "Revisar a composição"),
            async dados => (await dados.ProdutosCalculadosAsync())
                .Where(produto => produto.Ativo && produto.InsumosInativos.Count > 0)
                .Select(produto => $"\"{produto.Nome}\" ainda usa {string.Join(", ", produto.InsumosInativos)}, que está desativado: o custo continua contando o preço antigo desse insumo.")
                .ToList()),

        new("integracao-sem-conta-de-baixa", "Cobrança automática sem conta para as baixas", Severidades.Bloqueia,
            [Gatilhos.Integracao, Gatilhos.Financeiro], new("/Settings?aba=integracoes", "Escolher a conta de baixa"),
            async dados =>
            {
                var integracao = await dados.IntegracaoDeCobrancaAsync();
                if (integracao is null || !integracao.Ativa) return Nenhum;
                var conta = (await dados.ContasFinanceirasAsync()).FirstOrDefault(item => item.Id == integracao.ContaId);
                if (conta is { Ativa: true }) return Nenhum;
                return
                [
                    conta is not null
                        ? $"A conta \"{conta.Nome}\", onde entram os pagamentos de boleto e Pix, está desativada: o pagamento chega e a baixa não tem onde ser lançada."
                        : "A cobrança por boleto e Pix está ligada sem uma conta financeira para as baixas: o pagamento chega e a baixa não tem onde ser lançada."
                ];
            })
    ];
}
