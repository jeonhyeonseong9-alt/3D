using UnityEngine;

namespace Ptc
{
    /// 자동 테스트 봇(Godot 판 --test 봇과 같은 생각): 빨간 공격은 패링(세 번에 한 번은 차징 패링),
    /// 노란 공격은 구르기로 피하고, 적이 휘청이거나 강화 평타가 있으면 벱니다.
    /// GameMain.botOn = true 이면 켜집니다. 몇 초마다 PTC_STAT 줄을 콘솔에 남깁니다.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class Bot : MonoBehaviour
    {
        float logT, atkT, deadT, realDt = 1f / 60f, worstDt;
        int redSeen;
        Enemy chargeTarget, lastSeen;
        bool actSeen; int actN;   // 보스가 공격을 고르려는 순간을 센 수
        public static string Last = "";

        float mashT;

        /// 녹타 전용 장면(단검비 · 최종 단검비 · 최후의 발악 · 최종 공격). 이 장면이면 true(다른 행동 안 함).
        bool BossSpecial(GameMain M, Player p)
        {
            // 최종 공격: 초당 약 8번 좌클릭(게이지 +0.1, 초당 0.3씩 빠짐 → 약 2초에 가득)
            if (M.finisherOn)
            {
                p.botMove = Vector2.zero; p.botHold = false;
                mashT -= Time.unscaledDeltaTime;
                if (mashT <= 0f) { mashT = Random.Range(0.1f, 0.14f); p.PressAttack(); }
                return true;
            }
            var b = M.boss;
            if (b == null || b.dead) return false;
            // 최후의 발악: 제자리에서 타격 직전에 패링(카메라는 게임이 녹타 쪽으로 돌려 줌)
            if (b.InBarrage)
            {
                p.botMove = Vector2.zero; p.botHold = false;
                float hr = b.HitIn;
                if (hr < 0.24f && hr > 0.02f && (!p.parryOn || p.parryHit)) p.PressParry();
                return true;
            }
            // 최종 단검비: 파란 경고가 뜨면 우클릭을 누르고 버팀 → 피날레 빨간 섬광 뒤 닿기 직전에 뗌
            var f = M.finale;
            if (f != null && !f.done)
            {
                p.botMove = Vector2.zero;
                if (f.phase == "charge" || f.phase == "fire" || f.phase == "dome" || f.phase == "finale")
                {
                    float release = f.hitAt - 0.15f;
                    if (f.t < release)
                    {
                        if (!p.botHold) { p.HoldParry(); p.botHold = true; Debug.Log("PTC_BOT finale hold"); }
                    }
                    else if (p.botHold) { p.botHold = false; Debug.Log($"PTC_BOT finale release charged={p.charged} left={f.hitAt - f.t:0.00}"); }
                }
                return true;
            }
            // 단검비: 노랑 = 닿기 직전에 구르기(회피 무적), 빨강 = 패링
            DaggerRain next = null;
            float tt = float.PositiveInfinity;
            foreach (var r in M.rains)
                if (r != null && r.TimeToHit < tt) { tt = r.TimeToHit; next = r; }
            if (next != null || b.state == "rain")
            {
                // 고리는 따라오므로 도망칠 필요는 없음: 벽에 붙지 않게 투기장 가운데 쪽으로만 천천히
                var toC = G.Flat(M.ArenaCenter - p.transform.position);
                p.botMove = toC.magnitude > 2.5f && tt > 0.5f ? new Vector2(toC.x, toC.z).normalized * 0.6f : Vector2.zero;
                p.botHold = false;
                if (next != null)
                {
                    if (next.kind == "yellow") { if (tt < 0.12f && p.dodgeT <= 0f) p.PressDodge(p.Forward); }
                    else if (tt < 0.25f && (!p.parryOn || p.parryHit)) p.PressParry();
                }
                return true;
            }
            return false;
        }

        /// 로비: 고른 검(잠겼으면 기본 검)의 받침대로 가서 들고 → 각인이 남았으면 고르고 → 북쪽 문으로
        void LobbyWalk(Player p)
        {
            p.botMove = Vector2.zero; p.botHold = false;
            if (M_.Paused || M_.Moving || M_.lobby == null) return;
            string want = M_.botLineage != null && Progress.IsOpen(M_.botLineage) ? M_.botLineage : Progress.D.sword;
            bool todo = Progress.D.sword != want || Progress.Pending(want) > 0;
            var to = todo ? M_.lobby.StandAt(want) : M_.level.gatePos; var d = G.Flat(to - p.transform.position);
            if (todo && d.magnitude < 2.2f) { M_.lobby.Use(want); return; }
            var dir = M_.NavDir(p.transform.position, to);
            p.botMove = new Vector2(dir.x, dir.z);
        }
        static GameMain M_ => GameMain.I;

        void Update()
        {
            var M = GameMain.I;
            if (M == null || !M.botOn) return;
            var p = M.player;
            float dt = Time.deltaTime;
            logT += Time.unscaledDeltaTime;
            realDt = Mathf.Lerp(realDt, Time.unscaledDeltaTime, 0.05f);   // 실제 시간 기준(멈칫 · 슬로우 영향 없음)
            worstDt = Mathf.Max(worstDt, Time.unscaledDeltaTime);
            if (logT > 3f)
            {
                logT = 0f;
                Last = $"PTC_STAT floor={GameMain.FloorName(M.floor)} left={M.Remaining} kills={M.stats["kills"]} parry={M.stats["parry"]} charged={M.stats["parry_charged"]} hurt={M.stats["hurt"]} blocked={M.stats["blocked"]} heavy={M.stats["heavy_parry"]} chests={M.stats["chests"]} bosses={M.stats["bosses"]} lin={M.lineage} engr={M.engr.Count} wave={M.stats["echo_wave"]} shock={M.stats["echo_shock"]} parryShock={M.stats["echo_parry"]} twin={M.stats["echo_twin"]} res={M.stats["echo_res"]} cut={M.stats["echo_cut"]} quake={M.stats["echo_quake"]} bloodAdd={M.stats["blood_add"]} burst={M.stats["blood_burst"]} burstDmg={M.stats["blood_dmg"]} rem={M.stats["blood_rem"]} bres={M.stats["blood_res"]} frenzy={Blood.uses} stack={Blood.stacks} cleave={M.stats["blood_cleave"]} bheal={M.stats["blood_heal"]} spin={M.stats["spin"]}{(M.boss != null && !M.boss.dead ? $" bossHp={M.boss.hp} bossState={M.boss.state} bossBlood={M.boss.blood}" : "")}{LineageStat(M)} hp={p.hp * 0.5f} state={M.state} fps={1f / Mathf.Max(realDt, 0.0001f):0} minFps={1f / Mathf.Max(worstDt, 0.0001f):0}";
                worstDt = 0f;
                Debug.Log(Last);
            }
            if (M.state == "dead")
            {
                p.botMove = Vector2.zero; p.botHold = false;
                deadT += Time.unscaledDeltaTime;
                if (deadT > 3f) { deadT = 0f; Debug.Log("PTC_BOT restart"); if (M.testRun) M.StartRun(); else M.EnterLobby(); }
                return;
            }
            deadT = 0f;
            if (M.level == null) return;
            var pp = p.transform.position;
            if (M.InLobby) { LobbyWalk(p); return; }
            // 길 찾아 걷기: 준비방 → 문 밖, 적이 남았으면 가장 가까운 적, 다 잡았으면 출구
            Vector3? walkTo = null;
            if (!M.prepDone) walkTo = M.level.doorPos + Vector3.forward * 3f;
            else if (M.state == "cleared") walkTo = M.level.HasChest && !M.level.chestOpened ? M.level.chestPos : M.level.gatePos;   // 다 잡으면 상자 → 출구
            // 가장 가까운 적 / 공격 준비 중인 적
            Enemy near = null, threat = null, approacher = null;
            float nd = 1e9f, tRemain = 1e9f;
            foreach (var e in M.enemies)
            {
                if (e == null || e.dead) continue;
                float d = G.Flat(e.transform.position - p.transform.position).magnitude;
                if (d < nd) { nd = d; near = e; }
                if (e.hasToken && e.state == "approach") approacher = e;
                if (e.Telegraphing && (e.Melee || e is BigFoe || e is CatPriest) && (e.state == "wind" || e.state == "charge"))
                {
                    float r = e.HitIn;
                    if (r < tRemain) { tRemain = r; threat = e; }
                }
            }
            I = this;
            if (BlueThink(M, p)) return;
            if (BossSpecial(M, p)) return;
            if (human) HumanPress(M, p);
            if (SandThink(M, p, threat)) return;
            if (ClockThink(M, p, near, nd, dt)) return;
            if (p.FlowSwing || Flow.Evading(p)) return;   // 유수공격을 휘두르거나 회피패링을 기다리는 짧은 동안에 패링을 누르면 제 공격이 끊김
            // 원거리 위협: 날아오는 화살(빨강 = 패링, 노랑 = 구르기), 검기 띠(띠 밖으로 비켜서고, 가까우면 옆으로 구르기)
            if (Projectiles(M, p) && threat == null) return;
            if (FlowThink(M, p, near, nd, threat, tRemain, dt)) return;
            bool away = near is BigFoe bo && bo.OutOfReach; bool fighting = away || near != null && near.alerted && nd < 7f && M.HasLos(pp, near.transform.position);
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
            float far = near is BigFoe ? 3.2f : 2.6f, close = near is BigFoe ? 2.3f : 1.6f;   // 보스는 몸이 커서 조금 더 떨어져 섬
            if (nd > far) mv = to.normalized;
            else if (nd < close) mv = -to.normalized;
            if (away) { var home = G.Flat(M.ArenaCenter - pp); mv = home.magnitude > 3f ? home.normalized : Vector3.zero; } else   // 지금은 못 때리는 거신: 광장 가운데서 기다림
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
            if (!human && !p.botHold && threat == null && !Flow.On && (Clock.On ? redSeen % 3 != 0 : redSeen % 3 == 2))   // 태엽은 정지를 모으려고 세 번에 두 번
            {
                foreach (var e in M.enemies)
                    if (e != null && !e.dead && e.state == "wait" && (e is Goblin gb && gb.atkCd < 0.2f || e is SandMob sm && sm.Melee && sm.engaged && sm.atkCd < 0.2f) && e.reactT <= 0f && e.stun <= 0f)
                    {
                        chargeTarget = e; p.HoldParry(); p.botHold = true; Debug.Log("PTC_BOT hold");
                        break;
                    }
            }
            // 보스가 공격을 고르기 직전에 미리 차징을 쥠: 태엽은 정지가 모일 때까지 늘, 메아리 · 혈인은 세 번에 두 번
            if (near is BigFoe bq && bq.AboutToAct) { if (!actSeen) { actSeen = true; actN++; } } else actSeen = false;
            if (!human && !p.botHold && threat == null && actSeen && !Flow.On && (Clock.On ? !Clock.Ready : actN % 3 != 0)) { chargeTarget = near; p.HoldParry(); p.botHold = true; Debug.Log("PTC_BOT hold boss"); }
            if (threat != null && human) return;   // 사람 모드: 누르는 건 HumanPress가 함
            if (threat != null)
            {
                float d = G.Flat(threat.transform.position - p.transform.position).magnitude;
                float spinR = threat.YellowR;   // 녹타의 회전 베기는 반지름 3.6m
                if (threat.kind == "yellow")
                {
                    // 회심의 방패 + 다 모은 차징: 노란 공격도 차징 패링으로 받아침
                    // (아직 다 안 모였어도 맞기 전에 다 모이면 계속 쥐고 있음)
                    bool willCharge = p.charged || p.chargeT + tRemain - 0.22f >= Player.CHARGE_T;
                    if (M.HasRelic(Relics.CRIT_SHIELD) && p.botHold && willCharge && d < spinR)
                    {
                        p.botMove = Vector2.zero;
                        if (tRemain < 0.22f) { p.botHold = false; Debug.Log($"PTC_BOT heavy release charged={p.charged} d={d:0.0}"); }
                        return;
                    }
                    if (p.botHold) p.botHold = false;
                    if (M.HasRelic(Relics.CRIT_SHIELD) && p.ChargedActive) { p.botMove = Vector2.zero; return; }   // 방금 뗀 차징 패링 판정 중: 구르면 판정이 사라짐
                    if (p.stamina < 1f && d < spinR + 0.8f)   // 회피가 없으면 걸어서 물러남
                    {
                        var back = G.Flat(p.transform.position - threat.transform.position).normalized;
                        p.botMove = new Vector2(back.x, back.z);
                    }
                    if (tRemain < 0.35f && d < spinR && p.dodgeT <= 0f)
                        p.PressDodge(G.Flat(p.transform.position - threat.transform.position).normalized);
                    return;
                }
                if (chargeTarget == threat && p.botHold)
                {
                    // 차징 패링을 노린 공격: 맞기 직전에 뗌(떼는 순간 차징 패링 판정 0.3초)
                    if (tRemain < 0.22f) { p.botHold = false; Debug.Log($"PTC_BOT release chargeT={p.chargeT:0.00} charged={p.charged} tRemain={tRemain:0.00}"); }
                    return;
                }
                if (chargeTarget == threat) chargeTarget = null;
                if (p.ChargedActive) return;   // 차징 패링 판정 중에 일반 패링을 누르면 그 판정이 사라짐
                // 패링 판정은 누른 뒤 0.12~0.42초: 0.3초 전에 누르면 프레임이 길어도 맞음
                // 기를 모으는 중이면 맞기 직전에 떼기만 하면 됨(다 모였으면 차징 패링, 아니면 그 순간 일반 패링)
                if (p.botHold) { if (tRemain < 0.22f) p.botHold = false; return; }
                if (tRemain < 0.3f && (!p.parryOn || p.parryHit) && d < threat.RedR) p.PressParry();   // 적마다 닿는 거리가 다름(보스 5.5m, 돌진은 거리 무관)
                return;
            }
            // 기를 모으던 상대가 쓰러지거나 공격을 거두면 손을 뗌
            if (p.botHold && (chargeTarget == null || chargeTarget.dead || chargeTarget.stun > 0f || p.chargeT > 3f)) p.botHold = false;
            if (p.botHold) return;
            // 공격: 강화 평타가 있거나 적이 휘청이면 바로, 아니면 가끔
            atkT -= dt;
            // 보스: 공격 뒤 숨 고르기 · 투척 뒤 · 어질어질할 때가 반격 기회
            bool bossOpen = near is BigFoe bs && (bs.state == "recover" || bs.state == "aftercast");
            if (!away && nd < (near is BigFoe ? 3.6f : 2.6f) && atkT <= 0f && (p.empowered || near.stun > 0f || bossOpen || Random.value < 0.02f))
            {
                p.PressAttack();
                atkT = 0.33f;
            }
        }
        /// 화살 · 검기에 대응했으면 true
        bool Projectiles(GameMain M, Player p)
        {
            var chest = p.Chest;
            foreach (var a in M.arrows)
            {
                if (a == null || a.deflected) continue;
                var rel = chest - a.transform.position;
                float closing = Vector3.Dot(a.vel.normalized, rel);
                if (closing <= 0f) continue;
                float miss = (rel - a.vel.normalized * closing).magnitude;
                if (miss > 1.2f) continue;
                float tHit = (closing - Arrow.PARRY_R) / a.spd;   // 패링 판정 거리에 닿기까지
                if (!a.yellow)
                {
                    if (Flow.On && p.stamina >= 1f && !p.botHold)   // 유수검: 화살도 회피패링
                    {
                        if (tHit < 0.1f && p.dodgeT <= 0f) p.PressDodge(Vector3.Cross(Vector3.up, G.Flat(a.vel).normalized));
                    }
                    else if (tHit < 0.22f && p.botHold) p.botHold = false;
                    else if (tHit < 0.22f && (!p.parryOn || p.parryHit)) p.PressParry();
                }
                else if (M.HasRelic(Relics.CRIT_SHIELD) && p.botHold && p.charged)
                {
                    if (tHit < 0.22f) p.botHold = false;
                }
                else if (closing / a.spd < 0.3f && p.dodgeT <= 0f)
                {
                    if (p.botHold) p.botHold = false;
                    var side = Vector3.Cross(Vector3.up, G.Flat(a.vel).normalized);
                    p.PressDodge(side);
                }
                if (a.yellow && tHit < 0.6f) return true;
            }
            foreach (var e in M.enemies)
            {
                if (e is TwinGoblin tw && !tw.dead && tw.state == "wave")
                {
                    var o = G.Flat(p.transform.position - tw.transform.position);
                    float along = Vector3.Dot(o, tw.WaveDir);
                    var sideV = o - tw.WaveDir * along;
                    if (along > 0f && sideV.magnitude < SwordWave.LANE_W * 0.5f + 0.8f)
                    {
                        var away = sideV.magnitude > 0.05f ? sideV.normalized : Vector3.Cross(Vector3.up, tw.WaveDir);
                        p.botMove = new Vector2(away.x, away.z);   // 띠 밖으로 비켜섬
                        if (tw.HitIn < 0.2f && p.dodgeT <= 0f) p.PressDodge(away);
                        return true;
                    }
                }
            }
            foreach (var w in M.waves)
            {
                if (w == null || w.reflected) continue;
                var o = G.Flat(p.transform.position - w.transform.position);
                float along = Vector3.Dot(o, w.dir);
                var sideV = o - w.dir * along;
                if (along > 0f && along < SwordWave.SPEED * 0.3f && sideV.magnitude < SwordWave.LANE_W * 0.5f + 0.6f && p.dodgeT <= 0f)
                {
                    var away = sideV.magnitude > 0.05f ? sideV.normalized : Vector3.Cross(Vector3.up, w.dir);
                    p.PressDodge(away);
                    return true;
                }
            }
            return false;
        }
    }
}
