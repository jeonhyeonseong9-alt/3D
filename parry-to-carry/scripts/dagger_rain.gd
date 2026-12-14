class_name DaggerRain
extends Node3D
## 그림자 단검비 한 번(단검 고리 하나).
## 1) 플레이어 머리 위에 단검들이 하나씩 나타나 둥글게 둘러싸고 플레이어를 겨눔(플레이어를 따라다님)
## 2) 첫 단검이 꽂히기 0.42초 전: 섬광 + 바닥 경고 원이 그 자리에 고정, 단검들이 뒤로 살짝 물러남(찌를 준비)
## 3) 단검들이 아주 짧은 간격으로 고리를 따라 차례차례 날아와 땅에 꽂힘(꽂힐 때마다 '탁' 소리)
## kind = "yellow": 강공격(패링 불가, 원 밖으로 피하거나 구르기) / "red": 일반 공격(첫 단검에 맞춰 패링하면 전부 튕겨 냄)

const N := 16               # 단검 수
const RING_R := 2.5         # 머리 위 고리 반지름
const RING_H := 3.3         # 머리 위 높이
const PULL_R := 0.9         # 찌를 준비: 바깥쪽으로 물러나는 거리
const PULL_H := 0.6
const WARN := 0.42          # 섬광 → 첫 단검이 꽂힐 때까지(게임 전체 규칙과 같음)
const FLIGHT := 0.15        # 단검 하나가 날아오는 시간
const SPREAD := 0.4         # 첫 단검 ~ 마지막 단검이 꽂히는 시간 차(아주 미세한 간격으로 골고루)
const HIT_R := 1.25         # 경고 원 반지름: 이 안에 있으면 맞음
const LAND_R := 0.95        # 단검이 꽂히는 자리(경고 원 둘레 안쪽)
const APPEAR := 0.45        # 단검들이 하나씩 나타나는 시간

var kind := "yellow"
var layer := 0              # 연속 단검비의 두 번째 고리 = 1(조금 더 높고 넓게)
var hit_at := 1.2           # 첫 단검이 꽂히는 시각(생성 후 초)
var boss: Enemy
var t := 0.0
var done := false
var target := Vector3.ZERO  # 경고 뒤 고정되는 목표(바닥)
var locked := false
var resolved := false       # red: 패링/피격이 정해짐
var parried := false
var hurt_player := false
var landed := 0

var _daggers: Array[Node3D] = []
var _land_at: Array[float] = []
var _from: Array[Vector3] = []
var _to: Array[Vector3] = []
var _state: Array[int] = []      # 0 고리, 1 날아감, 2 꽂힘/튕김
var _center := Vector3.ZERO
var _spin0 := 0.0
var _mark: Telegraph


func _ready() -> void:
	var G := GameMain.I
	_center = G.player.global_position
	_spin0 = randf() * TAU
	var col := Enemy.RED if kind == "red" else Enemy.YELLOW
	for i in N:
		var d := _make_dagger(col)
		d.scale = Vector3.ZERO
		_daggers.append(d)
		# 고리를 따라 차례차례(첫 단검 → 마지막 단검이 한 바퀴 돌며 꽂힘)
		_land_at.append(hit_at + SPREAD * float(i) / float(N - 1))
		_from.append(Vector3.ZERO)
		_to.append(Vector3.ZERO)
		_state.append(0)
	_mark = Telegraph.make("circle", col)
	G.world.add_child(_mark)
	Sfx.play("vanish", 1.6 if kind == "red" else 1.3, -8.0)


func _make_dagger(col: Color) -> Node3D:
	var n := Node3D.new()
	add_child(n)
	# 칼끝이 로컬 -Z(look_at 방향)
	var blade_col := col.lerp(Color("f4f0ff"), 0.55)
	Toon.add(n, Toon.box(Vector3(0.11, 0.035, 0.78)), blade_col, Vector3(0, 0, -0.39), true, 1.4)
	Toon.add(n, Toon.box(Vector3(0.36, 0.07, 0.07)), Color("2e2048"), Vector3.ZERO, true)
	var grip := Toon.add(n, Toon.cyl(0.035, 0.035, 0.26, 6), Color("4a3570"), Vector3(0, 0, 0.14), true)
	grip.rotation.x = PI / 2
	Toon.add(n, Toon.sphere(0.05, 8), Color("ffcf4a"), Vector3(0, 0, 0.28), false, 0.8)
	for c in n.get_children():
		(c as GeometryInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return n


func ring_pos(i: int, pull: float) -> Vector3:
	var a := _spin0 + TAU * i / N + t * 0.7
	var r := RING_R + layer * 0.8 + PULL_R * pull
	return _center + Vector3(cos(a) * r, RING_H + layer * 0.9 + PULL_H * pull + sin(t * 6.0 + i) * 0.05, sin(a) * r)


## 다음 단검이 꽂힐 때까지 남은 시간(봇·디버그용). 다 꽂혔으면 INF.
func time_to_hit() -> float:
	return hit_at - t if not resolved and t < hit_at else INF


func _physics_process(delta: float) -> void:
	var G := GameMain.I
	if G.state != "play" or not is_instance_valid(G.player):
		return
	t += delta
	var p := G.player
	var pp := p.global_position
	var warn_t := hit_at - WARN
	if not locked:
		_center = _center.lerp(Vector3(pp.x, 0, pp.z), 1.0 - exp(-9.0 * delta))
		if t >= warn_t:
			_lock()
	var col := Enemy.RED if kind == "red" else Enemy.YELLOW
	# 바닥 원: 따라다니는 동안은 옅게, 고정된 뒤에는 꽂힐 때까지 차오름
	if _mark:
		if locked:
			_mark.circle(target, HIT_R, clampf((t - warn_t) / WARN, 0.0, 1.0), 0.85)
		else:
			_mark.circle(Vector3(_center.x, 0, _center.z), HIT_R, 0.0, 0.25 * clampf(t / APPEAR, 0.0, 1.0))
	var pull := 0.0
	if locked:
		pull = ease(clampf((t - warn_t) / 0.18, 0.0, 1.0), 0.4)   # 휙 물러남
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
				var aim := (target if locked else _center) + Vector3(0, 0.2 if locked else 1.0, 0)
				if rp.distance_to(aim) > 0.1:
					d.look_at(aim, Vector3.UP)
				if t >= _land_at[i] - FLIGHT:
					_state[i] = 1
					_from[i] = rp
					var a := _spin0 + TAU * i / N + t * 0.7
					_to[i] = target + Vector3(cos(a), 0, sin(a)) * LAND_R * randf_range(0.45, 1.0) + Vector3(0, 0.1, 0)
					d.look_at(_to[i], Vector3.UP)
					# 칼끝(손잡이에서 0.78m 앞)이 바닥에 0.28m 박히는 자리까지 날아감
					_to[i] = _to[i] - (_to[i] - rp).normalized() * 0.5
					if i % 3 == 0:
						Sfx.play("swoosh", randf_range(1.4, 1.7), -12.0)
			1:
				var k := clampf((t - (_land_at[i] - FLIGHT)) / FLIGHT, 0.0, 1.0)
				d.global_position = _from[i].lerp(_to[i], k * k)   # 끝으로 갈수록 빨라짐
				if k >= 1.0:
					_state[i] = 2
					_land(i)
	if t >= hit_at + SPREAD + 0.05 and not done:
		done = true
		if _mark:
			_mark.vanish()
			_mark = null
		# 꽂힌 단검들은 잠시 남았다가 사라짐
		var tw := create_tween()
		tw.tween_interval(1.1)
		for d in _daggers:
			tw.parallel().tween_property(d, "scale", Vector3.ZERO, 0.3)
		tw.tween_callback(queue_free)


func _lock() -> void:
	locked = true
	var pp := GameMain.I.player.global_position
	target = Vector3(pp.x, 0, pp.z)
	_center = target
	if is_instance_valid(boss):
		boss.flash_cue(target + Vector3(0, 2.2, 0), kind)
	Sfx.play("swoosh", 0.7, -4.0)


func _land(i: int) -> void:
	var G := GameMain.I
	var p := G.player
	var d := _daggers[i]
	landed += 1
	var pp := p.global_position
	var inside := Vector2(pp.x - target.x, pp.z - target.z).length() < HIT_R + 0.2
	if kind == "red" and not resolved and inside:
		resolved = true
		parried = p.try_parry(target + Vector3(0, 1.0, 0))
		if not parried and p.hurt(target, 1):
			hurt_player = true
	elif kind == "yellow" and inside and not hurt_player:
		if p.parry_on:
			G.dodge_only_warn(p.chest())
		if p.hurt(d.global_position, 1):
			hurt_player = true
	if parried:
		# 패링: 남은 단검이 모두 칼에 튕겨 나감
		Sfx.play("clash", randf_range(1.5, 1.9), -9.0)
		Fx3D.burst(d.global_position + Vector3(0, 0.4, 0), Color("fff4c0"), 6, 5.0, 0.05, 0.25)
		var out := (d.global_position - target)
		out.y = 0.0
		out = out.normalized() if out.length() > 0.01 else Vector3.RIGHT
		var tw := d.create_tween()
		tw.tween_property(d, "global_position", d.global_position + out * 2.5 + Vector3(0, 2.2, 0), 0.3).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_QUAD)
		tw.parallel().tween_property(d, "rotation:x", d.rotation.x + 6.0, 0.3)
		tw.tween_property(d, "scale", Vector3.ZERO, 0.15)
		return
	# 땅에 꽂힘: 칼끝이 바닥에 박히고 "탁"
	Sfx.play("stick", randf_range(0.9, 1.15), -3.0)
	var tip := d.global_position - d.global_transform.basis.z * 0.78
	Fx3D.burst(Vector3(tip.x, 0.05, tip.z), Color("8a7fa0"), 5, 2.5, 0.05, 0.3)
	G.add_shake(0.05)
