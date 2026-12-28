using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 낙뢰 룬의 번개: 굵은 지그재그 띠 하나(잉크 → 파랑 → 하늘 → 흰 심)와 곁가지 둘. 카메라를 향해 서고, 한 번 꺾임이 바뀐 뒤 가늘어지며 사라짐.
    public class RuneBolt : MonoBehaviour
    {
        const float LIFE = 0.36f; const int N = 7;
        static readonly Color[] COL = { G.C("1b1446"), G.C("4a6bff"), G.C("8fe6ff"), Color.white };
        static readonly float[] W = { 1.28f, 1f, 0.66f, 0.32f };
        readonly Mesh[] mesh = new Mesh[4]; readonly Material[] mat = new Material[4];
        readonly List<Vector2[]> path = new List<Vector2[]>(); readonly List<Vector3> vs = new List<Vector3>(); readonly List<int> ts = new List<int>();
        float h, w, t; bool swapped;

        public static void Spawn(Vector3 ground, float height, float width)
        {
            var b = new GameObject("runebolt").AddComponent<RuneBolt>(); b.transform.position = ground; b.h = height; b.w = width;
            for (int i = 0; i < 4; i++)
            {
                b.mesh[i] = new Mesh { name = "bolt" }; b.mat[i] = Toon.Unshaded(COL[i]); b.mat[i].renderQueue = 3010 + i;
                Toon.AddMat(b.transform, b.mesh[i], b.mat[i], new Vector3(0, 0, -0.02f * i), false);
            }
            b.Jag(); b.Draw();
        }

        void Jag()
        {
            path.Clear(); float sw = w * 1.15f, side = Random.value < 0.5f ? -1f : 1f; var m = new Vector2[N];
            for (int i = 0; i < N; i++)
            {
                float u = i / (N - 1f);
                m[i] = i == N - 1 ? Vector2.zero : new Vector2((side * (i % 2 == 0 ? 1f : -1f) * Random.Range(0.55f, 1f) + (1f - u) * 0.6f) * sw, h * (1f - u) + (i == 0 ? 0f : Random.Range(-0.06f, 0.06f) * h));
            }
            path.Add(m);
            foreach (int at in new[] { 2, 4 })   // 곁가지: 꺾인 모서리에서 바깥 아래로
            {
                var o = m[at]; float s = Mathf.Sign(o.x - m[at + 1].x);
                path.Add(new[] { o, o + new Vector2(s * w * 1.5f, -h * 0.07f), o + new Vector2(s * w * 1.9f, -h * 0.16f), o + new Vector2(s * w * 3f, -h * 0.25f) });
            }
        }

        void Draw()
        {
            float k = t < 0.05f ? 1.25f : t < 0.2f ? 1f : Mathf.Clamp01(1f - (t - 0.2f) / (LIFE - 0.2f));
            for (int l = 0; l < 4; l++)
            {
                vs.Clear(); ts.Clear();
                for (int p = 0; p < path.Count; p++)
                {
                    var q = path[p]; float half = 0.5f * w * k * W[l] * (p == 0 ? 1f : 0.42f);
                    for (int i = 0; i < q.Length; i++)
                    {
                        float u = i / (q.Length - 1f);
                        Vector2 a = i > 0 ? (q[i] - q[i - 1]).normalized : (q[1] - q[0]).normalized, b = i < q.Length - 1 ? (q[i + 1] - q[i]).normalized : a;
                        var n = new Vector2(-(a.y + b.y), a.x + b.x).normalized; float mit = Mathf.Min(1f / Mathf.Max(Vector2.Dot(n, new Vector2(-a.y, a.x)), 0.4f), 1.7f);
                        float wide = half * mit * (p == 0 ? Mathf.Lerp(0.75f, 1f, Mathf.Clamp01(u * 3f)) * Mathf.Clamp01((1f - u) * 2.2f + 0.16f) : 1f - u);
                        vs.Add(q[i] + n * wide); vs.Add(q[i] - n * wide);
                        if (i > 0) { int c = vs.Count; ts.Add(c - 4); ts.Add(c - 3); ts.Add(c - 2); ts.Add(c - 3); ts.Add(c - 1); ts.Add(c - 2); }
                    }
                }
                mesh[l].Clear(); mesh[l].SetVertices(vs); mesh[l].SetTriangles(ts, 0); mesh[l].RecalculateBounds();
            }
        }

        void LateUpdate()
        {
            var f = G.Flat(transform.position - GameMain.I.cam.transform.position); if (f.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(f);
            float dt = Time.deltaTime; if (dt <= 0f) return;
            t += dt; if (t >= LIFE) { Destroy(gameObject); return; }
            if (!swapped && t > 0.08f) { swapped = true; Jag(); }
            Draw();
        }

        void OnDestroy() { for (int i = 0; i < 4; i++) { if (mesh[i]) Destroy(mesh[i]); if (mat[i]) Destroy(mat[i]); } }
    }
}
