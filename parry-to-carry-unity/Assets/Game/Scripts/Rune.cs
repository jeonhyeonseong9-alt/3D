using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 룬(시제품 11종, 사용자 2026-12-28: 「기본 검」에서만). 한 줄 6칸에 직접 늘어놓은 순서대로 작동함.
    /// 발동 → (변형) → 공격 → 연결 → (변형) → 공격. 변형은 바로 뒤의 공격에 붙고, 연결은 앞 공격이 이뤄졌을 때 뒤 공격을 엶.
    /// 직접 휘두른 평타 · 직접 누른 패링 한 번에 줄이 한 번만 시작됨. 룬이 낸 피해는 발동을 다시 켜지 않음(여기만 거쳐 들어옴).
    /// 발사와 모습은 RuneShot.cs, 편집창은 RuneEditor.cs, 화면 표시는 HudRune.cs.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class Rune
    {
        public enum Kind { Trigger, Mod, Attack, Link }
        public class Info { public Kind kind; public string name, desc; public Color color; }

        public const string SWING = "t_swing", PARRY = "t_parry", FOCUS = "t_focus";
        public const string MULTI = "m_multi", BIG = "m_big", BACK = "m_back";
        public const string FIRE = "a_fire", SWORD = "a_sword", BOLT = "a_bolt";
        public const string ON_HIT = "l_hit", ON_RE = "l_parry";
        public const int SLOTS = 6, MAX_SAME = 2;

        public static readonly string[] ORDER = { SWING, PARRY, FOCUS, MULTI, BIG, BACK, FIRE, SWORD, BOLT, ON_HIT, ON_RE };
        public static readonly string[] KIND_NAME = { "발동", "변형", "공격", "연결" };
        public static readonly Dictionary<string, Info> LIST = new Dictionary<string, Info>
        {
            { SWING, new Info { kind = Kind.Trigger, name = "검격", color = G.C("ffd45c"), desc = "평타를 맞히면 줄이 시작됩니다. 자주 터지는 대신 위력은 20%입니다. 여럿을 맞혀도 한 번입니다." } },
            { PARRY, new Info { kind = Kind.Trigger, name = "반격", color = G.C("ffd45c"), desc = "일반 패링에 성공하면 줄이 시작됩니다. 위력 100%. 유수검은 회피로 받아 내면 시작됩니다." } },
            { FOCUS, new Info { kind = Kind.Trigger, name = "집중", color = G.C("ffd45c"), desc = "차징 패링에 성공하면 줄이 시작됩니다. 위력 180%. 유수검은 파문찌르기를 맞히면 시작됩니다." } },
            { MULTI, new Info { kind = Kind.Mod, name = "다중", color = G.C("b99cff"), desc = "바로 뒤 공격이 3개로 늘어납니다. 하나의 위력은 절반입니다. 두 개를 이으면 5개." } },
            { BIG, new Info { kind = Kind.Mod, name = "거대화", color = G.C("b99cff"), desc = "바로 뒤 공격이 커지고 위력이 1.5배가 됩니다." } },
            { BACK, new Info { kind = Kind.Mod, name = "귀환", color = G.C("b99cff"), desc = "바로 뒤 공격이 운반체로 돌아오며 지나는 적을 한 번 더 때립니다. 화염구와 비검에만 붙습니다." } },
            { FIRE, new Info { kind = Kind.Attack, name = "화염구", color = G.C("ff9350"), desc = "적을 따라가 크게 터지는 불덩이. 바닥에 3초 동안 불이 남아 무리를 태웁니다." } },
            { SWORD, new Info { kind = Kind.Attack, name = "비검", color = G.C("dfe4ff"), desc = "빠르게 날아가 적을 꿰뚫고 지나가는 칼." } },
            { BOLT, new Info { kind = Kind.Attack, name = "낙뢰", color = G.C("7fe0ff"), desc = "적 하나에게 바로 떨어지는 번개. 하나만 맞지만 가장 셉니다. 거대화하면 둘레의 적도 절반 위력으로 맞습니다." } },
            { ON_HIT, new Info { kind = Kind.Link, name = "적중 시", color = G.C("7fe8c0"), desc = "앞 공격이 맞을 때마다 뒤 공격이 이어집니다. 공격 하나에 한 번씩." } },
            { ON_RE, new Info { kind = Kind.Link, name = "다음 패링 시", color = G.C("7fe8c0"), desc = "돌아온 공격이 운반체에 담깁니다. 다음에 적의 공격을 패링하면 담긴 공격과 뒤 공격이 함께 1.3배로 터집니다. 앞 공격에 귀환이 있어야 합니다." } },
        };

        /// 줄의 공격 하나. link = 이 공격 뒤의 연결("" = 끝)
        public class Step { public string atk, link = ""; public int multi, big; public bool back; }
        /// 줄을 읽은 결과. good[i] = 그 칸이 작동함, why = 작동하지 않는 첫 까닭
        public class Parsed { public string trigger = ""; public List<Step> steps = new List<Step>(); public bool[] good = new bool[SLOTS]; public string why = ""; public bool Works => trigger != "" && steps.Count > 0; }

        static GameMain M => GameMain.I;
        static bool active;
        public static bool On => active && M != null;   // 어떤 검이든 룬을 씀(사용자 2026-12-28)
        public static readonly List<string> owned = new List<string>();   // 얻은 룬(같은 룬 2개까지)
        public static readonly string[] line = new string[SLOTS];          // 끼운 줄(null = 빈칸)
        public static Parsed now = new Parsed();
        public static int press;           // 패링을 누를 때마다 +1: 한 번 눌러 여러 공격을 받아 내도 줄은 한 번만
        static int lastPress;
        public static int epoch;           // 층 이동 · 재시작 때 +1: 예약해 둔 룬 공격을 버림
        public static float firedAt = -9f; // 마지막으로 시작한 때(화면 표시)

        // ───────── 한 판

        public static void ResetRun()
        {
            active = false; owned.Clear(); press = 0; lastPress = 0;
            for (int i = 0; i < SLOTS; i++) line[i] = null;
            now = new Parsed();
            Clear(); Carrier.Clear();
        }

        /// 판을 시작할 때. all = 시험용(11종 두 개씩), 아니면 반격 + 공격 하나 + 어울리는 변형 하나
        public static void Begin(bool all)
        {
            ResetRun(); active = true; Carrier.Ensure();
            foreach (var id in ORDER) UiArt.RuneIcon(id);   // 문양을 미리 그려 둠(상자를 열 때 멈칫하지 않게)
            string[] atk = { FIRE, SWORD, BOLT };
            if (all) foreach (var id in ORDER) for (int i = 0; i < MAX_SAME; i++) owned.Add(id);
            else
            {
                string a = atk[Random.Range(0, 3)], m = a == BOLT ? (Random.value < 0.5f ? MULTI : BIG) : new[] { MULTI, BIG, BACK }[Random.Range(0, 3)];
                owned.Add(PARRY); owned.Add(m); owned.Add(a);
            }
            AutoArrange();
        }

        public static void Clear() { epoch++; RuneShot.ClearAll(); Carrier.Drop(); RuneBurn.ClearAll(); }

        /// 전투 밖(준비방 · 다 잡은 뒤 · 아무도 나를 못 본 때)에서만 바꿀 수 있음
        public static bool CanEdit
        {
            get
            {
                if (!On || M.state == "dead") return false;
                if (M.state == "cleared" || !M.prepDone) return true;
                foreach (var e in M.enemies) if (e != null && !e.dead && e.alerted) return false;
                return true;
            }
        }

        public static int Left(string id) { int n = 0; foreach (var o in owned) if (o == id) n++; foreach (var l in line) if (l == id) n--; return n; }

        // ───────── 줄 읽기

        public static void Refresh() { now = Parse(line); Carrier.Drop(); }   // 줄이 바뀌면 담긴 것도 버림

        public static Parsed Parse(string[] ln)
        {
            var r = Read(ln);
            if (r.steps.Count > 0) r.steps[r.steps.Count - 1].link = "";   // 뒤 공격 없이 끝난 연결은 없는 것으로 봄
            return r;
        }

        static Parsed Read(string[] ln)
        {
            var r = new Parsed();
            var st = new Step(); var pend = new List<int>();   // 아직 공격까지 닿지 않은 칸들
            bool needLink = false;
            void Bad(string s) { if (r.why == "") r.why = s; }
            for (int i = 0; i < ln.Length; i++)
            {
                if (ln[i] == null) continue;   // 빈칸은 건너뜀
                string id = ln[i]; var k = LIST[id].kind; string nm = LIST[id].name;
                if (r.trigger == "")
                {
                    if (k != Kind.Trigger) { Bad("맨 앞에는 발동 룬이 와야 합니다"); return r; }
                    r.trigger = id; pend.Add(i); continue;
                }
                if (k == Kind.Trigger) { Bad($"발동은 맨 앞 하나만 씁니다. 뒤의 「{nm}」은 작동하지 않습니다"); return r; }
                if (k == Kind.Link)
                {
                    if (!needLink) { Bad($"「{nm}」 앞에 공격이 있어야 합니다"); return r; }
                    var prev = r.steps[r.steps.Count - 1];
                    if (id == ON_RE && !prev.back) { Bad("「다음 패링 시」는 앞 공격에 귀환이 있어야 합니다"); return r; }
                    prev.link = id; needLink = false; st = new Step(); pend.Add(i); continue;
                }
                if (needLink) { Bad($"「{nm}」 앞에 연결 룬(적중 시 · 다음 패링 시)이 필요합니다"); return r; }
                pend.Add(i);
                if (k == Kind.Mod) { if (id == MULTI) st.multi++; else if (id == BIG) st.big++; else st.back = true; continue; }
                if (id == BOLT && st.back) { Bad("낙뢰는 날아가지 않아 귀환을 붙일 수 없습니다"); return r; }
                st.atk = id; r.steps.Add(st); needLink = true;
                foreach (int p in pend) r.good[p] = true;
                pend.Clear();
            }
            if (r.trigger == "") Bad("발동 룬부터 끼우세요");
            else if (!needLink) Bad(r.steps.Count == 0 ? "공격 룬이 있어야 작동합니다" : "연결 뒤에 공격 룬이 필요합니다");
            return r;
        }

        /// 줄을 한 문장으로
        public static string Tell(Parsed r)
        {
            if (!r.Works) return "";
            string s = r.trigger == SWING ? "평타를 맞히면" : r.trigger == PARRY ? (Flow.On ? "회피로 받아 내면" : "패링하면") : Flow.On ? "파문찌르기를 맞히면" : "차징 패링하면";
            for (int i = 0; i < r.steps.Count; i++)
            {
                var a = r.steps[i];
                s += " " + (a.big > 0 ? "거대한 " : "") + LIST[a.atk].name + $" {Count(a)}{(a.atk == BOLT ? "번" : a.atk == FIRE ? "발" : "자루")}";
                if (a.back) s += "(돌아옴)";
                if (i == r.steps.Count - 1) break;
                s += a.link == ON_RE ? ",  담겼다가 다음 패링에" : ",  맞을 때마다";
            }
            return s;
        }

        public static int Count(Step s) => s.multi == 0 ? 1 : s.multi == 1 ? 3 : 5;
        public static float Coef(Step s) => (s.multi == 0 ? 1f : s.multi == 1 ? 0.5f : 0.38f) * (s.big == 0 ? 1f : s.big == 1 ? 1.5f : 2f);
        public static float Size(Step s) => s.big == 0 ? 1f : s.atk == BOLT ? (s.big == 1 ? 1.7f : 2.2f) : s.big == 1 ? 2.5f : 3.3f;   // 낙뢰는 화염구보다 덜 커짐(사용자 2026-12-28)

        /// 가진 룬으로 쓸 만한 줄을 짜 줌(출발 때 · 봇 · 편집창 「추천」)
        public static void AutoArrange()
        {
            for (int i = 0; i < SLOTS; i++) line[i] = null;
            var bag = new List<string>(owned); int at = 0;
            string Take(params string[] ids) { foreach (var id in ids) if (bag.Remove(id)) return id; return null; }
            void Put(string id) { if (id != null && at < SLOTS) line[at++] = id; }
            string trig = Take(PARRY, FOCUS, SWING);
            var atks = new List<string>(); foreach (var a in new[] { FIRE, SWORD, BOLT }) while (bag.Remove(a)) atks.Add(a);
            if (trig == null || atks.Count == 0) { Refresh(); return; }
            Put(trig);
            bool canRe = bag.Contains(ON_RE) && bag.Contains(BACK) && atks.Count > 1 && !bag.Contains(ON_HIT);
            Put(canRe ? Take(BACK) : Take(MULTI, BIG) ?? (atks[0] != BOLT ? Take(BACK) : null)); Put(atks[0]);
            if (atks.Count > 1)
            {
                string l = canRe ? Take(ON_RE) : Take(ON_HIT);
                if (l != null) { string b = atks.Contains(BOLT) ? BOLT : atks[1]; Put(l); Put(Take(MULTI, BIG)); Put(b); }
            }
            Refresh();
        }

        // ───────── 상자에서 고르기

        public static List<string> Offer()
        {
            var pool = new List<string>(); bool link = owned.Contains(ON_HIT) || owned.Contains(ON_RE);
            foreach (var id in ORDER) { int n = 0; foreach (var o in owned) if (o == id) n++; if (n < MAX_SAME) pool.Add(id); }
            for (int i = pool.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (pool[i], pool[j]) = (pool[j], pool[i]); }
            if (!link) { pool.Remove(ON_HIT); pool.Insert(0, ON_HIT); }   // 연결이 하나도 없으면 「적중 시」는 꼭 나옴
            return pool.GetRange(0, Mathf.Min(3, pool.Count));
        }

        // ───────── 발동

        /// 직접 휘두른 평타(강화 평타 포함)가 맞음. 여럿을 맞혀도 한 번
        public static void OnSwing(Player p) { if (On && now.Works && now.trigger == SWING) Cast(p, 0.2f, RuneShot.Nest(p)); }

        public static void OnParry(Player p, bool charged)
        {
            if (!On || !now.Works) return;
            if (p.parryOnly || p.finisher || M.boss != null && M.boss.InBarrage) return;   // 난타 중에는 박자만
            if (M.boss != null && !M.boss.dead && M.boss.ArmorNow == "hyper") return;   // 보스 무적 연출(단검비 · 결투): 피해 없이 신호만 가리므로 안 나감
            Carrier.Release(p);
            if (now.trigger != (charged ? FOCUS : PARRY)) return;
            if (press == lastPress) return;
            lastPress = press;
            Cast(p, charged ? 1.8f : 1f, RuneShot.Nest(p), true);
        }

        /// 유수검: 차징 패링이 없는 대신 파문찌르기가 「집중」을 시작함
        public static void OnStab(Player p) { if (On && now.Works && now.trigger == FOCUS) Cast(p, 1.8f, RuneShot.Nest(p), true); }

        static void Cast(Player p, float power, Vector3 from, bool gather = false)
        {
            M.stats["rune_cast"]++; firedAt = Time.unscaledTime;
            if (gather) RuneShot.CastFx(from, LIST[now.steps[0].atk].color);
            Carrier.Fire(LIST[now.steps[0].atk].color, gather ? 0.13f : 0f);
            RuneShot.Launch(now.steps, 0, from, null, power, gather);
            if (M.botOn) Debug.Log($"PTC_RUNE cast {now.trigger} {string.Join(",", System.Array.FindAll(line, x => x != null))}");
        }
    }
}
