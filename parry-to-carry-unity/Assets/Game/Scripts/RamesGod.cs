using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 거신 라메스의 몸을 움직이는 틀. 광장 북쪽 모래 속에 서고, 오른손의 대검은 「자리 · 방향」 여섯 값으로 자세를 잡음.
    /// 왼손은 때릴 수 있는 몸(RamesBoss의 위치)을 따라다니거나, 하늘로 치솟거나, 대검 자루를 함께 쥠. 무엇을 할지는 RamesBoss의 대본이 정함.
    public class RamesGod : MonoBehaviour
    {
        /// 대검의 자세. g = 쥔 손의 자리(광장 북쪽 끝 가운데가 원점, +z = 남쪽), psi = 좌우(0 = 남쪽, + = 서쪽), eps = 위아래, rho = 날의 기울기(90 · 270 = 가로로 눕힘, 180 = 날이 아래)
        public struct Hold
        {
            public Vector3 g; public float psi, eps, rho; public Hold(float x, float y, float z, float p, float e, float r) { g = new Vector3(x, y, z); psi = p; eps = e; rho = r; }
            public static Hold Lerp(Hold a, Hold b, float k) => new Hold { g = Vector3.LerpUnclamped(a.g, b.g, k), psi = Mathf.LerpUnclamped(a.psi, b.psi, k), eps = Mathf.LerpUnclamped(a.eps, b.eps, k), rho = Mathf.LerpUnclamped(a.rho, b.rho, k) };
        }
        public const float SCALE = 20f, HAND = 3.4f, LEN = 38f, BACK = 19f, SINK = -10.8f;
        public static readonly Hold IDLE = new Hold(-10.5f, 5.5f, -2.5f, 52f, 42f, 150f);

        public EnemyModels.TitanParts m; public EnemyModels.GodHand R, L; public Transform sword, tip, bladeRoot; public Vector3 edge;   // edge = 광장 북쪽 끝 가운데
        public Hold cur = IDLE, to = IDLE; public float rate = 5f; public bool driven;
        public float rise = -34f, riseTo = -34f, bow, bowTo, turn, turnTo, sideTo, wing = 0.12f, wingTo = 0.12f, blades, bladesTo, jolt, swordK = 1f, swordTo = 1f; float side, halo; public int given;
        // 왼손
        public enum Mode { Body, Free, Hilt } public Mode mode = Mode.Free; public Vector3 freeP; public Quaternion freeQ = Quaternion.identity; public float freeRate = 8f; public Transform follow; public bool limp; public float lift = 1.75f, shiver;
        readonly List<Transform>[] arms = { new List<Transform>(), new List<Transform>() }; readonly LineRenderer[] cords = new LineRenderer[2]; Transform root; BladeWake wake; bool falling; public bool Falling => falling;

        public static RamesGod Make(Vector3 edge, List<Material> glow)
        {
            var o = new GameObject("ramesGod").AddComponent<RamesGod>(); o.edge = edge; o.Build(glow); return o;
        }

        void Build(List<Material> glow)
        {
            root = Toon.Node(transform, "body", Vector3.zero).transform; root.localScale = Vector3.one * SCALE; m = EnemyModels.Titan(root); glow.AddRange(m.glow);
            R = EnemyModels.GodHand.Make(transform, -1f, glow); L = EnemyModels.GodHand.Make(transform, 1f, glow); foreach (var h in new[] { R, L }) h.t.localScale = Vector3.one * HAND;
            sword = EnemyModels.SunBlade(R.t, LEN, glow, out tip, out bladeRoot); sword.localPosition = EnemyModels.GodHand.HOLD; sword.localRotation = Quaternion.LookRotation(Vector3.left, Vector3.forward); sword.localScale = Vector3.one / HAND; R.Pose(EnemyModels.GodHand.GRIP);
            var light = Toon.Unshaded(G.A(G.C("ffdf8c"), 0.75f));
            for (int s = 0; s < 2; s++)
            {
                for (int i = 0; i < 7; i++) arms[s].Add(EnemyModels.ArmRing(transform, i));
                var l = cords[s] = Toon.Node(transform, "cord", Vector3.zero).AddComponent<LineRenderer>(); l.sharedMaterial = light; l.positionCount = 20; l.widthMultiplier = 0.85f; l.numCapVertices = 4; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            foreach (var r in GetComponentsInChildren<MeshRenderer>()) { var q = r.sharedMaterial; if (q.HasProperty("_Outline") && q.GetFloat("_Outline") > 0f) { q.SetFloat("_Outline", 0.052f); q.SetFloat("_Spec", q.GetFloat("_Spec") * 0.55f); } }   // 멀리 있어도 윤곽선이 또렷하게
            wake = BladeWake.Make(transform); freeP = edge + new Vector3(11f, -14f, 3f); freeQ = Quaternion.Euler(0, 180f, 0); L.t.position = freeP; Step(0.001f); gameObject.SetActive(false);
        }

        // ───────── 자리

        public Vector3 World(Vector3 g) => edge + new Vector3(g.x, g.y, -g.z);
        /// 대검을 쥔 자리에서 p를 바라보는 psi
        public float PsiTo(Vector3 p, Vector3 g) { var d = p - World(g); return Mathf.DeltaAngle(180f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); }
        public Vector3 Face => m.head.TransformPoint(new Vector3(0, 0, 0.35f));
        public Vector3 Heart => m.torso.TransformPoint(new Vector3(0, 0.38f, 0.3f));
        public Vector3 Sun => m.crownSun.position;
        public Vector3 HaloC => m.halo.position;
        /// 칼날 위에서 p에 가장 가까운 자리
        public Vector3 OnBlade(Vector3 p) { var a = bladeRoot.position; var d = tip.position - a; return a + d * Mathf.Clamp01(Vector3.Dot(p - a, d) / d.sqrMagnitude); }

        public void Aim(Hold h, float k = 5f) { driven = false; to = h; rate = k; }
        public void Drive(Hold h) { driven = true; cur = to = h; }
        public void Slash(float dur, Color c) => wake.Begin(this, dur, c);
        public void Free(Vector3 p, Quaternion q, Vector3 pose, float k = 8f) { mode = Mode.Free; freeP = p; freeQ = q; freeRate = k; L.Pose(pose); }
        public void Grab() { mode = Mode.Hilt; L.Pose(EnemyModels.GodHand.GRIP); }
        public void Down() { mode = Mode.Body; L.Pose(EnemyModels.GodHand.ARCH); }

        // ───────── 매 프레임(보스가 굳으면 함께 멈춤)

        public void Step(float dt)
        {
            float T = Time.time; if (!driven) cur = Hold.Lerp(cur, to, G.Damp(rate, dt));
            rise = Mathf.MoveTowards(rise, riseTo, dt * Mathf.Max(6f, Mathf.Abs(riseTo - rise) * 1.9f)); bow = Mathf.Lerp(bow, bowTo, G.Damp(6f, dt)); turn = Mathf.Lerp(turn, turnTo, G.Damp(5f, dt)); side = Mathf.Lerp(side, sideTo, G.Damp(1.6f, dt)); jolt = Mathf.MoveTowards(jolt, 0f, dt * 2.6f); wing = Mathf.Lerp(wing, wingTo, G.Damp(2f, dt)); blades = Mathf.MoveTowards(blades, bladesTo, dt * 1.1f); swordK = Mathf.MoveTowards(swordK, swordTo, dt * (swordTo > swordK ? 1.4f : 7f)); halo += dt * 7f;
            float breath = Mathf.Sin(T * 1.1f); root.position = edge + new Vector3(side, SINK + rise + breath * 0.22f, BACK); root.rotation = Quaternion.Euler(0, 180f + turn, 0); m.torso.localRotation = Quaternion.Euler(bow - jolt * 16f + breath * 0.7f, turn * 0.25f, -turn * 0.1f);
            var p = GameMain.I && GameMain.I.player ? GameMain.I.player.Chest : edge; var look = Quaternion.LookRotation(p - m.head.position, Vector3.up); var lim = Quaternion.RotateTowards(m.head.parent.rotation, look, 34f); m.head.rotation = Quaternion.Slerp(m.head.rotation, lim * Quaternion.Euler(limp ? 26f : -jolt * 22f, 0, 0), G.Damp(3.4f, dt));
            m.halo.localRotation = Quaternion.Euler(0, 0, halo); for (int i = 0; i < 12; i++) m.blades[i].localScale = Vector3.one * (i < given ? 0f : 1.1f * G.EaseOutBack(Mathf.Clamp01(blades * 13f - i)));
            for (int i = 0; i < m.wings.Count; i++) { float s = i < 8 ? 1f : -1f; int j = i % 8; m.wings[i].localRotation = Quaternion.Euler(0, 0, -s * Mathf.Lerp(160f - j * 5f, 44f + j * 13f, wing) - s * Mathf.Sin(T * 0.9f + j * 0.3f) * 1.8f); m.wings[i].localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, wing); }
            // 오른손과 대검: 자루를 쥔 자리에서 거꾸로 손의 자리를 구함
            var qs = Quaternion.Euler(-cur.eps, 180f + cur.psi, 0) * Quaternion.Euler(0, 0, cur.rho); var qh = qs * Quaternion.Inverse(sword.localRotation); sword.localScale = Vector3.one / HAND * swordK; var g = World(cur.g) + Vector3.up * (rise * 0.9f + (driven ? 0f : breath * 0.18f));
            R.t.rotation = qh; R.t.position = g - qh * (EnemyModels.GodHand.HOLD * HAND); R.Step(dt);
            // 왼손
            Vector3 lp; Quaternion lq; float k;
            if (mode == Mode.Hilt) { var at = sword.TransformPoint(new Vector3(0, 0, -3.3f)); lq = Quaternion.LookRotation(qs * Vector3.up, qs * Vector3.right); lp = at - lq * (EnemyModels.GodHand.HOLD * HAND); k = 14f; }
            else if (mode == Mode.Free || !follow) { lp = freeP; lq = freeQ; k = freeRate; }
            else
            {
                var sh = Shoulder(1); var away = G.Flat(follow.position - sh).normalized; var f = Vector3.Slerp(away, G.Flat(p - follow.position).normalized, 0.3f); if (f.sqrMagnitude < 0.01f) f = away; var fy = Quaternion.LookRotation(G.Flat(f).normalized);
                if (limp) { lp = follow.position + Vector3.up * 0.95f; lq = fy * Quaternion.Euler(-6f, 0, 172f); k = 12f; } else { lp = follow.position + Vector3.up * (lift + Mathf.Sin(T * 2.1f) * 0.16f); lq = fy * Quaternion.Euler(10f + Mathf.Sin(T * 1.4f) * 3f, 0, Mathf.Sin(T * 1.7f) * 4f); k = 13f; }
            }
            L.t.position = Vector3.Lerp(L.t.position, lp, G.Damp(k, dt)) + (shiver > 0f ? Random.insideUnitSphere * shiver * 0.12f : Vector3.zero); L.t.rotation = Quaternion.Slerp(L.t.rotation, lq, G.Damp(k, dt)); L.Step(dt);
            Arm(0, R); Arm(1, L); wake.Step(dt); Clear();
        }

        // 카메라가 손이나 대검 속에 들어가면 그 부분만 성기게 비쳐 보임(거신을 등지고 싸울 때 화면이 덮이지 않게)
        MeshRenderer[][] parts; readonly float[] shown = { 1f, 1f }; MaterialPropertyBlock mpb;
        void Clear()
        {
            var M = GameMain.I; if (!M || !M.cam || !sword) return; if (parts == null) { parts = new[] { R.t.GetComponentsInChildren<MeshRenderer>(), L.t.GetComponentsInChildren<MeshRenderer>() }; mpb = new MaterialPropertyBlock(); }
            var c = M.cam.transform.position; var a = bladeRoot.position; var d = tip.position - a; float u = Vector3.Dot(c - a, d) / d.sqrMagnitude, blade = (c - (a + d * Mathf.Clamp01(u))).magnitude;
            Fade(0, Mathf.Min(Mathf.InverseLerp(1.3f, 2.4f, blade), Mathf.InverseLerp(5f, 8f, Wrist(R, c)))); Fade(1, Mathf.InverseLerp(4.4f, 7f, Wrist(L, c)));
        }
        static float Wrist(EnemyModels.GodHand h, Vector3 c) { var a = h.t.position; var d = h.t.rotation * Vector3.back * 6f; return (c - (a + d * Mathf.Clamp01(Vector3.Dot(c - a, d) / 36f))).magnitude; }
        void Fade(int i, float k)
        {
            k = Mathf.Lerp(0.1f, 1f, k); if (Mathf.Abs(k - shown[i]) < 0.02f && k < 1f || k == shown[i]) return; shown[i] = k; mpb.SetFloat("_Alpha", k); foreach (var r in parts[i]) if (r) r.SetPropertyBlock(k >= 1f ? null : mpb);
        }

        Vector3 Shoulder(int s) => m.torso.TransformPoint(new Vector3(s == 0 ? 0.62f : -0.62f, 0.55f, 0.06f));   // 몸이 남쪽을 보므로 모델의 +x가 서쪽(그의 오른쪽)

        /// 카메라와 플레이어 사이를 가리는 고리는 작아져 사라짐(1 = 그대로)
        static float Near(Vector3 at)
        {
            var M = GameMain.I; if (!M || !M.cam || !M.player) return 1f; var a = M.cam.transform.position; var d = M.player.Chest - a; float u = Mathf.Clamp(Vector3.Dot(at - a, d) / d.sqrMagnitude, -0.2f, 0.9f); return Mathf.SmoothStep(0f, 1f, ((at - (a + d * u)).magnitude - 2.4f) / 1.4f);
        }

        /// 어깨에서 손목까지 굽은 선 위에 고리를 띄움
        void Arm(int s, EnemyModels.GodHand h)
        {
            var a = Shoulder(s); var c = h.t.TransformPoint(new Vector3(0, 0, -1.75f)); var back = h.t.rotation * Vector3.back; float d = (c - a).magnitude; var b = Vector3.Lerp(a, c, 0.5f) + new Vector3(s == 0 ? -1f : 1f, -0.35f, 0f) * Mathf.Min(d * 0.22f, 5f) + back * Mathf.Min(d * 0.2f, 4f);
            Vector3 P(float u) => Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(b, c, u), u);
            bool near = false; var l = cords[s]; for (int i = 0; i < 20; i++) l.SetPosition(i, P(i / 19f)); int n = arms[s].Count;
            for (int i = 0; i < n; i++) { float u = (i + 0.75f) / (n + 0.5f); var t = arms[s][i]; t.position = P(u) + Vector3.up * Mathf.Sin(Time.time * 1.8f + i * 0.9f) * 0.12f; var dir = P(u + 0.03f) - P(u - 0.03f); if (dir.sqrMagnitude > 1e-5f) t.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0, 0, Time.time * (i % 2 == 0 ? 16f : -22f)); float hid = Near(t.position); t.localScale = Vector3.one * Mathf.Lerp(1.55f, 1.12f, u) * hid; if (hid < 0.9f) near = true; }
            l.enabled = !near;
        }

        // ───────── 쓰러짐: 황금 금이 가며 모래 속으로 가라앉음

        public void Fall()
        {
            if (falling) return; falling = true; var M = GameMain.I; mode = Mode.Free; freeP = L.t.position + Vector3.down * 9f; freeQ = L.t.rotation; freeRate = 1.2f; L.Pose(EnemyModels.GodHand.LIMP); R.Pose(EnemyModels.GodHand.LIMP); limp = true; bowTo = 24f; Aim(new Hold(-9f, 2f, 0f, 20f, 4f, 150f), 2.2f); bladesTo = 0f; wingTo = 0f; wake.End();
            foreach (var e in m.eyes) { e.SetColor("_BaseColor", G.C("5a6a90")); e.SetColor("_EmissionColor", Color.black); } Sfx.Play("roar", 0.45f); float last = 0f;
            Tw.Run(this, 4.2f, k =>
            {
                float t = k * 4.2f; if (t > 1.1f) riseTo = -40f; if (t - last > 0.16f) { last = t; var at = edge + new Vector3(Random.Range(-15f, 15f), 0.5f, Random.Range(3f, 14f)); CartoonFx.Smoke(at, Random.Range(2.5f, 4.5f), G.C("f6e4bb"), G.C("c9a266")); Fx.Burst(Heart + Random.insideUnitSphere * 8f, G.C("ffd45c"), 10, 9f, 0.3f, 1.2f); if (M) M.AddShake(0.35f); Sfx.Play("smash", Random.Range(0.45f, 0.65f), -7f); }
                Step(Time.deltaTime);
            }, () => { if (this) Destroy(gameObject); });
        }
    }

    /// 대검이 지나간 자리에 남는 넓은 궤적(칼날의 바깥 절반을 따라가는 띠). 만화 이펙트와 같은 단색 두 겹
    public class BladeWake : MonoBehaviour
    {
        const int N = 14; readonly Vector3[] a = new Vector3[N], b = new Vector3[N]; readonly float[] at = new float[N]; int n; Mesh me; MeshRenderer mr; Material mat; float left, life = 0.13f; RamesGod g; readonly Vector3[] v = new Vector3[N * 4]; readonly Color[] c = new Color[N * 4]; Color col;
        public static BladeWake Make(Transform p)
        {
            var w = new GameObject("wake").AddComponent<BladeWake>(); w.transform.SetParent(p, false); w.me = new Mesh(); w.me.MarkDynamic(); w.mr = w.gameObject.AddComponent<MeshRenderer>(); w.mat = Toon.Unshaded(Color.white); w.mr.sharedMaterial = w.mat; w.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; w.gameObject.AddComponent<MeshFilter>().sharedMesh = w.me; w.mr.enabled = false; return w;
        }
        public void Begin(RamesGod god, float dur, Color k) { g = god; left = dur; n = 0; col = k; mr.enabled = true; }
        public void End() { left = 0f; n = 0; mr.enabled = false; }
        public void Step(float dt)
        {
            if (!mr.enabled) return; left -= dt;
            if (left > 0f) { if (n == N) { for (int i = 1; i < N; i++) { a[i - 1] = a[i]; b[i - 1] = b[i]; at[i - 1] = at[i]; } n--; } var r = g.bladeRoot.position; var t = g.tip.position; a[n] = Vector3.Lerp(r, t, 0.12f); b[n] = t; at[n] = Time.time; n++; }
            int s = 0; while (s < n && Time.time - at[s] > life) s++; if (s > 0) { for (int i = s; i < n; i++) { a[i - s] = a[i]; b[i - s] = b[i]; at[i - s] = at[i]; } n -= s; }
            if (n < 2) { me.Clear(); if (left <= 0f) mr.enabled = false; return; }
            var tr = new int[(n - 1) * 12]; for (int i = 0; i < n; i++) { float k = i / (n - 1f); var mid = Vector3.Lerp(a[i], b[i], 0.55f); v[i * 4] = Vector3.Lerp(mid, a[i], k); v[i * 4 + 1] = v[i * 4 + 2] = Vector3.Lerp(mid, b[i], 0.35f + 0.5f * k); v[i * 4 + 3] = Vector3.Lerp(mid, b[i], 0.45f + 0.55f * k); }
            for (int i = 0; i < n - 1; i++) for (int j = 0; j < 2; j++) { int q = i * 4 + j * 2, w = (i * 2 + j) * 6; tr[w] = q; tr[w + 1] = q + 1; tr[w + 2] = q + 4; tr[w + 3] = q + 4; tr[w + 4] = q + 1; tr[w + 5] = q + 5; }
            me.Clear(); var vv = new Vector3[n * 4]; System.Array.Copy(v, vv, n * 4); me.vertices = vv; me.triangles = tr; me.RecalculateBounds(); mat.SetColor("_BaseColor", G.A(col, 0.34f));
        }
    }
}
