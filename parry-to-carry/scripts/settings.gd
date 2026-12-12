class_name SettingsPanel
extends Control
## 소리 설정 창: 전체 소리 · 효과음 · 공격 경고음 음량 막대와 '모두 끄기'.
## Esc(게임 중) 또는 타이틀 화면의 '소리 설정' 버튼으로 엽니다. 열려 있는 동안 게임은 멈춥니다.
## 바꾼 값은 바로 적용되고 user://settings.cfg에 저장되어 다음 실행에도 유지됩니다.

const INK := Hud.INK
const GOLD := Hud.GOLD
const SAMPLE := {"Master": "parry", "SFX": "slash", "Cue": "glint"}

var sliders := {}
var pct_lbls := {}
var mute_btn: Button
var _sample_t := 0.0


func _ready() -> void:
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
	panel.add_theme_stylebox_override("panel", Hud.sb(Color("241c33"), 28, 4, GOLD, 8, 26))
	panel.custom_minimum_size = Vector2(620, 0)
	cc.add_child(panel)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 18)
	panel.add_child(v)

	var head := HBoxContainer.new()
	v.add_child(head)
	head.add_child(Hud.lbl("소리 설정", Hud.F_DISP, 40, GOLD, 12))
	var sp := Control.new()
	sp.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	head.add_child(sp)
	var close := Hud.big_button("닫기 (Esc)", Color("6a5f82"), 170)
	close.custom_minimum_size.y = 52
	close.add_theme_font_size_override("font_size", 24)
	close.pressed.connect(func(): GameMain.I.hud.close_settings())
	head.add_child(close)

	for bus in ["Master", "SFX", "Cue"]:
		_slider_row(v, bus)
	var note := Hud.lbl("공격 경고음 = 적이 공격하기 직전의 '팅'(빨강) · '두웅'(노랑)과 기 모으는 소리", Hud.F_BOLD, 15, Color("9a90ad"))
	v.add_child(note)

	mute_btn = Button.new()
	mute_btn.focus_mode = Control.FOCUS_NONE
	mute_btn.custom_minimum_size = Vector2(0, 56)
	mute_btn.add_theme_font_override("font", Hud.F_BOLD)
	mute_btn.add_theme_font_size_override("font_size", 22)
	mute_btn.pressed.connect(_toggle_mute)
	v.add_child(mute_btn)
	_refresh_mute()


func _slider_row(parent: Control, bus: String) -> void:
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 16)
	parent.add_child(row)
	var name_l := Hud.lbl(Sfx.BUS_NAMES[bus], Hud.F_BOLD, 22, Color.WHITE)
	name_l.custom_minimum_size.x = 150
	row.add_child(name_l)
	var s := HSlider.new()
	s.min_value = 0
	s.max_value = 100
	s.step = 5
	s.value = roundf(float(Sfx.vol[bus]) * 100.0)
	s.focus_mode = Control.FOCUS_NONE
	s.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	s.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	s.custom_minimum_size = Vector2(300, 32)
	s.add_theme_stylebox_override("slider", Hud.sb(Color("3a3150"), 8, 2, Color("6a5f82")))
	var fill := Hud.sb(GOLD, 8)
	s.add_theme_stylebox_override("grabber_area", fill)
	s.add_theme_stylebox_override("grabber_area_highlight", fill)
	s.add_theme_icon_override("grabber", _knob(Color.WHITE))
	s.add_theme_icon_override("grabber_highlight", _knob(Color("fff3c0")))
	s.value_changed.connect(_on_slide.bind(bus))
	row.add_child(s)
	var pl := Hud.lbl("%d%%" % int(s.value), Hud.F_DISP, 24, GOLD)
	pl.custom_minimum_size.x = 70
	pl.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	row.add_child(pl)
	sliders[bus] = s
	pct_lbls[bus] = pl


func _knob(c: Color) -> ImageTexture:
	var img := Image.create(26, 26, false, Image.FORMAT_RGBA8)
	for y in 26:
		for x in 26:
			var d := Vector2(x - 12.5, y - 12.5).length()
			if d <= 12.5:
				img.set_pixel(x, y, INK if d > 9.5 else c)
	return ImageTexture.create_from_image(img)


func _on_slide(value: float, bus: String) -> void:
	Sfx.set_volume(bus, value / 100.0)
	(pct_lbls[bus] as Label).text = "%d%%" % int(value)
	# 바꾼 음량을 바로 들어볼 수 있게 짧게 들려줌(너무 자주는 X)
	var now := Time.get_ticks_msec() / 1000.0
	if now - _sample_t > 0.18:
		_sample_t = now
		Sfx.play(SAMPLE[bus], 1.0, -4.0)


func _toggle_mute() -> void:
	Sfx.set_muted(not Sfx.muted)
	_refresh_mute()
	if not Sfx.muted:
		Sfx.play("click")


func _refresh_mute() -> void:
	mute_btn.text = "소리 켜기" if Sfx.muted else "모두 끄기"
	var c := Color("ff7a3c") if Sfx.muted else Color("3a3150")
	mute_btn.add_theme_stylebox_override("normal", Hud.sb(c, 16, 3, Color("6a5f82")))
	mute_btn.add_theme_stylebox_override("hover", Hud.sb(c.lightened(0.12), 16, 3, Color("8a7fa0")))
	mute_btn.add_theme_stylebox_override("pressed", Hud.sb(c.darkened(0.1), 16, 3, Color("6a5f82")))
	for k in ["font_color", "font_hover_color", "font_pressed_color"]:
		mute_btn.add_theme_color_override(k, Color.WHITE)
