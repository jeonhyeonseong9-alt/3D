using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 유수검 계열(기획서 「계열과 각인 · 유수검」). 규칙과 시간은 여기, 플레이어 동작은 PlayerFlow.cs, 그림은 FlowFx.cs.
    /// 회피가 2칸 → 1칸(2초에 한 칸). 대신 빨간 공격이 닿기 직전에 회피하면 회피패링 → 흘려베기(좌클릭) 충전.
    /// 유수공격(흘려베기 · 파문찌르기)이 맞으면 [유수]: 1.6초 안에 회피 → 1.6초 안에 유수공격 → … 을 번갈아 이어 감.
    ///   유수 중에는 스태미나가 저절로 안 차고 유수공격을 쓸 때마다 1칸 참. 회피하면 흘려베기가 충전되고,
    ///   흘려베기가 맞을 때마다 파문 +1. 파문 3개면 우클릭이 파문찌르기(모자라면 아무 일도 없음, 패링 · 회피패링 불가).
    ///   때를 놓치거나 유수공격이 빗나가면 유수가 끝나고 충전 · 파문이 모두 사라짐.
    /// 평타 · 흘려베기를 휘두르기 시작한 뒤 잠깐(평타 0.1초 · 흘려베기 0.15초)도 회피와 같은 판정(사용자 2026-12-27): 유수 밖이면 회피패링, 유수 중이면 무적.
    /// 유수 중의 회피로 공격을 피하면 3초(실제 시간) 동안 나만 빼고 모두 느려짐(사용자 2026-12-27). 다시 피하면 3초로 다시 셈.
    /// 라메스가 기절하면 유수에 들어갈 때까지 흘려베기가 충전돼 있음(사용자 2026-12-27): 쓰러진 라메스는 공격을 안 해서 회피패링으로 충전할 길이 없음.
    /// 유수가 끝나는 순간 남은 충전 · 파문은 바로 0(사용자 2026-12-25). 유수에 들어가려고 회피패링으로 받은 충전 · 파문만 4초 남음.
    /// 각인: 긴 물길(회피 거리 +20%) · 불어나는 물(유수에서 흘려베기를 맞힐 때마다 다음 흘려베기 +2, 최대 +10)
    ///   · 잔물결(유수에서 회피하며 닿은 적에게 7~9) · 급류(언제나 이동 속도 +40%, 사용자 2026-12-27).
    /// 공명 「수룡」: 노란 강공격도 회피패링. 성공하면 파문이 바로 3개.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class Flow
    {
        public const float REGEN = 2f;                              // 회피 1칸이 차는 시간
        public const float DODGE_WAIT = 1.6f, ATTACK_WAIT = 1.6f;   // (사용자 2026-12-27: 둘 다 1.6초) 유수: 유수공격이 맞은 뒤 회피까지 · 회피가 끝난 뒤 유수공격까지
        public const float SWING_EVADE = 0.1f, SLASH_EVADE = 0.15f; // 평타 · 흘려베기를 휘두르기 시작한 뒤 회피 판정이 남는 시간
        public const float SWING_REST = 0.6f;                       // 아무것도 못 받아 낸 평타 뒤 이만큼 안에 다시 친 평타에는 판정이 없음(연타로 막기 방지)
        public const float KEEP = 4f;                               // 유수 밖에서 받은 충전 · 파문이 남는 시간
        public const float SLOW_TIME = 3f, SLOW_K = 0.5f;           // 유수 중 회피 성공: 세상이 느려지는 시간(실제 시간) · 빠르기
        public const int RIPPLE_MAX = 3, SWELL = 2, SWELL_MAX = 10;
        public const float LONG_K = 1.2f, RAPID_K = 1.4f, WET_R = 0.9f;
        public static readonly Vector2Int DMG_SLASH = new Vector2Int(11, 15), DMG_STAB = new Vector2Int(35, 47), DMG_WET = new Vector2Int(7, 9);

        public static bool on;                // [유수] 상태
        public static bool slash;             // 흘려베기 충전
        public static int ripple, swell;      // 파문 스택 · 불어나는 물로 오른 대미지
        public static float limit, limitMax;  // 유수: 다음 행동까지 남은 시간
        public static int chain;              // 이번 유수에서 이어 간 흘려베기 수(기록용)
        static float slashT, rippleT;         // 유수 밖에서 받은 충전 · 파문이 사라지기까지
        static float slowT; static bool dodged;   // 남은 슬로우 · 이번 회피로 이미 공격을 피함
        public static bool Slowing => slowT > 0.35f;
        public static int SlowSeq { get; private set; }   // 슬로우에 들어간 횟수(연출은 FocusFx)
        /// 지금 세상의 빠르기(1 = 보통). 플레이어는 이만큼 나눠서 원래 빠르기로 움직임
        public static float WorldK { get; private set; } = 1f;
        static bool gift, giftUsed;   // 라메스 기절: 충전을 주는 중 · 이번 기절에 유수에 들어감
        static bool swingIn;                  // 지금 휘두르는 유수공격이 유수 중에 시작됨
        static bool evade;                    // 유수 밖에서 시작한 회피(회피패링이 됨)
        static readonly HashSet<Enemy> wet = new HashSet<Enemy>();   // 이번 회피에서 잔물결이 이미 닿은 적

        static GameMain M => GameMain.I;
        public static bool On => M != null && M.lineage == Lineage.FLOW;
        /// 단검비 · 최후의 발악 · 최종 공격: 벨 적이 없고 패링만 해야 하니 우클릭은 늘 패링
        static bool Blocked => M.player.parryOnly || M.player.finisher || M.rains.Count > 0 || (M.finale != null && !M.finale.done) || M.blueOn;
        public static bool Evading(Player p) => On && !on && (evade && p.dodgeT > 0f || p.SwingEvade);
        public static float DodgeMul => On && M.HasEngr(Lineage.F_LONG) ? LONG_K : 1f;
        public static float SpeedMul => On && M.HasEngr(Lineage.F_RAPID) ? RAPID_K : 1f;

        public static void ResetRun() { EnterFloor(); }
        public static void EnterFloor() { Clear(); evade = false; SlowOff(); wet.Clear(); FlowFx.FeetOff(); }

        static void Clear() { on = false; slash = false; ripple = swell = chain = 0; limit = 0f; slashT = rippleT = 0f; }

        // ───────── 회피 · 회피패링

        public static void OnDodge(Player p)
        {
            if (!On) return;
            dodged = false;
            evade = !on;   // 유수 중의 회피는 그냥 무적 구르기
            if (!on) return;
            slash = true;
            wet.Clear();
            Limit(Player.DODGE_TIME + ATTACK_WAIT);
            FlowFx.Splash(p.transform.position + Vector3.up * 0.3f, -p.DodgeDir, 7);
            FlowFx.Wake(p.transform.position, p.DodgeDir);
        }

        /// 회피하는 동안 공격이 닿음: 유수 밖에서 시작한 회피면 회피패링(노란 강공격은 공명 「수룡」이 있어야)
        public static bool TryEvade(Player p, Vector3 from, bool heavy)
        {
            Dodged(p);
            if (!Evading(p) || (heavy && !M.Resonance)) return false;
            p.SwingCaught();
            if (!p.FlowSwing) { slash = true; slashT = KEEP; }   // 흘려베기를 휘두르다 받아 냈으면 그 베기가 이미 충전을 쓰는 중이라 더 주지 않음
            if (heavy) { ripple = RIPPLE_MAX; rippleT = KEEP; M.stats["flow_evade_y"]++; }
            M.stats["flow_evade"]++;
            FlowFx.Evade(p, heavy);
            p.EvadeParry(from, heavy);
            if (M.botOn) Debug.Log($"PTC_FLOW evade heavy={heavy} ripple={ripple}");
            return true;
        }

        /// 유수 중 회피하는 동안 공격이 닿음 = 피하기 성공: 다음 공격을 대비하게 세상이 느려짐(한 번 구를 때 한 번)
        public static void Dodged(Player p)
        {
            if (!On || !on || dodged || p.dodgeT <= 0f || Blocked) return;
            dodged = true; slowT = SLOW_TIME; SlowSeq++;
            M.stats["flow_slow"]++;
            FlowFx.Evade(p, false);
            M.Hitstop(0.07f);
            if (M.botOn) Debug.Log("PTC_FLOW slow");
        }

        /// 매 프레임(실제 시간, 멈춤 화면 제외): 0.1초 만에 느려지고 끝날 때 0.35초에 걸쳐 돌아옴
        public static float SlowStep(float rd)
        {
            if (slowT > 0f && (!On || Blocked || M.state != "play" || M.player.hp <= 0)) slowT = 0f;
            slowT = Mathf.Max(slowT - rd, 0f);
            bool slow = Slowing;
            WorldK = Mathf.MoveTowards(WorldK, slow ? SLOW_K : 1f, rd * (1f - SLOW_K) / (slow ? 0.1f : 0.35f));
            return WorldK;
        }

        public static void SlowOff() { slowT = 0f; WorldK = 1f; dodged = false; }

        // ───────── 유수공격

        /// 우클릭을 유수검이 가져가면 true: 파문 3개면 파문찌르기, 유수 중에 모자라면 아무 일도 없음
        public static bool RightClick(Player p)
        {
            if (!On || Blocked) return false;
            if (ripple >= RIPPLE_MAX || (on && ripple == RIPPLE_MAX - 1 && p.FlowSwing)) { p.PressStab(); return true; }
            return on;
        }

        /// 유수공격을 휘두르기 시작함(stab = 파문찌르기)
        public static void OnAttack(Player p, bool stab)
        {
            if (stab) ripple = 0; else slash = false;
            M.stats[stab ? "flow_stab" : "flow_slash"]++;
            swingIn = on;
            if (!on) return;
            p.stamina = 1f;       // 유수: 유수공격을 쓸 때마다 회피 1칸
            Limit(0.8f);          // 휘두르는 동안은 기다려 줌(맞거나 빗나가면 바로 정해짐)
        }

        /// 유수공격이 닿기 전에 패링하거나 맞아서 끊김: 충전을 돌려줌(남은 시간은 그대로). 유수 중에 휘둘렀는데 그새 유수가 끝났으면 안 돌려줌.
        public static void Refund(bool stab)
        {
            if (!On || (swingIn && !on)) return;
            if (stab) ripple = RIPPLE_MAX; else slash = true;
            if (M.botOn) Debug.Log($"PTC_FLOW swing cancelled stab={stab}");
        }

        /// 유수공격이 맞았는지 정해짐
        public static void OnHit(Player p, bool stab, bool hit)
        {
            if (!hit) { if (on) End("miss"); return; }
            if (!on) Enter(p);
            else if (!stab)
            {
                chain++;
                if (chain > M.stats["flow_chain"]) M.stats["flow_chain"] = chain;
                if (ripple < RIPPLE_MAX && ++ripple == RIPPLE_MAX) { Sfx.Play("glint", 1.25f, -4f); FlowFx.Ready(p); }
                if (M.HasEngr(Lineage.F_SWELL)) swell = Mathf.Min(swell + SWELL, SWELL_MAX);
            }
            Limit(DODGE_WAIT);
        }

        /// 화면 막대용: 남은 비율(회피 · 휘두르는 동안은 가득)
        public static float LimitK(Player p) => p.FlowSwing ? 1f : Mathf.Clamp01(limit / (slash ? ATTACK_WAIT : DODGE_WAIT));

        static void Limit(float t) { limit = limitMax = t; }

        static void Enter(Player p)
        {
            on = true; swell = chain = 0;
            if (gift) { giftUsed = true; slash = false; }
            p.stamina = 1f;
            M.stats["flow_in"]++;
            FlowFx.Enter(p);
            if (M.botOn) Debug.Log("PTC_FLOW enter");
        }

        /// 유수가 끝남: 쓰지 않은 충전 · 파문 · 오른 대미지가 모두 사라짐
        public static void End(string why)
        {
            if (!on) return;
            if (M.botOn) Debug.Log($"PTC_FLOW end why={why} chain={chain} ripple={ripple}");
            Clear();
            Sfx.Play("vanish", 1.5f, -9f);
        }

        /// 녹타가 사라지며 단검비가 시작됨: 벨 적이 없어 유수가 끝남. 유수 중에는 회피가 저절로 안 차서 빈 채로 끝날 수 있는데
        /// 곧바로 노란 단검비(회피로만 피함)가 올 수 있으니 회피 1칸을 바로 채워 줌
        public static void RainStart()
        {
            if (!On) return;
            End("scene");
            M.player.stamina = Mathf.Max(M.player.stamina, 1f);
        }

        // ───────── 매 프레임(게임 시간)

        public static void Update(float dt)
        {
            if (!On) return;
            var p = M.player;
            Gift(p);
            if (on)
            {
                limit -= dt;
                if (p.hp <= 0 || Blocked) End("scene");
                else if (limit <= 0f) End("late");
            }
            else
            {
                if (slash && (slashT -= dt) <= 0f) slash = false;
                if (ripple > 0 && (rippleT -= dt) <= 0f) ripple = 0;
            }
            if (on && p.dodgeT > 0f && M.HasEngr(Lineage.F_WET)) Wet(p);
            FlowFx.Feet(p.transform.position, on ? Mathf.Clamp01(limit / limitMax) : 0f, ripple);
        }

        /// 라메스가 기절해 있는 동안: 아직 유수에 못 들어갔으면 흘려베기를 채워 둠(헛쳐도 다시). 들어갔다가 끊기면 더 주지 않음.
        static void Gift(Player p)
        {
            bool now = M.boss is RamesBoss r && r.Groggy && !Blocked;
            if (now && !gift) { giftUsed = false; if (!on && !slash) { p.LookKick(1f); Sfx.Play("glint", 1.25f, -6f); } }
            gift = now;
            if (now && !giftUsed && !on && !p.FlowSwing) { slash = true; slashT = KEEP; }
        }

        /// 잔물결: 유수에서 회피하며 스친 적(한 번 구를 때 적마다 한 번). 유수공격이 아니라 스태미나는 안 참.
        static void Wet(Player p)
        {
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead || wet.Contains(e)) continue;
                if (G.Flat(e.transform.position - p.transform.position).magnitude > WET_R + e.radius) continue;
                wet.Add(e);
                M.stats["flow_wet"]++;
                Blood.Hit(e, G.Roll(DMG_WET), p.DodgeDir, false);
                FlowFx.Splash(e.AimPoint, p.DodgeDir, 6);
            }
        }
    }
}
