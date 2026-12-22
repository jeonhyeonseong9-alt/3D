using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 스미어 프레임(만화 동화의 「늘어난 한 컷」): 튀어 나가는 동안 몸 뒤쪽이 지나온 쪽으로 쭉 늘어나고, 멈추면 꼬리가 몸으로 빨려 들어옴.
    /// 플레이어 회피 · 혈인 물기 돌진(사용자 2026-12-23: 홀로그램 대신 스미어만, 주황 + 하늘). 셰이더 Ptc/Smear.
    public class Smear : MonoBehaviour
    {
        const float FOLLOW = 0.78f, CATCH_UP = 0.1f;   // 지나온 거리 중 늘어나는 비율 · 멈춘 뒤 꼬리가 따라붙는 시간
        struct Part { public Mesh mesh; public int sub; public Transform t; }
        readonly List<Part> parts = new List<Part>();
        Material mat;
        Transform root;
        Vector3 from, dir;
        float max, len, endLen, endT = -1f, age;
        static Smear _i;

        /// root(몸)가 dir로 튀어 나가기 시작. max = 가장 길 때(m), skip = 늘이지 않을 부품(가는 검은 실처럼 보여서 뺌)
        public static void Begin(Transform root, Vector3 dir, float max, Color body, Color tail, Transform skip = null)
        {
            if (!_i)
            {
                _i = new GameObject("Smear").AddComponent<Smear>();
                _i.mat = new Material(Toon.SmearShader);
            }
            _i.root = root; _i.dir = G.Flat(dir).normalized; _i.max = max; _i.from = root.position;
            _i.len = 0f; _i.age = 0f; _i.endT = -1f; _i.enabled = true;
            _i.mat.SetColor("_Main", body); _i.mat.SetColor("_Deep", tail);
            _i.mat.SetFloat("_Seed", Random.value * 10f);
            _i.Collect(skip);
        }

        /// 돌진이 끝남: 꼬리가 몸으로 따라붙으며 사라짐
        public static void End()
        {
            if (!_i || !_i.enabled || _i.endT >= 0f) return;
            _i.endT = 0f; _i.endLen = _i.len;
        }

        public static void Clear() { if (_i) _i.enabled = false; }

        void Collect(Transform skip)
        {
            parts.Clear();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || (skip && r.transform.IsChildOf(skip)) || !Ghosts.Shown(r.transform, root)) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                var ms = r.sharedMaterials;
                for (int s = 0; s < Mathf.Min(mf.sharedMesh.subMeshCount, ms.Length); s++)
                    if (ms[s] && ms[s].shader == Toon.ToonShader) parts.Add(new Part { mesh = mf.sharedMesh, sub = s, t = r.transform });
            }
        }

        void LateUpdate()
        {
            if (!root) { enabled = false; return; }
            age += Time.deltaTime;
            if (age > 0.4f) End();   // 도중에 끊겨도 남지 않게
            if (endT < 0f) len = Mathf.Min(Mathf.Max(Vector3.Dot(root.position - from, dir), 0f) * FOLLOW, max);
            else
            {
                endT += Time.deltaTime;
                if (endT >= CATCH_UP) { enabled = false; return; }
                len = endLen * (1f - G.EaseInQuad(endT / CATCH_UP));
            }
            if (len < 0.12f) return;
            mat.SetVector("_Root", root.position); var up = root.up; var back = -dir; mat.SetVector("_Back", new Vector4(back.x, 0f, back.z, Vector3.Dot(up, dir) / Mathf.Max(up.y, 0.3f))); mat.SetFloat("_Len", len);
            var rp = new RenderParams(mat) { worldBounds = new Bounds(root.position, Vector3.one * (max * 2f + 4f)), shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false };
            foreach (var p in parts)
                if (p.mesh && p.t) Graphics.RenderMesh(rp, p.mesh, p.sub, p.t.localToWorldMatrix);
        }

        void OnDestroy() { if (mat) Destroy(mat); }
    }
}
