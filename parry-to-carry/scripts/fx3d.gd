class_name Fx3D
extends RefCounted
## 불꽃, 고리, 떠오르는 글자, 색종이 같은 연출.

static var F_DISP: Font = preload("res://assets/fonts/BlackHanSans-Regular.ttf")


static func _root() -> Node3D:
	return GameMain.I.fx_root


static func _free_after(n: Node, t: float) -> void:
	n.get_tree().create_timer(t).timeout.connect(n.queue_free)


## 파티클은 트리에 넣기 "전에" 위치를 정해야 합니다.
## 넣은 뒤에 global_position을 바꾸면 같은 프레임의 첫 방출이 이전 위치(맵 원점)에서 터지는 버그가 있었습니다.
static func _spawn(p: CPUParticles3D, pos: Vector3) -> void:
	var r := _root()
	p.position = r.global_transform.affine_inverse() * pos
	r.add_child(p)
	p.emitting = true


static func label(text: String, color: Color, size: int = 96) -> Label3D:
	var l := Label3D.new()
	l.text = text
	l.font = F_DISP
	l.font_size = size
	l.pixel_size = 0.007
	l.modulate = color
	l.outline_modulate = Toon.OUTLINE
	l.outline_size = int(size * 0.24)
	l.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	l.no_depth_test = true
	l.render_priority = 10
	l.outline_render_priority = 9
	return l


static func burst(pos: Vector3, color: Color, amount: int = 24, speed: float = 6.0, size: float = 0.07, life: float = 0.55, gravity: float = -12.0) -> void:
	var p := CPUParticles3D.new()
	p.one_shot = true
	p.explosiveness = 1.0
	p.amount = amount
	p.lifetime = life
	var m := SphereMesh.new()
	m.radius = size
	m.height = size * 2.0
	m.radial_segments = 6
	m.rings = 3
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.vertex_color_use_as_albedo = true
	m.material = mat
	p.mesh = m
	p.direction = Vector3.UP
	p.spread = 180.0
	p.initial_velocity_min = speed * 0.4
	p.initial_velocity_max = speed
	p.gravity = Vector3(0, gravity, 0)
	p.damping_min = 2.0
	p.damping_max = 4.0
	p.color = color
	var c := Curve.new()
	c.add_point(Vector2(0, 1))
	c.add_point(Vector2(1, 0))
	p.scale_amount_curve = c
	_spawn(p, pos)
	_free_after(p, life + 0.4)


static func confetti(pos: Vector3, amount: int = 90) -> void:
	var p := CPUParticles3D.new()
	p.one_shot = true
	p.explosiveness = 0.9
	p.amount = amount
	p.lifetime = 2.2
	var m := BoxMesh.new()
	m.size = Vector3(0.18, 0.02, 0.11)
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.vertex_color_use_as_albedo = true
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	m.material = mat
	p.mesh = m
	p.direction = Vector3.UP
	p.spread = 55.0
	p.initial_velocity_min = 6.0
	p.initial_velocity_max = 12.0
	p.gravity = Vector3(0, -9.0, 0)
	p.damping_min = 1.5
	p.damping_max = 3.0
	p.particle_flag_rotate_y = true
	p.angular_velocity_min = -400.0
	p.angular_velocity_max = 400.0
	var g := Gradient.new()
	g.interpolation_mode = Gradient.GRADIENT_INTERPOLATE_CONSTANT
	g.offsets = PackedFloat32Array([0.0, 0.2, 0.4, 0.6, 0.8])
	g.colors = PackedColorArray([Color("ff7eb6"), Color("ffd84a"), Color("5ad1ff"), Color("7be07b"), Color("b48cff")])
	p.color_initial_ramp = g
	_spawn(p, pos)
	_free_after(p, 2.8)


static func ring(pos: Vector3, color: Color, size: float = 1.6, flat: bool = false) -> void:
	var mi := MeshInstance3D.new()
	var t := TorusMesh.new()
	t.inner_radius = 0.84
	t.outer_radius = 1.0
	t.rings = 40
	t.ring_segments = 6
	mi.mesh = t
	var m := Toon.unshaded(color, true)
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_root().add_child(mi)
	mi.global_position = pos
	if not flat:
		var cam := mi.get_viewport().get_camera_3d()
		if cam:
			var dir := (cam.global_position - pos).normalized()
			mi.basis = Basis(Quaternion(Vector3.UP, dir))
	mi.scale = Vector3.ONE * 0.2
	var tw := mi.create_tween().set_parallel()
	tw.tween_property(mi, "scale", Vector3.ONE * size, 0.32).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	tw.tween_property(m, "albedo_color:a", 0.0, 0.32)
	tw.chain().tween_callback(mi.queue_free)


static var _arc: ArrayMesh


static func _arc_mesh() -> ArrayMesh:
	if _arc:
		return _arc
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var n := 24
	for i in n:
		var a0 := lerpf(-1.5, 1.5, float(i) / n)
		var a1 := lerpf(-1.5, 1.5, float(i + 1) / n)
		var c0 := Color(1, 1, 1, float(i) / n)
		var c1 := Color(1, 1, 1, float(i + 1) / n)
		var in0 := Vector3(sin(a0) * 0.45, 0, -cos(a0) * 0.45)
		var out0 := Vector3(sin(a0), 0, -cos(a0))
		var in1 := Vector3(sin(a1) * 0.45, 0, -cos(a1) * 0.45)
		var out1 := Vector3(sin(a1), 0, -cos(a1))
		for v in [[in0, c0], [out0, c0], [out1, c1], [in0, c0], [out1, c1], [in1, c1]]:
			st.set_color(v[1])
			st.add_vertex(v[0])
	_arc = st.commit()
	return _arc


## 검 휘두르기 궤적. yaw = 바라보는 방향.
static func slash_arc(pos: Vector3, yaw: float, color: Color, radius: float, big: bool, dir: float = 1.0) -> void:
	var mi := MeshInstance3D.new()
	mi.mesh = _arc_mesh()
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.vertex_color_use_as_albedo = true
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	m.albedo_color = color
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_root().add_child(mi)
	mi.global_position = pos
	mi.rotation = Vector3(0.12 if big else 0.0, yaw - 0.35 * dir, -0.15 * dir)
	mi.scale = Vector3(dir, 1.0, 1.0) * radius * 0.85
	var tw := mi.create_tween().set_parallel()
	tw.tween_property(mi, "scale", Vector3(dir, 1.0, 1.0) * radius * 1.05, 0.3 if big else 0.24)
	tw.tween_property(mi, "rotation:y", yaw + 0.25 * dir, 0.3 if big else 0.24).set_ease(Tween.EASE_OUT)   # 궤적이 휘두르는 방향으로 흘러감
	tw.tween_property(m, "albedo_color:a", 0.0, 0.3 if big else 0.24).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
	tw.chain().tween_callback(mi.queue_free)


static func pop_text(pos: Vector3, text: String, color: Color, k: float = 1.0) -> void:
	var l := label(text, color, 96)
	_root().add_child(l)
	l.global_position = pos
	l.scale = Vector3.ONE * 0.3 * k
	var tw := l.create_tween()
	tw.tween_property(l, "scale", Vector3.ONE * k, 0.12).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	tw.tween_property(l, "position", l.position + Vector3(0, 0.9, 0), 0.55)
	tw.parallel().tween_property(l, "modulate:a", 0.0, 0.4).set_delay(0.2)
	tw.parallel().tween_property(l, "outline_modulate:a", 0.0, 0.4).set_delay(0.2)
	tw.tween_callback(l.queue_free)


static var FLARE: Shader = preload("res://shaders/flare.gdshader")


## 공격 직전 섬광(빨강 = 패링 타이밍, 노랑 = 회피 타이밍). 벽 너머에서도 보입니다.
static func flare(pos: Vector3, color: Color, size: float = 3.4) -> void:
	var mi := MeshInstance3D.new()
	var q := QuadMesh.new()
	q.size = Vector2(1, 1)
	mi.mesh = q
	var m := ShaderMaterial.new()
	m.shader = FLARE
	m.render_priority = 20
	m.set_shader_parameter("col", color)
	m.set_shader_parameter("power", 1.6)
	m.set_shader_parameter("spin", randf_range(-0.15, 0.15))
	m.set_shader_parameter("ring_r", 0.15)
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_root().add_child(mi)
	mi.global_position = pos
	mi.scale = Vector3.ONE * size * 0.25
	var tw := mi.create_tween().set_parallel()
	tw.tween_property(mi, "scale", Vector3.ONE * size, 0.07).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	tw.tween_method(func(v: float): m.set_shader_parameter("ring_r", v), 0.15, 0.85, 0.32).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	tw.tween_method(func(v: float): m.set_shader_parameter("spin", v), 0.0, 0.35, 0.4)
	tw.tween_method(func(v: float): m.set_shader_parameter("power", v), 1.6, 0.0, 0.42).set_delay(0.06).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
	tw.chain().tween_callback(mi.queue_free)
	# 순간 밝기
	var l := OmniLight3D.new()
	l.light_color = color
	l.light_energy = 6.0
	l.omni_range = 5.0
	_root().add_child(l)
	l.global_position = pos
	var lt := l.create_tween()
	lt.tween_property(l, "light_energy", 0.0, 0.3)
	lt.tween_callback(l.queue_free)


## 기 모으기: 주변에서 빛 알갱이가 중심으로 빨려 들어옵니다.
static func converge(center: Vector3, color: Color, radius: float = 2.2) -> void:
	var mi := MeshInstance3D.new()
	mi.mesh = Toon.sphere(0.06, 6)
	var m := Toon.unshaded(color, true)
	m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_root().add_child(mi)
	var dir := Vector3(randf_range(-1, 1), randf_range(-0.2, 1.0), randf_range(-1, 1)).normalized()
	mi.global_position = center + dir * radius
	mi.scale = Vector3(1.0, 1.0, 1.0) * randf_range(0.8, 1.6)
	var tw := mi.create_tween().set_parallel()
	tw.tween_property(mi, "global_position", center, 0.32).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
	tw.tween_property(mi, "scale", Vector3.ONE * 0.3, 0.32)
	tw.chain().tween_callback(mi.queue_free)


## 잔상: 고속 이동한 자리에 반투명한 그림자 실루엣이 잠깐 남습니다(보스 그림자 걸음).
static func afterimage(pos: Vector3, s: float, color: Color = Color(0.55, 0.3, 1.0), life: float = 0.4) -> void:
	var n := Node3D.new()
	_root().add_child(n)
	n.global_position = pos
	var m := Toon.unshaded(Color(color.r, color.g, color.b, 0.45), true)
	m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	m.no_depth_test = false
	var body := MeshInstance3D.new()
	body.mesh = Toon.cyl(0.25 * s, 0.6 * s, 1.0 * s, 16)
	body.position.y = 0.5 * s
	body.material_override = m
	body.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	n.add_child(body)
	var head := MeshInstance3D.new()
	head.mesh = Toon.sphere(0.45 * s, 14)
	head.position.y = 1.2 * s
	head.material_override = m
	head.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	n.add_child(head)
	var tw := n.create_tween().set_parallel()
	tw.tween_property(m, "albedo_color:a", 0.0, life)
	tw.tween_property(n, "scale", Vector3(1.15, 1.0, 1.15), life)
	tw.chain().tween_callback(n.queue_free)
