class_name Inventory
extends Control
## 인벤토리 창: 왼쪽 검 그림 둘레에 유물 장착 칸 4개(발동 2 · 지속 2까지), 오른쪽에 보관함과 공격 대미지 표.
## - 보관함의 유물을 누르면 빈 장착 칸에 끼웁니다. 칸이 꽉 찼으면 선택한 뒤 바꿀 칸을 누릅니다.
## - 장착 칸을 누르면 유물을 빼서 보관함으로 돌려보냅니다.
## 창이 열려 있는 동안 게임은 멈춥니다.

const INK := Hud.INK
const GOLD := Hud.GOLD
const SWORD: Texture2D = preload("res://assets/ui/sword.svg")
const AREA := Vector2(440, 430)
const SWORD_RECT := Rect2(162, 30, 115, 300)
const SLOT_CENTERS := [Vector2(75, 150), Vector2(365, 150), Vector2(75, 290), Vector2(365, 290)]
const DEFAULT_MSG := "유물을 누르면 빈 칸에 장착돼요  ·  장착 칸을 누르면 보관함으로 돌아가요"

var G: GameMain
var selected := ""
var slot_btns: Array[Button] = []
var cell_btns: Array[Button] = []
var d_icon: TextureRect
var d_name: Label
var d_desc: Label
var msg: Label
var dmg_lbl: Label


func _ready() -> void:
	G = GameMain.I
	process_mode = Node.PROCESS_MODE_ALWAYS
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var dim := ColorRect.new()
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	dim.color = Color(0.03, 0.02, 0.06, 0.6)
	add_child(dim)
	var cc := CenterContainer.new()
	cc.set_anchors_preset(Control.PRESET_FULL_RECT)
	cc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(cc)
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel", Hud.sb(Color("241c33"), 28, 4, GOLD, 8, 18))
	cc.add_child(panel)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 12)
	panel.add_child(v)

	var head := HBoxContainer.new()
	v.add_child(head)
	head.add_child(Hud.lbl("인벤토리", Hud.F_DISP, 40, GOLD, 12))
	var sp := Control.new()
	sp.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	head.add_child(sp)
	var close := Hud.big_button("닫기 (I)", Color("6a5f82"), 150)
	close.custom_minimum_size.y = 52
	close.add_theme_font_size_override("font_size", 24)
	close.pressed.connect(func(): G.hud.close_inventory())
	head.add_child(close)

	var body := HBoxContainer.new()
	body.add_theme_constant_override("separation", 22)
	v.add_child(body)

	# 왼쪽: 검과 장착 칸
	var area := Control.new()
	area.custom_minimum_size = AREA
	body.add_child(area)
	var area_bg := Panel.new()
	area_bg.set_anchors_preset(Control.PRESET_FULL_RECT)
	area_bg.add_theme_stylebox_override("panel", Hud.sb(Color("1a1426"), 22, 3, Color("4a4060")))
	area.add_child(area_bg)
	var cap := Hud.lbl("검 · 유물 장착 칸", Hud.F_BOLD, 18, Color("c9bfe6"))
	cap.position = Vector2(16, 10)
	area.add_child(cap)
	for seg in [[Vector2(180, 150), Vector2(123, 150)], [Vector2(260, 150), Vector2(317, 150)], [Vector2(180, 290), Vector2(123, 290)], [Vector2(260, 290), Vector2(317, 290)]]:
		var ln := Line2D.new()
		ln.points = PackedVector2Array([seg[0], seg[1]])
		ln.width = 6
		ln.default_color = GOLD
		area.add_child(ln)
	var sw := TextureRect.new()
	sw.texture = SWORD
	sw.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	sw.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	sw.position = SWORD_RECT.position
	sw.size = SWORD_RECT.size
	area.add_child(sw)
	for i in 4:
		var b := Button.new()
		b.focus_mode = Control.FOCUS_NONE
		b.size = Vector2(96, 96)
		b.position = SLOT_CENTERS[i] - Vector2(48, 48)
		b.pressed.connect(_on_slot.bind(i))
		b.mouse_entered.connect(_hover_slot.bind(i))
		area.add_child(b)
		slot_btns.append(b)

	# 오른쪽: 보관함
	var right := VBoxContainer.new()
	right.add_theme_constant_override("separation", 10)
	body.add_child(right)
	right.add_child(Hud.lbl("보관함", Hud.F_DISP, 30, Color.WHITE, 8))
	var grid := GridContainer.new()
	grid.columns = 3
	grid.add_theme_constant_override("h_separation", 12)
	grid.add_theme_constant_override("v_separation", 12)
	right.add_child(grid)
	for i in 9:
		var b := Button.new()
		b.focus_mode = Control.FOCUS_NONE
		b.custom_minimum_size = Vector2(96, 96)
		b.pressed.connect(_on_cell.bind(i))
		b.mouse_entered.connect(_hover_cell.bind(i))
		grid.add_child(b)
		cell_btns.append(b)
	var info := Hud.lbl("칸은 %s에서 열려요  ·  발동 2개 · 지속 2개까지" % GameMain.slot_floor_names(), Hud.F_BOLD, 15, Color("9a90ad"))
	right.add_child(info)
	# 공격 대미지(지금 장착한 유물 반영)
	var dpan := PanelContainer.new()
	dpan.add_theme_stylebox_override("panel", Hud.sb(Color("1a1426"), 14, 2, Color("4a4060"), 0, 8))
	right.add_child(dpan)
	dmg_lbl = Hud.lbl("", Hud.F_BOLD, 15, Color("e6dcff"))
	dpan.add_child(dmg_lbl)

	# 아래: 설명
	var dp := PanelContainer.new()
	dp.add_theme_stylebox_override("panel", Hud.sb(Color("1a1426"), 18, 3, Color("4a4060"), 0, 10))
	v.add_child(dp)
	var dh := HBoxContainer.new()
	dh.add_theme_constant_override("separation", 14)
	dp.add_child(dh)
	d_icon = TextureRect.new()
	d_icon.custom_minimum_size = Vector2(52, 52)
	d_icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	d_icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	dh.add_child(d_icon)
	var dv := VBoxContainer.new()
	dv.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	dh.add_child(dv)
	d_name = Hud.lbl("", Hud.F_DISP, 24, Color.WHITE)
	dv.add_child(d_name)
	d_desc = Hud.lbl("", Hud.F_BOLD, 17, Color("d9d0ee"))
	d_desc.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	d_desc.custom_minimum_size.x = 660
	dv.add_child(d_desc)
	msg = Hud.lbl(DEFAULT_MSG, Hud.F_BOLD, 18, GOLD)
	msg.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(msg)
	refresh()
	_show_detail("")


func _icon_in(b: Button, tex: Texture2D, size: float, alpha: float = 1.0) -> void:
	var tr := TextureRect.new()
	tr.texture = tex
	tr.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	tr.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	tr.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var bs := b.custom_minimum_size if b.custom_minimum_size != Vector2.ZERO else b.size
	tr.size = Vector2(size, size)
	tr.position = (bs - tr.size) * 0.5
	tr.modulate.a = alpha
	b.add_child(tr)


func _style(b: Button, bg: Color, border: Color, bw: int, r: int) -> void:
	b.add_theme_stylebox_override("normal", Hud.sb(bg, r, bw, border))
	b.add_theme_stylebox_override("hover", Hud.sb(bg.lightened(0.12), r, bw, border.lightened(0.2)))
	b.add_theme_stylebox_override("pressed", Hud.sb(bg.darkened(0.1), r, bw, border))


func refresh() -> void:
	_refresh_dmg()
	for i in 4:
		var b := slot_btns[i]
		for c in b.get_children():
			c.queue_free()
		var id: String = G.equipped[i]
		if i >= G.slots_open:
			_style(b, Color("1f1a29"), Color("4a4060"), 4, 48)
			_icon_in(b, Hud.LOCK, 44, 0.8)
			var l := Hud.lbl(GameMain.floor_name(GameMain.SLOT_FLOORS[i]), Hud.F_BOLD, 15, Color("9a90ad"))
			l.position = Vector2(30, 70)
			b.add_child(l)
		elif id != "":
			var col := Relics.color_of(id)
			_style(b, col.darkened(0.6), col, 5, 48)
			_icon_in(b, Relics.icon(id), 60)
			var tl := Hud.lbl(Relics.TYPE_NAME[Relics.type_of(id)], Hud.F_BOLD, 13, Relics.TYPE_COL[Relics.type_of(id)], 5)
			tl.position = Vector2(34, 74)
			b.add_child(tl)
		else:
			var target := selected != ""
			_style(b, Color("2e2540"), Color.WHITE if target else GOLD, 5 if target else 4, 48)
			var l := Hud.lbl("빈 칸", Hud.F_BOLD, 16, Color("9a90ad"))
			l.position = Vector2(30, 36)
			b.add_child(l)
	var items := G.unequipped()
	for i in 9:
		var b := cell_btns[i]
		for c in b.get_children():
			c.queue_free()
		if i < items.size():
			var id: String = items[i]
			var sel := id == selected
			_style(b, Color("3a3150"), GOLD if sel else Relics.color_of(id).darkened(0.2), 6 if sel else 3, 20)
			_icon_in(b, Relics.icon(id), 60)
			var tl := Hud.lbl(Relics.TYPE_NAME[Relics.type_of(id)], Hud.F_BOLD, 13, Relics.TYPE_COL[Relics.type_of(id)], 5)
			tl.position = Vector2(34, 74)
			b.add_child(tl)
		else:
			_style(b, Color("2a2238"), Color("3e3550"), 2, 20)


func _say(t: String) -> void:
	msg.text = t


func _show_detail(id: String) -> void:
	if id == "":
		d_icon.texture = null
		d_name.text = "유물"
		d_name.add_theme_color_override("font_color", Color.WHITE)
		var n := G.owned.size()
		d_desc.text = "가진 유물 %d개 · 장착 %d / %d칸. 유물에 마우스를 올리면 설명이 보여요." % [n, n - G.unequipped().size(), G.slots_open]
		return
	d_icon.texture = Relics.icon(id)
	d_name.text = "%s  ·  %s 유물" % [Relics.name_of(id), Relics.TYPE_NAME[Relics.type_of(id)]]
	d_name.add_theme_color_override("font_color", Relics.color_of(id))
	d_desc.text = Relics.LIST[id]["desc"]


func _hover_slot(i: int) -> void:
	_show_detail(G.equipped[i] if i < G.slots_open else "")


func _hover_cell(i: int) -> void:
	var items := G.unequipped()
	_show_detail(items[i] if i < items.size() else "")


func _on_cell(i: int) -> void:
	var items := G.unequipped()
	if i >= items.size():
		selected = ""
		_say(DEFAULT_MSG)
		refresh()
		return
	var id: String = items[i]
	var free := G.first_free_slot()
	if free >= 0 and not G.can_equip(id, free) and selected != id:
		selected = id
		Sfx.play("nope")
		_say("%s 유물은 2개까지예요 · 바꿔 낄 같은 종류 칸을 누르세요" % Relics.TYPE_NAME[Relics.type_of(id)])
		refresh()
		_show_detail(id)
		return
	if free >= 0 and G.can_equip(id, free):
		G.equip(id, free)
		selected = ""
		Sfx.play("pickup")
		_say("%s 장착!" % Relics.name_of(id))
	elif selected == id:
		selected = ""
		_say(DEFAULT_MSG)
	else:
		selected = id
		Sfx.play("click")
		_say("%s 선택됨 · 바꿔 낄 장착 칸을 누르세요" % Relics.name_of(id))
	refresh()
	_show_detail(id)


func _on_slot(i: int) -> void:
	if i >= G.slots_open:
		Sfx.play("nope")
		_say("%s에 도달하면 열리는 칸이에요" % GameMain.floor_name(GameMain.SLOT_FLOORS[i]))
		return
	if selected != "":
		if not G.can_equip(selected, i):
			Sfx.play("nope")
			_say("%s 유물은 2개까지예요 · 같은 종류가 끼워진 칸을 누르세요" % Relics.TYPE_NAME[Relics.type_of(selected)])
			return
		var old: String = G.equipped[i]
		G.equip(selected, i)
		Sfx.play("pickup")
		if old != "":
			_say("%s 장착 · %s 은(는) 보관함으로" % [Relics.name_of(selected), Relics.name_of(old)])
		else:
			_say("%s 장착!" % Relics.name_of(selected))
		selected = ""
	elif G.equipped[i] != "":
		var id: String = G.equipped[i]
		G.unequip(i)
		Sfx.play("click")
		_say("%s 해제 · 보관함으로 옮겼어요" % Relics.name_of(id))
	refresh()


## 공격 대미지 표(지금 장착한 유물 반영). README의 대미지 표와 같은 수치.
func _refresh_dmg() -> void:
	var p := G.player
	var lines := ["공격 대미지 (칠 때마다 범위 안에서 랜덤)", "평타 %s   ·   강화 평타(패링 후) %s" % [Player.range_txt(p.dmg_normal_range()), Player.range_txt(p.dmg_big_range())],
		"회전베기(차징 패링 후) %s   ·   튕긴 화살 %s" % [Player.range_txt(p.dmg_spin_range()), Player.range_txt(Arrow.DEFLECT_DMG)]]
	if G.has_relic("bell"):
		lines.append("고대의 종 충격파 %s" % Player.range_txt(Relics.BELL_DMG))
	if G.has_relic("crit_shield"):
		lines.append("되받아친 마법 화살 %s   ·   튕겨낸 검기 %s" % [Player.range_txt(Arrow.HEAVY_DEFLECT_DMG), Player.range_txt(SwordWave.REFLECT_DMG)])
	dmg_lbl.text = "\n".join(lines)
