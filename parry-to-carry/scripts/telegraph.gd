class_name Telegraph
extends Node3D
## 공격 궤도 예고 표시.
## - laser: 화살·단검이 날아갈 직선을 레이저 포인터처럼 보여 줌(벽에 닿는 곳까지).
## - lane : 바닥에 깔리는 반투명 띠(검기가 지나갈 길). 안쪽 띠가 차오르면 발사.
## - circle: 바닥 원(단검비가 떨어질 자리). 안쪽 원이 차오르면 떨어짐.
## 월드 좌표에 그대로 놓이도록 top_level입니다.

var kind := "laser"
var color := Color.RED
var _body: MeshInstance3D
var _fill: MeshInstance3D
var _dot: MeshInstance3D
var _mat: StandardMaterial3D
var _fill_mat: StandardMaterial3D
var _dot_mat: StandardMaterial3D
var _from := Vector3.ZERO
var _dir := Vector3.FORWARD
var _len := 1.0
var _width := 1.0


static func _m(c: Color) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	m.albedo_color = c
	m.render_priority = 2
	return m


static func make(kind_: String, col: Color) -> Telegraph:
	var t := Telegraph.new()
	t.kind = kind_
	t.color = col
	return t


func _ready() -> void:
	top_level = true
	visible = false   # 처음 위치가 정해질 때까지 숨김
	_body = MeshInstance3D.new()
	_body.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(_body)
	_mat = _m(color)
	_body.material_override = _mat
	match kind:
		"laser":
			var b := BoxMesh.new()
			b.size = Vector3(0.035, 0.035, 1.0)
			_body.mesh = b
			_mat.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
			_dot = MeshInstance3D.new()
			_dot.mesh = Toon.sphere(0.09, 10)
			_dot_mat = _m(color)
			_dot_mat.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
			_dot.material_override = _dot_mat
			_dot.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			add_child(_dot)
		"lane", "circle":
			if kind == "lane":
				var q := PlaneMesh.new()
				q.size = Vector2(1, 1)
				_body.mesh = q
			else:
				_body.mesh = Toon.cyl(1.0, 1.0, 0.01, 40)
			_fill = MeshInstance3D.new()
			_fill.mesh = _body.mesh
			_fill_mat = _m(color)
			_fill.material_override = _fill_mat
			_fill.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			add_child(_fill)


## 레이저: from에서 dir 방향으로 maxd까지(벽에 막히면 거기까지). a = 밝기(0~1).
func laser(from: Vector3, dir: Vector3, maxd: float, a: float) -> void:
	visible = true
	var d := dir.normalized()
	var l := GameMain.I.ray_len(from, d, maxd)
	_from = from
	_dir = d
	_len = l
	var up := Vector3.UP if absf(d.y) < 0.95 else Vector3.RIGHT
	var b := Basis.looking_at(d, up)
	_body.global_transform = Transform3D(b * Basis.from_scale(Vector3(1, 1, l)), from + d * l * 0.5)
	_dot.global_position = from + d * l
	_mat.albedo_color = Color(color.r, color.g, color.b, a)
	_dot_mat.albedo_color = Color(color.r, color.g, color.b, minf(a * 1.4, 1.0))
	_dot.scale = Vector3.ONE * (0.8 + a * 0.6)


## 바닥 띠: from에서 dir 방향으로 길이 l, 폭 w. fill = 발사까지 진행도(0~1), a = 밝기.
func lane(from: Vector3, dir: Vector3, l: float, w: float, fill: float, a: float) -> void:
	visible = true
	var d := Vector3(dir.x, 0, dir.z).normalized()
	_from = Vector3(from.x, 0.05, from.z)
	_dir = d
	_len = l
	_width = w
	var b := Basis.looking_at(d, Vector3.UP)
	_body.global_transform = Transform3D(b * Basis.from_scale(Vector3(w, 1, l)), _from + d * l * 0.5)
	var fl := maxf(l * fill, 0.01)
	_fill.global_transform = Transform3D(b * Basis.from_scale(Vector3(w * 0.86, 1, fl)), _from + d * fl * 0.5 + Vector3(0, 0.01, 0))
	_mat.albedo_color = Color(color.r, color.g, color.b, 0.16 + 0.14 * a)
	_fill_mat.albedo_color = Color(color.r, color.g, color.b, 0.22 + 0.3 * a)


## 바닥 원: 반지름 r. fill = 떨어지기까지 진행도(0~1).
func circle(center: Vector3, r: float, fill: float, a: float) -> void:
	visible = true
	var c := Vector3(center.x, 0.05, center.z)
	_body.global_transform = Transform3D(Basis.from_scale(Vector3(r, 1, r)), c)
	var fr := maxf(r * fill, 0.01)
	_fill.global_transform = Transform3D(Basis.from_scale(Vector3(fr, 1, fr)), c + Vector3(0, 0.01, 0))
	_mat.albedo_color = Color(color.r, color.g, color.b, 0.16 + 0.14 * a)
	_fill_mat.albedo_color = Color(color.r, color.g, color.b, 0.25 + 0.3 * a)


## 사라지면서 지움.
func vanish(t: float = 0.15) -> void:
	var tw := create_tween().set_parallel()
	tw.tween_property(self, "scale", Vector3(1.0, 1.0, 1.0), t)
	if _mat:
		tw.tween_property(_mat, "albedo_color:a", 0.0, t)
	if _fill_mat:
		tw.tween_property(_fill_mat, "albedo_color:a", 0.0, t)
	if _dot_mat:
		tw.tween_property(_dot_mat, "albedo_color:a", 0.0, t)
	tw.chain().tween_callback(queue_free)
