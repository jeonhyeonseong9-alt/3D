class_name DaggerRain
extends Node3D
## 그림자 단검비 한 번(단검 고리 하나).
## 1) 플레이어 몸통 높이에 단검들이 하나씩 나타나 둥글게 둘러싸고 몸통을 겨눔
##    고리는 끝까지 플레이어를 따라다님 → 앞으로 달리기만 해서는 못 피하고, 타이밍으로만 파훼
## 2) 첫 단검이 닿기 0.42초 전: 섬광, 단검들이 뒤로 살짝 물러나 떨림(찌를 준비)
## 3) 단검들이 고리를 따라 아주 짧은 간격으로 차례차례 몸통으로 날아듦(날아가는 중에도 플레이어를 쫓음)
## 첫 단검이 닿는 순간 한 번에 판정:
##   kind = "yellow"(일반 단검비): 회피(구르기 무적)로 피하거나, 회심의 방패를 끼고 차징 패링
##   kind = "red"(연속 단검비의 한 고리): 패링(차징 패링 포함)하면 남은 단검이 전부 튕겨 나감

const N := 14               # 단검 수
const RING_R := 2.3         # 몸통 둘레 고리 반지름
const RING_H := 0.95        # 몸통 높이
const PULL_R := 0.7         # 찌를 준비: 바깥쪽으로 물러나는 거리
const WARN := 0.42          # 섬광 → 첫 단검이 닿을 때까지(게임 전체 규칙과 같음)
const FLIGHT := 0.14        # 단검 하나가 날아오는 시간
const SPREAD := 0.3         # 첫 단검 ~ 마지막 단검이 닿는 시간 차
const APPEAR := 0.45        # 단검들이 하나씩 나타나는 시간

var kind := "yellow"
var layer := 0              # 연속 단검비의 두 번째 고리 = 1(조금 더 넓고 높게, 반대로 돎)
var hit_at := 1.2           # 첫 단검이 닿는 시각(생성 후 초)
var boss: Enemy
var t := 0.0
var done := false
var target := Vector3.ZERO  # 고리 중심(= 플레이어 발밑, 계속 따라감)
var locked := false         # 섬광이 터지고 찌를 준비에 들어감
var resolved := false       # 첫 단검이 닿아 판정이 끝남
var parried := false
var hurt_player := false
var landed := 0
var dbg := ""               # 판정 순간 플레이어 상태(점검용)

var _daggers: Array[Node3D] = []
var _land_at: Array[float] = []
var _from: Array[Vector3] = []
var _state: Array[int] = []      # 0 고리, 1 날아감, 2 끝남
var _spin0 := 0.0
var _mark: Telegraph


func _ready() -> void:
	var G := GameMain.I
	var pp := G.player.global_position
	target = Vector3(pp.x, 0, pp.z)
	_spin0 = randf() * TAU
	var col := Enemy.RED if kind == "red" else Enemy.YELLOW
	for i in N:
		var d := make_dagger(self, col)
		d.scale = Vector3.ZERO
		_daggers.append(d)
		# 고리를 따라 차례차례(첫 단검 → 마지막 단검이 한 바퀴 돌며 날아듦)
		_land_at.append(hit_at + SPREAD * float(i) / float(N - 1))
		_from.append(Vector3.ZERO)
		_state.append(0)
	_mark = Telegraph.make("circle", col)
	G.world.add_child(_mark)
	Sfx.play("vanish", 1.6 if kind == "red" else 1.3, -8.0)


## 단검 하나(칼끝이 로컬 -Z, look_at 방향)
static func make_dagger(parent: Node3D, col: Color, blade: StandardMaterial3D = null) -> Node3D:
	var n := Node3D.new()
	parent.add_child(n)
	var blade_col := col.lerp(Color("f4f0ff"), 0.55)
	var b := Toon.add(n, Toon.box(Vector3(0.11, 0.035, 0.78)), blade_col, Vector3(0, 0, -0.39), true, 1.4)
	if blade:
		b.material_override = blade
	Toon.add(n, Toon.box(Vector3(0.36, 0.07, 0.07)), Color("2e2048"), Vector3.ZERO, true)
	var grip := Toon.add(n, Toon.cyl(0.035, 0.035, 0.26, 6), Color("4a3570"), Vector3(0, 0, 0.14), true)
	grip.rotation.x = PI / 2
	Toon.add(n, Toon.sphere(0.05, 8), Color("ffcf4a"), Vector3(0, 0, 0.28), false, 0.8)
	for c in n.get_children():
		(c as GeometryInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return n


func ring_pos(i: int, pull: float) -> Vector3:
	var dir := -1.0 if layer == 1 else 1.0
	var a := _spin0 + TAU * i / N + t * 0.7 * dir
	var r := RING_R + layer * 0.6 + PULL_R * pull
	return target + Vector3(cos(a) * r, RING_H + layer * 0.45 + sin(t * 6.0 + i) * 0.04, sin(a) * r)


## 첫 단검이 닿을 때까지 남은 시간(봇·디버그용). 판정이 끝났으면 INF.
func time_to_hit() -> float:
	return hit_at - t if not resolved and t < hit_at else INF


func _physics_process(delta: float) -> void:
	var G := GameMain.I
	if G.state != "play" or not is_instance_valid(G.player):
		return
	t += delta
	var p := G.player
	var pp := p.global_position
	# 고리는 끝까지 플레이어를 따라감(달려서 벗어날 수 없음)
	target = target.lerp(Vector3(pp.x, 0, pp.z), 1.0 - exp(-14.0 * delta))
	var warn_t := hit_at - WARN
	if not locked and t >= warn_t:
		_lock()
	if _mark:
		if locked:
			_mark.circle(target, RING_R + layer * 0.6, clampf((t - warn_t) / WARN, 0.0, 1.0), 0.85)
		else:
			_mark.circle(target, RING_R + layer * 0.6, 0.0, 0.25 * clampf(t / APPEAR, 0.0, 1.0))
	var pull := 0.0
	if locked:
		pull = ease(clampf((t - warn_t) / 0.18, 0.0, 1.0), 0.4)   # 휙 물러남
	var aim := p.chest()
	for i in N:
		var d := _daggers[i]
		match _state[i]:
			0:
				var appear := clampf((t - APPEAR * float(i) / N) / 0.12, 0.0, 1.0)
				d.scale = Vector3.ONE * appear
				var rp := ring_pos(i, pull)
				if locked:
					rp += Vector3(randf_range(-1, 1), randf_range(-1, 1), randf_range(-1, 1)) * 0.03 * pull   # 떨림
				d.global_position = rp
				if rp.distance_to(aim) > 0.1:
					d.look_at(aim, Vector3.UP)
				if t >= _land_at[i] - FLIGHT:
					_state[i] = 1
					_from[i] = rp
					if i % 3 == 0:
						Sfx.play("swoosh", randf_range(1.4, 1.7), -12.0)
			1:
				# 날아가는 중에도 몸통을 쫓음(칼끝이 몸통에 닿는 자리까지)
				var k := clampf((t - (_land_at[i] - FLIGHT)) / FLIGHT, 0.0, 1.0)
				var to := aim - (aim - _from[i]).normalized() * 0.55
				d.global_position = _from[i].lerp(to, k * k)   # 끝으로 갈수록 빨라짐
				if d.global_position.distance_to(aim) > 0.1:
					d.look_at(aim, Vector3.UP)
				if k >= 1.0:
					_state[i] = 2
					_arrive(i)
	if t >= hit_at + SPREAD + 0.05 and not done:
		done = true
		if _mark:
			_mark.vanish()
			_mark = null
		var tw := create_tween()
		tw.tween_interval(0.5)
		tw.tween_callback(queue_free)


func _lock() -> void:
	locked = true
	if is_instance_valid(boss):
		boss.flash_cue(GameMain.I.player.chest() + Vector3(0, 1.3, 0), kind)
	Sfx.play("swoosh", 0.7, -4.0)


## 단검 하나가 몸통에 닿음. 첫 단검에서 판정, 나머지는 결과에 따라 튕기거나 지나감.
func _arrive(i: int) -> void:
	var G := GameMain.I
	var p := G.player
	var d := _daggers[i]
	landed += 1
	if not resolved:
		resolved = true
		var from := _from[i]
		dbg = "dodge_t=%.2f invuln=%.2f stam=%.1f stagger=%.2f" % [p.dodge_t, p.invuln, p.stamina, p.stagger_t]
		if kind == "red":
			parried = p.try_parry(from)
		else:
			# 일반 단검비 = 강공격: 회심의 방패 + 차징 패링으로만 받아냄
			parried = p.try_parry(from, true)
			if not parried and p.parry_on:
				G.dodge_only_warn(p.chest())
		if not parried and p.hurt(from, 1):
			hurt_player = true
	if parried:
		# 패링: 단검이 칼에 튕겨 나감
		Sfx.play("clash", randf_range(1.5, 1.9), -9.0)
		Fx3D.burst(d.global_position, Color("fff4c0"), 6, 5.0, 0.05, 0.25)
		var out := d.global_position - p.chest()
		out.y = 0.0
		out = out.normalized() if out.length() > 0.01 else Vector3.RIGHT
		var tw := d.create_tween()
		tw.tween_property(d, "global_position", d.global_position + out * 2.5 + Vector3(0, 2.2, 0), 0.3).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_QUAD)
		tw.parallel().tween_property(d, "rotation:x", d.rotation.x + 6.0, 0.3)
		tw.tween_property(d, "scale", Vector3.ZERO, 0.15)
		return
	# 맞았거나 피함: 몸을 스치고 반대편으로 지나가 사라짐
	var fwd := -d.global_transform.basis.z
	var tw2 := d.create_tween()
	tw2.tween_property(d, "global_position", d.global_position + fwd * 2.2 + Vector3(0, -0.6, 0), 0.16)
	tw2.tween_property(d, "scale", Vector3.ZERO, 0.12)
	if hurt_player and landed == 1:
		Fx3D.burst(p.chest(), Color("ff5a7a"), 14, 5.0, 0.06, 0.35)
	elif landed % 3 == 0:
		Sfx.play("swoosh", randf_range(1.6, 1.9), -14.0)
