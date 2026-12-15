class_name Archer
extends Enemy
## 해골 궁수(원거리). 거리를 두고 옆걸음치다가, 공격 토큰을 받았을 때만 화살을 쏩니다.
## - 빨간 빛 화살: 패링하면 쏜 궁수에게 되돌아갑니다.
## - 노란 빛 마법 화살: 패링 불가. 회피로 피하세요.
## 겨누는 동안 화살이 날아갈 궤도를 레이저 포인터로 보여 줍니다(화살 색과 같은 색).
## 쏘기 직전(LOCK초 전)에 조준이 고정되며 레이저가 깜빡이고, 화살은 정확히 그 선을 따라 날아갑니다.

const WIND := 0.85
## 노란 마법 화살: 플레이어가 알아챌 수 있게 훨씬 오래 기를 모은 뒤 쏨(대신 화살이 조금 더 빠름)
const WIND_YELLOW := 1.5
const RED_SPEED_K := 0.88      # 빨간 화살: 예전보다 조금 느리게
const YELLOW_SPEED_K := 1.08   # 노란 화살: 예전(0.85)보다 조금 빠르게
## 쏘기 몇 초 전에 조준(레이저)을 고정할지
const LOCK := 0.15

var state := "move"
var t := 0.0
var kind := "red"
var shoot_cd := 1.5
var strafe := 1.0
var bow: Node3D
var body: Node3D
var nock: MeshInstance3D
var yellow_chance := 0.25
var arrow_speed := 12.0
var _flared := false
var laser: Telegraph
var aim_dir := Vector3.FORWARD


func _ready() -> void:
	_setup_base(1.95, 0.4)
	body = Node3D.new()
	vis.add_child(body)
	var bone := Color("f4efe6")
	# 후드 망토
	Toon.add(body, Toon.cyl(0.22, 0.4, 0.75, 18), Color("5a4a8a"), Vector3(0, 0.45, 0))
	var ribs := Toon.add(body, Toon.sphere(0.2, 14), bone, Vector3(0, 0.72, -0.17), false)
	ribs.scale = Vector3(1.0, 0.8, 0.4)
	for i in 3:
		Toon.add(body, Toon.box(Vector3(0.26, 0.025, 0.03)), Color("8a7fa0"), Vector3(0, 0.64 + i * 0.07, -0.25), false)
	# 해골 머리
	var head := Node3D.new()
	head.position = Vector3(0, 1.2, 0)
	body.add_child(head)
	Toon.add(head, Toon.sphere(0.33, 22), bone)
	var hood := Toon.add(head, Toon.sphere(0.37, 22), Color("5a4a8a"), Vector3(0, 0.06, 0.1))
	hood.scale = Vector3(1.05, 1.0, 1.0)
	for sx in [-1.0, 1.0]:
		var sock := Toon.add(head, Toon.sphere(0.085, 12), Color("2b2236"), Vector3(0.12 * sx, -0.01, -0.29), false)
		sock.scale = Vector3(1.0, 1.15, 0.5)
		Toon.add(head, Toon.sphere(0.025, 8), Color("ff9ad1"), Vector3(0.12 * sx, -0.01, -0.33), true, 2.0)
	var nose := Toon.add(head, Toon.cyl(0.0, 0.035, 0.06, 3), Color("2b2236"), Vector3(0, -0.1, -0.32), false)
	nose.rotation.x = PI
	for i in 4:
		Toon.add(head, Toon.box(Vector3(0.04, 0.05, 0.02)), Color.WHITE, Vector3(-0.075 + i * 0.05, -0.2, -0.275), false)
	# 활
	bow = Node3D.new()
	bow.position = Vector3(-0.38, 0.85, -0.25)
	body.add_child(bow)
	var bm := Toon.mat(Color("a8693f"), true, 0.0, 0.02)
	glow_mats.append(bm)
	for i in 7:
		var a := lerpf(-1.05, 1.05, i / 6.0)
		var seg := MeshInstance3D.new()
		seg.mesh = Toon.cyl(0.03, 0.03, 0.2, 6)
		seg.material_override = bm
		seg.position = Vector3(0, sin(a) * 0.48, -cos(a) * 0.48 + 0.48 - 0.1)
		seg.rotation.x = a
		bow.add_child(seg)
	var string := Toon.add(bow, Toon.cyl(0.006, 0.006, 0.82, 4), Color.WHITE, Vector3(0, 0, 0.1), false)
	string.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	nock = Toon.add(bow, Toon.cyl(0.015, 0.015, 0.6, 6), Color("d8c8a8"), Vector3(0.0, 0, -0.1), false)
	nock.rotation.x = PI / 2
	nock.visible = false
	_collect_mats(body)
	strafe = 1.0 if randf() < 0.5 else -1.0


var _flip_cd := 0.0


func setup_floor(floor_n: int) -> void:
	var d := GameMain.depth_of(floor_n)   # 1-1 25 → 1-2 31 → 1-3 37 → 1-4 43 → 1-5 49 → 2-1 61
	max_hp = 22 + d * 3   # 평타(10) 3대부터, 층마다 +6
	hp = max_hp
	yellow_chance = 0.06   # 회피 전용 화살 확률은 층과 상관없이 고정
	arrow_speed = minf(11.0 + d * 0.4, 15.0)
	shoot_cd = randf_range(0.8, 2.0)


func aim_point() -> Vector3:
	return global_position + Vector3(0, 1.0, 0)


func interrupt(t_: float) -> void:
	super.interrupt(t_)
	state = "move"
	shoot_cd = maxf(shoot_cd, 1.0)
	nock.visible = false
	_clear_laser()


func wants_token() -> bool:
	if not active or not alerted or react_t > 0.0 or dead or stun > 0.0 or state != "move" or shoot_cd > 0.0:
		return false
	var pp := GameMain.I.player.global_position
	return global_position.distance_to(pp) < 17.0 and GameMain.I.dungeon.has_los(aim_point(), pp + Vector3(0, 0.9, 0))


func grant_token() -> void:
	super.grant_token()
	state = "aim"
	t = 0.0
	_flared = false
	kind = "yellow" if kind != "yellow" and randf() < yellow_chance else "red"
	nock.visible = true
	Sfx.play("warn" if kind == "red" else "warn_spike", 1.15, -10.0)
	_clear_laser()
	laser = Telegraph.make("laser", RED if kind == "red" else YELLOW)
	GameMain.I.world.add_child(laser)
	aim_dir = _predict_dir()


## 지금 준비 중인 화살의 준비 시간
func wind() -> float:
	return WIND_YELLOW if kind == "yellow" else WIND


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
		return   # 아직 플레이어를 못 봄
	var p := G.player
	var to := p.global_position - global_position
	to.y = 0.0
	var d := to.length()
	_face(p.global_position, delta, 8.0)
	match state:
		"move":
			shoot_cd -= delta
			var dir := to.normalized()
			var v := Vector3(-dir.z, 0, dir.x) * strafe * 1.4
			if not G.dungeon.has_los(global_position, p.global_position):
				v = G.dungeon.steer(global_position, p.global_position) * 2.6   # 벽 너머면 보이는 곳까지 돌아옴
			elif d < 6.0:
				# 너무 가까우면 물러나되, 뒤가 벽·구석이면 트인 옆쪽으로(구석에 몰려 붙지 않게)
				v += G.backoff_dir(global_position, -dir, 1.6) * 2.6
			elif d > 10.0:
				v += G.dungeon.steer(global_position, p.global_position) * 2.4
			# 가려는 쪽이 벽이면 옆걸음 방향을 바꿈(0.6초에 한 번까지 — 구석에서 떨지 않게)
			_flip_cd -= delta
			if _flip_cd <= 0.0 and v.length() > 0.1 and not G.clear_spot(global_position + v.normalized() * 1.0, radius + 0.55):
				_flip_cd = 0.6
				strafe = -strafe
				v = Vector3(-dir.z, 0, dir.x) * strafe * 1.4
			v += G.dungeon.wall_push(global_position, radius + 0.8) * 1.8   # 벽에서 살짝 떨어져 다님
			_move(v)
			if get_slide_collision_count() > 0 and randf() < 0.05:
				strafe = -strafe
		"aim":
			t += delta
			var W := wind()
			var k := minf(t / W, 1.0)
			if kind == "yellow" and fmod(t, 0.1) < delta:
				Fx3D.converge(_muzzle(), YELLOW, 1.4 - k * 0.6)   # 노란 화살: 기 모으기
			if not _flared and t >= W - FLARE_LEAD:
				_flared = true
				flash_cue(bow.global_position, kind)
			var flick := 1.0 if _flared and fmod(t, 0.08) < 0.04 else 0.0
			set_glow(kind, k * 0.8 + flick * 0.4)
			nock.position.z = lerpf(-0.1, 0.12, k)
			# 레이저: 고정 전에는 플레이어를 따라가고, 고정 후에는 깜빡임
			if t < W - LOCK:
				aim_dir = _predict_dir()
			var la := 0.35 + 0.45 * k
			if t >= W - LOCK:
				la = 1.0 if fmod(t, 0.06) < 0.03 else 0.55
			if laser:
				laser.laser(_muzzle(), aim_dir, 30.0, la)
			_move(Vector3.ZERO)
			if t >= W:
				_fire()
		"recover":
			t += delta
			_move(Vector3.ZERO)
			if t > 0.45:
				state = "move"


func _fire() -> void:
	var G := GameMain.I
	state = "recover"
	give_back_token()   # 한 발 쏘면 토큰을 돌려줍니다
	t = 0.0
	set_glow("", 0.0)
	nock.visible = false
	shoot_cd = randf_range(1.8, 3.0)
	var from := _muzzle()
	var a := Arrow.new()
	a.setup(from, from + aim_dir, _arrow_spd(), kind == "yellow", self)
	_clear_laser()
	G.world.add_child(a)
	a.global_position = from
	Sfx.play("arrow", randf_range(0.9, 1.1))


func _muzzle() -> Vector3:
	return bow.global_position + Vector3(0, 0.05, 0)


func _arrow_spd() -> float:
	return arrow_speed * (YELLOW_SPEED_K if kind == "yellow" else RED_SPEED_K)


## 겨누는 방향: 플레이어의 지금 위치(움직임을 앞질러 예측하지 않음 — 레이저가 보여 주는 선 그대로 날아감)
func _predict_dir() -> Vector3:
	var p := GameMain.I.player
	return (p.chest() - _muzzle()).normalized()


func _clear_laser() -> void:
	if is_instance_valid(laser):
		laser.vanish(0.12)
	laser = null


func die() -> void:
	_clear_laser()
	super.die()
