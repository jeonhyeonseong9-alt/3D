class_name Arrow
extends Node3D
## 해골 궁수의 화살(보스가 던지는 단검도 같은 규칙: dagger = true면 단검 모양).
## 빨간 화살은 패링하면 쏜 궁수에게 되돌아가 피해를 줍니다. 노란 마법 화살은 패링 불가.

const HIT_R := 0.55
const PARRY_R := 2.6   # 화살 패링 판정 거리(넉넉하게)
## 되받아친 화살 대미지(README 대미지 표와 같게)
const DEFLECT_DMG := Vector2i(13, 17)        # 빨간 화살 패링 → 쏜 궁수에게
const HEAVY_DEFLECT_DMG := Vector2i(26, 34)  # 노란 화살 차징 패링(회심의 방패) → 쏜 궁수에게만, 훨씬 빠르게

var vel := Vector3.ZERO
var spd := 12.0
var yellow := false
var deflected := false
var shooter: Enemy
var target: Enemy
var life := 4.0
var warned := false
var light: OmniLight3D
var dagger := false
var heavy_back := false   # 노란 화살을 차징 패링으로 되받아침


func setup(from: Vector3, to: Vector3, speed: float, is_yellow: bool, src: Enemy) -> void:
	yellow = is_yellow
	spd = speed
	shooter = src
	vel = (to - from).normalized() * speed


func _ready() -> void:
	var col := Enemy.YELLOW if yellow else Enemy.RED
	if dagger:
		# 휜 단검: 손잡이 + 넓은 날 + 빛나는 날끝
		var blade := Toon.add(self, Toon.box(Vector3(0.09, 0.03, 0.5)), Color("d9dcef"), Vector3(0, 0, -0.12), true, 0.6)
		blade.rotation.y = 0.08
		var tip := Toon.add(self, Toon.cyl(0.0, 0.05, 0.16, 4), col, Vector3(0, 0, -0.44), true, 3.0)
		tip.rotation.x = -PI / 2
		Toon.add(self, Toon.box(Vector3(0.22, 0.04, 0.05)), Color("3d2b5c"), Vector3(0, 0, 0.15))
		Toon.add(self, Toon.cyl(0.03, 0.03, 0.2, 6), Color("5a3a2c"), Vector3(0, 0, 0.27), false).rotation.x = PI / 2
	elif yellow:
		var orb := Toon.add(self, Toon.sphere(0.16, 12), col, Vector3.ZERO, true, 3.0)
		orb.scale = Vector3(0.8, 0.8, 1.8)
		Toon.add(self, Toon.sphere(0.07, 8), Color.WHITE, Vector3(0, 0, -0.12), false, 2.0)
	else:
		var shaft := Toon.add(self, Toon.cyl(0.02, 0.02, 0.7, 6), Color("d8c8a8"), Vector3.ZERO, false)
		shaft.rotation.x = PI / 2
		var head := Toon.add(self, Toon.cyl(0.0, 0.06, 0.16, 4), col, Vector3(0, 0, -0.42), true, 3.0)
		head.rotation.x = -PI / 2
		for sx in [-1.0, 1.0]:
			Toon.add(self, Toon.box(Vector3(0.12, 0.01, 0.14)), col, Vector3(0.04 * sx, 0, 0.3), false, 1.5)
	light = OmniLight3D.new()
	light.light_color = col
	light.light_energy = 2.0
	light.omni_range = 2.8
	add_child(light)
	_orient()


func _orient() -> void:
	if vel.length() > 0.01:
		look_at(global_position + vel, Vector3.UP if absf(vel.normalized().y) < 0.95 else Vector3.RIGHT)


func _physics_process(delta: float) -> void:
	var G := GameMain.I
	life -= delta
	if life <= 0.0 or G.state != "play":
		queue_free()
		return
	if deflected:
		if (not is_instance_valid(target) or target.dead) and not heavy_back:
			target = G.nearest_enemy(global_position, 30.0, null)
		if is_instance_valid(target) and not target.dead:
			vel = vel.lerp((target.aim_point() - global_position).normalized() * spd, 1.0 - exp(-12.0 * delta))
		global_position += vel * delta
		_orient()
		if is_instance_valid(target) and not target.dead and global_position.distance_to(target.aim_point()) < 0.8:
			target.take_damage(Player.roll(HEAVY_DEFLECT_DMG if heavy_back else DEFLECT_DMG), vel, true)
			queue_free()
			return
	else:
		global_position += vel * delta
		var p := G.player
		var d := global_position.distance_to(p.chest())
		if d < PARRY_R:
			if not yellow:
				if p.try_parry(global_position):
					_deflect()
					return
			elif p.try_parry(global_position, true):
				_deflect(true)
				return
			elif p.parry_on and not warned:
				warned = true
				G.dodge_only_warn(global_position)
		if d < HIT_R and p.hurt(global_position, 1):
			Fx3D.burst(global_position, light.light_color, 12, 4.0, 0.06)
			queue_free()
			return
	if not G.inside_room(global_position) or global_position.y < 0.02 or G.hits_pillar(global_position):
		Fx3D.burst(global_position, light.light_color, 8, 3.0, 0.05)
		queue_free()


func _deflect(heavy: bool = false) -> void:
	deflected = true
	heavy_back = heavy
	life = 3.0
	if heavy:
		# 쏜 궁수에게만 훨씬 빠르게 되돌아감(다른 적은 맞지 않음)
		target = shooter if is_instance_valid(shooter) and not shooter.dead else null
		spd = maxf(spd * 3.2, 38.0)
	else:
		target = shooter if is_instance_valid(shooter) and not shooter.dead else GameMain.I.nearest_enemy(global_position, 30.0, null)
		spd = maxf(spd * 1.8, 18.0)
	vel = ((target.aim_point() if target else global_position - vel) - global_position).normalized() * spd
	var bc := Player.SPIN_COL if heavy else Player.EMP_COL
	light.light_color = bc
	for c in get_children():
		if c is MeshInstance3D:
			(c as MeshInstance3D).material_override = Toon.mat(bc, false, 2.5)
	_orient()
