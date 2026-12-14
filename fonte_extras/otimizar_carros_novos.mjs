// Otimiza os 3 carros novos do Rodrigo para o celular SEM remover
// nenhuma peca: logos/letterings, interior, bancos, painel,
// volante e motor/cofre sao preservados. So simplificacao de
// malha (cada parte continua presente), texturas redimensionadas
// e juncao de nos por material. Rodas ficam separadas com pivo
// no eixo para girar/virar na fisica Shift. Saida canonica:
// frente = -Z, chao y=0, centro x/z ~0, metros.
// Uso: node otimizar_carros_novos.mjs <config.json>
import {Document, NodeIO} from '@gltf-transform/core';
import {MeshoptSimplifier} from 'meshoptimizer';
import sharp from 'sharp';
import fs from 'node:fs';

const cfg = JSON.parse(fs.readFileSync(process.argv[2], 'utf8'));
await MeshoptSimplifier.ready;
const io = new NodeIO();
const doc = await io.read(cfg.entrada);

// transformacao canonica: p' = (sx*x, sy*(y-y0), sz*(z-z0))
const T = cfg.transform; // {sx, sy, sz, y0, z0}
function canon(p) {
  return [T.sx * p[0], T.sy * (p[1] - T.y0), T.sz * (p[2] - T.z0)];
}
function canonNormal(n) {
  const v = [Math.sign(T.sx) * n[0], Math.sign(T.sy) * n[1],
    Math.sign(T.sz) * n[2]];
  const l = Math.hypot(...v) || 1;
  return v.map((x) => x / l);
}
function transformar(m, p, normal) {
  if (normal) {
    const x = m[0] * p[0] + m[4] * p[1] + m[8] * p[2];
    const y = m[1] * p[0] + m[5] * p[1] + m[9] * p[2];
    const z = m[2] * p[0] + m[6] * p[1] + m[10] * p[2];
    const l = Math.hypot(x, y, z) || 1;
    return [x / l, y / l, z / l];
  }
  return [
    m[0] * p[0] + m[4] * p[1] + m[8] * p[2] + m[12],
    m[1] * p[0] + m[5] * p[1] + m[9] * p[2] + m[13],
    m[2] * p[0] + m[6] * p[1] + m[10] * p[2] + m[14],
  ];
}

// Categoria so decide quanto simplificar; NADA e descartado.
function categoria(nome, material) {
  const s = (nome + ' ' + material).toLowerCase();
  if (/badge|logo|manufacturerplate|reg_plate|bump_front_ok\.009|roda\.009|_text_|lettering/.test(s)) return 'logo';
  if (/engine|motor|cofre|overlock|piston/.test(s)) return 'motor';
  if (/interior|interno|salon|bancos|panel|volante|seatbelt|details|pcube|pcylinder|front_vfvfvf|gggkkkggg|trunk|extra1|knopki/.test(s)) return 'interior';
  if (/glass|window|vidro/.test(s)) return 'vidro';
  if (/light|fara|lanterna|cromo|far\.|lamp|reflect/.test(s)) return 'luz';
  if (/paint|primary|kuzov|coloured/.test(s)) return 'pintura';
  return 'acabamento';
}
const RAZAO = {logo: 0.4, motor: 0.05, interior: 0.03, vidro: 0.25,
  luz: 0.05, pintura: 0.10, acabamento: 0.05,
  pneu: 0.35, roda: 0.08, pinca: 0.35};
const ERRO = {logo: 0.008, motor: 0.06, interior: 0.06, vidro: 0.05,
  luz: 0.04, pintura: 0.015, acabamento: 0.03,
  pneu: 0.01, roda: 0.035, pinca: 0.03};

const ehNoRoda = new RegExp(cfg.regexRoda, 'i');
// grupos: chave -> {pos,nor,uv,idx,material,cat,parte}
const grupos = new Map();
function grupo(chave, material, cat, parte) {
  if (!grupos.has(chave)) grupos.set(chave,
    {pos: [], nor: [], uv: [], idx: [], material, cat, parte});
  return grupos.get(chave);
}

// 1a passagem: coleta triangulos canonicos (rodas ainda sem centro)
const triangulos = []; // {parte, cat, material, verts:[p,n,uv]x3}
let trisOriginal = 0;
for (const no of doc.getRoot().listNodes()) {
  const mesh = no.getMesh();
  if (!mesh) continue;
  const nome = no.getName();
  const matriz = no.getWorldMatrix();
  const rodaNo = ehNoRoda.test(nome);
  for (const prim of mesh.listPrimitives()) {
    const posAcc = prim.getAttribute('POSITION');
    const norAcc = prim.getAttribute('NORMAL');
    const uvAcc = prim.getAttribute('TEXCOORD_0');
    const idxAcc = prim.getIndices();
    const n = posAcc.getCount();
    const indices = idxAcc ? Array.from(idxAcc.getArray())
      : Array.from({length: n}, (_, i) => i);
    trisOriginal += indices.length / 3;
    const matNome = prim.getMaterial()?.getName() || 'sem_material';
    let cat = categoria(nome, matNome);
    if (rodaNo) {
      if (/caliper|calliper|pinca/.test((nome + matNome).toLowerCase())) cat = 'pinca';
      else if (/pokrishka|roda\.011|tire|pneu/.test((nome + matNome).toLowerCase())) cat = 'pneu';
      else if (cat === 'logo') cat = 'logo';
      else cat = 'roda';
    }
    const pos = posAcc.getArray();
    const nor = norAcc ? norAcc.getArray() : null;
    const uv = uvAcc ? uvAcc.getArray() : null;
    const verts = [];
    for (let i = 0; i < n; i++) {
      const p = canon(transformar(matriz,
        [pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]], false));
      const nv = nor ? canonNormal(transformar(matriz,
        [nor[i * 3], nor[i * 3 + 1], nor[i * 3 + 2]], true)) : [0, 1, 0];
      verts.push([p, nv, uv ? [uv[i * 2], uv[i * 2 + 1]] : [0, 0]]);
    }
    for (let i = 0; i < indices.length; i += 3) {
      const tri = [verts[indices[i]], verts[indices[i + 1]],
        verts[indices[i + 2]]];
      let parte = 'carroceria';
      if (rodaNo) {
        const cx = (tri[0][0][0] + tri[1][0][0] + tri[2][0][0]) / 3;
        const cz = (tri[0][0][2] + tri[1][0][2] + tri[2][0][2]) / 3;
        parte = `Roda_${cz < 0 ? 'F' : 'R'}${cx < 0 ? 'L' : 'R'}`;
      }
      triangulos.push({parte, cat, material: matNome, tri});
    }
  }
}

// centros das rodas a partir dos triangulos de pneu (ou todos da roda)
const centros = {};
for (const roda of ['Roda_FL', 'Roda_FR', 'Roda_RL', 'Roda_RR']) {
  let tris = triangulos.filter((t) => t.parte === roda && t.cat === 'pneu');
  if (!tris.length) tris = triangulos.filter((t) => t.parte === roda);
  const min = [1e9, 1e9, 1e9], max = [-1e9, -1e9, -1e9];
  for (const t of tris) for (const v of t.tri) for (let a = 0; a < 3; a++) {
    min[a] = Math.min(min[a], v[0][a]);
    max[a] = Math.max(max[a], v[0][a]);
  }
  centros[roda] = min.map((v, a) => (v + max[a]) / 2);
  centros[roda].raio = (max[1] - min[1]) / 2;
  centros[roda].largura = max[0] - min[0];
}

// 2a passagem: agrupa por parte+material, roda relativa ao centro
for (const t of triangulos) {
  const g = grupo(`${t.parte}:${t.material}:${t.cat}`, t.material, t.cat, t.parte);
  const c = t.parte === 'carroceria' ? [0, 0, 0] : centros[t.parte];
  const base = g.pos.length / 3;
  for (const [p, nv, uv] of t.tri) {
    g.pos.push(p[0] - c[0], p[1] - c[1], p[2] - c[2]);
    g.nor.push(nv[0], nv[1], nv[2]);
    g.uv.push(uv[0], uv[1]);
  }
  g.idx.push(base, base + 1, base + 2);
}

function soldar(g) {
  const mapa = new Map();
  const pos = [], nor = [], uv = [], remap = new Uint32Array(g.pos.length / 3);
  for (let i = 0; i < g.pos.length / 3; i++) {
    const chave = [
      Math.round(g.pos[i * 3] * 1500), Math.round(g.pos[i * 3 + 1] * 1500),
      Math.round(g.pos[i * 3 + 2] * 1500),
      Math.round(g.nor[i * 3] * 48), Math.round(g.nor[i * 3 + 1] * 48),
      Math.round(g.nor[i * 3 + 2] * 48),
      Math.round(g.uv[i * 2] * 800), Math.round(g.uv[i * 2 + 1] * 800),
    ].join(',');
    let novo = mapa.get(chave);
    if (novo === undefined) {
      novo = pos.length / 3;
      mapa.set(chave, novo);
      pos.push(g.pos[i * 3], g.pos[i * 3 + 1], g.pos[i * 3 + 2]);
      nor.push(g.nor[i * 3], g.nor[i * 3 + 1], g.nor[i * 3 + 2]);
      uv.push(g.uv[i * 2], g.uv[i * 2 + 1]);
    }
    remap[i] = novo;
  }
  const idx = [];
  for (let i = 0; i < g.idx.length; i += 3) {
    const a = remap[g.idx[i]], b = remap[g.idx[i + 1]], c = remap[g.idx[i + 2]];
    if (a !== b && b !== c && a !== c) idx.push(a, b, c);
  }
  return {pos, nor, uv, idx};
}

function simplificar(g, cat) {
  const tris = g.idx.length / 3;
  const alvo = Math.max(24, Math.round(tris * (RAZAO[cat] ?? 0.15)));
  if (tris <= alvo) return g;
  const [novosIdx] = MeshoptSimplifier.simplify(
    new Uint32Array(g.idx), new Float32Array(g.pos), 3,
    alvo * 3, (ERRO[cat] ?? 0.012) * (cfg.erroMult ?? 1), []);
  const usados = new Map();
  const pos = [], nor = [], uv = [], idx = [];
  for (const i of novosIdx) {
    let novo = usados.get(i);
    if (novo === undefined) {
      novo = pos.length / 3;
      usados.set(i, novo);
      pos.push(g.pos[i * 3], g.pos[i * 3 + 1], g.pos[i * 3 + 2]);
      nor.push(g.nor[i * 3], g.nor[i * 3 + 1], g.nor[i * 3 + 2]);
      uv.push(g.uv[i * 2], g.uv[i * 2 + 1]);
    }
    idx.push(novo);
  }
  return {pos, nor, uv, idx};
}

// ---------------------------------------------------------- saida
const novo = new Document();
novo.getRoot().getAsset().generator = 'otimizar_carros_novos.mjs';
novo.getRoot().getAsset().extras = {
  title: cfg.titulo + ' (versao otimizada para celular)',
  author: cfg.autor,
  license: cfg.licenca,
  source: cfg.fonte,
  modifications: 'nenhuma peca removida (logos, interior, bancos, ' +
    'painel, volante e motor preservados); apenas simplificacao de ' +
    'malha, texturas redimensionadas e juncao de nos por material',
};
const buffer = novo.createBuffer();

// materiais originais com textura redimensionada (max 512)
const matOrig = new Map(doc.getRoot().listMaterials()
  .map((m) => [m.getName(), m]));
const materiais = {};
const texturasPorHash = new Map();
async function materialSaida(nome) {
  if (materiais[nome]) return materiais[nome];
  const orig = matOrig.get(nome);
  const m = novo.createMaterial(nome);
  if (orig) {
    m.setBaseColorFactor(orig.getBaseColorFactor())
      .setMetallicFactor(orig.getMetallicFactor())
      .setRoughnessFactor(orig.getRoughnessFactor())
      .setEmissiveFactor(orig.getEmissiveFactor())
      .setAlphaMode(orig.getAlphaMode())
      .setDoubleSided(orig.getDoubleSided());
    const tex = orig.getBaseColorTexture();
    if (tex && tex.getImage()) {
      // alfa so vira PNG se a textura realmente usa transparencia
      const stats = await sharp(Buffer.from(tex.getImage())).stats();
      const alfaTex = stats.channels.length > 3 &&
        stats.channels[3].min < 250;
      const alfa = orig.getAlphaMode() !== 'OPAQUE' && alfaTex;
      const cat = categoria(nome, nome);
      const tam = (cat === 'interior' || cat === 'motor' ||
        cat === 'logo') ? 256 : 384;
      let img = sharp(Buffer.from(tex.getImage()))
        .resize(tam, tam, {fit: 'inside', withoutEnlargement: true});
      img = alfa ? img.png({compressionLevel: 9, palette: true})
        : img.flatten({background: '#000000'}).jpeg({quality: 76});
      const bytes = await img.toBuffer();
      const hash = bytes.length + ':' + bytes.subarray(0, 64).toString('hex');
      if (!texturasPorHash.has(hash)) {
        texturasPorHash.set(hash, novo.createTexture(nome + '_tex')
          .setImage(bytes)
          .setMimeType(alfa ? 'image/png' : 'image/jpeg'));
      }
      m.setBaseColorTexture(texturasPorHash.get(hash));
      if (!alfa && orig.getAlphaMode() === 'BLEND' &&
          orig.getBaseColorFactor()[3] >= 0.999) m.setAlphaMode('OPAQUE');
    }
  }
  materiais[nome] = m;
  return m;
}

let trisFinal = 0;
const resumo = {};
async function primitiva(chave) {
  const g0 = grupos.get(chave);
  const soldado = soldar(g0);
  const g = simplificar(soldado, g0.cat);
  trisFinal += g.idx.length / 3;
  resumo[chave] = `${g0.cat} ${g0.idx.length / 3} -> ${g.idx.length / 3}`;
  const posAcc = novo.createAccessor().setType('VEC3')
    .setArray(new Float32Array(g.pos)).setBuffer(buffer);
  const norAcc = novo.createAccessor().setType('VEC3')
    .setArray(new Float32Array(g.nor)).setBuffer(buffer);
  const uvAcc = novo.createAccessor().setType('VEC2')
    .setArray(new Float32Array(g.uv)).setBuffer(buffer);
  const idxAcc = novo.createAccessor().setType('SCALAR')
    .setArray(g.pos.length / 3 < 65535 ? new Uint16Array(g.idx)
      : new Uint32Array(g.idx)).setBuffer(buffer);
  return novo.createPrimitive()
    .setAttribute('POSITION', posAcc)
    .setAttribute('NORMAL', norAcc)
    .setAttribute('TEXCOORD_0', uvAcc)
    .setIndices(idxAcc)
    .setMaterial(await materialSaida(g0.material));
}

const cena = novo.createScene(cfg.nome);
novo.getRoot().setDefaultScene(cena);
const raiz = novo.createNode(cfg.nome);
cena.addChild(raiz);

const carroceria = novo.createMesh('Carroceria');
for (const chave of [...grupos.keys()].filter(
    (k) => k.startsWith('carroceria:')).sort()) {
  carroceria.addPrimitive(await primitiva(chave));
}
raiz.addChild(novo.createNode('Carroceria').setMesh(carroceria));

for (const roda of ['Roda_FL', 'Roda_FR', 'Roda_RL', 'Roda_RR']) {
  const malha = novo.createMesh(roda);
  for (const chave of [...grupos.keys()].filter(
      (k) => k.startsWith(roda + ':')).sort()) {
    malha.addPrimitive(await primitiva(chave));
  }
  const no = novo.createNode(roda).setMesh(malha)
    .setTranslation(centros[roda].slice(0, 3));
  raiz.addChild(no);
}

await io.write(cfg.saida, novo);
const min = [1e9, 1e9, 1e9], max = [-1e9, -1e9, -1e9];
for (const t of triangulos) for (const v of t.tri) for (let a = 0; a < 3; a++) {
  min[a] = Math.min(min[a], v[0][a]);
  max[a] = Math.max(max[a], v[0][a]);
}
console.log(JSON.stringify({
  nome: cfg.nome, trisOriginal, trisFinal,
  bytesOriginal: fs.statSync(cfg.entrada).size,
  bytesFinal: fs.statSync(cfg.saida).size,
  bounds: {min, max, tamanho: max.map((v, a) => v - min[a])},
  centros, resumo,
}, null, 1));
