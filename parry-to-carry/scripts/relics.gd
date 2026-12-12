class_name Relics
extends RefCounted
## 유물 목록. 스테이지를 클리어할 때마다 하나씩 프라이팬에 영구 장착됩니다.

static var LIST: Dictionary = {
	"jelly": {"name": "말랑 젤리", "desc": "패링 판정 시간 +35%", "color": Color("ff7eb6")},
	"heart": {"name": "별사탕 심장", "desc": "유물 안정도 최대치 +1", "color": Color("ff5a5a")},
	"echo": {"name": "메아리 소라", "desc": "되받아친 탄이 다른 적에게 한 번 더 튕김", "color": Color("5ad1ff")},
	"teacup": {"name": "꿀단지 찻잔", "desc": "완벽 패링 때 안정도 1 회복", "color": Color("ffb43c")},
	"acorn": {"name": "번개 도토리", "desc": "패링 성공 때 주변 적을 잠깐 기절", "color": Color("ffe14a")},
	"shoes": {"name": "다람쥐 운동화", "desc": "이동 속도 +18%, 대시 대기시간 -35%", "color": Color("7be07b")},
	"lid": {"name": "거인 냄비뚜껑", "desc": "패링 범위 +25%, 프라이팬이 커짐", "color": Color("b48cff")},
	"hourglass": {"name": "느긋 모래시계", "desc": "적 탄속 -12%, 완벽 패링 슬로모션 연장", "color": Color("4fe0c0")},
}


static func color_of(id: String) -> Color:
	return LIST[id]["color"]


## 아직 없는 유물 위주로 3개를 뽑습니다. 모자라면 가진 유물(중첩)도 섞습니다.
static func pick3(owned: Array) -> Array:
	var fresh: Array = []
	var dup: Array = []
	for id in LIST.keys():
		if owned.has(id):
			dup.append(id)
		else:
			fresh.append(id)
	fresh.shuffle()
	dup.shuffle()
	var out: Array = fresh.slice(0, 3)
	while out.size() < 3 and not dup.is_empty():
		out.append(dup.pop_back())
	return out
