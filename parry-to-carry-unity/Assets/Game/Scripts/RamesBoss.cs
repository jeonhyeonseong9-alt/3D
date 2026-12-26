using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 2-6 보스 태양의 군주 「라메스」: 광장 북쪽 모래에서 솟아오른 거신(몸은 RamesGod). 36m 대검이 광장 전체를 휩쓴다.
    /// 플레이어가 때리는 몸(이 오브젝트의 위치)은 땅에 내려온 왼손. 대검은 어디에 있어도 닿으므로 패링하거나 구르는 수밖에 없음.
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
        public override Vector3 AimPoint => transform.position + Vector3.up * 1.7f;

        const float LEAD = 0.34f, LANE = 46f, HALF = 1.7f;
        readonly List<Transform> props = new List<Transform>(); public RamesGod god; bool parked; float actId; Vector3 edge;

        public override void Build(int floor)
        {
            Setup(1960, 1f, 4.3f, 1.45f, 3f); mo = new EnemyModels.GodParts(); var rc = M.D.rooms[0].rect; var n = M.ArenaCenter; edge = new Vector3(Level.HallCenter.x, 0f, Level.HallCenter.z + rc.height * Dungeon.C * 0.5f);
            god = RamesGod.Make(edge, glowMats); god.follow = transform; CollectMats(god.L.t); vis.gameObject.SetActive(false); keep = 5.2f; speed = 4.6f; Park();
        }

        protected override IEnumerator Run(string id) { far = true; return id == "gravity" ? Gravity() : id == "palm" ? Palm() : id == "stairs" ? Stairs() : id == "judge" ? Judge() : id == "eclipse" ? Eclipse() : id == "rain" ? SwordRain() : Horizon(); }

        protected override void Clean()
        {
            foreach (var x in props) if (x) Destroy(x.gameObject); props.Clear(); actId = -1f; Dark(0f); if (!god || god.Falling) return;
            god.swordTo = 1f; god.given = 0; god.shiver = 0f; if (!dead && entered) Land();
        }
        protected override void RestPose() { base.RestPose(); if (!god || god.Falling) return; god.bowTo = 0f; god.turnTo = 0f; god.Aim(RamesGod.IDLE, 3.2f); }

        /// 주변을 어둡게(0 = 원래대로)
        void Dark(float k) { if (!M) return; M.SetBossMood(k > 0f); if (M.level) M.level.eclTo = k; }

        protected override void Pose(float dt)
        {
            if (!god) return; god.limp = stun > 0f && stunVisible; god.shiver = god.limp ? 0.35f : 0f; if (god.limp) { god.bowTo = 17f; god.L.Pose(EnemyModels.GodHand.LIMP); } else if (god.mode == RamesGod.Mode.Body && god.bowTo == 17f) { god.bowTo = 0f; god.L.Pose(EnemyModels.GodHand.ARCH); }
            god.sideTo = Mathf.Clamp((M.player.transform.position.x - edge.x) * 0.35f, -5f, 5f); god.Step(dt);
        }

        // ───────── 왼손: 땅에 내려와 있을 때만 때릴 수 있음

        /// 왼손을 땅에서 거둠(공격이나 두 손 쥐기에 씀). 맞는 자리는 광장 끝으로 치워 둠
        void Park() { parked = true; knock = Vector3.zero; cc.enabled = false; transform.position = edge + Vector3.back * 0.6f; }
        /// 왼손이 다시 내려옴
        void Land(float dist = 5.5f)
        {
            if (!parked) { god.Down(); return; } At(M.OnNav(Spot(dist), edge + Vector3.back * 5f)); god.Down();
        }
        void At(Vector3 c) { parked = false; transform.position = new Vector3(c.x, 0f, c.z); cc.enabled = true; }
        public override void TakeDamage(int dmg, Vector3 dir, bool big) { if (parked && !direct) return; base.TakeDamage(dmg, dir, big); }
        bool direct; void Hit(int dmg) { direct = true; Direct(dmg); direct = false; }

        protected override void Ghost() { }
        protected override void Die() { bool fell = god; base.Die(); if (fell) { SetGlow("", 0f); god.Fall(); M.LookUp(4.2f, god.Face); M.AddShake(1f); } }
        protected override void OnDestroy() { base.OnDestroy(); if (god && !god.Falling) Destroy(god.gameObject); }

        // ───────── 대검

        /// 신호가 뜨는 자리: 플레이어와 거신 사이, 늘 눈앞에 보이는 높이
        Vector3 Eye { get { var c = M.player.Chest; return c + (god.Face - c).normalized * 5.4f + Vector3.up * 0.35f; } }
        Vector3 Front => M.player.Chest + G.Flat(god.Heart - M.player.Chest).normalized * 1.5f;
        static float Gx(float px) => Mathf.Clamp(px * 0.6f - 7.5f, -14f, 6f);   // 내려찍기는 오른손 쪽에서 비스듬히(칼날이 카메라를 뚫지 않게)

        RamesGod.Hold WindUp(string st, float psi)
        {
            float px = M.player.transform.position.x - edge.x;
            switch (st) { case "left": return new RamesGod.Hold(9f, 4.6f, 0.5f, -100f, 12f, 270f); case "down": return new RamesGod.Hold(-9.5f, 21f, -5f, psi * 0.5f, 104f, 180f); default: return new RamesGod.Hold(-10f, 4.6f, 0.5f, 100f, 12f, 90f); }
        }
        /// 칼날이 플레이어의 가슴 높이를 지나는 자세
        RamesGod.Hold HitAt(string st, out float psi)
        {
            var p = M.player.transform.position; float px = p.x - edge.x; var g = st == "down" ? new Vector3(Gx(px), 2.3f, 0f) : new Vector3(Mathf.Clamp(px * 0.3f + (st == "left" ? 2.5f : -2.5f), -9f, 9f), 1.9f, 0.4f); psi = god.PsiTo(p, g); float d = G.Flat(p - god.World(g)).magnitude;
            return new RamesGod.Hold(g.x, g.y, g.z, psi, st == "down" ? -Mathf.Atan2(g.y - 0.5f, 34f) * Mathf.Rad2Deg : -Mathf.Atan2(g.y - 1.25f, Mathf.Max(d, 12f)) * Mathf.Rad2Deg, st == "left" ? 270f : st == "down" ? 180f : 90f);
        }

        /// 대검 한 번. right = 서쪽에서 동쪽으로 휩쓸기, left = 반대, down = 하늘에서 내려찍기(붉은 띠 안만 맞음)
        IEnumerator Cut(string mv, string st, float w, float lead = LEAD)
        {
            far = true; kind = "red"; state = "wind"; bool down = st == "down", cued = false, go = false; var from = god.cur; var dir = Vector3.back; var foot = edge; var mark = down ? Sign(Telegraph.Kind.Lane, RED) : null; float psi = 0f; god.turnTo = st == "left" ? 26f : down ? 0f : -26f; god.bowTo = down ? -9f : 0f; god.Aim(WindUp(st, god.PsiTo(M.player.transform.position, new Vector3(Gx(M.player.transform.position.x - edge.x), 0, 0))), w < 0.9f ? 11f : 5.5f); Sfx.Play("swoosh", 0.42f, -4f);
            for (float tt = 0f; ;)
            {
                tt += dtA; hitLeft = Mathf.Max(w - tt, 0f); float q = Mathf.Min(tt / w, 1f); var h = HitAt(st, out var ps); if (!down || hitLeft > lead + 0.02f) { psi = ps; foot = god.World(new Vector3(h.g.x, 0f, 0f)); dir = G.Flat(M.player.transform.position - foot).normalized; }
                if (down) { h.psi = psi; if (!go) god.to = WindUp(st, psi); mark.Lane(foot, dir, LANE, HALF * 2f, q, 0.4f + 0.5f * q); }
                if (!cued && hitLeft <= FLARE_LEAD) { cued = true; FlashCue(Eye, "red"); }
                if (hitLeft <= lead)
                {
                    if (!go) { go = true; from = god.cur; Sfx.Play("slash_big", 0.45f); Sfx.Play("swoosh", 0.55f); god.Slash(lead + 0.2f, G.C("ffe6a0")); god.turnTo = st == "left" ? -24f : down ? 0f : 24f; god.bowTo = down ? 20f : 9f; }
                    float u = 1f - hitLeft / lead; var c = RamesGod.Hold.Lerp(from, h, u * u * (0.55f + 0.45f * u)); c.g = Vector3.Lerp(from.g, h.g, G.Smooth(u)); god.Drive(c);
                }
                SetGlow("red", q * 0.8f + (cued && tt % 0.08f < 0.04f ? 0.5f : 0f)); Hover(); if (tt >= w) break; yield return null;
            }
            hitLeft = NONE; state = "act"; SetGlow("", 0f); ClearSigns(); hitOk = down ? StrikeLane(mv, foot, dir, LANE, HALF) : StrikeAt(mv, Front, 99f, 99f); var at = god.cur; var p = M.player;
            if (down)
            {
                Sfx.Play("smash", 0.42f); Sfx.Play("break", 0.5f, -5f); M.AddShake(1f); M.FovKick(0.8f); for (int i = 0; i < 9; i++) { var c = foot + dir * (3f + i * 3.6f); if (!M.D.IsFloor(c)) continue; if (i % 2 == 0) CartoonFx.FoeCrack(c, 4.6f, 2.4f); CartoonFx.Smoke(c + Vector3.up * 0.4f, 1.9f, DUST, DUST_D); Fx.Burst(c + Vector3.up * 0.3f, i % 2 == 0 ? GOLD : DUST, 6, 9f, 0.16f, 0.9f); }
                if (hitOk) Clang(1f); god.Aim(hitOk ? new RamesGod.Hold(at.g.x, 9f, -1f, at.psi, 48f, 180f) : at, hitOk ? 9f : 20f);
            }
            else
            {
                float s = st == "left" ? 1f : -1f; M.AddShake(0.45f); M.FovKick(0.4f); for (int i = 0; i < 5; i++) { var c = p.transform.position + Quaternion.Euler(0, (i - 2) * 34f, 0) * G.Flat(foot - p.transform.position).normalized * -2.6f; CartoonFx.Smoke(c + Vector3.up * 0.2f, 1f, DUST, DUST_D); }
                if (hitOk) { Clang(0.7f); god.Aim(new RamesGod.Hold(at.g.x, 4.2f, 0.2f, at.psi - s * 42f, 14f, at.rho), 9f); }   // 튕겨 나감
                else god.Aim(new RamesGod.Hold(at.g.x + s * -4f, 3f, 0.4f, s * 78f, 5f, at.rho), 13f);
            }
        }
        /// 거대한 칼날을 받아 낸 순간
        void Clang(float k)
        {
            var at = M.player.Chest + G.Flat(god.Heart - M.player.Chest).normalized * 1.2f + Vector3.up * 0.3f; CartoonFx.Star(at, 2.6f + k, 0.32f, 11, Fx.C_WHITE, GOLD, GOLD_D); Fx.Burst(at, GOLD, 20, 13f, 0.12f, 0.6f); CartoonFx.GroundStar(M.player.transform.position, 2.4f + k, 0.4f); Sfx.Play("clash", 0.5f); Sfx.Play("bell", 0.7f, -9f); M.HitFeel(0.3f + 0.3f * k, 0.05f + 0.03f * k); god.jolt = 0.4f + 0.3f * k;
        }

        /// 왼손이 머물 자리: 플레이어와 거신 사이. 그래서 손을 보면 거신이 함께 보임
        Vector3 Spot(float dist)
        {
            var pp = M.player.transform.position; var c = pp + G.Flat(edge + Vector3.forward * 6f - pp).normalized * dist; if (pp.z > edge.z - NORTH - dist * 0.6f) { c = pp + new Vector3(pp.x > edge.x ? -dist : dist, 0f, 0.6f); c.z = Mathf.Min(c.z, edge.z - 3.4f); }   // 플레이어가 거신의 발치까지 오면 손은 옆으로(카메라 앞을 가리지 않게)
            return c;
        }
        protected override Vector3 Roam(Vector3 v) 
        {
            // 가까이 있고 거신 쪽이면 물러나지 않고 버팀(때리러 온 플레이어를 피해 달아나지 않게)
            var a = -ToPlayer; float d = a.magnitude; var g = G.Flat(edge + Vector3.forward * 6f - M.player.transform.position).normalized; bool ok = d < keep + 1.6f && d > 2f && Vector3.Dot(a / d, g) > 0.25f; if (ok) settle = 0.25f; else settle -= dtA;
            return ok || settle > 0f ? Vector3.zero : Vector3.ClampMagnitude(G.Flat(Spot(keep) - transform.position) * 2.2f, 7f);
        }
        float settle; const float NORTH = 8.5f;
        void Hover() { if (parked) return; FaceTo(M.player.transform.position, dtA, 8f); Move(Roam(Vector3.zero)); }
        IEnumerator Wait(float t, string st = "act") { state = st; hitLeft = NONE; for (float tt = 0f; tt < t; tt += dtA) { Hover(); yield return null; } }
        /// 패턴 뒤의 틈: 왼손이 가만히 멈춰 있음
        IEnumerator Breath(float t) { RestPose(); Land(4.2f); yield return Rest(t + 0.9f); }

        // ───────── 왼손의 공격

        /// 신의 손: 하늘로 치솟아 그림자가 따라오다 내려침(노랑). 손이 땅에 박혀 틈이 생김
        IEnumerator Slam(string mv, float w, float R0, bool ring)
        {
            kind = "yellow"; state = "wind"; hitOk = false; bool cued = false; var p = M.player; var c = p.transform.position; var a = god.L.t.position; var mark = Sign(Telegraph.Kind.Circle, YELLOW); Park(); Sfx.Play("warn_spike", 0.45f, -3f); Sfx.Play("charge", 0.6f, -4f); var down = Quaternion.Euler(8f, 180f, 0); god.bowTo = -6f; god.turnTo = -10f;
            for (float tt = 0f; tt < w; tt += dtA)
            {
                hitLeft = w - tt; float q = tt / w; if (hitLeft > 0.42f) c = Vector3.Lerp(c, p.transform.position, G.Damp(9f, dtA)); float y = hitLeft > 0.2f ? Mathf.Lerp(a.y, 13.5f, G.Smooth(Mathf.Clamp01(tt / (w * 0.5f)))) : Mathf.Lerp(1.3f, 13.5f, Mathf.Pow(hitLeft / 0.2f, 0.7f));
                god.Free(c + Vector3.up * y + Vector3.forward * (hitLeft > 0.2f ? 1.6f : 1.2f), down, hitLeft > w * 0.45f ? EnemyModels.GodHand.CLAW : EnemyModels.GodHand.FIST, hitLeft > 0.2f ? 7f : 60f); mark.Circle(c, R0, 1f - (1f - q) * (1f - q), 0.35f + 0.65f * q); if (hitLeft <= 0.2f) god.bowTo = 14f;
                if (!cued && hitLeft <= FLARE_LEAD) { cued = true; FlashCue(Eye, "yellow"); } SetGlow("yellow", q); M.AddShake(dtA * 0.4f * q); yield return null;
            }
            hitLeft = NONE; state = "act"; SetGlow("", 0f); ClearSigns(); At(c); god.Free(c + Vector3.up * 1.15f + Vector3.forward * 1.2f, down, EnemyModels.GodHand.FIST, 60f); SlamFx(c, R0, true, 0.9f); Sfx.Play("smash", 0.4f); M.FovKick(0.7f); CartoonFx.FoeCrack(c, R0 * 1.25f, 2.4f); for (int i = 0; i < 8; i++) CartoonFx.Smoke(c + Quaternion.Euler(0, i * 45f, 0) * Vector3.forward * R0 * 0.8f + Vector3.up * 0.3f, 1.6f, DUST, DUST_D);
            if (StrikeYellow(mv, c, R0)) { hitOk = true; Clang(1f); Dizzy(3f, 7f); yield break; }
            if (ring) { FlashCue(c + Vector3.up * 2.4f, "yellow"); ShockRing.Fire(c, 2f, 13f, 9f, this, 1); }
        }
        /// 손등으로 땅을 쓸어 옴(빨강). s = 어느 쪽에서
        IEnumerator Swipe(string mv, float w, float s)
        {
            far = true; kind = "red"; state = "wind"; bool cued = false; var p = M.player; var side = Vector3.right * s; Land(); god.L.Pose(EnemyModels.GodHand.OPEN); var q0 = Quaternion.Euler(0, s > 0 ? 200f : 160f, -s * 74f);
            for (float tt = 0f; tt < w; tt += dtA)
            {
                hitLeft = w - tt; var to = p.transform.position + side * (hitLeft > 0.24f ? 7.6f : 1.9f); var v = Vector3.ClampMagnitude(G.Flat(to - transform.position) / Mathf.Max(hitLeft > 0.24f ? hitLeft - 0.24f : hitLeft, 0.04f), 40f); FaceTo(p.transform.position, dtA, 14f); Move(v); god.Free(transform.position + Vector3.up * 1.7f + Vector3.forward * 1.4f, q0, EnemyModels.GodHand.OPEN, 22f);
                if (!cued && hitLeft <= FLARE_LEAD) { cued = true; FlashCue(transform.position + Vector3.up * 3f, "red"); } SetGlow("red", tt / w); yield return null;
            }
            hitLeft = NONE; state = "act"; SetGlow("", 0f); Sfx.Play("slash_big", 0.6f); CartoonFx.EnemySlash(transform.position + Vector3.up * 1.3f, G.YawTo(-side), s, 4.6f, true, false); hitOk = StrikeAt(mv, transform.position, 4.6f, 6.4f); if (hitOk) { Clang(0.5f); knock = side * 9f; } else knock = -side * 13f; yield return Rest(0.18f, 0f, null, "act"); god.Down();
        }

        // ───────── 1페이즈

        /// 지평선 베기: 광장 전체를 서에서 동으로 → 동에서 서로 → 하늘에서 한 줄로
        IEnumerator Horizon()
        {
            float k = phase2 ? 0.92f : 1f; yield return Cut("horizon1", "right", 1.5f * k); yield return Cut("horizon2", "left", 1.15f * k); yield return Cut("horizon3", "down", 1.45f * k); if (hitOk) { Dizzy(2.3f, 5f); yield break; }
            yield return Wait(0.5f, "recover"); yield return Breath(0.7f);
        }

        /// 천지개벽: 돌과 모래가 떠오르고 하늘까지 솟은 대검이 광장을 둘로 가름. 일반 패링 = 튕겨 냄, 차징 패링 = 칼날이 부서져 긴 틈
        IEnumerator Gravity()
        {
            Park(); god.Grab(); god.swordTo = 1.22f; Sfx.Play("charge", 0.4f); float a0 = Time.time; actId = a0; StartCoroutine(Float(a0, 1.9f)); M.hud.Banner("천지개벽", "", GOLD, 1f); yield return Cut("gravity", "down", 2.3f, 0.3f); actId = -1f;
            if (hitOk)
            {
                bool ch = M.player.lastParryCharged; if (ch) Shatter(M.player.Chest + Vector3.up * 1.6f); god.swordTo = 1f; Land(4.2f); Dizzy(ch ? 4.4f : 2.4f, ch ? 6f : 4f); yield break;
            }
            yield return Rest(0.6f, 0f, null, "act"); god.swordTo = 1f; yield return Breath(0.9f);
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
            float s = Random.value < 0.5f ? 1f : -1f; yield return Slam("palm1", 1.7f, 4.4f, phase2); if (hitOk) yield break; yield return Rest(phase2 ? 0.75f : 0.55f, 0f, null, "act"); yield return Swipe("palm2", 1.05f, s); if (phase2) yield return Swipe("palm3", 0.95f, -s);
            if (hitOk) { Dizzy(2.2f, 5f); yield break; } yield return Breath(0.5f);
        }

        /// 왕의 계단: 대검을 모래에 꽂으면 거신 쪽부터 집채만 한 칼날이 차례로 솟아 발밑까지 옴 ×4. 패링하면 마지막 칼날이 가슴으로 되돌아감
        IEnumerator Stairs()
        {
            Land(); god.Aim(new RamesGod.Hold(-7f, 26f, -1.5f, 0f, -84f, 180f), 5f); god.bowTo = -6f; yield return Wait(0.75f); god.Aim(new RamesGod.Hold(-7f, 11f, -1.5f, 0f, -86f, 180f), 16f); god.bowTo = 13f; yield return Wait(0.16f); Sfx.Play("smash", 0.4f); M.AddShake(0.8f); for (int i = 0; i < 5; i++) CartoonFx.Smoke(edge + new Vector3(-7f + (i - 2) * 1.8f, 0.3f, 0.6f), 2.2f, DUST, DUST_D);
            var off = new[] { 0f, 5f, -5f, 0f }; var p = M.player; const int N = 6;
            for (int i = 0; i < 4; i++)
            {
                float w = i == 0 ? 1.05f : 0.78f; kind = "red"; state = "wind"; bool cued = false; int up = 0; Transform last = null; var from = Vector3.zero; var at = p.transform.position;
                for (float tt = 0f; tt < w; tt += dtA)
                {
                    hitLeft = w - tt; if (hitLeft > 0.12f) at = p.transform.position; Hover();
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
            Park(); god.Grab(); god.Aim(new RamesGod.Hold(0f, 9f, 0.5f, 0f, -88f, 180f), 4f); god.bowTo = 20f; for (float tt = 0f; tt < 1.1f; tt += dtA) { if (tt % 0.07f < dtA) Fx.Converge(god.Heart, GOLD, 9f); M.AddShake(dtA * 0.9f); yield return null; }
            god.Aim(new RamesGod.Hold(0f, 17f, -2f, 0f, 86f, 180f), 7f); god.bowTo = -13f; god.wingTo = 1f; god.bladesTo = 1f; M.LookUp(3.4f, god.Face); Sfx.Play("roar", 0.55f); Sfx.Play("smash", 0.4f); M.AddShake(1f); M.FovKick(1f); CartoonFx.Roar(god.Face, GOLD, FIRE); Fx.Ring(edge + Vector3.up * 0.2f, FIRE, 14f, true); M.hud.Banner("태양신 강림", "하늘이 열리고 칼날이 깨어납니다", GOLD, 2f);
            foreach (var m in god.m.eyes) { m.SetColor("_BaseColor", G.C("ffc24a")); m.SetColor("_EmissionColor", FIRE * 1.2f); } god.m.disc.SetColor("_BaseColor", G.A(G.C("ff9a3c"), 0.42f)); int fell = 0; var c0 = M.ArenaCenter;
            for (float tt = 0f; tt < 2.8f; tt += dtA) { Shader.SetGlobalFloat("_PtcSkyOpen", G.Smooth(Mathf.Clamp01(tt / 2f))); if (tt > fell * 0.13f && fell < 18) { fell++; Debris(c0 + Quaternion.Euler(0, fell * 137f, 0) * Vector3.forward * Random.Range(5f, 15f), Random.Range(0.6f, 1.6f)); } yield return null; }
            Shader.SetGlobalFloat("_PtcSkyOpen", 1f); RestPose(); Land();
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
            Land(); god.Aim(new RamesGod.Hold(-12f, 9f, -3f, 78f, 58f, 150f), 5f); god.bowTo = -4f; Sfx.Play("charge", 0.7f); var p = M.player; var ws = new[] { 1.6f, 0.95f, 0.8f, 1.1f }; int got = 0;
            var aim = Ray(0.12f, G.A(RED, 0.55f)); var orb = Toon.AddMat(null, Toon.Sphere(1f, 24), Toon.Mat(G.C("fff0b0"), true, 1f), god.Sun).transform; props.Add(orb); var ring = Toon.AddMat(orb, Toon.Torus(1.25f, 1.5f), Toon.Unshaded(FIRE), Vector3.zero, false).transform;
            for (int i = 0; i < 4; i++)
            {
                kind = "red"; state = "wind"; bool cued = false; float w = ws[i]; var mark = Sign(Telegraph.Kind.Circle, RED); var at = p.transform.position;
                for (float tt = 0f; tt < w; tt += dtA)
                {
                    hitLeft = w - tt; float q = tt / w; if (hitLeft > 0.1f) at = p.transform.position; Hover(); var o = god.Sun + (at - god.Sun).normalized * 1.6f; orb.position = o; orb.localScale = Vector3.one * (0.5f + 1.7f * q * (i == 3 ? 1.5f : 1f)); ring.rotation = Quaternion.LookRotation(at - o) * Quaternion.Euler(90f, 0, 0); aim.enabled = true; aim.SetPosition(0, o); aim.SetPosition(1, at + Vector3.up * 0.8f); aim.widthMultiplier = 0.08f + 0.16f * q; mark.Circle(at, 1.5f, q, 0.6f + 0.4f * q);
                    if (tt % 0.06f < dtA) Fx.Converge(o, GOLD, 4f); if (!cued && hitLeft <= FLARE_LEAD) { cued = true; FlashCue(Eye, "red"); } yield return null;
                }
                hitLeft = NONE; state = "act"; mark.Vanish(); signs.Remove(mark); aim.enabled = false; Beam(god.Sun, at + Vector3.up * 0.7f, i == 3 ? 2.6f : 1.7f, FIRE); Sfx.Play("slash_big", 0.7f); Sfx.Play("smash", 0.9f, -4f); M.AddShake(0.5f); CartoonFx.FoeCrack(at, 2.6f, 1.4f); bool ok = StrikeAt("judge" + (i + 1), at, 1.6f, 2.8f); orb.localScale = Vector3.one * 0.4f;
                if (ok) { got++; int k = i; Clang(0.4f); Beam(p.Chest, god.Face, k == 3 ? 2.8f : 1.8f, Player.SPIN_COL); Wound(god.Face, k == 3 ? 1.3f : 0.9f); Hit(Random.Range(12, 17)); }
            }
            props.Remove(orb); Destroy(orb.gameObject); props.Remove(aim.transform); Destroy(aim.gameObject); if (got == 4) { yield return Rest(0.3f, 0f, null, "act"); Dizzy(3f, 5f); yield break; }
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
            Dark(1f); Sfx.Play("bell", 0.4f, -2f); M.hud.Banner("일식", "", GOLD, 1f); var sun = BlackSun(); god.Aim(new RamesGod.Hold(-8f, 14f, -2f, 10f, 80f, 180f), 5f); for (float tt = 0f; tt < 1.1f; tt += dtA) { sun.localScale = Vector3.one * 6.4f * G.EaseOutBack(tt / 1.1f); Hover(); yield return null; }
            yield return Cut("eclipse1", "right", 1.35f); yield return Slam("eclipse2", 1.55f, 4.4f, false); if (hitOk) yield break; yield return Rest(0.4f, 0f, null, "act"); yield return Cut("eclipse3", "left", 1.15f); yield return Cut("eclipse4", "right", 0.95f); yield return Cut("eclipse5", "down", 1.45f); bool ok = hitOk; Dark(0f);
            if (ok) { Dizzy(3f, 6f); yield break; } yield return Wait(0.5f, "recover"); yield return Breath(0.8f);
        }
        Transform BlackSun()
        {
            var g = new GameObject("blackSun").transform; props.Add(g); g.SetParent(god.m.halo.parent, true); g.position = god.HaloC + Vector3.back * -1.5f; g.rotation = Quaternion.identity; Toon.Add(g, Toon.Sphere(2.1f, 34), G.C("1a1020"), Vector3.zero, false).transform.localScale = new Vector3(1f, 1f, 0.08f); for (int i = 0; i < 2; i++) { var r = Toon.AddMat(g, Toon.Torus(2.12f + i * 0.16f, 2.26f + i * 0.2f, 64, 8), Toon.Unshaded(i == 0 ? G.C("fff0b0") : G.C("ff9a2c")), Vector3.zero, false); r.transform.localRotation = Quaternion.Euler(90f, 0, 0); }
            g.SetParent(null, true); g.gameObject.AddComponent<Follow>().Set(god.m.halo, Vector3.forward * 1.5f); g.localScale = Vector3.zero; return g;
        }

        /// 천검낙하: 하늘에서 거신의 검이 쏟아짐. 붉은 원과 섬광이 있는 다섯 자루만 진짜. 패링하면 거신의 가슴으로 날아감
        IEnumerator SwordRain()
        {
            Land(); god.Aim(new RamesGod.Hold(-8f, 16f, -2f, 0f, 88f, 180f), 5f); god.bowTo = -8f; Sfx.Play("shing", 0.5f); actId = Time.time; StartCoroutine(FakeRain(actId, 5.8f)); var p = M.player; int got = 0;
            for (int i = 0; i < 5; i++)
            {
                float w = i == 0 ? 1.5f : 0.95f; var mark = Sign(Telegraph.Kind.Circle, RED); var at = p.transform.position; var s = new GameObject("skySword").transform; props.Add(s); EnemyModels.ShortBlade(s, Toon.Mat(G.C("ff5a5a"), true, 0.9f)); s.localScale = Vector3.one * 7.5f; s.rotation = Quaternion.Euler(180f, Random.value * 180f, 0); kind = "red"; state = "wind"; bool cued = false;
                for (float tt = 0f; tt < w; tt += dtA)
                {
                    hitLeft = w - tt; if (hitLeft > 0.4f) at = p.transform.position; s.position = at + Vector3.up * (hitLeft > 0.24f ? 12f : 3.4f + 8.6f * (hitLeft / 0.24f)); mark.Circle(at, 1.6f, tt / w, 0.6f + 0.4f * tt / w); if (!cued && hitLeft <= FLARE_LEAD) { cued = true; FlashCue(Eye, "red"); } Hover(); yield return null;
                }
                hitLeft = NONE; state = "act"; mark.Vanish(); signs.Remove(mark); SlamFx(at, 1.8f, false, 0.5f); bool ok = StrikeAt("rain" + (i + 1), at, 1.6f, 2.8f); if (ok) { got++; Return(s); } else { s.position = at + Vector3.up * 2.6f; Tw.Run(this, 0.3f, k => { if (s) s.localScale = Vector3.one * 7.5f * (1f - k); }, () => { if (s) { props.Remove(s); Destroy(s.gameObject); } }, 0.5f); }
            }
            actId = -1f; if (got == 5) { yield return Rest(0.35f, 0f, null, "act"); Dizzy(2.6f, 4f); yield break; }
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
            state = "scene"; god.gameObject.SetActive(true); Sfx.Play("bell", 0.4f); M.LookUp(4.4f); var lh = edge + new Vector3(10.5f, 1.3f, -1.2f); god.Free(lh + Vector3.down * 9f, Quaternion.Euler(6f, 176f, 0), EnemyModels.GodHand.CLAW, 7f); god.L.t.position = god.freeP; god.Drive(new RamesGod.Hold(-10f, -2f, -4f, 20f, 82f, 180f));
            for (float tt = 0f; tt < 0.7f; tt += dtA) { M.AddShake(dtA * 1.8f); if (tt % 0.1f < dtA) Dust(3); yield return null; }
            god.Free(lh + Vector3.up * 5f, god.freeQ, EnemyModels.GodHand.CLAW, 14f); yield return Hold(0.26f); god.Free(lh, god.freeQ, EnemyModels.GodHand.ARCH, 30f); yield return Hold(0.12f); Sfx.Play("smash", 0.45f); M.AddShake(0.9f); CartoonFx.FoeCrack(edge + new Vector3(10.5f, 0, -3f), 5f, 3f); for (int i = 0; i < 4; i++) CartoonFx.Smoke(lh + new Vector3((i - 1.5f) * 1.6f, -0.8f, -1.5f), 1.8f, DUST, DUST_D);
            yield return Hold(0.25f); god.riseTo = 0f; Sfx.Play("roar", 0.4f, -2f);
            for (float tt = 0f; tt < 2.3f; tt += dtA) { M.AddShake(dtA * 1.6f); if (tt % 0.09f < dtA) Dust(4); if (tt > 1.1f) god.Aim(new RamesGod.Hold(-9f, 12f, -2f, 8f, 84f, 180f), 3.4f); yield return null; }
            god.Slash(0.5f, GOLD); god.Aim(RamesGod.IDLE, 7f); Sfx.Play("roar", 0.6f); Sfx.Play("slash_big", 0.4f); M.AddShake(1f); M.FovKick(0.9f); CartoonFx.Roar(god.Face, GOLD, GOLD_D); Fx.Ring(edge + Vector3.up * 0.15f, FIRE, 13f, true); M.hud.Banner("태양의 군주 라메스", "", GOLD, 1.6f); yield return Hold(0.9f); vis.gameObject.SetActive(true); Land(6.5f); RestPose();
        }
        IEnumerator Hold(float t) { for (float tt = 0f; tt < t; tt += dtA) yield return null; }
        void Dust(int n) { for (int i = 0; i < n; i++) { var at = edge + new Vector3(Random.Range(-14f, 14f), Random.Range(-1f, 1.5f), Random.Range(2f, 14f)); CartoonFx.Smoke(at, Random.Range(2f, 4.2f), DUST, DUST_D); Fx.Burst(at, G.C("e8c890"), 5, 9f, 0.22f, 1f); } }
    }

    /// 다른 물건의 자리를 그대로 따라감(부모의 배율은 안 받음)
    public class Follow : MonoBehaviour { Transform t; Vector3 off; public void Set(Transform a, Vector3 o) { t = a; off = o; } void LateUpdate() { if (t) transform.position = t.position + off; } }
}
