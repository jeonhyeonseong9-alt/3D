using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 룬 공격(화염구 · 비검 · 낙뢰)의 발사 · 명중 · 귀환. 피해는 모두 Hit()로만 들어가서 평타 · 패링 발동을 다시 켜지 않음.
    /// 귀환탄: 민트색으로 바뀌어 돌아오고, 발밑 고리가 조여드는 순간 패링하면 뒤 연결만 열림(패링 보상 없음). 놓치면 피해 없이 사라짐.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class RuneShot : MonoBehaviour
    {
        public static readonly Vector2Int DMG_FIRE = new Vector2Int(15, 18), DMG_SWORD = new Vector2Int(13, 16), DMG_BOLT = new Vector2Int(30, 36);   // 화염구 = 무리(넓은 폭발 + 바닥 불), 낙뢰 = 하나를 세게(사용자 2026-12-28)
        public const float LINK_K = 0.7f, BACK_K = 0.6f, GOD_K = 1f;   // 이어진 공격 · 돌아오며 때림 · 닿지 않는 거신
        /// 주고받기(사용자 2026-12-28): 귀환 공격을 받아칠 때마다 뒤 룬이 이 위력으로 터지고, 공은 더 크고 세게 되날아감. 마지막 번째는 되날리지 않고 크게 터짐
        public const int RALLY = 2;   // 세 번은 너무 많음(사용자)
        public static float RallyK(int n) => n <= 1 ? 1.6f : 2f;
        const float STRONG = 1.02f;   // 이보다 세면 휘청(거대화 · 집중 · 재패링)
        const float GATHER = 0.13f;   // 패링 뒤 어깨 위에 떠 있는 시간(패링 연출과 겹치지 않게)
        const float RANGE = 13f, BLAST_R = 2.5f, BURN_R = 1.8f, BOLT_R = 1.3f, SPLASH = 0.5f;   // BOLT_R · SPLASH = 거대화한 낙뢰의 둘레(크기를 곱함) · 둘레 적이 받는 위력
        static readonly Color MINT = G.C("5ff0c4"), MINT_D = G.C("16a08c");

        static readonly List<RuneShot> all = new List<RuneShot>();
        static GameMain M => GameMain.I;

        List<Rune.Step> steps; int at; Rune.Step St => steps[at];
        bool fire, back, linked, lead;
        float coef, root, size, spd, t, left, spin; int rally;   // root = 되날리기 전의 위력 · rally = 지금까지 받아친 횟수
        const float RISE = 0.4f, FLY = Enemy.FLARE_LEAD, CATCH_T = 0.14f, BACK_SIZE = 1.9f, BACK_MAX = 3.4f;   // 귀환: 떠오름 → 신호 → 0.5초 뒤 도착. 도착 0.14초 전부터 받을 수 있음
        static int flip;
        float BackK => Mathf.Max(1f, Mathf.Min(BACK_SIZE, BACK_MAX / size));   // 거대화한 것은 이미 커서 덜 부풂(플레이어를 덮지 않게)
        float wait, wait0 = 1f, fly, side = 1f; bool cued; Vector3 p0, top;
        float hold, grow = 1f, sunk;   // 떠 있는 시간 · 칼로 빨려 드는 중
        Vector3 offset;
        Vector3 dir; Enemy target; Transform ring; Material ringMat;
        readonly HashSet<Enemy> hitSet = new HashSet<Enemy>();
        CartoonFx.Item trail;

        public static void ClearAll() { foreach (var s in all.ToArray()) if (s) Destroy(s.gameObject); all.Clear(); }

        /// 돌아오는 공격이 닿기까지 남은 시간(봇)
        public static float Arriving(Player p)
        {
            float best = 99f;
            foreach (var s in all) if (s && s.back && s.sunk <= 0f && s.St.link == Rune.ON_RE) best = Mathf.Min(best, Mathf.Max(s.wait + FLY - s.fly, 0f));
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

        /// 룬이 나가는 자리: 운반체(Carrier.cs)
        public static Vector3 Nest(Player p) => Carrier.I ? Carrier.I.transform.position : Carrier.Spot(p);

        /// steps[i]를 쏨. on = 앞 공격이 맞은 적(null이면 플레이어가 직접 쏨)
        public static void Launch(List<Rune.Step> steps, int i, Vector3 from, Enemy on, float power, bool gather = false)
        {
            var st = steps[i]; int n = Rune.Count(st), ep = Rune.epoch; bool chained = on != null;
            float k = power * Rune.Coef(st);
            var foes = Targets(chained ? from : M.player.transform.position, chained ? 7f : RANGE);   // 옆 운반체 자리가 아니라 플레이어에게 가까운 적부터
            if (chained && !on.dead) { foes.Remove(on); foes.Insert(0, on); }
            var fwd = M.player.Forward;
            for (int j = 0; j < n; j++)
            {
                int id = j;
                var e = foes.Count > 0 ? foes[id % foes.Count] : null;
                if (st.atk == Rune.BOLT)
                {
                    float w = (chained ? 0.13f : gather ? GATHER + 0.13f : 0.05f) + 0.09f * id;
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
                if (gather && n > 1) pos = from + Quaternion.AngleAxis(360f * id / n + 90f, fwd) * Vector3.Cross(Vector3.up, fwd) * 0.38f;   // 운반체 자리 둘레에 모여 뜸
                void Go() { if (Rune.epoch == ep) Make(steps, i, pos, d, e, k, id == 0, gather ? GATHER + 0.045f * id : 0f); }
                float wait = gather ? 0f : chained ? 0.13f + 0.05f * id : 0.03f * id;
                if (wait <= 0f) Go(); else Tw.Run(M, 0.01f, null, Go, wait);
            }
        }

        static void Make(List<Rune.Step> steps, int i, Vector3 pos, Vector3 d, Enemy e, float k, bool lead, float hold)
        {
            var s = new GameObject("rune").AddComponent<RuneShot>();
            s.steps = steps; s.at = i; s.coef = s.root = k; s.size = Rune.Size(steps[i]); s.fire = steps[i].atk == Rune.FIRE; s.dir = d; s.target = e; s.lead = lead;
            s.spd = s.fire ? 17f : 27f; s.left = RANGE;
            if (e && Far(e)) { s.spd = 46f; s.left = 90f; }
            s.transform.position = pos;
            s.hold = hold; s.offset = pos - M.player.transform.position; s.side = lead || ++flip % 2 == 0 ? 1f : -1f;
            s.Build(); all.Add(s);
            M.stats["rune_shot"]++;
            if (hold > 0f) { s.grow = hold; s.model.localScale = Vector3.zero; } else s.FireSound();
        }

        /// 받아친 공격을 칼로 쳐서 되날림(n = 받아친 횟수). 노리던 적이 없으면 가까운 적, 아무도 없으면 끝
        public static void Again(List<Rune.Step> steps, int i, Vector3 from, float root, int n, Enemy e)
        {
            if (e == null || e.dead) { var l = Targets(M.player.transform.position, RANGE); if (l.Count == 0) return; e = l[0]; }
            Make(steps, i, from, (Aim(e) - from).normalized, e, root, true, 0f);
            var s = all[all.Count - 1]; s.rally = n; s.coef = root * (1f + 0.2f * n); s.spd *= 1f + 0.25f * n;
            s.size = Mathf.Max(s.size, Mathf.Min(s.size * (1f + 0.3f * n), 3f)); s.model.localScale = Vector3.one * s.size;
        }

        void FireSound()
        {
            var s = this;
            if (lead || !s.fire) Sfx.Play(s.fire ? "rune_fire" : "shing", s.fire ? Random.Range(0.95f, 1.05f) / Mathf.Sqrt(s.size) : 1.25f / Mathf.Sqrt(s.size), s.fire ? -2f : -4f);
        }

        // ───────── 날아가기

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || M == null) return;
            if (M.state != "play" && M.state != "cleared") { Destroy(gameObject); return; }
            var a = transform.position;
            if (sunk > 0f) { Sink(dt); return; }
            if (hold > 0f)   // 어깨 위에 떠서 부풀었다가 적을 겨누고 튀어 나감
            {
                hold -= dt; float g = Mathf.Clamp01(1f - hold / grow);
                transform.position = M.player.transform.position + offset;
                if (target != null && !target.dead) dir = Vector3.Slerp(dir, (Aim(target) - a).normalized, g).normalized;
                Look(dt); model.localScale = Vector3.one * size * G.EaseOutBack(g);
                if (hold <= 0f) { FireSound(); CartoonFx.Halo(a, 0.9f * size, 0.2f, Fx.C_WHITE, fire ? F1 : S1, fire ? F2 : S2, 0); }
                return;
            }
            t += dt;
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
                if (Hit(e, DMG_SWORD, coef, Rune.LIST[Rune.SWORD].color, dir)) { Pierce(e, size * Weak(coef)); Feel(Aim(e), coef); Link(e, Aim(e)); }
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
            if (!St.back || rally > 0 && Targets(M.player.transform.position, RANGE).Count == 0) { Destroy(gameObject); return; }
            back = true; t = 0f; hitSet.Clear();
            cued = St.link == Rune.ON_RE; wait = wait0 = cued ? rally > 0 ? RISE * 0.7f : RISE : 0.12f; fly = 0f;
            p0 = transform.position; top = target && Far(target) ? p0 : new Vector3(p0.x, Mathf.Max(p0.y + 0.9f, 2.3f), p0.z);
            Recolor();
            if (lead && St.link == Rune.ON_RE)
            {
                ringMat = Toon.Unshaded(G.A(MINT, 0f));
                ring = Toon.AddMat(null, Toon.Torus(0.86f, 1f, 48, 6), ringMat, Vector3.zero, false).transform;
            }
        }

        void Return(Vector3 a, float dt)
        {
            var p = M.player;
            float left = wait + FLY - fly;   // 닿기까지 남은 시간
            if (ring)
            {
                float q = Mathf.Clamp01(1f - left / FLY);
                ring.position = p.transform.position + Vector3.up * 0.09f;
                ring.localScale = new Vector3(1f, 0.4f, 1f) * Mathf.Lerp(3.2f, 0.8f, q);
                ringMat.SetColor("_BaseColor", G.A(MINT, wait <= 0f ? 0.6f : 0f));
            }
            Vector3 b;
            if (wait > 0f)   // 적의 머리 위로 떠올라 민트색으로 부풂
            {
                wait -= dt; float g = Mathf.Clamp01(1f - wait / wait0);
                b = Vector3.Lerp(p0, top, 1f - (1f - g) * (1f - g)); model.localScale = Vector3.one * size * Mathf.Lerp(1f, BackK, g);
                dir = Vector3.Slerp(dir, (p.Chest - b).normalized, g).normalized;
                if (wait <= 0f && cued && lead) { CartoonFx.Cue(b, MINT, Far(target) ? 2.3f : 0.75f, true); Sfx.Play("glint", 1.28f, -1f); }   // 적의 공격과 같은 0.5초 전 신호. 적의 신호보다 한 단계 약하게(사용자 2026-12-28)
            }
            else   // 옆으로 휘어 들어와 플레이어 몸에 가리지 않음
            {
                fly += dt; float u = Mathf.Clamp01(fly / FLY);
                var r = M.cam.transform.right; var end = p.Chest + r * side * 0.55f + Vector3.up * 0.15f; var mid = Vector3.Lerp(top, end, 0.55f) + r * side * 2.3f + Vector3.up * 0.9f;
                b = Vector3.Lerp(Vector3.Lerp(top, mid, u), Vector3.Lerp(mid, end, u), u);
                if ((b - a).sqrMagnitude > 1e-5f) dir = (b - a).normalized;
                if (cued && left < CATCH_T && (p.ParryActive || p.ChargedActive)) { Caught(p); return; }
                if (left <= (cued ? -0.06f : 0f)) { Fx.Burst(a, MINT, 8, 4f, 0.05f, 0.3f); Destroy(gameObject); return; }
            }
            transform.position = b; Look(dt);
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead || hitSet.Contains(e) || !Pass(e, a, b)) continue;
                hitSet.Add(e);
                if (!Hit(e, fire ? DMG_FIRE : DMG_SWORD, coef * BACK_K, MINT, dir)) continue;
                CartoonFx.Star(Aim(e), 1.2f, 0.26f, 8, Fx.C_WHITE, MINT, MINT_D, 1);
                if (wait > 0f) Feel(Aim(e), coef * BACK_K); else Sfx.Play("hit_enemy", 1.15f, -5f);   // 날아오는 중에는 멈칫이 없음(패링 박자가 흔들리지 않게)
            }
        }

        /// 돌아오는 길은 머리 위라서 바닥에 비친 자리로 맞음을 봄
        bool Pass(Enemy e, Vector3 a, Vector3 b)
        {
            if (Far(e)) return e == target;
            var c = G.Flat(e.transform.position); a = G.Flat(a); b = G.Flat(b); var ab = b - a;
            float u = Mathf.Clamp01(Vector3.Dot(c - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
            return (c - (a + ab * u)).magnitude < 0.4f * size + e.radius;
        }

        /// 돌아온 공격을 다시 패링: 뒤 연결만 엶. 강화 평타 · 회전베기 · 유물 보상은 없음
        void Caught(Player p)
        {
            p.RuneCaught(); M.stats["rune_re"]++; Rune.firedAt = Time.unscaledTime;
            if (M.botOn) Debug.Log("PTC_RUNE re-parry");
            if (at + 1 < steps.Count) RuneCatch.Add(p, steps, at + 1, root, rally + 1, target, p.Chest + G.Flat(transform.position - p.Chest).normalized * 0.7f);
            sunk = 1f; if (ring) Destroy(ring.gameObject);
        }

        /// 받아친 공격이 작아지며 칼끝으로 빨려 듦
        void Sink(float dt)
        {
            sunk -= dt / (RuneCatch.GATHER * 0.55f);
            if (sunk <= 0f) { Destroy(gameObject); return; }
            var to = RuneCatch.Point(M.player) - transform.position;
            transform.position += to * (1f - sunk) * (1f - sunk);
            if (to.sqrMagnitude > 0.001f) dir = to.normalized;
            Look(dt); model.localScale = Vector3.one * size * Mathf.Lerp(0.2f, BackK, sunk);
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
                if (Hit(e, DMG_FIRE, coef, Rune.LIST[Rune.FIRE].color, e == direct ? dir : e.AimPoint - c) && (first == null || e == direct)) first = e;
            }
            BoomFx(c, (direct && Far(direct) ? size * 3.2f : size) * Weak(coef));
            if (!(direct && Far(direct))) RuneBurn.Drop(c, BURN_R * Mathf.Sqrt(size), coef);
            if (first) { Feel(Aim(first), coef); Link(first, Aim(first)); }
        }

        static void Strike(List<Rune.Step> steps, int i, Enemy e, Vector3 pos, float k)
        {
            float sz = Rune.Size(steps[i]); bool far = e && !e.dead && Far(e); Enemy first = null;
            var g = far ? pos : G.Flat(pos);
            M.stats["rune_shot"]++;
            if (e && !e.dead && Hit(e, DMG_BOLT, k, Rune.LIST[Rune.BOLT].color, e.transform.position - M.player.transform.position)) first = e;   // 노린 하나만
            if (steps[i].big > 0 && !far) foreach (var x in M.enemies.ToArray())   // 거대화: 번개가 떨어진 둘레까지
                if (x != null && !x.dead && x != e && !Far(x) && G.Flat(x.transform.position - g).magnitude < BOLT_R * sz + x.radius && Hit(x, DMG_BOLT, k * SPLASH, Rune.LIST[Rune.BOLT].color, x.transform.position - g) && first == null) first = x;
            BoltFx(far ? pos : g + Vector3.up * 0.1f, sz * (far ? 3f : 1f) * Weak(k), far);
            if (first) Feel(Aim(first), k);
            if (first && steps[i].link == Rune.ON_HIT && i + 1 < steps.Count) Launch(steps, i + 1, Aim(first), first, k * LINK_K);
        }

        /// 룬 피해가 들어가는 유일한 곳. 보스를 쓰러뜨리지는 못함(마무리는 직접). 실제로 깎였으면 true
        static bool Hit(Enemy e, Vector2Int dmg, float k, Color c, Vector3 push)
        {
            int h = e.hp, d = Mathf.Max(1, Mathf.RoundToInt(G.Roll(dmg) * k * (Far(e) ? GOD_K : 1f)));
            var at = Aim(e); bool strong = k > STRONG;
            e.RuneHurt(d, G.Flat(push).normalized * (strong ? 7f : Mathf.Lerp(1f, 4f, Mathf.InverseLerp(0.1f, 1f, k))), strong);
            int real = h - Mathf.Max(e.hp, 0);
            if (real <= 0) return false;
            M.stats["rune_hit"]++; M.stats["rune_dmg"] += real;
            M.hud.PopText(at + Vector3.up * (0.7f + Random.value * 0.6f) + Random.insideUnitSphere * 0.35f, d.ToString(), Color.Lerp(c, Color.white, 0.25f), strong ? 1f : d >= 14 ? 0.75f : 0.55f);
            return true;
        }

        /// 맞은 손맛: 멈칫 · 흔들림 · 줌 · 맞는 소리. 한 번 터질 때 한 번이고, 0.3초 안에 이어지는 것들은 짧게(번개 9번에 게임이 늘어지지 않게)
        static float feelAt = -9f;
        static void Feel(Vector3 at, float k)
        {
            bool strong = k > STRONG, chain = Time.realtimeSinceStartup - feelAt < 0.3f; float w = Mathf.InverseLerp(0.1f, 1f, k);
            if (!chain || strong) feelAt = Time.realtimeSinceStartup;
            Sfx.Play("hit_enemy", Random.Range(0.9f, 1.1f) * (strong ? 0.72f : Mathf.Lerp(1.25f, 0.95f, w)), Mathf.Lerp(-7f, 0f, w));
            if (M.boss != null && M.boss.InBarrage) return;
            if (strong) { Sfx.Play("smash", 1.2f, -5f); M.HitFeel(0.5f, 0.13f); Fx.ImpactLines(at, new Color(1f, 0.97f, 0.88f, 0.9f), 2f); }
            else M.HitFeel(Mathf.Lerp(0.05f, 0.32f, w) * (chain ? 0.5f : 1f), Mathf.Lerp(0f, 0.09f, w) * (chain ? 0.35f : 1f));
        }

        void OnDestroy() { all.Remove(this); if (trail != null) CartoonFx.Drop(trail); if (ring) Destroy(ring.gameObject); if (ringMat) Destroy(ringMat); }
    }
}
