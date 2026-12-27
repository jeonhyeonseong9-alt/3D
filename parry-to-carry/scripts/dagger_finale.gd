class_name DaggerFinale
extends Node3D
## 그림자 단검비 5번째: 최종 단검비
## 1) 몸통 둘레에 단검이 아주 짧은 간격으로 하나씩 원형으로 모임 → 2) 머리 위에도 똑같이 원형으로 모임
##    (자루마다 각도·거리·높이가 조금씩 달라 들쭉날쭉한 고리)
## 3) 파란 경고 + 아주 길게 기를 모음(모든 단검이 파랗게 달아오름)
## 4) 한 자루씩 무작위 순서·불규칙한 간격으로 발사(전체적으로 점점 빨라짐).
##    자루마다 찌르기 직전 살짝 뒤로 빠지며 끝에 빛을 모음(기 모으기) → 찌름
##    차징을 다 모은 채 우클릭을 '누르고 있으면' 전부 막음 — 막을 때마다 패링 효과·화면 흔들림·'챙' 소리
##    못 막으면 고리(몸통·머리 위)마다 하트 1개
## 5) 피날레: 바닥 아래를 뺀 모든 방향(반구)에 단검을 펼쳐 한꺼번에 발사(무거운 소리)
##    빨간 섬광에 맞춰 차징 패링을 '떼야' 막음(계속 누르고 있거나 일반 패링·구르기로는 못 막음, 하트 2개)
## 고리와 반구는 끝까지 플레이어를 따라다님(달려서 벗어날 수 없음).

const N_BODY := 28
const N_HEAD := 22
const GATHER_GAP := 0.045    # 단검이 하나씩 모이는 간격
const BODY_R := 2.7          # 몸통 고리 거리(무작위로 2.0~3.5m)
const BODY_H := 0.95
const HEAD_R := 2.0          # 머리 위 고리 거리(무작위로 1.5~2.6m)
const HEAD_H := 2.75
const PAUSE := 0.25          # 머리 위 고리가 다 모인 뒤 → 파란 경고
const CHARGE := 2.6          # 파란 경고 → 첫 발사(아주 길게 기를 모음)
const GAP0 := 0.09           # 평균 발사 간격: 처음 → 끝(점점 빨라짐), 자루마다 들쭉날쭉
const GAP1 := 0.05
const WINDUP := 0.2          # 찌르기 전 기 모으기(살짝 뒤로 빠짐)
const WIND_PULL := 0.45
const FLIGHT := 0.13
const AFTER_SEQ := 0.6       # 마지막 단검이 닿은 뒤 → 반구가 펼쳐지기 시작
const DOME_R := 3.4
const DOME_APPEAR := 0.7
const DOME_HOLD := 1.2       # 반구가 다 펼쳐진 뒤 → 섬광
const WARN := 0.42           # 섬광 → 피날레가 닿을 때까지(게임 전체 규칙과 같음)
const DOME_FLIGHT := 0.12
const DOME_ROWS := [[0.0, 18], [0.42, 16], [0.85, 12], [1.22, 7], [1.5708, 1]]   # [올려본 각도, 자루 수]
const SEQ_DMG := 1           # 못 막으면 고리마다
const FINALE_DMG := 2

var kind := "blue"
var boss: Enemy
var t := 0.0
var done := false
var phase := "gather"        # gather → charge → fire → dome → finale → end
var center := Vector3.ZERO   # 플레이어 발밑(계속 따라감)
var blocked := 0             # 차징 유지로 막은 단검 수
var seq_hits := 0            # 연속 발사에서 맞은 횟수(고리마다 최대 1)
var finale_parried := false
var finale_hurt := false

var warn_at := 0.0
var fire_at := 0.0
var dome_at := 0.0
var cue_at := 0.0
var hit_at := 0.0

var _seq: Array[Node3D] = []
var _seq_ring: Array[int] = []       # 0 몸통, 1 머리 위
var _seq_idx: Array[int] = []        # 고리 안 번호
var _jit: Array[Vector3] = []        # 자리 흐트러짐(각도 비율, 플레이어와의 거리 ±약 30%, 높이)
var _wound: Array[bool] = []         # 기 모으기 효과를 냈는지
var _appear: Array[float] = []
var _launch: Array[float] = []
var _from: Array[Vector3] = []
var _st: Array[int] = []             # 0 대기, 1 날아감, 2 끝
var _ring_hurt := [false, false]
var _dome: Array[Node3D] = []
var _dome_dir: Array[Vector3] = []
var _dome_from: Array[Vector3] = []
var _dome_appear: Array[float] = []
var _dome_rj: Array[float] = []      # 반구 단검마다 플레이어와의 거리 흐트러짐(3.4m 기준 2.4~4.5m)
var _blade: StandardMaterial3D
var _mark: Telegraph
var _spin0 := 0.0
var _charge_fx := 0.0
var _cued := false
var _volley := false
var _resolved := false


func _ready() -> void:
	var G := GameMain.I
	var pp := G.player.global_position
	center = Vector3(pp.x, 0, pp.z)
	_spin0 = randf() * TAU
	_blade = Toon.mat(Color("b9a6ff"), true, 1.2)
	_blade.emission_enabled = true
	_blade.emission = Color("8a6cff")
	_blade.emission_energy_multiplier = 0.8
	# 몸통 고리 → 머리 위 고리 순서로 하나씩 모이고, 같은 순서로 발사
	var n := N_BODY + N_HEAD
	var lt := 0.0
	for i in n:
		var ring := 0 if i < N_BODY else 1
		var d := DaggerRain.make_dagger(self, Color("b9a6ff"), _blade)
		d.scale = Vector3.ZERO
		_seq.append(d)
		_seq_ring.append(ring)
		_seq_idx.append(i if ring == 0 else i - N_BODY)
		if ring == 0:
			_jit.append(Vector3(randf_range(-0.42, 0.42), randf_range(-0.7, 0.8), randf_range(-0.38, 0.5)))
		else:
			_jit.append(Vector3(randf_range(-0.42, 0.42), randf_range(-0.5, 0.6), randf_range(-0.3, 0.45)))
		_wound.append(false)
		_appear.append(GATHER_GAP * i)
		_from.append(Vector3.ZERO)
		_st.append(0)
	warn_at = GATHER_GAP * n + PAUSE
	fire_at = warn_at + CHARGE
	# 찌르는 순서는 무작위, 간격도 들쭉날쭉(가끔 두 자루가 거의 같이)
	var order := range(n)
	order.shuffle()
	_launch.resize(n)
	lt = fire_at + WINDUP
	var last := lt
	for k in n:
		_launch[order[k]] = lt
		last = lt
		var g := lerpf(GAP0, GAP1, float(k) / float(n - 1))
		lt += 0.015 if randf() < 0.14 else g * randf_range(0.35, 1.65)
	dome_at = last + FLIGHT + AFTER_SEQ
	cue_at = dome_at + DOME_APPEAR + DOME_HOLD
	hit_at = cue_at + WARN
	_mark = Telegraph.make("circle", Enemy.BLUE)
	G.world.add_child(_mark)
	Sfx.play("vanish", 1.1, -6.0)


## 몸통 고리 / 머리 위 고리 위치(천천히 반대로 돎). 자루마다 각도·거리·높이가 조금씩 어긋남.
func _ring_pos(i: int) -> Vector3:
	var idx := _seq_idx[i]
	var j := _jit[i]
	var bob := sin(t * 5.0 + i) * 0.04
	if _seq_ring[i] == 0:
		var a := _spin0 + TAU * (idx + j.x) / N_BODY + t * 0.45
		var r := BODY_R + j.y
		return center + Vector3(cos(a) * r, BODY_H + j.z + bob, sin(a) * r)
	var b := -_spin0 + TAU * (idx + j.x) / N_HEAD - t * 0.6
	var r2 := HEAD_R + j.y
	return center + Vector3(cos(b) * r2, HEAD_H + j.z + bob, sin(b) * r2)


func _aim_of(ring: int, p: Player) -> Vector3:
	return p.chest() + Vector3(0, 0.15, 0) if ring == 0 else p.global_position + Vector3(0, 1.55, 0)


static func point(n: Node3D, at: Vector3) -> void:
	var d := at - n.global_position
	if d.length() < 0.05:
		return
	var up := Vector3.UP if absf(d.normalized().y) < 0.95 else Vector3.FORWARD
	n.look_at(at, up)


## 다음 파란 단검(또는 피날레)이 닿을 때까지 남은 시간(봇·디버그용)
func time_to_hit() -> float:
	var best := INF
	for i in _seq.size():
		if _st[i] < 2:
			best = minf(best, _launch[i] + FLIGHT - t)
	if best < INF:
		return best
	return hit_at - t if not _resolved else INF


func _physics_process(delta: float) -> void:
	var G := GameMain.I
	if G.state != "play" or not is_instance_valid(G.player):
		return
	t += delta
	var p := G.player
	var pp := p.global_position
	center = center.lerp(Vector3(pp.x, 0, pp.z), 1.0 - exp(-14.0 * delta))
	_update_phase(G, p)
	_update_seq(G, p)
	_update_dome(G, p)
	if _mark:
		if phase == "charge":
			_mark.circle(center, BODY_R, clampf((t - warn_at) / CHARGE, 0.0, 1.0), 0.85)
		elif phase == "fire":
			_mark.circle(center, BODY_R, 1.0, 0.5 + 0.3 * sin(t * 20.0))
		elif phase == "gather":
			_mark.circle(center, BODY_R, 0.0, 0.3)
		elif phase == "dome" or phase == "finale":
			_mark.circle(center, DOME_R, clampf((t - dome_at) / (hit_at - dome_at), 0.0, 1.0), 0.75)


func _update_phase(G: GameMain, p: Player) -> void:
	if phase == "gather" and t >= warn_at:
		phase = "charge"
		# 파란 경고: 아주 길게 기를 모음 → 차징 패링을 다 모은 채 누르고 있어야 함
		if is_instance_valid(boss):
			boss.flash_cue(p.chest() + Vector3(0, 1.4, 0), "blue")
		Sfx.play("charge", 0.58, 0.0)
		Sfx.play("roar", 1.5, -10.0)
		G.hud.banner("버텨라!", "파란 빛 = 우클릭(차징 패링)을 계속 누르고 있기", Enemy.BLUE.lightened(0.2), 1.8)
	elif phase == "charge":
		var k := clampf((t - warn_at) / CHARGE, 0.0, 1.0)
		_blade.albedo_color = Color("b9a6ff").lerp(Enemy.BLUE.lightened(0.45), k)
		_blade.emission = Color("8a6cff").lerp(Enemy.BLUE, minf(k * 3.0, 1.0))
		_blade.emission_energy_multiplier = 0.8 + 3.2 * k + sin(t * (10.0 + 30.0 * k)) * 0.6 * k
		_charge_fx -= get_physics_process_delta_time()
		if _charge_fx <= 0.0:
			_charge_fx = lerpf(0.12, 0.04, k)
			Fx3D.converge(p.chest() + Vector3(0, 0.6, 0), Enemy.BLUE.lightened(0.3), 3.2)
		if t >= fire_at:
			phase = "fire"
	elif phase == "fire" and t >= dome_at:
		phase = "dome"
		_spawn_dome()
	elif phase == "dome" and t >= cue_at:
		phase = "finale"


func _update_seq(G: GameMain, p: Player) -> void:
	var trem := 0.0
	if phase == "charge":
		trem = 0.04 * clampf((t - warn_at) / CHARGE, 0.0, 1.0)
	for i in _seq.size():
		var d := _seq[i]
		var ring := _seq_ring[i]
		var aim := _aim_of(ring, p)
		if _st[i] == 0 and t < _appear[i]:
			continue
		match _st[i]:
			0:
				if d.scale == Vector3.ZERO:
					# 하나씩 '스링' 모임(음이 점점 높아짐)
					Sfx.play("shing", 0.85 + 0.7 * float(i) / _seq.size(), -9.0)
					Fx3D.burst(_ring_pos(i), Color("b9a6ff"), 5, 2.5, 0.05, 0.25, 0.0)
				d.scale = Vector3.ONE * clampf((t - _appear[i]) / 0.08, 0.0, 1.0)
				var rp := _ring_pos(i)
				if trem > 0.0:
					rp += Vector3(randf_range(-1, 1), randf_range(-1, 1), randf_range(-1, 1)) * trem
				# 찌르기 직전: 살짝 뒤로 빠지며 떨고, 칼끝에 파란 빛이 모임
				var w0 := _launch[i] - WINDUP
				if phase == "fire" and t >= w0:
					var wk := clampf((t - w0) / WINDUP, 0.0, 1.0)
					var back := (rp - aim)
					back = back.normalized() if back.length() > 0.01 else Vector3.UP
					rp += back * WIND_PULL * ease(wk, 0.4)
					rp += Vector3(randf_range(-1, 1), randf_range(-1, 1), randf_range(-1, 1)) * 0.035 * wk
					if not _wound[i]:
						_wound[i] = true
						var tip := rp - back * 0.75
						Fx3D.flare(tip, Enemy.BLUE.lightened(0.35), 0.9)
						Fx3D.burst(tip, Enemy.BLUE.lightened(0.4), 4, 1.5, 0.04, 0.2, 0.0)
						if i % 2 == 0:
							Sfx.play("glint", randf_range(1.5, 1.9), -17.0)
				d.global_position = rp
				point(d, aim)
				if phase == "fire" and t >= _launch[i]:
					_st[i] = 1
					_from[i] = rp
					if i % 2 == 0:
						Sfx.play("swoosh", randf_range(1.5, 1.8), -13.0)
			1:
				var k := clampf((t - _launch[i]) / FLIGHT, 0.0, 1.0)
				var to := aim - (aim - _from[i]).normalized() * 0.55
				d.global_position = _from[i].lerp(to, k * k)
				point(d, aim)
				if k >= 1.0:
					_st[i] = 2
					_arrive(i, p, G)


## 파란 단검 하나가 닿음: 차징을 모은 채 누르고 있으면(또는 막 뗀 차징 판정 중이면) 튕겨 냄
func _arrive(i: int, p: Player, G: GameMain) -> void:
	var d := _seq[i]
	var from := _from[i]
	if p.charge_held() or p.charged_active():
		blocked += 1
		p.block_blue(from)
		var spark := d.global_position + (d.global_position - p.chest()).normalized() * 0.1
		G.on_rain_block(spark, blocked, _seq.size())
		var out := d.global_position - p.chest()
		out = out.normalized() if out.length() > 0.01 else Vector3.UP
		var tw := d.create_tween()
		tw.tween_property(d, "global_position", d.global_position + out * 3.0 + Vector3(0, 2.0, 0), 0.32).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_QUAD)
		tw.parallel().tween_property(d, "rotation", d.rotation + Vector3(7.0, 3.0, 0), 0.32)
		tw.tween_property(d, "scale", Vector3.ZERO, 0.12)
		return
	var ring := _seq_ring[i]
	if not _ring_hurt[ring] and p.hurt(from, SEQ_DMG):
		_ring_hurt[ring] = true
		seq_hits += 1
		Fx3D.burst(p.chest(), Color("ff5a7a"), 16, 6.0, 0.06, 0.35)
	var fwd := -d.global_transform.basis.z
	var tw2 := d.create_tween()
	tw2.tween_property(d, "global_position", d.global_position + fwd * 2.0, 0.14)
	tw2.tween_property(d, "scale", Vector3.ZERO, 0.1)


func _spawn_dome() -> void:
	var total := 0
	for row in DOME_ROWS:
		total += int(row[1])
	var m := 0
	var off := randf() * TAU
	for row in DOME_ROWS:
		var el: float = row[0]
		var cnt: int = row[1]
		for j in cnt:
			# 줄마다 고르게 놓되, 자루마다 각도·높이·거리를 조금씩 흐트러뜨림(바닥 아래로는 안 내려감)
			var a := off + TAU * (j + randf_range(-0.4, 0.4)) / cnt + el * 1.3
			var e := el
			if cnt > 1:
				e = clampf(el + randf_range(-0.12, 0.12), 0.02, 1.45)
			var dir := Vector3(cos(e) * cos(a), sin(e), cos(e) * sin(a))
			_dome_rj.append(randf_range(-1.0, 1.1))
			var d := DaggerRain.make_dagger(self, Enemy.BLUE, _blade)
			d.scale = Vector3.ZERO
			_dome.append(d)
			_dome_dir.append(dir)
			_dome_from.append(Vector3.ZERO)
			# 아래 줄부터 위로 나선을 그리며 빠르게 펼쳐짐
			_dome_appear.append(dome_at + DOME_APPEAR * float(m) / float(total))
			m += 1
	Sfx.play("vanish", 0.7, -2.0)
	Sfx.play("roar", 1.8, -8.0)


func _dome_pos(i: int, pull: float) -> Vector3:
	var c := center + Vector3(0, BODY_H, 0)
	var dir := _dome_dir[i].rotated(Vector3.UP, (t - dome_at) * 0.25)
	return c + dir * (DOME_R + _dome_rj[i] + pull)


func _update_dome(G: GameMain, p: Player) -> void:
	if _dome.is_empty():
		return
	var aim := p.chest() + Vector3(0, 0.1, 0)
	# 섬광: 차징 패링을 '뗄' 순간 — 단검들이 빨갛게 바뀌며 뒤로 물러남
	if not _cued and t >= cue_at:
		_cued = true
		if is_instance_valid(boss):
			boss.flash_cue(p.chest() + Vector3(0, 1.6, 0), "red")
		Fx3D.flare(p.chest() + Vector3(0, 1.0, 0), Enemy.RED.lightened(0.2), 7.0)
		Sfx.play("swoosh", 0.6, 0.0)
		_blade.albedo_color = Color("ffd0d8")
		_blade.emission = Enemy.RED
		_blade.emission_energy_multiplier = 5.0
	if not _volley and t >= hit_at - DOME_FLIGHT:
		_volley = true
		Sfx.play("volley", 1.0, 3.0)
		Sfx.play("smash", 0.55, 0.0)
		G.add_shake(0.35)
		for i in _dome.size():
			_dome_from[i] = _dome[i].global_position
	var pull := 0.0
	if _cued:
		pull = 0.6 * ease(clampf((t - cue_at) / 0.2, 0.0, 1.0), 0.4)
	elif phase == "dome":
		_blade.emission_energy_multiplier = 3.0 + sin(t * 24.0) * 1.0
	for i in _dome.size():
		var d := _dome[i]
		if t < _dome_appear[i]:
			continue
		if _resolved:
			continue
		if d.scale == Vector3.ZERO and i % 3 == 0:
			Sfx.play("shing", 1.1 + 0.6 * float(i) / _dome.size(), -11.0)
		d.scale = Vector3.ONE * clampf((t - _dome_appear[i]) / 0.08, 0.0, 1.0)
		if not _volley:
			var q := _dome_pos(i, pull)
			if _cued:
				q += Vector3(randf_range(-1, 1), randf_range(-1, 1), randf_range(-1, 1)) * 0.05
			d.global_position = q
		else:
			var k := clampf((t - (hit_at - DOME_FLIGHT)) / DOME_FLIGHT, 0.0, 1.0)
			var to := aim - (aim - _dome_from[i]).normalized() * 0.6
			d.global_position = _dome_from[i].lerp(to, k * k)
		point(d, aim)
	if not _resolved and t >= hit_at:
		_resolved = true
		_finale(G, p)
	if _resolved and not done and t >= hit_at + 1.2:
		done = true
		phase = "end"
		if _mark:
			_mark.vanish()
			_mark = null
		queue_free()


## 피날레 판정: 차징 패링을 뗀 직후(판정 중)여야만 막음
func _finale(G: GameMain, p: Player) -> void:
	var c := p.chest()
	if p.charged_active() and p.try_parry(c + p.forward()):
		finale_parried = true
		G.on_finale_parry(c)
		for i in _dome.size():
			var d := _dome[i]
			var out := d.global_position - c
			out = out.normalized() if out.length() > 0.01 else Vector3.UP
			var tw := d.create_tween()
			tw.tween_property(d, "global_position", d.global_position + out * randf_range(6.0, 9.0) + Vector3(0, 1.5, 0), 0.55).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
			tw.parallel().tween_property(d, "rotation", d.rotation + Vector3(randf_range(8, 14), randf_range(-4, 4), 0), 0.55)
			tw.tween_property(d, "scale", Vector3.ZERO, 0.2)
			if i % 4 == 0:
				Fx3D.burst(d.global_position, Color("ffe9a0"), 8, 6.0, 0.05, 0.3)
		if _mark:
			_mark.vanish()
			_mark = null
		return
	if p.parry_on or p.charge_held():
		Fx3D.pop_text(c + Vector3(0, 0.9, 0), "차징 패링을 떼야 해요!", Enemy.RED.lightened(0.3), 0.8)
	if p.hurt(c + p.forward() * 2.0, FINALE_DMG, true):
		finale_hurt = true
		G.on_finale_hit(c)
	for i in _dome.size():
		var d := _dome[i]
		var tw2 := d.create_tween()
		tw2.tween_property(d, "scale", Vector3.ZERO, 0.18)
