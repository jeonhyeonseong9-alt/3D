using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ptc
{
    /// 유수 중 회피 성공(슬로우)의 집중 연출(사용자 2026-12-27 「진공상태가 될 것 같은 소리 · 주변이 집중될 것처럼 어두워져야」).
    /// 그림: 어둠이 바깥에서 플레이어 쪽으로 조여 듦(맵만 어두워짐. 플레이어 · 적 · 신호는 그대로) + 화면이 한 번 빨려 들고 살짝 당겨짐. 풀릴 때는 어둠이 바깥으로 물러남.
    /// 소리: 공기가 빨려 들다 뚝 끊기고 낮게 쿵 → 먹먹한 울림이 깔리고 다른 소리는 물속처럼 먹먹(공격 신호 소리는 또렷하게) → 풀릴 때 공기가 돌아옴.
    public class FocusFx : MonoBehaviour
    {
        const float FAR = 46f, IN = 0.2f, OUT = 0.45f, MUFFLE = 750f;
        static readonly int ID_AT = Shader.PropertyToID("_PtcFocus"), ID_R = Shader.PropertyToID("_PtcFocusR");

        /// 0 평소 ~ 1 완전히 집중
        public float K { get; private set; }
        GameMain m;
        Vignette vig; float vig0; LensDistortion lens;
        AudioLowPassFilter low; AudioSource hum, grind;
        float suck = 9f;   // 빨려 드는 느낌: 시작한 뒤 지난 시간
        bool was; int seen;

        public void Setup(GameMain main, VolumeProfile prof)
        {
            m = main;
            if (prof.TryGet(out vig)) vig0 = vig.intensity.value;
            if (!prof.TryGet(out lens)) lens = prof.Add<LensDistortion>(true);
            lens.active = false;
            var ear = m.cam.gameObject;
            low = ear.GetComponent<AudioLowPassFilter>(); if (!low) low = ear.AddComponent<AudioLowPassFilter>();
            low.cutoffFrequency = 22000f; low.enabled = false;
            hum = gameObject.AddComponent<AudioSource>();
            hum.playOnAwake = false; hum.loop = true; hum.spatialBlend = 0f; hum.volume = 0f; hum.bypassListenerEffects = true;
            hum.clip = Sfx.Clip("vac_hum");
            grind = gameObject.AddComponent<AudioSource>(); grind.playOnAwake = false; grind.loop = true; grind.spatialBlend = 0f; grind.volume = 0f; grind.clip = Sfx.Clip("grind");
            Apply(0f, FAR);
        }
        /// 짓눌림(GameMain.press): 어둠이 좁혀 들고 쇠가 갈리는 소리가 점점 커지고 높아짐
        void Pressing(float k)
        {
            Apply(Mathf.Clamp01(k * 4f), Mathf.Lerp(FAR, 8f, Mathf.Sqrt(k))); if (vig) vig.intensity.Override(Mathf.Lerp(vig0, 0.46f, k));
            grind.volume = Mathf.Lerp(0.25f, 0.95f, k) * Mathf.Clamp01(k * 8f) * Sfx.master; grind.pitch = Mathf.Lerp(0.78f, 1.2f, k); if (!grind.isPlaying) grind.Play();
        }
        bool pressed;

        void Update()
        {
            if (m == null || m.Paused) return;
            float rd = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool on = Flow.Slowing;
            if (seen != Flow.SlowSeq)
            {
                seen = Flow.SlowSeq;
                if (on) { suck = 0f; Sfx.Play("vac_in", 1f, was ? -4f : 1f); }
            }
            if (was && !on && m.state == "play") Sfx.Play("vac_out", 1f, -3f);
            was = on;
            if (K <= 0f && !on && m.press > 0f) { pressed = true; Pressing(m.press); return; }
            if (pressed) { pressed = false; grind.Stop(); Apply(0f, FAR); if (vig) vig.intensity.Override(vig0); }
            if (!on && K <= 0f && suck > 1f) return;
            K = Mathf.MoveTowards(K, on ? 1f : 0f, rd / (on ? IN : OUT));
            suck += rd;
            float e = G.Smooth(K);
            Apply(Mathf.Clamp01(K * 6f), FAR * (1f - e) * (1f - e));

            if (vig) vig.intensity.Override(Mathf.Lerp(vig0, 0.42f, e));
            // 한 번 안으로 빨려 들었다가 되돌아옴
            float s = suck < 0.12f ? suck / 0.12f : Mathf.Exp(-(suck - 0.12f) * 9f); s *= Settings.shake;
            lens.active = s > 0.01f;
            if (lens.active) { lens.intensity.Override(-0.34f * s); lens.scale.Override(1f + 0.12f * s); }

            low.enabled = e > 0.01f;
            low.cutoffFrequency = 22000f * Mathf.Pow(MUFFLE / 22000f, e);
            hum.volume = 0.6f * e * Sfx.master;
            if (e > 0f && !hum.isPlaying) hum.Play(); else if (e <= 0f && hum.isPlaying) hum.Stop();
        }

        /// r = 어둠의 안쪽 가장자리까지 거리(m)
        void Apply(float w, float r)
        {
            var p = m.player ? m.player.transform.position : Vector3.zero;
            Shader.SetGlobalVector(ID_AT, new Vector4(p.x, p.y, p.z, w)); Shader.SetGlobalFloat(ID_R, r);
        }

        void OnDestroy() { Shader.SetGlobalVector(ID_AT, Vector4.zero); }
    }
}
