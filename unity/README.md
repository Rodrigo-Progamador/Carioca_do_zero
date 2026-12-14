# Cidade RJ — v0.8 MEGA MAPA (Unity)

APK uma vez; depois o jogo se atualiza pelo repositório:
ao abrir, ele confere `unity-conteudo/manifest.json` neste repo, compara
o sha256 de cada item com o cache do celular e baixa só o que mudou
(props/carros/prédios/NPCs com posição/rotação/altura/cor). Sem internet,
joga com o cache. Só mudança de código/engine pede APK novo.

## O que tem na v0.8
- Mega mapa: grade de ruas, centro comercial, bairro oeste, vila leste,
  praça com feirinha, praia com calçadão, morro/favela com escadaria,
  posto, quadra, igreja, escola, delegacia com viaturas.
- Modelos Sketchfab CC BY (créditos em CREDITOS.md): casas brasileiras,
  sobrado, favela, prédio, padaria, Gol GT/quadrado, Uno, Kombi, Chevette,
  Celta, viatura, ponto de ônibus, banco, lixeira, policial, NPCs animados.
- Correções: placa LOMBADA legível com poste, NPC em escala humana,
  orelhão em escala certa, carros coloridos, HUD redondo menor, FPS 60.
- Conta Supabase: criar conta/entrar/sem conta; personagem (nome, posição,
  dinheiro) salvo em cidade_personagens com RLS.
- Fonte dos scripts em `unity/`; conteúdo atualizável em `unity-conteudo/`.
