using UnityEngine;

namespace Ptc
{
    /// 룬 공격의 모습(카툰 이펙트와 같은 납작한 3단 색 + 얇은 잉크). 적 신호(빨강 · 노랑)를 가리지 않게 짧고 작게.
    public partial class RuneShot
    {
        static readonly Color F1 = G.C("ff9a3d"), F2 = G.C("e8407a"), S1 = G.C("c9ccff"), S2 = G.C("6a5cf0"), B1 = G.C("8fe6ff"), B2 = G.C("4a6bff");
        Transform model;

        void Build()
        {
            model = Toon.Node(transform, "m", Vector3.zero).transform; model.localScale = Vector3.one * size;
            if (fire) { Toon.Add(model, Toon.Sphere(0.2f, 14), F1, Vector3.zero, true, 1.3f); Toon.Add(model, Toon.Sphere(0.11f, 10), Fx.C_YELLOW, new Vector3(0f, 0.06f, 0.13f), false, 1.6f); }
            else
            {
                var bl = Toon.Add(model, Toon.Cyl(0f, 0.11f, 0.95f, 4), G.C("f2f3ff"), new Vector3(0f, 0f, 0.35f), true, 0.7f).transform;
                bl.localRotation = Quaternion.Euler(90f, 0f, 0f); bl.localScale = new Vector3(1f, 1f, 0.4f);
                Toon.Add(model, Toon.Box(new Vector3(0.36f, 0.08f, 0.09f)), G.C("ffd45c"), new Vector3(0f, 0f, -0.14f), true, 0.3f);
                Toon.Add(model, Toon.Box(new Vector3(0.08f, 0.07f, 0.26f)), G.C("8a6bd8"), new Vector3(0f, 0f, -0.3f));
            }
            foreach (var r in GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            transform.rotation = Quaternion.LookRotation(dir);
        }

        void Recolor() { var m = Toon.Mat(MINT, true, 1.6f); foreach (var r in GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = m; }

        void Look(float dt)
        {
            spin += dt * (back ? 1100f : fire ? 500f : 0f);
            transform.rotation = Quaternion.LookRotation(dir, Mathf.Abs(dir.y) < 0.95f ? Vector3.up : Vector3.right);
            model.localRotation = back && !fire ? Quaternion.Euler(0f, spin, 0f) : Quaternion.Euler(0f, 0f, spin);   // 돌아오는 칼은 빙글빙글
        }

        void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return;
            CartoonFx.FlyTrail(ref trail, transform.position, dir, (back ? 2.6f : fire ? 1.3f : 2.1f) * Mathf.Sqrt(size), (back ? 0.36f : fire ? 0.24f : 0.15f) * size, back ? MINT : fire ? F1 : S1, back ? MINT_D : fire ? F2 : S2);
        }

        public static void CastFx(Vector3 at, Color c)
        {
            CartoonFx.Halo(at, 1.5f, 0.3f, Fx.C_WHITE, c, S2, 0, 0.02f);
            Fx.Burst(at, c, 8, 6f, 0.06f, 0.3f);
        }

        static void Pierce(Enemy e, float k)
        {
            var at = Aim(e);
            CartoonFx.Cut(at, Random.Range(-0.5f, 0.5f), (Far(e) ? 7f : 2.7f) * k, 0.26f, Fx.C_WHITE, S1, S2);
            CartoonFx.Star(at, (Far(e) ? 3f : 1.1f) * k, 0.24f, 8, Fx.C_WHITE, S1, S2, 1); Fx.Burst(at, S1, 7, 8f, 0.05f, 0.35f);
            Sfx.Play("slash", 1.2f, -2f);
        }

        static void BoomFx(Vector3 c, float k)
        {
            CartoonFx.Star(c, 1.6f * k, 0.3f, 10, Fx.C_WHITE, F1, F2, 0);
            CartoonFx.Halo(c, 2.3f * k, 0.32f, Fx.C_WHITE, Fx.C_YELLOW, F1, 1, 0.03f);
            CartoonFx.Smoke(c, 0.7f * k, Fx.C_WHITE, G.C("ffc9b0"));
            Fx.Burst(c, F1, 8, 6f * Mathf.Sqrt(k), 0.07f, 0.4f);
            Sfx.Play("rune_boom", Random.Range(0.94f, 1.08f) / Mathf.Sqrt(k), k > 1.3f ? 2f : k < 0.7f ? -6f : 0f);
        }

        /// 번개: 꺾인 줄기 + 바닥 별
        static void BoltFx(Vector3 g, float k, bool air)
        {
            float h = (air ? 5f : 7f) * Mathf.Sqrt(k); var a = g + new Vector3(Random.Range(-0.8f, 0.8f), h, Random.Range(-0.8f, 0.8f)); const int N = 5;
            for (int i = 1; i <= N; i++)
            {
                float u = i / (float)N; var o = Random.insideUnitSphere * 0.55f * Mathf.Sqrt(k) * (1f - u); o.y *= 0.4f;
                var b = Vector3.Lerp(g + Vector3.up * h, g, u) + o;
                CartoonFx.BoltSeg(a, b + (b - a).normalized * 0.12f, 0.46f * Mathf.Sqrt(k), B1, B2); a = b;
            }
            CartoonFx.Star(g + Vector3.up * 0.25f, 1.1f * k, 0.24f, 8, Fx.C_WHITE, B1, B2, 1);
            if (!air) { CartoonFx.GroundRing(g, B1, (k > 1.3f ? 1.3f : 0.9f) * k); if (k > 1.3f) CartoonFx.Crack(g, 1.4f * k, 0.6f); }
            Fx.Burst(g + Vector3.up * 0.3f, B1, 6, 6f, 0.05f, 0.3f);
            Sfx.Play("rune_zap", Random.Range(0.92f, 1.1f) / Mathf.Sqrt(k), k > 1.3f ? 1f : k < 0.7f ? -6f : -2f);
        }
    }

    public partial class CartoonFx
    {
        /// 번개 한 마디
        internal static void BoltSeg(Vector3 a, Vector3 b, float halfW, Color main, Color deep)
        {
            var it = Draw(STREAK, a, halfW, 0.3f, Fx.C_WHITE, main, deep, 2);
            StreakTo(it, a, b, halfW, 0f); it.held = 0f;
        }
    }

    public partial class Sfx
    {
        void AddRune()
        {
            lib["rune_fire"] = Make("rune_fire", 0.4f, t => { float k = t / _dur; return Lowpass(Noise(), 0.1f + 0.25f * (1f - k)) * Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.6f)) * 1.3f + Mathf.Sin(TAU * (190f - 120f * t) * t) * Mathf.Exp(-t * 11f) * 0.4f; });
            lib["rune_boom"] = Make("rune_boom", 0.45f, t => (float)System.Math.Tanh((Mathf.Sin(TAU * (105f - 70f * t) * t) * Mathf.Exp(-t * 9f) + Lowpass(Noise(), 0.28f) * Mathf.Exp(-t * 13f) * 1.4f) * 1.5f) * 0.8f);
            lib["rune_gather"] = Make("rune_gather", 0.42f, t => { float k = t / _dur; return (Mathf.Sin(TAU * (260f + 520f * k * k) * t) * 0.35f + Mathf.Sin(TAU * (391f + 780f * k * k) * t) * 0.2f + Lowpass(Noise(), 0.06f + 0.4f * k) * 0.7f) * k * Mathf.Clamp01((1f - k) * 14f); });
            lib["rune_burst"] = Make("rune_burst", 0.6f, t => (float)System.Math.Tanh((Mathf.Sin(TAU * (92f - 48f * t) * t) * Mathf.Exp(-t * 6f) * 1.3f + Lowpass(Noise(), 0.35f) * Mathf.Exp(-t * 16f) * 1.6f + (Mathf.Sin(TAU * 1180f * t) + Mathf.Sin(TAU * 1770f * t) * 0.6f) * Mathf.Exp(-t * 9f) * 0.22f) * 1.6f) * 0.85f);
            lib["rune_zap"] = Make("rune_zap", 0.38f, t =>
            {
                float n = Noise(), hp = n - Lowpass(n, 0.35f), gate = Mathf.Sin(TAU * 47f * t + 5f * Mathf.Sin(TAU * 19f * t)) > -0.2f ? 1f : 0.25f;
                return Mathf.Clamp(hp * gate * Mathf.Exp(-t * 14f) * 0.9f + Mathf.Sin(TAU * (900f - 1500f * t) * t) * Mathf.Exp(-t * 22f) * 0.35f + Mathf.Sin(TAU * 78f * t) * Mathf.Exp(-t * 10f) * 0.6f, -1f, 1f);
            });
        }
    }
}
