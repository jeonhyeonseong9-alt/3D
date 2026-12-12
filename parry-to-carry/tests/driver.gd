extends Node
## 자동 점검: 봇이 던전을 직접 돌며 스크린샷을 남깁니다.
## 실행: godot --path . -- --test     (결과: tests/out/*.png)
## 봇은 빨간 빛 공격을 패링하고, 노란 빛 공격은 회피하고, 강화 평타로 반격합니다.

var G: GameMain
var bot := false
var out := ""
var _busy := false
var _log_t := 0
var _flags := {}


func _ready() -> void:
	G = GameMain.I
	process_mode = Node.PROCESS_MODE_ALWAYS
	out = ProjectSettings.globalize_path("res://tests/out/")
	DirAccess.make_dir_recursive_absolute(out)
	for f in DirAccess.get_files_at(out):
		DirAccess.remove_absolute(out + f)
	G.parried.connect(func(): _once("05_parry"))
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
	await shot("01_title")
	G.start_run()
	await wait(1.4)
	await shot("02_floor1")
	bot = true
	await until(func(): return G.state != "play", 60.0)
	await wait(0.9)
	await shot("06_cleared_" + G.state)
	print("FLOOR1 ", G.state, " ", G.stats, " owned=", G.owned, " equipped=", G.equipped)
	await until(func(): return G.floor_n >= 2 and G.state == "play", 25.0)
	# 노란 빛(회피 전용) 공격도 확인하려고 2층은 확률을 높입니다
	for e in G.enemies:
		e.set("yellow_chance", 0.7)
	await wait(1.2)
	await shot("07_floor2")
	await until(func(): return G.state == "cleared" and G.chest_opened, 70.0)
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

	await until(func(): return G.floor_n >= 4 or G.state == "dead", 120.0)
	print("RUN floor=", G.floor_n, " state=", G.state, " hp=", G.player.hp, " ", G.stats, " equipped=", G.equipped)
	if G.state != "dead":
		await wait(1.0)
		await shot("10_floor%d" % G.floor_n)
		bot = false
		G.player.invuln = 0.0
		G.player.dodge_t = 0.0
		G.player.hp = 1
		G.player.hurt(G.player.global_position + Vector3(1, 0, 0), 1)
	await wait(2.0)
	await shot("11_gameover")
	print("TEST DONE")
	get_tree().quit()


func _process(_d: float) -> void:
	if Time.get_ticks_msec() > _log_t:
		_log_t = Time.get_ticks_msec() + 5000
		print("T%d %s floor=%d hp=%d stam=%.1f emp=%s %s" % [Time.get_ticks_msec() / 1000, G.state, G.floor_n, G.player.hp, G.player.stamina, G.player.empowered, G.stats])


func _go(p: Player, target: Vector3, stop: float = 0.2) -> void:
	var d := target - p.global_position
	d.y = 0.0
	if d.length() < stop:
		p.bot_move = Vector2.ZERO
	else:
		var n := d.normalized()
		p.bot_move = Vector2(n.x, n.z)


func _physics_process(_d: float) -> void:
	if not bot or get_tree().paused:
		return
	var p := G.player
	if G.state == "cleared":
		if G.chest and not G.chest_opened:
			_go(p, G.chest.global_position)
		else:
			_go(p, Vector3(0, 0, -G.room_d * 0.5 - 1.0), 0.0)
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
			var dur := Goblin.WIND_RED if g.kind == "red" else Goblin.WIND_YELLOW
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
	# 공격 / 이동
	var t := G.nearest_enemy(p.global_position, 99.0, null)
	if t == null:
		p.bot_move = Vector2.ZERO
		return
	var dist := t.global_position.distance_to(p.global_position)
	var keep := 1.7 if t is Goblin else 1.4
	_go(p, t.global_position, keep)
	if dist < 2.3:
		if p.empowered:
			_flags["emp_pending"] = true
		p.press_attack()
		if _flags.has("emp_pending") and not p.empowered:
			_flags.erase("emp_pending")
			_once("05b_empowered_hit")
