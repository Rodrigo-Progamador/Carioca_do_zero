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
	print("EXTRAS DO PACK APLICADOS: ", total, " itens")
	return total
