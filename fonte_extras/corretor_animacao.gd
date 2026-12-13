extends Node
## Correcao de animacao entregue pelo pack de atualizacao (v0.10.2).
##
## No Godot 4.8 os GLB do personagem/NPCs importaram com
## MeshInstance3D.skeleton vazio: os ossos animavam, mas a pele
## ficava em T-pose. Este no e instalado por extras.gd ANTES do
## spawn do jogador/NPCs, escaneia o que ja existe e reage a nos
## novos (node_added), religando toda malha com Skin ao Skeleton3D
## do proprio personagem. Idempotente: malha ja ligada nao muda.
## Custo continuo ~zero: so roda quando um no entra na arvore.

var corrigidas := 0


func _ready() -> void:
	name = "CorretorAnimacaoPack"
	var arvore := get_tree()
	if arvore and not arvore.node_added.is_connected(_ao_no_adicionado):
		arvore.node_added.connect(_ao_no_adicionado)
	# o que ja estiver na cena (extras roda antes do spawn, mas
	# garante tambem se um dia a ordem mudar)
	_corrigir_subarvore(get_parent())
	# segunda passada no proximo frame, por seguranca
	call_deferred("_corrigir_subarvore", get_parent())


func _exit_tree() -> void:
	var arvore := get_tree()
	if arvore and arvore.node_added.is_connected(_ao_no_adicionado):
		arvore.node_added.disconnect(_ao_no_adicionado)


func _ao_no_adicionado(no: Node) -> void:
	if no is MeshInstance3D:
		# deferido: garante que pai/irmaos (Skeleton3D) ja entraram
		call_deferred("_corrigir_malha", no)
	elif no is Skeleton3D or no.name == "Personagem":
		call_deferred("_corrigir_subarvore", no)


func _corrigir_subarvore(raiz: Node) -> void:
	if raiz == null or not is_instance_valid(raiz):
		return
	if raiz is MeshInstance3D:
		_corrigir_malha(raiz as MeshInstance3D)
	for no in raiz.find_children("*", "MeshInstance3D", true, false):
		_corrigir_malha(no as MeshInstance3D)


func _corrigir_malha(malha: MeshInstance3D) -> void:
	if malha == null or not is_instance_valid(malha):
		return
	if malha.skin == null:
		return
	# ja ligada a um Skeleton3D de verdade? nao mexe (idempotente)
	if not malha.skeleton.is_empty():
		var atual := malha.get_node_or_null(malha.skeleton)
		if atual is Skeleton3D:
			return
	var esqueleto := _achar_esqueleto(malha)
	if esqueleto:
		malha.skeleton = malha.get_path_to(esqueleto)
		corrigidas += 1


## Skeleton3D do mesmo personagem: ancestral mais proximo, ou
## descendente do ancestral chamado "Personagem".
func _achar_esqueleto(malha: MeshInstance3D) -> Skeleton3D:
	var no: Node = malha.get_parent()
	while no:
		if no is Skeleton3D:
			return no as Skeleton3D
		if no.name == "Personagem":
			return no.find_child("Skeleton3D", true, false) as Skeleton3D
		no = no.get_parent()
	return null
