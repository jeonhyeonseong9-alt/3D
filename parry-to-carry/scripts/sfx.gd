extends Node
## 효과음을 코드로 합성합니다(외부 음원 없음). Sfx.play("parry")

const RATE := 22050

var lib: Dictionary = {}
var pool: Array[AudioStreamPlayer] = []
var _lp := 0.0
var _dur := 1.0


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	_setup_buses()
	for i in 26:   # 단검비처럼 짧은 소리가 촘촘히 겹쳐도 끊기지 않게
		var p := AudioStreamPlayer.new()
		add_child(p)
		pool.append(p)
	lib["parry"] = _make(0.5, _s_parry)
	lib["perfect"] = _make(0.9, _s_perfect)
	lib["swoosh"] = _make(0.16, _s_swoosh)
	lib["hit"] = _make(0.35, _s_hit)
	lib["shoot"] = _make(0.14, _s_shoot)
	lib["warn"] = _make(0.22, _s_warn)
	lib["warn_spike"] = _make(0.34, _s_warn_spike)
	lib["pop"] = _make(0.3, _s_pop)
	lib["pickup"] = _make(0.5, _s_pickup)
	lib["goal"] = _make(1.2, _s_goal)
	lib["dash"] = _make(0.18, _s_dash)
	lib["break"] = _make(0.8, _s_break)
	lib["smash"] = _make(0.3, _s_smash)
	lib["click"] = _make(0.06, _s_click)
	lib["nope"] = _make(0.2, _s_nope)
	lib["slash"] = _make(0.16, _s_slash)
	lib["slash_big"] = _make(0.45, _s_slash_big)
	lib["hit_enemy"] = _make(0.28, _s_hit_enemy)
	lib["bell"] = _make(1.6, _s_bell)
	lib["stun"] = _make(1.1, _s_stun)
	lib["arrow"] = _make(0.25, _s_arrow)
	lib["door"] = _make(1.0, _s_door)
	lib["heal"] = _make(0.6, _s_heal)
	lib["glint"] = _make(0.6, _s_glint)
	lib["glint_y"] = _make(0.7, _s_glint_y)
	lib["parry_heavy"] = _make(1.4, _s_parry_heavy)
	lib["charge"] = _make(1.5, _s_charge)
	lib["clash"] = _make(0.8, _s_clash)
	lib["roar"] = _make(1.5, _s_roar)
	lib["vanish"] = _make(0.28, _s_vanish)
	lib["stick"] = _make(0.24, _s_stick)
	lib["shing"] = _make(0.22, _s_shing)
	lib["block"] = _make(0.42, _s_block)
	lib["volley"] = _make(1.6, _s_volley)


func play(sound: String, pitch: float = 1.0, vol_db: float = 0.0) -> void:
	if not lib.has(sound):
		return
	var pl: AudioStreamPlayer = pool[0]
	for p in pool:
		if not p.playing:
			pl = p
			break
	pl.stream = lib[sound]
	pl.pitch_scale = pitch
	pl.volume_db = vol_db
	pl.bus = "Cue" if CUE_SOUNDS.has(sound) else "SFX"
	pl.play()


func _make(dur: float, f: Callable) -> AudioStreamWAV:
	_lp = 0.0
	_dur = dur
	var n := int(dur * RATE)
	var data := PackedByteArray()
	data.resize(n * 2)
	for i in n:
		var t := float(i) / RATE
		var v: float = f.call(t)
		var tail := clampf((dur - t) / 0.02, 0.0, 1.0)
		data.encode_s16(i * 2, int(clampf(v * tail, -1.0, 1.0) * 30000.0))
	var w := AudioStreamWAV.new()
	w.format = AudioStreamWAV.FORMAT_16_BITS
	w.mix_rate = RATE
	w.stereo = false
	w.data = data
	return w


func _noise() -> float:
	return randf() * 2.0 - 1.0


func _lowpass(x: float, k: float) -> float:
	_lp += (x - _lp) * k
	return _lp


func _sweep(t: float, f0: float, f1: float, d: float) -> float:
	var tt := minf(t, d)
	return sin(TAU * (f0 * tt + (f1 - f0) * tt * tt / (2.0 * d) + f1 * maxf(t - d, 0.0)))


# 쨍! 금속성 패링음
func _s_parry(t: float) -> float:
	var v := sin(TAU * 1568.0 * t) * 0.45 * exp(-t * 7.0)
	v += sin(TAU * 2350.0 * t) * 0.3 * exp(-t * 11.0)
	v += sin(TAU * 3720.0 * t) * 0.22 * exp(-t * 18.0)
	v += sin(TAU * 5270.0 * t) * 0.12 * exp(-t * 30.0)
	return v + _noise() * exp(-t * 90.0) * 0.7


func _s_perfect(t: float) -> float:
	var v := _s_parry(t) * 0.8
	var notes := [2093.0, 2637.0, 3136.0]
	for i in 3:
		var st := 0.06 + i * 0.07
		if t > st:
			var f: float = notes[i]
			v += sin(TAU * f * (t - st)) * 0.22 * exp(-(t - st) * 6.0)
	return v


func _s_swoosh(t: float) -> float:
	return _lowpass(_noise(), 0.2 + 0.35 * t / _dur) * sin(PI * t / _dur) * 0.7


func _s_hit(t: float) -> float:
	return _sweep(t, 320.0, 70.0, 0.25) * exp(-t * 8.0) * 0.9 + _lowpass(_noise(), 0.3) * exp(-t * 25.0) * 0.6


func _s_shoot(t: float) -> float:
	return _sweep(t, 220.0, 640.0, 0.05) * exp(-t * 20.0) * 0.6 + _noise() * exp(-t * 60.0) * 0.2


func _s_warn(t: float) -> float:
	var f := 1175.0 if t < 0.1 else 1568.0
	return sin(TAU * f * t) * exp(-fmod(t, 0.1) * 16.0) * 0.32


func _s_warn_spike(t: float) -> float:
	var sq := signf(sin(TAU * 196.0 * t))
	var gate := 1.0 if fmod(t, 0.17) < 0.12 else 0.0
	return _lowpass(sq, 0.25) * gate * 0.35


func _s_pop(t: float) -> float:
	return _sweep(t, 300.0, 1400.0, 0.12) * exp(-t * 10.0) * 0.45 + _noise() * exp(-t * 35.0) * 0.35


func _s_pickup(t: float) -> float:
	var notes := [1047.0, 1319.0, 1568.0, 2093.0]
	var i := mini(int(t / 0.07), 3)
	var f: float = notes[i]
	return sin(TAU * f * t) * exp(-(t - i * 0.07) * 6.0) * 0.3


func _s_goal(t: float) -> float:
	var notes := [523.0, 659.0, 784.0, 1047.0, 784.0, 1047.0]
	var i := mini(int(t / 0.11), 5)
	var f: float = notes[i]
	var lt := t - i * 0.11
	var dec := 3.0 if i == 5 else 9.0
	return (sin(TAU * f * t) + 0.3 * sin(TAU * f * 2.0 * t)) * exp(-lt * dec) * 0.28


func _s_dash(t: float) -> float:
	return _lowpass(_noise(), 0.12) * exp(-t * 14.0) * 0.9


func _s_break(t: float) -> float:
	var v := _noise() * exp(-t * 7.0) * 0.4
	var fs := [2900.0, 3700.0, 4600.0, 5300.0]
	for i in 4:
		var f: float = fs[i]
		v += sin(TAU * f * t) * 0.12 * exp(-t * (6.0 + i * 3.0))
	return v + sin(TAU * 90.0 * t) * exp(-t * 12.0) * 0.4


func _s_smash(t: float) -> float:
	return sin(TAU * 85.0 * t) * exp(-t * 10.0) * 0.7 + _lowpass(_noise(), 0.15) * exp(-t * 14.0) * 0.6


func _s_click(t: float) -> float:
	return sin(TAU * 1800.0 * t) * exp(-t * 60.0) * 0.4


func _s_slash(t: float) -> float:
	var n := _noise()
	var env := pow(sin(PI * t / _dur), 2.0)
	return (n - _lowpass(n, 0.12 + 0.3 * t / _dur)) * env * 0.55


func _s_slash_big(t: float) -> float:
	var n := _noise()
	var env := pow(sin(PI * minf(t / 0.2, 1.0)), 2.0) if t < 0.2 else 0.0
	var v := (n - _lowpass(n, 0.1)) * env * 0.5
	v += sin(TAU * (70.0 - 30.0 * t) * t) * exp(-t * 7.0) * 0.6
	v += sin(TAU * 2600.0 * t) * exp(-t * 12.0) * 0.12
	return v


func _s_hit_enemy(t: float) -> float:
	var thump := sin(TAU * (130.0 - 60.0 * t) * t) * 0.55 * exp(-t * 18.0)
	return _sweep(t, 420.0, 110.0, 0.12) * exp(-t * 16.0) * 0.6 + _noise() * exp(-t * 45.0) * 0.45 + thump


func _s_bell(t: float) -> float:
	var f := 523.0
	var v := sin(TAU * f * t) * 0.3 * exp(-t * 2.0)
	v += sin(TAU * f * 2.0 * t) * 0.2 * exp(-t * 3.0)
	v += sin(TAU * f * 2.76 * t) * 0.16 * exp(-t * 4.5)
	v += sin(TAU * f * 5.4 * t) * 0.1 * exp(-t * 8.0)
	return v + _noise() * exp(-t * 80.0) * 0.4


func _s_stun(t: float) -> float:
	var notes := [1568.0, 1319.0, 1047.0, 784.0]
	var i := mini(int(t / 0.09), 3)
	var f: float = notes[i]
	var lt := t - i * 0.09
	return (sin(TAU * f * t) + 0.4 * sin(TAU * f * 1.5 * t)) * exp(-lt * (8.0 if i < 3 else 3.0)) * 0.22


func _s_arrow(t: float) -> float:
	var v := sin(TAU * (240.0 - 60.0 * t) * t) * exp(-t * 18.0) * 0.5
	v += sin(TAU * 960.0 * t) * exp(-t * 30.0) * 0.15
	return v + _noise() * exp(-t * 70.0) * 0.3


func _s_door(t: float) -> float:
	var v := _lowpass(_noise(), 0.04) * 2.2 * minf(t * 8.0, 1.0) * exp(-t * 2.5)
	if t > 0.8:
		v += sin(TAU * 180.0 * t) * exp(-(t - 0.8) * 25.0) * 0.4
	return v


func _s_heal(t: float) -> float:
	var notes := [784.0, 988.0, 1175.0, 1568.0]
	var i := mini(int(t / 0.08), 3)
	var f: float = notes[i]
	return sin(TAU * f * t) * exp(-(t - i * 0.08) * 5.0) * 0.25


func _s_nope(t: float) -> float:
	return _lowpass(signf(sin(TAU * 150.0 * t)), 0.3) * exp(-t * 8.0) * 0.35


## 빨간 섬광: 날카롭게 '팅' 하는 금속음 — 지금 패링!
func _s_glint(t: float) -> float:
	var v := sin(TAU * 2960.0 * t) * 0.34 * exp(-t * 9.0)
	v += sin(TAU * 4440.0 * t) * 0.22 * exp(-t * 14.0)
	v += sin(TAU * 1480.0 * t) * 0.2 * exp(-t * 6.0)
	v += sin(TAU * 6100.0 * t) * 0.1 * exp(-t * 30.0)
	return v + _noise() * exp(-t * 120.0) * 0.6


## 노란 섬광: 낮게 울리는 '두웅' 경고음 — 피하세요!
func _s_glint_y(t: float) -> float:
	var trem := 0.75 + 0.25 * sin(TAU * 22.0 * t)
	var v := sin(TAU * 392.0 * t) * 0.34 * exp(-t * 4.0) * trem
	v += sin(TAU * 587.0 * t) * 0.22 * exp(-t * 5.0) * trem
	v += sin(TAU * 1760.0 * t) * 0.14 * exp(-t * 16.0)
	return v + _noise() * exp(-t * 90.0) * 0.5


## 패링 성공: 낮게 울리는 '쿵' + 긴 금속 울림
func _s_parry_heavy(t: float) -> float:
	var boom := sin(TAU * (95.0 - 40.0 * t) * t) * 0.6 * exp(-t * 5.0)
	boom += _lowpass(_noise(), 0.08) * 1.4 * exp(-t * 14.0)
	var ring := sin(TAU * 1240.0 * t) * 0.16 * exp(-t * 2.6)
	ring += sin(TAU * 1863.0 * t) * 0.1 * exp(-t * 3.4)
	ring += sin(TAU * 2790.0 * t) * 0.06 * exp(-t * 5.0)
	return clampf(boom + ring, -1.0, 1.0)


## 노란 강공격 기 모으기: 점점 높아지고 빨라지는 웅웅 소리
func _s_charge(t: float) -> float:
	var k := t / _dur
	var f := 110.0 + 330.0 * k * k
	var trem := 0.6 + 0.4 * sin(TAU * (6.0 + 24.0 * k) * t)
	var v := sin(TAU * f * t) * 0.3 + sin(TAU * f * 2.01 * t) * 0.14
	v += _lowpass(_noise(), 0.1 + 0.3 * k) * 0.35 * k
	return v * trem * minf(t * 6.0, 1.0) * (0.35 + 0.65 * k)


# ───────────────────────── 음량 (설정 창에서 조절, user://settings.cfg에 저장)

## 공격 경고음(섬광 '팅'/'두웅', 예고음, 기 모으기)은 따로 조절할 수 있게 "Cue" 버스로 보냅니다.
const CUE_SOUNDS := ["glint", "glint_y", "warn", "warn_spike", "charge"]
const SETTINGS_PATH := "user://settings.cfg"
const BUS_NAMES := {"Master": "전체 소리", "SFX": "효과음", "Cue": "공격 경고음"}

var vol := {"Master": 0.8, "SFX": 1.0, "Cue": 1.0}
var muted := false


func _setup_buses() -> void:
	for b in ["SFX", "Cue"]:
		if AudioServer.get_bus_index(b) < 0:
			AudioServer.add_bus()
			var i := AudioServer.bus_count - 1
			AudioServer.set_bus_name(i, b)
			AudioServer.set_bus_send(i, "Master")
	var cf := ConfigFile.new()
	if cf.load(SETTINGS_PATH) == OK:
		for b in vol.keys():
			vol[b] = clampf(float(cf.get_value("audio", b, vol[b])), 0.0, 1.0)
		muted = bool(cf.get_value("audio", "muted", false))
	_apply()


func _apply() -> void:
	for b in vol.keys():
		var i := AudioServer.get_bus_index(b)
		var v: float = vol[b]
		AudioServer.set_bus_volume_db(i, linear_to_db(maxf(v, 0.0001)))
		AudioServer.set_bus_mute(i, v <= 0.001 or (b == "Master" and muted))


## 음량 설정(0~1). 바로 적용하고 저장합니다.
func set_volume(bus: String, v: float) -> void:
	vol[bus] = clampf(v, 0.0, 1.0)
	_apply()
	save()


func set_muted(m: bool) -> void:
	muted = m
	_apply()
	save()


func save() -> void:
	var cf := ConfigFile.new()
	cf.load(SETTINGS_PATH)   # 다른 칸(game: 마우스 감도 · 화면 흔들림)은 그대로 둠
	for b in vol.keys():
		cf.set_value("audio", b, vol[b])
	cf.set_value("audio", "muted", muted)
	cf.save(SETTINGS_PATH)


## 패링 성공: 칼날끼리 부딪히는 '쨍' — 아주 짧은 고음 타격 + 밝은 금속 배음이 경쾌하게 울리다 사라짐
func _s_clash(t: float) -> float:
	var fs := [2380.0, 3710.0, 3752.0, 5190.0, 6940.0, 8830.0]
	var amps := [0.2, 0.19, 0.13, 0.13, 0.09, 0.06]
	var decs := [6.0, 7.5, 7.5, 11.0, 16.0, 24.0]
	var v := 0.0
	for i in fs.size():
		v += sin(TAU * float(fs[i]) * t) * float(amps[i]) * exp(-t * float(decs[i]))
	var n := _noise()
	var hp := n - _lowpass(n, 0.25)   # 고음만 남긴 잡음 = '챙' 하는 순간
	v += hp * exp(-t * 70.0) * 0.95
	v += sin(TAU * 1240.0 * t) * 0.1 * exp(-t * 14.0)
	# 미끄러지는 두 번째 '찡'(25ms 뒤)
	if t > 0.025:
		var t2 := t - 0.025
		v += sin(TAU * 4420.0 * t2) * 0.1 * exp(-t2 * 12.0)
	return clampf(v, -1.0, 1.0)


# 보스 포효: 낮게 으르렁거리는 톱니파 + 거친 숨소리, 점점 커졌다 사라짐
func _s_roar(t: float) -> float:
	var k := t / _dur
	var env := minf(t / 0.15, 1.0) * pow(1.0 - k, 1.4)
	var f := 72.0 + 26.0 * sin(TAU * 2.5 * t) + 30.0 * (1.0 - k)
	var saw := fmod(f * t, 1.0) * 2.0 - 1.0
	var growl := saw * (0.65 + 0.35 * sin(TAU * 31.0 * t))
	var breath := _lowpass(_noise(), 0.18) * 0.7
	return (_lowpass(growl, 0.2) * 0.75 + breath) * env * 0.9


# 그림자 걸음(사라졌다 나타남): 거꾸로 빨려 드는 바람 소리
func _s_vanish(t: float) -> float:
	var k := t / _dur
	var n := _noise()
	var hp := n - _lowpass(n, 0.05 + 0.4 * k)
	return hp * k * k * 0.8 * (1.0 if k < 0.92 else (1.0 - k) / 0.08)


# 단검이 돌바닥에 "탁" 박히는 소리: 날카로운 타격 + 짧고 낮은 울림 + 금속 떨림
func _s_stick(t: float) -> float:
	var crack := _noise() * exp(-t * 110.0) * 0.6
	var thump := sin(TAU * (190.0 - 120.0 * t) * t) * exp(-t * 28.0) * 0.55
	var ring := sin(TAU * 2350.0 * t) * exp(-t * 26.0) * 0.13 + sin(TAU * 3520.0 * t) * exp(-t * 34.0) * 0.07
	var wob := sin(TAU * 620.0 * t) * sin(TAU * 38.0 * t) * exp(-t * 18.0) * 0.12
	return crack + thump + ring + wob


## 최종 단검비: 단검이 하나 모일 때 '스링' (음높이를 올려 가며 재생)
func _s_shing(t: float) -> float:
	var v := sin(TAU * 3300.0 * t) * 0.22 * exp(-t * 16.0)
	v += sin(TAU * 4950.0 * t + sin(TAU * 31.0 * t) * 2.0) * 0.16 * exp(-t * 20.0)
	var n := _noise()
	v += (n - _lowpass(n, 0.35)) * 0.35 * exp(-t * 45.0) * minf(t / 0.004, 1.0)
	return v


## 최종 단검비를 막을 때마다: 묵직한 '쿵' + 날카로운 '챙' + 짧게 울리는 금속음(손맛)
func _s_block(t: float) -> float:
	var thump := sin(TAU * (150.0 - 160.0 * t) * t) * exp(-t * 22.0) * 0.55
	var n := _noise()
	var crack := (n - _lowpass(n, 0.3)) * exp(-t * 60.0) * 0.8
	var ring := sin(TAU * 2700.0 * t) * 0.2 * exp(-t * 10.0)
	ring += sin(TAU * 4130.0 * t) * 0.14 * exp(-t * 14.0)
	ring += sin(TAU * 1830.0 * t) * 0.12 * exp(-t * 8.0)
	return clampf(thump + crack + ring, -1.0, 1.0)


## 피날레 발사: 수많은 칼날이 한꺼번에 공기를 찢는 '쉬이익' + 땅이 울리는 낮은 '쿠웅'
func _s_volley(t: float) -> float:
	var k := t / _dur
	var boom := sin(TAU * (68.0 - 34.0 * minf(t, 0.6)) * t) * exp(-t * 3.2) * 0.75
	boom += sin(TAU * 41.0 * t) * exp(-t * 2.2) * 0.35
	var n := _noise()
	var rush := _lowpass(n, 0.05 + 0.25 * exp(-t * 4.0)) * exp(-t * 3.0) * 1.3
	var blades := 0.0
	for i in 5:
		var f := 2200.0 + 730.0 * i
		blades += sin(TAU * f * t + sin(TAU * (17.0 + i * 5.0) * t) * 3.0) * 0.045
	blades *= exp(-t * 5.0)
	var crack := _noise() * exp(-t * 40.0) * 0.45   # (_lowpass는 상태를 하나만 쓰므로 한 번만 부름)
	return clampf((boom + rush + blades + crack) * (1.0 - k * 0.3), -1.0, 1.0)
