class_name UiKit
extends RefCounted
## 만화풍 UI 도구: 두꺼운 잉크 테두리 + 아래로 떨어지는 그림자, 눌리는 맛이 있는 버튼,
## 별 모양 터짐(쨍!), 해 모양 빛줄기, 기울어진 리본 띠.
## 화면(Hud · 시작 화면 · 일시정지 · 설정 · 카드)이 모두 같은 모양을 쓰도록 여기 모아 둡니다.

const INK := Color("2a2138")
const GOLD := Color("ffd84a")
const CREAM := Color("fff4d6")
const ORANGE := Color("ff7a3c")
const PURPLE := Color("6a5f82")
const PANEL := Color("241c33")


## 둥근 판: 두꺼운 잉크 테두리 + 아래쪽만 두꺼운 테두리(만화풍 그림자)
static func card(bg: Color, edge: Color = INK, r: int = 22, bw: int = 4, drop: int = 8, pad: int = 0) -> StyleBoxFlat:
	return Hud.sb(bg, r, bw, edge, drop, pad)


## 누르는 맛이 있는 버튼: 올리면 살짝 커지며 기울고, 누르면 납작해졌다가 튕겨 돌아옴.
static func juicy(b: Button, tilt_deg: float = -2.0) -> void:
	b.pivot_offset = b.size * 0.5
	b.resized.connect(func(): b.pivot_offset = b.size * 0.5)
	b.mouse_entered.connect(func():
		if b.disabled:
			return
		var tw := b.create_tween().set_parallel()
		tw.tween_property(b, "scale", Vector2.ONE * 1.06, 0.12).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
		tw.tween_property(b, "rotation_degrees", tilt_deg, 0.12)
		Sfx.play("click", 1.8, -16.0))
	b.mouse_exited.connect(func():
		var tw := b.create_tween().set_parallel()
		tw.tween_property(b, "scale", Vector2.ONE, 0.12)
		tw.tween_property(b, "rotation_degrees", 0.0, 0.12))
	b.button_down.connect(func():
		b.create_tween().tween_property(b, "scale", Vector2(1.1, 0.9), 0.05))
	b.button_up.connect(func():
		b.create_tween().tween_property(b, "scale", Vector2.ONE * 1.06, 0.18).set_trans(Tween.TRANS_ELASTIC).set_ease(Tween.EASE_OUT))


## 큰 버튼(글자 테두리 + 아래 그림자) + 누르는 맛
static func button(text: String, color: Color, w: int = 280, h: int = 74, font_size: int = 34) -> Button:
	var b := Hud.big_button(text, color, w)
	b.custom_minimum_size.y = h
	b.add_theme_font_size_override("font_size", font_size)
	b.add_theme_stylebox_override("disabled", Hud.sb(color.darkened(0.45), 24, 4, INK, 8))
	b.add_theme_color_override("font_disabled_color", Color(1, 1, 1, 0.45))
	juicy(b)
	return b


## 기울어진 리본 띠 위의 글자
static func ribbon(text: String, bg: Color, size: int = 22, fg: Color = Color.WHITE, tilt_deg: float = -2.5) -> PanelContainer:
	var p := PanelContainer.new()
	p.add_theme_stylebox_override("panel", Hud.sb(bg, 10, 3, INK, 4, 0))
	var m := MarginContainer.new()
	for side in ["left", "right"]:
		m.add_theme_constant_override("margin_" + side, 18)
	for side in ["top", "bottom"]:
		m.add_theme_constant_override("margin_" + side, 4)
	p.add_child(m)
	var l := Hud.lbl(text, Hud.F_DISP, size, fg, 8)
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	m.add_child(l)
	p.rotation_degrees = tilt_deg
	p.resized.connect(func(): p.pivot_offset = p.size * 0.5)
	p.mouse_filter = Control.MOUSE_FILTER_IGNORE
	return p


## 도장 찍듯 튀어나오기(크게 → 제자리, 살짝 기울기)
static func stamp_in(c: Control, from_scale: float = 1.8, tilt_deg: float = 0.0, dur: float = 0.22) -> Tween:
	c.pivot_offset = c.size * 0.5
	# 아직 배치 전이면(크기 0) 크기가 정해질 때 가운데로 다시 맞춤
	c.resized.connect(func(): c.pivot_offset = c.size * 0.5, CONNECT_ONE_SHOT)
	c.scale = Vector2.ONE * from_scale
	c.rotation_degrees = tilt_deg * 2.5
	c.modulate.a = 0.0
	var tw := c.create_tween().set_parallel()
	tw.set_ignore_time_scale(true)
	tw.tween_property(c, "scale", Vector2.ONE, dur).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	tw.tween_property(c, "rotation_degrees", tilt_deg, dur).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	tw.tween_property(c, "modulate:a", 1.0, dur * 0.4)
	return tw


## 별 모양 터짐(만화의 '쾅!' 배경). size 안에 꽉 차게 그림.
class Burst extends Control:
	var fill := Color("ffd84a")
	var edge := Color("2a2138")
	var spikes := 12
	var inner := 0.62
	var edge_w := 5.0
	var seed_k := 0.0

	func _init() -> void:
		mouse_filter = Control.MOUSE_FILTER_IGNORE
		seed_k = randf() * TAU

	func _draw() -> void:
		var c := size * 0.5
		var rx := size.x * 0.5 - edge_w
		var ry := size.y * 0.5 - edge_w
		var pts := PackedVector2Array()
		var n := spikes * 2
		for i in n:
			var a := TAU * i / n + seed_k
			var k := 1.0 if i % 2 == 0 else inner
			# 가시 길이를 조금씩 다르게(손으로 그린 느낌)
			if i % 2 == 0:
				k *= 0.86 + 0.14 * absf(sin(seed_k * 3.0 + i * 1.7))
			pts.append(c + Vector2(cos(a) * rx, sin(a) * ry) * k)
		draw_colored_polygon(pts, fill)
		pts.append(pts[0])
		draw_polyline(pts, edge, edge_w, true)


## 해 모양 빛줄기(천천히 돎). 시작 화면 로고 뒤.
class Rays extends Control:
	var col := Color(1.0, 0.85, 0.3, 0.10)
	var count := 16
	var speed := 0.08
	var _t := 0.0

	func _init() -> void:
		mouse_filter = Control.MOUSE_FILTER_IGNORE

	func _process(delta: float) -> void:
		_t += delta
		queue_redraw()

	func _draw() -> void:
		var c := size * 0.5
		var r := size.length()
		for i in count:
			var a0 := TAU * i / count + _t * speed
			var a1 := a0 + TAU / count * 0.5
			draw_colored_polygon(PackedVector2Array([c, c + Vector2(cos(a0), sin(a0)) * r, c + Vector2(cos(a1), sin(a1)) * r]), col)
