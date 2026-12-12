class_name Turret
extends Enemy
## 뽕버섯 대포. 길 옆 받침대 위에서 탄을 쏩니다.
## 예고: 머리가 부풀고 깜빡이며 "!" (노란색 = 패링 가능, 빨간 "!!" = 패링 불가 가시밤송이).

const CHARGE := 0.75

var hp := 1
var timer := 2.0
var charging := false
var charge_t := 0.0
var spike_next := false
var stun := 0.0
var head: Node3D
var cap_mat: StandardMaterial3D
var bang: Label3D
var muzzle: Node3D


func _ready() -> void:
	Toon.add(self, Toon.cyl(0.75, 0.9, 1.5), Color("c8bfe6"), Vector3(0, 0.15, 0))
	head = Node3D.new()
	head.position = Vector3(0, 0.9, 0)
	add_child(head)
	Toon.add(head, Toon.cyl(0.3, 0.36, 0.8), Color("fff2dc"), Vector3(0, 0.4, 0))
	for sx in [-1.0, 1.0]:
		var e := Toon.add(head, Toon.sphere(0.06), Color("2b2236"), Vector3(0.12 * sx, 0.55, -0.3), false)
		e.scale = Vector3(0.8, 1.3, 0.6)
	var mouth := Toon.add(head, Toon.torus(0.05, 0.1), Color("5a2340"), Vector3(0, 0.3, -0.33), false)
	mouth.rotation.x = PI / 2
	var dome := SphereMesh.new()
	dome.radius = 0.7
	dome.height = 0.6
	dome.is_hemisphere = true
	dome.radial_segments = 28
	dome.rings = 10
	var cap := MeshInstance3D.new()
	cap.mesh = dome
	cap_mat = Toon.mat(Color("a66bff"))
	cap_mat.emission_enabled = true
	cap_mat.emission = Color.WHITE
	cap_mat.emission_energy_multiplier = 0.0
	cap.material_override = cap_mat
	cap.position = Vector3(0, 0.72, 0)
	head.add_child(cap)
	Toon.add(head, Toon.cyl(0.68, 0.68, 0.05, 28), Color("f3e6ff"), Vector3(0, 0.72, 0), false)
	for i in 6:
		var th := TAU * i / 6.0 + 0.3
		var ph := 0.55 if i % 2 == 0 else 1.0
		var n := Vector3(sin(ph) * cos(th) * 0.7, cos(ph) * 0.6, sin(ph) * sin(th) * 0.7)
		var spot := Toon.add(head, Toon.sphere(0.12, 12), Color("fffaf0"), Vector3(0, 0.72, 0) + n, false)
		spot.scale = Vector3(1.0, 0.35, 1.0)
		spot.basis = Basis(Quaternion(Vector3.UP, n.normalized())) * Basis.from_scale(Vector3(1.0, 0.35, 1.0))
	muzzle = Node3D.new()
	muzzle.position = Vector3(0, 0.3, -0.5)
	head.add_child(muzzle)
	bang = Fx3D.label("!", Color("ffd84a"), 120)
	bang.position = Vector3(0, 2.7, 0)
	bang.visible = false
	add_child(bang)
	timer = randf_range(0.3, 1.3)


func aim_point() -> Vector3:
	return global_position + Vector3(0, 1.6, 0)


func _process(delta: float) -> void:
	if dead:
		return
	var G := GameMain.I
	if G.state != "play" or not G.carrying:
		if charging:
			_cancel()
		return
	var to := G.player.global_position - global_position
	head.rotation.y = lerp_angle(head.rotation.y, atan2(-to.x, -to.z), 1.0 - exp(-8.0 * delta))
	if stun > 0.0:
		stun -= delta
		head.rotation.z = sin(stun * 20.0) * 0.2
		if stun <= 0.0:
			head.rotation.z = 0.0
			bang.visible = false
		return
	if charging:
		charge_t += delta
		var k := charge_t / CHARGE
		head.scale = Vector3(1.0 + 0.18 * k, 1.0 - 0.12 * k, 1.0 + 0.18 * k)
		cap_mat.emission_energy_multiplier = 0.9 if fmod(charge_t, 0.16) < 0.08 else 0.0
		if charge_t >= CHARGE:
			_fire()
	elif to.length() < 20.0:
		timer -= delta
		if timer <= 0.0:
			_start_charge()


func _start_charge() -> void:
	var G := GameMain.I
	charging = true
	charge_t = 0.0
	spike_next = G.stage >= 2 and randf() < 0.3
	bang.text = "!!" if spike_next else "!"
	bang.modulate = Color("ff4d5e") if spike_next else Color("ffd84a")
	cap_mat.emission = Color(1, 0.25, 0.3) if spike_next else Color.WHITE
	bang.visible = true
	bang.scale = Vector3.ONE * 0.3
	create_tween().tween_property(bang, "scale", Vector3.ONE, 0.15).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	Sfx.play("warn_spike" if spike_next else "warn", 1.0, -3.0)


func _cancel() -> void:
	charging = false
	head.scale = Vector3.ONE
	cap_mat.emission_energy_multiplier = 0.0
	bang.visible = false


func _fire() -> void:
	var G := GameMain.I
	_cancel()
	head.scale = Vector3(0.8, 1.25, 0.8)
	create_tween().tween_property(head, "scale", Vector3.ONE, 0.25).set_trans(Tween.TRANS_ELASTIC).set_ease(Tween.EASE_OUT)
	var from := muzzle.global_position
	var speed := (7.0 + 0.4 * (G.stage - 1)) * G.shot_speed_mult
	# 달려서 피하는 게 정답이 되지 않도록, 플레이어가 갈 곳을 예측해 쏩니다.
	var aim := G.player.chest()
	var pv := Vector3(G.player.velocity.x, 0, G.player.velocity.z)
	for k in 2:
		aim = G.player.chest() + pv * (from.distance_to(aim) / speed) * 0.9
	var s := Shot.new()
	s.setup(from, aim, speed, spike_next, self)
	G.world.add_child(s)
	s.global_position = from
	timer = randf_range(1.7, 2.5) * maxf(0.6, 1.0 - 0.07 * (G.stage - 1))
	Sfx.play("shoot", randf_range(0.9, 1.1), -2.0)


func take_hit(_from: Vector3) -> void:
	if dead:
		return
	hp -= 1
	if hp > 0:
		return
	dead = true
	_cancel()
	var G := GameMain.I
	G.on_enemy_down(self)
	Sfx.play("pop")
	var p := head.global_position + Vector3(0, 0.8, 0)
	Fx3D.burst(p, Color("a66bff"), 30, 7.0, 0.09)
	Fx3D.confetti(p, 40)
	Fx3D.pop_text(p + Vector3(0, 0.6, 0), "뽕!", Color("ff9ad1"), 1.1)
	var tw := create_tween()
	tw.tween_property(head, "scale", Vector3(1.5, 0.2, 1.5), 0.08)
	tw.tween_property(head, "scale", Vector3.ZERO, 0.12)


func stun_for(t: float) -> void:
	if dead:
		return
	_cancel()
	stun = t
	bang.text = "어질"
	bang.modulate = Color("fff3a0")
	bang.visible = true
