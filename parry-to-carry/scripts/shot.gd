class_name Shot
extends Node3D
## 버섯 대포가 쏘는 탄.
## - 보라 공: 패링하면 쏜 적에게 되돌아가 터뜨립니다.
## - 빨간 가시밤송이: 패링 불가. 대시로 피해야 합니다.

const HIT_R := 0.7

var vel := Vector3.ZERO
var spd := 7.0
var spike := false
var reflected := false
var shooter: Enemy
var target: Enemy
var chain := 0
var life := 6.0
var warned := false
var vis: Node3D


func setup(from: Vector3, to: Vector3, speed: float, is_spike: bool, src: Enemy) -> void:
	spike = is_spike
	spd = speed
	shooter = src
	vel = (to - from).normalized() * speed


func _ready() -> void:
	vis = Node3D.new()
	add_child(vis)
	if spike:
		Toon.add(vis, Toon.sphere(0.22), Color("ff4d5e"), Vector3.ZERO, true, 0.4)
		for i in 14:
			var y := 1.0 - (i + 0.5) / 14.0 * 2.0
			var r := sqrt(1.0 - y * y)
			var th := i * 2.39996
			var d := Vector3(cos(th) * r, y, sin(th) * r)
			var c := Toon.add(vis, Toon.cyl(0.0, 0.07, 0.22, 8), Color("ffe1e4"), d * 0.27, false)
			c.basis = Basis(Quaternion(Vector3.UP, d))
	else:
		Toon.add(vis, Toon.sphere(0.26), Color("a66bff"), Vector3.ZERO, true, 0.3)
		Toon.add(vis, Toon.sphere(0.07), Color.WHITE, Vector3(-0.09, 0.11, 0.18), false, 0.5)


func _physics_process(delta: float) -> void:
	life -= delta
	var G := GameMain.I
	if life <= 0.0 or G.state != "play":
		queue_free()
		return
	if reflected:
		_fly_reflected(delta)
		return
	global_position += vel * delta
	if spike:
		vis.rotate_y(delta * 8.0)
	var p := G.player
	var d := global_position.distance_to(p.chest())
	if d < p.parry_radius:
		if spike:
			if p.parry_active and not warned:
				warned = true
				G.spike_warn(global_position)
		else:
			var r := p.try_parry(maxf(d - HIT_R, 0.0) / spd)
			if r > 0:
				_reflect(r == 2)
				return
	if d < HIT_R:
		if p.hurt(global_position):
			Fx3D.burst(global_position, Color("ff6b8a") if spike else Color("c59bff"), 16, 5.0)
			queue_free()
			return
	if global_position.y < 0.05:
		Fx3D.burst(global_position, Color(1, 1, 1), 8, 2.5, 0.06)
		queue_free()


func _reflect(perfect: bool) -> void:
	var G := GameMain.I
	reflected = true
	life = 3.0
	chain = G.cnt("echo")
	if is_instance_valid(shooter) and not shooter.dead:
		target = shooter
	else:
		target = G.nearest_enemy(global_position, 30.0, null)
	spd = maxf(spd * (2.6 if perfect else 2.1), 14.0)
	if target:
		vel = (target.aim_point() - global_position).normalized() * spd
	else:
		vel = -vel.normalized() * spd + Vector3(0, 6, 0)
	for c in vis.get_children():
		c.queue_free()
	Toon.add(vis, Toon.sphere(0.24), Color("ffd84a"), Vector3.ZERO, true, 1.6)
	var tr := CPUParticles3D.new()
	tr.amount = 30
	tr.lifetime = 0.35
	tr.local_coords = false
	var m := SphereMesh.new()
	m.radius = 0.12
	m.height = 0.24
	m.radial_segments = 6
	m.rings = 3
	m.material = Toon.unshaded(Color("ffe78a"))
	tr.mesh = m
	tr.gravity = Vector3.ZERO
	tr.initial_velocity_max = 0.3
	var c := Curve.new()
	c.add_point(Vector2(0, 1))
	c.add_point(Vector2(1, 0))
	tr.scale_amount_curve = c
	add_child(tr)


func _fly_reflected(delta: float) -> void:
	var G := GameMain.I
	if not is_instance_valid(target) or target.dead:
		target = G.nearest_enemy(global_position, 30.0, null)
	if target:
		var want := (target.aim_point() - global_position).normalized() * spd
		vel = vel.lerp(want, 1.0 - exp(-12.0 * delta))
	global_position += vel * delta
	if target and global_position.distance_to(target.aim_point()) < 0.8:
		var hit := target
		hit.take_hit(global_position)
		Fx3D.burst(global_position, Color("ffd84a"), 20, 6.0)
		if chain > 0:
			chain -= 1
			target = G.nearest_enemy(global_position, 16.0, hit)
			if target:
				Fx3D.pop_text(global_position + Vector3(0, 0.6, 0), "튕!", Color("5ad1ff"), 0.8)
				return
		queue_free()
