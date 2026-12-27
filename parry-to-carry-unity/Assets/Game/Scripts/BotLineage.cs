using UnityEngine;

namespace Ptc
{
    /// 계열마다 다른 봇 행동. 태엽: 정지 → 멈춘 적에게 붙어 회피와 빠른 평타. 유수검: 회피패링 → 흘려베기 ↔ 회피 → 파문찌르기.
    public partial class Bot
    {
        float linT;            // 다음에 누를 때까지(사람처럼 조금씩 늦게)
        float linSide = 1f;    // 옆으로 구르는 방향(번갈아)

        static void LookAt(GameMain M, Player p, Enemy e, float rate) =>
            M.camYaw = G.LerpAngle(M.camYaw, G.YawTo(e.transform.position - p.transform.position), G.Damp(rate, Time.unscaledDeltaTime));

        static bool Facing(GameMain M, Player p, Enemy e) =>
            Vector3.Dot(G.Fwd(M.camYaw), G.Flat(e.transform.position - p.transform.position).normalized) > 0.8f;   // 유수공격 부채꼴(좌우 45°)보다 조금 좁게

        /// 적 옆으로 구를 방향(벽 쪽이면 반대로)
        Vector3 SideOf(GameMain M, Player p, Enemy e)
        {
            var side = Vector3.Cross(Vector3.up, G.Flat(e.transform.position - p.transform.position).normalized) * linSide;
            linSide = -linSide;
            if (Vector3.Dot(M.D.WallPush(p.transform.position, 3.5f), side) < -0.2f) side = -side;
            return side;
        }

        /// 태엽: 적이 가까우면 정지. 멈춘 동안은 붙어서 빠른 평타를 쓰고, 다 쓰면 회피로 다시 채움(스태미나가 안 듦).
        bool ClockThink(GameMain M, Player p, Enemy near, float nd, float dt)
        {
            if (!Clock.On || near == null) return false;
            bool boss = near is BigFoe;
            if (Clock.CanStop && (Clock.Ready || p.hp <= 4) && nd < (boss ? 4.5f : 3.5f) && near.alerted) { p.botHold = false; p.PressStop(); }
            if (!Clock.Stopped || !Clock.Frozen(near) || nd > 8f) return false;
            p.botHold = false;
            LookAt(M, p, near, 10f);
            var to = G.Flat(near.transform.position - p.transform.position).normalized;
            p.botMove = nd > (boss ? 2.7f : 1.8f) ? new Vector2(to.x, to.z) : Vector2.zero;
            linT -= dt;
            if (linT > 0f || nd > (boss ? 3.4f : 2.5f)) return true;
            if (Clock.loose > 0 || p.empowered) { p.PressAttack(); linT = 0.1f; }
            else if (p.dodgeT <= 0f) { p.PressDodge(SideOf(M, p, near)); linT = 0.25f; }
            return true;
        }

        /// 유수검
        bool FlowThink(GameMain M, Player p, Enemy near, float nd, Enemy threat, float tRemain, float dt)
        {
            if (!Flow.On || near == null) return false;
            linT -= dt;
            var to = G.Flat(near.transform.position - p.transform.position).normalized;
            if (Flow.on)   // 유수: 회피와 유수공격을 번갈아
            {
                p.botHold = false;
                LookAt(M, p, near, 12f);
                p.botMove = nd > 2.2f ? new Vector2(to.x, to.z) : Vector2.zero;
                if (linT > 0f) return true;
                bool soon = threat != null && tRemain < 0.45f;   // 곧 닿을 공격: 긴 찌르기는 미루고, 벤 뒤에는 바로 구름(닿기 직전에 누른 회피는 이어서 나감)
                if (Flow.ripple >= Flow.RIPPLE_MAX && !soon && nd < 6f && Facing(M, p, near)) { p.HoldParry(); linT = 0.3f; }
                else if (Flow.slash && p.stamina < 1f && threat != null && nd >= 7f && p.dodgeT <= 0f) { p.PressAttack(); linT = 0.12f; }   // 벨 적은 없는데 공격이 옴: 허공에라도 휘둘러 회피를 채움
                else if (Flow.slash) { if (nd < 7f && Facing(M, p, near)) { p.PressAttack(); linT = soon ? 0.06f : Random.Range(0.2f, 0.32f); } }
                else if (p.stamina >= 1f && p.dodgeT <= 0f && !(threat != null && tRemain > 0.18f && tRemain < Flow.limit - 0.15f))   // 곧 닿을 공격이 있으면 그 순간에 맞춰 구름
                { p.PressDodge(SideOf(M, p, near)); linT = Random.Range(0.3f, 0.4f); }
                return true;
            }
            if ((Flow.ripple >= Flow.RIPPLE_MAX && nd < 6f || Flow.slash && nd < 7f) && M.HasLos(p.transform.position, near.transform.position))
            {
                if (threat != null && threat.kind == "red" && tRemain < 0.45f) return false;   // 연속 공격의 다음 타가 곧 옴: 먼저 패링하고 벰(충전은 4초 남음)
                LookAt(M, p, near, 12f);
                p.botMove = Vector2.zero; p.botHold = false;
                if (linT > 0f || !Facing(M, p, near)) return true;
                if (Flow.ripple >= Flow.RIPPLE_MAX) p.HoldParry(); else p.PressAttack();
                linT = 0.25f;
                return true;
            }
            // 빨간 공격(수룡이면 노란 강공격도)은 닿기 직전에 회피. 스태미나가 없으면 원래대로 패링.
            if (threat == null || (threat.kind == "yellow" && !M.Resonance) || p.stamina < 1f || p.botHold) return false;
            float d = G.Flat(threat.transform.position - p.transform.position).magnitude;
            if (d > threat.RedR + 0.6f) return false;
            LookAt(M, p, threat, 6f);
            p.botMove = Vector2.zero;
            if (tRemain < 0.15f && p.dodgeT <= 0f)
            {
                p.PressDodge(G.Flat(p.transform.position - threat.transform.position).normalized + SideOf(M, p, threat) * 0.7f);
                linT = Random.Range(0.18f, 0.28f);
            }
            return true;
        }

        /// PTC_STAT 줄에 붙는 태엽 · 유수검 기록
        static string LineageStat(GameMain M)
        {
            if (Clock.On) return $" stop={M.stats["clock_stop"]} held={M.stats["clock_held"]} fast={M.stats["clock_fast"]} wound={M.stats["clock_wound"]} guard={M.stats["clock_guard"]} back={M.stats["clock_back"]} dagger={M.stats["clock_dagger"]} cut={M.stats["clock_cut"]} knifeDmg={M.stats["clock_knife_dmg"]} dial={M.stats["clock_dial"]} dialDmg={M.stats["clock_dial_dmg"]} count={Clock.count}";
            if (Flow.On) return $" evade={M.stats["flow_evade"]} evadeY={M.stats["flow_evade_y"]} in={M.stats["flow_in"]} slash={M.stats["flow_slash"]} stab={M.stats["flow_stab"]} wet={M.stats["flow_wet"]} chain={M.stats["flow_chain"]}";
            return "";
        }
    }
}
