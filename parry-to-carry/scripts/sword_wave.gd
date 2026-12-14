class_name SwordWave
extends Node3D
## 쌍칼 고블린의 X자 검기(노란 빛 = 패링 불가, 회피로 피하세요).
## 바닥에 미리 깔린 노란 띠(Telegraph lane)를 따라 곧게 날아가고, 벽에 닿으면 사라집니다.
## 띠 안에 서 있으면 맞습니다. 구르기 무적으로 뚫고 지나가도 됩니다.

const SPEED := 15.0
## 띠 폭(m). 맞는 판정 = 띠 폭의 절반 + 플레이어 몸 반지름.
const LANE_W := 1.8
const DMG := 2
## 회심의 방패 + 차징 패링으로 튕겨낸 검기: 되돌아가는 길의 적 모두에게(쏜 쌍칼 고블린 포함)
const REFLECT_DMG := Vector2i(26, 34)
const REFLECT_SPEED := 20.0

var dir := Vector3.FORWARD
var max_len := 10.0
var _gone := 0.0
var _hit_done := false
var _warned := false
var _x: Node3D
var _light: OmniLight3D
var shooter: Enemy
var reflected := false
var _hit_ids := {}


func setup(from: Vector3, d: Vector3, length: float) -> void:
	dir = Vector3(d.x, 0, d.z).normalized()
	max_len = length
	position = Vector3(from.x, 0.95, from.z)


func _ready() -> void:
	look_at(global_position + dir, Vector3.UP)
	_x = Node3D.new()
	add_child(_x)
	var col := Enemy.YELLOW
	for s in [-1.0, 1.0]:
		var bar := MeshInstance3D.new()
		bar.mesh = Toon.box(Vector3(LANE_W * 1.05, 0.16, 0.08))
		var m := Toon.unshaded(col.lightened(0.25), true)
		m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
		bar.material_override = m
		bar.rotation.z = PI / 4 * s
		bar.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_x.add_child(bar)
		# 바깥 테두리(조금 두껍고 흐릿하게)
		var glow := MeshInstance3D.new()
		glow.mesh = Toon.box(Vector3(LANE_W * 1.15, 0.34, 0.05))
		var gm := Toon.unshaded(Color(col.r, col.g, col.b, 0.35), true)
		gm.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
		glow.material_override = gm
		glow.rotation.z = PI / 4 * s
		glow.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_x.add_child(glow)
	_light = OmniLight3D.new()
	_light.light_color = col
	_light.light_energy = 3.0
	_light.omni_range = 4.0
	add_child(_light)
	_x.scale = Vector3.ONE * 0.4
	create_tween().tween_property(_x, "scale", Vector3.ONE, 0.12).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)


func _physics_process(delta: float) -> void:
	var G := GameMain.I
	if G.state != "play":
		queue_free()
		return
	var step := (REFLECT_SPEED if reflected else SPEED) * delta
	var prev := global_position
	global_position += dir * step
	_gone += step
	_x.rotation.z += delta * 4.0
	var p := G.player
	if reflected:
		_hit_enemies(prev, step)
	elif not _hit_done:
		# 이번 프레임에 지나간 선분과 플레이어 사이 거리(옆으로 얼마나 떨어졌는지)
		var pp := Vector3(p.global_position.x, 0, p.global_position.z)
		var a := Vector3(prev.x, 0, prev.z)
		var along := clampf((pp - a).dot(dir), 0.0, step)
		var closest := a + dir * along
		var side := pp.distance_to(closest)
		if side < LANE_W * 0.5 + 0.35:
			if p.try_parry(global_position, true):
				_reflect()
				return
			if p.parry_on and not _warned:
				_warned = true
				G.dodge_only_warn(p.chest())
			if p.hurt(global_position, DMG):
				_hit_done = true
				Fx3D.burst(p.chest(), Enemy.YELLOW, 24, 6.0, 0.07)
				G.add_shake(0.4)
	if _gone >= max_len:
		Fx3D.burst(global_position, Enemy.YELLOW, 20, 5.0, 0.07)
		Sfx.play("smash", 1.3, -6.0)
		var tw := create_tween().set_parallel()
		tw.tween_property(_x, "scale", Vector3(1.4, 1.4, 1.4), 0.12)
		tw.tween_property(_light, "light_energy", 0.0, 0.12)
		tw.chain().tween_callback(queue_free)
		set_physics_process(false)


## 차징 패링(회심의 방패)으로 튕겨냄: 왔던 길로 더 빠르게 되돌아가며 길 위의 적을 벰
func _reflect() -> void:
	var G := GameMain.I
	reflected = true
	dir = -dir
	_gone = 0.0
	max_len = maxf(G.ray_len(global_position + Vector3(0, -0.85, 0) + dir * 0.3, dir, 40.0), 2.0)
	look_at(global_position + dir, Vector3.UP)
	var col := Player.SPIN_COL
	_light.light_color = col
	for c in _x.get_children():
		if c is MeshInstance3D:
			var m := (c as MeshInstance3D).material_override as StandardMaterial3D
			m.albedo_color = Color(col.r, col.g, col.b, m.albedo_color.a)
	Sfx.play("clash", 0.8, 2.0)
	Fx3D.burst(global_position, col, 40, 8.0, 0.08, 0.5)


func _hit_enemies(prev: Vector3, step: float) -> void:
	var G := GameMain.I
	var a := Vector3(prev.x, 0, prev.z)
	for e in G.enemies.duplicate():
		if not is_instance_valid(e) or e.dead or _hit_ids.has(e.get_instance_id()):
			continue
		var ep := Vector3(e.global_position.x, 0, e.global_position.z)
		var along := clampf((ep - a).dot(dir), 0.0, step)
		if ep.distance_to(a + dir * along) < LANE_W * 0.5 + e.radius:
			_hit_ids[e.get_instance_id()] = true
			e.take_damage(Player.roll(REFLECT_DMG), dir, true)
