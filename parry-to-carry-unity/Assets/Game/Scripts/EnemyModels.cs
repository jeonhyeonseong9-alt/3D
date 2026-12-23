using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 일반 적 세 종류의 몸(4단계, 사용자 승인 2026-12-23). 판정 · 크기는 예전과 같고 모양만 다름. 앞 = +z.
    /// 칼 · 활 마디는 손 자리에 똑바로 두고(코드가 이 마디를 돌림), 비스듬히 쥔 각도는 안쪽 마디에 줌.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class EnemyModels
    {
        static readonly Color INK = G.C("2b2236");
        static Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();   // 모양은 한 번만 만들어 같은 적끼리 함께 씀

        static Mesh Get(string key, System.Func<Mesh> make)
        {
            if (cache.TryGetValue(key, out var m) && m) return m;   // 플레이를 끝내면 메시가 지워지므로 살아 있을 때만
            m = make(); m.name = key;
            return cache[key] = m;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector2 R(float a, float b) => new Vector2(a, b);
        static Transform Add(Transform p, Mesh m, Color c, Vector3 at, bool ink = true) => Toon.Add(p, m, c, at, ink).transform;

        static Transform Ball(Transform p, float x, float y, float z, Color c, Vector3 at, bool ink = true)
        {
            var t = Add(p, Toon.Sphere(1f, 28), c, at, ink);
            t.localScale = V(x, y, z);
            return t;
        }

        static Transform Tube(Transform p, string key, Color c, bool ink, Vector3[] path, Vector2[] rad, int seg = 28) =>
            Add(p, Get(key, () => Loft(path, rad, seg)), c, Vector3.zero, ink);

        // ───────── 고블린 · 쌍칼 고블린

        /// 머리와 몸이 한 덩어리인 물방울 몸 + 처진 귀. 얼굴 부품(눈 · 눈썹 · 이빨 · 볼 줄)은 예전 고블린 그대로.
        public static void GoblinBody(Transform g, Color skin, bool twin)
        {
            var dk = Color.Lerp(skin, Color.black, 0.3f);
            Tube(g, "gob_body", skin, true,
                new[] { V(0, 0.13f, 0), V(0, 0.16f, 0), V(0, 0.4f, 0), V(0, 0.72f, 0), V(0, 0.98f, 0), V(0, 1.1f, 0), V(0, 1.12f, 0) },
                new[] { R(0.14f, 0.14f), R(0.3f, 0.28f), R(0.42f, 0.39f), R(0.45f, 0.41f), R(0.31f, 0.29f), R(0.12f, 0.11f), R(0.004f, 0.004f) }, 36);
            Ball(g, 0.25f, 0.18f, 0.06f, Color.Lerp(skin, Color.white, 0.5f), V(0, 0.36f, 0.345f), false);
            foreach (float s in new[] { -1f, 1f })
            {
                Ball(g, 0.115f, 0.075f, 0.15f, dk, V(0.18f * s, 0.07f, 0.05f));
                Tube(g, "gob_ear" + s, skin, true,
                    new[] { V(0.36f * s, 0.84f, 0), V(0.55f * s, 0.86f, 0), V(0.7f * s, 0.72f, 0.01f), V(0.75f * s, 0.52f, 0.02f) },
                    new[] { R(0.07f, 0.05f), R(0.12f, 0.055f), R(0.105f, 0.05f), R(0.01f, 0.01f) });
                Tube(g, "gob_arm" + s, skin, true, new[] { V(0.37f * s, 0.52f, 0.03f), HandAt(s) }, new[] { R(0.06f, 0.06f), R(0.07f, 0.07f) }, 20);
                if (!twin && s < 0f) Ball(g, 0.09f, 0.085f, 0.09f, skin, HandAt(s));   // 칼 없는 손(칼 쥔 손은 Blade에)
                Ball(g, 0.11f, 0.121f, 0.055f, G.C("fff3a0"), V(0.17f * s, 0.78f, 0.36f), false);
                Ball(g, 0.05f, 0.05f, 0.05f, INK, V(0.17f * s, 0.77f, 0.405f), false);
                Add(g, Toon.Box(V(0.18f, 0.045f, 0.04f)), Color.Lerp(skin, Color.black, 0.6f), V(0.17f * s, 0.92f, 0.365f), false).localRotation = G.R(0, 0, -0.35f * s);
                Add(g, Toon.Cyl(0f, 0.035f, 0.08f, 6), Color.white, V(0.08f * s, 0.6f, 0.405f), false).localRotation = G.R(Mathf.PI, 0, 0);
                Ball(g, 0.072f, 0.042f, 0.015f, G.C("ffb0bf"), V(0.304f * s, 0.67f, 0.317f), false).localRotation = Quaternion.Euler(0, 42f * s, 0);   // 홍조
                if (twin) Add(g, Toon.Box(V(0.14f, 0.035f, 0.03f)), G.C("8a3a2a"), V(0.3f * s, 0.62f, 0.305f), false).localRotation = Quaternion.Euler(0, 38f * s, 0) * G.R(0, 0, 0.5f * s);
            }
        }

        public static Vector3 HandAt(float s) => V(0.52f * s, 0.42f, 0.14f);

        /// 손에 쥔 칼. 고블린 = 넓적한 식칼, 쌍칼 = 짧고 뾰족한 칼. 돌려주는 마디를 돌리면 손을 축으로 돎.
        public static Transform Blade(Transform g, float s, bool twin, Color skin, Color grip, Material steel)
        {
            var w = Toon.Node(g, "blade", HandAt(s)).transform;
            Ball(w, 0.09f, 0.085f, 0.09f, skin, Vector3.zero);
            var hold = Toon.Node(w, "hold", Vector3.zero).transform;
            hold.localRotation = Quaternion.Euler(16f, 0, -12f * s);
            Add(hold, Toon.Cyl(0.035f, 0.035f, 0.24f, 12), grip, V(0, 0.04f, 0));
            Add(hold, Toon.Capsule(0.03f, 0.2f), G.C("8a8aa0"), V(0, 0.17f, 0)).localRotation = Quaternion.Euler(0, 0, 90f);
            var m = twin
                ? Get("blade_twin", () => Slab(0.022f, -0.055f, 0.18f, -0.06f, 0.5f, -0.02f, 0.66f, 0.05f, 0.56f, 0.055f, 0.18f))
                : Get("blade_cleaver", () => Slab(0.024f, -0.065f, 0.18f, -0.09f, 0.62f, -0.04f, 0.7f, 0.09f, 0.7f, 0.12f, 0.6f, 0.075f, 0.18f));
            Toon.AddMat(hold, m, steel, Vector3.zero);
            return w;
        }

        /// 작은 밀짚모자(삐뚤게)
        public static void StrawHat(Transform g)
        {
            var h = Toon.Node(g, "hat", V(0.105f, 1.065f, 0.03f)).transform;
            h.localRotation = Quaternion.Euler(9f, 0, -21f);
            var straw = G.C("f2d27c"); var line = G.C("d3a045");
            Tube(h, "hat_brim", straw, true, new[] { V(0, -0.012f, 0), V(0, -0.006f, 0), V(0, 0.012f, 0), V(0, 0.03f, 0) },
                new[] { R(0.25f, 0.25f), R(0.275f, 0.27f), R(0.262f, 0.258f), R(0.13f, 0.13f) }, 36);
            Tube(h, "hat_top", straw, true, new[] { V(0, 0, 0), V(0, 0.03f, 0), V(0, 0.1f, 0), V(0, 0.15f, 0), V(0, 0.165f, 0) },
                new[] { R(0.152f, 0.152f), R(0.15f, 0.15f), R(0.135f, 0.135f), R(0.08f, 0.08f), R(0.004f, 0.004f) }, 32);
            Tube(h, "hat_band", G.C("c8463c"), false, new[] { V(0, 0.026f, 0), V(0, 0.045f, 0), V(0, 0.066f, 0) }, new[] { R(0.158f, 0.158f), R(0.156f, 0.156f), R(0.151f, 0.151f) }, 32);
            foreach (var r in new[] { R(0.2f, 0.0235f), R(0.235f, 0.0165f), R(0.139f, 0.095f), R(0.113f, 0.125f) })   // 짚 결
                Add(h, Toon.Torus(r.x - 0.005f, r.x + 0.005f), line, V(0, r.y, 0), false);
            foreach (float a in new[] { -150f, -70f, 95f, 160f })   // 삐져나온 짚
            {
                var d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                Tube(h, "hat_straw" + a, straw, true, new[] { d * 0.25f, d * 0.3f + V(0, 0.008f, 0), d * 0.335f + V(0.012f, 0, 0) },
                    new[] { R(0.01f, 0.008f), R(0.008f, 0.007f), R(0.002f, 0.002f) }, 10);
            }
        }

        /// 헐렁한 빨간 두건: 머리에 딱 붙지 않고 위가 봉긋하며 주름이 지고, 뒤로 늘어져 매듭으로 묶임
        public static void RedHood(Transform g)
        {
            var red = G.C("d8344a");
            var h = Toon.Node(g, "hood", V(0, 0.965f, 0)).transform;
            h.localRotation = Quaternion.Euler(-13f, 0, 4f);
            Add(h, Get("hood", () =>
            {
                var m = Loft(
                    new[] { V(0, -0.035f, 0), V(0, 0, 0), V(0, 0.09f, -0.01f), V(0.01f, 0.19f, -0.035f), V(0.035f, 0.27f, -0.11f), V(0.06f, 0.26f, -0.23f), V(0.07f, 0.2f, -0.31f) },
                    new[] { R(0.375f, 0.35f), R(0.4f, 0.375f), R(0.385f, 0.365f), R(0.3f, 0.29f), R(0.18f, 0.18f), R(0.09f, 0.09f), R(0.004f, 0.004f) }, 72);
                var v = m.vertices;
                for (int i = 0; i < v.Length; i++)
                {
                    var q = v[i];
                    float a = Mathf.Atan2(q.x, q.z);
                    float up = Mathf.Clamp01(q.y / 0.12f + 0.35f) * Mathf.Clamp01((0.3f - q.y) / 0.12f);
                    float k = 1f + up * (0.035f * Mathf.Sin(a * 5f + q.y * 9f) + 0.02f * Mathf.Sin(a * 9f - q.y * 14f + 1f));
                    v[i] = V(q.x * k, q.y + 0.014f * Mathf.Sin(a * 3f + 0.6f) * Mathf.Clamp01(1f - q.y / 0.1f), q.z * k);
                }
                m.vertices = v; m.RecalculateNormals(); m.RecalculateBounds();
                return m;
            }), red, Vector3.zero);
            Ball(h, 0.075f, 0.065f, 0.06f, red, V(0.02f, 0, -0.385f));
            foreach (float s in new[] { -1f, 1f })
                Tube(h, "hood_tail" + s, red, true,
                    new[] { V(0.03f + 0.03f * s, -0.01f, -0.4f), V(0.02f + 0.12f * s, -0.04f, -0.5f), V(0.02f + 0.16f * s, -0.17f - 0.03f * s, -0.55f), V(0.02f + 0.22f * s, -0.27f - 0.04f * s, -0.6f) },
                    new[] { R(0.03f, 0.022f), R(0.07f, 0.022f), R(0.078f, 0.02f), R(0.06f, 0.012f) }, 20);
        }

        // ───────── 해골 궁수

        /// 뾰족한 두건 + 로브 + 넓적한 해골(머리와 턱이 한 덩어리, 아래쪽만 올록볼록). 활은 따로(ArcherBow).
        public static void ArcherBody(Transform g)
        {
            var bone = G.C("f4efe6"); var skull = G.C("eef0fb"); var cloak = G.C("5a4a8a");
            Tube(g, "arc_robe", cloak, true, new[] { V(0, 0.03f, 0), V(0, 0.1f, 0), V(0, 0.5f, 0), V(0, 0.8f, 0), V(0, 0.9f, 0) },
                new[] { R(0.4f, 0.37f), R(0.4f, 0.37f), R(0.3f, 0.28f), R(0.2f, 0.19f), R(0.1f, 0.1f) }, 32);
            var h = Toon.Node(g, "head", V(0, 1.12f, 0.02f)).transform;
            h.localRotation = Quaternion.Euler(4f, 0, -6f);
            // 해골은 두건에 꽉 차되 폭만 조금 좁게, 남는 틈은 두건 속 그림자(빛을 안 받는 검정)로 덮음(사용자 2026-12-23)
            var face = Toon.Node(h, "face", Vector3.zero).transform;
            face.localScale = V(SKULL_W, 1f, 1f);
            Add(face, Get("arc_skull", Skull), skull, Vector3.zero);
            var dark = Toon.Unshaded(G.C("0e0a18"));
            dark.SetFloat("_ZWrite", 1f); dark.renderQueue = 2450;
            Toon.AddMat(h, Toon.Sphere(1f, 28), dark, V(0, 0.04f, 0.05f), false).transform.localScale = V(0.36f, 0.33f, 0.2f);
            Tube(h, "arc_hood", cloak, true,
                new[] { V(0, -0.26f, -0.14f), V(0, -0.1f, -0.13f), V(0, 0.1f, -0.1f), V(0, 0.29f, -0.08f), V(0, 0.41f, -0.14f), V(0, 0.43f, -0.29f), V(0, 0.32f, -0.43f) },
                new[] { R(0.27f, 0.19f), R(0.4f, 0.27f), R(0.435f, 0.31f), R(0.32f, 0.26f), R(0.15f, 0.14f), R(0.075f, 0.075f), R(0.004f, 0.004f) }, 36);
            foreach (float s in new[] { -1f, 1f })
            {
                var eye = Tube(face, "arc_eye", INK, false,
                    new[] { V(0, -0.115f, 0), V(0, -0.1f, 0), V(0, -0.03f, 0), V(0, 0.05f, 0), V(0, 0.105f, 0), V(0, 0.12f, 0) },
                    new[] { R(0.02f, 0.01f), R(0.062f, 0.025f), R(0.1f, 0.04f), R(0.084f, 0.035f), R(0.045f, 0.02f), R(0.01f, 0.006f) });
                eye.localPosition = V(0.15f * s, -0.005f, 0.312f);
                eye.localRotation = Quaternion.Euler(-2f, 23f * s, 15f * s);
            }
            Add(face, Get("arc_nose", () => Slab(0.012f, 0f, 0.036f, 0.022f, 0.008f, 0.04f, -0.02f, 0.032f, -0.036f, 0.014f, -0.034f, 0f, -0.018f, -0.014f, -0.034f, -0.032f, -0.036f, -0.04f, -0.02f, -0.022f, 0.008f)),
                INK, V(0, -0.115f, 0.335f), false);
            Tube(g, "arc_armL", cloak, true, new[] { V(-0.17f, 0.76f, 0), V(-0.3f, 0.66f, 0.12f), V(-0.36f, 0.68f, 0.28f) }, new[] { R(0.07f, 0.07f), R(0.08f, 0.08f), R(0.085f, 0.085f) }, 20);
            Ball(g, 0.065f, 0.065f, 0.065f, bone, V(-0.37f, 0.7f, 0.36f));
            Tube(g, "arc_armR", cloak, true, new[] { V(0.17f, 0.76f, 0), V(0.31f, 0.6f, 0.06f), V(0.3f, 0.52f, 0.2f) }, new[] { R(0.07f, 0.07f), R(0.08f, 0.08f), R(0.085f, 0.085f) }, 20);
            Ball(g, 0.06f, 0.06f, 0.06f, bone, V(0.29f, 0.52f, 0.28f));
        }

        /// 활(왼손 자리). 돌려주는 마디 기준 +z = 화살이 나가는 쪽
        public static Transform ArcherBow(Transform g, Material wood)
        {
            var b = Toon.Node(g, "bow", V(-0.38f, 0.7f, 0.38f)).transform;
            Toon.AddMat(b, Get("arc_bow", () => Loft(
                new[] { V(0, -0.52f, -0.2f), V(0, -0.28f, -0.05f), V(0, 0, 0.03f), V(0, 0.28f, -0.05f), V(0, 0.52f, -0.2f) },
                new[] { R(0.018f, 0.018f), R(0.04f, 0.04f), R(0.045f, 0.045f), R(0.04f, 0.04f), R(0.018f, 0.018f) }, 16)), wood, Vector3.zero);
            var str = Toon.Add(b, Toon.Cyl(0.008f, 0.008f, 1.02f, 4), Color.white, V(0, 0, -0.2f), false);
            str.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return b;
        }

        const float SKULL_W = 0.88f;

        static Mesh Skull()
        {
            var m = Loft(
                new[] { V(0, -0.325f, 0.05f), V(0, -0.31f, 0.05f), V(0, -0.25f, 0.05f), V(0, -0.17f, 0.045f), V(0, -0.08f, 0.035f), V(0, 0.06f, 0.02f), V(0, 0.2f, 0), V(0, 0.29f, -0.01f), V(0, 0.32f, -0.01f) },
                new[] { R(0.05f, 0.05f), R(0.15f, 0.14f), R(0.205f, 0.2f), R(0.232f, 0.225f), R(0.325f, 0.285f), R(0.385f, 0.33f), R(0.31f, 0.28f), R(0.14f, 0.13f), R(0.004f, 0.004f) }, 140);
            var v = m.vertices;
            for (int i = 0; i < v.Length; i++)
            {
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.2f, -0.3f, v[i].y));
                if (t <= 0f || v[i].z <= 0f) continue;
                float x = (Mathf.Abs(v[i].x) - 0.068f) / 0.024f, notch = Mathf.Exp(-x * x) * t;   // 이빨 사이 홈 두 곳
                v[i].y += 0.07f * notch; v[i].z -= 0.02f * notch;
            }
            m.vertices = v; m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // ───────── 모양 만들기

        /// 점들을 부드럽게 잇는 곡선을 따라 타원 단면(가로 · 앞뒤 반지름)을 이은 매끈한 덩어리
        static Mesh Loft(Vector3[] p, Vector2[] r, int seg)
        {
            const int SUB = 6;
            int n = p.Length;
            var ce = new List<Vector3>(); var ra = new List<Vector2>();
            for (int i = 0; i < n - 1; i++)
                for (int s = 0; s < (i == n - 2 ? SUB + 1 : SUB); s++)
                {
                    float k = s / (float)SUB;
                    int a = Mathf.Max(i - 1, 0), d = Mathf.Min(i + 2, n - 1);
                    ce.Add(V(Curve(p[a].x, p[i].x, p[i + 1].x, p[d].x, k), Curve(p[a].y, p[i].y, p[i + 1].y, p[d].y, k), Curve(p[a].z, p[i].z, p[i + 1].z, p[d].z, k)));
                    ra.Add(R(Mathf.Max(0.002f, Curve(r[a].x, r[i].x, r[i + 1].x, r[d].x, k)), Mathf.Max(0.002f, Curve(r[a].y, r[i].y, r[i + 1].y, r[d].y, k))));
                }
            var v = new List<Vector3>(); var t = new List<int>();
            int m = ce.Count;
            for (int i = 0; i < m; i++)
            {
                var tan = (ce[Mathf.Min(i + 1, m - 1)] - ce[Mathf.Max(i - 1, 0)]).normalized;
                var side = Vector3.Cross(tan, Mathf.Abs(tan.z) > 0.9f ? Vector3.up : Vector3.forward).normalized;
                var front = Vector3.Cross(side, tan).normalized;
                for (int s = 0; s < seg; s++)
                {
                    float a = s * Mathf.PI * 2f / seg;
                    v.Add(ce[i] + side * (Mathf.Cos(a) * ra[i].x) + front * (Mathf.Sin(a) * ra[i].y));
                }
            }
            for (int i = 0; i < m - 1; i++)
                for (int s = 0; s < seg; s++)
                {
                    int a = i * seg + s, b = i * seg + (s + 1) % seg, c = a + seg, d = b + seg;
                    t.AddRange(new[] { a, c, b, b, c, d });
                }
            int c0 = v.Count, e0 = (m - 1) * seg;
            v.Add(ce[0]); v.Add(ce[m - 1]);
            for (int s = 0; s < seg; s++) t.AddRange(new[] { c0, s, (s + 1) % seg, c0 + 1, e0 + (s + 1) % seg, e0 + s });
            return Finish(v, t);
        }

        static float Curve(float a, float b, float c, float d, float t) =>
            0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);

        /// 납작한 판: xy = 테두리 점(x, y, x, y, …), th = 두께의 반
        static Mesh Slab(float th, params float[] xy)
        {
            int n = xy.Length / 2;
            var mid = Vector3.zero;
            for (int i = 0; i < n; i++) mid += V(xy[i * 2], xy[i * 2 + 1], 0) / n;
            var v = new List<Vector3>(); var t = new List<int>();
            foreach (float z in new[] { th, -th }) for (int i = 0; i < n; i++) v.Add(V(xy[i * 2], xy[i * 2 + 1], z));
            v.Add(mid + V(0, 0, th)); v.Add(mid - V(0, 0, th));
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                t.AddRange(new[] { 2 * n, i, j, 2 * n + 1, n + j, n + i, i, n + i, j, j, n + i, n + j });
            }
            return Finish(v, t);
        }

        static Mesh Finish(List<Vector3> v, List<int> t)
        {
            float vol = 0f;   // 부피가 음수면 안팎이 뒤집힌 것 → 삼각형 방향을 뒤집음
            for (int i = 0; i < t.Count; i += 3) vol += Vector3.Dot(v[t[i]], Vector3.Cross(v[t[i + 1]], v[t[i + 2]]));
            if (vol < 0f) for (int i = 0; i < t.Count; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
            var m = new Mesh();
            m.SetVertices(v); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
