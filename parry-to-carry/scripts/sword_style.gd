class_name SwordStyle
extends RefCounted
## 검 계열(기획서 「계열과 각인」). 게임을 시작할 때 하나를 고릅니다.
## 지금은 시작 화면의 계열 카드에만 쓰입니다. ready = false인 계열은 아직 구현 전이라 고를 수 없습니다.
## 계열 기능을 구현하는 라운드에서 ready를 true로 바꾸고 "basic"(기본 검)을 뺍니다.

const ORDER := ["basic", "echo", "blood", "clock", "flow"]

const LIST := {
	"basic": {
		"name": "기본 검",
		"glyph": "검",
		"color": Color("ffb04a"),
		"role": "패링 · 차징 패링 · 회피의 기본기",
		"tags": ["패링하면 강화 평타", "차징 패링하면 회전베기"],
		"ready": true,
	},
	"echo": {
		"name": "메아리",
		"glyph": "메",
		"color": Color("6ad1ff"),
		"role": "빠른 잡몹 처리, 넓은 히트박스",
		"tags": ["관통 검기", "충격파", "공명파"],
		"ready": false,
	},
	"blood": {
		"name": "혈인",
		"glyph": "혈",
		"color": Color("ff5a7a"),
		"role": "한 번에 강한 대미지, 보스에 강함",
		"tags": ["혈흔 쌓기", "회전베기로 터뜨리기", "혈폭"],
		"ready": false,
	},
	"clock": {
		"name": "태엽",
		"glyph": "태",
		"color": Color("ffd84a"),
		"role": "안전하고 신중한 플레이, 조건부 빠른 평타",
		"tags": ["E 시간 정지", "회피 뒤 빠른 3연타", "역행"],
		"ready": false,
	},
	"flow": {
		"name": "유수검",
		"glyph": "유",
		"color": Color("5ee0b0"),
		"role": "회피와 유수공격을 끊김 없이 잇는 플레이",
		"tags": ["회피패링", "[유수] 상태", "수룡"],
		"ready": false,
	},
}


static func name_of(id: String) -> String:
	return LIST[id]["name"] if LIST.has(id) else ""


static func color_of(id: String) -> Color:
	return LIST[id]["color"] if LIST.has(id) else Color.WHITE


static func is_ready(id: String) -> bool:
	return LIST.has(id) and bool(LIST[id]["ready"])
