using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 유수검의 물 모양: 튀어 오르는 물기둥(물방울 꼴), 회오리 물줄기, 그것들을 모은 파문찌르기(참고: 사용자 사진 「찌르기」 3장).
    public static partial class FlowFx
    {
        [System.NonSerialized] static Mesh mDrop;
        [System.NonSerialized] static Material mWater, mPale;

        static Material WaterMat { get { if (!mWater) mWater = Toon.Mat(WATER, true, 0.3f, 0.018f); return mWater; } }
        static Material PaleMat { get { if (!mPale) mPale = Toon.Mat(PALE, true, 0.6f, 0.018f); return mPale; } }

        /// 물방울 꼴(밑 = 원점, 끝 = +y 1, 가장 굵은 곳 반지름 1): 아래는 둥글고 위로 갈수록 휘어 들어가며 뾰족
        static Mesh DropMesh()
        {
            if (mDrop) return mDrop;
            const int ROWS = 14, SEG = 12;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            float Rad(float u) => u < 0.22f ? Mathf.Sin(u / 0.22f * Mathf.PI * 0.5f) : Mathf.Pow(Mathf.Clamp01(1f - (u - 0.22f) / 0.78f), 1.45f);
            for (int i = 0; i <= ROWS; i++)
                for (int j = 0; j <= SEG; j++)
                {
                    float u = i / (float)ROWS, a = -j * Mathf.PI * 2f / SEG, r = Rad(u);
                    v.Add(new Vector3(Mathf.Cos(a) * r, u, Mathf.Sin(a) * r));
                    n.Add(new Vector3(Mathf.Cos(a), u < 0.1f ? -0.8f : 0.25f, Mathf.Sin(a)).normalized);
                    c.Add(Color.white);
                    if (i == ROWS || j == SEG) continue;
                    int k = i * (SEG + 1) + j, m = k + SEG + 1;
                    t.AddRange(new[] { k, k + 1, m, k + 1, m + 1, m });
                }
            mDrop = new Mesh { name = "waterDrop" };
            mDrop.SetVertices(v); mDrop.SetNormals(n); mDrop.SetColors(c); mDrop.SetTriangles(t, 0); mDrop.RecalculateBounds();
            return mDrop;
        }

        /// 날아가는 물방울 하나: 나는 쪽을 따라 길쭉하고, 떨어지며 작아짐
        public static void Drip(Vector3 pos, Vector3 vel, Color c, float size)
        {
            var g = Toon.AddMat(Fx.I.transform, DropMesh(), c == PALE ? PaleMat : WaterMat, pos, false);
            var t = g.transform;
            Tw.Run(g, 0.5f, k =>
            {
                float s = k * 0.5f;
                var v = vel + Vector3.down * 14f * s;
                var p = pos + vel * s + Vector3.down * 7f * s * s; p.y = Mathf.Max(p.y, 0.05f);
                float w = size * 0.8f * (1f - k * k);
                t.SetPositionAndRotation(p, Quaternion.FromToRotation(Vector3.down, v));   // 둥근 쪽이 앞, 뾰족한 쪽이 꼬리
                t.localScale = new Vector3(w, w * (2.6f + 0.25f * v.magnitude), w);
            }, () => Object.Destroy(g.gameObject));
        }

        /// 물기둥 하나: dir 쪽으로 쭉 솟았다가 가늘어지며 꺼짐
        static void Jet(Vector3 at, Vector3 dir, float len, float r, float dur, float delay, bool pale)
        {
            Tw.Run(null, 0.001f, null, () =>
            {
                var g = Toon.AddMat(Fx.I.transform, DropMesh(), pale ? PaleMat : WaterMat, at, false);
                var t = g.transform;
                t.rotation = Quaternion.FromToRotation(Vector3.up, dir);
                t.localScale = Vector3.zero;
                Tw.Run(g, dur, k =>
                {
                    float up = G.EaseOutCubic(Mathf.Clamp01(k / 0.3f)), down = 1f - G.EaseInQuad(Mathf.Clamp01((k - 0.35f) / 0.65f));
                    float w = r * Mathf.Min(up * 1.2f, 1f) * down;
                    t.localScale = new Vector3(w, len * up * (0.35f + 0.65f * down), w);
                }, () => Object.Destroy(g.gameObject));
            }, delay, true);
        }

        /// 물 왕관: 둘레로 벌어지며 솟는 물기둥
        static void CrownJets(Vector3 at, int n, float r, float h)
        {
            float a0 = Random.value * 6.28f;
            for (int i = 0; i < n; i++)
            {
                float a = a0 + i * 6.283f / n;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Jet(at + d * r, d * 0.75f + Vector3.up, h * Random.Range(0.75f, 1.2f), 0.11f + 0.05f * h, 0.42f, 0f, i % 3 == 0);
            }
        }

        /// 회오리 물줄기: 축(+y)을 감으며 앞으로 갈수록 좁아지는 관. 매 프레임 꼭짓점만 다시 놓음.
        class Coil
        {
            public readonly Mesh mesh = new Mesh { name = "waterCoil" };
            const int ROWS = 56, SIDES = 6;
            readonly Vector3[] v = new Vector3[ROWS * SIDES], n = new Vector3[ROWS * SIDES];

            public Coil(float len, float wide)
            {
                mesh.MarkDynamic();
                Set(0f, 0.01f, len, wide, 0f, 0f, 3f);
                var c = new Color[v.Length]; for (int i = 0; i < c.Length; i++) c[i] = Color.white;
                mesh.colors = c;
                var t = new List<int>();
                for (int i = 0; i < ROWS - 1; i++)
                    for (int j = 0; j < SIDES; j++)
                    {
                        int a = i * SIDES + j, b = i * SIDES + (j + 1) % SIDES;
                        t.AddRange(new[] { a, b, a + SIDES, b, b + SIDES, a + SIDES });
                    }
                mesh.SetTriangles(t, 0);
                mesh.bounds = new Bounds(Vector3.up * len * 0.5f, new Vector3(wide * 3f, len * 1.2f, wide * 3f));
            }

            Vector3 At(float u, float len, float wide, float phase, float turns)
            {
                float r = wide * Mathf.Pow(Mathf.Clamp01(1f - u), 0.7f) * (0.35f + 0.65f * Mathf.Min(u * 5f, 1f)), a = phase + u * turns * Mathf.PI * 2f;
                return new Vector3(Mathf.Cos(a) * r, u * len, Mathf.Sin(a) * r);
            }

            /// u0 ~ u1 = 지금 보이는 구간(0 뒤 ~ 1 창끝), th = 굵기
            public void Set(float u0, float u1, float len, float wide, float phase, float th, float turns)
            {
                for (int i = 0; i < ROWS; i++)
                {
                    float s = i / (ROWS - 1f), u = Mathf.Lerp(u0, u1, s);
                    var p = At(u, len, wide, phase, turns);
                    var f = (At(u + 0.004f, len, wide, phase, turns) - p).normalized;
                    var o = new Vector3(p.x, 0f, p.z); o = o.sqrMagnitude > 1e-6f ? o.normalized : Vector3.right;
                    var side = Vector3.Cross(f, o).normalized; o = Vector3.Cross(side, f);
                    float w = th * Mathf.Pow(Mathf.Clamp01(Mathf.Sin(s * Mathf.PI)), 0.6f) * (1f + 0.25f * Mathf.Sin(s * 22f - phase * 2f));   // 출렁이는 굵기
                    for (int j = 0; j < SIDES; j++)
                    {
                        float a = j * Mathf.PI * 2f / SIDES;
                        var d = o * Mathf.Cos(a) + side * Mathf.Sin(a);
                        v[i * SIDES + j] = p + d * w; n[i * SIDES + j] = d;
                    }
                }
                mesh.SetVertices(v); mesh.SetNormals(n);
            }
        }

        static void Whirl(Vector3 from, Quaternion rot, float len, float wide, float th, float phase, float turns, float dur, bool pale)
        {
            var c = new Coil(len, wide);
            var g = Toon.AddMat(Fx.I.transform, c.mesh, pale ? PaleMat : WaterMat, from, false);
            g.transform.rotation = rot;
            Tw.Run(g, dur, k =>
            {
                float head = G.EaseOutCubic(Mathf.Clamp01(k / 0.3f)), tail = Mathf.Clamp01((k - 0.25f) / 0.75f);
                c.Set(tail * 0.96f, Mathf.Max(head, tail * 0.96f + 0.02f), len, wide * (1f + 0.35f * k), phase - k * 5f, th * (1f - 0.75f * tail * tail), turns);
            }, () => { Object.Destroy(c.mesh); Object.Destroy(g.gameObject); });
        }

        /// 파문찌르기: 긴 물창 + 창을 감는 회오리 물줄기 셋 + 앞으로 갈수록 크게 솟는 물기둥 + 뚫고 지나간 물 고리.
        /// from = 찌르기 시작한 자리(가슴 높이), len = 창끝까지
        public static void Stab(Vector3 from, Vector3 dir, float len)
        {
            var rot = Quaternion.FromToRotation(Vector3.up, dir);
            var side = Vector3.Cross(Vector3.up, dir);
            // 물창: 뒤는 가늘고 앞쪽이 굵었다가 뾰족. 물방울 꼴을 앞뒤로 둘 겹침
            foreach (var (r, pale, ext) in new[] { (0.46f, false, 1f), (0.24f, true, 1.04f) })
            {
                var g = Toon.AddMat(Fx.I.transform, DropMesh(), pale ? PaleMat : WaterMat, from, false);
                var t = g.transform; t.rotation = rot; t.localScale = Vector3.zero;
                Tw.Run(g, 0.42f, k =>
                {
                    float grow = G.EaseOutCubic(Mathf.Clamp01(k / 0.22f)), gone = G.EaseInQuad(Mathf.Clamp01((k - 0.35f) / 0.65f));
                    float a = len * 0.9f * gone, b = len * ext * grow;   // 뒤부터 앞으로 빠져나가며 가늘어짐
                    t.position = from + dir * a;
                    float w = r * (1f - 0.85f * gone);
                    t.localScale = new Vector3(w, Mathf.Max(b - a, 0.01f), w);
                }, () => Object.Destroy(g.gameObject));
            }
            Whirl(from, rot, len, 1.05f, 0.13f, 0f, 2.3f, 0.5f, false);
            Whirl(from, rot, len, 1.05f, 0.1f, Mathf.PI, 2.3f, 0.54f, false);
            Whirl(from, rot, len * 0.95f, 0.7f, 0.055f, 1.6f, 3f, 0.46f, true);
            // 바닥에서 앞으로 쏠려 솟는 물기둥: 멀수록 크게
            const int N = 9;
            for (int i = 0; i < N; i++)
            {
                float u = (i + 0.6f) / N, h = Mathf.Lerp(0.45f, 1.7f, u * u) * Random.Range(0.85f, 1.15f);
                for (int s = -1; s <= 1; s += 2)
                {
                    var at = from + dir * len * (0.22f + 0.72f * u) + side * s * (0.5f + 0.3f * Random.value);
                    at.y = 0f;
                    Jet(at, dir * 0.9f + side * s * 0.6f + Vector3.up, h, 0.1f + 0.1f * h, 0.46f, 0.015f + 0.09f * u, (i + (s > 0 ? 1 : 0)) % 3 == 0);
                }
            }
            for (int i = 0; i < 3; i++) CartoonFx.WaterRing(from + dir * len * (0.34f + 0.26f * i), dir, 0.75f + 0.28f * i, 0.03f + 0.04f * i);
            CartoonFx.WaterBurst(from + dir * len, 1.5f, 0.4f, 0.06f);
            Splash(from + dir * len, dir, 14);
            for (int i = 0; i < 12; i++) Drip(from + dir * Random.Range(0.6f, len), dir * Random.Range(1f, 5f) + Random.insideUnitSphere * 2.5f + Vector3.up * 2.5f, i % 2 == 0 ? WATER : PALE, Random.Range(0.06f, 0.11f));
        }
    }
}
