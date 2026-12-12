class_name Relics
extends RefCounted
## 유물 3종. 상자에서 얻어 인벤토리에 보관하고, 검의 장착 칸에 끼워야 효과가 납니다.

const ORDER := ["bell", "black_heart", "hourglass"]

static var LIST: Dictionary = {
	"bell": {
		"name": "종",
		"desc": "패링에 성공하면 주변에 광역 충격파를 일으켜 적에게 피해를 주고 밀쳐냅니다.",
		"color": Color("ffc93c"),
		"icon": "res://assets/ui/relic_bell.svg",
	},
	"black_heart": {
		"name": "검은 심장",
		"desc": "패링 시전 시간이 대폭 줄어들고, 패링 뒤 강화 평타의 피해가 대폭 늘어납니다.",
		"color": Color("b04dff"),
		"icon": "res://assets/ui/relic_black_heart.svg",
	},
	"hourglass": {
		"name": "모래시계",
		"desc": "패링을 5번 성공할 때마다 주변 적들이 5초 동안 경직됩니다.",
		"color": Color("4fd8ff"),
		"icon": "res://assets/ui/relic_hourglass.svg",
	},
}


static func color_of(id: String) -> Color:
	return LIST[id]["color"]


static func name_of(id: String) -> String:
	return LIST[id]["name"]


static func icon(id: String) -> Texture2D:
	return load(LIST[id]["icon"])
