class_name Enemy
extends CharacterBody3D
## 몬스터 공통: 체력, 피격 깜빡임, 밀려남, 경직, 공격 예고 빛.
## 예고 빛: "red" = 패링 가능, "yellow" = 회피만 가능.

const RED := Color(1.0, 0.18, 0.22)
const YELLOW := Color(1.0, 0.82, 0.15)
const BLUE := Color(0.3, 0.62, 1.0)   # 최종 단검비: 차징 패링을 누르고 버티기
const HPBAR := preload("res://shaders/hpbar.gdshader")
## 공격이 닿기 몇 초 전에 섬광을 터뜨릴지(빨강이면 이때 패링, 노랑이면 이때 회피).
const FLARE_LEAD := 0.42
## 시야: 플레이어가 이 안에 들어와야 알아차리고(머리 위 빨간 "!") 공격을 시작합니다.
const SIGHT_R := 17.5      # 앞쪽 시야 거리(예전 10m의 1.75배, 벽 너머는 안 보임)
const SIGHT_COS := 0.34    # 앞쪽 약 140° 부채꼴
const HEAR_R := 3.5        # 이보다 가까우면 뒤쪽이어도 알아챔
const REACT_T := 0.55      # "!"를 띄우고 공격을 시작하기까지
const ARMOR_COL := Color(1.0, 0.55, 0.1)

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
## 시야 / 경계
var alerted := false
var react_t := 0.0
var home := Vector3.ZERO
var _idle_t := 0.0
var _idle_target := Vector3.ZERO
var hear_t := -1.0   # 동료의 외침을 들었으면 이 시간 뒤 알아챔
var _bar_y := 1.8
## 체력 숫자
var hp_lbl: Label3D
var _shown_hp := -999
var _fill := 1.0
var _trail := HpTrail.new()   # 방금 잃은 체력(흰 줄)
## 슈퍼아머 주황 테두리
var _outline_on := false
var _outline_meshes: Array[MeshInstance3D] = []
static var _outline_mat: StandardMaterial3D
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
	add_child(hpbar)
	_bar_y = bar_y
	# 체력 숫자(막대 위)
	hp_lbl = Fx3D.label("", Color.WHITE, 40)
	hp_lbl.position = Vector3(0, bar_y + 0.2, 0)
	hp_lbl.no_depth_test = false   # 벽 너머 적의 체력은 비쳐 보이지 않게
	hp_lbl.render_priority = 2
	add_child(hp_lbl)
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
	_update_hp_ui()
	if not alerted:
		alert(0.15)
	knock = dir.normalized() * (5.5 if big else 3.5)   # 맞으면 뒤로 밀림(패링 반동 7보다 약하게)
	_flash = 1.0
	Sfx.play("hit_enemy", randf_range(0.9, 1.1))
	Fx3D.burst(aim_point(), Color("ffffff") if not big else Color("ffcf4a"), 14 if not big else 30, 5.0, 0.06)
	Fx3D.pop_text(aim_point() + Vector3(0, 0.7, 0), str(dmg), Color("ffcf4a") if big else Color.WHITE, 0.9 if big else 0.6)
	if armor_now() == "super":
		knock = Vector3.ZERO
	elif big:
		interrupt(0.6)
	if hp <= 0:
		die()


## 아머 상태: "" = 없음, "super" = 슈퍼아머(피해는 받지만 밀림·경직·기절 같은 이상효과 없음),
## "hyper" = 하이퍼아머(피해도 이상효과도 없음). 하위 클래스가 상태에 따라 정합니다.
func armor_now() -> String:
	return armor


## 아머로 버팀: 글자는 띄우지 않음(슈퍼아머는 몸의 주황 테두리로 늘 보임, 하이퍼아머는 조용히 무시).
func armor_pop() -> void:
	pass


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
	if kind == "blue":
		Fx3D.flare(pos, BLUE.lightened(0.15), 5.0)
		Sfx.play("glint", 0.62)
		Sfx.play("glint_y", 0.8, -4.0)
		GameMain.I.hud.threat_cue(pos, BLUE)
		return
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
	_leave_hpbar()
	hp_lbl.visible = false
	stun_lbl.visible = false
	_set_outline(false)
	collision_layer = 0
	GameMain.I.on_enemy_down(self)
	Sfx.play("pop", randf_range(0.9, 1.1))
	Fx3D.burst(aim_point(), Color("b9a6ff"), 30, 6.0, 0.1, 0.8)
	var tw := create_tween()
	tw.tween_property(vis, "scale", Vector3(1.4, 0.3, 1.4), 0.1)
	tw.tween_property(vis, "scale", Vector3.ZERO, 0.15)
	tw.tween_callback(queue_free)


## 체력 막대의 흰 줄(방금 잃은 체력)이 잠깐 멈췄다가 천천히 따라옴
func _process(delta: float) -> void:
	if not dead and hpbar and hpbar.visible:
		hpbar.set_instance_shader_parameter("trail", _trail.step(_fill, delta))


## 쓰러질 때: 막대를 그 자리에 잠깐 남겨, 마지막에 깎은 흰 줄이 0까지 줄어드는 모습을 보여 준 뒤 사라짐
func _leave_hpbar() -> void:
	if not hpbar.visible or not is_instance_valid(GameMain.I.world):
		hpbar.visible = false
		return
	_trail.step(0.0, 0.0)   # 마지막 한 대도 새로 맞은 것으로(멈춤부터 다시)
	var from := _trail.value
	var dur := _trail.time_left(0.0)
	var hold := maxf(_trail.hold, 0.0)
	var bar := hpbar
	bar.reparent(GameMain.I.world)
	bar.set_instance_shader_parameter("fill", 0.0)
	bar.set_instance_shader_parameter("trail", from)
	if dur <= 0.0:
		bar.queue_free()
		return
	var tw := bar.create_tween()
	tw.set_ignore_time_scale(true)
	tw.tween_interval(hold)
	tw.tween_method(func(v: float): bar.set_instance_shader_parameter("trail", v), from, 0.0, maxf(dur - hold, 0.1)).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_QUAD)
	tw.tween_interval(0.12)
	tw.tween_callback(bar.queue_free)


## 하위 클래스의 _physics_process 처음에 호출. 경직 중이면 true.
func _common(delta: float) -> bool:
	if hp != _shown_hp:
		_update_hp_ui()
	var sa := armor_now() == "super"
	if sa != _outline_on:
		_set_outline(sa)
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


# ───────────────────────── 체력 숫자 · 슈퍼아머 테두리

func _update_hp_ui() -> void:
	_shown_hp = hp
	_fill = clampf(float(hp) / maxf(max_hp, 1), 0.0, 1.0)
	hpbar.set_instance_shader_parameter("fill", _fill)
	hp_lbl.text = "%d / %d" % [maxi(hp, 0), max_hp]


## 슈퍼아머 동안 몸 전체에 주황 테두리(뒤집은 껍데기를 조금 크게 겹쳐 그림)
func _set_outline(on: bool) -> void:
	_outline_on = on
	if _outline_mat == null:
		_outline_mat = StandardMaterial3D.new()
		_outline_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		_outline_mat.cull_mode = BaseMaterial3D.CULL_FRONT
		_outline_mat.grow = true
		_outline_mat.grow_amount = 0.09
		_outline_mat.albedo_color = ARMOR_COL
		_outline_mat.emission_enabled = true
		_outline_mat.emission = ARMOR_COL
		_outline_mat.emission_energy_multiplier = 2.0
	if _outline_meshes.is_empty():
		_gather_meshes(vis)
	for m in _outline_meshes:
		if is_instance_valid(m):
			m.material_overlay = _outline_mat if on else null


func _gather_meshes(n: Node) -> void:
	for c in n.get_children():
		if c is MeshInstance3D and (c as MeshInstance3D).visible:
			_outline_meshes.append(c)
		_gather_meshes(c)


# ───────────────────────── 시야 · 경계

## 아직 플레이어를 못 봤으면 제자리 근처를 어슬렁거리며 시야를 살핌. 본 직후 잠깐("!")은 멈춰서 노려봄.
## true를 돌려주면 이번 프레임의 평소 행동(공격 등)은 건너뜀.
func sentry(delta: float) -> bool:
	var G := GameMain.I
	if alerted:
		if react_t > 0.0:
			react_t -= delta
			_face(G.player.global_position, delta, 9.0)
			_idle_anim(Vector3.ZERO, delta)
			_move(Vector3.ZERO)
			return true
		return false
	if home == Vector3.ZERO:
		home = global_position
		_idle_target = global_position
	_idle_t -= delta
	if _idle_t <= 0.0:
		_idle_t = randf_range(1.6, 3.6)
		if randf() < 0.6:
			for i in 6:
				var a := randf() * TAU
				var c := home + Vector3(sin(a), 0, cos(a)) * randf_range(1.0, 2.8)
				if G.inside_room(c) and not G.hits_pillar(c):
					_idle_target = c
					break
		else:
			_idle_target = global_position
			rotation.y += randf_range(-1.6, 1.6)   # 두리번
	var off := _idle_target - global_position
	off.y = 0.0
	var v := Vector3.ZERO
	if off.length() > 0.3:
		v = G.dungeon.steer(global_position, _idle_target) * 1.2
		_face(global_position + v, delta, 5.0)
	_idle_anim(v, delta)
	_move(v)
	if hear_t > 0.0:
		hear_t -= delta
		if hear_t <= 0.0:
			alert(0.35, false)   # 동료의 외침을 듣고 옴(이 적은 다시 외치지 않음)
			return true
	if can_see_player():
		alert()
	return true


func can_see_player() -> bool:
	var G := GameMain.I
	if not G.prep_done:
		return false   # 플레이어가 준비방에 있는 동안은 적의 시야가 꺼져 있음
	var to := G.player.global_position - global_position
	to.y = 0.0
	var d := to.length()
	if d < HEAR_R:
		return true
	if d > SIGHT_R or d < 0.01:
		return false
	if _fwd().dot(to / d) < SIGHT_COS:
		return false
	return G.dungeon.has_los(global_position + Vector3(0, 0.5, 0), G.player.global_position)


## 플레이어를 알아챔: 머리 위에 빨간 "!"를 잠깐 띄우고, react초 뒤 공격 시작
func alert(react: float = REACT_T, shout: bool = true) -> void:
	if alerted or dead:
		return
	alerted = true
	if shout:
		GameMain.I.on_enemy_alert(self)
	react_t = react
	wait_t = 0.0
	var mark := Fx3D.label("!", RED, 150)
	mark.position = Vector3(0, _bar_y + 0.75, 0)
	add_child(mark)
	mark.scale = Vector3.ONE * 0.2
	var tw := mark.create_tween()
	tw.tween_property(mark, "scale", Vector3.ONE * 1.15, 0.12).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	tw.tween_property(mark, "scale", Vector3.ONE, 0.08)
	tw.tween_interval(0.55)
	tw.tween_property(mark, "modulate:a", 0.0, 0.25)
	tw.parallel().tween_property(mark, "outline_modulate:a", 0.0, 0.25)
	tw.tween_callback(mark.queue_free)
	Sfx.play("glint", 1.6, -10.0)


## 어슬렁거릴 때 걷기 모션(하위 클래스에서)
func _idle_anim(_v: Vector3, _delta: float) -> void:
	pass
