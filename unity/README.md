# Cidade RJ — fonte Unity (jogo novo de cidade, separado do Carioca RP)

Scripts do jogo Unity 6.7 LTS (cena montada em código: avenida/comércios
com placas PT, praça com feirinha e bandeirinhas, morro/favela com
escadarias, praia/mar, carros estacionados com placa Mercosul, NPCs cria
via glTFast 6.22.0, CONFIG salva, tela inicial com status da API).
O projeto Unity completo fica local; o APK de teste é gerado dele.

## v0.5 — correção "carro some no final"
Na v0.4 a avenida acabava em z=±120 sem limite físico e o `Update()`
teleportava o carro pro spawn ao passar de |z|>118 ou cair — encostar no
final fazia o carro sumir. Correção: cidade maior (avenida de 300m),
paredes invisíveis nas 4 bordas + barreiras visíveis nos fins da avenida,
respawn no último ponto seguro (não no spawn), desvirar automático/botão
e far/fog conforme a distância de render da CONFIG. Teste automatizado
`Inspecionar.TesteBorda` dirige em física simulada contra as bordas.

## Correções anteriores
- v0.4: materiais reais em Resources (shader Standard via `Shader.Find`
  sozinho é removido do build e vira magenta); câmera SolidColor.
- v0.3: shader "Standard" (projeto sem URP); `/versao` tenta por até 75s
  (Render free dorme) sem travar o JOGAR.
