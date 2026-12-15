class_name HpTrail
extends RefCounted
## 다크소울식 '방금 잃은 체력' 흰 줄.
## 맞으면 잃은 만큼 흰 줄이 남아 잠깐 멈춰 있다가, 천천히 현재 체력까지 따라 줄어듦.
## 멈춰 있는 동안 또 맞으면 멈춤이 다시 시작됨(연타로 잃은 양이 한 덩어리로 보였다가 한꺼번에 줄어듦).
## 회복하면 바로 현재 체력에 맞춤.

const HOLD := 0.65       # 맞은 뒤 흰 줄이 멈춰 있는 시간
const SPEED := 0.22      # 줄어드는 최소 속도(전체 막대 / 초)
const CATCH := 1.1       # 남은 차이에 비례해 조금 더 빨리(큰 덩어리도 너무 오래 걸리지 않게)

var value := -1.0
var hold := 0.0
var full := 1.0          # 막대 전체 크기(비율이면 1, 하트면 하트 수)
var _last := -1.0


func _init(full_size: float = 1.0) -> void:
	full = full_size


## 매 프레임 현재 값을 넣으면 흰 줄 끝 위치를 돌려줌(항상 cur 이상).
func step(cur: float, dt: float) -> float:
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


func reset(cur: float) -> void:
	value = cur
	_last = cur
	hold = 0.0
