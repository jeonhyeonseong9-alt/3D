using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 2스테이지 함정의 공통점: 플레이어가 같은 방에서 싸우는 동안에만 움직이고, 움직이기 전에 꼭 예고함. 적에게도 피해를 줌.
    /// 다른 공격과 박자가 겹치면(0.45초 안) 그 순간은 건너뛰고 조금 뒤에 다시 시도하고, 예고가 시작되면 새 공격 차례를 잠깐 미룸 → 신호가 겹쳐 헷갈리지 않게.
    public abstract class Trap : MonoBehaviour
    {
        public int room = -1; protected float t, cd; protected Telegraph sign; public bool armed;
        protected static GameMain M => GameMain.I;
        public const float LEAD = Enemy.FLARE_LEAD;

        /// 이 함정이 노리는 공격이 닿기까지 남은 시간(봇용). kind = "red"(패링) / "yellow"(비키기 · 회피)
        public virtual float HitIn => float.PositiveInfinity;
        public virtual string Kind => "red";
        /// 노란 함정: 이 자리가 위험한가
        public virtual bool Covers(Vector3 p) => false;

        protected bool Awake_ => M.state == "play" && M.prepDone && !Clock.Stopped && Near && Fighting;
        protected virtual bool Near => M.D.RoomAtPos(M.player.transform.position) == room;
        bool Fighting { get { foreach (var e in M.enemies) if (e && !e.dead && e.alerted && G.Flat(e.transform.position - transform.position).sqrMagnitude < 22f * 22f) return true; return false; } }

        protected void Cue(Vector3 at, bool red) { CartoonFx.Cue(at, red ? Enemy.RED : Enemy.YELLOW, 0.9f); Sfx.Play(red ? "glint" : "glint_y", 1f, -2f); if (M.botOn && (this is BoulderTrap || !red)) Bot.Saw(red ? "red" : "yellow", null, this); }

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f || M.level == null || Clock.Stopped) return;
            if (!armed) { if (!Awake_) { Idle(dt); return; } cd -= dt; Idle(dt); if (cd <= 0f) { if (CanStart() && !M.Clash(FirstHit)) { armed = true; t = 0f; M.HoldTokens(FirstHit + 0.15f); Begin(); } else cd = 0.25f; } return; }
            t += dt; Run(dt);
        }
        protected void End(float again) { armed = false; cd = again; if (sign) sign.Vanish(); sign = null; }
        protected virtual void Idle(float dt) { }
        protected virtual bool CanStart() => true;
        protected abstract float FirstHit { get; }   // 시작한 뒤 닿기까지(대략)
        protected virtual void Begin() { }
        protected abstract void Run(float dt);
        void OnDestroy() { if (sign) Destroy(sign.gameObject); if (M) M.traps.Remove(this); }

        protected static void HurtEnemies(Vector3 c, float r, int dmg, HashSet<Enemy> hit, Vector3 dir)
        {
            foreach (var e in M.enemies.ToArray())
            {
                if (!e || e.dead || (hit != null && hit.Contains(e)) || G.Flat(e.transform.position - c).magnitude > r + e.radius) continue;
                hit?.Add(e); e.TakeDamage(dmg, dir == Vector3.zero ? e.transform.position - c : dir, false); if (M.botOn) Debug.Log($"PTC_TRAP enemyhit {e.GetType().Name} dmg={dmg}");
            }
        }
    }

    /// 벽 화살: 벽의 고양이 얼굴 구멍에서 곧게 날아오는 빨간 화살. 플레이어가 그 앞을 지날 때만 쏨. 패링하면 가까운 적에게 날아감.
    public class DartTrap : Trap
    {
        const float W = 0.95f, V = 12f, LEN = 14f; Vector3 dir; bool cued; Transform eye; Material mat; Vector3 Muzzle => transform.position + Vector3.up * 1f + dir * 0.35f;
        public void Build(Vector3 at, Vector3 d, int r)
        {
            room = r; dir = d; transform.SetPositionAndRotation(at, Quaternion.LookRotation(d)); cd = Random.Range(1f, 2.5f); mat = Toon.Mat(Enemy.RED, false, 0.3f);
            TrapModels.Dart(transform); eye = Toon.AddMat(transform, Toon.Sphere(0.11f, 14), mat, new Vector3(0, 1f, 0.2f), false).transform;
        }
        protected override float FirstHit => W + Mathf.Max(G.Flat(M.player.transform.position - transform.position).magnitude - 2f, 0f) / V;
        public override float HitIn => armed ? FirstHit - t : base.HitIn;
        protected override bool CanStart() { var o = G.Flat(M.player.transform.position - transform.position); float a = Vector3.Dot(o, dir); return a > 2.2f && a < LEN && (o - dir * a).magnitude < 1.5f && M.HasLos(Muzzle, M.player.transform.position); }
        protected override void Begin() { cued = false; sign = Telegraph.Make(Telegraph.Kind.Laser, Enemy.RED); Sfx.Play("click", 0.8f, -2f); aim = Aim(); }
        Vector3 aim; Vector3 Aim() { var a = (M.player.Chest - Muzzle).normalized; return Vector3.Angle(a, dir) < 22f ? a : dir; }
        protected override void Run(float dt)
        {
            float k = t / W; if (t < W - 0.15f) aim = Aim(); if (sign) sign.Laser(Muzzle, aim, 30f, t > W - 0.15f ? 1f : 0.35f + 0.45f * k); mat.SetColor("_EmissionColor", Enemy.RED * (0.3f + 2.5f * k)); eye.localScale = Vector3.one * (1f + 0.4f * k);
            if (!cued && t >= W - LEAD) { cued = true; Cue(Muzzle + Vector3.up * 0.2f, true); }
            if (t < W) return;
            Arrow.Fire(Muzzle, aim, V, false, null); Sfx.Play("arrow", 0.9f); mat.SetColor("_EmissionColor", Enemy.RED * 0.3f); eye.localScale = Vector3.one; End(Random.Range(3.2f, 4.4f));
        }
    }

    /// 태양신 석상: 주기적으로 빨간 마법탄을 쏨. 패링하면 가까운 적에게 날아감.
    public class SunTrap : Trap
    {
        const float W = 1.2f, V = 9f, RANGE = 13f; bool cued; Transform orb; Vector3 aim; Vector3 Muzzle => transform.position + Vector3.up * 1.62f;
        public void Build(Vector3 at, Vector3 face, int r)
        {
            room = r; transform.SetPositionAndRotation(at, Quaternion.LookRotation(face)); cd = Random.Range(1.5f, 3.5f); TrapModels.Sun(transform);
            orb = new GameObject("orb").transform; orb.SetParent(transform, false); orb.localPosition = Vector3.up * 1.62f; Arrow.OrbMesh(orb, false); orb.localScale = Vector3.zero;
            var c = gameObject.AddComponent<CapsuleCollider>(); c.radius = 0.42f; c.height = 1f; c.center = Vector3.up * 0.5f; gameObject.layer = Level.BARS_LAYER;   // 사람은 막고 시야 · 화살은 지나감
        }
        protected override float FirstHit => W + Mathf.Max(Vector3.Distance(M.player.Chest, Muzzle) - 2f, 0f) / V;
        public override float HitIn => armed ? FirstHit - t : base.HitIn;
        protected override bool CanStart() { var o = G.Flat(M.player.transform.position - transform.position).magnitude; return o > 2f && o < RANGE && M.HasLos(transform.position, M.player.transform.position); }
        protected override void Begin() { cued = false; sign = Telegraph.Make(Telegraph.Kind.Laser, Enemy.RED); Sfx.Play("charge", 1.5f, -8f); aim = M.player.Chest - Muzzle; }
        protected override void Run(float dt)
        {
            float k = t / W; orb.localScale = Vector3.one * (0.2f + 0.9f * k); if (t < W - 0.15f) aim = M.player.Chest - Muzzle; if (sign) sign.Laser(Muzzle, aim, 30f, t > W - 0.15f ? 1f : 0.3f + 0.4f * k);
            if (!cued && t >= W - LEAD) { cued = true; Cue(Muzzle + Vector3.up * 0.4f, true); }
            if (t < W) return;
            orb.localScale = Vector3.zero; Arrow.Fire(Muzzle, aim, V, false, null, 2); Sfx.Play("arrow", 1.2f); End(Random.Range(3.8f, 5.2f));
        }
    }

    /// 가시 바닥: 노란 예고 뒤 가시가 솟음. 밖으로 비키거나 회피. 위에 선 적도 찔림.
    public class SpikeTrap : Trap
    {
        public const float HALF = 1.7f; const float W = 1.15f, UP = 0.55f; Transform spikes; bool cued, hit; readonly HashSet<Enemy> es = new HashSet<Enemy>();
        public void Build(Vector3 at, int r) { room = r; transform.position = at; cd = Random.Range(1f, 3f); spikes = TrapModels.Spikes(transform, HALF); spikes.localPosition = Vector3.down * 0.75f; }
        public override string Kind => "yellow";
        protected override float FirstHit => W;
        public override float HitIn => armed && t < W ? W - t : armed && t < W + UP ? 0f : base.HitIn;
        public override bool Covers(Vector3 p) { var o = p - transform.position; return Mathf.Abs(o.x) < HALF + 0.25f && Mathf.Abs(o.z) < HALF + 0.25f; }
        protected override bool CanStart() { if (G.Flat(M.player.transform.position - transform.position).magnitude < 6f) return true; foreach (var e in M.enemies) if (e && !e.dead && Covers(e.transform.position)) return true; return false; }
        protected override void Begin() { cued = hit = false; es.Clear(); sign = Telegraph.Make(Telegraph.Kind.Lane, Enemy.YELLOW); Sfx.Play("click", 0.6f, -3f); }
        protected override void Run(float dt)
        {
            if (t < W)
            {
                float k = t / W; if (sign) sign.Lane(transform.position + Vector3.back * HALF, Vector3.forward, HALF * 2f, HALF * 2f, k, 0.45f + 0.5f * k); spikes.localPosition = Vector3.up * (-0.75f + 0.16f * k + Mathf.Sin(t * 60f) * 0.02f * k);
                if (!cued && t >= W - LEAD) { cued = true; Cue(transform.position + Vector3.up * 0.7f, false); }
                return;
            }
            float q = t - W; if (sign) { sign.Vanish(); sign = null; Sfx.Play("slash", 1.5f, -3f); Sfx.Play("break", 1.4f, -10f); M.AddShake(0.12f); }
            spikes.localPosition = Vector3.up * (q < 0.06f ? Mathf.Lerp(-0.6f, 0f, q / 0.06f) : q < UP ? 0f : Mathf.Lerp(0f, -0.75f, (q - UP) / 0.3f));
            if (q < UP)
            {
                var p = M.player;
                if (!hit && Covers(p.transform.position) && Mathf.Abs(p.transform.position.x - transform.position.x) < HALF + 0.1f && Mathf.Abs(p.transform.position.z - transform.position.z) < HALF + 0.1f && p.Hurt(transform.position, 1)) { hit = true; if (M.botOn) Debug.Log("PTC_TRAP hurt spike"); }
                foreach (var e in M.enemies.ToArray()) if (e && !e.dead && !es.Contains(e) && Covers(e.transform.position)) { es.Add(e); e.TakeDamage(Random.Range(10, 15), e.transform.position - transform.position, false); if (M.botOn) Debug.Log($"PTC_TRAP enemyhit {e.GetType().Name} spike"); }
            }
            if (q > UP + 0.3f) End(Random.Range(2.6f, 3.8f));
        }
    }

    /// 구르는 바위: 복도 한쪽 끝에 있다가, 플레이어가 앞을 지나면 예고 뒤 반대쪽 끝까지 굴러감(다음에는 되돌아 굴러옴). 패링하면 방향이 바뀌고 더 빨라져 적을 깔아뭉갬.
    public class BoulderTrap : Trap
    {
        const float W = 1.0f, V0 = 7.5f, BACK = 14f, R0 = 0.95f, HIT = 1.35f, PAR = 2.8f; Vector3 a, b, dir; bool cued, rolling, mine, done; Transform ball; float ang, v; public Vector3 Lane => (b - a).normalized; readonly HashSet<Enemy> es = new HashSet<Enemy>();
        public void Build(Vector3 from, Vector3 to) { a = from; b = to; transform.position = from; cd = 1.2f; ball = TrapModels.Boulder(transform, R0); dir = (b - a).normalized; }
        protected override bool Near { get { var o = G.Flat(M.player.transform.position - a); var d = (b - a).normalized; float al = Vector3.Dot(o, d); return al > -3f && al < (b - a).magnitude + 3f && (o - d * al).magnitude < 3.2f; } }
        float Along => Vector3.Dot(G.Flat(M.player.transform.position - transform.position), dir);
        protected override float FirstHit => W + Mathf.Max(Along - HIT, 0f) / V0;
        public override float HitIn => !armed || done || mine || Along < 0f ? base.HitIn : (rolling ? 0f : W - t) + Mathf.Max(Along - HIT, 0f) / V0;
        protected override bool CanStart() { dir = G.Flat(b - transform.position).magnitude > G.Flat(a - transform.position).magnitude ? (b - a).normalized : (a - b).normalized; return Along > 2.4f; }
        protected override void Begin() { cued = rolling = mine = done = false; es.Clear(); v = V0; sign = Telegraph.Make(Telegraph.Kind.Lane, Enemy.RED); Sfx.Play("warn_spike", 0.6f, -5f); }
        protected override void Run(float dt)
        {
            var p = M.player; var end = Vector3.Dot(dir, b - a) > 0f ? b : a; float left = Vector3.Dot(G.Flat(end - transform.position), dir);
            if (!cued && HitIn <= LEAD) { cued = true; Cue(transform.position + Vector3.up * 2.1f, true); }
            if (!rolling)
            {
                float k = t / W; if (sign) sign.Lane(transform.position, dir, left, R0 * 2f, k, 0.4f + 0.5f * k); ball.localPosition = new Vector3(Mathf.Sin(t * 50f) * 0.03f * k, R0, 0);
                if (t < W) return;
                rolling = true; if (sign) sign.Vanish(); sign = null; Sfx.Play("dash", 0.5f, -2f);
            }
            float s = v * dt; transform.position += dir * s; ang += s / R0 * Mathf.Rad2Deg; ball.localPosition = Vector3.up * R0; ball.rotation = Quaternion.AngleAxis(ang, Vector3.Cross(Vector3.up, dir)); if (t % 0.09f < dt) CartoonFx.Smoke(transform.position + Vector3.up * 0.15f, 0.6f, G.C("f0dcb0"), G.C("c39a5c"));
            HurtEnemies(transform.position, R0, mine ? Random.Range(28, 37) : Random.Range(12, 17), es, dir);
            if (!done && !mine)
            {
                float pd = G.Flat(p.ParrySpot(transform.position) - transform.position).magnitude, d = G.Flat(p.transform.position - transform.position).magnitude;
                if (pd < PAR && Along > -0.5f && p.TryParry(transform.position + Vector3.up)) { mine = done = true; dir = -dir; v = BACK; es.Clear(); Fx.Burst(transform.position + Vector3.up, G.C("e8c890"), 18, 7f, 0.09f, 0.6f); if (M.botOn) Debug.Log("PTC_TRAP parried boulder"); }
                else if (d < HIT && p.Hurt(transform.position, 1)) { done = true; if (M.botOn) Debug.Log("PTC_TRAP hurt boulder"); }
            }
            left = Vector3.Dot(G.Flat((Vector3.Dot(dir, b - a) > 0f ? b : a) - transform.position), dir);
            if (left <= 0f) { Sfx.Play("smash", 0.9f, -4f); M.AddShake(0.25f); CartoonFx.Smoke(transform.position + Vector3.up * 0.4f, 1.3f, G.C("f0dcb0"), G.C("c39a5c")); End(Random.Range(2.4f, 3.4f)); }
        }
    }

    /// 함정의 겉모습
    public static class TrapModels
    {
        static readonly Color STONE = G.C("d2a566"), DARK = G.C("a87a42"), IVORY = G.C("f2e4c4"), TEAL = G.C("38a79b"), GOLD = G.C("f6bf3c"), INK = G.C("3a2a30");
        public static void Dart(Transform t)
        {
            Toon.Add(t, Toon.Box(new Vector3(0.95f, 1.0f, 0.2f)), TEAL, new Vector3(0, 1f, 0.04f)); Toon.Add(t, Toon.Box(new Vector3(0.78f, 0.82f, 0.2f)), STONE, new Vector3(0, 1f, 0.09f)); var f = Toon.Add(t, Toon.Sphere(1f, 24), GOLD, new Vector3(0, 1f, 0.16f)).transform; f.localScale = new Vector3(0.31f, 0.27f, 0.1f);
            foreach (float s in new[] { -1f, 1f }) { var e = Toon.Add(t, Toon.Cyl(0f, 0.1f, 0.2f, 4), GOLD, new Vector3(0.18f * s, 1.29f, 0.17f)).transform; e.localScale = new Vector3(1f, 1f, 0.5f); var y = Toon.Add(t, Toon.Sphere(1f, 12), INK, new Vector3(0.13f * s, 1.1f, 0.245f), false).transform; y.localScale = new Vector3(0.05f, 0.03f, 0.02f); }
            Toon.Add(t, Toon.Torus(0.11f, 0.17f), INK, new Vector3(0, 0.99f, 0.255f), false).transform.localRotation = Quaternion.Euler(90f, 0, 0);
        }
        public static void Sun(Transform t)
        {
            Toon.Add(t, Toon.Cyl(0.44f, 0.5f, 0.22f, 4), IVORY, new Vector3(0, 0.11f, 0)).transform.localRotation = Quaternion.Euler(0, 45f, 0); Toon.Add(t, Toon.Cyl(0.24f, 0.36f, 0.85f, 4), STONE, new Vector3(0, 0.6f, 0)).transform.localRotation = Quaternion.Euler(0, 45f, 0); Toon.Add(t, Toon.Cyl(0.3f, 0.22f, 0.14f, 4), TEAL, new Vector3(0, 1.08f, 0)).transform.localRotation = Quaternion.Euler(0, 45f, 0);
            Toon.Add(t, Toon.Torus(0.34f, 0.44f), GOLD, new Vector3(0, 1.62f, -0.04f), true, 0.25f).transform.localRotation = Quaternion.Euler(90f, 0, 0); for (int i = 0; i < 8; i++) { var q = Quaternion.Euler(0, 0, i * 45f); var r = Toon.Add(t, Toon.Cyl(0f, 0.07f, 0.2f, 5), i % 2 == 0 ? GOLD : IVORY, new Vector3(0, 1.62f, -0.04f) + q * new Vector3(0, 0.54f, 0)).transform; r.localRotation = q; }
        }
        public static Transform Spikes(Transform t, float half)
        {
            Toon.Add(t, Toon.Box(new Vector3(half * 2f, 0.05f, half * 2f)), DARK, new Vector3(0, 0.012f, 0), false); var g = new GameObject("spikes").transform; g.SetParent(t, false); int n = 5; float st = half * 2f / n;
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
            {
                var p = new Vector3(-half + st * (i + 0.5f), 0, -half + st * (j + 0.5f)); var h = Toon.Add(t, Toon.Cyl(0.15f, 0.15f, 0.02f, 12), INK, p + Vector3.up * 0.04f, false); h.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Toon.Add(g, Toon.Cyl(0f, 0.12f, 0.8f, 8), GOLD, p + Vector3.up * 0.36f);
            }
            foreach (float s in new[] { -1f, 1f }) { Toon.Add(t, Toon.Box(new Vector3(half * 2f + 0.2f, 0.07f, 0.14f)), TEAL, new Vector3(0, 0.02f, half * s), false); Toon.Add(t, Toon.Box(new Vector3(0.14f, 0.07f, half * 2f + 0.2f)), TEAL, new Vector3(half * s, 0.02f, 0), false); }
            return g;
        }
        public static Transform Boulder(Transform t, float r)
        {
            var g = new GameObject("ball").transform; g.SetParent(t, false); g.localPosition = Vector3.up * r; Toon.Add(g, Toon.Sphere(r, 14), STONE, Vector3.zero);
            foreach (var q in new[] { Quaternion.identity, Quaternion.Euler(90f, 0, 0), Quaternion.Euler(0, 0, 90f) }) Toon.Add(g, Toon.Torus(r - 0.05f, r + 0.05f, 40, 8), DARK, Vector3.zero, false).transform.localRotation = q;
            foreach (var d in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back }) { var e = Toon.Add(g, Toon.Sphere(1f, 14), TEAL, (d + new Vector3(0.45f, 0.45f, 0.45f)).normalized * r * 0.97f, false).transform; e.localScale = Vector3.one * 0.16f; }
            return g;
        }
    }
}
