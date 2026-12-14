// API do jogo Cidade RJ (Carioca do Zero). Sem dependencias externas.
// Rotas antigas mantidas: / /healthz /manifest /versao /status /painel /salas
// Online v2 (polling HTTP curto, em memoria):
//   POST /salas                 {nome, dono}        -> cria sala + jogador
//   POST /salas/:id/entrar      {nome}              -> entra na sala
//   POST /salas/:id/estado      {jogadorId,x,y,z,rotY,estado}
//                               -> heartbeat + devolve jogadores da sala
//   POST /salas/:id/sair        {jogadorId}
//   GET  /salas/:id             -> estado da sala
// Jogador sem heartbeat por 15s sai; sala vazia some em 10min.
// Plano Free do Render dorme: tudo em memoria, sem banco.
const http = require('http');
const https = require('https');
const crypto = require('crypto');
const fs = require('fs');
const path = require('path');

const PORT = process.env.PORT || 3000;
const MANIFEST_URL =
  'https://raw.githubusercontent.com/Rodrigo-Progamador/Carioca_do_zero/main/unity-conteudo/manifest.json';
const CACHE_MS = 60 * 1000;
const INICIO = Date.now();
const MAX_SALAS = 100;
const SALA_VAZIA_TTL_MS = 10 * 60 * 1000;
const JOGADOR_TTL_MS = 15 * 1000;
const MAX_BODY_BYTES = 8192;

let cache = { body: null, at: 0 };
const salas = new Map();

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
function sendJson(res, status, obj) {
  const body = JSON.stringify(obj);
  res.writeHead(status, Object.assign({
    'Content-Type': 'application/json; charset=utf-8',
    'Content-Length': Buffer.byteLength(body),
  }, corsHeaders()));
  res.end(body);
}
function fetchManifest() {
  const now = Date.now();
  if (cache.body && now - cache.at < CACHE_MS) return Promise.resolve(cache.body);
  return new Promise((resolve, reject) => {
    const req = https.get(MANIFEST_URL,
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
      });
    req.on('timeout', () => req.destroy(new Error('timeout')));
    req.on('error', reject);
  });
}
async function versaoDoManifest() {
  const parsed = JSON.parse(await fetchManifest());
  return parsed.version || parsed.versao || null;
}
function limpar() {
  const agora = Date.now();
  for (const [id, sala] of salas) {
    for (const [jid, j] of sala.jogadores)
      if (agora - j.ultimoHeartbeat > JOGADOR_TTL_MS) sala.jogadores.delete(jid);
    if (sala.jogadores.size === 0 && agora - sala.ultimoUso > SALA_VAZIA_TTL_MS)
      salas.delete(id);
  }
}
function jogadoresPublicos(sala) {
  return Array.from(sala.jogadores.values()).map((j) => ({
    id: j.id, nome: j.nome, x: j.x, y: j.y, z: j.z,
    rotY: j.rotY, estado: j.estado,
  }));
}
function salaPublica(sala) {
  return {
    id: sala.id, codigo: sala.id, nome: sala.nome, dono: sala.dono,
    jogadores: sala.jogadores.size, jogadores_max: sala.jogadoresMax,
    criada_em: new Date(sala.criadaEm).toISOString(),
    lista_jogadores: jogadoresPublicos(sala),
  };
}
function lerBodyJson(req) {
  return new Promise((resolve, reject) => {
    const chunks = []; let total = 0; let estourou = false;
    req.on('data', (c) => {
      total += c.length;
      if (total > MAX_BODY_BYTES) {
        if (!estourou) { estourou = true;
          reject(Object.assign(new Error('corpo muito grande'), { status: 413 })); }
        return;
      }
      chunks.push(c);
    });
    req.on('end', () => {
      if (estourou) return;
      const texto = Buffer.concat(chunks).toString('utf8').trim();
      if (!texto) return resolve({});
      try { resolve(JSON.parse(texto)); }
      catch (_) { reject(Object.assign(new Error('JSON invalido'), { status: 400 })); }
    });
    req.on('error', reject);
  });
}
function textoLimpo(v, max) {
  if (typeof v !== 'string') return null;
  const limpo = v.replace(/[\u0000-\u001f\u007f]/g, '').trim();
  return limpo && limpo.length <= max ? limpo : null;
}
function numero(v, padrao) {
  return typeof v === 'number' && Number.isFinite(v) ? v : padrao;
}
function novoJogador(sala, nome) {
  const j = {
    id: crypto.randomBytes(6).toString('hex'), nome,
    x: -6, y: 0.3, z: -64, rotY: 90, estado: 'pe',
    ultimoHeartbeat: Date.now(),
  };
  sala.jogadores.set(j.id, j);
  sala.ultimoUso = Date.now();
  return j;
}

async function criarSala(req, res) {
  const dados = await lerBodyJson(req).catch((e) => { sendJson(res, e.status || 400, { erro: e.message }); return null; });
  if (!dados) return;
  const nome = textoLimpo(dados.nome, 40) || 'Sala do Cria';
  const dono = textoLimpo(dados.dono, 24) || 'Cria RJ';
  limpar();
  if (salas.size >= MAX_SALAS) return sendJson(res, 503, { erro: 'limite de salas' });
  let id;
  do { id = crypto.randomBytes(3).toString('hex').toUpperCase(); } while (salas.has(id));
  const sala = {
    id, nome, dono, jogadoresMax: 16, jogadores: new Map(),
    criadaEm: Date.now(), ultimoUso: Date.now(),
  };
  salas.set(id, sala);
  const jogador = novoJogador(sala, dono);
  sendJson(res, 201, { sala: salaPublica(sala), jogadorId: jogador.id, codigo: id });
}

async function entrarSala(req, res, sala) {
  const dados = await lerBodyJson(req).catch((e) => { sendJson(res, e.status || 400, { erro: e.message }); return null; });
  if (!dados) return;
  limpar();
  if (sala.jogadores.size >= sala.jogadoresMax)
    return sendJson(res, 409, { erro: 'sala cheia' });
  const nome = textoLimpo(dados.nome, 24) || 'Cria RJ';
  const jogador = novoJogador(sala, nome);
  sendJson(res, 200, { sala: salaPublica(sala), jogadorId: jogador.id, codigo: sala.id });
}

async function estadoSala(req, res, sala) {
  const dados = await lerBodyJson(req).catch((e) => { sendJson(res, e.status || 400, { erro: e.message }); return null; });
  if (!dados) return;
  const j = sala.jogadores.get(dados.jogadorId);
  if (!j) return sendJson(res, 404, { erro: 'jogador nao esta na sala' });
  j.x = numero(dados.x, j.x); j.y = numero(dados.y, j.y); j.z = numero(dados.z, j.z);
  j.rotY = numero(dados.rotY, j.rotY);
  j.estado = textoLimpo(dados.estado, 12) || j.estado;
  if (dados.nome) j.nome = textoLimpo(dados.nome, 24) || j.nome;
  j.ultimoHeartbeat = Date.now();
  sala.ultimoUso = Date.now();
  limpar();
  sendJson(res, 200, { jogadores: jogadoresPublicos(sala), servidor: Date.now() });
}

async function sairSala(req, res, sala) {
  const dados = await lerBodyJson(req).catch(() => ({}));
  if (dados && dados.jogadorId) sala.jogadores.delete(dados.jogadorId);
  sala.ultimoUso = Date.now();
  sendJson(res, 200, { ok: true, jogadores: sala.jogadores.size });
}

const server = http.createServer(async (req, res) => {
  let pathname;
  try { pathname = new URL(req.url, 'http://localhost').pathname; }
  catch (_) { return sendJson(res, 400, { erro: 'URL invalida' }); }
  if (pathname.length > 1 && pathname.endsWith('/')) pathname = pathname.slice(0, -1);
  if (req.method === 'OPTIONS') { res.writeHead(204, corsHeaders()); return res.end(); }
  const metodo = req.method === 'HEAD' ? 'GET' : req.method;
  try {
    if (pathname === '/' && metodo === 'GET') {
      sendJson(res, 200, { servico: 'carioca-do-zero-api', status: 'ok', online: 'v2' });
    } else if (pathname === '/healthz') {
      res.writeHead(200, Object.assign({ 'Content-Type': 'text/plain' }, corsHeaders()));
      res.end('ok');
    } else if (pathname === '/manifest') {
      const body = await fetchManifest();
      res.writeHead(200, Object.assign({
        'Content-Type': 'application/json; charset=utf-8',
        'Cache-Control': 'public, max-age=60',
      }, corsHeaders()));
      res.end(body);
    } else if (pathname === '/versao') {
      let versao = null;
      try { versao = await versaoDoManifest(); } catch (_) {}
      sendJson(res, 200, { versao });
    } else if (pathname === '/status') {
      let versao = null, manifestOk = true;
      try { versao = await versaoDoManifest(); } catch (_) { manifestOk = false; }
      limpar();
      let jogadoresOnline = 0;
      for (const s of salas.values()) jogadoresOnline += s.jogadores.size;
      sendJson(res, 200, {
        servico: 'carioca-do-zero-api', status: 'ok', online: 'v2',
        versao_manifest: versao, manifest_ok: manifestOk,
        hora_servidor: new Date().toISOString(),
        uptime_segundos: Math.floor((Date.now() - INICIO) / 1000),
        salas_abertas: salas.size, jogadores_online: jogadoresOnline,
      });
    } else if (pathname === '/painel') {
      if (!painelHtml) return sendJson(res, 503, { erro: 'painel indisponivel' });
      res.writeHead(200, Object.assign({
        'Content-Type': 'text/html; charset=utf-8',
        'Content-Length': Buffer.byteLength(painelHtml),
      }, corsHeaders()));
      res.end(req.method === 'HEAD' ? undefined : painelHtml);
    } else if (pathname === '/salas' && metodo === 'GET') {
      limpar();
      const lista = Array.from(salas.values())
        .sort((a, b) => b.criadaEm - a.criadaEm).map(salaPublica);
      sendJson(res, 200, { salas: lista, total: lista.length });
    } else if (pathname === '/salas' && metodo === 'POST') {
      await criarSala(req, res);
    } else if (pathname.startsWith('/salas/')) {
      const partes = pathname.split('/').filter(Boolean);
      const sala = salas.get((partes[1] || '').toUpperCase());
      if (!sala) return sendJson(res, 404, { erro: 'sala nao encontrada' });
      const acao = partes[2] || '';
      if (acao === '' && metodo === 'GET') { limpar(); sendJson(res, 200, { sala: salaPublica(sala) }); }
      else if (acao === 'entrar' && metodo === 'POST') await entrarSala(req, res, sala);
      else if (acao === 'estado' && metodo === 'POST') await estadoSala(req, res, sala);
      else if (acao === 'sair' && metodo === 'POST') await sairSala(req, res, sala);
      else sendJson(res, 404, { erro: 'rota nao encontrada', rota: pathname });
    } else {
      sendJson(res, 404, { erro: 'rota nao encontrada', rota: pathname });
    }
  } catch (err) {
    sendJson(res, 502, { erro: 'falha interna', detalhe: String((err && err.message) || err) });
  }
});
server.requestTimeout = 30000;
server.listen(PORT, () => console.log('carioca-do-zero-api v2 ouvindo na porta ' + PORT));
