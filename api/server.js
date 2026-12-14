// API minima do jogo Carioca do Zero.
// Sem dependencias externas: usa apenas modulos nativos do Node.
// Rotas:
//   GET /         -> status JSON
//   GET /healthz  -> health check (Render)
//   GET /manifest -> repassa o manifest.json do repositorio (cache curto)
//   GET /versao   -> versao atual do manifesto, se houver

const http = require('http');
const https = require('https');

const PORT = process.env.PORT || 3000;
const MANIFEST_URL =
  'https://raw.githubusercontent.com/Rodrigo-Progamador/Carioca_do_zero/main/manifest.json';
const CACHE_MS = 60 * 1000; // cache curto: 60 segundos

let cache = { body: null, at: 0 };

function sendJson(res, status, obj) {
  const body = JSON.stringify(obj);
  res.writeHead(status, {
    'Content-Type': 'application/json; charset=utf-8',
    'Content-Length': Buffer.byteLength(body),
  });
  res.end(body);
}

function fetchManifest() {
  const now = Date.now();
  if (cache.body && now - cache.at < CACHE_MS) {
    return Promise.resolve(cache.body);
  }
  return new Promise((resolve, reject) => {
    const req = https.get(
      MANIFEST_URL,
      { headers: { 'User-Agent': 'carioca-do-zero-api' }, timeout: 10000 },
      (upstream) => {
        if (upstream.statusCode !== 200) {
          upstream.resume();
          reject(new Error('GitHub respondeu ' + upstream.statusCode));
          return;
        }
        const chunks = [];
        upstream.on('data', (c) => chunks.push(c));
        upstream.on('end', () => {
          const body = Buffer.concat(chunks).toString('utf8');
          cache = { body, at: Date.now() };
          resolve(body);
        });
      }
    );
    req.on('timeout', () => req.destroy(new Error('timeout ao buscar manifesto')));
    req.on('error', reject);
  });
}

const server = http.createServer(async (req, res) => {
  const url = new URL(req.url, 'http://localhost');

  if (req.method !== 'GET') {
    sendJson(res, 405, { erro: 'metodo nao permitido' });
    return;
  }

  try {
    if (url.pathname === '/') {
      sendJson(res, 200, {
        servico: 'carioca-do-zero-api',
        status: 'ok',
        rotas: ['/', '/healthz', '/manifest', '/versao'],
      });
    } else if (url.pathname === '/healthz') {
      res.writeHead(200, { 'Content-Type': 'text/plain; charset=utf-8' });
      res.end('ok');
    } else if (url.pathname === '/manifest') {
      const body = await fetchManifest();
      res.writeHead(200, {
        'Content-Type': 'application/json; charset=utf-8',
        'Cache-Control': 'public, max-age=60',
      });
      res.end(body);
    } else if (url.pathname === '/versao') {
      const body = await fetchManifest();
      let versao = null;
      try {
        const parsed = JSON.parse(body);
        versao = parsed.version || parsed.versao || null;
      } catch (_) {
        versao = null;
      }
      sendJson(res, 200, { versao });
    } else {
      sendJson(res, 404, { erro: 'rota nao encontrada' });
    }
  } catch (err) {
    sendJson(res, 502, { erro: 'falha ao buscar manifesto', detalhe: String(err.message || err) });
  }
});

server.listen(PORT, () => {
  console.log('carioca-do-zero-api ouvindo na porta ' + PORT);
});
