class_name HpTrail
extends RefCounted
## 다크소울식 '방금 잃은 체력' 흰 줄.
## 맞으면 잃은 만큼 흰 줄이 남아 0.4초 멈춰 있다가, 현재 체력까지 따라 줄어듦(큰 대미지를 준 느낌이 나도록 너무 빠르지 않게).
## 시간은 실제 시간 기준(히트스톱·슬로우에 늘어지지 않음). 평타를 이어 치면 흰 줄이 쌓여 크게 보이고,
## 적이 쓰러져도 막대가 잠깐 남아 마지막 흰 줄이 줄어드는 것까지 보여 줌(Enemy.die).
## 멈춰 있는 동안 또 맞으면 멈춤이 다시 시작됨(연타로 잃은 양이 한 덩어리로 보였다가 한꺼번에 줄어듦).
## 회복하면 바로 현재 체력에 맞춤.

const HOLD := 0.4        # 맞은 뒤 흰 줄이 멈춰 있는 시간(실제 시간)
const SPEED := 0.5       # 줄어드는 최소 속도(전체 막대 / 초)
const CATCH := 3.5       # 남은 차이에 비례해 더 빨리: 멈춘 뒤 평타 한 대(약 25%)는 약 0.3초, 반 칸은 약 0.4초에 사라짐

var value := -1.0
var hold := 0.0
var full := 1.0          # 막대 전체 크기(비율이면 1, 하트면 하트 수)
var _last := -1.0


func _init(full_size: float = 1.0) -> void:
	full = full_size


## 매 프레임 현재 값을 넣으면 흰 줄 끝 위치를 돌려줌(항상 cur 이상).
func step(cur: float, dt: float) -> float:
	dt = minf(dt / maxf(Engine.time_scale, 0.02), 0.1)   # 실제 시간
	if value < 0.0 or cur >= value:
		value = cur
		_last = cur
		hold = 0.0
		return value
	if cur < _last - 0.0001:
		hold = HOLD
	_last = cur
	if hold > 0.0:
		hold -= dt
	else:
		value = move_toward(value, cur, (SPEED * full + CATCH * (value - cur)) * dt)
	return value


## 지금 흰 줄이 cur까지 다 줄어드는 데 걸리는 실제 시간(남은 멈춤 포함)
func time_left(cur: float) -> float:
	var g := maxf(value - cur, 0.0)
	if g <= 0.0005:
		return 0.0
	var a := SPEED * full
	return maxf(hold, 0.0) + log((CATCH * g + a) / a) / CATCH


func reset(cur: float) -> void:
	value = cur
	_last = cur
	hold = 0.0
