extends Node
## 자동 점검: 봇이 직접 플레이하며 스크린샷을 남깁니다.
## 실행: godot --path . -- --test     (결과: tests/out/*.png)

var G: GameMain
var bot := false
var out := ""
var _shot_parry := false
var _shot_warn := false
var _shot_bonk := false
var _busy := false
var _log_t := 0


func _ready() -> void:
	G = GameMain.I
	out = ProjectSettings.globalize_path("res://tests/out/")
	DirAccess.make_dir_recursive_absolute(out)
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


func wait(s: float) -> void:
	await get_tree().create_timer(s, true, false, true).timeout


func until(cond: Callable, timeout: float) -> void:
	var end := Time.get_ticks_msec() + int(timeout * 1000.0)
	while not cond.call() and Time.get_ticks_msec() < end:
		await get_tree().process_frame


func _on_parried(perfect: bool) -> void:
	if not _shot_parry:
		_shot_parry = true
		shot("05_parry_" + ("perfect" if perfect else "normal"))


func _run() -> void:
	await wait(1.5)
	await shot("01_title")
	G.title_start()
	await wait(0.8)
	await shot("02_choose")
	G.pick_choice(0)
	bot = true
	await wait(0.5)
	await shot("03_start")
	await until(func(): return G.carrying, 6.0)
	await wait(0.6)
	await shot("04_absorb")
	await until(func(): return G.state != "play", 80.0)
	await wait(0.5)
	await shot("06_stage1_" + G.state)
	print("STAGE1 ", G.state, " ", G.stats, " owned=", G.owned)
	await until(func(): return G.state == "choose", 10.0)
	await wait(0.8)
	await shot("07_choose2")
	G.pick_choice(0)
	await until(func(): return G.state != "play", 100.0)
	await wait(0.5)
	await shot("09_stage2_" + G.state)
	print("STAGE2 ", G.state, " ", G.stats, " owned=", G.owned, " best_combo=", G.best_combo)
	print("TEST DONE")
	get_tree().quit()


func _process(_d: float) -> void:
	if Time.get_ticks_msec() > _log_t:
		_log_t = Time.get_ticks_msec() + 5000
		print("T%d state=%s stage=%d z=%.1f/%.1f carry=%s integ=%d ts=%.2f %s" % [Time.get_ticks_msec() / 1000, G.state, G.stage, G.player.global_position.z, G.goal_z, G.carrying, G.integrity, Engine.time_scale, G.stats])


func _physics_process(_d: float) -> void:
	if not bot or G.state != "play":
		return
	var p := G.player
	# 길 가운데를 따라 앞으로
	p.bot_move = Vector2(clampf(-p.global_position.x * 0.6, -1.0, 1.0), -1.0)
	for c in G.world.get_children():
		var s := c as Shot
		if s and not s.reflected:
			var d := s.global_position.distance_to(p.chest())
			if s.spike:
				if d < 3.2:
					p.press_dash(Vector3(1.0 if p.global_position.x < 0.0 else -1.0, 0, -0.4))
			else:
				# 첫 스테이지에서 한 번은 일부러 맞아 피격 처리도 확인
				if G.stage == 1 and G.stats["hurt"] == 0 and G.carrying:
					continue
				if not s.has_meta("late"):
					s.set_meta("late", randf() < 0.5)
				var trigger := 1.25 if s.get_meta("late") else p.parry_radius + 0.25
				if d < trigger:
					p.press_parry()
			if not _shot_warn and G.carrying:
				for e in G.enemies:
					var t := e as Turret
					if t and t.charging and t.charge_t > 0.4:
						_shot_warn = true
						shot("04b_telegraph")
						break
		var b := c as Bonker
		if b and not b.dead and b.state == "wind":
			if not _shot_bonk and b.t > 0.3:
				_shot_bonk = true
				shot("08_bonker_wind")
			if b.t > Bonker.WIND - 0.1:
				p.press_parry()
