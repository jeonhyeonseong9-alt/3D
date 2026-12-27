class_name RelicPick
extends Control
## 상자를 열면 나오는 유물 카드 3장: 하나를 골라(클릭 또는 1·2·3 키) 가져갑니다.
## 카드: 종류(발동/지속/회복) · 그림 · 이름 · 유물 설정(효과 설명) · 가져가면 어디로 가는지.
## 이미 가진 유물이 많아 카드가 3장보다 모자라면 체력 1~2 회복 카드로 채웁니다(GameMain.deal_cards).
## 고르는 동안 게임은 멈추고, 카드를 고르기 전에는 창을 닫을 수 없습니다.

const CARD := Vector2(300, 440)
const HEART: Texture2D = preload("res://assets/ui/heart_full.svg")
const HEAL_COL := Color("ff7a9a")
const READY_T := 0.35   # 열리자마자 잘못 누르지 않게(이 시간 뒤부터 고를 수 있음)

var cards: Array = []
var on_pick: Callable
var picked := -1
var _btns: Array[Button] = []
var _t := 0.0


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var dim := ColorRect.new()
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	dim.color = Color(0.03, 0.02, 0.06, 0.66)
	add_child(dim)
	var cc := CenterContainer.new()
	cc.set_anchors_preset(Control.PRESET_FULL_RECT)
	cc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(cc)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 18)
	v.alignment = BoxContainer.ALIGNMENT_CENTER
	cc.add_child(v)
	var title := Hud.lbl("유물 카드", Hud.F_DISP, 48, Hud.GOLD, 12)
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(title)
	var sub := Hud.lbl("한 장을 골라 가져가세요   ·   클릭 또는 1 · 2 · 3", Hud.F_BOLD, 20, Color("d8cfee"), 6)
	sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(sub)
	var row := HBoxContainer.new()
	row.alignment = BoxContainer.ALIGNMENT_CENTER
	row.add_theme_constant_override("separation", 30)
	v.add_child(row)
	for i in cards.size():
		var b := _make_card(i, cards[i])
		row.add_child(b)
		_btns.append(b)
		# 한 장씩 튀어나옴
		b.modulate.a = 0.0
		b.scale = Vector2(0.75, 0.75)
		var tw := b.create_tween()
		tw.tween_interval(0.07 * i)
		tw.tween_callback(func(): Sfx.play("swoosh", 1.5 + 0.12 * i, -10.0))
		tw.tween_property(b, "modulate:a", 1.0, 0.16)
		tw.parallel().tween_property(b, "scale", Vector2.ONE, 0.22).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	Sfx.play("glint", 1.1, -4.0)


func _process(delta: float) -> void:
	_t += delta


func _input(e: InputEvent) -> void:
	var ke := e as InputEventKey
	if ke and ke.pressed and not ke.echo:
		var k: int = ke.keycode
		for i in cards.size():
			if k == KEY_1 + i or k == KEY_KP_1 + i:
				pick(i)
				get_viewport().set_input_as_handled()
				return
		if k == KEY_ESCAPE or k == KEY_I:
			get_viewport().set_input_as_handled()   # 고르기 전에는 닫히지 않음


## i번째 카드를 고름(클릭 · 숫자 키 · 테스트 봇)
func pick(i: int) -> void:
	if picked >= 0 or i < 0 or i >= cards.size() or _t < READY_T:
		return
	picked = i
	Sfx.play("click", 1.1, 0.0)
	for j in _btns.size():
		var b := _btns[j]
		var tw := b.create_tween()
		if j == i:
			tw.tween_property(b, "scale", Vector2(1.12, 1.12), 0.12).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
			tw.parallel().tween_property(b, "modulate", Color(1.5, 1.5, 1.5, 1.0), 0.12)
		else:
			tw.tween_property(b, "modulate:a", 0.15, 0.18)
	var t2 := create_tween()
	t2.tween_interval(0.32)
	t2.tween_callback(func(): on_pick.call(cards[i]))


func _card_col(c: Dictionary) -> Color:
	return Relics.color_of(c["id"]) if c["kind"] == "relic" else HEAL_COL


func _make_card(i: int, c: Dictionary) -> Button:
	var G := GameMain.I
	var col := _card_col(c)
	var b := Button.new()
	b.focus_mode = Control.FOCUS_NONE
	b.custom_minimum_size = CARD
	b.pivot_offset = CARD * 0.5
	b.resized.connect(func(): b.pivot_offset = b.size * 0.5)
	var bg := col.darkened(0.74)
	b.add_theme_stylebox_override("normal", Hud.sb(bg, 24, 4, col.darkened(0.15), 8))
	b.add_theme_stylebox_override("hover", Hud.sb(bg.lightened(0.1), 24, 6, col.lightened(0.2), 8))
	b.add_theme_stylebox_override("pressed", Hud.sb(bg.lightened(0.16), 24, 6, Color.WHITE, 3))
	b.pressed.connect(func(): pick(i))
	b.mouse_entered.connect(func():
		if picked < 0:
			b.create_tween().tween_property(b, "scale", Vector2(1.05, 1.05), 0.1)
			Sfx.play("click", 1.6, -14.0))
	b.mouse_exited.connect(func():
		if picked < 0:
			b.create_tween().tween_property(b, "scale", Vector2.ONE, 0.1))

	var m := MarginContainer.new()
	m.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	m.mouse_filter = Control.MOUSE_FILTER_IGNORE
	for side in ["left", "right", "top", "bottom"]:
		m.add_theme_constant_override("margin_" + side, 20)
	b.add_child(m)
	var v := VBoxContainer.new()
	v.mouse_filter = Control.MOUSE_FILTER_IGNORE
	v.add_theme_constant_override("separation", 10)
	m.add_child(v)

	# 위: 종류 표 + 숫자 키
	var top := HBoxContainer.new()
	top.mouse_filter = Control.MOUSE_FILTER_IGNORE
	v.add_child(top)
	var tag_txt := "회복"
	var tag_col := HEAL_COL
	if c["kind"] == "relic":
		var type := Relics.type_of(c["id"])
		tag_txt = Relics.TYPE_NAME[type] + " 유물"
		tag_col = Relics.TYPE_COL[type]
	var tag := PanelContainer.new()
	tag.mouse_filter = Control.MOUSE_FILTER_IGNORE
	tag.add_theme_stylebox_override("panel", Hud.sb(tag_col.darkened(0.35), 10, 2, tag_col, 0, 4))
	var tl := Hud.lbl(tag_txt, Hud.F_BOLD, 16, Color.WHITE, 4)
	tag.add_child(tl)
	top.add_child(tag)
	var sp := Control.new()
	sp.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	sp.mouse_filter = Control.MOUSE_FILTER_IGNORE
	top.add_child(sp)
	var key := Hud.lbl(str(i + 1), Hud.F_DISP, 26, Color("cfc4e6"), 6)
	top.add_child(key)

	# 그림
	var ic := TextureRect.new()
	ic.mouse_filter = Control.MOUSE_FILTER_IGNORE
	ic.texture = Relics.icon(c["id"]) if c["kind"] == "relic" else HEART
	ic.custom_minimum_size = Vector2(0, 112)
	ic.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	ic.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	v.add_child(ic)

	# 이름
	var name_txt := Relics.name_of(c["id"]) if c["kind"] == "relic" else "체력 회복 +%d" % int(c["amount"])
	var nl := Hud.lbl(name_txt, Hud.F_DISP, 30, Color.WHITE, 8)
	nl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(nl)

	# 설정(효과 설명)
	var desc := ""
	if c["kind"] == "relic":
		desc = Relics.LIST[c["id"]]["desc"]
	else:
		desc = "하트를 %d개 회복합니다.\n(이미 가진 유물이 많아 유물 카드 대신 나왔어요)" % int(c["amount"])
	var dl := Hud.lbl(desc, Hud.F_BOLD, 17, Color("ece4fb"))
	dl.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	dl.custom_minimum_size = Vector2(CARD.x - 44, 0)
	dl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(dl)

	var fill := Control.new()
	fill.size_flags_vertical = Control.SIZE_EXPAND_FILL
	fill.mouse_filter = Control.MOUSE_FILTER_IGNORE
	v.add_child(fill)

	# 아래: 가져가면 어디로 가는지
	var foot := ""
	if c["kind"] == "relic":
		var slot := G.first_free_slot()
		foot = "빈 장착 칸에 바로 끼워져요" if slot >= 0 and G.can_equip(c["id"], slot) else "보관함으로 가요  (I 인벤토리에서 장착)"
	else:
		foot = "체력 %d / %d" % [G.player.hp, Player.MAX_HP] if G.player.hp < Player.MAX_HP else "지금은 체력이 가득 차 있어요"
	var fl := Hud.lbl(foot, Hud.F_BOLD, 15, col.lightened(0.35))
	fl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	fl.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	fl.custom_minimum_size = Vector2(CARD.x - 44, 0)
	v.add_child(fl)
	return b
