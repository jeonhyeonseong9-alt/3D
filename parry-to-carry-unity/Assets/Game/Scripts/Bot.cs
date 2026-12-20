using UnityEngine;

namespace Ptc
{
    /// 자동 테스트 봇(Godot 판 --test 봇과 같은 생각): 빨간 공격은 패링(세 번에 한 번은 차징 패링),
    /// 노란 공격은 구르기로 피하고, 적이 휘청이거나 강화 평타가 있으면 벱니다.
    /// GameMain.botOn = true 이면 켜집니다. 몇 초마다 PTC_STAT 줄을 콘솔에 남깁니다.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class Bot : MonoBehaviour
    {
        float logT, atkT, deadT;
        int redSeen;
        Goblin chargeTarget, lastSeen;
        public static string Last = "";

        void Update()
        {
            var M = GameMain.I;
            if (M == null || !M.botOn) return;
            var p = M.player;
            float dt = Time.deltaTime;
            logT += Time.unscaledDeltaTime;
            if (logT > 3f)
            {
                logT = 0f;
                Last = $"PTC_STAT floor={GameMain.FloorName(M.floor)} left={M.Remaining} kills={M.stats["kills"]} parry={M.stats["parry"]} charged={M.stats["parry_charged"]} hurt={M.stats["hurt"]} hp={p.hp} state={M.state} fps={1f / Mathf.Max(Time.smoothDeltaTime, 0.0001f) * Time.timeScale:0}";
                Debug.Log(Last);
            }
            if (M.state == "dead")
            {
                p.botMove = Vector2.zero; p.botHold = false;
                deadT += Time.unscaledDeltaTime;
                if (deadT > 3f) { deadT = 0f; Debug.Log("PTC_BOT restart"); M.StartRun(); }
                return;
            }
            deadT = 0f;
            if (M.level == null) return;
            var pp = p.transform.position;
            // 길 찾아 걷기: 준비방 → 문 밖, 적이 남았으면 가장 가까운 적, 다 잡았으면 출구
            Vector3? walkTo = null;
            if (!M.prepDone) walkTo = M.level.doorPos + Vector3.forward * 3f;
            else if (M.state == "cleared") walkTo = M.level.gatePos;
            // 가장 가까운 적 / 공격 준비 중인 적
            Goblin near = null, threat = null, approacher = null;
            float nd = 1e9f, tRemain = 1e9f;
            foreach (var e in M.enemies)
            {
                if (e == null || e.dead) continue;
                float d = G.Flat(e.transform.position - p.transform.position).magnitude;
                if (d < nd) { nd = d; near = e; }
                if (e.hasToken && e.state == "approach") approacher = e;
                if (e.Telegraphing)
                {
                    float r = e.WindDur - e.t;
                    if (r < tRemain) { tRemain = r; threat = e; }
                }
            }
            bool fighting = near != null && near.alerted && nd < 7f && M.HasLos(pp, near.transform.position);
            if (walkTo == null && near != null && !fighting) walkTo = near.transform.position;
            if (walkTo != null && threat == null)
            {
                var dir = M.NavDir(pp, walkTo.Value, UnityEngine.AI.NavMesh.AllAreas);
                p.botMove = new Vector2(dir.x, dir.z);
                M.camYaw = G.LerpAngle(M.camYaw, G.YawTo(dir), G.Damp(3f, Time.unscaledDeltaTime));
                if (p.botHold) p.botHold = false;
                return;
            }
            if (near == null) { p.botMove = Vector2.zero; return; }
            // 카메라를 적 쪽으로 천천히 돌림(사람이 마우스로 보는 것처럼)
            var look = threat ? threat : near;
            float want = G.YawTo(look.transform.position - p.transform.position);
            M.camYaw = G.LerpAngle(M.camYaw, want, G.Damp(4f, Time.unscaledDeltaTime));

            // 이동: 적과 2.2m 정도를 유지하며 살짝 옆걸음
            var to = G.Flat(near.transform.position - p.transform.position);
            Vector3 mv = Vector3.zero;
            if (nd > 2.6f) mv = to.normalized;
            else if (nd < 1.6f) mv = -to.normalized;
            mv += Vector3.Cross(Vector3.up, to.normalized) * 0.35f;
            // 벽에 붙지 않게 살짝 밀어냄(벽에 붙으면 카메라가 막힘)
            mv += M.D.WallPush(pp, 1.6f) * 0.8f;
            p.botMove = new Vector2(mv.x, mv.z) * 0.8f;

            // 세 번에 한 번은 차징 패링: 다음에 들어올 적이 정해지기 직전부터 기를 모았다가(0.6초) 맞기 직전에 뗌
            // (고블린은 들어오자마자 0.65초 만에 베므로, 들어오는 걸 보고 모으기 시작하면 늦음)
            if (approacher != null && approacher != lastSeen)
            {
                lastSeen = approacher;
                redSeen++;
                if (chargeTarget != null && p.botHold) chargeTarget = approacher;
            }
            if (!p.botHold && threat == null && redSeen % 3 == 2)
            {
                foreach (var e in M.enemies)
                    if (e != null && !e.dead && e.state == "wait" && e.atkCd < 0.2f && e.reactT <= 0f && e.stun <= 0f)
                    {
                        chargeTarget = e; p.HoldParry(); p.botHold = true; Debug.Log("PTC_BOT hold");
                        break;
                    }
            }
            if (threat != null)
            {
                float d = G.Flat(threat.transform.position - p.transform.position).magnitude;
                if (threat.kind == "yellow")
                {
                    if (p.botHold) p.botHold = false;
                    if (tRemain < 0.35f && d < 3.4f && p.dodgeT <= 0f)
                        p.PressDodge(G.Flat(p.transform.position - threat.transform.position).normalized);
                    return;
                }
                if (chargeTarget == threat)
                {
                    // 차징 패링을 노린 공격: 손을 뗀 뒤 일반 패링을 또 누르면 차징 판정이 사라지므로 기다림
                    if (p.botHold)
                    {
                    if (tRemain < 0.22f) { p.botHold = false; Debug.Log($"PTC_BOT release chargeT={p.chargeT:0.00} charged={p.charged} tRemain={tRemain:0.00}"); }   // 떼는 순간 차징 패링 판정 0.3초
                    }
                    return;
                }
                // 패링 판정은 누른 뒤 0.12~0.42초: 0.3초 전에 누르면 프레임이 길어도 맞음
                if (tRemain < 0.3f && !p.parryOn && d < 3.6f) p.PressParry();
                return;
            }
            // 기를 모으던 상대가 쓰러지거나 공격을 거두면 손을 뗌
            if (p.botHold && (chargeTarget == null || chargeTarget.dead || chargeTarget.stun > 0f || p.chargeT > 3f)) p.botHold = false;
            if (p.botHold) return;
            // 공격: 강화 평타가 있거나 적이 휘청이면 바로, 아니면 가끔
            atkT -= dt;
            if (nd < 2.6f && atkT <= 0f && (p.empowered || near.stun > 0f || Random.value < 0.02f))
            {
                p.PressAttack();
                atkT = 0.33f;
            }
        }
    }
}
