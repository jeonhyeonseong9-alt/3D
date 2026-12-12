class_name Enemy
extends Node3D
## 적 공통: 되받아친 탄의 목표가 되고, 기절할 수 있습니다.

var dead := false


func aim_point() -> Vector3:
	return global_position + Vector3(0, 1.0, 0)


func take_hit(_from: Vector3) -> void:
	pass


func stun_for(_t: float) -> void:
	pass
