using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 거신 라메스의 몸을 움직이는 틀. 광장 북쪽 모래 속에 서고, 대검은 「자리 · 방향」 여섯 값으로 자세를 잡음.
    /// 사람 검사와 같은 순서로 움직임: 골반이 먼저 돌고 → 가슴 → 두 손 → 칼날이 늦게 따라옴. 두 손은 척추 둘레의 둥근 길을 지나고, 팔은 어깨 · 팔꿈치 · 손목이 이어진 길이 그대로의 팔.
    /// 손이 멀면 팔이 늘어나는 대신 몸이 앞으로 나감. 무엇을 할지는 RamesBoss의 대본이 정함.
    public class RamesGod : MonoBehaviour
    {
        /// 대검의 자세. g = 오른손의 자리(광장 북쪽 끝 가운데가 원점, +z = 남쪽), psi = 좌우(0 = 남쪽, + = 서쪽), eps = 위아래, rho = 날의 기울기(90 · 270 = 가로로 눕힘, 180 = 날이 아래)
        public struct Hold
        {
            public Vector3 g; public float psi, eps, rho; public Hold(float x, float y, float z, float p, float e, float r) { g = new Vector3(x, y, z); psi = p; eps = e; rho = r; }
            public static Hold Lerp(Hold a, Hold b, float k) => Arc(a, b, k, k, 0f);
            /// 척추 둘레의 호를 따라감. kg = 손이 간 정도, kp = 칼날이 돌아간 정도, up = 도중에 칼을 머리 위로 넘기는 정도(도)
            public static Hold Arc(Hold a, Hold b, float kg, float kp, float up)
            {
                float ra = Mathf.Sqrt(a.g.x * a.g.x + (a.g.z + BACK) * (a.g.z + BACK)), rb = Mathf.Sqrt(b.g.x * b.g.x + (b.g.z + BACK) * (b.g.z + BACK)), ta = Theta(a.g), tb = Theta(b.g), r = Mathf.LerpUnclamped(ra, rb, kg), t = Mathf.LerpUnclamped(ta, tb, kg), s = Mathf.Sin(Mathf.Clamp01(kp) * Mathf.PI) * up;
                return new Hold { g = new Vector3(Mathf.Sin(t) * r, Mathf.LerpUnclamped(a.g.y, b.g.y, kg) + s * 0.1f, Mathf.Cos(t) * r - BACK), psi = Mathf.LerpUnclamped(a.psi, b.psi, kp), eps = Mathf.LerpUnclamped(a.eps, b.eps, kp) + s, rho = Mathf.LerpUnclamped(a.rho, b.rho, Mathf.Clamp01(kp)) };
            }
        }
        static float Theta(Vector3 g) => Mathf.Atan2(g.x, g.z + BACK);   // 척추에서 본 손의 방향(+ = 동쪽)
        public const float SCALE = 20f, HAND = 4.4f, BACK = 19f, SINK = -10.8f, GRIP_R = 1.9f, GRIP_L = -3.6f;
        /// 평소 자세: 두 손으로 오른쪽 허리께에 쥐고 칼날을 비스듬히 세움
        public static readonly Hold IDLE = new Hold(-8.5f, 6f, -5f, 58f, 38f, 140f);

        public EnemyModels.TitanParts m; public EnemyModels.GodHand R, L; public Transform sword, blade, tip, bladeRoot; public Vector3 edge;   // edge = 광장 북쪽 끝 가운데
        public Hold cur = IDLE, to = IDLE; public float rate = 5f; public bool driven;
        public float rise = -44f, riseTo = -44f, bow, bowTo, turn, turnTo, hip, hipTo, stepTo, wing = 0.12f, wingTo = 0.12f, blades, bladesTo, jolt, swordK = 1f, swordTo = 1f; float step, roll, halo; public int given;
        // 왼손: 자루를 함께 쥐거나(Hilt) 따로 움직임(Free)
        public enum Mode { Free, Hilt } public Mode mode = Mode.Hilt; public Vector3 freeP; public Quaternion freeQ = Quaternion.identity; public float freeRate = 8f; float hiltK = 1f; public bool limp;
        readonly EnemyModels.GodArm[] arms = new EnemyModels.GodArm[2]; Transform root; BladeWake wake; Vector3 pull, pullWant; bool falling; public bool Falling => falling;

        public static RamesGod Make(Vector3 edge, List<Material> glow)
        {
            var o = new GameObject("ramesGod").AddComponent<RamesGod>(); o.edge = edge; o.Build(glow); return o;
        }

        void Build(List<Material> glow)
        {
            root = Toon.Node(transform, "body", Vector3.zero).transform; root.localScale = Vector3.one * SCALE; m = EnemyModels.Titan(root); glow.AddRange(m.glow);
            R = EnemyModels.GodHand.Make(transform, -1f, glow); L = EnemyModels.GodHand.Make(transform, 1f, glow); foreach (var h in new[] { R, L }) { h.t.localScale = Vector3.one * HAND; h.Pose(EnemyModels.GodHand.GRIP); }
            for (int s = 0; s < 2; s++) { arms[s] = EnemyModels.TitanArm(transform, s == 0 ? 1f : -1f, glow); arms[s].e = edge + new Vector3(s == 0 ? -20f : 20f, 2f, BACK - 8f); }
            sword = EnemyModels.SunBlade(transform, glow, out tip, out bladeRoot, out blade);
            foreach (var r in GetComponentsInChildren<MeshRenderer>()) { var q = r.sharedMaterial; if (q.HasProperty("_Outline") && q.GetFloat("_Outline") > 0f) { q.SetFloat("_Outline", 0.052f); q.SetFloat("_Spec", q.GetFloat("_Spec") * 0.55f); } }   // 멀리 있어도 윤곽선이 또렷하게
            wake = BladeWake.Make(transform); freeP = edge + new Vector3(11f, -14f, 3f); freeQ = Quaternion.Euler(0, 180f, 0); L.t.position = freeP; for (int i = 0; i < 6; i++) Step(0.02f); gameObject.SetActive(false);
        }

        // ───────── 자리

        public Vector3 World(Vector3 g) => edge + new Vector3(g.x, g.y, -g.z);
        /// 대검을 쥔 자리에서 p를 바라보는 psi
        public float PsiTo(Vector3 p, Vector3 g) { var d = p - World(g); return Mathf.DeltaAngle(180f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); }
        public Vector3 Face => m.head.TransformPoint(new Vector3(0, 0, 0.35f));
        public Vector3 Heart => m.torso.TransformPoint(new Vector3(0, 0.38f, 0.3f));
        public Vector3 Sun => m.crownSun.position;
        public Vector3 HaloC => m.halo.position;

        public void Aim(Hold h, float k = 5f) { driven = false; to = h; rate = k; }
        public void Drive(Hold h) { driven = true; cur = to = h; }
        public void Slash(float dur, Color c) => wake.Begin(this, dur, c);
        public void Free(Vector3 p, Quaternion q, Vector3 pose, float k = 8f) { mode = Mode.Free; freeP = p; freeQ = q; freeRate = k; L.Pose(pose); }
        public void Grab() { mode = Mode.Hilt; L.Pose(EnemyModels.GodHand.GRIP); }

        // ───────── 기절: 비틀거리다 앞으로 엎어져 턱이 바닥에 닿음 → 끝나기 직전에 두 손을 짚고 일어남

        const float FALL_0 = 0.42f, FALL_1 = 0.95f, RISE = 1.35f; float downT = -1f, downD, faint; Vector3 lie; bool hitGround;
        /// 바닥에 누워 있어 때릴 수 있는 동안
        public bool Lying => downT >= FALL_1 && downT < downD - RISE; public bool Down => downT >= 0f; public Vector3 HeadC => lie; public bool Landed; public float Faint => faint;
        /// at = 머리(가운데)가 닿을 바닥
        public void Collapse(Vector3 at, float dur) { lie = new Vector3(at.x, 0f, at.z); downT = 0f; downD = Mathf.Max(dur, FALL_1 + RISE + 0.4f); hitGround = Landed = false; mode = Mode.Free; L.Pose(EnemyModels.GodHand.LIMP); R.Pose(EnemyModels.GodHand.GRIP); freeP = L.t.position; freeQ = L.t.rotation; bowTo = turnTo = hipTo = stepTo = 0f; }
        public void Wake() { if (downT < 0f) return; downT = -1f; R.Pose(EnemyModels.GodHand.GRIP); if (mode == Mode.Free && !falling) Grab(); }
        void FaintStep(float dt)
        {
            if (downT < 0f) { faint = Mathf.MoveTowards(faint, 0f, dt * 1.3f); return; }
            downT += dt; if (downT >= downD) { faint = 0f; Wake(); return; }
            float u = Mathf.InverseLerp(FALL_0, FALL_1, downT); faint = downT < downD - RISE ? u * u : 1f - G.Smooth(Mathf.InverseLerp(downD - RISE, downD - 0.15f, downT));
            var c = lie; float s = Mathf.Sign(lie.x - edge.x + 0.01f);
            if (downT < FALL_0) { bowTo = -13f; Aim(new Hold(-13f, 7f, -5f, 96f, 6f, 110f), 4f); freeP = edge + new Vector3(13f, 6f, 8f); freeQ = Quaternion.Euler(50f, 170f, 0); freeRate = 5f; }
            else if (downT < downD - RISE)
            {
                bowTo = 0f; if (!hitGround && u >= 1f) hitGround = Landed = true; Aim(new Hold(c.x - edge.x - 15.5f, 2.2f, edge.z - c.z - 2f, 74f, -1f, 92f), 9f); R.Pose(EnemyModels.GodHand.LIMP); L.Pose(EnemyModels.GodHand.LIMP);
                freeP = new Vector3(c.x + 13.5f, 1.35f, c.z - 3.5f); freeQ = Quaternion.Euler(4f, 194f, -6f); freeRate = 9f;
            }
            else { freeP = new Vector3(c.x + 12f, 1.5f, Mathf.Max(c.z, edge.z - 6f)); freeQ = Quaternion.Euler(-8f, 186f, 0); L.Pose(EnemyModels.GodHand.ARCH); R.Pose(EnemyModels.GodHand.GRIP); Aim(new Hold(-12f, 6f, 0f, 70f, 14f, 120f), 3f); }
        }

        // ───────── 매 프레임(보스가 굳으면 함께 멈춤)

        public void Step(float dt)
        {
            float T = Time.time; FaintStep(dt); if (!driven) cur = Hold.Lerp(cur, to, G.Damp(rate, dt));
            rise = Mathf.MoveTowards(rise, riseTo, dt * Mathf.Max(6f, Mathf.Abs(riseTo - rise) * 1.9f)); jolt = Mathf.MoveTowards(jolt, 0f, dt * 2.6f); wing = Mathf.Lerp(wing, wingTo * (1f - faint), G.Damp(2f, dt)); blades = Mathf.MoveTowards(blades, bladesTo, dt * 1.1f); swordK = Mathf.MoveTowards(swordK, swordTo, dt * (swordTo > swordK ? 1.4f : 7f)); halo += dt * 7f;
            // 가슴은 늘 두 손을 따라 돌고, 골반은 대본이 준 만큼 앞서감
            float aim = Mathf.Clamp(-Theta(cur.g) * Mathf.Rad2Deg * 0.95f, -58f, 58f) * (1f - faint) + turnTo; turn = Mathf.Lerp(turn, aim, G.Damp(15f, dt)); hip = Mathf.Lerp(hip, hipTo, G.Damp(13f, dt)); bow = Mathf.Lerp(bow, bowTo, G.Damp(8f, dt)); step = Mathf.Lerp(step, stepTo, G.Damp(6f, dt)); roll = Mathf.Lerp(roll, -turn * 0.16f, G.Damp(7f, dt));
            float breath = Mathf.Sin(T * 1.1f), hy = turn * 0.45f + hip, wob = jolt * Mathf.Sin(T * 38f) * faint;
            var p = GameMain.I && GameMain.I.player ? GameMain.I.player.Chest : edge;
            // 서 있는 몸과 엎어진 몸을 섞음. 엎어지면 허리가 접히며 머리가 lie에 닿음
            float ly = Mathf.Atan2(lie.x - edge.x, 34f) * Mathf.Rad2Deg; var qr = Quaternion.Slerp(Quaternion.Euler(0, 180f + hy, 0), Quaternion.Euler(0, 180f - ly, 0), faint); var qt = Quaternion.Slerp(Quaternion.Euler(bow - jolt * 14f * (1f - faint) + breath * 0.7f, turn - hy, roll), Quaternion.Euler(81f + wob * 1.5f, 0, 5f), faint);
            var stand = edge + new Vector3(0, SINK + breath * 0.22f, BACK - step); var pivot = lie + Quaternion.Euler(0, 180f - ly, 0) * Vector3.back * 18.7f + Vector3.up * 2.6f; var lay = pivot + Vector3.down * 0.42f * SCALE;
            var at = Vector3.Lerp(stand, lay, faint) + Vector3.up * rise; root.rotation = qr; m.torso.localRotation = qt;
            // 대검
            var qs = Quaternion.Euler(-cur.eps, 180f + cur.psi, 0) * Quaternion.Euler(0, 0, cur.rho); sword.rotation = qs; sword.position = World(cur.g) + Vector3.up * (rise * 0.9f + (driven || Down ? 0f : breath * 0.25f)); blade.localScale = Vector3.one * swordK;
            hiltK = Mathf.MoveTowards(hiltK, mode == Mode.Hilt ? 1f : 0f, dt * 4.5f);
            GripAt(0, R, GRIP_R, out var rp, out var rq); GripAt(1, L, GRIP_L, out var lp, out var lq); if (mode == Mode.Free) { lp = freeP; lq = freeQ; }
            R.t.SetPositionAndRotation(rp, rq); float kl = mode == Mode.Hilt && hiltK >= 1f ? 1f : G.Damp(mode == Mode.Hilt ? 16f : freeRate, dt); L.t.position = Vector3.Lerp(L.t.position, lp, kl); L.t.rotation = Quaternion.Slerp(L.t.rotation, lq, kl); R.Step(dt); L.Step(dt);
            // 팔이 닿을 만큼 몸이 다가감
            pullWant *= 1f - G.Damp(3f, dt); for (int i = 0; i < 4; i++) { root.position = at + pullWant; for (int s = 0; s < 2; s++) { var d = WristOf(s) - Shoulder(s); float over = d.magnitude - (EnemyModels.ARM_1 + EnemyModels.ARM_2) * 0.985f; if (over > 0f) pullWant += G.Flat(d).normalized * over * 0.8f; } pullWant = Vector3.ClampMagnitude(pullWant, 18f); }
            pull = Vector3.Lerp(pull, pullWant, G.Damp(17f, dt)); root.position = at + pull;
            // 머리: 플레이어를 노려봄. 엎어지면 턱을 괴고 기울어짐
            var look = Quaternion.LookRotation(p - m.head.position, Vector3.up); var lim = Quaternion.RotateTowards(m.head.parent.rotation, look, 62f) * Quaternion.Euler(limp ? 24f : -jolt * 20f, 0, 0); var hq = Quaternion.Slerp(lim, Quaternion.Euler(9f + wob * 4f, 180f - ly * 0.5f, 13f), faint); m.head.rotation = Quaternion.Slerp(m.head.rotation, hq, G.Damp(Mathf.Lerp(3.6f, 14f, faint), dt));
            foreach (var l in m.lids) l.localScale = Vector3.Lerp(l.localScale, new Vector3(1f, faint > 0.5f ? 0.24f : 1f, 1f), G.Damp(12f, dt));
            m.halo.localRotation = Quaternion.Euler(0, 0, halo); m.halo.localScale = Vector3.one * Mathf.Max(1f - faint, 0.001f); for (int i = 0; i < 12; i++) m.blades[i].localScale = Vector3.one * (i < given ? 0f : 1.1f * G.EaseOutBack(Mathf.Clamp01(blades * 13f - i)));
            for (int i = 0; i < m.wings.Count; i++) { float s = i < 8 ? 1f : -1f; int j = i % 8; m.wings[i].localRotation = Quaternion.Euler(0, 0, -s * Mathf.Lerp(160f - j * 5f, 44f + j * 13f, wing) - s * Mathf.Sin(T * 0.9f + j * 0.3f) * 1.8f); m.wings[i].localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, wing) * Mathf.Max(1f - faint, 0.001f); }
            Arm(0, R, dt); Arm(1, L, dt); wake.Step(dt); Clear();
        }

        // ───────── 팔

        /// 자루 z 자리를 쥔 손. 손목은 팔꿈치 쪽으로 자연스럽게 돌아감(자루가 둥글어서 어느 쪽으로든 쥘 수 있음)
        void GripAt(int s, EnemyModels.GodHand h, float z, out Vector3 pos, out Quaternion q)
        {
            var ax = sword.forward; var P = sword.position + ax * z; var back = (arms[s].e - P).normalized; var perp = back - ax * Vector3.Dot(back, ax); if (perp.sqrMagnitude < 0.02f) perp = Vector3.forward - ax * ax.z; perp.Normalize();
            var f = -Vector3.RotateTowards(perp, back, 26f * Mathf.Deg2Rad, 0f); var x = s == 0 ? -ax : ax; x = (x - f * Vector3.Dot(x, f)).normalized; q = Quaternion.LookRotation(f, Vector3.Cross(f, x)); pos = P - q * (EnemyModels.GodHand.HOLD * HAND);
        }
        /// 두 팔(어깨 → 팔꿈치 → 손목 → 손가락)에서 바닥 기준으로 p와 가장 가까운 곳
        public Vector3 NearArm(Vector3 p)
        {
            var best = Vector3.zero; float bd = float.MaxValue; p = G.Flat(p);
            for (int s = 0; s < 2; s++)
            {
                var w = WristOf(s); var a = G.Flat(Shoulder(s));
                for (int i = 0; i < 3; i++) { var b = G.Flat(i == 0 ? arms[s].e : i == 1 ? w : w + (s == 0 ? R : L).t.forward * HAND * 1.1f); var d = b - a; var c = a + d * Mathf.Clamp01(Vector3.Dot(p - a, d) / Mathf.Max(d.sqrMagnitude, 0.01f)); float k = (p - c).sqrMagnitude; if (k < bd) { bd = k; best = c; } a = b; }
            }
            return best;
        }
        Vector3 WristOf(int s) { var h = s == 0 ? R : L; return h.t.position + h.t.rotation * new Vector3(0, 0, -0.6f * HAND); }
        /// 어깨 관절. 손을 들거나 뻗으면 어깨뼈가 조금 따라감
        Vector3 Shoulder(int s) { var a = m.torso.TransformPoint(new Vector3(s == 0 ? 0.6f : -0.6f, 0.545f, 0.01f)); var d = WristOf(s) - a; return a + d.normalized * Mathf.Min(d.magnitude * 0.07f, 1.9f); }

        void Arm(int s, EnemyModels.GodHand h, float dt)
        {
            var A = arms[s]; float o = s == 0 ? 1f : -1f; var c = WristOf(s); var a = Shoulder(s); var tr = m.torso.rotation; var d = c - a; float l = Mathf.Max(d.magnitude, 4f); var n = d / Mathf.Max(d.magnitude, 0.01f); float g = Mathf.Max(1f, l / ((EnemyModels.ARM_1 + EnemyModels.ARM_2) * 0.998f)), p = EnemyModels.ARM_1 * g, r = EnemyModels.ARM_2 * g;
            // 팔꿈치: 바깥 · 아래로. 손을 머리 위로 들면 바깥 · 앞으로
            var loc = Quaternion.Inverse(tr) * d; float cross = Mathf.InverseLerp(0f, 14f, -loc.x * o), up = Mathf.InverseLerp(9f, 18f, c.y - a.y) * (1f - cross); var pole = tr * Vector3.Lerp(Vector3.Lerp(new Vector3(o, -0.8f, -0.1f), new Vector3(o * 0.35f, -1f, 0.35f), cross), new Vector3(o, 0.05f, 0.45f), up);   // 몸을 가로지르는 팔은 팔꿈치를 가슴 아래로 떨굼(얼굴을 가리지 않게) if (faint > 0f) pole = Vector3.Lerp(pole, new Vector3(-o * 1f, 0.35f, 0f), faint);
            var side = pole - n * Vector3.Dot(pole, n); side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.up; float x = Mathf.Clamp((p * p + l * l - r * r) / (2f * l), -p, p); var e = a + n * x + side * Mathf.Sqrt(Mathf.Max(p * p - x * x, 0f)); if (e.y < 2f && faint > 0f) e.y = Mathf.Lerp(e.y, 2f, faint); A.e = e;
            var u = e - a; var f = c - e; A.upper.SetPositionAndRotation(a, Quaternion.LookRotation(u, -side)); A.upper.localScale = new Vector3(1f, 1f, u.magnitude / EnemyModels.ARM_1); A.fore.SetPositionAndRotation(e, Quaternion.LookRotation(f, Vector3.Slerp(side, h.t.up, 0.6f))); A.fore.localScale = new Vector3(1f, 1f, f.magnitude / EnemyModels.ARM_2);
            A.elbow.SetPositionAndRotation(e, Quaternion.LookRotation(Vector3.Slerp(u.normalized, f.normalized, 0.5f), -side)); A.wrist.SetPositionAndRotation(c, A.fore.rotation);
            // 손목이 너무 꺾이지 않게
            if (s == 1 && mode == Mode.Free) { var hf = h.t.forward; if (Vector3.Angle(hf, f) > 62f) { var want = Vector3.RotateTowards(f.normalized, hf, 62f * Mathf.Deg2Rad, 0f); h.t.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(hf, want), G.Damp(22f, dt)) * h.t.rotation; } }
            // 어깨 갑옷도 팔을 따라 들림
            var pad = m.pads[s]; var rest = new Vector3(0.45f * o, -0.88f, 0.12f).normalized; var now = Quaternion.Inverse(tr) * u.normalized; var q = Quaternion.FromToRotation(rest, now); q = Quaternion.RotateTowards(Quaternion.identity, Quaternion.Slerp(Quaternion.identity, q, 0.5f), 44f); pad.localRotation = Quaternion.Slerp(pad.localRotation, q, G.Damp(16f, dt));
        }

        // ───────── 카메라가 몸 · 팔 · 대검 속에 들어가면 그 부분만 성기게 비쳐 보임

        MeshRenderer[][] parts; readonly float[] shown = { 1f, 1f, 1f, 1f }; MaterialPropertyBlock mpb;
        static float Seg(Vector3 c, Vector3 a, Vector3 b) { var d = b - a; return (c - (a + d * Mathf.Clamp01(Vector3.Dot(c - a, d) / Mathf.Max(d.sqrMagnitude, 0.01f)))).magnitude; }
        void Clear()
        {
            var M = GameMain.I; if (!M || !M.cam || !sword) return;
            if (parts == null) { mpb = new MaterialPropertyBlock(); parts = new MeshRenderer[4][]; for (int s = 0; s < 2; s++) { var l = new List<MeshRenderer>(); foreach (var t in new[] { arms[s].upper, arms[s].fore, arms[s].elbow, arms[s].wrist, (s == 0 ? R : L).t }) l.AddRange(t.GetComponentsInChildren<MeshRenderer>()); parts[s] = l.ToArray(); } parts[2] = sword.GetComponentsInChildren<MeshRenderer>(); parts[3] = root.GetComponentsInChildren<MeshRenderer>(); }
            var c = M.cam.transform.position; for (int s = 0; s < 2; s++) { var A = arms[s]; float d = Mathf.Min(Seg(c, A.upper.position, A.e), Seg(c, A.e, WristOf(s)), ((s == 0 ? R : L).t.position - c).magnitude - 1.5f); Fade(s, Mathf.InverseLerp(3.8f, 6.4f, d)); }
            // 대검: 칼날 단면의 상자에서 잰 거리
            var q = sword.InverseTransformPoint(c); float z = Mathf.Clamp(q.z, 0f, EnemyModels.BLADE_L), b = EnemyModels.BladeEdge(z), dy = Mathf.Max(q.y - b, b - 8.8f - q.y, 0f), dx = Mathf.Max(Mathf.Abs(q.x) - 1.9f, 0f), dz = q.z - z; Fade(2, Mathf.InverseLerp(0.35f, 1.6f, Mathf.Sqrt(dx * dx + dy * dy + dz * dz)));
            Fade(3, Mathf.InverseLerp(7.5f, 11f, Seg(c, m.torso.position, m.head.position)));
        }
        void Fade(int i, float k)
        {
            k = Mathf.Lerp(0.1f, 1f, k); if (Mathf.Abs(k - shown[i]) < 0.02f && k < 1f || k == shown[i]) return; shown[i] = k; mpb.SetFloat("_Alpha", k); foreach (var r in parts[i]) if (r) r.SetPropertyBlock(k >= 1f ? null : mpb);
        }

        // ───────── 쓰러짐: 황금 금이 가며 모래 속으로 가라앉음

        public void Fall()
        {
            if (falling) return; falling = true; var M = GameMain.I; bool low = faint > 0.6f; if (low) { downD = 99f; downT = Mathf.Max(downT, FALL_1); } else { Collapse(edge + Vector3.back * 6f, 99f); } bladesTo = 0f; wingTo = 0f; wake.End();
            foreach (var e in m.eyes) { e.SetColor("_BaseColor", G.C("5a6a90")); e.SetColor("_EmissionColor", Color.black); } Sfx.Play("roar", 0.45f); float last = 0f; bool thud = low;
            Tw.Run(this, 4.4f, k =>
            {
                float t = k * 4.4f; if (t > 1.7f) riseTo = -34f; if (!thud && Landed) { thud = true; if (M) M.AddShake(1f); Sfx.Play("smash", 0.35f); }
                if (t - last > 0.16f) { last = t; var at = lie + new Vector3(Random.Range(-15f, 15f), 0.5f, Random.Range(-3f, 14f)); CartoonFx.Smoke(at, Random.Range(2.5f, 4.5f), G.C("f6e4bb"), G.C("c9a266")); Fx.Burst(m.head.position + Random.insideUnitSphere * 8f, G.C("ffd45c"), 10, 9f, 0.3f, 1.2f); if (M) M.AddShake(0.35f); Sfx.Play("smash", Random.Range(0.45f, 0.65f), -7f); }
                Step(Time.deltaTime);
            }, () => { if (this) Destroy(gameObject); });
        }
    }

    /// 대검이 지나간 자리에 남는 넓은 궤적(칼날의 바깥 절반을 따라가는 띠). 만화 이펙트와 같은 단색 두 겹
    public class BladeWake : MonoBehaviour
    {
        const int N = 14; readonly Vector3[] a = new Vector3[N], b = new Vector3[N]; readonly float[] at = new float[N]; int n; Mesh me; MeshRenderer mr; Material mat; float left, life = 0.16f; RamesGod g; readonly Vector3[] v = new Vector3[N * 4]; readonly Color[] c = new Color[N * 4]; Color col;
        public static BladeWake Make(Transform p)
        {
            var w = new GameObject("wake").AddComponent<BladeWake>(); w.transform.SetParent(p, false); w.me = new Mesh(); w.me.MarkDynamic(); w.mr = w.gameObject.AddComponent<MeshRenderer>(); w.mat = Toon.Unshaded(Color.white); w.mr.sharedMaterial = w.mat; w.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; w.gameObject.AddComponent<MeshFilter>().sharedMesh = w.me; w.mr.enabled = false; return w;
        }
        public void Begin(RamesGod god, float dur, Color k) { g = god; left = dur; n = 0; col = k; mr.enabled = true; }
        public void End() { left = 0f; n = 0; mr.enabled = false; }
        public void Step(float dt)
        {
            if (!mr.enabled) return; left -= dt;
            if (left > 0f) { if (n == N) { for (int i = 1; i < N; i++) { a[i - 1] = a[i]; b[i - 1] = b[i]; at[i - 1] = at[i]; } n--; } var r = g.bladeRoot.position; var t = g.tip.position; a[n] = Vector3.Lerp(r, t, 0.08f); b[n] = t; at[n] = Time.time; n++; }
            int s = 0; while (s < n && Time.time - at[s] > life) s++; if (s > 0) { for (int i = s; i < n; i++) { a[i - s] = a[i]; b[i - s] = b[i]; at[i - s] = at[i]; } n -= s; }
            if (n < 2) { me.Clear(); if (left <= 0f) mr.enabled = false; return; }
            var tr = new int[(n - 1) * 12]; for (int i = 0; i < n; i++) { float k = i / (n - 1f); var mid = Vector3.Lerp(a[i], b[i], 0.55f); v[i * 4] = Vector3.Lerp(mid, a[i], k); v[i * 4 + 1] = v[i * 4 + 2] = Vector3.Lerp(mid, b[i], 0.35f + 0.5f * k); v[i * 4 + 3] = Vector3.Lerp(mid, b[i], 0.45f + 0.55f * k); }
            for (int i = 0; i < n - 1; i++) for (int j = 0; j < 2; j++) { int q = i * 4 + j * 2, w = (i * 2 + j) * 6; tr[w] = q; tr[w + 1] = q + 1; tr[w + 2] = q + 4; tr[w + 3] = q + 4; tr[w + 4] = q + 1; tr[w + 5] = q + 5; }
            me.Clear(); var vv = new Vector3[n * 4]; System.Array.Copy(v, vv, n * 4); me.vertices = vv; me.triangles = tr; me.RecalculateBounds(); mat.SetColor("_BaseColor", G.A(col, 0.34f));
        }
    }
}
