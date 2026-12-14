# Carioca RP Bot

Bot oficial do servidor Discord **Carioca RP | Jogo RJ**.

## Funções
- Boas-vindas automáticas + cargo 🎮 Jogador
- `/redes` `/regras` `/download` `/ping` `/servidor`
- `/anuncio` e `/devlog` (só Fundador/Staff)
- 👍/👎 automáticos em #sugestoes
- Anti-convite de outros servidores

## Rodar
1. `pip install -r requirements.txt`
2. Defina a variável de ambiente `DISCORD_TOKEN` (token do bot no Discord Developer Portal — nunca coloque no código nem no GitHub).
3. `python bot.py`

No Render (Web Service grátis): Build `pip install -r requirements.txt`, Start `python bot.py`, variável `DISCORD_TOKEN` nas Environment Variables. O bot abre uma página de health na porta `PORT` para o Render manter o serviço.
