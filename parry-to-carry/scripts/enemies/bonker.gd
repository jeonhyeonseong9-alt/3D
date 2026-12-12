class_name Bonker
extends Enemy
## 뿅망치 두부. 길 위에서 다가와 망치를 내리칩니다.
## 예고: "!"와 함께 망치를 WIND초 동안 뒤로 젖힘 → 내리치는 순간에 패링.

const WIND := 0.6

var state := "idle"
var t := 0.0
var stun := 0.0
var body: Node3D
var hammer: Node3D
var bang: Label3D
var hop := 0.0


func _ready() -> void:
	body = Node3D.new()
	add_child(body)
	Toon.add(body, Toon.box(Vector3(0.95, 0.85, 0.85)), Color("fbf6ea"), Vector3(0, 0.45, 0), true)
	for sx in [-1.0, 1.0]:
		var e := Toon.add(body, Toon.sphere(0.07), Color("2b2236"), Vector3(0.2 * sx, 0.55, -0.43), false)
		e.scale = Vector3(1.0, 1.2, 0.5)
		var brow := Toon.add(body, Toon.box(Vector3(0.2, 0.05, 0.04)), Color("2b2236"), Vector3(0.2 * sx, 0.7, -0.44), false)
		brow.rotation.z = -0.35 * sx
		var ch := Toon.add(body, Toon.sphere(0.07), Color("ff9aaa"), Vector3(0.32 * sx, 0.4, -0.43), false)
		ch.scale = Vector3(1.2, 0.6, 0.4)
	Toon.add(body, Toon.box(Vector3(0.16, 0.05, 0.04)), Color("7a2b3a"), Vector3(0, 0.4, -0.44), false)
	hammer = Node3D.new()
	hammer.position = Vector3(0.6, 0.5, 0)
	body.add_child(hammer)
	Toon.add(hammer, Toon.cyl(0.05, 0.05, 0.85), Color("ffd84a"), Vector3(0, 0.42, 0))
	var hd := Toon.add(hammer, Toon.cyl(0.22, 0.22, 0.55), Color("ff5d6c"), Vector3(0, 0.92, 0))
	hd.rotation.x = PI / 2
	for sz in [-1.0, 1.0]:
		var c := Toon.add(hammer, Toon.cyl(0.235, 0.235, 0.07), Color("ffd84a"), Vector3(0, 0.92, 0.28 * sz), false)
		c.rotation.x = PI / 2
	bang = Fx3D.label("!", Color("ffd84a"), 120)
	bang.position = Vector3(0, 2.3, 0)
	bang.visible = false
	add_child(bang)
	hop = randf() * TAU


func aim_point() -> Vector3:
	return global_position + Vector3(0, 0.6, 0)


func _process(delta: float) -> void:
	if dead:
		return
	var G := GameMain.I
	if G.state != "play":
		return
	var to := G.player.global_position - global_position
	to.y = 0.0
	var d := to.length()
	if stun > 0.0:
		stun -= delta
		body.rotation.y += delta * 10.0
		if stun <= 0.0:
			body.rotation.y = 0.0
			bang.visible = false
		return
	if d > 0.01:
		rotation.y = lerp_angle(rotation.y, atan2(-to.x, -to.z), 1.0 - exp(-10.0 * delta))
	match state:
		"idle":
			hop += delta * 3.0
			body.position.y = absf(sin(hop)) * 0.08
			if G.carrying and d < 9.0:
				state = "chase"
		"chase":
			hop += delta * 9.0
			body.position.y = absf(sin(hop)) * 0.22
			if d > 1.6:
				global_position += to.normalized() * 3.2 * delta
			if d < 2.0:
				state = "wind"
				t = 0.0
				bang.text = "!"
				bang.modulate = Color("ffd84a")
				bang.visible = true
				bang.scale = Vector3.ONE * 0.3
				create_tween().tween_property(bang, "scale", Vector3.ONE, 0.15).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
				Sfx.play("warn", 0.8, -3.0)
		"wind":
			t += delta
			var k := minf(t / WIND, 1.0)
			hammer.rotation.x = lerpf(0.0, 1.6, 1.0 - pow(1.0 - k, 3.0))
			body.position = Vector3(sin(t * 60.0) * 0.03 * k, 0.0, 0.0)
			if t >= WIND:
				_strike()
		"recover":
			t += delta
			body.position.y = 0.0
			if t > 0.35:
				hammer.rotation.x = lerpf(hammer.rotation.x, 0.0, 1.0 - exp(-6.0 * delta))
			if t > 0.85:
				state = "chase"
	# 너무 붙지 않게
	if d < 1.1 and d > 0.01:
		global_position -= to.normalized() * (1.1 - d)
	global_position.x = clampf(global_position.x, -3.9, 3.9)


func _strike() -> void:
	var G := GameMain.I
	state = "recover"
	t = 0.0
	bang.visible = false
	body.position = Vector3.ZERO
	create_tween().tween_property(hammer, "rotation:x", -1.7, 0.06)
	var p := G.player
	var to := p.global_position - global_position
	to.y = 0.0
	var dist := to.length()
	if dist < 2.8:
		var r := p.try_parry(0.0)
		if r > 0:
			_launch(r == 2)
			return
		if dist < 2.5:
			p.hurt(global_position)
	Sfx.play("smash", 1.0, -2.0)
	var front := global_position - global_transform.basis.z * 1.0 + Vector3(0, 0.05, 0)
	Fx3D.ring(front, Color(1, 1, 1, 0.9), 1.4, true)
	G.add_shake(0.15)


## 패링당하거나 되받아친 탄에 맞으면 하늘로 날아갑니다.
func _launch(perfect: bool) -> void:
	if dead:
		return
	dead = true
	state = "dead"
	bang.visible = false
	var G := GameMain.I
	G.on_enemy_down(self)
	var away := global_position - G.player.global_position
	away.y = 0.0
	away = away.normalized() if away.length() > 0.01 else Vector3(0, 0, -1)
	var dist := 9.0 if perfect else 6.0
	var tw := create_tween().set_parallel()
	tw.tween_property(self, "global_position", global_position + away * dist + Vector3(0, 6.0, 0), 0.7).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	tw.tween_property(body, "rotation", Vector3(TAU * 2.0, TAU, 0), 0.7)
	tw.chain().tween_callback(_pop)


func _pop() -> void:
	Sfx.play("pop", 1.2)
	Fx3D.burst(global_position + Vector3(0, 0.5, 0), Color("fff1c9"), 26, 7.0, 0.09)
	Fx3D.pop_text(global_position + Vector3(0, 1.0, 0), "으앙", Color("ffb3c7"), 0.9)
	queue_free()


func take_hit(_from: Vector3) -> void:
	_launch(false)


func stun_for(t_: float) -> void:
	if dead:
		return
	stun = t_
	state = "chase"
	hammer.rotation.x = 0.0
	bang.text = "어질"
	bang.modulate = Color("fff3a0")
	bang.visible = true
