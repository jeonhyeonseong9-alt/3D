class_name Dungeon
extends RefCounted
## 던전 지도(2m 칸, 1 = 바닥, 0 = 벽) + 길찾기.
##
## 일반 층: BSP(이진 공간 분할)로 지은 여러 개의 방.
##   1) 층 전체 사각형을 반씩 자르기를 반복해 방 개수만큼 조각을 만들고
##   2) 조각마다 방 하나(조각보다 사방 1칸 작게 → 방과 방 사이 벽은 2칸 = 4m)
##   3) 같은 부모에서 갈라진 두 쪽을 짧은 복도(폭 2칸 = 4m)로 잇고, 지름길(고리)을 1~2개 더 뚫음
##   방 모양은 예전 방 모양들(큰 홀·팔각·십자·ㄱ자·T자·회랑)을 방 틀로 씀.
##   시작 방 = 가장 남쪽 방(아래에 준비방), 출구 = 시작에서 걸어서 가장 먼 방.
##   상자방 = 적이 생기지 않는 작은 방(방 목록 밖). 방 하나의 벽에서 다른 복도보다 긴 복도 하나로만 이어짐.
## 보스 층: 둥근 "보스 투기장"(arena) 하나(장애물 없음).
## 몬스터는 벽에 막히면 지도를 따라 돌아서 옵니다(바닥 칸 거리 지도 = 흐름장).

const C := 2.0   # 한 칸 크기(m)
const ROOM_MIN := 6    # 방 한 변 최소 칸(12m): 카메라가 뒤로 약 5.5m + 포위 원 반지름 3.2m
const ROOM_MAX := 14   # 방 한 변 최대 칸(28m): 시야 17.5m라 방 가운데쯤 오면 끝의 적도 알아챔
const LEAF_MIN := ROOM_MIN + 2
const CORR_W := 3      # 복도 폭(칸) = 6m (4m는 좁다는 의견으로 넓힘)
const STEER_R := 0.75   # 적이 곧장 걸어가도 되는지 볼 때 벽에서 띄우는 폭(몸 0.5m + 0.25m)
const LEAF_AREA := 132.0   # 조각 하나 평균 넓이(칸): 약 12x11칸 → 방 약 10x9칸(20x18m)
const ROOM_SHAPES := ["hall", "hall", "octagon", "octagon", "cross", "ell", "tee", "ring"]
const SHAPE_NAMES := {"hall": "큰 홀", "cross": "십자 방", "ring": "회랑", "ell": "ㄱ자 방", "tee": "T자 방", "octagon": "팔각 방", "arena": "보스 투기장", "bsp": "던전"}

var gw := 0
var gh := 0
var cells := PackedByteArray()
var origin := Vector2.ZERO   # 칸 (0,0)의 월드 x, z 모서리
var shape := ""
var spawn_cell := Vector2i.ZERO
var gate_cell := Vector2i.ZERO
## 방 목록: {"id", "rect": Rect2i, "shape"}. room_of[칸] = 방 번호(-1 = 복도·벽·준비방)
var rooms: Array[Dictionary] = []
var room_of := PackedInt32Array()
## 방 사이 연결: [a, b, 지름길이면 true]
var links: Array = []
var start_room := 0
var exit_room := 0
var reward_room := -1
## 준비방: 시작 방 남쪽에 붙은 작은 방. 플레이어는 여기서 시작하고, 문(door_cell)을 지나 방으로 나가면 문이 닫힘.
const PREP_W := 5
const PREP_H := 5
var prep_rect := Rect2i()
var door_cell := Vector2i(-1, -1)
var start_cell := Vector2i.ZERO   # 플레이어 시작 칸(준비방 가운데)
var door_closed := false
## 상자방: 방 목록에 넣지 않아 적이 생기지 않는 작은 방(10 x 10m). 방(reward_room) 하나에 복도 하나로만 이어짐.
const CHEST_W := 5       # 상자방 폭(칸)
const CHEST_D := 5       # 상자방 깊이(칸)
const CHEST_CORR := 4    # 상자방 복도 길이(칸) = 8m (보통 복도는 방 사이 벽 두께인 2칸 = 4m)
var chest_rect := Rect2i()
var chest_corr: Array[Vector2i] = []
var chest_dir := Vector2i.ZERO   # 방에서 상자방 쪽으로 가는 방향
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


## 방 번호(-1 = 방이 아님: 복도·벽·준비방)
func room_at(c: Vector2i) -> int:
	if c.x < 0 or c.y < 0 or c.x >= gw or c.y >= gh:
		return -1
	return room_of[c.y * gw + c.x]


func room_at_pos(p: Vector3) -> int:
	return room_at(cell_of(p))


## 복도 칸(바닥인데 방도 준비방도 상자방도 아님)
func is_corridor(c: Vector2i) -> bool:
	return is_floor_cell(c.x, c.y) and room_at(c) < 0 and not is_prep_cell(c) and not is_chest_cell(c)


func is_chest_cell(c: Vector2i) -> bool:
	return chest_rect.has_point(c)


## 방의 바닥 칸(준비방·준비방 문은 빼고). include_prep이면 모두.
func floor_cells(include_prep: bool = false) -> Array[Vector2i]:
	var out: Array[Vector2i] = []
	for y in gh:
		for x in gw:
			if cells[y * gw + x] == 1 and (include_prep or not is_prep_cell(Vector2i(x, y))):
				out.append(Vector2i(x, y))
	return out


## 한 방의 바닥 칸
func room_cells(r: int) -> Array[Vector2i]:
	var out: Array[Vector2i] = []
	var rc: Rect2i = rooms[r]["rect"]
	for y in range(rc.position.y, rc.end.y):
		for x in range(rc.position.x, rc.end.x):
			if is_floor_cell(x, y) and room_of[y * gw + x] == r:
				out.append(Vector2i(x, y))
	return out


func is_prep_cell(c: Vector2i) -> bool:
	return prep_rect.has_point(c) or c == door_cell


func in_prep(p: Vector3) -> bool:
	return is_prep_cell(cell_of(p))


## 칸을 막음(기둥·통 자리): 길찾기·시야에서 벽으로 침
func block_cell(c: Vector2i) -> void:
	cells[c.y * gw + c.x] = 0
	_fields.clear()


## 칸을 막아도 길이 끊기지 않으면 막고 true
func try_block(c: Vector2i) -> bool:
	if not is_floor_cell(c.x, c.y):
		return false
	cells[c.y * gw + c.x] = 0
	if not _connected():
		cells[c.y * gw + c.x] = 1
		return false
	_fields.clear()
	return true


## 준비방 문을 닫음(그 칸이 벽이 됨)
func close_door() -> void:
	if door_cell.x < 0 or door_closed:
		return
	door_closed = true
	cells[door_cell.y * gw + door_cell.x] = 0
	_fields.clear()


## 둘레 칸 중 바닥 칸 수(넓게 트인 곳일수록 큼. r=1이면 최대 9)
func openness(c: Vector2i, r: int = 1) -> int:
	var n := 0
	for dy in range(-r, r + 1):
		for dx in range(-r, r + 1):
			if is_floor_cell(c.x + dx, c.y + dy):
				n += 1
	return n


## 가장 가까운 벽까지 거리(m, 최대 maxd). 적이 벽에 붙어 있는지 잴 때 씀.
func wall_dist(p: Vector3, maxd: float = 3.0) -> float:
	var c := cell_of(p)
	var r := int(ceilf(maxd / C)) + 1
	var best := maxd
	for dy in range(-r, r + 1):
		for dx in range(-r, r + 1):
			var n := c + Vector2i(dx, dy)
			if is_floor_cell(n.x, n.y):
				continue
			# 벽 칸(사각형)까지의 거리
			var x0 := origin.x + n.x * C
			var z0 := origin.y + n.y * C
			var qx := clampf(p.x, x0, x0 + C)
			var qz := clampf(p.z, z0, z0 + C)
			best = minf(best, Vector2(p.x - qx, p.z - qz).length())
	return best


## 벽에서 밀어내는 힘(수평, 크기 0~1): maxd 안의 벽 칸들에서 멀어지는 쪽. 가까울수록 셈.
## 적이 옆걸음·서성임 중에 벽에 몸을 붙이고 다니지 않게 씀.
func wall_push(p: Vector3, maxd: float = 1.2) -> Vector3:
	var c := cell_of(p)
	var r := int(ceilf(maxd / C)) + 1
	var acc := Vector3.ZERO
	for dy in range(-r, r + 1):
		for dx in range(-r, r + 1):
			var n := c + Vector2i(dx, dy)
			if is_floor_cell(n.x, n.y):
				continue
			var x0 := origin.x + n.x * C
			var z0 := origin.y + n.y * C
			var q := Vector2(clampf(p.x, x0, x0 + C), clampf(p.z, z0, z0 + C))
			var away := Vector2(p.x, p.z) - q
			var d := away.length()
			if d < maxd and d > 0.001:
				var k := (maxd - d) / maxd
				acc += Vector3(away.x, 0, away.y) / d * k
	return acc.limit_length(1.0)


# ───────────────────────── 생성

## n_rooms: 일반 층의 방 개수(준비방 빼고). force_shape == "arena"면 보스 투기장.
func generate(rng: RandomNumberGenerator, force_shape: String = "", n_rooms: int = 5) -> void:
	_fields.clear()
	rooms.clear()
	links.clear()
	reward_room = -1
	chest_rect = Rect2i()
	chest_corr.clear()
	chest_dir = Vector2i.ZERO
	if force_shape == "arena":
		_gen_arena()
	else:
		var ok := false
		for attempt in 30:
			rooms.clear()
			links.clear()
			chest_rect = Rect2i()
			chest_corr.clear()
			if _gen_bsp(rng, n_rooms):
				ok = true
				break
		if not ok:
			push_warning("BSP 실패 → 방 2개로")
			rooms.clear()
			links.clear()
			_gen_bsp(rng, 2)
	_add_prep_room()


func _alloc(W: int, H: int) -> void:
	gw = W + 2
	gh = H + 2
	cells = PackedByteArray()
	cells.resize(gw * gh)
	cells.fill(0)
	room_of = PackedInt32Array()
	room_of.resize(gw * gh)
	room_of.fill(-1)
	origin = Vector2(-gw * C * 0.5, -gh * C * 0.5)


func _gen_arena() -> void:
	var W := 13
	var H := 15
	_alloc(W, H)
	shape = "arena"
	# 둥근 투기장(지름 약 26~30m)
	var cx := (W - 1) * 0.5
	var cy := (H - 1) * 0.5
	for y in H:
		for x in W:
			var ex := (x - cx) / (W * 0.5)
			var ey := (y - cy) / (H * 0.5)
			if ex * ex + ey * ey <= 1.0:
				cells[(y + 1) * gw + (x + 1)] = 1
				room_of[(y + 1) * gw + (x + 1)] = 0
	rooms.append({"id": 0, "rect": Rect2i(1, 1, W, H), "shape": "arena"})
	start_room = 0
	exit_room = 0
	_pick_spawn_and_gate()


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


# ───────────────────────── BSP

func _gen_bsp(rng: RandomNumberGenerator, n_rooms: int) -> bool:
	shape = "bsp"
	n_rooms = maxi(n_rooms, 2)
	var total := n_rooms * LEAF_AREA * rng.randf_range(0.92, 1.08)
	var aspect := rng.randf_range(0.85, 1.3)   # 세로/가로
	var W := maxi(int(round(sqrt(total / aspect))), LEAF_MIN * 2)
	var H := maxi(int(round(total / W)), LEAF_MIN * 2)
	_alloc(W, H)
	# 1) 자르기: 조각마다 "몇 개의 방이 들어갈지"(k)를 정해 두고, 긴 쪽을 k의 비율대로(±12%) 자름 → 정확히 n개
	var nodes: Array[Dictionary] = [{"r": Rect2i(1, 1, W, H), "a": -1, "b": -1, "dir": "", "room": -1, "k": n_rooms}]
	var leaves: Array[int] = []
	var todo: Array[int] = [0]
	while not todo.is_empty():
		var ni: int = todo.pop_front()
		var r: Rect2i = nodes[ni]["r"]
		var k: int = nodes[ni]["k"]
		if k <= 1:
			leaves.append(ni)
			continue
		var ka := k / 2
		if k % 2 == 1 and rng.randf() < 0.5:
			ka = k - ka
		var kb := k - ka
		var dir := "v" if r.size.x > r.size.y or (r.size.x == r.size.y and rng.randf() < 0.5) else "h"
		var len_ := r.size.x if dir == "v" else r.size.y
		var lo := LEAF_MIN
		var hi := len_ - LEAF_MIN
		if hi < lo:
			# 긴 쪽으로 못 자르면 다른 쪽으로
			dir = "h" if dir == "v" else "v"
			len_ = r.size.x if dir == "v" else r.size.y
			hi = len_ - LEAF_MIN
			if hi < lo:
				if OS.get_cmdline_user_args().has("--maps"): print("BSPFAIL split ", r, " k=", k)
				return false
		var cut := clampi(int(round(len_ * float(ka) / k * rng.randf_range(0.88, 1.12))), lo, hi)
		var ra := Rect2i(r.position, Vector2i(cut, r.size.y)) if dir == "v" else Rect2i(r.position, Vector2i(r.size.x, cut))
		var rb := Rect2i(r.position + Vector2i(cut, 0), Vector2i(r.size.x - cut, r.size.y)) if dir == "v" else Rect2i(r.position + Vector2i(0, cut), Vector2i(r.size.x, r.size.y - cut))
		nodes[ni]["dir"] = dir
		nodes[ni]["a"] = nodes.size()
		nodes.append({"r": ra, "a": -1, "b": -1, "dir": "", "room": -1, "k": ka})
		nodes[ni]["b"] = nodes.size()
		nodes.append({"r": rb, "a": -1, "b": -1, "dir": "", "room": -1, "k": kb})
		todo.append(nodes[ni]["a"])
		todo.append(nodes[ni]["b"])
	# 2) 조각마다 방 하나(사방 1칸 벽), 너무 크면 ROOM_MAX로 줄여 가운데쯤에
	for li in leaves:
		var lr: Rect2i = nodes[li]["r"]
		var inner := lr.grow(-1)
		var w := mini(inner.size.x, ROOM_MAX)
		var h := mini(inner.size.y, ROOM_MAX)
		var x0 := inner.position.x + rng.randi_range(0, inner.size.x - w)
		var y0 := inner.position.y + rng.randi_range(0, inner.size.y - h)
		var id := rooms.size()
		var shp: String = ROOM_SHAPES[rng.randi() % ROOM_SHAPES.size()]
		rooms.append({"id": id, "rect": Rect2i(x0, y0, w, h), "shape": shp})
		nodes[li]["room"] = id
	for rm in rooms:
		rm["shape"] = _carve_room(rm, rng)
	# 3) 잇기: 아래(깊은) 갈래부터 형제끼리
	var order: Array[int] = []
	for i in nodes.size():
		if nodes[i]["a"] >= 0:
			order.append(i)
	order.reverse()   # 나중에 만든 갈래(더 깊은 것)부터
	for ni in order:
		var A := _subtree_rooms(nodes, nodes[ni]["a"])
		var B := _subtree_rooms(nodes, nodes[ni]["b"])
		var best := _best_link(A, B, 99)
		if best.is_empty():
			best = _l_link(A, B)
		_carve_link(best)
		links.append([best["ra"], best["rb"], false])
	# 4) 지름길: 아직 안 이어진 이웃 방 중, 지금 돌아가야 하는 거리가 먼(3번 이상 건너야 하는) 쌍을 짧은 복도로(1~2개).
	var n_loops := 1 if rooms.size() <= 5 else 2
	for k in n_loops:
		var cands: Array = []
		for a in rooms.size():
			for b in range(a + 1, rooms.size()):
				if _linked(a, b):
					continue
				if _hops(a, b) < 3:
					continue
				var hops := _hops(a, b)
				var lk := _best_link([a], [b], 4)
				if lk.is_empty():
					continue
				cands.append([hops * 10 - lk["len"], lk])
		if cands.is_empty():
			break
		cands.sort_custom(func(p, q): return p[0] > q[0])
		var pickl: Dictionary = cands[0][1]
		_carve_link(pickl)
		links.append([pickl["ra"], pickl["rb"], true])
	if not _connected():
		if OS.get_cmdline_user_args().has("--maps"): print("BSPFAIL connect")
		return false
	# 5) 시작 방(가장 남쪽) + 준비방 자리, 출구 방(걸어서 가장 먼 방), 상자방(긴 복도 하나로 이어진 작은 방)
	if not _pick_start():
		if OS.get_cmdline_user_args().has("--maps"): print("BSPFAIL start")
		return false
	_pick_exit_and_reward()
	if gate_cell == Vector2i.ZERO:
		return false
	if not _add_chest_room(rng):
		if OS.get_cmdline_user_args().has("--maps"): print("BSPFAIL chest")
		return false
	return true


## 방 틀대로 바닥을 팜. 방이 작아 그 모양이 안 나오면 다른 모양으로. 실제로 쓴 모양을 돌려줌.
func _carve_room(rm: Dictionary, rng: RandomNumberGenerator) -> String:
	var r: Rect2i = rm["rect"]
	var w := r.size.x
	var h := r.size.y
	var shp: String = rm["shape"]
	var id: int = rm["id"]
	# 쓸 수 있는지 확인(팔·통로 폭은 늘 6칸 = 12m 이상)
	if shp == "ring" and (w < 13 or h < 13):
		shp = "cross"
	if shp == "cross" and (w < 10 or h < 10):
		shp = "ell"
	if shp == "ell" and (w < 10 or h < 10):
		shp = "tee"
	if shp == "tee" and (w < 10 or h < 9):
		shp = "octagon"
	if shp == "octagon" and mini(w, h) < 8:
		shp = "hall"
	var keep := func(x: int, y: int) -> bool: return true
	match shp:
		"octagon":
			var cut := clampi(mini(w, h) / 4, 2, 3)
			keep = func(x: int, y: int) -> bool: return mini(x, w - 1 - x) + mini(y, h - 1 - y) >= cut
		"cross":
			var aw := maxi(6, int(round(w * 0.55)))
			var ah := maxi(6, int(round(h * 0.55)))
			var ax := (w - aw) / 2
			var ay := (h - ah) / 2
			keep = func(x: int, y: int) -> bool: return (x >= ax and x < ax + aw) or (y >= ay and y < ay + ah)
		"ell":
			var cw := w - maxi(6, int(round(w * 0.55)))
			var ch := h - maxi(6, int(round(h * 0.55)))
			var right := rng.randf() < 0.5
			var top := rng.randf() < 0.5
			keep = func(x: int, y: int) -> bool:
				var in_x := x >= w - cw if right else x < cw
				var in_y := y < ch if top else y >= h - ch
				return not (in_x and in_y)
		"tee":
			var sw := maxi(6, int(round(w * 0.5)))
			var bh := maxi(6, int(round(h * 0.5)))
			var sx := (w - sw) / 2
			var bar_top := rng.randf() < 0.5
			keep = func(x: int, y: int) -> bool:
				var in_bar := y < bh if bar_top else y >= h - bh
				return in_bar or (x >= sx and x < sx + sw)
		"ring":
			var cw2 := 4
			keep = func(x: int, y: int) -> bool: return x < cw2 or y < cw2 or x >= w - cw2 or y >= h - cw2
	for y in h:
		for x in w:
			if keep.call(x, y):
				var gx := r.position.x + x
				var gy := r.position.y + y
				cells[gy * gw + gx] = 1
				room_of[gy * gw + gx] = id
	return shp


func _subtree_rooms(nodes: Array[Dictionary], ni: int) -> Array:
	if nodes[ni]["a"] < 0:
		return [nodes[ni]["room"]]
	return _subtree_rooms(nodes, nodes[ni]["a"]) + _subtree_rooms(nodes, nodes[ni]["b"])


## 두 방 무리 사이 가장 짧은 곧은 복도(폭 CORR_W칸). 다른 방을 지나거나 스치면 안 됨. 없으면 빈 사전.
func _best_link(A: Array, B: Array, max_len: int) -> Dictionary:
	var best := {}
	for ra in A:
		for rb in B:
			var a: Rect2i = rooms[ra]["rect"]
			var b: Rect2i = rooms[rb]["rect"]
			for horiz in [true, false]:
				# horiz: 왼쪽·오른쪽으로 나란한 두 방을 가로 복도로
				var lo := maxi(a.position.y, b.position.y) if horiz else maxi(a.position.x, b.position.x)
				var hi := mini(a.end.y, b.end.y) - CORR_W if horiz else mini(a.end.x, b.end.x) - CORR_W
				if hi < lo:
					continue
				var mid := (lo + hi) * 0.5
				for s in range(lo, hi + 1):
					var lk := _straight(ra, rb, s, horiz)
					if lk.is_empty() or lk["len"] > max_len:
						continue
					var score: float = lk["len"] * 10.0 + absf(s - mid)
					if best.is_empty() or score < best["score"]:
						lk["score"] = score
						best = lk
	return best


## s줄(가로 복도면 y, 세로 복도면 x)부터 폭 CORR_W로 방 ra와 rb 사이를 곧게. 두 방의 바닥이 그 폭 전부에 있어야 함.
func _straight(ra: int, rb: int, s: int, horiz: bool) -> Dictionary:
	var a: Rect2i = rooms[ra]["rect"]
	var b: Rect2i = rooms[rb]["rect"]
	var a_first := a.position.x < b.position.x if horiz else a.position.y < b.position.y
	var r1 := ra if a_first else rb
	var r2 := rb if a_first else ra
	# r1 쪽 끝(가장 먼 바닥) → r2 쪽 시작(가장 가까운 바닥), 폭 전체에서 겹치는 곳
	var e1 := -1
	var e2 := 1 << 20
	for k in CORR_W:
		var line := s + k
		var last1 := -1
		var first2 := -1
		var L := gw if horiz else gh
		for t in L:
			var c := Vector2i(t, line) if horiz else Vector2i(line, t)
			var rid := room_at(c)
			if rid == r1 and is_floor_cell(c.x, c.y):
				last1 = t
			if rid == r2 and is_floor_cell(c.x, c.y) and first2 < 0:
				first2 = t
		if last1 < 0 or first2 < 0 or first2 <= last1:
			return {}
		e1 = maxi(e1, last1) if k == 0 else mini(e1, last1)
		e2 = mini(e2, first2) if k == 0 else maxi(e2, first2)
	if e2 <= e1:
		return {}
	var cs: Array[Vector2i] = []
	for t in range(e1 + 1, e2):
		for k in CORR_W:
			var c := Vector2i(t, s + k) if horiz else Vector2i(s + k, t)
			if is_floor_cell(c.x, c.y):
				continue
			cs.append(c)
	# 다른 방을 지나거나 옆에 붙으면 안 됨
	for c in cs:
		for d in [Vector2i.ZERO, Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1)]:
			var n: Vector2i = c + d
			var rid := room_at(n)
			if rid >= 0 and rid != ra and rid != rb and is_floor_cell(n.x, n.y):
				return {}
	return {"ra": ra, "rb": rb, "cells": cs, "len": e2 - e1 - 1}


## 곧은 복도가 안 될 때: 가장 가까운 두 방의 가운데를 ㄱ자 복도(폭 CORR_W칸)로
func _l_link(A: Array, B: Array) -> Dictionary:
	var best := {}
	var bd := INF
	for ra in A:
		for rb in B:
			var ca: Vector2i = (rooms[ra]["rect"] as Rect2i).get_center()
			var cb: Vector2i = (rooms[rb]["rect"] as Rect2i).get_center()
			var d := absi(ca.x - cb.x) + absi(ca.y - cb.y)
			if d < bd:
				bd = d
				best = {"ra": ra, "rb": rb, "a": _nearest_floor(ra, ca), "b": _nearest_floor(rb, cb)}
	var cs: Array[Vector2i] = []
	var p: Vector2i = best["a"]
	var q: Vector2i = best["b"]
	var x := p.x
	var y := p.y
	while x != q.x:
		x += signi(q.x - x)
		for k in CORR_W:
			cs.append(Vector2i(x, y + k))
	while y != q.y:
		y += signi(q.y - y)
		for k in CORR_W:
			cs.append(Vector2i(x + k, y))
	best["cells"] = cs
	best["len"] = cs.size() / CORR_W
	return best


func _nearest_floor(r: int, c: Vector2i) -> Vector2i:
	var best := c
	var bd := 1 << 20
	for f in room_cells(r):
		var d := absi(f.x - c.x) + absi(f.y - c.y)
		if d < bd:
			bd = d
			best = f
	return best


func _carve_link(lk: Dictionary) -> void:
	for c: Vector2i in lk["cells"]:
		if c.x >= 1 and c.y >= 1 and c.x < gw - 1 and c.y < gh - 1 and not is_floor_cell(c.x, c.y):
			cells[c.y * gw + c.x] = 1


func _linked(a: int, b: int) -> bool:
	for l in links:
		if (l[0] == a and l[1] == b) or (l[0] == b and l[1] == a):
			return true
	return false


func neighbors(r: int) -> Array[int]:
	var out: Array[int] = []
	for l in links:
		if l[0] == r:
			out.append(l[1])
		elif l[1] == r:
			out.append(l[0])
	return out


## 방 그래프에서 몇 번 건너야 하는지
func _hops(a: int, b: int) -> int:
	var d := {a: 0}
	var q: Array[int] = [a]
	while not q.is_empty():
		var c: int = q.pop_front()
		if c == b:
			return d[c]
		for n in neighbors(c):
			if not d.has(n):
				d[n] = d[c] + 1
				q.append(n)
	return 99


## 시작 방: 가장 남쪽 방. 그 방 남쪽 벽 가운데쯤(위 칸도 바닥)에 준비방 문을 냄. 준비방 자리가 비어 있어야 함.
func _pick_start() -> bool:
	var order := range(rooms.size())
	order.sort_custom(func(a, b): return (rooms[a]["rect"] as Rect2i).end.y > (rooms[b]["rect"] as Rect2i).end.y)
	for r in order:
		var rc: Rect2i = rooms[r]["rect"]
		var cx := rc.get_center().x
		for y in range(rc.end.y - 1, rc.position.y, -1):
			var xs: Array[int] = []
			for x in range(rc.position.x, rc.end.x):
				if room_at(Vector2i(x, y)) == r and is_floor_cell(x, y) and is_floor_cell(x, y - 1) and room_at(Vector2i(x, y - 1)) == r:
					xs.append(x)
			if xs.is_empty():
				continue
			xs.sort_custom(func(a, b): return absi(a - cx) < absi(b - cx))
			for x in xs:
				if _prep_free(Vector2i(x, y)):
					start_room = r
					spawn_cell = Vector2i(x, y)
					return true
			break
	return false


## 준비방(+문) 자리 아래가 모두 벽인지(격자 밖이면 늘려서 붙이므로 괜찮음)
func _prep_free(sp: Vector2i) -> bool:
	for y in range(sp.y + 1, sp.y + 3 + PREP_H):
		for x in range(sp.x - PREP_W / 2 - 1, sp.x + PREP_W / 2 + 2):
			if is_floor_cell(x, y):
				return false
	return true


## 출구 방: 준비방 문에서 걸어서 가장 먼 방(그 방 북쪽 벽에 문). 보상 방: 막다른 방 중 가장 먼 곳.
func _pick_exit_and_reward() -> void:
	var f := _bfs(spawn_cell)
	var dist: Array[int] = []
	for r in rooms.size():
		var cs := room_cells(r)
		var best := 1 << 20
		for c in cs:
			var v := f[c.y * gw + c.x]
			if v >= 0:
				best = mini(best, v)
		dist.append(best)
	var order := range(rooms.size())
	order.sort_custom(func(a, b): return dist[a] > dist[b])
	gate_cell = Vector2i.ZERO
	for r in order:
		if r == start_room and rooms.size() > 1:
			continue
		var g := _gate_in(r)
		if g != Vector2i.ZERO:
			exit_room = r
			gate_cell = g
			break
	reward_room = -1
	var bestd := -1
	for r in rooms.size():
		if r == start_room or r == exit_room:
			continue
		var dead_end := neighbors(r).size() == 1
		var s := dist[r] + (1000 if dead_end else 0)
		if s > bestd:
			bestd = s
			reward_room = r
	if reward_room < 0:
		reward_room = exit_room


# ───────────────────────── 상자방

## 상자방을 붙일 방: 시작·출구 방이 아닌 방 중 준비방 문에서 걸어서 먼 방부터(없으면 출구 방 → 시작 방).
## 방향: 옆(서·동, 무작위 순서) → 북 → 남. 붙일 수 있는 곳을 찾으면 파고 true.
func _add_chest_room(rng: RandomNumberGenerator) -> bool:
	var f := _bfs(spawn_cell)
	var dist := {}
	for r in rooms.size():
		var best := 1 << 20
		for c in room_cells(r):
			var v := f[c.y * gw + c.x]
			if v >= 0:
				best = mini(best, v)
		dist[r] = best
	var order: Array[int] = []
	for r in rooms.size():
		if r != start_room and r != exit_room:
			order.append(r)
	order.sort_custom(func(a, b): return dist[a] > dist[b])
	if not order.has(exit_room):
		order.append(exit_room)
	if not order.has(start_room):
		order.append(start_room)
	var dirs: Array[Vector2i] = [Vector2i(-1, 0), Vector2i(1, 0)]
	if rng.randf() < 0.5:
		dirs.reverse()
	dirs.append(Vector2i(0, -1))
	dirs.append(Vector2i(0, 1))
	for r in order:
		for d in dirs:
			var plan := _chest_plan(r, d)
			if not plan.is_empty():
				_carve_chest(plan)
				reward_room = r
				return true
	return false


## 방 r의 d쪽 벽이 CORR_W줄 동안 곧게 이어진 곳에서 d쪽으로 복도(CHEST_CORR칸) + 상자방(CHEST_W x CHEST_D칸)을 낼 수 있으면 그 계획.
## 새 칸과 그 둘레 1칸은 다른 바닥(방 r 제외)·준비방 자리·출구 앞과 겹치면 안 됨. 격자 밖은 나중에 늘림.
func _chest_plan(r: int, d: Vector2i) -> Dictionary:
	var rc: Rect2i = rooms[r]["rect"]
	var across := Vector2i(absi(d.y), absi(d.x))   # 복도 폭 방향
	var horiz := d.x != 0
	var t0 := rc.position.y if horiz else rc.position.x
	var t1 := rc.end.y if horiz else rc.end.x
	var edge := {}
	for t in range(t0, t1):
		# 이 줄에서 방 r의 d쪽 끝 칸
		var depth_lo := rc.position.x if horiz else rc.position.y
		var depth_hi := rc.end.x if horiz else rc.end.y
		var rng_d := range(depth_lo, depth_hi) if (d.x < 0 or d.y < 0) else range(depth_hi - 1, depth_lo - 1, -1)
		for k in rng_d:
			var c := Vector2i(k, t) if horiz else Vector2i(t, k)
			if room_at(c) == r and is_floor_cell(c.x, c.y):
				edge[t] = c
				break
	var mid := (t0 + t1) / 2
	var cands: Array[int] = []
	for t in range(t0, t1 - CORR_W + 1):
		var ok := true
		for k in CORR_W:
			if not edge.has(t + k):
				ok = false
				break
			var e: Vector2i = edge[t + k]
			var e0: Vector2i = edge[t] if edge.has(t) else e
			if (horiz and e.x != e0.x) or (not horiz and e.y != e0.y):
				ok = false
				break
		if ok:
			cands.append(t)
	cands.sort_custom(func(a, b): return absi(a + CORR_W / 2 - mid) < absi(b + CORR_W / 2 - mid))
	var forbid := _chest_forbidden()
	for t in cands:
		var corr: Array[Vector2i] = []
		for k in CORR_W:
			var e: Vector2i = edge[t + k]
			for s in range(1, CHEST_CORR + 1):
				corr.append(e + d * s)
		var cline: Vector2i = edge[t + CORR_W / 2]
		var room: Array[Vector2i] = []
		for s in range(CHEST_CORR + 1, CHEST_CORR + CHEST_D + 1):
			for j in range(-(CHEST_W / 2), CHEST_W / 2 + 1):
				room.append(cline + d * s + across * j)
		var mine := {}
		for c in corr + room:
			mine[c] = true
		var ok2 := true
		for c in corr + room:
			if is_floor_cell(c.x, c.y) or forbid.has(c):
				ok2 = false
				break
			for dy in range(-1, 2):
				for dx in range(-1, 2):
					var n := c + Vector2i(dx, dy)
					if mine.has(n) or forbid.has(n):
						if forbid.has(n):
							ok2 = false
						continue
					if is_floor_cell(n.x, n.y) and room_at(n) != r:
						ok2 = false
					# 복도 입구 줄(s=1)이 아닌 곳은 방 r 바닥과도 붙으면 안 됨(옆구리로 새는 길이 생기지 않게)
					elif is_floor_cell(n.x, n.y) and room_at(n) == r and not _chest_mouth(c, d, edge, t):
						ok2 = false
			if not ok2:
				break
		if ok2:
			return {"corr": corr, "room": room, "dir": d}
	return {}


## c가 복도 입구 줄(방 바로 앞, s=1)인지
func _chest_mouth(c: Vector2i, d: Vector2i, edge: Dictionary, t: int) -> bool:
	for k in CORR_W:
		if c == (edge[t + k] as Vector2i) + d:
			return true
	return false


## 상자방이 들어가면 안 되는 칸: 앞으로 붙일 준비방(+문) 자리와 그 둘레, 출구(철창문) 위쪽
func _chest_forbidden() -> Dictionary:
	var out := {}
	for y in range(spawn_cell.y + 1, spawn_cell.y + 3 + PREP_H + 1):
		for x in range(spawn_cell.x - PREP_W / 2 - 2, spawn_cell.x + PREP_W / 2 + 3):
			out[Vector2i(x, y)] = true
	if gate_cell != Vector2i.ZERO:
		for y in range(gate_cell.y - 3, gate_cell.y):
			for x in range(gate_cell.x - 3, gate_cell.x + 4):
				out[Vector2i(x, y)] = true
	return out


func _carve_chest(plan: Dictionary) -> void:
	var all: Array[Vector2i] = []
	all.append_array(plan["corr"])
	all.append_array(plan["room"])
	var mn := Vector2i(1 << 20, 1 << 20)
	var mx := Vector2i(-(1 << 20), -(1 << 20))
	for c in all:
		mn = Vector2i(mini(mn.x, c.x), mini(mn.y, c.y))
		mx = Vector2i(maxi(mx.x, c.x), maxi(mx.y, c.y))
	# 바깥 테두리 1칸은 늘 벽으로 남김
	var gl := maxi(0, 1 - mn.x)
	var gt := maxi(0, 1 - mn.y)
	var gr := maxi(0, mx.x - (gw - 2))
	var gb := maxi(0, mx.y - (gh - 2))
	_grow(gl, gt, gr, gb)
	var off := Vector2i(gl, gt)
	chest_corr.clear()
	for c in plan["corr"]:
		var q: Vector2i = c + off
		cells[q.y * gw + q.x] = 1
		chest_corr.append(q)
	var rmn := Vector2i(1 << 20, 1 << 20)
	var rmx := Vector2i(-(1 << 20), -(1 << 20))
	for c in plan["room"]:
		var q: Vector2i = c + off
		cells[q.y * gw + q.x] = 1
		rmn = Vector2i(mini(rmn.x, q.x), mini(rmn.y, q.y))
		rmx = Vector2i(maxi(rmx.x, q.x), maxi(rmx.y, q.y))
	chest_rect = Rect2i(rmn, rmx - rmn + Vector2i.ONE)
	chest_dir = plan["dir"]
	_fields.clear()


## 격자를 왼쪽·위·오른쪽·아래로 늘림(칸 번호가 모두 밀림)
func _grow(l: int, t: int, r: int, b: int) -> void:
	if l + t + r + b == 0:
		return
	var nw := gw + l + r
	var nh := gh + t + b
	var nc := PackedByteArray()
	nc.resize(nw * nh)
	nc.fill(0)
	var nr := PackedInt32Array()
	nr.resize(nw * nh)
	nr.fill(-1)
	for y in gh:
		for x in gw:
			nc[(y + t) * nw + x + l] = cells[y * gw + x]
			nr[(y + t) * nw + x + l] = room_of[y * gw + x]
	cells = nc
	room_of = nr
	gw = nw
	gh = nh
	var off := Vector2i(l, t)
	for rm in rooms:
		var rr: Rect2i = rm["rect"]
		rm["rect"] = Rect2i(rr.position + off, rr.size)
	spawn_cell += off
	gate_cell += off
	origin = Vector2(-gw * C * 0.5, -gh * C * 0.5)
	_fields.clear()


## 방 r의 북쪽 벽(위가 벽인 바닥 칸이 3개 이상 이어진 곳) 가운데. 복도 입구는 피함.
func _gate_in(r: int) -> Vector2i:
	var rc: Rect2i = rooms[r]["rect"]
	var cx := rc.get_center().x
	for y in range(rc.position.y, rc.end.y):
		var best := Vector2i.ZERO
		var bd := 1 << 20
		var x := rc.position.x
		while x < rc.end.x:
			if _gate_ok(Vector2i(x, y), r):
				var s := x
				while x < rc.end.x and _gate_ok(Vector2i(x, y), r):
					x += 1
				if x - s >= 3:
					var m := s + (x - s) / 2
					if absi(m - cx) < bd:
						bd = absi(m - cx)
						best = Vector2i(m, y)
			else:
				x += 1
		if best != Vector2i.ZERO:
			return best
	return Vector2i.ZERO


func _gate_ok(c: Vector2i, r: int) -> bool:
	return room_at(c) == r and is_floor_cell(c.x, c.y) and not is_floor_cell(c.x, c.y - 1) and is_floor_cell(c.x, c.y + 1) and is_floor_cell(c.x, c.y + 2)


## 시작 칸(방 남쪽 끝) 바로 아래에 문 한 칸 + 준비방(PREP_W x PREP_H)을 붙임. 격자가 모자라면 아래로 늘림.
func _add_prep_room() -> void:
	door_closed = false
	var sy := spawn_cell.y
	var need := sy + 2 + PREP_H + 1
	if need > gh:
		var nc := PackedByteArray()
		nc.resize(gw * need)
		nc.fill(0)
		var nr := PackedInt32Array()
		nr.resize(gw * need)
		nr.fill(-1)
		for i in cells.size():
			nc[i] = cells[i]
			nr[i] = room_of[i]
		cells = nc
		room_of = nr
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


## 바닥을 따라 걸어서 가는 거리(m). 못 가면 INF.
func path_dist(a: Vector3, b: Vector3) -> float:
	var ca := _floor_near(cell_of(a))
	var cb := _floor_near(cell_of(b))
	if ca.x < 0 or cb.x < 0:
		return INF
	var f := _field(cb)
	var v := f[ca.y * gw + ca.x]
	return INF if v < 0 else v * C


## 이 칸이 벽이면 바로 옆 바닥 칸(없으면 -1)
func _floor_near(c: Vector2i) -> Vector2i:
	if is_floor_cell(c.x, c.y):
		return c
	for d in [Vector2i(0, 1), Vector2i(0, -1), Vector2i(1, 0), Vector2i(-1, 0), Vector2i(1, 1), Vector2i(-1, -1), Vector2i(1, -1), Vector2i(-1, 1)]:
		if is_floor_cell(c.x + d.x, c.y + d.y):
			return c + d
	return Vector2i(-1, -1)


## from에서 to로 가려면 지금 어느 쪽으로 걸어야 하는지(단위 벡터). 바로 보이면 직선, 벽에 막히면 지도를 따라 돌아감.
func steer(from: Vector3, to: Vector3) -> Vector3:
	var direct := Vector3(to.x - from.x, 0, to.z - from.z)
	if direct.length() < 0.01:
		return Vector3.ZERO
	# 곧장 가도 되는지: 몸(0.5m) + 0.25m 폭으로 확인 → 모서리·벽을 스치며 가지 않음
	if has_clear_path(from, to, STEER_R):
		return direct.normalized()
	var tc := _floor_near(cell_of(to))
	var c := _floor_near(cell_of(from))
	if c.x < 0 or tc.x < 0:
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
	# 다음 칸의 다음 칸이 몸 폭째로 보이면 그쪽을 바로 겨냥(지그재그 줄이기)
	var aim := center(best)
	var nxt := best
	for d in [Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1)]:
		var n2: Vector2i = best + d
		if is_floor_cell(n2.x, n2.y) and f[n2.y * gw + n2.x] >= 0 and f[n2.y * gw + n2.x] < f[nxt.y * gw + nxt.x]:
			nxt = n2
	if nxt != best and has_clear_path(from, center(nxt), STEER_R):
		aim = center(nxt)
	var dir := Vector3(aim.x - from.x, 0, aim.z - from.z)
	return dir.normalized() if dir.length() > 0.01 else direct.normalized()


## 가장 남쪽 방(시작 방 후보)
func _lowest_room() -> int:
	var best := 0
	for r in rooms.size():
		if (rooms[r]["rect"] as Rect2i).end.y > (rooms[best]["rect"] as Rect2i).end.y:
			best = r
	return best
