extends Node
## 자동 점검: 봇이 던전을 직접 돌며 스크린샷을 남깁니다.
## 실행: godot --path . -- --test     (결과: tests/out/*.png)
## 빠른 점검(쌍칼 고블린·파티클만): godot --path . -- --test --quick
## 봇은 빨간 빛 공격을 패링하고, 노란 빛 공격은 회피하고, 강화 평타로 반격합니다.

var G: GameMain
var bot := false
var out := ""
var _busy := false
var _log_t := 0
var _flags := {}
var _max_atk := 0
var _max_tok := 0
var _max_atk_all := 0
var _min_ts := 1.0
var _map_floor := 0
## 켜면 봇은 이동·공격 없이 패링·회피만 합니다(쌍칼 고블린 연속 베기 확인용).
var parry_only := false
var _parry_times: Array[int] = []
## 쌍칼 테스트 중 패링한 베기 번호(0 = 첫 베기, 1 = 두 번째 베기)
var _twin: TwinGoblin
var _twin_hits: Array[int] = []


func _ready() -> void:
	G = GameMain.I
	process_mode = Node.PROCESS_MODE_ALWAYS
	out = ProjectSettings.globalize_path("res://tests/out/")
	DirAccess.make_dir_recursive_absolute(out)
	for f in DirAccess.get_files_at(out):
		DirAccess.remove_absolute(out + f)
	G.parried.connect(_on_parried)
	_run()


func shot(name: String) -> void:
	if _busy:
		return
	_busy = true
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(out + name + ".png")
	print("SHOT ", name)
	_busy = false


func _once(name: String) -> void:
	if _flags.has(name):
		return
	_flags[name] = true
	shot(name)


func wait(s: float) -> void:
	await get_tree().create_timer(s, true, false, true).timeout


func until(cond: Callable, timeout: float) -> bool:
	var end := Time.get_ticks_msec() + int(timeout * 1000.0)
	while not cond.call() and Time.get_ticks_msec() < end:
		await get_tree().process_frame
	return cond.call()


func _run() -> void:
	await wait(1.5)
	if OS.get_cmdline_user_args().has("--quick"):
		# 빠른 점검: 쌍칼 고블린 + 파티클 위치만
		G.start_run()
		await wait(1.5)
		await _test_twin()
		await _test_burst_pos()
		print("TEST DONE")
		get_tree().quit()
		return
	await shot("01_title")
	await _test_settings()
	G.start_run()
	await wait(1.4)
	await shot("02_floor1")
	bot = true
	await until(func(): return G.state != "play", 100.0)
	await wait(0.9)
	await shot("06_cleared_" + G.state)
	print("FLOOR1 ", G.state, " ", G.stats, " owned=", G.owned, " equipped=", G.equipped)
	await _test_dodge_attack()
	await _test_parry_buffer()
	await until(func(): return G.floor_n >= 2 and G.state == "play", 25.0)
	# 노란 빛(회피 전용) 공격도 확인하려고 2층은 확률을 높입니다
	for e in G.enemies:
		e.set("yellow_chance", 0.7)
	await wait(1.2)
	await shot("07_floor2")
	await until(func(): return G.state == "cleared" and G.chest_opened, 110.0)
	await wait(1.0)
	print("FLOOR2 ", G.state, " ", G.stats, " owned=", G.owned, " equipped=", G.equipped, " slots=", G.slots_open)

	# 인벤토리: 열기 → 보관함 유물 선택 → 장착 칸 눌러 교체 → 해제 → 다시 장착
	bot = false
	G.player.bot_move = Vector2.ZERO
	G.hud.open_inventory()
	await wait(0.4)
	await shot("08_inventory")
	var inv := G.hud.inventory
	inv._on_cell(0)
	inv._on_slot(0)
	await wait(0.2)
	await shot("09_inventory_swap")
	print("SWAP equipped=", G.equipped, " bag=", G.unequipped())
	inv._on_slot(0)
	print("UNEQUIP equipped=", G.equipped, " bag=", G.unequipped())
	inv._on_cell(0)
	print("REEQUIP equipped=", G.equipped, " bag=", G.unequipped())
	inv._on_slot(2)
	print("LOCKED msg=", inv.msg.text)
	G.hud.close_inventory()
	bot = true

	await until(func(): return G.floor_n >= 4 or G.state == "dead", 180.0)
	print("RUN floor=", G.floor_n, " state=", G.state, " hp=", G.player.hp, " ", G.stats, " equipped=", G.equipped)
	if G.state != "dead":
		# 포위 확인: 플레이어가 가만히 서 있으면(무적) 적들이 사방을 에워싸고, 토큰 2개만큼만 들어와 공격
		bot = false
		G.player.bot_move = Vector2.ZERO
		G.player.invuln = 99.0
		G.player.global_position = G.open_spot(G.player.global_position, 0.05) + Vector3(0, 0.05, 0)
		_max_atk = 0
		_max_tok = 0
		await wait(5.0)
		await until(func(): return G.token_holders.is_empty(), 6.0)
		G.spring.spring_length = 15.0
		G.cam_pitch = -1.45
		await wait(0.3)
		await shot("10_surround_floor%d" % G.floor_n)
		await wait(3.0)
		var waiting := 0
		for e in G.enemies:
			if is_instance_valid(e) and e is Goblin and (e as Goblin).state == "wait":
				waiting += 1
		var cf := Vector3(-sin(G.cam_yaw), 0, -cos(G.cam_yaw))
		var front := 0
		var side := 0
		var back := 0
		for e in G.enemies:
			if is_instance_valid(e) and e is Goblin:
				var dv := e.global_position - G.player.global_position
				dv.y = 0.0
				var dd := cf.dot(dv.normalized())
				if dd > 0.5:
					front += 1
				elif dd < -0.5:
					back += 1
				else:
					side += 1
		print("SURROUND enemies=", G.enemies.size(), " waiting_goblins=", waiting, " goblins front/side/back=", front, "/", side, "/", back, " max_attackers=", _max_atk, " max_tokens=", _max_tok)
		G.cam_pitch = -0.62
		G.spring.spring_length = 6.8
		G.player.invuln = 0.0
		G.player.dodge_t = 0.0
		G.player.hp = 1
		G.player.hurt(G.player.global_position + Vector3(1, 0, 0), 1)
	await wait(2.0)
	await shot("11_gameover")
	# 다시 도전 → 캐릭터가 똑바로 서 있어야 함(예전 버그: 누운 채로 시작)
	G.start_run()
	await wait(1.5)
	var rx := G.player.vis.rotation.x
	print("RESTART state=", G.state, " floor=", G.floor_n, " vis_rot_x=%.3f" % rx, " upright=", absf(rx) < 0.01)
	await shot("12_restart")
	await _test_twin()
	await _test_burst_pos()
	print("OVERALL max_attackers=", _max_atk_all, " (tokens=", GameMain.ATTACK_TOKENS, ") min_time_scale=%.2f" % _min_ts)
	print("TEST DONE")
	get_tree().quit()



func _process(_d: float) -> void:
	if G.state == "play" and G.floor_n != _map_floor and _intro_ok():
		_map_floor = G.floor_n
		_map_shot()
	if Time.get_ticks_msec() > _log_t:
		_log_t = Time.get_ticks_msec() + 5000
		print("T%d %s floor=%d hp=%d stam=%.1f emp=%s %s" % [Time.get_ticks_msec() / 1000, G.state, G.floor_n, G.player.hp, G.player.stamina, G.player.empowered, G.stats])


func _go(p: Player, target: Vector3, stop: float = 0.2) -> void:
	var d := target - p.global_position
	d.y = 0.0
	if d.length() < stop:
		p.bot_move = Vector2.ZERO
	else:
		var n := G.dungeon.steer(p.global_position, target)   # 벽에 막히면 돌아감
		p.bot_move = Vector2(n.x, n.z)


func _measure() -> void:
	if G.state != "play":
		return
	var atk := 0
	for e in G.enemies:
		if not is_instance_valid(e) or e.dead:
			continue
		var g := e as Goblin
		if g and (g.state == "wind" or g.state == "approach"):
			atk += 1
			if g.state == "wind" and g._flared:
				var dur := g.wind_dur()
				if g.t - (dur - Enemy.FLARE_LEAD) > 0.05:
					_once("03c_flare_" + g.kind)
		var a := e as Archer
		if a and a.state == "aim":
			atk += 1
	_max_atk = maxi(_max_atk, atk)
	_max_atk_all = maxi(_max_atk_all, atk)
	_max_tok = maxi(_max_tok, G.token_holders.size())
	_min_ts = minf(_min_ts, Engine.time_scale)


func _physics_process(_d: float) -> void:
	_measure()
	if not bot or get_tree().paused:
		return
	var p := G.player
	if G.state == "cleared":
		if G.chest and not G.chest_opened:
			_go(p, G.chest.global_position)
		else:
			_go(p, G.gate_pos, 0.0)
		return
	if G.state != "play":
		return
	var me := p.chest()
	# 위협 대응
	for e in G.enemies:
		if not is_instance_valid(e) or e.dead:
			continue
		var g := e as Goblin
		if g and g.state == "wind":
			var d := g.global_position.distance_to(p.global_position)
			var dur := g.wind_dur()
			if g.kind == "red" and g.t / dur > 0.5:
				_once("03_red_telegraph")
			if g.kind == "yellow" and g.t / dur > 0.5:
				_once("04_yellow_telegraph")
			if d < 3.4:
				if g.kind == "red" and g.t > dur - (p.parry_startup() + 0.07):
					p.press_parry()
				elif g.kind == "yellow" and g.t > dur - 0.18:
					var away := (p.global_position - g.global_position).normalized()
					p.press_dodge(away)
		var a := e as Archer
		if a and a.state == "aim" and a.t > 0.5:
			_once("03b_archer_" + a.kind)
	for c in G.world.get_children():
		var ar := c as Arrow
		if ar and not ar.deflected:
			var d := ar.global_position.distance_to(me)
			if not ar.yellow and d < Arrow.PARRY_R + ar.spd * (p.parry_startup() + 0.05):
				p.press_parry()
			elif ar.yellow and d < 4.5:
				var side := Vector3(-ar.vel.z, 0, ar.vel.x).normalized()
				p.press_dodge(side)
	if parry_only:
		p.bot_move = Vector2.ZERO
		return
	# 공격 / 이동
	var t := G.nearest_enemy(p.global_position, 99.0, null)
	if t == null:
		p.bot_move = Vector2.ZERO
		return
	var dist := t.global_position.distance_to(p.global_position)
	var keep := 1.7 if t is Goblin else 1.4
	# 사람처럼 마우스로 카메라를 목표 쪽으로 돌림(화면 고정이라 몸도 따라 돎)
	var to_t := t.global_position - p.global_position
	G.cam_yaw = lerp_angle(G.cam_yaw, atan2(-to_t.x, -to_t.z), 0.06)
	_go(p, t.global_position, keep)
	if dist < 2.3:
		if p.empowered:
			_flags["emp_pending"] = true
		p.press_attack()
		if _flags.has("emp_pending") and not p.empowered:
			_flags.erase("emp_pending")
			_once("05b_empowered_hit")


func _on_parried() -> void:
	_parry_times.append(Time.get_ticks_msec())
	if is_instance_valid(_twin):
		_twin_hits.append(_twin.combo)
	if _flags.has("05_parry"):
		return
	_once("05_parry")
	await wait(0.55)
	print("SLOWMO time_scale=%.2f" % Engine.time_scale)
	shot("05c_slowmo")


## 소리 설정 창: 열기 → 막대 조절 → 모두 끄기/켜기 → 닫기. 사용자의 원래 설정은 끝나고 되돌립니다.
func _test_settings() -> void:
	var orig: Dictionary = Sfx.vol.duplicate()
	var orig_mute: bool = Sfx.muted
	G.hud.open_settings()
	await wait(0.3)
	var sp := G.hud.settings
	(sp.sliders["SFX"] as HSlider).value = 60
	(sp.sliders["Cue"] as HSlider).value = 100
	await wait(0.2)
	await shot("01b_settings")
	print("SETTINGS vol=", Sfx.vol, " sfx_db=%.1f" % AudioServer.get_bus_volume_db(AudioServer.get_bus_index("SFX")), " paused=", get_tree().paused)
	sp._toggle_mute()
	print("SETTINGS muted=", Sfx.muted, " master_mute=", AudioServer.is_bus_mute(0))
	sp._toggle_mute()
	G.hud.close_settings()
	for b in orig.keys():
		Sfx.vol[b] = orig[b]
	Sfx.set_muted(orig_mute)
	print("SETTINGS restored=", Sfx.vol, " paused=", get_tree().paused)


## 회피 직후 평타: 구르기 후반에 누르면 바로 끊고 베기가 나가는지.
func _test_dodge_attack() -> void:
	bot = false
	var p := G.player
	p.bot_move = Vector2.ZERO
	await wait(0.5)
	p.press_dodge(Vector3.FORWARD)
	await wait(0.2)
	var t0 := Time.get_ticks_msec()
	p.press_attack()
	var started := p.atk_t >= 0.0
	await until(func(): return p.atk_hit_t < 0.0, 1.0)
	print("DODGE_ATTACK started=", started, " dodge_left=%.2f" % p.dodge_t, " hit_after_ms=", Time.get_ticks_msec() - t0)
	# 이어 베기(반대 방향)
	await wait(0.4)
	p.press_attack()
	await wait(0.2)
	p.press_attack()
	await wait(0.18)
	await shot("06b_combo_swing")
	print("COMBO atk_dir=", p.atk_dir)
	await wait(0.5)
	bot = true


func _intro_ok() -> bool:
	return G._intro > 0.3 and not _busy


## 층마다 위에서 내려다본 지도 사진(방 모양 확인)
func _map_shot() -> void:
	var sl := G.spring.spring_length
	var pitch := G.cam_pitch
	var pos := G.cam_rig.position
	await wait(0.5)
	G.spring.collision_mask = 0
	G.spring.spring_length = 40.0
	G.cam_pitch = -1.5
	await get_tree().process_frame
	G.cam_rig.position = Vector3(0, 1.1, 2.0)
	await get_tree().process_frame
	await shot("map_floor%d_%s" % [G.floor_n, G.dungeon.shape])
	print("MAP floor=", G.floor_n, " shape=", G.dungeon.shape, " size=", G.dungeon.gw * 2, "x", G.dungeon.gh * 2, "m floor_cells=", G.dungeon.floor_cells().size())
	G.spring.spring_length = sl
	G.spring.collision_mask = 1
	G.cam_pitch = pitch
	G.cam_rig.position = pos


## 패링 선입력: 후딜레이 중에 미리 누른 우클릭이 풀리는 순간 나가는지 + 성공 직후 바로 재패링
func _test_parry_buffer() -> void:
	bot = false
	var p := G.player
	p.bot_move = Vector2.ZERO
	await wait(0.4)
	p.press_parry()
	await until(func(): return not p.parry_on, 1.5)
	await wait(0.1)
	p.press_parry()   # 아직 후딜레이(0.35초) 중 → 예약
	var queued := p.parry_buffer > 0.0 and not p.parry_on
	await wait(0.05)
	await shot("06c_parry_queued")
	await until(func(): return p.parry_on, 0.6)
	print("PARRY_BUFFER queued=", queued, " fired=", p.parry_on, " ready_k=%.2f" % p.parry_ready_k())
	await until(func(): return not p.parry_on and p.parry_cd <= 0.0, 1.5)
	# 성공 직후 재패링
	p.press_parry()
	await wait(p.parry_startup() + 0.05)
	var ok := p.try_parry(p.global_position + Vector3(0, 0.8, -2.0))
	await wait(0.05)
	p.press_parry()
	print("PARRY_CHAIN success=", ok, " restarted=", p.parry_on and not p.parry_hit, " t=%.2f" % p.parry_t)
	await wait(1.2)
	bot = true


## 쌍칼 고블린: 다른 적은 멈춰 두고 눈앞에 한 마리를 세운 뒤, 봇이 패링만 하며 연속 베기를 받아냄.
## 첫 베기 → 두 번째 베기 순서로 둘 다 패링한 횟수 = 쌍칼 연속 베기를 끝까지 막아낸 횟수.
func _test_twin() -> void:
	var p := G.player
	await until(func(): return G._intro <= 0.0, 5.0)
	for e in G.enemies.duplicate():
		G.enemies.erase(e)
		if is_instance_valid(e):
			e.queue_free()
	G.token_holders.clear()
	# 가장 넓게 트인 칸 한가운데로 옮겨서(카메라가 벽에 눌리지 않게) 화면 앞쪽 3m에 세움
	var best_c = null
	var best_o := -1
	for c in G.dungeon.floor_cells():
		var o: int = G.dungeon.openness(c)
		if o > best_o:
			best_o = o
			best_c = c
	p.global_position = G.dungeon.center(best_c) + Vector3(0, 0.05, 0)
	var cf := Vector3(-sin(G.cam_yaw), 0, -cos(G.cam_yaw))
	var tg := TwinGoblin.new()
	G.world.add_child(tg)
	tg.global_position = G.open_spot(p.global_position + cf * 3.0, 0.05)
	await wait(0.3)
	tg.setup_floor(5)
	tg.atk_cd = 0.3
	G.enemies.append(tg)
	_twin = tg
	_twin_hits.clear()
	tg.active = true
	p.hp = 99
	parry_only = true
	bot = true
	_parry_times.clear()
	var combos := 0
	var last_combo := 0
	var gaps: Array[float] = []
	var end := Time.get_ticks_msec() + 14000
	while Time.get_ticks_msec() < end and is_instance_valid(tg):
		if tg.combo == 1 and tg.state == "wind" and last_combo == 0:
			combos += 1
			gaps.append(snappedf(tg.gap, 0.01))
			if combos == 1:
				for k in 4:
					await wait(0.12)
					await shot("13_twin_goblin_%d" % k)
					print("TWINSHOT ", k, " t=%.2f gap=%.2f ts=%.2f d=%.1f cam_d=%.1f" % [tg.t, tg.gap, Engine.time_scale, tg.global_position.distance_to(p.global_position), tg.global_position.distance_to(G.cam.global_position)])
		last_combo = tg.combo if tg.state == "wind" else 0
		await get_tree().process_frame
	var doubles := 0
	for i in range(1, _twin_hits.size()):
		if _twin_hits[i - 1] == 0 and _twin_hits[i] == 1:
			doubles += 1
	print("TWIN combos=", combos, " parried_hits=", _twin_hits, " both_parried=", doubles, " gaps=", gaps, " player_hp_lost=", 99 - p.hp)
	parry_only = false
	bot = false


## 파티클 위치: 맵 원점에서 먼 곳(플레이어 옆)에 불꽃을 터뜨려, 그 자리에 보이는지 사진으로 확인.
func _test_burst_pos() -> void:
	var p := G.player
	p.global_position = G.open_spot(p.global_position, 0.05)
	print("BURST at=", p.global_position.snapped(Vector3.ONE * 0.1), " dist_from_origin=%.1f" % Vector2(p.global_position.x, p.global_position.z).length())
	for i in 3:
		Fx3D.burst(p.chest() + G.player.forward() * 1.2, Color("ff3cf0"), 60, 3.0, 0.12, 1.2, 0.0)
		p.press_dodge(Vector3.RIGHT)
		await wait(0.12)
	await shot("14_burst_at_player")
