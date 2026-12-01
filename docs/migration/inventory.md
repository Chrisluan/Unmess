# Inventário da migração do backend Node para .NET

Decisão: reescrever todo o backend em .NET antes de ligar o frontend nele (ver `docs/decisions/0002-reescrita-completa-em-dotnet.md`). Até lá, o frontend continua falando com o backend Node.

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
| Tempo real | ✅ base | SignalR em `/socket` com as mesmas salas (inclusive com/sem valores do CRM) e presença; falta o adaptador no frontend |

## Rotas

| Grupo | Rotas | Situação |
| --- | --- | --- |
| auth | `POST /auth/login`, `POST /auth/refresh_token`, `DELETE /auth/logout`, `POST /auth/select-company` | ✅ |
| users | `GET/POST /users`, `GET/PUT/DELETE /users/:id` | ✅ (ao excluir, tickets abertos voltam a `pending`; os eventos de ticket entram com o módulo de tickets) |
| access | `me`, `catalog`, CRUD de `roles`, `GET/PUT users/:id` | ✅ (respostas idênticas às do Node; `/permission-groups` removido como no Node) |
| companies | CRUD (super), `GET/PUT /company/branding` e `GET/PUT /company/dados` | ✅ (empresa nova nasce com o cargo Administrador e os 4 motivos de encerramento padrão) |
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
| api externa | `POST /api/messages/send` | ⏳ |
| dashboard | `GET /dashboard/metrics` | ⏳ |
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
| Job de fechar tickets inativos | ✅ (a cada 5 min, com o motivo padrão; suspenso se o motivo é obrigatório e não há padrão) |
| Adaptador SignalR no frontend (`frontend/src/services/socket-io.js`) | ⏳ |
| Troca do frontend para o .NET e remoção da pasta `backend/` | ⏳ |

## Como verificar

Com o MySQL de dev de pé e o backend .NET rodando em `http://localhost:5240`:

```powershell
.\backend-dotnet\tests\smoke\run-all.ps1
```

Cada linha mostra `ok` quando o status HTTP bate com o do Node e `XX` quando não bate. Os roteiros criam uma empresa nova a cada execução, então podem rodar várias vezes.
