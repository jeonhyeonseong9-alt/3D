class_name Boss
extends Enemy
## 보스: 그림자 단검왕 「녹타」 (스테이지 마지막 층 1-6 · 2-6 …, 1대1 결투).
## 너덜너덜한 보라 망토와 후드, 후드 밖으로 삐져나온 큰 귀, 찌그러진 왕관, 어둠 속에서 빛나는 눈, 양손의 휜 단검.
## 키는 플레이어의 약 2.5배(크기: 대).
##
## 컨셉: 이리저리 고속 이동하며 찌르고 빠지는 암살자. 평소에도 걷지 않고 짧게 휙휙 대시(잔상)하며 플레이어 둘레를 돕니다.
## 아머: 등장·포효·난타·쓰러짐 = 하이퍼아머(피해·이상효과 없음), 고속 이동·돌진·뒤로 빠지기 = 슈퍼아머(피해만 받음).
##
## 1페이즈(체력 100~60%) — 근거리 단검
##   찌르기(빨강 1타) · 엇박 4연타(빠른 베기 셋 → 한참 멈칫한 뒤 찌르기) · 짧은 2연타 · 돌진 찌르기 · 회전 베기(노랑, 드물게)
##   중거리에서도 휙 파고들며 연속 베기를 시작합니다.
## 원거리(플레이어가 RANGED_D 이상 멀어지면)
##   단검 부채꼴 투척(빨강 3발, 레이저로 궤도 표시, 패링하면 녹타에게 되돌아감) → 잠깐 지켜본 뒤(1.1초) 그림자 걸음으로 다시 붙음
## 그림자 단검비: 녹타가 사라지고 방이 어두워짐. 플레이어 머리 위에 단검 고리가 생겨 섬광과 함께 물러났다가
##   아주 짧은 간격으로 차례차례 날아와 꽂힘. 5번(일반 = 노랑 강공격 한 번 / 연속 = 빨강 두 번, 랜덤) 뒤 곁에 나타나 찌름
## 거리 두기: 붙어 있다가 뒤로 크게 뛰어 빠진 뒤(잔상) 투척·단검비·돌진
## 장거리 돌진(빨강): 멀리서 몸을 낮추고 바닥에 빨간 띠로 돌진 길을 보여 준 뒤 순식간에 파고듦(2페이즈는 2번 연속, 두 번째는 옆에서)
## 2페이즈(60% 이하, 분노) — 더 자주 휙휙 움직이고, 연속 베기가 빨라지고, 멈칫했다 치는 페이크, 플레이어 뒤쪽으로 그림자 걸음 기습
## 최후의 발악(체력 0) — 패링만 가능한 난타
##   사방으로 고속 이동하며 BARRAGE_N번 안팎 공격. 방향은 대부분 25~55°씩 완만하게 돌다가 가끔(2~3번) 120~165°로 크게 틀고,
##   간격·동작이 매번 섞임(돌진은 다가오다 멈칫, 긴 간격에는 찌르는 척 페이크, 순간이동 찌르기, 멀리서 단검 세 발 투척).
##   카메라가 녹타 쪽으로 자동으로 돌아감. 패링당해도 어질어질에 걸리지 않음(하이퍼아머).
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
const RAIN_SETS := 5          # 단검비 한 패턴 = 5번
const RAIN_GAP := 0.55        # 한 번이 끝나고 다음 단검비까지
const RAIN_DOUBLE_GAP := 0.8  # 연속 단검비: 두 고리의 첫 단검 사이 간격
const THROW_T := 0.85
const THROW_LOCK := 0.15
const AFTER_THROW := 1.1   # 세 갈래 투척 뒤 다음 공격까지 쉬는 시간
const DAGGER_SPEED := 15.0
## 난타
const BARRAGE_N := 17                      # 마지막 일격 전까지의 공격 횟수(쌍타는 2번으로 셈)
const BARRAGE_GAPS := [0.7, 0.85, 1.0, 1.3]  # 공격 사이 간격 후보(같은 간격 연속 금지, 1.3 = 멈칫 페이크)
const BARRAGE_MIN_GAP := 0.65              # 뒤로 갈수록 빨라져도 이보다 짧아지지 않음
const BARRAGE_FLARE := 0.5                 # 난타 섬광은 타격 0.5초 전(평소 0.42초보다 여유 있게)
const AIR_H := 2.8                         # 내려찍기 전 공중 높이
const MOTIONS := ["dash", "dive", "pass", "blink", "arc", "volley"]   # blink = 옆에서 정면으로 순간이동, arc = 둘레를 휙 돌며 파고듦, volley = 단검 세 발 투척
const VOLLEY_GAPS := [0.65, 0.8, 0.95]     # 연속 투척 사이 간격(같은 간격 연속 금지)
const VOLLEY_FLIGHT := 0.42                # 단검이 날아오는 시간(던지는 순간 = 타격 0.42초 전)
const MOVE_T := 0.2                        # 타격 직전 파고드는 시간
const FINAL_GAP := 1.5
const BARRAGE_PUSH_T := 0.45                # 난타 직전 포효로 밀쳐 낸 뒤 자세를 잡을 여유(첫 타격이 그만큼 늦게)
const TURN_SMALL := [0.44, 0.96]           # 평소 방향 전환(라디안, 약 25~55°)
const TURN_BIG := [2.1, 2.88]              # 가끔 크게 틀기(약 120~165°)
## 고속 이동(암살자)
const FLIT_SPEED := 15.0
const FLIT_T := 0.22
const RETREAT_DIST := 7.0
const RETREAT_T := 0.42
const CHARGE_WIND := 1.0
const CHARGE_WIND2 := 0.7                  # 연속 돌진의 두 번째
const CHARGE_LOCK := 0.3
const CHARGE_RUSH := 0.3                   # 파고드는 시간(이 끝이 타격 순간)
const CHARGE_W := 2.2                      # 돌진 띠 폭

var state := "intro"   # intro, chase, wind, recover, throw, rain, step, retreat, charge, roar, barrage, groggy, dying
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
var rain_plan: Array[String] = []   # "single"(노랑 한 번) / "double"(빨강 두 번) / "finale"(5번째: 최종 단검비)
var rain_i := 0
var rain_live: Array = []   # DaggerRain 또는 DaggerFinale
var rain_log: Array[String] = []
var heavy_parried := 0   # 회심의 방패 차징 패링으로 받아낸 강공격 수(점검용)
var _rain_wait := 0.0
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
var cam_yaw_target := 0.0   # 난타 중 카메라가 돌아갈 방향
var _arc_c := Vector3.ZERO
var _arc_a0 := 0.0
var _arc_a1 := 0.0
var _dive_side := 1.0
var roll := 0.0
var _blinked := false
var _blink_pos := Vector3.ZERO
var _thrown := false
var _fly: Node3D
var _fly_from := Vector3.ZERO
var _fly_to := Vector3.ZERO
# 고속 이동
var lean := 0.0
var _dash_t := 0.0
var _dash_dir := Vector3.ZERO
var _flit_cd := 0.6
var _side := 1.0
var _retreat_next := ""
var _charges_left := 0
var _charge_w := CHARGE_WIND
var _charge_dir := Vector3.FORWARD
var _charge_from := Vector3.ZERO
var _charge_stop := 0.0
var _charge_hit := false
var _charge_parried := false
var _blink_t := 0.0
var _after_dur := 0.0


func _ready() -> void:
	_setup_base(3.4, 1.0)
	alerted = true          # 보스는 처음부터 플레이어를 노림(시야 판정 없음)
	hpbar.visible = false    # 체력은 화면 위 보스 막대에 숫자로
	hp_lbl.visible = false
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
	max_hp = 1000 + (tier - 1) * 400
	hp = max_hp
	speed = 3.3 + (tier - 1) * 0.3


func aim_point() -> Vector3:
	return global_position + Vector3(0, 1.6, 0)


func in_barrage() -> bool:
	return state == "barrage"


## 난타 중 공중에 떠 있는 정도(0 = 땅, 1 = 내려찍기 전 높이). 카메라가 올려다볼 때 씀.
func air_k() -> float:
	return clampf(global_position.y / AIR_H, 0.0, 1.0) if state == "barrage" else 0.0


## 지금 막 공격하려는 중인지(플레이어가 패링할 때 이쪽을 봄)
func is_threat() -> bool:
	return state in ["wind", "barrage", "throw", "charge"]


## 다음 빨간 타격까지 남은 시간(봇·디버그용). 없으면 INF.
func time_to_hit() -> float:
	if state == "wind" and cur.get("kind", "red") == "red":
		return cur["w"] - t
	if state == "barrage" and bi < plan.size():
		return plan[bi]["hit"] - bt
	if state == "charge" and _blink_t <= 0.0 and not _charge_hit:
		return _charge_w + CHARGE_RUSH - t
	if state == "rain":
		var best := INF
		for r in rain_live:
			if is_instance_valid(r) and r.kind != "yellow":
				best = minf(best, r.time_to_hit())
		return best
	return INF


## 하이퍼아머: 피해도 이상효과도 없음 / 슈퍼아머: 피해는 받지만 밀림·경직·기절 없음
func armor_now() -> String:
	if state in ["intro", "roar", "barrage", "groggy", "dying", "rain"]:
		return "hyper"
	if state in ["retreat", "charge", "step"] or _dash_t > 0.0:
		return "super"
	if state == "wind" and cur.get("move", "") == "dash" and t > cur.get("w", 0.0) - 0.3:
		return "super"
	return ""


func wants_token() -> bool:
	return false


# ───────────────────────── 피해 / 경직

func take_damage(dmg: int, dir: Vector3, big: bool) -> void:
	if dead:
		return
	if armor_now() == "hyper":
		armor_pop()
		return
	hp -= dmg
	_flash = 1.0
	if armor_now() == "super":
		armor_pop()
	else:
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
	if dead or armor_now() != "":
		return
	interrupt(minf(t_, 1.5))   # 모래시계 정지는 보스에게 짧게만
	stun_lbl.visible = true


func interrupt(t_: float) -> void:
	super.interrupt(t_)
	_clear_marks()
	_reset_motion()
	seq.clear()
	state = "chase"
	action_cd = maxf(action_cd, 0.6)
	pose_r = Vector3.ZERO
	pose_l = Vector3.ZERO
	twist = 0.0


func _clear_marks() -> void:
	if is_instance_valid(_fly):
		_fly.queue_free()
	_fly = null
	for m in marks:
		if is_instance_valid(m):
			m.vanish(0.15)
	marks.clear()
	for l in lasers:
		if is_instance_valid(l):
			l.vanish(0.1)
	lasers.clear()


## 고속 이동 도중 끊겼을 때 몸 상태를 되돌림
func _reset_motion() -> void:
	_dash_t = 0.0
	_blink_t = 0.0
	lean = 0.0
	roll = 0.0
	body.position.y = 0.0
	vis.visible = true


func _ghost(delta: float, every: float = 0.04) -> void:
	_ghost_t -= delta
	if _ghost_t <= 0.0:
		_ghost_t = every
		Fx3D.afterimage(global_position, SCALE * 0.95, Color(0.55, 0.3, 1.0), 0.32)


# ───────────────────────── 매 프레임

func _process(delta: float) -> void:
	# 손·몸 자세를 목표 자세로 부드럽게(타격 순간은 pose_rate를 높여 휙)
	var k := 1.0 - exp(-pose_rate * delta)
	hand_r.rotation = hand_r.rotation.lerp(pose_r, k)
	hand_l.rotation = hand_l.rotation.lerp(pose_l, k)
	body.rotation.y = lerp_angle(body.rotation.y, twist, k)
	body.rotation.x = lerpf(body.rotation.x, lean, 1.0 - exp(-12.0 * delta))
	body.rotation.z = lerpf(body.rotation.z, roll, 1.0 - exp(-12.0 * delta))


func _physics_process(delta: float) -> void:
	if dead:
		return
	var G := GameMain.I
	if state == "barrage":
		# 하이퍼아머: 난타 중에는 어떤 경우에도 어질어질·경직이 남지 않음
		stun = 0.0
		stun_lbl.visible = false
		vis.rotation.z = 0.0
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
	if not G.prep_done:
		_move(Vector3.ZERO)   # 플레이어가 준비방에서 나올 때까지 기다림(나오면 등장 포효)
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
			_chase(delta, to, d)
		"wind":
			_wind(delta, to, d)
		"recover":
			t += delta
			_face(p.global_position, delta, 3.0)
			_move(Vector3.ZERO)
			if t > cur.get("rec", 0.9):
				pose_rate = 6.0
				lean = 0.0
				pose_r = Vector3.ZERO
				pose_l = Vector3.ZERO
				twist = 0.0
				state = "chase"
		"throw":
			_throw(delta)
		"rain":
			_rain(delta)
		"aftercast":
			t += delta
			_face(p.global_position, delta, 6.0)
			_move(Vector3.ZERO)
			if t > 0.35:
				pose_rate = 5.0
				pose_r = Vector3(0.6, 0, -0.4)
				pose_l = Vector3(0.6, 0, 0.4)
			if t >= _after_dur:
				_after_ranged()
		"retreat":
			_retreat(delta)
		"charge":
			_charge(delta)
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


# ───────────────────────── 암살자 이동: 걷지 않고 짧게 휙휙 대시(잔상)하며 둘레를 돎

func _chase(delta: float, to: Vector3, d: float) -> void:
	var G := GameMain.I
	var p := G.player
	_face(p.global_position, delta, 10.0)
	action_cd -= delta
	var v := Vector3.ZERO
	if _dash_t > 0.0:
		_dash_t -= delta
		v = _dash_dir * FLIT_SPEED
		_ghost(delta, 0.035)
		if is_on_wall() or _dash_t <= 0.0:
			_dash_t = 0.0
			lean = 0.0
			pose_rate = 10.0
	else:
		_flit_cd -= delta
		var u := to / maxf(d, 0.01)
		# 대시 사이에는 몸을 낮춘 채 천천히 옆걸음, 멀면 다가감
		v = u.cross(Vector3.UP) * _side * 1.1
		if d > 5.0:
			v += G.dungeon.steer(global_position, p.global_position) * speed * 0.7
		_walk(v, delta)
		if _flit_cd <= 0.0 and d > 1.8:
			_pick_flit(u, d)
	_move(v)
	if action_cd <= 0.0 and _dash_t <= 0.0:
		_choose(d)


func _pick_flit(u: Vector3, d: float) -> void:
	var G := GameMain.I
	var pp := G.player.global_position
	if randf() < 0.35:
		_side = -_side
	# 옆으로 돌되, 멀면 파고들고 가까우면 살짝 빠짐
	var radial := 0.0
	if d > 5.0:
		radial = 1.1
	elif d > 3.4:
		radial = 0.45
	elif d < 2.6:
		radial = -0.6
	var base := (u.cross(Vector3.UP) * _side + u * radial).normalized()
	var dist := FLIT_SPEED * FLIT_T
	var dir := base
	for i in 7:
		var c := base.rotated(Vector3.UP, ceilf(i / 2.0) * 0.55 * (1.0 if i % 2 == 0 else -1.0))
		var e := global_position + c * dist
		if G.inside_room(e) and G.inside_room(global_position + c * dist * 0.5) and e.distance_to(pp) > 2.0:
			dir = c
			break
	_dash_dir = dir
	_dash_t = FLIT_T
	_ghost_t = 0.0
	_flit_cd = randf_range(0.25, 0.55) if phase2 else randf_range(0.4, 0.8)
	lean = 0.35
	pose_rate = 14.0
	pose_r = Vector3(-0.9, 0, -0.7)   # 단검을 뒤로 젖히고 달림
	pose_l = Vector3(-0.9, 0, 0.7)
	Sfx.play("swoosh", randf_range(0.6, 0.75), -6.0)
	Fx3D.burst(global_position + Vector3(0, 0.3, 0), Color("6a3aa0"), 10, 3.0, 0.1, 0.35, 0.0)


# ───────────────────────── 행동 고르기

## 녹타의 공격 패턴. 가장 덜 쓴 패턴을 우선 골라 골고루 쓰고, 같은 패턴은 MAX_REPEAT번까지만 연속으로 씀.
const PATTERNS := ["offbeat", "short", "dash_stab", "stab", "spin", "charge", "throw", "rain"]
const MAX_REPEAT := 2
const MELEE_PATS := ["offbeat", "short", "dash_stab", "stab", "spin"]
var pat_count := {}
var pattern_log: Array[String] = []
var _last_pat := ""
var _pat_run := 0
var _pending := ""
var _pending_t := 0.0


func _pick_pattern() -> String:
	var list: Array = PATTERNS.duplicate()
	if phase2:
		list.append("step")   # 2페이즈: 그림자 걸음(뒤로 돌아 찌르기)
	var mn := 999
	for p in list:
		mn = mini(mn, int(pat_count.get(p, 0)))
	var cands: Array[String] = []
	var ws: Array[float] = []
	var total := 0.0
	for p in list:
		if p == _last_pat and _pat_run >= MAX_REPEAT:
			continue
		var w := 1.0 / pow(1.0 + float(pat_count.get(p, 0)) - mn, 3.0)
		cands.append(p)
		ws.append(w)
		total += w
	var r := randf() * total
	var pick: String = cands[cands.size() - 1]
	for i in cands.size():
		r -= ws[i]
		if r <= 0.0:
			pick = cands[i]
			break
	pat_count[pick] = int(pat_count.get(pick, 0)) + 1
	if pick == _last_pat:
		_pat_run += 1
	else:
		_last_pat = pick
		_pat_run = 1
	pattern_log.append(pick)
	return pick


func _choose(d: float) -> void:
	var pat := _pending
	if pat == "":
		pat = _pick_pattern()
		_pending_t = 0.0
	_pending = ""
	_run_pattern(pat, d)


## 고른 패턴을 거리에 맞춰 실행. 원거리 패턴인데 가까우면 뒤로 크게 빠진 뒤 던지고,
## 근접 패턴인데 멀면 다가가는 동안 미뤄 둠(오래 걸리면 그림자 걸음으로 붙음).
func _run_pattern(pat: String, d: float) -> void:
	if pat in MELEE_PATS:
		var reach := 3.9 if pat == "spin" else 6.0
		if d > reach:
			_pending = pat
			_pending_t += 0.25
			action_cd = 0.25
			if _pending_t > 2.5:
				_pending = ""
				_start_step(false)   # 그림자 걸음으로 붙어 찌르기(이번 패턴 대신)
			return
	match pat:
		"offbeat":
			_combo(_offbeat_combo())
		"short":
			_combo(_short_combo())
		"dash_stab":
			_combo([{"w": 0.8, "move": "dash"}])
		"stab":
			_combo([{"w": 0.75, "move": "stab" if d < 3.9 else "dash"}])
		"spin":
			_combo([{"w": 1.5, "move": "spin", "kind": "yellow"}])
		"charge":
			if d > 4.6:
				_start_charge()
			else:
				_start_retreat("charge")
		"throw":
			if d > RANGED_D:
				_start_throw()
			else:
				_start_retreat(pat)
		"rain":
			_start_rain()   # 사라져서 쓰므로 거리와 상관없음
		"step":
			_start_step(true)


## 엇박 4연타: 빠른 베기 세 번(오른손·왼손·오른손) 뒤, 단검을 치켜든 채 떨며 한참 멈칫했다가 찌르기.
## 섬광은 언제나 타격 0.42초 전이라 마지막 박자는 섬광을 보고 맞추면 됩니다.
func _offbeat_combo() -> Array:
	var f := 0.92 if phase2 else 1.0
	return [{"w": 0.62 * f, "move": "slash_r"}, {"w": 0.47 * f, "move": "slash_l"}, {"w": 0.47 * f, "move": "slash_r"},
		{"w": 1.15, "move": "stab", "feint": true, "offbeat": true}]


## 짧은 2연타(오른손·왼손)
func _short_combo() -> Array:
	return [{"w": 0.6, "move": "slash_r"}, {"w": 0.5, "move": "slash_l"}]


func _combo(steps: Array) -> void:
	seq = steps
	# 2페이즈: 연속 공격 중 한 타를 멈칫했다가 늦게(섬광은 언제나 타격 0.42초 전이라 정직함)
	if phase2 and seq.size() > 1 and seq.size() < 4 and randf() < 0.6:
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
	if cur.get("offbeat", false):
		# 엇박: 단검을 머리 위로 높이 치켜들고 몸을 젖힌 채 멈칫
		pose_rate = 7.0
		pose_r = Vector3(2.7, 0, -0.3)
		pose_l = Vector3(0.6, 0, 0.6)
		twist = 0.55
		lean = -0.2
	else:
		lean = 0.0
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
	elif step_i == 0 and d > 2.8 and mv != "spin" and t < w - 0.2:
		v = to / maxf(d, 0.01) * 11.0   # 중거리에서 휙 파고들며 첫 베기
		_ghost(delta, 0.04)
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
			# 회심의 방패 + 차징 패링이면 강공격(회전 베기)도 받아냄 → 크게 휘청(반격 기회)
			if p.try_parry(aim_point(), true):
				parried = true
				heavy_parried += 1
				step_i = seq.size()
				knock = -to.normalized() * 4.0
				interrupt(1.5)
				stun_lbl.visible = true
				return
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
		_aftercast(AFTER_THROW)   # 날아오는 단검부터 대응할 수 있게 잠깐 멈춤


func _start_rain() -> void:
	var G := GameMain.I
	_clear_marks()
	_reset_motion()
	seq.clear()
	state = "rain"
	t = 0.0
	rain_log.clear()
	_vanish()
	# 보이지 않는 동안은 플레이어와 가장 먼 곳에 숨어 있음(부딪히지 않게)
	var pp := G.player.global_position
	var far := global_position
	var best := -1.0
	for c in G.dungeon.floor_cells():
		var q := G.dungeon.center(c)
		if q.distance_to(pp) > best:
			best = q.distance_to(pp)
			far = q
	global_position = far
	knock = Vector3.ZERO
	G.set_boss_mood(true)
	# 앞 4번은 일반(노랑)·연속(빨강 두 번)을 랜덤으로(둘 다 한 번 이상은 나오게), 5번째는 최종 단검비
	rain_plan.clear()
	for i in RAIN_SETS - 1:
		rain_plan.append("single" if randf() < 0.5 else "double")
	if not rain_plan.has("single"):
		rain_plan[randi() % (RAIN_SETS - 1)] = "single"
	if not rain_plan.has("double"):
		rain_plan[randi() % (RAIN_SETS - 1)] = "double"   # (전부 노랑이었으니 노랑은 남음)
	rain_plan.append("finale")
	rain_i = 0
	rain_live.clear()
	_rain_wait = 0.6


func _rain(delta: float) -> void:
	var G := GameMain.I
	t += delta
	_move(Vector3.ZERO)
	for i in range(rain_live.size() - 1, -1, -1):
		if not is_instance_valid(rain_live[i]) or rain_live[i].done:
			rain_live.remove_at(i)
	if not rain_live.is_empty():
		return
	_rain_wait -= delta
	if _rain_wait > 0.0:
		return
	if rain_i >= rain_plan.size():
		# 5번 끝: 방이 다시 밝아지고 곁에 나타나 찌름
		G.set_boss_mood(false)
		state = "step"
		t = 0.0
		_step_behind = phase2 and randf() < 0.5
		return
	var kind_s: String = rain_plan[rain_i]
	rain_i += 1
	rain_log.append(kind_s)
	var first := 1.15 if rain_i == 1 else 0.95
	if kind_s == "finale":
		var f := DaggerFinale.new()
		f.boss = self
		G.world.add_child(f)
		rain_live.append(f)
	elif kind_s == "single":
		_spawn_rain("yellow", first, 0)
	else:
		_spawn_rain("red", first, 0)
		_spawn_rain("red", first + RAIN_DOUBLE_GAP, 1)   # 두 번째 고리는 조금 더 높고 넓게
	_rain_wait = RAIN_GAP


func _spawn_rain(k: String, hit_t: float, layer: int) -> void:
	var r := DaggerRain.new()
	r.kind = k
	r.hit_at = hit_t
	r.boss = self
	r.layer = layer
	GameMain.I.world.add_child(r)
	rain_live.append(r)


## 원거리 공격 직후: 던진 자세를 풀며 잠깐 지켜봄(이 동안은 공격하지 않음)
func _aftercast(dur: float) -> void:
	state = "aftercast"
	t = 0.0
	_after_dur = dur


## 원거리 공격 뒤에는 그림자 걸음으로 다시 붙거나, 멀면 가끔 그대로 돌진해 옵니다.
func _after_ranged() -> void:
	var pp := GameMain.I.player.global_position
	if global_position.distance_to(pp) > 5.5 and randf() < 0.35:
		_start_charge()
		return
	state = "step"
	t = 0.0
	_step_behind = phase2 and randf() < 0.5
	_vanish()


# ───────────────────────── 거리 두기: 뒤로 크게 뛰어 빠진 뒤 원거리 공격

func _start_retreat(next: String = "") -> void:
	var G := GameMain.I
	var pp := G.player.global_position
	var away := global_position - pp
	away.y = 0.0
	if away.length() < 0.1:
		away = -_fwd()
	away = away.normalized()
	# 벽이 있으면 조금씩 틀어서 빈 쪽으로
	var dir := away
	for i in 9:
		var c := away.rotated(Vector3.UP, ceilf(i / 2.0) * 0.4 * (1.0 if i % 2 == 0 else -1.0))
		if G.inside_room(global_position + c * RETREAT_DIST) and G.inside_room(global_position + c * RETREAT_DIST * 0.5):
			dir = c
			break
	_dash_dir = dir
	state = "retreat"
	t = 0.0
	_ghost_t = 0.0
	var r := randf()
	_retreat_next = next if next != "" else ("throw" if r < 0.55 else "charge")   # 단검비는 사라져서 쓰므로 거리 두기 뒤엔 안 씀
	pose_rate = 12.0
	pose_r = Vector3(2.0, 0, -1.0)   # 양팔을 벌리고 뒤로 공중제비
	pose_l = Vector3(2.0, 0, 1.0)
	lean = -0.45
	Sfx.play("swoosh", 0.55, -2.0)
	Sfx.play("vanish", 1.5, -6.0)
	Fx3D.burst(global_position + Vector3(0, 0.4, 0), Color("6a3aa0"), 18, 4.0, 0.1, 0.4, 0.0)


func _retreat(delta: float) -> void:
	var p := GameMain.I.player
	t += delta
	_face(p.global_position, delta, 12.0)
	var v := Vector3.ZERO
	if t < RETREAT_T:
		var k := t / RETREAT_T
		v = _dash_dir * (RETREAT_DIST / RETREAT_T) * (1.5 - k)   # 처음에 빠르고 끝에 느리게
		body.position.y = sin(k * PI) * 1.1
		_ghost(delta, 0.035)
		if is_on_wall():
			t = RETREAT_T
	else:
		body.position.y = 0.0
		lean = 0.0
		if t >= RETREAT_T + 0.16:   # 착지 후 아주 잠깐
			match _retreat_next:
				"throw":
					_start_throw()
				"rain":
					_start_rain()
				_:
					_start_charge()
	_move(v)


# ───────────────────────── 장거리 돌진(빨강): 바닥 빨간 띠로 길을 보여 주고 순식간에 파고듦

func _start_charge(count: int = -1) -> void:
	if count < 0:
		count = 2 if phase2 else 1
	_charges_left = count
	_clear_marks()
	state = "charge"
	t = 0.0
	_flared = false
	_charge_hit = false
	_charge_parried = false
	_blink_t = 0.0
	_charge_w = CHARGE_WIND if count >= (2 if phase2 else 1) else CHARGE_WIND2
	var lane := Telegraph.make("lane", RED)
	GameMain.I.world.add_child(lane)
	marks.append(lane)
	pose_rate = 9.0
	pose_r = Vector3(1.5, 0, 0.0)    # 단검을 앞으로 겨눔
	pose_l = Vector3(-0.8, 0, 0.6)
	twist = 0.3
	lean = 0.5                       # 몸을 낮게
	Sfx.play("warn", 0.7, -5.0)


func _charge(delta: float) -> void:
	var G := GameMain.I
	var p := G.player
	t += delta
	# 연속 돌진: 잠깐 사라졌다가 옆쪽 먼 곳에 나타남
	if _blink_t > 0.0:
		_blink_t -= delta
		_move(Vector3.ZERO)
		if _blink_t <= 0.0:
			_charge_reappear()
		return
	var w := _charge_w
	var H := w + CHARGE_RUSH
	var lane: Telegraph = marks[0] if not marks.is_empty() else null
	if t < w:
		var locked := t >= w - CHARGE_LOCK
		var to := p.global_position - global_position
		to.y = 0.0
		if not locked and to.length() > 0.1:
			_charge_dir = to.normalized()
			var dl := to.length()
			_charge_stop = maxf(dl - 1.5, 0.5)
		rotation.y = lerp_angle(rotation.y, atan2(-_charge_dir.x, -_charge_dir.z), 1.0 - exp(-14.0 * delta))
		var k := t / w
		body.scale = Vector3.ONE * SCALE * Vector3(1.0 + 0.06 * k, 1.0 - 0.08 * k, 1.0 + 0.06 * k)
		if lane:
			var ll := G.ray_len(global_position + Vector3(0, 0.5, 0), _charge_dir, _charge_stop + 4.0)
			var a := (1.0 if fmod(t, 0.08) < 0.04 else 0.5) if locked else 0.35 + 0.5 * k
			lane.lane(global_position, _charge_dir, ll, CHARGE_W, k, a)
		_move(Vector3.ZERO)
		_charge_from = global_position
		_charge_stop = minf(_charge_stop, G.ray_len(global_position + Vector3(0, 0.5, 0), _charge_dir, _charge_stop + 4.0) - 0.8)
	elif t < H:
		# 파고들기(처음 빠르고, 타격 순간 앞에서 멈춤)
		body.scale = Vector3.ONE * SCALE
		pose_rate = 20.0
		var k := (t - w) / CHARGE_RUSH
		var e := 1.0 - (1.0 - k) * (1.0 - k)
		global_position = _charge_from + _charge_dir * maxf(_charge_stop, 0.0) * e
		_ghost(delta, 0.025)
		if lane:
			lane.vanish(0.15)
			marks.clear()
	elif not _charge_hit:
		_charge_strike()
	elif t < H + 0.22 and not _charge_parried:
		# 빗나가면 관성으로 조금 더 미끄러짐
		var v := _charge_dir * 9.0 * (1.0 - (t - H) / 0.22)
		_move(v)
	else:
		_move(Vector3.ZERO)
		if _charges_left > 1:
			_charges_left -= 1   # 한 번만(바로 사라지는 동안은 위에서 return)
			_blink_t = 0.2
			_vanish()
		elif t >= H + 0.5:
			lean = 0.0
			twist = 0.0
			pose_rate = 6.0
			pose_r = Vector3.ZERO
			pose_l = Vector3.ZERO
			state = "recover"
			t = 0.0
			cur = {"rec": 0.5 if phase2 else 0.7}
			action_cd = randf_range(0.4, 0.9)
	if not _flared and t >= H - FLARE_LEAD:
		_flared = true
		flash_cue(hand_r.global_position + Vector3(0, 1.0, 0), "red")
	set_glow("red" if not _charge_hit else "", clampf(t / H, 0.0, 1.0))


func _charge_strike() -> void:
	var G := GameMain.I
	var p := G.player
	_charge_hit = true
	set_glow("", 0.0)
	lean = 0.2
	pose_r = Vector3(-1.6, 0, 0)
	pose_rate = 40.0
	Fx3D.slash_arc(global_position + Vector3(0, 1.3, 0), rotation.y, Color(1.0, 0.4, 0.5), 3.6, true, 1.0)
	Sfx.play("slash_big", randf_range(0.7, 0.8), -1.0)
	# 띠 안에 있으면 맞음(띠 밖으로 피했으면 스쳐 지나감)
	var rel := p.global_position - _charge_from
	rel.y = 0.0
	var along := rel.dot(_charge_dir)
	var lat := (rel - _charge_dir * along).length()
	var in_lane := lat < CHARGE_W * 0.5 + 0.45 and along > -0.5 and along < _charge_stop + 2.6
	var d := global_position.distance_to(p.global_position)
	if (in_lane or d < PARRY_REACH) and d < PARRY_REACH + 1.0 and p.try_parry(aim_point()):
		_charge_parried = true
		knock = -_charge_dir * 7.0   # 크게 튕겨남(슈퍼아머라 어질어질은 없음)
		global_position -= _charge_dir * 0.6
	elif in_lane and d < REACH + 0.6:
		p.hurt(global_position, 1)


## 연속 돌진 두 번째: 플레이어 옆쪽(약 70~110°) 먼 곳에 나타나 다시 겨눔
func _charge_reappear() -> void:
	var G := GameMain.I
	var pp := G.player.global_position
	pp.y = 0.0
	var u := (global_position - pp)
	u.y = 0.0
	u = u.normalized() if u.length() > 0.1 else Vector3.FORWARD
	var side := 1.0 if randf() < 0.5 else -1.0
	var spot := pp + u * 6.5
	for i in 8:
		var a := (randf_range(1.2, 1.9) + i * 0.35) * side * (1.0 if i % 2 == 0 else -1.0)
		var c := pp + u.rotated(Vector3.UP, a) * 6.5
		if G.inside_room(c) and G.inside_room(pp + (c - pp) * 0.5):
			spot = c
			break
	global_position = spot
	vis.visible = true
	var to := pp - global_position
	rotation.y = atan2(-to.x, -to.z)
	Fx3D.burst(global_position + Vector3(0, 1.0, 0), Color("6a3aa0"), 30, 5.0, 0.12, 0.5, 2.0)
	Sfx.play("vanish", 1.3)
	_start_charge(_charges_left)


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
	_reset_motion()
	body.scale = Vector3.ONE * SCALE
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
	_reset_motion()
	body.scale = Vector3.ONE * SCALE
	knock = Vector3.ZERO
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
	cam_yaw_target = G.cam_yaw
	barrage_hits_taken = 0
	_build_plan()
	barrage_total = plan.size()
	G.player.parry_only = true
	G.player.set_empowered(false)
	G.set_boss_mood(true)
	G.hud.banner("최후의 발악!", "녹타가 사방에서 달려듭니다. 패링에만 집중하세요!", EYE_RAGE, 1.6)
	# 포효의 반동으로 플레이어를 투기장 가운데로 밀쳐 냄(사방에서 오는 난타를 보기 쉽고 패링을 준비할 수 있게).
	# 밀려나는 방향이 포효와 맞도록, 녹타는 플레이어의 바깥쪽(가운데 반대편)으로 순간이동해서 포효함.
	var ctr := G.arena_center()
	var pp := G.player.global_position
	var out := pp - ctr
	out.y = 0.0
	if out.length() > 1.0:
		var dir := out.normalized()
		var bp := ctr
		for k: float in [2.6, 1.8, 1.0]:
			var q: Vector3 = pp + dir * k
			if G.inside_room(q) and G.dungeon.wall_dist(q, 2.0) > 0.9:
				bp = q
				break
		if bp != ctr:
			Fx3D.afterimage(global_position, SCALE * 0.95, Color(0.55, 0.3, 1.0), 0.35)
			Sfx.play("vanish", 1.2, -3.0)
			global_position = Vector3(bp.x, 0.0, bp.z)
		rotation.y = atan2(dir.x, dir.z)   # 플레이어(가운데) 쪽을 봄
	_roar_fx(1.2)
	Fx3D.ring(global_position + Vector3(0, 1.4, 0), Color("d8b0ff"), 3.0, false)
	G.player.roar_blown(ctr, global_position)


## 난타 계획: 간격·동작·방향을 매번 섞습니다.
## - 간격: BARRAGE_GAPS에서 고르되 직전과 같은 간격 금지, 뒤로 갈수록 조금씩 빨라짐(최소 BARRAGE_MIN_GAP)
##   가장 긴 간격(멈칫)에는 찌르는 척하다 물러나는 페이크가 들어감(섬광은 언제나 정직)
## - 동작: 직전과 같은 동작 금지. 단검 세 발 투척(volley)은 한 자리에서 VOLLEY_GAPS 간격으로 세 번 던짐
## - 방향: 대부분 직전 방향에서 25~55°씩 완만하게(같은 쪽으로 돌다가 가끔 반대로),
##   아주 가끔(2~3번, 최소 4타 간격) 120~165°로 크게 틀어 뒤쪽에서 기습
func _build_plan() -> void:
	plan.clear()
	var tt := 1.9 + BARRAGE_PUSH_T
	var last_gap := -1.0
	var last_motion := ""
	var ang := atan2(-cos(GameMain.I.cam_yaw), -sin(GameMain.I.cam_yaw))   # 첫 타는 화면 앞쪽에서
	var turn := 1.0 if randf() < 0.5 else -1.0
	# 크게 트는 순서(공격 순번 기준)
	var big := [randi_range(3, 5)]
	big.append(big[0] + randi_range(4, 6))
	if randf() < 0.5:
		big.append(big[1] + randi_range(4, 5))
	var volleys := 0
	var count := 0
	var n_att := 0
	while count < BARRAGE_N:
		var motion: String = MOTIONS[randi() % MOTIONS.size()]
		while motion == last_motion or (motion == "volley" and (count > BARRAGE_N - 3 or n_att == 0 or volleys >= 2)):
			motion = MOTIONS[randi() % MOTIONS.size()]
		var g := 0.0
		if count > 0:
			g = BARRAGE_GAPS[randi() % BARRAGE_GAPS.size()]
			while is_equal_approx(g, last_gap):
				g = BARRAGE_GAPS[randi() % BARRAGE_GAPS.size()]
			last_gap = g
			var tempo := lerpf(1.0, 0.92, float(count) / BARRAGE_N)
			tt += maxf(g * tempo, BARRAGE_MIN_GAP)
			ang += _turn(n_att in big, turn)
			if randf() < 0.25:
				turn = -turn
		var fake := g >= 1.2 and motion in ["pass", "arc", "blink", "dive"]
		plan.append({"hit": tt, "motion": motion, "ang": ang, "big": n_att in big, "fake": fake})
		count += 1
		n_att += 1
		if motion == "volley":
			volleys += 1
			var vg_last := -1.0
			for j in 2:
				var vg: float = VOLLEY_GAPS[randi() % VOLLEY_GAPS.size()]
				while is_equal_approx(vg, vg_last):
					vg = VOLLEY_GAPS[randi() % VOLLEY_GAPS.size()]
				vg_last = vg
				tt += vg
				plan.append({"hit": tt, "motion": "volley%d" % (j + 2), "ang": ang, "big": false, "fake": false})
				count += 1
		last_motion = motion
	tt += FINAL_GAP
	ang += _turn(false, turn)
	plan.append({"hit": tt, "motion": "final", "ang": ang, "big": false, "fake": false})


func _turn(is_big: bool, dir: float) -> float:
	var r: Array = TURN_BIG if is_big else TURN_SMALL
	return dir * randf_range(r[0], r[1])


func _is_volley(mv: String) -> bool:
	return mv.begins_with("volley")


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
	# 1) 나타나기: 직전 타격 0.08초 뒤(첫 타는 포효가 끝날 무렵). 연속 투척의 2·3번째는 그 자리 그대로.
	var follow := mv == "volley2" or mv == "volley3"
	if _appeared != bi and bt >= (prev_hit + 0.08 if bi > 0 else 1.3 + BARRAGE_PUSH_T):
		_appeared = bi
		if follow:
			_volley_ready()
		else:
			_barrage_appear(s)
	var to := p.global_position - global_position
	to.y = 0.0
	if to.length() > 0.05:
		rotation.y = lerp_angle(rotation.y, atan2(-to.x, -to.z), 1.0 - exp(-18.0 * delta))
	# 2) 움직임(기다렸다가 타격 직전에 파고들기)
	if _appeared == bi:
		var np := _barrage_pos(mv, H, s)
		if np.distance_to(global_position) > 0.04:
			_ghost(delta, 0.035)
		global_position = np
	if _is_volley(mv):
		_volley_update(H)
	# 3) 섬광(타격 BARRAGE_FLARE초 전)
	if not _flared and bt >= H - BARRAGE_FLARE:
		_flared = true
		var fp := hand_r.global_position + Vector3(0, 0.8, 0) if _is_volley(mv) else global_position + Vector3(0, 2.2, 0)
		flash_cue(fp, "red")
	var wk := clampf(1.0 - (H - bt) / 0.6, 0.0, 1.0)
	set_glow("red", wk * 0.9 + (0.5 if _flared and fmod(bt, 0.08) < 0.04 else 0.0))
	# 4) 타격
	if bt >= H:
		_barrage_hit(s)


## 동작별 위치(타격 순간 _to에 닿도록)
func _barrage_pos(mv: String, H: float, s: Dictionary) -> Vector3:
	match mv:
		"dash":
			# 멀리서 휙 다가와 한 번 멈칫했다가 다시 파고듦(박자를 흔듦)
			var mid := _from.lerp(_to, 0.55)
			if bt < H - 0.66:
				return _from
			if bt < H - 0.5:
				var k1 := (bt - (H - 0.66)) / 0.16
				return _from.lerp(mid, 1.0 - (1.0 - k1) * (1.0 - k1))
			if bt < H - 0.16:
				return mid
			var k2 := (bt - (H - 0.16)) / 0.16
			return mid.lerp(_to, k2 * k2)
		"blink":
			# 옆에 나타났다가 사라져 정면에 다시 나타나 찌름
			if bt < H - 0.3:
				return _fake_off(s, H, _from)
			if not _blinked:
				_blinked = true
				Fx3D.afterimage(global_position, SCALE * 0.95, Color(0.55, 0.3, 1.0), 0.35)
				Fx3D.burst(_blink_pos + Vector3(0, 1.2, 0), Color("6a3aa0"), 18, 4.0, 0.1, 0.35, 0.0)
				Sfx.play("vanish", 1.5, -4.0)
			if bt < H - 0.12:
				return _blink_pos
			var kb := (bt - (H - 0.12)) / 0.12
			return _blink_pos.lerp(_to, kb * kb)
		"volley", "volley2", "volley3":
			return _from
	var mt := MOVE_T
	match mv:
		"arc":
			mt = 0.34
		"dive":
			mt = 0.3
		"final":
			mt = 0.38
	if bt < H - mt:
		return _fake_off(s, H, _from)
	var k := clampf((bt - (H - mt)) / mt, 0.0, 1.0)
	if mv == "arc":
		# 플레이어 둘레를 휙 돌며 파고듦
		var a := lerpf(_arc_a0, _arc_a1, k)
		return _arc_c + Vector3(cos(a), 0, sin(a)) * lerpf(3.6, 1.9, k * k)
	if mv == "dive" or mv == "final":
		lean = 0.55                # 앞으로 기울여
		roll = -0.5 * _dive_side    # 비스듬히 베며 내려옴
	return _from.lerp(_to, k * k)


## 긴 간격(멈칫)일 때: 섬광 전에 한 번 찌르는 척 들어왔다가 물러남
func _fake_off(s: Dictionary, H: float, base: Vector3) -> Vector3:
	if not s.get("fake", false):
		return base
	var t0 := H - 1.05
	if bt < t0 or bt > t0 + 0.32:
		return base
	var f := (bt - t0) / 0.32
	if not s.get("fake_sfx", false):
		s["fake_sfx"] = true
		Sfx.play("swoosh", 0.8, -5.0)
	return base + (_to - base) * 0.42 * sin(PI * f)


## 단검 투척: 레이저로 날아올 길을 보여 주다가 타격 VOLLEY_FLIGHT초 전에 던짐 → 타격 순간 플레이어에게 닿음
func _volley_ready() -> void:
	_flared = false
	_thrown = false
	pose_rate = 14.0
	pose_r = Vector3(2.3, 0, -0.6)   # 단검을 어깨 뒤로
	pose_l = Vector3(0.5, 0, 0.5)
	if lasers.is_empty():
		var l := Telegraph.make("laser", RED)
		GameMain.I.world.add_child(l)
		lasers.append(l)


func _volley_update(H: float) -> void:
	var p := GameMain.I.player
	var from := hand_r.global_position + Vector3(0, 0.3, 0)
	var L := H - VOLLEY_FLIGHT
	if not _thrown and bt >= L:
		_thrown = true
		_fly_from = from
		_fly_to = p.chest()
		_fly = Node3D.new()
		GameMain.I.world.add_child(_fly)
		var bl := Toon.add(_fly, Toon.box(Vector3(0.2, 0.1, 1.1)), Color("ffd0dc"), Vector3.ZERO, true, 2.2)
		bl.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		var gl := OmniLight3D.new()
		gl.light_color = RED
		gl.light_energy = 2.5
		gl.omni_range = 2.5
		_fly.add_child(gl)
		_fly.global_position = from
		_fly.look_at(_fly_to, Vector3.UP)
		pose_rate = 30.0
		pose_r = Vector3(-1.2, 0, 0.3)
		Sfx.play("arrow", 0.85)
	if _thrown and is_instance_valid(_fly):
		var k := clampf((bt - L) / VOLLEY_FLIGHT, 0.0, 1.0)
		_fly.global_position = _fly_from.lerp(_fly_to, k)
		if fmod(bt, 0.03) < get_physics_process_delta_time():
			Fx3D.burst(_fly.global_position, Color(1.0, 0.45, 0.55), 2, 0.6, 0.05, 0.2, 0.0)
		_fly.rotate_object_local(Vector3.FORWARD, 0.6)
	if not lasers.is_empty() and is_instance_valid(lasers[0]):
		var c := (p.chest() - from)
		var a := 0.0 if _thrown else clampf(1.0 - (L - bt) / 0.7, 0.25, 1.0)
		if _flared and not _thrown:
			a = 1.0 if fmod(bt, 0.06) < 0.03 else 0.55
		lasers[0].laser(from, c, c.length() + 0.5, a)


func _barrage_appear(s: Dictionary) -> void:
	var G := GameMain.I
	var pp := G.player.global_position
	pp.y = 0.0
	var mv: String = s["motion"]
	lean = 0.0
	roll = 0.0
	var far := 2.0
	var near := 1.9
	match mv:
		"dash", "pass":
			far = 6.0
		"dive":
			far = 4.6
		"blink":
			far = 3.0
		"arc":
			far = 3.6
		"volley":
			far = 7.0
		"final":
			far = 4.8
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
	# 카메라는 공격이 들어오는 쪽(녹타)을 보도록 천천히 돌아감
	cam_yaw_target = atan2(-u2.x, -u2.z)
	match mv:
		"dive", "final":
			# 옆 위쪽에서 비스듬히 베며 내려옴(수직 낙하가 아니라 사선으로 빗겨 침)
			_dive_side = 1.0 if randf() < 0.5 else -1.0
			_from = pp + u2.rotated(Vector3.UP, 0.55 * _dive_side) * far
			_from.y = AIR_H if mv == "dive" else AIR_H + 0.6
			lean = -0.25   # 공중에서 몸을 젖힌 채 대기
		"arc":
			# 최종 방향에서 약 63° 비켜난 곳에서 시작해 둘레를 돌며 들어옴
			_arc_c = pp
			_arc_a1 = ang
			_arc_a0 = ang - 1.1 * (1.0 if randf() < 0.5 else -1.0)
			_from = pp + Vector3(cos(_arc_a0), 0, sin(_arc_a0)) * far
		"blink":
			# 옆(약 57°)에 나타났다가 정면으로 순간이동
			_blinked = false
			_blink_pos = pp + u2 * 2.9
			_from = pp + u2.rotated(Vector3.UP, 1.0 * (1.0 if randf() < 0.5 else -1.0)) * far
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
		"blink":
			pose_r = Vector3(1.2, 0, 0)
			pose_l = Vector3(-0.8, 0, 0.6)
			twist = 0.3
		"arc":
			pose_l = Vector3(1.8, 0, 0.5)
			pose_r = Vector3(-0.9, 0, -0.7)
			twist = -0.45
		"volley":
			_volley_ready()


func _barrage_hit(s: Dictionary) -> void:
	var G := GameMain.I
	var p := G.player
	var mv: String = s["motion"]
	bi += 1
	lean = 0.0
	roll = 0.0
	_flared = false
	set_glow("", 0.0)
	var vol := _is_volley(mv)
	var parried := false
	if vol:
		# 단검이 플레이어에게 닿는 순간
		parried = p.try_parry(_fly_from)
		if is_instance_valid(_fly):
			if parried:
				# 튕겨낸 단검은 녹타 쪽으로 날아가 부딪혀 사라짐
				var tw := _fly.create_tween()
				tw.tween_property(_fly, "global_position", aim_point(), 0.16)
				tw.tween_callback(_fly.queue_free)
				var f := _fly
				tw.tween_callback(func(): Fx3D.burst(f.global_position, Color("ffe9a0"), 14, 5.0, 0.06))
			else:
				Fx3D.burst(_fly.global_position, Color(1.0, 0.4, 0.5), 14, 5.0, 0.06)
				_fly.queue_free()
		_fly = null
		if mv == "volley3":
			_clear_marks()   # 투척이 끝나면 레이저 정리
	else:
		pose_rate = 40.0
		pose_r = Vector3(-1.5, 0, 0.6)
		pose_l = Vector3(-1.5, 0, -0.6) if mv in ["dive", "blink", "final", "arc"] else pose_l
		twist = -twist
		Fx3D.slash_arc(global_position + Vector3(0, 1.3, 0), rotation.y, Color(1.0, 0.4, 0.5), 3.4, true, 1.0 if bi % 2 == 0 else -1.0)
		Sfx.play("slash_big", randf_range(0.8, 0.95), -2.0)
		parried = p.global_position.distance_to(global_position) < PARRY_REACH + 1.0 and p.try_parry(aim_point())
	if parried:
		barrage_parried += 1
	else:
		barrage_hits_taken += 1
		p.barrage_hurt(_fly_from if vol else global_position)
	if G.state != "play":
		return
	if mv == "pass":
		# 스쳐 지나감: 플레이어를 뚫고 반대편으로
		_pass_tw = create_tween()
		_pass_tw.tween_property(self, "global_position", _after, 0.07).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	elif mv == "final":
		_barrage_end(parried)
	elif parried and not vol:
		# 패링당하면 살짝 튕겨날 뿐(하이퍼아머: 어질어질 없이 곧바로 다음 공격)
		var back := global_position - p.global_position
		back.y = 0.0
		if back.length() > 0.05:
			_pass_tw = create_tween()
			_pass_tw.tween_property(self, "global_position", global_position + back.normalized() * 0.8, 0.08).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)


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
	_reset_motion()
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
