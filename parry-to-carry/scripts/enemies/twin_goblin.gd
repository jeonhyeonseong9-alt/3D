class_name TwinGoblin
extends Goblin
## 쌍칼 고블린(1-3부터). 양손에 칼을 들고 빨간 베기를 두 번 연달아 휘두릅니다.
## 첫 베기(오른손)를 패링해도 멈추지 않고 곧장 왼손으로 두 번째 베기가 들어옵니다.
## 두 번째까지 패링해야 크게 휘청입니다. 두 번째 베기 간격은 매번 조금씩 달라 박자를 외울 수 없습니다.
##
## 강공격(노란 빛, 패링 불가)은 일반 고블린의 회전베기 대신 원거리 "X자 검기"입니다.
## - 멀리 있을 때(공격 차례를 받는 순간 WAVE_MIN_D 이상): WAVE_CHANCE 확률로 그 자리에서 쌍칼을 크게 휘둘러 검기를 날림.
## - 붙어 있을 때: 더 낮은 BACKDASH_CHANCE 확률로 뒤로 고속 이동한 뒤 검기를 날림.
## 검기가 지나갈 길은 바닥의 노란 반투명 띠로 미리 보이고, 안쪽 띠가 끝까지 차오르면 발사됩니다.

const GAP_MIN := 0.5
const GAP_MAX := 0.64
## 첫 베기를 패링당했을 때는 살짝만 밀림(바로 두 번째 베기로 이어짐)
const FIRST_PARRY_KNOCK := 2.5
const WAVE_MIN_D := 4.0
const WAVE_WIND := 1.15     # 검기 준비 시간(쌍칼을 머리 위로 X자로 모음)
const WAVE_LOCK := 0.35     # 발사 몇 초 전에 방향 고정(이후 띠가 깜빡임)
const DASH_SPEED := 13.0
const DASH_TIME := 0.32

var combo := 0   # 0 = 첫 베기 준비, 1 = 두 번째 베기 준비
var gap := 0.56
var blade_r: Node3D
var blade_l: Node3D
## 검기 확률(일반 고블린 강공격 8%와 비슷하게 / 붙어 있을 때는 더 낮게)
var wave_chance := 0.35      # 멀리서 공격 차례를 받으면 그 자리에서 검기
var backdash_chance := 0.2   # 붙어 있으면 뒤로 빠진 뒤 검기
var _heavy_last := false     # 강공격은 두 번 연속으로 안 씀
var _far_cd := 3.0          # 바깥 원에서 서성일 때 검기 시도 간격
var lane: Telegraph
var wave_dir := Vector3.FORWARD
var wave_len := 10.0
var _ghost_t := 0.0


func _init() -> void:
	skin_col = Color("e8945e")


func _ready() -> void:
	super._ready()
	blade_r = weapon
	# 왼손 칼(오른손 칼과 같은 모양, 거울 위치)
	blade_l = Node3D.new()
	blade_l.position = Vector3(-0.55, 0.6, -0.05)
	body.add_child(blade_l)
	Toon.add(blade_l, Toon.sphere(0.11, 12), skin_col)
	Toon.add(blade_l, Toon.cyl(0.035, 0.035, 0.22, 8), Color("5a3a2c"), Vector3(0, 0.1, 0))
	Toon.add(blade_l, Toon.box(Vector3(0.24, 0.04, 0.06)), Color("8a8aa0"), Vector3(0, 0.22, 0))
	var bl := MeshInstance3D.new()
	bl.mesh = Toon.box(Vector3(0.13, 0.56, 0.035))
	var bm := Toon.mat(Color("c9cfe0"), true, 0.0, 0.02)
	bl.material_override = bm
	bl.position = Vector3(0, 0.5, 0)
	blade_l.add_child(bl)
	glow_mats.append(bm)
	# 빨간 머리띠 + 뒤로 날리는 매듭: 초록 고블린과 한눈에 구별
	var band := Toon.add(body, Toon.cyl(0.47, 0.5, 0.11, 24), Color("d8344a"), Vector3(0, 0.93, 0))
	band.rotation.x = -0.12
	for sx in [-1.0, 1.0]:
		var tail := Toon.add(body, Toon.box(Vector3(0.08, 0.3, 0.03)), Color("d8344a"), Vector3(0.09 * sx, 0.86, 0.5))
		tail.rotation = Vector3(0.9, 0.0, 0.35 * sx)
	# 볼의 흉터 줄무늬
	for sx in [-1.0, 1.0]:
		var stripe := Toon.add(body, Toon.box(Vector3(0.14, 0.035, 0.03)), Color("8a3a2a"), Vector3(0.3 * sx, 0.62, -0.42), false)
		stripe.rotation.z = 0.5 * sx
	_collect_mats(blade_l)
	_collect_mats(band)


func setup_floor(floor_n: int) -> void:
	super.setup_floor(floor_n)
	speed = minf(speed + 0.4, 4.4)


func wind_dur() -> float:
	if state == "wave":
		return WAVE_WIND
	if kind == "red" and combo == 1:
		return gap
	return super.wind_dur()


func grant_token() -> void:
	super.grant_token()   # 보통은 다가가서 2연속 베기
	var G := GameMain.I
	var p := G.player.global_position
	if not _heavy_last and global_position.distance_to(p) >= WAVE_MIN_D and randf() < wave_chance and G.dungeon.has_los(global_position, p):
		_heavy_last = true
		_start_wave()   # 멀리 있으면 그 자리에서 검기


## 바깥 원에서 차례를 기다리는 동안: 가끔 원거리 토큰을 받아 그 자리에서 X자 검기
func _wait_extra(delta: float, d: float) -> void:
	if engaged:
		return
	_far_cd -= delta
	if _far_cd > 0.0:
		return
	_far_cd = randf_range(3.0, 6.0)
	var G := GameMain.I
	var p := G.player.global_position
	if randf() < wave_chance and d >= WAVE_MIN_D and G.dungeon.has_los(global_position, p) and G.try_ranged_token(self):
		_far_cd = randf_range(6.0, 9.0)
		_start_wave()

## 강공격(뒤로 빠지기 · X자 검기) 중, 그리고 두 번째 베기를 준비하는 동안은 슈퍼아머
## (첫 베기를 패링하고 강화 평타·회전베기로 때려도 두 번째 베기가 끊기지 않음 — 두 번째도 패링해야 함)
func armor_now() -> String:
	if state == "backdash" or state == "wave":
		return "super"
	if state == "wind" and kind == "red" and combo == 1:
		return "super"
	return super.armor_now()


## 가까이 붙어서 공격할 차례: 보통은 2연속 베기, 가끔 뒤로 빠진 뒤 검기.
func _start_wind() -> void:
	combo = 0
	weapon = blade_r
	swing_dir = 1.0
	if not _heavy_last and randf() < backdash_chance:
		_heavy_last = true
		_start_backdash()
		return
	_heavy_last = false
	state = "wind"
	t = 0.0
	_flared = false
	kind = "red"   # 쌍칼 고블린의 근접 공격은 항상 빨강(패링 가능)
	Sfx.play("warn", 1.0, -9.0)


func _strike() -> void:
	if kind != "red" or combo == 1:
		super._strike()   # 두 번째 베기(여기서 토큰을 돌려줌)
		return
	# 첫 베기: 토큰은 그대로 쥐고 곧장 왼손 베기 준비
	var parried := _red_hit(0.95)
	var first := blade_r
	var tw := first.create_tween()
	tw.tween_interval(0.1)
	tw.tween_property(first, "rotation", Vector3.ZERO, 0.3)
	if parried:
		var away := global_position - GameMain.I.player.global_position
		away.y = 0.0
		knock = (away.normalized() if away.length() > 0.01 else -_fwd()) * FIRST_PARRY_KNOCK
	combo = 1
	weapon = blade_l
	swing_dir = -1.0
	gap = randf_range(GAP_MIN, GAP_MAX)
	t = 0.0
	_flared = false
	set_glow("", 0.0)


## 두 번째 베기 준비 중에 플레이어가 물러나면 따라붙습니다.
func _wind_step(to: Vector3, d: float) -> Vector3:
	if combo == 1 and d > 1.9:
		return to / d * 4.5
	return Vector3.ZERO


func _physics_process(delta: float) -> void:
	if state != "wave" and state != "backdash":
		super._physics_process(delta)
		return
	if dead:
		return
	if _common(delta):
		return
	var G := GameMain.I
	if not active or G.state != "play":
		_move(Vector3.ZERO)
		return
	var p := G.player
	var to := p.global_position - global_position
	to.y = 0.0
	var d := to.length()
	match state:
		"backdash":
			# 뒤로 고속 이동(잔상) → 끝나거나 벽에 닿으면 검기 준비
			t += delta
			_face(p.global_position, delta, 20.0)
			var away := -to / maxf(d, 0.01)
			_move(away * DASH_SPEED * (1.0 - 0.5 * t / DASH_TIME))
			_ghost_t -= delta
			if _ghost_t <= 0.0:
				_ghost_t = 0.05
				Fx3D.afterimage(global_position, 0.75, Color(1.0, 0.55, 0.3), 0.3)
			if t >= DASH_TIME or (t > 0.1 and is_on_wall()):
				_start_wave()
		"wave":
			t += delta
			var k := minf(t / WAVE_WIND, 1.0)
			var locked := t >= WAVE_WIND - WAVE_LOCK
			if not locked:
				_face(p.global_position, delta, 12.0)
				if d > 0.1:
					wave_dir = to / d
				wave_len = G.ray_len(global_position + Vector3(0, 0.95, 0), wave_dir, 24.0)
			# 쌍칼을 머리 위로 X자로 모았다가(기 모으기) 한 번에 내리침
			var e := 1.0 - pow(1.0 - k, 2.0)
			blade_r.rotation = Vector3(lerpf(0.0, 2.5, e), 0.0, lerpf(0.0, -0.7, e))
			blade_l.rotation = Vector3(lerpf(0.0, 2.5, e), 0.0, lerpf(0.0, 0.7, e))
			body.position.x = sin(t * 50.0) * 0.025 * k
			if not _flared and t >= WAVE_WIND - FLARE_LEAD:
				_flared = true
				flash_cue(global_position + Vector3(0, 1.5, 0), "yellow")
			var flick := 1.0 if _flared and fmod(t, 0.08) < 0.04 else 0.0
			set_glow("yellow", k * 0.8 + flick * 0.5)
			if lane:
				var la := (1.0 if fmod(t, 0.1) < 0.05 else 0.4) if locked else 0.3 + 0.4 * k
				lane.lane(global_position + wave_dir * 0.4, wave_dir, maxf(wave_len - 0.4, 0.5), SwordWave.LANE_W, k, la)
			_move(Vector3.ZERO)
			if t >= WAVE_WIND:
				_release_wave()


func _start_backdash() -> void:
	state = "backdash"
	t = 0.0
	_ghost_t = 0.0
	Sfx.play("dash", 0.8)
	Sfx.play("vanish", 1.2, -6.0)


func _start_wave() -> void:
	state = "wave"
	t = 0.0
	_flared = false
	kind = "yellow"
	combo = 0
	var p := GameMain.I.player.global_position
	var to := Vector3(p.x - global_position.x, 0, p.z - global_position.z)
	if to.length() > 0.1:
		wave_dir = to.normalized()
	_clear_lane()
	lane = Telegraph.make("lane", YELLOW)
	GameMain.I.world.add_child(lane)
	Sfx.play("warn_spike", 0.9, -4.0)
	Sfx.play("charge", 1.3, -6.0)


func _release_wave() -> void:
	var G := GameMain.I
	state = "recover"
	t = 0.0
	give_back_token()
	set_glow("", 0.0)
	body.position.x = 0.0
	var w := SwordWave.new()
	w.shooter = self
	w.setup(global_position + wave_dir * 0.6, wave_dir, maxf(wave_len - 0.6, 1.0))
	G.world.add_child(w)
	_clear_lane()
	# 내리치기 → 잠시 뒤 칼을 거둠
	var tw := create_tween().set_parallel()
	tw.tween_property(blade_r, "rotation", Vector3(-1.4, 0.0, 0.9), 0.08)
	tw.tween_property(blade_l, "rotation", Vector3(-1.4, 0.0, -0.9), 0.08)
	tw.chain().tween_interval(0.3)
	tw.chain().tween_property(blade_r, "rotation", Vector3.ZERO, 0.3)
	tw.parallel().tween_property(blade_l, "rotation", Vector3.ZERO, 0.3)
	Fx3D.slash_arc(global_position + Vector3(0, 0.9, 0), rotation.y, Color(1.0, 0.85, 0.3), 2.2, true, 1.0)
	Fx3D.slash_arc(global_position + Vector3(0, 0.9, 0), rotation.y, Color(1.0, 0.85, 0.3), 2.2, true, -1.0)
	Sfx.play("slash_big", 1.15)
	Sfx.play("swoosh", 0.6)
	G.add_shake(0.25)


func _clear_lane() -> void:
	if is_instance_valid(lane):
		lane.vanish(0.2)
	lane = null


func interrupt(t_: float) -> void:
	super.interrupt(t_)
	combo = 0
	_clear_lane()
	if blade_r:
		blade_r.rotation = Vector3.ZERO
		blade_l.rotation = Vector3.ZERO
		weapon = blade_r
	swing_dir = 1.0


func die() -> void:
	_clear_lane()
	super.die()
