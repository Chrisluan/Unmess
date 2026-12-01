# 0003 — Módulos, widgets, ramos e canal oficial do WhatsApp

Data: 30/11/2026

## Decisão

O Unmess passa a ser montado em quatro camadas:

- **Núcleo**: empresa, usuários, permissões, contatos, conversas, canais, tempo real.
- **Módulos**: funcionalidades que a empresa liga e desliga (`CatalogoDeModulos` no .NET). Módulo desligado some do menu, dos widgets e responde 404 nas rotas protegidas por `RequireModule`.
- **Widgets**: pedaços de tela declarados pelos módulos no frontend (`defineWidget`) e posicionados em *slots* (`dashboard`, `ticket.lateral`). Cada pessoa monta a própria tela; o admin pode salvar para o cargo ou para a empresa e travar.
- **Ramos**: pacotes de configuração (`CatalogoDeRamos`): módulos a ligar e desligar, vocabulário, funil inicial e layouts padrão. Não há fork por ramo.

O WhatsApp passa a ter dois canais atrás do mesmo contrato do gateway:

- `unmess`: Baileys, como hoje.
- `cloud`: API oficial (Cloud API da Meta), como mais um adaptador no gateway (`CloudApiAdapter` + `RoutingAdapter`), com webhook em `/webhooks/meta` verificado por `X-Hub-Signature-256`.

Cada conexão expõe `capabilities`. No canal oficial a janela de 24 horas é respeitada no envio e o frontend oferece modelos aprovados quando ela está fechada.

## Onde está cada peça

| Peça | Local |
| --- | --- |
| Módulos, ramos, layouts, métricas | `backend-dotnet/src/Unmess.Application/{Modulos,Ramos,Layouts,Metricas}` |
| Consultas das métricas | `backend-dotnet/src/Unmess.Infrastructure/Metricas/FonteDeMetricasMySql.cs` |
| Módulo Veículos (primeiro módulo de ramo) | `backend-dotnet/src/Unmess.Application/Veiculos`, `frontend/src/modules/veiculos` |
| Canal oficial (.NET) | `backend-dotnet/src/Unmess.Application/Canais` |
| Canal oficial (gateway) | `whatsapp-gateway/src/adapters/{cloudApiAdapter,routingAdapter}.ts` |
| Motor de widgets | `frontend/src/platform` |
| Widgets por módulo | `frontend/src/modules/*/index.js` |
| Schema | `backend/src/database/migrations/20261130100000-modulos-widgets-e-canais.ts` (o Sequelize ainda é dono do schema, ver ADR 0002) |

## Rotas novas (.NET)

`GET /modules`, `PUT /modules/:key`, `GET /segments`, `GET /segments/current`, `POST /segments/:key/apply`, `GET|PUT|DELETE /layouts/:slot`, `GET /metrics`, `POST /metrics/query`, `/vehicles`, `/vehicle-interests`, `POST|PUT /channels/cloud`, `GET /whatsapp/:id/templates`, `GET /tickets/:id/window`, `POST /messages/:ticketId/template`.

## Convivência com o backend Node até a virada

Enquanto o frontend ainda fala com o Node, as rotas acima são desviadas para o .NET pelo interceptor de `frontend/src/services/api.js` quando `VITE_PLATFORM_URL` aponta para o .NET (ex.: `http://localhost:5240`). Nesse modo o socket do frontend também abre uma conexão SignalR com o .NET e junta os eventos dos dois lados. Sem a variável, tudo vai para `VITE_BACKEND_URL`, que é o comportamento depois da virada.

O Node ignora conexões com `channelType` diferente de `unmess`. O .NET só retoma sessões dos canais listados em `WhatsappGateway__Channels` (padrão `unmess,cloud`). Rodando os dois backends juntos, use `WhatsappGateway__Channels=cloud` para que o .NET não abra uma segunda sessão Baileys do mesmo número.

## Consequências e pendências

- O resolvedor de permissões do .NET ainda lê `PermissionGroups`, enquanto o Node usa `Roles`. Até alinhar, quem não é admin recebe 403 nas métricas e no módulo Veículos servidos pelo .NET.
- A empresa criada pelo .NET não ganha o cargo Administrador que o Node cria.
- A migração completa do CRM para o .NET continua pendente. O módulo `crm` já está no catálogo e as métricas leem `Deals` direto.
- Modelos da Meta são lidos ao vivo da Graph API, sem cache local.
- Credenciais da API oficial ficam cifradas no SQLite do gateway e nunca voltam para o core.
