using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 효과음을 코드로 합성합니다(외부 음원 없음). Godot 판 sfx.gd의 식을 그대로 옮김.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class Sfx : MonoBehaviour
    {
        const int RATE = 22050;
        static Sfx _i;
        readonly Dictionary<string, AudioClip> lib = new Dictionary<string, AudioClip>();
        readonly List<AudioSource> pool = new List<AudioSource>();
        float _lp, _dur;
        readonly System.Random rng = new System.Random(7);
        /// 슬로우 중 소리를 느리게(Godot AudioServer.playback_speed_scale)
        public static float speed = 1f;
        public static float master = Settings.DEF_VOLUME;

        public static Sfx I
        {
            get
            {
                if (_i == null) _i = new GameObject("Sfx").AddComponent<Sfx>();
                return _i;
            }
        }

        void Awake()
        {
            for (int i = 0; i < 26; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false; s.spatialBlend = 0f;
                pool.Add(s);
            }
            // 유수검 슬로우: 공기가 빨려 들다 뚝 끊기고 낮은 쿵 · 먹먹한 울림(이어 붙여도 매끈하게 정수 번 떨림) · 공기가 돌아옴
            lib["vac_in"] = Make("vac_in", 1.3f, t =>
            {
                const float CUT = 0.2f; float v = 0f;
                if (t < CUT) { float k = t / CUT; v = (Lowpass(Noise(), 0.55f - 0.42f * k) * 1.5f + Mathf.Sin(TAU * (520f - 1100f * t) * t) * 0.22f) * Mathf.Pow(k, 1.7f) * 1.5f; v = (float)Math.Tanh(v * 2.6f) * 0.95f; }
                else
                {
                    float q = t - CUT;
                    v = Mathf.Sin(TAU * (38f * q + 34f * (1f - Mathf.Exp(-q * 9f)) / 9f)) * Mathf.Exp(-q * 3.4f) * 0.95f * Mathf.Min(q / 0.004f, 1f);
                    v += Mathf.Sin(TAU * (105f * q + 75f * (1f - Mathf.Exp(-q * 12f)) / 12f)) * Mathf.Exp(-q * 4.5f) * 0.6f;   // 작은 스피커에서도 들리는 쿵
                    v += Lowpass(Noise(), 0.06f) * Mathf.Exp(-q * 3f) * 1.3f;   // 남은 공기
                    v = (float)Math.Tanh(v * 2.6f) * 0.95f;
                }
                return v;
            });
            lib["vac_hum"] = Make("vac_hum", 2f, t => (Mathf.Sin(TAU * 55f * t) * 0.3f + Mathf.Sin(TAU * 110f * t) * 0.24f + Mathf.Sin(TAU * 165f * t + 0.6f) * 0.17f + Mathf.Sin(TAU * 220.5f * t) * 0.12f + Mathf.Sin(TAU * 331f * t) * 0.05f) * (0.8f + 0.2f * Mathf.Sin(TAU * 1f * t)) + Mathf.Sin(TAU * 660f * t) * 0.02f * (1f - Mathf.Cos(TAU * 0.5f * t)), false);
            lib["vac_out"] = Make("vac_out", 0.55f, t => { float k = t / _dur; return Lowpass(Noise(), 0.04f + 0.5f * k * k) * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(k, 1.6f)), 2f) * 1.1f + Mathf.Sin(TAU * (90f + 160f * t) * t) * Mathf.Sin(Mathf.PI * k) * 0.22f; });
            lib["grind"] = Make("grind", 2f, t =>   // 대검이 짓누르는 소리(이어 붙임): 낮은 울림 + 갈리는 쇠
            {
                float low = Mathf.Sin(TAU * 58f * t) * 0.34f + Mathf.Sin(TAU * 87f * t + Mathf.Sin(TAU * 3f * t)) * 0.3f + Mathf.Sin(TAU * 131f * t) * 0.24f + Mathf.Sin(TAU * 196f * t) * 0.16f;
                float rough = 0.55f + 0.45f * Mathf.Sin(TAU * 13f * t + 2f * Mathf.Sin(TAU * 2f * t)), metal = Mathf.Sin(TAU * 523f * t + 3f * Mathf.Sin(TAU * 31f * t)) * 0.12f + Mathf.Sin(TAU * 781f * t + 2f * Mathf.Sin(TAU * 43f * t)) * 0.07f;
                return (float)Math.Tanh((low * (0.8f + 0.2f * rough) + (metal + Lowpass(Noise(), 0.35f) * 0.3f) * rough) * 3.4f) * 0.95f;
            }, false);
            lib["reso"] = Make("reso", 1.3f, t =>   // 공명파: 낮게 내려앉는 울림 + 큰 종의 여운
            {
                float boom = Mathf.Sin(TAU * (52f * t + 5f * (1f - Mathf.Exp(-t * 9f)))) * Mathf.Exp(-t * 3.2f), body = (Mathf.Sin(TAU * 131f * t) * 0.5f + Mathf.Sin(TAU * 197f * t) * 0.34f + Mathf.Sin(TAU * 311f * t) * 0.2f) * Mathf.Exp(-t * 2.6f) * (0.8f + 0.2f * Mathf.Sin(TAU * 6f * t));
                return (float)Math.Tanh((boom * 0.9f + body * 0.75f + Lowpass(Noise(), 0.3f) * Mathf.Exp(-t * 22f) * 1.2f) * 1.9f) * 0.9f;
            });
            AddRune();   // 룬 공격(RuneFx.cs)
            lib["swoosh"] = Make("swoosh", 0.16f, t => Lowpass(Noise(), 0.2f + 0.35f * t / _dur) * Mathf.Sin(Mathf.PI * t / _dur) * 0.7f);
            lib["slash"] = Make("slash", 0.16f, t => { float n = Noise(); float env = Mathf.Pow(Mathf.Sin(Mathf.PI * t / _dur), 2f); return (n - Lowpass(n, 0.12f + 0.3f * t / _dur)) * env * 0.55f; });
            lib["slash_big"] = Make("slash_big", 0.45f, t =>
            {
                float n = Noise();
                float env = t < 0.2f ? Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Min(t / 0.2f, 1f)), 2f) : 0f;
                float v = (n - Lowpass(n, 0.1f)) * env * 0.5f;
                v += Mathf.Sin(TAU * (70f - 30f * t) * t) * Mathf.Exp(-t * 7f) * 0.6f;
                v += Mathf.Sin(TAU * 2600f * t) * Mathf.Exp(-t * 12f) * 0.12f;
                return v;
            });
            lib["hit"] = Make("hit", 0.35f, t => Sweep(t, 320f, 70f, 0.25f) * Mathf.Exp(-t * 8f) * 0.9f + Lowpass(Noise(), 0.3f) * Mathf.Exp(-t * 25f) * 0.6f);
            lib["hit_enemy"] = Make("hit_enemy", 0.28f, t =>
            {
                float thump = Mathf.Sin(TAU * (130f - 60f * t) * t) * 0.55f * Mathf.Exp(-t * 18f);
                return Sweep(t, 420f, 110f, 0.12f) * Mathf.Exp(-t * 16f) * 0.6f + Noise() * Mathf.Exp(-t * 45f) * 0.45f + thump;
            });
            lib["warn"] = Make("warn", 0.22f, t => { float f = t < 0.1f ? 1175f : 1568f; return Mathf.Sin(TAU * f * t) * Mathf.Exp(-(t % 0.1f) * 16f) * 0.32f; });
            lib["warn_spike"] = Make("warn_spike", 0.34f, t => { float sq = Mathf.Sign(Mathf.Sin(TAU * 196f * t)); float gate = (t % 0.17f) < 0.12f ? 1f : 0f; return Lowpass(sq, 0.25f) * gate * 0.35f; });
            lib["pop"] = Make("pop", 0.3f, t => Sweep(t, 300f, 1400f, 0.12f) * Mathf.Exp(-t * 10f) * 0.45f + Noise() * Mathf.Exp(-t * 35f) * 0.35f);
            lib["dash"] = Make("dash", 0.18f, t => Lowpass(Noise(), 0.12f) * Mathf.Exp(-t * 14f) * 0.9f);
            lib["smash"] = Make("smash", 0.3f, t => Mathf.Sin(TAU * 85f * t) * Mathf.Exp(-t * 10f) * 0.7f + Lowpass(Noise(), 0.15f) * Mathf.Exp(-t * 14f) * 0.6f);
            lib["glint"] = Make("glint", 0.6f, t =>
            {
                float v = Mathf.Sin(TAU * 2960f * t) * 0.34f * Mathf.Exp(-t * 9f);
                v += Mathf.Sin(TAU * 4440f * t) * 0.22f * Mathf.Exp(-t * 14f);
                v += Mathf.Sin(TAU * 1480f * t) * 0.2f * Mathf.Exp(-t * 6f);
                v += Mathf.Sin(TAU * 6100f * t) * 0.1f * Mathf.Exp(-t * 30f);
                return v + Noise() * Mathf.Exp(-t * 120f) * 0.6f;
            });
            lib["glint_y"] = Make("glint_y", 0.7f, t =>
            {
                float trem = 0.75f + 0.25f * Mathf.Sin(TAU * 22f * t);
                float v = Mathf.Sin(TAU * 392f * t) * 0.34f * Mathf.Exp(-t * 4f) * trem;
                v += Mathf.Sin(TAU * 587f * t) * 0.22f * Mathf.Exp(-t * 5f) * trem;
                v += Mathf.Sin(TAU * 1760f * t) * 0.14f * Mathf.Exp(-t * 16f);
                return v + Noise() * Mathf.Exp(-t * 90f) * 0.5f;
            });
            lib["charge"] = Make("charge", 1.5f, t =>
            {
                float k = t / _dur;
                float f = 110f + 330f * k * k;
                float trem = 0.6f + 0.4f * Mathf.Sin(TAU * (6f + 24f * k) * t);
                float v = Mathf.Sin(TAU * f * t) * 0.3f + Mathf.Sin(TAU * f * 2.01f * t) * 0.14f;
                v += Lowpass(Noise(), 0.1f + 0.3f * k) * 0.35f * k;
                return v * trem * Mathf.Min(t * 6f, 1f) * (0.35f + 0.65f * k);
            });
            float[] fs = { 2380f, 3710f, 3752f, 5190f, 6940f, 8830f };
            float[] amps = { 0.2f, 0.19f, 0.13f, 0.13f, 0.09f, 0.06f };
            float[] decs = { 6f, 7.5f, 7.5f, 11f, 16f, 24f };
            lib["click"] = Make("click", 0.06f, t => Mathf.Sin(TAU * 1800f * t) * Mathf.Exp(-t * 60f) * 0.4f);
            lib["door"] = Make("door", 1f, t =>
            {
                float v = Lowpass(Noise(), 0.04f) * 2.2f * Mathf.Min(t * 8f, 1f) * Mathf.Exp(-t * 2.5f);
                if (t > 0.8f) v += Mathf.Sin(TAU * 180f * t) * Mathf.Exp(-(t - 0.8f) * 25f) * 0.4f;
                return v;
            });
            lib["pickup"] = Make("pickup", 0.5f, t => { int i = Mathf.Min((int)(t / 0.07f), 3); float f = PICKUP_NOTES[i]; return Mathf.Sin(TAU * f * t) * Mathf.Exp(-(t - i * 0.07f) * 6f) * 0.3f; });
            lib["goal"] = Make("goal", 1.2f, t => { int i = Mathf.Min((int)(t / 0.11f), 5); float f = GOAL_NOTES[i]; float lt = t - i * 0.11f; float dec = i == 5 ? 3f : 9f; return (Mathf.Sin(TAU * f * t) + 0.3f * Mathf.Sin(TAU * f * 2f * t)) * Mathf.Exp(-lt * dec) * 0.28f; });
            lib["roar"] = Make("roar", 1.5f, Roar);
            lib["stun"] = Make("stun", 1.1f, t => { int i = Mathf.Min((int)(t / 0.09f), 3); float f = STUN_NOTES[i]; float lt = t - i * 0.09f; return (Mathf.Sin(TAU * f * t) + 0.4f * Mathf.Sin(TAU * f * 1.5f * t)) * Mathf.Exp(-lt * (i < 3 ? 8f : 3f)) * 0.22f; });
            // 녹타 단검비 · 최종 단검비
            lib["shing"] = Make("shing", 0.22f, t => { float v = Mathf.Sin(TAU * 3300f * t) * 0.22f * Mathf.Exp(-t * 16f) + Mathf.Sin(TAU * 4950f * t + Mathf.Sin(TAU * 31f * t) * 2f) * 0.16f * Mathf.Exp(-t * 20f); float n = Noise(); return v + (n - Lowpass(n, 0.35f)) * 0.35f * Mathf.Exp(-t * 45f) * Mathf.Min(t / 0.004f, 1f); });
            lib["block"] = Make("block", 0.42f, t =>
            {
                float thump = Mathf.Sin(TAU * (150f - 160f * t) * t) * Mathf.Exp(-t * 22f) * 0.55f;
                float n = Noise();
                float crack = (n - Lowpass(n, 0.3f)) * Mathf.Exp(-t * 60f) * 0.8f;
                float ring = Mathf.Sin(TAU * 2700f * t) * 0.2f * Mathf.Exp(-t * 10f) + Mathf.Sin(TAU * 4130f * t) * 0.14f * Mathf.Exp(-t * 14f) + Mathf.Sin(TAU * 1830f * t) * 0.12f * Mathf.Exp(-t * 8f);
                return Mathf.Clamp(thump + crack + ring, -1f, 1f);
            });
            lib["volley"] = Make("volley", 1.6f, t =>
            {
                float k = t / _dur;
                float boom = Mathf.Sin(TAU * (68f - 34f * Mathf.Min(t, 0.6f)) * t) * Mathf.Exp(-t * 3.2f) * 0.75f + Mathf.Sin(TAU * 41f * t) * Mathf.Exp(-t * 2.2f) * 0.35f;
                float rush = Lowpass(Noise(), 0.05f + 0.25f * Mathf.Exp(-t * 4f)) * Mathf.Exp(-t * 3f) * 1.3f;
                float blades = 0f;
                for (int i = 0; i < 5; i++) blades += Mathf.Sin(TAU * (2200f + 730f * i) * t + Mathf.Sin(TAU * (17f + i * 5f) * t) * 3f) * 0.045f;
                blades *= Mathf.Exp(-t * 5f);
                float crack = Noise() * Mathf.Exp(-t * 40f) * 0.45f;
                return Mathf.Clamp((boom + rush + blades + crack) * (1f - k * 0.3f), -1f, 1f);
            });
            lib["bell"] = Make("bell", 1.6f, t => { const float f = 523f; return Mathf.Sin(TAU * f * t) * 0.3f * Mathf.Exp(-t * 2f) + Mathf.Sin(TAU * f * 2f * t) * 0.2f * Mathf.Exp(-t * 3f) + Mathf.Sin(TAU * f * 2.76f * t) * 0.16f * Mathf.Exp(-t * 4.5f) + Mathf.Sin(TAU * f * 5.4f * t) * 0.1f * Mathf.Exp(-t * 8f) + Noise() * Mathf.Exp(-t * 80f) * 0.4f; });
            lib["break"] = Make("break", 0.8f, t => { float v = Noise() * Mathf.Exp(-t * 7f) * 0.4f; for (int i = 0; i < 4; i++) v += Mathf.Sin(TAU * BREAK_F[i] * t) * 0.12f * Mathf.Exp(-t * (6f + i * 3f)); return v + Mathf.Sin(TAU * 90f * t) * Mathf.Exp(-t * 12f) * 0.4f; });
            lib["arrow"] = Make("arrow", 0.25f, t => Mathf.Sin(TAU * (240f - 60f * t) * t) * Mathf.Exp(-t * 18f) * 0.5f + Mathf.Sin(TAU * 960f * t) * Mathf.Exp(-t * 30f) * 0.15f + Noise() * Mathf.Exp(-t * 70f) * 0.3f);
            lib["nope"] = Make("nope", 0.2f, t => Lowpass(Mathf.Sign(Mathf.Sin(TAU * 150f * t)), 0.3f) * Mathf.Exp(-t * 8f) * 0.35f);
            lib["vanish"] = Make("vanish", 0.28f, t => { float k = t / _dur; float n = Noise(); float hp = n - Lowpass(n, 0.05f + 0.4f * k); return hp * k * k * 0.8f * (k < 0.92f ? 1f : (1f - k) / 0.08f); });
            lib["heal"] = Make("heal", 0.6f, t =>
            {
                int i = Mathf.Min((int)(t / 0.08f), 3);
                float f = HEAL_NOTES[i];
                return Mathf.Sin(TAU * f * t) * Mathf.Exp(-(t - i * 0.08f) * 5f) * 0.25f;
            });
            lib["clash"] = Make("clash", 0.8f, t =>
            {
                float v = 0f;
                for (int i = 0; i < fs.Length; i++) v += Mathf.Sin(TAU * fs[i] * t) * amps[i] * Mathf.Exp(-t * decs[i]);
                float n = Noise();
                v += (n - Lowpass(n, 0.25f)) * Mathf.Exp(-t * 70f) * 0.95f;
                v += Mathf.Sin(TAU * 1240f * t) * 0.1f * Mathf.Exp(-t * 14f);
                if (t > 0.025f) { float t2 = t - 0.025f; v += Mathf.Sin(TAU * 4420f * t2) * 0.1f * Mathf.Exp(-t2 * 12f); }
                return Mathf.Clamp(v, -1f, 1f);
            });
        }

        const float TAU = Mathf.PI * 2f;
        static readonly float[] HEAL_NOTES = { 784f, 988f, 1175f, 1568f };
        /// 보스 포효: 톱니파 으르렁 + 숨소리(필터 둘을 따로 둠)
        float Roar(float t)
        {
            float k = t / _dur;
            float env = Mathf.Min(t / 0.15f, 1f) * Mathf.Pow(1f - k, 1.4f);
            float f = 72f + 26f * Mathf.Sin(TAU * 2.5f * t) + 30f * (1f - k);
            float saw = ((f * t) % 1f) * 2f - 1f;
            float growl = saw * (0.65f + 0.35f * Mathf.Sin(TAU * 31f * t));
            _lpA += (growl - _lpA) * 0.2f;
            _lpB += (Noise() - _lpB) * 0.18f;
            return (_lpA * 0.75f + _lpB * 0.7f) * env * 0.9f;
        }
        float _lpA, _lpB;

        static readonly float[] STUN_NOTES = { 1568f, 1319f, 1047f, 784f };
        static readonly float[] PICKUP_NOTES = { 1047f, 1319f, 1568f, 2093f }, GOAL_NOTES = { 523f, 659f, 784f, 1047f, 784f, 1047f }, BREAK_F = { 2900f, 3700f, 4600f, 5300f };
        float Noise() => (float)rng.NextDouble() * 2f - 1f;
        float Lowpass(float x, float k) { _lp += (x - _lp) * k; return _lp; }

        float Sweep(float t, float f0, float f1, float d)
        {
            float tt = Mathf.Min(t, d);
            return Mathf.Sin(TAU * (f0 * tt + (f1 - f0) * tt * tt / (2f * d) + f1 * Mathf.Max(t - d, 0f)));
        }

        AudioClip Make(string name, float dur, Func<float, float> f, bool fade = true)
        {
            _lp = 0f; _dur = dur;
            int n = (int)(dur * RATE);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / RATE;
                float tail = fade ? Mathf.Clamp01((dur - t) / 0.02f) : 1f;
                data[i] = Mathf.Clamp(f(t) * tail, -1f, 1f) * 0.915f;
            }
            var c = AudioClip.Create(name, n, 1, RATE, false);
            c.SetData(data, 0);
            return c;
        }

        /// 일시정지(AudioListener.pause) 중에도 들리는 소리(설정 창 미리 듣기)
        public static void PlayNow(string sound, float pitch = 1f, float volDb = 0f) => Play(sound, pitch, volDb, true);

        public static AudioClip Clip(string sound) => I != null && I.lib.TryGetValue(sound, out var c) ? c : null;
        /// 유수검 슬로우로 먹먹해져도 또렷하게 들려야 하는 소리: 공격 신호 · 슬로우 소리
        static bool Clear(string s) => s.StartsWith("glint") || s.StartsWith("warn") || s.StartsWith("vac");

        public static void Play(string sound, float pitch = 1f, float volDb = 0f) => Play(sound, pitch, volDb, false);

        static void Play(string sound, float pitch, float volDb, bool ignorePause)
        {
            var s = I;
            if (s == null) return;
            if (!s.lib.TryGetValue(sound, out var clip)) return;
            AudioSource src = s.pool[0];
            foreach (var p in s.pool) if (!p.isPlaying) { src = p; break; }
            src.clip = clip;
            src.pitch = sound.StartsWith("vac") ? pitch : pitch * speed;
            src.bypassListenerEffects = Clear(sound);
            src.volume = Mathf.Pow(10f, volDb / 20f) * master;
            src.ignoreListenerPause = ignorePause;
            src.Play();
        }
    }
}
