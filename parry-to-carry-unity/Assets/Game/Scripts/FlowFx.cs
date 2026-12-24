using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ptc
{
    /// 유수검 이펙트: 물방울 · 회피패링 물결 · 파문찌르기 물창 · 발밑의 파문 고리(파문 수 + 다음 행동까지 남은 시간) · 출렁이는 물줄기 메시.
    /// 납작한 색 + 얇은 잉크. 회전베기의 하늘 · 파랑과 구분되게 청록.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class FlowFx
    {
        public static readonly Color WATER = G.C("43e0d2"), DEEP = G.C("1490b8"), PALE = G.C("e2fffb");

        static GameMain M => GameMain.I;

        /// 물방울: dir 쪽으로 튀며 위로 솟았다가 떨어짐
        public static void Splash(Vector3 pos, Vector3 dir, int n)
        {
            for (int i = 0; i < n; i++)
            {
                var d = (dir + Random.insideUnitSphere * 0.8f).normalized;
                Fx.Drop(pos + Random.insideUnitSphere * 0.15f, d * Random.Range(2.5f, 5.5f) + Vector3.up * Random.Range(1f, 3f), i % 3 == 0 ? PALE : i % 3 == 1 ? WATER : DEEP, Random.Range(0.06f, 0.11f));
            }
        }

        /// 물방울이 둘레로 왕관처럼 솟음
        static void Crown(Vector3 at, int n, float speed)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i * 6.283f / n;
                Fx.Drop(at, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * speed + Vector3.up * Random.Range(3.5f, 5.5f), i % 2 == 0 ? WATER : PALE, Random.Range(0.07f, 0.12f));
            }
        }

        /// 회피패링 성공. heavy = 노란 강공격(수룡)
        public static void Evade(Player p, bool heavy)
        {
            var at = p.transform.position + Vector3.up * 0.08f;
            Fx.Ring(at, WATER, heavy ? 3.6f : 2.4f, true);
            Crown(at + Vector3.up * 0.15f, heavy ? 16 : 10, heavy ? 3.6f : 2.6f);
            Sfx.Play("pop", 1.5f, -6f);
            p.LookKick(1f);
        }

        /// [유수]에 들어감
        public static void Enter(Player p)
        {
            var at = p.transform.position + Vector3.up * 0.08f;
            Fx.Ring(at, WATER, 3f, true);
            Tw.Run(null, 0.08f, null, () => Fx.Ring(at, Fx.C_WHITE, 2f, true));
            Crown(at + Vector3.up * 0.15f, 12, 3f);
            Sfx.Play("charge", 2.2f, -10f); Sfx.Play("pop", 1.2f, -5f);
            p.LookKick(1f);
        }

        /// 파문 3개가 다 모임
        public static void Ready(Player p)
        {
            CartoonFx.Glint(p.Chest + Vector3.up * 0.6f, 0.9f, WATER);
            p.LookKick(1f);
        }

        /// 파문찌르기: 물창이 앞으로 확 뻗고, 지나간 자리에 고리 셋이 차례로 퍼짐
        public static void Stab(Vector3 from, Vector3 dir, float reach)
        {
            var rot = Quaternion.FromToRotation(Vector3.up, dir);   // 원뿔(끝이 +y)을 앞으로 눕힘
            foreach (var (r0, c, em, ext) in new[] { (0.26f, WATER, 0.35f, 1f), (0.12f, PALE, 0.8f, 1.05f) })
            {
                var m = Toon.Mat(c, c != PALE, em, 0.02f);
                var g = Toon.AddMat(Fx.I.transform, Toon.Cyl(0f, 1f, 1f, 10), m, from, false);
                var t = g.transform;
                t.rotation = rot;
                t.localScale = Vector3.zero;
                Tw.Run(g, 0.34f, k =>
                {
                    float grow = G.EaseOutCubic(Mathf.Clamp01(k / 0.2f)), thin = 1f - G.EaseInQuad(Mathf.Clamp01((k - 0.25f) / 0.75f));
                    float len = (reach - 0.35f) * ext * grow;
                    t.position = from + dir * (0.35f + len * 0.5f);
                    t.localScale = new Vector3(r0 * thin, len, r0 * thin);
                }, () => { Object.Destroy(m); Object.Destroy(g.gameObject); });
            }
            for (int i = 0; i < 3; i++)
            {
                var at = from + dir * reach * (0.36f + 0.27f * i);
                float size = 0.75f + 0.3f * i;
                Tw.Run(null, 0.03f + 0.045f * i, null, () =>
                {
                    var m = Toon.Mat(WATER, true, 0.3f, 0.02f);
                    var g = Toon.AddMat(Fx.I.transform, Toon.Torus(0.86f, 1f, 28, 8), m, at, false);
                    var t = g.transform; t.rotation = rot;
                    Tw.Run(g, 0.36f, k =>
                    {
                        float s = size * Mathf.Lerp(0.35f, 1.15f, G.EaseOutCubic(k)), thin = 1f - G.EaseInQuad(Mathf.Clamp01((k - 0.35f) / 0.65f));
                        t.localScale = new Vector3(s, Mathf.Max(s * thin, 0.001f), s);
                        m.SetFloat("_Alpha", thin);
                    }, () => { Object.Destroy(m); Object.Destroy(g.gameObject); });
                });
            }
            Splash(from + dir * reach, dir, 12);
            for (int i = 0; i < 8; i++) Fx.Drop(from + dir * Random.Range(0.6f, reach), Random.insideUnitSphere * 2f + Vector3.up * 2f, i % 2 == 0 ? WATER : PALE, Random.Range(0.05f, 0.09f));
        }

        // ───────── 발밑: 바깥 고리 1~3개 = 파문, 안쪽 고리 = 유수에서 다음 행동까지 남은 시간(줄어듦)

        const int SEG = 48;
        static Transform feet; static Mesh arc; static Transform arcT;
        static readonly Transform[] rings = new Transform[Flow.RIPPLE_MAX];
        static int arcN;

        public static void Feet(Vector3 at, float k, int ripple)
        {
            if (k <= 0f && ripple == 0) { FeetOff(); return; }
            if (!feet)
            {
                feet = Toon.Node(null, "flowFeet", Vector3.zero).transform;
                var mat = Fx.InkMat(WATER);
                arc = Band(0.56f, 0.09f); arcN = SEG;
                arcT = Toon.AddMat(feet, arc, Fx.InkMat(PALE), Vector3.zero, false).transform;
                for (int i = 0; i < rings.Length; i++) rings[i] = Toon.AddMat(feet, Band(0.82f + 0.24f * i, 0.055f), mat, Vector3.zero, false).transform;
            }
            if (!feet.gameObject.activeSelf) feet.gameObject.SetActive(true);
            feet.position = new Vector3(at.x, 0.075f, at.z);
            feet.rotation = Quaternion.Euler(0f, M.camYaw * Mathf.Rad2Deg, 0f);
            for (int i = 0; i < rings.Length; i++)
            {
                bool show = i < ripple;
                if (rings[i].gameObject.activeSelf != show) rings[i].gameObject.SetActive(show);
                if (show) rings[i].localScale = Vector3.one * (1f + 0.045f * Mathf.Sin(Time.time * 6f - i * 1.1f));
            }
            int n = Mathf.CeilToInt(SEG * k);
            if (arcT.gameObject.activeSelf != n > 0) arcT.gameObject.SetActive(n > 0);
            if (n > 0 && n != arcN) { arcN = n; arc.SetSubMesh(0, new SubMeshDescriptor(0, n * 18), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices); }
        }

        public static void FeetOff() { if (feet && feet.gameObject.activeSelf) feet.gameObject.SetActive(false); }

        /// 바닥 띠(바깥 반지름 r, 폭 w): 잉크 · 색 · 잉크. 조각 순서대로 이어져 앞에서 n조각만 그리면 호가 됨.
        static Mesh Band(float r, float w)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            Color ink = new Color(0, 0, 0, 0.85f), col = new Color(1, 0.1f, 0, 1f);
            float b = 0.016f;
            for (int i = 0; i < SEG; i++)
            {
                float a0 = -i * Mathf.PI * 2f / SEG, a1 = -(i + 1) * Mathf.PI * 2f / SEG;
                Vector3 u = new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0)), q = new Vector3(Mathf.Sin(a1), 0, Mathf.Cos(a1));
                foreach (var (r0, r1, cc) in new[] { (r - w, r - w + b, ink), (r - w + b, r - b, col), (r - b, r, ink) })
                {
                    int k = v.Count;
                    v.Add(u * r0); v.Add(u * r1); v.Add(q * r1); v.Add(q * r0);
                    for (int j = 0; j < 4; j++) c.Add(cc);
                    t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                }
            }
            var m = new Mesh { name = "flowBand" };
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 3.4f);
            return m;
        }

        /// 출렁이는 물줄기(+y 쪽으로 가늘어짐, 앞뒤로 납작). 매 프레임 꼭짓점만 다시 놓음.
        public class Stream
        {
            public readonly Mesh mesh;
            readonly int rows, sides;
            readonly Vector3[] v, n;

            public Stream(int rows, int sides)
            {
                this.rows = rows; this.sides = sides;
                v = new Vector3[rows * sides]; n = new Vector3[rows * sides];
                var col = new Color[v.Length]; var t = new List<int>();
                for (int i = 0; i < col.Length; i++) col[i] = Color.white;
                for (int i = 0; i < rows - 1; i++)
                    for (int j = 0; j < sides; j++)
                    {
                        int a = i * sides + j, b = i * sides + (j + 1) % sides, c = a + sides, d = b + sides;
                        t.AddRange(new[] { a, b, c, b, d, c });
                    }
                mesh = new Mesh { name = "stream" };
                mesh.MarkDynamic();
                Set(0f, 0.09f, 1.2f, 0.03f, 0f);
                mesh.colors = col;
                mesh.SetTriangles(t, 0);
                mesh.bounds = new Bounds(new Vector3(0f, 0.6f, 0f), new Vector3(0.7f, 1.7f, 0.7f));
            }

            public void Set(float time, float r, float len, float wave, float phase)
            {
                for (int i = 0; i < rows; i++)
                {
                    float u = i / (rows - 1f);
                    float w = Mathf.Min(0.55f + u * 2.2f, 1f) * Mathf.Sqrt(Mathf.Max(1f - Mathf.Pow(u, 2.4f), 0f)) * (1f + 0.2f * Mathf.Sin(u * 15f - time * 9f + phase));
                    var c = new Vector3(Mathf.Sin(u * 8.5f - time * 6.5f + phase) * wave * Mathf.Sqrt(u), u * len, Mathf.Cos(u * 6.5f - time * 5.5f + phase) * wave * 0.6f * u);
                    for (int j = 0; j < sides; j++)
                    {
                        float a = -j * Mathf.PI * 2f / sides;
                        var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        v[i * sides + j] = c + new Vector3(d.x * r * w, 0f, d.z * r * w * 0.5f);
                        n[i * sides + j] = new Vector3(d.x * 0.5f, u > 0.9f ? 0.8f : 0f, d.z).normalized;
                    }
                }
                mesh.SetVertices(v);
                mesh.SetNormals(n);
            }
        }
    }
}
