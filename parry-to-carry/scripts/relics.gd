class_name Relics
extends RefCounted
## 유물 5종. 스테이지의 1·3·5층(싸우는 층) 상자에서 카드 3장 중 하나를 골라 얻고, 인벤토리에 보관하다가 검의 장착 칸에 끼워야 효과가 납니다.
## - 발동 유물(active): 무언가를 하면 효과가 터짐. 최대 2개 장착.
## - 지속 유물(passive): 끼워 두는 동안 늘 효과가 있음. 최대 2개 장착.
## 장착 칸은 1-1 1칸 → 1-3 2칸 → 1-5 3칸 → 2-1 4칸으로 열립니다(종류 상관없이 아무 칸에나).

const ORDER := ["bell", "pocket_watch", "crit_shield", "black_heart", "crystal"]
const TYPE_MAX := {"active": 2, "passive": 2}
const TYPE_NAME := {"active": "발동", "passive": "지속"}
const TYPE_COL := {"active": Color("ff9a4a"), "passive": Color("6ad1ff")}

## 효과 수치(README의 대미지 표와 같게 유지)
const BELL_DMG := Vector2i(8, 12)
const BELL_R := 4.2
const WATCH_NEED := 5      # 차징 패링 성공 횟수
const WATCH_R := 10.0
const WATCH_STUN := 3.0
const SHARD_REGEN := 10.0

static var LIST: Dictionary = {
	"bell": {
		"name": "고대의 종",
		"type": "active",
		"desc": "패링에 성공하면 주변에 충격파(대미지 8~12)를 일으켜 적을 밀쳐냅니다.",
		"color": Color("ffc93c"),
		"icon": "res://assets/ui/relic_bell.svg",
	},
	"pocket_watch": {
		"name": "회중시계",
		"type": "active",
		"desc": "차징 패링을 5번 성공하면 준비됩니다. E 키를 누르면 넓은 범위의 적들을 3초 동안 어질어질하게 만듭니다.",
		"color": Color("4fd8ff"),
		"icon": "res://assets/ui/relic_watch.svg",
	},
	"crit_shield": {
		"name": "회심의 방패",
		"type": "active",
		"desc": "차징 패링으로 노란 빛 강공격도 패링할 수 있습니다. (고블린 회전베기 · 쌍칼 검기 튕겨내기 · 궁수 마법 화살 되받아치기)",
		"color": Color("ff6a4a"),
		"icon": "res://assets/ui/relic_shield.svg",
	},
	"black_heart": {
		"name": "검은 심장",
		"type": "passive",
		"desc": "패링 판정 시간이 절반으로 줄어드는 대신, 강화 평타와 회전베기의 대미지가 10씩 늘어납니다.",
		"color": Color("b04dff"),
		"icon": "res://assets/ui/relic_black_heart.svg",
	},
	"crystal": {
		"name": "수정 파편",
		"type": "passive",
		"desc": "공격(일반·강공격)을 한 번 막아 주는 방어막을 두릅니다. 방어막이 깨지고 10초가 지나면 다시 생깁니다.",
		"color": Color("8affe0"),
		"icon": "res://assets/ui/relic_crystal.svg",
	},
}


static func color_of(id: String) -> Color:
	return LIST[id]["color"]


static func name_of(id: String) -> String:
	return LIST[id]["name"]


static func type_of(id: String) -> String:
	return LIST[id]["type"]


static func icon(id: String) -> Texture2D:
	return load(LIST[id]["icon"])


## equipped 배열에 type 유물이 몇 개 끼워져 있는지
static func count_type(equipped: Array, type: String) -> int:
	var n := 0
	for id in equipped:
		if id != "" and type_of(id) == type:
			n += 1
	return n
