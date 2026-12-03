# Virada para o backend .NET

Depois da virada ficam duas peças de servidor: o backend .NET, na porta em que o Node respondia (8080), e o gateway WhatsApp em Node (8090). O frontend desta branch fala só SignalR: ele **não funciona com o backend Node**. Frontend e backend mudam juntos, e voltam juntos.

## Antes de marcar a data

- [ ] **Alterações de Node fora desta branch.** A reforma dos setores (menu na entrada, números por setor, visibilidade), que estava só na pasta da branch `dev`, já foi trazida e portada. O que for alterado no Node depois disso precisa ser portado ou descartado de propósito.
- [ ] **Migration `20261129100000-menu-de-setores-no-ticket`.** O .NET lê as colunas novas de `Tickets`: rodar as migrations do Sequelize no banco de produção, depois do backup e antes de subir o .NET.
- [ ] **Não levar esta branch para `production` antes da troca dos serviços.** `scripts/atualizar-producao.js` publica sozinho o que chega nessa branch e só sabe compilar e reiniciar o Node. Desligue a atualização automática antes e adapte o script depois.
- [ ] Validar na tela, com dados de teste: atendimento, CRM, financeiro, PDV, chat e rádio com microfone.
- [ ] Testar o gateway em modo `baileys` com um número de teste, ida e volta, com texto, áudio, imagem e figurinha.
- [ ] Restaurar um backup do banco em outro lugar e abrir o .NET em cima dele.

## Variáveis novas

Em `backend/.env`, além das que o Node já usa:

| Variável | Para quê |
| --- | --- |
| `GATEWAY_API_TOKEN` | o mesmo segredo do gateway |
| `GATEWAY_WEBHOOK_SECRET` | o mesmo segredo do gateway |
| `GATEWAY_URL` | padrão `http://127.0.0.1:8090` |
| `UPLOADS_DIR` | padrão `backend/public`; precisa ser a mesma pasta de `GATEWAY_MEDIA_DIR` |
| `FFMPEG_PATH` | padrão: o `ffmpeg-static` de `backend/node_modules` |

`JWT_SECRET` e `JWT_REFRESH_SECRET` continuam os mesmos: quem está logado continua logado.

O gateway usa as variáveis de `docs/deploy.md`, com `GATEWAY_CORE_WEBHOOK_URL` apontando para `http://127.0.0.1:8080/internal/whatsapp-gateway/events` (`https` se o backend subir com certificado).

### Pelo Brusco

App com raiz em `backend-dotnet/src/Unmess.Api` e health check em `/health/ready` (com a rota `/`, o deploy passa mesmo sem banco). O Brusco já passa `ASPNETCORE_URLS` e `DATA_DIR` (uploads em `DATA_DIR/public`). Em Variáveis, preencher `JWT_SECRET`, `JWT_REFRESH_SECRET` (32 caracteres ou mais; sem eles o processo encerra ao iniciar), `DB_HOST`, `DB_PORT`, `DB_NAME`, `DB_USER`, `DB_PASS` (se o banco não for criado pelo Brusco), `GATEWAY_URL`, `GATEWAY_API_TOKEN`, `GATEWAY_WEBHOOK_SECRET`, `PUBLIC_ORIGINS` e `FFMPEG_PATH`.

O `servidor.json` dessa pasta roda as migrations do Sequelize (`scripts/migrations`) em todo deploy, antes da troca. Se uma falhar, nada é trocado.

Banco sem usuários: `node scripts/migrations/create-super-admin.js <e-mail>` (na release) cria o super admin e mostra a senha uma vez; `--reset` gera outra. Não usar o seed, que tem senha padrão pública.

## Passos

1. Backup do banco, de `backend/public` e do `.env`. Anotar o commit em produção e guardar o `frontend/build` atual.
2. Publicar o backend: `dotnet publish backend-dotnet/src/Unmess.Api -c Release -r win-x64 --self-contained -o publicado/backend-dotnet`.
3. Conferir o ambiente sem subir: `.\scripts\iniciar-dotnet.ps1 -Conferir`.
4. Gerar o frontend novo (`npm ci` e `npx vite build` em `frontend/`).
5. Parar o serviço do Node. Dois backends no mesmo banco fechariam tickets e bloqueariam empresas em dobro, e o número ficaria conectado em dois lugares. Com ele parado, rodar as migrations do Sequelize em `backend/` (`npm run db:migrate`).
6. Subir o gateway e depois o .NET (`scripts/iniciar-dotnet.ps1`, como serviço NSSM no lugar do Node). Esperar `/health/ready` responder 200.
7. Trocar o `frontend/build` e reiniciar o serviço do frontend.
8. Parear cada número por QR na tela de conexões. As sessões do whaileys não são reaproveitadas pelo gateway.
9. Conferir: login, mensagem enviada e recebida, anexo antigo abrindo, uma venda de teste, `/v1/metrics` do gateway com as sessões `connected`.

## Voltar atrás

Parar o .NET e o gateway, devolver o `frontend/build` guardado e religar o serviço do Node. O banco é o mesmo e a migration só acrescenta colunas em `Tickets`, então não há o que desfazer nele. Os números precisam ser pareados de novo no Node só se a sessão antiga tiver sido encerrada no celular.

## Depois

Com o .NET estável em produção, o que ainda prende a pasta `backend/`:

| O que | Para onde vai |
| --- | --- |
| Migrations e seeds do Sequelize | migrations do EF Core, com as tabelas atuais como ponto de partida |
| `backend/public` (uploads) | pasta própria, por `UPLOADS_DIR` e `GATEWAY_MEDIA_DIR` |
| `ffmpeg-static` | ffmpeg instalado, por `FFMPEG_PATH` |
| `scripts/gerar-catalogo-de-permissoes.js` | o JSON do .NET passa a ser a fonte |
| `scripts/atualizar-producao.js`, `backup-banco.ps1`, painel e `rotacionar-segredos.js` | ler o ambiente e controlar os serviços novos |

Só depois disso a pasta pode ser removida.
