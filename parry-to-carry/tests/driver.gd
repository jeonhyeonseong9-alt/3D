extends Node
## 자동 점검: 봇이 던전을 직접 돌며 스크린샷을 남깁니다.
## 실행: godot --path . -- --test     (결과: tests/out/*.png)
## 빠른 점검(쌍칼 고블린·궁수 레이저·연속 패링 슬로우·파티클): godot --path . -- --test --quick
## 보스전(10층 녹타: 패턴·난타·최종 공격 실패→재기→성공·11층 진행): godot --path . -- --test --boss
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
var _max_melee := 0
var _max_near := 0
var _min_ts := 1.0
var _map_floor := 0
## 켜면 봇은 이동·공격 없이 패링·회피만 합니다(쌍칼 고블린 연속 베기 확인용).
var parry_only := false
## 켜면 층이 바뀔 때 지도 사진을 찍지 않음(보스 테스트처럼 층을 바로 건너뛸 때)
var no_map := false
var _parry_times: Array[int] = []
var _rain_pressed := {}
## 쌍칼 테스트 중 패링한 베기 번호(0 = 첫 베기, 1 = 두 번째 베기)
var _twin: TwinGoblin
var _twin_hits: Array[int] = []
## 보스 테스트용
var mash_cps := 9.0
var _mash_next := 0
var _mash_count := 0
var _barrage_pressed := -1
## 난타에서 일부러 패링하지 않을 타격 번호(맞으면 하트 1개씩 깎이는지 확인)
var skip_barrage: Array[int] = []
var charge_mode := "parry"   # 보스 돌진: parry / dodge / stand
var _charge_armed := false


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
	var args := OS.get_cmdline_user_args()
	if args.has("--quick"):
		# 빠른 점검: 쌍칼 고블린(2연속 베기·검기·뒤로 빠진 뒤 검기), 궁수 레이저, 연속 패링 슬로우, 파티클 위치
		G.start_run()
		await wait(1.5)
		await _quick_suite()
		print("TEST DONE")
		get_tree().quit()
		return
	if args.has("--boss"):
		await _test_boss()
		print("TEST DONE")
		get_tree().quit()
		return
	await shot("01_title")
	await _test_settings()
	G.start_run()
	await wait(1.4)
	await shot("02_floor1")
	bot = true
	await until(func(): return G.state != "play", 150.0)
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
	await until(func(): return G.state == "cleared" and G.chest_opened, 170.0)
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

	await until(func(): return G.floor_n >= 4 or G.state == "dead", 260.0)
	print("RUN floor=", G.floor_n, " state=", G.state, " hp=", G.player.hp, " ", G.stats, " equipped=", G.equipped)
	if G.state != "dead":
		# 포위 확인: 플레이어가 가만히 서 있으면(무적) 적들이 사방을 에워싸고, 토큰 2개만큼만 들어와 공격
		bot = false
		G.player.bot_move = Vector2.ZERO
		G.player.invuln = 99.0
		G.player.global_position = G.open_spot(G.player.global_position, 0.05) + Vector3(0, 0.05, 0)
		for e in G.enemies:
			if is_instance_valid(e) and not e.dead:
				e.alert(0.1)   # 포위 대형 확인: 모두 플레이어를 알아챈 상태로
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
		var loiter := 0
		var near_now := 0
		for e in G.enemies:
			if is_instance_valid(e) and e is Goblin:
				var dd2 := e.global_position.distance_to(G.player.global_position)
				if dd2 > 5.0:
					loiter += 1
				elif dd2 < 4.2:
					near_now += 1
		print("SURROUND enemies=", G.enemies.size(), " waiting_goblins=", waiting, " goblins front/side/back=", front, "/", side, "/", back, " max_attackers=", _max_atk, " max_tokens=", _max_tok, " melee_max=", _max_melee, " engaged_max=", _max_near, " (limit ", GameMain.ENGAGE_MAX, ") near_now=", near_now, " loiter_far=", loiter)
		G.cam_pitch = -0.62
		G.spring.spring_length = 6.8
		G.player.invuln = 0.0
		G.player.dodge_t = 0.0
		G.player.shield_up = false   # 수정 파편 방어막이 막지 않게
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
	await _quick_suite()
	print("OVERALL max_attackers=", _max_atk_all, " (tokens=", GameMain.ATTACK_TOKENS, ") melee_max=", _max_melee, " engaged_max=", _max_near, " min_time_scale=%.2f" % _min_ts)
	print("TEST DONE")
	get_tree().quit()



func _process(_d: float) -> void:
	if not no_map and G.state == "play" and G.floor_n != _map_floor and _intro_ok():
		_map_floor = G.floor_n
		_map_shot()
	if Time.get_ticks_msec() > _log_t:
		_log_t = Time.get_ticks_msec() + 5000
		var cd := G.chest.global_position.distance_to(G.player.global_position) if is_instance_valid(G.chest) else -1.0
		print("T%d %s floor=%d hp=%d stam=%.1f emp=%s %s pos=%s move=%s chest_d=%.1f bot=%s parry_on=%s" % [Time.get_ticks_msec() / 1000, G.state, G.floor_n, G.player.hp, G.player.stamina, G.player.empowered, G.stats, G.player.global_position.snapped(Vector3.ONE * 0.1), G.player.bot_move, cd, bot, G.player.parry_on])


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
	var melee := 0
	var near := 0
	for e2 in G.enemies:
		if not is_instance_valid(e2) or not (e2 is Goblin):
			continue
		var g2 := e2 as Goblin
		if not g2.dead:
			if g2.state == "wind" or g2.state == "approach":
				melee += 1
			if g2.engaged or (g2.has_token and (g2.state == "wind" or g2.state == "approach")):
				near += 1
	_max_melee = maxi(_max_melee, melee)
	_max_near = maxi(_max_near, near)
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
	if G.finisher_on:
		# 최종 공격 연타: 초당 약 mash_cps번
		if Time.get_ticks_msec() >= _mash_next:
			_mash_next = Time.get_ticks_msec() + int(1000.0 / mash_cps)
			p.press_attack()
			_mash_count += 1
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
		var b := e as Boss
		if b:
			_bot_boss(p, b)
	for c in G.world.get_children():
		var ar := c as Arrow
		if ar and not ar.deflected:
			var d := ar.global_position.distance_to(me)
			if not ar.yellow and d < Arrow.PARRY_R + ar.spd * (p.parry_startup() + 0.05):
				p.press_parry()
			elif ar.yellow and d < 4.5:
				var side := Vector3(-ar.vel.z, 0, ar.vel.x).normalized()
				p.press_dodge(side)
		var sw := c as SwordWave
		if sw:
			# 검기: 띠 안에 있고 가까이 오면 옆으로 구름
			var rel := p.global_position - sw.global_position
			rel.y = 0.0
			var ahead := rel.dot(sw.dir)
			var lat := (rel - sw.dir * ahead).length()
			if ahead > 0.0 and ahead < 3.2 and lat < SwordWave.LANE_W * 0.5 + 0.5:
				var sd := Vector3(-sw.dir.z, 0, sw.dir.x)
				if sd.dot(rel) < 0.0:
					sd = -sd
				p.press_dodge(sd)
	if parry_only:
		p.bot_move = Vector2.ZERO
		return
	# 공격 / 이동
	var t := G.nearest_enemy(p.global_position, 99.0, null)
	if t == null:
		p.bot_move = Vector2.ZERO
		return
	var dist := t.global_position.distance_to(p.global_position)
	var keep := 1.7 if t is Goblin else (2.4 if t is Boss else 1.4)
	# 사람처럼 마우스로 카메라를 목표 쪽으로 돌림(화면 고정이라 몸도 따라 돎)
	var to_t := t.global_position - p.global_position
	G.cam_yaw = lerp_angle(G.cam_yaw, atan2(-to_t.x, -to_t.z), 0.06)
	_go(p, t.global_position, keep)
	if dist < (3.3 if t is Boss else 2.3):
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
	G.ceiling_root.visible = false   # 위에서 내려다볼 때만 천장을 걷어 냄
	G.cam_pitch = -1.5
	await get_tree().process_frame
	G.cam_rig.position = Vector3(0, 1.1, 2.0)
	await get_tree().process_frame
	await shot("map_floor%d_%s" % [G.floor_n, G.dungeon.shape])
	print("MAP floor=", G.floor_n, " shape=", G.dungeon.shape, " size=", G.dungeon.gw * 2, "x", G.dungeon.gh * 2, "m floor_cells=", G.dungeon.floor_cells().size())
	G.ceiling_root.visible = true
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
	await _clear_and_center()
	var tg := _spawn_test(TwinGoblin.new(), 3.0) as TwinGoblin
	await wait(0.3)
	tg.atk_cd = 0.3
	tg.backdash_chance = 0.0   # 이 테스트는 2연속 베기만
	tg.wave_chance = 0.0
	_twin = tg
	_twin_hits.clear()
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


## 봇의 보스 대응: 빨간 단검은 패링, 노란 회전베기는 굴러서 피하고, 단검비 원 안이면 밖으로 구름, 난타는 매 타격 패링.
func _bot_boss(p: Player, b: Boss) -> void:
	var d := b.global_position.distance_to(p.global_position)
	var lead := p.parry_startup() + 0.07
	match b.state:
		"wind":
			var w: float = b.cur["w"]
			if b.cur["kind"] == "red":
				if b.time_to_hit() < lead and d < Boss.PARRY_REACH:
					p.press_parry()
			elif b.t > w - 0.2:
				var away := (p.global_position - b.global_position).normalized()
				p.press_dodge(away)
		"rain":
			# 단검비: 빨강(연속)은 첫 단검에 맞춰 패링, 노랑(일반)은 원 밖으로 구르기
			for r in b.rain_live:
				if not is_instance_valid(r) or not r.locked or r.resolved:
					continue
				var rel := Vector3(p.global_position.x - r.target.x, 0, p.global_position.z - r.target.z)
				if rel.length() > DaggerRain.HIT_R + 0.3:
					continue
				var th: float = r.hit_at - r.t
				if r.kind == "red":
					if th < lead and not _rain_pressed.has(r.get_instance_id()):
						_rain_pressed[r.get_instance_id()] = true
						p.press_parry()
				elif th < 0.3:
					p.press_dodge(rel.normalized() if rel.length() > 0.1 else Vector3.RIGHT)
		"charge":
			var th := b.time_to_hit()
			if th > lead + 0.1 and th < INF:
				_charge_armed = true
			elif th < lead and _charge_armed:
				_charge_armed = false
				if charge_mode == "parry":
					p.press_parry()
				elif charge_mode == "dodge":
					p.press_dodge(b._charge_dir.cross(Vector3.UP))
		"barrage":
			if b.time_to_hit() < lead and _barrage_pressed != b.bi and not skip_barrage.has(b.bi):
				_barrage_pressed = b.bi
				p.press_parry()


func _quick_suite() -> void:
	await _test_twin()
	await _test_twin_wave()
	await _test_archer_laser()
	await _test_slow_chain()
	await _test_burst_pos()
	await _test_heavy_armor()
	await _test_mob()
	await _test_sight()
	await _test_damage()
	await _test_charge_parry()
	await _test_heavy_charge()
	await _test_relics()
	await _test_archer_aim()
	await _test_start_setup()
	await _test_prep()


## 떼로 몰려오지 않는지: 근접 적 7마리를 한꺼번에 풀어 두고 10초 동안 지켜봄(플레이어는 가만히, 무적)
func _test_mob() -> void:
	await _clear_and_center()
	var p := G.player
	p.invuln = 99.0
	var pp := p.global_position
	var made := 0
	for i in 24:
		if made >= 7:
			break
		var a := i * TAU / 24.0 * 7.0
		var c := pp + Vector3(sin(a), 0, cos(a)) * randf_range(5.0, 9.0)
		if not G.inside_room(c) or G.hits_pillar(c):
			continue
		var g: Goblin = TwinGoblin.new() if made % 3 == 2 else Goblin.new()
		G.world.add_child(g)
		g.global_position = Vector3(c.x, 0, c.z)
		g.call("setup_floor", 6)
		G.enemies.append(g)
		g.active = true
		g.alerted = true
		made += 1
	_max_melee = 0
	_max_near = 0
	var close_max := 0
	var attackers_seen := {}
	var t_end := Time.get_ticks_msec() + 10000
	var shot_done := false
	while Time.get_ticks_msec() < t_end:
		var close := 0
		for e in G.enemies:
			if is_instance_valid(e) and not e.dead:
				if e.global_position.distance_to(p.global_position) < 4.0 and not (e is TwinGoblin and (e as TwinGoblin).state in ["wave", "backdash"]):
					close += 1
				if e is Goblin and (e as Goblin).state == "wind":
					attackers_seen[e.get_instance_id()] = true
		close_max = maxi(close_max, close)
		if not shot_done and Time.get_ticks_msec() > t_end - 5000:
			shot_done = true
			var sl: float = G.spring.spring_length
			G.spring.spring_length = 15.0
			G.cam_pitch = -1.45
			await wait(0.3)
			await shot("19b_mob_spacing")
			G.spring.spring_length = sl
			G.cam_pitch = -0.62
		await get_tree().process_frame
	print("MOB goblins=", made, " melee_attacking_max=", _max_melee, " engaged_max=", _max_near, " (limit ", GameMain.ENGAGE_MAX, ") within_4m_max=", close_max, " different_attackers=", attackers_seen.size(), " hp_lost_if_not_invuln=n/a")
	for e in G.enemies.duplicate():
		G.enemies.erase(e)
		if is_instance_valid(e):
			e.queue_free()
	G.token_holders.clear()
	p.invuln = 0.0


## 출발 준비: 시작 층·시작 유물을 고르고 시작하면 그대로 적용되는지(칸 수가 줄면 넘치는 유물은 빠짐)
func _test_start_setup() -> void:
	bot = false
	G.show_title()
	await wait(0.3)
	G.hud._title_set_floor(10)
	# 발동 유물 3개를 차례로 → 2개 제한이라 먼저 고른 고대의 종이 빠짐. 그다음 지속 유물 하나(10층 = 3칸)
	for id in ["bell", "pocket_watch", "crit_shield", "black_heart"]:
		G.hud._title_toggle_relic(id)
	var sel := G.hud.title_relics.duplicate()
	await wait(0.2)
	await shot("01c_title_setup")
	G.hud._title_set_floor(5)
	var trimmed := G.hud.title_relics.duplicate()
	G.hud._title_set_floor(15)
	G.hud._title_toggle_relic("crit_shield")
	G.hud._title_toggle_relic("crystal")
	var sel15 := G.hud.title_relics.duplicate()
	G.hud._title_set_floor(10)
	G.start_run()
	await wait(0.8)
	print("START_SETUP floor=", G.floor_n, " boss_floor=", G.is_boss_floor(), " owned=", G.owned, " equipped=", G.equipped, " slots_open=", G.slots_open, " picked_at_10F(bell,watch,shield,heart)=", sel, " trimmed_at_5F=", trimmed, " at_15F=", sel15)
	await shot("01d_start_floor10")
	G.hud.title_floor = 1
	G.hud.title_relics.clear()


func _equip_test(ids: Array) -> void:
	G.slots_open = 4
	G.owned.clear()
	G.equipped = ["", "", "", ""]
	for i in ids.size():
		G.owned.append(ids[i])
		G.equipped[i] = ids[i]
	G._relics_changed()


## 시야: 등 돌린 적은 8m 앞에 있어도 못 알아채고, 돌아보면 "!"를 띄운 뒤 공격을 시작함
func _test_sight() -> void:
	await _clear_and_center()
	var p := G.player
	p.invuln = 99.0
	var g := _spawn_test(Goblin.new(), 8.0) as Goblin
	g.alerted = false
	g.react_t = 0.0
	var pp := p.global_position
	var to := pp - g.global_position
	g.rotation.y = atan2(to.x, to.z)   # 플레이어 반대쪽을 봄
	g.home = g.global_position + (g.global_position - pp).normalized() * 3.0
	g._idle_target = g.home
	g._idle_t = 99.0
	await wait(1.2)
	var unseen := not g.alerted
	var d := g.global_position.distance_to(p.global_position)
	var tok_before := g.wants_token()
	g._idle_target = g.global_position   # 멈춰 서서
	G.cam_yaw = atan2(-(g.global_position - pp).x, -(g.global_position - pp).z)
	g.rotation.y = atan2(-to.x, -to.z)   # 플레이어 쪽을 봄
	await until(func(): return g.alerted, 2.0)
	await wait(0.15)
	await shot("26_sight_alert")
	var react := g.react_t > 0.0
	await until(func(): return g.state == "wind" or g.state == "approach", 5.0)
	print("SIGHT back_turned d=%.1f unseen=%s wants_token_before=%s | turned: alerted=%s react_pause=%s then_attacks=%s hp_label='%s'" % [d, unseen, tok_before, g.alerted, react, g.state, g.hp_lbl.text])
	G.enemies.erase(g)
	g.queue_free()
	p.invuln = 0.0


## 대미지: 평타 2 / 강화 평타 4 / 검은 심장 강화 평타 6
func _test_damage() -> void:
	await _clear_and_center()
	_equip_test([])
	var p := G.player
	p.invuln = 99.0
	var g := _spawn_test(Goblin.new(), 1.6) as Goblin
	g.hp = 500
	g.max_hp = 500
	g.atk_cd = 99.0
	await wait(0.2)
	var res := []
	for mode in ["normal", "big", "big_bh"]:
		if mode == "big_bh":
			_equip_test(["black_heart"])
		g.stun = 0.0
		g.global_position = p.global_position + Vector3(-sin(G.cam_yaw), 0, -cos(G.cam_yaw)) * 1.6
		p.set_empowered(mode != "normal")
		var got: Array[int] = []
		for k in 6:
			g.stun = 0.0
			g.global_position = p.global_position + Vector3(-sin(G.cam_yaw), 0, -cos(G.cam_yaw)) * 1.6
			p.set_empowered(mode != "normal")
			var h0 := g.hp
			p.atk_t = -1.0
			p.press_attack()
			await wait(0.45)
			got.append(h0 - g.hp)
		res.append("%s=%s(%d~%d)" % [mode, str(got), got.min(), got.max()])
	await shot("27_damage_numbers")
	print("DAMAGE ", " ".join(res), " (ranges normal 8~12, big 17~23, big_bh 27~33) hp_label='", g.hp_lbl.text, "'")
	_equip_test([])
	G.enemies.erase(g)
	g.queue_free()
	p.invuln = 0.0


## 차징 패링: 우클릭을 0.8초 넘게 누르고 있다가 베기 직전에 떼면 차징 패링 → 다음 평타가 회전베기(대미지 5, 둘레 전체)
func _test_charge_parry() -> void:
	await _clear_and_center()
	_equip_test(["pocket_watch"])
	var p := G.player
	p.hp = 99
	var g := _spawn_test(Goblin.new(), 2.2) as Goblin
	g.hp = 400
	g.max_hp = 400
	g.yellow_chance = 0.0
	var back := Goblin.new()   # 플레이어 뒤쪽에 하나 더(회전베기가 뒤까지 닿는지)
	G.world.add_child(back)
	back.global_position = p.global_position - (g.global_position - p.global_position).normalized() * 1.8
	back.call("setup_floor", 5)
	back.hp = 400
	back.max_hp = 400
	G.enemies.append(back)
	back.active = true
	back.alerted = true
	back.atk_cd = 99.0
	p.hold_parry()
	p.bot_hold = true
	await wait(0.5)
	var not_yet := not p.charged
	await until(func(): return p.charged, 1.5)
	await wait(0.1)
	await shot("28_charging")
	var t_charge := p.charge_t
	await until(func(): return g.state == "wind" and g.kind == "red", 8.0)
	await until(func(): return g.t >= g.wind_dur() - 0.12, 2.0)
	p.bot_hold = false
	var par0: int = G.stats["parry"]
	var hp0 := p.hp
	await until(func(): return g.state != "wind", 1.0)
	await wait(0.05)
	var ok: bool = G.stats["parry"] > par0 and p.last_parry_charged
	await shot("29_charge_parried")
	var spin := p.spin_ready
	var h_front := g.hp
	var h_back := back.hp
	await wait(0.2)
	p.press_attack()
	await wait(0.5)
	await shot("30_spin_slash")
	print("CHARGE_PARRY charged_at=%.2f not_charged_at_0.5=%s success=%s hp_lost=%d spin_ready=%s spin_dmg front=%d back=%d watch=%d/5" % [t_charge, not_yet, ok, hp0 - p.hp, spin, h_front - g.hp, h_back - back.hp, G.watch_count])
	# 0.6초 전에 떼면 차징 없이, 떼는 순간 일반 패링이 나감(겹치지 않음)
	await wait(0.6)
	g.yellow_chance = 0.0
	g.atk_cd = 0.0
	await until(func(): return g.state == "wind" and g.kind == "red" and g.t >= g.wind_dur() - 0.45, 8.0)
	p.hold_parry()
	p.bot_hold = true
	await until(func(): return g.t >= g.wind_dur() - 0.1 or g.state != "wind", 1.0)
	var held := p.charge_t
	var was_charged := p.charged
	var win_before_release := p.parry_on
	var par1: int = G.stats["parry"]
	p.bot_hold = false
	await wait(0.02)
	var fired := p.parry_on
	await until(func(): return g.state != "wind", 1.0)
	await wait(0.05)
	print("TAP_PARRY held=%.2f charged=%s window_before_release=%s normal_fired_on_release=%s parried=%s charged_parry=%s" % [held, was_charged, win_before_release, fired, G.stats["parry"] > par1, p.last_parry_charged])
	for e in [g, back]:
		G.enemies.erase(e)
		e.queue_free()
	_equip_test([])


## 회심의 방패 + 차징 패링으로 강공격 받아내기: 고블린 회전베기 / 쌍칼 검기 튕겨내기 / 궁수 노란 화살 되받아치기
func _test_heavy_charge() -> void:
	await _clear_and_center()
	_equip_test(["crit_shield"])
	var p := G.player
	p.hp = 99
	# ① 고블린 회전베기
	var g := _spawn_test(Goblin.new(), 2.2) as Goblin
	g.hp = 400
	g.max_hp = 400
	g.yellow_chance = 1.0
	p.hold_parry()
	p.bot_hold = true
	await until(func(): return g.state == "wind" and g.kind == "yellow", 8.0)
	await until(func(): return g.t >= g.wind_dur() - 0.12, 3.0)
	p.bot_hold = false
	var hp0 := p.hp
	await until(func(): return g.state != "wind", 1.0)
	await wait(0.05)
	print("HEAVY_CHARGE goblin_spin: parried=%s hp_lost=%d goblin_stun=%.1f" % [p.last_parry_charged and hp0 == p.hp, hp0 - p.hp, g.stun])
	G.enemies.erase(g)
	g.queue_free()
	# ② 쌍칼 검기 → 튕겨서 되돌아가며 쌍칼 고블린(과 길 위의 고블린)을 벰
	await _clear_and_center()
	var tg := _spawn_test(TwinGoblin.new(), 7.0) as TwinGoblin
	tg.hp = 400
	tg.max_hp = 400
	var mid := Goblin.new()   # 검기가 되돌아가는 길 위에 서 있는 고블린
	G.world.add_child(mid)
	mid.global_position = p.global_position + (tg.global_position - p.global_position) * 0.6 + Vector3(0.3, 0, 0)
	mid.call("setup_floor", 5)
	mid.hp = 400
	mid.max_hp = 400
	G.enemies.append(mid)
	mid.active = true
	mid.alerted = true
	mid.atk_cd = 99.0
	tg.wave_chance = 1.0
	p.hold_parry()
	p.bot_hold = true
	await wait(0.9)
	tg._start_wave()
	await until(func(): return _find_wave() != null, 4.0)
	var wv: SwordWave = _find_wave()
	await until(func(): return not is_instance_valid(wv) or Vector3(wv.global_position.x, 0, wv.global_position.z).distance_to(p.global_position) < 4.2, 3.0)
	p.bot_hold = false
	hp0 = p.hp
	await until(func(): return not is_instance_valid(wv) or wv.reflected, 1.0)
	var refl := is_instance_valid(wv) and wv.reflected
	await wait(0.12)
	await shot("31_wave_reflect")
	await until(func(): return not is_instance_valid(wv), 3.0)
	print("HEAVY_CHARGE twin_wave: reflected=%s hp_lost=%d twin_dmg=%d goblin_on_path_dmg=%d" % [refl, hp0 - p.hp, 400 - tg.hp, 400 - mid.hp])
	for e in [tg, mid]:
		G.enemies.erase(e)
		e.queue_free()
	# ③ 궁수 노란 화살 → 훨씬 빠르게 쏜 궁수에게만
	await _clear_and_center()
	var a := _spawn_test(Archer.new(), 7.5) as Archer
	a.hp = 400
	a.max_hp = 400
	var other := Goblin.new()   # 근처 다른 적은 맞지 않아야 함
	G.world.add_child(other)
	other.global_position = a.global_position + Vector3(1.6, 0, 0)
	other.call("setup_floor", 5)
	other.hp = 400
	other.max_hp = 400
	G.enemies.append(other)
	other.active = true
	other.alerted = true
	other.atk_cd = 99.0
	a.yellow_chance = 1.0
	a.kind = "red"
	a.shoot_cd = 0.0
	p.hold_parry()
	p.bot_hold = true
	await until(func(): return _find_arrow(true) != null, 8.0)
	var ar: Arrow = _find_arrow(true)
	var aim_dur := a.wind()
	await until(func(): return not is_instance_valid(ar) or ar.global_position.distance_to(p.chest()) < Arrow.PARRY_R + ar.spd * 0.18, 3.0)
	p.bot_hold = false
	hp0 = p.hp
	await until(func(): return not is_instance_valid(ar) or ar.deflected, 1.0)
	var back_spd := ar.spd if is_instance_valid(ar) else 0.0
	await wait(0.6)
	print("HEAVY_CHARGE archer_yellow: aim_time=%.2f deflected_speed=%.0f hp_lost=%d archer_dmg=%d other_dmg=%d" % [aim_dur, back_spd, hp0 - p.hp, 400 - a.hp, 400 - other.hp])
	# 방패가 없으면 노란 공격은 차징 패링으로도 못 받음
	for e in [a, other]:
		G.enemies.erase(e)
		e.queue_free()
	_equip_test([])
	await _clear_and_center()
	var g2 := _spawn_test(Goblin.new(), 2.2) as Goblin
	g2.yellow_chance = 1.0
	p.hold_parry()
	p.bot_hold = true
	await until(func(): return g2.state == "wind" and g2.kind == "yellow", 8.0)
	await until(func(): return g2.t >= g2.wind_dur() - 0.12, 3.0)
	p.bot_hold = false
	p.invuln = 0.0
	hp0 = p.hp
	await until(func(): return g2.state != "wind", 1.0)
	await wait(0.05)
	print("HEAVY_CHARGE no_shield goblin_spin: hp_lost=%d (expect 2)" % (hp0 - p.hp))
	G.enemies.erase(g2)
	g2.queue_free()


## 유물: 고대의 종(충격파 2) · 수정 파편(한 번 막고 10초 뒤 재생) · 회중시계(E: 넓은 범위 3초 어질어질) · 발동/지속 2개 제한 · 슈퍼아머 주황 테두리
func _test_relics() -> void:
	await _clear_and_center()
	var p := G.player
	p.hp = 99
	# 종류 제한
	_equip_test([])
	G.owned.assign(["bell", "pocket_watch", "crit_shield", "black_heart", "crystal"])
	G.slots_open = 4
	G.equip("bell", 0)
	G.equip("pocket_watch", 1)
	G.equip("crit_shield", 2)   # 발동 3개째 → 안 됨
	var blocked := G.equipped[2] == ""
	G.equip("black_heart", 2)
	G.equip("crystal", 3)
	print("RELIC_CAPS third_active_blocked=", blocked, " equipped=", G.equipped)
	await wait(0.3)
	await shot("32_relic_slots_hud")
	G.hud.open_inventory()
	await wait(0.3)
	await shot("33_inventory_4slots")
	print("INVENTORY_DMG\n", G.hud.inventory.dmg_lbl.text)
	G.hud.close_inventory()
	# 수정 파편
	await wait(0.2)
	var hp0 := p.hp
	p.invuln = 0.0
	p.dodge_t = 0.0
	var up0 := p.shield_up
	p.hurt(p.global_position + Vector3(1, 0, 0), 2)
	var blocked_hit := p.hp == hp0 and not p.shield_up
	await wait(0.6)
	p.invuln = 0.0
	p.hurt(p.global_position + Vector3(1, 0, 0), 1)
	var second := hp0 - p.hp
	p.shield_t = 0.05
	await wait(0.2)
	print("CRYSTAL shield_up_at_start=%s first_hit_blocked=%s second_hit_dmg=%d regen_after_timer=%s regen_time=%.0f" % [up0, blocked_hit, second, p.shield_up, Relics.SHARD_REGEN])
	# 고대의 종
	var gs: Array[Goblin] = []
	for i in 3:
		var g := Goblin.new()
		G.world.add_child(g)
		var a := i * TAU / 3.0
		g.global_position = p.global_position + Vector3(sin(a), 0, cos(a)) * 2.5
		g.call("setup_floor", 5)
		g.hp = 300
		g.max_hp = 300
		g.atk_cd = 99.0
		G.enemies.append(g)
		g.active = true
		g.alerted = true
		gs.append(g)
	await wait(0.2)
	G.on_parry(p.chest())
	await wait(0.1)
	var bell := []
	for g in gs:
		bell.append(300 - g.hp)
	# 회중시계: 차징 패링 5번 → E
	G.watch_count = Relics.WATCH_NEED
	await wait(0.1)
	await shot("34_watch_ready")
	G.use_watch()
	await wait(0.1)
	var st := []
	for g in gs:
		st.append(snappedf(g.stun, 0.1))
	await shot("35_watch_used")
	print("BELL dmg_each=", bell, " | WATCH stun_each=", st, " count_after=", G.watch_count)
	# 슈퍼아머 주황 테두리(강공격 준비 중): 다른 적을 치우고 효과가 가라앉은 뒤 한 마리만
	for k in [1, 2]:
		G.enemies.erase(gs[k])
		gs[k].queue_free()
	gs.resize(1)
	await wait(3.2)
	gs[0].global_position = p.global_position + Vector3(-sin(G.cam_yaw), 0, -cos(G.cam_yaw)) * 3.0
	gs[0].armor = "super"   # 기 모으는 빛 없이 테두리만 보이게
	gs[0].atk_cd = 99.0
	await wait(0.3)
	await shot("36a_outline_plain")
	gs[0].armor = ""
	gs[0].stun = 0.0
	gs[0].yellow_chance = 1.0
	gs[0].kind = "red"
	gs[0]._start_wind()
	await wait(0.3)
	var on := gs[0]._outline_on
	await shot("36_super_armor_outline")
	await until(func(): return gs[0].state != "wind", 3.0)
	await wait(0.05)
	print("ARMOR_OUTLINE during_heavy=", on, " after=", gs[0]._outline_on)
	for g in gs:
		G.enemies.erase(g)
		g.queue_free()
	_equip_test([])


## 해골 궁수: 빨간 화살은 지금 위치를 겨눔(예측 없음, 조금 느리게) · 노란 화살은 오래 모았다가(1.5초) 조금 빠르게
func _test_archer_aim() -> void:
	await _clear_and_center()
	var p := G.player
	p.invuln = 99.0
	var a := _spawn_test(Archer.new(), 8.0) as Archer
	a.yellow_chance = 0.0
	p.bot_move = Vector2(1, 0)   # 옆으로 걷는 중
	await until(func(): return a.state == "aim", 8.0)
	await wait(0.3)
	var to_now := (p.chest() - a._muzzle()).normalized()
	var off_deg := rad_to_deg(a.aim_dir.angle_to(to_now))
	var red_spd := a._arrow_spd()
	p.bot_move = Vector2.ZERO
	await until(func(): return a.state != "aim", 3.0)
	a.kind = "yellow"
	print("ARCHER_AIM red: aim_off_from_current_pos=%.1fdeg speed=%.1f wind=%.2f | yellow: wind=%.2f speed=%.1f (base %.1f)" % [off_deg, red_spd, Archer.WIND, Archer.WIND_YELLOW, a._arrow_spd(), a.arrow_speed])
	G.enemies.erase(a)
	a.queue_free()
	p.invuln = 0.0


## 강공격 중인 고블린·쌍칼 고블린은 슈퍼아머: 강화 평타급으로 맞아도 피해만 받고 끊기지 않음
func _test_heavy_armor() -> void:
	await _clear_and_center()
	var g := _spawn_test(Goblin.new(), 3.0) as Goblin
	await wait(0.3)
	g.hp = 20
	g.kind = "red"
	g.yellow_chance = 1.0
	g._start_wind()
	await wait(0.3)
	var h0 := g.hp
	g.take_damage(2, Vector3.FORWARD, true)
	g.stun_for(3.0)
	await wait(0.05)
	print("HEAVY_ARMOR goblin: kind=", g.kind, " armor=", g.armor_now(), " state=", g.state, " hp ", h0, "->", g.hp, " stun=%.2f dizzy=%s" % [g.stun, g.stun_lbl.visible])
	await shot("19_goblin_heavy_super_armor")
	G.enemies.erase(g)
	g.queue_free()
	var tg := _spawn_test(TwinGoblin.new(), 6.0) as TwinGoblin
	await wait(0.3)
	tg.hp = 20
	tg._start_wave()
	await wait(0.3)
	h0 = tg.hp
	tg.take_damage(2, Vector3.FORWARD, true)
	tg.stun_for(3.0)
	await wait(0.05)
	print("HEAVY_ARMOR twin wave: armor=", tg.armor_now(), " state=", tg.state, " hp ", h0, "->", tg.hp, " stun=%.2f" % tg.stun)
	# 평소(빨간 베기)에는 아머 없음
	await until(func(): return tg.state != "wave", 4.0)
	print("HEAVY_ARMOR twin normal: armor='", tg.armor_now(), "' state=", tg.state)
	G.enemies.erase(tg)
	tg.queue_free()


## 다른 적을 모두 치우고, 플레이어를 가장 넓게 트인 칸 한가운데로(카메라가 벽에 눌리지 않게).
func _clear_and_center() -> void:
	await until(func(): return G._intro <= 0.0, 5.0)
	for e in G.enemies.duplicate():
		G.enemies.erase(e)
		if is_instance_valid(e):
			e.queue_free()
	G.token_holders.clear()
	var best_c = null
	var best_o := -1
	for c in G.dungeon.floor_cells():
		var o: int = G.dungeon.openness(c, 2)
		if o > best_o:
			best_o = o
			best_c = c
	G.player.global_position = G.dungeon.center(best_c) + Vector3(0, 0.05, 0)
	G.player.hp = 99
	await wait(0.2)


## 화면 앞쪽 dist m에 적을 세움(5층 기준 능력치).
func _spawn_test(e: Enemy, dist: float) -> Enemy:
	# 빈 바닥이 dist m 이어지는 방향을 찾아 카메라도 그쪽을 보게 함
	var pp := G.player.global_position
	var spot := pp + Vector3(0, 0, -dist)
	for i in 16:
		var a := G.cam_yaw + i * TAU / 16.0
		var dir := Vector3(-sin(a), 0, -cos(a))
		var c := pp + dir * dist
		if G.inside_room(c) and not G.hits_pillar(c) and G.dungeon.has_clear_path(pp, c, 0.6):
			spot = c
			G.cam_yaw = a
			break
	G.world.add_child(e)
	e.global_position = Vector3(spot.x, 0, spot.z)
	e.call("setup_floor", 5)
	G.enemies.append(e)
	e.active = true
	e.alerted = true   # 테스트용: 바로 싸움(시야 테스트는 따로)
	return e


func _find_arrow(yellow: bool) -> Arrow:
	for c in G.world.get_children():
		if c is Arrow and (c as Arrow).yellow == yellow and not (c as Arrow).deflected:
			return c
	return null


func _find_wave() -> SwordWave:
	for c in G.world.get_children():
		if c is SwordWave:
			return c
	return null


## 쌍칼 고블린 검기: ① 멀리서 검기(봇이 굴러 피함) ② 가만히 맞기(2 피해) ③ 붙어 있을 때 뒤로 고속 이동 후 검기
func _test_twin_wave() -> void:
	var p := G.player
	await _clear_and_center()
	var tg := _spawn_test(TwinGoblin.new(), 8.0) as TwinGoblin
	tg.atk_cd = 99.0
	parry_only = true
	bot = true
	await wait(0.4)
	tg._start_wave()
	await wait(0.75)
	await shot("16_twin_wave_lane")
	var lane_len := tg.wave_len
	var hp0 := p.hp
	await until(func(): return _find_wave() != null, 2.0)
	await wait(0.12)
	await shot("17_twin_wave_fly")
	await until(func(): return _find_wave() == null, 3.0)
	print("TWIN_WAVE dodge: lane_len=%.1f d=%.1f hp_lost=%d" % [lane_len, tg.global_position.distance_to(p.global_position), hp0 - p.hp])
	# 가만히 서 있으면 맞아야 함
	bot = false
	p.bot_move = Vector2.ZERO
	p.invuln = 0.0
	await wait(1.0)
	tg.atk_cd = 99.0
	tg.state = "wait"
	tg._start_wave()
	hp0 = p.hp
	await until(func(): return _find_wave() != null, 2.0)
	await until(func(): return _find_wave() == null, 3.0)
	print("TWIN_WAVE stand: hp_lost=%d (expect %d)" % [hp0 - p.hp, SwordWave.DMG])
	# 붙어 있을 때: 뒤로 고속 이동 → 검기
	await wait(1.0)
	p.invuln = 0.0
	tg.state = "wait"
	tg.atk_cd = 99.0
	tg.global_position = G.open_spot(p.global_position + Vector3(-sin(G.cam_yaw), 0, -cos(G.cam_yaw)) * 2.0, 0.05)
	await wait(0.2)
	var d0 := tg.global_position.distance_to(p.global_position)
	bot = true
	tg._start_backdash()
	await wait(0.12)
	await shot("18_twin_backdash")
	await until(func(): return tg.state == "wave", 1.0)
	var d1 := tg.global_position.distance_to(p.global_position)
	await wait(0.6)
	await shot("19_twin_backdash_lane")
	hp0 = p.hp
	await until(func(): return _find_wave() != null, 2.0)
	await until(func(): return _find_wave() == null, 3.0)
	print("TWIN_BACKDASH d_before=%.1f d_after_dash=%.1f wave_state_reached=%s hp_lost=%d" % [d0, d1, d1 > d0 + 2.0, hp0 - p.hp])
	# 확률 확인: 멀리서 차례를 받을 때 / 붙어서 공격할 때
	var far := 0
	var near := 0
	var n := 2000
	for i in n:
		if randf() < tg.wave_chance:
			far += 1
		if randf() < tg.backdash_chance:
			near += 1
	print("TWIN_WAVE chances far=%.3f near=%.3f (goblin heavy=%.2f) sample far=%d near=%d of %d" % [tg.wave_chance, tg.backdash_chance, Goblin.HEAVY_CHANCE, far, near, n])
	parry_only = false
	bot = false


## 궁수 레이저: 겨누는 동안 레이저가 보이고, 화살이 정확히 그 선을 따라 날아가는지(빨강 → 패링, 노랑 → 회피).
func _test_archer_laser() -> void:
	var p := G.player
	await _clear_and_center()
	for yellow in [false, true]:
		var a := _spawn_test(Archer.new(), 9.0) as Archer
		a.max_hp = 99   # 되돌아온 화살에 쓰러지지 않게(테스트용)
		a.hp = 99
		a.shoot_cd = 99.0
		a.yellow_chance = 1.0 if yellow else 0.0
		parry_only = true
		bot = true
		await wait(0.5)
		a.grant_token()
		await wait(0.55)
		await shot("15_archer_laser_yellow" if yellow else "15_archer_laser")
		var laser_len: float = a.laser._len if is_instance_valid(a.laser) else -1.0
		var dir := a.aim_dir
		await until(func():
			for c in G.world.get_children():
				if c is Arrow:
					return true
			return false, 1.5)
		var ang := -1.0
		for c in G.world.get_children():
			if c is Arrow:
				ang = rad_to_deg((c as Arrow).vel.normalized().angle_to(dir))
		var hp0 := p.hp
		await wait(1.2)
		print("ARCHER_LASER kind=%s laser_len=%.1f arrow_vs_laser_deg=%.2f laser_gone=%s hp_lost=%d" % ["yellow" if yellow else "red", laser_len, ang, not is_instance_valid(a.laser), hp0 - p.hp])
		G.enemies.erase(a)
		a.queue_free()
	parry_only = false
	bot = false


## 연속 패링 슬로우: 0.5초 간격으로 세 번 패링하면 슬로우가 점점 약하고 짧아져야 함.
func _test_slow_chain() -> void:
	var p := G.player
	bot = false
	p.bot_move = Vector2.ZERO
	await wait(1.5)
	var mins := []
	var totals := []
	for i in 3:
		p.parry_cd = 0.0
		p.press_parry()
		await until(func(): return p.parry_active(), 1.0)
		var ok := p.try_parry(p.global_position + Vector3(0, 0.8, -2.0))
		if not ok:
			print("SLOW_CHAIN parry failed at ", i)
		mins.append(snappedf(G._slow_min, 0.01))
		totals.append(snappedf(G._slow_total, 0.01))
		await wait(0.5)
	print("SLOW_CHAIN slow_min=", mins, " total_s=", totals, " (first parry was 0.45 / 1.0s before)")
	await wait(1.0)


## 보스전 전체: 10층 → 등장 → 근접·원거리 패턴 → 분노 → 난타(패링만) → 최종 공격 실패 → 재기 → 다시 쓰러뜨려 최종 공격 성공 → 11층.
func _test_boss() -> void:
	var p := G.player
	no_map = true
	G.start_run()
	await wait(0.5)
	G.debug_goto_floor(10)
	await wait(0.6)
	await shot("20_boss_banner")
	var b := G.boss
	print("BOSS floor=", G.floor_n, " shape=", G.dungeon.shape, " hp=", b.max_hp, " is_boss_floor=", G.is_boss_floor())
	await until(func(): return b.state == "intro" and b.t > 0.6, 6.0)
	await shot("21_boss_intro")
	await until(func(): return b.state == "chase", 4.0)
	p.hp = 99
	# 정면 모습
	b.action_cd = 9.0
	b.speed = 0.0
	b._flit_cd = 99.0
	var bf := Vector3(-sin(b.rotation.y), 0, -cos(b.rotation.y))
	p.global_position = b.global_position + bf * 6.0 + Vector3(0, 0.05, 0)
	G.cam_yaw = atan2(bf.x, bf.z)
	G.cam_pitch = -0.3
	await wait(0.6)
	await shot("21b_boss_front")
	G.cam_pitch = -0.62
	b.speed = 3.3
	b.action_cd = 0.5
	b._flit_cd = 0.5
	bot = true
	# 원거리 패턴 확인: 단검 투척(레이저) → 그림자 단검비
	b._start_throw()
	await wait(0.6)
	await shot("22_boss_throw_lasers")
	await until(func(): return b.state != "throw", 3.0)
	var t_after := Time.get_ticks_msec()
	var st_after := b.state
	await until(func(): return b.state != "aftercast", 3.0)
	print("BOSS_AFTER_THROW state_after_throw=", st_after, " pause_ms=", Time.get_ticks_msec() - t_after, " next=", b.state)
	await until(func(): return b.state != "throw" and b.state != "step", 3.0)
	await until(func(): return b.state == "chase" or b.state == "recover", 5.0)
	var hp_r := p.hp
	var par_r: int = G.stats["parry"]
	b._start_rain()
	var amb_dark := 1.0
	var shots_r := 0
	var seen_hidden := true
	var max_live := 0
	var t_rain := Time.get_ticks_msec()
	while b.state == "rain" and Time.get_ticks_msec() - t_rain < 30000:
		amb_dark = minf(amb_dark, G.env.ambient_light_energy)
		if b.vis.visible:
			seen_hidden = false
		max_live = maxi(max_live, b.rain_live.size())
		for r in b.rain_live:
			if is_instance_valid(r) and r.locked and shots_r == 0 and r.t > r.hit_at - 0.3:
				shots_r += 1
				shot("23_boss_rain_warn")
			if is_instance_valid(r) and shots_r == 1 and r.landed >= 6:
				shots_r += 1
				shot("23b_boss_rain_land")
			if is_instance_valid(r) and r.kind == "red" and shots_r == 2 and r.layer == 1 and r.t > r.hit_at - 0.6:
				shots_r += 1
				shot("23c_boss_rain_double")
		await get_tree().process_frame
	print("BOSS_RAIN sets=", b.rain_log, " boss_hidden_whole_time=", seen_hidden, " ambient_min=%.2f" % amb_dark, " max_rings_at_once=", max_live, " parried=", G.stats["parry"] - par_r, " hp_lost_in_rain=", hp_r - p.hp, " state_after=", b.state, " ambient_after=%.2f" % G.env.ambient_light_energy)
	await until(func(): return b.state != "step", 2.0)
	# 거리 두기: 붙어 있다가 뒤로 크게 빠진 뒤 원거리 공격
	await until(func(): return b.state == "chase" or b.state == "recover", 8.0)
	bot = false
	var cf := Vector3(-sin(G.cam_yaw), 0, -cos(G.cam_yaw))
	b.global_position = p.global_position + cf * 2.6
	b.global_position.y = 0.0
	var d_r0 := b.global_position.distance_to(p.global_position)
	b._start_retreat()
	var r_next := b._retreat_next
	await wait(0.2)
	await shot("23b_boss_retreat")
	await until(func(): return b.state != "retreat", 2.0)
	print("BOSS_RETREAT d_before=%.1f d_after=%.1f next=%s state_after=%s armor_during=super" % [d_r0, b.global_position.distance_to(p.global_position), r_next, b.state])
	bot = true
	# 장거리 돌진: 패링 / 옆으로 구르기 / 가만히 서 있기
	for mode in ["parry", "dodge", "stand"]:
		await until(func(): return (b.state == "chase" or b.state == "recover") and b.stun <= 0.0, 10.0)
		charge_mode = mode
		var mid := Vector3.ZERO
		var cells: Array = G.dungeon.floor_cells()
		for c in cells:
			mid += G.dungeon.center(c)
		mid /= cells.size()
		mid.y = 0.0
		p.global_position = mid + Vector3(0, 0.05, 4.5)
		G.cam_yaw = 0.0
		b.global_position = mid + Vector3(0, 0, -4.5)
		var hp_c := p.hp
		var par_c: int = G.stats["parry"]
		b._start_charge(1)
		if mode == "parry":
			await wait(0.75)
			await shot("23c_boss_charge_lane")
			# 슈퍼아머: 피해는 들어가지만 어질어질·경직은 없음
			var hb := b.hp
			b.stun_for(5.0)
			b.take_damage(2, Vector3.FORWARD, true)
			print("ARMOR super: armor=", b.armor_now(), " state=", b.state, " hp ", hb, "->", b.hp, " stun=", b.stun, " dizzy_label=", b.stun_lbl.visible)
		await until(func(): return b.time_to_hit() < 0.05, 3.0)
		if mode == "parry":
			await wait(0.03)
			await shot("23d_boss_charge_hit")
		await until(func(): return b.state != "charge", 4.0)
		print("BOSS_CHARGE mode=%s parried=%d hp_lost=%d stop=%.1f" % [mode, G.stats["parry"] - par_c, hp_c - p.hp, b._charge_stop])
	charge_mode = "parry"
	p.hp = 99
	# 근접 싸움(봇이 패링·회피·반격). 너무 오래 걸리면 체력을 줄여 난타로 넘김
	var seen := {}
	var t_end := Time.get_ticks_msec() + 185000
	var parry0: int = G.stats["parry"]
	var hp0 := p.hp
	var flits := 0
	var offbeats := 0
	var was_offbeat := false
	var was_dash := false
	while Time.get_ticks_msec() < t_end and b.state != "barrage":
		if b._dash_t > 0.0 and not was_dash:
			flits += 1
		was_dash = b._dash_t > 0.0
		if b.state == "wind" and b.cur.get("offbeat", false):
			if not was_offbeat:
				offbeats += 1
			if not seen.has("combo_offbeat") and b.t > b.cur["w"] - 0.5:
				seen["combo_offbeat"] = true
				shot("24b_boss_offbeat_hold")
		was_offbeat = b.state == "wind" and b.cur.get("offbeat", false)
		if b.state in ["retreat", "charge", "throw", "rain", "step"] and not seen.has(b.state):
			seen[b.state] = true
		if b.state == "charge" and is_equal_approx(b._charge_w, Boss.CHARGE_WIND2):
			seen["charge_2nd"] = true
		# 2페이즈 연속 돌진 확인(한 번 강제로)
		if b.phase2 and b.state == "chase" and not seen.has("p2_charge_forced") and b.global_position.distance_to(p.global_position) > 3.0:
			seen["p2_charge_forced"] = true
			b._start_charge()
		if b.state == "wind":
			var key := "wind_" + str(b.cur["move"])
			if not seen.has(key) and b.t > b.cur["w"] * 0.6:
				seen[key] = true
				shot("24_boss_" + key)
		if b.phase2 and not seen.has("phase2"):
			seen["phase2"] = true
			shot("25_boss_phase2")
		# 패턴 분포를 보려고 24개를 쓸 때까지는 체력을 60 아래로 안 내림 → 그다음 난타로
		if b.pattern_log.size() < 24 and b.hp < int(b.max_hp * 0.55):
			b.hp = int(b.max_hp * 0.55)
		if b.pattern_log.size() >= 24 and b.hp > 30:
			b.hp = 30
		await get_tree().process_frame
	print("BOSS melee: moves_seen=", seen.keys(), " phase2=", b.phase2, " parries=", G.stats["parry"] - parry0, " hp_lost=", hp0 - p.hp, " flit_dashes=", flits, " offbeat_combos=", offbeats, " max_hp=", b.max_hp)
	var run := 1
	var max_run := 1
	for i in range(1, b.pattern_log.size()):
		run = run + 1 if b.pattern_log[i] == b.pattern_log[i - 1] else 1
		max_run = maxi(max_run, run)
	print("BOSS patterns: total=", b.pattern_log.size(), " counts=", b.pat_count, " max_same_in_a_row=", max_run, " (limit ", Boss.MAX_REPEAT, ") log=", b.pattern_log)
	# 난타
	await until(func(): return b.state == "barrage", 20.0)
	# 날아오는 단검 하나와 근접 공격 하나를 일부러 안 막음 → 하트 2개가 깎여야 함(무적 시간 없이)
	skip_barrage.clear()
	for i in b.plan.size():
		if b.plan[i]["motion"] == "volley2":
			skip_barrage.append(i)
			break
	for i in range(2, b.plan.size() - 1):
		if not str(b.plan[i]["motion"]).begins_with("volley") and not skip_barrage.has(i):
			skip_barrage.append(i)
			break
	if skip_barrage.size() < 2:
		skip_barrage.append(6)
	mash_cps = 3.0   # 첫 최종 공격은 일부러 느리게(실패 → 재기 확인)
	_mash_count = 0
	var gaps := []
	var motions := []
	var angs := []
	for i in b.plan.size():
		var s: Dictionary = b.plan[i]
		motions.append(s["motion"])
		if i > 0:
			gaps.append(snappedf(s["hit"] - b.plan[i - 1]["hit"], 0.01))
			angs.append(int(rad_to_deg(absf(angle_difference(float(s["ang"]), float(b.plan[i - 1]["ang"]))))))
	var hp_b := p.hp
	var min_slow := 1.0
	var shots := 0
	var max_stun := 0.0
	var dizzy_frames := 0
	var armor_checked := false
	var cam_off := []
	var on_screen := 0
	var cam_bi := -1
	var air_frames := 0
	var air_seen := 0
	var air_shot := false
	var dive_shot := false
	var volley_shot := false
	var blink_shot := false
	while b.state == "barrage" and G.state == "play":
		if b.bi < b.plan.size() - 1:
			min_slow = minf(min_slow, G.slow_factor())
		max_stun = maxf(max_stun, b.stun)
		if b.stun_lbl.visible:
			dizzy_frames += 1
		# 하이퍼아머: 피해도 이상효과도 안 들어가야 함
		if not armor_checked and b.bi >= 3:
			armor_checked = true
			var hb := b.hp
			b.take_damage(5, Vector3.FORWARD, true)
			b.stun_for(5.0)
			await get_tree().process_frame
			print("ARMOR hyper: armor=", b.armor_now(), " state=", b.state, " hp ", hb, "->", b.hp, " stun=", b.stun, " dizzy_label=", b.stun_lbl.visible)
		# 공중에 떠 있을 때도 카메라가 녹타를 담는지
		if b.air_k() > 0.6:
			air_frames += 1
			if G.cam.is_position_in_frustum(b.aim_point() + Vector3(0, 1.0, 0)):
				air_seen += 1
			if not air_shot and G._cam_air > 0.9:
				air_shot = true
				shot("26b_barrage_air")
		if not volley_shot and b.bi < b.plan.size() and str(b.plan[b.bi]["motion"]).begins_with("volley") and b._thrown and b.time_to_hit() < 0.25:
			volley_shot = true
			shot("26d_barrage_volley")
		if not blink_shot and b.bi < b.plan.size() and b.plan[b.bi]["motion"] == "blink" and b._blinked and b.time_to_hit() < 0.2:
			blink_shot = true
			shot("26e_barrage_blink")
		if not dive_shot and b.bi < b.plan.size() and b.plan[b.bi]["motion"] == "dive" and b.time_to_hit() < 0.13 and b.time_to_hit() > 0.05:
			dive_shot = true
			shot("26c_barrage_dive")
		# 카메라 자동 회전: 타격 순간 녹타가 화면 안에 있는지
		if b.time_to_hit() < 0.03 and cam_bi != b.bi and b.bi < b.plan.size():
			cam_bi = b.bi
			var cfw := Vector3(-sin(G.cam_yaw), 0, -cos(G.cam_yaw))
			var tb := b.global_position - p.global_position
			tb.y = 0.0
			cam_off.append(int(rad_to_deg(cfw.angle_to(tb.normalized()))))
			if G.cam.is_position_in_frustum(b.aim_point()):
				on_screen += 1
		if shots < 3 and b.bi == [3, 7, 11][shots] and b.time_to_hit() < 0.25:
			shot("26_barrage_%d" % shots)
			shots += 1
		await get_tree().process_frame
	var same_gap_row := 0
	for i in range(1, gaps.size()):
		if gaps[i] == gaps[i - 1] and not str(motions[i]).begins_with("volley") and not str(motions[i + 1]).begins_with("volley"):
			same_gap_row += 1
	var same_motion_row := 0
	for i in range(1, motions.size()):
		if motions[i] == motions[i - 1]:
			same_motion_row += 1
	print("BARRAGE total=", b.barrage_total, " parried=", b.barrage_parried, " hits_taken=", b.barrage_hits_taken, " hearts_lost=", hp_b - p.hp, " skipped=", skip_barrage)
	print("BARRAGE gaps=", gaps)
	print("BARRAGE motions=", motions, " same_motion_in_a_row=", same_motion_row, " same_gap_in_a_row=", same_gap_row)
	print("BARRAGE dir_change_deg=", angs, " min_slow_factor_before_final=%.2f" % min_slow)
	var small := 0
	var bigs := 0
	for a in angs:
		if a == 0:
			continue
		if a <= 60:
			small += 1
		elif a >= 110:
			bigs += 1
	print("BARRAGE turns: small(<=60)=", small, " big(>=110)=", bigs, " other=", angs.size() - small - bigs - angs.count(0), " twin_motion=", motions.has("twin"), " blink=", motions.count("blink"), " volley_sets=", motions.count("volley"), " arc=", motions.count("arc"))
	print("BARRAGE camera: off_deg_at_hit=", cam_off, " boss_on_screen=", on_screen, "/", cam_off.size())
	print("BARRAGE dizzy: max_stun=%.2f dizzy_label_frames=%d" % [max_stun, dizzy_frames])
	print("BARRAGE air: frames_in_air=", air_frames, " boss_on_screen_in_air=", air_seen, " min_gap=", gaps.min() if not gaps.is_empty() else 0.0)
	# 최종 공격: 일부러 느리게 눌러 실패 → 녹타가 다시 일어섬
	await until(func(): return G.finisher_on, 3.0)
	await wait(0.4)
	await shot("27_finisher")
	await until(func(): return not G.finisher_on, 6.0)
	print("FINISHER slow mash(3/s): clicks=", _mash_count, " boss_state=", b.state, " boss_hp=", b.hp, " final_ready=", b.final_ready)
	await shot("27b_boss_got_up")
	# 다시 쓰러뜨리면 바로 연타 단계 → 빠르게 눌러 성공
	mash_cps = 9.0
	await until(func(): return G.finisher_on, 40.0)
	print("FINISHER again: state=", b.state, " (barrage skipped=", b.state == "groggy", ")")
	_mash_count = 0
	var t0 := Time.get_ticks_msec()
	await until(func(): return not G.finisher_on, 6.0)
	print("FINISHER fast mash(9/s): clicks=", _mash_count, " time_ms=", Time.get_ticks_msec() - t0, " boss_state=", b.state if is_instance_valid(b) else "freed")
	await wait(0.25)
	await shot("28_final_blow")
	await until(func(): return G.state == "cleared", 4.0)
	await wait(1.2)
	await shot("28b_boss_cleared")
	print("BOSS cleared state=", G.state, " floor=", G.floor_n)
	await until(func(): return G.floor_n == 11 and G.state == "play", 40.0)
	await wait(1.5)
	await shot("29_floor11")
	var twins := 0
	for e in G.enemies:
		if e is TwinGoblin:
			twins += 1
	print("FLOOR11 state=", G.state, " floor=", G.floor_n, " enemies=", G.enemies.size(), " twins=", twins, " boss=", is_instance_valid(G.boss), " shape=", G.dungeon.shape)
	bot = false


## 준비방: 시작은 준비방, 안에서는 들키지 않음 → 문을 지나면 창살이 닫히고(되돌아갈 수 없음) 적의 시야가 켜짐
func _test_prep() -> void:
	bot = false
	_map_floor = 7   # 이 테스트 중엔 지도 사진을 찍지 않음
	G.hud.title_floor = 7
	G.hud.title_relics.clear()
	G.state = "dead"
	G.start_run()
	await wait(0.6)
	var p := G.player
	var D := G.dungeon
	var start_in_prep := D.in_prep(p.global_position)
	var dc := D.center(D.door_cell)
	var nearest := 999.0
	for e in G.enemies:
		nearest = minf(nearest, e.global_position.distance_to(D.center(D.spawn_cell)))
	await shot("37_prep_room")
	# 준비방 안(문 앞까지)을 3초 동안 돌아다님
	var t := 0.0
	while t < 3.0:
		var a := t * 2.0
		p.global_position = D.center(D.start_cell) + Vector3(sin(a) * 3.0, 0, cos(a) * 3.0 - 1.5)
		t += get_process_delta_time()
		await get_tree().process_frame
	var alerted := 0
	for e in G.enemies:
		if e.alerted:
			alerted += 1
	var open_before := D.is_floor_cell(D.door_cell.x, D.door_cell.y)
	# 문을 지나 방으로
	p.global_position = D.center(D.spawn_cell) + Vector3(0, 0, -1.8)
	await wait(0.6)
	var closed := G.prep_done and not D.is_floor_cell(D.door_cell.x, D.door_cell.y) and not G.prep_col.disabled
	var bars_down := G.prep_bars.position.y < 0.05
	# 되돌아가려 해도 창살에 막힘
	p.bot_move = Vector2(0, 1)
	await wait(1.2)
	p.bot_move = Vector2.ZERO
	var blocked := p.global_position.z < dc.z - 0.3
	G.cam_yaw = PI
	await wait(0.3)
	await shot("38_prep_closed")
	G.cam_yaw = 0.0
	var far := D.center(D.spawn_cell) + Vector3(0, 0, -7.0)
	if D.is_floor(far):
		p.global_position = far
	G.cam_pitch = -0.2
	await wait(0.4)
	await shot("39_ceiling_view")
	G.cam_pitch = -0.62
	# 시야가 켜졌는지: 적 앞 16m(17.5 안)에 서면 알아챔
	var e0: Enemy = G.enemies[0]
	e0.alerted = false
	var fwd := -e0.global_transform.basis.z
	fwd.y = 0.0
	var spot := e0.global_position + fwd.normalized() * 16.0
	var seen_16 := false
	if G.dungeon.is_floor(spot) and G.dungeon.has_los(e0.global_position + Vector3(0, 0.5, 0), spot):
		p.global_position = spot
		await wait(0.1)
		seen_16 = e0.can_see_player()
	else:
		seen_16 = true   # 자리가 없으면 건너뜀
	print("PREP floor=", G.floor_n, " start_in_prep=", start_in_prep, " enemies=", G.enemies.size(), " nearest_enemy_to_entry=%.1f" % nearest, " alerted_while_in_prep=", alerted, " door_open_before=", open_before, " closed_after_exit=", closed, " bars_down=", bars_down, " cant_go_back=", blocked, " sight_on_after(16m)=", seen_16, " wall_h=", G.wall_h, " map=", G.dungeon.shape)
