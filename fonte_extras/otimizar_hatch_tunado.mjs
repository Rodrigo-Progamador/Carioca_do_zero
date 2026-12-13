// Otimiza o hatch tunado (modelo CC BY 4.0 de Black Snow, via
// Sketchfab) para o celular: remove motor, interior detalhado,
// pedais/cambio/bancos/painel, escapamento/subframe, microdetalhes
// invisiveis e TODOS os logos/letterings de marca; funde a
// carroceria por material, mantem cada roda separada (pivo no eixo,
// para girar/virar no sistema de carro v0.9) e simplifica a malha
// com meshoptimizer. Sem texturas: materiais PBR por cor.
//
// Uso (precisa de @gltf-transform/core + meshoptimizer instalados):
//   node otimizar_hatch_tunado.mjs <original.glb> <saida.glb>
//
// Credito obrigatorio (CC BY 4.0): ver CREDITO_HATCH_TUNADO.txt.

import {Document, NodeIO} from '@gltf-transform/core';
import {MeshoptSimplifier} from 'meshoptimizer';

const [entrada, saida] = process.argv.slice(2);
if (!entrada || !saida) {
  console.error('uso: node otimizar_hatch_tunado.mjs <original.glb> <saida.glb>');
  process.exit(1);
}
await MeshoptSimplifier.ready;

const io = new NodeIO();
const doc = await io.read(entrada);

// Centros exatos das rodas no modelo original (frente = +Z).
const CENTROS = {
  Roda_FL: [-0.6981405483601861, 0.2991694955713413, 1.2577662377558738],
  Roda_FR: [0.719602187284778, 0.2991694955713413, 1.2577660851679866],
  Roda_RL: [-0.6981405483601861, 0.2991694955713413, -1.2521505457427224],
  Roda_RR: [0.719602187284778, 0.2991694955713413, -1.2521505457427224],
};

// Decide o que fica e em qual material fundido entra.
// Retorna null para descartar (interior, motor, logos, etc.).
function categoria(nome, material) {
  if (/hrelogo|volks_lettering|gti_badge|_logo_/.test(nome)) return null;
  if (/3_Wheel|Disk_20/.test(nome)) {
    if (/Scene_-_Root|amdb11_misc\.002/.test(nome)) return 'pneu';
    if (/hre_p45sc|misc_chrome|amdb11_brake/.test(nome)) return 'roda';
    if (/caliper/.test(nome)) return 'pinca';
    return null;
  }
  const manter =
    /spoiler|antistat|arka|arki|bumpersignal|headlightglass|tailgateglass|doorglass|wipers|fender_[LR]_Golf1|headlightframe|sideglass|tailgate_Golf1_0|tailgate_etk800|windshield|guba_black|fascia|mudflap/.test(nome) ||
    (/molding/.test(nome) && !/_chrome/.test(nome)) ||
    /door_[LR]_(Golf1_0|etk800_0)/.test(nome) ||
    /mirror_[LR]_/.test(nome) ||
    /body_(Golf1kuzov|Golf1_0|etk800_0)/.test(nome) ||
    (/taillightframe/.test(nome) &&
      /(signallightl|_glass_0|etk800|lightglass_0)/.test(nome)) ||
    /door_R\.00[12]_etk800/.test(nome) ||
    /bumper_[FR]_colored_(Golf1\.001|signallight)/.test(nome) ||
    /hood_Golf1_0/.test(nome);
  if (!manter) return null;
  if (material === 'Golf1') return 'pintura';
  if (material === 'Golf1_glass' || material === 'Golf1lightglass3') return 'vidro';
  if (material === 'Golf1headlight') return 'farol';
  if (['Golf1signallightl', 'Golf1_katafoti', 'Golf1lightglass'].includes(material)) return 'lanterna';
  if (material === 'Golf1lightglass2') return 'sinal';
  if (material === 'mirror') return 'cromado';
  if (material === 'glass') return 'branco';
  if (material === 'Golf1.001') return 'plastico';
  return 'preto';
}

function rodaDoNo(no) {
  const [x, , z] = no.getWorldTranslation();
  return `Roda_${z > 0 ? 'F' : 'R'}${x < 0 ? 'L' : 'R'}`;
}

// Aplica a matriz mundial (column-major) a posicao/normal.
function transformar(m, p, normal) {
  if (normal) {
    // inversa-transposta simplificada: as matrizes do modelo sao
    // rotacao + escala uniforme, entao basta rotacionar e normalizar.
    const x = m[0] * p[0] + m[4] * p[1] + m[8] * p[2];
    const y = m[1] * p[0] + m[5] * p[1] + m[9] * p[2];
    const z = m[2] * p[0] + m[6] * p[1] + m[10] * p[2];
    const len = Math.hypot(x, y, z) || 1;
    return [x / len, y / len, z / len];
  }
  return [
    m[0] * p[0] + m[4] * p[1] + m[8] * p[2] + m[12],
    m[1] * p[0] + m[5] * p[1] + m[9] * p[2] + m[13],
    m[2] * p[0] + m[6] * p[1] + m[10] * p[2] + m[14],
  ];
}

// grupos: chave -> {posicoes: [], normais: [], indices: []}
const grupos = new Map();
function grupo(chave) {
  if (!grupos.has(chave)) grupos.set(chave, {pos: [], nor: [], idx: []});
  return grupos.get(chave);
}

let trisOriginal = 0;
for (const no of doc.getRoot().listNodes()) {
  const mesh = no.getMesh();
  if (!mesh) continue;
  const nome = no.getName();
  const matriz = no.getWorldMatrix();
  const ehRoda = /3_Wheel|Disk_20/.test(nome);
  const roda = ehRoda ? rodaDoNo(no) : null;
  const centro = roda ? CENTROS[roda] : [0, 0, 0];
  for (const prim of mesh.listPrimitives()) {
    const posAcc = prim.getAttribute('POSITION');
    const norAcc = prim.getAttribute('NORMAL');
    const idxAcc = prim.getIndices();
    const n = posAcc.getCount();
    const indices = idxAcc
      ? Array.from(idxAcc.getArray())
      : Array.from({length: n}, (_, i) => i);
    trisOriginal += indices.length / 3;
    const cat = categoria(nome, prim.getMaterial()?.getName() || '');
    if (!cat) continue;
    const g = grupo(ehRoda ? `${roda}:${cat}` : `carroceria:${cat}`);
    const base = g.pos.length / 3;
    const pos = posAcc.getArray();
    const nor = norAcc ? norAcc.getArray() : null;
    for (let i = 0; i < n; i++) {
      const p = transformar(matriz,
        [pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]], false);
      g.pos.push(p[0] - centro[0], p[1] - centro[1], p[2] - centro[2]);
      const nv = nor
        ? transformar(matriz, [nor[i * 3], nor[i * 3 + 1], nor[i * 3 + 2]], true)
        : [0, 1, 0];
      g.nor.push(nv[0], nv[1], nv[2]);
    }
    for (const i of indices) g.idx.push(base + i);
  }
}

// Solda vertices coincidentes (posicao+normal) para o simplificador
// enxergar a topologia de verdade.
function soldar(g) {
  const mapa = new Map();
  const pos = [], nor = [], remap = new Uint32Array(g.pos.length / 3);
  for (let i = 0; i < g.pos.length / 3; i++) {
    const chave = [
      Math.round(g.pos[i * 3] * 4000), Math.round(g.pos[i * 3 + 1] * 4000),
      Math.round(g.pos[i * 3 + 2] * 4000),
      Math.round(g.nor[i * 3] * 200), Math.round(g.nor[i * 3 + 1] * 200),
      Math.round(g.nor[i * 3 + 2] * 200),
    ].join(',');
    let novo = mapa.get(chave);
    if (novo === undefined) {
      novo = pos.length / 3;
      mapa.set(chave, novo);
      pos.push(g.pos[i * 3], g.pos[i * 3 + 1], g.pos[i * 3 + 2]);
      nor.push(g.nor[i * 3], g.nor[i * 3 + 1], g.nor[i * 3 + 2]);
    }
    remap[i] = novo;
  }
  const idx = [];
  for (let i = 0; i < g.idx.length; i += 3) {
    const a = remap[g.idx[i]], b = remap[g.idx[i + 1]], c = remap[g.idx[i + 2]];
    if (a !== b && b !== c && a !== c) idx.push(a, b, c);
  }
  return {pos, nor, idx};
}

// Alvos de triangulos por categoria (corpo / por roda).
const ALVOS = {
  pintura: 5600, preto: 3300, plastico: 2100, lanterna: 700,
  vidro: 368, sinal: 304, farol: 140, cromado: 44, branco: 14,
  pneu: 1500, roda: 1200, pinca: 300,
};

function simplificar(g, alvoTris, erro) {
  const tris = g.idx.length / 3;
  if (tris <= alvoTris) return g;
  const [novosIdx] = MeshoptSimplifier.simplify(
    new Uint32Array(g.idx), new Float32Array(g.pos), 3,
    alvoTris * 3, erro, []);
  // compacta vertices nao usados
  const usados = new Map();
  const pos = [], nor = [], idx = [];
  for (const i of novosIdx) {
    let novo = usados.get(i);
    if (novo === undefined) {
      novo = pos.length / 3;
      usados.set(i, novo);
      pos.push(g.pos[i * 3], g.pos[i * 3 + 1], g.pos[i * 3 + 2]);
      nor.push(g.nor[i * 3], g.nor[i * 3 + 1], g.nor[i * 3 + 2]);
    }
    idx.push(novo);
  }
  return {pos, nor, idx};
}

// ---------------------------------------------------------- saida
const novo = new Document();
novo.getRoot().getAsset().generator = 'otimizar_hatch_tunado.mjs';
novo.getRoot().getAsset().extras = {
  title: 'Hatch tunado (versao otimizada para celular)',
  author: 'Black Snow (https://sketchfab.com/BlackSnow02)',
  license: 'CC-BY-4.0 (http://creativecommons.org/licenses/by/4.0/)',
  source: 'https://sketchfab.com/3d-models/volkswagen-golf-mk1-tuning-191d4905f1274cee8539a39a0a672fd9',
  modifications: 'otimizacao pesada, remocao de interior/motor e de logos de marca',
};
const buffer = novo.createBuffer();

const MATERIAIS = {
  pintura: {cor: [0.5, 0.012, 0.018, 1], metal: 0.55, asp: 0.32},
  preto: {cor: [0.012, 0.012, 0.014, 1], metal: 0.2, asp: 0.6},
  plastico: {cor: [0.03, 0.03, 0.035, 1], metal: 0.1, asp: 0.55},
  vidro: {cor: [0.008, 0.02, 0.035, 1], metal: 0.9, asp: 0.08},
  farol: {cor: [1, 0.95, 0.8, 1], metal: 0.1, asp: 0.15, emissao: [0.85, 0.75, 0.5]},
  lanterna: {cor: [0.45, 0.01, 0.02, 1], metal: 0.1, asp: 0.25, emissao: [0.65, 0.02, 0.03]},
  sinal: {cor: [0.6, 0.18, 0.01, 1], metal: 0.1, asp: 0.25, emissao: [0.75, 0.22, 0.02]},
  cromado: {cor: [0.7, 0.75, 0.8, 1], metal: 1.0, asp: 0.15},
  branco: {cor: [0.9, 0.9, 0.9, 1], metal: 0.1, asp: 0.3},
  pneu: {cor: [0.008, 0.008, 0.009, 1], metal: 0.0, asp: 0.95},
  roda: {cor: [0.28, 0.3, 0.33, 1], metal: 0.95, asp: 0.3},
  pinca: {cor: [0.9, 0.3, 0.0, 1], metal: 0.2, asp: 0.4},
};
const materiais = {};
for (const [nome, def] of Object.entries(MATERIAIS)) {
  const m = novo.createMaterial(nome)
    .setBaseColorFactor(def.cor)
    .setMetallicFactor(def.metal)
    .setRoughnessFactor(def.asp);
  if (def.emissao) m.setEmissiveFactor(def.emissao);
  materiais[nome] = m;
}

let trisFinal = 0;
const resumo = {};
function primitiva(chave) {
  const cat = chave.split(':')[1];
  const g0 = soldar(grupos.get(chave));
  const erro = {pneu: 0.014, roda: 0.03, pinca: 0.04}[cat] ?? 0.006;
  const g = simplificar(g0, ALVOS[cat] ?? 100000, erro);
  trisFinal += g.idx.length / 3;
  resumo[chave] = `${g0.idx.length / 3} -> ${g.idx.length / 3}`;
  const posAcc = novo.createAccessor().setType('VEC3')
    .setArray(new Float32Array(g.pos)).setBuffer(buffer);
  const norAcc = novo.createAccessor().setType('VEC3')
    .setArray(new Float32Array(g.nor)).setBuffer(buffer);
  const idxAcc = novo.createAccessor().setType('SCALAR')
    .setArray(new Uint32Array(g.idx)).setBuffer(buffer);
  return novo.createPrimitive()
    .setAttribute('POSITION', posAcc)
    .setAttribute('NORMAL', norAcc)
    .setIndices(idxAcc)
    .setMaterial(materiais[cat]);
}

const cena = novo.createScene('HatchTunado');
novo.getRoot().setDefaultScene(cena);
const raiz = novo.createNode('HatchTunado');
cena.addChild(raiz);

const carroceria = novo.createMesh('Carroceria');
for (const cat of ['pintura', 'preto', 'plastico', 'vidro', 'farol',
    'lanterna', 'sinal', 'cromado', 'branco']) {
  if (grupos.has(`carroceria:${cat}`)) {
    carroceria.addPrimitive(primitiva(`carroceria:${cat}`));
  }
}
raiz.addChild(novo.createNode('Carroceria').setMesh(carroceria));

for (const roda of Object.keys(CENTROS)) {
  const mesh = novo.createMesh(roda);
  for (const cat of ['pneu', 'roda', 'pinca']) {
    mesh.addPrimitive(primitiva(`${roda}:${cat}`));
  }
  raiz.addChild(novo.createNode(roda)
    .setTranslation(CENTROS[roda]).setMesh(mesh));
}

await io.write(saida, novo);
console.log(`original: ${trisOriginal} triangulos`);
console.log(resumo);
console.log(`otimizado: ${trisFinal} triangulos -> ${saida}`);
