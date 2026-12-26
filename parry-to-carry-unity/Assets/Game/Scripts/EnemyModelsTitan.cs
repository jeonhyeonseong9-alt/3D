using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 보스 라메스의 거신 모습: 밤하늘빛 몸에 황금 가면을 쓴 고양이 파라오. 허리 아래는 모래에 잠겨 있음. 앞 = +z.
    /// 몸은 1배 = 관 끝까지 약 2.4. 손과 대검은 미터 단위(손은 손바닥 너비가 1)로 따로 만들고, RamesGod이 자리와 자세를 정함.
    public static partial class EnemyModels
    {
        public static readonly Color T_NIGHT = G.C("2b3880"), T_NIGHT2 = G.C("3a4da0"), T_LAPIS = G.C("2140a0"), T_GOLD = G.C("eea03c"), T_GOLD2 = G.C("b5682c"), T_PALE = G.C("ffd996"), T_SUN = G.C("ff8f33"), T_TEAL = G.C("37b5a8");

        /// 마디가 있는 큰 손. +z = 손가락 쪽, +y = 손등, 엄지 쪽 = th * x (오른손은 -1)
        public class GodHand
        {
            public Transform t; public float th; readonly Transform[,] j = new Transform[4, 3]; readonly Transform[] thumb = new Transform[2]; public Vector3 pose = OPEN, to = OPEN; float tuck, tuckTo; public Material gem;
            public static readonly Vector3 OPEN = new Vector3(6f, 9f, 7f), FIST = new Vector3(78f, 96f, 62f), GRIP = new Vector3(46f, 86f, 74f), ARCH = new Vector3(24f, 34f, 22f), LIMP = new Vector3(14f, 26f, 20f), CLAW = new Vector3(-14f, 48f, 40f);
            public static readonly Vector3 HOLD = new Vector3(0f, -0.28f, 0.36f);   // 쥔 자루의 가운데
            public void Pose(Vector3 p) { to = p; tuckTo = p == FIST || p == GRIP ? 1f : p == ARCH ? 0.25f : 0f; }
            public void Step(float dt)
            {
                float k = 1f - Mathf.Exp(-13f * dt); pose = Vector3.Lerp(pose, to, k); tuck = Mathf.Lerp(tuck, tuckTo, k);
                for (int f = 0; f < 4; f++) { float w = 1f + (f - 1.5f) * 0.05f; j[f, 0].localRotation = Quaternion.Euler(pose.x * w, (f - 1.5f) * -th * 4f * (1f - tuck), 0); j[f, 1].localRotation = Quaternion.Euler(pose.y, 0, 0); j[f, 2].localRotation = Quaternion.Euler(pose.z, 0, 0); }
                thumb[0].localRotation = Quaternion.Euler(Mathf.Lerp(12f, 58f, tuck), th * Mathf.Lerp(52f, 22f, tuck), 0); thumb[1].localRotation = Quaternion.Euler(Mathf.Lerp(8f, 26f, tuck), th * Mathf.Lerp(-12f, -58f, tuck), 0);
            }
            public static GodHand Make(Transform parent, float th, List<Material> glow)
            {
                var h = new GodHand { th = th, t = Toon.Node(parent, "godHand", Vector3.zero).transform }; var t = h.t;
                Tube(t, "tt_palm", T_NIGHT, true, new[] { V(0, 0, -0.62f), V(0, 0, -0.5f), V(0, 0, -0.16f), V(0, 0.02f, 0.22f), V(0, 0.01f, 0.4f), V(0, 0, 0.46f) }, new[] { R(0.25f, 0.18f), R(0.29f, 0.2f), R(0.43f, 0.215f), R(0.485f, 0.2f), R(0.43f, 0.15f), R(0.2f, 0.06f) }, 30);
                float[] fx = { 0.345f, 0.118f, -0.112f, -0.33f }, fl = { 0.95f, 1.06f, 1f, 0.82f };
                for (int f = 0; f < 4; f++)
                {
                    var p = t; float L = 0f; int ff = f;
                    for (int s = 0; s < 3; s++)
                    {
                        float len = (s == 0 ? 0.36f : s == 1 ? 0.27f : 0.24f) * fl[f], r = 0.116f - s * 0.012f; var n = h.j[f, s] = Toon.Node(p, "joint", s == 0 ? V(fx[f] * th, 0.02f, 0.37f) : V(0, 0, L)).transform; L = len; p = n;
                        Tube(n, "tt_f" + f + s, s == 2 ? T_GOLD : T_NIGHT, true, s == 2 ? new[] { V(0, 0, -0.02f), V(0, 0, 0f), V(0, 0, len * 0.55f), V(0, -0.02f, len), V(0, -0.03f, len + 0.05f) } : new[] { V(0, 0, -0.05f), V(0, 0, 0f), V(0, 0, len * 0.5f), V(0, 0, len), V(0, 0, len + 0.04f) }, s == 2 ? new[] { R(r * 0.7f, r * 0.7f), R(r * 1.1f, r * 1.1f), R(r, r * 0.95f), R(r * 0.55f, r * 0.5f), R(0.01f, 0.01f) } : new[] { R(r * 0.6f, r * 0.6f), R(r, r), R(r * 1.02f, r), R(r * 0.95f, r * 0.95f), R(r * 0.5f, r * 0.5f) }, 16);
                        if (s == 0) Ball(n, 0.135f, 0.11f, 0.14f, T_GOLD, V(0, 0.055f, 0.0f)); else if (s == 1) { Ball(n, 0.108f, 0.075f, 0.12f, T_GOLD2, V(0, 0.055f, 0.01f)); Ring(n, r * 0.9f, r * 1.28f, T_GOLD, V(0, 0, len * 0.55f), Quaternion.Euler(90f, 0, 0), 1.3f); }
                    }
                }
                var a = h.thumb[0] = Toon.Node(t, "thumb", V(0.33f * th, -0.05f, -0.2f)).transform; Tube(a, "tt_t0", T_NIGHT, true, new[] { V(0, 0, -0.1f), V(0, 0, 0), V(0, 0, 0.2f), V(0, 0, 0.36f), V(0, 0, 0.4f) }, new[] { R(0.1f, 0.1f), R(0.16f, 0.15f), R(0.135f, 0.13f), R(0.115f, 0.115f), R(0.06f, 0.06f) }, 16);
                var b = h.thumb[1] = Toon.Node(a, "thumb2", V(0, 0, 0.36f)).transform; Tube(b, "tt_t1", T_GOLD, true, new[] { V(0, 0, -0.03f), V(0, 0, 0), V(0, 0, 0.16f), V(0, -0.02f, 0.3f), V(0, -0.02f, 0.34f) }, new[] { R(0.08f, 0.08f), R(0.13f, 0.125f), R(0.115f, 0.11f), R(0.065f, 0.06f), R(0.01f, 0.01f) }, 16); Ball(b, 0.115f, 0.1f, 0.12f, T_GOLD2, V(0, 0.03f, 0));
                // 손등의 황금 판과 해 보석
                var gm = h.gem = Toon.Mat(T_SUN, true, 0.55f); glow?.Add(gm); Ball(t, 0.36f, 0.1f, 0.36f, T_GOLD, V(0, 0.155f, -0.06f)); Ring(t, 0.235f, 0.3f, T_LAPIS, V(0, 0.225f, -0.06f), Quaternion.identity); Toon.AddMat(t, Toon.Sphere(0.18f, 20), gm, V(0, 0.2f, -0.06f)).transform.localScale = V(1f, 0.55f, 1f);
                for (int i = 0; i < 8; i++) { var q = Quaternion.Euler(0, i * 45f, 0); Add(t, Toon.Cyl(0f, 0.045f, 0.13f, 5), T_PALE, V(0, 0.225f, -0.06f) + q * V(0, 0, 0.35f), false).localRotation = q * Quaternion.Euler(90f, 0, 0); }
                // 손목부터 팔뚝까지의 완갑: 층층이 겹친 판
                Tube(t, "tt_cuff", T_GOLD, true, new[] { V(0, 0, -0.56f), V(0, 0, -0.6f), V(0, 0, -0.86f), V(0, 0, -1.3f), V(0, 0, -1.72f), V(0, 0, -1.78f) }, new[] { R(0.24f, 0.2f), R(0.35f, 0.3f), R(0.36f, 0.32f), R(0.45f, 0.41f), R(0.55f, 0.5f), R(0.4f, 0.36f) }, 32);
                float[] zz = { -0.66f, -0.94f, -1.22f, -1.5f }; for (int i = 0; i < 4; i++) { float q = 0.345f + i * 0.062f; Ring(t, q - 0.02f, q + 0.075f, i % 2 == 0 ? T_LAPIS : T_TEAL, V(0, 0, zz[i]), Quaternion.Euler(90f, 0, 0), 1.1f, i % 2 == 0); }
                Ring(t, 0.5f, 0.64f, T_GOLD2, V(0, 0, -1.72f), Quaternion.Euler(90f, 0, 0), 1.2f, true); Add(t, Get("tt_fin", () => Slab(0.05f, -0.2f, -0.9f, 0.2f, -0.9f, 0.3f, -1.5f, 0f, -2.15f, -0.3f, -1.5f)), T_GOLD, V(0, 0.42f, 0)).localRotation = Quaternion.Euler(90f, 0, 0); Ball(t, 0.13f, 0.07f, 0.17f, T_SUN, V(0, 0.48f, -1.32f));
                h.Step(9f); return h;
            }
        }

        public class TitanParts
        {
            public Transform root, torso, head, halo, crownSun; public readonly List<Transform> blades = new List<Transform>(), wings = new List<Transform>(); public readonly List<Material> glow = new List<Material>(), eyes = new List<Material>(); public Material heart, disc;
        }

        /// 옆으로 납작한 원기둥(두건의 줄무늬 한 줄)
        static Transform Bar(Transform p, float hw, float h, float d, Color c, Vector3 at, bool ink = true) { var t = Add(p, Toon.Cyl(1f, 1f, 1f, 30), c, at, ink); t.localScale = V(hw, h, d); return t; }

        public static TitanParts Titan(Transform g)
        {
            var o = new TitanParts { root = g }; var t = o.torso = Toon.Node(g, "torso", V(0, 0.42f, 0)).transform; var b = Toon.Node(t, "up", V(0, -0.42f, 0)).transform;   // 허리에서 굽힘
            // 몸통: 역삼각 상체와 근육 판
            Tube(b, "tt_body", T_NIGHT, true, new[] { V(0, 0.12f, 0), V(0, 0.2f, 0), V(0, 0.45f, 0), V(0, 0.62f, 0), V(0, 0.9f, 0.01f), V(0, 1.06f, 0), V(0, 1.15f, 0), V(0, 1.3f, 0) }, new[] { R(0.3f, 0.26f), R(0.33f, 0.27f), R(0.27f, 0.21f), R(0.285f, 0.215f), R(0.47f, 0.29f), R(0.42f, 0.24f), R(0.17f, 0.15f), R(0.14f, 0.14f) }, 40);
            foreach (float s in new[] { 1f, -1f })
            {
                Ball(b, 0.2f, 0.135f, 0.1f, T_NIGHT2, V(0.19f * s, 0.9f, 0.215f)); for (int i = 0; i < 3; i++) Ball(b, 0.082f - i * 0.004f, 0.048f, 0.045f, T_NIGHT2, V(0.083f * s, 0.7f - i * 0.1f, 0.203f - i * 0.004f), false); Ball(b, 0.06f, 0.15f, 0.12f, T_NIGHT2, V(0.27f * s, 0.62f, 0.05f), false);
            }
            // 밤하늘빛 살갗에 박힌 별
            var star = Toon.Unshaded(G.C("fff3c4")); var sr = new Rng(11); for (int i = 0; i < 46; i++) { float y = sr.Range(0.44f, 0.98f), a = sr.Range(-1.35f, 1.35f), rx = y < 0.62f ? 0.28f : Mathf.Lerp(0.285f, 0.47f, (y - 0.62f) / 0.28f), rz = y < 0.62f ? 0.215f : Mathf.Lerp(0.215f, 0.29f, (y - 0.62f) / 0.28f); float k = sr.Range(0.004f, 0.011f); var st = Toon.AddMat(b, Toon.Cyl(0f, 1f, 1f, 4), star, V(Mathf.Sin(a) * rx * 1.02f, y, Mathf.Cos(a) * rz * 1.04f + (Mathf.Abs(a) < 0.9f ? 0.03f : 0f)), false).transform; st.localScale = V(k, k * 0.5f, k * 1.7f); st.localRotation = Quaternion.LookRotation(Vector3.up, V(Mathf.Sin(a), 0, Mathf.Cos(a))); }
            // 허리띠와 허리천(모래에 잠기는 자리)
            Ring(b, 0.255f, 0.35f, T_GOLD, V(0, 0.4f, 0), Quaternion.identity, 0.9f, true); Ball(b, 0.11f, 0.11f, 0.05f, T_SUN, V(0, 0.4f, 0.275f)); Ring(b, 0.1f, 0.145f, T_GOLD, V(0, 0.4f, 0.28f), Quaternion.Euler(90f, 0, 0), 1f, true);
            for (int i = 0; i < 13; i++) { float a = (i - 6) * 13f; var q = Quaternion.Euler(0, a, 0); Add(b, Get("tt_kilt", () => Slab(0.018f, -0.055f, 0.38f, 0.055f, 0.38f, 0.08f, -0.1f, -0.08f, -0.1f)), i % 2 == 0 ? T_GOLD : T_LAPIS, q * V(0, 0, 0.33f)).localRotation = q * Quaternion.Euler(-9f, 0, 0); }
            // 목걸이: 어깨를 덮는 다섯 겹
            Color[] cc = { T_GOLD, T_LAPIS, T_GOLD, T_TEAL, T_GOLD }; for (int i = 0; i < 5; i++) { float q = 0.47f - i * 0.062f; Ring(b, q - 0.075f, q, cc[i], V(0, 1.0f + i * 0.032f, 0.03f), Quaternion.Euler(16f - i * 1.5f, 0, 0), 0.72f, i % 2 == 0); }
            // 가슴의 날개 달린 해(심장)
            o.heart = Toon.Mat(T_SUN, true, 0.8f); o.glow.Add(o.heart); Toon.AddMat(b, Toon.Sphere(0.085f, 22), o.heart, V(0, 0.8f, 0.3f)); Ring(b, 0.08f, 0.125f, T_GOLD, V(0, 0.8f, 0.305f), Quaternion.Euler(90f, 0, 0), 1f, true);
            foreach (float s in new[] { 1f, -1f }) for (int i = 0; i < 3; i++) { float s1 = s; int k = i; Add(b, Get("tt_pw" + s + i, () => Slab(0.014f, 0.1f * s1, 0.03f - k * 0.045f, (0.4f - k * 0.08f) * s1, 0.115f - k * 0.075f, (0.42f - k * 0.08f) * s1, 0.07f - k * 0.075f, (0.34f - k * 0.08f) * s1, 0.03f - k * 0.075f, 0.1f * s1, -0.015f - k * 0.045f)), i == 1 ? T_LAPIS : T_GOLD, V(0, 0.8f, 0.295f - i * 0.006f)); }
            // 어깨 갑옷: 겹친 깃 모양 판 셋과 뿔
            foreach (float s in new[] { 1f, -1f })
            {
                Ball(b, 0.27f, 0.2f, 0.27f, T_GOLD, V(0.55f * s, 1.05f, 0)); Ring(b, 0.21f, 0.285f, T_LAPIS, V(0.565f * s, 1.0f, 0), Quaternion.Euler(0, 0, -14f * s), 1f, true); Ball(b, 0.215f, 0.14f, 0.23f, T_GOLD2, V(0.64f * s, 0.93f, 0)); Ball(b, 0.09f, 0.09f, 0.05f, T_SUN, V(0.6f * s, 1.06f, 0.245f)); Ring(b, 0.085f, 0.125f, T_PALE, V(0.6f * s, 1.06f, 0.25f), Quaternion.Euler(80f, 14f * s, 0), 1f, true);
                for (int i = 0; i < 3; i++) { var q = Quaternion.Euler(0, 0, -s * (26f + i * 24f)); Add(b, Get("tt_spk" + i, () => Loft(new[] { V(0, 0, 0), V(0, 0.12f, 0), V(0, 0.36f - k3(i), 0) }, new[] { R(0.07f, 0.05f), R(0.062f, 0.042f), R(0.004f, 0.004f) }, 12)), i % 2 == 0 ? T_PALE : T_LAPIS, V(0.56f * s, 1.08f, -0.05f) + q * V(0, 0.15f, 0)).localRotation = q; }
            }
            Head(b, o);
            // 등 뒤의 큰 해: 옅게 빛나는 원반 · 두 겹의 고리 · 빛살 · 열두 칼날(2페이즈)
            var h = o.halo = Toon.Node(b, "halo", V(0, 1.42f, -0.5f)).transform; o.disc = Toon.Unshaded(G.A(G.C("ffcf66"), 0.3f)); var dm = Toon.AddMat(h, Toon.Cyl(0.98f, 0.98f, 0.01f, 64), o.disc, V(0, 0, -0.05f), false); dm.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            Ring(h, 0.97f, 1.09f, T_GOLD, Vector3.zero, Quaternion.Euler(90f, 0, 0), 1f, true); Ring(h, 0.86f, 0.9f, T_TEAL, Vector3.zero, Quaternion.Euler(90f, 0, 0), 1f); Ring(h, 1.13f, 1.155f, T_PALE, Vector3.zero, Quaternion.Euler(90f, 0, 0), 1f);
            for (int i = 0; i < 24; i++) { bool big = i % 2 == 0; var q = Quaternion.Euler(0, 0, i * 15f + 7.5f); Add(h, Toon.Cyl(0f, big ? 0.06f : 0.035f, big ? 0.34f : 0.18f, 6), big ? T_GOLD : T_SUN, q * V(0, big ? 1.32f : 1.24f, 0)).localRotation = q; }
            for (int i = 0; i < 12; i++) { var q = Quaternion.Euler(0, 0, i * 30f); var x = Toon.Node(h, "blade", q * V(0, 1.42f, 0.02f)).transform; x.localRotation = q; ShortBlade(x); x.localScale = Vector3.zero; o.blades.Add(x); }
            // 해에서 뻗는 두 날개: 여덟 깃 × 2. 각도는 RamesGod이 정함
            foreach (float s in new[] { 1f, -1f }) for (int i = 0; i < 8; i++)
            {
                float L = 2.15f - i * 0.15f; int k = i; var f = Toon.Node(b, "wing", V(0.26f * s, 1.08f, -0.56f - i * 0.016f)).transform; o.wings.Add(f);
                Add(f, Get("tt_fa" + i, () => Slab(0.016f, -0.05f, 0.25f, 0.05f, 0.25f, 0.15f, L * 0.7f, 0.11f, L * 0.92f, 0f, L, -0.11f, L * 0.92f, -0.15f, L * 0.7f)), T_GOLD, Vector3.zero); Add(f, Get("tt_fb" + i, () => Slab(0.022f, -0.05f, L * 0.5f, 0.05f, L * 0.5f, 0.09f, L * 0.74f, 0f, L * 0.93f, -0.09f, L * 0.74f)), i % 2 == 0 ? T_LAPIS : T_TEAL, Vector3.zero, false);
            }
            return o;
        }
        static float k3(int i) => i * 0.05f;

        /// 황금 가면의 고양이 얼굴 · 줄무늬 두건 · 이중관
        static void Head(Transform b, TitanParts o)
        {
            var h = o.head = Toon.Node(b, "head", V(0, 1.36f, 0.06f)).transform; h.localScale = Vector3.one * 0.86f;
            // 두건: 위에서 아래로 넓어지는 줄무늬
            Ball(h, 0.43f, 0.3f, 0.36f, T_LAPIS, V(0, 0.16f, -0.08f)); for (int i = 0; i < 9; i++) { float k = i / 8f, w = Mathf.Lerp(0.4f, 0.7f, Mathf.Pow(k, 0.8f)); Bar(h, w, 0.082f, Mathf.Lerp(0.3f, 0.2f, k), i % 2 == 0 ? T_GOLD : T_LAPIS, V(0, 0.24f - i * 0.083f, -0.12f), i % 2 == 0); }
            foreach (float s in new[] { 1f, -1f }) for (int i = 0; i < 7; i++) Bar(h, 0.13f - i * 0.006f, 0.078f, 0.075f, i % 2 == 0 ? T_LAPIS : T_GOLD, V((0.44f - i * 0.018f) * s, -0.26f - i * 0.079f, 0.16f + i * 0.02f), i % 2 == 1);
            // 얼굴
            Ball(h, 0.345f, 0.325f, 0.3f, T_GOLD, V(0, 0, 0.04f)); Tube(h, "tt_muz", T_PALE, false, new[] { V(0, -0.1f, 0.2f), V(0, -0.1f, 0.28f), V(0, -0.11f, 0.36f), V(0, -0.11f, 0.385f) }, new[] { R(0.17f, 0.12f), R(0.16f, 0.105f), R(0.1f, 0.07f), R(0.02f, 0.02f) }, 24);
            Ball(h, 0.05f, 0.034f, 0.03f, T_NIGHT, V(0, -0.055f, 0.385f), false); Tube(h, "tt_nose", T_GOLD, false, new[] { V(0, 0.16f, 0.315f), V(0, 0.05f, 0.36f), V(0, -0.03f, 0.375f) }, new[] { R(0.045f, 0.03f), R(0.04f, 0.028f), R(0.035f, 0.02f) }, 12);
            foreach (float s in new[] { 1f, -1f })
            {
                float s1 = s; Tube(h, "tt_mouth" + s, T_NIGHT, false, new[] { V(0, -0.115f, 0.386f), V(0.05f * s, -0.15f, 0.366f), V(0.12f * s, -0.135f, 0.318f) }, new[] { R(0.008f, 0.008f), R(0.009f, 0.009f), R(0.004f, 0.004f) }, 8);
                // 눈: 짙은 테두리 안의 빛. 호루스의 눈처럼 흘러내리는 선
                var e = Toon.Node(h, "eye", V(0.155f * s, 0.055f, 0.285f)).transform; e.localRotation = Quaternion.Euler(-4f, 22f * s, 13f * s); Ball(e, 0.115f, 0.062f, 0.045f, T_NIGHT, Vector3.zero, false); var em = Toon.Mat(G.C("bff8ff"), false, 1.1f); o.eyes.Add(em); Toon.AddMat(e, Toon.Sphere(1f, 20), em, V(0, 0.002f, 0.022f), false).transform.localScale = V(0.088f, 0.036f, 0.034f);
                Tube(h, "tt_kohl" + s, T_NIGHT, false, new[] { V(0.24f * s1, 0.07f, 0.245f), V(0.315f * s1, 0.085f, 0.15f), V(0.35f * s1, 0.1f, 0.05f) }, new[] { R(0.024f, 0.02f), R(0.02f, 0.018f), R(0.006f, 0.006f) }, 10); Tube(h, "tt_tear" + s, T_NIGHT, false, new[] { V(0.17f * s1, 0.0f, 0.305f), V(0.19f * s1, -0.08f, 0.275f), V(0.235f * s1, -0.15f, 0.215f) }, new[] { R(0.017f, 0.015f), R(0.015f, 0.013f), R(0.004f, 0.004f) }, 10);
                Tube(h, "tt_brow" + s, T_GOLD2, true, new[] { V(0.05f * s1, 0.115f, 0.335f), V(0.16f * s1, 0.165f, 0.3f), V(0.29f * s1, 0.19f, 0.2f) }, new[] { R(0.02f, 0.02f), R(0.028f, 0.026f), R(0.008f, 0.008f) }, 12);
                // 귀
                Tube(h, "tt_ear" + s, T_GOLD, true, new[] { V(0.27f * s1, 0.24f, 0.0f), V(0.34f * s1, 0.42f, -0.01f), V(0.39f * s1, 0.62f, -0.03f) }, new[] { R(0.135f, 0.07f), R(0.105f, 0.05f), R(0.006f, 0.006f) }, 20); Tube(h, "tt_eari" + s, T_LAPIS, false, new[] { V(0.285f * s1, 0.29f, 0.052f), V(0.34f * s1, 0.42f, 0.032f), V(0.375f * s1, 0.54f, 0.004f) }, new[] { R(0.075f, 0.016f), R(0.06f, 0.014f), R(0.008f, 0.008f) }, 12); Ring(h, 0.05f, 0.075f, T_PALE, V(0.42f * s, 0.24f, 0.02f), Quaternion.Euler(0, 0, 90f), 1f, true);
            }
            // 땋은 수염
            for (int i = 0; i < 5; i++) Ball(h, 0.068f - i * 0.004f, 0.045f, 0.06f - i * 0.003f, i % 2 == 0 ? T_LAPIS : T_GOLD, V(0, -0.33f - i * 0.068f, 0.27f + i * 0.012f + (i == 4 ? 0.02f : 0f)));
            // 이마띠 · 코브라 · 관
            Ring(h, 0.31f, 0.4f, T_GOLD, V(0, 0.235f, 0.0f), Quaternion.Euler(-9f, 0, 0), 0.92f, true); Tube(h, "tt_cobra", T_GOLD, true, new[] { V(0, 0.22f, 0.36f), V(0, 0.32f, 0.42f), V(0, 0.42f, 0.38f), V(0, 0.5f, 0.42f), V(0, 0.51f, 0.47f) }, new[] { R(0.03f, 0.03f), R(0.075f, 0.028f), R(0.085f, 0.03f), R(0.04f, 0.035f), R(0.01f, 0.01f) }, 14);
            Tube(h, "tt_crown1", G.C("c8432f"), true, new[] { V(0, 0.26f, -0.05f), V(0, 0.28f, -0.05f), V(0, 0.42f, -0.06f), V(0, 0.6f, -0.08f), V(0, 0.61f, -0.08f) }, new[] { R(0.25f, 0.24f), R(0.29f, 0.28f), R(0.3f, 0.29f), R(0.345f, 0.33f), R(0.2f, 0.2f) }, 34); Ring(h, 0.31f, 0.36f, T_GOLD, V(0, 0.595f, -0.08f), Quaternion.identity, 0.96f, true);
            Tube(h, "tt_crown2", G.C("fbf3dc"), true, new[] { V(0, 0.55f, -0.08f), V(0, 0.6f, -0.08f), V(0, 0.8f, -0.09f), V(0, 1.02f, -0.11f), V(0, 1.16f, -0.12f), V(0, 1.27f, -0.12f), V(0, 1.33f, -0.12f) }, new[] { R(0.25f, 0.24f), R(0.275f, 0.265f), R(0.24f, 0.23f), R(0.14f, 0.135f), R(0.105f, 0.1f), R(0.125f, 0.12f), R(0.008f, 0.008f) }, 32);
            var sm = Toon.Mat(T_SUN, true, 0.8f); o.glow.Add(sm); o.crownSun = Toon.AddMat(h, Toon.Sphere(0.115f, 24), sm, V(0, 0.66f, 0.24f)).transform; Ring(h, 0.11f, 0.165f, T_GOLD, V(0, 0.66f, 0.235f), Quaternion.Euler(90f, 0, 0), 1f, true);
        }

        /// 맵을 가로지르는 태양의 대검(미터). 칼끝 = +z, 날 = ±y, 쥐는 자리 = 원점. 칼끝까지 L
        public static Transform SunBlade(Transform p, float L, List<Material> glow, out Transform tip, out Transform root)
        {
            var t = Toon.Node(p, "sunBlade", Vector3.zero).transform; float g0 = 3.1f; int key = Mathf.RoundToInt(L * 10f);
            Add(t, Toon.Cyl(0.3f, 0.3f, 7.4f, 18), T_LAPIS, V(0, 0, -0.9f)).localRotation = Quaternion.Euler(90f, 0, 0); for (int i = 0; i < 9; i++) Ring(t, 0.27f, 0.42f, i % 3 == 0 ? T_GOLD : T_GOLD2, V(0, 0, -4.2f + i * 0.78f), Quaternion.Euler(90f, 0, 0), 1f);
            Ball(t, 0.75f, 0.75f, 0.75f, T_GOLD, V(0, 0, -4.9f)); Ball(t, 0.5f, 0.5f, 0.5f, T_SUN, V(0, 0, -5.35f));
            // 코등이: 해와 좌우로 펼친 날개
            var sun = Toon.Mat(T_SUN, true, 0.7f); glow?.Add(sun); Toon.AddMat(t, Toon.Sphere(1f, 26), sun, V(0, 0, g0)).transform.localScale = V(0.62f, 1.15f, 1.15f); foreach (float x in new[] { 1f, -1f }) Ring(t, 1.05f, 1.5f, T_GOLD, V(0.12f * x, 0, g0), Quaternion.Euler(0, 0, 90f), 1f, true);
            foreach (float s in new[] { 1f, -1f }) for (int i = 0; i < 4; i++) { float s1 = s; int k = i; Add(t, Get("sb_w" + s + i, () => Loft(new[] { V(0, 1.1f * s1, g0 - 0.2f - k * 0.38f), V(0, (2.6f - k * 0.3f) * s1, g0 - k * 0.42f), V(0, (4.6f - k * 0.75f) * s1, g0 + 1.15f - k * 0.5f) }, new[] { R(0.24f, 0.26f), R(0.2f, 0.34f), R(0.02f, 0.02f) }, 12)), i % 2 == 0 ? T_GOLD : T_LAPIS, V(0.02f * i, 0, 0)); }
            // 칼날: 아래는 좁고 앞으로 갈수록 넓어지다 뾰족해짐. 청금석 심과 빛나는 상형문자
            float a = g0 + 0.8f; Add(t, Get("sb_blade" + key, () => Loft(new[] { V(0, 0, a), V(0, 0, a + 0.3f), V(0, 0, a + 3f), V(0, 0, L * 0.55f), V(0, 0, L - 5.5f), V(0, 0, L - 2.2f), V(0, 0, L) }, new[] { R(0.8f, 0.2f), R(1.1f, 0.3f), R(1.15f, 0.32f), R(1.5f, 0.34f), R(1.85f, 0.32f), R(1.35f, 0.24f), R(0.02f, 0.02f) }, 4)), G.C("ffb950"), Vector3.zero);
            Add(t, Get("sb_core" + key, () => Loft(new[] { V(0, 0, a), V(0, 0, a + 0.4f), V(0, 0, L * 0.55f), V(0, 0, L - 6f), V(0, 0, L - 3f) }, new[] { R(0.3f, 0.36f), R(0.46f, 0.4f), R(0.62f, 0.43f), R(0.7f, 0.4f), R(0.03f, 0.05f) }, 4)), T_LAPIS, Vector3.zero, false);
            var rune = Toon.Mat(G.C("ffe08a"), false, 0.9f); glow?.Add(rune); int n = Mathf.FloorToInt((L - a - 7f) / 1.9f);
            foreach (float x in new[] { 1f, -1f }) for (int i = 0; i < n; i++)
            {
                var r = Toon.Node(t, "rune", V(0.4f * x, 0, a + 1.6f + i * 1.9f)).transform; r.localRotation = Quaternion.Euler(0, 0, -90f * x); void Bit(Mesh m, Vector3 at, Vector3 sc, float yy = 0f) { var q = Toon.AddMat(r, m, rune, at, false).transform; q.localScale = sc; q.localRotation = Quaternion.Euler(0, yy, 0); }
                switch (i % 4)
                {
                    case 0: Bit(Toon.Torus(0.26f, 0.38f, 24, 6), Vector3.zero, Vector3.one); Bit(Toon.Sphere(0.12f, 10), Vector3.zero, Vector3.one); break;                                                      // 해
                    case 1: Bit(Toon.Torus(0.14f, 0.24f, 20, 6), V(0, 0, 0.3f), V(1f, 1f, 1.3f)); Bit(Toon.Box(V(0.13f, 0.1f, 0.62f)), V(0, 0, -0.25f), Vector3.one); Bit(Toon.Box(V(0.6f, 0.1f, 0.13f)), Vector3.zero, Vector3.one); break;   // 앙크
                    case 2: for (int k = -1; k <= 1; k++) Bit(Toon.Box(V(0.62f, 0.1f, 0.12f)), V(0, 0, k * 0.27f), Vector3.one, k * 14f); break;                                                      // 물결
                    default: Bit(Toon.Cyl(0.05f, 0.05f, 0.1f, 4), Vector3.zero, V(6f, 1f, 3.2f)); Bit(Toon.Box(V(0.1f, 0.1f, 0.5f)), V(0.2f, 0, -0.28f), Vector3.one, 24f); break;                                 // 눈
                }
            }
            tip = Toon.Node(t, "tip", V(0, 0, L)).transform; root = Toon.Node(t, "root", V(0, 0, a)).transform; return t;
        }

        /// 어깨와 손을 잇는 떠 있는 팔 고리 하나(길이 1.7, 앞 = +z)
        public static Transform ArmRing(Transform p, int i)
        {
            var t = Toon.Node(p, "armRing", Vector3.zero).transform; bool big = i % 2 == 0;
            Tube(t, big ? "ar_a" : "ar_b", big ? T_GOLD : T_LAPIS, true, new[] { V(0, 0, -0.85f), V(0, 0, -0.8f), V(0, 0, 0f), V(0, 0, 0.8f), V(0, 0, 0.85f) }, big ? new[] { R(1.0f, 1.0f), R(1.35f, 1.35f), R(1.12f, 1.12f), R(1.35f, 1.35f), R(1.0f, 1.0f) } : new[] { R(0.7f, 0.7f), R(0.95f, 0.95f), R(1.12f, 1.12f), R(0.95f, 0.95f), R(0.7f, 0.7f) }, 24);
            if (big) { Ring(t, 1.05f, 1.42f, T_TEAL, Vector3.zero, Quaternion.Euler(90f, 0, 0), 1f); Ball(t, 0.42f, 0.3f, 0.42f, T_SUN, V(0, 1.18f, 0)); } else Ring(t, 1.02f, 1.3f, T_PALE, Vector3.zero, Quaternion.Euler(90f, 0, 0), 0.8f); return t;
        }
    }
}
