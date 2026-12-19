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
## 상자 카드: 봇이 저절로 고름(카드 고르기 테스트 중엔 끔)
var auto_pick := true
var _pick_seen := -1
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
## 봇 막힘 감지·풀기
var _stk_pos := Vector3.ZERO
var _stk_t := 0.0
var _unstick_t := 0.0
var _unstick_dir := Vector3.ZERO
var _stuck_n := 0
var _stuck_last_ms := 0
var _stuck_last_pos := Vector3.ZERO
var _tgt: Enemy
var _tgt_next := 0
## 층마다 재는 것(봇이 도는 동안): 카메라가 벽에 눌린 비율, 적이 벽에 붙은 비율, 싸움 없이 걷는 비율 등
var _fs := {}
var _fs_floor := -1
var _fs_gd := {}   # 고블린별 [시각, 걸어서 거리, 안 다가옴]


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
	if args.has("--rain"):
		await _test_rain_only()
		print("TEST DONE")
		get_tree().quit()
		return
	if args.has("--maps"):
		_test_maps()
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
		# 방이 여러 개라 적이 다른 방에 흩어져 있음 → 대형만 보려고 플레이어가 있는 방 안(5~11m, 보이는 곳)으로 모음
		var pp0 := G.player.global_position
		var room_cells: Array[Vector2i] = []
		for c in G.dungeon.floor_cells():
			var q := G.dungeon.center(c)
			var dq := q.distance_to(pp0)
			if dq > 5.0 and dq < 11.0 and G.dungeon.has_los(q, pp0) and G.clear_spot(q, 0.9) and not G.dungeon.is_prep_cell(c):
				room_cells.append(c)
		room_cells.shuffle()
		var gi := 0
		for e in G.enemies:
			if is_instance_valid(e) and not e.dead and e is Goblin and gi < room_cells.size():
				e.global_position = G.dungeon.center(room_cells[gi]) + Vector3(0, 0.05, 0)
				gi += 1
		for e in G.enemies:
			if is_instance_valid(e) and not e.dead:
				e.alert(0.1)   # 포위 대형 확인: 모두 플레이어를 알아챈 상태로
		_max_atk = 0
		_max_tok = 0
		await wait(5.0)
		await until(func(): return G.token_holders.is_empty(), 6.0)
		G.spring.spring_length = 15.0
		G.cam_pitch = -1.45
		G.ceiling_root.visible = false   # 위에서 내려다보려면 천장을 잠깐 숨김(지도 사진처럼)
		await wait(0.3)
		await shot("10_surround_floor%d" % G.floor_n)
		G.ceiling_root.visible = true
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
		var det := []
		for e in G.enemies:
			if is_instance_valid(e) and e is Goblin:
				var gg := e as Goblin
				det.append("%s/%s/r%.1f/d%.1f/wd%.1f/los%s" % [gg.state, "E" if gg.engaged else "-", gg.slot_r, gg.global_position.distance_to(G.player.global_position), G.dungeon.wall_dist(gg.global_position, 2.0), G.dungeon.has_los(gg.global_position, G.player.global_position)])
		print("SURROUND_DETAIL in_prep=", G.dungeon.in_prep(G.player.global_position), " player_wall=%.1f " % G.dungeon.wall_dist(G.player.global_position, 4.0), det)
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
		_stk_t = 0.0
		return
	var dt := get_physics_process_delta_time()
	if _unstick_t > 0.0:
		_unstick_t -= dt
		p.bot_move = Vector2(_unstick_dir.x, _unstick_dir.z)
		return
	var n := G.dungeon.steer(p.global_position, target)   # 벽에 막히면 돌아감
	p.bot_move = Vector2(n.x, n.z)
	_check_stuck(p, n, target)


## 봇 막힘 감지: 걸으려는데 0.8초 동안 0.4m도 못 갔으면 막힌 것.
## → 지금 칸 가운데로 잠깐 돌아갔다가(모서리·물건에서 떨어짐) 다시 길을 찾고, 같은 곳에서 또 막히면 옆으로 구름.
## 사람이 키보드로 빼 줄 필요가 없게 합니다. 막힌 자리와 주변을 로그에 남겨 원인을 찾을 수 있게.
func _check_stuck(p: Player, n: Vector3, target: Vector3) -> void:
	var busy := p.atk_t >= 0.0 or p.parry_on or p.charge_t >= 0.0 or p.dodge_t > 0.0 or p.stagger_t > 0.0 or p.parry_only
	if busy or n.length() < 0.1:
		_stk_t = 0.0
		return
	if _stk_t <= 0.0:
		_stk_pos = p.global_position
	_stk_t += get_physics_process_delta_time()
	if _stk_t < 0.8:
		return
	_stk_t = 0.0
	var moved := Vector2(p.global_position.x - _stk_pos.x, p.global_position.z - _stk_pos.z).length()
	if moved >= 0.4:
		return
	var D := G.dungeon
	var now := Time.get_ticks_msec()
	var again := now - _stuck_last_ms < 3500 and p.global_position.distance_to(_stuck_last_pos) < 1.2
	_stuck_last_ms = now
	_stuck_last_pos = p.global_position
	_stuck_n += 1
	_fs["stuck"] = _fs.get("stuck", 0) + 1
	var cc := D.center(D.cell_of(p.global_position))
	var to_c := cc - p.global_position
	to_c.y = 0.0
	var side := Vector3(-n.z, 0, n.x) * (1.0 if _stuck_n % 2 == 0 else -1.0)
	if again:
		p.press_dodge(side)
		_unstick_dir = side
	elif to_c.length() > 0.3:
		_unstick_dir = to_c.normalized()
	else:
		_unstick_dir = side
	_unstick_t = 0.45
	print("BOT_STUCK floor=%d pos=%s cell=%s floor_cell=%s wall_d=%.2f pillar=%s target=%s again=%s fix=%s" % [G.floor_n, p.global_position.snapped(Vector3.ONE * 0.1), D.cell_of(p.global_position), D.is_floor(p.global_position), D.wall_dist(p.global_position), G.hits_pillar(p.global_position), target.snapped(Vector3.ONE * 0.1), again, "dodge" if again else ("center" if to_c.length() > 0.3 else "side")])


## 봇의 목표: 걸어서 가장 가까운 적(벽 너머 직선거리로 고르면 방 사이를 오락가락함)
func _bot_target(p: Player) -> Enemy:
	var now := Time.get_ticks_msec()
	if now < _tgt_next and is_instance_valid(_tgt) and not _tgt.dead and _tgt.vis.visible:
		return _tgt
	_tgt_next = now + 250
	_tgt = null
	var bd := INF
	for e in G.enemies:
		if not is_instance_valid(e) or e.dead or not e.vis.visible:
			continue   # 사라진 적(단검비 중 숨은 보스)은 쫓거나 베지 않음
		var d := G.dungeon.path_dist(e.global_position, p.global_position)
		if d == INF:
			d = 500.0 + e.global_position.distance_to(p.global_position)
		if d < bd:
			bd = d
			_tgt = e
	return _tgt


## 층이 바뀌면 지난 층 기록을 출력하고 새로 시작
func _fs_roll() -> void:
	if G.floor_n == _fs_floor:
		return
	_fs_print()
	_fs_floor = G.floor_n
	_fs_gd.clear()
	_fs = {"t0": Time.get_ticks_msec(), "prep": -1, "alert": -1, "clear": -1, "frames": 0, "idle": 0, "cam_n": 0, "cam_sq": 0, "cam_fade": 0, "cam_pop": 0, "cam_sum": 0.0,
		"g_n": 0, "g_wall": 0, "g_far": 0, "g_stall": 0, "g_wall_route": 0, "g_wall_eng": 0, "a_n": 0, "a_wall": 0, "a_corner": 0, "stuck": 0, "bot_frames": 0}


func _fs_print() -> void:
	if _fs.is_empty() or _fs.get("bot_frames", 0) < 120 or _fs.get("clear", -1) < 0:
		return   # 봇이 실제로 층을 정리한 경우만(빠른 점검의 특수 배치는 빼고)
	var t0: int = _fs["t0"]
	var pct := func(a, b): return 100.0 * a / maxf(b, 1)
	print("FLOORSTAT floor=%d rooms=%d prep_exit=%.1fs first_alert=+%.1fs clear=+%.1fs idle_walk=%.0f%% cam_squeezed=%.1f%% cam_avg=%.2f cam_faded=%.1f%% cam_pop_out=%d goblin_at_wall=%.1f%%(on_the_way=%d%% engaged=%d%%) goblin_far=%.1f%% goblin_far_not_coming=%.1f%% archer_at_wall=%.1f%% archer_cornered=%.1f%% bot_stuck=%d" % [
		_fs_floor, G.dungeon.rooms.size() if _fs_floor == G.floor_n else -1,
		(_fs["prep"] - t0) / 1000.0, (_fs["alert"] - _fs["prep"]) / 1000.0 if _fs["alert"] > 0 else -1.0, (_fs["clear"] - _fs["prep"]) / 1000.0 if _fs["clear"] > 0 else -1.0,
		pct.call(_fs["idle"], _fs["frames"]), pct.call(_fs["cam_sq"], _fs["cam_n"]), _fs["cam_sum"] / maxf(_fs["cam_n"], 1), pct.call(_fs["cam_fade"], _fs["cam_n"]), _fs["cam_pop"],
		pct.call(_fs["g_wall"], _fs["g_n"]), int(pct.call(_fs["g_wall_route"], _fs["g_wall"])), int(pct.call(_fs["g_wall_eng"], _fs["g_wall"])), pct.call(_fs["g_far"], _fs["g_n"]), pct.call(_fs["g_stall"], _fs["g_n"]), pct.call(_fs["a_wall"], _fs["a_n"]), pct.call(_fs["a_corner"], _fs["a_n"]), _fs["stuck"]])


func _floor_stats() -> void:
	_fs_roll()
	if not bot:
		return
	var now := Time.get_ticks_msec()
	if G.state == "cleared" and _fs["clear"] < 0:
		_fs["clear"] = now
	if G.state != "play" or not G.prep_done:
		return
	_fs["bot_frames"] += 1
	if _fs["prep"] < 0:
		_fs["prep"] = now
	var D := G.dungeon
	var pp := G.player.global_position
	var any_alert := false
	var near_fight := false
	for e in G.enemies:
		if not is_instance_valid(e) or e.dead or not e.alerted:
			continue
		any_alert = true
		var d := e.global_position.distance_to(pp)
		if d < 12.0 and D.has_los(e.global_position, pp):
			near_fight = true
		var wd := D.wall_dist(e.global_position, 2.0)
		if e is Goblin and (e as Goblin).state == "wait":
			_fs["g_n"] += 1
			if wd < e.radius + 0.35:
				_fs["g_wall"] += 1
				# 원인 나누기: 자리까지 가는 중(길이 벽을 따라감) / 자리에 서 있는데 자리가 벽 옆
				var sw: Vector3 = G.slot_world(e) if e.slot_r > 0.0 else e.global_position
				if Vector2(sw.x - e.global_position.x, sw.z - e.global_position.z).length() > 1.2:
					_fs["g_wall_route"] += 1
				if (e as Goblin).engaged:
					_fs["g_wall_eng"] += 1
			var pd := D.path_dist(e.global_position, pp)
			if pd > 14.0:
				_fs["g_far"] += 1
				# 멀리 있으면서 다가오지도 않음(0.5초 전보다 0.5m 이상 가까워지지 않음) = 도망가거나 멈춰 있음
				var key := e.get_instance_id()
				var prev: Array = _fs_gd.get(key, [now, pd, false])
				if now - int(prev[0]) >= 500:
					prev = [now, pd, pd > float(prev[1]) - 0.5]
					_fs_gd[key] = prev
				if prev[2]:
					_fs["g_stall"] += 1
		elif e is Archer and (e as Archer).state == "move":
			_fs["a_n"] += 1
			if wd < e.radius + 0.35:
				_fs["a_wall"] += 1
				# 구석: 벽이 두 방향 이상
				var c := D.cell_of(e.global_position)
				var walls := 0
				for dd in [Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1)]:
					if not D.is_floor_cell(c.x + dd.x, c.y + dd.y):
						walls += 1
				if walls >= 2:
					_fs["a_corner"] += 1
	if any_alert and _fs["alert"] < 0:
		_fs["alert"] = now
	_fs["frames"] += 1
	if not near_fight:
		_fs["idle"] += 1
	if G.boss == null:
		var r := G.spring.get_hit_length() / maxf(G.spring.spring_length, 0.01)
		_fs["cam_n"] += 1
		_fs["cam_sum"] += r
		if r < 0.6:
			_fs["cam_sq"] += 1
			_fs["sq_run"] = _fs.get("sq_run", 0) + 1
			if _fs["sq_run"] == 25 and not _fs.has("sq_shot"):
				_fs["sq_shot"] = true
				shot("fs_cam_squeeze_f%d" % G.floor_n)
		else:
			_fs["sq_run"] = 0
		if G.player._fade > 0.3:
			_fs["cam_fade"] += 1
		# 카메라가 한 프레임에 1m 넘게 뒤로 튀어 나감(벽에서 벗어날 때 툭 튀는 것) 횟수
		if G._arm - _fs.get("arm_prev", G._arm) > 1.0:
			_fs["cam_pop"] += 1
		_fs["arm_prev"] = G._arm


func _measure() -> void:
	_floor_stats()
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
	_bot_pick()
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
	var t := _bot_target(p)
	if t == null:
		p.bot_move = Vector2.ZERO
		return
	var dist := t.global_position.distance_to(p.global_position)
	var keep := 1.7 if t is Goblin else (2.4 if t is Boss else 1.4)
	_go(p, t.global_position, keep)
	# 사람처럼 마우스로 카메라를 돌림(화면 고정이라 몸도 따라 돎): 목표가 보이면 목표 쪽, 벽 너머면 걷는 쪽
	var to_t := t.global_position - p.global_position
	if not G.dungeon.has_los(p.global_position, t.global_position) and p.bot_move.length() > 0.1:
		to_t = Vector3(p.bot_move.x, 0, p.bot_move.y)
	G.cam_yaw = lerp_angle(G.cam_yaw, atan2(-to_t.x, -to_t.z), 0.06)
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


## 지도만 많이 만들어 봄(그리지 않음): 층 구간마다 200장씩 방 수·크기·복도·출구까지 걷는 거리·연결을 셈
func _test_maps() -> void:
	for f in [1, 2, 3, 4, 5]:   # 1-1 · 1-2 · 1-3 · 1-4 · 1-5(방 2·3·4·5·6개)
		var S := {"maps": 0, "fail": 0, "rooms": 0.0, "room_w": [], "room_h": [], "small": 0, "big": 0, "nroom": 0, "corr": [], "corr_len_max": 0,
			"walk": [], "dead": 0.0, "loops": 0.0, "area": [], "size_w": [], "size_h": [], "shapes": {}, "reward_dead": 0, "prep_ok": 0, "lfallback": 0}
		for i in 200:
			var rng := RandomNumberGenerator.new()
			rng.seed = i * 7919 + f
			var D := Dungeon.new()
			D.generate(rng, "", G.rooms_for_floor(f))
			S["maps"] += 1
			var ok := D._connected() and D.gate_cell != Vector2i.ZERO
			# 준비방이 다른 방과 붙지 않았는지(문 한 칸으로만 이어짐)
			var prep_ok := true
			for y in range(D.prep_rect.position.y - 1, D.prep_rect.end.y + 1):
				for x in range(D.prep_rect.position.x - 1, D.prep_rect.end.x + 1):
					var c := Vector2i(x, y)
					if D.is_floor_cell(x, y) and not D.is_prep_cell(c) and c != D.spawn_cell:
						prep_ok = false
			if prep_ok:
				S["prep_ok"] += 1
			var chk := _chest_room_check(D)
			if chk.begins_with("ok"):
				S["chest_ok"] = S.get("chest_ok", 0) + 1
			elif S.get("chest_bad", []).size() < 3:
				S["chest_bad"] = S.get("chest_bad", []) + [chk]
			S["chest_walk"] = S.get("chest_walk", []) + [D.path_dist(D.center(D.spawn_cell), D.center(D.chest_rect.get_center()))]
			if not ok:
				S["fail"] += 1
				continue
			S["rooms"] += D.rooms.size()
			for rm in D.rooms:
				var rc: Rect2i = rm["rect"]
				S["room_w"].append(rc.size.x * 2)
				S["room_h"].append(rc.size.y * 2)
				S["nroom"] += 1
				if mini(rc.size.x, rc.size.y) < Dungeon.ROOM_MIN:
					S["small"] += 1
				if maxi(rc.size.x, rc.size.y) > Dungeon.ROOM_MAX:
					S["big"] += 1
				S["shapes"][rm["shape"]] = S["shapes"].get(rm["shape"], 0) + 1
			var corr := 0
			for c in D.floor_cells():
				if D.is_corridor(c):
					corr += 1
			S["corr"].append(100.0 * corr / D.floor_cells().size())
			S["area"].append(D.floor_cells().size() * 4)
			S["size_w"].append(D.gw * 2)
			S["size_h"].append(D.gh * 2)
			S["walk"].append(D.path_dist(D.center(D.spawn_cell), D.center(D.gate_cell)))
			var dead := 0
			for r in D.rooms.size():
				if D.neighbors(r).size() == 1 and r != D.start_room:
					dead += 1
			S["dead"] += dead
			for l in D.links:
				if l[2]:
					S["loops"] += 1
		var good: int = S["maps"] - S["fail"]
		var avg := func(a: Array) -> float:
			var s := 0.0
			for v in a:
				s += v
			return s / maxf(a.size(), 1)
		var mn := func(a: Array): return a.min() if not a.is_empty() else 0
		var mx := func(a: Array): return a.max() if not a.is_empty() else 0
		print("MAPS floor=%d chest_room_ok=%d/%d chest_walk=%.0fm bad=%s" % [f, S.get("chest_ok", 0), S["maps"], avg.call(S.get("chest_walk", [])), str(S.get("chest_bad", []))])
		print("MAPS floor=%d rooms=%d maps=%d fail=%d prep_ok=%d rooms_avg=%.1f room_w=%.0fm(%d~%d) room_h=%.0fm(%d~%d) under12m=%d over28m=%d map=%.0fx%.0fm floor=%.0fm2(%d~%d) corridor=%.1f%% walk_to_exit=%.0fm(%.0f~%.0f, %.1fs) dead_ends=%.2f loops=%.2f shapes=%s" % [
			f, G.rooms_for_floor(f), S["maps"], S["fail"], S["prep_ok"], S["rooms"] / maxf(good, 1),
			avg.call(S["room_w"]), mn.call(S["room_w"]), mx.call(S["room_w"]), avg.call(S["room_h"]), mn.call(S["room_h"]), mx.call(S["room_h"]), S["small"], S["big"],
			avg.call(S["size_w"]), avg.call(S["size_h"]), avg.call(S["area"]), mn.call(S["area"]), mx.call(S["area"]), avg.call(S["corr"]),
			avg.call(S["walk"]), mn.call(S["walk"]), mx.call(S["walk"]), avg.call(S["walk"]) / Player.SPEED, S["dead"] / maxf(good, 1), S["loops"] / maxf(good, 1), S["shapes"]])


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
	G.spring.spring_length = maxf(40.0, maxf(G.room_w, G.room_d) * 0.95)
	G.ceiling_root.visible = false   # 위에서 내려다볼 때만 천장을 걷어 냄
	G.cam_pitch = -1.5
	G.cam_smooth = false   # 카메라 팔이 천천히 늘어나지 않고 바로 40m로
	await get_tree().physics_frame
	await get_tree().physics_frame   # 스프링 암 길이(충돌 검사)가 갱신될 때까지
	await get_tree().process_frame
	G.cam_rig.position = Vector3(0, 1.1, 2.0)
	await get_tree().process_frame
	await shot("map_floor%d_%s" % [G.floor_n, G.dungeon.shape])
	G.cam_smooth = true
	var D := G.dungeon
	var rs := []
	for rm in D.rooms:
		var rc: Rect2i = rm["rect"]
		rs.append("%s %dx%dm" % [rm["shape"], rc.size.x * 2, rc.size.y * 2])
	var loops := 0
	for l in D.links:
		if l[2]:
			loops += 1
	var corr := 0
	for c in D.floor_cells():
		if D.is_corridor(c):
			corr += 1
	var dead := 0
	for r in D.rooms.size():
		if D.neighbors(r).size() == 1 and r != D.start_room:
			dead += 1
	var walk := D.path_dist(D.center(D.spawn_cell), D.center(D.gate_cell))
	print("MAP floor=", G.floor_n, " shape=", D.shape, " size=", D.gw * 2, "x", D.gh * 2, "m floor_cells=", D.floor_cells().size(), " rooms=", D.rooms.size(), " ", rs,
		" links=", D.links.size(), " loops=", loops, " corridor_cells=", corr, " dead_ends=", dead, " start=", D.start_room, " exit=", D.exit_room, " reward=", D.reward_room, " walk_to_exit=%.0fm(%.1fs)" % [walk, walk / Player.SPEED])
	if D.chest_rect.has_area():
		var inside := 0
		for e in G.enemies:
			if is_instance_valid(e) and D.is_chest_cell(D.cell_of(e.global_position)):
				inside += 1
		var ch_in := is_instance_valid(G.chest) and D.is_chest_cell(D.cell_of(G.chest.global_position))
		print("CHEST_ROOM floor=%s enemies_inside=%d chest_in_room=%s %s" % [GameMain.floor_name(G.floor_n), inside, str(ch_in), _chest_room_check(D)])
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


## 쌍칼 고블린: 첫 베기를 패링한 뒤 강화 평타 / 회전베기로 때려도 두 번째 베기가 끊기지 않는지(슈퍼아머)
func _test_twin_armor() -> void:
	var p := G.player
	var rows := []
	for mode in ["empowered", "spin"]:
		await _clear_and_center()
		var tg := _spawn_test(TwinGoblin.new(), 2.6) as TwinGoblin
		await wait(0.3)
		tg.atk_cd = 0.3
		tg.backdash_chance = 0.0
		tg.wave_chance = 0.0
		_twin = tg
		_twin_hits.clear()
		p.hp = 99
		parry_only = true
		bot = true
		# 첫 베기 패링(봇)
		await until(func(): return _twin_hits.size() >= 1 or not is_instance_valid(tg), 8.0)
		bot = false
		parry_only = false
		if not is_instance_valid(tg) or _twin_hits.is_empty() or _twin_hits[0] != 0:
			rows.append("%s: first_parry_failed hits=%s" % [mode, _twin_hits])
			continue
		# 패링 자세가 풀리면 바로 강화 평타(또는 회전베기)
		p.parry_buffer = 0.0
		var tp0 := Time.get_ticks_msec()
		var tw_t0 := tg.t
		await until(func(): return not p.parry_on, 1.0)
		print("TWIN_ARMOR_DBG %s parry_on_ms=%d twin(state=%s combo=%d t %.2f->%.2f gap=%.2f) parry_t=%.2f buffer=%.2f" % [mode, Time.get_ticks_msec() - tp0, tg.state, tg.combo, tw_t0, tg.t, tg.gap, p.parry_t, p.parry_buffer])
		if mode == "spin":
			p.spin_ready = true
		var to := tg.global_position - p.global_position
		G.cam_yaw = atan2(-to.x, -to.z)
		if to.length() > 1.6:
			p.global_position = tg.global_position - Vector3(to.x, 0, to.z).normalized() * 1.4
		var hp0 := tg.hp
		var combo0 := tg.combo
		var st0 := tg.state
		p.press_attack()
		await until(func(): return not is_instance_valid(tg) or tg.hp < hp0, 0.6)
		if not is_instance_valid(tg):
			rows.append("%s: twin_died" % mode)
			continue
		var hit := tg.hp < hp0
		var armor := tg.armor_now()
		var st1 := tg.state
		var combo1 := tg.combo
		if mode == "empowered":
			await shot("13b_twin_armor_after_hit")
		# 두 번째 베기가 나오는지: 봇이 다시 패링
		parry_only = true
		bot = true
		var came: bool = await until(func(): return not is_instance_valid(tg) or tg.state == "recover" or tg.combo == 0, 3.0)
		# 두 번째 베기가 나왔다 = 휘두르고 물러남(recover) · 봇이 패링함(둘 다 패링하면 휘청이라 recover가 아님) · 플레이어가 맞음
		var second := (is_instance_valid(tg) and tg.state == "recover") or (_twin_hits.size() >= 2 and _twin_hits[1] == 1) or p.hp < 99
		rows.append("%s: before_hit(state=%s combo=%d) hit=%s dmg=%d armor_at_hit=%s after_hit(state=%s combo=%d) second_slash_came=%s second_parried=%s" % [mode, st0, combo0, hit, hp0 - tg.hp, armor, st1, combo1, second, _twin_hits.size() >= 2 and _twin_hits[1] == 1])
		parry_only = false
		bot = false
	print("TWIN_ARMOR ", " | ".join(PackedStringArray(rows)))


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
			elif G.has_relic("crit_shield") and (p.bot_hold or p.cwin_t > 0.0 or w - b.t > 0.75):
				# 회심의 방패: 노란 회전베기도 차징 패링으로(미리 기를 모았다가 닿기 직전에 뗌)
				if not p.bot_hold and p.cwin_t <= 0.0 and p.charge_t < 0.0:
					p.hold_parry()
					p.bot_hold = true
				elif w - b.t < 0.2 and p.bot_hold:
					p.bot_hold = false
			elif b.t > w - 0.2:
				var away := (p.global_position - b.global_position).normalized()
				p.press_dodge(away)
		"rain":
			_bot_rain(p, b, lead)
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


## 봇의 단검비 대응(rain_mode):
##  "play": 빨강은 첫 단검에 맞춰 패링, 노랑은 구르기(회심의 방패가 있으면 차징 패링), 파랑은 차징을 모은 채 누르고 있다가 피날레 섬광에 손을 뗌
##  "none": 아무것도 안 함(맞는 피해 확인) / "hold_only": 파랑에서 누르고만 있고 피날레에서 안 뗌
var rain_mode := "play"
var _rain_held := false


func _bot_rain(p: Player, b: Boss, lead: float) -> void:
	if rain_mode == "none":
		return
	for r in b.rain_live:
		if not is_instance_valid(r):
			continue
		if r is DaggerFinale:
			var f := r as DaggerFinale
			if f.phase == "charge" or f.phase == "fire" or f.phase == "dome" or f.phase == "finale":
				var th := f.hit_at - f.t
				if f.phase == "finale" and th < 0.2 and rain_mode == "play":
					if p.bot_hold:
						p.bot_hold = false   # 섬광 뒤 손을 뗌 → 차징 패링 판정(0.3초) 안에 피날레가 닿음
				elif not p.bot_hold and p.charge_t < 0.0 and p.cwin_t <= 0.0 and not f.finale_parried and th > 0.3:
					p.hold_parry()
					p.bot_hold = true
			continue
		var rr := r as DaggerRain
		if not rr.locked or rr.resolved:
			continue
		var th2: float = rr.hit_at - rr.t
		if rr.kind == "red":
			if th2 < lead and not _rain_pressed.has(rr.get_instance_id()):
				_rain_pressed[rr.get_instance_id()] = true
				p.press_parry()
		elif G.has_relic("crit_shield"):
			# 회심의 방패: 미리 기를 모아 두었다가 닿기 직전에 손을 뗌
			if th2 < 0.2 and p.bot_hold:
				p.bot_hold = false
		elif th2 < 0.2:
			var side := Vector3(randf_range(-1, 1), 0, randf_range(-1, 1))
			p.press_dodge(side.normalized() if side.length() > 0.1 else Vector3.RIGHT)
	# 회심의 방패: 노란 고리가 보이면(섬광 전) 기를 모으기 시작
	if G.has_relic("crit_shield") and not p.bot_hold and p.charge_t < 0.0 and p.cwin_t <= 0.0:
		for r in b.rain_live:
			if is_instance_valid(r) and r is DaggerRain and r.kind == "yellow" and not r.resolved and r.hit_at - r.t > 0.75:
				p.hold_parry()
				p.bot_hold = true
				break


func _quick_suite() -> void:
	await _test_ui()
	await _test_twin()
	await _test_twin_armor()
	await _test_twin_wave()
	await _test_archer_laser()
	await _test_slow_chain()
	await _test_burst_pos()
	await _test_heavy_armor()
	await _test_mob()
	await _test_sight()
	await _test_damage()
	await _test_hp_trail()
	await _test_relic_pick()
	await _test_charge_parry()
	await _test_heavy_charge()
	await _test_relics()
	await _test_archer_aim()
	await _test_start_setup()
	await _test_cam_wall()
	await _test_prep()


## 벽에 등을 붙였을 때 카메라: 예전(팔만 줄어 뒤통수가 화면을 가림)과 지금(팔만 줄고, 가까우면 캐릭터 반투명) 비교.
## 벽에서 0.3 / 0.6 / 1.5 / 3m 떨어져 섰을 때 카메라와 머리 사이 거리, 기울기(바뀌면 안 됨), 반투명 정도를 잼.
## 그다음 벽에서 걸어 나올 때 팔이 부드럽게 늘어나는지(한 프레임에 튀는 거리)를 잼.
func _test_cam_wall() -> void:
	# 보통 층(여러 방)에서: 보스 투기장이 아니라
	_map_floor = 3   # 이 테스트 중엔 지도 사진을 찍지 않음
	G.hud.title_floor = 3
	G.hud.title_relics.clear()
	G.state = "dead"
	G.start_run()
	await wait(0.8)
	await _clear_and_center()
	await until(func(): return G.state == "play" or G.state == "cleared", 3.0)
	var D := G.dungeon
	var p := G.player
	p.invuln = 0.0   # 무적이면 깜빡여서 스크린샷에 안 보일 수 있음(적이 없으니 괜찮음)
	var space := G.get_world_3d().direct_space_state
	bot = false
	p.bot_move = Vector2.ZERO
	# 남쪽(+z)이 벽이고 북쪽으로 4칸 이상 트인 칸(준비방·복도 아님)
	var spot := Vector2i(-1, -1)
	var best := -1
	for c in D.floor_cells():
		if D.is_floor_cell(c.x, c.y + 1) or D.is_prep_cell(c) or D.is_corridor(c) or D.room_at(c) < 0:
			continue
		# 진짜 벽인지(통·상자·기둥이 아니라): 4m 높이에서 남쪽으로 쏴서 셀 가장자리에서 맞아야 함
		var cc := D.center(c)
		var hit := space.intersect_ray(PhysicsRayQueryParameters3D.create(cc + Vector3(0, 4.0, 0), cc + Vector3(0, 4.0, 1.4), 1))
		if hit.is_empty() or G.hits_pillar(cc + Vector3(0, 0, 2.0)):
			continue
		var run := 0
		while run < 6 and D.is_floor_cell(c.x, c.y - run - 1) and D.is_floor_cell(c.x - 1, c.y - run) and D.is_floor_cell(c.x + 1, c.y - run):
			run += 1
		if run > best:
			best = run
			spot = c
	if spot.x < 0:
		print("CAM_WALL no spot")
		bot = true
		return
	var wall_z := D.center(spot).z + Dungeon.C * 0.5   # 남쪽 벽 면
	var res := []
	G.cam_pitch = -0.62
	G.cam_yaw = 0.0   # 카메라가 남쪽(벽 쪽) 뒤에 있음 = 플레이어는 북쪽을 봄
	var rows := []
	for gap: float in [0.3, 0.6, 1.5, 3.0]:
		var row := []
		for lift in [false, true]:
			G.cam_smooth = lift
			G.cam_fade_on = lift
			p.global_position = Vector3(D.center(spot).x, 0.05, wall_z - 0.35 - gap)
			p.vis.rotation.y = 0.0
			G.cam_yaw = 0.0
			await wait(1.3)
			var head := p.global_position + Vector3(0, 1.1, 0)
			var cd := G.cam.global_position.distance_to(head)
			var pitch := rad_to_deg(G.cam_rig.rotation.x)
			row.append("%s:cam_to_head=%.1fm pitch=%.0fdeg fade=%.2f" % ["new" if lift else "old", cd, pitch, p._fade])
			if gap < 1.0:
				await shot("40%s_cam_wall_gap%s_%s" % ["b" if lift else "a", str(gap).replace(".", ""), "new" if lift else "old"])
		rows.append("gap%.1fm[%s]" % [gap, " ".join(PackedStringArray(row))])
	print("CAM_WALL ", " | ".join(PackedStringArray(rows)))
	# 벽에서 갑자기 벗어날 때(모서리·기둥을 지나칠 때와 같음): 팔이 한 프레임에 얼마나 튀는지, 다 늘어나는 데 걸리는 시간
	var outs := []
	for smooth in [false, true]:
		G.cam_smooth = smooth
		p.global_position = Vector3(D.center(spot).x, 0.05, wall_z - 0.35 - 0.3)
		await wait(1.0)
		var a0: float = G._arm
		p.global_position = Vector3(D.center(spot).x, 0.05, wall_z - minf(maxf(best * Dungeon.C - 1.0, 3.0), 6.0))
		var t0 := Time.get_ticks_msec()
		var prev: float = G._arm
		var max_step := 0.0
		var t90 := -1
		while Time.get_ticks_msec() - t0 < 1500:
			await get_tree().process_frame
			max_step = maxf(max_step, G._arm - prev)
			prev = G._arm
			if t90 < 0 and G._arm >= a0 + (G.spring.get_hit_length() - a0) * 0.9 and G.spring.get_hit_length() > a0 + 1.0:
				t90 = Time.get_ticks_msec() - t0
		outs.append("%s: arm %.1f->%.1fm max_jump_per_frame=%.2fm reach90%%=%dms" % ["new" if smooth else "old", a0, G._arm, max_step, t90])
	print("CAM_WALL leave_wall ", " | ".join(PackedStringArray(outs)), " pitch_after=%.0fdeg (normal %.0f)" % [rad_to_deg(G.cam_rig.rotation.x), rad_to_deg(G.cam_pitch)])
	G.cam_smooth = true
	G.cam_fade_on = true
	bot = true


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
	for e in G.enemies:
		if is_instance_valid(e):
			e.queue_free()
	G.enemies.clear()   # 쓰러져 이미 사라진 적이 섞여 있어도 erase 오류가 나지 않게
	G.token_holders.clear()
	p.invuln = 0.0


## 출발 준비: 시작 층·시작 유물을 고르고 시작하면 그대로 적용되는지(칸 수가 줄면 넘치는 유물은 빠짐)
func _test_start_setup() -> void:
	bot = false
	G.show_title()
	await wait(0.3)
	G.hud.title_layer.show_page("prep", false)
	G.hud.title_layer.open_practice(true)
	G.hud._title_set_floor(6)
	# 발동 유물 3개를 차례로 → 2개 제한이라 먼저 고른 고대의 종이 빠짐. 그다음 지속 유물 하나(1-6 보스 = 3칸)
	for id in ["bell", "pocket_watch", "crit_shield", "black_heart"]:
		G.hud._title_toggle_relic(id)
	var sel := G.hud.title_relics.duplicate()
	await wait(0.2)
	await shot("01c_title_setup")
	G.hud._title_set_floor(3)
	var trimmed := G.hud.title_relics.duplicate()
	G.hud._title_set_floor(7)
	G.hud._title_toggle_relic("crit_shield")
	G.hud._title_toggle_relic("crystal")
	var sel15 := G.hud.title_relics.duplicate()
	G.hud._title_set_floor(6)
	G.start_run()
	await wait(0.8)
	print("START_SETUP floor=", G.floor_n, " boss_floor=", G.is_boss_floor(), " owned=", G.owned, " equipped=", G.equipped, " slots_open=", G.slots_open, " picked_at_1-6(bell,watch,shield,heart)=", sel, " trimmed_at_1-3=", trimmed, " at_2-1=", sel15)
	await shot("01d_start_floor1-6")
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
	for e in G.enemies:
		if is_instance_valid(e):
			e.queue_free()
	G.enemies.clear()   # 쓰러져 이미 사라진 적이 섞여 있어도 erase 오류가 나지 않게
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
	G.debug_goto_floor(6)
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
	# 보스 막대의 흰 줄(방금 잃은 체력): 잠깐 멈춰 있다가 빠르게 따라오는지
	var bh0 := b.hp
	b.hp -= 150
	var rb: String = await _trail_watch(G.hud._boss_trail, func(): return float(b.hp) / b.max_hp, "21c_boss_hp_trail", 1500)
	print("HP_TRAIL boss lost=150/%d fill=%.3f %s" % [b.max_hp, float(b.hp) / b.max_hp, rb])
	b.hp = bh0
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
	var res := await _watch_rain(b, true)
	print("BOSS_RAIN sets=", b.rain_log, " boss_hidden_whole_time=", res["hidden"], " ambient_min=%.2f" % res["amb"], " max_rings_at_once=", res["max_live"], " parried=", G.stats["parry"] - par_r, " hp_lost_in_rain=", hp_r - p.hp, " state_after=", b.state, " ambient_after=%.2f" % G.env.ambient_light_energy)
	print("BOSS_RAIN_SETS ", res["sets"])
	print("BOSS_FINALE ", res["finale"])
	await until(func(): return b.state != "step", 2.0)
	# 피하기만 하는 봇(아무것도 안 누르고 계속 원을 그리며 달림): 노랑·빨강 모두 맞아야 함(달리기로 못 피함). 최종 단검비 피해도 확인.
	await until(func(): return b.state == "chase" or b.state == "recover", 8.0)
	rain_mode = "none"
	var hp_n := p.hp
	b._start_rain()
	b.rain_plan.assign(["single", "double", "finale"])
	res = await _watch_rain(b, false, true)
	p.bot_move = Vector2.ZERO
	print("BOSS_RAIN_RUNNING (no input, circling) sets=", b.rain_log, " per_set=", res["sets"], " finale=", res["finale"], " hp_lost=", hp_n - p.hp)
	await until(func(): return b.state != "step", 2.0)
	# 최종 단검비를 누르고만 있고 피날레에서 안 떼면: 파란 단검은 전부 막지만 피날레는 맞음
	await until(func(): return b.state == "chase" or b.state == "recover", 8.0)
	rain_mode = "hold_only"
	var hp_h := p.hp
	b._start_rain()
	b.rain_plan.assign(["finale"])
	res = await _watch_rain(b, false)
	p.bot_hold = false
	print("BOSS_FINALE_HOLD_ONLY ", res["finale"], " hp_lost=", hp_h - p.hp)
	await until(func(): return b.state != "step", 2.0)
	# 회심의 방패: 노란(일반) 단검비를 차징 패링으로
	await until(func(): return b.state == "chase" or b.state == "recover", 8.0)
	rain_mode = "play"
	_equip_test(["crit_shield"])
	var hp_y := p.hp
	b._start_rain()
	b.rain_plan.assign(["single", "single"])
	res = await _watch_rain(b, false)
	print("BOSS_RAIN_CRIT_SHIELD sets=", b.rain_log, " per_set=", res["sets"], " hp_lost=", hp_y - p.hp)
	await until(func(): return b.state != "step", 2.0)
	# 회심의 방패: 노란 회전베기(강공격)도 차징 패링
	await until(func(): return (b.state == "chase" or b.state == "recover") and b.stun <= 0.0, 8.0)
	var hp_s := p.hp
	var hv0: int = b.heavy_parried
	var fwd_b := Vector3(-sin(b.rotation.y), 0, -cos(b.rotation.y))
	p.global_position = b.global_position + fwd_b * 2.0 + Vector3(0, 0.05, 0)
	b.action_cd = 9.0
	b._combo([{"w": 1.5, "move": "spin", "kind": "yellow"}])
	await until(func(): return b.state == "wind" and b.t > 1.45, 3.0)
	await shot("25a_boss_spin_charging")
	await until(func(): return b.state != "wind", 2.0)
	await wait(0.06)
	await shot("25b_boss_spin_charged_parry")
	print("BOSS_SPIN_CRIT_SHIELD heavy_parried=", b.heavy_parried - hv0, " hp_lost=", hp_s - p.hp, " boss_state=", b.state, " stun=%.1f" % b.stun)
	_equip_test([])
	b.action_cd = 0.5
	p.bot_hold = false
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
		# 단검비(최종 단검비 포함)는 앞에서 따로 끝까지 확인함 → 패턴 분포를 보는 여기서는 1번만(시간 절약)
		if b.state == "rain" and b.rain_i == 0 and b.rain_plan.size() == Boss.RAIN_SETS:
			b.rain_plan.assign([b.rain_plan[0]])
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
		# 패턴 24개를 다 봤으면: 플레이어를 투기장 가장자리 쪽(가운데에서 9m)에 두고 난타를 시작시킴 → 포효 반동으로 가운데로 밀려나는지
		if b.pattern_log.size() >= 24 and b.state == "chase" and not _flags.has("push_setup"):
			_flags["push_setup"] = true
			var ctr := G.arena_center()
			var dir := p.global_position - ctr
			dir.y = 0.0
			dir = dir.normalized() if dir.length() > 0.5 else Vector3.RIGHT
			var r := 9.0
			while r > 3.0 and (not G.inside_room(ctr + dir * r) or G.dungeon.wall_dist(ctr + dir * r, 2.0) < 1.2):
				r -= 0.5
			p.global_position = ctr + dir * r + Vector3(0, 0.05, 0)
			b.global_position = ctr + dir * (r - 3.0)
			b.hp = 1
			b.take_damage(5, dir, false)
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
	# 포효 반동: 가운데로 밀려나는지, 밀리는 방향이 녹타에게서 멀어지는 쪽인지, 첫 타격 전에 착지하는지
	var ctr0 := G.arena_center()
	var bt0 := Time.get_ticks_msec()
	var d_push0 := Vector2(p.global_position.x - ctr0.x, p.global_position.z - ctr0.z).length()
	var away0 := p.global_position - b.global_position
	away0.y = 0.0
	var to_ctr := ctr0 - p.global_position
	to_ctr.y = 0.0
	var push_vs_boss := rad_to_deg(away0.angle_to(to_ctr)) if away0.length() > 0.1 and to_ctr.length() > 0.1 else 0.0
	var max_h := 0.0
	var land_ms := -1
	var mid_shot := false
	var lean_max := 0.0
	var could_move := false
	while Time.get_ticks_msec() - bt0 < 1500:
		max_h = maxf(max_h, p.global_position.y)
		lean_max = maxf(lean_max, p.vis.rotation.x)
		if p.blown_t > 0.18 and not mid_shot:
			mid_shot = true
			shot("26a_barrage_push")
		if p.blown_t < 0.0 and land_ms < 0:
			land_ms = Time.get_ticks_msec() - bt0
		if p.blown_t >= 0.0 and p.stagger_t <= 0.0:
			could_move = true
		await get_tree().process_frame
	await shot("26a2_barrage_landed")
	var d_push1 := Vector2(p.global_position.x - ctr0.x, p.global_position.z - ctr0.z).length()
	print("BARRAGE_PUSH dist_to_center before=%.1fm after=%.1fm push_dir_vs_away_from_boss=%.0fdeg max_height=%.2fm lean_back=%.2f landed_at=%dms first_hit_at=%dms controls_locked_in_air=%s" % [d_push0, d_push1, push_vs_boss, max_h, lean_max, land_ms, int(b.plan[0]["hit"] * 1000.0), not could_move])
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
	await until(func(): return G.floor_n == 7 and G.state == "play", 40.0)
	await wait(1.5)
	await shot("29_floor2-1")
	var twins := 0
	for e in G.enemies:
		if e is TwinGoblin:
			twins += 1
	print("FLOOR2-1 state=", G.state, " floor=", G.floor_n, " name=", GameMain.floor_name(G.floor_n), " enemies=", G.enemies.size(), " twins=", twins, " boss=", is_instance_valid(G.boss), " shape=", G.dungeon.shape)
	bot = false


## 준비방: 시작은 준비방, 안에서는 들키지 않음 → 문을 지나면 창살이 닫히고(되돌아갈 수 없음) 적의 시야가 켜짐
func _test_prep() -> void:
	bot = false
	_map_floor = 4   # 이 테스트 중엔 지도 사진을 찍지 않음
	G.hud.title_floor = 4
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
	# 상자방을 복도에서 들여다본 모습(상자 방향·횃불·깔개·빛): 적은 모두 치우고 찍음
	D = G.dungeon
	if D.chest_rect.has_area() and not D.chest_corr.is_empty():
		for e in G.enemies:
			if is_instance_valid(e):
				e.queue_free()
		G.enemies.clear()
		var dd := D.chest_dir
		var cc := D.chest_rect.get_center()
		var stand := cc - dd * (Dungeon.CHEST_D / 2 + 3)   # 복도 안, 상자방 입구에서 한 칸 뒤
		G.player.global_position = D.center(stand) + Vector3(0, 0.05, 0)
		G.player.velocity = Vector3.ZERO
		G.player.invuln = 0.0
		bot = false
		G.cam_yaw = atan2(-float(dd.x), -float(dd.y))
		G.cam_pitch = -0.35
		G.cam_smooth = false
		G.cam_rig.position = G.player.global_position + Vector3(0, 1.1, 0)
		await wait(0.6)
		G.cam_smooth = true
		await shot("41_chest_room_view")
		print("CHEST_VIEW host=%d dir=%s stand=%s corridor_cell=%s chest_yaw=%.2f" % [D.reward_room, str(dd), str(stand), str(D.is_corridor(stand)), G.chest.rotation.y if is_instance_valid(G.chest) else -9.0])


## 단검비 한 번(5세트 또는 정해 둔 세트)을 끝까지 지켜보며 결과를 모음.
## shots = 장면마다 스크린샷, circle = 봇을 끄고 아레나 가운데를 중심으로 계속 원을 그리며 달림(달리기로 피해지는지 확인)
func _watch_rain(b: Boss, shots: bool, circle: bool = false) -> Dictionary:
	var p := G.player
	var out := {"hidden": true, "amb": 1.0, "max_live": 0, "sets": [], "finale": {}}
	var seen := {}
	var taken := {}
	var t0 := Time.get_ticks_msec()
	var mid := G.arena_center()
	var was_bot := bot
	if circle:
		bot = false
	while b.state == "rain" and Time.get_ticks_msec() - t0 < 60000:
		out["amb"] = minf(out["amb"], G.env.ambient_light_energy)
		if b.vis.visible:
			out["hidden"] = false
		out["max_live"] = maxi(out["max_live"], b.rain_live.size())
		if circle:
			var rel := p.global_position - mid
			rel.y = 0.0
			if rel.length() < 0.5:
				rel = Vector3.RIGHT
			var tang := Vector3(-rel.z, 0, rel.x).normalized()
			var mv := (tang - rel.normalized() * clampf((rel.length() - 4.0) * 0.5, -1.0, 1.0)).normalized()
			p.bot_move = Vector2(mv.x, mv.z)
		for r in b.rain_live:
			if not is_instance_valid(r):
				continue
			if r is DaggerRain:
				var dr := r as DaggerRain
				if dr.resolved and not seen.has(dr.get_instance_id()):
					seen[dr.get_instance_id()] = true
					out["sets"].append("%s%s:%s" % [dr.kind, "" if dr.layer == 0 else "2", "parried" if dr.parried else ("hurt(" + dr.dbg + ")" if dr.hurt_player else "avoided")])
				if shots:
					if dr.locked and dr.t > dr.hit_at - 0.25:
						_shot_once("23_boss_rain_ring", taken)
					if dr.landed >= 4:
						_shot_once("23b_boss_rain_hit", taken)
					if dr.kind == "red" and dr.layer == 1 and dr.t > dr.hit_at - 0.3:
						_shot_once("23c_boss_rain_double", taken)
			else:
				var f := r as DaggerFinale
				out["finale"] = {"blocked": "%d/%d" % [f.blocked, f._seq.size()], "seq_hits": f.seq_hits, "finale_parried": f.finale_parried, "finale_hurt": f.finale_hurt, "len_s": snappedf(f.hit_at, 0.1)}
				if shots:
					if f.phase == "gather" and f.t >= DaggerFinale.N_BODY * DaggerFinale.GATHER_GAP:
						_shot_once("24a_finale_body_ring", taken)
					if f.phase == "charge" and f.t >= f.warn_at + 0.05:
						_shot_once("24b_finale_blue_warn", taken)
					if f.phase == "charge" and f.t >= f.warn_at + 1.8:
						_shot_once("24c_finale_charging", taken)
					if f.phase == "fire" and f.blocked >= 8:
						_shot_once("24d_finale_block", taken)
					if f.phase == "fire" and f.blocked >= 36:
						_shot_once("24e_finale_block_head", taken)
					if f.phase == "dome" and f.t >= f.dome_at + DaggerFinale.DOME_APPEAR + 0.4:
						_shot_once("24f_finale_dome", taken)
					if f.t >= f.cue_at + 0.15 and f.t < f.hit_at:
						_shot_once("24g_finale_cue", taken)
					if f.finale_parried and f.t >= f.hit_at + 0.06:
						_shot_once("24h_finale_parry", taken)
					if f.finale_parried and f.t >= f.hit_at + 0.4:
						_shot_once("24i_finale_parry_after", taken)
		await get_tree().process_frame
	bot = was_bot
	return out


func _shot_once(name: String, taken: Dictionary) -> void:
	if taken.has(name) or _busy:
		return
	taken[name] = true
	shot(name)


## 단검비만 빠르게: 보스 층에서 일반 단검비(노랑) 4번을 두 번 → 봇이 구르기로 다 피하는지(판정 순간 상태를 함께 출력)
func _test_rain_only() -> void:
	var p := G.player
	no_map = true
	G.start_run()
	await wait(0.5)
	G.debug_goto_floor(6)
	await wait(0.6)
	var b := G.boss
	await until(func(): return b.state == "chase", 10.0)
	p.hp = 99
	bot = true
	for k in 2:
		await until(func(): return b.state == "chase" or b.state == "recover", 10.0)
		b._start_rain()
		b.rain_plan.assign(["single", "single", "single", "single"])
		_dodge_mon(b)
		var res := await _watch_rain(b, false)
		print("RAIN_ONLY run=%d sets=%s" % [k, res["sets"]])
		await until(func(): return b.state != "step", 2.0)


func _dodge_mon(b: Boss) -> void:
	var p := G.player
	var prev := 0.0
	var t0 := Time.get_ticks_msec()
	while b.state == "rain":
		if p.dodge_t > 0.0 and prev <= 0.0:
			var th := INF
			for r in b.rain_live:
				if is_instance_valid(r) and r is DaggerRain:
					th = minf(th, r.hit_at - r.t)
			print("DODGE at=%dms stam_after=%.2f rain_th=%.2f" % [Time.get_ticks_msec() - t0, p.stamina, th])
		prev = p.dodge_t
		await get_tree().physics_frame


## 다크소울식 흰 줄: 맞은 뒤 방금 잃은 체력이 흰 줄로 남아 잠깐 멈췄다가 천천히 현재 체력까지 따라오는지(적 막대·하트)
func _test_hp_trail() -> void:
	await _clear_and_center()
	_equip_test([])
	var p := G.player
	p.invuln = 99.0
	var g := _spawn_test(Goblin.new(), 1.6) as Goblin
	g.hp = 100
	g.max_hp = 100
	g.atk_cd = 99.0
	await wait(0.3)
	g.stun = 0.0
	g.global_position = p.global_position + Vector3(-sin(G.cam_yaw), 0, -cos(G.cam_yaw)) * 1.6
	p.set_empowered(true)
	p.atk_t = -1.0
	p.press_attack()
	var ok: bool = await until(func(): return g.hp < 100, 1.0)
	var r: String = await _trail_watch(g._trail, func(): return g._fill, "29a_hp_trail_enemy", 1500)
	print("HP_TRAIL enemy hit=%s lost=%d fill=%.2f %s" % [ok, 100 - g.hp, g._fill, r])
	# 1층 고블린(39)을 평타로 쓰러뜨릴 때: 다음 대를 때리기 직전에 흰 줄이 남아 있는지
	g.max_hp = 39
	g.hp = 39
	await wait(0.6)
	var left := []
	for k in 6:
		if g.dead or g.hp <= 0:
			break
		g.stun = 0.0
		g.global_position = p.global_position + Vector3(-sin(G.cam_yaw), 0, -cos(G.cam_yaw)) * 1.6
		var tp := Time.get_ticks_msec()
		var h0 := g.hp
		var gap := maxf(g._trail.value - g._fill, 0.0)
		p.atk_t = -1.0
		p.press_attack()
		# 칼이 닿기 직전 프레임에 흰 줄이 얼마나 남았는지
		while g.hp == h0 and Time.get_ticks_msec() - tp < 450:
			gap = maxf(g._trail.value - g._fill, 0.0)
			await get_tree().process_frame
		left.append("%.2f" % gap)
		while Time.get_ticks_msec() - tp < 500:
			await get_tree().process_frame
	print("HP_TRAIL combo hp=39 press_every=0.5s trail_left_when_next_hit_lands=", left, " (0 = 이미 다 사라짐; 첫 값은 첫 대)")
	# 쓰러진 뒤: 막대가 그 자리에 남아 마지막 흰 줄이 0까지 줄어드는지
	var bar := g.hpbar
	var kill_t := Time.get_ticks_msec()
	var died := g.dead
	var shot_k := false
	var bar_left := 0.0
	while died and is_instance_valid(bar) and Time.get_ticks_msec() - kill_t < 3000:
		if not shot_k and Time.get_ticks_msec() - kill_t > 120:
			shot_k = true
			bar_left = float(bar.get_instance_shader_parameter("trail"))
			await shot("29c_hp_trail_kill")
		await get_tree().process_frame
	print("HP_TRAIL kill died=%s bar_stays_after_death_ms=%d trail_at_0.12s=%.2f bar_freed_after=%s" % [died, Time.get_ticks_msec() - kill_t, bar_left, str(not is_instance_valid(bar))])
	if is_instance_valid(g):
		G.enemies.erase(g)
		g.queue_free()
	p.set_empowered(false)
	# 하트: 2개를 한꺼번에 잃으면 하얀 하트 2개가 남았다가 위에서부터 줄어듦
	p.hp = Player.MAX_HP
	await wait(0.3)
	p.invuln = 0.0
	p.dodge_t = 0.0
	p.hurt(p.global_position + p.forward() * 2.0, 2, true)
	var rh: String = await _trail_watch(G.hud._heart_trail, func(): return float(p.hp), "29b_hp_trail_hearts", 1500)
	print("HP_TRAIL hearts hp=%d %s" % [p.hp, rh])
	p.hp = Player.MAX_HP
	p.invuln = 0.0


## 흰 줄을 0.1초마다 재서, 다 사라지는(현재 체력에 닿는) 데 걸린 시간을 돌려줌. 0.2초쯤에 사진.
func _trail_watch(tr: HpTrail, cur: Callable, shot_name: String, max_ms: int) -> String:
	var t0 := Time.get_ticks_msec()
	var samples := []
	var gone := -1
	var shot_done := false
	while Time.get_ticks_msec() - t0 < max_ms:
		var ms := Time.get_ticks_msec() - t0
		var c: float = cur.call()
		if not shot_done and ms > 150:
			shot_done = true
			await shot(shot_name)
		if samples.size() < int(ms / 100.0) + 1:
			samples.append("%d:%.2f" % [ms, tr.value])
		if gone < 0 and tr.value <= c + 0.002:
			gone = ms
		await get_tree().process_frame
	return "gone_ms=%d samples(ms:value)=%s" % [gone, " ".join(samples)]


## 상자 카드가 열려 있으면 봇이 잠깐 뒤 첫 장을 고름(처음 한 번은 사진)
func _bot_pick() -> void:
	var pk = G.hud.picker
	if not auto_pick or not is_instance_valid(pk):
		_pick_seen = -1
		return
	if _pick_seen < 0:
		_pick_seen = Time.get_ticks_msec()
	if pk.picked >= 0 or Time.get_ticks_msec() - _pick_seen < 700:
		return
	if not _flags.has("06b_relic_cards"):
		_once("06b_relic_cards")
		_pick_seen = Time.get_ticks_msec() - 400
		return
	var names := []
	for c in pk.cards:
		names.append(c["id"] if c["kind"] == "relic" else "heal+%d" % c["amount"])
	pk.pick(0)
	print("RELIC_PICK floor=%s cards=%s picked=%s" % [GameMain.floor_name(G.floor_n), str(names), names[0]])


## 유물 카드: 3장(겹치지 않고 이미 가진 유물은 안 나옴), 모자라면 회복 카드로 채움, 고르면 적용되고 게임이 다시 흐름
func _test_relic_pick() -> void:
	await _clear_and_center()
	bot = false
	auto_pick = false
	var p := G.player
	var out_s := []
	var cases := [[], ["bell", "crystal", "crit_shield"], ["bell", "pocket_watch", "crit_shield", "black_heart", "crystal"]]
	for ci in cases.size():
		var have: Array = cases[ci]
		G.owned.assign(have)
		G.equipped = ["", "", "", ""]
		G.slots_open = 2
		G._relics_changed()
		p.hp = 2
		var cards := G.deal_cards()
		var names := []
		var bad := 0
		for c in cards:
			if c["kind"] == "relic":
				names.append(c["id"])
				if have.has(c["id"]):
					bad += 1
			else:
				names.append("heal+%d" % c["amount"])
		var uniq := {}
		for nm in names:
			if not str(nm).begins_with("heal"):
				uniq[nm] = true
		G.hud.open_pick(cards, G.take_card)
		await wait(0.6)
		var paused := get_tree().paused
		await shot("30_relic_cards_owned%d" % have.size())
		# 0: 클릭(첫 장), 1: 숫자 키 2, 2: 회복 카드
		var want := 0
		if ci == 1:
			want = 1
			var ev := InputEventKey.new()
			ev.keycode = KEY_2
			ev.pressed = true
			Input.parse_input_event(ev)
		else:
			G.hud.picker.pick(0)
		await wait(0.6)
		out_s.append("owned%d cards=%s dup_or_owned=%d relics_unique=%s paused_while_open=%s picked=%s closed=%s resumed=%s hp=%d owned_after=%s equipped=%s" % [
			have.size(), str(names), bad, str(uniq.size() == names.filter(func(x): return not str(x).begins_with("heal")).size()), str(paused), str(names[want]),
			str(G.hud.picker == null), str(not get_tree().paused), p.hp, str(G.owned), str(G.equipped)])
	for line in out_s:
		print("RELIC_PICK_TEST ", line)
	# 상자가 나오는 층: 스테이지의 1·3·5층만 유물 카드
	var fl := []
	for f in range(1, 13):
		G.floor_n = f
		fl.append("%s:%s" % [GameMain.floor_name(f), "card" if G.chest_has_relic() else "potion"])
	G.floor_n = 1
	print("RELIC_PICK_FLOORS ", " ".join(fl), " slots@1-1..2-1=", [Hud.slots_for(1), Hud.slots_for(2), Hud.slots_for(3), Hud.slots_for(4), Hud.slots_for(5), Hud.slots_for(6), Hud.slots_for(7)])
	_equip_test([])
	p.hp = Player.MAX_HP
	auto_pick = true


## 상자방 확인: 있음, 방 목록 밖(적 배치 대상 아님), 바닥 칸이 상자방 둘레로 새지 않음, 들어가는 길은 복도 하나(그 복도는 상자방과 방 하나에만 닿음), 복도 길이
func _chest_room_check(D: Dungeon) -> String:
	if not D.chest_rect.has_area():
		return "none"
	var r := D.chest_rect
	for c in D.floor_cells():
		if D.is_chest_cell(c) and D.room_at(c) >= 0:
			return "bad:in_room_list"
	# 상자방 둘레에서 바닥으로 이어지는 칸 = 복도 끝 칸들뿐이어야 함
	var corr := {}
	for c in D.chest_corr:
		corr[c] = true
	var openings := 0
	for y in range(r.position.y - 1, r.end.y + 1):
		for x in range(r.position.x - 1, r.end.x + 1):
			var c := Vector2i(x, y)
			if r.has_point(c) or not D.is_floor_cell(x, y):
				continue
			if not corr.has(c):
				return "bad:leak@%s" % str(c)
			openings += 1
	# 복도: 상자방·자기 복도·붙은 방 하나에만 닿음
	var touch_rooms := {}
	for c in D.chest_corr:
		for dd in [Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1)]:
			var n: Vector2i = c + dd
			if not D.is_floor_cell(n.x, n.y) or corr.has(n) or D.is_chest_cell(n):
				continue
			var ra := D.room_at(n)
			if ra < 0:
				return "bad:corr_touches_other_path@%s" % str(n)
			touch_rooms[ra] = true
	if touch_rooms.size() != 1:
		return "bad:corr_rooms=%d" % touch_rooms.size()
	return "ok corridor=%dm x %dm room=%dx%dm openings=%d host=%d" % [Dungeon.CHEST_CORR * 2, Dungeon.CORR_W * 2, r.size.x * 2, r.size.y * 2, openings, touch_rooms.keys()[0]]


## UI: 패링 스티커 · 연속 패링 카운터 · 도장 안내 문구, 일시정지 메뉴(요약 · 설정 · 조작법 · 다시 묻기),
## 다시 시작 · 처음 화면으로, 시작 화면 두 쪽(첫 화면 · 출발 준비)과 연습 설정, 준비 중 계열은 못 고름.
func _test_ui() -> void:
	bot = false
	var p := G.player
	p.invuln = 99.0
	p.bot_move = Vector2.ZERO
	var kinds := ["parry", "charged", "parry", "heavy"]
	for i in kinds.size():
		G.hud.parry_pop(p.global_position + Vector3(0.8, 1.4, 0), kinds[i])
		G.hud.combo_add()
		await wait(0.12)
	G.hud.banner("방 정리!", "출구가 열렸어요", Color("ff9a4a"), 1.1, true)
	await wait(0.2)
	await shot("50_ui_parry_combo")
	print("UI_COMBO combo=", G.hud.combo, " best=", G.stats.get("best_chain"))
	G.hud.combo_break()
	print("UI_COMBO_BREAK combo=", G.hud.combo)
	await wait(0.5)
	G.hud.open_pause()
	await wait(0.35)
	await shot("51_pause_summary")
	G.hud.pause.show_tab("settings")
	await wait(0.25)
	await shot("52_pause_settings")
	var ps := G.hud.pause.settings
	print("UI_PAUSE paused=", get_tree().paused, " settings_embedded=", ps != null and ps.embedded, " sliders=", ps.sliders.keys() if ps else [])
	G.hud.pause.show_tab("controls")
	await wait(0.25)
	await shot("53_pause_controls")
	G.hud.pause._ask("처음부터 다시 시작할까요?", "지금 도전은 사라지고 같은 출발 준비로 다시 시작해요.", "다시 시작", func(): pass)
	await wait(0.3)
	await shot("54_pause_confirm")
	print("UI_CONFIRM esc_closes_dialog_first=", G.hud.pause.back(), " pause_still_open=", G.hud.pause != null)
	G.hud.close_pause()
	print("UI_PAUSE_CLOSED paused=", get_tree().paused, " state=", G.state)
	G.restart_run()
	await wait(1.3)
	print("UI_RESTART state=", G.state, " floor=", G.floor_n, " title_floor=", G.hud.title_floor, " hp=", G.player.hp, " pause_open=", G.hud.pause != null, " paused=", get_tree().paused)
	G.quit_to_title()
	await wait(1.1)
	print("UI_TITLE state=", G.state, " title_shown=", G.hud.title_layer != null, " enemies=", G.enemies.size(), " hud_visible=", G.hud.hud_root.visible)
	await shot("55_title_main")
	G.hud.title_confirm()
	await wait(0.4)
	await shot("56_title_prep")
	G.hud.title_layer._pick_style("echo")
	print("UI_STYLE after_locked_pick=", G.hud.title_style, " page=", G.hud.title_layer.page)
	G.hud.title_layer.open_practice(true)
	await wait(0.3)
	await shot("57_title_practice")
	print("UI_BACK esc_closes_practice=", G.hud.title_layer.back(), " practice_open=", G.hud.title_layer._practice.visible)
	G.hud.title_confirm()   # 출발
	await wait(1.3)
	print("UI_START state=", G.state, " floor=", G.floor_n, " title_gone=", G.hud.title_layer == null)
	p.invuln = 0.0
