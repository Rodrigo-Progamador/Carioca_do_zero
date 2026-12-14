# API do Carioca do Zero

API em Node (sem dependencias) para o jogo: status, health check, manifesto
de atualizacoes e esqueleto de salas. CORS liberado (`Access-Control-Allow-Origin: *`).

## Rotas

- `GET /` — status resumido em JSON (lista as rotas)
- `GET /healthz` — health check (`ok`)
- `GET /manifest` — repassa o `manifest.json` deste repositorio (cache de 60s)
- `GET /versao` — versao atual do manifesto
- `GET /status` — versao do manifesto, hora do servidor (ISO), uptime em
  segundos e quantas salas estao abertas
- `GET /painel` — painel web do jogo (HTML estatico de `painel.html`:
  status da API, versao atual e links). E a pagina para abrir no navegador:
  https://carioca-do-zero.onrender.com/painel
- `GET /salas` — lista as salas abertas
- `POST /salas` — cria uma sala. Corpo JSON: `{"nome": "Sala do morro",
  "dono": "Rodrigo", "jogadores_max": 8}` (`nome` obrigatorio, 3–40
  caracteres; `dono` opcional, ate 24; `jogadores_max` opcional, 2–32,
  padrao 8). Responde `201` com a sala criada.

Rota desconhecida responde `404` em JSON; metodo errado numa rota conhecida
responde `405` em JSON (com header `Allow`).

### Salas sao um esqueleto

As salas ficam **na memoria** do processo: somem quando o servico reinicia
ou dorme (plano Free), expiram apos 2h e ha no maximo 100 abertas. Ainda
**nao ha multiplayer de verdade** (sem entrar na sala nem sincronizar
jogadores) — e so para o jogo testar listar/criar sala contra a API real.

## Como publicar no Render (gratis)

1. New Web Service, a partir deste repositorio, branch `main`.
2. Language: **Node**
3. Root Directory: `api`
4. Build Command: `npm install`
5. Start Command: `npm start`
6. Compute: **Free ($0/mes)**
7. Health Check Path: `/healthz`
8. Deploy Web Service.

Depois disso, cada push na branch `main` faz deploy automatico.

Observacao: no plano Free o servico "dorme" depois de um tempo sem uso e
acorda na primeira requisicao (pode demorar alguns segundos).
