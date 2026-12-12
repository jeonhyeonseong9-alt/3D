class_name GameMain
extends Node3D
## Parry To Carry — 게임 흐름, 스테이지 생성, 카메라, 패링 연출.
##
## 흐름: 타이틀 → 유물 고르기 → 스테이지(유물 흡수 → 골인까지 운반) → 클리어 시 영구 장착 → 다음 스테이지
## 유물 안정도가 0이 되면 유물이 깨지고 같은 스테이지를 다시 합니다(이미 장착한 유물은 유지).

static var I: GameMain

signal parried(perfect: bool)

const RELIC_Z := -3.5

var state := "title"
var stage := 1
var owned: Array[String] = []
var carry_id := ""
var carrying := false
var integrity := 3
var max_integrity := 3
var shot_speed_mult := 1.0
var combo := 0
var best_combo := 0
var stats := {"parry": 0, "perfect": 0, "hurt": 0, "kills": 0, "fails": 0}

var world: Node3D
var fx_root: Node3D
var player: Player
var cam_rig: Node3D
var cam_arm: Node3D
var cam: Camera3D
var cam_yaw := 0.0
var cam_pitch := -0.32
var shake := 0.0
var track_len := 52.0
var goal_z := -52.0
var relic_node: Node3D
var relic_beam: MeshInstance3D
var enemies: Array[Enemy] = []
var hud: Hud
var choice_opts: Array = []
var _hs_id := 0
var _t := 0.0
var test_mode := false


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
	apply_relics()
	build_stage()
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
	_bind("parry", [KEY_SPACE, KEY_J], MOUSE_BUTTON_LEFT)
	_bind("dash", [KEY_SHIFT, KEY_K], MOUSE_BUTTON_RIGHT)
	_bind("cam_left", [KEY_Q])
	_bind("cam_right", [KEY_E])
	_bind("start", [KEY_ENTER, KEY_KP_ENTER])
	_bind("pick1", [KEY_1, KEY_KP_1])
	_bind("pick2", [KEY_2, KEY_KP_2])
	_bind("pick3", [KEY_3, KEY_KP_3])


func _setup_env() -> void:
	var env := Environment.new()
	env.background_mode = Environment.BG_SKY
	var sky := Sky.new()
	var sm := ProceduralSkyMaterial.new()
	sm.sky_top_color = Color("5fb0ff")
	sm.sky_horizon_color = Color("d4ecff")
	sm.ground_horizon_color = Color("d4ecff")
	sm.ground_bottom_color = Color("9bdc74")
	sm.sun_angle_max = 20.0
	sky.sky_material = sm
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_energy = 0.75
	env.tonemap_mode = Environment.TONE_MAPPER_LINEAR
	env.glow_enabled = true
	env.glow_intensity = 0.4
	env.glow_hdr_threshold = 1.25
	env.fog_enabled = true
	env.fog_light_color = Color("d4ecff")
	env.fog_density = 0.006
	env.fog_sky_affect = 0.0
	var we := WorldEnvironment.new()
	we.environment = env
	add_child(we)
	var sun := DirectionalLight3D.new()
	sun.rotation = Vector3(deg_to_rad(-52), deg_to_rad(-32), 0)
	sun.light_energy = 0.95
	sun.light_color = Color("fff4e0")
	sun.shadow_enabled = true
	sun.directional_shadow_max_distance = 70.0
	add_child(sun)


func _setup_camera() -> void:
	cam_rig = Node3D.new()
	add_child(cam_rig)
	cam_arm = Node3D.new()
	cam_rig.add_child(cam_arm)
	cam = Camera3D.new()
	cam.position = Vector3(0, 0, 7.0)
	cam.fov = 60.0
	cam_arm.add_child(cam)
	cam.current = true


func add_shake(v: float) -> void:
	shake = minf(shake + v, 1.0)


func _input(e: InputEvent) -> void:
	if e is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		var mm := e as InputEventMouseMotion
		cam_yaw -= mm.relative.x * 0.0035
		cam_pitch = clampf(cam_pitch - mm.relative.y * 0.003, -1.0, 0.12)
	elif e is InputEventMouseButton and e.pressed and state == "play" and not test_mode:
		if Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
			Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	elif e.is_action_pressed("ui_cancel"):
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	elif state == "title" and e.is_action_pressed("start"):
		title_start()
	elif state == "choose":
		for i in 3:
			if e.is_action_pressed("pick%d" % (i + 1)):
				pick_choice(i)


func _process(delta: float) -> void:
	_t += delta
	if state == "title" or state == "choose":
		cam_yaw += 0.12 * delta
	cam_yaw += Input.get_axis("cam_right", "cam_left") * 2.4 * delta
	cam_rig.position = cam_rig.position.lerp(player.global_position + Vector3(0, 1.2, 0), 1.0 - exp(-9.0 * delta))
	cam_rig.rotation.y = cam_yaw
	cam_arm.rotation.x = cam_pitch
	shake = maxf(shake - delta * 2.2, 0.0)
	var s := shake * shake
	cam.h_offset = randf_range(-1.0, 1.0) * s * 0.35
	cam.v_offset = randf_range(-1.0, 1.0) * s * 0.35
	if relic_node:
		relic_node.rotation.y += delta * 1.5
		relic_node.position.y = 1.45 + sin(_t * 2.5) * 0.12
	if state == "play":
		var f := (2.0 - player.global_position.z) / (2.0 - goal_z)
		hud.set_progress(f, Relics.color_of(carry_id) if carrying else Color("62709a"))


func _physics_process(_delta: float) -> void:
	if state != "play":
		return
	var pp := player.global_position
	if not carrying and relic_node and Vector2(pp.x, pp.z - RELIC_Z).length() < 1.4:
		absorb()
	if carrying and pp.z < goal_z + 1.5:
		stage_clear()
	elif not carrying and pp.z < goal_z + 1.5:
		player.global_position.z = goal_z + 2.0
		hud.banner("유물이 없어요!", "출발 지점의 유물을 먼저 흡수하세요", Color("ff9ad1"), 1.0)
	if pp.y < -6.0:
		player.global_position = Vector3(0, 1.0, pp.z)


# ───────────────────────── 유물 / 능력치

func cnt(id: String) -> int:
	return owned.count(id)


func apply_relics() -> void:
	player.parry_window = 0.2 * (1.0 + 0.35 * cnt("jelly"))
	player.parry_radius = 1.9 * (1.0 + 0.25 * cnt("lid"))
	player.pan.scale = Vector3.ONE * (1.0 + 0.22 * cnt("lid"))
	player.speed_mult = 1.0 + 0.18 * cnt("shoes")
	player.dash_cd_max = 0.9 * pow(0.65, cnt("shoes"))
	max_integrity = 3 + cnt("heart")
	shot_speed_mult = pow(0.88, cnt("hourglass"))


func roll_choices() -> Array:
	return Relics.pick3(owned)


# ───────────────────────── 흐름

func show_title() -> void:
	state = "title"
	player.input_enabled = false
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	hud.show_title(title_start)


func title_start() -> void:
	if state != "title":
		return
	Sfx.play("click")
	hud.hide_title()
	choose()


func choose() -> void:
	_reset_time()
	state = "choose"
	player.input_enabled = false
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	choice_opts = roll_choices()
	hud.show_choice(stage, choice_opts, owned, pick_choice)


func pick_choice(i: int) -> void:
	if state != "choose" or i >= choice_opts.size():
		return
	Sfx.play("click")
	hud.hide_choice()
	start_play(choice_opts[i])


func start_play(id: String) -> void:
	_reset_time()
	carry_id = id
	build_stage()
	state = "play"
	player.input_enabled = true
	hud.set_stage(stage)
	hud.set_relics(owned)
	hud.set_combo(0)
	hud.banner("STAGE %d" % stage, "유물을 흡수하고 골인 지점까지 운반하세요!", Color.WHITE)


func absorb() -> void:
	carrying = true
	var r: Dictionary = Relics.LIST[carry_id]
	var col: Color = r["color"]
	var gem := relic_node
	relic_node = null
	for c in gem.get_children():
		if c is Label3D:
			c.queue_free()
	var tw := gem.create_tween().set_parallel()
	tw.tween_property(gem, "global_position", player.pan_world(), 0.28).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_IN)
	tw.tween_property(gem, "scale", Vector3.ONE * 0.3, 0.28)
	tw.chain().tween_callback(gem.queue_free)
	if relic_beam:
		var bm := relic_beam.material_override as StandardMaterial3D
		relic_beam.create_tween().tween_property(bm, "albedo_color:a", 0.0, 0.5)
	await get_tree().create_timer(0.28).timeout
	if state != "play":
		return
	player.set_gems(owned, carry_id)
	Sfx.play("pickup")
	Fx3D.burst(player.pan_world(), col, 30, 5.0)
	Fx3D.ring(player.pan_world(), col, 1.8)
	hud.set_integrity(integrity, max_integrity, col)
	hud.banner("흡수 완료!", "%s — 골인 지점까지 지켜 주세요" % r["name"], col)


func stage_clear() -> void:
	_reset_time()
	state = "clear"
	carrying = false
	player.input_enabled = false
	owned.append(carry_id)
	var r: Dictionary = Relics.LIST[carry_id]
	apply_relics()
	player.set_gems(owned, "")
	Sfx.play("goal")
	Fx3D.confetti(player.chest() + Vector3(0, 0.5, 0), 120)
	Fx3D.ring(player.pan_world(), r["color"], 3.0)
	add_shake(0.3)
	hud.set_relics(owned)
	hud.set_progress(1.0, r["color"])
	hud.banner("운반 성공!", "%s 장착 · %s" % [r["name"], r["desc"]], Color("ffd84a"), 2.4)
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	await get_tree().create_timer(3.0).timeout
	if state != "clear":
		return
	stage += 1
	carry_id = ""
	choose()


func fail() -> void:
	_reset_time()
	state = "fail"
	carrying = false
	stats["fails"] += 1
	player.input_enabled = false
	var col := Relics.color_of(carry_id)
	Sfx.play("break")
	Fx3D.burst(player.pan_world(), col, 40, 8.0, 0.1, 0.9)
	Fx3D.pop_text(player.chest() + Vector3(0, 1.2, 0), "쨍그랑!", Color("ff6b6b"), 1.2)
	player.set_gems(owned, "")
	hud.banner("유물이 깨졌어요!", "같은 유물로 다시 도전합니다", Color("ff6b6b"), 1.6)
	await get_tree().create_timer(2.4).timeout
	if state != "fail":
		return
	start_play(carry_id)


# ───────────────────────── 전투 이벤트

func on_parry(pos: Vector3, perfect: bool) -> void:
	stats["parry"] += 1
	combo += 1
	best_combo = maxi(best_combo, combo)
	if perfect:
		stats["perfect"] += 1
	parried.emit(perfect)
	Sfx.play("perfect" if perfect else "parry", 1.0 + minf(combo, 10) * 0.025)
	Fx3D.burst(pos, Color("fff3a0") if perfect else Color.WHITE, 34 if perfect else 22, 8.0 if perfect else 6.0, 0.06)
	Fx3D.ring(pos, Color("ffd84a") if perfect else Color("bdf0ff"), 2.4 if perfect else 1.6)
	Fx3D.pop_text(pos + Vector3(0, 0.6, 0), "완벽!" if perfect else "팅!", Color("ffd84a") if perfect else Color.WHITE, 1.3 if perfect else 1.0)
	add_shake(0.45 if perfect else 0.28)
	hud.set_combo(combo)
	if perfect and cnt("teacup") > 0 and carrying and integrity < max_integrity:
		integrity = mini(integrity + cnt("teacup"), max_integrity)
		hud.set_integrity(integrity, max_integrity, Relics.color_of(carry_id))
		Fx3D.pop_text(player.chest() + Vector3(0.8, 1.0, 0), "+안정도", Color("ffb43c"), 0.7)
	if cnt("acorn") > 0:
		var r := 4.0 + cnt("acorn") - 1.0
		Fx3D.ring(player.global_position + Vector3(0, 0.1, 0), Color("ffe14a"), r, true)
		for e in enemies:
			if is_instance_valid(e) and not e.dead and e.global_position.distance_to(player.global_position) < r + 2.0:
				e.stun_for(2.0)
	hitstop(0.09 if perfect else 0.06, perfect)


func on_player_hurt(_from: Vector3) -> void:
	stats["hurt"] += 1
	combo = 0
	hud.set_combo(0)
	Sfx.play("hit")
	add_shake(0.6)
	hud.flash_hurt()
	Fx3D.pop_text(player.chest() + Vector3(0, 1.1, 0), "아야!", Color("ff6b6b"))
	if not carrying:
		return
	integrity -= 1
	var col := Relics.color_of(carry_id)
	hud.set_integrity(integrity, max_integrity, col)
	Fx3D.burst(player.pan_world(), col, 12, 4.0, 0.06)
	if integrity <= 0:
		fail()
	else:
		hitstop(0.05, false)


func on_enemy_down(_e: Enemy) -> void:
	stats["kills"] += 1
	add_shake(0.15)


func spike_warn(pos: Vector3) -> void:
	Sfx.play("nope")
	Fx3D.pop_text(pos + Vector3(0, 0.5, 0), "패링 불가! 대시!", Color("ff6b6b"), 0.75)


func hitstop(dur: float, slow: bool) -> void:
	_hs_id += 1
	var id := _hs_id
	Engine.time_scale = 0.02
	await get_tree().create_timer(dur, true, false, true).timeout
	if id != _hs_id:
		return
	if slow:
		Engine.time_scale = 0.3
		await get_tree().create_timer(0.22 + 0.25 * cnt("hourglass"), true, false, true).timeout
		if id != _hs_id:
			return
	Engine.time_scale = 1.0


func _reset_time() -> void:
	_hs_id += 1
	Engine.time_scale = 1.0


func nearest_threat(from: Vector3, maxd: float):
	var best = null
	var bd := maxd
	for c in world.get_children():
		var s := c as Shot
		if s and not s.reflected:
			var d := s.global_position.distance_to(from)
			if d < bd:
				bd = d
				best = s.global_position
		var b := c as Bonker
		if b and not b.dead and b.state == "wind":
			var d2 := b.global_position.distance_to(from)
			if d2 < bd:
				bd = d2
				best = b.global_position
	return best


func nearest_enemy(from: Vector3, maxd: float, exclude: Enemy) -> Enemy:
	var best: Enemy = null
	var bd := maxd
	for e in enemies:
		if not is_instance_valid(e) or e.dead or e == exclude:
			continue
		var d := e.aim_point().distance_to(from)
		if d < bd:
			bd = d
			best = e
	return best


# ───────────────────────── 스테이지 만들기

func build_stage() -> void:
	if world:
		world.queue_free()
	relic_node = null
	relic_beam = null
	enemies.clear()
	for c in fx_root.get_children():
		c.queue_free()
	world = Node3D.new()
	add_child(world)
	track_len = minf(52.0 + 14.0 * (stage - 1), 130.0)
	goal_z = -track_len
	var rng := RandomNumberGenerator.new()
	rng.seed = stage * 7919
	var z0 := 8.0
	var z1 := goal_z - 8.0
	_build_floor(z0, z1)
	_build_fences(z0, z1)
	_build_decor(rng, z0, z1)
	_build_goal()
	if carry_id != "":
		_place_relic()
	_spawn_enemies(rng)
	carrying = false
	integrity = max_integrity
	combo = 0
	player.reset_state()
	player.global_position = Vector3(0, 0.05, 2.0)
	player.set_gems(owned, "")
	cam_yaw = 0.0
	cam_pitch = -0.32
	cam_rig.position = player.global_position + Vector3(0, 1.2, 0)
	hud.set_integrity(integrity, max_integrity, Relics.color_of(carry_id) if carry_id != "" else Color("62709a"))
	hud.set_progress(0.0, Color("62709a"))


func _checker() -> ImageTexture:
	var img := Image.create_empty(2, 2, false, Image.FORMAT_RGB8)
	img.set_pixel(0, 0, Color("fff1d6"))
	img.set_pixel(1, 1, Color("fff1d6"))
	img.set_pixel(1, 0, Color("ffdca6"))
	img.set_pixel(0, 1, Color("ffdca6"))
	return ImageTexture.create_from_image(img)


func _build_floor(z0: float, z1: float) -> void:
	var length := z0 - z1
	var zc := (z0 + z1) * 0.5
	var top := MeshInstance3D.new()
	var pm := PlaneMesh.new()
	pm.size = Vector2(9.0, length)
	top.mesh = pm
	var tm := Toon.mat(Color.WHITE, false)
	tm.albedo_texture = _checker()
	tm.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST
	tm.uv1_scale = Vector3(9.0 / 3.0, length / 3.0, 1.0)
	top.material_override = tm
	top.position = Vector3(0, 0, zc)
	world.add_child(top)
	Toon.add(world, Toon.box(Vector3(9.0, 0.6, length)), Color("e6b980"), Vector3(0, -0.302, zc), false)
	var ground := MeshInstance3D.new()
	var gm := PlaneMesh.new()
	gm.size = Vector2(260.0, length + 220.0)
	ground.mesh = gm
	ground.material_override = Toon.mat(Color("9bdc74"), false)
	ground.position = Vector3(0, -0.6, zc)
	world.add_child(ground)
	var sb := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	bs.size = Vector3(9.6, 1.0, length)
	cs.shape = bs
	cs.position = Vector3(0, -0.5, zc)
	sb.add_child(cs)
	world.add_child(sb)


func _build_fences(z0: float, z1: float) -> void:
	var length := z0 - z1
	var zc := (z0 + z1) * 0.5
	var n := int(length / 1.25)
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_colors = true
	var cm := CapsuleMesh.new()
	cm.radius = 0.13
	cm.height = 1.1
	mm.mesh = cm
	mm.instance_count = n * 2
	for side in 2:
		var x := -4.65 if side == 0 else 4.65
		for i in n:
			var idx := side * n + i
			mm.set_instance_transform(idx, Transform3D(Basis(), Vector3(x, 0.5, z0 - i * 1.25)))
			mm.set_instance_color(idx, Color.WHITE if i % 2 == 0 else Color("ffb8cf"))
	var mmi := MultiMeshInstance3D.new()
	mmi.multimesh = mm
	var mat := Toon.mat(Color.WHITE)
	mat.vertex_color_use_as_albedo = true
	mmi.material_override = mat
	world.add_child(mmi)
	var sb := StaticBody3D.new()
	world.add_child(sb)
	for side in 2:
		var x := -4.65 if side == 0 else 4.65
		Toon.add(world, Toon.box(Vector3(0.12, 0.12, length)), Color("ff9fbf"), Vector3(x, 0.62, zc), false)
		var cs := CollisionShape3D.new()
		var bs := BoxShape3D.new()
		bs.size = Vector3(0.6, 3.0, length)
		cs.shape = bs
		cs.position = Vector3(x + (-0.1 if side == 0 else 0.1), 1.5, zc)
		sb.add_child(cs)
	# 출발 뒤쪽 막기
	var back := CollisionShape3D.new()
	var bb := BoxShape3D.new()
	bb.size = Vector3(10.0, 3.0, 0.6)
	back.shape = bb
	back.position = Vector3(0, 1.5, z0)
	sb.add_child(back)


func _build_decor(rng: RandomNumberGenerator, z0: float, z1: float) -> void:
	var leaf_cols := [Color("7ed36f"), Color("5fc28a"), Color("9be07a"), Color("ffb3d1"), Color("ffd27a")]
	for i in 46:
		var side := -1.0 if i % 2 == 0 else 1.0
		var x := side * rng.randf_range(8.0, 30.0)
		var z := rng.randf_range(z1 - 20.0, z0 + 14.0)
		var t := Node3D.new()
		t.position = Vector3(x, -0.6, z)
		world.add_child(t)
		var h := rng.randf_range(1.2, 2.2)
		Toon.add(t, Toon.cyl(0.13, 0.18, h, 10), Color("a9744f"), Vector3(0, h * 0.5, 0))
		var r := rng.randf_range(0.9, 1.5)
		var lc: Color = leaf_cols[rng.randi() % leaf_cols.size()]
		Toon.add(t, Toon.sphere(r, 16), lc, Vector3(0, h + r * 0.7, 0))
	for i in 12:
		var c := Node3D.new()
		c.position = Vector3(rng.randf_range(-45.0, 45.0), rng.randf_range(13.0, 22.0), rng.randf_range(z1 - 30.0, z0 + 10.0))
		world.add_child(c)
		for j in 4:
			var r := rng.randf_range(1.2, 2.4)
			var m := Toon.add(c, Toon.sphere(r, 14), Color.WHITE, Vector3(j * 1.6 - 2.4, rng.randf_range(-0.4, 0.4), rng.randf_range(-0.6, 0.6)), false)
			m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	for i in 8:
		var side := -1.0 if i % 2 == 0 else 1.0
		var hill := Toon.add(world, Toon.sphere(rng.randf_range(10.0, 18.0), 24), Color("86cf63"), Vector3(side * rng.randf_range(45.0, 70.0), -4.0, rng.randf_range(z1 - 20.0, z0)), false)
		hill.scale = Vector3(1.0, 0.45, 1.0)


func _build_goal() -> void:
	var g := Node3D.new()
	g.position = Vector3(0, 0, goal_z)
	world.add_child(g)
	var arch := MeshInstance3D.new()
	var tor := TorusMesh.new()
	tor.inner_radius = 3.2
	tor.outer_radius = 3.75
	tor.rings = 56
	tor.ring_segments = 16
	arch.mesh = tor
	arch.material_override = Toon.mat(Color("ffcf3a"), true, 0.3)
	arch.rotation.x = PI / 2
	g.add_child(arch)
	Toon.add(g, Toon.cyl(2.6, 2.6, 0.08, 40), Color("fff3b0"), Vector3(0, 0.04, 0), true, 0.25)
	var lab := Fx3D.label("GOAL!", Color("ffd84a"), 160)
	lab.position = Vector3(0, 4.7, 0)
	lab.no_depth_test = false
	g.add_child(lab)
	var sp := CPUParticles3D.new()
	sp.amount = 40
	sp.lifetime = 1.6
	var m := SphereMesh.new()
	m.radius = 0.06
	m.height = 0.12
	m.radial_segments = 6
	m.rings = 3
	m.material = Toon.unshaded(Color("fff3a0"))
	sp.mesh = m
	sp.emission_shape = CPUParticles3D.EMISSION_SHAPE_SPHERE
	sp.emission_sphere_radius = 2.4
	sp.direction = Vector3.UP
	sp.spread = 15.0
	sp.gravity = Vector3(0, 1.5, 0)
	sp.initial_velocity_min = 0.5
	sp.initial_velocity_max = 1.5
	sp.position = Vector3(0, 0.6, 0)
	g.add_child(sp)
	var light := OmniLight3D.new()
	light.light_color = Color("ffe7a0")
	light.light_energy = 2.0
	light.omni_range = 9.0
	light.position = Vector3(0, 2.0, 0.5)
	g.add_child(light)


func _place_relic() -> void:
	var r: Dictionary = Relics.LIST[carry_id]
	var col: Color = r["color"]
	Toon.add(world, Toon.cyl(0.45, 0.6, 0.7), Color("d9ccff"), Vector3(0, 0.35, RELIC_Z))
	relic_beam = MeshInstance3D.new()
	relic_beam.mesh = Toon.cyl(0.55, 0.55, 9.0, 24)
	relic_beam.material_override = Toon.unshaded(Color(col.r, col.g, col.b, 0.2), true)
	relic_beam.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	relic_beam.position = Vector3(0, 5.2, RELIC_Z)
	world.add_child(relic_beam)
	relic_node = Node3D.new()
	relic_node.position = Vector3(0, 1.45, RELIC_Z)
	world.add_child(relic_node)
	relic_node.add_child(Toon.gem(col, 0.32))
	var nm := Fx3D.label(r["name"], col, 64)
	nm.position = Vector3(0, 0.9, 0)
	relic_node.add_child(nm)


func _spawn_enemies(rng: RandomNumberGenerator) -> void:
	var spacing := maxf(5.5, 8.0 - 0.6 * (stage - 1))
	var z := -14.0
	var i := 0
	while z > goal_z + 7.0:
		var t := Turret.new()
		var side := 1.0 if i % 2 == 0 else -1.0
		t.position = Vector3(6.2 * side, 0, z)
		world.add_child(t)
		enemies.append(t)
		if stage >= 4 and i % 3 == 1:
			t.hp = 2
		z -= spacing
		i += 1
	var nb := clampi(stage - 1, 0, 5)
	for j in nb:
		var b := Bonker.new()
		var bz := lerpf(-18.0, goal_z + 10.0, (j + 0.5) / float(nb))
		b.position = Vector3(rng.randf_range(-2.0, 2.0), 0, bz)
		world.add_child(b)
		enemies.append(b)
