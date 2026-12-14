# Carioca_do_zero

Repositório de **downloads/atualizações** do jogo novo do Rodrigo
(cidade brasileira andável em Godot, projeto separado do Carioca RP).
É daqui que o jogo baixa as atualizações toda vez que abre.

## Como funciona a atualização automática

1. Ao abrir, o jogo baixa
   `https://raw.githubusercontent.com/Rodrigo-Progamador/Carioca_do_zero/main/manifest.json`
2. Compara o `sha256` de cada pack com o que já está no celular
   (`user://packs/`).
3. Baixa **só o que mudou**, com barra de progresso (MB + %).
4. Os packs viajam como **texto base64** (`packs/*.pck.b64`), porque
   o upload neste repositório é só de arquivos de texto. O jogo
   decodifica o base64, confere o `sha256` dos bytes do `.pck`
   decodificado e aplica com `ProjectSettings.load_resource_pack`.
5. Sem internet, o jogo abre normal com o conteúdo que já tem.

## Estrutura

- `manifest.json` — versão do conteúdo + lista de packs
  (nome, arquivo, url, tamanho e sha256 — tamanho e sha256 são do
  `.pck` **decodificado**).
- `packs/*.pck.b64` — packs do Godot em base64 (texto).
- `fonte_extras/` — código-fonte do pack `extras_cidade`
  (bandeirinhas, arco "BEM-VINDO À CIDADE", feirinha na praça,
  bancos, jardineiras e guarda-sóis — v0.7.2; hatch tunado
  dirigível perto da praça — v0.9.1, removido do mapa na
  v0.10.3; correção de animação do personagem/NPCs — v0.10.2;
  remoção de todos os carros antigos — v0.10.3).
- `fonte_extras/CREDITO_HATCH_TUNADO.txt` — crédito e licença do
  modelo do hatch tunado (ver abaixo).
- `fonte_extras/otimizar_hatch_tunado.mjs` — script que gerou a
  versão leve do modelo a partir do GLB original.

## Publicar uma atualização

1. Altere o conteúdo (ex.: `fonte_extras/extras.gd`).
2. No projeto do jogo, regenere pack + base64 + manifesto:
   `Godot --headless --path . -s res://tests/criar_pack_extras.gd`
   (sobe a `VERSAO` no script antes, se for versão nova).
3. Suba `manifest.json` e `packs/*.pck.b64` atualizados na branch
   `main`. Na próxima vez que o Rodrigo abrir o jogo, ele baixa
   sozinho e mostra "Atualizado vX".

## Hatch tunado (v0.9.1)

Carro dirigível novo perto da praça, entregue só por este
repositório (o APK v0.9 já instalado baixa e lê direto, sem
reinstalar). Modelo original "Volkswagen Golf mk1 [Tuning]", de
**Black Snow** (@BlackSnow02), via Sketchfab, licença
**CC BY 4.0** (uso comercial permitido com crédito ao autor):
https://sketchfab.com/3d-models/volkswagen-golf-mk1-tuning-191d4905f1274cee8539a39a0a672fd9

Modificações: otimização pesada para celular (249.811 → 29.603
triângulos, 14,1 MB → ~1,1 MB), remoção de motor/interior e de
todos os logos/letterings de marca visíveis. Crédito completo em
`fonte_extras/CREDITO_HATCH_TUNADO.txt` e num letreiro ao lado do
carro no jogo.

## Correção de animação (v0.10.2)

Atualização só por este repositório, sem APK novo: o pack instala
`extras/corretor_animacao.gd`, que religa a pele do personagem e
dos NPCs ao `Skeleton3D` em runtime. Isso corrige a T-pose que
apareceu no APK v0.10 (Godot 4.8 importou os GLB com
`MeshInstance3D.skeleton` vazio). Quem já está no APK v0.10.1
também pode baixar: a correção é idempotente. O conteúdo anterior
(feirinha, arco, bandeirinhas e hatch tunado) continua no pack.

## Só o carro Shift (v0.10.3)

O Rodrigo vai mandar carros novos, então esta atualização remove
**todos os carros do mapa** — a frota antiga da física v0.9 e o
hatch tunado da v0.9.1 — deixando só o hatch laranja
**SHIFT TESTE** (física Shift, APK v0.10+). O pack faz isso em
runtime ao ser aplicado (`_remover_carros_antigos` em
`fonte_extras/extras.gd`), limpando grupo `carros`, lista do jogo,
contagem e streaming, sem colisão invisível nem placa flutuante.
Em APK antigo sem Shift (v0.9/Godot 4.3), o mapa fica com zero
carros e nada quebra. Feirinha, arco, bandeirinhas e o corretor
de animação continuam. O modelo do hatch tunado saiu do pack
(pack caiu de ~1,1 MB para ~14 KB); o crédito CC BY do Black
Snow continua em `fonte_extras/CREDITO_HATCH_TUNADO.txt`.

### Como os carros novos entram depois

Carro novo entra **pelo pack**, sem APK novo: o spawn fica no fim
de `aplicar()` em `fonte_extras/extras.gd`, **depois** da remoção
dos antigos (por isso não é removido). O modelo viaja dentro do
pack (GLB lido em runtime via `GLTFDocument`, como o hatch
tunado fazia; registrar o arquivo em
`tests/criar_pack_extras.gd` do projeto), o corpo usa um script
de carro que já vai no APK, entra no grupo `carros`, em
`jogo.carros`, em `counts["carros"]` e com as malhas em
`nos_streaming`. Não reintroduzir a frota antiga.

## 3 carros novos + 1ª pessoa (v0.10.4)

Os 3 carros que o Rodrigo mandou entraram pelo pack, sem APK
novo, dirigíveis com a física Shift na avenida em frente à
praça (hatch esportivo x=13, sedan x=-13, picape x=-27; o
SHIFT TESTE continua ao sul da praça — total 4 carros).
**Nenhuma peça foi removida dos modelos**: logos/letterings,
interior, bancos, painel, volante e motor/cofre preservados;
só simplificação de malha, texturas menores e junção de nós.
Créditos completos em `fonte_extras/CREDITOS_CARROS_NOVOS.txt`:
hatch e sedan de **Ddiaz Design**, licença **CC BY-NC-SA 4.0**
(não-comercial e share-alike); picape de **KOElkast1007**,
licença **Sketchfab Standard** (restrições de redistribuição
do modelo solto). Script de otimização:
`fonte_extras/otimizar_carros_novos.mjs`.

Também entrou **câmera em 1ª pessoa no carro**: dirigindo,
botão **CAMERA** no celular (ou tecla **C/V** no PC) alterna
entre 3ª pessoa e banco do motorista, vendo
interior/painel/volante/capô; arrastar olha ao redor e ao
soltar a visão volta ao centro. Ao sair volta a câmera normal;
ao entrar de novo lembra a última câmera escolhida.
Em APK antigo sem Shift (v0.9/Godot 4.3) os carros novos não
spawnam e nada quebra; a prioridade é o APK v0.10.

## Correção rodas + 1ª pessoa (v0.10.5)

Rodrigo testou a v0.10.4 no celular (FPS 30) e achou dois
bugs: as rodas dos carros novos não giravam/viravam e a 1ª
pessoa do hatch ficava branca. Causas: o `generate_scene` do
GLB embrulha o modelo num nó raiz extra, então a busca direta
por `Roda_FL` falhava e as rodas ficavam presas na carroceria
(o nó Giro do Shift girava vazio) — agora a busca é recursiva;
e o material do interior do hatch vinha do Sketchfab com
emissão branca (1,1,1), estourando a tela — interior não emite
mais luz. Nenhuma peça removida dos carros.
