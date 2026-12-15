class_name Minimap
extends Control
## 오른쪽 위 미니맵: 지금 층의 모양(방·복도·준비방)과 적 위치(빨간 점), 플레이어(화살표), 출구·보상 상자.
## 북쪽이 위(지도 고정). 지도 모양은 층이 바뀔 때 한 번 그림으로 만들어 두고, 점들만 자주 다시 그림.

const MAX_PX := 210.0           # 미니맵 한 변 최대 크기(px)
const PAD := 10.0
const FLOOR_COL := Color("6a5c8c")
const PREP_COL := Color("4a4068")
const CHEST_ROOM_COL := Color("7a6a4a")   # 상자방(적이 생기지 않는 방): 따뜻한 색
const EDGE_COL := Color("c9b8ff")
const BG_COL := Color(0.08, 0.06, 0.13, 0.72)
const ENEMY_COL := Color("ff4d6a")
const PLAYER_COL := Color("ffffff")
const EXIT_OPEN := Color("6fe3ff")
const EXIT_SHUT := Color("8a7fa0")
const CHEST_COL := Color("ffcf4a")

var _tex: ImageTexture
var _s := 4.0                   # 한 칸 = 몇 px
var _D: Dungeon
var _redraw_t := 0.0


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	anchor_left = 1.0
	anchor_right = 1.0
	visible = false


## 층이 바뀔 때: 바닥 칸을 그림으로 만들어 둠(가장자리는 밝은 선)
func build(D: Dungeon) -> void:
	_D = D
	if D == null or D.gw <= 0:
		visible = false
		return
	var si := clampi(int(floor((MAX_PX - PAD * 2.0) / float(maxi(D.gw, D.gh)))), 3, 12)
	_s = float(si)
	var w := D.gw * si
	var h := D.gh * si
	var img := Image.create(w, h, false, Image.FORMAT_RGBA8)
	img.fill(Color(0, 0, 0, 0))
	for y in D.gh:
		for x in D.gw:
			if not D.is_floor_cell(x, y):
				continue
			var c := Vector2i(x, y)
			var col := PREP_COL if D.is_prep_cell(c) else (CHEST_ROOM_COL if D.is_chest_cell(c) else FLOOR_COL)
			img.fill_rect(Rect2i(x * si, y * si, si, si), col)
	# 바닥과 벽의 경계선(1px): 방 모양이 또렷하게 보이게
	for y in D.gh:
		for x in D.gw:
			if not D.is_floor_cell(x, y):
				continue
			if not D.is_floor_cell(x, y - 1):
				img.fill_rect(Rect2i(x * si, y * si, si, 1), EDGE_COL)
			if not D.is_floor_cell(x, y + 1):
				img.fill_rect(Rect2i(x * si, y * si + si - 1, si, 1), EDGE_COL)
			if not D.is_floor_cell(x - 1, y):
				img.fill_rect(Rect2i(x * si, y * si, 1, si), EDGE_COL)
			if not D.is_floor_cell(x + 1, y):
				img.fill_rect(Rect2i(x * si + si - 1, y * si, 1, si), EDGE_COL)
	_tex = ImageTexture.create_from_image(img)
	var sz := Vector2(w, h) + Vector2.ONE * PAD * 2.0
	custom_minimum_size = sz
	size = sz
	offset_left = -sz.x - 18.0
	offset_right = -18.0
	offset_top = 18.0
	offset_bottom = 18.0 + sz.y
	visible = true
	queue_redraw()


func _process(delta: float) -> void:
	if not visible:
		return
	_redraw_t -= delta
	if _redraw_t <= 0.0:
		_redraw_t = 1.0 / 20.0
		queue_redraw()


## 월드 좌표 → 미니맵 위치(px)
func to_map(p: Vector3) -> Vector2:
	return Vector2(PAD, PAD) + Vector2((p.x - _D.origin.x) / Dungeon.C, (p.z - _D.origin.y) / Dungeon.C) * _s


func _draw() -> void:
	var G := GameMain.I
	if _tex == null or _D == null or G == null or G.dungeon != _D:
		return
	draw_style_box(_panel(), Rect2(Vector2.ZERO, size))
	draw_texture(_tex, Vector2(PAD, PAD))
	var dot := maxf(_s * 0.42, 2.5)
	# 출구(철창문): 열리면 하늘색
	if _D.gate_cell != Vector2i.ZERO and not G.is_boss_floor():
		var gp := to_map(_D.center(_D.gate_cell))
		var gc := EXIT_OPEN if G.state == "cleared" else EXIT_SHUT
		draw_rect(Rect2(gp - Vector2(_s * 0.9, _s * 0.5), Vector2(_s * 1.8, _s * 0.7)), gc)
	# 보상 상자(열기 전)
	if is_instance_valid(G.chest) and not G.chest_opened:
		var cp := to_map(G.chest.global_position)
		draw_rect(Rect2(cp - Vector2.ONE * dot, Vector2.ONE * dot * 2.0), CHEST_COL)
		draw_rect(Rect2(cp - Vector2.ONE * dot, Vector2.ONE * dot * 2.0), Color("2a2138"), false, 1.0)
	# 적: 하나마다 빨간 점(보스는 크게)
	for e in G.enemies:
		if not is_instance_valid(e) or e.dead or not e.vis.visible:
			continue   # 사라진 적(보스가 숨었을 때)은 표시하지 않음
		var ep := to_map(e.global_position)
		var r := dot * (2.0 if e is Boss else 1.0)
		draw_circle(ep, r + 1.0, Color("2a2138"))
		draw_circle(ep, r, ENEMY_COL)
	# 플레이어: 카메라가 보는 쪽(옅은 부채꼴) + 몸이 향한 쪽 화살표
	var p := G.player
	var pp := to_map(p.global_position)
	var yaw := G.cam_yaw
	var cf := Vector2(-sin(yaw), -cos(yaw))
	var fan := PackedVector2Array([pp])
	for i in 9:
		var a := -0.55 + 1.1 * i / 8.0
		fan.append(pp + cf.rotated(a) * _s * 4.5)
	draw_colored_polygon(fan, Color(1, 1, 1, 0.13))
	var f := Vector2(-sin(p.vis.rotation.y), -cos(p.vis.rotation.y))
	var sd := f.orthogonal()
	var L := maxf(_s * 1.1, 6.0)
	var tri := PackedVector2Array([pp + f * L, pp - f * L * 0.6 + sd * L * 0.65, pp - f * L * 0.6 - sd * L * 0.65])
	draw_colored_polygon(tri, PLAYER_COL)
	draw_polyline(PackedVector2Array([tri[0], tri[1], tri[2], tri[0]]), Color("2a2138"), 1.5)


var _sb: StyleBoxFlat


func _panel() -> StyleBoxFlat:
	if _sb:
		return _sb
	var s := StyleBoxFlat.new()
	s.bg_color = BG_COL
	s.set_corner_radius_all(12)
	s.set_border_width_all(2)
	s.border_color = Color("6a5f82")
	_sb = s
	return s
