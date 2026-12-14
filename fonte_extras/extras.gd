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
	# -------------------------------------------------- v0.10.3 (repo)
	# Rodrigo vai mandar carros novos: remove TODOS os carros do
	# mapa (frota antiga da fisica v0.9), deixando so o sistema/
	# carro de teste Shift. Roda aqui porque o main ja estacionou
	# os carros e ainda nao chamou jogador/NPCs. Carros novos do
	# pack, quando chegarem, entram DEPOIS desta remocao (ver fim
	# de aplicar()) e por isso nao sao removidos.
	total += _remover_carros_antigos(jogo)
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
	sub.text = "atualização v0.10.5 • rodas girando + 1ª pessoa"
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

	# -------------------------------------------------- v0.10.4
	# 3 carros novos que o Rodrigo mandou (hatch esportivo,
	# picape e sedan), dirigiveis com fisica Shift, DEPOIS da
	# remocao dos antigos. NENHUMA peca foi tirada dos modelos:
	# logos/letterings, interior, bancos, painel, volante e
	# motor/cofre preservados (so simplificacao de malha e
	# texturas menores). Creditos em fonte_extras/CREDITOS_
	# CARROS_NOVOS.txt e letreiro discreto na avenida.
	total += _spawn_carros_novos(jogo)
	# camera em 1a pessoa no carro (botao CAMERA / tecla C ou V)
	if jogo.get_node_or_null("CameraPrimeiraPessoaPack") == null:
		var caminho_cam := "res://extras/camera_primeira_pessoa.gd"
		if not ResourceLoader.exists(caminho_cam):
			caminho_cam = "res://repo-packs/fonte_extras/" \
				+ "camera_primeira_pessoa.gd"
		if ResourceLoader.exists(caminho_cam):
			var controlador := Node.new()
			controlador.name = "CameraPrimeiraPessoaPack"
			controlador.set_script(load(caminho_cam))
			jogo.add_child(controlador)
			total += 1

	print("EXTRAS DO PACK APLICADOS: ", total, " itens")
	return total


## O unico carro que fica: o de teste com fisica Shift (v0.10).
## Identifica pelo nome e, por seguranca, pelo script. Em APK
## antigo sem Shift (v0.9), nenhum carro fica e nada quebra.
static func _eh_carro_shift(carro: Node) -> bool:
	if carro.name == "Carro_SHIFT_TESTE":
		return true
	var script: Script = carro.get_script()
	return script != null \
		and script.resource_path.ends_with("carro_shift.gd")


## Remove todos os carros estacionados pelo main (fisica antiga),
## menos o Shift. Limpa jogo.carros, counts e nos_streaming para
## nao sobrar colisao invisivel, placa/giroflex flutuante nem
## referencia quebrada (player acha carro pelo grupo "carros" e
## NPC le o grupo no spawn, depois dos extras).
static func _remover_carros_antigos(jogo: Node) -> int:
	var candidatos: Array = []
	var lista: Array = jogo.get("carros")
	if lista != null:
		candidatos.append_array(lista)
	if jogo.is_inside_tree():
		for carro in jogo.get_tree().get_nodes_in_group("carros"):
			if not candidatos.has(carro):
				candidatos.append(carro)
	var ficam: Array = []
	var removidos: Array = []
	for carro in candidatos:
		if not is_instance_valid(carro):
			continue
		if _eh_carro_shift(carro):
			ficam.append(carro)
		else:
			removidos.append(carro)
	if removidos.is_empty():
		return 0
	# tira as malhas/placas dos removidos do streaming
	var streaming: Array = jogo.get("nos_streaming")
	if streaming != null:
		var ids_removidos := {}
		for carro in removidos:
			ids_removidos[carro.get_instance_id()] = true
			for filho in carro.find_children("*", "", true, false):
				ids_removidos[filho.get_instance_id()] = true
		var streaming_limpo: Array = []
		for no in streaming:
			if is_instance_valid(no) \
					and not ids_removidos.has(no.get_instance_id()):
				streaming_limpo.append(no)
		jogo.set("nos_streaming", streaming_limpo)
	for carro in removidos:
		carro.remove_from_group("carros")
		var pai: Node = carro.get_parent()
		if pai != null:
			pai.remove_child(carro)
		carro.free()
	jogo.set("carros", ficam)
	var counts: Dictionary = jogo.get("counts")
	if counts != null:
		counts["carros"] = ficam.size()
	print("EXTRAS v0.10.3: ", removidos.size(),
		" carros antigos removidos, restam ", ficam.size())
	return 1


## ---------------------------------------------------------- v0.10.4
## Carros novos do Rodrigo. Modelo canonico do otimizador:
## frente = -Z (igual ao Shift), chao y=0, rodas separadas
## Roda_FL/FR/RL/RR com pivo no eixo. Tuning distinto por carro.
const CARROS_NOVOS := [
	{
		"nome": "Carro_HATCH_ESPORTIVO", "modelo": "hatch_esportivo",
		"arquivo": "hatch_esportivo.glb",
		"pos": Vector3(13.0, 0.12, 5.4), "rot_y": -PI * 0.5,
		"massa": 1280.0, "tam": Vector3(1.82, 1.49, 4.28),
		"centros": [Vector3(-0.764, 0.320, -1.264),
			Vector3(0.764, 0.320, -1.264),
			Vector3(-0.744, 0.320, 1.379),
			Vector3(0.744, 0.320, 1.379)],
		"raio_roda": 0.320, "banco_1p": Vector3(-0.30, 1.04, 0.10),
		"fov_1p": 76.0,
		"tuning": {"wheel_base": 2.64, "track": 1.51,
			"max_torque": 540.0, "max_rpm": 7000.0,
			"max_tire_turn_angle": 30.0, "tire_turn_speed": 2.8,
			"ride_frequency": [1.9, 1.9, 1.8, 1.8],
			"gear_ratio": [-3.4, 0.0, 3.5, 2.1, 1.45, 1.05, 0.8],
			"final_drive": 4.1, "max_clutch_torque": 720.0,
			"wheel_mass": 10.0, "brush_mu": 1.6},
	},
	{
		"nome": "Carro_SEDAN", "modelo": "sedan",
		"arquivo": "sedan.glb",
		"pos": Vector3(-13.0, 0.12, 5.4), "rot_y": -PI * 0.5,
		"massa": 1320.0, "tam": Vector3(1.80, 1.59, 4.47),
		"centros": [Vector3(-0.722, 0.300, -1.382),
			Vector3(0.722, 0.300, -1.382),
			Vector3(-0.722, 0.300, 1.214),
			Vector3(0.722, 0.300, 1.214)],
		"raio_roda": 0.300, "banco_1p": Vector3(-0.38, 1.12, -0.08),
		"fov_1p": 74.0,
		"tuning": {"wheel_base": 2.60, "track": 1.44,
			"max_torque": 450.0, "max_rpm": 6500.0,
			"max_tire_turn_angle": 26.0, "tire_turn_speed": 2.3,
			"ride_frequency": [1.6, 1.6, 1.5, 1.5],
			"gear_ratio": [-3.4, 0.0, 3.6, 2.2, 1.5, 1.1, 0.85],
			"final_drive": 4.3, "max_clutch_torque": 620.0,
			"wheel_mass": 9.0, "brush_mu": 1.5},
	},
	{
		"nome": "Carro_PICAPE", "modelo": "picape",
		"arquivo": "picape.glb",
		"pos": Vector3(-27.0, 0.12, 5.4), "rot_y": -PI * 0.5,
		"massa": 1680.0, "tam": Vector3(1.92, 1.81, 4.94),
		"centros": [Vector3(-0.791, 0.353, -1.560),
			Vector3(0.797, 0.353, -1.560),
			Vector3(-0.791, 0.353, 1.452),
			Vector3(0.797, 0.353, 1.452)],
		"raio_roda": 0.353, "banco_1p": Vector3(-0.42, 1.28, -0.38),
		"fov_1p": 74.0,
		"tuning": {"wheel_base": 3.01, "track": 1.59,
			"max_torque": 720.0, "max_rpm": 5500.0,
			"max_tire_turn_angle": 24.0, "tire_turn_speed": 1.9,
			"ride_frequency": [1.5, 1.5, 1.4, 1.4],
			"max_compression": [0.24, 0.24, 0.24, 0.24],
			"gear_ratio": [-3.6, 0.0, 3.9, 2.4, 1.6, 1.15, 0.9],
			"final_drive": 4.5, "max_clutch_torque": 950.0,
			"wheel_mass": 12.0, "brush_mu": 1.35,
			"rl_torque_engine": true, "rr_torque_engine": true,
			"max_brake_torque": 9000.0},
	},
]


static func _spawn_carros_novos(jogo: Node) -> int:
	# APK antigo sem Shift (v0.9/Godot 4.3): nao spawna e nao
	# quebra; prioridade e o APK v0.10 com Shift.
	if not ResourceLoader.exists("res://scripts/carro_shift.gd"):
		print("EXTRAS v0.10.4: sem Shift neste APK, ",
			"carros novos nao spawnados")
		return 0
	var script_carro: Script = load("res://scripts/carro_shift.gd")
	var colocados := 0
	for dados in CARROS_NOVOS:
		if _spawn_um_carro_novo(jogo, script_carro, dados):
			colocados += 1
	if colocados > 0:
		_letreiro_creditos_carros(jogo)
	print("EXTRAS v0.10.4: ", colocados, " carros novos na avenida")
	return colocados


static func _spawn_um_carro_novo(jogo: Node, script_carro: Script,
		dados: Dictionary) -> bool:
	var caminho := "res://extras/carros/" + str(dados["arquivo"])
	if not FileAccess.file_exists(caminho):
		caminho = "res://assets_extras/carros/" + str(dados["arquivo"])
	if not FileAccess.file_exists(caminho):
		push_warning("carro novo sem GLB: " + caminho)
		return false
	var bytes := FileAccess.get_file_as_bytes(caminho)
	var doc := GLTFDocument.new()
	var estado := GLTFState.new()
	if doc.append_from_buffer(bytes, "", estado) != OK:
		push_warning("GLB nao leu: " + caminho)
		return false
	var modelo := doc.generate_scene(estado) as Node3D
	if modelo == null:
		return false
	modelo.name = "Modelo"

	var carro := RigidBody3D.new()
	carro.set_script(script_carro)
	carro.name = dados["nome"]
	carro.position = dados["pos"]
	carro.rotation.y = dados["rot_y"]
	carro.mass = dados["massa"]
	carro.set("modelo", dados["modelo"])
	carro.set("physics_hz", 120)
	var valores: Resource = script_carro.call("criar_valores")
	var tuning: Dictionary = dados["tuning"]
	for chave in tuning:
		valores.set(chave, tuning[chave])
	valores.set("wheel_radius", dados["raio_roda"])
	carro.set("values", valores)
	carro.set("input_controller", script_carro.call("criar_input"))
	carro.set_meta("camera_1p_banco", dados["banco_1p"])
	carro.set_meta("camera_1p_fov", dados["fov_1p"])

	var tam: Vector3 = dados["tam"]
	var corpo := CollisionShape3D.new()
	var caixa := BoxShape3D.new()
	caixa.size = Vector3(tam.x - 0.12, tam.y - 0.55, tam.z - 0.15)
	corpo.shape = caixa
	corpo.position = Vector3(0, tam.y * 0.5 + 0.05, 0)
	carro.add_child(corpo)

	var pivo := Node3D.new()
	pivo.name = "VisualCarro"
	carro.add_child(pivo)
	carro.set("visual", pivo)
	pivo.add_child(modelo)

	# rodas do modelo vao pros raios do Shift (Suporte/Giro),
	# igual ao SHIFT TESTE: suspensao move o Suporte pro contato,
	# direcao gira o raio e o pneu gira o Giro em rotation.x
	var nomes_rodas := ["Roda_FL", "Roda_FR", "Roda_RL", "Roda_RR"]
	var centros: Array = dados["centros"]
	var raio_roda: float = dados["raio_roda"]
	var raios: Array[RayCast3D] = []
	for i in 4:
		var centro: Vector3 = centros[i]
		var raio := RayCast3D.new()
		raio.name = "RodaShift%d" % i
		raio.position = centro + Vector3(0, 0.30, 0)
		raio.target_position = Vector3(0,
			-(0.30 + raio_roda + 0.12), 0)
		raio.enabled = true
		var suporte := Node3D.new()
		suporte.name = "Suporte"
		raio.add_child(suporte)
		var giro := Node3D.new()
		giro.name = "Giro"
		giro.position = Vector3(0, raio_roda, 0)
		suporte.add_child(giro)
		# v0.10.5: generate_scene embrulha o GLB (raiz > no do
		# modelo > Roda_FL...), entao get_node_or_null direto
		# falhava e as rodas ficavam presas na carroceria sem
		# girar/virar (Giro girava vazio). Busca recursiva.
		var roda := modelo.find_child(nomes_rodas[i], true, false) \
			as Node3D
		if roda:
			roda.get_parent().remove_child(roda)
			giro.add_child(roda)
			roda.position = Vector3.ZERO
			roda.rotation = Vector3.ZERO
		else:
			push_warning("roda nao achada no modelo: "
				+ nomes_rodas[i])
		carro.add_child(raio)
		raios.append(raio)
	carro.set("wheels", raios)

	# interior com metalicidade alta estoura no branco na 1a
	# pessoa (sol do jogo): baixa so o material, nenhuma peca sai
	for no in carro.find_children("*", "MeshInstance3D", true, false):
		var mi2 := no as MeshInstance3D
		if mi2.mesh == null:
			continue
		for sup in mi2.mesh.get_surface_count():
			var mat := mi2.mesh.surface_get_material(sup) \
				as StandardMaterial3D
			if mat == null:
				continue
			var nome_mat := mat.resource_name.to_lower()
			if "interior" in nome_mat or "int_color" in nome_mat \
					or "interno" in nome_mat or "banco" in nome_mat \
					or "panel" in nome_mat or "salon" in nome_mat \
					or "material_25" in nome_mat \
					or "leather" in nome_mat or "plastic" in nome_mat \
					or "plast" in nome_mat or "volante" in nome_mat \
					or "trunk_fabric" in nome_mat \
					or "obj01" in nome_mat:
				var ajustado := mat.duplicate() as StandardMaterial3D
				# v0.10.5: InteriorA do hatch vem com emissao
				# branca (1,1,1) do Sketchfab e estourava a
				# tela na 1a pessoa; interior nao emite luz
				ajustado.emission_enabled = false
				ajustado.metallic = minf(ajustado.metallic, 0.05)
				ajustado.roughness = maxf(ajustado.roughness, 0.8)
				ajustado.albedo_color = ajustado.albedo_color \
					* Color(0.55, 0.55, 0.58, 1.0)
				mi2.set_surface_override_material(sup, ajustado)

	# streaming por distancia em todas as malhas (carroceria,
	# interior, motor, logos e rodas: nada removido)
	var streaming: Array = jogo.get("nos_streaming")
	for no in carro.find_children("*", "MeshInstance3D", true, false):
		var mi := no as MeshInstance3D
		mi.visibility_range_end = 150.0
		mi.visibility_range_end_margin = 14.0
		if streaming != null:
			streaming.append(mi)

	jogo.add_child(carro)
	# centro de massa mais alto na picape, baixo no hatch
	carro.center_of_mass = Vector3(0,
		0.45 if dados["modelo"] == "picape" else 0.35, 0)
	var lista: Array = jogo.get("carros")
	if lista != null and not lista.has(carro):
		lista.append(carro)
		jogo.set("carros", lista)
	var counts: Dictionary = jogo.get("counts")
	if counts != null:
		counts["carros"] = int(counts.get("carros", 0)) + 1
	return true


## Letreiro discreto de creditos ao lado da fileira de carros.
static func _letreiro_creditos_carros(jogo: Node) -> void:
	var letreiro := Label3D.new()
	letreiro.text = "carros: Ddiaz Design (CC BY-NC-SA) • " \
		+ "KOElkast1007 (Sketchfab)"
	letreiro.font_size = 48
	letreiro.pixel_size = 0.004
	letreiro.modulate = Color(1, 1, 1, 0.85)
	letreiro.outline_size = 8
	letreiro.outline_modulate = Color(0, 0, 0, 0.7)
	letreiro.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	letreiro.position = Vector3(-7.0, 2.6, 8.6)
	letreiro.visibility_range_end = 60.0
	letreiro.visibility_range_end_margin = 8.0
	jogo.add_child(letreiro)
	var streaming: Array = jogo.get("nos_streaming")
	if streaming != null:
		streaming.append(letreiro)
