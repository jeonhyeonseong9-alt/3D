class_name Goblin
extends Enemy
## 칼 든 고블린(근접). 공격 토큰이 없으면 플레이어 둘레 바깥 자리에서 옆걸음치며 기다리고,
## 토큰을 받으면 안쪽으로 들어와 한 번 휘두른 뒤 토큰을 돌려주고 물러납니다.
## - 빨간 빛 베기: 패링 가능. 패링당하면 크게 휘청입니다.
## - 노란 빛 회전베기: 패링 불가, 주변 전체 범위. 회피로 피하세요.

const WIND_RED := 0.65
const WIND_YELLOW := 0.9
const SPIN_R := 2.9

var state := "wait"   # wait(바깥 자리에서 대기), approach(토큰 받고 접근), wind(공격 준비), recover
var t := 0.0
var kind := "red"
var atk_cd := 0.6
var weapon: Node3D
var body: Node3D
var ring: MeshInstance3D
var ring_mat: StandardMaterial3D
var hop := 0.0
var yellow_chance := 0.25
var speed := 3.0
var sway := 0.0
var _flared := false


func _ready() -> void:
	_setup_base(1.75, 0.5)
	body = Node3D.new()
	vis.add_child(body)
	var skin := Color("7fcf6a")
	var b := Toon.add(body, Toon.sphere(0.52, 24), skin, Vector3(0, 0.62, 0))
	b.scale = Vector3(1.0, 0.95, 0.95)
	var belly := Toon.add(body, Toon.sphere(0.36, 18), Color("c8eeb0"), Vector3(0, 0.5, -0.24), false)
	belly.scale = Vector3(1.0, 0.9, 0.5)
	for sx in [-1.0, 1.0]:
		var ear := Toon.add(body, Toon.cyl(0.0, 0.13, 0.45, 12), skin, Vector3(0.5 * sx, 0.85, 0))
		ear.rotation.z = -1.2 * sx
		var e := Toon.add(body, Toon.sphere(0.11, 14), Color("fff3a0"), Vector3(0.17 * sx, 0.78, -0.43), false)
		e.scale = Vector3(1.0, 1.1, 0.5)
		Toon.add(body, Toon.sphere(0.05, 10), Color("2b2236"), Vector3(0.17 * sx, 0.77, -0.48), false)
		var brow := Toon.add(body, Toon.box(Vector3(0.18, 0.045, 0.04)), Color("2f5a2a"), Vector3(0.17 * sx, 0.92, -0.45), false)
		brow.rotation.z = -0.35 * sx
		var foot := Toon.add(body, Toon.sphere(0.13, 12), Color("5a8a3a"), Vector3(0.22 * sx, 0.08, -0.05))
		foot.scale = Vector3(1.0, 0.6, 1.3)
		var tooth := Toon.add(body, Toon.cyl(0.0, 0.035, 0.08, 6), Color.WHITE, Vector3(0.08 * sx, 0.6, -0.49), false)
		tooth.rotation.x = PI
	weapon = Node3D.new()
	weapon.position = Vector3(0.55, 0.6, -0.05)
	body.add_child(weapon)
	Toon.add(weapon, Toon.sphere(0.11, 12), skin)
	Toon.add(weapon, Toon.cyl(0.035, 0.035, 0.22, 8), Color("8a5a3c"), Vector3(0, 0.1, 0))
	Toon.add(weapon, Toon.box(Vector3(0.24, 0.04, 0.06)), Color("8a8aa0"), Vector3(0, 0.22, 0))
	var bl := MeshInstance3D.new()
	bl.mesh = Toon.box(Vector3(0.14, 0.62, 0.035))
	var bm := Toon.mat(Color("c9cfe0"), true, 0.0, 0.02)
	bl.material_override = bm
	bl.position = Vector3(0, 0.54, 0)
	weapon.add_child(bl)
	glow_mats.append(bm)
	_collect_mats(body)
	# 노란 회전베기 범위 표시
	ring = MeshInstance3D.new()
	ring.mesh = Toon.torus(SPIN_R - 0.12, SPIN_R)
	ring_mat = Toon.unshaded(Color(1.0, 0.82, 0.15, 0.0), true)
	ring.material_override = ring_mat
	ring.position.y = 0.05
	ring.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(ring)
	hop = randf() * TAU


func setup_floor(floor_n: int) -> void:
	max_hp = 3 + floor_n / 3
	hp = max_hp
	yellow_chance = minf(0.2 + floor_n * 0.04, 0.45)
	speed = minf(2.8 + floor_n * 0.12, 4.0)


func interrupt(t_: float) -> void:
	super.interrupt(t_)
	state = "wait"
	atk_cd = maxf(atk_cd, 0.8)
	weapon.rotation = Vector3.ZERO
	body.rotation.y = 0.0
	ring_mat.albedo_color.a = 0.0


func wants_token() -> bool:
	return active and not dead and stun <= 0.0 and state == "wait" and atk_cd <= 0.0


func grant_token() -> void:
	super.grant_token()
	state = "approach"
	t = 0.0


func _physics_process(delta: float) -> void:
	if dead:
		return
	if _common(delta):
		return
	var G := GameMain.I
	if not active or G.state != "play":
		_move(Vector3.ZERO)
		return
	var p := G.player
	var to := p.global_position - global_position
	to.y = 0.0
	var d := to.length()
	match state:
		"wait":
			# 바깥 원의 내 자리로 가서, 옆으로 조금씩 움직이며 기다립니다.
			_face(p.global_position, delta)
			atk_cd -= delta
			wait_t += delta
			sway += delta
			var target := slot_pos if slot_pos != Vector3.INF else p.global_position - to.normalized() * GameMain.OUTER_R
			var around := Vector3(-to.z, 0, to.x).normalized() if d > 0.01 else Vector3.RIGHT
			target += around * sin(sway * 0.9 + hop) * 0.9
			var off := target - global_position
			off.y = 0.0
			var v := Vector3.ZERO
			if off.length() > 0.25:
				var sp := speed if off.length() > 1.2 else 1.3
				v = off.normalized() * minf(sp, off.length() * 4.0)
			# 너무 가까우면(토큰 없음) 뒤로 물러남
			if d < GameMain.INNER_R + 0.6:
				v += -to.normalized() * 2.0
			_walk_anim(v, delta)
			_move(v)
		"approach":
			# 토큰을 받았으니 안쪽 자리로 들어와 공격
			_face(p.global_position, delta, 14.0)
			t += delta
			var target := G.inner_slot(self)
			var off := target - global_position
			off.y = 0.0
			var v := Vector3.ZERO
			if off.length() > 0.2:
				v = off.normalized() * speed * 1.3
			_walk_anim(v, delta)
			_move(v)
			if d < 2.3:
				_start_wind()
			elif t > 3.5:
				give_back_token()
				state = "wait"
				atk_cd = 0.5
		"wind":
			t += delta
			var dur := WIND_RED if kind == "red" else WIND_YELLOW
			var k := minf(t / dur, 1.0)
			if kind == "red":
				_face(p.global_position, delta, 6.0)
				weapon.rotation.x = lerpf(0.0, 1.7, 1.0 - pow(1.0 - k, 3.0))
			else:
				weapon.rotation = Vector3(0, 0, lerpf(0.0, -1.5, k))
				body.rotation.y = lerpf(0.0, 0.8, k)
				ring_mat.albedo_color.a = 0.25 + 0.5 * k
				ring.scale = Vector3.ONE * lerpf(0.6, 1.0, k)
			if not _flared and t >= dur - FLARE_LEAD:
				_flared = true
				flash_cue(weapon.global_position + Vector3(0, 0.45, 0), kind)
			var flick := 1.0 if _flared and fmod(t, 0.08) < 0.04 else 0.0
			set_glow(kind, k * 0.8 + flick * 0.5)
			body.position.x = sin(t * 60.0) * 0.03 * k
			_move(Vector3.ZERO)
			if t >= dur:
				_strike()
		"recover":
			t += delta
			if t > 0.3:
				weapon.rotation = weapon.rotation.lerp(Vector3.ZERO, 1.0 - exp(-6.0 * delta))
				body.rotation.y = lerp_angle(body.rotation.y, 0.0, 1.0 - exp(-8.0 * delta))
			_move(Vector3.ZERO)
			if t > 0.75:
				# 물러나서 다시 기다림
				state = "wait"
				atk_cd = randf_range(1.4, 2.6)


func _walk_anim(v: Vector3, delta: float) -> void:
	if v.length() > 0.3:
		hop += delta * (6.0 + v.length() * 1.5)
		body.position.y = absf(sin(hop)) * 0.13
	else:
		body.position.y = lerpf(body.position.y, 0.0, 1.0 - exp(-10.0 * delta))


func _start_wind() -> void:
	state = "wind"
	t = 0.0
	_flared = false
	kind = "yellow" if randf() < yellow_chance else "red"
	Sfx.play("warn" if kind == "red" else "warn_spike", 1.0, -9.0)


func _strike() -> void:
	var G := GameMain.I
	var p := G.player
	state = "recover"
	give_back_token()   # 한 번 휘두르면 토큰을 돌려줍니다
	t = 0.0
	set_glow("", 0.0)
	body.position.x = 0.0
	var to := p.global_position - global_position
	to.y = 0.0
	var d := to.length()
	if kind == "red":
		create_tween().tween_property(weapon, "rotation:x", -1.6, 0.07)
		Fx3D.slash_arc(global_position + Vector3(0, 0.7, 0), rotation.y, Color(1.0, 0.4, 0.4), 2.4, false)
		if d < 2.7 and (d < 0.6 or _fwd().dot(to / d) > 0.2):
			if p.try_parry(global_position + Vector3(0, 0.8, 0)):
				_parried()
				return
			p.hurt(global_position, 1)
		Sfx.play("slash", 0.8)
	else:
		var tw := create_tween()
		tw.tween_property(body, "rotation:y", body.rotation.y - TAU, 0.25)
		ring_mat.albedo_color.a = 0.0
		Fx3D.ring(global_position + Vector3(0, 0.15, 0), Color(1.0, 0.85, 0.3), SPIN_R, true)
		Sfx.play("smash", 1.1)
		G.add_shake(0.2)
		if d < SPIN_R + 0.3:
			if p.parry_on:
				G.dodge_only_warn(p.chest())
			p.hurt(global_position, 2)


func _parried() -> void:
	weapon.rotation = Vector3(-0.6, 0, 0.8)
	knock = -_fwd() * 5.0
	interrupt(1.5)
	stun_lbl.visible = true
