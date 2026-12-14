# API do Carioca do Zero

API minima em Node (sem dependencias) para o jogo: status, health check e
manifesto de atualizacoes.

## Rotas

- `GET /` — status em JSON
- `GET /healthz` — health check (`ok`)
- `GET /manifest` — repassa o `manifest.json` deste repositorio (cache de 60s)
- `GET /versao` — versao atual do manifesto

## Como publicar no Render (gratis)

1. New Web Service, a partir deste repositorio, branch `main`.
2. Language: **Node**
3. Root Directory: `api`
4. Build Command: `npm install`
5. Start Command: `npm start`
6. Compute: **Free ($0/mes)**
7. Health Check Path: `/healthz`
8. Deploy Web Service.

Observacao: no plano Free o servico "dorme" depois de um tempo sem uso e
acorda na primeira requisicao (pode demorar alguns segundos).
