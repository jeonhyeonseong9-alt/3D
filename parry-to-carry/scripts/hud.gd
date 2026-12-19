class_name Hud
extends CanvasLayer
## 화면 UI(만화풍): 체력 하트, 회피·패링 막대, 층 표시, 미니맵, 장착 유물, 보스 체력,
## 패링 스티커('패링!' 별 터짐)와 연속 패링 카운터, 안내 문구(도장처럼 튀어나옴),
## 시작 화면(TitleScreen) · 일시정지(PauseMenu) · 설정(SettingsPanel) · 인벤토리 · 유물 카드 · 쓰러짐 화면.

const INK := Color("2a2138")
const GOLD := Color("ffd84a")
const F_DISP: Font = preload("res://assets/fonts/BlackHanSans-Regular.ttf")
const F_BODY: Font = preload("res://assets/fonts/Pretendard-SemiBold.otf")
const F_BOLD: Font = preload("res://assets/fonts/Pretendard-ExtraBold.otf")
const HEART_FULL: Texture2D = preload("res://assets/ui/heart_full.svg")
const HEART_EMPTY: Texture2D = preload("res://assets/ui/heart_empty.svg")
const HEART_GHOST := preload("res://shaders/heart_ghost.gdshader")
const LOCK: Texture2D = preload("res://assets/ui/lock.svg")

## 조작법(조작법 카드 · 일시정지 메뉴가 같이 씀)
const CONTROLS := [
	["WASD", "이동"],
	["마우스", "카메라 돌리기"],
	["좌클릭", "평타"],
	["우클릭", "패링 (짧게 눌렀다 떼기)"],
	["우클릭 길게", "차징 패링 (모았다가 닿기 직전에 떼기)"],
	["Space / Shift", "회피 (무적 구르기)"],
	["E", "회중시계 발동"],
	["I / Tab", "인벤토리"],
	["Esc", "일시정지 · 설정"],
	["H", "조작법 카드 보기"],
]
## 연속 패링: 이 시간 안에 다음 패링을 하면 이어짐(실제 시간, 밀리초)
const COMBO_MS := 4000
const COMBO_WORDS := {3: "좋아!", 5: "멋져!", 8: "굉장해!", 12: "전설!"}

var root: Control
var hud_root: Control
var hearts: Array[TextureRect] = []
## 방금 잃은 하트(하얀 하트가 잠깐 남았다가 천천히 줄어듦, 다크소울식)
var _heart_ghosts: Array[ShaderMaterial] = []
var _heart_trail := HpTrail.new(Player.MAX_HP)
var _last_hp := -1
var stam_fills: Array[Panel] = []
var parry_fill: Panel
var parry_lbl: Label
var floor_pill: PanelContainer
var floor_lbl: Label
var left_lbl: Label
var relic_row: HBoxContainer
var banner_box: VBoxContainer
var banner_wrap: Control
var banner_burst: UiKit.Burst
var banner_main: Label
var banner_sub_box: PanelContainer
var banner_sub: Label
var hurt_rect: ColorRect
var edge_rect: TextureRect
var slow_rect: TextureRect
var parry_rect: ColorRect
var _edge_tw: Tween
var fade_rect: ColorRect
var title_layer: TitleScreen
var over_layer: Control
var inventory: Inventory
var settings: SettingsPanel   # 혼자 뜨는 설정 창(시작 화면 · 쓰러짐 화면)
var pause: PauseMenu          # 게임 중 Esc
var picker: RelicPick     # 유물 카드 고르기(상자)
var _btw: Tween
## 연속 패링 카운터(오른쪽 가운데)
var combo := 0
var _combo_ms := 0
var combo_box: Control
var combo_burst: UiKit.Burst
var combo_num: Label
var combo_word: Label
## 보스 체력 막대(위 가운데)
var boss_box: VBoxContainer
var boss_name: Label
var boss_fill: Panel
var boss_trail: Panel      # 방금 잃은 체력(흰 줄)
var _boss_trail := HpTrail.new()
var boss_sub: Label
var boss_hp_lbl: Label
## 조작법 카드(평소엔 숨김: 출발 층에서 잠깐, H 키로 다시 보기)
var help_panel: Control
var _help_tw: Tween
var _relic_badges := {}   # 칸 번호 → 배지 Label(회중시계 3/5 · E)
var minimap: Minimap
## 최종 공격 연타 게이지(아래 가운데)
var fin_box: VBoxContainer
var fin_fill: Panel
var fin_time: Panel
var fin_lbl: Label
var _t := 0.0
## 출발 준비(시작 화면): 검 계열 + 연습 설정(시작 층 · 시작 유물)
const MAX_START_FLOOR := 18   # 3-6까지
var title_floor := 1
var title_relics: Array[String] = []
var title_style := "basic"


static func sb(bg: Color, r: int = 16, bw: int = 0, bc: Color = INK, drop: int = 0, pad: int = 0) -> StyleBoxFlat:
	var s := StyleBoxFlat.new()
	s.bg_color = bg
	s.set_corner_radius_all(r)
	if bw > 0:
		s.set_border_width_all(bw)
		s.border_color = bc
	if drop > 0:
		s.border_width_bottom = bw + drop
	if pad > 0:
		s.set_content_margin_all(pad)
	s.anti_aliasing = true
	return s


static func lbl(text: String, font: Font, size: int, color: Color, outline: int = 0) -> Label:
	var l := Label.new()
	l.text = text
	l.add_theme_font_override("font", font)
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", color)
	if outline > 0:
		l.add_theme_constant_override("outline_size", outline)
		l.add_theme_color_override("font_outline_color", INK)
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	return l


static func ignore_all(n: Node) -> void:
	if n is Control and not (n is BaseButton):
		(n as Control).mouse_filter = Control.MOUSE_FILTER_IGNORE
	for c in n.get_children():
		ignore_all(c)


static func big_button(text: String, color: Color, w: int = 280) -> Button:
	var b := Button.new()
	b.text = text
	b.custom_minimum_size = Vector2(w, 74)
	b.focus_mode = Control.FOCUS_NONE
	b.add_theme_font_override("font", F_DISP)
	b.add_theme_font_size_override("font_size", 34)
	for k in ["font_color", "font_hover_color", "font_pressed_color"]:
		b.add_theme_color_override(k, Color.WHITE)
	b.add_theme_constant_override("outline_size", 12)
	b.add_theme_color_override("font_outline_color", INK)
	b.add_theme_stylebox_override("normal", sb(color, 24, 4, INK, 8))
	b.add_theme_stylebox_override("hover", sb(color.lightened(0.15), 24, 4, INK, 8))
	b.add_theme_stylebox_override("pressed", sb(color.darkened(0.08), 24, 4, INK, 3))
	return b


## 빛 색깔 규칙(빨강 패링 · 노랑 회피 · 파랑 차징 유지)
static func color_legend(size: int = 15) -> HBoxContainer:
	var legend := HBoxContainer.new()
	legend.add_theme_constant_override("separation", 14)
	legend.add_child(lbl("● 빨간 빛 = 패링", F_BOLD, size, Enemy.RED.lightened(0.25), 4))
	legend.add_child(lbl("● 노란 빛 = 회피", F_BOLD, size, Enemy.YELLOW, 4))
	legend.add_child(lbl("● 파란 빛 = 차징 패링 유지", F_BOLD, size, Enemy.BLUE.lightened(0.25), 4))
	return legend


func _ready() -> void:
	layer = 10
	process_mode = Node.PROCESS_MODE_ALWAYS
	SettingsPanel.load_game_settings()
	root = Control.new()
	root.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(root)
	hurt_rect = ColorRect.new()
	hurt_rect.set_anchors_preset(Control.PRESET_FULL_RECT)
	hurt_rect.color = Color(1.0, 0.15, 0.25, 0.0)
	root.add_child(hurt_rect)
	edge_rect = TextureRect.new()
	edge_rect.set_anchors_preset(Control.PRESET_FULL_RECT)
	edge_rect.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	edge_rect.stretch_mode = TextureRect.STRETCH_SCALE
	var gt := GradientTexture2D.new()
	gt.fill = GradientTexture2D.FILL_RADIAL
	gt.fill_from = Vector2(0.5, 0.5)
	gt.fill_to = Vector2(1.0, 0.5)
	gt.width = 256
	gt.height = 256
	var gr := Gradient.new()
	gr.offsets = PackedFloat32Array([0.0, 0.72, 1.0])
	gr.colors = PackedColorArray([Color(1, 1, 1, 0), Color(1, 1, 1, 0), Color(1, 1, 1, 1)])
	gt.gradient = gr
	edge_rect.texture = gt
	edge_rect.modulate = Color(1, 1, 1, 0)
	root.add_child(edge_rect)
	slow_rect = TextureRect.new()
	slow_rect.set_anchors_preset(Control.PRESET_FULL_RECT)
	slow_rect.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	slow_rect.stretch_mode = TextureRect.STRETCH_SCALE
	var st := GradientTexture2D.new()
	st.fill = GradientTexture2D.FILL_RADIAL
	st.fill_from = Vector2(0.5, 0.5)
	st.fill_to = Vector2(1.0, 0.5)
	var sg := Gradient.new()
	sg.offsets = PackedFloat32Array([0.0, 0.5, 0.85, 1.0])
	sg.colors = PackedColorArray([Color(0, 0, 0, 0), Color(0.05, 0.03, 0.0, 0.0), Color(0.18, 0.1, 0.0, 0.55), Color(0.02, 0.01, 0.0, 0.9)])
	st.gradient = sg
	slow_rect.texture = st
	slow_rect.modulate.a = 0.0
	root.add_child(slow_rect)
	parry_rect = ColorRect.new()
	parry_rect.set_anchors_preset(Control.PRESET_FULL_RECT)
	parry_rect.color = Color(1.0, 0.97, 0.88, 0.0)
	root.add_child(parry_rect)
	hud_root = Control.new()
	hud_root.set_anchors_preset(Control.PRESET_FULL_RECT)
	root.add_child(hud_root)

	# 좌상단: 체력 하트 + 회피·패링 막대(잉크 테두리 판)
	var tl := VBoxContainer.new()
	tl.position = Vector2(22, 16)
	tl.add_theme_constant_override("separation", 8)
	hud_root.add_child(tl)
	var hr := HBoxContainer.new()
	hr.add_theme_constant_override("separation", 4)
	tl.add_child(hr)
	for i in Player.MAX_HP:
		var h := TextureRect.new()
		h.texture = HEART_FULL
		h.custom_minimum_size = Vector2(42, 42)
		h.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		h.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		h.pivot_offset = Vector2(21, 21)
		hr.add_child(h)
		hearts.append(h)
		var gh := TextureRect.new()
		gh.texture = HEART_FULL
		gh.set_anchors_preset(Control.PRESET_FULL_RECT)
		gh.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		gh.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		gh.mouse_filter = Control.MOUSE_FILTER_IGNORE
		var gm := ShaderMaterial.new()
		gm.shader = HEART_GHOST
		gh.material = gm
		h.add_child(gh)
		_heart_ghosts.append(gm)
	var sp := PanelContainer.new()
	sp.add_theme_stylebox_override("panel", sb(Color(0.12, 0.09, 0.18, 0.86), 14, 3, INK, 4, 8))
	tl.add_child(sp)
	var rows := VBoxContainer.new()
	rows.add_theme_constant_override("separation", 6)
	sp.add_child(rows)
	var sr := HBoxContainer.new()
	sr.add_theme_constant_override("separation", 8)
	rows.add_child(sr)
	var sl := lbl("회피", F_DISP, 17, Color("7be0ff"), 6)
	sl.custom_minimum_size.x = 40
	sr.add_child(sl)
	for i in 2:
		var bg := Panel.new()
		bg.custom_minimum_size = Vector2(52, 16)
		bg.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		bg.add_theme_stylebox_override("panel", sb(Color("1a1426"), 8, 3, INK))
		sr.add_child(bg)
		var f := Panel.new()
		f.position = Vector2(3, 3)
		f.size = Vector2(46, 10)
		f.add_theme_stylebox_override("panel", sb(Color("7be0ff"), 5))
		bg.add_child(f)
		stam_fills.append(f)
	# 패링 준비 막대(회피 아래): 차면 패링 가능. 판정 중·선입력·차징은 막대 색으로.
	var pr := HBoxContainer.new()
	pr.add_theme_constant_override("separation", 8)
	rows.add_child(pr)
	var pl := lbl("패링", F_DISP, 17, Player.EMP_COL, 6)
	pl.custom_minimum_size.x = 40
	pr.add_child(pl)
	var pbg := Panel.new()
	pbg.custom_minimum_size = Vector2(112, 16)
	pbg.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	pbg.add_theme_stylebox_override("panel", sb(Color("1a1426"), 8, 3, INK))
	pr.add_child(pbg)
	parry_fill = Panel.new()
	parry_fill.position = Vector2(3, 3)
	parry_fill.size = Vector2(106, 10)
	parry_fill.add_theme_stylebox_override("panel", sb(Player.EMP_COL, 5))
	pbg.add_child(parry_fill)
	# 강화 평타/회전베기가 준비되면 막대 옆에 작은 딱지
	parry_lbl = lbl("", F_DISP, 15, Player.EMP_COL, 6)
	parry_lbl.custom_minimum_size.x = 52
	parry_lbl.pivot_offset = Vector2(20, 10)
	pr.add_child(parry_lbl)

	# 위 가운데: 층 이름 딱지 + (거의 다 잡았을 때) 남은 적
	var tc := VBoxContainer.new()
	tc.anchor_left = 0.5
	tc.anchor_right = 0.5
	tc.offset_top = 12
	tc.grow_horizontal = Control.GROW_DIRECTION_BOTH
	tc.alignment = BoxContainer.ALIGNMENT_CENTER
	tc.add_theme_constant_override("separation", 4)
	hud_root.add_child(tc)
	var fc := CenterContainer.new()
	tc.add_child(fc)
	floor_pill = PanelContainer.new()
	floor_pill.add_theme_stylebox_override("panel", sb(Color("3a2c58"), 18, 3, INK, 5, 0))
	fc.add_child(floor_pill)
	var fm := MarginContainer.new()
	fm.add_theme_constant_override("margin_left", 20)
	fm.add_theme_constant_override("margin_right", 20)
	floor_pill.add_child(fm)
	floor_lbl = lbl("1-1", F_DISP, 32, Color.WHITE, 10)
	floor_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	fm.add_child(floor_lbl)
	left_lbl = lbl("", F_BOLD, 18, Color("ffb3c7"), 7)
	left_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	tc.add_child(left_lbl)

	# 위 가운데(층 아래): 보스 체력
	boss_box = VBoxContainer.new()
	boss_box.anchor_left = 0.5
	boss_box.anchor_right = 0.5
	boss_box.offset_top = 86
	boss_box.grow_horizontal = Control.GROW_DIRECTION_BOTH
	boss_box.add_theme_constant_override("separation", 4)
	boss_box.visible = false
	hud_root.add_child(boss_box)
	boss_name = lbl("", F_DISP, 26, Color("e6d2ff"), 10)
	boss_name.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	boss_box.add_child(boss_name)
	var bbg := Panel.new()
	bbg.custom_minimum_size = Vector2(560, 24)
	bbg.add_theme_stylebox_override("panel", sb(Color("1a1426"), 12, 4, INK, 3))
	boss_box.add_child(bbg)
	boss_trail = Panel.new()
	boss_trail.position = Vector2(4, 4)
	boss_trail.size = Vector2(552, 14)
	boss_trail.add_theme_stylebox_override("panel", sb(Color("fbf6ff"), 7))
	bbg.add_child(boss_trail)
	boss_fill = Panel.new()
	boss_fill.position = Vector2(4, 4)
	boss_fill.size = Vector2(552, 14)
	boss_fill.add_theme_stylebox_override("panel", sb(Color("b06cff"), 7))
	bbg.add_child(boss_fill)
	boss_hp_lbl = lbl("", F_BOLD, 15, Color.WHITE, 6)
	boss_hp_lbl.size = Vector2(560, 22)
	boss_hp_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	boss_hp_lbl.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	bbg.add_child(boss_hp_lbl)
	boss_sub = lbl("", F_BOLD, 18, Color("ffd84a"), 7)
	boss_sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	boss_box.add_child(boss_sub)

	# 아래 가운데: 최종 공격 연타 게이지
	fin_box = VBoxContainer.new()
	fin_box.anchor_left = 0.5
	fin_box.anchor_right = 0.5
	fin_box.anchor_top = 1.0
	fin_box.anchor_bottom = 1.0
	fin_box.offset_top = -250
	fin_box.grow_horizontal = Control.GROW_DIRECTION_BOTH
	fin_box.add_theme_constant_override("separation", 6)
	fin_box.visible = false
	hud_root.add_child(fin_box)
	fin_lbl = lbl("연타!  좌클릭", F_DISP, 46, Player.EMP_COL, 14)
	fin_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	fin_box.add_child(fin_lbl)
	var fbg := Panel.new()
	fbg.custom_minimum_size = Vector2(460, 30)
	fbg.add_theme_stylebox_override("panel", sb(Color("1a1426"), 15, 4, INK, 3))
	fin_box.add_child(fbg)
	fin_fill = Panel.new()
	fin_fill.position = Vector2(4, 4)
	fin_fill.size = Vector2(0, 22)
	fin_fill.add_theme_stylebox_override("panel", sb(Player.EMP_COL, 11))
	fbg.add_child(fin_fill)
	var tbg := Panel.new()
	tbg.custom_minimum_size = Vector2(460, 8)
	tbg.add_theme_stylebox_override("panel", sb(Color("2a2138"), 4))
	fin_box.add_child(tbg)
	fin_time = Panel.new()
	fin_time.size = Vector2(460, 8)
	fin_time.add_theme_stylebox_override("panel", sb(Color("ff8a8a"), 4))
	tbg.add_child(fin_time)

	# 좌하단: 검에 장착한 유물
	var bl := VBoxContainer.new()
	bl.anchor_top = 1.0
	bl.anchor_bottom = 1.0
	bl.offset_left = 24
	bl.offset_top = -22
	bl.offset_bottom = -22
	bl.grow_vertical = Control.GROW_DIRECTION_BEGIN
	bl.add_theme_constant_override("separation", 6)
	hud_root.add_child(bl)
	relic_row = HBoxContainer.new()
	relic_row.add_theme_constant_override("separation", 8)
	bl.add_child(relic_row)

	# 오른쪽 가운데: 연속 패링 카운터
	combo_box = Control.new()
	combo_box.anchor_left = 1.0
	combo_box.anchor_right = 1.0
	combo_box.anchor_top = 0.40
	combo_box.anchor_bottom = 0.40
	combo_box.offset_left = -230
	combo_box.offset_right = -30
	combo_box.offset_top = -70
	combo_box.offset_bottom = 70
	combo_box.pivot_offset = Vector2(100, 70)
	combo_box.modulate.a = 0.0
	hud_root.add_child(combo_box)
	combo_burst = UiKit.Burst.new()
	combo_burst.size = Vector2(200, 140)
	combo_burst.fill = GOLD
	combo_burst.spikes = 13
	combo_box.add_child(combo_burst)
	var cv := VBoxContainer.new()
	cv.size = Vector2(200, 140)
	cv.alignment = BoxContainer.ALIGNMENT_CENTER
	cv.add_theme_constant_override("separation", -8)
	combo_box.add_child(cv)
	var ct := lbl("연속 패링", F_DISP, 20, Color.WHITE, 8)
	ct.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	cv.add_child(ct)
	combo_num = lbl("×2", F_DISP, 58, Color.WHITE, 16)
	combo_num.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	cv.add_child(combo_num)
	combo_word = lbl("", F_DISP, 26, GOLD, 10)
	combo_word.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	combo_word.position = Vector2(40, 128)
	combo_word.size = Vector2(120, 34)
	combo_word.pivot_offset = Vector2(60, 17)
	combo_box.add_child(combo_word)

	# 우하단: 조작법 카드
	var hp := PanelContainer.new()
	hp.add_theme_stylebox_override("panel", sb(Color(0.12, 0.09, 0.18, 0.9), 16, 3, INK, 5, 12))
	hp.anchor_left = 1.0
	hp.anchor_right = 1.0
	hp.anchor_top = 1.0
	hp.anchor_bottom = 1.0
	for o in ["offset_left", "offset_right", "offset_top", "offset_bottom"]:
		hp.set(o, -22)
	hp.grow_horizontal = Control.GROW_DIRECTION_BEGIN
	hp.grow_vertical = Control.GROW_DIRECTION_BEGIN
	hud_root.add_child(hp)
	help_panel = hp
	hp.modulate.a = 0.0
	var hv := VBoxContainer.new()
	hv.add_theme_constant_override("separation", 6)
	hp.add_child(hv)
	hv.add_child(lbl("조작법", F_DISP, 20, GOLD, 6))
	var grid := GridContainer.new()
	grid.columns = 4
	grid.add_theme_constant_override("h_separation", 8)
	grid.add_theme_constant_override("v_separation", 4)
	hv.add_child(grid)
	for row in CONTROLS:
		if row[0] == "H" or row[0] == "마우스":
			continue
		var k := PanelContainer.new()
		k.add_theme_stylebox_override("panel", sb(UiKit.CREAM, 7, 2, INK, 2, 2))
		var kl := lbl(row[0], F_BOLD, 13, INK)
		kl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		k.add_child(kl)
		grid.add_child(k)
		grid.add_child(lbl(row[1], F_BODY, 14, Color.WHITE))
	hv.add_child(color_legend(14))

	# 가운데 안내 문구: 큰 글씨(필요하면 별 터짐 배경) + 아래 리본
	banner_box = VBoxContainer.new()
	banner_box.anchor_left = 0.5
	banner_box.anchor_right = 0.5
	banner_box.anchor_top = 0.24
	banner_box.anchor_bottom = 0.24
	banner_box.grow_horizontal = Control.GROW_DIRECTION_BOTH
	banner_box.grow_vertical = Control.GROW_DIRECTION_BOTH
	banner_box.alignment = BoxContainer.ALIGNMENT_CENTER
	banner_box.add_theme_constant_override("separation", 6)
	banner_box.modulate.a = 0.0
	hud_root.add_child(banner_box)
	var bwc := CenterContainer.new()
	banner_box.add_child(bwc)
	banner_wrap = Control.new()
	bwc.add_child(banner_wrap)
	banner_burst = UiKit.Burst.new()
	banner_burst.spikes = 14
	banner_burst.inner = 0.7
	banner_wrap.add_child(banner_burst)
	banner_main = lbl("", F_DISP, 62, Color.WHITE, 18)
	banner_main.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	banner_main.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	banner_main.add_theme_color_override("font_shadow_color", INK)
	banner_main.add_theme_constant_override("shadow_offset_y", 6)
	banner_main.add_theme_constant_override("shadow_outline_size", 18)
	banner_wrap.add_child(banner_main)
	var bsc := CenterContainer.new()
	banner_box.add_child(bsc)
	banner_sub_box = PanelContainer.new()
	banner_sub_box.add_theme_stylebox_override("panel", sb(Color("b04dff"), 10, 3, INK, 4, 0))
	bsc.add_child(banner_sub_box)
	var bsm := MarginContainer.new()
	bsm.add_theme_constant_override("margin_left", 16)
	bsm.add_theme_constant_override("margin_right", 16)
	bsm.add_theme_constant_override("margin_top", 2)
	bsm.add_theme_constant_override("margin_bottom", 2)
	banner_sub_box.add_child(bsm)
	banner_sub = lbl("", F_BOLD, 21, Color.WHITE, 7)
	banner_sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	bsm.add_child(banner_sub)

	# 우상단: 미니맵(층 모양 + 적 빨간 점)
	minimap = Minimap.new()
	hud_root.add_child(minimap)

	fade_rect = ColorRect.new()
	fade_rect.set_anchors_preset(Control.PRESET_FULL_RECT)
	fade_rect.color = Color(0.03, 0.02, 0.05, 0.0)
	root.add_child(fade_rect)
	ignore_all(root)
	set_relics(["", "", "", ""], 1)


func _process(delta: float) -> void:
	_t += delta
	# 연속 패링이 끊기면(시간 초과) 카운터가 사라짐
	if combo > 0 and Time.get_ticks_msec() - _combo_ms > COMBO_MS:
		combo_break(false)
	# 강화/회전 딱지는 살짝 통통
	if parry_lbl.text != "":
		parry_lbl.scale = Vector2.ONE * (1.0 + 0.08 * sin(_t * 9.0))


func _input(e: InputEvent) -> void:
	var G := GameMain.I
	if picker:
		return   # 카드를 고르는 동안은 인벤토리·설정을 열지 않음(1·2·3 / 클릭은 카드 창이 받음)
	if e.is_action_pressed("inventory") and not settings and not pause:
		if inventory:
			close_inventory()
		elif G.state == "play" or G.state == "cleared":
			open_inventory()
		get_viewport().set_input_as_handled()
	elif e.is_action_pressed("ui_cancel"):
		if inventory:
			close_inventory()
		elif settings:
			close_settings()
		elif pause:
			if not pause.back():
				close_pause()
		elif G.state == "play" or G.state == "cleared":
			open_pause()
		elif G.state == "title":
			if not (title_layer and title_layer.back()):
				open_settings()
		elif G.state == "dead":
			open_settings()
		get_viewport().set_input_as_handled()


func _pause_for_overlay() -> void:
	GameMain.I._reset_time()
	get_tree().paused = true
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE


func _resume_from_overlay() -> void:
	get_tree().paused = false
	var G := GameMain.I
	if not G.test_mode and (G.state == "play" or G.state == "cleared"):
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


func open_inventory() -> void:
	if inventory or settings or picker or pause:
		return
	_pause_for_overlay()
	inventory = Inventory.new()
	root.add_child(inventory)
	Sfx.play("click")


func close_inventory() -> void:
	if not inventory:
		return
	inventory.queue_free()
	inventory = null
	_resume_from_overlay()
	Sfx.play("click")


## 상자: 유물 카드 3장 중 하나 고르기(고르는 동안 게임은 멈춤). 고르면 cb(카드)를 부름.
func open_pick(cards: Array, cb: Callable) -> void:
	if picker:
		return
	if inventory:
		close_inventory()
	if settings:
		close_settings()
	if pause:
		close_pause(false)
	_pause_for_overlay()
	# 떠 있던 안내 문구(방 정리! 등)가 카드 뒤에 멈춰 보이지 않게 지움
	if _btw:
		_btw.kill()
	banner_box.modulate.a = 0.0
	picker = RelicPick.new()
	picker.cards = cards
	picker.on_pick = func(c: Dictionary):
		close_pick()
		cb.call(c)
	root.add_child(picker)


func close_pick() -> void:
	if not picker:
		return
	picker.queue_free()
	picker = null
	_resume_from_overlay()


## 설정 창(혼자 뜸): 시작 화면 · 쓰러짐 화면에서 Esc 또는 '설정' 버튼
func open_settings() -> void:
	if settings or inventory or picker or pause:
		return
	_pause_for_overlay()
	settings = SettingsPanel.new()
	root.add_child(settings)
	Sfx.play("click")


func close_settings() -> void:
	if not settings:
		return
	settings.queue_free()
	settings = null
	_resume_from_overlay()
	Sfx.play("click")


## 일시정지 메뉴(게임 중 Esc)
func open_pause() -> void:
	if pause or settings or inventory or picker:
		return
	_pause_for_overlay()
	if _help_tw:
		_help_tw.kill()
	help_panel.modulate.a = 0.0   # 일시정지 메뉴에 조작법 탭이 있으니 뒤의 카드는 숨김
	pause = PauseMenu.new()
	root.add_child(pause)
	Sfx.play("swoosh", 1.5, -6.0)


func close_pause(resume: bool = true) -> void:
	if not pause:
		return
	pause.queue_free()
	pause = null
	if resume:
		_resume_from_overlay()
		Sfx.play("click")
	else:
		get_tree().paused = false


func update_live(G: GameMain) -> void:
	var p := G.player
	for i in hearts.size():
		hearts[i].texture = HEART_FULL if i < p.hp else HEART_EMPTY
	_hearts_changed(p.hp)
	var ht := _heart_trail.step(float(clampi(p.hp, 0, hearts.size())), get_process_delta_time())
	for i in _heart_ghosts.size():
		_heart_ghosts[i].set_shader_parameter("level", clampf(ht - i, 0.0, 1.0) if i >= p.hp else 0.0)
	for i in 2:
		var f := clampf(p.stamina - i, 0.0, 1.0)
		stam_fills[i].size.x = 46.0 * f
		var st := stam_fills[i].get_theme_stylebox("panel") as StyleBoxFlat
		st.bg_color = Color("7be0ff") if f >= 1.0 else Color("4a7a90")
	_update_parry(p)
	floor_lbl.text = GameMain.floor_name(G.floor_n) + ("  보스" if G.is_boss_floor() else "")
	var pst := floor_pill.get_theme_stylebox("panel") as StyleBoxFlat
	pst.bg_color = Color("8a2446") if G.is_boss_floor() else Color("3a2c58")
	var left := 0
	for e in G.enemies:
		if is_instance_valid(e) and not e.dead:
			left += 1
	# 남은 적 수는 거의 다 잡았을 때만(마지막 적을 찾을 때 도움)
	left_lbl.text = ("남은 적 %d" % left) if left > 0 and left <= 2 and G.boss == null else ""
	_update_badges(G)
	_update_boss(G)


## 하트가 줄면 그 하트가 부르르 떨고, 늘면 통 튀어나옴
func _hearts_changed(hp: int) -> void:
	if _last_hp < 0:
		_last_hp = hp
		return
	if hp == _last_hp:
		return
	var lo := mini(hp, _last_hp)
	var hi := maxi(hp, _last_hp)
	for i in range(lo, mini(hi, hearts.size())):
		var h := hearts[i]
		var tw := h.create_tween()
		tw.set_ignore_time_scale(true)
		if hp < _last_hp:
			tw.tween_property(h, "scale", Vector2.ONE * 1.35, 0.06)
			for k in 4:
				tw.tween_property(h, "rotation_degrees", 14.0 if k % 2 == 0 else -14.0, 0.04)
			tw.tween_property(h, "rotation_degrees", 0.0, 0.05)
			tw.parallel().tween_property(h, "scale", Vector2.ONE, 0.12)
		else:
			h.scale = Vector2.ONE * 0.3
			tw.tween_property(h, "scale", Vector2.ONE, 0.3).set_trans(Tween.TRANS_ELASTIC).set_ease(Tween.EASE_OUT)
	_last_hp = hp


func set_relics(equipped: Array, slots_open: int) -> void:
	for c in relic_row.get_children():
		c.queue_free()
	_relic_badges.clear()
	for i in 4:
		var id: String = equipped[i] if i < equipped.size() else ""
		if i >= slots_open and i > slots_open:
			continue   # 아직 먼 칸은 숨김(다음에 열릴 칸 하나만 자물쇠로)
		var box := Panel.new()
		box.custom_minimum_size = Vector2(52, 52)
		var col := Relics.color_of(id) if id != "" else Color("6a5f82")
		box.add_theme_stylebox_override("panel", sb(Color(0.12, 0.09, 0.18, 0.88), 14, 3, col if id != "" else INK, 3))
		relic_row.add_child(box)
		var tr := TextureRect.new()
		tr.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		tr.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		tr.position = Vector2(8, 8)
		tr.size = Vector2(36, 36)
		if id != "":
			tr.texture = Relics.icon(id)
		elif i >= slots_open:
			tr.texture = LOCK
			tr.modulate.a = 0.6
		box.add_child(tr)
		if id != "":
			# 종류 표시: 아래 작은 띠(주황 = 발동, 하늘 = 지속)
			var bar := Panel.new()
			bar.position = Vector2(14, 44)
			bar.size = Vector2(24, 5)
			bar.add_theme_stylebox_override("panel", sb(Relics.TYPE_COL[Relics.type_of(id)], 3))
			box.add_child(bar)
			if id == "pocket_watch" or id == "crystal":
				var bd := lbl("", F_BOLD, 15, Color.WHITE, 6)
				bd.position = Vector2(28, -10)
				box.add_child(bd)
				_relic_badges[id] = [bd, tr]
	ignore_all(relic_row)


## 유물 칸 배지: 회중시계 충전(3/5 → E), 수정 파편 방어막 재생 중이면 흐리게 + 남은 초
func _update_badges(G: GameMain) -> void:
	if _relic_badges.has("pocket_watch"):
		var bd: Label = _relic_badges["pocket_watch"][0]
		var ready := G.watch_count >= Relics.WATCH_NEED
		bd.text = "E" if ready else "%d/%d" % [G.watch_count, Relics.WATCH_NEED]
		bd.add_theme_color_override("font_color", Relics.color_of("pocket_watch") if ready else Color.WHITE)
		bd.scale = Vector2.ONE * (1.0 + (0.12 * sin(_t * 10.0) if ready else 0.0))
	if _relic_badges.has("crystal"):
		var bd: Label = _relic_badges["crystal"][0]
		var tr: TextureRect = _relic_badges["crystal"][1]
		var up := G.player.shield_up
		bd.text = "" if up else "%d" % ceili(G.player.shield_t)
		tr.modulate.a = 1.0 if up else 0.35


## 조작법 카드: secs초 동안 보였다가 사라짐
func show_help(secs: float) -> void:
	if _help_tw:
		_help_tw.kill()
	_help_tw = create_tween()
	_help_tw.set_ignore_time_scale(true)
	_help_tw.tween_property(help_panel, "modulate:a", 1.0, 0.2)
	_help_tw.tween_interval(secs)
	_help_tw.tween_property(help_panel, "modulate:a", 0.0, 0.6)


func toggle_help() -> void:
	if help_panel.modulate.a > 0.5:
		if _help_tw:
			_help_tw.kill()
		help_panel.modulate.a = 0.0
	else:
		show_help(6.0)


## 가운데 안내 문구. burst = true면 색깔 별 터짐 위에 흰 글씨(방 정리 · 보상 · 최후의 일격처럼 신나는 순간).
## 큰 글씨는 도장 찍듯 튀어나오고, 아래 줄(sub)은 보라 리본에 담깁니다.
func banner(main: String, sub: String, color: Color = Color.WHITE, hold: float = 1.8, burst: bool = false) -> void:
	banner_main.text = main
	banner_main.add_theme_color_override("font_color", Color.WHITE if burst else color)
	banner_main.add_theme_font_size_override("font_size", 56 if burst else 62)
	var ms := banner_main.get_minimum_size()
	banner_wrap.custom_minimum_size = ms
	banner_main.size = ms
	banner_main.position = Vector2.ZERO
	banner_burst.visible = burst
	if burst:
		banner_burst.fill = color
		banner_burst.seed_k = randf() * TAU
		banner_burst.size = ms + Vector2(150, 96)
		banner_burst.position = -Vector2(75, 48)
		banner_burst.queue_redraw()
	banner_sub.text = sub
	banner_sub_box.visible = sub != ""
	if _btw:
		_btw.kill()
	banner_box.modulate.a = 1.0
	banner_wrap.pivot_offset = ms * 0.5
	banner_wrap.scale = Vector2.ONE * (1.9 if burst else 1.5)
	banner_wrap.rotation_degrees = -10.0 if burst else -4.0
	banner_sub_box.pivot_offset = banner_sub_box.size * 0.5
	banner_sub_box.scale = Vector2(0.4, 1.0)
	_btw = create_tween()
	_btw.set_ignore_time_scale(true)
	_btw.tween_property(banner_wrap, "scale", Vector2.ONE, 0.24).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	_btw.parallel().tween_property(banner_wrap, "rotation_degrees", -3.0 if burst else 0.0, 0.24).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	_btw.parallel().tween_property(banner_sub_box, "scale", Vector2.ONE, 0.2).set_delay(0.08).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	_btw.tween_interval(hold)
	_btw.tween_property(banner_box, "modulate:a", 0.0, 0.3)
	_btw.parallel().tween_property(banner_wrap, "scale", Vector2.ONE * 0.85, 0.3)


## 패링 스티커: 패링한 자리(화면 위 위치)에 별 터짐 + 글씨가 '쾅' 하고 찍혔다가 위로 사라짐.
## kind: "parry" · "charged" · "heavy" · "finale"
func parry_pop(world_pos: Vector3, kind: String = "parry") -> void:
	var cam := get_viewport().get_camera_3d()
	var vp := get_viewport().get_visible_rect().size
	var at := vp * Vector2(0.5, 0.42)
	if cam and not cam.is_position_behind(world_pos):
		at = cam.unproject_position(world_pos)
	var text := "패링!"
	var fill := GOLD
	var fg := INK
	var sz := Vector2(190, 128)
	var fs := 44
	match kind:
		"charged":
			text = "차징 패링!"
			fill = Player.SPIN_COL
			fg = Color.WHITE
			sz = Vector2(250, 150)
			fs = 42
		"heavy":
			text = "강공격 패링!"
			fill = Color("ff7a3c")
			fg = Color.WHITE
			sz = Vector2(270, 160)
			fs = 42
		"finale":
			text = "피날레 패링!!"
			fill = Color.WHITE
			fg = INK
			sz = Vector2(400, 230)
			fs = 62
			at = vp * Vector2(0.5, 0.36)
	at += Vector2(randf_range(-24, 24), -70)
	at.x = clampf(at.x, sz.x * 0.5 + 10, vp.x - sz.x * 0.5 - 10)
	at.y = clampf(at.y, sz.y * 0.5 + 90, vp.y - sz.y * 0.5 - 10)
	var holder := Control.new()
	holder.mouse_filter = Control.MOUSE_FILTER_IGNORE
	holder.size = sz
	holder.position = at - sz * 0.5
	holder.pivot_offset = sz * 0.5
	hud_root.add_child(holder)
	var b := UiKit.Burst.new()
	b.size = sz
	b.fill = fill
	b.spikes = 12 if kind != "finale" else 18
	holder.add_child(b)
	var l := lbl(text, F_DISP, fs, fg, 0 if fg == INK else 12)
	if fg == INK:
		l.add_theme_constant_override("outline_size", 6)
		l.add_theme_color_override("font_outline_color", Color.WHITE)
	l.size = sz
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	holder.add_child(l)
	holder.rotation_degrees = randf_range(-12.0, 12.0)
	holder.scale = Vector2.ONE * 0.25
	var tw := holder.create_tween()
	tw.set_ignore_time_scale(true)
	tw.tween_property(holder, "scale", Vector2.ONE * 1.18, 0.09).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	tw.tween_property(holder, "scale", Vector2.ONE, 0.08)
	tw.tween_interval(0.28 if kind != "finale" else 0.8)
	tw.tween_property(holder, "position:y", holder.position.y - 46, 0.32).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
	tw.parallel().tween_property(holder, "modulate:a", 0.0, 0.32)
	tw.tween_callback(holder.queue_free)


## 연속 패링 +1 (패링 성공마다). 2번째부터 오른쪽에 '연속 패링 ×N'이 튀어나오고, 3·5·8·12번째엔 칭찬 한마디.
func combo_add() -> void:
	combo += 1
	_combo_ms = Time.get_ticks_msec()
	var G := GameMain.I
	if G and combo > int(G.stats.get("best_chain", 0)):
		G.stats["best_chain"] = combo
	if combo < 2:
		return
	combo_num.text = "×%d" % combo
	var col := GOLD if combo < 4 else (Color("ff9a4a") if combo < 8 else Color("ff5a9a"))
	combo_burst.fill = col
	combo_burst.seed_k = randf() * TAU
	combo_burst.queue_redraw()
	combo_box.modulate.a = 1.0
	combo_box.rotation_degrees = randf_range(-6.0, 4.0)
	combo_box.scale = Vector2.ONE * 1.45
	var tw := combo_box.create_tween()
	tw.set_ignore_time_scale(true)
	tw.tween_property(combo_box, "scale", Vector2.ONE, 0.22).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	if COMBO_WORDS.has(combo):
		combo_word.text = COMBO_WORDS[combo]
		combo_word.modulate.a = 1.0
		combo_word.scale = Vector2.ONE * 2.0
		var wt := combo_word.create_tween()
		wt.set_ignore_time_scale(true)
		wt.tween_property(combo_word, "scale", Vector2.ONE, 0.25).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
		wt.tween_interval(0.9)
		wt.tween_property(combo_word, "modulate:a", 0.0, 0.3)
		Sfx.play("goal", 1.2 + combo * 0.02, -8.0)


## 연속 패링 끊김(맞았거나 시간이 지남). 맞아서 끊기면 카운터가 '쨍그랑' 떨어짐.
func combo_break(hurt: bool = true) -> void:
	if combo <= 0:
		return
	var was := combo
	combo = 0
	if was < 2 or combo_box.modulate.a <= 0.01:
		combo_box.modulate.a = 0.0
		return
	var tw := combo_box.create_tween()
	tw.set_ignore_time_scale(true)
	if hurt:
		combo_num.text = "×%d" % was
		tw.tween_property(combo_box, "rotation_degrees", 24.0, 0.25)
		tw.parallel().tween_property(combo_box, "position:y", combo_box.position.y + 60, 0.25).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
		tw.parallel().tween_property(combo_box, "modulate:a", 0.0, 0.25)
		tw.tween_callback(func(): combo_box.position.y -= 60)
	else:
		tw.tween_property(combo_box, "modulate:a", 0.0, 0.4)
		tw.parallel().tween_property(combo_box, "scale", Vector2.ONE * 0.8, 0.4)


func flash_hurt() -> void:
	hurt_rect.color.a = 0.4
	var tw := create_tween()
	tw.set_ignore_time_scale(true)
	tw.tween_property(hurt_rect, "color:a", 0.0, 0.4)


func fade(to_black: bool) -> void:
	var tw := create_tween()
	tw.set_ignore_time_scale(true)
	tw.tween_property(fade_rect, "color:a", 1.0 if to_black else 0.0, 0.35)
	await tw.finished


func _overlay(dim_a: float) -> Control:
	var o := Control.new()
	o.set_anchors_preset(Control.PRESET_FULL_RECT)
	var dim := ColorRect.new()
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	dim.color = Color(0.05, 0.03, 0.09, dim_a)
	dim.mouse_filter = Control.MOUSE_FILTER_IGNORE
	o.add_child(dim)
	root.add_child(o)
	return o


## 시작 화면(첫 화면 → 출발 준비). cb = 출발.
func show_title(cb: Callable) -> void:
	hud_root.visible = false
	combo_break(false)
	if title_layer:
		title_layer.queue_free()
	title_layer = TitleScreen.new()
	title_layer.hud = self
	title_layer.on_start = cb
	root.add_child(title_layer)
	root.move_child(title_layer, fade_rect.get_index())


## Enter: 시작 화면에서 다음으로
func title_confirm() -> void:
	if title_layer and not settings:
		title_layer.confirm()


## 시작 층에서 열려 있는 장착 칸 수(1-1 1칸 → 1-3 2칸 → 1-5 3칸 → 2-1 4칸)
static func slots_for(floor_n: int) -> int:
	var n := 0
	for f in GameMain.SLOT_FLOORS:
		if floor_n >= f:
			n += 1
	return n


func _title_set_floor(n: int) -> void:
	title_floor = clampi(n, 1, MAX_START_FLOOR)
	# 칸이 줄면 넘치는 유물은 뒤에서부터 뺌
	var k := slots_for(title_floor)
	while title_relics.size() > k:
		title_relics.pop_back()
	if title_layer:
		title_layer.refresh_practice()
	Sfx.play("click", 1.2, -8.0)


func _title_toggle_relic(id: String) -> void:
	var k := slots_for(title_floor)
	var type := Relics.type_of(id)
	if title_relics.has(id):
		title_relics.erase(id)
	else:
		# 같은 종류가 이미 2개면 그 종류 중 가장 먼저 고른 것과 바꿈
		if Relics.count_type(title_relics, type) >= Relics.TYPE_MAX[type]:
			for o in title_relics:
				if Relics.type_of(o) == type:
					title_relics.erase(o)
					break
		# 칸이 꽉 찼으면 가장 먼저 고른 것과 바꿈
		if title_relics.size() >= k:
			title_relics.pop_front()
		title_relics.append(id)
	if title_layer:
		title_layer.refresh_practice()
		title_layer._relic_desc.text = Relics.name_of(id) + " · " + Relics.LIST[id]["desc"]
	Sfx.play("click", 1.0, -6.0)


func hide_title() -> void:
	if title_layer:
		title_layer.queue_free()
		title_layer = null
	hud_root.visible = true


## 쓰러짐 화면: 기울어진 큰 글씨 + 기록 딱지 + [다시 도전] [처음 화면]
func show_over(floor_n: int, stats: Dictionary, cb: Callable, cb_title: Callable = Callable()) -> void:
	hud_root.visible = false
	combo_break(false)
	over_layer = _overlay(0.62)
	var cc := CenterContainer.new()
	cc.set_anchors_preset(Control.PRESET_FULL_RECT)
	over_layer.add_child(cc)
	var v := VBoxContainer.new()
	v.alignment = BoxContainer.ALIGNMENT_CENTER
	v.add_theme_constant_override("separation", 16)
	cc.add_child(v)
	var tc := CenterContainer.new()
	v.add_child(tc)
	var t := lbl("쓰러졌어요...", F_DISP, 88, Color("ff7a8a"), 26)
	t.add_theme_color_override("font_shadow_color", INK)
	t.add_theme_constant_override("shadow_offset_y", 9)
	t.add_theme_constant_override("shadow_outline_size", 26)
	tc.add_child(t)
	var rc := CenterContainer.new()
	v.add_child(rc)
	rc.add_child(UiKit.ribbon("%s까지 내려갔어요" % GameMain.floor_name(floor_n), Color("4a4060"), 26, Color.WHITE, -2.0))
	var chips := HBoxContainer.new()
	chips.alignment = BoxContainer.ALIGNMENT_CENTER
	chips.add_theme_constant_override("separation", 14)
	v.add_child(chips)
	for s in [["처치", str(stats.get("kills", 0)), Color("ff9a4a")], ["패링", str(stats.get("parry", 0)), GOLD],
			["최고 연속 패링", "×%d" % int(stats.get("best_chain", 0)), Color("6ad1ff")], ["강한 공격", str(stats.get("big_hits", 0)), Color("ff7a9a")]]:
		chips.add_child(_stat_chip(s[0], s[1], s[2]))
	var n := lbl("다시 도전: %s부터  ·  %s" % [GameMain.floor_name(title_floor), SwordStyle.name_of(title_style)], F_BOLD, 19, Color("c9bfe6"), 7)
	n.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(n)
	var bc := CenterContainer.new()
	v.add_child(bc)
	var ob := HBoxContainer.new()
	ob.add_theme_constant_override("separation", 16)
	bc.add_child(ob)
	var b := UiKit.button("다시 도전", UiKit.ORANGE, 280, 74, 34)
	b.pressed.connect(cb)
	ob.add_child(b)
	if cb_title.is_valid():
		var tb := UiKit.button("처음 화면", UiKit.PURPLE, 220, 74, 30)
		tb.pressed.connect(cb_title)
		ob.add_child(tb)
	var hint := lbl("Enter  다시 도전", F_BOLD, 16, Color("9a90ad"), 5)
	hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(hint)
	ignore_all(cc)
	# 큰 글씨가 위에서 '쿵' 떨어짐
	t.pivot_offset = t.get_minimum_size() * 0.5
	t.rotation_degrees = -5.0
	t.position.y = -120
	t.modulate.a = 0.0
	var tw := t.create_tween()
	tw.tween_property(t, "modulate:a", 1.0, 0.1)
	tw.parallel().tween_property(t, "position:y", 0.0, 0.35).set_trans(Tween.TRANS_BOUNCE).set_ease(Tween.EASE_OUT)
	for i in chips.get_child_count():
		var c: Control = chips.get_child(i)
		c.modulate.a = 0.0
		var ct := c.create_tween()
		ct.tween_interval(0.3 + 0.08 * i)
		ct.tween_property(c, "modulate:a", 1.0, 0.12)


func _stat_chip(title: String, value: String, col: Color) -> Control:
	var p := PanelContainer.new()
	p.custom_minimum_size = Vector2(170, 0)
	p.add_theme_stylebox_override("panel", sb(col.darkened(0.72), 18, 4, col, 6, 10))
	var h := VBoxContainer.new()
	h.add_theme_constant_override("separation", 0)
	p.add_child(h)
	var a := lbl(title, F_BOLD, 16, col.lightened(0.3))
	a.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	h.add_child(a)
	var b := lbl(value, F_DISP, 40, Color.WHITE, 10)
	b.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	h.add_child(b)
	return p


func hide_over() -> void:
	if over_layer:
		over_layer.queue_free()
		over_layer = null
	hud_root.visible = true


## 적의 공격 섬광에 맞춰 화면 가장자리를 같은 색으로 번쩍이고,
## 공격하는 적이 화면 밖에 있으면 그쪽 가장자리에 "!" 표시를 띄웁니다.
func threat_cue(world_pos: Vector3, color: Color) -> void:
	if _edge_tw:
		_edge_tw.kill()
	edge_rect.modulate = Color(color.r, color.g, color.b, 0.5)
	_edge_tw = create_tween()
	_edge_tw.set_ignore_time_scale(true)
	_edge_tw.tween_property(edge_rect, "modulate:a", 0.0, 0.45).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
	var cam := get_viewport().get_camera_3d()
	if cam == null or cam.is_position_in_frustum(world_pos):
		return
	var vp := get_viewport().get_visible_rect().size
	var local := cam.global_transform.affine_inverse() * world_pos
	var dir := Vector2(local.x, -local.y)
	if dir.length() < 0.001:
		dir = Vector2(0, 1)
	dir = dir.normalized()
	var half := vp * 0.5 - Vector2(70, 70)
	var k := minf(half.x / maxf(absf(dir.x), 0.001), half.y / maxf(absf(dir.y), 0.001))
	var mark := Panel.new()
	mark.size = Vector2(76, 76)
	mark.pivot_offset = mark.size * 0.5
	mark.position = vp * 0.5 + dir * k - mark.size * 0.5
	mark.add_theme_stylebox_override("panel", sb(color, 38, 5, INK))
	mark.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var l := lbl("!", F_DISP, 54, Color.WHITE, 12)
	l.size = mark.size
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	mark.add_child(l)
	hud_root.add_child(mark)
	mark.scale = Vector2.ONE * 0.3
	var tw := mark.create_tween()
	tw.set_ignore_time_scale(true)
	tw.tween_property(mark, "scale", Vector2.ONE * 1.15, 0.1).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	tw.tween_property(mark, "scale", Vector2.ONE, 0.08)
	tw.tween_interval(0.35)
	tw.tween_property(mark, "modulate:a", 0.0, 0.25)
	tw.tween_callback(mark.queue_free)


## 패링 성공: 화면 전체가 하얗게 번쩍.
func flash_parry(a: float = 0.55) -> void:
	parry_rect.color.a = a
	var tw := create_tween()
	tw.set_ignore_time_scale(true)
	tw.tween_property(parry_rect, "color:a", 0.0, 0.35).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)


## 슬로우 중에는 화면 가장자리가 어두워지고 금빛이 살짝 돕니다(k = 0~1).
func set_slow(k: float) -> void:
	if slow_rect:
		slow_rect.modulate.a = clampf(k, 0.0, 1.0) * 0.85


func _update_parry(p: Player) -> void:
	var k := p.parry_ready_k()
	var st := parry_fill.get_theme_stylebox("panel") as StyleBoxFlat
	if p.charge_t >= Player.HOLD_POSE_T or p.cwin_t > 0.0:
		# 차징: 막대가 하늘색으로 차오름(다 차면 반짝)
		var ck := 1.0 if p.cwin_t > 0.0 else clampf(p.charge_t / Player.CHARGE_T, 0.0, 1.0)
		parry_fill.size.x = 106.0 * ck
		st.bg_color = Player.SPIN_COL if ck < 1.0 or fmod(_t, 0.16) < 0.08 else Color.WHITE
	else:
		parry_fill.size.x = 106.0 * k
		if p.parry_on and not p.parry_hit:
			st.bg_color = Color("ff6b6b")
		elif k < 1.0:
			st.bg_color = Color("8a6a2a") if p.parry_buffer <= 0.0 else Color("ffe08a")
		else:
			st.bg_color = Player.EMP_COL
	# 강화 평타·회전베기 준비: 짧은 딱지만
	if p.spin_ready:
		parry_lbl.text = "회전!"
		parry_lbl.add_theme_color_override("font_color", Player.SPIN_COL)
	elif p.empowered:
		parry_lbl.text = "강화!"
		parry_lbl.add_theme_color_override("font_color", Player.EMP_COL)
	else:
		parry_lbl.text = ""
		parry_lbl.scale = Vector2.ONE


func _update_boss(G: GameMain) -> void:
	var b := G.boss
	var on := is_instance_valid(b) and not b.dead and G.state == "play"
	boss_box.visible = on
	# 보스 막대가 있으면 가운데 안내 문구를 조금 아래로(겹치지 않게)
	var ba := 0.34 if on else 0.24
	banner_box.anchor_top = ba
	banner_box.anchor_bottom = ba
	if not on:
		return
	boss_name.text = Boss.TITLE
	var k := clampf(float(b.hp) / b.max_hp, 0.0, 1.0)
	boss_fill.size.x = 552.0 * k
	boss_trail.size.x = 552.0 * _boss_trail.step(k, get_process_delta_time())
	boss_hp_lbl.text = "%d / %d" % [maxi(b.hp, 0), b.max_hp]
	var st := boss_fill.get_theme_stylebox("panel") as StyleBoxFlat
	if b.in_barrage():
		st.bg_color = Color("ff5a7a").lerp(Color("ffd84a"), 0.5 + 0.5 * sin(_t * 12.0))
		boss_sub.text = "패링 %d / %d" % [b.barrage_parried, b.barrage_total]
	elif b.state == "groggy":
		st.bg_color = Player.EMP_COL
		boss_sub.text = "쓰러졌다!  좌클릭 연타!"
	else:
		st.bg_color = Color("ff5a7a") if b.phase2 else Color("b06cff")
		boss_sub.text = ""


func show_finisher(on: bool) -> void:
	if fin_box:
		fin_box.visible = on
		fin_fill.size.x = 0.0
		fin_time.size.x = 460.0


## g = 연타 게이지(0~1), time_k = 남은 시간(0~1)
func set_finisher(g: float, time_k: float) -> void:
	fin_fill.size.x = 452.0 * clampf(g, 0.0, 1.0)
	fin_time.size.x = 460.0 * clampf(time_k, 0.0, 1.0)
	fin_lbl.scale = Vector2.ONE * (1.0 + 0.06 * sin(_t * 30.0))
	fin_lbl.pivot_offset = fin_lbl.size * 0.5
