class_name PauseMenu
extends Control
## 게임 중 Esc: 일시정지 메뉴(만화풍). 열려 있는 동안 게임은 멈춥니다.
## 왼쪽 = [계속하기] [다시 시작] [설정] [조작법] [처음 화면으로], 오른쪽 = 고른 칸의 내용.
## - 요약: 지금 층 · 처치 · 패링 · 최고 연속 패링 · 지금 검
## - 설정: 소리 · 마우스 감도 · 화면 흔들림 · 전체 화면(SettingsPanel을 안에 끼움)
## - 조작법: 키 + 빛 색깔 규칙
## 다시 시작 / 처음 화면은 한 번 더 물어봅니다(진행 중인 도전이 사라지므로).

var G: GameMain
var tab := "summary"
var _body: Control
var _tab_btns := {}
var _confirm: Control
var settings: SettingsPanel   # 설정 칸이 열려 있을 때(테스트에서 씀)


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
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 6)
	cc.add_child(v)
	# 머리띠: "잠깐!" 별 + 리본
	var head := HBoxContainer.new()
	head.add_theme_constant_override("separation", -18)
	v.add_child(head)
	var burst := UiKit.Burst.new()
	burst.custom_minimum_size = Vector2(130, 104)
	burst.fill = UiKit.GOLD
	burst.spikes = 10
	head.add_child(burst)
	var bl := Hud.lbl("잠깐!", Hud.F_DISP, 34, UiKit.INK)
	bl.set_anchors_preset(Control.PRESET_FULL_RECT)
	bl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	bl.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	burst.add_child(bl)
	var rib := UiKit.ribbon("일시정지", Color("b04dff"), 34, Color.WHITE, -3.0)
	rib.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	head.add_child(rib)

	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel", UiKit.card(UiKit.PANEL, UiKit.GOLD, 28, 5, 10, 22))
	v.add_child(panel)
	var body := HBoxContainer.new()
	body.add_theme_constant_override("separation", 22)
	panel.add_child(body)
	var left := VBoxContainer.new()
	left.add_theme_constant_override("separation", 12)
	body.add_child(left)
	var cont := UiKit.button("계속하기", UiKit.ORANGE, 240, 70, 32)
	cont.pressed.connect(func(): G.hud.close_pause())
	left.add_child(cont)
	for t in [["summary", "지금 상황"], ["settings", "설정"], ["controls", "조작법"]]:
		var b := UiKit.button(t[1], UiKit.PURPLE, 240, 54, 24)
		var key: String = t[0]
		b.pressed.connect(func(): show_tab(key))
		left.add_child(b)
		_tab_btns[key] = b
	var sp := Control.new()
	sp.size_flags_vertical = Control.SIZE_EXPAND_FILL
	left.add_child(sp)
	var rs := UiKit.button("다시 시작", Color("b04d6a"), 240, 54, 24)
	rs.pressed.connect(func(): _ask("처음부터 다시 시작할까요?", "지금 도전은 사라지고 같은 출발 준비로 다시 시작해요.", "다시 시작", func(): G.restart_run()))
	left.add_child(rs)
	var tt := UiKit.button("처음 화면으로", Color("4a4060"), 240, 54, 24)
	tt.pressed.connect(func(): _ask("처음 화면으로 갈까요?", "지금 도전은 사라져요.", "처음 화면으로", func(): G.quit_to_title()))
	left.add_child(tt)

	_body = Control.new()
	_body.custom_minimum_size = Vector2(640, 430)
	body.add_child(_body)
	var hint := Hud.lbl("Esc  계속하기", Hud.F_BOLD, 16, Color("c9bfe6"), 5)
	hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	v.add_child(hint)
	UiKit.stamp_in(panel, 0.86, 0.0, 0.18)
	UiKit.stamp_in(burst, 1.6, -8.0, 0.25)
	show_tab("summary", false)


func show_tab(t: String, sound: bool = true) -> void:
	tab = t
	settings = null
	for c in _body.get_children():
		c.queue_free()
	for k in _tab_btns:
		var b: Button = _tab_btns[k]
		var on: bool = k == t
		var c := Color("b04dff") if on else UiKit.PURPLE
		b.add_theme_stylebox_override("normal", Hud.sb(c, 24, 5 if on else 4, Color.WHITE if on else UiKit.INK, 8))
	match t:
		"settings":
			settings = SettingsPanel.new()
			settings.embedded = true
			_body.add_child(settings)
		"controls":
			_body.add_child(_controls())
		_:
			_body.add_child(_summary())
	if sound:
		Sfx.play("click", 1.2, -6.0)


func _summary() -> Control:
	var v := VBoxContainer.new()
	v.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	v.add_theme_constant_override("separation", 14)
	var fl := Hud.lbl(GameMain.floor_name(G.floor_n) + ("  ·  보스" if G.is_boss_floor() else ""), Hud.F_DISP, 56, Color.WHITE, 16)
	v.add_child(fl)
	v.add_child(Hud.lbl("검  ·  " + SwordStyle.name_of(G.hud.title_style), Hud.F_BOLD, 20, SwordStyle.color_of(G.hud.title_style).lightened(0.2), 6))
	var grid := GridContainer.new()
	grid.columns = 2
	grid.add_theme_constant_override("h_separation", 14)
	grid.add_theme_constant_override("v_separation", 14)
	v.add_child(grid)
	var hp := G.player.hp
	for s in [["처치", str(G.stats["kills"]), Color("ff9a4a")], ["패링", str(G.stats["parry"]), UiKit.GOLD],
			["최고 연속 패링", "×%d" % int(G.stats.get("best_chain", 0)), Color("6ad1ff")], ["체력", "%d / %d" % [hp, Player.MAX_HP], Color("ff7a9a")]]:
		grid.add_child(_chip(s[0], s[1], s[2]))
	var tip := Hud.lbl("빨간 빛은 패링, 노란 빛은 회피!  패링에 성공해야 강한 공격이 열려요.", Hud.F_BOLD, 17, Color("c9bfe6"), 5)
	tip.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	tip.custom_minimum_size = Vector2(620, 0)
	v.add_child(tip)
	return v


func _chip(title: String, value: String, col: Color) -> Control:
	var p := PanelContainer.new()
	p.custom_minimum_size = Vector2(300, 0)
	p.add_theme_stylebox_override("panel", Hud.sb(col.darkened(0.72), 18, 4, col, 6, 12))
	var h := VBoxContainer.new()
	h.add_theme_constant_override("separation", 0)
	p.add_child(h)
	h.add_child(Hud.lbl(title, Hud.F_BOLD, 17, col.lightened(0.3)))
	h.add_child(Hud.lbl(value, Hud.F_DISP, 38, Color.WHITE, 10))
	return p


## 조작법(Hud의 조작법 카드와 같은 내용)
func _controls() -> Control:
	var v := VBoxContainer.new()
	v.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	v.add_theme_constant_override("separation", 8)
	for row in Hud.CONTROLS:
		var h := HBoxContainer.new()
		h.add_theme_constant_override("separation", 12)
		v.add_child(h)
		var key := PanelContainer.new()
		key.custom_minimum_size = Vector2(190, 0)
		key.add_theme_stylebox_override("panel", Hud.sb(UiKit.CREAM, 10, 3, UiKit.INK, 4, 4))
		var kl := Hud.lbl(row[0], Hud.F_BOLD, 18, UiKit.INK)
		kl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		key.add_child(kl)
		h.add_child(key)
		var dl := Hud.lbl(row[1], Hud.F_BOLD, 19, Color.WHITE, 4)
		dl.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		h.add_child(dl)
	var sp := Control.new()
	sp.custom_minimum_size = Vector2(0, 6)
	v.add_child(sp)
	v.add_child(Hud.color_legend(17))
	return v


## 다시 묻기(게임 안에서 뜨는 작은 창: 브라우저 창 아님)
func _ask(title: String, sub: String, yes_text: String, yes: Callable) -> void:
	if _confirm:
		_confirm.queue_free()
	Sfx.play("nope", 1.4, -10.0)
	_confirm = Control.new()
	_confirm.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(_confirm)
	var dim := ColorRect.new()
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	dim.color = Color(0.02, 0.01, 0.04, 0.55)
	_confirm.add_child(dim)
	var cc := CenterContainer.new()
	cc.set_anchors_preset(Control.PRESET_FULL_RECT)
	cc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_confirm.add_child(cc)
	var p := PanelContainer.new()
	p.add_theme_stylebox_override("panel", UiKit.card(Color("2e2240"), Color("ff7a8a"), 26, 5, 10, 26))
	cc.add_child(p)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 14)
	p.add_child(v)
	var t := Hud.lbl(title, Hud.F_DISP, 38, Color.WHITE, 12)
	t.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(t)
	var s := Hud.lbl(sub, Hud.F_BOLD, 19, Color("e6dcf7"), 5)
	s.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(s)
	var bc := CenterContainer.new()
	v.add_child(bc)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 14)
	bc.add_child(row)
	var no := UiKit.button("아니요", UiKit.PURPLE, 170, 60, 26)
	no.pressed.connect(func():
		_confirm.queue_free()
		_confirm = null)
	row.add_child(no)
	var ok := UiKit.button(yes_text, Color("e0506a"), 230, 60, 26)
	ok.pressed.connect(yes)
	row.add_child(ok)
	UiKit.stamp_in(p, 1.25, -2.0, 0.2)


## Esc: 다시 묻는 창이 떠 있으면 그것만 닫음. 처리했으면 true.
func back() -> bool:
	if _confirm:
		_confirm.queue_free()
		_confirm = null
		return true
	return false
