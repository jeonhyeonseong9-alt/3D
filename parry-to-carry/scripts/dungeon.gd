class_name Dungeon
extends RefCounted
## 던전 방 배치(칸 단위 지도) + 길찾기.
##
## 방은 2m 칸으로 된 지도입니다. 1 = 바닥, 0 = 벽(돌덩이).
## 모양: 큰 홀, 십자, 회랑(가운데가 막힌 고리), 두 방(통로로 연결), ㄱ자, T자, 팔각 투기장.
## 보스 층은 둥근 "보스 투기장"(arena) 하나로 고정입니다(장애물 없음).
## 몬스터는 벽에 막히면 지도를 따라 돌아서 옵니다(바닥 칸 거리 지도 = 흐름장).

const C := 2.0   # 한 칸 크기(m)
const SHAPES := ["hall", "cross", "ring", "twin", "ell", "tee", "octagon"]
const SHAPE_NAMES := {"hall": "큰 홀", "cross": "십자 방", "ring": "회랑", "twin": "이어진 두 방", "ell": "ㄱ자 방", "tee": "T자 방", "octagon": "팔각 투기장", "arena": "보스 투기장"}

var gw := 0
var gh := 0
var cells := PackedByteArray()
var origin := Vector2.ZERO   # 칸 (0,0)의 월드 x, z 모서리
var shape := ""
var spawn_cell := Vector2i.ZERO
var gate_cell := Vector2i.ZERO
## 준비방: 방 남쪽에 붙은 작은 방. 플레이어는 여기서 시작하고, 문(door_cell)을 지나 방으로 나가면 문이 닫힘.
const PREP_W := 5
const PREP_H := 5
var prep_rect := Rect2i()
var door_cell := Vector2i(-1, -1)
var start_cell := Vector2i.ZERO   # 플레이어 시작 칸(준비방 가운데)
var door_closed := false
var _fields := {}


func is_floor_cell(x: int, y: int) -> bool:
	return x >= 0 and y >= 0 and x < gw and y < gh and cells[y * gw + x] == 1


func cell_of(p: Vector3) -> Vector2i:
	return Vector2i(floori((p.x - origin.x) / C), floori((p.z - origin.y) / C))


func center(c: Vector2i) -> Vector3:
	return Vector3(origin.x + (c.x + 0.5) * C, 0.0, origin.y + (c.y + 0.5) * C)


func is_floor(p: Vector3) -> bool:
	var c := cell_of(p)
	return is_floor_cell(c.x, c.y)


## 방의 바닥 칸(준비방·준비방 문은 빼고). include_prep이면 모두.
func floor_cells(include_prep: bool = false) -> Array[Vector2i]:
	var out: Array[Vector2i] = []
	for y in gh:
		for x in gw:
			if cells[y * gw + x] == 1 and (include_prep or not is_prep_cell(Vector2i(x, y))):
				out.append(Vector2i(x, y))
	return out


func is_prep_cell(c: Vector2i) -> bool:
	return prep_rect.has_point(c) or c == door_cell


func in_prep(p: Vector3) -> bool:
	return is_prep_cell(cell_of(p))


## 칸을 막음(기둥 자리): 길찾기·시야에서 벽으로 침
func block_cell(c: Vector2i) -> void:
	cells[c.y * gw + c.x] = 0
	_fields.clear()


## 준비방 문을 닫음(그 칸이 벽이 됨)
func close_door() -> void:
	if door_cell.x < 0 or door_closed:
		return
	door_closed = true
	cells[door_cell.y * gw + door_cell.x] = 0
	_fields.clear()


## 둘레 8칸이 모두 바닥인 칸 수(넓게 트인 곳일수록 큼)
func openness(c: Vector2i, r: int = 1) -> int:
	var n := 0
	for dy in range(-r, r + 1):
		for dx in range(-r, r + 1):
			if is_floor_cell(c.x + dx, c.y + dy):
				n += 1
	return n


# ───────────────────────── 생성

func generate(rng: RandomNumberGenerator, force_shape: String = "") -> void:
	_fields.clear()
	# 예전(14~17 x 16~19칸 = 약 30x35m)보다 넓게: 19~23 x 22~26칸(약 42x48m)
	var W := rng.randi_range(17, 21)
	var H := rng.randi_range(20, 24)
	if force_shape == "arena":
		W = 13
		H = 15
	gw = W + 2
	gh = H + 2
	cells = PackedByteArray()
	cells.resize(gw * gh)
	cells.fill(0)
	origin = Vector2(-gw * C * 0.5, -gh * C * 0.5)
	shape = force_shape if force_shape != "" else SHAPES[rng.randi() % SHAPES.size()]
	match shape:
		"hall":
			_rect(0, 0, W, H, 1)
		"cross":
			var aw := maxi(6, int(W * 0.45))
			var ah := maxi(6, int(H * 0.4))
			_rect((W - aw) / 2, 0, aw, H, 1)
			_rect(0, (H - ah) / 2, W, ah, 1)
		"ring":
			_rect(0, 0, W, H, 1)
			var cw := rng.randi_range(4, 5)   # 회랑 폭(칸)
			_rect(cw, cw + 1, W - cw * 2, H - cw * 2 - 2, 0)
		"twin":
			var nh := int(H * 0.42)
			var s0 := int(H * 0.55)
			var nw := W - rng.randi_range(2, 4)
			_rect(rng.randi_range(0, W - nw), 0, nw, nh, 1)
			_rect(0, s0, W, H - s0, 1)
			var c0 := W / 2 - 2 + rng.randi_range(-2, 2)
			_rect(c0, nh - 1, 5, s0 - nh + 2, 1)
		"ell":
			var half := H / 2
			_rect(0, half, W, H - half, 1)
			var ww := int(W * 0.55)
			_rect(0 if rng.randf() < 0.5 else W - ww, 0, ww, half + 1, 1)
		"tee":
			_rect(0, 0, W, 7, 1)
			var sw := 7
			_rect((W - sw) / 2, 6, sw, H - 6, 1)
		"arena":
			# 둥근 투기장(지름 약 26~30m)
			var cx := (W - 1) * 0.5
			var cy := (H - 1) * 0.5
			for y in H:
				for x in W:
					var ex := (x - cx) / (W * 0.5)
					var ey := (y - cy) / (H * 0.5)
					if ex * ex + ey * ey <= 1.0:
						cells[(y + 1) * gw + (x + 1)] = 1
		"octagon":
			_rect(0, 0, W, H, 1)
			var cut := 4
			for y in H:
				for x in W:
					if mini(x, W - 1 - x) + mini(y, H - 1 - y) < cut:
						cells[(y + 1) * gw + (x + 1)] = 0
	_pick_spawn_and_gate()
	_add_prep_room()
	# 넓은 방에는 돌덩이 장애물을 몇 개 둠(길이 끊기면 취소)
	if shape in ["hall", "octagon", "cross"]:
		# 넓이에 비례하되 예전(2~4개 / 약 270칸)보다 조금 성기게
		var nb := int(round(rng.randf_range(2.0, 4.0) * (W * H) / 270.0 * 0.75))
		for i in nb:
			var bw := rng.randi_range(1, 2)
			var bh := rng.randi_range(1, 2)
			var bx := rng.randi_range(3, W - 3 - bw)
			var by := rng.randi_range(3, H - 4 - bh)
			var blk := Rect2i(bx + 1, by + 1, bw, bh)
			if blk.grow(2).has_point(spawn_cell) or blk.grow(2).has_point(gate_cell):
				continue
			var backup := cells.duplicate()
			_rect(bx, by, bw, bh, 0)
			if not _connected():
				cells = backup


## 안쪽 좌표(테두리 벽 제외) 기준 사각형 칠하기
func _rect(x0: int, y0: int, w: int, h: int, v: int) -> void:
	for y in range(y0, y0 + h):
		for x in range(x0, x0 + w):
			var gx := x + 1
			var gy := y + 1
			if gx >= 1 and gy >= 1 and gx < gw - 1 and gy < gh - 1:
				cells[gy * gw + gx] = v


## 시작 칸: 가장 아래(남쪽) 줄의 가운데. 출구: 가장 위(북쪽) 줄에서 위가 벽인 칸이 3개 이상 이어진 곳의 가운데.
func _pick_spawn_and_gate() -> void:
	var cx := gw / 2
	for y in range(gh - 1, -1, -1):
		var best := -1
		for x in gw:
			if is_floor_cell(x, y) and is_floor_cell(x, y - 1) and (best < 0 or absi(x - cx) < absi(best - cx)):
				best = x
		if best >= 0:
			spawn_cell = Vector2i(best, y)
			break
	for y in gh:
		var best_run := Vector2i(-1, 0)   # 시작 x, 길이
		var x := 0
		while x < gw:
			if is_floor_cell(x, y) and not is_floor_cell(x, y - 1):
				var s := x
				while x < gw and is_floor_cell(x, y) and not is_floor_cell(x, y - 1):
					x += 1
				if x - s > best_run.y:
					best_run = Vector2i(s, x - s)
			else:
				x += 1
		if best_run.y >= 3:
			gate_cell = Vector2i(best_run.x + best_run.y / 2, y)
			return


## 시작 칸(방 남쪽 끝) 바로 아래에 문 한 칸 + 준비방(PREP_W x PREP_H)을 붙임. 격자가 모자라면 아래로 늘림.
func _add_prep_room() -> void:
	door_closed = false
	var sy := spawn_cell.y
	var need := sy + 2 + PREP_H + 1
	if need > gh:
		var nc := PackedByteArray()
		nc.resize(gw * need)
		nc.fill(0)
		for i in cells.size():
			nc[i] = cells[i]
		cells = nc
		gh = need
	door_cell = Vector2i(spawn_cell.x, sy + 1)
	cells[door_cell.y * gw + door_cell.x] = 1
	var x0 := clampi(spawn_cell.x - PREP_W / 2, 1, gw - 1 - PREP_W)
	prep_rect = Rect2i(x0, sy + 2, PREP_W, PREP_H)
	for y in range(prep_rect.position.y, prep_rect.end.y):
		for x in range(prep_rect.position.x, prep_rect.end.x):
			cells[y * gw + x] = 1
	start_cell = Vector2i(spawn_cell.x, sy + 2 + PREP_H / 2)
	origin = Vector2(-gw * C * 0.5, -gh * C * 0.5)


func _connected() -> bool:
	var all := floor_cells()
	if all.is_empty():
		return false
	var f := _bfs(all[0])
	for c in all:
		if f[c.y * gw + c.x] < 0:
			return false
	return true


# ───────────────────────── 시야 / 길찾기

## 두 점 사이가 벽에 막히지 않았는지(0.4m 간격으로 확인)
func has_los(a: Vector3, b: Vector3) -> bool:
	var d := Vector2(b.x - a.x, b.z - a.z)
	var n := int(ceilf(d.length() / 0.4))
	for i in range(1, n):
		var t := float(i) / n
		if not is_floor(Vector3(a.x + d.x * t, 0, a.z + d.y * t)):
			return false
	return true



## 몸 폭(r)까지 고려한 시야: 가운데 선과 양옆 평행선이 모두 막히지 않아야 직선으로 갈 수 있음(모서리 걸림 방지)
func has_clear_path(a: Vector3, b: Vector3, r: float = 0.45) -> bool:
	if not has_los(a, b):
		return false
	var d := Vector3(b.x - a.x, 0, b.z - a.z)
	if d.length() < 0.01:
		return true
	var side := Vector3(-d.z, 0, d.x).normalized() * r
	return has_los(a + side, b + side) and has_los(a - side, b - side)

func _bfs(start: Vector2i) -> PackedInt32Array:
	var f := PackedInt32Array()
	f.resize(gw * gh)
	f.fill(-1)
	if not is_floor_cell(start.x, start.y):
		return f
	f[start.y * gw + start.x] = 0
	var q: Array[Vector2i] = [start]
	var head := 0
	while head < q.size():
		var c := q[head]
		head += 1
		var dist := f[c.y * gw + c.x]
		for d in [Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1)]:
			var n: Vector2i = c + d
			if is_floor_cell(n.x, n.y) and f[n.y * gw + n.x] < 0:
				f[n.y * gw + n.x] = dist + 1
				q.append(n)
	return f


func _field(target: Vector2i) -> PackedInt32Array:
	if not _fields.has(target):
		if _fields.size() > 24:
			_fields.clear()
		_fields[target] = _bfs(target)
	return _fields[target]


## from에서 to로 가려면 지금 어느 쪽으로 걸어야 하는지(단위 벡터). 바로 보이면 직선, 벽에 막히면 지도를 따라 돌아감.
func steer(from: Vector3, to: Vector3) -> Vector3:
	var direct := Vector3(to.x - from.x, 0, to.z - from.z)
	if direct.length() < 0.01:
		return Vector3.ZERO
	if has_clear_path(from, to):
		return direct.normalized()
	var tc := cell_of(to)
	var c := cell_of(from)
	if not is_floor_cell(tc.x, tc.y):
		# 목표가 벽 안이면 바로 옆 바닥 칸을 목표로
		for d in [Vector2i(0, 1), Vector2i(0, -1), Vector2i(1, 0), Vector2i(-1, 0)]:
			if is_floor_cell(tc.x + d.x, tc.y + d.y):
				tc += d
				break
	if not is_floor_cell(c.x, c.y) or not is_floor_cell(tc.x, tc.y):
		return direct.normalized()
	var f := _field(tc)
	var best := c
	var best_d := f[c.y * gw + c.x]
	for d in [Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1), Vector2i(1, 1), Vector2i(1, -1), Vector2i(-1, 1), Vector2i(-1, -1)]:
		var n: Vector2i = c + d
		if not is_floor_cell(n.x, n.y):
			continue
		if d.x != 0 and d.y != 0 and (not is_floor_cell(c.x + d.x, c.y) or not is_floor_cell(c.x, c.y + d.y)):
			continue   # 모서리 가로지르기 금지
		var nd := f[n.y * gw + n.x]
		if nd >= 0 and nd < best_d:
			best_d = nd
			best = n
	if best == c:
		return direct.normalized()
	# 다음 칸의 다음 칸이 보이면 그쪽을 바로 겨냥(지그재그 줄이기)
	var aim := center(best)
	var dir := Vector3(aim.x - from.x, 0, aim.z - from.z)
	return dir.normalized() if dir.length() > 0.01 else direct.normalized()
