# Conteúdo atualizável do jogo Unity (sem APK novo)

O jogo confere `manifest.json` nesta pasta ao abrir, baixa GLBs novos/alterados
(sha256), guarda em cache e coloca na cidade via glTFast.

## Publicar um update
1. Coloque o GLB aqui como `<nome>.glb.b64` (base64 do arquivo) ou `.glb` binário.
2. Adicione/edite o item no `manifest.json`: nome, arquivo, sha256 do GLB
   decodificado, pos [x,y,z], rotY, altura alvo (m).
3. Suba a `versao` e faça commit na main. Pronto: quem abrir o jogo baixa e vê.

APK novo só para sistema/engine/permissão.
