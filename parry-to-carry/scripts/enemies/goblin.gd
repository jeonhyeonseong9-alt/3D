class_name Goblin
extends Enemy
## 칼 든 고블린(근접). 공격 토큰이 없으면 플레이어 둘레 바깥 자리에서 옆걸음치며 기다리고,
## 토큰을 받으면 안쪽으로 들어와 한 번 휘두른 뒤 토큰을 돌려주고 물러납니다.
## - 빨간 빛 베기: 패링 가능. 패링당하면 크게 휘청입니다.
## - 노란 빛 회전베기: 패링 불가, 주변 전체 범위. 회피로 피하세요.

const WIND_RED := 0.65
const WIND_YELLOW := 1.9   # 노란 강공격: 기를 모으는 긴 준비 동작
## 패링당했을 때 뒤로 튕겨 나가는 세기(평타 넉백보다 큼)
const PARRY_KNOCK := 7.0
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
const HEAVY_CHANCE := 0.2   # 회전베기 강공격(두 번 연속은 없음)
var yellow_chance := 0.25
var speed := 3.0
var sway := 0.0
var _flared := false
var aura: MeshInstance3D
var aura_mat: StandardMaterial3D
var disc: MeshInstance3D
var disc_mat: StandardMaterial3D
var _spark_t := 0.0
## 몸 색(쌍칼 고블린 등 변종이 _init에서 바꿈)
var skin_col := Color("7fcf6a")
## 베기 궤적 방향(1 = 오른손, -1 = 왼손)
var swing_dir := 1.0


func _ready() -> void:
	_setup_base(1.75, 0.5)
	body = Node3D.new()
	vis.add_child(body)
	var skin := skin_col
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
	# 기 모으기 연출: 몸을 감싸는 빛 덩어리 + 바닥에서 범위까지 차오르는 원판
	aura = MeshInstance3D.new()
	aura.mesh = Toon.sphere(0.95, 24)
	aura_mat = Toon.unshaded(Color(1.0, 0.85, 0.2, 0.0), true)
	aura_mat.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	aura.material_override = aura_mat
	aura.position.y = 0.65
	aura.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	aura.visible = false
	add_child(aura)
	disc = MeshInstance3D.new()
	disc.mesh = Toon.cyl(SPIN_R, SPIN_R, 0.02, 40)
	disc_mat = Toon.unshaded(Color(1.0, 0.8, 0.15, 0.0), true)
	disc.material_override = disc_mat
	disc.position.y = 0.04
	disc.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	disc.visible = false
	add_child(disc)


func setup_floor(floor_n: int) -> void:
	# 보스 전 싸우는 층이 5개(예전 9개)라 층마다 늘어나는 양은 예전의 두 배: 1-1 39 → 1-2 47 → 1-3 55 → 1-4 63 → 1-5 71 → 2-1 87
	var d := GameMain.depth_of(floor_n)
	max_hp = 35 + d * 4   # 평타(10) 4~5대부터, 층마다 +8
	hp = max_hp
	yellow_chance = HEAVY_CHANCE   # 강공격 확률은 층과 상관없이 고정
	speed = minf(2.8 + d * 0.12, 4.0)


func interrupt(t_: float) -> void:
	super.interrupt(t_)
	state = "wait"
	atk_cd = maxf(atk_cd, 0.8)
	weapon.rotation = Vector3.ZERO
	body.rotation.y = 0.0
	ring_mat.albedo_color.a = 0.0
	_charge_off()


func wants_token() -> bool:
	return active and alerted and react_t <= 0.0 and not dead and stun <= 0.0 and state == "wait" and atk_cd <= 0.0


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
	if sentry(delta):
		return   # 아직 플레이어를 못 봄(또는 막 알아챈 순간)
	var p := G.player
	var to := p.global_position - global_position
	to.y = 0.0
	var d := to.length()
	match state:
		"wait":
			# 포위 자리를 따라 플레이어 주위를 빙빙 돌고, 가끔 한 발 들어왔다 빠지는 견제 동작.
			_face(p.global_position, delta)
			atk_cd -= delta
			wait_t += delta
			sway += delta
			bench_t -= delta
			var target: Vector3
			if slot_r > 0.0:
				target = G.slot_world(self)
			else:
				target = p.global_position - to.normalized() * GameMain.OUTER_R
			var out := target - p.global_position
			out.y = 0.0
			if out.length() > 0.01 and engaged:
				var feint := sin(sway * 1.7 + hop) * 0.45   # 들어왔다 빠지기(가까이 붙은 적만)
				target = p.global_position + out.normalized() * maxf(out.length() + feint, GameMain.INNER_R + 0.7)
			var off := target - global_position
			off.y = 0.0
			var v := Vector3.ZERO
			if off.length() > 0.15:
				var sp := speed if off.length() > 1.5 else 2.3
				if not engaged:
					sp = minf(sp, speed * 0.55)   # 바깥 원의 적은 천천히 서성임(떼로 달려오지 않게)
				v = G.dungeon.steer(global_position, target) * minf(sp, off.length() * 5.0)   # 벽에 막히면 돌아감
			# 토큰 없이 너무 붙으면 살짝 물러남(바깥 원 차례인 적은 더 멀리)
			if d < GameMain.INNER_R + 0.5 or (not engaged and d < GameMain.OUTER_R + 0.6):
				v += G.backoff_dir(global_position, -to) * 2.0   # 뒤가 벽이면 옆으로 비켜 물러남(벽에 붙지 않게)
			v += G.dungeon.wall_push(global_position, radius + 0.6) * 1.4   # 기다리는 동안 벽에 몸을 붙이지 않음
			_wait_extra(delta, d)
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
				v = G.dungeon.steer(global_position, target) * speed * 1.3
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
			var dur := wind_dur()
			var k := minf(t / dur, 1.0)
			if kind == "red":
				_face(p.global_position, delta, 6.0)
				weapon.rotation.x = lerpf(0.0, 1.7, 1.0 - pow(1.0 - k, 3.0))
			else:
				_charge(k, delta)
			if not _flared and t >= dur - FLARE_LEAD:
				_flared = true
				flash_cue(weapon.global_position + Vector3(0, 0.45, 0), kind)
			var flick := 1.0 if _flared and fmod(t, 0.08) < 0.04 else 0.0
			set_glow(kind, k * 0.8 + flick * 0.5)
			body.position.x = sin(t * 60.0) * 0.03 * k
			_move(_wind_step(to, d))
			if t >= dur:
				_strike()
		"recover":
			t += delta
			if t > 0.3:
				weapon.rotation = weapon.rotation.lerp(Vector3.ZERO, 1.0 - exp(-6.0 * delta))
				body.rotation.y = lerp_angle(body.rotation.y, 0.0, 1.0 - exp(-8.0 * delta))
			_move(Vector3.ZERO)
			if t > 0.75:
				# 물러나서 다시 기다림(다른 적이 있으면 바깥으로 빠져 잠깐 쉬며 차례를 넘김)
				state = "wait"
				bench_t = GameMain.BENCH_T
				atk_cd = randf_range(1.4, 2.6)


func _idle_anim(v: Vector3, delta: float) -> void:
	_walk_anim(v, delta)


## 기다리는 동안 추가 행동(쌍칼 고블린: 바깥 원에서 검기)
func _wait_extra(_delta: float, _d: float) -> void:
	pass


## 공격 준비 중 이동(기본: 제자리). 쌍칼 고블린은 두 번째 베기 때 따라붙음.
func _wind_step(_to: Vector3, _d: float) -> Vector3:
	return Vector3.ZERO


func _walk_anim(v: Vector3, delta: float) -> void:
	if v.length() > 0.3:
		hop += delta * (6.0 + v.length() * 1.5)
		body.position.y = absf(sin(hop)) * 0.13
	else:
		body.position.y = lerpf(body.position.y, 0.0, 1.0 - exp(-10.0 * delta))


## 강공격(노랑 회전베기)을 준비하는 동안은 슈퍼아머: 맞아도 끊기거나 밀리거나 기절하지 않음
func armor_now() -> String:
	if state == "wind" and kind == "yellow":
		return "super"
	return armor


func _start_wind() -> void:
	state = "wind"
	t = 0.0
	_flared = false
	# 강공격은 가끔, 두 번 연속으로는 안 씀
	kind = "yellow" if kind != "yellow" and randf() < yellow_chance else "red"
	if kind == "red":
		Sfx.play("warn", 1.0, -9.0)
	else:
		Sfx.play("warn_spike", 0.8, -4.0)
		Sfx.play("charge")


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
		if _red_hit():
			_parried()
	else:
		var tw := create_tween()
		tw.tween_property(body, "rotation:y", body.rotation.y - TAU, 0.25)
		ring_mat.albedo_color.a = 0.0
		_charge_off()
		Fx3D.ring(global_position + Vector3(0, 0.15, 0), Color(1.0, 0.85, 0.3), SPIN_R, true)
		Sfx.play("smash", 0.8)
		Sfx.play("hit", 0.7)
		Fx3D.burst(global_position + Vector3(0, 0.6, 0), Color(1.0, 0.86, 0.3), 50, 9.0, 0.08, 0.6)
		G.add_shake(0.5)
		G.fov_kick(0.4)
		if d < SPIN_R + 0.3:
			# 회심의 방패 + 차징 패링이면 회전베기도 일반 패링처럼 받아냄
			if p.try_parry(global_position + Vector3(0, 0.8, 0), true):
				_parried()
				return
			if p.parry_on:
				G.dodge_only_warn(p.chest())
			p.hurt(global_position, 2)


## 빨간 베기 한 번. 패링당했으면 true(반동 처리는 부르는 쪽에서).
func _red_hit(pitch: float = 0.8) -> bool:
	var p := GameMain.I.player
	var to := p.global_position - global_position
	to.y = 0.0
	var d := to.length()
	create_tween().tween_property(weapon, "rotation:x", -1.6, 0.07)
	Fx3D.slash_arc(global_position + Vector3(0, 0.7, 0), rotation.y, Color(1.0, 0.4, 0.4), 2.4, false, swing_dir)
	Sfx.play("slash", pitch)
	# 패링 판정은 넉넉하게(3.6m, 방향 무관), 맞는 판정은 3.0m 앞쪽
	if d < 3.6 and p.try_parry(global_position + Vector3(0, 0.8, 0)):
		return true
	if d < 3.0 and (d < 0.6 or _fwd().dot(to / d) > 0.1):
		p.hurt(global_position, 1)
	return false


## 지금 준비 중인 공격이 닿기까지 걸리는 시간.
func wind_dur() -> float:
	return WIND_RED if kind == "red" else WIND_YELLOW


func _parried() -> void:
	weapon.rotation = Vector3(-0.6, 0, 0.8)
	# 반동: 공격을 튕겨낸 충격으로 크게 뒤로 밀려남
	var away := global_position - GameMain.I.player.global_position
	away.y = 0.0
	knock = (away.normalized() if away.length() > 0.01 else -_fwd()) * PARRY_KNOCK
	interrupt(1.5)
	stun_lbl.visible = true


## 노란 강공격 준비: 몸을 웅크리며 부풀고, 주변의 빛이 빨려 들어오며, 바닥 원판이 범위까지 차오릅니다.
func _charge(k: float, delta: float) -> void:
	var e := 1.0 - pow(1.0 - k, 2.0)
	weapon.rotation = Vector3(0, 0, lerpf(0.0, -1.7, e))
	body.rotation.y = lerpf(0.0, 1.1, e)
	var shake := sin(t * (30.0 + 40.0 * k)) * 0.05 * k
	body.scale = Vector3(1.0 + 0.18 * e + shake, 1.0 - 0.16 * e, 1.0 + 0.18 * e - shake)
	body.position.y = 0.0
	ring_mat.albedo_color.a = 0.3 + 0.55 * k
	ring.scale = Vector3.ONE * lerpf(0.75, 1.0, e)
	disc.visible = true
	disc_mat.albedo_color.a = 0.08 + 0.2 * k
	disc.scale = Vector3(maxf(e, 0.02), 1.0, maxf(e, 0.02))
	aura.visible = true
	aura_mat.albedo_color.a = 0.06 + 0.32 * k
	aura.scale = Vector3.ONE * (0.8 + 0.5 * e + sin(t * 22.0) * 0.06 * k)
	_spark_t -= delta
	if _spark_t <= 0.0:
		_spark_t = lerpf(0.09, 0.03, k)
		Fx3D.converge(global_position + Vector3(0, 0.7, 0), Color(1.0, 0.86, 0.3), 2.4 - k * 0.6)


func _charge_off() -> void:
	if aura == null:
		return
	aura.visible = false
	disc.visible = false
	body.scale = Vector3.ONE
