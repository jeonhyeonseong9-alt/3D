using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 태엽 계열(기획서 「계열과 각인 · 태엽」). 규칙과 시간은 여기, 플레이어 동작은 PlayerLineage.cs, 그림은 ClockFx.cs.
    /// 정지: 회전베기가 맞을 때마다 1칸(최대 3칸, 멈춘 동안은 안 셈). E로 모인 칸을 모두 써서 한 칸에 2초씩 시간을 멈춤. 적과 날아오던 화살 · 단검 · 검기가 멈추고, 플레이어는 움직이고
    ///   벨 수 있으며 회피가 스태미나를 안 씀. 그동안 준 대미지(평타 빼고)는 적마다 모였다가 풀릴 때 한 번에 들어감. 보스도 똑같이 멈춤.
    /// 단검: 멈춘 적에게 평타는 대미지가 없고, 2번 맞을 때마다 그 적 둘레에 단검 8자루(한 자루 2~3)가 놓여 풀리는 순간 한꺼번에 꽂힘(ClockDaggers.cs).
    /// 초침 단검: 패링하면 등 뒤 시계판에 1자루, 차징 패링은 3자루(최대 12). 강화 평타 · 회전베기가 맞으면 모두 날아감(ClockDial.cs).
    ///   보스 연출 구간(그림자 단검비 · 최종 단검비 · 최후의 발악)에는 못 쓰고, 정지 중에 시작되면 바로 풀림.
    /// 풀린 태엽: 멈춘 동안에만. 회피 직후 평타를 아주 빠르게 3번. 회피가 끝나고 3초 안에 첫 평타를 안 쓰거나 회피 · 평타 말고 다른 행동을 하면 사라짐.
    /// 각인: 되감기(패링 = 강화 평타, 차징 패링 = 회전베기가 2번 충전) · 감긴 태엽(다 모은 차징을 쥔 1초마다 다음 회전베기 +4, 3번까지)
    ///   · 태엽 방어(다 모은 채 맞으면 1칸 덜 아픔, 20초에 한 번) · 맞물린 톱니(풀린 태엽 3 → 4번, 마지막 타는 두 번 맞은 것으로 침).
    /// 공명 「역행」: 정지 +2초(3칸이면 8초). 쓰러질 피해를 받으면 3초 전 자리 · 체력으로 되돌아가고 바로 2초 정지(스테이지마다 한 번).
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class Clock
    {
        public const int NEED = 3, LOOSE_N = 3, LOOSE_GEAR = 4, WOUND_MAX = 3, WOUND_DMG = 4;
        public const float STOP_STEP = 2f, STOP_RES = 2f, BACK_STOP_T = 2f;   // 한 칸에 · 공명이면 더
        public const int DAGGER_EVERY = 2;   // 멈춘 적에게 맞힌 평타 이만큼마다 단검 한 묶음
        public const float LOOSE_WAIT = 3f, LOOSE_NEXT = 1f, LOOSE_RATE = 2.2f;   // 첫 평타까지 · 다음 평타까지 · 동작 빠르기(한 번에 약 0.15초)
        public const float WOUND_STEP = 1f, GUARD_CD = 20f, BACK_T = 3f;

        public static int count;                    // 맞힌 회전베기(0~3칸). 1칸부터 E로 정지
        public static float stopT, stopMax;         // 남은 정지 시간
        public static int loose;                    // 풀린 태엽: 남은 빠른 평타
        public static int moreBig, moreSpin;        // 되감기: 지금 충전 말고 더 남은 강화 평타 · 회전베기
        public static int wound;                    // 감긴 태엽 스택
        public static float guardCd;                // 태엽 방어가 다시 되기까지
        static float looseT, woundT, tickT;
        static int backStage;                       // 역행을 마지막으로 쓴 스테이지

        class Held { public int dmg, cuts; public Vector3 dir; public bool big; public ClockDaggers knives; }
        static readonly Dictionary<Enemy, Held> held = new Dictionary<Enemy, Held>();   // 정지 중에 모인 대미지
        struct Past { public Vector3 pos; public int hp; public float at; }
        static readonly List<Past> past = new List<Past>();   // 지난 3초의 자리 · 체력(역행)
        static float now, pastT;

        static GameMain M => GameMain.I;
        public static bool On => M != null && M.lineage == Lineage.CLOCK;
        public static bool Stopped => stopT > 0f;
        /// 이 적(또는 이 적이 쏜 것)이 멈춰 있나
        public static bool Frozen(Enemy e) => stopT > 0f;
        public static bool Ready => On && count >= NEED;
        public static bool CanStop => On && count > 0 && !Stopped && M.state == "play" && M.player.hp > 0 && !BossScene;
        public static bool BackUsed => backStage == GameMain.StageOf(M.floor);

        /// 보스 연출 구간: 그림자 단검비(최종 단검비 포함) · 최후의 발악 · 최종 공격
        public static bool BossScene
        {
            get
            {
                if (M.finisherOn || M.rains.Count > 0 || (M.finale != null && !M.finale.done)) return true;
                var b = M.boss;
                return b != null && !b.dead && (b.state == "rain" || b.state == "barrage" || b.state == "groggy" || b.state == "dying");
            }
        }

        public static void ResetRun()
        {
            count = 0; loose = 0; moreBig = moreSpin = 0; wound = 0; guardCd = 0f; backStage = 0; looseT = woundT = 0f;
            EnterFloor();
            ClockDial.Clear();
        }

        /// 층을 옮기거나 판을 새로 시작: 정지 · 모인 대미지 · 지난 자리를 비움
        public static void EnterFloor()
        {
            stopT = 0f; loose = 0;
            foreach (var h in held.Values) if (h.knives) Object.Destroy(h.knives.gameObject);
            held.Clear(); past.Clear(); pastT = 0f;
            ClockFx.DialOff();
        }

        // ───────── 정지

        /// 회전베기가 맞음(한 번 휘두를 때 여럿이 맞아도 1). 멈춘 동안에는 안 셈.
        public static void OnSpinHit(Player p)
        {
            if (!On || Stopped || count >= NEED) return;
            count++;
            ClockFx.Wind(p, count);
            if (count == NEED) { Sfx.Play("bell", 1.3f, -6f); Fx.Ring(p.transform.position + Vector3.up * 0.08f, ClockFx.BRASS, 1.8f, true); }
            else Sfx.Play("click", 0.8f + 0.2f * count, 2f);
        }

        /// 멈춘 적에게 평타가 맞음: 대미지는 없고 2번마다 단검 한 묶음(twice = 맞물린 톱니의 마지막 타). 정지 중이 아니면 false.
        public static bool StoppedHit(Enemy e, bool twice)
        {
            if (!On || e == null || !Frozen(e) || e.ArmorNow == "hyper") return false;
            if (!held.TryGetValue(e, out var h)) held[e] = h = new Held();
            M.stats["clock_cut"]++;
            for (int i = twice ? 2 : 1; i > 0; i--)
            {
                if (++h.cuts % DAGGER_EVERY != 0) continue;
                if (!h.knives) h.knives = ClockDaggers.For(e);
                h.knives.AddSet();
            }
            HeldFx(e);
            return true;
        }

        static void HeldFx(Enemy e)
        {
            e.HeldFlash();
            CartoonFx.Hit(e.AimPoint);
            Sfx.Play("hit_enemy", Random.Range(1.2f, 1.35f), -5f);
        }

        /// 패링 성공(ch = 차징 패링)
        public static void OnParry(Player p, bool ch)
        {
            if (!On) return;
            ClockDial.Add(p, ch ? 3 : 1);
            if (!M.HasEngr(Lineage.C_REWIND)) return;
            // 되감기: 합쳐서 최대 2번. 남은 회전베기는 그대로 두고 빈 만큼만 강화 평타로 채움
            if (ch) { moreSpin = 1; moreBig = 0; }
            else if (moreSpin == 0) moreBig = 1;
        }

        /// 되감기: 방금 한 번 쓴 뒤 남은 충전을 다시 올림
        public static void Reload(Player p, int spin, int big)
        {
            if (spin > 0) { p.spinReady = true; p.SetEmpowered(true); moreSpin = spin - 1; moreBig = big; }
            else if (big > 0) { p.SetEmpowered(true); moreBig = big - 1; }
        }

        /// E: 정지. 보스 연출 구간이거나 덜 모였으면 아무 일도 없음.
        public static bool UseStop(Player p)
        {
            if (!CanStop) { if (On && count > 0 && !Stopped) Sfx.Play("nope", 1f, -4f); return false; }
            float len = STOP_STEP * count + (M.Resonance ? STOP_RES : 0f);
            count = 0;
            loose = 0;   // 회피 · 평타 말고 다른 행동
            M.stats["clock_stop"]++;
            Begin(p, len);
            return true;
        }

        static void Begin(Player p, float len)
        {
            stopT = Mathf.Max(stopT, len); stopMax = stopT;
            tickT = 0f;
            ClockFx.StopBurst(p);
            if (M.botOn) Debug.Log($"PTC_CLOCK stop len={len:0.0} enemies={M.Remaining}");
        }

        /// 멈춘 적을 때림: 대미지를 모아 둠. 모았으면 true.
        public static bool Hold(Enemy e, int dmg, Vector3 dir, bool big)
        {
            if (!Frozen(e) || e.ArmorNow == "hyper") return false;
            if (!held.TryGetValue(e, out var h)) held[e] = h = new Held();
            h.dmg += dmg; h.dir = dir; h.big |= big;
            M.stats["clock_held"] += dmg;
            HeldFx(e);
            M.hud.PopText(e.AimPoint + Vector3.up * 0.7f + Random.insideUnitSphere * 0.25f, dmg.ToString(), ClockFx.DIM, 0.5f);   // 모이는 중: 작고 흐린 숫자
            return true;
        }

        /// 그 적이 풀림: 모인 대미지가 한 번에 들어감
        static void Release(Enemy e)
        {
            if (!held.TryGetValue(e, out var h)) return;
            held.Remove(e);
            if (h.knives) h.knives.Fire();
            if (e == null || e.dead || h.dmg <= 0) return;
            ClockFx.Burst(e.AimPoint, 3, 0.34f);
            Enemy.PopTint = ClockFx.BRASS; Enemy.PopSize = 1.2f;
            try { e.TakeDamage(h.dmg, h.dir, true); }
            finally { Enemy.PopTint = null; Enemy.PopSize = 0f; }
            if (M.botOn) Debug.Log($"PTC_CLOCK release target={e.GetType().Name} dmg={h.dmg}");
        }

        public static void EndStop()
        {
            if (!Stopped && held.Count == 0) return;
            bool any = held.Count > 0;
            stopT = 0f;
            loose = 0;   // 풀린 태엽은 멈춘 동안에만
            ClockFx.DialOff();
            foreach (var e in new List<Enemy>(held.Keys)) Release(e);
            held.Clear();
            Fx.Ring(M.player.transform.position + Vector3.up * 0.1f, ClockFx.BRASS, 7f, true);
            Sfx.Play("bell", 0.85f, -5f);
            if (any) { M.AddShake(0.6f); M.FovKick(0.5f); M.Hitstop(0.12f); Sfx.Play("smash", 1.1f, -2f); }
        }

        // ───────── 풀린 태엽 · 감긴 태엽 · 태엽 방어

        public static void OnDodge()
        {
            if (!On || !Stopped) return;
            loose = M.HasEngr(Lineage.C_GEAR) ? LOOSE_GEAR : LOOSE_N;
            looseT = LOOSE_WAIT;
        }

        /// 회피 · 평타 말고 다른 행동(패링 등)을 함
        public static void DropLoose() { loose = 0; }

        /// 평타 한 번. 풀린 태엽이면 true(last = 맞물린 톱니의 마지막 타)
        public static bool TakeLoose(out bool last)
        {
            last = false;
            if (!On || loose <= 0) return false;
            loose--;
            looseT = LOOSE_NEXT;
            last = loose == 0 && M.HasEngr(Lineage.C_GEAR);
            return true;
        }

        /// 회전베기에 붙는 감긴 태엽 대미지(쓰면 비워짐)
        public static int TakeWound() { int w = wound * WOUND_DMG; wound = 0; woundT = 0f; return w; }

        /// 태엽 방어: 기를 다 모은 채 맞으면 1칸 덜 아픔. 줄어든 칸 수를 돌려줌.
        public static int Guard(Player p)
        {
            if (!On || !p.charged || guardCd > 0f || !M.HasEngr(Lineage.C_GUARD)) return 0;
            guardCd = GUARD_CD;
            M.stats["clock_guard"]++;
            ClockFx.Burst(p.Chest + p.Forward * 0.5f, 4, 0.42f);
            Sfx.Play("block", 1.1f);
            return 1;
        }

        // ───────── 공명 「역행」

        /// 쓰러질 피해(half = 하트 반 칸 수)를 받으면 대신 3초 전으로 되돌아감. 되돌아갔으면 true.
        /// 자리는 지난 3초 중 갈 수 있는 가장 오래된 곳. 보스 연출 구간에서는 체력만 되돌리고 시간은 안 멈춤.
        public static bool TryBack(Player p, int half)
        {
            if (!On || !M.Resonance || p.hp - half > 0 || past.Count == 0 || BackUsed) return false;
            backStage = GameMain.StageOf(M.floor);
            M.stats["clock_back"]++;
            bool scene = BossScene;
            var cur = p.transform.position;
            var to = cur;
            int at = past.Count;
            if (!scene)
                for (int i = 0; i < past.Count; i++)
                    if (CanReturn(past[i].pos, cur)) { to = past[i].pos; at = i; break; }
            var path = new List<Vector3>();
            for (int i = past.Count - 1; i >= at; i--) path.Add(past[i].pos);
            int hp = past[0].hp;
            if (M.botOn) Debug.Log($"PTC_CLOCK back hp={p.hp}->{hp} from={cur.ToString("0.0")} to={to.ToString("0.0")} scene={scene}");
            ClockFx.Back(p, path);
            p.BackTo(to, hp, !scene);
            past.Clear();
            if (!scene) Begin(p, BACK_STOP_T);
            return true;
        }

        /// 되돌아갈 수 있는 자리: 지금 방 안이고, 닫힌 창살 너머가 아니고, 걸어서 이어진 곳
        static bool CanReturn(Vector3 a, Vector3 cur)
        {
            if (M.D == null || (M.prepDone && M.D.InPrep(a))) return false;
            return M.D.RoomAtPos(a) == M.D.RoomAtPos(cur) && M.PathLen(a, cur) < 200f;
        }

        // ───────── 매 프레임(게임 시간)

        public static void Update(float dt)
        {
            if (!On) return;
            var p = M.player;
            if (guardCd > 0f) guardCd -= dt;
            if (loose > 0 && p.dodgeT <= 0f) { looseT -= dt; if (looseT <= 0f) loose = 0; }
            // 감긴 태엽: 기를 다 모은 채 쥐고 있는 1초마다 한 칸
            if (!p.charged || !M.HasEngr(Lineage.C_WOUND)) woundT = 0f;
            else if (wound < WOUND_MAX && (woundT += dt) >= WOUND_STEP)
            {
                woundT -= WOUND_STEP;
                wound++;
                M.stats["clock_wound"]++;
                ClockFx.Wind(p, wound);
                Sfx.Play("click", 1f + 0.25f * wound, 3f);
            }
            // 지난 3초를 0.1초마다 기억
            now += dt; pastT -= dt;
            if (pastT <= 0f && p.hp > 0)
            {
                pastT = 0.1f;
                past.Add(new Past { pos = p.transform.position, hp = p.hp, at = now });
                while (past.Count > 1 && now - past[0].at > BACK_T + 0.05f) past.RemoveAt(0);
            }
            if (!Stopped) return;
            if (BossScene || p.hp <= 0) { EndStop(); return; }
            stopT -= dt;
            if (stopT <= 0f) { EndStop(); return; }
            tickT -= dt;
            if (tickT <= 0f) { tickT = 0.5f; Sfx.Play("click", stopT < 1.1f ? 1.3f : 0.7f, -2f); }
            ClockFx.Dial(p.transform.position, 1f - stopT / stopMax);
        }
    }
}
