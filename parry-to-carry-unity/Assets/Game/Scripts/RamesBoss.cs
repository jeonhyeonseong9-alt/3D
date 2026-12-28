using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 2-6 보스 태양의 군주 「라메스」: 광장 북쪽 모래에서 솟아오른 거신(몸은 RamesGod). 62m 대검이 광장 전체를 휩쓴다.
    /// 평소에는 때릴 수 없고, 마무리 공격을 패링하면 기절해 앞으로 엎어짐. 그때 얼굴이 이 오브젝트의 위치. 신의 손이 땅에 박힌 동안에도 잠깐 때릴 수 있음.
    /// 지평선 베기 · 천지개벽 · 신의 손 · 왕의 계단 → 50% 태양신 강림(하늘이 열리고 날개가 펼쳐짐) 뒤에 태양의 심판 · 일식 · 천검낙하
    /// → 15%에서 한 번 태양신의 결투. 결투는 RamesDuel.cs.
    public partial class RamesBoss : SandBoss
    {
        static readonly Color GOLD = G.C("ffd45c"), GOLD_D = G.C("d08a1c"), FIRE = G.C("ff8a2c"), DUST = G.C("f6e4bb"), DUST_D = G.C("c9a266");
        public override string Title => "태양의 군주 라메스";
        public override Color TitleCol => GOLD;
        public override Color BarCol => G.C("eeb22e");
        public override Color BarCol2 => G.C("ff7a30");
        protected override float FinalK => 0.15f;
        static Pat[] P => new[] { new Pat("horizon", 3f), new Pat("gravity", 2.3f), new Pat("palm", 2.6f), new Pat("stairs", 2f), new Pat("judge", 2.8f, true), new Pat("eclipse", 2.4f, true), new Pat("rain", 2f, true) };
        protected override Pat[] Pats => P;
        public override float RedR => far ? 99f : 6.4f;
        public override float YellowR => 99f;
        public override Vector3 AimPoint => transform.position + Vector3.up * 1.7f + (stuck ? G.Flat(M.player.transform.position - transform.position).normalized * 2f : Vector3.zero);   // 박힌 대검은 두꺼워서 겉면에

        const float LEAD = 0.34f, LANE = 46f, HALF = 1.7f;
        readonly List<Transform> props = new List<Transform>(); public RamesGod god; bool parked; float actId; Vector3 edge;

        public override void Build(int floor)
        {
            Setup(1960, 1f, 4.3f, 1.45f, 3f); mo = new EnemyModels.GodParts(); var rc = M.D.rooms[0].rect; var n = M.ArenaCenter; edge = new Vector3(Level.HallCenter.x, 0f, Level.HallCenter.z + rc.height * Dungeon.C * 0.5f);
            god = RamesGod.Make(edge, glowMats); CollectMats(god.L.t); CollectMats(god.m.head); vis.gameObject.SetActive(false); keep = 5.2f; speed = 4.6f; Park();
        }

        protected override IEnumerator Run(string id) { far = true; return id == "gravity" ? Gravity() : id == "palm" ? Palm() : id == "stairs" ? Stairs() : id == "judge" ? Judge() : id == "eclipse" ? Eclipse() : id == "rain" ? SwordRain() : Horizon(); }

        protected override void Clean()
        {
            foreach (var x in props) if (x) Destroy(x.gameObject); props.Clear(); actId = -1f; bounced = false; Dark(0f); if (!god || god.Falling) return;
            god.swordTo = 1f; god.given = 0; if (!dead) Park(); if (entered && !god.Down) god.Grab();
        }
        protected override void RestPose() { base.RestPose(); if (!god || god.Falling || god.Down) return; Body(0f, 0f, 0f, 0f); god.Grab(); god.Aim(RamesGod.IDLE, 3.2f); }
        void Body(float bow, float turn, float hip, float step) { god.bowTo = bow; god.turnTo = turn; god.hipTo = hip; god.stepTo = step; }

        /// 주변을 어둡게(0 = 원래대로)
        void Dark(float k) { if (!M) return; M.SetBossMood(k > 0f); if (M.level) M.level.eclTo = k; }

        protected override void Pose(float dt)
        {
            if (!god) return; god.limp = stun > 0f && stunVisible && !god.Down; if (god.limp) god.bowTo = 15f; else if (god.bowTo == 15f) god.bowTo = 0f; if (god.Down && stun <= 0f) god.Wake();
            god.Step(dt); if (god.Landed) { god.Landed = false; Thud(); } if (god.Lying && stun > 0f) Lie(dt); else if (head) { head = false; Park(); }
        }

        // ───────── 맞는 자리: 기절해 엎어졌을 때의 얼굴, 그리고 땅에 박힌 주먹. 그 밖에는 닿지 않음

        bool head, bounced; public override bool OutOfReach => parked;
        public override Vector3 MarkPos => !god ? AimPoint : god.Down ? god.HeadC + Vector3.up * 4f : Vector3.Lerp(god.Heart, god.Face, 0.45f);
        public override float MarkSize => god && god.Down ? 5f : 11f;
        public override bool EasyMark => true;   // 때릴 틈이 짧아 평타만 맞혀도 울림이 터짐(사용자 2026-12-28)
        public override void Echoed(float k) { if (god) god.jolt = Mathf.Max(god.jolt, k); }
        void Park() { parked = true; if (stuck) radius -= THICK; stuck = false; knock = Vector3.zero; cc.enabled = false; transform.position = edge + Vector3.back * 0.6f; }
        void At(Vector3 c) { parked = false; transform.position = new Vector3(c.x, 0f, c.z); cc.enabled = true; }
        public override void TakeDamage(int dmg, Vector3 dir, bool big) { if (parked && !direct) return; base.TakeDamage(dmg, dir, big); knock = Vector3.zero; if (head && big && god) god.jolt = Mathf.Max(god.jolt, 0.45f); }
        public override void RuneHurt(int dmg, Vector3 push, bool strong) { bool was = direct; int h = hp; direct = true; base.RuneHurt(dmg, Vector3.zero, strong); direct = was; if (god && hp < h) god.jolt = Mathf.Max(god.jolt, strong ? 0.6f : 0.35f); }   // 룬은 서 있는 거신의 몸에도 닿음(연출 중은 막힘)
        bool direct; void Hit(int dmg) { direct = true; Direct(dmg); direct = false; }

        /// 기절: 앞으로 엎어져 얼굴이 광장에 떨어짐. t초(엎어지고 일어나는 시간 포함) 동안 얼굴을 마음껏 때릴 수 있음
        void Faint(float t)
        {
            Interrupt(t); knock = Vector3.zero; stunVisible = true; var pp = M.player.transform.position; var h = pp + G.Flat(edge + Vector3.forward * 9f - pp).normalized * 9.4f; h.x = Mathf.Clamp(h.x, edge.x - 11f, edge.x + 11f); h.z = Mathf.Clamp(h.z, edge.z - 18f, edge.z + 1.5f); god.Collapse(h, t); Sfx.Play("roar", 0.5f, -3f);
            if (M.botOn) Debug.Log($"PTC_BOSS faint pat={pat} t={t:0.0}");
        }
        void Thud()
        {
            var h = god.HeadC; Sfx.Play("smash", 0.32f); Sfx.Play("break", 0.45f, -5f); M.AddShake(1f); M.FovKick(0.8f); CartoonFx.FoeCrack(h + Vector3.back * 5f, 8f, 4f); Fx.Ring(h + Vector3.up * 0.2f, DUST, 13f, true);
            for (int i = 0; i < 14; i++) { float a = (i / 13f - 0.5f) * 230f; var c = h + Quaternion.Euler(0, 180f + a, 0) * Vector3.forward * (8.5f + i % 3); CartoonFx.Smoke(c + Vector3.up * 0.5f, 2.6f, DUST, DUST_D); } Fx.Burst(h + Vector3.up * 2f + Vector3.back * 6f, GOLD, 26, 13f, 0.2f, 1f);
        }
        /// 엎어진 몸에서 플레이어와 가장 가까운 겉면(얼굴 · 두 팔 · 손)에 맞는 자리를 둠. 보이는 몸 어디를 때려도 맞음. 얼굴 속으로는 못 들어가게 밀어냄
        void Lie(float dt)
        {
            var h = god.HeadC; var p = M.player; var o = p.transform.position - h; float dx = Mathf.Clamp(o.x, -5f, 5f), z = h.z - 6.2f * Mathf.Sqrt(1f - dx * dx / 72f) + 0.5f; head = true; parked = false; var pp = G.Flat(p.transform.position); var at = new Vector3(h.x + dx, 0f, z); var arm = god.NearArm(pp); Teleport((arm - pp).sqrMagnitude < (at - pp).sqrMagnitude ? new Vector3(arm.x, 0f, arm.z) : at); FaceTo(p.transform.position, dt, 20f);
            var q = new Vector3(o.x, 0f, Mathf.Min(o.z, -1f)); float f = Mathf.Sqrt(q.x * q.x / 74f + q.z * q.z / 52f); if (f < 1f) p.Nudge((q / Mathf.Max(f, 0.15f) - q) * Mathf.Min(1f, dt * 9f)); else if (o.z > -3f && Mathf.Abs(o.x) < 15f) p.Nudge(Vector3.back * dt * 9f);
        }

        /// 태엽 정지 중에도 맞는 자리는 플레이어를 따라감. 굳은 자리에 두면 멈춘 순간 서 있던 곳에서만 맞음(사용자 2026-12-27)
        protected override void FrozenSpot(float dt) { if (!god || dead) return; if (god.Lying && stun > 0f) Lie(dt); else if (stuck) Spot(stuckAt, stuckDir); }
        Vector3 stuckAt, stuckDir;

        protected override void Ghost() { }
        protected override void Die() { bool fell = god; base.Die(); if (fell) { SetGlow("", 0f); god.Fall(); M.LookUp(2.6f, god.HeadC + Vector3.up * 4f); M.AddShake(1f); } }
        protected override void OnDestroy() { base.OnDestroy(); if (god && !god.Falling) Destroy(god.gameObject); }

        // ───────── 대검

        /// 신호가 뜨는 자리: 플레이어와 거신 사이, 늘 눈앞에 보이는 높이
        Vector3 Eye { get { var c = M.player.Chest; return c + (god.Face - c).normalized * 5.4f + Vector3.up * 0.35f; } }
        Vector3 Front => M.player.Chest + G.Flat(god.Heart - M.player.Chest).normalized * 1.5f;
        static float Gx(float px) => Mathf.Clamp(px * 0.6f - 7f, -13f, 5f);   // 내려찍기는 오른손 쪽에서 비스듬히(칼날이 카메라를 뚫지 않게)

        /// 힘을 모으는 자세: 허리를 틀어 두 손을 뒤로 뺌. right = 오른쪽 어깨 뒤, left = 왼쪽 어깨 뒤, down = 오른쪽 어깨 위로 칼을 넘겨 멤
        static RamesGod.Hold WindUp(string st) => st == "left" ? new RamesGod.Hold(13f, 9.5f, -10.5f, -112f, 24f, 285f) : st == "down" ? new RamesGod.Hold(-13f, 14f, -11f, 12f, 122f, 180f) : new RamesGod.Hold(-13f, 9.5f, -10.5f, 112f, 24f, 75f);
        /// 날이 플레이어 앞에 닿는 자세. psi = 플레이어를 바라보는 각도
        RamesGod.Hold HitAt(string st, out float psi)
        {
            var p = M.player.transform.position; float px = p.x - edge.x; var g = st == "down" ? new Vector3(Gx(px), 6.4f, 1.5f) : new Vector3(Mathf.Clamp(px * 0.3f, -6f, 6f) + (st == "left" ? 2f : -2f), 5.2f, 1f); psi = god.PsiTo(p, g); float d = Mathf.Max(G.Flat(p - god.World(g)).magnitude, 9f), b = EnemyModels.BladeEdge(d);
            if (st == "down") return new RamesGod.Hold(g.x, g.y, g.z, psi, -Mathf.Atan2(g.y - b - 1.2f, d) * Mathf.Rad2Deg, 180f);
            float az = Mathf.Atan2(b * 0.8f, d) * Mathf.Rad2Deg; return new RamesGod.Hold(g.x, g.y, g.z, psi + (st == "left" ? -az : az), -Mathf.Atan2(g.y - 1.6f, d) * Mathf.Rad2Deg, st == "left" ? 270f : 90f);
        }

        /// 대검 한 번. right = 서쪽에서 동쪽으로 휩쓸기, left = 반대, down = 하늘에서 내려찍기(붉은 띠 안만 맞음)
        IEnumerator Cut(string mv, string st, float w, float lead = LEAD)
        {
            far = true; kind = "red"; state = "wind"; god.Grab(); Park(); bool down = st == "down", cued = false, go = false; var from = god.cur; var dir = Vector3.back; var foot = edge; var mark = down ? Sign(Telegraph.Kind.Lane, RED) : null; float psi = 0f, s = st == "left" ? 1f : -1f; var wp = WindUp(st); var h = wp;
            float over = !down && Mathf.Abs(from.psi - wp.psi) > 90f ? 62f : 0f, tw = Mathf.Max(w - lead - 0.12f, 0.2f) * 0.84f; bounced = false; Body(down ? -13f : -5f, 0f, down ? 8f : -s * 10f, -2.5f); Sfx.Play("swoosh", 0.36f, -4f);
            for (float tt = 0f; ;)
            {
                tt += dtA; hitLeft = Mathf.Max(w - tt, 0f); float q = Mathf.Min(tt / w, 1f); var hh = HitAt(st, out var ps); if (!down || hitLeft > lead + 0.02f) { h = hh; psi = ps; foot = god.World(new Vector3(h.g.x, 0f, 0f)); dir = G.Flat(M.player.transform.position - foot).normalized; }
                if (down) mark.Lane(foot, dir, LANE, HALF * 2f, q, 0.4f + 0.5f * q);
                if (!cued && hitLeft <= FLARE_LEAD) { cued = true; FlashCue(Eye, "red"); }
                if (hitLeft <= lead + 0.13f) Body(down ? 27f : 15f, 0f, down ? -15f : s * 26f, down ? 6f : 4.5f);   // 골반이 칼보다 먼저 돌아 나감
                if (hitLeft > lead)
                {
                    float k = Mathf.Clamp01(tt / tw), e = 1f - Mathf.Pow(1f - k, 2.3f), x = G.Smooth(Mathf.InverseLerp(tw, w - lead, tt)); var c = RamesGod.Hold.Arc(from, wp, e, e, over); if (down) c.eps += 9f * x; else c.psi -= s * 10f * x; god.Drive(c);   // 다 뺀 뒤에도 조금 더 당김
                }
                else
                {
                    if (!go) { go = true; from = god.cur; Sfx.Play("slash_big", 0.4f); Sfx.Play("swoosh", 0.5f); god.Slash(lead + 0.3f, G.C("ffe6a0")); }
                    float u = 1f - hitLeft / lead; god.Drive(RamesGod.Hold.Arc(from, h, 1f - Mathf.Pow(1f - u, 1.7f), Mathf.Pow(u, 2.1f), 0f));
                }
                SetGlow("red", q * 0.8f + (cued && tt % 0.08f < 0.04f ? 0.5f : 0f)); if (tt >= w) break; yield return null;
            }
            hitLeft = NONE; state = "act"; SetGlow("", 0f); ClearSigns(); hitOk = down ? StrikeLane(mv, foot, dir, LANE, HALF) : StrikeAt(mv, Front, 99f, 99f); bounced = hitOk; var at = god.cur; var p = M.player;
            if (down)
            {
                Sfx.Play("smash", 0.36f); Sfx.Play("break", 0.45f, -5f); M.AddShake(1f); M.FovKick(0.9f); for (int i = 0; i < 9; i++) { var c = foot + dir * (3f + i * 3.6f); if (!M.D.IsFloor(c)) continue; if (i % 2 == 0) CartoonFx.FoeCrack(c, 5.4f, 2.6f); CartoonFx.Smoke(c + Vector3.up * 0.4f, 2.4f, DUST, DUST_D); Fx.Burst(c + Vector3.up * 0.3f, i % 2 == 0 ? GOLD : DUST, 6, 10f, 0.18f, 0.9f); }
                if (hitOk) { Clang(1f); god.Aim(new RamesGod.Hold(at.g.x - 1f, 13f, -6f, at.psi, 58f, 180f), 9f); Body(-9f, 0f, 6f, -2f); } else god.Aim(new RamesGod.Hold(at.g.x, 5.4f, 1.8f, at.psi, at.eps - 3.5f, 180f), 24f);
            }
            else
            {
                M.AddShake(0.6f); M.FovKick(0.55f); for (int i = 0; i < 7; i++) { var c = p.transform.position + Quaternion.Euler(0, (i - 3) * 28f, 0) * G.Flat(foot - p.transform.position).normalized * -3f; CartoonFx.Smoke(c + Vector3.up * 0.2f, 1.3f, DUST, DUST_D); }
                if (hitOk) { Clang(0.8f); god.Aim(new RamesGod.Hold(at.g.x + s * 6f, 8.5f, -4f, at.psi - s * 46f, 34f, at.rho), 9f); Body(-7f, 0f, -s * 12f, -2f); }   // 튕겨 나가며 몸까지 젖혀짐
                else god.Aim(new RamesGod.Hold(-s * 13f, 8f, -9.5f, s * 106f, 14f, at.rho), 10f);   // 반대쪽 어깨까지 휘감음
            }
        }
        /// 큰 베기를 차징 패링(유수검은 회피패링)으로 받아 내면 튕긴 대검이 플레이어 옆 땅에 박혀 t초 동안 때릴 수 있음(사용자 2026-12-27).
        /// 평소에는 닿을 데가 없어서 회전베기로 태엽 정지를 모으거나 유수에 들어갈 틈이 없었음. 패턴의 마지막 베기는 바로 기절하므로 해당 없음.
        bool stuck; public bool SwordStuck => stuck; const float THICK = 0.8f;   // 칼날이 두꺼워서 겉면까지 맞게 넓힘
        IEnumerator Stick(float t = 2f)
        {
            var p = M.player; if (!hitOk || !(p.lastParryCharged || p.lastParryEvade)) yield break;
            yield return Wait(0.12f);
            float px = p.transform.position.x - edge.x, side = px > 3f ? 1f : -1f, tx = Mathf.Clamp(px + side * 4.3f, -20f, 20f); var at = new Vector3(edge.x + tx, 0f, p.transform.position.z); var g = new Vector3(Mathf.Clamp(tx - side * 2.4f, -13f, 5f), 6.4f, 1.5f);   // 칼날이 플레이어 옆을 지나 뒤로 갈수록 바깥으로 벌어짐(카메라를 뚫지 않게)
            float psi = god.PsiTo(at, g), d = Mathf.Max(G.Flat(at - god.World(g)).magnitude, 9f), eps = -Mathf.Atan2(g.y - EnemyModels.BladeEdge(d) - 1.2f, d) * Mathf.Rad2Deg - 3.5f;
            var h = new RamesGod.Hold(g.x, g.y, g.z, psi, eps, 180f); var from = god.cur; Body(20f, 0f, -8f, 5f); Sfx.Play("swoosh", 0.4f, -2f);
            const float DROP = 0.24f; for (float tt = 0f; tt < DROP; tt += dtA) { float u = tt / DROP; god.Drive(RamesGod.Hold.Arc(from, h, G.Smooth(u), u * u, 14f)); yield return null; }
            god.Drive(h); stuck = true; radius += THICK; var f0 = G.Flat(god.World(g)); var dir = (G.Flat(at) - f0).normalized; stuckAt = f0; stuckDir = dir; Spot(f0, dir); var c0 = transform.position;
            Sfx.Play("smash", 0.42f); Sfx.Play("break", 0.5f, -7f); M.AddShake(0.7f); M.FovKick(0.4f); for (int i = -2; i < 4; i++) { var c = c0 + dir * i * 2.6f; if (!M.D.IsFloor(c)) continue; CartoonFx.Smoke(c + Vector3.up * 0.3f, 1.9f, DUST, DUST_D); if (i % 2 == 0) CartoonFx.FoeCrack(c, 4.2f, t); Fx.Burst(c + Vector3.up * 0.3f, GOLD, 6, 9f, 0.14f, 0.7f); }
            if (M.botOn) Debug.Log($"PTC_BOSS stuck pat={pat} t={t:0.0}");
            state = "recover"; hitLeft = NONE;
            for (float tt = 0f; tt < t; tt += dtA)
            {
                Spot(f0, dir); float pullK = Mathf.InverseLerp(t - 0.55f, t, tt); var c = h; c.eps += pullK * 1.6f * Mathf.Abs(Mathf.Sin(tt * 26f)); c.g.y += pullK * 0.4f; god.Drive(c); if (pullK > 0f) { Body(-6f * pullK, 0f, 6f, -2f); if (tt % 0.12f < dtA) CartoonFx.Smoke(transform.position + Vector3.up * 0.2f, 1f, DUST, DUST_D); }   // 뽑으려고 흔듦
                yield return null;
            }
            Park(); Sfx.Play("shing", 0.5f, -4f); god.Aim(new RamesGod.Hold(h.g.x - 1f, 12f, -5f, h.psi, 40f, 180f), 9f);
        }
        /// 맞는 자리: 박힌 칼날을 따라 플레이어와 가장 가까운 곳
        void Spot(Vector3 f0, Vector3 dir) { float l = Mathf.Clamp(Vector3.Dot(G.Flat(M.player.transform.position) - f0, dir), 5f, EnemyModels.BLADE_L * 0.85f); if (parked) At(f0 + dir * l); else Teleport(new Vector3(f0.x + dir.x * l, 0f, f0.z + dir.z * l)); }

        /// 거대한 칼날을 받아 낸 순간
        void Clang(float k)
        {
            var at = M.player.Chest + G.Flat(god.Heart - M.player.Chest).normalized * 1.2f + Vector3.up * 0.3f; CartoonFx.Star(at, 2.6f + k, 0.32f, 11, Fx.C_WHITE, GOLD, GOLD_D); Fx.Burst(at, GOLD, 20, 13f, 0.12f, 0.6f); CartoonFx.GroundStar(M.player.transform.position, 2.4f + k, 0.4f); Sfx.Play("clash", 0.5f); Sfx.Play("bell", 0.7f, -9f); M.HitFeel(0.3f + 0.3f * k, 0.05f + 0.03f * k); god.jolt = 0.4f + 0.3f * k;
        }

        protected override Vector3 Roam(Vector3 v) => Vector3.zero;   // 거신은 걸어 다니지 않음
        IEnumerator Wait(float t, string st = "act") { state = st; hitLeft = NONE; for (float tt = 0f; tt < t; tt += dtA) yield return null; }
        /// 패턴 뒤의 숨 고르기: 두 손으로 대검을 고쳐 쥠
        IEnumerator Breath(float t) { RestPose(); Park(); yield return Wait(t * 0.7f + 0.45f, "recover"); }

        // ───────── 왼손의 공격

        /// 신의 손: 왼손을 등 뒤로 치켜들었다가 온몸을 던져 내려침(노랑). 주먹이 땅에 박혀 잠깐 때릴 수 있음
        IEnumerator Slam(string mv, float w, float R0, bool ring)
        {
            kind = "yellow"; state = "wind"; hitOk = false; bool cued = false; var p = M.player; var c = p.transform.position; var mark = Sign(Telegraph.Kind.Circle, YELLOW); Park(); Sfx.Play("warn_spike", 0.45f, -3f); Sfx.Play("charge", 0.6f, -4f); const float GO = 0.3f; var up = edge + new Vector3(13f, 25f, 9f); god.Aim(new RamesGod.Hold(-13f, 7f, -8f, 96f, 26f, 110f), 5f); Body(-14f, -26f, -8f, -3f);
            for (float tt = 0f; tt < w; tt += dtA)
            {
                hitLeft = w - tt; float q = tt / w; if (hitLeft > 0.42f) c = Vector3.Lerp(c, p.transform.position, G.Damp(9f, dtA)); mark.Circle(c, R0, 1f - (1f - q) * (1f - q), 0.35f + 0.65f * q);
                if (hitLeft > GO) god.Free(up + Vector3.up * 2f * q, Quaternion.Euler(-62f, 176f, 0), q < 0.4f ? EnemyModels.GodHand.CLAW : EnemyModels.GodHand.FIST, 6f);
                else { float u = 1f - hitLeft / GO; Body(32f, 24f, 14f, 6f); god.Free(Vector3.Lerp(up + Vector3.up * 2f, c + new Vector3(0, 2f, 1.4f), Mathf.Pow(u, 1.8f)) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 4f, Quaternion.Euler(Mathf.Lerp(-40f, 44f, u), 180f, 0), EnemyModels.GodHand.FIST, 70f); }
                if (!cued && hitLeft <= FLARE_LEAD) { cued = true; FlashCue(Eye, "yellow"); } SetGlow("yellow", q); M.AddShake(dtA * 0.4f * q); yield return null;
            }
            hitLeft = NONE; state = "act"; SetGlow("", 0f); ClearSigns(); At(c); god.Free(c + new Vector3(0, 1.7f, 1.4f), Quaternion.Euler(44f, 180f, 0), EnemyModels.GodHand.FIST, 70f); SlamFx(c, R0, true, 0.9f); Sfx.Play("smash", 0.36f); M.FovKick(0.8f); M.AddShake(1f); CartoonFx.FoeCrack(c, R0 * 1.3f, 2.4f); for (int i = 0; i < 8; i++) CartoonFx.Smoke(c + Quaternion.Euler(0, i * 45f, 0) * Vector3.forward * R0 * 0.8f + Vector3.up * 0.3f, 1.8f, DUST, DUST_D);
            if (StrikeYellow(mv, c, R0)) { hitOk = true; Clang(1f); Faint(6.6f); yield break; }
            if (ring) { FlashCue(c + Vector3.up * 2.4f, "yellow"); ShockRing.Fire(c, 2f, 13f, 9f, this, 1); }
        }
        /// 손바닥으로 땅을 쓸어 옴(빨강). s = 어느 쪽에서(+ = 동쪽)
        IEnumerator Swipe(string mv, float w, float s)
        {
            far = true; kind = "red"; state = "wind"; bool cued = false; const float GO = 0.27f; var p = M.player; Park(); var a = god.L.t.position; var q0 = Quaternion.LookRotation(new Vector3(0, -0.3f, -1f), Vector3.right * s); Body(20f, -s * 14f, -s * 8f, 4f); Vector3 to = a;
            for (float tt = 0f; tt < w; tt += dtA)
            {
                hitLeft = w - tt; var pp = p.transform.position + new Vector3(0, 2.3f, 1.6f); float k = G.Smooth(Mathf.Clamp01(tt / ((w - GO) * 0.8f))), u = 1f - Mathf.Min(hitLeft / GO, 1f); var far0 = pp + Vector3.right * s * 13.5f; to = u <= 0f ? Vector3.Lerp(a, far0, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 6f : Vector3.Lerp(far0, pp + Vector3.right * s * 2.6f, u * u); if (u > 0f) Body(24f, s * 18f, s * 14f, 6f);
                god.Free(to, q0, EnemyModels.GodHand.OPEN, 40f); if (!cued && hitLeft <= FLARE_LEAD) { cued = true; FlashCue(Eye, "red"); } SetGlow("red", tt / w); yield return null;
            }
            var side = Vector3.right * s; var hit = p.transform.position + side * 2.4f; hitLeft = NONE; state = "act"; SetGlow("", 0f); Sfx.Play("slash_big", 0.6f); CartoonFx.EnemySlash(hit + Vector3.up * 1.3f, G.YawTo(-side), s, 4.6f, true, false); hitOk = StrikeAt(mv, hit, 4.6f, 6.4f); if (hitOk) Clang(0.6f); M.AddShake(0.4f);
            god.Free(hitOk ? to + side * 9f + Vector3.up * 6f : to - side * 15f + Vector3.up * 3f, q0, EnemyModels.GodHand.OPEN, 11f); yield return Wait(0.26f);
        }

        // ───────── 1페이즈

        /// 지평선 베기: 광장 전체를 서에서 동으로 → 동에서 서로 → 하늘에서 한 줄로
        IEnumerator Horizon()
        {
            float k = phase2 ? 0.92f : 1f; yield return Cut("horizon1", "right", 1.5f * k); yield return Stick(); yield return Cut("horizon2", "left", 1.15f * k); yield return Stick(); yield return Cut("horizon3", "down", 1.45f * k); if (hitOk) { yield return Wait(0.35f); Faint(6.4f); yield break; }
            yield return Wait(0.7f); yield return Breath(0.7f);
        }

        /// 천지개벽: 돌과 모래가 떠오르고 하늘까지 솟은 대검이 광장을 둘로 가름. 일반 패링 = 튕겨 냄, 차징 패링 = 칼날이 부서져 긴 틈
        IEnumerator Gravity()
        {
            Park(); god.Grab(); god.swordTo = 1.25f; Sfx.Play("charge", 0.4f); float a0 = Time.time; actId = a0; StartCoroutine(Float(a0, 1.9f)); M.hud.Banner("천지개벽", "", GOLD, 1f); yield return Cut("gravity", "down", 2.3f, 0.3f); actId = -1f; Rift();
            if (hitOk)
            {
                bool ch = M.player.lastParryCharged; if (ch) Shatter(M.player.Chest + Vector3.up * 1.6f); god.swordTo = 1f; yield return Wait(0.35f); Faint(ch ? 9f : 6.8f); yield break;
            }
            yield return Wait(0.8f); god.swordTo = 1f; yield return Breath(0.9f);
        }
        /// 하늘까지 갈라짐: 거신 뒤의 하늘에 세로로 벌어졌다 닫히는 빛의 틈
        void Rift()
        {
            var a = god.World(new Vector3(god.cur.g.x * 0.6f, 0f, -70f)); for (int j = 0; j < 2; j++) { var l = Ray(1f, j == 0 ? G.C("ffb648") : Fx.C_WHITE); l.sharedMaterial.renderQueue = 2900 + j; l.positionCount = 9; l.widthCurve = new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f)); for (int i = 0; i < 9; i++) l.SetPosition(i, a + new Vector3((i % 2 == 0 ? 1.6f : -1.6f) * (i / 8f), i * 20f, j * -0.5f)); l.enabled = true; float w0 = j == 0 ? 11f : 5f; l.widthMultiplier = 0.1f; props.Remove(l.transform); Tw.Run(l.gameObject.AddComponent<Dummy>(), 1.5f, k => { if (l) l.widthMultiplier = w0 * (k < 0.08f ? k / 0.08f : 1f - G.Smooth((k - 0.08f) / 0.92f)); }, () => { if (l) Destroy(l.gameObject); }); }
        }
        /// 떠오르는 돌과 모래(보이기만 함)
        IEnumerator Float(float id, float dur)
        {
            var list = new List<(Transform t, Vector3 a, float h)>(); for (int i = 0; i < 16; i++) { var at = edge + new Vector3(Random.Range(-17f, 17f), -0.6f, Random.Range(-25f, 4f)); float s = Random.Range(0.35f, 1.3f); var b = Toon.Add(M.level.transform, Toon.Box(new Vector3(s, s * 0.7f, s * 0.9f)), Random.value < 0.5f ? G.C("c09468") : G.C("8f6a4a"), at).transform; props.Add(b); b.rotation = Random.rotation; list.Add((b, at, Random.Range(2f, 7.5f))); }
            float t = 0f; while (actId == id && !dead && t < 4f) { if (!Clock.Stopped) { t += Time.deltaTime; foreach (var (b, a, h) in list) if (b) { b.position = a + Vector3.up * h * G.Smooth(Mathf.Clamp01(t / dur)); b.Rotate(20f * Time.deltaTime, 34f * Time.deltaTime, 0f); } } yield return null; }
            float v = 0f; for (float k = 0f; k < 0.7f; k += Time.deltaTime) { v += 30f * Time.deltaTime; foreach (var (b, _, _) in list) if (b) b.position += Vector3.down * v * Time.deltaTime; yield return null; }
            foreach (var (b, _, _) in list) if (b) { props.Remove(b); Destroy(b.gameObject); }
        }
        /// 칼날이 황금 조각으로 부서짐
        void Shatter(Vector3 at)
        {
            god.swordK = 0.25f; Sfx.Play("break", 0.6f); Sfx.Play("shing", 0.6f); CartoonFx.Star(at, 5f, 0.45f, 13, Fx.C_WHITE, GOLD, GOLD_D); var a = god.bladeRoot.position; var b = god.tip.position; for (int i = 0; i < 7; i++) Fx.Burst(Vector3.Lerp(a, b, i / 6f), i % 2 == 1 ? Color.white : GOLD, 16, 14f, 0.32f, 1.1f); Fx.Ring(at, GOLD, 8f);
        }

        /// 신의 손: 내려치기(노랑) → 쓸어 오기(빨강). 2페이즈에는 충격파 고리가 하나 뒤따르고 반대쪽에서 한 번 더 쓸어 옴
        IEnumerator Palm()
        {
            float s = Random.value < 0.5f ? 1f : -1f; yield return Slam("palm1", 1.7f, 4.4f, phase2); if (hitOk) yield break; yield return Rest(1.5f, 0f, null, "recover"); yield return Swipe("palm2", 1.05f, s); if (phase2) yield return Swipe("palm3", 0.95f, -s);
            if (hitOk) { Faint(6.4f); yield break; } yield return Breath(0.5f);
        }

        /// 왕의 계단: 대검을 모래에 꽂으면 거신 쪽부터 집채만 한 칼날이 차례로 솟아 발밑까지 옴 ×4. 패링하면 마지막 칼날이 가슴으로 되돌아감
        IEnumerator Stairs()
        {
            god.Aim(new RamesGod.Hold(-8f, 23f, -6f, 0f, -82f, 180f), 5f); Body(-12f, 0f, 0f, -2f); yield return Wait(0.75f); god.Aim(new RamesGod.Hold(-7f, 8.5f, -1f, 0f, -86f, 180f), 16f); Body(24f, 0f, 0f, 4f); yield return Wait(0.16f); Sfx.Play("smash", 0.4f); M.AddShake(0.8f); for (int i = 0; i < 5; i++) CartoonFx.Smoke(edge + new Vector3(-7f + (i - 2) * 1.8f, 0.3f, 0.6f), 2.2f, DUST, DUST_D);
            var off = new[] { 0f, 5f, -5f, 0f }; var p = M.player; const int N = 6;
            for (int i = 0; i < 4; i++)
            {
                float w = i == 0 ? 1.05f : 0.78f; kind = "red"; state = "wind"; bool cued = false; int up = 0; Transform last = null; var from = Vector3.zero; var at = p.transform.position;
                for (float tt = 0f; tt < w; tt += dtA)
                {
                    hitLeft = w - tt; if (hitLeft > 0.12f) at = p.transform.position;
                    if (!cued && hitLeft <= FLARE_LEAD) { cued = true; from = edge + new Vector3(Mathf.Clamp(at.x - edge.x, -12f, 12f) * 0.5f + off[i], 0, -1.2f); FlashCue(Eye, "red"); }
                    while (cued && up < N && hitLeft <= FLARE_LEAD * (1f - up / (N - 0.6f))) { up++; last = Stair(Vector3.Lerp(from, at, up / (float)N), up == N, Mathf.Lerp(8.5f, 5f, up / (float)N)); }
                    if (last && up == N) last.position = at + Vector3.up * last.position.y; yield return null;
                }
                hitLeft = NONE; state = "act"; bool ok = StrikeAt("stair" + (i + 1), at, 1.7f, 2.9f); CartoonFx.EnemyPop(at + Vector3.up * 0.8f, 1.6f, false); M.AddShake(0.4f); if (ok && last) Return(last);
            }
            yield return Breath(0.9f);
        }
        /// 솟는 칼날 하나(마지막 것은 붉음). 잠시 뒤 가라앉음
        Transform Stair(Vector3 at, bool end, float k)
        {
            var s = new GameObject("stair").transform; props.Add(s); EnemyModels.ShortBlade(s, Toon.Mat(end ? G.C("ff5a5a") : G.C("eea03c"), true, end ? 0.9f : 0.1f)); s.localScale = Vector3.one * k; s.position = at + Vector3.down * k * 0.6f; s.rotation = Quaternion.LookRotation(G.Flat(M.player.transform.position - at + Vector3.back * 0.01f)) * Quaternion.Euler(14f, 90f, 0); Sfx.Play("slash", end ? 0.5f : 0.7f, -6f); Fx.Burst(at + Vector3.up * 0.1f, G.C("e8c890"), 6, 6f, 0.14f, 0.45f); CartoonFx.Smoke(at + Vector3.up * 0.2f, 1.1f, DUST, DUST_D);
            float lo = -k * 0.6f, hi = k * 0.14f; Tw.Run(this, 0.08f, u => { if (s) s.position = new Vector3(s.position.x, Mathf.Lerp(lo, hi, u), s.position.z); }); if (!end) Tw.Run(this, 0.24f, u => { if (s) s.position = at + Vector3.up * Mathf.Lerp(hi, lo, u); }, () => { if (s) { props.Remove(s); Destroy(s.gameObject); } }, 0.45f); else Tw.Run(this, 0.25f, null, () => { if (s && s.position.y < 1.4f) { props.Remove(s); Destroy(s.gameObject); } }, 0.5f);
            return s;
        }
        /// 튕겨 낸 칼날이 거신의 가슴으로 날아가 꽂힘
        void Return(Transform s)
        {
            var a = s.position; var q = s.rotation; props.Remove(s); Tw.Run(s.gameObject.AddComponent<Dummy>(), 0.34f, k => { if (!s) return; var to = god ? god.Heart : a; s.position = Vector3.Lerp(a, to, k * k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 2.5f; s.rotation = Quaternion.Slerp(q, Quaternion.FromToRotation(Vector3.up, (to - a).normalized), k * 3f); }, () => { if (s) Destroy(s.gameObject); if (!dead && god) { Wound(god.Heart, 1f); Hit(Random.Range(10, 15)); } });
        }
        /// 거신의 몸에 되돌려준 공격이 꽂힘
        void Wound(Vector3 at, float k) { CartoonFx.Star(at, 6f * k, 0.36f, 11, Fx.C_WHITE, GOLD, FIRE); Fx.Burst(at, GOLD, 18, 15f, 0.4f, 0.9f); Sfx.Play("smash", 0.7f, -4f); god.jolt = Mathf.Max(god.jolt, 0.7f * k); M.AddShake(0.25f); }

        // ───────── 태양신 강림(50%)

        protected override IEnumerator PhaseTwo()
        {
            Park(); god.Wake(); god.Grab(); god.Aim(new RamesGod.Hold(0f, 9f, -1f, 0f, -88f, 180f), 4f); Body(24f, 0f, 0f, 2f); for (float tt = 0f; tt < 1.1f; tt += dtA) { if (tt % 0.07f < dtA) Fx.Converge(god.Heart, GOLD, 9f); M.AddShake(dtA * 0.9f); yield return null; }
            god.Aim(new RamesGod.Hold(-9.5f, 20f, -9f, 8f, 84f, 180f), 7f); Body(-15f, 0f, 0f, -2f); god.wingTo = 1f; god.bladesTo = 1f; M.LookUp(3.4f, god.Face); Sfx.Play("roar", 0.55f); Sfx.Play("smash", 0.4f); M.AddShake(1f); M.FovKick(1f); CartoonFx.Roar(god.Face, GOLD, FIRE); Fx.Ring(edge + Vector3.up * 0.2f, FIRE, 14f, true); M.hud.Banner("태양신 강림", "하늘이 열리고 칼날이 깨어납니다", GOLD, 2f);
            foreach (var m in god.m.eyes) { m.SetColor("_BaseColor", G.C("ffc24a")); m.SetColor("_EmissionColor", FIRE * 1.2f); } god.m.disc.SetColor("_BaseColor", G.A(G.C("ff9a3c"), 0.42f)); int fell = 0; var c0 = M.ArenaCenter;
            for (float tt = 0f; tt < 2.8f; tt += dtA) { Shader.SetGlobalFloat("_PtcSkyOpen", G.Smooth(Mathf.Clamp01(tt / 2f))); if (tt > fell * 0.13f && fell < 18) { fell++; Debris(c0 + Quaternion.Euler(0, fell * 137f, 0) * Vector3.forward * Random.Range(5f, 15f), Random.Range(0.6f, 1.6f)); } yield return null; }
            Shader.SetGlobalFloat("_PtcSkyOpen", 1f); RestPose();
        }
        /// 무너진 천장 조각(보이기만 함)
        void Debris(Vector3 at, float s)
        {
            var g = Toon.Add(M.level.transform, Toon.Box(new Vector3(s, s * 0.7f, s * 0.9f)), Random.value < 0.5f ? G.C("c09468") : G.C("8f6a4a"), at + Vector3.up * 18f).transform; var q0 = Random.rotation; float spin = Random.Range(-300f, 300f);
            Tw.Run(g.gameObject.AddComponent<Dummy>(), 0.7f, k => { if (g) { g.position = at + Vector3.up * (18f * (1f - k * k) + s * 0.3f); g.rotation = q0 * Quaternion.Euler(spin * k, 0, spin * k * 0.5f); } }, () => { if (!g) return; Sfx.Play("smash", Random.Range(0.7f, 1.1f), -8f); CartoonFx.Smoke(at + Vector3.up * 0.3f, s * 1.5f, DUST, DUST_D); Destroy(g.gameObject, Random.Range(1.5f, 4f)); });
        }

        // ───────── 2페이즈

        /// 태양의 심판: 관의 해가 플레이어를 겨누고 광선을 쏨 ×4. 패링하면 광선이 거신의 얼굴로 되돌아감. 넷을 모두 돌려주면 크게 휘청임
        IEnumerator Judge()
        {
            god.Aim(new RamesGod.Hold(-13f, 7f, -7f, 88f, 30f, 110f), 5f); Body(-6f, 0f, 0f, 0f); god.Free(edge + new Vector3(15f, 23f, 6f), Quaternion.LookRotation(new Vector3(-0.35f, 1f, -0.25f), Vector3.forward), EnemyModels.GodHand.CLAW, 5f); Sfx.Play("charge", 0.7f); var p = M.player; var ws = new[] { 1.6f, 0.95f, 0.8f, 1.1f }; int got = 0;
            var aim = Ray(0.12f, G.A(RED, 0.55f)); var orb = Toon.AddMat(null, Toon.Sphere(1f, 24), Toon.Mat(G.C("fff0b0"), true, 1f), god.Sun).transform; props.Add(orb); var ring = Toon.AddMat(orb, Toon.Torus(1.25f, 1.5f), Toon.Unshaded(FIRE), Vector3.zero, false).transform;
            for (int i = 0; i < 4; i++)
            {
                kind = "red"; state = "wind"; bool cued = false; float w = ws[i]; var mark = Sign(Telegraph.Kind.Circle, RED); var at = p.transform.position;
                for (float tt = 0f; tt < w; tt += dtA)
                {
                    hitLeft = w - tt; float q = tt / w; if (hitLeft > 0.1f) at = p.transform.position; var o = god.Sun + (at - god.Sun).normalized * 1.6f; orb.position = o; orb.localScale = Vector3.one * (0.5f + 1.7f * q * (i == 3 ? 1.5f : 1f)); ring.rotation = Quaternion.LookRotation(at - o) * Quaternion.Euler(90f, 0, 0); aim.enabled = true; aim.SetPosition(0, o); aim.SetPosition(1, at + Vector3.up * 0.8f); aim.widthMultiplier = 0.08f + 0.16f * q; mark.Circle(at, 1.5f, q, 0.6f + 0.4f * q);
                    if (tt % 0.06f < dtA) Fx.Converge(o, GOLD, 4f); if (!cued && hitLeft <= FLARE_LEAD) { cued = true; FlashCue(Eye, "red"); } yield return null;
                }
                hitLeft = NONE; state = "act"; mark.Vanish(); signs.Remove(mark); aim.enabled = false; Beam(god.Sun, at + Vector3.up * 0.7f, i == 3 ? 2.6f : 1.7f, FIRE); Sfx.Play("slash_big", 0.7f); Sfx.Play("smash", 0.9f, -4f); M.AddShake(0.5f); CartoonFx.FoeCrack(at, 2.6f, 1.4f); bool ok = StrikeAt("judge" + (i + 1), at, 1.6f, 2.8f); orb.localScale = Vector3.one * 0.4f;
                if (ok) { got++; int k = i; Clang(0.4f); Beam(p.Chest, god.Face, k == 3 ? 2.8f : 1.8f, Player.SPIN_COL); Wound(god.Face, k == 3 ? 1.3f : 0.9f); Hit(Random.Range(12, 17)); }
            }
            props.Remove(orb); Destroy(orb.gameObject); props.Remove(aim.transform); Destroy(aim.gameObject); if (got == 4) { yield return Wait(0.3f); Faint(7.2f); yield break; }
            yield return Breath(0.9f);
        }
        LineRenderer Ray(float w, Color c) { var l = new GameObject("ray").AddComponent<LineRenderer>(); props.Add(l.transform); l.sharedMaterial = Toon.Unshaded(c); l.positionCount = 2; l.widthMultiplier = w; l.numCapVertices = 6; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; l.enabled = false; return l; }
        /// 굵은 광선 한 줄기(바깥 색 + 하얀 심). 0.3초 동안 가늘어짐
        void Beam(Vector3 a, Vector3 b, float w, Color c)
        {
            foreach (int j in new[] { 0, 1 }) { var l = Ray(w * (j == 0 ? 1f : 0.5f), j == 0 ? c : Fx.C_WHITE); l.sharedMaterial.renderQueue = 3005 + j; l.enabled = true; l.SetPosition(0, a); l.SetPosition(1, b); float w0 = l.widthMultiplier; Tw.Run(l.gameObject.AddComponent<Dummy>(), 0.3f, k => { if (l) l.widthMultiplier = w0 * (1f - k * k); }, () => { if (l) { props.Remove(l.transform); Destroy(l.gameObject); } }); }
            CartoonFx.Star(b, w * 1.6f, 0.28f, 10, Fx.C_WHITE, c, FIRE);
        }

        /// 일식: 등 뒤의 해가 검게 물들고 거신의 눈과 칼날만 빛남. 가로 🔴 → 신의 손 🟡 → 반대 가로 🔴 → 가로 🔴 → 하늘에서 🔴
        IEnumerator Eclipse()
        {
            Dark(1f); Sfx.Play("bell", 0.4f, -2f); M.hud.Banner("일식", "", GOLD, 1f); var sun = BlackSun(); god.Aim(new RamesGod.Hold(-10f, 15f, -10f, 14f, 82f, 180f), 5f); for (float tt = 0f; tt < 1.1f; tt += dtA) { sun.localScale = Vector3.one * 6.4f * G.EaseOutBack(tt / 1.1f); yield return null; }
            yield return Cut("eclipse1", "right", 1.35f); yield return Stick(); yield return Slam("eclipse2", 1.55f, 4.4f, false); if (hitOk) yield break; yield return Rest(0.7f, 0f, null, "recover"); yield return Cut("eclipse3", "left", 1.15f); yield return Stick(); yield return Cut("eclipse4", "right", 0.95f); yield return Stick(); yield return Cut("eclipse5", "down", 1.45f); bool ok = hitOk; Dark(0f);
            if (ok) { yield return Wait(0.35f); Faint(7.6f); yield break; } yield return Wait(0.7f); yield return Breath(0.8f);
        }
        Transform BlackSun()
        {
            var g = new GameObject("blackSun").transform; props.Add(g); g.SetParent(god.m.halo.parent, true); g.position = god.HaloC + Vector3.back * -1.5f; g.rotation = Quaternion.identity; Toon.Add(g, Toon.Sphere(2.1f, 34), G.C("1a1020"), Vector3.zero, false).transform.localScale = new Vector3(1f, 1f, 0.08f); for (int i = 0; i < 2; i++) { var r = Toon.AddMat(g, Toon.Torus(2.12f + i * 0.16f, 2.26f + i * 0.2f, 64, 8), Toon.Unshaded(i == 0 ? G.C("fff0b0") : G.C("ff9a2c")), Vector3.zero, false); r.transform.localRotation = Quaternion.Euler(90f, 0, 0); }
            g.SetParent(null, true); g.gameObject.AddComponent<Follow>().Set(god.m.halo, Vector3.forward * 1.5f); g.localScale = Vector3.zero; return g;
        }

        /// 천검낙하: 하늘에서 거신의 검이 쏟아짐. 붉은 원과 섬광이 있는 다섯 자루만 진짜. 패링하면 거신의 가슴으로 날아감
        IEnumerator SwordRain()
        {
            god.Aim(new RamesGod.Hold(-9.5f, 19f, -9f, 4f, 86f, 180f), 5f); Body(-9f, 0f, 0f, 0f); Sfx.Play("shing", 0.5f); actId = Time.time; StartCoroutine(FakeRain(actId, 5.8f)); var p = M.player; int got = 0;
            for (int i = 0; i < 5; i++)
            {
                float w = i == 0 ? 1.5f : 0.95f; var mark = Sign(Telegraph.Kind.Circle, RED); var at = p.transform.position; var s = new GameObject("skySword").transform; props.Add(s); EnemyModels.ShortBlade(s, Toon.Mat(G.C("ff5a5a"), true, 0.9f)); s.localScale = Vector3.one * 7.5f; s.rotation = Quaternion.Euler(180f, Random.value * 180f, 0); kind = "red"; state = "wind"; bool cued = false;
                for (float tt = 0f; tt < w; tt += dtA)
                {
                    hitLeft = w - tt; if (hitLeft > 0.4f) at = p.transform.position; s.position = at + Vector3.up * (hitLeft > 0.24f ? 12f : 3.4f + 8.6f * (hitLeft / 0.24f)); mark.Circle(at, 1.6f, tt / w, 0.6f + 0.4f * tt / w); if (!cued && hitLeft <= FLARE_LEAD) { cued = true; FlashCue(Eye, "red"); } yield return null;
                }
                hitLeft = NONE; state = "act"; mark.Vanish(); signs.Remove(mark); SlamFx(at, 1.8f, false, 0.5f); bool ok = StrikeAt("rain" + (i + 1), at, 1.6f, 2.8f); if (ok) { got++; Return(s); } else { s.position = at + Vector3.up * 2.6f; Tw.Run(this, 0.3f, k => { if (s) s.localScale = Vector3.one * 7.5f * (1f - k); }, () => { if (s) { props.Remove(s); Destroy(s.gameObject); } }, 0.5f); }
            }
            actId = -1f; if (got == 5) { yield return Wait(0.35f); Faint(6.8f); yield break; }
            yield return Breath(0.9f);
        }
        /// 장식으로 떨어지는 검(판정 없음, 플레이어 둘레 3.4m 안에는 안 떨어짐)
        IEnumerator FakeRain(float id, float dur)
        {
            var mat = Toon.Mat(G.C("b98a3a"), true, 0.02f); float end = Time.time + dur;
            while (Time.time < end && actId == id && !dead && Acting)
            {
                if (!Clock.Stopped)
                {
                    var at = M.player.transform.position + Quaternion.Euler(0, Random.value * 360f, 0) * Vector3.forward * Random.Range(3.6f, 14f);
                    if (M.D.IsFloor(at)) { float z = Random.Range(3.6f, 6f); var s = new GameObject("fakeSword").transform; props.Add(s); EnemyModels.ShortBlade(s, mat); s.localScale = Vector3.one * z; s.rotation = Quaternion.Euler(180f + Random.Range(-12f, 12f), Random.value * 180f, 0); Tw.Run(s.gameObject.AddComponent<Dummy>(), 0.3f, k => { if (s) s.position = at + Vector3.up * (z * 0.42f + 14f * (1f - k)); }, () => { if (!s) return; CartoonFx.Smoke(at + Vector3.up * 0.15f, 0.9f, DUST, DUST_D); Destroy(s.gameObject, 0.9f); }); }
                }
                yield return new WaitForSeconds(0.1f);
            }
        }

        // ───────── 등장

        /// 땅이 울리고 두 손이 광장 끝을 짚은 뒤, 거신이 모래를 쏟으며 솟아오름 → 대검을 뽑아 듦
        protected override IEnumerator Enter()
        {
            state = "scene"; god.gameObject.SetActive(true); Sfx.Play("bell", 0.4f); M.LookUp(4.4f); var lh = edge + new Vector3(11f, 1.6f, -1.2f); god.Free(lh + Vector3.down * 9f, Quaternion.Euler(6f, 176f, 0), EnemyModels.GodHand.CLAW, 7f); god.L.t.position = god.freeP; god.Drive(new RamesGod.Hold(-11f, 2f, -8f, 20f, 80f, 180f));
            for (float tt = 0f; tt < 0.7f; tt += dtA) { M.AddShake(dtA * 1.8f); if (tt % 0.1f < dtA) Dust(3); yield return null; }
            god.Free(lh + Vector3.up * 5f, god.freeQ, EnemyModels.GodHand.CLAW, 14f); yield return Hold(0.26f); god.Free(lh, god.freeQ, EnemyModels.GodHand.ARCH, 30f); yield return Hold(0.12f); Sfx.Play("smash", 0.45f); M.AddShake(0.9f); CartoonFx.FoeCrack(edge + new Vector3(10.5f, 0, -3f), 5f, 3f); for (int i = 0; i < 4; i++) CartoonFx.Smoke(lh + new Vector3((i - 1.5f) * 1.6f, -0.8f, -1.5f), 1.8f, DUST, DUST_D);
            yield return Hold(0.25f); god.riseTo = 0f; Sfx.Play("roar", 0.4f, -2f);
            for (float tt = 0f; tt < 2.3f; tt += dtA) { M.AddShake(dtA * 1.6f); if (tt % 0.09f < dtA) Dust(4); if (tt > 1.1f) { god.Grab(); god.Aim(new RamesGod.Hold(-9.5f, 18f, -9f, 8f, 86f, 180f), 3.4f); god.bowTo = -10f; } yield return null; }
            god.Slash(0.7f, GOLD); god.Aim(new RamesGod.Hold(-13f, 7f, -8f, 104f, 8f, 110f), 7f); Body(6f, 0f, 0f, 3f); Sfx.Play("roar", 0.6f); Sfx.Play("slash_big", 0.4f); M.AddShake(1f); M.FovKick(0.9f); CartoonFx.Roar(god.Face, GOLD, GOLD_D); Fx.Ring(edge + Vector3.up * 0.15f, FIRE, 13f, true); M.hud.Banner("태양의 군주 라메스", "", GOLD, 1.6f); yield return Hold(0.9f); vis.gameObject.SetActive(true); RestPose();
        }
        IEnumerator Hold(float t) { for (float tt = 0f; tt < t; tt += dtA) yield return null; }
        void Dust(int n) { for (int i = 0; i < n; i++) { var at = edge + new Vector3(Random.Range(-14f, 14f), Random.Range(-1f, 1.5f), Random.Range(2f, 14f)); CartoonFx.Smoke(at, Random.Range(2f, 4.2f), DUST, DUST_D); Fx.Burst(at, G.C("e8c890"), 5, 9f, 0.22f, 1f); } }
    }

    /// 다른 물건의 자리를 그대로 따라감(부모의 배율은 안 받음)
    public class Follow : MonoBehaviour { Transform t; Vector3 off; public void Set(Transform a, Vector3 o) { t = a; off = o; } void LateUpdate() { if (t) transform.position = t.position + off; } }
}
