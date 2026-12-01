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
| Tempo real | ✅ base | SignalR em `/socket` com as mesmas salas e presença; falta o adaptador no frontend |

## Rotas

| Grupo | Rotas | Situação |
| --- | --- | --- |
| auth | `POST /auth/login`, `POST /auth/refresh_token`, `DELETE /auth/logout`, `POST /auth/select-company` | ✅ |
| users | `GET/POST /users`, `GET/PUT/DELETE /users/:id` | ✅ (ao excluir, tickets abertos voltam a `pending`; os eventos de ticket entram com o módulo de tickets) |
| access | `me`, `catalog`, CRUD de `roles`, `GET/PUT users/:id` | ✅ (respostas idênticas às do Node; `/permission-groups` removido como no Node) |
| companies | CRUD (super) e `GET/PUT /company/branding` | ✅ |
| settings | `GET /settings`, `GET /settings/attendance`, `PUT /settings/:key` | ✅ |
| queues | CRUD `/queue` | ✅ |
| tags | CRUD `/tags` e `PUT /tickets/:id/tags` | ✅ |
| quick-answers | CRUD `/quick-answers` | ✅ |
| ticket-statuses | CRUD `/ticket-statuses` | ✅ |
| business-hours / holidays | 5 rotas | ✅ |
| stickers | 5 rotas | ✅ |
| products | 5 rotas | ✅ |
| customers | 6 rotas | ✅ |
| contacts | 9 rotas, incluindo importação | ✅ (validação de número, foto e importação via gateway) |
| tickets | 6 rotas + regras de abas | ✅ |
| messages | 6 rotas (envio, mídia, edição, exclusão, notas internas, encaminhar) | ✅ |
| whatsapp / sessions | CRUD de conexões + iniciar/reiniciar/remover sessão via gateway | ✅ |
| api externa | `POST /api/messages/send` | ⏳ |
| dashboard | `GET /dashboard/metrics` | ⏳ |
| crm | quadros, etapas, negócios, itens, atividades, ordem de serviço (31 rotas) | ⏳ |

## Fora das rotas

| Item | Situação |
| --- | --- |
| Eventos do gateway → contatos, tickets e mensagens | ✅ (fila por opção, saudação, fora do horário, vCard, grupos, LID) |
| Job de fechar tickets inativos | ✅ (a cada 5 min, mais a retomada das sessões ao iniciar) |
| Adaptador SignalR no frontend (`frontend/src/services/socket-io.js`) | ⏳ |
| Troca do frontend para o .NET e remoção da pasta `backend/` | ⏳ |

## Como verificar

Com o MySQL de dev de pé e o backend .NET rodando em `http://localhost:5240`:

```powershell
.\backend-dotnet\tests\smoke\run-all.ps1
```

Cada linha mostra `ok` quando o status HTTP bate com o do Node e `XX` quando não bate. Os roteiros criam uma empresa nova a cada execução, então podem rodar várias vezes.
