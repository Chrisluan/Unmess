# Inventário da migração do backend Node para .NET

Decisão: reescrever todo o backend em .NET antes de ligar o frontend nele (ver `docs/decisions/0002-reescrita-completa-em-dotnet.md`). Nesta branch o frontend já fala só com o .NET; a troca em produção segue `docs/migration/virada.md`.

Legenda: ✅ migrado e testado · ⏳ pendente

## Base

| Item | Situação | Observação |
| --- | --- | --- |
| Banco (EF Core sobre o MySQL existente) | ✅ | tabelas e colunas do Sequelize mapeadas; datas gravadas em -03:00 como o Sequelize |
| Erros `{ "error": "..." }` com os mesmos códigos | ✅ | `AppException` + `AppExceptionHandler` |
| JWT compatível (15 min) e refresh token no cookie `jrt` (7 dias) | ✅ | 401 sem token, 403 com token inválido, como o frontend espera |
| Acesso por cargos, exceções individuais e escopos | ✅ | catálogo embutido em `Permissoes/catalogo-de-permissoes.json`, gerado do Node por `node scripts/gerar-catalogo-de-permissoes.js`; o boot recusa rota com permissão fora do catálogo |
| CORS (rede local, Tailscale, `PUBLIC_ORIGINS`) | ✅ | |
| Limite de requisições (600/min) e de tentativas de login (10 falhas/15 min) | ✅ | |
| Arquivos em `/public` e upload com lista de tipos permitidos | ✅ | |
| Tempo real | ✅ base | SignalR em `/socket` com as mesmas salas (inclusive com/sem valores do CRM) e presença |

## Rotas

| Grupo | Rotas | Situação |
| --- | --- | --- |
| auth | `POST /auth/login`, `POST /auth/refresh_token`, `DELETE /auth/logout`, `POST /auth/select-company` | ✅ |
| users | `GET/POST /users`, `GET/PUT/DELETE /users/:id` | ✅ (ao excluir, tickets abertos voltam a `pending`; os eventos de ticket entram com o módulo de tickets) |
| access | `me`, `catalog`, CRUD de `roles`, `GET/PUT users/:id` | ✅ (respostas idênticas às do Node; `/permission-groups` removido como no Node) |
| companies | CRUD (super), `GET/PUT /company/branding` e `GET/PUT /company/dados` | ✅ (empresa nova nasce com o cargo Administrador e os 4 motivos de encerramento padrão; campos de cobrança, resumo de usuários e faturas vencidas na lista, filtro por situação; login e renovação recusados para empresa suspensa) |
| painel do super | `GET /companies/:id/users`, `GET /companies/:id/roles`, `PUT /companies/:id/users/:userId`, `PUT /companies/:id/access` | ✅ (bloquear derruba as sessões, a não ser com `encerrarSessoes: false`; cargos de empresa inexistente dão 404 no .NET) |
| faturas das empresas | `GET/POST /companies/:id/invoices`, `PUT /invoices/:id/pay`, `unpay`, `cancel`, `sync`, `POST /billing/webhook/asaas` | ✅ (Asaas pela chave `Asaas:ApiKey` ou `ASAAS_API_KEY`, emissão manual sem chave, fatura que falha fica registrada com o motivo, webhook pelo segredo `asaas-access-token`, pagamento reativa quem foi bloqueado por atraso) |
| settings | `GET /settings`, `GET /settings/attendance`, `PUT /settings/:key`, `POST /settings/userApiToken/gerar`, `GET /configuracao/saude` | ✅ (catálogo de configurações e motor de consistência com as 18 regras; mudar `precoModo`/`precoPercentual` refaz os preços calculados na mesma transação) |
| queues | CRUD `/queue` | ✅ |
| tags | CRUD `/tags` e `PUT /tickets/:id/tags` | ✅ |
| quick-answers | CRUD `/quick-answers` | ✅ |
| ticket-statuses | CRUD `/ticket-statuses` | ✅ |
| business-hours / holidays | 5 rotas | ✅ (validação de horas e consistência) |
| stickers | 5 rotas | ✅ |
| products | 5 rotas de produto, `GET/POST/PUT/DELETE /insumos`, `GET/POST/PUT/DELETE /acabamentos` | ✅ (composição por insumos, acabamentos oferecidos, preço calculado por markup ou lucro com percentual próprio, custo escondido sem `products:viewCost`, regras de consistência de produto e insumo) |
| customers | 6 rotas | ✅ (um contato só pode ter um cliente: 409 com `detalhes.customerId`) |
| contacts | 9 rotas, incluindo importação | ✅ (validação de número, foto e importação via gateway) |
| tickets | 7 rotas + regras de abas | ✅ (acesso por conexão e fila, lista restrita às filas sem `tickets:viewAll`, transferir exige `tickets:transfer`, recado vira nota interna, `destinos-de-transferencia`) |
| messages | 6 rotas (envio, mídia, edição, exclusão, notas internas, encaminhar) | ✅ |
| whatsapp / sessions | CRUD de conexões + iniciar/reiniciar/remover sessão via gateway | ✅ |
| chat da equipe | `/team-chat`: `channels` (listar, criar, editar, arquivar), `people`, `direct/:userId`, mensagens (listar, enviar, editar, apagar) e `read` | ✅ (canal Geral criado na primeira visita, conversa a dois única por dupla e visível só aos dois, leitura e não lidas por pessoa; 11 rotas) |
| api externa | `POST /api/messages/send` | ✅ (token `userApiToken` da empresa; diferenças de propósito: número ausente dá 400 em vez de 500, formulário sem arquivo envia o texto em vez de nada, conexão, citação e tipo de arquivo são conferidos antes de criar contato e ticket, citação só de mensagem da própria empresa) |
| dashboard | `GET /dashboard/metrics` | ✅ (mesmas métricas e mesma leitura de datas do Node; data inválida dá 400 em vez de 500) |
| preferências | `GET/PUT /preferences` | ✅ (só as próprias, só chaves conhecidas, sem exigir empresa; lista enviada como texto é recusada) |
| crm: quadros e etapas | `/boards` e `/pipeline-stages` (10 rotas) | ✅ (quadros padrão, funil único, destinos de etapa e as regras de consistência) |
| crm: negócios | `/deals` (lista, `buscar`, `indicadores`, `summary`, detalhe, criar, editar, mover, vincular ticket, excluir), `/tickets/:id/deals`, `motivos-de-perda`, `tipos-de-tarefa`, `condicoes-de-pagamento` | ✅ (escopo de quadro e responsável em toda rota com `:dealId`, sigilo de valores e custos, numeração de orçamento e pedido na mesma tabela `Sequences`, avanço entre quadros e geração de pedido) |
| crm: itens, atividades e anexos | `GET/PUT /deals/:id/items`, `POST /deals/:id/activities`, `PUT/DELETE /deal-activities/:id`, anexos (listar, enviar, mídias da conversa, importar da conversa, capa, apagar) | ✅ (precificação pelo catálogo com `crm:overridePrice`, acabamentos, itens do pedido no card de produção com `crm:editOrder` e trava pelo valor já recebido) |
| crm: pedidos, documentos e trilha | `POST /deals/:id/pedido`, `GET /orders/:id`, `POST /orders/:id/cancelar`, proposta, ordem de serviço e de produção (HTML), `/comercial/trilha` | ✅ (situação financeira do pedido, cancelamento que encerra cobranças e cards de produção, documentos idênticos aos do Node com espaços normalizados) |
| finance: cadastros | `GET /finance/cadastros`, `GET/POST/DELETE /finance/suppliers`, `POST/DELETE` de `payment-terms`, `accounts` e `categories` | ✅ (contas filtradas pelo escopo `account`; o que está em uso é desativado em vez de apagado) |
| finance: contas a receber | `GET/POST /finance/receivables`, `GET /finance/pendentes`, `GET /finance/propor/:dealId`, `POST .../receber`, `PUT .../cancelar`, `DELETE /finance/entries/:id` | ✅ (parcelas por condição de pagamento, cobrança limitada ao restante do pedido, baixa só em conta do escopo, estorno anotado no card; sem `accountId` o .NET responde 404 onde o Node dá 500) |
| finance: contas a pagar | `GET/POST /finance/payables`, `POST .../pagar`, `PUT .../cancelar` | ✅ (recorrência mensal respeitando o fim do mês) |
| finance: fluxo e métricas | `GET /finance/fluxo`, `GET /finance/metricas` | ✅ (mesmas consultas SQL do Node; "hoje" calculado no fuso de Brasília) |
| pdv | `GET /pdv/caixas`, `GET /pdv/atual`, `POST /pdv/abrir`, `GET /pdv/historico`, `POST /pdv/:id/movimentos`, `POST /pdv/:id/vendas`, `PUT /pdv/:id/fechar` | ✅ (um turno aberto por caixa, suprimento e sangria como transferência, venda de balcão com cobrança e baixa, conferência da gaveta no fechamento; suprimento sem origem dá 400 no .NET e 500 no Node) |

## Fora das rotas

| Item | Situação |
| --- | --- |
| Eventos do gateway → contatos, tickets e mensagens | ✅ (fila por opção, saudação, fora do horário, vCard, grupos, LID com fusão de tickets, mensagens, clientes e negócios; envio religa ticket sem conexão) |
| Job de bloqueio por inadimplência | ✅ (30 s depois de subir e a cada hora: suspende quem tem `blockWhenOverdue` e fatura vencida além da tolerância, reativa só quem o próprio job bloqueou, marca faturas vencidas) |
| Job de fechar tickets inativos | ✅ (a cada 5 min, com o motivo padrão; suspenso se o motivo é obrigatório e não há padrão) |
| Rádio da equipe (apertar para falar) | ✅ (métodos `radio:*` no hub, uma voz por canal, corte em 60 s, conversa a dois fechada aos dois; estado em memória, uma instância só, como no Node; o áudio vai em base64) |
| Adaptador SignalR no frontend (`frontend/src/services/socket-io.js`) | ✅ (mesma interface do socket.io, reconexão sem limite com token renovado, áudio do rádio em base64) |
| Presença zerada ao subir | ✅ |
| Ambiente de dev só com .NET, gateway e frontend | ✅ |
| Troca em produção e remoção da pasta `backend/` | ⏳ (`docs/migration/virada.md`) |

## Como verificar

Com o MySQL de dev de pé e o backend .NET rodando em `http://localhost:8080`:

```powershell
.\backend-dotnet\tests\smoke\run-all.ps1
```

Cada linha mostra `ok` quando o status HTTP bate com o do Node e `XX` quando não bate. Os roteiros criam uma empresa nova a cada execução, então podem rodar várias vezes.
