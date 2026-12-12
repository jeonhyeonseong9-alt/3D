extends Node
## 효과음을 코드로 합성합니다(외부 음원 없음). Sfx.play("parry")

const RATE := 22050

var lib: Dictionary = {}
var pool: Array[AudioStreamPlayer] = []
var _lp := 0.0
var _dur := 1.0


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	for i in 14:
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


func _s_nope(t: float) -> float:
	return _lowpass(signf(sin(TAU * 150.0 * t)), 0.3) * exp(-t * 8.0) * 0.35
