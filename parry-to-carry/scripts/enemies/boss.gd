class_name Boss
extends Enemy
## 보스: 그림자 단검왕 「녹타」 (10층마다, 1대1 결투).
## 너덜너덜한 보라 망토와 후드, 후드 밖으로 삐져나온 큰 귀, 찌그러진 왕관, 어둠 속에서 빛나는 눈, 양손의 휜 단검.
## 키는 플레이어의 약 2.5배(크기: 대).
##
## 1페이즈(체력 100~60%) — 근거리 단검
##   찌르기(빨강 1타) · 3연 베기(빨강, 마지막 타가 늦게) · 돌진 찌르기(중거리에서 파고듦) · 회전 베기(노랑, 드물게)
## 원거리(플레이어가 RANGED_D 이상 멀어지면)
##   단검 부채꼴 투척(빨강 3발, 레이저로 궤도 표시, 패링하면 녹타에게 되돌아감) · 그림자 단검비(노랑 바닥 원) → 그림자 걸음으로 다시 붙음
## 2페이즈(60% 이하, 분노) — 빨라지고, 연속 베기가 1타 늘고, 멈칫했다 치는 페이크, 플레이어 뒤쪽으로 그림자 걸음 기습
## 최후의 발악(체력 0) — 패링만 가능한 난타
##   사방으로 고속 이동하며 BARRAGE_N번 안팎 공격. 방향은 매번 90° 이상 바뀌고, 간격·동작이 매번 섞임.
##   맞을 때마다 하트 1개. 마지막 일격까지 버티면 녹타가 쓰러지고, 좌클릭 연타로 최종 공격.
##   연타에 실패하면 녹타가 체력 15%로 다시 일어서고, 다음에 0이 되면 바로 연타 단계로 갑니다.

const TITLE := "그림자 단검왕 녹타"
const EYE := Color("c9a0ff")
const EYE_RAGE := Color("ff4a6a")
const CLOAK := Color("4a3570")
const CLOAK_D := Color("2e2048")
const SKIN := Color("6fae5c")
const GOLD := Color("ffcf4a")
const SCALE := 2.4
const REACH := 3.7          # 단검에 맞는 거리
const PARRY_REACH := 4.6    # 패링 판정 거리(넉넉하게, 방향 무관)
const RANGED_D := 7.0
const PHASE2_K := 0.6
const SPIN_R := 3.6
const RAIN_R := 1.3
const RAIN_T := 1.3
const THROW_T := 0.85
const THROW_LOCK := 0.15
const DAGGER_SPEED := 15.0
## 난타
const BARRAGE_N := 17                      # 마지막 일격 전까지의 공격 횟수(쌍타는 2번으로 셈)
const BARRAGE_GAPS := [0.55, 0.7, 0.9, 1.2]  # 공격 사이 간격 후보(같은 간격 연속 금지, 1.2 = 멈칫 페이크)
const MOTIONS := ["dash", "dive", "pass", "twin", "shadow"]
const TWIN_GAP := 0.28                     # 회전 2연타의 두 번째 타격까지
const MOVE_T := 0.2                        # 타격 직전 파고드는 시간
const FINAL_GAP := 1.5

var state := "intro"   # intro, chase, wind, recover, throw, rain, step, roar, barrage, groggy, dying
var t := 0.0
var phase2 := false
var final_ready := false
var action_cd := 1.2
var speed := 3.3
var seq: Array = []
var step_i := 0
var cur: Dictionary = {}
var _flared := false
var _roar_done := false
var _next_state := "chase"
var _ghost_t := 0.0
# 모델
var body: Node3D
var hand_r: Node3D
var hand_l: Node3D
var head: Node3D
var eye_mats: Array[StandardMaterial3D] = []
var pose_r := Vector3.ZERO
var pose_l := Vector3.ZERO
var twist := 0.0
var pose_rate := 10.0
var _bob := 0.0
# 예고 표시
var marks: Array[Telegraph] = []
var lasers: Array[Telegraph] = []
var throw_dirs: Array[Vector3] = []
var rain_spots: Array[Vector3] = []
var _rain_dropped := false
# 난타
var plan: Array = []
var bi := 0
var bt := 0.0
var barrage_total := 0
var barrage_parried := 0
var barrage_hits_taken := 0
var _appeared := -1
var _from := Vector3.ZERO
var _to := Vector3.ZERO
var _after := Vector3.ZERO
var _pass_tw: Tween


func _ready() -> void:
	_setup_base(3.4, 1.0)
	radius = 1.45   # 망토 폭(겹침 방지·피격 거리)
	glow.position = Vector3(0, 2.2, -1.0)
	glow.omni_range = 7.0
	stun_lbl.position.y = 3.9
	body = Node3D.new()
	body.scale = Vector3.ONE * SCALE
	vis.add_child(body)
	_build()
	_collect_mats(body)


func _build() -> void:
	# 장화
	for sx in [-1.0, 1.0]:
		var boot := Toon.add(body, Toon.sphere(0.14, 12), Color("2a2036"), Vector3(0.17 * sx, 0.07, -0.05))
		boot.scale = Vector3(1.0, 0.6, 1.4)
	# 망토(아래로 퍼지는 원뿔) + 너덜너덜한 밑단
	Toon.add(body, Toon.cyl(0.22, 0.6, 0.95, 24), CLOAK, Vector3(0, 0.5, 0))
	for i in 11:
		var a := TAU * i / 11.0
		var tat := Toon.add(body, Toon.box(Vector3(0.17, 0.15 + 0.05 * (i % 3), 0.04)), CLOAK_D, Vector3(sin(a) * 0.58, 0.05, cos(a) * 0.58))
		tat.rotation = Vector3(0.25, a, 0.2 * (1 if i % 2 == 0 else -1))
	# 동글동글한 배(망토 앞이 벌어져 보임)
	var belly := Toon.add(body, Toon.sphere(0.36, 20), SKIN, Vector3(0, 0.52, -0.26))
	belly.scale = Vector3(1.0, 0.95, 0.55)
	Toon.add(body, Toon.torus(0.2, 0.32), CLOAK_D, Vector3(0, 0.98, 0))
	Toon.add(body, Toon.sphere(0.06, 10), GOLD, Vector3(0, 0.93, -0.3), true, 0.6)
	# 머리: 후드 + 어두운 얼굴 + 빛나는 눈 + 큰 코 + 삐져나온 귀 + 찌그러진 왕관
	head = Node3D.new()
	head.position = Vector3(0, 1.22, 0)
	body.add_child(head)
	var hood := Toon.add(head, Toon.sphere(0.46, 24), CLOAK, Vector3(0, 0.03, 0.06))
	hood.scale = Vector3(1.05, 1.02, 1.0)
	var face := Toon.add(head, Toon.sphere(0.3, 18), Color("1a1226"), Vector3(0, -0.04, -0.3), false)
	face.scale = Vector3(1.0, 0.88, 0.5)
	for sx in [-1.0, 1.0]:
		var eye := Toon.add(head, Toon.sphere(0.07, 12), EYE, Vector3(0.12 * sx, 0.0, -0.45), false, 3.0)
		eye.scale = Vector3(1.25, 0.75, 0.5)
		eye_mats.append(eye.material_override as StandardMaterial3D)
		var brow := Toon.add(head, Toon.box(Vector3(0.14, 0.03, 0.03)), Color("0e0a16"), Vector3(0.12 * sx, 0.08, -0.46), false)
		brow.rotation.z = -0.45 * sx
		var ear := Toon.add(head, Toon.cyl(0.0, 0.13, 0.62, 12), SKIN, Vector3(0.52 * sx, 0.06, 0.02))
		ear.rotation.z = -1.25 * sx
		var tooth := Toon.add(head, Toon.cyl(0.0, 0.03, 0.07, 6), Color.WHITE, Vector3(0.06 * sx, -0.18, -0.42), false)
		tooth.rotation.x = PI
	Toon.add(head, Toon.sphere(0.075, 12), SKIN, Vector3(0, -0.09, -0.46))
	var tip := Toon.add(head, Toon.cyl(0.0, 0.17, 0.38, 14), CLOAK, Vector3(0, 0.4, 0.22))
	tip.rotation.x = 0.7
	var crown := Node3D.new()
	crown.position = Vector3(0.04, 0.44, -0.04)
	crown.rotation = Vector3(-0.1, 0.0, 0.2)   # 비뚤어진 왕관
	head.add_child(crown)
	Toon.add(crown, Toon.cyl(0.2, 0.18, 0.12, 16), GOLD, Vector3.ZERO, true, 0.3)
	for i in 4:
		var a := TAU * i / 4.0 + 0.4
		Toon.add(crown, Toon.cyl(0.0, 0.05, 0.15 if i != 2 else 0.08, 6), GOLD, Vector3(sin(a) * 0.17, 0.12, cos(a) * 0.17), true, 0.3)
	Toon.add(crown, Toon.sphere(0.045, 8), Color("ff4a6a"), Vector3(0, 0.0, -0.19), false, 1.5)
	# 양손 + 휜 단검(손 기준 +Y 방향으로 뻗음)
	hand_r = _hand(1.0)
	hand_l = _hand(-1.0)


func _hand(sx: float) -> Node3D:
	var h := Node3D.new()
	h.position = Vector3(0.56 * sx, 0.62, -0.16)
	body.add_child(h)
	var sleeve := Toon.add(h, Toon.cyl(0.15, 0.1, 0.34, 12), CLOAK, Vector3(0.02 * sx, -0.02, 0.12))
	sleeve.rotation.x = 1.1
	Toon.add(h, Toon.sphere(0.12, 12), SKIN)
	Toon.add(h, Toon.cyl(0.03, 0.03, 0.18, 6), Color("5a3a2c"), Vector3(0, 0.1, 0))
	Toon.add(h, Toon.box(Vector3(0.2, 0.035, 0.06)), GOLD, Vector3(0, 0.2, 0))
	var bm := Toon.mat(Color("d9dcef"), true, 0.0, 0.015)
	glow_mats.append(bm)
	var b1 := MeshInstance3D.new()
	b1.mesh = Toon.box(Vector3(0.085, 0.3, 0.025))
	b1.material_override = bm
	b1.position = Vector3(0, 0.36, 0)
	h.add_child(b1)
	var b2 := MeshInstance3D.new()
	b2.mesh = Toon.box(Vector3(0.075, 0.26, 0.025))
	b2.material_override = bm
	b2.position = Vector3(0.035 * sx, 0.6, 0)
	b2.rotation.z = -0.28 * sx
	h.add_child(b2)
	var tp := MeshInstance3D.new()
	tp.mesh = Toon.cyl(0.0, 0.04, 0.1, 4)
	tp.material_override = bm
	tp.position = Vector3(0.075 * sx, 0.77, 0)
	tp.rotation.z = -0.28 * sx
	h.add_child(tp)
	return h


func setup_floor(floor_n: int) -> void:
	var tier := maxi(floor_n / GameMain.BOSS_EVERY, 1)
	max_hp = 50 + (tier - 1) * 20
	hp = max_hp
	speed = 3.3 + (tier - 1) * 0.3


func aim_point() -> Vector3:
	return global_position + Vector3(0, 1.6, 0)


func in_barrage() -> bool:
	return state == "barrage"


## 지금 막 공격하려는 중인지(플레이어가 패링할 때 이쪽을 봄)
func is_threat() -> bool:
	return state == "wind" or state == "barrage" or state == "throw"


## 다음 빨간 타격까지 남은 시간(봇·디버그용). 없으면 INF.
func time_to_hit() -> float:
	if state == "wind" and cur.get("kind", "red") == "red":
		return cur["w"] - t
	if state == "barrage" and bi < plan.size():
		return plan[bi]["hit"] - bt
	return INF


func wants_token() -> bool:
	return false


# ───────────────────────── 피해 / 경직

func take_damage(dmg: int, dir: Vector3, big: bool) -> void:
	if dead or state in ["intro", "roar", "barrage", "groggy", "dying"]:
		return
	hp -= dmg
	_flash = 1.0
	knock = dir.normalized() * (1.2 if big else 0.5)
	Sfx.play("hit_enemy", randf_range(0.75, 0.9))
	Fx3D.burst(aim_point(), Color("ffffff") if not big else Color("ffcf4a"), 16 if not big else 34, 6.0, 0.08)
	Fx3D.pop_text(aim_point() + Vector3(0, 1.6, 0), str(dmg), Color("ffcf4a") if big else Color.WHITE, 1.1 if big else 0.75)
	if hp <= 0:
		hp = 0
		if final_ready:
			_start_groggy()
		else:
			_start_barrage()
	elif not phase2 and hp <= max_hp * PHASE2_K:
		_start_roar(true)


func stun_for(t_: float) -> void:
	if dead or state in ["intro", "roar", "barrage", "groggy", "dying"]:
		return
	interrupt(minf(t_, 1.5))   # 모래시계 정지는 보스에게 짧게만
	stun_lbl.visible = true


func interrupt(t_: float) -> void:
	super.interrupt(t_)
	_clear_marks()
	seq.clear()
	state = "chase"
	action_cd = maxf(action_cd, 0.6)
	pose_r = Vector3.ZERO
	pose_l = Vector3.ZERO
	twist = 0.0


func _clear_marks() -> void:
	for m in marks:
		if is_instance_valid(m):
			m.vanish(0.15)
	marks.clear()
	for l in lasers:
		if is_instance_valid(l):
			l.vanish(0.1)
	lasers.clear()


# ───────────────────────── 매 프레임

func _process(delta: float) -> void:
	# 손·몸 자세를 목표 자세로 부드럽게(타격 순간은 pose_rate를 높여 휙)
	var k := 1.0 - exp(-pose_rate * delta)
	hand_r.rotation = hand_r.rotation.lerp(pose_r, k)
	hand_l.rotation = hand_l.rotation.lerp(pose_l, k)
	body.rotation.y = lerp_angle(body.rotation.y, twist, k)


func _physics_process(delta: float) -> void:
	if dead:
		return
	var G := GameMain.I
	if state == "barrage":
		_barrage(delta)
		return
	if state == "groggy" or state == "dying":
		_move(Vector3.ZERO)
		return
	if _common(delta):
		return
	if not active or G.state != "play":
		_move(Vector3.ZERO)
		return
	var p := G.player
	var to := p.global_position - global_position
	to.y = 0.0
	var d := to.length()
	match state:
		"intro":
			# 등장 포효
			t += delta
			_face(p.global_position, delta, 4.0)
			if not _roar_done:
				_roar_done = true
				_roar_fx(1.0)
			body.scale = Vector3.ONE * SCALE * (1.0 + 0.04 * sin(t * 30.0) * maxf(1.0 - t, 0.0))
			_move(Vector3.ZERO)
			if t > 1.4:
				body.scale = Vector3.ONE * SCALE
				state = "chase"
				action_cd = 0.6
		"roar":
			t += delta
			_move(Vector3.ZERO)
			body.scale = Vector3.ONE * SCALE * (1.0 + 0.05 * sin(t * 34.0) * maxf(1.2 - t, 0.0))
			if t > 1.2:
				body.scale = Vector3.ONE * SCALE
				state = _next_state
				action_cd = 0.4
		"chase":
			_face(p.global_position, delta, 8.0)
			action_cd -= delta
			var v := Vector3.ZERO
			if d > 2.7:
				v = G.dungeon.steer(global_position, p.global_position) * speed
			_walk(v, delta)
			_move(v)
			if action_cd <= 0.0:
				_choose(d)
		"wind":
			_wind(delta, to, d)
		"recover":
			t += delta
			_face(p.global_position, delta, 3.0)
			_move(Vector3.ZERO)
			if t > cur.get("rec", 0.9):
				pose_rate = 6.0
				pose_r = Vector3.ZERO
				pose_l = Vector3.ZERO
				twist = 0.0
				state = "chase"
		"throw":
			_throw(delta)
		"rain":
			_rain(delta)
		"step":
			t += delta
			_move(Vector3.ZERO)
			if t >= 0.22:
				_step_appear()


func _walk(v: Vector3, delta: float) -> void:
	if v.length() > 0.3:
		_bob += delta * (5.0 + v.length())
		body.position.y = absf(sin(_bob)) * 0.12
		pose_r = Vector3(0.3 + sin(_bob) * 0.2, 0, -0.2)
		pose_l = Vector3(0.3 - sin(_bob) * 0.2, 0, 0.2)
	else:
		body.position.y = lerpf(body.position.y, 0.0, 1.0 - exp(-10.0 * delta))


# ───────────────────────── 행동 고르기

func _choose(d: float) -> void:
	var r := randf()
	if d > RANGED_D:
		if r < 0.55:
			_start_throw()
		else:
			_start_rain()
		return
	if d > 3.9:
		if r < 0.55 or d > 5.6:
			_combo([{"w": 0.8, "move": "dash"}])
		else:
			action_cd = 0.3
		return
	if r < 0.1:
		_combo([{"w": 1.5, "move": "spin", "kind": "yellow"}])
	elif phase2 and r < 0.3:
		_start_step(true)
	elif r < 0.42:
		_combo([{"w": 0.75, "move": "stab"}])
	elif phase2:
		_combo([{"w": 0.58, "move": "slash_r"}, {"w": 0.46, "move": "slash_l"}, {"w": 0.46, "move": "slash_r"}, {"w": 0.9, "move": "stab"}])
	else:
		_combo([{"w": 0.62, "move": "slash_r"}, {"w": 0.47, "move": "slash_l"}, {"w": 0.88, "move": "stab"}])


func _combo(steps: Array) -> void:
	seq = steps
	# 2페이즈: 연속 공격 중 한 타를 멈칫했다가 늦게(섬광은 언제나 타격 0.42초 전이라 정직함)
	if phase2 and seq.size() > 1 and randf() < 0.6:
		var i := randi_range(1, seq.size() - 1)
		seq[i]["w"] += 0.38
		seq[i]["feint"] = true
	step_i = 0
	_begin_step()


func _begin_step() -> void:
	cur = seq[step_i]
	if not cur.has("kind"):
		cur["kind"] = "red"
	cur["rec"] = 0.7 if phase2 else 0.95
	state = "wind"
	t = 0.0
	_flared = false
	pose_rate = 9.0
	match cur["move"]:
		"slash_r":
			pose_r = Vector3(1.8, 0, -0.5)
			twist = 0.45
		"slash_l":
			pose_l = Vector3(1.8, 0, 0.5)
			twist = -0.45
		"stab", "dash":
			pose_r = Vector3(1.2, 0, 0.0)
			pose_l = Vector3(0.4, 0, 0.3)
			twist = 0.25
		"spin":
			pose_r = Vector3(0, 0, -1.6)
			pose_l = Vector3(0, 0, 1.6)
			twist = 0.0
			var ring := Telegraph.make("circle", YELLOW)
			GameMain.I.world.add_child(ring)
			marks.append(ring)
			Sfx.play("charge", 1.1, -3.0)
	if step_i == 0:
		Sfx.play("warn" if cur["kind"] == "red" else "warn_spike", 0.8, -6.0)


func _wind(delta: float, to: Vector3, d: float) -> void:
	var G := GameMain.I
	var p := G.player
	t += delta
	var w: float = cur["w"]
	var k := minf(t / w, 1.0)
	var mv: String = cur["move"]
	if mv != "spin":
		_face(p.global_position, delta, 7.0)
	var v := Vector3.ZERO
	if mv == "dash" and t > w - 0.24 and d > 2.2:
		v = to / maxf(d, 0.01) * 17.0   # 돌진
		_ghost_t -= delta
		if _ghost_t <= 0.0:
			_ghost_t = 0.04
			Fx3D.afterimage(global_position, SCALE * 0.95)
	elif d > 3.0 and mv != "spin":
		v = to / maxf(d, 0.01) * 3.2   # 연속 베기 중에도 거리를 좁힘
	if mv == "spin":
		var ring: Telegraph = marks[0] if not marks.is_empty() else null
		if ring:
			ring.circle(global_position, SPIN_R, k, 0.4 + 0.5 * k)
		body.scale = Vector3.ONE * SCALE * Vector3(1.0 + 0.1 * k, 1.0 - 0.1 * k, 1.0 + 0.1 * k)
		if fmod(t, 0.07) < delta:
			Fx3D.converge(aim_point(), YELLOW, 3.4)
	if cur.get("feint", false) and t > w - 0.75 and t < w - 0.42:
		body.position.x = sin(t * 70.0) * 0.04   # 멈칫(손을 든 채 떨림)
	else:
		body.position.x = 0.0
	if not _flared and t >= w - FLARE_LEAD:
		_flared = true
		var hand := hand_l if mv == "slash_l" else hand_r
		flash_cue(hand.global_position + Vector3(0, 1.0, 0), cur["kind"])
	var flick := 1.0 if _flared and fmod(t, 0.08) < 0.04 else 0.0
	set_glow(cur["kind"], k * 0.8 + flick * 0.5)
	_move(v)
	if t >= w:
		_strike_step()


func _strike_step() -> void:
	var G := GameMain.I
	var p := G.player
	var to := p.global_position - global_position
	to.y = 0.0
	var d := to.length()
	set_glow("", 0.0)
	pose_rate = 40.0
	var mv: String = cur["move"]
	var parried := false
	if cur["kind"] == "red":
		match mv:
			"slash_r":
				pose_r = Vector3(-1.5, 0, 0.7)
				twist = -0.5
			"slash_l":
				pose_l = Vector3(-1.5, 0, -0.7)
				twist = 0.5
			_:
				pose_r = Vector3(-1.6, 0, 0)
				twist = -0.2
		Fx3D.slash_arc(global_position + Vector3(0, 1.3, 0), rotation.y, Color(1.0, 0.4, 0.5), 3.6, true, -1.0 if mv == "slash_l" else 1.0)
		Sfx.play("slash_big", randf_range(0.75, 0.85), -2.0)
		if d < PARRY_REACH and p.try_parry(aim_point()):
			parried = true
			knock = -to.normalized() * 2.2
		elif d < REACH and (d < 1.2 or _fwd().dot(to / d) > 0.0):
			p.hurt(global_position, 1)
	else:
		# 노랑 회전 베기
		var tw := create_tween()
		tw.tween_property(body, "rotation:y", body.rotation.y - TAU, 0.3)
		body.scale = Vector3.ONE * SCALE
		_clear_marks()
		Fx3D.ring(global_position + Vector3(0, 0.15, 0), YELLOW, SPIN_R, true)
		Fx3D.burst(global_position + Vector3(0, 1.0, 0), YELLOW, 60, 10.0, 0.09, 0.6)
		Sfx.play("smash", 0.7)
		G.add_shake(0.6)
		if d < SPIN_R + 0.3:
			if p.parry_on:
				G.dodge_only_warn(p.chest())
			p.hurt(global_position, 2)
	step_i += 1
	if parried and step_i >= seq.size():
		# 마지막 타를 패링당하면 크게 휘청(반격 기회)
		knock = -to.normalized() * 4.0
		interrupt(1.3)
		stun_lbl.visible = true
		return
	if step_i < seq.size():
		_begin_step()
	else:
		state = "recover"
		t = 0.0
		action_cd = randf_range(0.3, 0.9) if phase2 else randf_range(0.6, 1.3)


# ───────────────────────── 원거리: 단검 부채꼴 투척(빨강) / 그림자 단검비(노랑)

func _start_throw() -> void:
	state = "throw"
	t = 0.0
	_flared = false
	pose_rate = 8.0
	pose_r = Vector3(2.2, 0, -0.6)
	pose_l = Vector3(2.2, 0, 0.6)
	_clear_marks()
	throw_dirs.clear()
	for i in 3:
		var l := Telegraph.make("laser", RED)
		GameMain.I.world.add_child(l)
		lasers.append(l)
		throw_dirs.append(Vector3.FORWARD)
	Sfx.play("warn", 0.8, -6.0)


func _throw_from() -> Vector3:
	return global_position + Vector3(0, 1.7, 0) + _fwd() * 0.8


func _throw(delta: float) -> void:
	var G := GameMain.I
	var p := G.player
	t += delta
	var k := minf(t / THROW_T, 1.0)
	_move(Vector3.ZERO)
	var locked := t >= THROW_T - THROW_LOCK
	if not locked:
		_face(p.global_position, delta, 10.0)
		var c := (p.chest() - _throw_from()).normalized()
		for i in 3:
			throw_dirs[i] = c.rotated(Vector3.UP, (i - 1) * 0.22)
	for i in lasers.size():
		var a := (1.0 if fmod(t, 0.06) < 0.03 else 0.55) if locked else 0.35 + 0.45 * k
		lasers[i].laser(_throw_from(), throw_dirs[i], 30.0, a)
	if not _flared and t >= THROW_T - FLARE_LEAD:
		_flared = true
		flash_cue(_throw_from() + Vector3(0, 0.4, 0), "red")
	set_glow("red", k)
	if t >= THROW_T:
		pose_rate = 30.0
		pose_r = Vector3(-1.2, 0, 0.3)
		pose_l = Vector3(-1.2, 0, -0.3)
		set_glow("", 0.0)
		for i in 3:
			var a := Arrow.new()
			a.dagger = true
			a.setup(_throw_from(), _throw_from() + throw_dirs[i], DAGGER_SPEED, false, self)
			G.world.add_child(a)
			a.global_position = _throw_from()
		_clear_marks()
		Sfx.play("arrow", 0.8)
		Sfx.play("swoosh", 0.7)
		_after_ranged()


func _start_rain() -> void:
	var G := GameMain.I
	state = "rain"
	t = 0.0
	_flared = false
	_rain_dropped = false
	pose_rate = 6.0
	pose_r = Vector3(2.8, 0, -0.2)
	pose_l = Vector3(2.8, 0, 0.2)
	_clear_marks()
	rain_spots.clear()
	var pp := G.player.global_position
	rain_spots.append(Vector3(pp.x, 0, pp.z))
	var tries := 0
	while rain_spots.size() < 5 and tries < 40:
		tries += 1
		var a := randf() * TAU
		var r := randf_range(2.2, 5.0)
		var c := Vector3(pp.x + cos(a) * r, 0, pp.z + sin(a) * r)
		if not G.inside_room(c):
			continue
		var ok := true
		for s in rain_spots:
			if s.distance_to(c) < RAIN_R * 1.6:
				ok = false
				break
		if ok:
			rain_spots.append(c)
	for s in rain_spots:
		var m := Telegraph.make("circle", YELLOW)
		G.world.add_child(m)
		marks.append(m)
	Sfx.play("warn_spike", 0.85, -4.0)


func _rain(delta: float) -> void:
	var G := GameMain.I
	var p := G.player
	t += delta
	var k := minf(t / RAIN_T, 1.0)
	_face(p.global_position, delta, 5.0)
	_move(Vector3.ZERO)
	for i in marks.size():
		marks[i].circle(rain_spots[i], RAIN_R, k, 0.4 + 0.5 * k)
	if not _flared and t >= RAIN_T - FLARE_LEAD:
		_flared = true
		flash_cue(rain_spots[0] + Vector3(0, 1.2, 0), "yellow")
	set_glow("yellow", k)
	if not _rain_dropped and t >= RAIN_T - 0.14:
		_rain_dropped = true
		for s in rain_spots:
			_drop_dagger(s)
	if t >= RAIN_T:
		set_glow("", 0.0)
		_clear_marks()
		Sfx.play("smash", 1.2)
		G.add_shake(0.35)
		for s in rain_spots:
			Fx3D.burst(s + Vector3(0, 0.2, 0), YELLOW, 16, 5.0, 0.07)
			if Vector2(p.global_position.x - s.x, p.global_position.z - s.z).length() < RAIN_R + 0.3:
				if p.parry_on:
					G.dodge_only_warn(p.chest())
				p.hurt(s, 1)
		pose_r = Vector3.ZERO
		pose_l = Vector3.ZERO
		_after_ranged()


func _drop_dagger(at: Vector3) -> void:
	var n := Node3D.new()
	GameMain.I.world.add_child(n)
	n.global_position = at + Vector3(0, 7.0, 0)
	var b := Toon.add(n, Toon.box(Vector3(0.12, 0.7, 0.04)), Color("e8e0ff"), Vector3(0, 0.35, 0), true, 1.5)
	b.rotation.x = PI
	var tw := n.create_tween()
	tw.tween_property(n, "global_position", at + Vector3(0, 0.3, 0), 0.14).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
	tw.tween_interval(0.4)
	tw.tween_property(n, "scale", Vector3.ZERO, 0.15)
	tw.tween_callback(n.queue_free)


## 원거리 공격 뒤에는 그림자 걸음으로 다시 붙습니다.
func _after_ranged() -> void:
	state = "step"
	t = 0.0
	_step_behind = phase2 and randf() < 0.5
	_vanish()


# ───────────────────────── 그림자 걸음(사라졌다가 플레이어 곁에 나타남)

var _step_behind := false


func _start_step(behind: bool) -> void:
	state = "step"
	t = 0.0
	_step_behind = behind
	_vanish()


func _vanish() -> void:
	Fx3D.afterimage(global_position, SCALE * 0.95, Color(0.55, 0.3, 1.0), 0.45)
	Fx3D.burst(global_position + Vector3(0, 1.0, 0), Color("6a3aa0"), 30, 5.0, 0.12, 0.5, 2.0)
	Sfx.play("vanish", 0.9)
	vis.visible = false
	set_glow("", 0.0)


func _step_appear() -> void:
	var G := GameMain.I
	var pp := G.player.global_position
	var cf := Vector3(-sin(G.cam_yaw), 0, -cos(G.cam_yaw))
	var base := cf.rotated(Vector3.UP, PI + randf_range(-0.7, 0.7) * (1.0 if randf() < 0.5 else -1.0)) if _step_behind else (global_position - pp).normalized()
	if base.length() < 0.1:
		base = cf
	var spot := pp + base * 2.5
	for i in 8:
		var c := pp + base.rotated(Vector3.UP, i * 0.8 * (1 if i % 2 == 0 else -1)) * 2.5
		if G.inside_room(c) and G.inside_room(pp + (c - pp) * 1.4):
			spot = c
			break
	global_position = Vector3(spot.x, 0, spot.z)
	var to := pp - global_position
	rotation.y = atan2(-to.x, -to.z)
	vis.visible = true
	Fx3D.burst(global_position + Vector3(0, 1.0, 0), Color("6a3aa0"), 30, 5.0, 0.12, 0.5, 2.0)
	Sfx.play("vanish", 1.3)
	_combo([{"w": 0.72, "move": "stab"}])


# ───────────────────────── 2페이즈 / 포효

func _start_roar(to_phase2: bool) -> void:
	_clear_marks()
	seq.clear()
	set_glow("", 0.0)
	vis.visible = true
	state = "roar"
	t = 0.0
	_next_state = "chase"
	if to_phase2:
		phase2 = true
		speed += 0.9
		for m in eye_mats:
			m.albedo_color = EYE_RAGE
			m.emission = EYE_RAGE
		GameMain.I.hud.banner("녹타가 분노했다!", "더 빠르고, 더 교활해집니다", EYE_RAGE, 1.4)
	_roar_fx(1.0)


func _roar_fx(k: float) -> void:
	var G := GameMain.I
	Sfx.play("roar", 1.0)
	G.add_shake(0.8 * k)
	G.fov_kick(0.6 * k)
	Fx3D.ring(global_position + Vector3(0, 0.2, 0), Color("b06cff"), 7.0, true)
	Fx3D.ring(global_position + Vector3(0, 0.2, 0), Color.WHITE, 4.5, true)
	pose_rate = 12.0
	pose_r = Vector3(2.4, 0, -0.9)
	pose_l = Vector3(2.4, 0, 0.9)
	var tw := create_tween()
	tw.tween_interval(1.0)
	tw.tween_callback(func():
		pose_r = Vector3.ZERO
		pose_l = Vector3.ZERO)


# ───────────────────────── 최후의 발악: 패링 전용 난타

func _start_barrage() -> void:
	var G := GameMain.I
	_clear_marks()
	seq.clear()
	stun = 0.0
	stun_lbl.visible = false
	set_glow("", 0.0)
	vis.visible = true
	state = "barrage"
	bt = 0.0
	bi = 0
	_appeared = -1
	barrage_parried = 0
	barrage_hits_taken = 0
	_build_plan()
	barrage_total = plan.size()
	G.player.parry_only = true
	G.player.set_empowered(false)
	G.set_boss_mood(true)
	G.hud.banner("최후의 발악!", "녹타가 사방에서 달려듭니다. 패링에만 집중하세요!", EYE_RAGE, 1.6)
	_roar_fx(1.2)


## 난타 계획: 간격·동작·방향을 매번 섞습니다.
## - 간격: BARRAGE_GAPS에서 고르되 직전과 같은 간격 금지, 뒤로 갈수록 조금씩 빨라짐(최소 0.5초)
## - 동작: 직전과 같은 동작 금지, 회전 2연타는 두 번째 타격이 0.28초 뒤에 한 번 더
## - 방향: 직전 방향에서 90°~270° 돌아간 쪽(같은 쪽에서 연달아 오지 않음)
func _build_plan() -> void:
	plan.clear()
	var tt := 1.9
	var last_gap := -1.0
	var last_motion := ""
	var ang := randf() * TAU
	var count := 0
	while count < BARRAGE_N:
		var motion: String = MOTIONS[randi() % MOTIONS.size()]
		while motion == last_motion or (motion == "twin" and count >= BARRAGE_N - 1):
			motion = MOTIONS[randi() % MOTIONS.size()]
		if count > 0:
			var g: float = BARRAGE_GAPS[randi() % BARRAGE_GAPS.size()]
			while is_equal_approx(g, last_gap):
				g = BARRAGE_GAPS[randi() % BARRAGE_GAPS.size()]
			last_gap = g
			var tempo := lerpf(1.0, 0.85, float(count) / BARRAGE_N)
			tt += maxf(g * tempo, 0.5)
		plan.append({"hit": tt, "motion": motion, "ang": ang, "lead": last_gap if count > 0 else 1.9})
		count += 1
		if motion == "twin":
			tt += TWIN_GAP
			plan.append({"hit": tt, "motion": "twin2", "ang": ang, "lead": TWIN_GAP})
			count += 1
		last_motion = motion
		ang += randf_range(PI * 0.5, PI * 1.5)
	tt += FINAL_GAP
	plan.append({"hit": tt, "motion": "final", "ang": ang, "lead": FINAL_GAP})


func _barrage(delta: float) -> void:
	var G := GameMain.I
	if G.state != "play":
		return
	bt += delta
	if bi >= plan.size():
		return
	var s: Dictionary = plan[bi]
	var H: float = s["hit"]
	var mv: String = s["motion"]
	var prev_hit: float = plan[bi - 1]["hit"] if bi > 0 else 0.0
	var p := G.player
	# 1) 나타나기: 직전 타격 0.08초 뒤(첫 타는 포효가 끝날 무렵)
	if _appeared != bi and mv != "twin2" and bt >= (prev_hit + 0.08 if bi > 0 else 1.3):
		_appeared = bi
		_barrage_appear(s)
	if mv == "twin2":
		_appeared = bi
	# 2) 기다렸다가 타격 직전에 파고들기
	var mt := MOVE_T * (1.6 if mv == "final" else 1.0)
	if mv == "shadow":
		mt = 0.32
	var to := p.global_position - global_position
	to.y = 0.0
	if to.length() > 0.05:
		rotation.y = lerp_angle(rotation.y, atan2(-to.x, -to.z), 1.0 - exp(-18.0 * delta))
	if mv != "twin2" and _appeared == bi:
		if bt >= H - mt:
			var k := clampf((bt - (H - mt)) / mt, 0.0, 1.0)
			var e := k * k if mv != "shadow" else 1.0 - (1.0 - k) * (1.0 - k)
			global_position = _from.lerp(_to, e)
			_ghost_t -= delta
			if _ghost_t <= 0.0 and mv != "shadow":
				_ghost_t = 0.035
				Fx3D.afterimage(global_position, SCALE * 0.95, Color(0.6, 0.3, 1.0), 0.3)
		else:
			global_position = _from
	if mv == "twin" or mv == "twin2":
		body.rotation.y += delta * 16.0   # 빙글빙글 돌며 두 번
	# 3) 섬광(타격 0.42초 전)
	if not _flared and bt >= H - FLARE_LEAD:
		_flared = true
		flash_cue(global_position + Vector3(0, 2.2, 0), "red")
	var wk := clampf(1.0 - (H - bt) / 0.6, 0.0, 1.0)
	set_glow("red", wk * 0.9 + (0.5 if _flared and fmod(bt, 0.08) < 0.04 else 0.0))
	# 4) 타격
	if bt >= H:
		_barrage_hit(s)


func _barrage_appear(s: Dictionary) -> void:
	var G := GameMain.I
	var pp := G.player.global_position
	pp.y = 0.0
	var mv: String = s["motion"]
	var far := 2.0
	var near := 1.9
	match mv:
		"dash", "pass":
			far = 6.0
		"dive":
			far = 2.6
		"twin":
			far = 2.3
		"shadow":
			far = 1.9
		"final":
			far = 3.2
			near = 1.8
	# 방이 막혀 있으면 45°씩 돌려 빈 쪽에서 나타남
	var ang: float = s["ang"]
	for i in 8:
		var a := ang + i * 0.785 * (1 if i % 2 == 0 else -1)
		var u := Vector3(cos(a), 0, sin(a))
		if G.inside_room(pp + u * (far + 0.8)) and G.inside_room(pp - u * 3.8):
			ang = a
			break
	s["ang"] = ang
	if _pass_tw:
		_pass_tw.kill()
	var u2 := Vector3(cos(ang), 0, sin(ang))
	Fx3D.afterimage(global_position, SCALE * 0.95, Color(0.55, 0.3, 1.0), 0.35)
	_from = pp + u2 * far
	_to = pp + u2 * near
	_after = pp - u2 * 3.4
	match mv:
		"dive", "final":
			_from.y = 5.5 if mv == "dive" else 7.0
		"shadow":
			_from.y = -3.2
			Fx3D.burst(_to + Vector3(0, 0.1, 0), Color("2a1240"), 40, 3.0, 0.16, 0.6, 0.0)
	global_position = _from
	_flared = false
	_ghost_t = 0.0
	Sfx.play("vanish", randf_range(1.0, 1.4), -2.0)
	Fx3D.burst(_from + Vector3(0, 1.4, 0), Color("6a3aa0"), 20, 4.0, 0.12, 0.4, 0.0)
	pose_rate = 14.0
	match mv:
		"dash", "final":
			pose_r = Vector3(1.3, 0, 0)
			pose_l = Vector3(1.3, 0, 0)
		"pass":
			pose_r = Vector3(1.8, 0, -0.5)
			twist = 0.45
		"dive":
			pose_r = Vector3(2.7, 0, -0.3)
			pose_l = Vector3(2.7, 0, 0.3)
		"twin":
			pose_r = Vector3(0, 0, -1.6)
			pose_l = Vector3(0, 0, 1.6)
		"shadow":
			pose_l = Vector3(1.8, 0, 0.5)
			twist = -0.45


func _barrage_hit(s: Dictionary) -> void:
	var G := GameMain.I
	var p := G.player
	var mv: String = s["motion"]
	bi += 1
	_flared = false
	set_glow("", 0.0)
	pose_rate = 40.0
	pose_r = Vector3(-1.5, 0, 0.6)
	pose_l = Vector3(-1.5, 0, -0.6) if mv in ["dive", "twin", "twin2", "final", "shadow"] else pose_l
	twist = -twist
	Fx3D.slash_arc(global_position + Vector3(0, 1.3, 0), rotation.y, Color(1.0, 0.4, 0.5), 3.4, true, 1.0 if bi % 2 == 0 else -1.0)
	Sfx.play("slash_big", randf_range(0.8, 0.95), -2.0)
	var parried := p.global_position.distance_to(global_position) < PARRY_REACH + 1.0 and p.try_parry(aim_point())
	if parried:
		barrage_parried += 1
	else:
		barrage_hits_taken += 1
		p.barrage_hurt(global_position)
	if G.state != "play":
		return
	if mv == "pass":
		# 스쳐 지나감: 플레이어를 뚫고 반대편으로
		_pass_tw = create_tween()
		_pass_tw.tween_property(self, "global_position", _after, 0.07).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	elif mv == "final":
		_barrage_end(parried)


func _barrage_end(_parried: bool) -> void:
	var G := GameMain.I
	G.slowmo(1.6)
	G.add_shake(0.9)
	Fx3D.ring(global_position + Vector3(0, 0.2, 0), Color("ffd27a"), 6.0, true)
	_start_groggy()


## 쓰러져 무릎 꿇음 → 최종 공격(연타)
func _start_groggy() -> void:
	var G := GameMain.I
	_clear_marks()
	seq.clear()
	state = "groggy"
	vis.visible = true
	global_position.y = 0.0
	set_glow("", 0.0)
	stun_lbl.visible = true
	pose_rate = 6.0
	pose_r = Vector3(-0.6, 0, 0.9)
	pose_l = Vector3(-0.6, 0, -0.9)
	twist = 0.0
	var tw := create_tween()
	tw.tween_property(vis, "rotation:x", 0.35, 0.3)
	tw.parallel().tween_property(vis, "position:y", -0.35, 0.3)
	Sfx.play("stun", 0.8)
	G.player.parry_only = false
	G.finisher_start()


func finisher_hit(g: float) -> void:
	var G := GameMain.I
	_flash = 1.0
	Sfx.play("hit_enemy", randf_range(0.8, 1.1), -2.0)
	Fx3D.burst(aim_point() + Vector3(randf_range(-0.4, 0.4), randf_range(-0.3, 0.5), 0), Player.EMP_COL, 14, 6.0, 0.07)
	Fx3D.pop_text(aim_point() + Vector3(randf_range(-0.8, 0.8), 1.4 + g, 0), "%d%%" % int(g * 100.0), Player.EMP_COL, 0.6 + g * 0.5)
	G.add_shake(0.12 + g * 0.15)
	G.hitstop(0.025)
	body.position.x = randf_range(-0.06, 0.06)
	for m in flash_mats:
		m.emission_energy_multiplier = 1.2


func final_blow() -> void:
	var G := GameMain.I
	state = "dying"
	stun_lbl.visible = false
	G.slowmo(1.8)
	G.add_shake(1.0)
	G.fov_kick(1.0)
	G.hitstop(0.18)
	Sfx.play("slash_big", 0.7, 2.0)
	Sfx.play("break", 0.7)
	Sfx.play("clash", 0.8)
	Fx3D.flare(aim_point(), Player.EMP_COL, 9.0)
	Fx3D.burst(aim_point(), Color("ffe9a0"), 120, 14.0, 0.1, 0.9)
	Fx3D.burst(aim_point(), Color("b06cff"), 60, 9.0, 0.12, 1.0)
	Fx3D.ring(global_position + Vector3(0, 0.2, 0), Player.EMP_COL, 8.0, true)
	Fx3D.confetti(aim_point() + Vector3(0, 1.0, 0), 140)
	Fx3D.pop_text(aim_point() + Vector3(0, 2.2, 0), "최후의 일격!", Player.EMP_COL, 1.8)
	G.hud.flash_parry(0.8)
	G.set_boss_mood(false)
	var tw := create_tween()
	tw.set_ignore_time_scale(true)
	tw.tween_interval(0.7)
	tw.tween_callback(func():
		super_die()
		G.hud.banner("%s 격파!" % TITLE, "상자를 열고 북쪽 문으로 더 깊이 내려가세요!", GOLD, 2.4))


func super_die() -> void:
	if not dead:
		hp = 0
		die()


## 연타 실패: 체력 15%로 다시 일어섬. 다음에 0이 되면 바로 연타 단계.
func get_up() -> void:
	var G := GameMain.I
	final_ready = true
	hp = maxi(int(max_hp * 0.15), 1)
	stun_lbl.visible = false
	var tw := create_tween()
	tw.tween_property(vis, "rotation:x", 0.0, 0.3)
	tw.parallel().tween_property(vis, "position:y", 0.0, 0.3)
	G.set_boss_mood(false)
	G.hud.banner("녹타가 다시 일어섰다!", "한 번 더 쓰러뜨리면 다시 최후의 일격 기회!", EYE_RAGE, 1.6)
	_start_roar(false)


func die() -> void:
	_clear_marks()
	super.die()
