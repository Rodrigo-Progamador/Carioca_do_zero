// API do jogo Carioca do Zero (novo jogo de cidade do Rodrigo).
// Sem dependencias externas: usa apenas modulos nativos do Node.
// Rotas:
//   GET  /         -> status JSON resumido
//   GET  /healthz  -> health check (Render)
//   GET  /manifest -> repassa o manifest.json do repositorio (cache curto)
//   GET  /versao   -> versao atual do manifesto, se houver
//   GET  /status   -> versao do manifesto + hora do servidor + uptime
//   GET  /painel   -> painel web (HTML estatico de painel.html, mesma pasta)
//   GET  /salas    -> lista salas (esqueleto em memoria, ver abaixo)
//   POST /salas    -> cria sala (esqueleto em memoria, ver abaixo)
//
// Salas: ESQUELETO apenas. Ficam na memoria do processo, somem quando o
// servico reinicia/dorme (plano Free do Render) e ainda NAO ha multiplayer
// de verdade (sem entrar na sala, sem sincronizacao de jogadores). Serve
// para o jogo ja testar o fluxo de listar/criar sala contra a API real.

const http = require('http');
const https = require('https');
const crypto = require('crypto');
const fs = require('fs');
const path = require('path');

const PORT = process.env.PORT || 3000;
const MANIFEST_URL =
  'https://raw.githubusercontent.com/Rodrigo-Progamador/Carioca_do_zero/main/manifest.json';
const CACHE_MS = 60 * 1000; // cache curto do manifesto: 60 segundos
const INICIO = Date.now();

// Limites das salas (esqueleto)
const MAX_SALAS = 100;
const SALA_TTL_MS = 2 * 60 * 60 * 1000; // sala some apos 2h sem uso
const MAX_BODY_BYTES = 4096;

let cache = { body: null, at: 0 };
const salas = new Map(); // id -> sala

// Painel web: HTML estatico ao lado deste arquivo (api/painel.html).
// Lido uma vez na subida; se faltar, /painel responde 503 e o resto da
// API continua funcionando normalmente.
let painelHtml = null;
try {
  painelHtml = fs.readFileSync(path.join(__dirname, 'painel.html'), 'utf8');
} catch (err) {
  console.error('painel.html nao encontrado: ' + err.message);
}

function corsHeaders() {
  return {
    'Access-Control-Allow-Origin': '*',
    'Access-Control-Allow-Methods': 'GET, POST, OPTIONS',
    'Access-Control-Allow-Headers': 'Content-Type',
    'Access-Control-Max-Age': '86400',
  };
}

function sendJson(res, status, obj, extraHeaders) {
  const body = JSON.stringify(obj);
  res.writeHead(
    status,
    Object.assign(
      {
        'Content-Type': 'application/json; charset=utf-8',
        'Content-Length': Buffer.byteLength(body),
      },
      corsHeaders(),
      extraHeaders || {}
    )
  );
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

async function versaoDoManifest() {
  const body = await fetchManifest();
  const parsed = JSON.parse(body);
  return parsed.version || parsed.versao || null;
}

function limparSalasExpiradas() {
  const agora = Date.now();
  for (const [id, sala] of salas) {
    if (agora - sala.ultimoUso > SALA_TTL_MS) salas.delete(id);
  }
}

function salaPublica(sala) {
  return {
    id: sala.id,
    nome: sala.nome,
    dono: sala.dono,
    jogadores: sala.jogadores,
    jogadores_max: sala.jogadoresMax,
    criada_em: new Date(sala.criadaEm).toISOString(),
  };
}

function lerBodyJson(req) {
  return new Promise((resolve, reject) => {
    const chunks = [];
    let total = 0;
    let estourou = false;
    req.on('data', (c) => {
      total += c.length;
      if (total > MAX_BODY_BYTES) {
        // Nao destroi o socket (o cliente precisa receber o 413):
        // para de guardar e drena o resto do corpo.
        if (!estourou) {
          estourou = true;
          reject(Object.assign(new Error('corpo muito grande'), { status: 413 }));
        }
        return;
      }
      chunks.push(c);
    });
    req.on('end', () => {
      if (estourou) return;
      const texto = Buffer.concat(chunks).toString('utf8').trim();
      if (!texto) return resolve({});
      try {
        resolve(JSON.parse(texto));
      } catch (_) {
        reject(Object.assign(new Error('JSON invalido'), { status: 400 }));
      }
    });
    req.on('error', reject);
  });
}

function textoLimpo(valor, max) {
  if (typeof valor !== 'string') return null;
  const limpo = valor.replace(/[\u0000-\u001f\u007f]/g, '').trim();
  if (!limpo || limpo.length > max) return null;
  return limpo;
}

async function criarSala(req, res) {
  let dados;
  try {
    dados = await lerBodyJson(req);
  } catch (err) {
    sendJson(res, err.status || 400, { erro: err.message });
    return;
  }
  if (!dados || typeof dados !== 'object' || Array.isArray(dados)) {
    sendJson(res, 400, { erro: 'corpo deve ser um objeto JSON' });
    return;
  }
  const nome = textoLimpo(dados.nome, 40);
  if (!nome || nome.length < 3) {
    sendJson(res, 400, { erro: 'nome da sala obrigatorio (3 a 40 caracteres)' });
    return;
  }
  let jogadoresMax = 8;
  if (dados.jogadores_max !== undefined) {
    if (
      !Number.isInteger(dados.jogadores_max) ||
      dados.jogadores_max < 2 ||
      dados.jogadores_max > 32
    ) {
      sendJson(res, 400, { erro: 'jogadores_max deve ser inteiro entre 2 e 32' });
      return;
    }
    jogadoresMax = dados.jogadores_max;
  }
  let dono = null;
  if (dados.dono !== undefined) {
    dono = textoLimpo(dados.dono, 24);
    if (!dono) {
      sendJson(res, 400, { erro: 'dono deve ser texto de 1 a 24 caracteres' });
      return;
    }
  }
  limparSalasExpiradas();
  if (salas.size >= MAX_SALAS) {
    sendJson(res, 503, { erro: 'limite de salas atingido, tente mais tarde' });
    return;
  }
  const agora = Date.now();
  const sala = {
    id: crypto.randomBytes(4).toString('hex'),
    nome,
    dono,
    jogadores: 1, // quem criou; entrar na sala ainda nao existe (esqueleto)
    jogadoresMax,
    criadaEm: agora,
    ultimoUso: agora,
  };
  salas.set(sala.id, sala);
  sendJson(res, 201, {
    sala: salaPublica(sala),
    aviso: 'esqueleto em memoria: multiplayer ainda nao esta pronto',
  });
}

const ROTAS = {
  '/': ['GET'],
  '/healthz': ['GET'],
  '/manifest': ['GET'],
  '/versao': ['GET'],
  '/status': ['GET'],
  '/painel': ['GET'],
  '/salas': ['GET', 'POST'],
};

const server = http.createServer(async (req, res) => {
  let pathname;
  try {
    pathname = new URL(req.url, 'http://localhost').pathname;
  } catch (_) {
    sendJson(res, 400, { erro: 'URL invalida' });
    return;
  }
  if (pathname.length > 1 && pathname.endsWith('/')) {
    pathname = pathname.slice(0, -1);
  }

  // Preflight CORS (o jogo/web pode chamar a API de outra origem)
  if (req.method === 'OPTIONS') {
    res.writeHead(204, corsHeaders());
    res.end();
    return;
  }

  const metodos = ROTAS[pathname];
  if (!metodos) {
    sendJson(res, 404, { erro: 'rota nao encontrada', rota: pathname });
    return;
  }
  const metodo = req.method === 'HEAD' ? 'GET' : req.method;
  if (!metodos.includes(metodo)) {
    sendJson(
      res,
      405,
      { erro: 'metodo nao permitido', metodo: req.method, permitidos: metodos },
      { Allow: metodos.join(', ') }
    );
    return;
  }

  try {
    if (pathname === '/') {
      sendJson(res, 200, {
        servico: 'carioca-do-zero-api',
        status: 'ok',
        rotas: Object.keys(ROTAS),
      });
    } else if (pathname === '/healthz') {
      res.writeHead(
        200,
        Object.assign({ 'Content-Type': 'text/plain; charset=utf-8' }, corsHeaders())
      );
      res.end('ok');
    } else if (pathname === '/manifest') {
      const body = await fetchManifest();
      res.writeHead(
        200,
        Object.assign(
          {
            'Content-Type': 'application/json; charset=utf-8',
            'Cache-Control': 'public, max-age=60',
          },
          corsHeaders()
        )
      );
      res.end(body);
    } else if (pathname === '/versao') {
      let versao = null;
      try {
        versao = await versaoDoManifest();
      } catch (_) {
        versao = null;
      }
      sendJson(res, 200, { versao });
    } else if (pathname === '/status') {
      let versao = null;
      let manifestOk = true;
      try {
        versao = await versaoDoManifest();
      } catch (_) {
        manifestOk = false;
      }
      limparSalasExpiradas();
      sendJson(res, 200, {
        servico: 'carioca-do-zero-api',
        status: 'ok',
        versao_manifest: versao,
        manifest_ok: manifestOk,
        hora_servidor: new Date().toISOString(),
        uptime_segundos: Math.floor((Date.now() - INICIO) / 1000),
        salas_abertas: salas.size,
      });
    } else if (pathname === '/painel') {
      if (!painelHtml) {
        sendJson(res, 503, { erro: 'painel indisponivel' });
        return;
      }
      res.writeHead(
        200,
        Object.assign(
          {
            'Content-Type': 'text/html; charset=utf-8',
            'Content-Length': Buffer.byteLength(painelHtml),
            'Cache-Control': 'public, max-age=60',
          },
          corsHeaders()
        )
      );
      res.end(req.method === 'HEAD' ? undefined : painelHtml);
    } else if (pathname === '/salas' && metodo === 'GET') {
      limparSalasExpiradas();
      const lista = Array.from(salas.values())
        .sort((a, b) => b.criadaEm - a.criadaEm)
        .map(salaPublica);
      sendJson(res, 200, {
        salas: lista,
        total: lista.length,
        aviso:
          'esqueleto em memoria: as salas somem quando o servico reinicia; multiplayer ainda nao esta pronto',
      });
    } else if (pathname === '/salas' && metodo === 'POST') {
      await criarSala(req, res);
    }
  } catch (err) {
    sendJson(res, 502, {
      erro: 'falha ao buscar manifesto',
      detalhe: String((err && err.message) || err),
    });
  }
});

server.requestTimeout = 30000;

server.listen(PORT, () => {
  console.log('carioca-do-zero-api ouvindo na porta ' + PORT);
});
