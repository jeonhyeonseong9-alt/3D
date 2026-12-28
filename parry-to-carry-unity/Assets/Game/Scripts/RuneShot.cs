using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 룬 공격(화염구 · 비검 · 낙뢰)의 발사 · 명중 · 귀환. 피해는 모두 Hit()로만 들어가서 평타 · 패링 발동을 다시 켜지 않음.
    /// 귀환탄: 민트색으로 바뀌어 돌아오고, 발밑 고리가 조여드는 순간 패링하면 뒤 연결만 열림(패링 보상 없음). 놓치면 피해 없이 사라짐.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class RuneShot : MonoBehaviour
    {
        public static readonly Vector2Int DMG_FIRE = new Vector2Int(15, 18), DMG_SWORD = new Vector2Int(13, 16), DMG_BOLT = new Vector2Int(17, 21);
        public const float LINK_K = 0.7f, RE_K = 1.6f, BACK_K = 0.6f, GOD_K = 1f;   // 이어진 공격 · 재패링 · 돌아오며 때림 · 닿지 않는 거신
        const float RANGE = 13f, BLAST_R = 1.5f, BOLT_R = 1.2f, CATCH_R = 2.3f, CUE_T = 0.45f;
        static readonly Color MINT = G.C("5ff0c4"), MINT_D = G.C("16a08c");

        static readonly List<RuneShot> all = new List<RuneShot>();
        static GameMain M => GameMain.I;

        List<Rune.Step> steps; int at; Rune.Step St => steps[at];
        bool fire, back, linked, lead;
        float coef, size, spd, t, left, spin;
        Vector3 dir; Enemy target; Transform ring; Material ringMat;
        readonly HashSet<Enemy> hitSet = new HashSet<Enemy>();
        CartoonFx.Item trail;

        public static void ClearAll() { foreach (var s in all.ToArray()) if (s) Destroy(s.gameObject); all.Clear(); }

        /// 돌아오는 공격이 닿기까지 남은 시간(봇)
        public static float Arriving(Player p)
        {
            float best = 99f;
            foreach (var s in all) if (s && s.back && s.St.link == Rune.ON_RE) best = Mathf.Min(best, Mathf.Max(Vector3.Distance(s.transform.position, p.Chest) - 0.6f, 0f) / s.spd);
            return best;
        }

        // ───────── 쏘기

        static Vector3 Aim(Enemy e) => e is BigFoe b && b.OutOfReach ? b.MarkPos : e.AimPoint;
        static bool Far(Enemy e) => e is BigFoe b && b.OutOfReach;

        /// from 둘레에서 노릴 적들(가까운 순). 벽 너머와 멀리 있는 적은 안 깨움
        static List<Enemy> Targets(Vector3 from, float r)
        {
            var l = new List<Enemy>();
            foreach (var e in M.enemies)
                if (e != null && !e.dead && (Far(e) || G.Flat(e.transform.position - from).magnitude < r + e.radius && M.HasLos(G.Flat(from), G.Flat(e.transform.position)))) l.Add(e);
            l.Sort((a, b) => G.Flat(a.transform.position - from).sqrMagnitude.CompareTo(G.Flat(b.transform.position - from).sqrMagnitude));
            return l;
        }

        /// steps[i]를 쏨. on = 앞 공격이 맞은 적(null이면 플레이어가 직접 쏨)
        public static void Launch(List<Rune.Step> steps, int i, Vector3 from, Enemy on, float power)
        {
            var st = steps[i]; int n = Rune.Count(st), ep = Rune.epoch; bool chained = on != null;
            float k = power * Rune.Coef(st);
            var foes = Targets(from, chained ? 7f : RANGE);
            if (chained && !on.dead) { foes.Remove(on); foes.Insert(0, on); }
            var fwd = M.player.Forward;
            for (int j = 0; j < n; j++)
            {
                int id = j;
                var e = foes.Count > 0 ? foes[id % foes.Count] : null;
                if (st.atk == Rune.BOLT)
                {
                    float w = (chained ? 0.1f : 0.05f) + 0.09f * id;
                    var spot = e ? Aim(e) : G.Flat(from) + (chained ? Quaternion.Euler(0, 120f * id, 0) * Vector3.forward * 0.8f : fwd * (2.5f + 1.2f * id));
                    Tw.Run(M, 0.01f, null, () => { if (Rune.epoch == ep) Strike(steps, i, e, e && !e.dead ? Aim(e) : spot, k); }, w);
                    continue;
                }
                float side = n == 1 ? 0f : id - (n - 1) * 0.5f;
                Vector3 pos, d;
                if (chained)   // 이어진 공격: 맞은 자리 위쪽에서 나타나 내리꽂힘
                {
                    var o = Quaternion.Euler(0, 360f * id / n + 40f, 0) * Vector3.forward;
                    pos = from + o * 2.2f + Vector3.up * 2.6f; d = (from - pos).normalized;
                }
                else { d = Quaternion.Euler(0, side * 24f, 0) * fwd; pos = from + Vector3.Cross(Vector3.up, fwd) * side * 0.45f; if (n == 1) d = (d + Vector3.up * 0.12f).normalized; }
                void Go() { if (Rune.epoch == ep) Make(steps, i, pos, d, e, k, id == 0); }
                float wait = chained ? 0.1f + 0.05f * id : 0.03f * id;
                if (wait <= 0f) Go(); else Tw.Run(M, 0.01f, null, Go, wait);
            }
        }

        static void Make(List<Rune.Step> steps, int i, Vector3 pos, Vector3 d, Enemy e, float k, bool lead)
        {
            var s = new GameObject("rune").AddComponent<RuneShot>();
            s.steps = steps; s.at = i; s.coef = k; s.size = Rune.Size(steps[i]); s.fire = steps[i].atk == Rune.FIRE; s.dir = d; s.target = e; s.lead = lead;
            s.spd = s.fire ? 17f : 27f; s.left = RANGE;
            if (e && Far(e)) { s.spd = 46f; s.left = 90f; }
            s.transform.position = pos;
            s.Build(); all.Add(s);
            M.stats["rune_shot"]++;
            if (lead || !s.fire) Sfx.Play(s.fire ? "rune_fire" : "shing", s.fire ? Random.Range(0.95f, 1.05f) / Mathf.Sqrt(s.size) : 1.25f / Mathf.Sqrt(s.size), s.fire ? -5f : -8f);
        }

        // ───────── 날아가기

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || M == null) return;
            if (M.state != "play" && M.state != "cleared") { Destroy(gameObject); return; }
            t += dt;
            var a = transform.position;
            if (back) { Return(a, dt); return; }
            if (target != null && target.dead) target = null;
            if (target != null && (fire || !hitSet.Contains(target)))
            {
                var to = Aim(target) - a;
                dir = Vector3.Slerp(dir, to.normalized, G.Damp(3f + 26f * Mathf.Min(t, 0.5f), dt)).normalized;   // 처음엔 퍼졌다가 점점 세게 휘어 들어감
                if (t > 1.2f) dir = to.normalized;
            }
            float go = spd * dt; var b = a + dir * go;
            left -= go;
            if (Physics.Linecast(a, b, out var wall, GameMain.WALL_MASK, QueryTriggerInteraction.Ignore) && !(target && Far(target)) || b.y < 0.05f)
            {
                var stop = b.y < 0.05f ? new Vector3(b.x, 0.1f, b.z) : wall.point - dir * 0.2f;
                transform.position = stop;
                if (fire) Boom(stop, null); else Fx.Burst(stop, Rune.LIST[Rune.SWORD].color, 6, 4f, 0.05f, 0.3f);
                Turn(); return;
            }
            transform.position = b; Look(dt);
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead || hitSet.Contains(e) || !Touch(e, a, b)) continue;
                if (fire) { Boom(b, e); Turn(); return; }
                hitSet.Add(e);
                if (Hit(e, DMG_SWORD, coef, Rune.LIST[Rune.SWORD].color)) { Pierce(e); Link(e, Aim(e)); }
                left = Mathf.Min(left, 4.5f);   // 꿰뚫고 조금 더
            }
            if (left <= 0f) { if (fire && !St.back) Boom(b, null); Turn(); }
        }

        bool Touch(Enemy e, Vector3 a, Vector3 b)
        {
            var c = Aim(e); float r = (fire ? 0.35f : 0.55f) * size + (Far(e) ? 4f : e.radius);
            if (!Far(e) && c.y > a.y) c.y = Mathf.Min(c.y, Mathf.Max(a.y, e.transform.position.y + 0.3f));   // 키 큰 적은 몸 어디든
            var ab = b - a; float u = Mathf.Clamp01(Vector3.Dot(c - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
            return (c - (a + ab * u)).magnitude < r;
        }

        /// 나가는 길이 끝남: 귀환이면 돌아서고, 아니면 사라짐
        void Turn()
        {
            if (!St.back) { Destroy(gameObject); return; }
            back = true; t = 0f; hitSet.Clear();
            spd = Mathf.Max(15f, Vector3.Distance(transform.position, M.player.Chest) / 0.85f);
            Recolor();
            if (lead && St.link == Rune.ON_RE)
            {
                ringMat = Toon.Unshaded(G.A(MINT, 0f));
                ring = Toon.AddMat(null, Toon.Torus(0.93f, 1f, 48, 6), ringMat, Vector3.zero, false).transform;
            }
        }

        void Return(Vector3 a, float dt)
        {
            var p = M.player; var to = p.Chest - a; float d = to.magnitude, eta = Mathf.Max(d - 0.6f, 0f) / spd;
            if (St.link == Rune.ON_RE)
            {
                if (ring)
                {
                    float k = Mathf.Clamp01(1f - eta / CUE_T);
                    ring.position = p.transform.position + Vector3.up * 0.09f;
                    ring.localScale = new Vector3(1f, 0.4f, 1f) * Mathf.Lerp(3f, 0.9f, k);
                    ringMat.SetColor("_BaseColor", G.A(MINT, eta < CUE_T ? 0.95f : 0f));
                }
                if (d < CATCH_R && (p.ParryActive || p.ChargedActive)) { Caught(p); return; }
            }
            if (d < 0.6f || t > 3f) { Fx.Burst(a, MINT, 5, 3f, 0.05f, 0.25f); Destroy(gameObject); return; }
            dir = to / d;
            var b = a + dir * Mathf.Min(spd * dt, d);
            transform.position = b; Look(dt);
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead || hitSet.Contains(e) || !Touch(e, a, b)) continue;
                hitSet.Add(e);
                if (Hit(e, fire ? DMG_FIRE : DMG_SWORD, coef * BACK_K, MINT)) CartoonFx.Star(Aim(e), 0.9f, 0.24f, 7, Fx.C_WHITE, MINT, MINT_D, 1);
            }
        }

        /// 돌아온 공격을 다시 패링: 뒤 연결만 엶. 강화 평타 · 회전베기 · 유물 보상은 없음
        void Caught(Player p)
        {
            p.RuneCaught(); M.stats["rune_re"]++; Rune.firedAt = Time.unscaledTime;
            var at0 = p.Chest + G.Flat(transform.position - p.Chest).normalized * 0.7f;
            Sfx.Play("clash", 1.35f, -5f); Sfx.Play("glint", 1.5f, -9f);
            CartoonFx.Star(at0, 1.5f, 0.3f, 9, Fx.C_WHITE, MINT, MINT_D, 1); CartoonFx.Halo(at0, 1.9f, 0.36f, Fx.C_WHITE, MINT, MINT_D, 0, 0.03f);
            Fx.Ring(p.transform.position + Vector3.up * 0.1f, MINT, 2.6f, true);
            M.AddShake(0.3f); M.Hitstop(0.05f);
            if (M.botOn) Debug.Log("PTC_RUNE re-parry");
            if (at + 1 < steps.Count) Launch(steps, at + 1, at0, null, coef * RE_K);
            Destroy(gameObject);
        }

        /// 약한 공격(검격 룬)은 모습도 작게: 자주 터져서 적의 공격 신호를 가리지 않도록
        static float Weak(float k) => Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(0.08f, 0.45f, k));

        /// 「적중 시」: 이 공격에서 한 번만
        void Link(Enemy e, Vector3 pos) { if (linked || St.link != Rune.ON_HIT || at + 1 >= steps.Count) return; linked = true; Launch(steps, at + 1, pos, e, coef * LINK_K); }

        void Boom(Vector3 c, Enemy direct)
        {
            float r = BLAST_R * size; Enemy first = null;
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead || e != direct && (Far(e) || (e.AimPoint - c).magnitude > r + e.radius)) continue;
                if (Hit(e, DMG_FIRE, coef, Rune.LIST[Rune.FIRE].color) && (first == null || e == direct)) first = e;
            }
            BoomFx(c, (direct && Far(direct) ? size * 3.2f : size) * Weak(coef));
            if (first) Link(first, Aim(first));
        }

        static void Strike(List<Rune.Step> steps, int i, Enemy e, Vector3 pos, float k)
        {
            float sz = Rune.Size(steps[i]); bool far = e && !e.dead && Far(e); Enemy first = null;
            var g = far ? pos : G.Flat(pos);
            M.stats["rune_shot"]++;
            foreach (var x in M.enemies.ToArray())
            {
                if (x == null || x.dead || x != e && (Far(x) || G.Flat(x.transform.position - g).magnitude > BOLT_R * sz + x.radius)) continue;
                if (Hit(x, DMG_BOLT, k, Rune.LIST[Rune.BOLT].color) && (first == null || x == e)) first = x;
            }
            BoltFx(far ? pos : g + Vector3.up * 0.1f, sz * (far ? 3f : 1f) * Weak(k), far);
            if (first && steps[i].link == Rune.ON_HIT && i + 1 < steps.Count) Launch(steps, i + 1, Aim(first), first, k * LINK_K);
        }

        /// 룬 피해가 들어가는 유일한 곳. 적을 밀거나 공격을 끊지 않고, 보스를 쓰러뜨리지는 못함(마무리는 직접). 실제로 깎였으면 true
        static bool Hit(Enemy e, Vector2Int dmg, float k, Color c)
        {
            int h = e.hp, d = Mathf.Max(1, Mathf.RoundToInt(G.Roll(dmg) * k * (Far(e) ? GOD_K : 1f)));
            var at = Aim(e);
            Enemy.Quiet = true;
            try { if (e is BigFoe b) b.RuneHurt(d); else e.TakeDamage(d, Vector3.forward, false); }
            finally { Enemy.Quiet = false; }
            int real = h - Mathf.Max(e.hp, 0);
            if (real <= 0) return false;
            M.stats["rune_hit"]++; M.stats["rune_dmg"] += real;
            M.hud.PopText(at + Vector3.up * (0.7f + Random.value * 0.6f) + Random.insideUnitSphere * 0.35f, d.ToString(), Color.Lerp(c, Color.white, 0.25f), d >= 20 ? 0.75f : 0.55f);
            return true;
        }

        void OnDestroy() { all.Remove(this); if (trail != null) CartoonFx.Drop(trail); if (ring) Destroy(ring.gameObject); if (ringMat) Destroy(ringMat); }
    }
}
