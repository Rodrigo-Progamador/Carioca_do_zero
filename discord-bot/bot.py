"""Carioca RP Bot — bot oficial do servidor Discord Carioca RP | Jogo RJ.

Funções:
- Boas-vindas automáticas + cargo 🎮 Jogador para quem entra
- /redes, /regras, /download, /ping, /servidor
- /anuncio e /devlog (só Fundador/Staff) postando nos canais oficiais
- Sugestões: mensagens em #sugestoes ganham 👍/👎 automáticos
- Anti-spam simples: apaga convites de outros servidores de quem não é Staff

O token vem da variável de ambiente DISCORD_TOKEN (nunca no código).
"""
import os
import re
import threading
from http.server import BaseHTTPRequestHandler, HTTPServer

import discord
from discord import app_commands
from discord.ext import commands

TOKEN = os.environ["DISCORD_TOKEN"]
PORT = int(os.environ.get("PORT", "10000"))

COR = 0x2EE6A8  # verde-água da logo
INSTAGRAM = "https://www.instagram.com/carioca.rp.gg"
YOUTUBE = "https://www.youtube.com/@CariocaRPofc"
TIKTOK = "https://www.tiktok.com/@carioca_rp_gg"

intents = discord.Intents.default()
intents.members = True
intents.message_content = True

bot = commands.Bot(command_prefix="!", intents=intents)


def canal_por_nome(guild: discord.Guild, *trechos: str):
    for canal in guild.text_channels:
        nome = canal.name.lower()
        if any(t in nome for t in trechos):
            return canal
    return None


def eh_staff(member: discord.Member) -> bool:
    nomes = " ".join(c.name.lower() for c in member.roles)
    return (
        any(t in nomes for t in ("fundador", "ғᴜɴᴅᴀᴅᴏʀ", "staff", "sᴛᴀғғ"))
        or member.guild_permissions.administrator
        or member.guild.owner_id == member.id
    )


@bot.event
async def on_ready():
    await bot.tree.sync()
    await bot.change_presence(activity=discord.Game("Carioca RP 🏙️ em desenvolvimento"))
    print(f"Bot online: {bot.user} em {len(bot.guilds)} servidor(es)")
    for guild in bot.guilds:
        try:
            feitos = await montar_servidor(guild)
            if feitos:
                print(f"Setup em {guild.name}: {feitos}")
        except Exception as exc:  # sem permissão etc. — /setup manual continua valendo
            print(f"Setup automático falhou em {guild.name}: {exc}")


@bot.event
async def on_member_join(member: discord.Member):
    guild = member.guild
    cargo = discord.utils.find(lambda c: "jogador" in c.name.lower(), guild.roles)
    if cargo:
        try:
            await member.add_roles(cargo, reason="Boas-vindas Carioca RP")
        except discord.Forbidden:
            pass
    canal = canal_por_nome(guild, "boas-vindas", "boas_vindas")
    if canal:
        embed = discord.Embed(
            title="🏙️ Bem-vindo ao Carioca RP!",
            description=(
                f"Fala, {member.mention}! Você chegou no servidor oficial do **Carioca RP** — "
                "mundo aberto estilo RJ, com favela, praia, carros e vida real. 🚧 Em desenvolvimento para Android & PC.\n\n"
                "📌 Dá uma olhada nas **regras**\n"
                "📢 Fica de olho nos **anúncios** e **devlogs**\n"
                "💡 Tem ideia pro jogo? Manda em **sugestões**\n"
                "📱 Segue a gente: `/redes`"
            ),
            color=COR,
        )
        embed.set_thumbnail(url=member.display_avatar.url)
        await canal.send(embed=embed)


@bot.event
async def on_message(message: discord.Message):
    if message.author.bot or not message.guild:
        return
    nome = message.channel.name.lower() if hasattr(message.channel, "name") else ""
    if "sugest" in nome:
        for emoji in ("👍", "👎"):
            try:
                await message.add_reaction(emoji)
            except discord.HTTPException:
                pass
    if re.search(r"(discord\.gg|discord\.com/invite)/", message.content) and not eh_staff(message.author):
        try:
            await message.delete()
            await message.channel.send(
                f"{message.author.mention} convite de outro servidor aqui não, fechou? 🚫",
                delete_after=8,
            )
        except discord.Forbidden:
            pass
    await bot.process_commands(message)


@bot.tree.command(name="redes", description="Redes sociais oficiais do Carioca RP")
async def redes(interaction: discord.Interaction):
    embed = discord.Embed(title="📱 Carioca RP nas redes", color=COR)
    embed.add_field(name="Instagram", value=f"[@carioca.rp.gg]({INSTAGRAM})", inline=False)
    embed.add_field(name="YouTube", value=f"[@CariocaRPofc]({YOUTUBE})", inline=False)
    embed.add_field(name="TikTok", value=f"[@carioca_rp_gg]({TIKTOK})", inline=False)
    await interaction.response.send_message(embed=embed)


@bot.tree.command(name="regras", description="Regras do servidor")
async def regras(interaction: discord.Interaction):
    embed = discord.Embed(
        title="📜 Regras do Carioca RP",
        description=(
            "1. Respeito sempre — sem xingamento, preconceito ou briga.\n"
            "2. Sem spam, flood ou divulgação sem permissão da Staff.\n"
            "3. Nada de cheats, hacks ou conteúdo ilegal.\n"
            "4. Use cada canal pro seu assunto.\n"
            "5. Problema com alguém? Chama a Staff no suporte, não resolve no grito."
        ),
        color=COR,
    )
    await interaction.response.send_message(embed=embed)


@bot.tree.command(name="download", description="Quando o jogo vai sair?")
async def download(interaction: discord.Interaction):
    await interaction.response.send_message(
        "🚧 O **Carioca RP** ainda está em desenvolvimento (Android & PC) e não tem data de lançamento. "
        "Assim que sair teste ou download oficial, a gente anuncia aqui no servidor e nas redes — usa `/redes` pra acompanhar. 👀"
    )


@bot.tree.command(name="ping", description="Testa se o bot está vivo")
async def ping(interaction: discord.Interaction):
    await interaction.response.send_message(f"🏓 Pong! `{round(bot.latency * 1000)}ms`")


@bot.tree.command(name="servidor", description="Informações do servidor")
async def servidor(interaction: discord.Interaction):
    guild = interaction.guild
    embed = discord.Embed(title=f"🏙️ {guild.name}", color=COR)
    embed.add_field(name="Membros", value=str(guild.member_count))
    embed.add_field(name="Dono", value=guild.owner.mention if guild.owner else "—")
    embed.add_field(name="Jogo", value="Carioca RP — mundo aberto RJ 🚧 Android & PC", inline=False)
    if guild.icon:
        embed.set_thumbnail(url=guild.icon.url)
    await interaction.response.send_message(embed=embed)


async def _postar_oficial(interaction: discord.Interaction, trechos, titulo: str, texto: str):
    if not eh_staff(interaction.user):
        await interaction.response.send_message("🚫 Só Fundador/Staff pode usar esse comando.", ephemeral=True)
        return
    canal = canal_por_nome(interaction.guild, *trechos)
    if not canal:
        await interaction.response.send_message("Não achei o canal oficial pra postar. 😕", ephemeral=True)
        return
    embed = discord.Embed(title=titulo, description=texto, color=COR)
    embed.set_footer(text="Carioca RP | Jogo RJ")
    await canal.send(embed=embed)
    await interaction.response.send_message(f"✅ Postado em {canal.mention}", ephemeral=True)


@bot.tree.command(name="anuncio", description="(Staff) Posta um anúncio oficial")
@app_commands.describe(texto="Texto do anúncio")
async def anuncio(interaction: discord.Interaction, texto: str):
    await _postar_oficial(interaction, ("anuncio", "anúncio"), "📢 Anúncio oficial", texto)


@bot.tree.command(name="devlog", description="(Staff) Posta um devlog do jogo")
@app_commands.describe(texto="Texto do devlog")
async def devlog(interaction: discord.Interaction, texto: str):
    await _postar_oficial(interaction, ("devlog",), "🛠️ Devlog — bastidores do Carioca RP", texto)


class Health(BaseHTTPRequestHandler):
    def do_GET(self):
        self.send_response(200)
        self.end_headers()
        self.wfile.write(b"Carioca RP Bot online")

    def log_message(self, *args):
        pass


def health_server():
    HTTPServer(("0.0.0.0", PORT), Health).serve_forever()


if __name__ == "__main__":
    threading.Thread(target=health_server, daemon=True).start()
    bot.run(TOKEN)


# ---------- Estrutura bonitinha do servidor (letrinhas diferenciadas) ----------
ESTRUTURA = [
    ("╭─・📌・ɪɴɪ́ᴄɪᴏ", [
        ("texto", "👋・ʙᴏᴀs-ᴠɪɴᴅᴀs", "🏙️ Bem-vindo ao Carioca RP!"),
        ("texto", "📜・ʀᴇɢʀᴀs", "📜 Regras do servidor — lê antes de resenhar"),
        ("texto", "📢・ᴀɴᴜ́ɴᴄɪᴏs", "📢 Novidades oficiais do Carioca RP"),
    ]),
    ("╭─・🎮・ᴄᴀʀɪᴏᴄᴀ-ʀᴘ", [
        ("texto", "🛠️・ᴅᴇᴠʟᴏɢs", "🛠️ Bastidores do desenvolvimento do jogo"),
        ("texto", "💬・ɢᴇʀᴀʟ", "💬 Resenha da comunidade"),
        ("texto", "🎬・ᴄʟɪᴘᴇs", "🎬 Clipes e destaques da galera"),
        ("texto", "💡・sᴜɢᴇsᴛᴏ̃ᴇs", "💡 Sua ideia pode entrar no jogo — vota com 👍/👎"),
    ]),
    ("╭─・🆘・sᴜᴘᴏʀᴛᴇ", [
        ("texto", "🎫・sᴜᴘᴏʀᴛᴇ", "🎫 Precisa de ajuda? Chama a Staff aqui"),
    ]),
    ("╭─・🔊・ᴠᴏᴢ", [
        ("voz", "🏖️・ᴘʀᴀɪᴀ", None),
        ("voz", "🏙️・ᴘʀᴀᴄ̧ᴀ", None),
        ("voz", "🌆・ғᴀᴠᴇʟᴀ", None),
    ]),
]

CARGOS = [
    ("👑・ғᴜɴᴅᴀᴅᴏʀ", 0xF5B301),
    ("💻・ᴘʀᴏɢʀᴀᴍᴀᴅᴏʀ", 0x2EE6A8),
    ("🛡️・sᴛᴀғғ", 0x3B82F6),
    ("🧪・ᴛᴇsᴛᴇʀ", 0xA855F7),
    ("🎮・ᴊᴏɢᴀᴅᴏʀ", 0x22C55E),
]


async def montar_servidor(guild: discord.Guild) -> list[str]:
    """Cria categorias/canais/cargos bonitinhos. Idempotente: não duplica o que já existe."""
    feitos = []
    existentes = {c.name for c in guild.channels}
    for nome_cat, canais in ESTRUTURA:
        categoria = discord.utils.get(guild.categories, name=nome_cat)
        if categoria is None:
            categoria = await guild.create_category(nome_cat, reason="Setup Carioca RP Bot")
            feitos.append(f"categoria {nome_cat}")
        for tipo, nome, topico in canais:
            if nome in existentes:
                continue
            if tipo == "voz":
                await guild.create_voice_channel(nome, category=categoria, reason="Setup Carioca RP Bot")
            else:
                await guild.create_text_channel(nome, category=categoria, topic=topico, reason="Setup Carioca RP Bot")
            feitos.append(nome)
    nomes_cargos = {c.name for c in guild.roles}
    for nome, cor in CARGOS:
        if nome not in nomes_cargos:
            await guild.create_role(name=nome, color=discord.Color(cor), hoist=True, reason="Setup Carioca RP Bot")
            feitos.append(f"cargo {nome}")
    return feitos


@bot.tree.command(name="setup", description="(Staff) O bot cria os canais e cargos bonitinhos do servidor")
async def setup(interaction: discord.Interaction):
    if not eh_staff(interaction.user):
        await interaction.response.send_message("🚫 Só Fundador/Staff pode usar o /setup.", ephemeral=True)
        return
    await interaction.response.defer(ephemeral=True)
    try:
        feitos = await montar_servidor(interaction.guild)
    except discord.Forbidden:
        await interaction.followup.send(
            "😕 Não tenho permissão pra criar canais/cargos. Me dá **Gerenciar Canais** e **Gerenciar Cargos** e tenta de novo.",
            ephemeral=True,
        )
        return
    if feitos:
        await interaction.followup.send("✅ Servidor montado! Criei:\n" + "\n".join(f"• {f}" for f in feitos), ephemeral=True)
    else:
        await interaction.followup.send("✅ Já estava tudo montado, nada pra criar.", ephemeral=True)


@bot.event
async def on_guild_join(guild: discord.Guild):
    try:
        await montar_servidor(guild)
    except discord.Forbidden:
        pass
