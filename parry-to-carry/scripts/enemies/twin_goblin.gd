class_name TwinGoblin
extends Goblin
## 쌍칼 고블린(5층부터). 양손에 칼을 들고 빨간 베기를 두 번 연달아 휘두릅니다.
## 첫 베기(오른손)를 패링해도 멈추지 않고 곧장 왼손으로 두 번째 베기가 들어옵니다.
## 두 번째까지 패링해야 크게 휘청입니다. 두 번째 베기 간격은 매번 조금씩 달라 박자를 외울 수 없습니다.

const GAP_MIN := 0.5
const GAP_MAX := 0.64
## 첫 베기를 패링당했을 때는 살짝만 밀림(바로 두 번째 베기로 이어짐)
const FIRST_PARRY_KNOCK := 2.5

var combo := 0   # 0 = 첫 베기 준비, 1 = 두 번째 베기 준비
var gap := 0.56
var blade_r: Node3D
var blade_l: Node3D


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
	if kind == "red" and combo == 1:
		return gap
	return super.wind_dur()


func _start_wind() -> void:
	combo = 0
	weapon = blade_r
	swing_dir = 1.0
	super._start_wind()


func _strike() -> void:
	if kind != "red" or combo == 1:
		super._strike()   # 노란 회전베기, 또는 두 번째 베기(여기서 토큰을 돌려줌)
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
		first.rotation = Vector3(-0.6, 0, 0.8)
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


func interrupt(t_: float) -> void:
	super.interrupt(t_)
	combo = 0
	if blade_r:
		blade_r.rotation = Vector3.ZERO
		blade_l.rotation = Vector3.ZERO
		weapon = blade_r
	swing_dir = 1.0
