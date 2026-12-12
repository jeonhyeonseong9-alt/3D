class_name GameMain
extends Node3D
## Parry To Carry — 던전 로그라이크.
##
## 한 번의 도전(런): 지하 1층부터 방을 하나씩 정리하며 내려갑니다.
## 방의 적을 모두 쓰러뜨리면 문이 열리고 상자가 나옵니다(유물 또는 회복).
## 유물은 인벤토리에 보관하고 검의 장착 칸에 끼워야 효과가 납니다. 칸은 1층 1개, 3층 2개, 5층 3개.
## 체력이 0이 되면 런이 끝나고, 처음부터(유물 없이) 다시 시작합니다.

static var I: GameMain

signal parried

const SLOT_FLOORS := [1, 3, 5]
const WALL_H := 3.6
## 공격 토큰 수 = 동시에 공격할 수 있는 적의 수(난이도).
const ATTACK_TOKENS := 2
## 포위 자리: 안쪽 원 = 공격하는 자리, 바깥 원 = 기다리는 자리.
const INNER_R := 1.6
const OUTER_R := 2.8
const OUTER_R2 := 4.0

var state := "title"   # title, play, cleared, transition, dead
var floor_n := 1
var owned: Array[String] = []
var equipped: Array[String] = ["", "", ""]
var slots_open := 1
var parry_count := 0
var stats := {"parry": 0, "hurt": 0, "kills": 0, "big_hits": 0, "floors": 0}
var test_mode := false

var world: Node3D
var fx_root: Node3D
var player: Player
var cam_rig: Node3D
var spring: SpringArm3D
var cam: Camera3D
var cam_yaw := 0.0
var cam_pitch := -0.62
var shake := 0.0
var hud: Hud
var enemies: Array[Enemy] = []
var torches: Array[OmniLight3D] = []
var pillars: Array[Vector3] = []   # x, z, 반지름
var room_w := 18.0
var room_d := 22.0
var gate_bars: Node3D
var gate_col: CollisionShape3D
var portal_light: OmniLight3D
var chest: Node3D
var chest_lid: Node3D
var chest_opened := false

var _t := 0.0
var _intro := 0.0
var token_holders: Array[Enemy] = []
var _token_gap := 0.0
var _slot_timer := 0.0
var ring_rot := 0.0
var _ring_dir := 1.0
var _ring_flip := 5.0


func _ready() -> void:
	I = self
	_setup_input()
	_setup_env()
	fx_root = Node3D.new()
	add_child(fx_root)
	player = Player.new()
	add_child(player)
	_setup_camera()
	hud = Hud.new()
	add_child(hud)
	build_room()
	show_title()
	if OS.get_cmdline_user_args().has("--test"):
		test_mode = true
		add_child(load("res://tests/driver.gd").new())


# ───────────────────────── 입력 / 환경 / 카메라

func _bind(action: String, keys: Array, mouse: int = 0) -> void:
	if not InputMap.has_action(action):
		InputMap.add_action(action)
	for k in keys:
		var e := InputEventKey.new()
		e.physical_keycode = k
		InputMap.action_add_event(action, e)
	if mouse != 0:
		var m := InputEventMouseButton.new()
		m.button_index = mouse
		InputMap.action_add_event(action, m)


func _setup_input() -> void:
	_bind("move_forward", [KEY_W, KEY_UP])
	_bind("move_back", [KEY_S, KEY_DOWN])
	_bind("move_left", [KEY_A, KEY_LEFT])
	_bind("move_right", [KEY_D, KEY_RIGHT])
	_bind("attack", [KEY_J], MOUSE_BUTTON_LEFT)
	_bind("parry", [KEY_K], MOUSE_BUTTON_RIGHT)
	_bind("dodge", [KEY_SPACE, KEY_SHIFT])
	_bind("cam_left", [KEY_Q])
	_bind("cam_right", [KEY_E])
	_bind("inventory", [KEY_I, KEY_TAB])
	_bind("start", [KEY_ENTER, KEY_KP_ENTER])


func _setup_env() -> void:
	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color("0c0912")
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color("6a5c9e")
	env.ambient_light_energy = 0.55
	env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	env.tonemap_exposure = 1.15
	env.glow_enabled = true
	env.glow_intensity = 0.8
	env.glow_bloom = 0.05
	env.glow_hdr_threshold = 0.95
	env.fog_enabled = true
	env.fog_light_color = Color("1c1530")
	env.fog_density = 0.025
	env.ssao_enabled = true
	env.ssao_radius = 1.2
	env.ssao_intensity = 1.5
	var we := WorldEnvironment.new()
	we.environment = env
	add_child(we)
	var moon := DirectionalLight3D.new()
	moon.rotation = Vector3(deg_to_rad(-62), deg_to_rad(-28), 0)
	moon.light_energy = 0.35
	moon.light_color = Color("a9b4ff")
	moon.shadow_enabled = true
	moon.directional_shadow_max_distance = 40.0
	add_child(moon)


func _setup_camera() -> void:
	cam_rig = Node3D.new()
	add_child(cam_rig)
	spring = SpringArm3D.new()
	spring.spring_length = 6.8
	spring.collision_mask = 1
	var sh := SphereShape3D.new()
	sh.radius = 0.3
	spring.shape = sh
	spring.add_excluded_object(player.get_rid())
	cam_rig.add_child(spring)
	cam = Camera3D.new()
	cam.fov = 62.0
	spring.add_child(cam)
	cam.current = true


func add_shake(v: float) -> void:
	shake = minf(shake + v, 1.0)


func _input(e: InputEvent) -> void:
	if e is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		var mm := e as InputEventMouseMotion
		cam_yaw -= mm.relative.x * 0.0035
		cam_pitch = clampf(cam_pitch - mm.relative.y * 0.003, -1.25, -0.15)
	elif e is InputEventMouseButton and e.pressed and (state == "play" or state == "cleared") and not test_mode:
		if Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
			Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	elif e.is_action_pressed("ui_cancel"):
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	elif e.is_action_pressed("start"):
		if state == "title":
			start_run()
		elif state == "dead" and hud.over_layer:
			start_run()


func _process(delta: float) -> void:
	_t += delta
	if state == "title":
		cam_yaw = sin(_t * 0.25) * 0.35
	cam_yaw += Input.get_axis("cam_right", "cam_left") * 2.4 * delta
	cam_rig.position = cam_rig.position.lerp(player.global_position + Vector3(0, 1.1, 0), 1.0 - exp(-10.0 * delta))
	cam_rig.rotation = Vector3(cam_pitch, cam_yaw, 0)
	shake = maxf(shake - delta * 2.4, 0.0)
	var s := shake * shake
	cam.h_offset = randf_range(-1.0, 1.0) * s * 0.3
	cam.v_offset = randf_range(-1.0, 1.0) * s * 0.3
	_update_time()
	var rd := delta / maxf(Engine.time_scale, 0.02)   # 실제 시간
	_fov_kick = maxf(_fov_kick - rd * 3.0, 0.0)
	cam.fov = 62.0 - _fov_kick * 9.0
	for i in torches.size():
		var l := torches[i]
		l.light_energy = 1.7 + sin(_t * 9.0 + i * 1.7) * 0.15 + sin(_t * 23.0 + i) * 0.1
	if state == "play" or state == "cleared":
		hud.update_live(self)


func _physics_process(delta: float) -> void:
	if state == "play":
		if _intro > 0.0:
			_intro -= delta
			if _intro <= 0.0:
				for e in enemies:
					e.active = true
		_update_tokens(delta)
		_slot_timer -= delta
		ring_rot += delta * 0.42 * _ring_dir
		_ring_flip -= delta
		if _ring_flip <= 0.0:
			_ring_flip = randf_range(3.5, 7.0)
			_ring_dir = -_ring_dir
		if _slot_timer <= 0.0:
			_slot_timer = 0.25
			_assign_slots()
		_separate_enemies()
	elif state == "cleared":
		var pp := player.global_position
		if chest and not chest_opened and Vector2(pp.x - chest.global_position.x, pp.z - chest.global_position.z).length() < 1.7:
			open_chest()
		if pp.z < -room_d * 0.5 + 0.9 and absf(pp.x) < 1.6:
			next_floor()


# ───────────────────────── 공격 토큰 / 포위 자리 (게임 화면에는 보이지 않음)

## 토큰이 남아 있으면, 공격하고 싶은 적 중 화면 앞쪽에 보이는 적에게 먼저 줍니다.
func _update_tokens(delta: float) -> void:
	for e in token_holders.duplicate():
		if not is_instance_valid(e) or e.dead:
			token_holders.erase(e)
	_token_gap -= delta
	if token_holders.size() >= ATTACK_TOKENS or _token_gap > 0.0:
		return
	var best: Enemy = null
	var best_s := INF
	for e in enemies:
		if not is_instance_valid(e) or e.dead or e.has_token or not e.wants_token():
			continue
		var s := _token_score(e)
		if s < best_s:
			best_s = s
			best = e
	if best:
		token_holders.append(best)
		best.grant_token()
		_token_gap = 0.3   # 두 공격이 완전히 겹치지 않게 살짝 간격


func _token_score(e: Enemy) -> float:
	var p := e.aim_point()
	var s := e.global_position.distance_to(player.global_position) * 0.3 - e.wait_t * 0.4
	if not cam.is_position_in_frustum(p):
		return s + 30.0   # 화면 밖(뒤쪽) 적은 맨 나중
	var vp := get_viewport().get_visible_rect().size
	var sp := cam.unproject_position(p)
	return s + (sp - vp * 0.5).length() / vp.x * 4.0


func release_token(e: Enemy) -> void:
	token_holders.erase(e)
	e.has_token = false


## 토큰이 없는 근접 적마다 포위 자리를 나눠 줍니다.
## 자리는 플레이어 둘레 두 겹(가까운 원 2.8m — 평타가 닿는 거리, 먼 원 4.0m)이고,
## 원 전체가 천천히 돌아서(가끔 방향을 바꿈) 적들이 플레이어 주위를 빙빙 돌며 에워쌉니다.
func _assign_slots() -> void:
	var waiters: Array[Enemy] = []
	for e in enemies:
		if is_instance_valid(e) and not e.dead and e is Goblin and not e.has_token:
			waiters.append(e)
	if waiters.is_empty():
		return
	var pp := player.global_position
	var angs: Array[float] = []
	var radii: Array[float] = []
	var extra: Array[float] = []
	for ring in 2:
		var cnt := 7 if ring == 0 else 9
		var r := OUTER_R if ring == 0 else OUTER_R2
		for i in cnt:
			var a := TAU * (i + 0.5 * ring) / cnt
			var pos := pp + Vector3(sin(a + ring_rot), 0, cos(a + ring_rot)) * r
			if not inside_room(pos) or hits_pillar(pos):
				continue
			angs.append(a)
			radii.append(r)
			extra.append(0.0 if ring == 0 else 1.6)   # 가까운 원을 먼저 채움
	var pairs := []
	for wi in waiters.size():
		var w := waiters[wi]
		for si in angs.size():
			var sp := pp + Vector3(sin(angs[si] + ring_rot), 0, cos(angs[si] + ring_rot)) * radii[si]
			var c := w.global_position.distance_to(sp) + extra[si]
			if is_equal_approx(w.slot_ang, angs[si]) and is_equal_approx(w.slot_r, radii[si]):
				c -= 1.0
			pairs.append([c, wi, si])
	pairs.sort_custom(func(a, b): return a[0] < b[0])
	var used_w := {}
	var used_s := {}
	for pr in pairs:
		if used_w.has(pr[1]) or used_s.has(pr[2]):
			continue
		used_w[pr[1]] = true
		used_s[pr[2]] = true
		var w := waiters[pr[1]]
		w.slot_ang = angs[pr[2]]
		w.slot_r = radii[pr[2]]
	for wi in waiters.size():
		if not used_w.has(wi):
			var w := waiters[wi]
			var away := w.global_position - pp
			w.slot_ang = atan2(away.x, away.z) - ring_rot
			w.slot_r = OUTER_R2 + 1.2


## 적의 포위 자리(월드 좌표). 원이 돌고 있으므로 매 프레임 다시 계산합니다.
func slot_world(e: Enemy) -> Vector3:
	var a := e.slot_ang + ring_rot
	return player.global_position + Vector3(sin(a), 0, cos(a)) * e.slot_r


## 토큰을 가진 적이 들어올 안쪽 자리: 자기 방향 그대로, 다른 공격자와 겹치면 옆으로 비킴.
func inner_slot(e: Enemy) -> Vector3:
	var pp := player.global_position
	var dir := e.global_position - pp
	dir.y = 0.0
	dir = dir.normalized() if dir.length() > 0.01 else Vector3.BACK
	for o in token_holders:
		if o == e or not is_instance_valid(o) or not (o is Goblin):
			continue
		var od := o.global_position - pp
		od.y = 0.0
		if od.length() > 0.01 and dir.angle_to(od) < 0.9:
			var side := 1.0 if dir.cross(od).y < 0.0 else -1.0
			dir = dir.rotated(Vector3.UP, side * 0.9)
	return pp + dir * INNER_R


func _separate_enemies() -> void:
	for i in enemies.size():
		var a := enemies[i]
		if not is_instance_valid(a) or a.dead:
			continue
		for j in range(i + 1, enemies.size()):
			var b := enemies[j]
			if not is_instance_valid(b) or b.dead:
				continue
			var d := b.global_position - a.global_position
			d.y = 0.0
			var min_d := a.radius + b.radius + 0.1
			if d.length() < min_d and d.length() > 0.001:
				var push := d.normalized() * (min_d - d.length()) * 0.5
				a.global_position -= push
				b.global_position += push


# ───────────────────────── 유물 / 인벤토리

func has_relic(id: String) -> bool:
	return equipped.has(id)


func unequipped() -> Array[String]:
	var out: Array[String] = []
	for id in owned:
		if not equipped.has(id):
			out.append(id)
	return out


func first_free_slot() -> int:
	for i in slots_open:
		if equipped[i] == "":
			return i
	return -1


func equip(id: String, slot: int) -> void:
	if slot >= slots_open or not owned.has(id):
		return
	var cur := equipped.find(id)
	if cur >= 0:
		equipped[cur] = ""
	equipped[slot] = id
	_relics_changed()


func unequip(slot: int) -> void:
	equipped[slot] = ""
	_relics_changed()


func _relics_changed() -> void:
	player.set_gems(equipped)
	if not has_relic("hourglass"):
		parry_count = 0
	hud.set_relics(equipped, slots_open)


# ───────────────────────── 흐름

func show_title() -> void:
	state = "title"
	player.input_enabled = false
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	hud.show_title(start_run)


func start_run() -> void:
	if state != "title" and state != "dead":
		return
	Sfx.play("click")
	hud.hide_title()
	hud.hide_over()
	floor_n = 1
	owned.clear()
	equipped = ["", "", ""]
	parry_count = 0
	stats = {"parry": 0, "hurt": 0, "kills": 0, "big_hits": 0, "floors": 0}
	player.reset_state(true)
	_enter_floor()


func _enter_floor() -> void:
	_reset_time()
	slots_open = 1
	for i in 3:
		if floor_n >= SLOT_FLOORS[i]:
			slots_open = i + 1
	token_holders.clear()
	_token_gap = 0.8
	build_room()
	_spawn_enemies()
	player.set_gems(equipped)
	hud.set_relics(equipped, slots_open)
	state = "play"
	_intro = 1.0
	player.input_enabled = true
	if not test_mode:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	var sub := "몬스터를 모두 쓰러뜨리세요"
	if floor_n > 1 and SLOT_FLOORS.has(floor_n):
		sub = "검에 유물 장착 칸이 하나 더 열렸어요!  (I 키)"
	hud.banner("지하 %d층" % floor_n, sub, Color.WHITE)


func room_cleared() -> void:
	state = "cleared"
	stats["floors"] += 1
	_reset_time()
	Sfx.play("door")
	add_shake(0.3)
	var tw := gate_bars.create_tween()
	tw.tween_property(gate_bars, "position:y", -WALL_H, 1.0).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
	gate_col.disabled = true
	portal_light.light_energy = 2.5
	_spawn_chest()
	if player.hp < Player.MAX_HP:
		player.hp += 1
		Fx3D.pop_text(player.chest() + Vector3(0, 1.0, 0), "+1", Color("ff7a9a"), 0.8)
	hud.banner("방을 정리했어요!", "상자를 열고 북쪽 문으로 내려가세요", Color("ffd84a"))


func next_floor() -> void:
	state = "transition"
	player.input_enabled = false
	Sfx.play("swoosh", 0.6)
	await hud.fade(true)
	floor_n += 1
	player.reset_state(false)
	_enter_floor()
	await hud.fade(false)


func player_died() -> void:
	state = "dead"
	player.input_enabled = false
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	_reset_time()
	_time_locked = true
	Engine.time_scale = 0.25
	Sfx.play("break", 0.8)
	Fx3D.pop_text(player.chest() + Vector3(0, 1.0, 0), "털썩...", Color("ff6b6b"), 1.1)
	player.play_death()
	await get_tree().create_timer(1.2, true, false, true).timeout
	_reset_time()
	hud.show_over(floor_n, stats, start_run)


# ───────────────────────── 전투 이벤트

func on_parry(pos: Vector3) -> void:
	stats["parry"] += 1
	parried.emit()
	# 강렬한 임팩트: 무거운 금속음 + 섬광 + 불꽃 + 화면 번쩍임 + 시야 조임 + 멈칫 + 짧은 슬로우
	Sfx.play("parry", randf_range(0.97, 1.05))
	Sfx.play("parry_heavy", 1.0, 2.0)
	Fx3D.flare(pos, Color(1.0, 0.85, 0.45), 5.5)
	Fx3D.burst(pos, Color("ffe9a0"), 70, 11.0, 0.07, 0.7)
	Fx3D.burst(pos, Color("ff6b6b"), 30, 7.0, 0.05, 0.5)
	Fx3D.ring(pos, Color("ffd27a"), 3.2)
	Fx3D.ring(pos, Color.WHITE, 2.0)
	Fx3D.ring(player.global_position + Vector3(0, 0.1, 0), Color("ffe9a0"), 3.6, true)
	Fx3D.pop_text(pos + Vector3(0, 0.6, 0), "패링!", Color("ffcf4a"), 1.4)
	hud.flash_parry()
	add_shake(0.5)
	fov_kick(0.6)
	hitstop(0.08)
	slowmo()
	if has_relic("bell"):
		# 종: 주변 광역 충격파(피해 + 밀쳐내기, 기절 없음)
		var r := 4.2
		Sfx.play("bell")
		Fx3D.ring(player.global_position + Vector3(0, 0.15, 0), Relics.color_of("bell"), r, true)
		Fx3D.ring(player.global_position + Vector3(0, 0.15, 0), Color.WHITE, r * 0.7, true)
		var targets: Array[Enemy] = enemies.duplicate()
		for e in targets:
			if is_instance_valid(e) and not e.dead:
				var d := e.global_position - player.global_position
				d.y = 0.0
				if d.length() < r + e.radius:
					e.take_damage(1, d, false)
					if not e.dead:
						e.knock = d.normalized() * 6.0
	if has_relic("hourglass"):
		parry_count += 1
		if parry_count >= 5:
			parry_count = 0
			Sfx.play("stun")
			Fx3D.ring(player.global_position + Vector3(0, 0.2, 0), Relics.color_of("hourglass"), 9.0, true)
			Fx3D.pop_text(player.chest() + Vector3(0, 1.4, 0), "시간 정지!", Relics.color_of("hourglass"), 1.1)
			for e in enemies:
				if is_instance_valid(e) and not e.dead and e.global_position.distance_to(player.global_position) < 9.0:
					e.stun_for(5.0)


## 내 공격이 적에게 맞은 순간: 0.1초 히트스톱 + 흔들림.
func on_player_hit_enemy(big: bool) -> void:
	if big:
		stats["big_hits"] += 1
		add_shake(0.4)
		fov_kick(0.4)
		hitstop(0.14)
	else:
		add_shake(0.15)
		fov_kick(0.15)
		hitstop(0.1)


func on_player_hurt(dmg: int) -> void:
	stats["hurt"] += 1
	Sfx.play("hit")
	Sfx.play("hit_enemy", 0.6)
	add_shake(0.55)
	fov_kick(0.5)
	hud.flash_hurt()
	Fx3D.pop_text(player.chest() + Vector3(0, 1.0, 0), "-%d" % dmg, Color("ff6b6b"), 0.9)
	if player.hp <= 0:
		player_died()
	else:
		hitstop(0.1)


func on_enemy_down(_e: Enemy) -> void:
	stats["kills"] += 1
	add_shake(0.25)
	if state != "play":
		return
	for e in enemies:
		if is_instance_valid(e) and not e.dead:
			return
	room_cleared()


func dodge_only_warn(pos: Vector3) -> void:
	Sfx.play("nope")
	Fx3D.pop_text(pos + Vector3(0, 0.6, 0), "패링 불가! 회피!", Enemy.YELLOW, 0.7)


# ───────────────────────── 시간 연출 (히트스톱 + 슬로우)
# 실제 시간 기준으로 매 프레임 Engine.time_scale을 계산합니다. 둘이 겹치면 더 느린 쪽.

const SLOW_MIN := 0.45    # 슬로우가 가장 깊을 때 속도(가볍게)
const SLOW_IN := 0.08     # 느려지는 데 걸리는 시간(짧게)
const SLOW_HOLD := 0.15   # 가장 느린 상태 유지
const SLOW_TOTAL := 1.0   # 전체 1초 — 나머지 0.77초 동안 원래 속도로(페이드 아웃이 더 김)

var _hs_end := 0
var _slow_start := -1
var _time_locked := false


func hitstop(dur: float) -> void:
	_hs_end = maxi(_hs_end, Time.get_ticks_usec() + int(dur * 1000000.0))


func slowmo() -> void:
	_slow_start = Time.get_ticks_usec()


func slow_factor() -> float:
	if _slow_start < 0:
		return 1.0
	var t := (Time.get_ticks_usec() - _slow_start) / 1000000.0
	if t >= SLOW_TOTAL:
		_slow_start = -1
		return 1.0
	if t < SLOW_IN:
		var k := t / SLOW_IN
		return lerpf(1.0, SLOW_MIN, 1.0 - (1.0 - k) * (1.0 - k))
	if t < SLOW_IN + SLOW_HOLD:
		return SLOW_MIN
	var k2 := (t - SLOW_IN - SLOW_HOLD) / (SLOW_TOTAL - SLOW_IN - SLOW_HOLD)
	return lerpf(SLOW_MIN, 1.0, k2 * k2)


func _update_time() -> void:
	if _time_locked:
		return
	var sf := slow_factor()
	var ts := sf
	if Time.get_ticks_usec() < _hs_end:
		ts = minf(ts, 0.02)
	Engine.time_scale = ts
	AudioServer.playback_speed_scale = lerpf(0.7, 1.0, (sf - SLOW_MIN) / (1.0 - SLOW_MIN))
	hud.set_slow(1.0 - (sf - SLOW_MIN) / (1.0 - SLOW_MIN))


func _reset_time() -> void:
	_hs_end = 0
	_slow_start = -1
	_time_locked = false
	Engine.time_scale = 1.0
	AudioServer.playback_speed_scale = 1.0
	if hud:
		hud.set_slow(0.0)


var _fov_kick := 0.0


## 순간적으로 시야를 좁혀 '쾅' 하는 느낌.
func fov_kick(v: float) -> void:
	_fov_kick = maxf(_fov_kick, v)


func nearest_threat(from: Vector3, maxd: float):
	var best = null
	var bd := maxd
	for c in world.get_children():
		var a := c as Arrow
		if a and not a.deflected:
			var d := a.global_position.distance_to(from)
			if d < bd:
				bd = d
				best = a.global_position
	for e in enemies:
		if not is_instance_valid(e):
			continue
		var g := e as Goblin
		if g and not g.dead and g.state == "wind":
			var d2 := g.global_position.distance_to(from)
			if d2 < bd:
				bd = d2
				best = g.global_position
	return best


func nearest_enemy(from: Vector3, maxd: float, exclude: Enemy) -> Enemy:
	var best: Enemy = null
	var bd := maxd
	for e in enemies:
		if not is_instance_valid(e) or e.dead or e == exclude:
			continue
		var d := e.global_position.distance_to(from)
		if d < bd:
			bd = d
			best = e
	return best


func inside_room(p: Vector3) -> bool:
	return absf(p.x) < room_w * 0.5 and absf(p.z) < room_d * 0.5 and p.y < WALL_H


func hits_pillar(p: Vector3) -> bool:
	for pl in pillars:
		if Vector2(p.x - pl.x, p.z - pl.y).length() < pl.z:
			return true
	return false


# ───────────────────────── 상자

func _spawn_chest() -> void:
	chest = Node3D.new()
	chest.position = Vector3(0, 0, -1.0)
	world.add_child(chest)
	chest_opened = false
	Toon.add(chest, Toon.box(Vector3(1.1, 0.6, 0.7)), Color("a8693f"), Vector3(0, 0.3, 0))
	Toon.add(chest, Toon.box(Vector3(1.14, 0.1, 0.74)), Color("ffcf3a"), Vector3(0, 0.5, 0), false)
	chest_lid = Node3D.new()
	chest_lid.position = Vector3(0, 0.6, 0.35)
	chest.add_child(chest_lid)
	var lid := Toon.add(chest_lid, Toon.cyl(0.36, 0.36, 1.1, 16), Color("b8794a"), Vector3(0, 0, -0.35))
	lid.rotation.z = PI / 2
	lid.scale = Vector3(1.0, 1.0, 0.9)
	Toon.add(chest, Toon.box(Vector3(0.18, 0.22, 0.06)), Color("ffcf3a"), Vector3(0, 0.55, -0.37), false, 0.6)
	var l := OmniLight3D.new()
	l.light_color = Color("ffd27a")
	l.light_energy = 1.5
	l.omni_range = 4.0
	l.position = Vector3(0, 1.2, 0)
	chest.add_child(l)
	chest.scale = Vector3.ONE * 0.1
	chest.create_tween().tween_property(chest, "scale", Vector3.ONE, 0.35).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	Fx3D.burst(chest.global_position + Vector3(0, 0.5, 0), Color("ffe9a0"), 30, 5.0, 0.08)


func open_chest() -> void:
	chest_opened = true
	chest_lid.create_tween().tween_property(chest_lid, "rotation:x", -1.9, 0.3).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	var top := chest.global_position + Vector3(0, 1.0, 0)
	var pool: Array[String] = []
	for id in Relics.ORDER:
		if not owned.has(id):
			pool.append(id)
	if pool.is_empty():
		player.hp = mini(player.hp + 2, Player.MAX_HP)
		Sfx.play("heal")
		Fx3D.burst(top, Color("ff7a9a"), 24, 4.0, 0.08)
		hud.banner("회복 물약!", "체력을 2 회복했어요", Color("ff7a9a"))
		return
	var id: String = pool[randi() % pool.size()]
	owned.append(id)
	var col := Relics.color_of(id)
	Sfx.play("goal")
	Fx3D.burst(top, col, 40, 6.0, 0.09)
	Fx3D.confetti(top, 60)
	var gem := Toon.gem(col, 0.25)
	world.add_child(gem)
	gem.global_position = top
	var tw := gem.create_tween()
	tw.tween_property(gem, "global_position", top + Vector3(0, 0.8, 0), 0.5).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	tw.tween_property(gem, "global_position", player.chest(), 0.25).set_ease(Tween.EASE_IN)
	tw.tween_callback(gem.queue_free)
	var slot := first_free_slot()
	var sub := ""
	if slot >= 0:
		equip(id, slot)
		sub = "%s · 검에 자동 장착했어요" % Relics.LIST[id]["desc"]
	else:
		_relics_changed()
		sub = "장착 칸이 꽉 찼어요. I 키로 인벤토리를 열어 바꿔 보세요"
	hud.banner("유물 획득: %s" % Relics.name_of(id), sub, col, 2.6)


# ───────────────────────── 방 만들기

func _stone_tex(w: int, h: int, brick: bool, seed_v: int) -> ImageTexture:
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_v
	var img := Image.create_empty(w, h, false, Image.FORMAT_RGB8)
	var base := Color("4c4560") if not brick else Color("5d5276")
	var grout := Color("27222f")
	var tw := 32
	var th := 32 if not brick else 16
	var shades := {}
	for y in h:
		for x in w:
			var row := y / th
			var ox := (tw / 2) if (brick and row % 2 == 1) else 0
			var cx := (x + ox) / tw
			var key := row * 100 + cx
			if not shades.has(key):
				shades[key] = rng.randf_range(-0.07, 0.07)
			var lx := (x + ox) % tw
			var ly := y % th
			var c: Color
			if lx < 2 or ly < 2:
				c = grout
			else:
				var s: float = shades[key] + rng.randf_range(-0.025, 0.025)
				c = Color(base.r + s, base.g + s, base.b + s)
				if lx < 4 or ly < 4:
					c = c.lightened(0.08)
			img.set_pixel(x, y, c)
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)


func _tex_mat(tex: Texture2D, scale: Vector2) -> StandardMaterial3D:
	var m := Toon.mat(Color.WHITE, false)
	m.albedo_texture = tex
	m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	m.uv1_scale = Vector3(scale.x, scale.y, 1.0)
	return m


func _static_box(size: Vector3, pos: Vector3) -> CollisionShape3D:
	var sb := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	bs.size = size
	cs.shape = bs
	sb.add_child(cs)
	sb.position = pos
	world.add_child(sb)
	return cs


func _wall(size: Vector3, pos: Vector3, tex: Texture2D) -> void:
	var mi := MeshInstance3D.new()
	mi.mesh = Toon.box(size)
	mi.material_override = _tex_mat(tex, Vector2(maxf(size.x, size.z) / 4.0, size.y / 2.0))
	mi.position = pos
	world.add_child(mi)
	_static_box(size, pos)


func build_room() -> void:
	if world:
		world.queue_free()
	for c in fx_root.get_children():
		c.queue_free()
	enemies.clear()
	torches.clear()
	pillars.clear()
	chest = null
	world = Node3D.new()
	add_child(world)
	var rng := RandomNumberGenerator.new()
	rng.seed = floor_n * 7919 + randi() % 1000
	room_w = float(rng.randi_range(8, 11) * 2)
	room_d = float(rng.randi_range(10, 13) * 2)
	var hw := room_w * 0.5
	var hd := room_d * 0.5
	var floor_tex := _stone_tex(128, 128, false, floor_n)
	var wall_tex := _stone_tex(128, 128, true, floor_n + 99)

	# 바닥
	var fl := MeshInstance3D.new()
	var pm := PlaneMesh.new()
	pm.size = Vector2(room_w, room_d)
	fl.mesh = pm
	fl.material_override = _tex_mat(floor_tex, Vector2(room_w / 4.0, room_d / 4.0))
	world.add_child(fl)
	_static_box(Vector3(room_w + 2.0, 1.0, room_d + 2.0), Vector3(0, -0.5, 0))

	# 벽(북쪽 가운데에 출구, 남쪽 가운데에 막힌 입구 장식)
	var t := 1.0
	_wall(Vector3(t, WALL_H, room_d + 2.0 * t), Vector3(-hw - t * 0.5, WALL_H * 0.5, 0), wall_tex)
	_wall(Vector3(t, WALL_H, room_d + 2.0 * t), Vector3(hw + t * 0.5, WALL_H * 0.5, 0), wall_tex)
	_wall(Vector3(room_w, WALL_H, t), Vector3(0, WALL_H * 0.5, hd + t * 0.5), wall_tex)
	var seg := (room_w - 3.0) * 0.5
	_wall(Vector3(seg, WALL_H, t), Vector3(-1.5 - seg * 0.5, WALL_H * 0.5, -hd - t * 0.5), wall_tex)
	_wall(Vector3(seg, WALL_H, t), Vector3(1.5 + seg * 0.5, WALL_H * 0.5, -hd - t * 0.5), wall_tex)
	_wall(Vector3(3.0, WALL_H - 2.8, t), Vector3(0, 2.8 + (WALL_H - 2.8) * 0.5, -hd - t * 0.5), wall_tex)
	_build_gate(hd)
	# 남쪽 막힌 입구(장식)
	var sdoor := Toon.add(world, Toon.box(Vector3(2.2, 2.6, 0.2)), Color("6b4a35"), Vector3(0, 1.3, hd - 0.05))
	sdoor.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF

	# 횃불
	var spots: Array[Vector3] = []
	var nz := int(room_d / 6.5)
	for i in nz:
		var z := -hd + (i + 0.75) * room_d / float(nz)
		spots.append(Vector3(-hw + 0.15, 2.3, z))
		spots.append(Vector3(hw - 0.15, 2.3, z))
	spots.append(Vector3(-2.4, 2.3, -hd + 0.15))
	spots.append(Vector3(2.4, 2.3, -hd + 0.15))
	for p in spots:
		_torch(p, hw, hd)

	# 기둥
	var layout := rng.randi_range(0, 2)
	var cands: Array[Vector2] = []
	if layout == 1:
		cands.append_array([Vector2(-hw * 0.5, 0), Vector2(hw * 0.5, 0)])
	elif layout == 2:
		cands.append_array([Vector2(-hw * 0.5, -hd * 0.4), Vector2(hw * 0.5, -hd * 0.4), Vector2(-hw * 0.5, hd * 0.35), Vector2(hw * 0.5, hd * 0.35)])
	for c in cands:
		_pillar(c)

	# 통, 상자 장식
	for i in rng.randi_range(4, 7):
		var side := -1.0 if i % 2 == 0 else 1.0
		var pz := rng.randf_range(-hd + 1.5, hd - 1.5)
		var px := side * (hw - 0.7)
		if rng.randf() < 0.5:
			Toon.add(world, Toon.cyl(0.38, 0.38, 0.9, 16), Color("9a6a44"), Vector3(px, 0.45, pz))
			Toon.add(world, Toon.torus(0.36, 0.42), Color("5a5a6a"), Vector3(px, 0.65, pz), false)
			_static_box(Vector3(0.76, 1.0, 0.76), Vector3(px, 0.5, pz))
		else:
			var bx := Toon.add(world, Toon.box(Vector3(0.8, 0.8, 0.8)), Color("b8854f"), Vector3(px, 0.4, pz))
			bx.rotation.y = rng.randf_range(-0.4, 0.4)
			_static_box(Vector3(0.8, 0.8, 0.8), Vector3(px, 0.4, pz))
	# 뼈다귀 장식
	for i in 5:
		var bone := Toon.add(world, Toon.cyl(0.04, 0.04, 0.5, 6), Color("efe6d6"), Vector3(rng.randf_range(-hw + 1, hw - 1), 0.05, rng.randf_range(-hd + 1, hd - 1)), false)
		bone.rotation = Vector3(PI / 2, rng.randf() * TAU, 0)

	player.global_position = Vector3(0, 0.05, hd - 4.0)
	player.velocity = Vector3.ZERO
	cam_yaw = 0.0
	cam_pitch = -0.62
	cam_rig.position = player.global_position + Vector3(0, 1.1, 0)


func _build_gate(hd: float) -> void:
	var g := Node3D.new()
	g.position = Vector3(0, 0, -hd - 0.5)
	world.add_child(g)
	for sx in [-1.0, 1.0]:
		Toon.add(g, Toon.box(Vector3(0.4, 3.0, 1.2)), Color("3e3650"), Vector3(1.6 * sx, 1.5, 0))
	gate_bars = Node3D.new()
	g.add_child(gate_bars)
	for i in 7:
		Toon.add(gate_bars, Toon.cyl(0.06, 0.06, 2.8, 8), Color("6e6a80"), Vector3(-1.2 + i * 0.4, 1.4, -0.05))
	Toon.add(gate_bars, Toon.box(Vector3(2.9, 0.12, 0.12)), Color("6e6a80"), Vector3(0, 2.2, -0.05))
	var portal := MeshInstance3D.new()
	var q := QuadMesh.new()
	q.size = Vector2(2.8, 2.8)
	portal.mesh = q
	portal.material_override = Toon.unshaded(Color("3fd2ff"))
	portal.position = Vector3(0, 1.4, -0.45)
	g.add_child(portal)
	portal_light = OmniLight3D.new()
	portal_light.light_color = Color("3fd2ff")
	portal_light.light_energy = 0.0
	portal_light.omni_range = 7.0
	portal_light.position = Vector3(0, 1.5, 1.0)
	g.add_child(portal_light)
	var lab := Fx3D.label("다음 층", Color("bff0ff"), 72)
	lab.position = Vector3(0, 3.1, 0.3)
	lab.no_depth_test = false
	g.add_child(lab)
	gate_col = _static_box(Vector3(3.0, 3.0, 0.4), Vector3(0, 1.5, -hd - 0.1))


func _torch(p: Vector3, hw: float, hd: float) -> void:
	var tn := Node3D.new()
	tn.position = p
	world.add_child(tn)
	var inward := Vector3.ZERO
	if absf(p.x) > hw - 0.5:
		inward = Vector3(-signf(p.x), 0, 0)
	else:
		inward = Vector3(0, 0, 1)
	Toon.add(tn, Toon.box(Vector3(0.14, 0.3, 0.14)), Color("3a3240"), Vector3.ZERO)
	var stick := Toon.add(tn, Toon.cyl(0.05, 0.04, 0.45, 8), Color("8a5a3c"), inward * 0.18 + Vector3(0, 0.1, 0))
	stick.rotation = Vector3(inward.z * 0.5, 0, -inward.x * 0.5)
	var flame_pos := inward * 0.3 + Vector3(0, 0.38, 0)
	var flame := Toon.add(tn, Toon.sphere(0.12, 12), Color("ffb347"), flame_pos, false, 4.0)
	flame.scale = Vector3(1.0, 1.5, 1.0)
	flame.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var em := CPUParticles3D.new()
	em.amount = 10
	em.lifetime = 0.8
	var m := SphereMesh.new()
	m.radius = 0.04
	m.height = 0.08
	m.radial_segments = 4
	m.rings = 2
	m.material = Toon.unshaded(Color("ffcf6a"))
	em.mesh = m
	em.direction = Vector3.UP
	em.spread = 20.0
	em.gravity = Vector3(0, 1.5, 0)
	em.initial_velocity_min = 0.3
	em.initial_velocity_max = 0.8
	em.position = flame_pos
	tn.add_child(em)
	var l := OmniLight3D.new()
	l.light_color = Color("ff9a3c")
	l.light_energy = 1.7
	l.omni_range = 7.5
	l.position = flame_pos + inward * 0.4
	tn.add_child(l)
	torches.append(l)


func _pillar(c: Vector2) -> void:
	var pos := Vector3(c.x, 0, c.y)
	Toon.add(world, Toon.cyl(0.5, 0.55, WALL_H, 16), Color("6a5f82"), pos + Vector3(0, WALL_H * 0.5, 0))
	Toon.add(world, Toon.box(Vector3(1.4, 0.3, 1.4)), Color("564c6e"), pos + Vector3(0, 0.15, 0))
	Toon.add(world, Toon.box(Vector3(1.4, 0.3, 1.4)), Color("564c6e"), pos + Vector3(0, WALL_H - 0.15, 0))
	var sb := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var cy := CylinderShape3D.new()
	cy.radius = 0.6
	cy.height = WALL_H
	cs.shape = cy
	sb.add_child(cs)
	sb.position = pos + Vector3(0, WALL_H * 0.5, 0)
	world.add_child(sb)
	pillars.append(Vector3(c.x, c.y, 0.65))


func _spawn_enemies() -> void:
	var n := mini(2 + floor_n, 9)
	var n_arch := clampi(int(round(n * 0.35)), 1, 4)
	var hw := room_w * 0.5
	var hd := room_d * 0.5
	for i in n:
		var e: Enemy
		if i < n_arch:
			var a := Archer.new()
			e = a
		else:
			var g := Goblin.new()
			e = g
		var pos := Vector3.ZERO
		for tries in 30:
			pos = Vector3(randf_range(-hw + 1.5, hw - 1.5), 0, randf_range(-hd + 1.5, hd * 0.2))
			if pos.distance_to(player.global_position) > 7.0 and not hits_pillar(pos) and Vector2(pos.x, pos.z).length() > 0.0:
				var ok := true
				for o in enemies:
					if o.global_position.distance_to(pos) < 1.6:
						ok = false
				if ok:
					break
		world.add_child(e)
		e.global_position = pos
		e.call("setup_floor", floor_n)
		enemies.append(e)
		e.vis.scale = Vector3.ONE * 0.1
		e.vis.create_tween().tween_property(e.vis, "scale", Vector3.ONE, 0.4).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
