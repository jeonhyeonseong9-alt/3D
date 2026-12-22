using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 몸 모양 그대로 남기는 잔상(셰이더 Ptc/Ghost): 녹타 · 쌍칼 고블린의 빠른 이동. 한 가지 색 실루엣이 점무늬로 걷힘.
    public class Ghosts : MonoBehaviour
    {
        struct Part { public Mesh mesh; public int sub; public Matrix4x4 m; }
        class Ghost { public List<Part> parts = new List<Part>(); public MaterialPropertyBlock b = new MaterialPropertyBlock(); public float age, life; public Vector3 at; }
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
                _i.mat = new Material(Toon.GhostShader);
                return _i;
            }
        }

        /// root 아래 몸을 지금 자세 그대로 남김
        public static void Snap(Transform root, Color main, Color deep, float life)
        {
            if (!root) return;
            var i = I;
            if (i.list.Count >= MAX) i.list.RemoveAt(0);
            var g = new Ghost { life = life, at = root.position };
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || !Shown(r.transform, root)) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                var ms = r.sharedMaterials;
                for (int s = 0; s < Mathf.Min(mf.sharedMesh.subMeshCount, ms.Length); s++)
                    if (ms[s] && ms[s].shader == Toon.ToonShader) g.parts.Add(new Part { mesh = mf.sharedMesh, sub = s, m = r.transform.localToWorldMatrix });
            }
            g.b.SetColor("_Main", main); g.b.SetColor("_Deep", deep);
            i.list.Add(g);
        }

        // 스스로 꺼 둔 부품은 빼되, 몸 전체가 숨은 상태(사라지는 순간)는 그대로 찍음
        internal static bool Shown(Transform t, Transform root)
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
                g.b.SetFloat("_T", g.age / g.life);
                var rp = new RenderParams(mat) { matProps = g.b, worldBounds = new Bounds(g.at + Vector3.up, Vector3.one * 12f), shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false };
                foreach (var p in g.parts)
                {
                    if (p.mesh) Graphics.RenderMesh(rp, p.mesh, p.sub, p.m);
                }
            }
        }

        void OnDestroy() { if (mat) Destroy(mat); }
    }
}
