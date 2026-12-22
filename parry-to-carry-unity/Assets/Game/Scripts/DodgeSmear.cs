using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 회피(혈인 물기 돌진 포함) 궤적: 몸이 지나온 쪽으로 쭉 늘어난 것처럼, 부위마다 제 색으로 뒤로 당겨 그리고
    /// 긁어낸 선(스크래치)으로 끊음. 멈추면 끝부터 긁혀 나가며 몸으로 돌아옴. 셰이더 Ptc/Smear.
    public class DodgeSmear : MonoBehaviour
    {
        const float LAG = 0.17f, FADE = 0.17f, MAX_LEN = 2.6f;
        struct Src { public MeshRenderer r; public Mesh mesh; public Material[] mats; }
        readonly List<Src> src = new List<Src>();
        readonly List<(float t, Vector3 p)> path = new List<(float, Vector3)>();
        Material mat;
        MaterialPropertyBlock mpb;
        float t, stopT = -1f, seed;
        bool on;

        /// vis = 몸 전체가 달린 마디
        public void Begin(Transform vis)
        {
            if (!mat) { mat = new Material(Toon.SmearShader); mpb = new MaterialPropertyBlock(); }
            src.Clear(); path.Clear();
            foreach (var r in vis.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf && mf.sharedMesh) src.Add(new Src { r = r, mesh = mf.sharedMesh, mats = r.sharedMaterials });
            }
            t = 0f; stopT = -1f; seed = Random.value; on = true;
        }

        public void Stop() { if (on && stopT < 0f) stopT = t; }

        public void Clear() { on = false; }

        void LateUpdate()
        {
            if (!on) return;
            t += Time.deltaTime;
            var pos = transform.position;
            path.Add((t, pos));
            if (t > 1f) Stop();
            float gone = stopT < 0f ? 0f : Mathf.Clamp01((t - stopT) / FADE);
            if (gone >= 1f) { on = false; return; }
            // 조금 전 자리까지 늘어남
            float want = t - LAG;
            while (path.Count > 2 && path[1].t < want) path.RemoveAt(0);
            var back = path[0].p - pos; back.y = 0f;
            float len = back.magnitude;
            if (len < 0.55f) return;
            back /= len;
            var cam = Camera.main;
            // 앞으로 회피하면 잔상이 카메라 쪽으로 늘어나 몸을 가림 → 그만큼 짧고 성기게
            float open = cam ? Mathf.Clamp01(Vector3.Dot(back, G.Flat(cam.transform.position - pos).normalized)) : 0f;
            len = Mathf.Min(len, MAX_LEN) * (1f - 0.3f * open);
            var tint = Blood.Tint(Fx.C_CYAN);
            var rp = new RenderParams(mat) { matProps = mpb, worldBounds = new Bounds(pos + Vector3.up, Vector3.one * 9f), shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false };
            foreach (var s in src)
            {
                if (!s.r) continue;
                var mtx = s.r.transform.localToWorldMatrix;
                int n = Mathf.Min(s.mesh.subMeshCount, s.mats.Length);
                for (int i = 0; i < n; i++)
                {
                    var m = s.mats[i];
                    if (!m || m.shader != Toon.ToonShader || m.GetTexture("_BaseMap")) continue;   // 눈 · 볼 그림은 뺌
                    var c = m.GetColor("_BaseColor");
                    mpb.SetColor("_Col", Color.Lerp(c, Color.white, 0.12f));
                    mpb.SetColor("_Tail", Color.Lerp(c, tint, 0.78f));
                    mpb.SetVector("_Back", new Vector4(back.x, back.y, back.z, len));
                    mpb.SetVector("_Org", mtx.MultiplyPoint3x4(s.mesh.GetSubMesh(i).bounds.center));
                    mpb.SetFloat("_K", gone);
                    mpb.SetFloat("_Seed", seed);
                    mpb.SetFloat("_Open", open);
                    Graphics.RenderMesh(rp, s.mesh, i, mtx);
                }
            }
        }

        void OnDestroy() { if (mat) Destroy(mat); }
    }
}
