class_name GameMain
extends Node3D
## Parry To Carry — 던전 로그라이크.
##
## 한 번의 도전(런): 1-1부터 층을 하나씩 정리하며 내려갑니다(스테이지-층). 스테이지마다 싸우는 층 5개(1-1 ~ 1-5) + 보스 층(1-6).
## 층마다 보상 상자: 1·3·5층은 유물 카드 3장 중 하나를 고름, 2·4층과 보스 층(보스를 쓰러뜨린 뒤)은 회복 물약.
## 유물은 인벤토리에 보관하고 검의 장착 칸에 끼워야 효과가 납니다. 칸은 1-1 1개, 1-3 2개, 1-5 3개, 2-1 4개.
## 체력이 0이 되면 런이 끝나고, 처음부터(유물 없이) 다시 시작합니다.

static var I: GameMain

signal parried

const SLOT_FLOORS := [1, 3, 5, 7]   # 장착 칸이 열리는 층(1-1, 1-3, 1-5, 2-1)
## 스테이지마다 층 수: 싸우는 층 1-1 ~ 1-5 + 보스 층 1-6
const FLOORS_PER_STAGE := 6
## 유물 카드 상자가 나오는 스테이지 안의 층(나머지 층은 회복 물약)
const RELIC_SUBFLOORS := [1, 3, 5]
const PICK_CARDS := 3
const WALL_H := 3.6   # 벽 아랫부분(그림자를 드리우는 높이)
const ROOM_H := 8.0   # 천장 높이(카메라가 하늘을 보지 않게)
const ARENA_H := 11.0 # 보스 투기장 천장(공중에 뜨는 녹타가 닿지 않게)
## 쌍칼 고블린이 나오기 시작하는 층(1-3)
const TWIN_FLOOR := 3
## 보스 층 간격(1-6, 2-6, 3-6 …). 보스를 쓰러뜨려도 런은 다음 스테이지로 이어집니다.
const BOSS_EVERY := FLOORS_PER_STAGE
## 보스 최종 공격(연타): 제한 시간, 한 번 누를 때 차는 양, 초당 줄어드는 양.
## 초당 약 5.5번 넘게 눌러야 제한 시간 안에 가득 찹니다.
const FIN_TIME := 4.0
const FIN_PER_CLICK := 0.1
const FIN_DECAY := 0.3
const BARRAGE_CAM_RATE := 5.0   # 난타 중 카메라가 녹타 쪽으로 돌아가는 빠르기
const AIR_PITCH := -0.22         # 공중의 녹타를 볼 때 카메라 기울기(평소보다 덜 내려다봄)
const CAM_ARM := 6.8              # 카메라 팔 길이
const CAM_RETURN := 5.0           # 벽에서 벗어난 뒤 카메라 팔이 다시 늘어나는 빠르기(클수록 빨리)
const CAM_FADE_D := 2.2          # 카메라가 머리에 이보다 가까우면 캐릭터가 반투명해짐
## 공격 토큰 수 = 동시에 공격할 수 있는 적의 수(난이도).
const ATTACK_TOKENS := 2
## 포위 자리: 안쪽 원 = 공격하는 자리, 바깥 원 = 기다리는 자리.
const INNER_R := 1.6
const OUTER_R := 3.2
const MELEE_TOKENS := 1      # 근접 공격은 한 번에 한 마리만(나머지 토큰은 궁수·검기 같은 원거리용)
const MELEE_REST := 0.6       # 근접 공격이 끝난 뒤 다음 근접 공격까지 최소 간격
const ENGAGE_MAX := 3         # 플레이어 가까이(공격하는 적 포함) 붙는 근접 적 최대 수
const LOITER_R := 6.5         # 나머지 근접 적이 서성이는 바깥 원
const BENCH_T := 2.5          # 공격을 마친 적이 바깥으로 빠져 쉬는 시간(차례 돌리기)
const OUTER_R2 := 4.0
const SHOUT_R := 12.0         # 적의 외침이 들리는 거리(걸어서, m)
const LAST_HUNT := 2          # 남은 적이 이 수 이하면 플레이어를 찾아옴
const HUNT_FAR := 14.0        # 이보다 멀리(걸어서) 있는 마지막 적만 찾아옴
var _hunt_t := 0.0

var state := "title"   # title, play, cleared, transition, dead
var floor_n := 1
var owned: Array[String] = []
var equipped: Array[String] = ["", "", "", ""]
var slots_open := 1
var watch_count := 0   # 회중시계: 차징 패링 성공 횟수(WATCH_NEED번이면 E로 발동 가능)
var stats := {"parry": 0, "hurt": 0, "kills": 0, "big_hits": 0, "floors": 0}
var test_mode := false

var env: Environment
## 지금 층의 보스(없으면 null)
var boss: Boss
## 최종 공격(연타) 진행 중
var finisher_on := false
var fin_gauge := 0.0
var fin_left := 0.0
var _real_us := 0
var _cam_air := 0.0
var _arm := CAM_ARM   # 지금 카메라 팔 길이(벽에 막히면 바로 줄고, 풀리면 부드럽게 늘어남)
var cam_smooth := true   # 팔이 부드럽게 늘어나기(점검에서 예전과 비교할 때만 끔)
var _last_len := CAM_ARM
var _snap_n := 0
var cam_fade_on := true     # 카메라가 가까우면 캐릭터 반투명(점검에서 예전과 비교할 때만 끔)
var _cam_air_off := Vector3.ZERO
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
var start_pos := Vector3.ZERO   # 이 층에서 플레이어가 시작한 자리(준비방)
var wall_h := ROOM_H
## 준비방: 플레이어가 문을 지나 방으로 나가면 true → 문이 닫히고 적의 시야가 켜짐
var prep_done := false
var prep_bars: Node3D
var prep_col: CollisionShape3D
var ceiling_root: Node3D
var torches: Array[OmniLight3D] = []
var chandeliers: Array[Vector3] = []
var pillars: Array[Vector3] = []   # x, z, 반지름
var room_w := 18.0
var room_d := 22.0
var dungeon: Dungeon
var gate_pos := Vector3.ZERO
var gate_bars: Node3D
var gate_col: CollisionShape3D
var portal_light: OmniLight3D
var chest: Node3D
var chest_lid: Node3D
var chest_opened := false
var _pick_pending := false   # 상자 카드를 아직 고르지 않음(그동안 출구로 못 나감)

var _t := 0.0
var _intro := 0.0
var token_holders: Array[Enemy] = []
var _token_gap := 0.0
var _melee_gap := 0.0
var _slot_timer := 0.0
var ring_rot := 0.0
var _ring_base := 0.0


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
	_bind("relic_use", [KEY_E])   # 회중시계 발동
	_bind("help", [KEY_H, KEY_F1])   # 조작법 보기
	_bind("inventory", [KEY_I, KEY_TAB])
	_bind("start", [KEY_ENTER, KEY_KP_ENTER])


func _setup_env() -> void:
	env = Environment.new()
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
	spring.spring_length = CAM_ARM
	spring.collision_mask = 1
	var sh := SphereShape3D.new()
	sh.radius = 0.3
	spring.shape = sh
	spring.add_excluded_object(player.get_rid())
	cam_rig.add_child(spring)
	# 카메라는 팔(spring)의 자식이 아니라 같은 자리에 따로 둠: 팔이 잰 거리를 받아 직접 옮김
	# (벽에 막히면 바로 당겨 오고, 벽에서 벗어나면 부드럽게 다시 멀어짐 — 위로 들어 올리지는 않음)
	cam = Camera3D.new()
	cam.fov = 62.0
	cam_rig.add_child(cam)
	cam.position = Vector3(0, 0, CAM_ARM)
	cam.current = true


func add_shake(v: float) -> void:
	shake = minf(shake + v * SettingsPanel.shake_k, 1.0)   # 설정의 '화면 흔들림' 세기


func _input(e: InputEvent) -> void:
	if e is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		var mm := e as InputEventMouseMotion
		var ms := SettingsPanel.mouse_sens
		cam_yaw -= mm.relative.x * 0.0035 * ms
		cam_pitch = clampf(cam_pitch - mm.relative.y * 0.003 * ms, -1.25, -0.15)
	elif e is InputEventMouseButton and e.pressed and (state == "play" or state == "cleared") and not test_mode:
		if Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
			Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	elif e.is_action_pressed("ui_cancel"):
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	elif e.is_action_pressed("relic_use") and state == "play":
		use_watch()
	elif e.is_action_pressed("help"):
		hud.toggle_help()
	elif e.is_action_pressed("start"):
		if state == "title":
			hud.title_confirm()   # 첫 화면 → 출발 준비 → 출발
		elif state == "dead" and hud.over_layer and not hud.settings:
			start_run()


func _process(delta: float) -> void:
	_t += delta
	if state == "title":
		cam_yaw = sin(_t * 0.25) * 0.35
	cam_rig.position = cam_rig.position.lerp(player.global_position + Vector3(0, 1.1, 0) + _cam_air_off * _cam_air, 1.0 - exp(-10.0 * delta))
	cam_rig.rotation = Vector3(lerpf(cam_pitch, AIR_PITCH, _cam_air), cam_yaw, 0)
	shake = maxf(shake - delta * 2.4, 0.0)
	var s := shake * shake
	cam.h_offset = randf_range(-1.0, 1.0) * s * 0.3
	cam.v_offset = randf_range(-1.0, 1.0) * s * 0.3
	_update_time()
	var rd := delta / maxf(Engine.time_scale, 0.02)   # 실제 시간
	# 최종 공격 제한 시간은 실제 시계로(멈칫·슬로우 영향 없음)
	var now_us := Time.get_ticks_usec()
	_update_finisher(clampf((now_us - _real_us) / 1000000.0, 0.0, 0.1) if _real_us > 0 else 0.0)
	_real_us = now_us
	# 녹타가 공중에 뜨면 카메라가 올려다보며(조금 위·앞으로 옮겨) 녹타와 플레이어를 함께 담음
	var air := 0.0
	if is_instance_valid(boss) and state == "play":
		air = boss.air_k()
		if air > 0.0:
			var hb := boss.global_position - player.global_position
			_cam_air_off = Vector3(hb.x * 0.25, boss.global_position.y * 0.85, hb.z * 0.25)
	_cam_air = lerpf(_cam_air, air, 1.0 - exp(-7.0 * minf(rd, 0.05)))
	# 보스 난타 중에는 카메라가 녹타(공격이 오는 쪽)를 향해 자동으로 돌아감
	if is_instance_valid(boss) and boss.in_barrage() and state == "play":
		cam_yaw = lerp_angle(cam_yaw, boss.cam_yaw_target, 1.0 - exp(-BARRAGE_CAM_RATE * minf(rd, 0.05)))
	cam_rig.rotation = Vector3(lerpf(cam_pitch, AIR_PITCH, _cam_air), cam_yaw, 0)
	# 카메라 팔: 벽에 막히면 그 거리까지 바로 줄이고(벽 너머가 보이지 않게), 막힌 게 풀리면 부드럽게 다시 늘림
	# (벽을 따라 걸을 때 카메라가 툭툭 튀지 않게). 기울기는 바꾸지 않음.
	var free := spring.get_hit_length()
	# 코드가 팔 길이를 크게 바꾸면(지도 사진 등) 바로 맞춤
	if absf(spring.spring_length - _last_len) > 1.0:
		_snap_n = 4   # 팔이 새 길이로 다시 잴 때까지 몇 프레임 바로 맞춤
	_last_len = spring.spring_length
	_snap_n -= 1
	if free < _arm or not cam_smooth or _snap_n >= 0:
		_arm = free
	else:
		_arm = lerpf(_arm, free, 1.0 - exp(-CAM_RETURN * minf(rd, 0.05)))
	cam.position = Vector3(0, 0, _arm)
	# 카메라가 머리에 2.2m보다 가까우면 캐릭터를 반투명하게, 0.7m보다 가까우면(머리 속) 감춤 — 머리가 화면을 가리지 않게
	var head_d := cam.global_position.distance_to(player.global_position + Vector3(0, 1.1, 0))
	var fade := 0.0
	if cam_fade_on and (state == "play" or state == "cleared"):
		fade = 1.0 if head_d < 0.7 else clampf((CAM_FADE_D - head_d) / 1.4, 0.0, 1.0) * 0.85
	player.set_cam_fade(fade)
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
		# 포위 원의 기준 = 카메라 앞쪽(천천히 따라감) + 좌우 서성임
		_ring_base = lerp_angle(_ring_base, cam_yaw + PI, 1.0 - exp(-1.2 * delta))
		ring_rot = _ring_base + sin(_t * 0.45) * 0.45
		if _slot_timer <= 0.0:
			_slot_timer = 0.25
			_assign_slots()
		_separate_enemies()
		_hunt_last(delta)
		if not prep_done and dungeon.door_cell.x >= 0:
			var pc := dungeon.cell_of(player.global_position)
			var dz := player.global_position.z - dungeon.center(dungeon.door_cell).z
			if pc.y < dungeon.door_cell.y and dz < -1.6 and not dungeon.is_prep_cell(pc):
				close_prep()
	if state == "play" or state == "cleared":
		var pp := player.global_position
		if is_instance_valid(chest) and not chest_opened and Vector2(pp.x - chest.global_position.x, pp.z - chest.global_position.z).length() < 1.7:
			open_chest()
	if state == "cleared":
		var pp := player.global_position
		if not _pick_pending and Vector2(pp.x - gate_pos.x, pp.z - gate_pos.z).length() < 1.4:
			next_floor()


# ───────────────────────── 공격 토큰 / 포위 자리 (게임 화면에는 보이지 않음)

## 토큰이 남아 있으면, 공격하고 싶은 적 중 화면 앞쪽에 보이는 적에게 먼저 줍니다.
func _update_tokens(delta: float) -> void:
	# 사라진(방을 새로 만들며 지워진) 적은 erase로 빼면 엔진 오류가 나서, 살아 있는 적만 새로 모음
	var keep: Array[Enemy] = []
	for i in token_holders.size():
		var e = token_holders[i]   # 타입 없는 변수로 받아야 지워진 적도 오류 없이 걸러짐
		if is_instance_valid(e) and not e.dead:
			keep.append(e)
	token_holders = keep
	_token_gap -= delta
	_melee_gap -= delta
	if token_holders.size() >= ATTACK_TOKENS or _token_gap > 0.0:
		return
	var best: Enemy = null
	var best_s := INF
	for e in enemies:
		if not is_instance_valid(e) or e.dead or e.has_token or not e.wants_token():
			continue
		if e is Goblin and (not e.engaged or _melee_gap > 0.0 or _melee_holders() >= MELEE_TOKENS):
			continue   # 근접 적은 가까이 붙은 적만, 한 번에 한 마리씩
		var s := _token_score(e)
		if s < best_s:
			best_s = s
			best = e
	if best:
		token_holders.append(best)
		best.grant_token()
		_token_gap = 0.55   # 두 공격이 겹치지 않게 간격(엇박자로 들어옴)


func _token_score(e: Enemy) -> float:
	var pp := player.global_position
	var s := e.global_position.distance_to(pp) * 0.3 - e.wait_t * 0.5
	if not dungeon.has_los(e.global_position, pp):
		s += 40.0   # 벽 너머 적은 거의 안 줌
	# 이미 공격 중인 적과 같은 방향이면 뒤로 미룸(한쪽에 몰려 때리지 않게)
	var my := e.global_position - pp
	my.y = 0.0
	for h in token_holders:
		if not is_instance_valid(h):
			continue
		var hd := h.global_position - pp
		hd.y = 0.0
		if my.length() > 0.01 and hd.length() > 0.01:
			var ang := my.angle_to(hd)
			if ang < 1.3:
				s += (1.3 - ang) * 8.0
	var p := e.aim_point()
	if not cam.is_position_in_frustum(p):
		return s + 8.0   # 화면 밖(뒤쪽) 적은 나중에, 오래 기다리면 차례가 옴
	var vp := get_viewport().get_visible_rect().size
	var sp := cam.unproject_position(p)
	return s + (sp - vp * 0.5).length() / vp.x * 4.0


func release_token(e: Enemy) -> void:
	token_holders.erase(e)
	e.has_token = false
	if e is Goblin:
		_melee_gap = MELEE_REST


func _melee_holders() -> int:
	var n := 0
	for h in token_holders:
		if is_instance_valid(h) and h is Goblin:
			n += 1
	return n


## 원거리 공격(쌍칼 고블린 검기 등)용 토큰: 남아 있으면 바로 받음. 근접 제한과는 따로.
func try_ranged_token(e: Enemy) -> bool:
	if token_holders.size() >= ATTACK_TOKENS or _token_gap > 0.0 or token_holders.has(e):
		return false
	token_holders.append(e)
	e.has_token = true
	e.wait_t = 0.0
	_token_gap = 0.55
	return true


## 토큰이 없는 근접 적마다 포위 자리를 나눠 줍니다(사방에 골고루).
## 기다리는 적 수만큼 플레이어 둘레를 고르게 나눈 자리를 만들되, 첫 자리는 항상 카메라 앞쪽이라
## 뒤쪽에도 적이 서지만 전부 뒤로 몰리지는 않습니다(4마리면 앞1·옆2·뒤1, 3마리면 앞1·뒤쪽 양옆2).
## 원의 기준 방향은 카메라 앞쪽을 천천히 따라가고, 좌우로 조금씩 흔들려 적들이 서성이며 에워쌉니다.
func _assign_slots() -> void:
	var waiters: Array[Enemy] = []
	for e in enemies:
		if is_instance_valid(e) and not e.dead and e is Goblin and not e.has_token and e.alerted:
			waiters.append(e)
	if waiters.is_empty():
		return
	var pp := player.global_position
	# 떼로 몰려오지 않게: 가까이 붙는 근접 적은 공격 중인 적 포함 ENGAGE_MAX마리까지.
	# 원래 붙어 있던 적을 우선하고(자리 덜 바뀜), 그다음 가까운 순. 공격을 마치고 쉬는 적은 뒤로 미뤄 차례를 돌림.
	var cap := maxi(ENGAGE_MAX - _melee_holders(), 0)
	waiters.sort_custom(func(a, b): return _engage_score(a, pp) < _engage_score(b, pp))
	var near: Array[Enemy] = []
	var far: Array[Enemy] = []
	for i in waiters.size():
		var e := waiters[i]
		e.engaged = i < cap
		if e.engaged:
			near.append(e)
		else:
			far.append(e)
	_place_ring(near, pp)
	_place_loiter(far, pp)


func _engage_score(e: Enemy, pp: Vector3) -> float:
	var s := e.global_position.distance_to(pp)
	if e.engaged:
		s -= 2.5
	if e.bench_t > 0.0:
		s += 50.0
	if not dungeon.has_los(e.global_position, pp):
		s += 6.0
	return s


## 나머지 근접 적: 바깥 원(LOITER_R)에 고르게 흩어져 천천히 서성이며 차례를 기다림
func _place_loiter(list: Array[Enemy], pp: Vector3) -> void:
	if list.is_empty():
		return
	list.sort_custom(func(a, b): return _ang_of(a, pp) < _ang_of(b, pp))
	var base := _ang_of(list[0], pp)
	var n := list.size()
	var taken: Array[Vector3] = []
	for i in n:
		var a0 := base + TAU * i / n
		var best_a := a0
		var best_r := LOITER_R
		var found := false
		# 좁은 방이면 반지름을 줄이기 전에 먼저 다른 방향의 먼 자리를 찾음. 서로 1.8m 이상 떨어지게.
		# 플레이어가 보이는 곳(벽 너머 옆방으로 가지 않게), 벽에서 1m 이상 떨어진 곳만.
		for tr: float in [LOITER_R, LOITER_R * 0.8, LOITER_R * 1.25, LOITER_R * 0.6]:
			for j in 13:
				var a := a0 + ceilf(j / 2.0) * 0.45 * (1.0 if j % 2 == 0 else -1.0)
				var pos := pp + Vector3(sin(a), 0, cos(a)) * tr
				if not clear_spot(pos, 1.0) or not dungeon.has_los(pp, pos):
					continue
				var clash := false
				for q in taken:
					if q.distance_to(pos) < 1.8:
						clash = true
						break
				if clash:
					continue
				best_a = a
				best_r = tr
				found = true
				break
			if found:
				break
		if not found:
			# 마땅한 자리가 없으면 지금 선 방향·거리 그대로(억지로 벽 쪽 자리로 보내지 않음)
			var cur := list[i].global_position - pp
			cur.y = 0.0
			best_a = atan2(cur.x, cur.z)
			best_r = clampf(cur.length(), OUTER_R + 1.0, LOITER_R)
		taken.append(pp + Vector3(sin(best_a), 0, cos(best_a)) * best_r)
		list[i].slot_ang = best_a - ring_rot
		list[i].slot_r = best_r


func _ang_of(e: Enemy, pp: Vector3) -> float:
	var d := e.global_position - pp
	return atan2(d.x, d.z)


## 가까이 붙은 근접 적: 플레이어 둘레 OUTER_R 원에 고르게
func _place_ring(waiters: Array[Enemy], pp: Vector3) -> void:
	if waiters.is_empty():
		return
	var n := waiters.size()
	var angs: Array[float] = []
	var radii: Array[float] = []
	var n1 := mini(n, 6)
	for ring in 2:
		var cnt := n1 if ring == 0 else n - n1
		if cnt <= 0:
			continue
		var step := TAU / cnt if cnt >= 3 else 2.5   # 2마리면 앞 + 뒤쪽 대각선
		var r := OUTER_R if ring == 0 else OUTER_R2
		for i in cnt:
			var k := (i + 1) / 2 * (1 if i % 2 == 1 else -1)   # 0, +1, -1, +2, -2 …
			var a := k * step + (0.0 if ring == 0 else step * 0.5)
			var ok := false
			# 벽에서 0.8m 이상 떨어진 자리부터(벽에 붙어 서지 않게), 없으면 방 안이기만 하면
			for strict in [true, false]:
				for tr in [[a, r], [a, r * 0.75], [a + 0.35, r], [a - 0.35, r], [a + 0.7, r * 0.85], [a - 0.7, r * 0.85]]:
					var ta: float = tr[0]
					var trr: float = tr[1]
					var pos := pp + Vector3(sin(ta + ring_rot), 0, cos(ta + ring_rot)) * trr
					var good := clear_spot(pos, 0.8) if strict else (inside_room(pos) and not hits_pillar(pos))
					if good and dungeon.has_los(pp, pos):
						angs.append(ta)
						radii.append(trr)
						ok = true
						break
				if ok:
					break
			if not ok:
				continue
	# 가까운 짝부터 묶기(지금 자리는 조금 우대해서 덜 바뀜)
	var pairs := []
	for wi in n:
		var w := waiters[wi]
		for si in angs.size():
			var sp := pp + Vector3(sin(angs[si] + ring_rot), 0, cos(angs[si] + ring_rot)) * radii[si]
			var c := w.global_position.distance_to(sp)
			if absf(angle_difference(w.slot_ang, angs[si])) < 0.2 and is_equal_approx(w.slot_r, radii[si]):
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
	for wi in n:
		if not used_w.has(wi):
			var w := waiters[wi]
			var away := w.global_position - pp
			w.slot_ang = atan2(away.x, away.z) - ring_rot
			w.slot_r = OUTER_R2 + 1.2


## 적의 포위 자리(월드 좌표). 원이 돌고 있으므로 매 프레임 다시 계산합니다.
## 원이 돌다가 자리가 벽 속·벽 바로 옆으로 들어가면 플레이어 쪽으로 당겨 씀(벽에 몸을 비비지 않게).
func slot_world(e: Enemy) -> Vector3:
	var a := e.slot_ang + ring_rot
	var pp := player.global_position
	var off := Vector3(sin(a), 0, cos(a)) * e.slot_r
	# 몸(반지름) + 0.5m 떨어진 곳 → 안 되면 살짝 옆으로 → 그래도 안 되면 안쪽으로 당김
	var clr := e.radius + 0.5
	for k: float in [1.0, 0.85, 0.7]:
		for da: float in [0.0, 0.35, -0.35]:
			var q: Vector3 = pp + off.rotated(Vector3.UP, da) * k
			if clear_spot(q, clr):
				return q
	for k: float in [0.55, 0.45]:
		var q: Vector3 = pp + off * k
		if clear_spot(q, 0.6):
			return q
	return pp + off * 0.45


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
	# 플레이어와 겹치지 않게: 보스는 무거워서 플레이어를 밀어내고, 다른 적은 스스로 비켜섭니다.
	var pp := player.global_position
	for e in enemies:
		if not is_instance_valid(e) or e.dead:
			continue
		var b := e as Boss
		if b and b.state in ["barrage", "groggy", "dying", "step"]:
			continue
		var dp := e.global_position - pp
		dp.y = 0.0
		var md := e.radius + 0.4
		if dp.length() < md and dp.length() > 0.001:
			var push := dp.normalized() * (md - dp.length())
			if b:
				player.global_position -= push
			else:
				e.global_position += push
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


## id를 slot에 끼울 수 있는지: 발동 유물 2개 · 지속 유물 2개까지(그 칸에 있던 유물·원래 자리는 빼고 셈)
func can_equip(id: String, slot: int) -> bool:
	if slot < 0 or slot >= slots_open:
		return false
	var type := Relics.type_of(id)
	var n := 0
	for i in equipped.size():
		var o: String = equipped[i]
		if o == "" or o == id or i == slot:
			continue
		if Relics.type_of(o) == type:
			n += 1
	return n < Relics.TYPE_MAX[type]


func equip(id: String, slot: int) -> void:
	if slot >= slots_open or not owned.has(id) or not can_equip(id, slot):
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
	if not has_relic("pocket_watch"):
		watch_count = 0
	hud.set_relics(equipped, slots_open)


# ───────────────────────── 흐름

func show_title() -> void:
	state = "title"
	player.input_enabled = false
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	hud.show_title(start_run)


## 쓰러진 화면에서 출발 준비(타이틀)로 돌아감
func back_to_title() -> void:
	if state != "dead":
		return
	Sfx.play("click")
	hud.hide_over()
	show_title()


func start_run() -> void:
	if state != "title" and state != "dead":
		return
	Sfx.play("click")
	hud.hide_title()
	hud.hide_over()
	# 출발 준비 화면에서 고른 시작 층·시작 유물(쓰러진 뒤 다시 도전해도 같은 설정)
	floor_n = hud.title_floor
	owned.clear()
	equipped = ["", "", "", ""]
	for i in hud.title_relics.size():
		owned.append(hud.title_relics[i])
		equipped[i] = hud.title_relics[i]
	watch_count = 0
	stats = {"parry": 0, "hurt": 0, "kills": 0, "big_hits": 0, "floors": 0, "best_chain": 0}
	hud.combo_break(false)
	player.reset_state(true)
	_enter_floor()


## 진행 중인 도전을 멈춤(일시정지 메뉴의 다시 시작 · 처음 화면): 시간·연출·보스 분위기를 되돌림
func _abort_run() -> void:
	hud.close_pause(false)
	_reset_time()
	finisher_on = false
	hud.show_finisher(false)
	set_boss_mood(false, true)
	player.input_enabled = false


## 일시정지 메뉴 → 다시 시작: 같은 출발 준비(층 · 계열 · 연습 유물)로 처음부터
func restart_run() -> void:
	if state != "play" and state != "cleared":
		return
	_abort_run()
	state = "title"   # start_run이 받아 주는 상태로
	await hud.fade(true)
	start_run()
	await hud.fade(false)


## 일시정지 메뉴 → 처음 화면으로: 조용한 방(적 없음)으로 바꾸고 시작 화면을 띄움
func quit_to_title() -> void:
	if state != "play" and state != "cleared":
		return
	_abort_run()
	state = "title"
	await hud.fade(true)
	hud.hide_over()
	build_room()
	player.reset_state(true)
	show_title()
	await hud.fade(false)


func _enter_floor() -> void:
	_reset_time()
	finisher_on = false
	hud.show_finisher(false)
	set_boss_mood(false, true)
	slots_open = Hud.slots_for(floor_n)
	_pick_pending = false
	token_holders.clear()
	_token_gap = 0.8
	build_room()
	_spawn_enemies()
	hud.minimap.build(dungeon)   # 오른쪽 위 미니맵: 이 층 모양
	player.set_gems(equipped)
	hud.set_relics(equipped, slots_open)
	state = "play"
	_intro = 1.0
	player.input_enabled = true
	if not test_mode:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	if is_boss_floor():
		_intro = 1.6
		hud.banner("%s · 보스" % floor_name(floor_n), Boss.TITLE, Boss.EYE, 2.4)
		return
	# 층 안내는 짧게(꼭 알아야 할 때만 아래 줄)
	var sub := ""
	if floor_n > 1 and SLOT_FLOORS.has(floor_n):
		sub = "유물 장착 칸이 하나 더 열렸어요  (I)"
	hud.banner(floor_name(floor_n), sub, Color.WHITE, 1.1)
	if floor_n == hud.title_floor:
		hud.show_help(9.0)   # 출발한 층에서만 조작법을 잠깐 보여 줌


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
	if chest == null:
		_spawn_chest(chest_spot())
	if player.hp < Player.MAX_HP:
		player.hp += 1
		Fx3D.pop_text(player.chest() + Vector3(0, 1.0, 0), "+1", Color("ff7a9a"), 0.8)
	hud.banner("방 정리!", "출구가 열렸어요", Color("ff9a4a"), 1.1, true)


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
	if state != "dead":
		return   # 그사이 다시 시작했으면 쓰러짐 화면을 띄우지 않음
	_reset_time()
	hud.show_over(floor_n, stats, start_run, back_to_title)


# ───────────────────────── 전투 이벤트

func on_parry(pos: Vector3, charged: bool = false, heavy: bool = false) -> void:
	stats["parry"] += 1
	parried.emit()
	# 강렬한 임팩트: 칼날 부딪히는 쨍 소리 + 섬광 + 불꽃 + 화면 번쩍임 + 시야 조임 + 멈칫 + 짧은 슬로우
	Sfx.play("clash", randf_range(0.96, 1.06), 1.0)
	Fx3D.flare(pos, Color(1.0, 0.85, 0.45), 5.5)
	Fx3D.burst(pos, Color("ffe9a0"), 70, 11.0, 0.07, 0.7)
	Fx3D.burst(pos, Color("ff6b6b"), 30, 7.0, 0.05, 0.5)
	Fx3D.ring(pos, Color("ffd27a"), 3.2)
	Fx3D.ring(pos, Color.WHITE, 2.0)
	Fx3D.ring(player.global_position + Vector3(0, 0.1, 0), Color("ffe9a0"), 3.6, true)
	if charged:
		Sfx.play("bell", 1.6, -6.0)
		Fx3D.ring(pos, Player.SPIN_COL, 4.2)
		Fx3D.burst(pos, Player.SPIN_COL, 50, 10.0, 0.07, 0.6)
	# 만화풍 '패링!' 스티커 + 연속 패링 카운터(화면 UI)
	hud.parry_pop(pos + Vector3(0, 0.6, 0), ("heavy" if heavy else "charged") if charged else "parry")
	hud.combo_add()
	# 연속 패링이면 멈칫·슬로우를 약하게. 보스 난타 중에는 슬로우 없이 짧은 멈칫만(박자가 무너지지 않게).
	var now := Time.get_ticks_usec()
	_parry_chain = _parry_chain + 1 if now - _last_parry_us < CHAIN_WINDOW_US else 0
	_last_parry_us = now
	var in_barrage := is_instance_valid(boss) and boss.in_barrage()
	hud.flash_parry(0.3 if in_barrage or _parry_chain > 0 else 0.55)
	add_shake(0.5)
	fov_kick(0.6)
	if in_barrage:
		hitstop(0.045)
	else:
		hitstop(0.08 if _parry_chain == 0 else 0.05)
		slowmo(SLOW_CHAIN[mini(_parry_chain, SLOW_CHAIN.size() - 1)])
	if has_relic("bell"):
		# 고대의 종: 주변 광역 충격파(대미지 2 + 밀쳐내기, 기절 없음)
		var r := Relics.BELL_R
		Sfx.play("bell")
		Fx3D.ring(player.global_position + Vector3(0, 0.15, 0), Relics.color_of("bell"), r, true)
		Fx3D.ring(player.global_position + Vector3(0, 0.15, 0), Color.WHITE, r * 0.7, true)
		var targets: Array[Enemy] = enemies.duplicate()
		for e in targets:
			if is_instance_valid(e) and not e.dead:
				var d := e.global_position - player.global_position
				d.y = 0.0
				if d.length() < r + e.radius:
					e.take_damage(Player.roll(Relics.BELL_DMG), d, false)
					if not e.dead and e.armor_now() == "":
						e.knock = d.normalized() * 6.0
	if charged and has_relic("pocket_watch") and watch_count < Relics.WATCH_NEED:
		watch_count += 1
		if watch_count >= Relics.WATCH_NEED:
			Sfx.play("goal", 1.4, -4.0)
			Fx3D.pop_text(player.chest() + Vector3(0, 1.4, 0), "회중시계 준비!  E", Relics.color_of("pocket_watch"), 1.0)


## 최종 단검비의 파란 단검을 막을 때마다(차징 패링 유지): 패링 불꽃·섬광·화면 번쩍임 + 묵직한 '챙' + 적당한 흔들림.
## 아주 짧은 간격으로 계속 날아오므로 멈칫·슬로우는 넣지 않음(박자 유지). 막을수록 소리가 조금씩 높아짐.
func on_rain_block(pos: Vector3, n: int, total: int) -> void:
	var k := clampf(float(n) / maxf(float(total), 1.0), 0.0, 1.0)
	Sfx.play("block", 0.95 + 0.4 * k + randf_range(-0.03, 0.03), -2.0)
	if n % 2 == 0:
		Sfx.play("clash", randf_range(1.15, 1.3) + 0.3 * k, -10.0)
	Fx3D.flare(pos, Color(1.0, 0.9, 0.6).lerp(Player.SPIN_COL, 0.35), 1.8)   # 캐릭터가 계속 가려지지 않게 작게
	Fx3D.burst(pos, Color("ffe9a0"), 18, 8.0, 0.05, 0.35)
	Fx3D.burst(pos, Player.SPIN_COL, 10, 6.0, 0.05, 0.3)
	Fx3D.ring(pos, Color("ffd27a"), 1.3)
	if n % 5 == 0:
		Fx3D.pop_text(pos + Vector3(0, 0.5, 0), "%d" % n, Player.SPIN_COL, 0.75)
	hud.flash_parry(0.13)
	shake = maxf(shake, 0.4 + 0.15 * k)   # 계속 은은하게 흔들림(어지럽지 않게 상한)
	fov_kick(0.15)


## 피날레(반구 단검)를 막아 냄: 한꺼번에 튕겨 나가는 가장 화려한 패링
func on_finale_parry(pos: Vector3) -> void:
	Sfx.play("parry_heavy", 0.8, 3.0)
	Sfx.play("perfect", 0.9, 0.0)
	Sfx.play("bell", 1.25, -2.0)
	Sfx.play("clash", 0.75, 0.0)
	Fx3D.flare(pos, Color.WHITE, 11.0)
	Fx3D.flare(pos + Vector3(0, 0.3, 0), Player.SPIN_COL, 8.0)
	Fx3D.ring(pos, Color("ffd27a"), 7.5)
	Fx3D.ring(pos, Player.SPIN_COL, 5.5)
	Fx3D.ring(pos, Color.WHITE, 3.4)
	var g := player.global_position + Vector3(0, 0.12, 0)
	Fx3D.ring(g, Color("ffe9a0"), 10.0, true)
	Fx3D.ring(g + Vector3(0, 0.02, 0), Player.SPIN_COL, 6.5, true)
	Fx3D.burst(pos, Color("ffe9a0"), 160, 16.0, 0.08, 1.0)
	Fx3D.burst(pos, Player.SPIN_COL, 110, 12.0, 0.07, 0.9)
	Fx3D.burst(pos, Color.WHITE, 60, 20.0, 0.05, 0.6, 0.0)
	hud.parry_pop(pos + Vector3(0, 2.3, 0), "finale")
	hud.combo_add()
	hud.flash_parry(0.9)
	add_shake(0.9)
	fov_kick(1.2)
	hitstop(0.16)
	slowmo(1.8)
	# 여운: 빛의 고리가 몇 번 더 퍼져 나감
	var tw := create_tween()
	for i in 3:
		tw.tween_interval(0.16)
		var col: Color = [Color("ffd27a"), Player.SPIN_COL, Color.WHITE][i]
		tw.tween_callback(func():
			Fx3D.ring(player.global_position + Vector3(0, 0.15, 0), col, 7.0 + i * 3.0, true)
			Fx3D.burst(player.chest() + Vector3(0, 1.0, 0), col, 40, 10.0, 0.06, 0.7)
			Sfx.play("glint", 1.2 + i * 0.25, -6.0))


## 피날레에 맞음
func on_finale_hit(pos: Vector3) -> void:
	Sfx.play("smash", 0.6, 2.0)
	Fx3D.burst(pos, Color("ff5a7a"), 60, 9.0, 0.07, 0.6)
	Fx3D.ring(pos, Enemy.RED, 3.0)
	add_shake(0.7)


## 회중시계 발동(E): 넓은 범위의 적들을 3초 동안 어질어질하게(아머 상태인 적은 버팀)
func use_watch() -> void:
	if not has_relic("pocket_watch") or watch_count < Relics.WATCH_NEED or player.hp <= 0:
		return
	watch_count = 0
	var col := Relics.color_of("pocket_watch")
	Sfx.play("stun")
	Sfx.play("bell", 0.7, -4.0)
	Fx3D.ring(player.global_position + Vector3(0, 0.2, 0), col, Relics.WATCH_R, true)
	Fx3D.ring(player.global_position + Vector3(0, 0.25, 0), Color.WHITE, Relics.WATCH_R * 0.6, true)
	hud.flash_parry(0.35)
	for e in enemies:
		if is_instance_valid(e) and not e.dead and e.global_position.distance_to(player.global_position) < Relics.WATCH_R:
			e.alert()
			e.stun_for(Relics.WATCH_STUN)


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
	hud.combo_break()   # 맞으면 연속 패링이 끊김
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

const SLOW_MIN := 0.58    # 슬로우가 가장 깊을 때 속도(예전 0.45에서 덜 느리게)
const SLOW_IN := 0.07     # 느려지는 데 걸리는 시간(짧게)
const SLOW_HOLD := 0.1    # 가장 느린 상태 유지
const SLOW_TOTAL := 0.8   # 전체 0.8초(예전 1초) — 나머지 동안 원래 속도로(페이드 아웃이 더 김)
## 연속 패링: 1.3초 안에 또 패링하면 슬로우를 약하고 짧게(템포가 과하게 늘어지지 않게).
## 값 = 슬로우 깊이(1 = 기본, 0 = 슬로우 없음). 첫 패링, 두 번째, 세 번째 이후.
const SLOW_CHAIN := [1.0, 0.45, 0.2]
const CHAIN_WINDOW_US := 1300000

var _hs_end := 0
var _slow_start := -1
var _slow_min := SLOW_MIN
var _slow_total := SLOW_TOTAL
var _slow_from := 1.0
var _parry_chain := 0
var _last_parry_us := -10000000
var _time_locked := false


func hitstop(dur: float) -> void:
	_hs_end = maxi(_hs_end, Time.get_ticks_usec() + int(dur * 1000000.0))


## depth: 1 = 기본 슬로우, 0 = 없음, 1보다 크면 더 깊고 길게(보스 마무리 등).
func slowmo(depth: float = 1.0) -> void:
	if depth <= 0.01:
		return
	_slow_from = slow_factor()
	_slow_min = lerpf(1.0, SLOW_MIN, depth)
	_slow_total = SLOW_TOTAL * (lerpf(0.55, 1.0, depth) if depth <= 1.0 else depth)
	_slow_start = Time.get_ticks_usec()


func slow_factor() -> float:
	if _slow_start < 0:
		return 1.0
	var t := (Time.get_ticks_usec() - _slow_start) / 1000000.0
	if t >= _slow_total:
		_slow_start = -1
		return 1.0
	if t < SLOW_IN:
		var k := t / SLOW_IN
		return lerpf(_slow_from, _slow_min, 1.0 - (1.0 - k) * (1.0 - k))
	if t < SLOW_IN + SLOW_HOLD:
		return _slow_min
	var k2 := (t - SLOW_IN - SLOW_HOLD) / (_slow_total - SLOW_IN - SLOW_HOLD)
	return lerpf(_slow_min, 1.0, k2 * k2)


func _update_time() -> void:
	if _time_locked:
		return
	var sf := slow_factor()
	var ts := sf
	if Time.get_ticks_usec() < _hs_end:
		ts = minf(ts, 0.02)
	Engine.time_scale = ts
	var deep := clampf((1.0 - sf) / (1.0 - SLOW_MIN), 0.0, 1.0)
	AudioServer.playback_speed_scale = lerpf(1.0, 0.7, deep)
	hud.set_slow(deep)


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
		var b := e as Boss
		if b and b.is_threat():
			var d3 := b.global_position.distance_to(from)
			if d3 < bd + 6.0:   # 보스는 커서 조금 멀어도 우선
				bd = d3
				best = b.global_position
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
	return dungeon != null and dungeon.is_floor(p) and p.y < wall_h


## 적이 플레이어를 보고 알아채면 외침: 걸어서 SHOUT_R 안의 동료(옆방 문가 포함)가 조금 뒤 알아채고 옴.
## 방마다 따로 찾아가 깨우는 시간이 줄어 싸움이 이어집니다(들은 적은 다시 외치지 않아 층 전체가 한꺼번에 몰려오지는 않음).
func on_enemy_alert(src: Enemy) -> void:
	if not prep_done:
		return
	for e in enemies:
		if not is_instance_valid(e) or e.dead or e.alerted or e == src or e is Boss or e.hear_t > 0.0:
			continue
		if dungeon.path_dist(e.global_position, src.global_position) <= SHOUT_R:
			e.hear_t = randf_range(0.5, 1.0)


## 남은 적이 LAST_HUNT마리 이하면, 멀리 있는 적은 플레이어를 알아채고 찾아옴(마지막 적을 찾아 헤매지 않게)
func _hunt_last(delta: float) -> void:
	_hunt_t -= delta
	if _hunt_t > 0.0 or not prep_done or is_boss_floor():
		return
	_hunt_t = 0.5
	var alive: Array[Enemy] = []
	for e in enemies:
		if is_instance_valid(e) and not e.dead:
			alive.append(e)
	if alive.size() > LAST_HUNT:
		return
	var pp := player.global_position
	for e in alive:
		# 찾아 헤매야 하는 먼 적만(걸어서 HUNT_FAR 넘게). 가까이 있는 적은 평소 시야 규칙대로(등 뒤로 몰래 다가갈 수 있게).
		if not e.alerted and dungeon.path_dist(e.global_position, pp) > HUNT_FAR:
			e.alert(0.4, false)


## 서 있기 좋은 자리: 방 안이고, 기둥이 아니고, 벽에서 min_wall 이상 떨어짐
func clear_spot(p: Vector3, min_wall: float = 0.9) -> bool:
	return inside_room(p) and not hits_pillar(p) and dungeon.wall_dist(p, 1.6) >= min_wall


## 뒤로 물러날 방향: 원하는 쪽(want)이 벽이면 45°·90°씩 틀어 트인 쪽으로. 사방이 막혔으면 0(버팀).
## 적이 플레이어에게서 물러나다가 벽·구석에 붙어 버리지 않게 합니다.
func backoff_dir(from: Vector3, want: Vector3, look: float = 1.3) -> Vector3:
	want.y = 0.0
	if want.length() < 0.01:
		return Vector3.ZERO
	want = want.normalized()
	for a in [0.0, 0.8, -0.8, 1.57, -1.57]:
		var d := want.rotated(Vector3.UP, a)
		if clear_spot(from + d * look, 0.9):
			return d
	return Vector3.ZERO


func hits_pillar(p: Vector3) -> bool:
	for pl in pillars:
		if Vector2(p.x - pl.x, p.z - pl.y).length() < pl.z:
			return true
	return false


# ───────────────────────── 상자

func _spawn_chest(at: Vector3, pop: bool = true) -> void:
	chest = Node3D.new()
	chest.position = at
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
	if pop:
		chest.scale = Vector3.ONE * 0.1
		chest.create_tween().tween_property(chest, "scale", Vector3.ONE, 0.35).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
		Fx3D.burst(chest.global_position + Vector3(0, 0.5, 0), Color("ffe9a0"), 30, 5.0, 0.08)


## 보상 상자 자리: 상자방 한가운데(상자방이 없을 때만 예전처럼 보상 방 안 넓게 트인 곳)
func reward_spot() -> Vector3:
	var D := dungeon
	if D.chest_rect.has_area():
		return D.center(D.chest_rect.get_center())
	var r := D.reward_room if D.reward_room >= 0 else D.exit_room
	var rc: Rect2i = D.rooms[r]["rect"]
	var mid := D.center(rc.get_center())
	var best := Vector3.INF
	var bd := INF
	for c in D.room_cells(r):
		var p := D.center(c)
		if D.openness(c, 1) < 9 or hits_pillar(p):
			continue
		var d := p.distance_to(mid)
		if d < bd:
			bd = d
			best = p
	return best if best != Vector3.INF else chest_spot()


## 스테이지-층 표기: 1층 → "1-1", 6층 → "1-6"(보스), 7층 → "2-1"
static func stage_of(f: int) -> int:
	return (f - 1) / FLOORS_PER_STAGE + 1


static func sub_of(f: int) -> int:
	return (f - 1) % FLOORS_PER_STAGE + 1


static func floor_name(f: int) -> String:
	return "%d-%d" % [stage_of(f), sub_of(f)]


## 장착 칸이 열리는 층들: "1-1 · 1-3 · 1-5 · 2-1"
static func slot_floor_names() -> String:
	var parts := PackedStringArray()
	for f: int in SLOT_FLOORS:
		parts.append(floor_name(f))
	return " · ".join(parts)


## 깊이: 보스 전 싸우는 층이 9개이던 때의 층 수로 바꾼 값(1-1 → 1, 1-2 → 3, 1-3 → 5, 1-4 → 7, 1-5 → 9, 2-1 → 13).
## 싸우는 층이 9개 → 5개로 줄어, 층마다 늘어나는 양(체력·수·방)을 두 배로 맞추는 데 씀. 1-1은 예전 1층, 1-5는 예전 9층(보스 바로 앞) 그대로.
static func depth_of(f: int) -> int:
	return 2 * f - 1


## 방 개수(준비방·상자방 빼고): 1-1 2개, 1-2 3개, 1-3 4개, 1-4 5개, 1-5부터 6개
func rooms_for_floor(f: int) -> int:
	return clampi(2 + (depth_of(f) - 1) / 2, 2, 6)


## 층마다 몬스터 수: 방마다 3마리쯤(1-1 6 → 1-2 9 → 1-3 12 → 1-4 15 → 1-5 18, 2-1부터 최대 22)
func enemies_for_floor(f: int) -> int:
	return mini(5 + int(depth_of(f) * 1.5), 22)


## c 둘레 r칸 안에 복도·준비방 문이 있는지(복도 입구를 막지 않게)
func _near_corridor(c: Vector2i, r: int) -> bool:
	for dy in range(-r, r + 1):
		for dx in range(-r, r + 1):
			var n := c + Vector2i(dx, dy)
			if dungeon.is_corridor(n) or n == dungeon.door_cell or n == dungeon.spawn_cell:
				return true
	return false


## 상자 자리: 북쪽 문 바로 앞, 문 길을 막지 않게 옆으로 2m(벽·기둥이면 반대쪽 → 문 바로 앞)
func chest_spot() -> Vector3:
	for c in [Vector3(2.1, 0, 1.6), Vector3(-2.1, 0, 1.6), Vector3(0, 0, 2.4), Vector3(0, 0, 1.2)]:
		var p: Vector3 = gate_pos + c
		if inside_room(p) and inside_room(p + Vector3(0.6, 0, 0)) and inside_room(p - Vector3(0.6, 0, 0)) and not hits_pillar(p):
			return p
	return gate_pos + Vector3(0, 0, 1.4)


## 스테이지의 1·3·5층 상자 = 유물 카드 고르기, 2·4층과 보스 층(6층) 상자 = 회복 물약
func chest_has_relic() -> bool:
	return RELIC_SUBFLOORS.has(sub_of(floor_n))


## 유물 카드 3장: 아직 없는 유물 중 무작위. 모자라면 체력 회복(1~2) 카드로 채움.
func deal_cards() -> Array:
	var pool: Array[String] = []
	for id in Relics.ORDER:
		if not owned.has(id):
			pool.append(id)
	pool.shuffle()
	var cards := []
	for id in pool.slice(0, PICK_CARDS):
		cards.append({"kind": "relic", "id": id})
	while cards.size() < PICK_CARDS:
		cards.append({"kind": "heal", "amount": randi_range(1, 2)})
	return cards


func open_chest() -> void:
	chest_opened = true
	chest_lid.create_tween().tween_property(chest_lid, "rotation:x", -1.9, 0.3).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	var top := chest.global_position + Vector3(0, 1.0, 0)
	if chest_has_relic():
		# 뚜껑이 열리고 빛이 새어 나온 뒤 카드 3장을 보여 줌(고르는 동안 게임은 멈춤)
		Sfx.play("glint", 0.9, -2.0)
		Fx3D.flare(top, Color("ffe9a0"), 3.0)
		Fx3D.burst(top, Color("ffe9a0"), 30, 4.0, 0.07, 0.6)
		var cards := deal_cards()
		_pick_pending = true
		get_tree().create_timer(0.45, false).timeout.connect(func():
			if state == "play" or state == "cleared":
				hud.open_pick(cards, take_card)
			else:
				_pick_pending = false)
		return
	_heal_potion(top)


func _heal_potion(top: Vector3) -> void:
	player.hp = mini(player.hp + 2, Player.MAX_HP)
	Sfx.play("heal")
	Fx3D.burst(top, Color("ff7a9a"), 24, 4.0, 0.08)
	Fx3D.pop_text(player.chest() + Vector3(0, 1.2, 0), "+2", Color("ff7a9a"), 1.0)
	hud.banner("회복 물약!", "하트 +2", Color("ff7a9a"), 0.9)


## 고른 카드 적용: 유물이면 보석이 날아와 빈 칸에 끼워지고(없으면 보관함), 회복이면 하트를 채움
func take_card(c: Dictionary) -> void:
	_pick_pending = false
	var top := player.chest() + Vector3(0, 1.4, 0)
	if is_instance_valid(chest):
		top = chest.global_position + Vector3(0, 1.0, 0)
	if c["kind"] == "heal":
		var amt: int = c["amount"]
		var before := player.hp
		player.hp = mini(player.hp + amt, Player.MAX_HP)
		Sfx.play("heal")
		Fx3D.burst(player.chest(), Color("ff7a9a"), 30, 4.0, 0.08)
		Fx3D.pop_text(player.chest() + Vector3(0, 1.2, 0), "+%d" % (player.hp - before), Color("ff7a9a"), 1.0)
		hud.banner("체력 회복", "하트 +%d" % (player.hp - before), Color("ff7a9a"), 1.0)
		return
	var id: String = c["id"]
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
	if slot >= 0 and can_equip(id, slot):
		equip(id, slot)
		sub = Relics.LIST[id]["desc"]
	else:
		_relics_changed()
		sub = "보관함에 넣었어요  (I 인벤토리)"
	hud.banner("%s 유물 · %s" % [Relics.TYPE_NAME[Relics.type_of(id)], Relics.name_of(id)], sub, col, 2.2, true)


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
	token_holders.clear()   # 방을 새로 만들면 공격 토큰도 비움(처음 화면으로 · 테스트가 방을 바꿀 때)
	torches.clear()
	pillars.clear()
	chest = null
	boss = null
	world = Node3D.new()
	add_child(world)
	var rng := RandomNumberGenerator.new()
	rng.seed = floor_n * 7919 + randi() % 100000
	dungeon = Dungeon.new()
	dungeon.generate(rng, "arena" if is_boss_floor() else "", rooms_for_floor(floor_n))
	wall_h = ARENA_H if is_boss_floor() else ROOM_H
	prep_done = false
	var D := dungeon
	room_w = D.gw * Dungeon.C
	room_d = D.gh * Dungeon.C
	var floor_tex := _stone_tex(128, 128, false, floor_n)
	var wall_tex := _stone_tex(128, 128, true, floor_n + 99)
	var floor_mat := _tex_mat(floor_tex, Vector2(0.25, 0.25))
	floor_mat.uv1_triplanar = true
	floor_mat.uv1_world_triplanar = true
	floor_mat.uv1_scale = Vector3(0.25, 0.25, 0.25)   # 4m마다 반복(가로·세로 같게)
	var wall_mat := _tex_mat(wall_tex, Vector2(0.25, 0.5))
	wall_mat.uv1_triplanar = true
	wall_mat.uv1_world_triplanar = true
	wall_mat.uv1_scale = Vector3(0.25, 0.5, 0.25)

	# 바닥(가로줄로 묶어서) + 벽 돌덩이(바닥이 아닌 칸 전부, 가로줄로 묶어서)
	_static_box(Vector3(room_w + 4.0, 1.0, room_d + 4.0), Vector3(0, -0.5, 0))
	for y in D.gh:
		var x := 0
		while x < D.gw:
			var v := D.is_floor_cell(x, y)
			var s := x
			while x < D.gw and D.is_floor_cell(x, y) == v:
				x += 1
			var len_m := (x - s) * Dungeon.C
			var cx := D.origin.x + s * Dungeon.C + len_m * 0.5
			var cz := D.origin.y + (y + 0.5) * Dungeon.C
			if v:
				var fl := MeshInstance3D.new()
				var pm := PlaneMesh.new()
				pm.size = Vector2(len_m, Dungeon.C)
				fl.mesh = pm
				fl.material_override = floor_mat
				fl.position = Vector3(cx, 0, cz)
				world.add_child(fl)
			else:
				var size := Vector3(len_m, WALL_H, Dungeon.C)
				var mi := MeshInstance3D.new()
				mi.mesh = Toon.box(size)
				mi.material_override = wall_mat
				mi.position = Vector3(cx, WALL_H * 0.5, cz)
				world.add_child(mi)
				# 윗부분은 천장까지(달빛 그림자가 방을 덮지 않게 그림자 없음)
				var up := MeshInstance3D.new()
				up.mesh = Toon.box(Vector3(len_m, wall_h - WALL_H, Dungeon.C))
				up.material_override = wall_mat
				up.position = Vector3(cx, (WALL_H + wall_h) * 0.5, cz)
				up.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
				world.add_child(up)
				_static_box(Vector3(len_m, wall_h, Dungeon.C), Vector3(cx, wall_h * 0.5, cz))

	# 출구(북쪽 벽면)와 시작 위치(남쪽)
	var gc := D.center(D.gate_cell)
	var face_z := gc.z - Dungeon.C * 0.5
	_build_gate(Vector3(gc.x, 0, face_z))
	gate_pos = Vector3(gc.x, 0, face_z + 0.9)
	var sc := D.center(D.start_cell)        # 플레이어 시작(준비방)
	var entry := D.center(D.spawn_cell)     # 방 쪽 입구(준비방 문 바로 앞)
	_build_prep(D, floor_mat)
	_build_ceiling(D, wall_tex, rng)

	# 횃불: 벽에 붙은 바닥 칸의 벽면에, 서로 7m 이상 떨어지게
	var wall_spots := []   # [바닥 칸, 벽 방향]
	for c in D.floor_cells():
		for d in [Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1)]:
			if not D.is_floor_cell(c.x + d.x, c.y + d.y):
				wall_spots.append([c, d])
	_shuffle(wall_spots, rng)
	var placed: Array[Vector3] = []
	# 준비방 양옆 벽에 횃불 한 쌍
	for sx in [-1, 1]:
		var wc := Vector2i(D.start_cell.x, D.start_cell.y)
		wc.x = D.prep_rect.position.x if sx < 0 else D.prep_rect.end.x - 1
		var tp := D.center(wc) + Vector3(sx, 0, 0) * (Dungeon.C * 0.5 - 0.15)
		placed.append(tp)
		_torch(Vector3(tp.x, 2.3, tp.z), Vector3(-sx, 0, 0))
	for ws in wall_spots:
		if placed.size() >= 6 + 3 * D.rooms.size():
			break
		var c: Vector2i = ws[0]
		var d: Vector2i = ws[1]
		var out := Vector3(d.x, 0, d.y)
		var p := D.center(c) + out * (Dungeon.C * 0.5 - 0.15)
		if p.distance_to(gate_pos) < 3.0 or p.distance_to(entry) < 2.0:
			continue
		var ok := true
		for q in placed:
			if q.distance_to(p) < 7.0:
				ok = false
				break
		if ok:
			placed.append(p)
			_torch(Vector3(p.x, 2.3, p.z), -out)

	# 기둥: 넓은 방(가로·세로 10칸 이상인 큰 홀·팔각 방)에 대칭으로 2개 또는 4개.
	# 기둥 칸은 길찾기·시야에서 벽(적·봇이 기둥에 걸려 멈추지 않게, 기둥 너머는 안 보임). 길이 끊기면 그 기둥은 뺌.
	if not is_boss_floor():
		for rm in D.rooms:
			var rc: Rect2i = rm["rect"]
			if not (rm["shape"] in ["hall", "octagon"]) or mini(rc.size.x, rc.size.y) < 10:
				continue
			var qx := maxi(2, rc.size.x / 4)
			var qy := maxi(2, rc.size.y / 4)
			var xa := rc.position.x + qx
			var xb := rc.end.x - 1 - qx
			var ya := rc.position.y + qy
			var yb := rc.end.y - 1 - qy
			var spots: Array[Vector2i] = []
			if rng.randf() < 0.55:
				spots = [Vector2i(xa, ya), Vector2i(xb, ya), Vector2i(xa, yb), Vector2i(xb, yb)]
			elif rc.size.x >= rc.size.y:
				spots = [Vector2i(xa, rc.get_center().y), Vector2i(xb, rc.get_center().y)]
			else:
				spots = [Vector2i(rc.get_center().x, ya), Vector2i(rc.get_center().x, yb)]
			for c in spots:
				var p := D.center(c)
				if D.openness(c, 1) < 9 or p.distance_to(gate_pos) < 5.0 or p.distance_to(entry) < 6.0 or _near_corridor(c, 2):
					continue
				var under_light := false
				for q in chandeliers:
					if Vector2(q.x - p.x, q.z - p.z).length() < 2.5:
						under_light = true
				if under_light:
					continue
				if D.try_block(c):
					_pillar(Vector2(p.x, p.z))

	# 통·상자: 방마다 벽에 붙은 칸에 1~3개. 그 칸은 길찾기에서 막아 둠(봇·적이 통에 걸려 멈추지 않게).
	for rm in D.rooms:
		var spots := []
		for c in D.room_cells(rm["id"]):
			for d in [Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1)]:
				if not D.is_floor_cell(c.x + d.x, c.y + d.y):
					spots.append([c, d])
		_shuffle(spots, rng)
		var want := clampi(D.room_cells(rm["id"]).size() / 40, 1, 3)
		var deco := 0
		for ws in spots:
			if deco >= want:
				break
			var c: Vector2i = ws[0]
			var d: Vector2i = ws[1]
			var p := D.center(c) + Vector3(d.x, 0, d.y) * (Dungeon.C * 0.5 - 0.6)
			if not D.is_floor_cell(c.x, c.y) or D.openness(c, 1) < 6 or _near_corridor(c, 1) or D.center(c).distance_to(gate_pos) < 4.0 or D.center(c).distance_to(entry) < 4.0:
				continue
			if not D.try_block(c):
				continue
			deco += 1
			if rng.randf() < 0.5:
				Toon.add(world, Toon.cyl(0.38, 0.38, 0.9, 16), Color("9a6a44"), Vector3(p.x, 0.45, p.z))
				Toon.add(world, Toon.torus(0.36, 0.42), Color("5a5a6a"), Vector3(p.x, 0.65, p.z), false)
				_static_box(Vector3(0.76, 1.0, 0.76), Vector3(p.x, 0.5, p.z))
			else:
				var bx := Toon.add(world, Toon.box(Vector3(0.8, 0.8, 0.8)), Color("b8854f"), Vector3(p.x, 0.4, p.z))
				bx.rotation.y = rng.randf_range(-0.4, 0.4)
				_static_box(Vector3(0.8, 0.8, 0.8), Vector3(p.x, 0.4, p.z))
	# 뼈다귀 장식
	var fcs := D.floor_cells()
	for i in 10:
		var c: Vector2i = fcs[rng.randi() % fcs.size()]
		var p := D.center(c) + Vector3(rng.randf_range(-0.8, 0.8), 0.05, rng.randf_range(-0.8, 0.8))
		var bone := Toon.add(world, Toon.cyl(0.04, 0.04, 0.5, 6), Color("efe6d6"), p, false)
		bone.rotation = Vector3(PI / 2, rng.randf() * TAU, 0)

	# 보상 상자: 처음부터 상자방(적이 생기지 않는 작은 방, 긴 복도 하나로 이어짐) 가운데에 놓여 있고, 다가가면 열림.
	# 보스 층은 예전처럼 정리 뒤 출구 앞에.
	if not is_boss_floor():
		_spawn_chest(reward_spot(), false)
		if D.chest_rect.has_area():
			_build_chest_room(D)

	player.global_position = sc + Vector3(0, 0.05, 0)
	start_pos = player.global_position
	player.velocity = Vector3.ZERO
	cam_yaw = 0.0
	cam_pitch = -0.62
	cam_rig.position = player.global_position + Vector3(0, 1.1, 0)


func _shuffle(arr: Array, rng: RandomNumberGenerator) -> void:
	for i in range(arr.size() - 1, 0, -1):
		var j := rng.randi_range(0, i)
		var tmp = arr[i]
		arr[i] = arr[j]
		arr[j] = tmp


## 가장 넓게 트인 바닥 위치(테스트·상자 위치용)
func open_spot(near: Vector3, dist_w: float = 0.35) -> Vector3:
	var best := dungeon.spawn_cell
	var best_s := -INF
	for c in dungeon.floor_cells():
		var p := dungeon.center(c)
		if hits_pillar(p):
			continue
		var s := dungeon.openness(c, 2) * 1.0 - p.distance_to(near) * dist_w
		if s > best_s:
			best_s = s
			best = c
	return dungeon.center(best)


## 출구: 북쪽 벽면(face) 앞에 붙여 세움. 방을 정리하면 창살이 내려가고 포털이 빛남.
func _build_gate(face: Vector3) -> void:
	var g := Node3D.new()
	g.position = face + Vector3(0, 0, 0.55)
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
	gate_col = _static_box(Vector3(3.0, 3.0, 0.3), face + Vector3(0, 1.5, 0.3))


## 상자방 꾸미기: 상자는 복도 쪽을 보게, 양옆 벽에 횃불 한 쌍, 금테 깔개, 따뜻한 빛
func _build_chest_room(D: Dungeon) -> void:
	var d := D.chest_dir
	chest.rotation.y = atan2(float(d.x), float(d.y))   # 상자 앞면(자물쇠)이 복도(들어오는 쪽)를 봄
	var cc := D.chest_rect.get_center()
	var across := Vector2i(absi(d.y), absi(d.x))
	var half := Dungeon.CHEST_W / 2
	for sgn in [-1, 1]:
		var wc: Vector2i = cc + across * (half * sgn)
		var out := Vector3(across.x * sgn, 0, across.y * sgn)
		var tp := D.center(wc) + out * (Dungeon.C * 0.5 - 0.15)
		_torch(Vector3(tp.x, 2.3, tp.z), -out)
	var mid := D.center(cc)
	var rug := MeshInstance3D.new()
	var pm := PlaneMesh.new()
	pm.size = Vector2(4.2, 4.2)
	rug.mesh = pm
	rug.material_override = Toon.mat(Color("3d2a6a"), false)
	rug.position = mid + Vector3(0, 0.02, 0)
	world.add_child(rug)
	var trim := MeshInstance3D.new()
	var pm2 := PlaneMesh.new()
	pm2.size = Vector2(4.6, 4.6)
	trim.mesh = pm2
	trim.material_override = Toon.mat(Color("c99a3a"), false)
	trim.position = rug.position - Vector3(0, 0.01, 0)
	world.add_child(trim)
	var glow := OmniLight3D.new()
	glow.light_color = Color("ffd27a")
	glow.light_energy = 1.4
	glow.omni_range = 7.0
	glow.position = mid + Vector3(0, 2.6, 0)
	world.add_child(glow)


func _torch(p: Vector3, inward: Vector3) -> void:
	var tn := Node3D.new()
	tn.position = p
	world.add_child(tn)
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
	var h := wall_h
	# 기둥 몸통의 위·아래 끝은 받침 상자 속에 묻혀 있어서 면이 겹쳐 깜빡이지 않음
	var shaft := Toon.add(world, Toon.cyl(0.5, 0.55, h - 0.5, 16), Color("6a5f82"), pos + Vector3(0, h * 0.5, 0))
	shaft.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON
	Toon.add(world, Toon.box(Vector3(1.4, 0.4, 1.4)), Color("564c6e"), pos + Vector3(0, 0.2, 0))
	Toon.add(world, Toon.box(Vector3(1.2, 0.18, 1.2)), Color("5e5478"), pos + Vector3(0, 0.49, 0))
	var cap := Toon.add(world, Toon.box(Vector3(1.5, 0.5, 1.5)), Color("564c6e"), pos + Vector3(0, h - 0.25, 0))
	cap.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var band := Toon.add(world, Toon.torus(0.5, 0.64), Color("4a4060"), pos + Vector3(0, WALL_H, 0), false)
	band.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var sb := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var cy := CylinderShape3D.new()
	cy.radius = 0.6
	cy.height = h
	cs.shape = cy
	sb.add_child(cs)
	sb.position = pos + Vector3(0, h * 0.5, 0)
	world.add_child(sb)
	pillars.append(Vector3(c.x, c.y, 0.65))


## 준비방: 문 위 상인방(문 높이 3m), 올려 둔 창살(나가면 내려와 닫힘), 남쪽 벽의 나무문, 바닥 깔개
func _build_prep(D: Dungeon, floor_mat: Material) -> void:
	if D.door_cell.x < 0:
		return
	var dc := D.center(D.door_cell)
	var lintel := Toon.add(world, Toon.box(Vector3(Dungeon.C, wall_h - 3.0, Dungeon.C)), Color("3e3650"), Vector3(dc.x, 3.0 + (wall_h - 3.0) * 0.5, dc.z), false)
	lintel.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	for sx in [-1.0, 1.0]:
		Toon.add(world, Toon.box(Vector3(0.3, 3.0, 0.5)), Color("4a4060"), Vector3(dc.x + sx * 0.85, 1.5, dc.z))
	prep_bars = Node3D.new()
	prep_bars.position = Vector3(dc.x, 3.0, dc.z)   # 상인방 안에 숨겨 둠
	world.add_child(prep_bars)
	for i in 5:
		Toon.add(prep_bars, Toon.cyl(0.07, 0.07, 2.9, 8), Color("6e6a80"), Vector3(-0.64 + i * 0.32, 1.45, 0))
	Toon.add(prep_bars, Toon.box(Vector3(1.7, 0.14, 0.14)), Color("6e6a80"), Vector3(0, 2.3, 0))
	Toon.add(prep_bars, Toon.box(Vector3(1.7, 0.14, 0.14)), Color("6e6a80"), Vector3(0, 0.6, 0))
	prep_col = _static_box(Vector3(Dungeon.C, 3.0, 0.4), Vector3(dc.x, 1.5, dc.z))
	prep_col.disabled = true
	# 창살은 플레이어만 막고(레이어 2) 카메라 팔은 통과 → 문 앞에서 카메라가 창살에 눌려 확 당겨지지 않음
	(prep_col.get_parent() as StaticBody3D).collision_layer = 2
	player.collision_mask = 1 | 2
	# 남쪽 벽의 나무문(내려온 길)
	var r := D.prep_rect
	var south_z := D.origin.y + r.end.y * Dungeon.C
	var sdoor := Toon.add(world, Toon.box(Vector3(2.2, 2.8, 0.2)), Color("6b4a35"), Vector3(dc.x, 1.4, south_z - 0.1))
	sdoor.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	Toon.add(world, Toon.box(Vector3(2.5, 0.25, 0.3)), Color("3e3650"), Vector3(dc.x, 2.9, south_z - 0.12))
	# 깔개
	var rug := MeshInstance3D.new()
	var pm := PlaneMesh.new()
	pm.size = Vector2(3.2, 5.0)
	rug.mesh = pm
	rug.material_override = Toon.mat(Color("7a2f3f"), false)
	rug.position = D.center(D.start_cell) + Vector3(0, 0.02, 0)
	world.add_child(rug)
	var trim := MeshInstance3D.new()
	var pm2 := PlaneMesh.new()
	pm2.size = Vector2(3.5, 5.3)
	trim.mesh = pm2
	trim.material_override = Toon.mat(Color("c99a3a"), false)
	trim.position = rug.position - Vector3(0, 0.01, 0)
	world.add_child(trim)


## 준비방에서 방으로 나감: 뒤의 창살이 쾅 내려와 닫히고, 이때부터 적이 플레이어를 볼 수 있음
func close_prep() -> void:
	if prep_done:
		return
	prep_done = true
	dungeon.close_door()
	if prep_col:
		prep_col.disabled = false
	if prep_bars:
		var tw := prep_bars.create_tween()
		tw.tween_property(prep_bars, "position:y", 0.0, 0.22).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
		tw.tween_callback(func():
			Sfx.play("smash", 0.8)
			add_shake(0.25)
			Fx3D.burst(prep_bars.global_position + Vector3(0, 0.1, 0), Color("8a7fa0"), 18, 3.5, 0.08, 0.5))
	Sfx.play("door", 1.3, -2.0)


## 천장: 판(그림자 없음) + 나무 들보 + 샹들리에(촛불 조명) + 벽 쪽에 늘어진 쇠사슬.
## 모두 카메라 높이(약 5.5m)보다 위라 시야를 가리지 않음.
func _build_ceiling(D: Dungeon, wall_tex: Texture2D, rng: RandomNumberGenerator) -> void:
	ceiling_root = Node3D.new()
	world.add_child(ceiling_root)
	var ch := wall_h
	var slab := MeshInstance3D.new()
	slab.mesh = Toon.box(Vector3(room_w + 4.0, 0.6, room_d + 4.0))
	var cm := _tex_mat(wall_tex, Vector2(1, 1))
	cm.uv1_triplanar = true
	cm.uv1_world_triplanar = true
	cm.uv1_scale = Vector3(0.25, 0.25, 0.25)
	cm.albedo_color = Color("8a80a0")
	slab.material_override = cm
	slab.position = Vector3(0, ch + 0.3, 0)
	slab.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	ceiling_root.add_child(slab)
	# 들보: 6m마다 가로로
	var z := D.origin.y + 3.0
	while z < D.origin.y + room_d - 1.0:
		var bm := Toon.add(ceiling_root, Toon.box(Vector3(room_w, 0.5, 0.45)), Color("3d2c24"), Vector3(0, ch - 0.25, z), false)
		bm.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		z += 6.0
	# 샹들리에: 방마다 가운데 위에 하나(넓은 방은 긴 쪽으로 둘) + 준비방에 하나
	chandeliers.clear()
	for rm in D.rooms:
		var rc: Rect2i = rm["rect"]
		var mids: Array[Vector2] = [Vector2(rc.get_center())]
		if rc.get_area() >= 110:
			var off := Vector2(rc.size.x / 4.0, 0) if rc.size.x >= rc.size.y else Vector2(0, rc.size.y / 4.0)
			mids = [Vector2(rc.get_center()) - off, Vector2(rc.get_center()) + off]
		for m in mids:
			# 그 자리에서 가장 가까운 트인 칸(회랑 방은 가운데가 벽이라 둘레 쪽으로)
			var best := Vector2i(-1, -1)
			var bd := INF
			for c in D.room_cells(rm["id"]):
				if D.openness(c, 1) < 9:
					continue
				var d := Vector2(c).distance_to(m)
				if d < bd:
					bd = d
					best = c
			if best.x < 0:
				continue
			var p := D.center(best)
			if p.distance_to(gate_pos) < 4.0:
				continue
			chandeliers.append(p)
			_chandelier(p, ch, 1.9)
	if D.door_cell.x >= 0:
		_chandelier(D.center(D.start_cell), ch, 1.5)
	# 벽 쪽 쇠사슬
	var walls := []
	for c in D.floor_cells():
		for d in [Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1)]:
			if not D.is_floor_cell(c.x + d.x, c.y + d.y):
				walls.append(D.center(c) + Vector3(d.x, 0, d.y) * 0.6)
	_shuffle(walls, rng)
	for i in mini(8, walls.size()):
		var p: Vector3 = walls[i]
		var l := rng.randf_range(0.8, 1.8)
		var chn := Toon.add(ceiling_root, Toon.cyl(0.035, 0.035, l, 6), Color("4a4656"), Vector3(p.x, ch - l * 0.5, p.z), false)
		chn.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		var hook := Toon.add(ceiling_root, Toon.torus(0.08, 0.13), Color("4a4656"), Vector3(p.x, ch - l - 0.08, p.z), false)
		hook.rotation.x = PI / 2
		hook.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF


func _chandelier(p: Vector3, ch: float, drop: float) -> void:
	var n := Node3D.new()
	n.position = Vector3(p.x, ch - drop, p.z)
	ceiling_root.add_child(n)
	var parts: Array[MeshInstance3D] = []
	parts.append(Toon.add(n, Toon.cyl(0.03, 0.03, drop, 6), Color("3a3644"), Vector3(0, drop * 0.5, 0), false))
	parts.append(Toon.add(n, Toon.torus(0.72, 0.84), Color("4a4050"), Vector3.ZERO, false))
	parts.append(Toon.add(n, Toon.sphere(0.14, 10), Color("4a4050"), Vector3(0, -0.12, 0), false))
	for i in 4:
		var sp := Toon.add(n, Toon.box(Vector3(1.56, 0.04, 0.04)), Color("3a3644"), Vector3.ZERO, false)
		sp.rotation.y = i * PI / 4.0
		parts.append(sp)
	for i in 6:
		var a := TAU * i / 6.0
		var cp := Vector3(cos(a), 0, sin(a)) * 0.78
		parts.append(Toon.add(n, Toon.cyl(0.05, 0.05, 0.22, 8), Color("f2e6c8"), cp + Vector3(0, 0.13, 0), false))
		var fl := Toon.add(n, Toon.sphere(0.06, 8), Color("ffcf6a"), cp + Vector3(0, 0.3, 0), false, 4.0)
		fl.scale = Vector3(1, 1.6, 1)
		parts.append(fl)
	for m in parts:
		m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var l := OmniLight3D.new()
	l.light_color = Color("ffb35a")
	l.light_energy = 1.3
	l.omni_range = 9.0
	l.position = Vector3(0, -0.3, 0)
	n.add_child(l)


func _spawn_enemies() -> void:
	if is_boss_floor():
		_spawn_boss()
		return
	var n := enemies_for_floor(floor_n)
	var n_arch := clampi(int(round(n * 0.25)), 1, 5)   # 원거리 적(해골 궁수)은 약 25%, 최대 5마리
	# 쌍칼 고블린: 1-3부터 근접 고블린 일부가 바뀜(1-3 1마리, 1-4 2마리, 1-5 3마리, 2-1부터 4마리)
	var n_twin := 0 if floor_n < TWIN_FLOOR else clampi((depth_of(floor_n) - 3) / 2, 1, 4)
	# 방마다 나눠 배치: 넓은 방일수록 많이. 시작 방은 조금 적게(첫 싸움은 바로 시작되지만 문 앞이 붐비지 않게).
	# 궁수는 넓은 방부터 한 마리씩(좁은 방에서는 물러날 자리가 없음).
	var D := dungeon
	var nr := D.rooms.size()
	var weight: Array[float] = []
	var count: Array[int] = []
	for r in nr:
		weight.append(float(D.room_cells(r).size()) * (0.6 if r == D.start_room and nr > 1 else 1.0))
		count.append(0)
	var by_size := range(nr)
	by_size.sort_custom(func(a, b): return weight[a] > weight[b])
	var room_plan: Array[int] = []
	for i in n:
		var r := -1
		if i < n_arch:
			r = by_size[i % nr]
		else:
			var bs := INF
			for k in nr:
				var s := (count[k] + 1) / maxf(weight[k], 1.0)
				if s < bs:
					bs = s
					r = k
		count[r] += 1
		room_plan.append(r)
	var used: Array[Vector3] = []
	for i in n:
		var e: Enemy
		if i < n_arch:
			var a := Archer.new()
			e = a
		elif i < n_arch + n_twin:
			e = TwinGoblin.new()
		else:
			var g := Goblin.new()
			e = g
		# 준비방에서 시작하므로 플레이어 근처 제한 없음(준비방 문 앞 칸만 비움). 자리가 모자라면 서로 간격만 조금 줄임
		var cands := D.room_cells(room_plan[i])
		cands.shuffle()
		var pos := D.center(cands[0])
		var found := false
		for pass_i in 2:
			for c in cands:
				var p := D.center(c) + Vector3(randf_range(-0.4, 0.4), 0, randf_range(-0.4, 0.4))
				if (c - D.spawn_cell).length() < 2.5 or hits_pillar(p) or D.openness(c) < (8 if pass_i == 0 else 6):
					continue
				var ok := true
				for o in used:
					if o.distance_to(p) < (4.0 if pass_i == 0 else 2.6):
						ok = false
						break
				if ok:
					pos = p
					found = true
					break
			if found:
				break
		used.append(pos)
		world.add_child(e)
		e.global_position = pos
		e.call("setup_floor", floor_n)
		enemies.append(e)
		e.vis.scale = Vector3.ONE * 0.1
		e.vis.create_tween().tween_property(e.vis, "scale", Vector3.ONE, 0.4).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)


# ───────────────────────── 보스

func is_boss_floor() -> bool:
	return floor_n % BOSS_EVERY == 0


## 보스는 투기장 가운데, 플레이어(남쪽 입구)와 먼 쪽에 혼자 섭니다(1대1 결투).
func _spawn_boss() -> void:
	var b := Boss.new()
	var entry := dungeon.center(dungeon.spawn_cell)
	var pos := Vector3.ZERO
	var best := -1.0
	for c in dungeon.floor_cells():
		var p := dungeon.center(c)
		if dungeon.openness(c, 2) < 25:
			continue
		var d := p.distance_to(entry)
		var score := d - absf(p.x) * 0.8   # 가운데 줄에 가깝게
		if d < 15.0 and score > best:
			best = score
			pos = p
	world.add_child(b)
	b.global_position = pos
	b.setup_floor(floor_n)
	enemies.append(b)
	boss = b


## 보스 투기장(첫 방)의 가운데
func arena_center() -> Vector3:
	var rc: Rect2i = dungeon.rooms[0]["rect"]
	var cx := dungeon.origin.x + (rc.position.x + rc.size.x * 0.5) * Dungeon.C
	var cz := dungeon.origin.y + (rc.position.y + rc.size.y * 0.5) * Dungeon.C
	return Vector3(cx, 0.0, cz)


## from에서 dir 방향으로 벽·기둥에 닿기까지의 거리(최대 maxd). 레이저·검기 길이에 씀.
func ray_len(from: Vector3, dir: Vector3, maxd: float) -> float:
	var d := dir.normalized()
	var step := 0.2
	var t := step
	while t < maxd:
		var p := from + d * t
		if not inside_room(p) or hits_pillar(p) or p.y < 0.0:
			return maxf(t - step, 0.1)
		t += step
	return maxd


## 보스 난타 분위기: 방이 어두워지고 카메라가 조금 멀어져 사방이 보이게.
func set_boss_mood(on: bool, instant: bool = false) -> void:
	var amb := 0.2 if on else 0.55
	var arm := 8.6 if on else 6.8
	var fog := Color("2a1240") if on else Color("1c1530")
	if instant:
		env.ambient_light_energy = amb
		env.fog_light_color = fog
		spring.spring_length = arm
		return
	var tw := create_tween().set_parallel()
	tw.set_ignore_time_scale(true)
	tw.tween_property(env, "ambient_light_energy", amb, 0.6)
	tw.tween_property(env, "fog_light_color", fog, 0.6)
	tw.tween_property(spring, "spring_length", arm, 0.8).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)


## 최종 공격 시작: 쓰러진 보스에게 좌클릭을 빠르게 연타하면 게이지가 차고, 가득 차면 마무리 일격.
func finisher_start() -> void:
	finisher_on = true
	fin_gauge = 0.0
	fin_left = FIN_TIME
	player.finisher = true
	player.parry_only = false
	hud.show_finisher(true)
	hud.banner("최후의 일격!", "좌클릭을 빠르게 연타하세요!", Player.EMP_COL, 1.2, true)


func finisher_click() -> void:
	if not finisher_on or not is_instance_valid(boss):
		return
	fin_gauge = minf(fin_gauge + FIN_PER_CLICK, 1.0)
	player.finisher_swing(boss.aim_point())
	boss.finisher_hit(fin_gauge)
	if fin_gauge >= 1.0:
		_finisher_end(true)


func _update_finisher(rd: float) -> void:
	if not finisher_on:
		return
	if state != "play" or not is_instance_valid(boss):
		_finisher_end(false)
		return
	fin_left -= rd
	fin_gauge = maxf(fin_gauge - FIN_DECAY * rd, 0.0)
	hud.set_finisher(fin_gauge, fin_left / FIN_TIME)
	if fin_left <= 0.0:
		_finisher_end(false)


func _finisher_end(ok: bool) -> void:
	finisher_on = false
	player.finisher = false
	hud.show_finisher(false)
	if not is_instance_valid(boss) or state != "play":
		return
	if ok:
		boss.final_blow()
	else:
		boss.get_up()


## 테스트용: 바로 원하는 층으로.
func debug_goto_floor(n: int) -> void:
	floor_n = n
	player.reset_state(false)
	_enter_floor()
