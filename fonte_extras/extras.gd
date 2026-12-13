extends RefCounted
## Conteudo extra baixavel (pack extras_cidade.pck.b64, base64,
## do repositorio Carioca_do_zero). NAO vai dentro do APK: o jogo baixa este
## pack na abertura e so entao este arquivo existe em
## res://extras/extras.gd. Sem o pack, a cidade roda normal, so sem
## estes enfeites.
##
## aplicar(jogo) e chamado pelo main.gd antes de fechar os
## MultiMeshes, entao pode usar os coletores do jogo (tex_box,
## tex_cyl, make_tree, kit_place...). Retorna quantos itens colocou.

const CORES := ["#e63946", "#f4d35e", "#2a9d8f", "#457b9d", "#ef476f",
	"#06d6a0", "#ff9770", "#c77dff"]


static func aplicar(jogo: Node) -> int:
	var total := 0
	# -------------------------------------------------- v0.10.2 (repo)
	# Correcao de animacao via pack: no Godot 4.8 a pele do
	# personagem/NPCs desgrudou do esqueleto (T-pose). Instala o
	# corretor ANTES do spawn (main chama extras antes de
	# _spawn_player/_spawn_npcs); ele religa malha->Skeleton3D
	# em quem ja existe e em quem nascer depois (node_added).
	if jogo.get_node_or_null("CorretorAnimacaoPack") == null:
		var caminho_corretor := "res://extras/corretor_animacao.gd"
		if not ResourceLoader.exists(caminho_corretor):
			# teste local fora do pack
			caminho_corretor = "res://repo-packs/fonte_extras/corretor_animacao.gd"
		if ResourceLoader.exists(caminho_corretor):
			var corretor := Node.new()
			corretor.name = "CorretorAnimacaoPack"
			corretor.set_script(load(caminho_corretor))
			jogo.add_child(corretor)
			total += 1
	# bandeirinhas de festa atravessando a avenida
	var x := -81.0
	var fileira := 0
	while x <= 81.0:
		var z0 := -8.2
		var z1 := 8.2
		var anterior := Vector3(x, 6.4, z0)
		for i in range(1, 15):
			var t := float(i) / 14.0
			var p := Vector3(x, 6.4 - sin(t * PI) * 0.9, lerpf(z0, z1, t))
			# fio
			var meio := (anterior + p) * 0.5
			var comp := anterior.distance_to(p)
			jogo.call("tex_box", "tecido", meio, Vector3(0.035, 0.035, comp),
				Color(0.15, 0.15, 0.16),
				Vector3(atan2(anterior.y - p.y, p.z - anterior.z), 0, 0))
			# bandeirinha colorida pendurada
			if i % 1 == 0:
				var cor := Color.html(CORES[(i + fileira * 3) % CORES.size()])
				jogo.call("tex_box", "tecido", p + Vector3(0, -0.34, 0),
					Vector3(0.55, 0.68, 0.04), cor,
					Vector3(0, 0, sin(float(i) * 1.7) * 0.08))
				total += 1
			anterior = p
		x += 18.0
		fileira += 1
	# bancos e ipe extra na praca + guarda-sois a mais na praia
	for ox in [-6.5, 6.5]:
		jogo.call("tex_box", "madeira", Vector3(ox, 0.75, 18.0),
			Vector3(2.4, 0.18, 0.75), Color("#c99a68"))
		jogo.call("tex_box", "metal", Vector3(ox, 0.45, 18.0),
			Vector3(2.2, 0.45, 0.6), Color("#7a7f87"))
		total += 1
	jogo.call("make_tree", Vector3(-11.5, 0.3, 29.5), 1.15, false)
	jogo.call("make_tree", Vector3(11.5, 0.3, 6.5), 1.15, false)
	total += 2
	var ux := -80.0
	while ux <= 80.0:
		jogo.call("kit_place", "mobiliario/guarda_sol_b",
			Vector3(ux, 0.08, 103.5), 0.0, 0.0, false, 5.5)
		ux += 20.0
		total += 1

	# -------------------------------------------------- v0.7.2 (repo)
	# Arco de boas-vindas na entrada norte da praca (spawn em
	# (0, 26) olhando pra avenida: o arco fica bem na frente).
	for sx in [-3.4, 3.4]:
		jogo.call("tex_box", "concreto", Vector3(sx, 2.7, 7.5),
			Vector3(0.85, 5.4, 0.85), Color("#f2e3c6"))
		jogo.call("tex_box", "tecido", Vector3(sx, 5.15, 7.5),
			Vector3(1.05, 0.5, 1.05),
			Color.html(CORES[0] if sx < 0.0 else CORES[2]))
		jogo.call("collide", Vector3(sx, 2.7, 7.5), Vector3(0.95, 5.4, 0.95))
	jogo.call("tex_box", "madeira", Vector3(0, 5.55, 7.5),
		Vector3(8.2, 0.45, 0.6), Color("#8a5a33"))
	jogo.call("tex_box", "tecido", Vector3(0, 4.55, 7.5),
		Vector3(7.6, 1.55, 0.22), Color("#c1121f"))
	total += 1
	# letreiro do arco (Label3D entra no streaming do jogo)
	var letreiro := Label3D.new()
	letreiro.text = "BEM-VINDO À CIDADE"
	letreiro.font_size = 160
	letreiro.pixel_size = 0.0033
	letreiro.modulate = Color("#fff6d8")
	letreiro.outline_size = 18
	letreiro.outline_modulate = Color("#063d2e")
	letreiro.position = Vector3(0, 4.78, 7.68)
	letreiro.visibility_range_end = 150.0
	letreiro.visibility_range_end_margin = 14.0
	jogo.add_child(letreiro)
	(jogo.get("nos_streaming") as Array).append(letreiro)
	var sub := Label3D.new()
	sub.text = "atualização v0.10.2 • animação corrigida"
	sub.font_size = 72
	sub.pixel_size = 0.0033
	sub.modulate = Color("#ffe9a8")
	sub.outline_size = 12
	sub.outline_modulate = Color("#063d2e")
	sub.position = Vector3(0, 4.08, 7.68)
	sub.visibility_range_end = 150.0
	sub.visibility_range_end_margin = 14.0
	jogo.add_child(sub)
	(jogo.get("nos_streaming") as Array).append(sub)
	total += 2

	# Feirinha na praca: 6 barracas com toldo listrado nas laterais,
	# balcao de madeira, caixas e frutas coloridas.
	var toldos := [["#e63946", "#f1faee"], ["#2a9d8f", "#f1faee"],
		["#f4a261", "#f1faee"], ["#457b9d", "#f1faee"],
		["#ef476f", "#f1faee"], ["#06d6a0", "#f1faee"]]
	var frutas := ["#ff8500", "#ffd60a", "#d90429", "#70e000",
		"#9d4edd", "#ff5d8f"]
	var barraca := 0
	for lado in [-1.0, 1.0]:
		for bz in [12.5, 18.0, 23.5]:
			var cx: float = lado * 9.3
			# balcao + frente colorida
			jogo.call("tex_box", "madeira", Vector3(cx, 0.75, bz),
				Vector3(1.7, 1.15, 3.6), Color("#b07a45"))
			jogo.call("tex_box", "tecido",
				Vector3(cx - lado * 0.88, 0.72, bz),
				Vector3(0.08, 1.05, 3.6),
				Color.html(toldos[barraca][0]))
			jogo.call("collide", Vector3(cx, 0.8, bz),
				Vector3(1.9, 1.6, 3.8))
			# caixas de feira com frutas em cima do balcao
			for cz in [-1.15, 0.0, 1.15]:
				jogo.call("tex_box", "plastico",
					Vector3(cx - lado * 0.25, 1.5, bz + cz),
					Vector3(1.05, 0.34, 1.0),
					Color.html(CORES[(barraca + int(cz + 2.0)) % CORES.size()]))
				for fx in [-0.28, 0.05, 0.34]:
					for fz in [-0.26, 0.08, 0.34]:
						jogo.call("tex_sph", "folhas",
							Vector3(cx - lado * 0.25 + fx, 1.78,
								bz + cz + fz),
							Vector3(0.34, 0.3, 0.34),
							Color.html(frutas[(barraca * 2
								+ int((fx + 1.0) * 3.0)
								+ int((fz + 1.0) * 2.0)) % frutas.size()]))
			# 4 postes + toldo listrado inclinado
			for px in [-0.95, 0.95]:
				for pz in [-1.8, 1.8]:
					jogo.call("tex_cyl", "metal",
						Vector3(cx + px, 1.65, bz + pz),
						Vector3(0.11, 3.3, 0.11), Color("#9aa0a8"))
			for faixa in 6:
				var fz: float = bz - 1.95 + float(faixa) * 0.78
				jogo.call("tex_box", "tecido",
					Vector3(cx - lado * 0.18, 3.28, fz),
					Vector3(2.9, 0.09, 0.8),
					Color.html(toldos[barraca][faixa % 2]),
					Vector3(0, 0, lado * deg_to_rad(14.0)))
			barraca += 1
			total += 1

	# bandeirinhas cruzando a praca (sobre os caminhos em cruz)
	for bz in [14.0, 21.0, 28.0]:
		var anterior2 := Vector3(-11.0, 6.3, bz)
		for i in range(1, 17):
			var t := float(i) / 16.0
			var p := Vector3(lerpf(-11.0, 11.0, t),
				6.3 - sin(t * PI) * 0.8, bz)
			var meio := (anterior2 + p) * 0.5
			jogo.call("tex_box", "tecido", meio,
				Vector3(anterior2.distance_to(p), 0.035, 0.035),
				Color(0.15, 0.15, 0.16),
				Vector3(0, 0, atan2(p.y - anterior2.y, p.x - anterior2.x)))
			jogo.call("tex_box", "tecido", p + Vector3(0, -0.3, 0),
				Vector3(0.5, 0.6, 0.04),
				Color.html(CORES[(i + int(bz)) % CORES.size()]),
				Vector3(0, 0, sin(float(i) * 1.9) * 0.08))
			anterior2 = p
			total += 1

	# jardineiras e bancos a mais + segunda fileira de guarda-sois
	for jx in [-7.5, 7.5]:
		for jz in [10.0, 26.0]:
			jogo.call("kit_place", "verde/jardineira",
				Vector3(jx, 0.15, jz), 0.0, 0.0, false, 6.0)
			total += 1
	for bx2 in [-6.5, 6.5]:
		jogo.call("tex_box", "madeira", Vector3(bx2, 0.75, 29.0),
			Vector3(2.4, 0.18, 0.75), Color("#c99a68"))
		jogo.call("tex_box", "metal", Vector3(bx2, 0.45, 29.0),
			Vector3(2.2, 0.45, 0.6), Color("#7a7f87"))
		total += 1
	var ux2 := -70.0
	while ux2 <= 70.0:
		jogo.call("kit_place", "mobiliario/guarda_sol_a",
			Vector3(ux2, 0.08, 97.0), 0.0, 0.0, false, 5.5)
		ux2 += 20.0
		total += 1

	# -------------------------------------------------- v0.9.1 (repo)
	# Hatch tunado dirigivel perto da praca (modelo CC BY 4.0 de
	# Black Snow, otimizado e sem logos; ver CREDITO_HATCH_TUNADO).
	total += _colocar_hatch_tunado(jogo)

	print("EXTRAS DO PACK APLICADOS: ", total, " itens")
	return total


## Carro dirigivel de verdade com o sistema da v0.9 (scripts/carro.gd
## ja vai no APK): VehicleBody3D + visual GLB lido dos bytes do pack
## (GLTFDocument em runtime, sem depender de .import) + rodas
## visuais separadas girando/virando + placa Mercosul do jogo.
## Fica em (-6, 32.6), de frente pra +X, espelhando o hatch que ja
## fica em (6, 32.6) pertinho do spawn (0, 26).
static func _colocar_hatch_tunado(jogo: Node) -> int:
	var caminho := "res://extras/hatch_tunado.glb"
	if not FileAccess.file_exists(caminho):
		caminho = "res://assets_extras/hatch_tunado.glb"  # teste local
	var bytes := FileAccess.get_file_as_bytes(caminho)
	if bytes.is_empty():
		push_error("extras: hatch_tunado.glb nao encontrado no pack")
		return 0
	var documento := GLTFDocument.new()
	var estado := GLTFState.new()
	var erro := documento.append_from_buffer(bytes, "res://extras/", estado)
	if erro != OK:
		push_error("extras: GLTFDocument falhou (%d)" % erro)
		return 0
	var modelo := documento.generate_scene(estado) as Node3D
	if modelo == null:
		push_error("extras: generate_scene do hatch falhou")
		return 0
	modelo.name = "ModeloHatchTunado"

	var carro := VehicleBody3D.new()
	carro.set_script(load("res://scripts/carro.gd"))
	carro.name = "Carro_hatch_tunado_praca"
	carro.position = Vector3(-6.0, 0.24, 32.6)
	carro.rotation.y = PI * 0.5  # frente (+Z do modelo) apontando +X
	jogo.add_child(carro)
	carro.call("configurar", "hatch_tunado", Vector3(1.77, 1.35, 3.96),
		0.31, 6500.0, 42.0)

	# pivo visual igual ao make_car do main.gd (roll/pitch sutil)
	var pivo := Node3D.new()
	pivo.name = "VisualCarro"
	pivo.position = Vector3(0, 0.45, 0)
	carro.add_child(pivo)
	carro.set("visual", pivo)
	modelo.position = Vector3(0, -0.45, 0)
	pivo.add_child(modelo)

	# streaming por distancia + rodas visuais (pivos nos eixos)
	var streaming: Array = jogo.get("nos_streaming")
	for no in modelo.find_children("*", "MeshInstance3D", true, false):
		var mi := no as MeshInstance3D
		mi.visibility_range_end = Configuracoes.distancia
		mi.visibility_range_end_margin = 14.0
		streaming.append(mi)
	var frente: Array = []
	var tras: Array = []
	for nome_roda in ["Roda_FL", "Roda_FR"]:
		var r := modelo.find_child(nome_roda, true, false)
		if r:
			frente.append(r)
	for nome_roda in ["Roda_RL", "Roda_RR"]:
		var r := modelo.find_child(nome_roda, true, false)
		if r:
			tras.append(r)
	carro.call("registrar_rodas_visuais", frente, tras)

	# placa Mercosul generica do jogo, frente e tras, anda junto
	if jogo.has_method("_placa_material"):
		for lado in [1.0, -1.0]:
			var placa := MeshInstance3D.new()
			var quad := QuadMesh.new()
			quad.size = Vector2(0.44, 0.14)
			quad.material = jogo.call("_placa_material")
			placa.mesh = quad
			placa.position = Vector3(0, 0.52, lado * 2.01)
			if lado < 0.0:
				placa.rotation.y = PI
			placa.visibility_range_end = Configuracoes.distancia
			placa.visibility_range_end_margin = 14.0
			streaming.append(placa)
			carro.add_child(placa)

	# entra nas listas do jogo (player acha pelo grupo "carros",
	# que o configurar() ja adiciona; aqui ficam contagem e lista)
	var carros: Array = jogo.get("carros")
	if carros != null:
		carros.append(carro)
	var counts: Dictionary = jogo.get("counts")
	if counts != null:
		counts["carros"] = int(counts.get("carros", 0)) + 1

	# credito discreto do autor ao lado do carro (CC BY 4.0)
	var credito := Label3D.new()
	credito.text = "Hatch tunado\nmodelo: Black Snow (CC BY 4.0)"
	credito.font_size = 56
	credito.pixel_size = 0.0022
	credito.modulate = Color("#fff6d8")
	credito.outline_size = 10
	credito.outline_modulate = Color(0.05, 0.05, 0.08, 0.9)
	credito.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	credito.position = Vector3(-6.0, 2.05, 32.6)
	credito.visibility_range_end = 60.0
	credito.visibility_range_end_margin = 10.0
	jogo.add_child(credito)
	streaming.append(credito)
	return 2
