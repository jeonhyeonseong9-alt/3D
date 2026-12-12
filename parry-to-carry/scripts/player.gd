class_name Player
extends CharacterBody3D
## 프라이팬을 든 콩알이. 이동, 패링, 대시, 프라이팬에 흡수한 유물 표시.
##
## 패링 규칙
## - 누르면 parry_window 동안 프라이팬을 앞으로 내밉니다(방향은 가장 가까운 위협으로 자동 회전).
## - 그 사이에 공격이 닿으면 성공. 누른 순간부터 실제 충돌까지 perfect_window 이하면 '완벽 패링'.
## - 헛치면 whiff_cd 동안 다시 못 누릅니다(연타 방지). 성공하면 대기시간이 바로 풀립니다.

const IDLE_POS := Vector3(0.55, 0.62, -0.28)
const IDLE_ROT := Vector3(-1.15, 0.35, 0.0)
const PARRY_POS := Vector3(0.3, 0.5, -0.5)
const PARRY_ROT := Vector3(-0.25, 0.0, 0.4)
const BODY_COL := Color("ffd45e")
const RIM_READY := Color("8fe3ff")
const RIM_WAIT := Color("8a8599")

var speed_mult := 1.0
var parry_window := 0.2
var parry_radius := 1.9
var perfect_window := 0.12
var whiff_cd := 0.38
var dash_cd_max := 0.9

var input_enabled := false
var bot_move := Vector2.ZERO

var vis: Node3D
var body: MeshInstance3D
var foot_l: MeshInstance3D
var foot_r: MeshInstance3D
var leaf: MeshInstance3D
var pan_pivot: Node3D
var pan: Node3D
var gem_root: Node3D
var center_gem: MeshInstance3D = null
var rim_mat: StandardMaterial3D

var parry_active := false
var parry_hit := false
var parry_t := 9.0
var parry_cd := 0.0
var invuln := 0.0
var dash_t := 0.0
var dash_cd := 0.0
var dash_dir := Vector3.ZERO
var target_yaw := 0.0
var walk_phase := 0.0
var squash := 0.0
var _pan_tw: Tween
var _time := 0.0
var _rim_ready := true


func _ready() -> void:
	var col := CollisionShape3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = 0.45
	cap.height = 1.3
	col.shape = cap
	col.position.y = 0.65
	add_child(col)
	floor_snap_length = 0.3

	vis = Node3D.new()
	add_child(vis)
	body = Toon.add(vis, Toon.sphere(0.55), BODY_COL, Vector3(0, 0.68, 0))
	body.scale = Vector3(1.0, 1.12, 1.0)
	for sx in [-1.0, 1.0]:
		var e := Toon.add(vis, Toon.sphere(0.085), Color("2b2236"), Vector3(0.17 * sx, 0.84, -0.5), false)
		e.scale = Vector3(0.85, 1.3, 0.6)
		Toon.add(vis, Toon.sphere(0.028), Color.WHITE, Vector3(0.17 * sx + 0.025, 0.885, -0.548), false)
		var ch := Toon.add(vis, Toon.sphere(0.075), Color("ff8fa3"), Vector3(0.31 * sx, 0.66, -0.45), false)
		ch.scale = Vector3(1.2, 0.6, 0.5)
		var ft := Toon.add(vis, Toon.sphere(0.16), Color("ff9a52"), Vector3(0.22 * sx, 0.1, -0.05))
		ft.scale = Vector3(1.0, 0.6, 1.35)
		if sx < 0.0:
			foot_l = ft
		else:
			foot_r = ft
	var mouth := Toon.add(vis, Toon.sphere(0.05), Color("7a2b3a"), Vector3(0, 0.68, -0.545), false)
	mouth.scale = Vector3(1.3, 0.7, 0.5)
	Toon.add(vis, Toon.cyl(0.02, 0.03, 0.22), Color("4fae5e"), Vector3(0, 1.38, 0))
	leaf = Toon.add(vis, Toon.sphere(0.12), Color("6fd67e"), Vector3(0.1, 1.5, 0))
	leaf.scale = Vector3(1.4, 0.35, 0.8)
	leaf.rotation.z = -0.4
	Toon.add(vis, Toon.sphere(0.12), BODY_COL, Vector3(-0.56, 0.58, -0.05))
	_build_pan()


func _build_pan() -> void:
	pan_pivot = Node3D.new()
	vis.add_child(pan_pivot)
	pan_pivot.position = IDLE_POS
	pan_pivot.rotation = IDLE_ROT
	Toon.add(pan_pivot, Toon.sphere(0.12), BODY_COL, Vector3.ZERO)
	Toon.add(pan_pivot, Toon.cyl(0.045, 0.055, 0.5), Color("8a5a3c"), Vector3(0, 0.3, 0))
	pan = Node3D.new()
	pan.position = Vector3(0, 0.88, 0)
	pan_pivot.add_child(pan)
	var disc := Toon.add(pan, Toon.cyl(0.42, 0.42, 0.09, 32), Color("3f4866"))
	disc.rotation.x = PI / 2
	var face := Toon.add(pan, Toon.cyl(0.37, 0.37, 0.02, 32), Color("62709a"), Vector3(0, 0, 0.05), false)
	face.rotation.x = PI / 2
	var rim := MeshInstance3D.new()
	rim.mesh = Toon.torus(0.38, 0.46)
	rim_mat = Toon.mat(RIM_READY, true, 0.6)
	rim.material_override = rim_mat
	rim.rotation.x = PI / 2
	pan.add_child(rim)
	gem_root = Node3D.new()
	gem_root.position = Vector3(0, 0, 0.07)
	pan.add_child(gem_root)


## 프라이팬 위 보석: 장착 유물은 테두리에, 운반 중인 유물은 가운데에.
func set_gems(owned: Array, carry: String) -> void:
	for c in gem_root.get_children():
		c.queue_free()
	center_gem = null
	var n := owned.size()
	for i in n:
		var a := TAU * float(i) / float(n) + PI / 2.0
		var g := Toon.gem(Relics.color_of(owned[i]), 0.075)
		g.position = Vector3(cos(a) * 0.27, sin(a) * 0.27, 0.02)
		g.rotation.x = PI / 2
		gem_root.add_child(g)
	if carry != "":
		center_gem = Toon.gem(Relics.color_of(carry), 0.17)
		center_gem.rotation.x = PI / 2
		gem_root.add_child(center_gem)


func chest() -> Vector3:
	return global_position + Vector3(0, 0.75, 0)


func pan_world() -> Vector3:
	return pan.global_position


func reset_state() -> void:
	parry_active = false
	parry_cd = 0.0
	parry_t = 9.0
	invuln = 0.0
	dash_t = 0.0
	dash_cd = 0.0
	velocity = Vector3.ZERO
	bot_move = Vector2.ZERO
	target_yaw = 0.0
	vis.rotation.y = 0.0
	vis.visible = true
	if _pan_tw:
		_pan_tw.kill()
	pan_pivot.position = IDLE_POS
	pan_pivot.rotation = IDLE_ROT


func _process(delta: float) -> void:
	_time += delta
	if center_gem:
		var s := 1.0 + sin(_time * 6.0) * 0.1
		center_gem.scale = Vector3(s, s * 1.35, s)
	var can_parry := parry_cd <= 0.0
	if can_parry != _rim_ready:
		_rim_ready = can_parry
		var c := RIM_READY if can_parry else RIM_WAIT
		rim_mat.albedo_color = c
		rim_mat.emission = c
	vis.visible = invuln <= 0.0 or fmod(invuln, 0.14) > 0.06


func _physics_process(delta: float) -> void:
	parry_t += delta
	parry_cd = maxf(parry_cd - delta, 0.0)
	invuln = maxf(invuln - delta, 0.0)
	dash_cd = maxf(dash_cd - delta, 0.0)
	if parry_active and parry_t > parry_window:
		parry_active = false
		if not parry_hit:
			parry_cd = whiff_cd
		_pan_to(IDLE_POS, IDLE_ROT, 0.16)

	var inp := Vector2.ZERO
	if input_enabled:
		inp = Input.get_vector("move_left", "move_right", "move_forward", "move_back") + bot_move
		inp = inp.limit_length(1.0)
		if Input.is_action_just_pressed("parry"):
			press_parry()
	var yaw := GameMain.I.cam_yaw
	var fwd := Vector3(-sin(yaw), 0, -cos(yaw))
	var right := Vector3(cos(yaw), 0, -sin(yaw))
	var dir := right * inp.x - fwd * inp.y
	if input_enabled and Input.is_action_just_pressed("dash"):
		press_dash(dir)

	var hv := Vector3(velocity.x, 0, velocity.z)
	if dash_t > 0.0:
		dash_t -= delta
		hv = dash_dir * 16.0
	else:
		hv = hv.move_toward(dir * 6.5 * speed_mult, 45.0 * delta)
	velocity.x = hv.x
	velocity.z = hv.z
	if is_on_floor() and velocity.y <= 0.0:
		velocity.y = -0.5
	else:
		velocity.y -= 28.0 * delta
	move_and_slide()

	if dir.length() > 0.1 and not parry_active:
		target_yaw = atan2(-dir.x, -dir.z)
	vis.rotation.y = lerp_angle(vis.rotation.y, target_yaw, 1.0 - exp(-16.0 * delta))

	# 뒤뚱뒤뚱 걷기
	var spd := Vector2(velocity.x, velocity.z).length()
	var k := clampf(spd / 6.5, 0.0, 1.0)
	walk_phase += delta * (4.0 + spd * 1.6)
	vis.position.y = absf(sin(walk_phase)) * 0.1 * k
	foot_l.position.z = -0.05 + sin(walk_phase) * 0.2 * k
	foot_r.position.z = -0.05 - sin(walk_phase) * 0.2 * k
	squash = lerpf(squash, 0.0, 1.0 - exp(-10.0 * delta))
	body.scale = Vector3(1.0 + squash, 1.12 - squash, 1.0 + squash)
	leaf.rotation.z = -0.4 + sin(walk_phase * 0.5) * 0.3 * k


func press_parry() -> void:
	if parry_active:
		return
	if parry_cd > 0.0:
		return
	parry_active = true
	parry_hit = false
	parry_t = 0.0
	var th = GameMain.I.nearest_threat(chest(), 8.0)
	if th != null:
		var d: Vector3 = th - global_position
		target_yaw = atan2(-d.x, -d.z)
		vis.rotation.y = target_yaw
	_pan_to(PARRY_POS, PARRY_ROT, 0.05)
	squash = -0.08
	Sfx.play("swoosh", randf_range(0.9, 1.15), -4.0)


## 공격이 닿았을 때 호출. 0 = 실패, 1 = 패링, 2 = 완벽 패링.
## tti: 지금부터 실제로 몸에 닿기까지 남은 시간(초).
func try_parry(tti: float) -> int:
	if not parry_active:
		return 0
	parry_hit = true
	parry_cd = 0.0
	var perfect := parry_t + tti <= perfect_window
	rim_mat.emission_energy_multiplier = 5.0
	create_tween().tween_property(rim_mat, "emission_energy_multiplier", 0.6, 0.3)
	GameMain.I.on_parry(pan_world(), perfect)
	return 2 if perfect else 1


func hurt(from: Vector3) -> bool:
	if invuln > 0.0 or dash_t > 0.0:
		return false
	invuln = 1.2
	var away := global_position - from
	away.y = 0.0
	velocity += away.normalized() * 7.0
	velocity.y = 4.0
	squash = 0.25
	GameMain.I.on_player_hurt(from)
	return true


func press_dash(dir: Vector3) -> void:
	if dash_cd > 0.0 or dash_t > 0.0:
		return
	var d := dir
	if d.length() < 0.1:
		d = Vector3(-sin(vis.rotation.y), 0, -cos(vis.rotation.y))
	dash_dir = d.normalized()
	dash_t = 0.2
	dash_cd = dash_cd_max
	squash = -0.15
	target_yaw = atan2(-dash_dir.x, -dash_dir.z)
	Sfx.play("dash")
	Fx3D.burst(global_position + Vector3(0, 0.2, 0), Color(1, 1, 1), 10, 3.0, 0.1, 0.4, 0.0)


func _pan_to(pos: Vector3, rot: Vector3, dur: float) -> void:
	if _pan_tw:
		_pan_tw.kill()
	_pan_tw = create_tween().set_parallel().set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	_pan_tw.tween_property(pan_pivot, "position", pos, dur)
	_pan_tw.tween_property(pan_pivot, "rotation", rot, dur)
