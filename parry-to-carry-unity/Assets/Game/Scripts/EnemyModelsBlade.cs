using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 거신 라메스의 대검과 팔(미터 단위). 대검은 이집트의 낫칼(코페시)을 두 손 대검으로 키운 모양: 곧은 밑동 → 바깥으로 불룩한 초승달 날.
    public static partial class EnemyModels
    {
        const float Z0 = 5.6f, LONG = 1.15f, WIDE = 1.32f, THICK = 1.3f;   // 칼날이 붙는 자리 · 길이 · 너비 · 두께의 배율
        public const float BLADE_L = Z0 + (62f - Z0) * LONG, BLADE_0 = 7.5f;   // 칼끝 · 칼날이 시작하는 자리

        /// 점(z, 값)들을 매끄럽게 잇는 곡선
        static float Key(float z, params float[] k)
        {
            int n = k.Length / 2; if (z <= k[0]) return k[1]; if (z >= k[(n - 1) * 2]) return k[n * 2 - 1]; int i = 0; while (z > k[(i + 1) * 2]) i++;
            return Curve(k[Mathf.Max(i - 1, 0) * 2 + 1], k[i * 2 + 1], k[(i + 1) * 2 + 1], k[Mathf.Min(i + 2, n - 1) * 2 + 1], (z - k[i * 2]) / (k[(i + 1) * 2] - k[i * 2]));
        }
        /// 날(+y) · 등(-y)의 높이와 두께의 반
        public static float BladeEdge(float z) => EdgeRaw(Z0 + (z - Z0) / LONG);
        static float EdgeRaw(float z) => WIDE * Key(z, 7f, 2.9f, 18f, 3f, 28f, 4f, 38f, 5.5f, 46f, 5.7f, 53f, 4.3f, 58f, 1.6f, 62f, -3.4f);
        static float BladeBack(float z) => WIDE * Key(z, 7f, -3f, 18f, -2.9f, 28f, -2.1f, 38f, -1.1f, 46f, -1.2f, 53f, -2.3f, 58f, -3.4f, 62f, -4.4f);
        static float BladeT(float z) => THICK * Key(z, 7f, 1.45f, 20f, 1.4f, 40f, 1.2f, 52f, 0.95f, 58f, 0.65f, 62f, 0.12f);

        /// z를 따라 단면을 이어 붙인 띠
        static Mesh Strip(float a, float b, int n, System.Func<float, Vector2[]> ring)
        {
            var v = new List<Vector3>(); var t = new List<int>(); int m = 0;
            for (int i = 0; i <= n; i++) { float z = Mathf.Lerp(a, b, i / (float)n); var r = ring(z); m = r.Length; foreach (var q in r) v.Add(V(q.x, q.y, z)); }
            for (int i = 0; i < n; i++) for (int s = 0; s < m; s++) { int p = i * m + s, q = i * m + (s + 1) % m; t.AddRange(new[] { p, p + m, q, q, p + m, q + m }); }
            for (int s = 1; s < m - 1; s++) t.AddRange(new[] { 0, s, s + 1, n * m, n * m + s + 1, n * m + s }); return Finish(v, t);
        }
        /// 양쪽 면에 박힌 별(한 덩어리)
        static Mesh BladeStars()
        {
            var v = new List<Vector3>(); var t = new List<int>(); var r = new Rng(7);
            for (int i = 0; i < 150; i++)
            {
                float z = r.Range(9f, 57f), y = Mathf.Lerp(BladeBack(z) + 1.6f, EdgeRaw(z) - 2.4f, r.Range(0f, 1f)), k = r.Range(0f, 1f) < 0.12f ? r.Range(0.3f, 0.5f) : r.Range(0.07f, 0.18f), x = (BladeT(z) + 0.05f) * (i % 2 == 0 ? 1f : -1f); int b = v.Count;
                for (int j = 0; j < 8; j++) { float a = j * Mathf.PI / 4f, q = j % 2 == 0 ? k : k * 0.3f; v.Add(V(x, y + Mathf.Sin(a) * q, z + Mathf.Cos(a) * q)); }
                for (int j = 1; j < 7; j++) t.AddRange(new[] { b, b + j, b + j + 1, b, b + j + 1, b + j });
            }
            var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        /// 태양의 코페시. 칼끝 = +z, 날 = +y, 두 손이 쥐는 자리 = z -5.5 ~ 4. 돌려주는 값은 자루까지의 전체, blade는 칼날만(부서질 때 줄어듦)
        public static Transform SunBlade(Transform p, List<Material> glow, out Transform tip, out Transform root, out Transform blade)
        {
            var t = Toon.Node(p, "sunBlade", Vector3.zero).transform; var on = Quaternion.Euler(90f, 0, 0); var night = Toon.Mat(G.C("26317a"), true, 0.06f); var sun = Toon.Mat(T_SUN, true, 0.75f); var hot = Toon.Mat(G.C("ffd982"), true, 0.12f); var rune = Toon.Mat(G.C("ffe08a"), false, 0.95f); glow?.Add(sun); glow?.Add(hot); glow?.Add(rune);
            // 자루: 청금석 기둥에 금 감개, 끝에는 연꽃과 해
            Add(t, Toon.Cyl(0.62f, 0.62f, 12.4f, 20), T_LAPIS, V(0, 0, -1.2f)).localRotation = on; for (int i = 0; i < 13; i++) Ring(t, 0.58f, i % 4 == 0 ? 0.86f : 0.74f, i % 4 == 0 ? T_GOLD : T_GOLD2, V(0, 0, -6.6f + i * 0.92f), on, 1.2f, i % 4 == 0);
            for (int i = 0; i < 8; i++) { var q = Quaternion.Euler(0, 0, i * 45f); var f = Add(t, Get("kp_lotus", () => Loft(new[] { V(0, 0.4f, 0.4f), V(0, 0.95f, -0.4f), V(0, 1.45f, -1.3f), V(0, 1.7f, -2.3f) }, new[] { R(0.3f, 0.2f), R(0.62f, 0.24f), R(0.5f, 0.2f), R(0.03f, 0.03f) }, 10)), i % 2 == 0 ? T_GOLD : T_TEAL, q * V(0, 0, -7f)); f.localRotation = q; } Toon.AddMat(t, Toon.Sphere(1.25f, 22), sun, V(0, 0, -8.6f));
            blade = Toon.Node(t, "blade", V(0, 0, 5.6f)).transform; var g = Toon.Node(blade, "in", V(0, 0, -Z0 * LONG)).transform; g.localScale = V(1f, 1f, LONG);
            // 코등이: 두꺼운 해 원반과 위아래로 펼친 매의 날개
            Add(g, Toon.Cyl(3.1f, 3.1f, 4.3f, 36), T_GOLD, V(0, 0, 5.4f)).localRotation = Quaternion.Euler(0, 0, 90f); Toon.AddMat(g, Toon.Cyl(2.3f, 2.3f, 4.75f, 32), sun, V(0, 0, 5.4f)).transform.localRotation = Quaternion.Euler(0, 0, 90f); foreach (float x in new[] { 1f, -1f }) Ring(g, 2.2f, 2.75f, T_LAPIS, V(2.2f * x, 0, 5.4f), Quaternion.Euler(0, 0, 90f), 1f, true);
            foreach (float s in new[] { 1f, -1f }) for (int i = 0; i < 5; i++) { float s1 = s; int k = i; Add(g, Get("kp_w" + s + i, () => Loft(new[] { V(0, 2.2f * s1, 5.2f - k * 0.7f), V(0, (5.3f - k * 0.5f) * s1, 4.8f - k * 0.95f), V(0, (10.2f - k * 1.35f) * s1, 7.8f - k * 1.3f) }, new[] { R(1.4f - k * 0.1f, 0.8f), R(1.15f - k * 0.1f, 1.05f), R(0.05f, 0.05f) }, 12)), i % 2 == 0 ? T_GOLD : i == 1 ? T_LAPIS : T_TEAL, Vector3.zero); }
            // 칼날: 밤하늘을 담은 몸 · 두꺼운 금 등뼈 · 빛나는 날
            Toon.AddMat(g, Get("kp_body", () => Strip(7f, 61.6f, 44, z => { float T = BladeT(z), a = BladeBack(z), b = EdgeRaw(z), w = b - a; return new[] { R(T * 0.9f, a), R(T, a + w * 0.1f), R(T * 0.98f, b - w * 0.18f), R(T * 0.3f, b - w * 0.03f), R(-T * 0.3f, b - w * 0.03f), R(-T * 0.98f, b - w * 0.18f), R(-T, a + w * 0.1f), R(-T * 0.9f, a) }; })), night, Vector3.zero);
            Toon.AddMat(g, Get("kp_edge", () => Strip(8f, 62f, 44, z => { float T = BladeT(z), b = EdgeRaw(z), w = b - BladeBack(z), k = w * 0.2f; return new[] { R(T * 1.02f, b - k), R(T * 0.78f, b - k * 0.55f), R(0.05f, b + 0.35f), R(-0.05f, b + 0.35f), R(-T * 0.78f, b - k * 0.55f), R(-T * 1.02f, b - k) }; })), hot, Vector3.zero);
            Add(g, Get("kp_back", () => Strip(7f, 61.9f, 44, z => { float T = BladeT(z), a = BladeBack(z), k = Mathf.Min(1f, (62.3f - z) / 9f); return new[] { R(T * 0.95f, a - 0.75f * k), R(T * 1.32f, a - 0.2f * k), R(T * 1.32f, a + 0.75f * k), R(T * 1.02f, a + 1.15f * k), R(-T * 1.02f, a + 1.15f * k), R(-T * 1.32f, a + 0.75f * k), R(-T * 1.32f, a - 0.2f * k), R(-T * 0.95f, a - 0.75f * k) }; })), T_GOLD, Vector3.zero);
            Add(g, Get("kp_line", () => Strip(8f, 61f, 44, z => { float T = BladeT(z) * 1.1f, b = EdgeRaw(z), w = b - BladeBack(z), y = b - w * 0.215f, k = Mathf.Min(w * 0.035f, 0.24f); return new[] { R(T, y - k), R(T, y + k), R(-T, y + k), R(-T, y - k) }; })), T_GOLD, Vector3.zero);
            Toon.AddMat(g, Get("kp_stars", BladeStars), Toon.Unshaded(G.C("fff3c4")), Vector3.zero, false);
            // 밑동을 감싼 금 틀 둘과 등뼈의 뿔
            foreach (float z0 in new[] { 8.6f, 25.5f }) for (int j = 0; j < 2; j++) { float z = z0 + j * 1.5f, T = BladeT(z) * 1.22f, a = BladeBack(z) - 0.95f, b = EdgeRaw(z) - 1.2f; Add(g, Get("kp_band" + z, () => Strip(z - 0.5f, z + 0.5f, 1, _ => new[] { R(T, a), R(T, b), R(T * 0.7f, b + 0.5f), R(-T * 0.7f, b + 0.5f), R(-T, b), R(-T, a) })), j == 0 ? T_GOLD : T_TEAL, Vector3.zero); }
            for (int i = 0; i < 4; i++) { float z = 31f + i * 6.4f; var sp = Add(g, Toon.Cyl(0f, 0.95f - i * 0.1f, 3.4f - i * 0.35f, 6), i % 2 == 0 ? T_PALE : T_GOLD, V(0, BladeBack(z) - 1.7f, z + 0.5f)); sp.localRotation = Quaternion.Euler(-146f, 0, 0); }
            // 밑동의 상형문자 넷과 초승달 가운데의 날개 달린 해(양쪽 면)
            foreach (float x in new[] { 1f, -1f })
            {
                for (int i = 0; i < 4; i++)
                {
                    float z = 12.6f + i * 3.5f; var r = Toon.Node(g, "rune", V((BladeT(z) + 0.02f) * x, -0.1f, z)).transform; r.localRotation = Quaternion.Euler(0, 0, -90f * x); r.localScale = V(4.3f, 1.8f, 3.5f); void Bit(Mesh m, Vector3 at, Vector3 sc, float yy = 0f) { var q = Toon.AddMat(r, m, rune, at, false).transform; q.localScale = sc; q.localRotation = Quaternion.Euler(0, yy, 0); }
                    switch (i)
                    {
                        case 0: Bit(Toon.Torus(0.26f, 0.38f, 24, 6), Vector3.zero, Vector3.one); Bit(Toon.Sphere(0.12f, 10), Vector3.zero, Vector3.one); break;                                                      // 해
                        case 1: Bit(Toon.Torus(0.14f, 0.24f, 20, 6), V(0, 0, 0.28f), V(1f, 1f, 1.3f)); Bit(Toon.Box(V(0.13f, 0.1f, 0.6f)), V(0, 0, -0.22f), Vector3.one); Bit(Toon.Box(V(0.56f, 0.1f, 0.13f)), Vector3.zero, Vector3.one); break;   // 앙크
                        case 2: for (int k = -1; k <= 1; k++) Bit(Toon.Box(V(0.62f, 0.1f, 0.12f)), V(0, 0, k * 0.27f), Vector3.one, k * 14f); break;                                                      // 물결
                        default: Bit(Toon.Cyl(0.05f, 0.05f, 0.1f, 4), Vector3.zero, V(6f, 1f, 3.2f)); Bit(Toon.Box(V(0.1f, 0.1f, 0.5f)), V(0.2f, 0, -0.28f), Vector3.one, 24f); break;                                 // 눈
                    }
                }
                const float zc = 42.5f; var c = Toon.Node(g, "crest", V(1.52f * x, 2.6f, zc)).transform; Toon.AddMat(c, Toon.Sphere(1f, 26), sun, Vector3.zero, false).transform.localScale = V(0.5f, 1.35f, 1.35f); Ring(c, 1.35f, 1.85f, T_GOLD, Vector3.zero, Quaternion.Euler(0, 0, 90f), 1f, true);
                foreach (float s in new[] { 1f, -1f }) for (int i = 0; i < 3; i++) { float s1 = s; int k = i; Add(c, Get("kp_cw" + s + i, () => Loft(new[] { V(0, -0.2f - k * 0.55f, 1.5f * s1), V(0, 0.25f - k * 0.7f, (4.4f - k * 0.7f) * s1), V(0, -0.5f - k * 0.75f, (8.2f - k * 1.5f) * s1) }, new[] { R(0.3f, 0.3f), R(0.36f, 0.42f), R(0.04f, 0.04f) }, 8)), i == 1 ? T_TEAL : T_GOLD, Vector3.zero, i != 1); }
            }
            tip = Toon.Node(blade, "tip", V(0, EdgeRaw(62f), BLADE_L - Z0)).transform; root = Toon.Node(blade, "root", V(0, 0, BLADE_0 - 5.6f)).transform; return t;
        }

        // ───────── 팔: 어깨 → 팔꿈치 → 손목. 길이는 미터, 뿌리가 원점이고 끝 = +z

        public const float ARM_1 = 14.5f, ARM_2 = 13.5f;
        public class GodArm { public Transform upper, fore, elbow, wrist; public Vector3 e; }

        public static GodArm TitanArm(Transform p, float s, List<Material> glow)
        {
            var o = new GodArm(); var on = Quaternion.Euler(90f, 0, 0); var gm = Toon.Mat(T_SUN, true, 0.55f); glow?.Add(gm); var star = Toon.Unshaded(G.C("fff3c4"));
            void Stars(Transform t, int seed, float z0, float z1, System.Func<float, float> rad) { var r = new Rng(seed); for (int i = 0; i < 16; i++) { float z = r.Range(z0, z1), a = r.Range(0f, 6.28f), k = r.Range(0.1f, 0.26f), q = rad(z) * 1.01f; var x = Toon.AddMat(t, Toon.Cyl(0f, 1f, 1f, 4), star, V(Mathf.Cos(a) * q, Mathf.Sin(a) * q, z), false).transform; x.localScale = V(k, k * 0.4f, k * 1.6f); x.localRotation = Quaternion.LookRotation(Vector3.forward, V(Mathf.Cos(a), Mathf.Sin(a), 0)); } }
            // 위팔: 둥근 어깨 근육 → 이두 · 삼두 → 팔꿈치로 가늘어짐
            var u = o.upper = Toon.Node(p, "upper", Vector3.zero).transform; Tube(u, "ta_up", T_NIGHT, true, new[] { V(0, 0, -2.2f), V(0, 0, -1f), V(0, 0.1f, 2.6f), V(0, 0.25f, 6f), V(0, 0.1f, 10f), V(0, 0, 13f), V(0, 0, ARM_1) }, new[] { R(1.6f, 1.6f), R(3f, 3.1f), R(3.5f, 3.6f), R(3f, 3.3f), R(2.6f, 2.7f), R(2.05f, 2.1f), R(1.9f, 1.9f) }, 30);
            Ball(u, 1.7f, 1.5f, 3.6f, T_NIGHT2, V(0, 2.3f, 6.2f)); Ball(u, 1.6f, 1.3f, 3.4f, T_NIGHT2, V(0, -2.1f, 5.6f)); Stars(u, 21 + (int)s, 1f, 12f, z => z < 6f ? 3.4f : Mathf.Lerp(3.1f, 2.2f, (z - 6f) / 6f));
            Tube(u, "ta_band", T_GOLD, true, new[] { V(0, 0, 9f), V(0, 0, 9.1f), V(0, 0, 10.2f), V(0, 0, 11.3f), V(0, 0, 11.4f) }, new[] { R(2.4f, 2.4f), R(3.1f, 3.2f), R(2.9f, 3f), R(2.8f, 2.9f), R(2f, 2f) }, 28); Ring(u, 2.6f, 3.25f, T_TEAL, V(0, 0, 10.2f), on, 1.1f); Ball(u, 0.95f, 0.5f, 0.95f, T_SUN, V(0, 3f, 10.2f));
            // 팔꿈치: 해가 박힌 금 보호대(굽은 바깥쪽 = -y)
            var e = o.elbow = Toon.Node(p, "elbow", Vector3.zero).transform; Ball(e, 2.2f, 2.2f, 2.3f, T_NIGHT, Vector3.zero); Ball(e, 1.9f, 1.2f, 2.1f, T_GOLD, V(0, -1.45f, 0)); Toon.AddMat(e, Toon.Sphere(0.8f, 18), gm, V(0, -2.45f, 0)); Add(e, Toon.Cyl(0f, 0.85f, 2.6f, 6), T_PALE, V(0, -2.3f, -1.9f)).localRotation = Quaternion.Euler(-128f, 0, 0);
            // 아래팔: 굵은 근육 위에 층층이 겹친 완갑
            var f = o.fore = Toon.Node(p, "fore", Vector3.zero).transform; Tube(f, "ta_lo", T_NIGHT, true, new[] { V(0, 0, 0), V(0, 0, 0.6f), V(0, 0.1f, 3.2f), V(0, 0, 6.5f), V(0, 0, 10.5f), V(0, 0, ARM_2) }, new[] { R(1.8f, 1.8f), R(2.1f, 2.1f), R(2.75f, 2.65f), R(2.4f, 2.2f), R(1.75f, 1.6f), R(1.45f, 1.3f) }, 28); Stars(f, 41 + (int)s, 1f, 4f, z => 2.6f);
            for (int i = 0; i < 4; i++) { float z = 4.6f + i * 2.05f, r = 2.95f - i * 0.29f; Tube(f, "ta_cuff" + i, i % 2 == 0 ? T_GOLD : T_LAPIS, true, new[] { V(0, 0, z - 0.1f), V(0, 0, z), V(0, 0, z + 1.1f), V(0, 0, z + 2.3f), V(0, 0, z + 2.4f) }, new[] { R(r * 0.8f, r * 0.78f), R(r * 1.08f, r * 1.02f), R(r, r * 0.94f), R(r * 0.86f, r * 0.8f), R(r * 0.7f, r * 0.66f) }, 28); Ring(f, r * 0.9f, r * 1.14f, i % 2 == 0 ? T_TEAL : T_PALE, V(0, 0, z + 0.05f), on, 1.1f); }
            for (int i = 0; i < 3; i++) { float k = 1f - i * 0.16f; var fn = Add(f, Get("ta_fin", () => Slab(0.26f, -1.1f, 0f, 1.5f, 0f, 0.4f, 1.6f, -2.6f, 3.1f)), i == 1 ? T_LAPIS : T_GOLD, V(0, 2.4f - i * 0.36f, 6f + i * 2.4f)); fn.localRotation = Quaternion.Euler(0, -90f, 0); fn.localScale = V(k, k, k); }
            Ring(f, 1.4f, 2f, T_GOLD, V(0, 0, ARM_2 - 0.7f), on, 1.3f, true); var w = o.wrist = Toon.Node(p, "wristB", Vector3.zero).transform; Ball(w, 1.5f, 1.35f, 1.5f, T_NIGHT, Vector3.zero); return o;
        }
    }
}
