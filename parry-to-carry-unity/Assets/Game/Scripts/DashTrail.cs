using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 회피 · 혈인 물기 돌진의 궤적(사용자 2026-12-23). 세 겹:
    /// ① 쫓아오는 잔상: 빨강 · 노랑 · 파랑 반투명 몸이 뒤에 벌어져 따라오다가, 멈추면 차례로 몸에 합쳐짐(catch-up ghost)
    /// ② 색 줄: 머리 · 두 손 · 두 발에서만 뻗고, 꼬리 쪽은 바코드처럼 끊김(color streak)
    /// ③ 번지는 빛: 지나온 길에 주황 · 하늘이 번갈아 늘어나 남았다가 빠르게 사라짐
    public class DashTrail : MonoBehaviour
    {
        const float CATCH = 0.13f, CATCH_STEP = 0.05f;        // 멈춘 뒤 첫 잔상이 합쳐지는 시간 · 다음 잔상마다 더 걸리는 시간
        const float LINE_OUT = 0.16f, GLOW_HOLD = 0.08f, GLOW_OUT = 0.16f;
        struct Part { public Mesh mesh; public int sub; public Transform t; }
        class Line { public Transform t; public Material m; public Vector3 from; public float halfW; }
        readonly List<Part> parts = new List<Part>();
        readonly Material[] ghost = new Material[3];
        readonly Line[] lines = new Line[5];
        Line glow;
        Transform root;
        System.Func<int, Vector3> anchor;   // 0 머리 · 1, 2 손 · 3, 4 발(월드 위치)
        Vector3 from, dir, stopAt;
        float endT = -1f, age, gone;        // gone = 멈출 때까지 움직인 거리
        static DashTrail _i;

        static DashTrail I
        {
            get
            {
                if (_i) return _i;
                _i = new GameObject("DashTrail").AddComponent<DashTrail>();
                for (int k = 0; k < 3; k++)
                {
                    _i.ghost[k] = new Material(Toon.DashGhostShader) { renderQueue = 3020 + (2 - k) };   // 먼 잔상부터
                    _i.ghost[k].SetFloat("_Ref", 41 + k);
                }
                for (int k = 0; k < 5; k++) _i.lines[k] = _i.NewLine(0f, k == 0 ? 0.13f : k < 3 ? 0.075f : 0.085f);
                _i.glow = _i.NewLine(1f, 0.85f);
                return _i;
            }
        }

        Line NewLine(float kind, float halfW)
        {
            var m = new Material(Toon.DashStreakShader);
            m.SetFloat("_Kind", kind); m.SetFloat("_W", halfW);
            if (kind > 0.5f) { m.SetFloat("_Dst", 1f); m.renderQueue = 3040; }
            var r = Toon.AddMat(transform, CartoonFx.Plane, m, Vector3.zero, false);
            r.receiveShadows = false;
            r.gameObject.SetActive(false);
            return new Line { t = r.transform, m = m, halfW = halfW };
        }

        public static void Begin(Transform root, Vector3 dir, System.Func<int, Vector3> anchor)
        {
            var i = I;
            i.root = root; i.dir = G.Flat(dir).normalized; i.from = root.position; i.anchor = anchor;
            i.endT = -1f; i.age = 0f; i.gone = 0f; i.enabled = true;
            bool blood = Blood.Stained;   // 피로 물든 뒤에는 다른 플레이어 이펙트처럼 핏빛 계열
            var c = blood ? new[] { Blood.SCARLET, Blood.HOT, Blood.CRIMSON } : new[] { G.C("ff3048"), G.C("ffd21f"), G.C("2a6bff") };
            for (int k = 0; k < 3; k++) i.ghost[k].SetColor("_Col", c[k] * 1.2f);
            for (int k = 0; k < 5; k++)
            {
                var l = i.lines[k];
                int n = k == 0 ? 1 : k < 3 ? 0 : 2;   // 머리 노랑 · 손 빨강 · 발 파랑
                l.from = anchor(k);
                l.m.SetColor("_C1", c[n]); l.m.SetColor("_C2", c[(n + 1) % 3]); l.m.SetFloat("_Seed", Random.value * 9f);
            }
            i.glow.from = i.from + Vector3.up * 0.7f;
            i.glow.m.SetColor("_C1", blood ? Blood.SCARLET : G.C("ff8a1f")); i.glow.m.SetColor("_C2", blood ? Blood.HOT : G.C("4fc8ff"));
            i.Collect();
        }

        /// 돌진이 끝남: 잔상 · 색 줄이 몸으로 따라붙고, 빛은 그 자리에서 사라짐
        public static void End()
        {
            if (!_i || !_i.enabled || _i.endT >= 0f) return;
            _i.endT = 0f; _i.stopAt = _i.root.position;
        }

        public static void Clear() { if (_i) _i.Hide(); }

        void Hide()
        {
            foreach (var l in lines) l.t.gameObject.SetActive(false);
            glow.t.gameObject.SetActive(false);
            enabled = false;
        }

        void Collect()
        {
            parts.Clear();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || !Ghosts.Shown(r.transform, root)) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                var ms = r.sharedMaterials;
                for (int s = 0; s < Mathf.Min(mf.sharedMesh.subMeshCount, ms.Length); s++)
                    if (ms[s] && ms[s].shader == Toon.ToonShader) parts.Add(new Part { mesh = mf.sharedMesh, sub = s, t = r.transform });
            }
        }

        void LateUpdate()
        {
            if (!root) { Hide(); return; }
            float dt = Time.deltaTime;
            age += dt;
            if (age > 0.4f) End();   // 도중에 끊겨도 남지 않게
            if (endT >= 0f)
            {
                endT += dt;
                if (endT > 0.34f) { Hide(); return; }
            }
            else gone = Mathf.Max(Vector3.Dot(root.position - from, dir), 0f);

            // ① 잔상: 지나온 길을 셋으로 나눈 자리에 있다가 따라붙음
            for (int k = 0; k < 3; k++)
            {
                float behind = gone * (k + 1) * 0.27f;
                if (endT >= 0f) behind *= 1f - G.EaseInQuad(Mathf.Clamp01(endT / (CATCH + CATCH_STEP * k)));
                if (behind < 0.1f) continue;
                var c = ghost[k].GetColor("_Col"); c.a = (0.6f - 0.06f * k) * Mathf.Clamp01((behind - 0.1f) / 0.3f);
                ghost[k].SetColor("_Col", c);
                var off = Matrix4x4.Translate(-dir * behind);
                var rp = new RenderParams(ghost[k]) { worldBounds = new Bounds(root.position, Vector3.one * 10f), shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false };
                foreach (var p in parts)
                    if (p.mesh && p.t) Graphics.RenderMesh(rp, p.mesh, p.sub, off * p.t.localToWorldMatrix);
            }
            // ② 색 줄
            float pull = endT < 0f ? 0f : G.EaseInQuad(Mathf.Clamp01(endT / LINE_OUT));
            for (int k = 0; k < 5; k++)
            {
                var l = lines[k];
                var b = anchor(k);
                var a = l.from + Vector3.up * (b.y - l.from.y) * 0.6f;
                Put(l, Vector3.Lerp(a, b, pull), b, (b - a).magnitude * pull, l.halfW, 1f, pull < 1f);
            }
            // ③ 빛
            float fade = endT < 0f ? 1f : 1f - Mathf.Clamp01((endT - GLOW_HOLD) / GLOW_OUT);
            var head = (endT < 0f ? root.position : stopAt) + Vector3.up * 0.7f;
            Put(glow, glow.from, head, 0f, glow.halfW * (0.6f + 0.4f * fade), fade * fade, fade > 0f);
        }

        static void Put(Line l, Vector3 a, Vector3 b, float off, float halfW, float alpha, bool on)
        {
            var d = b - a; float len = d.magnitude;
            on &= len > 0.12f;
            if (l.t.gameObject.activeSelf != on) l.t.gameObject.SetActive(on);
            if (!on) return;
            d /= len;
            var mid = (a + b) * 0.5f;
            var cam = Camera.main;
            var view = cam ? (cam.transform.position - mid).normalized : Vector3.up;
            float open = Mathf.Clamp01(Vector3.Dot(-d, view));   // 앞으로 달리면 꼬리가 카메라 쪽 → 몸을 덮지 않게 가늘고 옅게
            l.t.SetPositionAndRotation(mid, Quaternion.LookRotation(d, view));
            l.t.localScale = new Vector3(halfW * (1f - 0.35f * open), 1f, len * 0.5f);
            l.m.SetFloat("_Len", len); l.m.SetFloat("_Off", off); l.m.SetFloat("_A", alpha * (1f - 0.35f * open));
        }

        void OnDestroy()
        {
            foreach (var m in ghost) if (m) Destroy(m);
            foreach (var l in lines) if (l != null) Destroy(l.m);
            if (glow != null) Destroy(glow.m);
        }
    }
}
