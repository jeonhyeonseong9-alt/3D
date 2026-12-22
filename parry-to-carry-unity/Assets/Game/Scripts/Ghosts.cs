using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 몸 모양 그대로 남기는 잔상(셰이더 Ptc/Holo).
    /// 홀로그램 = 플레이어 회피: 가로 주사선 · 가장자리 빛 · 옆으로 튀는 노이즈, 줄 단위로 꺼짐.
    /// 납작 = 녹타 · 쌍칼 고블린의 빠른 이동: 한 가지 색 실루엣이 점무늬로 걷힘.
    public class Ghosts : MonoBehaviour
    {
        struct Part { public Mesh mesh; public int sub; public Matrix4x4 m; public Transform t; }
        class Ghost { public List<Part> parts = new List<Part>(); public MaterialPropertyBlock b = new MaterialPropertyBlock(); public float age, life; public bool live, holo; public Vector3 at; }
        const int MAX = 14;
        readonly List<Ghost> list = new List<Ghost>();
        Material mat;
        static Ghosts _i;
        static Ghosts I
        {
            get
            {
                if (_i) return _i;
                _i = new GameObject("Ghosts").AddComponent<Ghosts>();
                _i.mat = new Material(Toon.HoloShader);
                return _i;
            }
        }

        /// root 아래 몸을 지금 자세 그대로 남김. live = 몸을 계속 따라다님(회피 중 몸을 덮는 홀로그램).
        public static void Snap(Transform root, Color main, Color deep, float life, bool holo, bool live = false, float glitch = 0.1f, float delay = 0f)
        {
            if (!root) return;
            var i = I;
            if (i.list.Count >= MAX) i.list.RemoveAt(0);
            var g = new Ghost { life = life, live = live, holo = holo, age = -delay, at = root.position };
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || !Shown(r.transform, root)) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                var ms = r.sharedMaterials;
                for (int s = 0; s < Mathf.Min(mf.sharedMesh.subMeshCount, ms.Length); s++)
                    if (ms[s] && ms[s].shader == Toon.ToonShader) g.parts.Add(new Part { mesh = mf.sharedMesh, sub = s, m = r.transform.localToWorldMatrix, t = r.transform });
            }
            g.b.SetColor("_Main", main); g.b.SetColor("_Deep", deep);
            g.b.SetFloat("_Holo", holo ? 1f : 0f); g.b.SetFloat("_Inf", live ? 0.02f : 0f);
            g.b.SetFloat("_Glitch", glitch); g.b.SetFloat("_Seed", Random.value * 10f);
            i.list.Add(g);
        }

        // 스스로 꺼 둔 부품은 빼되, 몸 전체가 숨은 상태(사라지는 순간)는 그대로 찍음
        static bool Shown(Transform t, Transform root)
        {
            for (; t && t != root; t = t.parent) if (!t.gameObject.activeSelf) return false;
            return true;
        }

        public static void Clear() { if (_i) _i.list.Clear(); }

        void LateUpdate()
        {
            for (int n = list.Count - 1; n >= 0; n--)
            {
                var g = list[n];
                g.age += Time.deltaTime;
                if (g.age >= g.life) { list.RemoveAt(n); continue; }
                if (g.age < 0f) continue;   // 지금 자세를 찍어 두고 조금 뒤에 나타남
                float k = g.age / g.life;
                g.b.SetFloat("_T", g.live ? Mathf.Clamp01((k - 0.7f) / 0.3f) : g.holo ? k * k : k);
                var rp = new RenderParams(mat) { matProps = g.b, worldBounds = new Bounds(g.at + Vector3.up, Vector3.one * 12f), shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false };
                foreach (var p in g.parts)
                {
                    if (!p.mesh || (g.live && !p.t)) continue;
                    Graphics.RenderMesh(rp, p.mesh, p.sub, g.live ? p.t.localToWorldMatrix : p.m);
                }
            }
        }

        void OnDestroy() { if (mat) Destroy(mat); }
    }
}
