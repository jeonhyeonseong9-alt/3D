class_name Hud
extends CanvasLayer
## 화면 UI: 체력, 회피 스태미나, 층, 남은 몬스터, 강화 평타 표시, 장착 유물, 타이틀, 쓰러짐 화면, 인벤토리 열기.

const INK := Color("2a2138")
const GOLD := Color("ffd84a")
const F_DISP: Font = preload("res://assets/fonts/BlackHanSans-Regular.ttf")
const F_BODY: Font = preload("res://assets/fonts/Pretendard-SemiBold.otf")
const F_BOLD: Font = preload("res://assets/fonts/Pretendard-ExtraBold.otf")
const HEART_FULL: Texture2D = preload("res://assets/ui/heart_full.svg")
const HEART_EMPTY: Texture2D = preload("res://assets/ui/heart_empty.svg")
const HEART_GHOST := preload("res://shaders/heart_ghost.gdshader")
const LOCK: Texture2D = preload("res://assets/ui/lock.svg")

var root: Control
var hud_root: Control
var hearts: Array[TextureRect] = []
## 방금 잃은 하트(하얀 하트가 잠깐 남았다가 천천히 줄어듦, 다크소울식)
var _heart_ghosts: Array[ShaderMaterial] = []
var _heart_trail := HpTrail.new(Player.MAX_HP)
var stam_fills: Array[Panel] = []
var parry_fill: Panel
var parry_lbl: Label
var floor_lbl: Label
var left_lbl: Label
var emp_lbl: Label
var relic_row: HBoxContainer
var banner_box: VBoxContainer
var banner_main: Label
var banner_sub: Label
var hurt_rect: ColorRect
var edge_rect: TextureRect
var slow_rect: TextureRect
var parry_rect: ColorRect
var _edge_tw: Tween
var fade_rect: ColorRect
var title_layer: Control
var over_layer: Control
var inventory: Inventory
var settings: SettingsPanel
var picker: RelicPick     # 유물 카드 고르기(상자)
var _btw: Tween
## 보스 체력 막대(위 가운데)
var boss_box: VBoxContainer
var boss_name: Label
var boss_fill: Panel
var boss_trail: Panel      # 방금 잃은 체력(흰 줄)
var _boss_trail := HpTrail.new()
var boss_sub: Label
var boss_hp_lbl: Label
## 조작법 패널(평소엔 숨김: 출발 층에서 잠깐, H 키로 다시 보기)
var help_panel: Control
var _help_tw: Tween
var _relic_badges := {}   # 칸 번호 → 배지 Label(회중시계 3/5 · E)
## 최종 공격 연타 게이지(아래 가운데)
var minimap: Minimap
var fin_box: VBoxContainer
var fin_fill: Panel
var fin_time: Panel
var fin_lbl: Label
var _t := 0.0
## 출발 준비(타이틀)
const MAX_START_FLOOR := 18   # 3-6까지
var title_floor := 1
var title_relics: Array[String] = []
var _t_floor_lbl: Label
var _t_relic_head: Label
var _t_desc: Label
var _t_relic_btns := {}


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


func _ready() -> void:
	layer = 10
	process_mode = Node.PROCESS_MODE_ALWAYS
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

	# 좌상단: 체력 + 회피
	var tl := VBoxContainer.new()
	tl.position = Vector2(24, 18)
	tl.add_theme_constant_override("separation", 8)
	hud_root.add_child(tl)
	var hr := HBoxContainer.new()
	hr.add_theme_constant_override("separation", 4)
	tl.add_child(hr)
	for i in Player.MAX_HP:
		var h := TextureRect.new()
		h.texture = HEART_FULL
		h.custom_minimum_size = Vector2(40, 40)
		h.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		h.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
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
	sp.add_theme_stylebox_override("panel", sb(Color(0.1, 0.07, 0.15, 0.75), 12, 2, Color("6a5f82"), 0, 8))
	tl.add_child(sp)
	var rows := VBoxContainer.new()
	rows.add_theme_constant_override("separation", 6)
	sp.add_child(rows)
	var sr := HBoxContainer.new()
	sr.add_theme_constant_override("separation", 8)
	rows.add_child(sr)
	sr.add_child(lbl("회피", F_BOLD, 16, Color.WHITE))
	for i in 2:
		var bg := Panel.new()
		bg.custom_minimum_size = Vector2(52, 16)
		bg.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		bg.add_theme_stylebox_override("panel", sb(Color("2a2138"), 8, 2, Color("8a7fa0")))
		sr.add_child(bg)
		var f := Panel.new()
		f.position = Vector2(3, 3)
		f.size = Vector2(46, 10)
		f.add_theme_stylebox_override("panel", sb(Color("7be0ff"), 5))
		bg.add_child(f)
		stam_fills.append(f)
	# 패링 쿨타임(회피 아래): 막대가 차면 패링 가능. 판정 중·선입력 상태도 글자로 표시
	var pr := HBoxContainer.new()
	pr.add_theme_constant_override("separation", 8)
	rows.add_child(pr)
	pr.add_child(lbl("패링", F_BOLD, 16, Color.WHITE))
	var pbg := Panel.new()
	pbg.custom_minimum_size = Vector2(112, 16)
	pbg.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	pbg.add_theme_stylebox_override("panel", sb(Color("2a2138"), 8, 2, Color("8a7fa0")))
	pr.add_child(pbg)
	parry_fill = Panel.new()
	parry_fill.position = Vector2(3, 3)
	parry_fill.size = Vector2(106, 10)
	parry_fill.add_theme_stylebox_override("panel", sb(Player.EMP_COL, 5))
	pbg.add_child(parry_fill)
	# 상태 글자 대신 막대 색으로 보여 줌. 강화 평타/회전베기가 준비되면 작은 표시만.
	parry_lbl = lbl("", F_BOLD, 14, Player.EMP_COL, 5)
	parry_lbl.custom_minimum_size.x = 52
	pr.add_child(parry_lbl)

	# 위 가운데: 층, 남은 몬스터
	var tc := VBoxContainer.new()
	tc.anchor_left = 0.5
	tc.anchor_right = 0.5
	tc.offset_top = 14
	tc.grow_horizontal = Control.GROW_DIRECTION_BOTH
	tc.alignment = BoxContainer.ALIGNMENT_CENTER
	hud_root.add_child(tc)
	floor_lbl = lbl("1-1", F_DISP, 36, Color.WHITE, 12)
	floor_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	tc.add_child(floor_lbl)
	left_lbl = lbl("", F_BOLD, 18, Color("ffb3c7"), 7)
	left_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	tc.add_child(left_lbl)

	# 위 가운데(층 아래): 보스 체력
	boss_box = VBoxContainer.new()
	boss_box.anchor_left = 0.5
	boss_box.anchor_right = 0.5
	boss_box.offset_top = 92
	boss_box.grow_horizontal = Control.GROW_DIRECTION_BOTH
	boss_box.add_theme_constant_override("separation", 4)
	boss_box.visible = false
	hud_root.add_child(boss_box)
	boss_name = lbl("", F_DISP, 26, Color("e6d2ff"), 10)
	boss_name.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	boss_box.add_child(boss_name)
	var bbg := Panel.new()
	bbg.custom_minimum_size = Vector2(560, 22)
	bbg.add_theme_stylebox_override("panel", sb(Color("2a2138"), 11, 3, Color("8a7fa0")))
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
	fbg.add_theme_stylebox_override("panel", sb(Color("2a2138"), 15, 3, Color.WHITE))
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

	# 아래 가운데: 강화 평타
	emp_lbl = lbl("강화 평타 준비!  좌클릭", F_DISP, 30, Player.EMP_COL, 12)
	emp_lbl.anchor_left = 0.5
	emp_lbl.anchor_right = 0.5
	emp_lbl.anchor_top = 1.0
	emp_lbl.anchor_bottom = 1.0
	emp_lbl.offset_top = -150
	emp_lbl.offset_bottom = -110
	emp_lbl.grow_horizontal = Control.GROW_DIRECTION_BOTH
	emp_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	emp_lbl.visible = false
	hud_root.add_child(emp_lbl)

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

	# 우하단: 조작법
	var hp := PanelContainer.new()
	hp.add_theme_stylebox_override("panel", sb(Color(0.1, 0.07, 0.15, 0.7), 12, 0, INK, 0, 10))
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
	hp.add_child(hv)
	hv.add_child(lbl("WASD 이동   좌클릭 평타   우클릭 패링(길게 눌렀다 떼면 차징 패링)   Space 회피", F_BODY, 15, Color.WHITE))
	hv.add_child(lbl("E 회중시계   I 인벤토리   Esc 설정   H 조작법", F_BODY, 15, Color.WHITE))
	var legend := HBoxContainer.new()
	legend.add_theme_constant_override("separation", 14)
	hv.add_child(legend)
	legend.add_child(lbl("● 빨간 빛 = 패링 가능", F_BOLD, 15, Enemy.RED.lightened(0.25)))
	legend.add_child(lbl("● 노란 빛 = 회피만 가능", F_BOLD, 15, Enemy.YELLOW))
	legend.add_child(lbl("● 파란 빛 = 차징 패링 유지", F_BOLD, 15, Enemy.BLUE.lightened(0.25)))

	# 가운데 안내 문구
	banner_box = VBoxContainer.new()
	banner_box.anchor_left = 0.5
	banner_box.anchor_right = 0.5
	banner_box.anchor_top = 0.24
	banner_box.anchor_bottom = 0.24
	banner_box.grow_horizontal = Control.GROW_DIRECTION_BOTH
	banner_box.grow_vertical = Control.GROW_DIRECTION_BOTH
	banner_box.modulate.a = 0.0
	hud_root.add_child(banner_box)
	banner_main = lbl("", F_DISP, 62, Color.WHITE, 18)
	banner_main.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	banner_box.add_child(banner_main)
	banner_sub = lbl("", F_BOLD, 23, Color.WHITE, 9)
	banner_sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	banner_box.add_child(banner_sub)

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


func _input(e: InputEvent) -> void:
	var G := GameMain.I
	if picker:
		return   # 카드를 고르는 동안은 인벤토리·설정을 열지 않음(1·2·3 / 클릭은 카드 창이 받음)
	if e.is_action_pressed("inventory") and not settings:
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
		elif G.state in ["play", "cleared", "title", "dead"]:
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
	if inventory or settings or picker:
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


## 소리 설정 창 (Esc / 타이틀의 '소리 설정' 버튼)
func open_settings() -> void:
	if settings or inventory or picker:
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


func update_live(G: GameMain) -> void:
	var p := G.player
	for i in hearts.size():
		hearts[i].texture = HEART_FULL if i < p.hp else HEART_EMPTY
	var ht := _heart_trail.step(float(clampi(p.hp, 0, hearts.size())), get_process_delta_time())
	for i in _heart_ghosts.size():
		_heart_ghosts[i].set_shader_parameter("level", clampf(ht - i, 0.0, 1.0) if i >= p.hp else 0.0)
	for i in 2:
		var f := clampf(p.stamina - i, 0.0, 1.0)
		stam_fills[i].size.x = 46.0 * f
		var st := stam_fills[i].get_theme_stylebox("panel") as StyleBoxFlat
		st.bg_color = Color("7be0ff") if f >= 1.0 else Color("4a7a90")
	_update_parry(p)
	floor_lbl.text = GameMain.floor_name(G.floor_n)
	var left := 0
	for e in G.enemies:
		if is_instance_valid(e) and not e.dead:
			left += 1
	# 남은 적 수는 거의 다 잡았을 때만(마지막 적을 찾을 때 도움)
	left_lbl.text = ("남은 적 %d" % left) if left > 0 and left <= 2 and G.boss == null else ""
	emp_lbl.visible = false
	_update_badges(G)
	_update_boss(G)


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
		box.add_theme_stylebox_override("panel", sb(Color(0.12, 0.09, 0.18, 0.85), 14, 3, col))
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
			bar.position = Vector2(14, 46)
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


## 조작법: secs초 동안 보였다가 사라짐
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


func banner(main: String, sub: String, color: Color = Color.WHITE, hold: float = 1.8) -> void:
	banner_main.text = main
	banner_main.add_theme_color_override("font_color", color)
	banner_sub.text = sub
	if _btw:
		_btw.kill()
	banner_box.modulate.a = 0.0
	_btw = create_tween()
	_btw.set_ignore_time_scale(true)
	_btw.tween_property(banner_box, "modulate:a", 1.0, 0.15)
	_btw.tween_interval(hold)
	_btw.tween_property(banner_box, "modulate:a", 0.0, 0.35)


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


## 타이틀 화면 + 출발 준비: 시작 층과 시작할 때 검에 끼울 유물을 고른 뒤 모험 시작.
func show_title(cb: Callable) -> void:
	hud_root.visible = false
	title_layer = _overlay(0.45)
	var cc := CenterContainer.new()
	cc.set_anchors_preset(Control.PRESET_FULL_RECT)
	title_layer.add_child(cc)
	var v := VBoxContainer.new()
	v.alignment = BoxContainer.ALIGNMENT_CENTER
	v.add_theme_constant_override("separation", 12)
	cc.add_child(v)
	var logo := lbl("PARRY TO CARRY", F_DISP, 96, GOLD, 32)
	logo.add_theme_color_override("font_shadow_color", INK)
	logo.add_theme_constant_override("shadow_offset_y", 10)
	logo.add_theme_constant_override("shadow_outline_size", 32)
	logo.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(logo)
	var sub := lbl("던전 깊이 내려가며, 패링으로 살아남아라!", F_BOLD, 26, Color.WHITE, 10)
	sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(sub)
	# ── 출발 준비 패널
	var pc := CenterContainer.new()
	v.add_child(pc)
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel", sb(Color(0.1, 0.07, 0.15, 0.88), 20, 3, Color("8a7fa8"), 0, 18))
	pc.add_child(panel)
	var pv := VBoxContainer.new()
	pv.add_theme_constant_override("separation", 10)
	panel.add_child(pv)
	# 시작 층
	var fr := HBoxContainer.new()
	fr.alignment = BoxContainer.ALIGNMENT_CENTER
	fr.add_theme_constant_override("separation", 12)
	pv.add_child(fr)
	fr.add_child(lbl("시작 층", F_DISP, 26, Color("e6d2ff"), 8))
	var minus := _small_button("◀", Color("6a5f82"), 56)
	minus.pressed.connect(func(): _title_set_floor(title_floor - 1))
	fr.add_child(minus)
	_t_floor_lbl = lbl("", F_DISP, 34, Color.WHITE, 10)
	_t_floor_lbl.custom_minimum_size = Vector2(250, 0)
	_t_floor_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	fr.add_child(_t_floor_lbl)
	var plus := _small_button("▶", Color("6a5f82"), 56)
	plus.pressed.connect(func(): _title_set_floor(title_floor + 1))
	fr.add_child(plus)
	# 빠른 선택
	var qr := HBoxContainer.new()
	qr.alignment = BoxContainer.ALIGNMENT_CENTER
	qr.add_theme_constant_override("separation", 8)
	pv.add_child(qr)
	for q: int in [1, 2, 3, 4, 5, 6, 7, 12]:
		var boss := q % GameMain.BOSS_EVERY == 0
		var qb := _small_button("%s%s" % [GameMain.floor_name(q), " 보스" if boss else ""], Color("b04d6a") if boss else Color("4a4060"), 104 if boss else 66)
		qb.pressed.connect(func(): _title_set_floor(q))
		qr.add_child(qb)
	# 시작 유물
	_t_relic_head = lbl("", F_BOLD, 21, Color("e6d2ff"), 6)
	_t_relic_head.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	pv.add_child(_t_relic_head)
	var rr := HBoxContainer.new()
	rr.alignment = BoxContainer.ALIGNMENT_CENTER
	rr.add_theme_constant_override("separation", 14)
	pv.add_child(rr)
	_t_relic_btns.clear()
	for id in Relics.ORDER:
		var rb := Button.new()
		rb.focus_mode = Control.FOCUS_NONE
		rb.custom_minimum_size = Vector2(132, 118)
		rb.icon = Relics.icon(id)
		rb.expand_icon = true
		rb.icon_alignment = HORIZONTAL_ALIGNMENT_CENTER
		rb.vertical_icon_alignment = VERTICAL_ALIGNMENT_TOP
		rb.text = Relics.name_of(id)
		rb.add_theme_font_override("font", F_BOLD)
		rb.add_theme_font_size_override("font_size", 17)
		rb.add_theme_constant_override("icon_max_width", 64)
		for k in ["font_color", "font_hover_color", "font_pressed_color"]:
			rb.add_theme_color_override(k, Color.WHITE)
		rb.pressed.connect(func(): _title_toggle_relic(id))
		rb.mouse_entered.connect(func(): _t_desc.text = Relics.name_of(id) + " · " + Relics.LIST[id]["desc"])
		rr.add_child(rb)
		_t_relic_btns[id] = rb
	_t_desc = lbl("", F_BOLD, 17, Color("c8bedd"))
	_t_desc.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_t_desc.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_t_desc.custom_minimum_size = Vector2(720, 46)
	pv.add_child(_t_desc)
	# 버튼
	var bc := CenterContainer.new()
	v.add_child(bc)
	var btns := HBoxContainer.new()
	btns.add_theme_constant_override("separation", 16)
	bc.add_child(btns)
	var b := big_button("모험 시작", Color("ff7a3c"))
	b.pressed.connect(cb)
	btns.add_child(b)
	var sb_btn := big_button("소리 설정", Color("6a5f82"), 200)
	sb_btn.pressed.connect(open_settings)
	btns.add_child(sb_btn)
	var how := lbl("좌클릭 평타 · 우클릭 패링(길게 눌렀다 떼면 차징 패링) · Space 회피  —  빨간 빛은 패링, 노란 빛은 회피!", F_BOLD, 18, Color("ffb3c7"), 6)
	how.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(how)
	ignore_all(cc)
	_title_set_floor(title_floor)


func _small_button(text: String, color: Color, w: int) -> Button:
	var b := Button.new()
	b.text = text
	b.custom_minimum_size = Vector2(w, 44)
	b.focus_mode = Control.FOCUS_NONE
	b.add_theme_font_override("font", F_BOLD)
	b.add_theme_font_size_override("font_size", 20)
	for k in ["font_color", "font_hover_color", "font_pressed_color"]:
		b.add_theme_color_override(k, Color.WHITE)
	b.add_theme_stylebox_override("normal", sb(color, 12, 3, INK, 4))
	b.add_theme_stylebox_override("hover", sb(color.lightened(0.18), 12, 3, INK, 4))
	b.add_theme_stylebox_override("pressed", sb(color.darkened(0.08), 12, 3, INK, 1))
	return b


## 시작 층에서 열려 있는 장착 칸 수(1-1 1칸 → 1-3 2칸 → 1-5 3칸 → 2-1 4칸)
static func slots_for(floor_n: int) -> int:
	var n := 0
	for f in GameMain.SLOT_FLOORS:
		if floor_n >= f:
			n += 1
	return n


func _title_set_floor(n: int) -> void:
	title_floor = clampi(n, 1, MAX_START_FLOOR)
	var boss := title_floor % GameMain.BOSS_EVERY == 0
	_t_floor_lbl.text = "%s%s" % [GameMain.floor_name(title_floor), " · 보스" if boss else ""]
	_t_floor_lbl.add_theme_color_override("font_color", Color("ff8aa8") if boss else Color.WHITE)
	# 칸이 줄면 넘치는 유물은 뒤에서부터 뺌
	var k := slots_for(title_floor)
	while title_relics.size() > k:
		title_relics.pop_back()
	_title_refresh()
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
	_t_desc.text = Relics.name_of(id) + " · " + Relics.LIST[id]["desc"]
	_title_refresh()
	Sfx.play("click", 1.0, -6.0)


func _title_refresh() -> void:
	var k := slots_for(title_floor)
	_t_relic_head.text = "시작 유물  %d / %d칸   (발동 최대 2 · 지속 최대 2)" % [title_relics.size(), k]
	for id in _t_relic_btns:
		var rb: Button = _t_relic_btns[id]
		var on := title_relics.has(id)
		var c := Relics.color_of(id)
		var base := c.darkened(0.45) if on else Color("2a2238")
		rb.add_theme_stylebox_override("normal", sb(base, 16, 5 if on else 3, c if on else Color("5a5070"), 0, 10))
		rb.add_theme_stylebox_override("hover", sb(base.lightened(0.12), 16, 5 if on else 3, c, 0, 10))
		rb.add_theme_stylebox_override("pressed", sb(base.lightened(0.05), 16, 5, c, 0, 10))
		rb.modulate = Color.WHITE if on else Color(1, 1, 1, 0.75)
		rb.text = "%s\n%s%s" % [Relics.name_of(id), Relics.TYPE_NAME[Relics.type_of(id)], "  ✔" if on else ""]


func hide_title() -> void:
	if title_layer:
		title_layer.queue_free()
		title_layer = null
	hud_root.visible = true


func show_over(floor_n: int, stats: Dictionary, cb: Callable, cb_title: Callable = Callable()) -> void:
	hud_root.visible = false
	over_layer = _overlay(0.6)
	var cc := CenterContainer.new()
	cc.set_anchors_preset(Control.PRESET_FULL_RECT)
	over_layer.add_child(cc)
	var v := VBoxContainer.new()
	v.alignment = BoxContainer.ALIGNMENT_CENTER
	v.add_theme_constant_override("separation", 12)
	cc.add_child(v)
	var t := lbl("쓰러졌어요...", F_DISP, 84, Color("ff7a8a"), 26)
	t.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(t)
	var s := lbl("도달: %s   ·   처치 %d   ·   패링 %d   ·   강화 평타 %d" % [GameMain.floor_name(floor_n), stats["kills"], stats["parry"], stats["big_hits"]], F_BOLD, 24, Color.WHITE, 9)
	s.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(s)
	var n := lbl("다시 도전하면 출발 준비에서 고른 층·유물로 처음부터 시작합니다 (%s)" % GameMain.floor_name(title_floor), F_BOLD, 19, Color("c9bfe6"), 7)
	n.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(n)
	var bc := CenterContainer.new()
	v.add_child(bc)
	var ob := HBoxContainer.new()
	ob.add_theme_constant_override("separation", 16)
	bc.add_child(ob)
	var b := big_button("다시 도전", Color("ff7a3c"))
	b.pressed.connect(cb)
	ob.add_child(b)
	if cb_title.is_valid():
		var tb := big_button("처음 화면", Color("6a5f82"), 220)
		tb.pressed.connect(cb_title)
		ob.add_child(tb)
	ignore_all(cc)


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
	# 강화 평타·회전베기 준비: 짧은 표시만
	if p.spin_ready:
		parry_lbl.text = "회전"
		parry_lbl.add_theme_color_override("font_color", Player.SPIN_COL)
	elif p.empowered:
		parry_lbl.text = "강화"
		parry_lbl.add_theme_color_override("font_color", Player.EMP_COL)
	else:
		parry_lbl.text = ""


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
		return
	emp_lbl.visible = false   # 난타·최종 공격 중에는 강화 평타 안내를 숨김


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
