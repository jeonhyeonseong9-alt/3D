using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 귀환 패링: 받아친 공격을 칼에 모았다가 한 번에 터뜨림(사용자 2026-12-28).
    /// 받는 순간 = 진짜 패링만 한 멈칫 · 슬로우 · 줌 · 번쩍임 → 칼끝에 민트 불덩이가 부풂 → 칼을 휘두르며 뒤 룬이 터짐.
    /// 플레이어의 움직임은 막지 않음(도중에 패링 · 회피 · 평타를 해도 룬은 그대로 터짐). 글자는 띄우지 않음.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class RuneCatch : MonoBehaviour
    {
        public const float GATHER = 0.2f;   // 게임 시간(슬로우 속이라 실제로는 0.35초쯤)
        static readonly Color MINT = G.C("5ff0c4"), MINT_D = G.C("16a08c"), DEEP = G.C("0f6f86");
        static RuneCatch now;
        static GameMain M => GameMain.I;

        struct One { public List<Rune.Step> steps; public int at, n; public float k; public Enemy to; }
        readonly List<One> load = new List<One>();
        Player p; Transform orb; Material mat; float t, fx; int n;

        public static void Clear() { if (now) Destroy(now.gameObject); now = null; }

        /// 돌아온 공격 하나를 받음. 거의 함께 온 것들(다중 귀환)은 한 번에 모임
        public static void Add(Player pl, List<Rune.Step> steps, int next, float k, int n, Enemy to, Vector3 at)
        {
            bool first = now == null; float up = 1f + 0.16f * (n - 1);   // 이어 받을수록 높고 크게
            if (first)
            {
                now = new GameObject("runecatch").AddComponent<RuneCatch>(); now.p = pl;
                now.mat = Toon.Mat(MINT, true, 2.2f);
                now.orb = Toon.AddMat(now.transform, Toon.Sphere(0.2f, 16), now.mat, Vector3.zero).transform; now.orb.localScale = Vector3.one * 0.01f;
                pl.RuneWind();
                Sfx.Play("clash", 1.18f * up, n); Sfx.Play("rune_gather", 1f, 1f);
                CartoonFx.Halo(at, 2.4f * up, 0.42f, Fx.C_WHITE, MINT, MINT_D, 0, 0.04f); CartoonFx.Star(at, 1.8f * up, 0.36f, 11, Fx.C_WHITE, MINT, MINT_D, 1);
                CartoonFx.Glint(at, 1.1f, MINT);
                Fx.ImpactLines(at, new Color(0.8f, 1f, 0.94f, 0.9f), 2.6f);
                Fx.Ring(pl.transform.position + Vector3.up * 0.1f, MINT, 3.8f, true);
                M.hud.FlashParry(0.5f); M.HitFeel(0.5f, 0.08f); M.FovKick(0.6f); M.Slowmo(1f);
            }
            else { Sfx.Play("clash", 1.35f, -5f); CartoonFx.Star(at, 1f, 0.26f, 8, Fx.C_WHITE, MINT, MINT_D, 1); }
            Fx.Burst(at, MINT, first ? 16 : 6, 8f, 0.06f, 0.45f);
            now.load.Add(new One { steps = steps, at = next, k = k, n = n, to = to });
            now.n = Mathf.Max(now.n, n);
        }

        /// 칼끝(모이는 자리)
        public static Vector3 Point(Player p) => p.BladeTip;

        void LateUpdate()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            if (M.state != "play" && M.state != "cleared") { Clear(); return; }
            t += dt; float k = Mathf.Clamp01(t / GATHER);
            var at = Point(p);
            orb.position = at; orb.localScale = Vector3.one * (Mathf.Lerp(0.3f, 1.6f + 0.35f * n, k * k) + 0.12f * Mathf.Sin(t * 90f));
            p.RuneGlow(MINT, 2f + 5f * k);
            fx -= dt; if (fx <= 0f) { fx = 0.012f; Fx.Converge(at, MINT, 1.9f); }
            if (t >= GATHER) Release(at);
        }

        void Release(Vector3 at)
        {
            now = null;
            p.RuneSwing();
            var f = p.Forward; var c = p.Chest + f * 1.1f; bool last = n >= RuneShot.RALLY; float big = last ? 1.7f : 1f;
            CartoonFx.Halo(c, 2.7f * big, 0.34f, Fx.C_WHITE, MINT, DEEP, 0, 0.03f); CartoonFx.Star(c, 1.9f * big, 0.26f, 13, Fx.C_WHITE, MINT, DEEP, 1);
            CartoonFx.Cut(c, 0.5f, 3.4f * big, 0.28f, Fx.C_WHITE, MINT, DEEP);
            CartoonFx.Smoke(p.transform.position + Vector3.up * 0.3f - f * 0.3f, 0.9f, Fx.C_WHITE, G.C("bff5e6"));
            Fx.Burst(c, MINT, 20, 11f, 0.07f, 0.5f);
            Sfx.Play("slash_big", 1.15f, -1f); Sfx.Play("rune_burst", last ? 0.8f : 1f, last ? 5f : 2f);
            if (last) { Fx.Ring(p.transform.position + Vector3.up * 0.1f, MINT, 6f, true); Fx.ImpactLines(c, new Color(0.8f, 1f, 0.94f, 0.9f), 4f); }
            M.HitFeel(last ? 0.8f : 0.45f, last ? 0.1f : 0.05f);
            if (load.Count > 0) Carrier.Fire(Rune.LIST[load[0].steps[load[0].at].atk].color, 0.09f);
            int ep = Rune.epoch;
            foreach (var o in load) Tw.Run(M, 0.01f, null, () => { if (Rune.epoch == ep) RuneShot.Launch(o.steps, o.at, RuneShot.Nest(p), null, o.k * RuneShot.RallyK(o.n)); }, 0.09f);   // 휘두른 칼 다음 박자에 운반체 자리에서 나감
            if (!last)   // 받은 공을 칼로 쳐서 되날림. 다중으로 함께 받은 것은 하나로 뭉침
            {
                float sum = 0f, max = 0f; foreach (var o in load) { sum += o.k; max = Mathf.Max(max, o.k); }
                var q = load[0]; int nn = n; float root = Mathf.Max(max, Mathf.Min(sum, 1.5f));
                Tw.Run(M, 0.01f, null, () => { if (Rune.epoch == ep && p) RuneShot.Again(q.steps, q.at - 1, Point(p), root, nn, q.to); }, 0.05f);
            }
            Destroy(gameObject);
        }

        void OnDestroy() { if (now == this) now = null; if (p) p.RuneGlow(MINT, -1f); }
    }

    public partial class Player
    {
        public Vector3 BladeTip => bladeRoot.TransformPoint(new Vector3(0f, 1.05f, 0f));
        bool Free => atkT < 0f && !parryOn && dodgeT <= 0f && staggerT <= 0f && chargeT < 0f;
        /// 받은 공격을 칼에 모으는 자세(칼을 뒤로 당김) → 휘두르기. 다른 동작 중이면 그 동작을 그대로 둠
        public void RuneWind() { if (atkT < 0f) Pose(new Vector3(0f, -1.15f, 0f), new Vector3(-0.35f, 0f, -0.75f), 0.09f); }
        public void RuneSwing() { if (!Free) return; Pose(new Vector3(0f, 1.05f, 0f), new Vector3(-1.35f, 0f, 0.55f), 0.07f); Tw.Run(this, 0.01f, null, () => { if (Free) Pose(REST_SWING, REST_SWORD, 0.2f); }, 0.3f); }
        /// 음수 = 원래 빛으로
        public void RuneGlow(Color c, float e) { if (e < 0f) SetBladeGlow(GlowCol, empowered ? 2.6f : 0f); else SetBladeGlow(c, e); }
    }
}
