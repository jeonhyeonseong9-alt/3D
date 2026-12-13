class_name Enemy
extends CharacterBody3D
## 몬스터 공통: 체력, 피격 깜빡임, 밀려남, 경직, 공격 예고 빛.
## 예고 빛: "red" = 패링 가능, "yellow" = 회피만 가능.

const RED := Color(1.0, 0.18, 0.22)
const YELLOW := Color(1.0, 0.82, 0.15)
const HPBAR := preload("res://shaders/hpbar.gdshader")
## 공격이 닿기 몇 초 전에 섬광을 터뜨릴지(빨강이면 이때 패링, 노랑이면 이때 회피).
const FLARE_LEAD := 0.42

var hp := 3
var max_hp := 3
var dead := false
var radius := 0.5
var stun := 0.0
var active := false
var knock := Vector3.ZERO
var armor := ""   # 기본 아머(armor_now 참고)
var engaged := false   # 근접 적: 플레이어 가까이 붙어 공격 차례를 기다리는 중(아니면 바깥 원에서 서성임)
var bench_t := 0.0     # 공격을 마치고 바깥에서 쉬는 시간
var _armor_pop_ms := 0
var vis: Node3D
var hpbar: MeshInstance3D
var glow: OmniLight3D
var stun_lbl: Label3D
var flash_mats: Array[StandardMaterial3D] = []
var glow_mats: Array[StandardMaterial3D] = []
var _flash := 0.0
## 공격 토큰: 토큰을 받은 적만 공격합니다(GameMain이 나눠 줌).
var has_token := false
## 토큰 없이 기다릴 때 서 있을 포위 자리(바깥 원). GameMain이 정해 줌.
var slot_ang := 0.0
var slot_r := -1.0
var wait_t := 0.0


func _setup_base(bar_y: float, body_r: float) -> void:
	collision_layer = 4
	collision_mask = 1
	radius = body_r
	var col := CollisionShape3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = body_r
	cap.height = maxf(1.2, body_r * 2.0)
	col.shape = cap
	col.position.y = cap.height * 0.5
	add_child(col)
	vis = Node3D.new()
	add_child(vis)
	hpbar = MeshInstance3D.new()
	var q := QuadMesh.new()
	q.size = Vector2(0.9, 0.13)
	hpbar.mesh = q
	var sm := ShaderMaterial.new()
	sm.shader = HPBAR
	hpbar.material_override = sm
	hpbar.position = Vector3(0, bar_y, 0)
	hpbar.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	hpbar.visible = false
	add_child(hpbar)
	glow = OmniLight3D.new()
	glow.omni_range = 4.5
	glow.light_energy = 0.0
	glow.position = Vector3(0, 1.3, -0.4)
	add_child(glow)
	stun_lbl = Fx3D.label("어질어질", Color("fff3a0"), 64)
	stun_lbl.position = Vector3(0, bar_y + 0.4, 0)
	stun_lbl.visible = false
	add_child(stun_lbl)


## 몸통 재질을 모아 둡니다(피격 시 하얗게 깜빡임). 무기 재질은 glow_mats에 따로.
func _collect_mats(node: Node) -> void:
	for c in node.get_children():
		if c is MeshInstance3D:
			var m := (c as MeshInstance3D).material_override as StandardMaterial3D
			if m and not glow_mats.has(m):
				m.emission_enabled = true
				m.emission = Color.WHITE
				m.emission_energy_multiplier = 0.0
				flash_mats.append(m)
		_collect_mats(c)


func set_glow(kind: String, k: float) -> void:
	if kind == "":
		glow.light_energy = 0.0
		for m in glow_mats:
			m.emission_energy_multiplier = 0.0
		return
	var c := RED if kind == "red" else YELLOW
	glow.light_color = c
	glow.light_energy = 1.0 + k * 5.0
	for m in glow_mats:
		m.emission_enabled = true
		m.emission = c
		m.emission_energy_multiplier = 0.6 + k * 3.0


func aim_point() -> Vector3:
	return global_position + Vector3(0, 0.9, 0)


func take_damage(dmg: int, dir: Vector3, big: bool) -> void:
	if dead:
		return
	if armor_now() == "hyper":
		armor_pop()
		return
	hp -= dmg
	hpbar.visible = true
	hpbar.set_instance_shader_parameter("fill", clampf(float(hp) / max_hp, 0.0, 1.0))
	knock = dir.normalized() * (5.5 if big else 3.5)   # 맞으면 뒤로 밀림(패링 반동 7보다 약하게)
	_flash = 1.0
	Sfx.play("hit_enemy", randf_range(0.9, 1.1))
	Fx3D.burst(aim_point(), Color("ffffff") if not big else Color("ffcf4a"), 14 if not big else 30, 5.0, 0.06)
	Fx3D.pop_text(aim_point() + Vector3(0, 0.7, 0), str(dmg), Color("ffcf4a") if big else Color.WHITE, 0.9 if big else 0.6)
	if armor_now() == "super":
		knock = Vector3.ZERO
		armor_pop()
	elif big:
		interrupt(0.6)
	if hp <= 0:
		die()


## 아머 상태: "" = 없음, "super" = 슈퍼아머(피해는 받지만 밀림·경직·기절 같은 이상효과 없음),
## "hyper" = 하이퍼아머(피해도 이상효과도 없음). 하위 클래스가 상태에 따라 정합니다.
func armor_now() -> String:
	return armor


## 슈퍼아머로 버텼을 때 머리 위에 작게 알림(너무 자주 뜨지 않게). 하이퍼아머는 글자 없이 조용히 무시.
func armor_pop() -> void:
	if armor_now() != "super":
		return
	var now := Time.get_ticks_msec()
	if now - _armor_pop_ms < 450:
		return
	_armor_pop_ms = now
	Fx3D.pop_text(aim_point() + Vector3(0, 1.2 + radius, 0), "슈퍼아머", Color("ffd0a0"), 0.55)


## 공격을 끊고 잠깐 멈춥니다(하위 클래스에서 상태 정리). 토큰도 돌려줍니다.
func interrupt(t: float) -> void:
	stun = maxf(stun, t)
	set_glow("", 0.0)
	give_back_token()


## 토큰을 원하는지(하위 클래스에서 정함).
func wants_token() -> bool:
	return false


## 토큰을 받았을 때 호출됩니다.
func grant_token() -> void:
	has_token = true
	wait_t = 0.0


func give_back_token() -> void:
	if has_token:
		GameMain.I.release_token(self)


## 공격 타이밍 섬광: 화면에서 놓칠 수 없도록 큰 십자 빛 + 전용 효과음 + 화면 가장자리 경고.
func flash_cue(pos: Vector3, kind: String) -> void:
	var c := RED if kind == "red" else YELLOW
	Fx3D.flare(pos, c.lightened(0.1), 3.6 if kind == "red" else 4.2)
	Sfx.play("glint" if kind == "red" else "glint_y")
	GameMain.I.hud.threat_cue(pos, c)


func stun_for(t: float) -> void:
	if dead or armor_now() != "":
		return
	interrupt(t)
	stun_lbl.visible = true


func die() -> void:
	dead = true
	give_back_token()
	set_glow("", 0.0)
	hpbar.visible = false
	stun_lbl.visible = false
	collision_layer = 0
	GameMain.I.on_enemy_down(self)
	Sfx.play("pop", randf_range(0.9, 1.1))
	Fx3D.burst(aim_point(), Color("b9a6ff"), 30, 6.0, 0.1, 0.8)
	var tw := create_tween()
	tw.tween_property(vis, "scale", Vector3(1.4, 0.3, 1.4), 0.1)
	tw.tween_property(vis, "scale", Vector3.ZERO, 0.15)
	tw.tween_callback(queue_free)


## 하위 클래스의 _physics_process 처음에 호출. 경직 중이면 true.
func _common(delta: float) -> bool:
	if _flash > 0.0:
		_flash = maxf(_flash - delta * 6.0, 0.0)
		for m in flash_mats:
			m.emission_energy_multiplier = _flash * 1.5
	knock = knock.move_toward(Vector3.ZERO, 30.0 * delta)
	if stun > 0.0:
		stun -= delta
		vis.rotation.z = sin(stun * 18.0) * 0.12
		if stun <= 0.0:
			vis.rotation.z = 0.0
			stun_lbl.visible = false
		velocity = knock
		velocity.y = 0.0
		move_and_slide()
		return true
	return false


func _move(v: Vector3) -> void:
	velocity = v + knock
	velocity.y = 0.0
	move_and_slide()
	global_position.y = 0.0


func _face(target: Vector3, delta: float, rate: float = 10.0) -> void:
	var d := target - global_position
	if Vector2(d.x, d.z).length() > 0.01:
		rotation.y = lerp_angle(rotation.y, atan2(-d.x, -d.z), 1.0 - exp(-rate * delta))


func _fwd() -> Vector3:
	return Vector3(-sin(rotation.y), 0, -cos(rotation.y))
