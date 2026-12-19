class_name TitleScreen
extends Control
## 시작 화면(만화풍). 두 쪽으로 나뉩니다.
## - 첫 화면: 통통 튀는 로고 · 빛줄기 · '쨍!' 스티커, [모험 시작] [설정] [게임 종료]
## - 출발 준비: 검 계열 카드(기획서의 4계열 자리를 미리 마련, 아직 구현 전인 계열은 '준비 중'),
##   [출발!] [뒤로], 그리고 접어 둔 '연습 설정'(시작 층 · 시작 유물: 테스트·연습용)
## Enter = 다음으로(첫 화면 → 출발 준비 → 출발), Esc = 출발 준비에서는 뒤로, 첫 화면에서는 설정.

const LOGO := "PARRY TO CARRY"
const CARD := Vector2(214, 300)

var hud: Hud
var on_start: Callable
var page := "main"
var _t := 0.0
var _letters: Array[Label] = []
var _main: Control
var _prep: Control
var _cards_row: HBoxContainer
var _style_btns := {}
var _desc: Label
var _practice: PanelContainer
var _practice_btn: Button
var _burst: UiKit.Burst
var _burst_lbl: Label
var _burst_t := 1.2
# 연습 설정
var _floor_lbl: Label
var _relic_head: Label
var _relic_desc: Label
var _relic_btns := {}


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var dim := ColorRect.new()
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	dim.color = Color(0.05, 0.03, 0.09, 0.42)
	dim.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(dim)
	var rays := UiKit.Rays.new()
	rays.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(rays)
	_build_main()
	_build_prep()
	show_page("main", false)


func _process(delta: float) -> void:
	_t += delta
	# 로고 글자가 물결처럼 통통 튐
	for i in _letters.size():
		var l := _letters[i]
		l.position.y = sin(_t * 3.2 - i * 0.45) * 7.0
		l.rotation = sin(_t * 2.1 + i) * 0.04
	# 가끔 '쨍!' 스티커가 다시 튀어나옴(패링의 느낌)
	if page == "main" and _burst:
		_burst_t -= delta
		if _burst_t <= 0.0:
			_burst_t = 2.6
			_pop_burst()


# ───────────────────────── 첫 화면

func _build_main() -> void:
	_main = CenterContainer.new()
	_main.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(_main)
	var v := VBoxContainer.new()
	v.alignment = BoxContainer.ALIGNMENT_CENTER
	v.add_theme_constant_override("separation", 14)
	_main.add_child(v)

	# 로고: 글자마다 따로 튀게(PARRY 금색 · TO 흰색 · CARRY 주황)
	var logo_wrap := Control.new()
	logo_wrap.custom_minimum_size = Vector2(980, 132)
	v.add_child(logo_wrap)
	var logo := HBoxContainer.new()
	logo.alignment = BoxContainer.ALIGNMENT_CENTER
	logo.add_theme_constant_override("separation", 0)
	logo.set_anchors_preset(Control.PRESET_FULL_RECT)
	logo_wrap.add_child(logo)
	var word := 0
	for ch in LOGO:
		if ch == " ":
			word += 1
			var gap := Control.new()
			gap.custom_minimum_size = Vector2(30, 0)
			logo.add_child(gap)
			continue
		var holder := Control.new()
		var col: Color = [UiKit.GOLD, Color.WHITE, Color("ff9a4a")][word]
		var size := 64 if word == 1 else 96
		var l := Hud.lbl(ch, Hud.F_DISP, size, col, 30)
		l.add_theme_color_override("font_shadow_color", UiKit.INK)
		l.add_theme_constant_override("shadow_offset_y", 9)
		l.add_theme_constant_override("shadow_outline_size", 30)
		# 트리에 들어가기 전엔 Label 최소 크기가 0이라 글꼴 크기로 직접 잼(외곽선 두께 포함)
		var gs := Hud.F_DISP.get_string_size(ch, HORIZONTAL_ALIGNMENT_LEFT, -1, size)
		var ls := Vector2(gs.x + 26.0, Hud.F_DISP.get_height(size) + 22.0)
		l.size = ls
		l.position.x = -13.0   # 글자 칸은 글자 폭만큼(외곽선은 양옆으로 삐져나오게)
		l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		holder.custom_minimum_size = Vector2(gs.x, ls.y)
		holder.size_flags_vertical = Control.SIZE_SHRINK_END if word == 1 else Control.SIZE_SHRINK_CENTER
		holder.add_child(l)
		l.pivot_offset = ls * 0.5
		logo.add_child(holder)
		_letters.append(l)
	# '쨍!' 스티커(로고 오른쪽 위)
	_burst = UiKit.Burst.new()
	_burst.size = Vector2(150, 120)
	_burst.position = Vector2(900, -86)
	_burst.fill = Color("ff5a7a")
	_burst.spikes = 11
	logo_wrap.add_child(_burst)
	_burst_lbl = Hud.lbl("쨍!", Hud.F_DISP, 44, Color.WHITE, 12)
	_burst_lbl.size = _burst.size
	_burst_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_burst_lbl.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_burst.add_child(_burst_lbl)

	var rc := CenterContainer.new()
	v.add_child(rc)
	rc.add_child(UiKit.ribbon("패투캐  ·  던전 깊이 내려가며, 패링으로 살아남아라!", Color("b04dff"), 26, Color.WHITE, -2.0))

	var sp := Control.new()
	sp.custom_minimum_size = Vector2(0, 18)
	v.add_child(sp)
	var bc := VBoxContainer.new()
	bc.alignment = BoxContainer.ALIGNMENT_CENTER
	bc.add_theme_constant_override("separation", 14)
	var bcc := CenterContainer.new()
	bcc.add_child(bc)
	v.add_child(bcc)
	var start := UiKit.button("모험 시작", UiKit.ORANGE, 340, 84, 40)
	start.pressed.connect(func(): show_page("prep"))
	bc.add_child(start)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 14)
	bc.add_child(row)
	var set_b := UiKit.button("설정", UiKit.PURPLE, 163, 60, 28)
	set_b.pressed.connect(func(): hud.open_settings())
	row.add_child(set_b)
	var quit_b := UiKit.button("게임 종료", Color("4a4060"), 163, 60, 28)
	quit_b.pressed.connect(func(): get_tree().quit())
	row.add_child(quit_b)
	var foot := Hud.lbl("Enter  모험 시작     Esc  설정", Hud.F_BOLD, 17, Color("c9bfe6"), 6)
	foot.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(foot)


func _pop_burst() -> void:
	_burst.seed_k = randf() * TAU
	_burst.queue_redraw()
	_burst.pivot_offset = _burst.size * 0.5
	_burst.scale = Vector2.ONE * 0.2
	_burst.rotation_degrees = randf_range(-14.0, 8.0)
	var tw := _burst.create_tween()
	tw.tween_property(_burst, "scale", Vector2.ONE * 1.12, 0.12).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	tw.tween_property(_burst, "scale", Vector2.ONE, 0.1)
	# 로고 글자도 같이 움찔
	for l in _letters:
		var lt := l.create_tween()
		lt.tween_property(l, "scale", Vector2(1.12, 0.9), 0.05)
		lt.tween_property(l, "scale", Vector2.ONE, 0.25).set_trans(Tween.TRANS_ELASTIC).set_ease(Tween.EASE_OUT)


# ───────────────────────── 출발 준비(계열 고르기)

func _build_prep() -> void:
	_prep = CenterContainer.new()
	_prep.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(_prep)
	var v := VBoxContainer.new()
	v.alignment = BoxContainer.ALIGNMENT_CENTER
	v.add_theme_constant_override("separation", 16)
	_prep.add_child(v)
	var hc := CenterContainer.new()
	v.add_child(hc)
	hc.add_child(UiKit.ribbon("출발 준비  ·  검 계열 고르기", Color("b04dff"), 34, Color.WHITE, -2.0))
	var sub := Hud.lbl("계열은 이번 도전 내내 검이 싸우는 방식을 정해요. 고른 계열의 각인만 상자에서 나와요.", Hud.F_BOLD, 18, Color("e6dcf7"), 6)
	sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(sub)

	var area := Control.new()
	area.custom_minimum_size = Vector2(CARD.x * 5 + 18 * 4, CARD.y + 44)
	v.add_child(area)
	_cards_row = HBoxContainer.new()
	_cards_row.alignment = BoxContainer.ALIGNMENT_CENTER
	_cards_row.add_theme_constant_override("separation", 18)
	_cards_row.set_anchors_preset(Control.PRESET_FULL_RECT)
	area.add_child(_cards_row)
	for id in SwordStyle.ORDER:
		var b := _style_card(id)
		_cards_row.add_child(b)
		_style_btns[id] = b
	var pcc := CenterContainer.new()
	pcc.set_anchors_preset(Control.PRESET_FULL_RECT)
	pcc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	area.add_child(pcc)
	_practice = _build_practice()
	_practice.visible = false
	pcc.add_child(_practice)

	_desc = Hud.lbl("", Hud.F_BOLD, 18, Color("fff4d6"), 6)
	_desc.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_desc.custom_minimum_size = Vector2(900, 28)
	v.add_child(_desc)

	var bcc := CenterContainer.new()
	v.add_child(bcc)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 16)
	bcc.add_child(row)
	var back := UiKit.button("뒤로", UiKit.PURPLE, 150, 66, 28)
	back.pressed.connect(func(): show_page("main"))
	row.add_child(back)
	_practice_btn = UiKit.button("연습 설정", Color("4a4060"), 190, 66, 26)
	_practice_btn.pressed.connect(func(): open_practice(not _practice.visible))
	row.add_child(_practice_btn)
	var go := UiKit.button("출발!", UiKit.ORANGE, 260, 66, 34)
	go.pressed.connect(func():
		if on_start.is_valid():
			on_start.call())
	row.add_child(go)
	refresh()


func _style_card(id: String) -> Button:
	var d: Dictionary = SwordStyle.LIST[id]
	var col: Color = d["color"]
	var ready: bool = d["ready"]
	var b := Button.new()
	b.focus_mode = Control.FOCUS_NONE
	b.custom_minimum_size = CARD
	b.clip_contents = false
	b.pressed.connect(func(): _pick_style(id))
	b.mouse_entered.connect(func(): _desc.text = "%s  ·  %s%s" % [d["name"], d["role"], "" if ready else "   (다음 업데이트에서 열려요)"])
	UiKit.juicy(b, -1.5 if ready else 0.0)
	var v := VBoxContainer.new()
	v.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	v.offset_left = 14
	v.offset_right = -14
	v.offset_top = 16
	v.offset_bottom = -14
	v.add_theme_constant_override("separation", 8)
	v.mouse_filter = Control.MOUSE_FILTER_IGNORE
	b.add_child(v)
	# 동그란 표시(계열 첫 글자)
	var bc := CenterContainer.new()
	bc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	v.add_child(bc)
	var badge := PanelContainer.new()
	badge.custom_minimum_size = Vector2(92, 92)
	badge.add_theme_stylebox_override("panel", Hud.sb(col, 46, 5, UiKit.INK, 5))
	badge.mouse_filter = Control.MOUSE_FILTER_IGNORE
	bc.add_child(badge)
	var g := Hud.lbl(d["glyph"], Hud.F_DISP, 50, Color.WHITE, 12)
	g.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	g.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	badge.add_child(g)
	var n := Hud.lbl(d["name"], Hud.F_DISP, 32, Color.WHITE, 10)
	n.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(n)
	var r := Hud.lbl(d["role"], Hud.F_BOLD, 15, col.lightened(0.45), 4)
	r.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	r.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	r.custom_minimum_size = Vector2(CARD.x - 28, 0)
	v.add_child(r)
	for tg in d["tags"]:
		var tl := Hud.lbl("· " + tg, Hud.F_BOLD, 14, Color("e6dcf7"))
		tl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		v.add_child(tl)
	if not ready:
		# '준비 중' 도장
		var st := UiKit.ribbon("준비 중", Color("4a4060"), 24, Color("ffd84a"), -12.0)
		st.position = Vector2(-16, -12)   # 카드 모서리에 붙은 스티커(설명 글은 가리지 않게)
		b.add_child(st)
	return b


func _pick_style(id: String) -> void:
	if not SwordStyle.is_ready(id):
		Sfx.play("nope", 1.2, -6.0)
		var b: Button = _style_btns[id]
		var tw := b.create_tween()
		for i in 3:
			tw.tween_property(b, "rotation_degrees", 3.0 if i % 2 == 0 else -3.0, 0.04)
		tw.tween_property(b, "rotation_degrees", 0.0, 0.04)
		_desc.text = "%s 계열은 아직 만드는 중이에요. 다음 업데이트를 기다려 주세요!" % SwordStyle.name_of(id)
		return
	hud.title_style = id
	Sfx.play("glint", 1.3, -8.0)
	refresh()


func refresh() -> void:
	for id in _style_btns:
		var b: Button = _style_btns[id]
		var col := SwordStyle.color_of(id)
		var on: bool = hud.title_style == id
		var ready := SwordStyle.is_ready(id)
		var bg := col.darkened(0.62) if on else (Color("2a2238") if ready else Color("1e1828"))
		var edge := Color.WHITE if on else (col.darkened(0.1) if ready else Color("4a4060"))
		b.add_theme_stylebox_override("normal", Hud.sb(bg, 24, 6 if on else 4, edge, 8))
		b.add_theme_stylebox_override("hover", Hud.sb(bg.lightened(0.08), 24, 6 if on else 4, edge.lightened(0.2), 8))
		b.add_theme_stylebox_override("pressed", Hud.sb(bg.lightened(0.12), 24, 6, Color.WHITE, 3))
		b.modulate = Color.WHITE if ready else Color(0.78, 0.74, 0.86, 1.0)
	if _desc and _desc.text == "":
		var d: Dictionary = SwordStyle.LIST[hud.title_style]
		_desc.text = "%s  ·  %s" % [d["name"], d["role"]]


func show_page(p: String, sound: bool = true) -> void:
	page = p
	_main.visible = p == "main"
	_prep.visible = p == "prep"
	if p == "prep":
		open_practice(false)
		refresh()
	var shown: Control = _main if p == "main" else _prep
	shown.modulate.a = 0.0
	shown.create_tween().tween_property(shown, "modulate:a", 1.0, 0.18)
	if sound:
		Sfx.play("swoosh", 1.4, -8.0)


## Enter: 첫 화면 → 출발 준비 → 출발
func confirm() -> void:
	if page == "main":
		show_page("prep")
	elif on_start.is_valid():
		on_start.call()


## Esc: 출발 준비면 뒤로(연습 설정이 열려 있으면 그것부터 닫음). 처리했으면 true.
func back() -> bool:
	if page == "prep":
		if _practice.visible:
			open_practice(false)
		else:
			show_page("main")
		return true
	return false


# ───────────────────────── 연습 설정(시작 층 · 시작 유물)

func open_practice(on: bool) -> void:
	_practice.visible = on
	_cards_row.visible = not on
	_practice_btn.text = "계열 보기" if on else "연습 설정"
	if on:
		UiKit.stamp_in(_practice, 0.9, 0.0, 0.16)
		refresh_practice()


func _build_practice() -> PanelContainer:
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel", UiKit.card(Color(0.1, 0.07, 0.15, 0.94), Color("8a7fa8"), 22, 4, 8, 16))
	var pv := VBoxContainer.new()
	pv.add_theme_constant_override("separation", 10)
	panel.add_child(pv)
	var head := Hud.lbl("연습 설정  ·  원하는 층부터, 원하는 유물로 시작해 볼 수 있어요", Hud.F_BOLD, 17, Color("c9bfe6"), 5)
	head.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	pv.add_child(head)
	var fr := HBoxContainer.new()
	fr.alignment = BoxContainer.ALIGNMENT_CENTER
	fr.add_theme_constant_override("separation", 12)
	pv.add_child(fr)
	fr.add_child(Hud.lbl("시작 층", Hud.F_DISP, 26, Color("e6d2ff"), 8))
	var minus := _small("◀", UiKit.PURPLE, 56)
	minus.pressed.connect(func(): hud._title_set_floor(hud.title_floor - 1))
	fr.add_child(minus)
	_floor_lbl = Hud.lbl("", Hud.F_DISP, 32, Color.WHITE, 10)
	_floor_lbl.custom_minimum_size = Vector2(220, 0)
	_floor_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	fr.add_child(_floor_lbl)
	var plus := _small("▶", UiKit.PURPLE, 56)
	plus.pressed.connect(func(): hud._title_set_floor(hud.title_floor + 1))
	fr.add_child(plus)
	var qr := HBoxContainer.new()
	qr.alignment = BoxContainer.ALIGNMENT_CENTER
	qr.add_theme_constant_override("separation", 8)
	pv.add_child(qr)
	for q: int in [1, 2, 3, 4, 5, 6, 7, 12]:
		var boss := q % GameMain.BOSS_EVERY == 0
		var qb := _small("%s%s" % [GameMain.floor_name(q), " 보스" if boss else ""], Color("b04d6a") if boss else Color("4a4060"), 104 if boss else 66)
		qb.pressed.connect(func(): hud._title_set_floor(q))
		qr.add_child(qb)
	_relic_head = Hud.lbl("", Hud.F_BOLD, 19, Color("e6d2ff"), 6)
	_relic_head.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	pv.add_child(_relic_head)
	var rr := HBoxContainer.new()
	rr.alignment = BoxContainer.ALIGNMENT_CENTER
	rr.add_theme_constant_override("separation", 12)
	pv.add_child(rr)
	for id in Relics.ORDER:
		var rb := Button.new()
		rb.focus_mode = Control.FOCUS_NONE
		rb.custom_minimum_size = Vector2(124, 104)
		rb.icon = Relics.icon(id)
		rb.expand_icon = true
		rb.icon_alignment = HORIZONTAL_ALIGNMENT_CENTER
		rb.vertical_icon_alignment = VERTICAL_ALIGNMENT_TOP
		rb.add_theme_font_override("font", Hud.F_BOLD)
		rb.add_theme_font_size_override("font_size", 15)
		rb.add_theme_constant_override("icon_max_width", 52)
		for k in ["font_color", "font_hover_color", "font_pressed_color"]:
			rb.add_theme_color_override(k, Color.WHITE)
		rb.pressed.connect(func(): hud._title_toggle_relic(id))
		rb.mouse_entered.connect(func(): _relic_desc.text = Relics.name_of(id) + " · " + Relics.LIST[id]["desc"])
		UiKit.juicy(rb, 0.0)
		rr.add_child(rb)
		_relic_btns[id] = rb
	_relic_desc = Hud.lbl("", Hud.F_BOLD, 15, Color("c8bedd"))
	_relic_desc.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_relic_desc.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_relic_desc.custom_minimum_size = Vector2(700, 22)
	pv.add_child(_relic_desc)
	return panel


func _small(text: String, color: Color, w: int) -> Button:
	var b := Button.new()
	b.text = text
	b.custom_minimum_size = Vector2(w, 42)
	b.focus_mode = Control.FOCUS_NONE
	b.add_theme_font_override("font", Hud.F_BOLD)
	b.add_theme_font_size_override("font_size", 19)
	for k in ["font_color", "font_hover_color", "font_pressed_color"]:
		b.add_theme_color_override(k, Color.WHITE)
	b.add_theme_stylebox_override("normal", Hud.sb(color, 12, 3, UiKit.INK, 4))
	b.add_theme_stylebox_override("hover", Hud.sb(color.lightened(0.18), 12, 3, UiKit.INK, 4))
	b.add_theme_stylebox_override("pressed", Hud.sb(color.darkened(0.08), 12, 3, UiKit.INK, 1))
	UiKit.juicy(b, 0.0)
	return b


func refresh_practice() -> void:
	if _floor_lbl == null:
		return
	var f := hud.title_floor
	var boss := f % GameMain.BOSS_EVERY == 0
	_floor_lbl.text = "%s%s" % [GameMain.floor_name(f), " · 보스" if boss else ""]
	_floor_lbl.add_theme_color_override("font_color", Color("ff8aa8") if boss else Color.WHITE)
	var k := Hud.slots_for(f)
	_relic_head.text = "시작 유물  %d / %d칸   (발동 최대 2 · 지속 최대 2)" % [hud.title_relics.size(), k]
	for id in _relic_btns:
		var rb: Button = _relic_btns[id]
		var on := hud.title_relics.has(id)
		var c := Relics.color_of(id)
		var base := c.darkened(0.45) if on else Color("2a2238")
		rb.add_theme_stylebox_override("normal", Hud.sb(base, 16, 5 if on else 3, c if on else Color("5a5070"), 4, 8))
		rb.add_theme_stylebox_override("hover", Hud.sb(base.lightened(0.12), 16, 5 if on else 3, c, 4, 8))
		rb.add_theme_stylebox_override("pressed", Hud.sb(base.lightened(0.05), 16, 5, c, 1, 8))
		rb.modulate = Color.WHITE if on else Color(1, 1, 1, 0.75)
		rb.text = "%s\n%s%s" % [Relics.name_of(id), Relics.TYPE_NAME[Relics.type_of(id)], "  ✔" if on else ""]
	# 연습 설정이 기본값이 아니면 버튼에 표시(출발할 때 잊지 않게)
	if _practice_btn and not _practice.visible:
		var custom := f != 1 or not hud.title_relics.is_empty()
		_practice_btn.text = "연습 설정 ●" if custom else "연습 설정"
