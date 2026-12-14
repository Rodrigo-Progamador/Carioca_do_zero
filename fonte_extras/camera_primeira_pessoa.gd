extends Node
## Camera em 1a pessoa no carro (v0.10.4, via pack, sem APK novo).
##
## Dirigindo qualquer carro Shift (SHIFT TESTE + os 3 novos),
## o botao CAMERA (celular) ou tecla C/V (PC) alterna entre
## 3a pessoa (camera normal do jogo) e 1a pessoa no banco do
## motorista, vendo interior/painel/volante/capo. Arrastar na
## tela olha ao redor com limites; ao soltar, a visao volta ao
## centro sozinha (o player.gd ja recentra yaw/pitch dirigindo).
## Pedais/direcao multitouch e velocimetro nao mudam: o botao
## CAMERA entra no mesmo sistema de botoes do player.gd.
## Ao sair do carro volta a camera normal do personagem; ao
## entrar de novo lembra a ultima camera escolhida (na sessao).

var primeira_pessoa := false  # lembra a ultima escolha
var _jogador: Node
var _cam_fp: Camera3D
var _cam_normal: Camera3D
var _botao: Control
var _estava_dirigindo := false
var _camera_pressionado := false


func _ready() -> void:
	process_priority = 100  # depois do player.gd
	_cam_fp = Camera3D.new()
	_cam_fp.name = "CameraPrimeiraPessoa"
	_cam_fp.near = 0.05
	_cam_fp.far = 380.0
	_cam_fp.fov = 74.0
	add_child(_cam_fp)


func _input(event: InputEvent) -> void:
	if event is InputEventKey:
		var k := event as InputEventKey
		if k.pressed and not k.echo and (k.keycode == KEY_C \
				or k.keycode == KEY_V):
			if _jogador and bool(_jogador.get("dirigindo")):
				alternar()


func alternar() -> void:
	primeira_pessoa = not primeira_pessoa
	_aplicar_modo()
	print("CAMERA DO CARRO: ", "1a pessoa" if primeira_pessoa \
		else "3a pessoa")


func _aplicar_modo() -> void:
	var dirigindo := _jogador != null \
		and bool(_jogador.get("dirigindo"))
	_cam_fp.current = dirigindo and primeira_pessoa
	if _cam_normal and not _cam_fp.current:
		_cam_normal.current = true
	if _botao:
		_botao.set("pressionado", primeira_pessoa)
		_botao.queue_redraw()


func _achar_jogador() -> bool:
	if _jogador and is_instance_valid(_jogador):
		return true
	var jogo := get_parent()
	if jogo == null:
		return false
	_jogador = jogo.get("jogador")
	if _jogador == null:
		_jogador = jogo.get_node_or_null("Jogador")
	if _jogador == null:
		return false
	# camera normal do player (CameraRig/SpringArm3D/Camera3D)
	var rig: Node = _jogador.get("cam_rig")
	if rig:
		for no in rig.find_children("*", "Camera3D", true, false):
			_cam_normal = no as Camera3D
			break
	_criar_botao()
	return true


## Botao CAMERA no HUD do player, registrado no sistema de
## botoes dele (multitouch por dedo, sem roubar toque dos
## pedais nem virar dedo de camera). Aparece so dirigindo,
## junto dos outros botoes de dirigir.
func _criar_botao() -> void:
	if _botao or not ResourceLoader.exists(
			"res://scripts/botao_toque.gd"):
		return
	var botoes: Dictionary = _jogador.get("botoes")
	if botoes == null or botoes.has("CAMERA"):
		return
	# acha o CanvasLayer do HUD pelo botao SAIR
	var sair: Control = botoes.get("SAIR")
	if sair == null:
		return
	var layer := sair.get_parent()
	_botao = Control.new()
	_botao.set_script(load("res://scripts/botao_toque.gd"))
	_botao.set("texto", "CAMERA")
	_botao.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_botao.set_anchors_preset(Control.PRESET_TOP_LEFT)
	_botao.position = Vector2(16, 150)  # embaixo do SAIR
	_botao.size = Vector2(150, 72)
	_botao.visible = bool(_jogador.get("dirigindo"))
	layer.add_child(_botao)
	botoes["CAMERA"] = _botao
	_jogador.set("botoes", botoes)
	var dirigir: Array = _jogador.get("botoes_dirigir")
	if dirigir != null and not dirigir.has(_botao):
		dirigir.append(_botao)
		_jogador.set("botoes_dirigir", dirigir)


func _process(_delta: float) -> void:
	if not _achar_jogador():
		return
	var dirigindo := bool(_jogador.get("dirigindo"))
	# toque/clique no botao CAMERA (player rastreia por dedo)
	var pressionado := false
	var toque_botao: Dictionary = _jogador.get("toque_botao")
	if toque_botao != null:
		pressionado = "CAMERA" in toque_botao.values()
	pressionado = pressionado \
		or str(_jogador.get("mouse_botao")) == "CAMERA"
	if pressionado and not _camera_pressionado and dirigindo:
		alternar()
	_camera_pressionado = pressionado
	if dirigindo != _estava_dirigindo:
		_estava_dirigindo = dirigindo
		_aplicar_modo()  # saiu: camera normal; entrou: lembra
	if not dirigindo or not primeira_pessoa:
		return
	var carro: Node3D = _jogador.get("carro_atual")
	if carro == null:
		return
	# banco do motorista por carro (meta posta pelo extras.gd);
	# SHIFT TESTE usa o padrao
	var banco := Vector3(-0.38, 1.14, 0.12)
	var fov := 74.0
	if carro.has_meta("camera_1p_banco"):
		banco = carro.get_meta("camera_1p_banco")
	if carro.has_meta("camera_1p_fov"):
		fov = float(carro.get_meta("camera_1p_fov"))
	_cam_fp.fov = fov
	# olhar ao redor: yaw/pitch do player relativos ao carro,
	# com limites suaves; sem arrastar o player recentra sozinho
	var frente: Vector3 = carro.call("frente_global") \
		if carro.has_method("frente_global") \
		else -carro.global_transform.basis.z
	var yaw_carro := atan2(-frente.x, -frente.z)
	var olhar_yaw := clampf(angle_difference(yaw_carro,
		float(_jogador.get("yaw"))), -2.2, 2.2)
	var olhar_pitch := clampf(
		(float(_jogador.get("pitch")) + 0.30) * 0.9 - 0.08,
		-0.55, 0.65)
	var base := carro.global_transform.basis.orthonormalized()
	_cam_fp.global_transform = Transform3D(
		base * Basis(Vector3.UP, olhar_yaw) \
			* Basis(Vector3.RIGHT, olhar_pitch),
		carro.to_global(banco))
