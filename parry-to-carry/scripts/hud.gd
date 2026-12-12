class_name Hud
extends CanvasLayer
## 화면 UI: 스테이지, 유물 안정도, 진행도, 콤보, 장착 유물, 안내 문구, 타이틀, 유물 고르기.

const INK := Color("2a2138")
const F_DISP: Font = preload("res://assets/fonts/BlackHanSans-Regular.ttf")
const F_BODY: Font = preload("res://assets/fonts/Pretendard-SemiBold.otf")
const F_BOLD: Font = preload("res://assets/fonts/Pretendard-ExtraBold.otf")
const PROG_W := 420.0

var root: Control
var hud_root: Control
var stage_lbl: Label
var pip_box: HBoxContainer
var prog_fill: Panel
var prog_pan: Panel
var combo_lbl: Label
var relic_box: HBoxContainer
var banner_box: VBoxContainer
var banner_main: Label
var banner_sub: Label
var hurt_rect: ColorRect
var title_layer: Control
var choice_layer: Control
var _btw: Tween


static func sb(bg: Color, r: int = 16, bw: int = 0, bc: Color = INK, drop: int = 0, pad: int = 0) -> StyleBoxFlat:
	var s := StyleBoxFlat.new()
	s.bg_color = bg
	s.set_corner_radius_all(r)
	if bw > 0:
		s.set_border_width_all(bw)
		s.border_color = bc
	if drop > 0:
		s.border_width_bottom = bw + drop
	if pad > 0:
		s.set_content_margin_all(pad)
	s.anti_aliasing = true
	return s


static func lbl(text: String, font: Font, size: int, color: Color, outline: int = 0) -> Label:
	var l := Label.new()
	l.text = text
	l.add_theme_font_override("font", font)
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", color)
	if outline > 0:
		l.add_theme_constant_override("outline_size", outline)
		l.add_theme_color_override("font_outline_color", INK)
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	return l


static func ignore_all(n: Node) -> void:
	if n is Control and not (n is BaseButton):
		(n as Control).mouse_filter = Control.MOUSE_FILTER_IGNORE
	for c in n.get_children():
		ignore_all(c)


func _ready() -> void:
	layer = 10
	root = Control.new()
	root.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(root)
	hurt_rect = ColorRect.new()
	hurt_rect.set_anchors_preset(Control.PRESET_FULL_RECT)
	hurt_rect.color = Color(1.0, 0.2, 0.3, 0.0)
	root.add_child(hurt_rect)
	hud_root = Control.new()
	hud_root.set_anchors_preset(Control.PRESET_FULL_RECT)
	root.add_child(hud_root)

	# 좌상단: 스테이지 + 유물 안정도
	var tl := VBoxContainer.new()
	tl.position = Vector2(26, 16)
	tl.add_theme_constant_override("separation", 4)
	hud_root.add_child(tl)
	stage_lbl = lbl("STAGE 1", F_DISP, 46, Color.WHITE, 14)
	tl.add_child(stage_lbl)
	var ip := PanelContainer.new()
	ip.add_theme_stylebox_override("panel", sb(Color(1, 1, 1, 0.94), 14, 3, INK, 4, 10))
	tl.add_child(ip)
	var ih := HBoxContainer.new()
	ih.add_theme_constant_override("separation", 10)
	ip.add_child(ih)
	ih.add_child(lbl("유물 안정도", F_BOLD, 17, INK))
	pip_box = HBoxContainer.new()
	pip_box.add_theme_constant_override("separation", 6)
	ih.add_child(pip_box)

	# 위 가운데: 진행도
	var pc := Control.new()
	pc.anchor_left = 0.5
	pc.anchor_right = 0.5
	pc.offset_left = -PROG_W / 2.0
	pc.offset_right = PROG_W / 2.0
	pc.offset_top = 34
	pc.offset_bottom = 56
	hud_root.add_child(pc)
	var bg := Panel.new()
	bg.add_theme_stylebox_override("panel", sb(Color(1, 1, 1, 0.92), 11, 3, INK))
	bg.set_anchors_preset(Control.PRESET_FULL_RECT)
	pc.add_child(bg)
	prog_fill = Panel.new()
	prog_fill.add_theme_stylebox_override("panel", sb(Color("ffd84a"), 7))
	prog_fill.position = Vector2(4, 4)
	prog_fill.size = Vector2(0, 14)
	pc.add_child(prog_fill)
	var s_lbl := lbl("출발", F_BOLD, 16, Color.WHITE, 6)
	s_lbl.position = Vector2(-48, -1)
	pc.add_child(s_lbl)
	var g_lbl := lbl("골인", F_BOLD, 16, Color("ffd84a"), 6)
	g_lbl.position = Vector2(PROG_W + 10, -1)
	pc.add_child(g_lbl)
	prog_pan = Panel.new()
	prog_pan.size = Vector2(30, 30)
	prog_pan.position = Vector2(-4, -4)
	prog_pan.add_theme_stylebox_override("panel", sb(Color("62709a"), 15, 3, INK))
	pc.add_child(prog_pan)

	# 우상단: 콤보
	combo_lbl = lbl("", F_DISP, 44, Color("ffd84a"), 14)
	combo_lbl.anchor_left = 1.0
	combo_lbl.anchor_right = 1.0
	combo_lbl.offset_left = -340
	combo_lbl.offset_right = -28
	combo_lbl.offset_top = 18
	combo_lbl.offset_bottom = 80
	combo_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	combo_lbl.pivot_offset = Vector2(300, 30)
	hud_root.add_child(combo_lbl)

	# 좌하단: 장착 유물
	var bl := VBoxContainer.new()
	bl.anchor_top = 1.0
	bl.anchor_bottom = 1.0
	bl.offset_left = 26
	bl.offset_top = -24
	bl.offset_bottom = -24
	bl.grow_vertical = Control.GROW_DIRECTION_BEGIN
	bl.add_theme_constant_override("separation", 6)
	hud_root.add_child(bl)
	bl.add_child(lbl("프라이팬 장착 유물", F_BOLD, 17, Color.WHITE, 6))
	relic_box = HBoxContainer.new()
	relic_box.add_theme_constant_override("separation", 6)
	bl.add_child(relic_box)

	# 우하단: 조작법
	var hp := PanelContainer.new()
	hp.add_theme_stylebox_override("panel", sb(Color(0.16, 0.12, 0.22, 0.62), 12, 0, INK, 0, 10))
	hp.anchor_left = 1.0
	hp.anchor_right = 1.0
	hp.anchor_top = 1.0
	hp.anchor_bottom = 1.0
	hp.offset_left = -24
	hp.offset_right = -24
	hp.offset_top = -24
	hp.offset_bottom = -24
	hp.grow_horizontal = Control.GROW_DIRECTION_BEGIN
	hp.grow_vertical = Control.GROW_DIRECTION_BEGIN
	hud_root.add_child(hp)
	hp.add_child(lbl("WASD 이동   클릭·Space 패링   Shift·우클릭 대시   마우스·Q/E 시점   Esc 커서", F_BODY, 15, Color.WHITE))

	# 가운데 안내 문구
	banner_box = VBoxContainer.new()
	banner_box.anchor_left = 0.5
	banner_box.anchor_right = 0.5
	banner_box.anchor_top = 0.2
	banner_box.anchor_bottom = 0.2
	banner_box.grow_horizontal = Control.GROW_DIRECTION_BOTH
	banner_box.grow_vertical = Control.GROW_DIRECTION_BOTH
	banner_box.alignment = BoxContainer.ALIGNMENT_CENTER
	banner_box.modulate.a = 0.0
	hud_root.add_child(banner_box)
	banner_main = lbl("", F_DISP, 68, Color.WHITE, 20)
	banner_main.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	banner_box.add_child(banner_main)
	banner_sub = lbl("", F_BOLD, 25, Color.WHITE, 9)
	banner_sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	banner_box.add_child(banner_sub)
	ignore_all(root)
	set_relics([])


func set_stage(n: int) -> void:
	stage_lbl.text = "STAGE %d" % n


func set_integrity(cur: int, maxv: int, col: Color) -> void:
	for c in pip_box.get_children():
		c.queue_free()
	for i in maxv:
		var p := Panel.new()
		p.custom_minimum_size = Vector2(24, 24)
		p.mouse_filter = Control.MOUSE_FILTER_IGNORE
		p.add_theme_stylebox_override("panel", sb(col if i < cur else Color("dcd6e6"), 7, 3, INK))
		pip_box.add_child(p)


func set_progress(f: float, col: Color) -> void:
	prog_fill.size.x = (PROG_W - 8.0) * clampf(f, 0.0, 1.0)
	prog_pan.position.x = -4.0 + (PROG_W - 22.0) * clampf(f, 0.0, 1.0)
	var st := prog_pan.get_theme_stylebox("panel") as StyleBoxFlat
	st.bg_color = col


func set_relics(owned: Array) -> void:
	for c in relic_box.get_children():
		c.queue_free()
	if owned.is_empty():
		relic_box.add_child(lbl("아직 없음", F_BOLD, 16, Color(1, 1, 1, 0.8), 6))
		return
	for id in owned:
		var r: Dictionary = Relics.LIST[id]
		var chip := PanelContainer.new()
		chip.add_theme_stylebox_override("panel", sb(Color(1, 1, 1, 0.94), 12, 3, INK, 3, 7))
		var h := HBoxContainer.new()
		h.add_theme_constant_override("separation", 6)
		chip.add_child(h)
		var dot := Panel.new()
		dot.custom_minimum_size = Vector2(18, 18)
		dot.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		dot.add_theme_stylebox_override("panel", sb(r["color"], 9, 2, INK))
		h.add_child(dot)
		h.add_child(lbl(r["name"], F_BOLD, 15, INK))
		relic_box.add_child(chip)
		ignore_all(chip)


func set_combo(n: int) -> void:
	if n < 2:
		combo_lbl.text = ""
		return
	combo_lbl.text = "%d 콤보!" % n
	combo_lbl.scale = Vector2.ONE * 1.35
	var tw := create_tween()
	tw.set_ignore_time_scale(true)
	tw.tween_property(combo_lbl, "scale", Vector2.ONE, 0.18).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)


func banner(main: String, sub: String, color: Color = Color.WHITE, hold: float = 1.8) -> void:
	banner_main.text = main
	banner_main.add_theme_color_override("font_color", color)
	banner_sub.text = sub
	if _btw:
		_btw.kill()
	banner_box.modulate.a = 0.0
	_btw = create_tween()
	_btw.set_ignore_time_scale(true)
	_btw.tween_property(banner_box, "modulate:a", 1.0, 0.15)
	_btw.tween_interval(hold)
	_btw.tween_property(banner_box, "modulate:a", 0.0, 0.35)


func flash_hurt() -> void:
	hurt_rect.color.a = 0.38
	var tw := create_tween()
	tw.set_ignore_time_scale(true)
	tw.tween_property(hurt_rect, "color:a", 0.0, 0.4)


func show_hud(on: bool) -> void:
	hud_root.visible = on


static func big_button(text: String, color: Color, w: int = 280) -> Button:
	var b := Button.new()
	b.text = text
	b.custom_minimum_size = Vector2(w, 76)
	b.focus_mode = Control.FOCUS_NONE
	b.add_theme_font_override("font", F_DISP)
	b.add_theme_font_size_override("font_size", 36)
	for k in ["font_color", "font_hover_color", "font_pressed_color"]:
		b.add_theme_color_override(k, Color.WHITE)
	b.add_theme_constant_override("outline_size", 12)
	b.add_theme_color_override("font_outline_color", INK)
	b.add_theme_stylebox_override("normal", sb(color, 24, 4, INK, 8))
	b.add_theme_stylebox_override("hover", sb(color.lightened(0.15), 24, 4, INK, 8))
	b.add_theme_stylebox_override("pressed", sb(color.darkened(0.08), 24, 4, INK, 3))
	return b


func _overlay() -> Control:
	var o := Control.new()
	o.set_anchors_preset(Control.PRESET_FULL_RECT)
	var dim := ColorRect.new()
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	dim.color = Color(0.16, 0.1, 0.26, 0.45)
	dim.mouse_filter = Control.MOUSE_FILTER_IGNORE
	o.add_child(dim)
	root.add_child(o)
	return o


func show_title(cb: Callable) -> void:
	show_hud(false)
	title_layer = _overlay()
	var cc := CenterContainer.new()
	cc.set_anchors_preset(Control.PRESET_FULL_RECT)
	title_layer.add_child(cc)
	var v := VBoxContainer.new()
	v.alignment = BoxContainer.ALIGNMENT_CENTER
	v.add_theme_constant_override("separation", 14)
	cc.add_child(v)
	var logo := lbl("PARRY TO CARRY", F_DISP, 112, Color("ffd84a"), 34)
	logo.add_theme_color_override("font_shadow_color", INK)
	logo.add_theme_constant_override("shadow_offset_y", 10)
	logo.add_theme_constant_override("shadow_offset_x", 0)
	logo.add_theme_constant_override("shadow_outline_size", 34)
	logo.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(logo)
	var sub := lbl("프라이팬으로 튕겨내고, 유물을 끝까지 날라라!", F_BOLD, 30, Color.WHITE, 12)
	sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(sub)
	v.add_child(Control.new())
	var bc := CenterContainer.new()
	v.add_child(bc)
	var b := big_button("시작하기", Color("ff7a3c"))
	b.pressed.connect(cb)
	bc.add_child(b)
	var how := lbl("공격이 닿기 직전에 패링!  가시 돋친 빨간 공은 대시로 피하세요.\nEnter로도 시작할 수 있어요.", F_BOLD, 20, Color.WHITE, 8)
	how.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(how)
	ignore_all(cc)


func hide_title() -> void:
	if title_layer:
		title_layer.queue_free()
		title_layer = null
	show_hud(true)


func show_choice(stage: int, ids: Array, owned: Array, cb: Callable) -> void:
	show_hud(false)
	choice_layer = _overlay()
	var cc := CenterContainer.new()
	cc.set_anchors_preset(Control.PRESET_FULL_RECT)
	choice_layer.add_child(cc)
	var v := VBoxContainer.new()
	v.alignment = BoxContainer.ALIGNMENT_CENTER
	v.add_theme_constant_override("separation", 10)
	cc.add_child(v)
	for t in [["STAGE %d" % stage, F_DISP, 38, Color("ffd84a"), 12],
			["이번에 운반할 유물을 고르세요", F_DISP, 50, Color.WHITE, 16],
			["골인 지점까지 무사히 옮기면 프라이팬에 영구 장착됩니다", F_BOLD, 22, Color.WHITE, 8]]:
		var l := lbl(t[0], t[1], t[2], t[3], t[4])
		l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		v.add_child(l)
	var sp := Control.new()
	sp.custom_minimum_size.y = 14
	v.add_child(sp)
	var row := HBoxContainer.new()
	row.alignment = BoxContainer.ALIGNMENT_CENTER
	row.add_theme_constant_override("separation", 26)
	v.add_child(row)
	for i in ids.size():
		row.add_child(_relic_card(ids[i], i, owned.count(ids[i]), cb))
	ignore_all(cc)


func _relic_card(id: String, idx: int, have: int, cb: Callable) -> Button:
	var r: Dictionary = Relics.LIST[id]
	var col: Color = r["color"]
	var b := Button.new()
	b.custom_minimum_size = Vector2(250, 320)
	b.focus_mode = Control.FOCUS_NONE
	b.add_theme_stylebox_override("normal", sb(Color.WHITE, 26, 4, INK, 10))
	b.add_theme_stylebox_override("hover", sb(Color("fffbea"), 26, 5, col.darkened(0.25), 10))
	b.add_theme_stylebox_override("pressed", sb(Color("fff4cc"), 26, 5, col.darkened(0.25), 4))
	b.pressed.connect(cb.bind(idx))
	var m := MarginContainer.new()
	m.set_anchors_preset(Control.PRESET_FULL_RECT)
	for side in ["left", "right", "top", "bottom"]:
		m.add_theme_constant_override("margin_" + side, 18)
	b.add_child(m)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 10)
	m.add_child(v)
	var ic := CenterContainer.new()
	ic.custom_minimum_size.y = 110
	v.add_child(ic)
	var gem := Panel.new()
	gem.custom_minimum_size = Vector2(96, 96)
	gem.add_theme_stylebox_override("panel", sb(col, 48, 5, INK, 6))
	ic.add_child(gem)
	var shine := Panel.new()
	shine.position = Vector2(22, 16)
	shine.size = Vector2(26, 18)
	shine.add_theme_stylebox_override("panel", sb(Color(1, 1, 1, 0.75), 9))
	gem.add_child(shine)
	var nm := lbl(r["name"], F_DISP, 30, INK)
	nm.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(nm)
	var ds := lbl(r["desc"], F_BOLD, 19, Color("4a4060"))
	ds.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	ds.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	ds.custom_minimum_size.x = 210
	ds.size_flags_vertical = Control.SIZE_EXPAND_FILL
	v.add_child(ds)
	var foot := "[%d]" % (idx + 1)
	if have > 0:
		foot = "보유 %d개 · 중첩  [%d]" % [have, idx + 1]
	var k := lbl(foot, F_BOLD, 17, Color("9a90ad"))
	k.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(k)
	return b


func hide_choice() -> void:
	if choice_layer:
		choice_layer.queue_free()
		choice_layer = null
	show_hud(true)
