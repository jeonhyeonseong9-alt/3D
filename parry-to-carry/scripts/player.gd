class_name Player
extends CharacterBody3D
## 검을 든 소녀 모험가.
##
## 조작: 좌클릭 평타 · 우클릭 패링 · Space 회피
## 패링: 누르면 시전 시간(PARRY_STARTUP) 뒤 PARRY_ACTIVE 동안 판정.
##       빨간 빛 공격(검 베기, 빨간 화살)만 패링됩니다. 성공하면 다음 평타가 강화됩니다.
## 회피: 스태미나 2칸. 한 번에 1칸을 쓰고, 1칸은 1초에 다시 찹니다. 회피 중에는 무적.

const SPEED := 5.4
## 대검 휘두르기(끊김 없이 한 호흡으로 이어지는 큰 궤적)
const ATK_ANIM := 0.5        # 한 번 휘두르는 전체 시간(관성으로 멈추는 동작 포함)
const ATK_WIND := 0.11       # 예비 동작: 어깨 뒤로 검을 끌어올림
const ATK_SWEEP_END := 0.3   # 크게 휘두르기가 끝나는 시점
const ATK_HIT_T := 0.2       # 칼날이 정면을 지나며 맞는 순간
const ATK_CHAIN := 0.32      # 이때부터 다음 베기로 반대 방향 이어 휘두르기 가능
const WIND_SWORD := Vector3(-0.3, 0.0, -1.05)
const SWEEP_SWORD := Vector3(-PI / 2 + 0.12, 0.0, -PI / 2)
const PARRY_STARTUP := 0.12
const PARRY_ACTIVE := 0.3    # 패링 판정 시간(검은 심장을 끼우면 절반)
## 패링 입력: 우클릭을 CHARGE_T초 미만으로 눌렀다 떼면 → 떼는 순간 일반 패링.
## CHARGE_T초 이상 누르고 있으면 자세를 유지한 채 기를 모으고(차징),
## 손을 떼는 순간부터 CHARGE_WIN초 동안 들어오는 공격을 차징 패링으로 받아냄 → 다음 평타가 회전베기.
const CHARGE_T := 0.6
const HOLD_POSE_T := 0.15   # 이만큼 누르고 있으면 기 모으는 자세·효과가 보이기 시작
const CHARGE_WIN := 0.3
const SPIN_R := 3.0
## 대미지 범위(최소, 최대) — 칠 때마다 이 안에서 랜덤(README 대미지 표와 같게 유지)
const DMG_NORMAL := Vector2i(8, 12)
const DMG_BIG := Vector2i(17, 23)
const DMG_SPIN := Vector2i(28, 36)   # 강화 평타와 차이가 나게 +7
const BH_BONUS := 10   # 검은 심장: 강화 평타·회전베기 +10
const SPIN_COL := Color("7af0ff")
const PARRY_RECOVER := 0.35
const PARRY_BUFFER := 0.35   # 패링 선입력: 이 시간 안에 미리 누른 우클릭은 가능해지는 순간 나감
const DODGE_SPEED := 13.5
const DODGE_TIME := 0.3
const ACCEL := 34.0          # 낮을수록 출발·정지가 묵직함
const PARRY_RECOIL := 4.5    # 패링 성공 시 플레이어가 뒤로 밀리는 세기
const STAMINA_MAX := 2.0
const STAMINA_REGEN := 1.0
const MAX_HP := 5

const SKIN := Color("ffe1cc")
const HAIR := Color("f2789f")
const DRESS := Color("5b7cff")
const BLADE := Color("dfe8ff")
const EMP_COL := Color("ffcf4a")

var hp := MAX_HP
var input_enabled := false
var bot_move := Vector2.ZERO
var stamina := STAMINA_MAX
var atk_cd := 0.0
var atk_hit_t := -1.0   # 양수면 이번 휘두르기의 타격이 아직 남음
var atk_t := -1.0       # 휘두르기 진행 시간(-1 = 안 휘두름)
var atk_dir := 1.0      # 1 = 오른쪽→왼쪽, -1 = 반대로 되돌려 벰
var atk_buffer := 0.0   # 미리 누른 공격 입력(이어 베기)
var _atk_t0 := 0.0
var _atk_y0 := 0.0
var _atk_q0 := Quaternion.IDENTITY
var _atk_snd := false
var atk_big := false
var parry_on := false
var parry_t := 9.0
var parry_hit := false
var parry_cd := 0.0
var parry_buffer := 0.0
## 차징 패링 상태
var bot_hold := false      # 테스트 봇이 우클릭을 누르고 있는지
var charge_t := -1.0       # 우클릭을 누르고 있는 시간(-1 = 안 누름)
var charged := false       # 기를 다 모음(손을 떼면 차징 판정)
var cwin_t := 0.0          # 차징 패링 판정 남은 시간
var spin_ready := false    # 다음 평타가 회전베기
var atk_spin := false
var last_parry_charged := false
var _charge_fx := 0.0
## 수정 파편 방어막
var shield_up := false
var shield_t := 0.0
var shield_mesh: MeshInstance3D
var charge_ring: MeshInstance3D
var dodge_t := 0.0
var dodge_dir := Vector3.ZERO
var invuln := 0.0
var empowered := false
var target_yaw := 0.0
## 공격·패링 때 적 쪽으로 몸을 돌린 뒤, 이 시간이 지나면 다시 카메라 방향으로 돌아갑니다.
var face_t := 0.0
## 외부에서 밀려나는 힘(패링 반동, 피격, 공격 발 디딤). 서서히 줄어듭니다.
var push := Vector3.ZERO
## 맞고 비틀거리는 시간(조작 불가)
var stagger_t := 0.0
var dodge_rec := 0.0
var _last_push := Vector3.ZERO
var _death_tw: Tween
var walk_phase := 0.0
var squash := 0.0
var _time := 0.0
## 보스 난타 중: 패링만 할 수 있음(이동·평타·회피 막힘)
var parry_only := false
## 포효 반동으로 날아가는 중(-1 = 아님)
const BLOWN_RECOVER := 0.3
var blown_t := -1.0
var _blown_from := Vector3.ZERO
var _blown_to := Vector3.ZERO
var _blown_dur := 0.5
var _blown_h := 0.5
var _blown_dust := 0.0
## 보스 최종 공격 중: 좌클릭 연타만(누를 때마다 보스를 벰)
var finisher := false
var _fin_dir := 1.0

var vis: Node3D
var swing: Node3D
var sword: Node3D
var blade_mat: StandardMaterial3D
var gem_nodes: Array[MeshInstance3D] = []
var leg_l: Node3D
var leg_r: Node3D
var tail_l: Node3D
var tail_r: Node3D
var cape: Node3D
var light: OmniLight3D
var _pose_tw: Tween

const REST_SWING := Vector3(0, -0.25, 0)
const REST_SWORD := Vector3(-0.55, 0.0, -0.35)
const PARRY_SWING := Vector3(0, 0.35, 0)
const PARRY_SWORD := Vector3(-0.7, 0.0, 0.36)


func _ready() -> void:
	collision_layer = 2
	collision_mask = 1
	var col := CollisionShape3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = 0.35
	cap.height = 1.4
	col.shape = cap
	col.position.y = 0.7
	add_child(col)

	vis = Node3D.new()
	add_child(vis)
	_build_body()
	_build_sword()
	light = OmniLight3D.new()
	light.light_color = Color("ffd9b0")
	light.light_energy = 1.1
	light.omni_range = 6.0
	light.position = Vector3(0, 2.4, 0.6)
	add_child(light)
	# 수정 파편 방어막(반투명 구) + 차징 패링 기 모으기 고리
	shield_mesh = MeshInstance3D.new()
	shield_mesh.mesh = Toon.sphere(0.85, 24)
	var shm := Toon.unshaded(Color(0.55, 1.0, 0.9, 0.16), true)
	shm.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	shield_mesh.material_override = shm
	shield_mesh.position.y = 0.75
	shield_mesh.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	shield_mesh.visible = false
	add_child(shield_mesh)
	charge_ring = MeshInstance3D.new()
	charge_ring.mesh = Toon.torus(0.9, 1.05)
	var crm := Toon.unshaded(Color(SPIN_COL.r, SPIN_COL.g, SPIN_COL.b, 0.0), true)
	crm.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	charge_ring.material_override = crm
	charge_ring.position.y = 0.06
	charge_ring.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	charge_ring.visible = false
	add_child(charge_ring)


func _build_body() -> void:
	# 다리와 신발
	for sx in [-1.0, 1.0]:
		var leg := Node3D.new()
		leg.position = Vector3(0.11 * sx, 0.42, 0)
		vis.add_child(leg)
		var c := CapsuleMesh.new()
		c.radius = 0.075
		c.height = 0.4
		Toon.add(leg, c, Color("fff5f7"), Vector3(0, -0.2, 0))
		var boot := Toon.add(leg, Toon.sphere(0.1, 14), Color("8a5a3c"), Vector3(0, -0.36, -0.03))
		boot.scale = Vector3(1.0, 0.75, 1.35)
		if sx < 0.0:
			leg_l = leg
		else:
			leg_r = leg
	# 원피스, 허리띠, 옷깃
	Toon.add(vis, Toon.cyl(0.19, 0.36, 0.52, 20), DRESS, Vector3(0, 0.6, 0))
	Toon.add(vis, Toon.cyl(0.2, 0.21, 0.06, 20), Color("8a5a3c"), Vector3(0, 0.68, 0), false)
	var collar := Toon.add(vis, Toon.torus(0.08, 0.17), Color.WHITE, Vector3(0, 0.86, 0))
	collar.scale = Vector3(1.0, 0.6, 1.0)
	# 망토
	cape = Node3D.new()
	cape.position = Vector3(0, 0.86, 0.14)
	vis.add_child(cape)
	var cp := Toon.add(cape, Toon.box(Vector3(0.46, 0.56, 0.035)), Color("d23c5a"), Vector3(0, -0.28, 0.06))
	cp.rotation.x = 0.18
	# 팔(왼쪽)
	var arm := CapsuleMesh.new()
	arm.radius = 0.06
	arm.height = 0.32
	var al := Toon.add(vis, arm, SKIN, Vector3(-0.27, 0.68, 0))
	al.rotation.z = -0.35
	# 머리
	var head := Node3D.new()
	head.position = Vector3(0, 1.12, 0)
	vis.add_child(head)
	Toon.add(head, Toon.sphere(0.36, 28), SKIN)
	var hair := Toon.add(head, Toon.sphere(0.39, 28), HAIR, Vector3(0, 0.06, 0.09))
	hair.scale = Vector3(1.02, 1.0, 1.0)
	for i in 4:
		var bx := -0.19 + i * 0.125
		var bang := Toon.add(head, Toon.sphere(0.11, 14), HAIR, Vector3(bx, 0.19 - absf(bx) * 0.25, -0.27 + absf(bx) * 0.18), false)
		bang.scale = Vector3(1.0, 0.85, 0.6)
	for sx in [-1.0, 1.0]:
		# 눈, 볼
		var e := Toon.add(head, Toon.sphere(0.065, 14), Color("3a2a5a"), Vector3(0.13 * sx, -0.02, -0.335), false)
		e.scale = Vector3(0.85, 1.35, 0.5)
		Toon.add(head, Toon.sphere(0.024, 8), Color.WHITE, Vector3(0.13 * sx + 0.022, 0.03, -0.365), false)
		var ch := Toon.add(head, Toon.sphere(0.05, 10), Color("ff9aaa"), Vector3(0.21 * sx, -0.1, -0.3), false)
		ch.scale = Vector3(1.3, 0.6, 0.5)
		# 양갈래 머리와 리본
		var tail := Node3D.new()
		tail.position = Vector3(0.36 * sx, 0.12, 0.1)
		head.add_child(tail)
		var tm := Toon.add(tail, Toon.sphere(0.15, 16), HAIR, Vector3(0.04 * sx, -0.2, 0.02))
		tm.scale = Vector3(0.8, 1.5, 0.8)
		var rb := Toon.add(tail, Toon.sphere(0.07, 10), Color("ffd84a"), Vector3(0, 0.02, 0))
		rb.scale = Vector3(0.7, 1.0, 1.6)
		if sx < 0.0:
			tail_l = tail
		else:
			tail_r = tail
	# 뒤통수 큰 리본
	var bow := Node3D.new()
	bow.position = Vector3(0, 0.36, 0.3)
	bow.rotation.x = -0.6
	head.add_child(bow)
	for sx in [-1.0, 1.0]:
		var wing := Toon.add(bow, Toon.sphere(0.13, 14), Color("e8344f"), Vector3(0.13 * sx, 0, 0))
		wing.scale = Vector3(1.3, 0.85, 0.45)
		wing.rotation.z = 0.35 * sx
		var tail := Toon.add(bow, Toon.box(Vector3(0.07, 0.24, 0.03)), Color("e8344f"), Vector3(0.06 * sx, -0.17, 0.01))
		tail.rotation.z = 0.3 * sx
	Toon.add(bow, Toon.sphere(0.06, 10), Color("ffd84a"), Vector3(0, 0, 0.03))
	var mouth := Toon.add(head, Toon.sphere(0.03, 8), Color("c2456a"), Vector3(0, -0.13, -0.345), false)
	mouth.scale = Vector3(1.4, 0.6, 0.5)


func _build_sword() -> void:
	swing = Node3D.new()
	swing.position = Vector3(0, 0.7, 0)
	swing.rotation = REST_SWING
	vis.add_child(swing)
	sword = Node3D.new()
	sword.position = Vector3(0.32, -0.02, -0.08)
	sword.rotation = REST_SWORD
	swing.add_child(sword)
	Toon.add(sword, Toon.sphere(0.065, 12), SKIN)
	Toon.add(sword, Toon.cyl(0.028, 0.028, 0.2, 10), Color("8a5a3c"), Vector3(0, 0.02, 0))
	Toon.add(sword, Toon.sphere(0.045, 10), Color("ffcf3a"), Vector3(0, -0.1, 0))
	Toon.add(sword, Toon.box(Vector3(0.38, 0.06, 0.08)), Color("ffcf3a"), Vector3(0, 0.13, 0))
	var bl := MeshInstance3D.new()
	bl.mesh = Toon.box(Vector3(0.11, 0.95, 0.03))   # 넓고 긴 대검 날
	blade_mat = Toon.mat(BLADE, true, 0.0, 0.02)
	blade_mat.emission_enabled = true
	blade_mat.emission = EMP_COL
	blade_mat.emission_energy_multiplier = 0.0
	bl.material_override = blade_mat
	bl.position = Vector3(0, 0.63, 0)
	sword.add_child(bl)
	var tip := MeshInstance3D.new()
	tip.mesh = Toon.cyl(0.0, 0.078, 0.15, 4)
	tip.material_override = blade_mat
	tip.position = Vector3(0, 1.175, 0)
	tip.rotation.y = PI / 4
	tip.scale = Vector3(1.0, 1.0, 0.35)
	sword.add_child(tip)
	# 손잡이 위 보석 자리(장착 유물 4칸)
	for i in 4:
		var g := Toon.gem(Color.WHITE, 0.03)
		g.position = Vector3(-0.135 + i * 0.09, 0.13, -0.045)
		g.rotation.x = PI / 2
		g.visible = false
		sword.add_child(g)
		gem_nodes.append(g)


func set_gems(equipped: Array) -> void:
	for i in 4:
		var id: String = equipped[i] if i < equipped.size() else ""
		gem_nodes[i].visible = id != ""
		if id != "":
			gem_nodes[i].material_override = Toon.mat(Relics.color_of(id), true, 1.2, 0.015)


func chest() -> Vector3:
	return global_position + Vector3(0, 0.8, 0)


func forward() -> Vector3:
	return Vector3(-sin(vis.rotation.y), 0, -cos(vis.rotation.y))


func parry_startup() -> float:
	return PARRY_STARTUP


## 패링 판정 시간(검은 심장 = 절반)
func parry_window() -> float:
	return PARRY_ACTIVE * (0.5 if GameMain.I.has_relic("black_heart") else 1.0)


func charge_window() -> float:
	return CHARGE_WIN * (0.5 if GameMain.I.has_relic("black_heart") else 1.0)


func parry_active() -> bool:
	return parry_on and parry_t >= parry_startup() and parry_t < parry_startup() + parry_window()


## 차징 패링 판정 중(손을 뗀 직후)
func charged_active() -> bool:
	return cwin_t > 0.0


## 기를 다 모은 채 우클릭을 계속 누르고 있음(최종 단검비의 파란 단검을 계속 막아 냄)
func charge_held() -> bool:
	return charge_t >= 0.0 and charged and stagger_t <= 0.0


## 최종 단검비의 파란 단검 하나를 막아 냄: 그쪽으로 칼을 휘둘러 튕김(기는 그대로 유지)
func block_blue(from: Vector3) -> void:
	_face(from)
	squash = 0.08
	blade_mat.emission_energy_multiplier = 6.0


## 범위 안에서 랜덤 대미지 한 번 굴리기
static func roll(r: Vector2i) -> int:
	return randi_range(r.x, r.y)


static func range_txt(r: Vector2i) -> String:
	return "%d~%d" % [r.x, r.y]


func _bh() -> Vector2i:
	var b := BH_BONUS if GameMain.I.has_relic("black_heart") else 0
	return Vector2i(b, b)


func dmg_normal_range() -> Vector2i:
	return DMG_NORMAL


func dmg_big_range() -> Vector2i:
	return DMG_BIG + _bh()


func dmg_spin_range() -> Vector2i:
	return DMG_SPIN + _bh()


func dmg_normal() -> int:
	return roll(dmg_normal_range())


func dmg_big() -> int:
	return roll(dmg_big_range())


func dmg_spin() -> int:
	return roll(dmg_spin_range())


func iframes() -> bool:
	return dodge_t > 0.0 or invuln > 0.0


## 카메라가 머리에 바짝 붙으면(벽에 등을 댔을 때) 캐릭터를 반투명하게 해서 화면을 가리지 않게 함. k: 0(불투명)~1
var _fade := 0.0
var _fade_meshes: Array[GeometryInstance3D] = []


func set_cam_fade(k: float) -> void:
	if absf(k - _fade) < 0.02 and not (k == 0.0 and _fade != 0.0):
		return
	_fade = k
	if _fade_meshes.is_empty():
		for n in vis.find_children("*", "GeometryInstance3D", true, false):
			_fade_meshes.append(n as GeometryInstance3D)
	for m in _fade_meshes:
		if is_instance_valid(m):
			m.transparency = k
	if k == 0.0:
		_fade_meshes.clear()   # 다음에 다시 모음(검에 박은 보석 등 새로 붙은 부분까지)


func reset_state(full: bool) -> void:
	if full:
		hp = MAX_HP
	stamina = STAMINA_MAX
	atk_cd = 0.0
	_cancel_attack()
	parry_on = false
	parry_cd = 0.0
	parry_buffer = 0.0
	_end_charge()
	cwin_t = 0.0
	spin_ready = false
	bot_hold = false
	dodge_t = 0.0
	invuln = 0.0
	velocity = Vector3.ZERO
	bot_move = Vector2.ZERO
	target_yaw = 0.0
	face_t = 0.0
	push = Vector3.ZERO
	_last_push = Vector3.ZERO
	parry_only = false
	finisher = false
	stagger_t = 0.0
	dodge_rec = 0.0
	blown_t = -1.0
	# 쓰러짐 연출(눕기)을 되돌립니다. 이게 빠져서 다시 시작할 때 누운 채로 움직이던 버그가 있었음.
	if _death_tw:
		_death_tw.kill()
		_death_tw = null
	vis.rotation = Vector3.ZERO
	vis.position = Vector3.ZERO
	vis.scale = Vector3.ONE
	squash = 0.0
	vis.visible = true
	set_empowered(false)
	_pose(REST_SWING, REST_SWORD, 0.01)


func set_empowered(on: bool) -> void:
	empowered = on
	if not on:
		spin_ready = false
	blade_mat.emission = SPIN_COL if spin_ready else EMP_COL
	blade_mat.emission_energy_multiplier = 2.6 if on else 0.0


func _process(delta: float) -> void:
	_time += delta
	if empowered:
		blade_mat.emission_energy_multiplier = 2.2 + sin(_time * 14.0) * 0.8
	vis.visible = invuln <= 0.0 or fmod(invuln, 0.14) > 0.06


func _physics_process(delta: float) -> void:
	var G := GameMain.I
	stamina = minf(stamina + delta / STAMINA_REGEN, STAMINA_MAX)
	atk_cd = maxf(atk_cd - delta, 0.0)
	parry_cd = maxf(parry_cd - delta, 0.0)
	invuln = maxf(invuln - delta, 0.0)
	stagger_t = maxf(stagger_t - delta, 0.0)
	dodge_rec = maxf(dodge_rec - delta, 0.0)
	push = push.move_toward(Vector3.ZERO, 22.0 * delta)
	if parry_on:
		parry_t += delta
		if parry_t >= parry_startup() + parry_window():
			parry_on = false
			if charge_t < 0.0:
				if not parry_hit:
					parry_cd = PARRY_RECOVER
				_pose(REST_SWING, REST_SWORD, 0.16)
	_update_charge(delta)
	_update_shield(delta)
	if atk_t >= 0.0:
		atk_t += delta
		_attack_anim()
		if atk_hit_t > 0.0 and atk_t >= ATK_HIT_T:
			atk_hit_t = -1.0
			if atk_spin:
				_do_spin()
			else:
				_do_hit(atk_big)
		if atk_t >= ATK_ANIM:
			atk_t = -1.0
			_pose(REST_SWING, REST_SWORD, 0.28)
	elif hp > 0:
		vis.rotation.x = lerpf(vis.rotation.x, 0.0, 1.0 - exp(-12.0 * delta))
		vis.rotation.z = lerpf(vis.rotation.z, 0.0, 1.0 - exp(-12.0 * delta))
	if parry_buffer > 0.0:
		parry_buffer -= delta
		if input_enabled and stagger_t <= 0.0 and not parry_on and parry_cd <= 0.0 and dodge_t <= 0.0:
			press_parry()
	if atk_buffer > 0.0:
		atk_buffer -= delta
		if input_enabled and stagger_t <= 0.0 and not parry_on and (atk_t < 0.0 or atk_t >= ATK_CHAIN) and dodge_t <= DODGE_TIME * 0.5:
			atk_buffer = 0.0
			press_attack()

	if blown_t >= 0.0:
		_update_blown(delta)   # 포효에 밀려 날아가는 중(조작 불가)
		return

	var inp := Vector2.ZERO
	if input_enabled and stagger_t <= 0.0:
		inp = Input.get_vector("move_left", "move_right", "move_forward", "move_back")
	var yaw := G.cam_yaw
	var fwd := Vector3(-sin(yaw), 0, -cos(yaw))
	var right := Vector3(cos(yaw), 0, -sin(yaw))
	var dir := right * inp.x - fwd * inp.y
	if input_enabled and bot_move != Vector2.ZERO:
		dir = (dir + Vector3(bot_move.x, 0, bot_move.y)).limit_length(1.0)
	if parry_only or finisher:
		dir = Vector3.ZERO   # 난타·최종 공격 중에는 제자리
	if input_enabled and stagger_t <= 0.0:
		if Input.is_action_just_pressed("attack"):
			press_attack()
		if Input.is_action_just_pressed("parry"):
			hold_parry()   # 떼는 순간 일반 패링 / 오래 누르면 차징
		if Input.is_action_just_pressed("dodge"):
			press_dodge(dir)

	var hv := Vector3(velocity.x, 0, velocity.z) - _last_push
	if dodge_t > 0.0:
		dodge_t -= delta
		# 구르기: 처음엔 빠르고 끝으로 갈수록 느려짐
		hv = dodge_dir * DODGE_SPEED * (0.45 + 0.55 * dodge_t / DODGE_TIME)
		if dodge_t <= 0.0:
			dodge_rec = 0.05
	else:
		var mult := 1.0
		if parry_on:
			mult = 0.25
		elif charge_t >= HOLD_POSE_T or cwin_t > 0.0:
			mult = 0.35   # 차징 자세: 천천히만 움직임
		elif atk_t >= 0.0:
			mult = 0.5   # 휘두르는 동안에도 관성으로 흘러가듯 이동
		elif dodge_rec > 0.0:
			mult = 0.35
		hv = hv.move_toward(dir * SPEED * mult, ACCEL * delta)
	_last_push = push
	velocity.x = hv.x + push.x
	velocity.z = hv.z + push.z
	velocity.y = -0.5 if is_on_floor() else velocity.y - 28.0 * delta
	move_and_slide()

	# 화면 고정: 평소에는 몸이 카메라가 보는 방향을 따라 돕니다(이동은 옆걸음·뒷걸음).
	face_t = maxf(face_t - delta, 0.0)
	if input_enabled and face_t <= 0.0 and not parry_on and charge_t < 0.0 and cwin_t <= 0.0:
		target_yaw = G.cam_yaw
	vis.rotation.y = lerp_angle(vis.rotation.y, target_yaw, 1.0 - exp(-20.0 * delta))

	# 걷기 모션
	var spd := Vector2(velocity.x, velocity.z).length()
	var k := clampf(spd / SPEED, 0.0, 1.0)
	walk_phase += delta * (5.0 + spd * 1.8)
	vis.position.y = absf(sin(walk_phase)) * 0.06 * k
	leg_l.rotation.x = sin(walk_phase) * 0.7 * k
	leg_r.rotation.x = -sin(walk_phase) * 0.7 * k
	tail_l.rotation.x = 0.15 * k + sin(walk_phase * 0.5) * 0.15 * k
	tail_r.rotation.x = 0.15 * k - sin(walk_phase * 0.5) * 0.15 * k
	cape.rotation.x = 0.35 * k + sin(walk_phase) * 0.06
	squash = lerpf(squash, 0.0, 1.0 - exp(-10.0 * delta))
	vis.scale = Vector3(1.0 + squash, 1.0 - squash, 1.0 + squash)


func _face(p) -> void:
	if p == null:
		return
	var d: Vector3 = p - global_position
	if Vector2(d.x, d.z).length() < 0.01:
		return
	target_yaw = atan2(-d.x, -d.z)
	vis.rotation.y = target_yaw
	face_t = 0.4


func press_attack() -> void:
	if finisher:
		GameMain.I.finisher_click()
		return
	if parry_only or parry_on or stagger_t > 0.0 or charge_t >= 0.0 or cwin_t > 0.0:
		return
	var fast := false
	if dodge_t > 0.0:
		# 구르기 후반이면 바로 끊고 베기(회피 후 공격 딜레이 감소). 초반이면 입력을 기억해 둠.
		if dodge_t > DODGE_TIME * 0.5:
			atk_buffer = 0.35
			return
		dodge_t = 0.0
		dodge_rec = 0.0
		fast = true
	elif dodge_rec > 0.0:
		fast = true
	if atk_t >= 0.0 and atk_t < ATK_CHAIN:
		atk_buffer = 0.35   # 휘두르는 중에 누르면 이어 베기로 예약
		return
	var G := GameMain.I
	# 이어 베기면 반대 방향으로 되돌려 벱니다.
	atk_dir = -atk_dir if atk_t >= 0.0 else 1.0
	# 카메라가 보는 쪽(앞 75° 안)의 가까운 적에게만 살짝 조준을 맞춰 줍니다. 없으면 카메라 방향으로 벱니다.
	var cam_fwd := Vector3(-sin(G.cam_yaw), 0, -cos(G.cam_yaw))
	var best: Enemy = null
	var best_d := 3.4
	for e in G.enemies:
		if not is_instance_valid(e) or e.dead:
			continue
		var to := e.global_position - global_position
		to.y = 0.0
		var d := to.length()
		if d < best_d and (d < 0.8 or cam_fwd.dot(to / d) > cos(deg_to_rad(75.0))):
			best_d = d
			best = e
	if best:
		_face(best.global_position)
	elif input_enabled:
		target_yaw = G.cam_yaw
		vis.rotation.y = target_yaw
	atk_spin = spin_ready
	atk_big = empowered and not atk_spin
	if empowered:
		set_empowered(false)
	if _pose_tw:
		_pose_tw.kill()
	# 회피 직후에는 예비 동작을 대부분 건너뛰고 바로 휘두름
	_atk_t0 = ATK_WIND * 0.75 if fast else 0.0
	atk_t = _atk_t0
	atk_cd = ATK_CHAIN - _atk_t0
	atk_hit_t = 1.0
	atk_buffer = 0.0
	_atk_y0 = swing.rotation.y
	_atk_q0 = sword.quaternion
	_atk_snd = false
	Sfx.play("swoosh", 0.7, -8.0)


func _cancel_attack() -> void:
	atk_hit_t = -1.0
	atk_t = -1.0
	atk_buffer = 0.0


## 대검 궤적: 예비 동작(끌어올림) → 큰 원을 그리며 휘두르기(가운데가 가장 빠름) → 관성으로 조금 더 돌다 멈춤.
## 몸도 휘두르는 쪽으로 실립니다.
func _attack_anim() -> void:
	var back := -1.35 if atk_dir > 0.0 else 2.95
	var end := 2.6 if atk_dir > 0.0 else -1.25
	var q_wind := Quaternion(Basis.from_euler(WIND_SWORD))
	var q_sweep := Quaternion(Basis.from_euler(SWEEP_SWORD))
	var yaw: float
	if atk_t < ATK_WIND:
		var k := clampf((atk_t - _atk_t0) / maxf(ATK_WIND - _atk_t0, 0.001), 0.0, 1.0)
		var e := sin(k * PI * 0.5)
		yaw = lerpf(_atk_y0, back, e)
		sword.quaternion = _atk_q0.slerp(q_wind, e)
	elif atk_t < ATK_SWEEP_END:
		if not _atk_snd:
			_atk_snd = true
			Sfx.play("slash_big" if atk_big or atk_spin else "slash", randf_range(0.8, 0.92))
		var k := (atk_t - ATK_WIND) / (ATK_SWEEP_END - ATK_WIND)
		yaw = lerpf(back, end, k * k * (3.0 - 2.0 * k))
		if atk_spin:
			yaw = back - TAU * atk_dir * (k * k * (3.0 - 2.0 * k))   # 회전베기: 한 바퀴 빙 돎
		sword.quaternion = q_wind.slerp(q_sweep, minf(k * 1.8, 1.0))
	else:
		var k := (atk_t - ATK_SWEEP_END) / (ATK_ANIM - ATK_SWEEP_END)
		yaw = lerpf(end, end + 0.3 * atk_dir, 1.0 - (1.0 - k) * (1.0 - k))
		sword.quaternion = q_sweep
	swing.rotation = Vector3(0, yaw, 0)
	var body_k := sin(PI * clampf(atk_t / ATK_ANIM, 0.0, 1.0))
	vis.rotation.x = -0.14 * body_k
	vis.rotation.z = 0.1 * body_k * atk_dir


func _do_hit(big: bool) -> void:
	var G := GameMain.I
	var fwd := forward()
	var reach := 3.1 if big else 2.5
	push += fwd * (3.2 if big else 2.2)   # 몸을 실어 한 발 내디딤
	var hit := false
	for e in G.enemies:
		if not is_instance_valid(e) or e.dead:
			continue
		var to := e.global_position - global_position
		to.y = 0.0
		var d := to.length()
		if d > reach + e.radius:
			continue
		if d > 0.6 and fwd.dot(to / d) < (-0.1 if big else 0.2):
			continue
		e.take_damage(dmg_big() if big else dmg_normal(), fwd, big)   # 적마다 따로 굴림
		hit = true
	var col := EMP_COL if big else Color("cfe3ff")
	Fx3D.slash_arc(global_position + Vector3(0, 0.75, 0), vis.rotation.y, col, reach, big, atk_dir)
	if hit:
		G.on_player_hit_enemy(big)


## pre = 이미 버튼을 누르고 있던 시간: 시전(칼을 드는 동작)은 누른 순간부터 시작된 것으로 침
## → 짧게 눌렀다 떼도 예전처럼 '누른 순간 + 0.12초'에 판정이 열림
func press_parry(pre: float = 0.0) -> void:
	if finisher:
		return
	# 선입력: 지금 패링할 수 없으면(판정·후딜레이·구르기·비틀거림 중) 잠깐 기억했다가 가능해지는 순간 자동으로 나감
	if parry_on and parry_hit:
		pass   # 패링 성공 직후에는 바로 다시 패링 가능(연속 공격 대응)
	elif parry_on or parry_cd > 0.0 or dodge_t > 0.0 or stagger_t > 0.0:
		parry_buffer = PARRY_BUFFER
		return
	parry_buffer = 0.0
	parry_on = true
	parry_hit = false
	parry_t = minf(pre, parry_startup())
	cwin_t = 0.0
	_cancel_attack()
	_face(GameMain.I.nearest_threat(chest(), 8.0))
	_pose(PARRY_SWING, PARRY_SWORD, maxf(parry_startup(), 0.04))
	Sfx.play("swoosh", randf_range(0.9, 1.15), -4.0)


## 우클릭을 누름: 바로 패링하지 않고 얼마나 누르는지 봄.
## CHARGE_T초 전에 떼면 그 순간 일반 패링, 그 이상 누르고 있으면 차징(→ 떼면 차징 패링).
## 일반 패링과 차징 패링이 겹치지 않음.
func hold_parry() -> void:
	if finisher:
		return
	if parry_only:
		press_parry()   # 난타 중엔 차징이 없으니 누르는 순간 바로
		return
	charge_t = 0.0
	charged = false


## 패링 준비 정도(0~1, 화면 표시용). 1 = 바로 패링 가능.
func parry_ready_k() -> float:
	var total := parry_startup() + parry_window() + PARRY_RECOVER
	if parry_on:
		return 1.0 if parry_hit else clampf(parry_t / total, 0.0, 1.0)
	if parry_cd > 0.0:
		return clampf(1.0 - parry_cd / total, 0.0, 1.0)
	return 1.0


## 공격이 닿을 때 호출. 패링 판정 중이면 true.
## heavy = 노란 강공격: 회심의 방패를 끼우고 차징 패링 판정 중일 때만 받아냄.
func try_parry(from: Vector3, heavy: bool = false) -> bool:
	var ch := charged_active()
	if heavy:
		if not (ch and GameMain.I.has_relic("crit_shield")):
			return false
	elif not (parry_active() or ch):
		return false
	parry_hit = true
	parry_cd = 0.0
	last_parry_charged = ch
	if ch:
		cwin_t = 0.0
		parry_on = false
		_pose(REST_SWING, REST_SWORD, 0.2)
	_face(from)
	if ch:
		spin_ready = true   # 다음 평타 = 회전베기
	set_empowered(true)
	# 반동: 공격을 받아낸 충격으로 뒤로 미끄러짐
	var away := global_position - from
	away.y = 0.0
	if away.length() > 0.01:
		push = away.normalized() * PARRY_RECOIL
	squash = 0.12
	var spark := global_position + Vector3(0, 0.95, 0) + forward() * 0.55
	GameMain.I.on_parry(spark, ch, heavy)
	return true


## ignore_dodge = 구르기 무적으로 못 피하는 공격(최종 단검비 피날레: 모든 방향에서 날아옴)
func hurt(from: Vector3, dmg: int = 1, ignore_dodge: bool = false) -> bool:
	if (dodge_t > 0.0 and not ignore_dodge) or invuln > 0.0 or hp <= 0:
		return false
	if _shield_block():
		return true
	hp = maxi(hp - dmg, 0)
	invuln = 0.8
	var away := global_position - from
	away.y = 0.0
	if away.length() > 0.01:
		push = away.normalized() * (6.0 + dmg * 2.0)
	squash = 0.25
	stagger_t = 0.18 + dmg * 0.05   # 맞으면 잠깐 비틀거려 조작 불가
	_cancel_attack()
	parry_on = false
	_end_charge()
	cwin_t = 0.0
	_pose(REST_SWING, REST_SWORD, 0.1)
	GameMain.I.on_player_hurt(dmg)
	return true


func press_dodge(dir: Vector3) -> void:
	if parry_only or finisher or stamina < 1.0 or dodge_t > 0.0:
		return
	stamina -= 1.0
	var d := dir
	if d.length() < 0.1:
		d = -forward()
	dodge_dir = d.normalized()
	dodge_t = DODGE_TIME
	parry_on = false
	_end_charge()
	cwin_t = 0.0
	_cancel_attack()
	squash = -0.15
	_pose(REST_SWING, REST_SWORD, 0.1)
	Sfx.play("dash")
	Fx3D.burst(global_position + Vector3(0, 0.3, 0), Color("cfe3ff"), 12, 3.0, 0.1, 0.4, 0.0)


func _pose(sw: Vector3, sd: Vector3, dur: float) -> void:
	if _pose_tw:
		_pose_tw.kill()
	_pose_tw = create_tween().set_parallel().set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	_pose_tw.tween_property(swing, "rotation", sw, dur)
	_pose_tw.tween_property(sword, "rotation", sd, dur)


## 쓰러짐 연출: 앞으로 털썩 눕습니다. reset_state에서 되돌림.
func play_death() -> void:
	if _death_tw:
		_death_tw.kill()
	_death_tw = create_tween()
	_death_tw.tween_property(vis, "rotation:x", PI / 2, 0.4)


## 보스 난타에 맞음: 맞을 때마다 하트 1개(무적 시간 없이 매번 깎임). 밀려나지 않고 아주 잠깐만 비틀거림.
func barrage_hurt(from: Vector3) -> void:
	if hp <= 0:
		return
	if _shield_block():
		return
	hp = maxi(hp - 1, 0)
	invuln = 0.0
	var away := global_position - from
	away.y = 0.0
	if away.length() > 0.01:
		push = away.normalized() * 2.0
	squash = 0.2
	stagger_t = 0.1
	_cancel_attack()
	parry_on = false
	_pose(REST_SWING, REST_SWORD, 0.08)
	GameMain.I.on_player_hurt(1)


## 포효 반동: 녹타의 포효에 밀려 투기장 가운데(to)로 날아감.
## 녹타 쪽을 본 채 뒤로 젖혀져 붕 떴다가(팔·검이 뒤로 휘날림) 착지하며 먼지를 일으키고 자세를 다시 잡음. 그동안 조작 불가.
func roar_blown(to: Vector3, src: Vector3) -> void:
	_cancel_attack()
	_end_charge()
	parry_on = false
	parry_buffer = 0.0
	atk_buffer = 0.0
	dodge_t = 0.0
	velocity = Vector3.ZERO
	push = Vector3.ZERO
	_blown_from = global_position
	_blown_to = Vector3(to.x, global_position.y, to.z)
	var d := Vector2(_blown_to.x - _blown_from.x, _blown_to.z - _blown_from.z).length()
	_blown_dur = clampf(0.3 + d * 0.035, 0.35, 0.75) if d > 0.5 else 0.3
	_blown_h = clampf(d * 0.08, 0.25, 0.9)
	blown_t = 0.0
	stagger_t = _blown_dur + BLOWN_RECOVER
	_face(src)
	face_t = _blown_dur + BLOWN_RECOVER + 0.2
	_pose(Vector3(0, 1.1, 0), Vector3(-1.4, 0.0, 0.9), 0.08)   # 팔·검이 뒤로 휘날림
	squash = -0.15
	Sfx.play("swoosh", 0.65)
	Sfx.play("dash", 0.7, -6.0)


func _update_blown(delta: float) -> void:
	blown_t += delta
	var k := clampf(blown_t / _blown_dur, 0.0, 1.0)
	var e := 1.0 - pow(1.0 - k, 2.2)   # 처음엔 확 밀리고 끝에서 느려짐
	var p := _blown_from.lerp(_blown_to, e)
	p.y = _blown_from.y + sin(PI * k) * _blown_h
	global_position = p
	velocity = Vector3.ZERO
	vis.rotation.x = sin(PI * minf(k * 1.3, 1.0)) * 0.75   # 뒤로 젖혀짐
	vis.rotation.z = sin(k * 18.0) * 0.08 * (1.0 - k)
	_blown_dust -= delta
	if _blown_dust <= 0.0 and k < 0.95:
		_blown_dust = 0.05
		Fx3D.burst(global_position + Vector3(0, 0.3, 0), Color("b8a8d0"), 3, 1.2, 0.07, 0.35, 0.0)
	if k >= 1.0:
		blown_t = -1.0
		global_position.y = _blown_from.y
		vis.rotation = Vector3(0, vis.rotation.y, 0)
		squash = 0.28   # 착지하며 찌그러짐
		Fx3D.ring(global_position + Vector3(0, 0.1, 0), Color("c9b8e8"), 1.8, true)
		Fx3D.burst(global_position + Vector3(0, 0.2, 0), Color("b8a8d0"), 18, 3.5, 0.09, 0.5, -6.0)
		Sfx.play("smash", 1.3, -8.0)
		GameMain.I.add_shake(0.25)
		_pose(PARRY_SWING, PARRY_SWORD, 0.25)   # 바로 패링 자세를 잡으며 일어섬


## 최종 공격 연타 한 번: 좌우 번갈아 빠르게 벰(보스 쪽을 봄).
func finisher_swing(target: Vector3) -> void:
	_face(target)
	_fin_dir = -_fin_dir
	var sw := Vector3(0, 1.1 * _fin_dir, 0)
	var sd := Vector3(-PI / 2 + 0.2, 0.0, -PI / 2 * _fin_dir)
	if _pose_tw:
		_pose_tw.kill()
	swing.rotation = Vector3(0, -1.0 * _fin_dir, 0)
	_pose_tw = create_tween().set_parallel().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	_pose_tw.tween_property(swing, "rotation", sw, 0.07)
	_pose_tw.tween_property(sword, "rotation", sd, 0.07)
	push += forward() * 0.6
	squash = 0.08
	Fx3D.slash_arc(global_position + Vector3(0, 0.75, 0), vis.rotation.y, EMP_COL, 2.6, false, _fin_dir)
	Sfx.play("slash", randf_range(0.95, 1.2), -3.0)


# ───────────────────────── 차징 패링

## 우클릭을 누르고 있는 동안 기를 모으고(CHARGE_T초), 다 모은 뒤 손을 떼면 차징 패링 판정이 열립니다.
func _update_charge(delta: float) -> void:
	if cwin_t > 0.0:
		cwin_t -= delta
		if cwin_t <= 0.0 and not parry_on:
			parry_cd = PARRY_RECOVER
			_pose(REST_SWING, REST_SWORD, 0.16)
	var cr := charge_ring.material_override as StandardMaterial3D
	if charge_t < 0.0:
		charge_ring.visible = cwin_t > 0.0
		if charge_ring.visible:
			cr.albedo_color.a = 0.9
			charge_ring.scale = Vector3.ONE * (1.25 + 0.15 * sin(_time * 40.0))
		return
	var holding := bot_hold or (input_enabled and not GameMain.I.test_mode and Input.is_action_pressed("parry"))
	if holding and (parry_only or finisher):
		_end_charge()   # 난타·최종 공격이 시작됨: 아무 패링도 나가지 않음
		return
	if holding and (stagger_t > 0.0 or dodge_t > 0.0):
		# 구르는 동안은 잠깐 멈춤, 맞아서 비틀거리면 모으던 기가 흩어지고 처음부터 다시 모음
		if stagger_t > 0.0 and charge_t > 0.0:
			charge_t = 0.0
			if charged:
				charged = false
				set_empowered(empowered)
		charge_ring.visible = false
		return
	if holding:
		charge_t += delta
		var k := clampf((charge_t - HOLD_POSE_T) / (CHARGE_T - HOLD_POSE_T), 0.0, 1.0)
		var show := charge_t >= HOLD_POSE_T
		charge_ring.visible = show
		cr.albedo_color.a = 0.25 + 0.5 * k
		charge_ring.scale = Vector3.ONE * lerpf(1.6, 1.0, k)
		_charge_fx -= delta
		if _charge_fx <= 0.0 and show:
			_charge_fx = 0.09 if not charged else 0.16
			Fx3D.converge(global_position + Vector3(0, 0.8, 0), SPIN_COL, 1.8)
		if show and not parry_on:
			_pose(PARRY_SWING, PARRY_SWORD, 0.1)   # 기 모으는 자세
		if not charged and charge_t >= CHARGE_T:
			charged = true
			blade_mat.emission = SPIN_COL
			blade_mat.emission_energy_multiplier = 3.0
			Sfx.play("charge", 1.6, -4.0)
			Fx3D.burst(global_position + Vector3(0, 0.9, 0), SPIN_COL, 24, 4.0, 0.06, 0.4, 0.0)
		elif charged:
			blade_mat.emission_energy_multiplier = 2.4 + sin(_time * 18.0) * 0.8
		return
	# 손을 뗌
	var was := charged
	var held := charge_t
	_end_charge()
	if was:
		cwin_t = charge_window()
		parry_on = false
		_pose(Vector3(0, 0.5, 0), Vector3(-0.9, 0.0, 0.5), 0.05)
		Sfx.play("swoosh", 1.35, -2.0)
	else:
		press_parry(held)   # CHARGE_T초 미만 → 떼는 순간 일반 패링(못 하는 중이면 선입력)


func _end_charge() -> void:
	charge_t = -1.0
	if charged:
		charged = false
		set_empowered(empowered)   # 칼날 빛을 원래대로
	if charge_ring:
		charge_ring.visible = false


## 회전베기: 둘레 SPIN_R 안의 모든 적에게 피해(차징 패링 보상)
func _do_spin() -> void:
	var G := GameMain.I
	var hit := false
	for e in G.enemies.duplicate():
		if not is_instance_valid(e) or e.dead:
			continue
		var to: Vector3 = e.global_position - global_position
		to.y = 0.0
		if to.length() > SPIN_R + e.radius:
			continue
		e.take_damage(dmg_spin(), to if to.length() > 0.01 else forward(), true)
		hit = true
	var c := global_position + Vector3(0, 0.75, 0)
	Fx3D.slash_arc(c, vis.rotation.y, SPIN_COL, SPIN_R, true, 1.0)
	Fx3D.slash_arc(c, vis.rotation.y + PI, SPIN_COL, SPIN_R, true, 1.0)
	Fx3D.ring(global_position + Vector3(0, 0.15, 0), SPIN_COL, SPIN_R, true)
	Fx3D.burst(c, SPIN_COL, 40, 8.0, 0.07, 0.5)
	G.add_shake(0.35)
	if hit:
		G.on_player_hit_enemy(true)


# ───────────────────────── 수정 파편 방어막

func _update_shield(delta: float) -> void:
	if not GameMain.I.has_relic("crystal"):
		shield_up = false
		shield_t = 0.0
		shield_mesh.visible = false
		return
	if not shield_up:
		shield_t -= delta
		if shield_t <= 0.0:
			shield_up = true
			Sfx.play("pickup", 1.4, -6.0)
			Fx3D.burst(global_position + Vector3(0, 0.8, 0), Relics.color_of("crystal"), 20, 3.0, 0.06, 0.4, 0.0)
	shield_mesh.visible = shield_up
	if shield_up:
		shield_mesh.scale = Vector3.ONE * (1.0 + sin(_time * 3.0) * 0.03)


## 방어막이 있으면 공격 한 번을 막고 깨짐(10초 뒤 다시 생김)
func _shield_block() -> bool:
	if not shield_up:
		return false
	shield_up = false
	shield_t = Relics.SHARD_REGEN
	shield_mesh.visible = false
	invuln = 0.5
	squash = 0.12
	Sfx.play("break", 1.3)
	Fx3D.burst(global_position + Vector3(0, 0.8, 0), Relics.color_of("crystal"), 40, 7.0, 0.08, 0.5)
	Fx3D.pop_text(chest() + Vector3(0, 1.0, 0), "막음!", Relics.color_of("crystal"), 0.8)
	GameMain.I.add_shake(0.25)
	return true
