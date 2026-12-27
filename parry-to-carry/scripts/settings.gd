class_name SettingsPanel
extends Control
## 설정: 소리(전체 · 효과음 · 공격 경고음, 모두 끄기) + 게임(마우스 감도 · 화면 흔들림 · 전체 화면).
## - 혼자 뜨는 창(시작 화면 · 쓰러짐 화면에서 Esc / '설정' 버튼): embedded = false
## - 일시정지 메뉴 안의 '설정' 칸: embedded = true (어둡게 덮기 · 닫기 버튼 없음)
## 바꾼 값은 바로 적용되고 user://settings.cfg에 저장되어 다음 실행에도 유지됩니다.

const INK := Hud.INK
const GOLD := Hud.GOLD
const SAMPLE := {"Master": "clash", "SFX": "slash", "Cue": "glint"}
const GAME_PATH := "user://settings.cfg"

## 게임 설정(어디서나 읽음): 마우스 감도 배율, 화면 흔들림 배율
static var mouse_sens := 1.0
static var shake_k := 1.0
static var _loaded := false

var embedded := false
var sliders := {}
var pct_lbls := {}
var mute_btn: Button
var full_btn: Button
var _sample_t := 0.0


static func load_game_settings() -> void:
	if _loaded:
		return
	_loaded = true
	var cf := ConfigFile.new()
	if cf.load(GAME_PATH) == OK:
		mouse_sens = clampf(float(cf.get_value("game", "mouse_sens", 1.0)), 0.3, 2.5)
		shake_k = clampf(float(cf.get_value("game", "shake", 1.0)), 0.0, 1.0)


static func save_game_settings() -> void:
	var cf := ConfigFile.new()
	cf.load(GAME_PATH)   # 소리 설정(audio 칸)은 그대로 두고 game 칸만 바꿈
	cf.set_value("game", "mouse_sens", mouse_sens)
	cf.set_value("game", "shake", shake_k)
	cf.save(GAME_PATH)


func _ready() -> void:
	load_game_settings()
	process_mode = Node.PROCESS_MODE_ALWAYS
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 14)
	if embedded:
		set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		add_child(v)
		v.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	else:
		set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		var dim := ColorRect.new()
		dim.set_anchors_preset(Control.PRESET_FULL_RECT)
		dim.color = Color(0.03, 0.02, 0.06, 0.62)
		add_child(dim)
		var cc := CenterContainer.new()
		cc.set_anchors_preset(Control.PRESET_FULL_RECT)
		cc.mouse_filter = Control.MOUSE_FILTER_IGNORE
		add_child(cc)
		var panel := PanelContainer.new()
		panel.add_theme_stylebox_override("panel", UiKit.card(UiKit.PANEL, GOLD, 28, 5, 10, 26))
		panel.custom_minimum_size = Vector2(660, 0)
		cc.add_child(panel)
		panel.add_child(v)
		var head := HBoxContainer.new()
		v.add_child(head)
		head.add_child(UiKit.ribbon("설정", Color("b04dff"), 34, Color.WHITE, -3.0))
		var sp := Control.new()
		sp.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		head.add_child(sp)
		var close := UiKit.button("닫기  Esc", UiKit.PURPLE, 170, 52, 24)
		close.pressed.connect(func(): GameMain.I.hud.close_settings())
		head.add_child(close)
		UiKit.stamp_in(panel, 0.85, 0.0, 0.18)

	v.add_child(_section("소리"))
	for bus in ["Master", "SFX", "Cue"]:
		_slider_row(v, bus, Sfx.BUS_NAMES[bus], roundf(float(Sfx.vol[bus]) * 100.0), 0, 100, 5, "%d%%")
	var note := Hud.lbl("공격 경고음 = 적이 공격하기 직전의 '팅'(빨강) · '두웅'(노랑)과 기 모으는 소리", Hud.F_BOLD, 14, Color("9a90ad"))
	v.add_child(note)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 12)
	v.add_child(row)
	mute_btn = _toggle_button()
	mute_btn.pressed.connect(_toggle_mute)
	row.add_child(mute_btn)
	full_btn = _toggle_button()
	full_btn.pressed.connect(_toggle_full)
	row.add_child(full_btn)

	v.add_child(_section("조작 · 화면"))
	_slider_row(v, "mouse", "마우스 감도", roundf(mouse_sens * 100.0), 30, 250, 10, "%d%%")
	_slider_row(v, "shake", "화면 흔들림", roundf(shake_k * 100.0), 0, 100, 10, "%d%%")
	_refresh_toggles()


func _section(text: String) -> Control:
	var h := HBoxContainer.new()
	h.add_theme_constant_override("separation", 10)
	var l := Hud.lbl(text, Hud.F_DISP, 24, GOLD, 8)
	h.add_child(l)
	var line := Panel.new()
	line.custom_minimum_size = Vector2(0, 4)
	line.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	line.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	line.add_theme_stylebox_override("panel", Hud.sb(Color("4a4060"), 2))
	line.mouse_filter = Control.MOUSE_FILTER_IGNORE
	h.add_child(line)
	return h


func _toggle_button() -> Button:
	var b := Button.new()
	b.focus_mode = Control.FOCUS_NONE
	b.custom_minimum_size = Vector2(0, 52)
	b.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	b.add_theme_font_override("font", Hud.F_BOLD)
	b.add_theme_font_size_override("font_size", 21)
	for k in ["font_color", "font_hover_color", "font_pressed_color"]:
		b.add_theme_color_override(k, Color.WHITE)
	UiKit.juicy(b, 0.0)
	return b


func _slider_row(parent: Control, key: String, title: String, value: float, lo: float, hi: float, step: float, fmt: String) -> void:
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 16)
	parent.add_child(row)
	var name_l := Hud.lbl(title, Hud.F_BOLD, 21, Color.WHITE)
	name_l.custom_minimum_size.x = 150
	row.add_child(name_l)
	var s := HSlider.new()
	s.min_value = lo
	s.max_value = hi
	s.step = step
	s.value = value
	s.focus_mode = Control.FOCUS_NONE
	s.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	s.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	s.custom_minimum_size = Vector2(280, 32)
	s.add_theme_stylebox_override("slider", Hud.sb(Color("3a3150"), 8, 3, INK))
	var fill := Hud.sb(GOLD, 8, 3, INK)
	s.add_theme_stylebox_override("grabber_area", fill)
	s.add_theme_stylebox_override("grabber_area_highlight", fill)
	s.add_theme_icon_override("grabber", _knob(Color.WHITE))
	s.add_theme_icon_override("grabber_highlight", _knob(Color("fff3c0")))
	s.value_changed.connect(_on_slide.bind(key, fmt))
	row.add_child(s)
	var pl := Hud.lbl(fmt % int(s.value), Hud.F_DISP, 24, GOLD, 6)
	pl.custom_minimum_size.x = 76
	pl.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	row.add_child(pl)
	sliders[key] = s
	pct_lbls[key] = pl


func _knob(c: Color) -> ImageTexture:
	var img := Image.create(28, 28, false, Image.FORMAT_RGBA8)
	for y in 28:
		for x in 28:
			var d := Vector2(x - 13.5, y - 13.5).length()
			if d <= 13.5:
				img.set_pixel(x, y, INK if d > 9.5 else c)
	return ImageTexture.create_from_image(img)


func _on_slide(value: float, key: String, fmt: String) -> void:
	(pct_lbls[key] as Label).text = fmt % int(value)
	var now := Time.get_ticks_msec() / 1000.0
	var sample := now - _sample_t > 0.18
	if sample:
		_sample_t = now
	match key:
		"mouse":
			mouse_sens = value / 100.0
			save_game_settings()
		"shake":
			shake_k = value / 100.0
			save_game_settings()
			if sample and is_instance_valid(GameMain.I):
				GameMain.I.add_shake(0.35)   # 바꾼 세기를 바로 느껴 보게
		_:
			Sfx.set_volume(key, value / 100.0)
			# 바꾼 음량을 바로 들어볼 수 있게 짧게 들려줌(너무 자주는 X)
			if sample:
				Sfx.play(SAMPLE[key], 1.0, -4.0)


func _toggle_mute() -> void:
	Sfx.set_muted(not Sfx.muted)
	_refresh_toggles()
	if not Sfx.muted:
		Sfx.play("click")


func _toggle_full() -> void:
	var full := DisplayServer.window_get_mode() == DisplayServer.WINDOW_MODE_FULLSCREEN
	DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_WINDOWED if full else DisplayServer.WINDOW_MODE_FULLSCREEN)
	_refresh_toggles()
	Sfx.play("click")


func _style_toggle(b: Button, on: bool, on_col: Color) -> void:
	var c := on_col if on else Color("3a3150")
	b.add_theme_stylebox_override("normal", Hud.sb(c, 16, 3, INK, 5))
	b.add_theme_stylebox_override("hover", Hud.sb(c.lightened(0.12), 16, 3, INK, 5))
	b.add_theme_stylebox_override("pressed", Hud.sb(c.darkened(0.1), 16, 3, INK, 2))


func _refresh_toggles() -> void:
	mute_btn.text = "소리 켜기" if Sfx.muted else "소리 모두 끄기"
	_style_toggle(mute_btn, Sfx.muted, Color("ff7a3c"))
	var full := DisplayServer.window_get_mode() == DisplayServer.WINDOW_MODE_FULLSCREEN
	full_btn.text = "창 모드로" if full else "전체 화면"
	_style_toggle(full_btn, full, Color("4a8a6a"))
