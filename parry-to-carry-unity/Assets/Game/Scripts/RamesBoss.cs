using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 2-6 보스 태양의 군주 「라메스」: 황금 대검을 든 고양이 파라오.
    /// 왕의 행진 · 중력참 · 황금 부메랑 · 왕의 계단 → 50% 태양신 강림(천장이 무너지고 칼날 열둘) 뒤에 태양의 검무 · 일식 · 천검낙하
    /// → 15%에서 한 번 태양신의 결투(빨강 5타 → 7타 → 파랑 버티기 → 마지막 빨강 한 번). 결투는 RamesDuel.cs.
    public partial class RamesBoss : SandBoss
    {
        static readonly Color GOLD = G.C("ffd45c"), GOLD_D = G.C("d08a1c"), FIRE = G.C("ff8a2c");
        public override string Title => "태양의 군주 라메스";
        public override Color TitleCol => GOLD;
        public override Color BarCol => G.C("eeb22e");
        public override Color BarCol2 => G.C("ff7a30");
        protected override float FinalK => 0.15f;
        static Pat[] P => new[] { new Pat("march", 3f), new Pat("gravity", 2.2f), new Pat("boomerang", 2.4f), new Pat("stairs", 2.2f), new Pat("dance", 2.8f, true), new Pat("eclipse", 2.4f, true), new Pat("rain", 2.4f, true) };
        protected override Pat[] Pats => P;
        public override float RedR => far ? 99f : 6.9f;
        public override float YellowR => far ? 99f : 5.6f;

        const float STAND = 3f; float HitR => phase2 ? 5f : 4.5f; const float PAR = 6.3f;
        readonly List<Transform> loans = new List<Transform>(), props = new List<Transform>(); Transform fly; float swordK = 1f, swordTo = 1f, bladeK, bladeTo, ringA; int given;

        public override void Build(int floor)
        {
            Setup(1960, 2.05f, 4.75f, 0.98f, 3.3f); mo = EnemyModels.Pharaoh(body); glowMats.AddRange(mo.glow); CollectMats(body); vis.gameObject.SetActive(false); keep = 5f; speed = 3.2f;
        }

        protected override IEnumerator Run(string id) => id == "gravity" ? Gravity() : id == "boomerang" ? Boomerang() : id == "stairs" ? Stairs() : id == "dance" ? Dance() : id == "eclipse" ? Eclipse() : id == "rain" ? SwordRain() : March();

        protected override void Clean()
        {
            foreach (var x in loans) if (x) Destroy(x.gameObject); loans.Clear(); foreach (var x in props) if (x) Destroy(x.gameObject); props.Clear(); if (fly) Destroy(fly.gameObject); fly = null; swordTo = 1f; given = 0; splitDir = null; Dark(0f);
            if (mo != null && mo.sword) mo.sword.gameObject.SetActive(true);
        }

        /// 주변을 어둡게(0 = 원래대로)
        void Dark(float k) { if (!M) return; M.SetBossMood(k > 0f); if (M.level) M.level.eclTo = k; }

        float wingK = 0.3f;
        protected override void Pose(float dt)
        {
            ringA += dt * (phase2 ? 26f : 12f); mo.ring.localRotation = Quaternion.Euler(0, 0, ringA); swordK = Mathf.MoveTowards(swordK, swordTo, dt * (swordTo > swordK ? 2.6f : 7f)); mo.sword.localScale = Vector3.one * swordK;
            for (int i = 0; i < mo.parts.Count; i++) { var q = mo.parts[i].localPosition; q.y = Mathf.Sin(Time.time * 3f + i * 1.3f) * 0.012f; mo.parts[i].localPosition = q; }   // 칼 조각이 살짝 떠다님
            bladeK = Mathf.MoveTowards(bladeK, bladeTo, dt * 1.1f); for (int i = 0; i < 12; i++) mo.blades[i].localScale = Vector3.one * (i < given ? 0f : 1.05f * G.EaseOutBack(Mathf.Clamp01(bladeK * 13f - i)));
            wingK = Mathf.Lerp(wingK, phase2 ? 1f : 0.3f, G.Damp(2.2f, dt)); for (int i = 0; i < mo.wings.Count; i++) { float s = i < 6 ? 1f : -1f; int j = i % 6; mo.wings[i].localRotation = Quaternion.Euler(0, 0, -s * Mathf.Lerp(152f - j * 9f, 58f + j * 15f, wingK) - s * Mathf.Sin(Time.time * 1.7f + j * 0.35f) * 2.2f); mo.wings[i].localScale = Vector3.one * Mathf.Lerp(0.74f, 1f, wingK); }   // 해의 날개: 평소에는 접히고 2페이즈에 펼쳐짐
            mo.cape.localRotation = Quaternion.Lerp(mo.cape.localRotation, Quaternion.Euler(Mathf.Clamp(transform.InverseTransformDirection(cc.velocity).z * 2.2f, -4f, 26f) + Mathf.Sin(Time.time * 2.2f) * 1.6f, 0, 0), G.Damp(6f, dt));
            for (int i = 0; i < loans.Count; i++) { if (!loans[i]) continue; float a = Time.time * 1.6f + i * Mathf.PI * 2f / Mathf.Max(loans.Count, 1); var p = M.player.transform.position + new Vector3(Mathf.Cos(a) * 1.25f, 1.15f + Mathf.Sin(Time.time * 3f + i) * 0.08f, Mathf.Sin(a) * 1.25f); loans[i].position = Vector3.Lerp(loans[i].position, p, G.Damp(9f, dt)); }
        }

        // ───────── 대검 자세. right 오른쪽 → 왼쪽 · left 왼쪽 → 오른쪽 · up 땅을 긁어 올려베기 · diag 대각선 · down 내려찍기 · plant 꽂기

        static Quaternion Q(float x, float y, float z = 0f) => Quaternion.Euler(x, y, z);
        Vector3 Wind(string st)
        {
            var R = mo.R; mo.L.Home();
            switch (st)
            {
                case "left": R.To(-0.32f, 1.05f, 0.4f, Q(-10f, -112f, 90f), 8f); return new Vector3(0, -46f, 0);
                case "up": R.To(0.6f, 0.45f, -0.28f, Q(18f, 158f), 8f); return new Vector3(10f, 38f, 0);
                case "diag": R.To(0.72f, 1.6f, -0.02f, Q(-66f, 70f), 8f); return new Vector3(-6f, 34f, 0);
                case "down": R.To(0.2f, 1.75f, -0.02f, Q(-128f, 0f), 8f); mo.L.To(0.02f, 1.6f, 0.05f, 8f); return new Vector3(-15f, 0, 0);
                case "plant": R.To(0.1f, 2f, 0.35f, Q(84f, 0f), 7f); mo.L.To(-0.12f, 1.9f, 0.35f, 7f); return new Vector3(-12f, 0, 0);
                default: R.To(0.85f, 1.05f, -0.15f, Q(-10f, 108f, 90f), 8f); return new Vector3(0, 46f, 0);
            }
        }
        Vector3 Swing(string st)
        {
            var R = mo.R;
            switch (st)
            {
                case "left": R.To(0.72f, 0.9f, 0.6f, Q(6f, 72f, 90f), 38f); return new Vector3(4f, 42f, 0);
                case "up": R.To(0.2f, 1.55f, 0.6f, Q(-72f, 0f), 38f); return new Vector3(-10f, -18f, 0);
                case "diag": R.To(-0.32f, 0.6f, 0.75f, Q(24f, -48f), 38f); return new Vector3(12f, -34f, 0);
                case "down": R.To(0.1f, 0.55f, 0.95f, Q(12f, 0f), 42f); mo.L.To(-0.06f, 0.5f, 0.75f, 42f); return new Vector3(24f, 0, 0);
                case "plant": R.To(0.1f, 1.25f, 0.5f, Q(88f, 0f), 42f); mo.L.To(-0.14f, 1.15f, 0.5f, 42f); return new Vector3(14f, 0, 0);
                default: R.To(-0.36f, 0.85f, 0.72f, Q(6f, -72f, 90f), 38f); return new Vector3(4f, -44f, 0);
            }
        }
        void SwingFx(string st, float r)
        {
            var at = transform.position; var f = Fwd;
            if (st == "down") { CartoonFx.EnemySlash(at + Vector3.up * 1.6f, yaw, 1f, r, true, false); SlamFx(at + f * 3.4f, 2f, false, 0.6f); CartoonFx.FoeCrack(at + f * 3.6f, 3f, 1.6f); }
            else if (st == "up") { ThrustFx(at + f * 1.6f + Vector3.up * 0.3f, (Vector3.up + f * 0.4f).normalized, 3.2f, 0.6f); CartoonFx.Smoke(at + f * 2f + Vector3.up * 0.2f, 1.2f, G.C("f0dcb0"), G.C("c39a5c")); M.AddShake(0.3f); }
            else { CartoonFx.EnemySlash(at + Vector3.up * (st == "diag" ? 1.7f : 1.35f), yaw, st == "left" ? -1f : 1f, r, true, false); M.AddShake(0.25f); }
            Sfx.Play("slash_big", st == "down" ? 0.7f : 0.9f);
        }
        Vector3 Tip => mo.tip.position + Vector3.up * 0.3f;

        /// 대검 한 번: 준비 → 닿기 rush초 전에 파고듦 → 타격
        IEnumerator Cut(string mv, string st, float w, float rush = 0.3f, float ang = 0f, float stand = STAND, float reach = 0f)
        {
            var dir = Around(ang); leanRate = 9f; leanTo = Wind(st); bool wave = reach > 0f;
            yield return Windup(w, "red", () => Tip.y > 0.6f ? Tip : AimPoint + Vector3.up * 1f, null, () => !wave && hitLeft < rush ? RushV(dir, stand, hitLeft) : Vector3.zero, 11f);
            leanRate = 24f; leanTo = Swing(st); SwingFx(st, wave ? 6.4f : 4.4f); hitOk = StrikeRed(mv, wave ? reach : HitR, wave ? reach + 1f : PAR, -0.2f); if (hitOk) Nudged();
        }

        /// 대검을 꽂아 노란 충격파. rings = 뒤따르는 고리 수
        IEnumerator Plant(string mv, float w, float R0, int rings)
        {
            Sfx.Play("warn_spike", 0.6f, -3f); Sfx.Play("charge", 0.7f, -3f); leanRate = 8f; leanTo = Wind("plant"); var mark = Sign(Telegraph.Kind.Circle, YELLOW); hitOk = false;
            yield return Windup(w, "yellow", () => AimPoint + Vector3.up * 1.6f, q => { bodyUp = 0.9f * Mathf.Sin(Mathf.Clamp01(q * 1.1f) * Mathf.PI); mark.Circle(transform.position + Fwd * 0.6f, R0, 1f - (1f - q) * (1f - q), q); }, null, 4f);
            ClearSigns(); bodyUp = 0f; leanRate = 26f; leanTo = Swing("plant"); var c = transform.position + Fwd * 0.6f; SlamFx(c, R0, true, 0.75f); CartoonFx.FoeCrack(c, R0 * 1.1f, 1.8f);
            if (StrikeYellow(mv, c, R0)) { hitOk = true; Dizzy(2.6f, 6f); yield break; }
            for (int i = 0; i < rings; i++) { yield return Rest(0.42f, 0f); FlashCue(c + Vector3.up * 1f, "yellow"); Sfx.Play("smash", 0.6f, -3f); ShockRing.Fire(c, 1f, 9f, 8f, this, 1); }
        }
        /// 패턴 뒤의 틈(반격 기회). 빨간 공격이 녹타보다 3배 자주 나와서 숨 돌릴 틈을 넉넉히(2026-12-26 시험: 사람 속도로 하트 3~4칸 손실 → 늘림)
        const float OPEN = 0.7f;
        IEnumerator Breath(float t) { yield return Rest(0.35f); RestPose(); yield return Rest(t + OPEN); }

        // ───────── 1페이즈

        /// 왕의 행진: 걸어 나오며 좌 · 우 베기 → 땅을 긁어 올려베기 → 대검을 꽂는 충격파(2페이즈에는 고리가 하나 뒤따름)
        IEnumerator March()
        {
            float k = phase2 ? 0.93f : 1f; yield return Cut("march1", "right", 1.05f * k, 0.36f); yield return Cut("march2", "left", 0.8f * k); yield return Cut("march3", "up", 0.86f * k); yield return Plant("march4", 1.4f, 3.7f, phase2 ? 1 : 0);
            if (hitOk) yield break; yield return Breath(1.2f);
        }

        /// 중력참: 모래와 돌이 떠오르고 칼이 세 배로 커진 뒤 내려침. 일반 패링 = 튕겨 냄, 차징 패링 = 거대한 칼날이 부서져 긴 틈
        IEnumerator Gravity()
        {
            yield return Approach(6.5f, 0.9f, 6f); far = true; Sfx.Play("charge", 0.55f); leanRate = 7f; leanTo = Wind("down"); swordTo = 2.4f; var lane = Sign(Telegraph.Kind.Lane, RED); var dir = Fwd; const float W = 2.1f, LEN = 10f, HALF = 1.3f;
            yield return Windup(W, "red", () => AimPoint + Vector3.up * 2f, q => { if (hitLeft > 0.32f) dir = Fwd; lane.Lane(transform.position + dir * 0.6f, dir, LEN, HALF * 2f, q, 0.4f + 0.5f * q); M.AddShake(dtA * 0.5f); if (Time.time % 0.05f < dtA) { var o = Quaternion.Euler(0, Random.value * 360f, 0) * Vector3.forward * Random.Range(1.5f, 6f); Fx.Burst(transform.position + o + Vector3.up * 0.1f, Random.value < 0.5f ? G.C("e8c890") : G.C("b98a4a"), 2, 1.5f, 0.12f, 1f, 7f); } }, null, 3.5f);
            ClearSigns(); leanRate = 28f; leanTo = Swing("down"); var a = transform.position; Sfx.Play("slash_big", 0.5f); for (int i = 1; i <= 4; i++) { var c = a + dir * (i * 2.3f); CartoonFx.Smoke(c + Vector3.up * 0.3f, 1.4f, G.C("f0dcb0"), G.C("c39a5c")); if (i % 2 == 0) CartoonFx.FoeCrack(c, 3.4f, 1.8f); } SlamFx(a + dir * 5f, 3f, false, 0.9f);
            if (StrikeLane("gravity", a, dir, LEN, HALF))
            {
                bool ch = M.player.lastParryCharged; var at = a + dir * 3f + Vector3.up * 1.6f; if (ch) Shatter(at); else Fx.Burst(at, GOLD, 24, 10f, 0.1f, 0.6f); M.HitFeel(ch ? 0.7f : 0.4f, ch ? 0.1f : 0.05f); swordTo = 1f; Dizzy(ch ? 4f : 2f, ch ? 6f : 4f); yield break;
            }
            swordTo = 1f; yield return Breath(1.3f);
        }
        /// 칼날이 황금 조각으로 부서짐
        void Shatter(Vector3 at)
        {
            swordK = 0.2f; Sfx.Play("break", 0.8f); Sfx.Play("shing", 0.7f); CartoonFx.Star(at, 3.4f, 0.4f, 12, Fx.C_WHITE, GOLD, GOLD_D); for (int i = 0; i < 3; i++) Fx.Burst(at + Vector3.up * (i * 0.6f - 0.6f), i == 1 ? Color.white : GOLD, 26, 13f, 0.16f, 1f); Fx.Ring(at, GOLD, 6f);
        }

        /// 황금 부메랑: 던진 대검 → 옆으로 돌아 되돌아오는 대검 → 라메스가 나타나 잡아채 내려찍기
        IEnumerator Boomerang()
        {
            yield return BackOff(6.5f, 0.6f); far = true; leanRate = 8f; leanTo = Wind("right"); Sfx.Play("warn", 0.6f, -5f); float side = Random.value < 0.5f ? 1f : -1f; var p = M.player;
            for (float tt = 0f; tt < 0.55f; tt += dtA) { FaceTo(p.transform.position, dtA, 10f); Move(Vector3.zero); yield return null; }
            leanRate = 24f; leanTo = Swing("right"); fly = new GameObject("flySword").transform; EnemyModels.SwordCopy(fly, null); fly.localScale = Vector3.one * size * 0.9f; fly.position = mo.R.t.position; mo.sword.gameObject.SetActive(false); Sfx.Play("swoosh", 0.7f);
            yield return Spin("boom1", 0.85f, Vector3.Cross(Vector3.up, ToPlayer.normalized) * side * 1.6f);
            // 옆으로 크게 돌아감(보이는 앞쪽으로만)
            var a = fly.position; var turn = p.transform.position + Around(62f * side) * 6f + Vector3.up * 1.4f;
            for (float tt = 0f; tt < 0.5f; tt += dtA) { float u = tt / 0.5f; fly.position = Vector3.Lerp(a, turn, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 1.6f; Whirl(); FaceTo(p.transform.position, dtA, 8f); Move(Vector3.zero); yield return null; }
            yield return Spin("boom2", 0.75f, Vector3.zero);
            // 되돌아온 칼을 잡아채 내려찍음
            a = fly.position; Sfx.Play("dash", 0.7f); var d2 = Around(0f); for (float tt = 0f; tt < 0.28f; tt += dtA) { float u = tt / 0.28f; if (fly) { fly.position = Vector3.Lerp(a, transform.position + Vector3.up * 3.4f, u); Whirl(); } FaceTo(p.transform.position, dtA, 10f); Move(RushV(d2, 4f, 0.28f - tt)); yield return null; }
            if (fly) Destroy(fly.gameObject); fly = null; mo.sword.gameObject.SetActive(true); Sfx.Play("shing", 0.9f); far = false; yield return Cut("boom3", "down", 1.0f, 0.32f); if (hitOk) { Dizzy(2.6f, 6f); yield break; }
            yield return Breath(1.2f);
        }
        void Whirl() { if (fly) fly.rotation = Quaternion.Euler(0, Time.time * 1500f % 360f, 0); }
        /// 날아가는 대검이 T초 뒤에 플레이어에게 닿음
        IEnumerator Spin(string mv, float T, Vector3 bend)
        {
            kind = "red"; state = "wind"; hitOk = false; var a = fly.position; var p = M.player; bool cued = false;
            for (float tt = 0f; ;)
            {
                tt += dtA; float u = Mathf.Min(tt / T, 1f); hitLeft = Mathf.Max(T - tt, 0f); fly.position = Vector3.Lerp(a, p.Chest, u) + bend * Mathf.Sin(u * Mathf.PI); Whirl(); FaceTo(p.transform.position, dtA, 8f); Move(Vector3.zero);
                if (!cued && hitLeft <= FLARE_LEAD) { cued = true; FlashCue(fly.position + Vector3.up * 0.7f, "red"); }
                if (u >= 1f) break; yield return null;
            }
            hitLeft = NONE; state = "act"; hitOk = StrikeAt(mv, fly.position, 1.6f, 3.4f); CartoonFx.EnemyPop(fly.position, 1.6f, false); Sfx.Play("slash_big", 1.1f);
        }

        /// 왕의 계단: 땅에서 칼날이 라메스 쪽부터 차례로 솟아 플레이어 발밑까지 옴 ×4. 거리와 상관없이 섬광 0.5초 뒤에 닿고, 패링하면 마지막 칼날이 라메스에게 되돌아감
        IEnumerator Stairs()
        {
            yield return BackOff(7f, 0.7f); far = true; leanRate = 8f; leanTo = Wind("plant"); yield return Rest(0.4f, 9f, null, "act"); leanRate = 26f; leanTo = Swing("plant"); SlamFx(transform.position + Fwd * 1.2f, 1.6f, false, 0.5f); CartoonFx.FoeCrack(transform.position + Fwd * 1.2f, 2.4f, 2.4f);
            var off = new[] { 0f, 1.6f, -1.6f, 0f }; var p = M.player; const int N = 5;
            for (int i = 0; i < 4; i++)
            {
                float w = i == 0 ? 1f : 0.7f; kind = "red"; state = "wind"; bool cued = false; int up = 0; Transform last = null; var from = Vector3.zero; var at = p.transform.position;
                for (float tt = 0f; tt < w; tt += dtA)
                {
                    hitLeft = w - tt; FaceTo(p.transform.position, dtA, 8f); if (hitLeft > 0.12f) at = p.transform.position;
                    if (!cued && hitLeft <= FLARE_LEAD) { cued = true; from = transform.position + Fwd * 1.3f + Vector3.Cross(Vector3.up, Fwd) * off[i]; FlashCue(from + Vector3.up * 1.4f, "red"); }
                    while (cued && up < N && hitLeft <= FLARE_LEAD * (1f - up / (N - 0.6f))) { up++; last = Stair(Vector3.Lerp(from, at, up / (float)N), up == N); }
                    if (last && up == N) last.position = at + Vector3.up * last.position.y;
                    Move(Vector3.zero); yield return null;
                }
                hitLeft = NONE; state = "act"; bool ok = StrikeAt("stair" + (i + 1), at, 1.5f, 2.8f); CartoonFx.EnemyPop(at + Vector3.up * 0.8f, 1.2f, false); M.AddShake(0.25f); if (ok && last) Return(last);
            }
            far = false; yield return Breath(1.4f);
        }
        /// 솟는 칼날 하나(마지막 것은 크고 붉음). 잠시 뒤 가라앉음
        Transform Stair(Vector3 at, bool end)
        {
            var s = new GameObject("stair").transform; props.Add(s); EnemyModels.ShortBlade(s, end ? Toon.Mat(G.C("ff5a5a"), true, 0.9f) : null); float k = end ? 3.4f : 2.4f; s.localScale = Vector3.one * k; s.position = at + Vector3.down * 1.2f; s.rotation = Quaternion.LookRotation(Fwd) * Quaternion.Euler(16f, 90f, 0); Sfx.Play("slash", end ? 0.6f : 0.9f, -7f); Fx.Burst(at + Vector3.up * 0.1f, G.C("e8c890"), 4, 4f, 0.09f, 0.35f);
            Tw.Run(this, 0.08f, u => { if (s) s.position = new Vector3(s.position.x, Mathf.Lerp(-1.2f, 0.55f, u), s.position.z); }); if (!end) Tw.Run(this, 0.2f, u => { if (s) s.position = at + Vector3.up * Mathf.Lerp(0.55f, -1.5f, u); }, () => { if (s) Destroy(s.gameObject); }, 0.4f); else Tw.Run(this, 0.25f, null, () => { if (s && s.position.y < 1f) Destroy(s.gameObject); }, 0.5f);
            return s;
        }

        // ───────── 태양신 강림(50%)

        protected override IEnumerator PhaseTwo()
        {
            leanRate = 7f; leanTo = new Vector3(16f, 0, 0); mo.R.To(0.3f, 0.7f, 0.5f, Q(80f, 0f), 7f); for (float tt = 0f; tt < 0.7f; tt += dtA) { if (tt % 0.07f < dtA) Fx.Converge(AimPoint, GOLD, 4f); FaceTo(M.player.transform.position, dtA, 5f); M.AddShake(dtA * 0.9f); Move(Vector3.zero); yield return null; }
            leanRate = 16f; leanTo = new Vector3(-20f, 0, 0); mo.R.To(0.55f, 2.05f, 0.1f, Q(-90f, 0f), 18f); mo.L.To(-0.95f, 1.35f, 0.1f, 18f); Sfx.Play("roar", 0.85f); Sfx.Play("smash", 0.5f); M.AddShake(1f); M.FovKick(0.8f); CartoonFx.Roar(transform.position + Vector3.up * 2.4f, GOLD, FIRE); Fx.Ring(transform.position + Vector3.up * 0.2f, FIRE, 5.5f, true); M.hud.Banner("태양신 강림", "하늘이 열리고 칼날이 깨어납니다", GOLD, 1.8f);
            foreach (var m in mo.eyes) m.SetColor("_BaseColor", G.C("ffb03c")); foreach (var m in mo.glow) { m.SetColor("_BaseColor", G.C("ffb23c")); int i = flashMats.IndexOf(m); if (i >= 0) flashBase[i] = FIRE * 0.7f; m.SetColor("_EmissionColor", FIRE * 0.7f); }
            bladeTo = 1f; int fell = 0; var c0 = M.ArenaCenter;
            for (float tt = 0f; tt < 2.3f; tt += dtA)
            {
                Shader.SetGlobalFloat("_PtcSkyOpen", G.Smooth(Mathf.Clamp01(tt / 2f)));
                if (tt > fell * 0.13f && fell < 15) { fell++; var at = c0 + Quaternion.Euler(0, fell * 137f, 0) * Vector3.forward * Random.Range(5f, 12f); Debris(at, Random.Range(0.4f, 0.95f)); }
                FaceTo(M.player.transform.position, dtA, 5f); Move(Vector3.zero); yield return null;
            }
            Shader.SetGlobalFloat("_PtcSkyOpen", 1f); speed = 3.8f; RestPose();
        }
        /// 무너진 천장 조각(보이기만 함)
        void Debris(Vector3 at, float s)
        {
            var g = Toon.Add(M.level.transform, Toon.Box(new Vector3(s, s * 0.7f, s * 0.9f)), Random.value < 0.5f ? G.C("d9a866") : G.C("b98448"), at + Vector3.up * 14f).transform; var q0 = Random.rotation; float spin = Random.Range(-300f, 300f);
            Tw.Run(g.gameObject.AddComponent<Dummy>(), 0.65f, k => { if (g) { g.position = at + Vector3.up * (14f * (1f - k * k) + s * 0.3f); g.rotation = q0 * Quaternion.Euler(spin * k, 0, spin * k * 0.5f); } }, () => { if (!g) return; Sfx.Play("smash", Random.Range(0.8f, 1.2f), -8f); CartoonFx.Smoke(at + Vector3.up * 0.3f, s * 1.5f, G.C("f0dcb0"), G.C("c39a5c")); Destroy(g.gameObject, Random.Range(1.5f, 4f)); });
        }

        // ───────── 2페이즈

        /// 태양의 검무: 빠른 6연속 베기(셋 · 한 박 쉬고 · 셋). 패링할 때마다 칼날 하나를 빼앗고, 끝나면 모은 만큼 돌려줌(1~2 직접 타격 · 3~5 폭발 추가 · 6 거대한 검)
        IEnumerator Dance()
        {
            var st = new[] { "right", "left", "up", "diag", "left", "down" }; Sfx.Play("charge", 0.8f, -4f); int got = 0;
            for (int i = 0; i < 6; i++) { yield return Cut("dance" + (i + 1), st[i], i == 0 ? 1.1f : i == 3 ? 1f : 0.68f, 0.24f); if (hitOk) { got++; Take(); } }
            if (got == 0) { yield return Breath(1.3f); yield break; }
            leanTo = new Vector3(6f, 0, 0); yield return Rest(0.35f, 2f); if (M.botOn) Debug.Log($"PTC_RAMES blades {got}"); var list = new List<Transform>(loans); loans.Clear(); props.AddRange(list);
            if (got < 6)
            {
                foreach (var b in list) { yield return FlyBack(b, 0.2f); Direct(Random.Range(10, 15)); }
                if (got >= 3) { var at = AimPoint; CartoonFx.Star(at, 3.4f, 0.4f, 12, Fx.C_WHITE, GOLD, FIRE); Fx.Burst(at, GOLD, 34, 11f, 0.12f, 0.8f); Sfx.Play("smash", 0.9f); M.HitFeel(0.5f, 0.06f); Direct(10 * got); Dizzy(1.4f + 0.2f * got, 5f); yield break; }
                yield return Breath(1.2f); yield break;
            }
            // 여섯: 칼날이 모여 거대한 검 하나가 됨
            var p = M.player; var big = new GameObject("giant").transform; props.Add(big); EnemyModels.ShortBlade(big); big.position = p.transform.position + Vector3.up * 3f; Sfx.Play("shing", 0.6f);
            for (float tt = 0f; tt < 0.4f; tt += dtA) { float u = tt / 0.4f; foreach (var b in list) if (b) b.position = Vector3.Lerp(b.position, big.position, u); big.localScale = Vector3.one * 4.6f * G.EaseOutBack(u); big.rotation = Quaternion.FromToRotation(Vector3.up, (Vector3.up - ToPlayer.normalized * 0.9f).normalized); Move(Vector3.zero); yield return null; }
            foreach (var b in list) if (b) Destroy(b.gameObject);
            yield return FlyBack(big, 0.24f); Shatter(AimPoint); M.HitFeel(0.8f, 0.12f); Direct(Random.Range(85, 96)); Dizzy(3.6f, 10f);
        }
        /// 등 뒤의 칼날 하나가 플레이어 둘레로 옮겨 감
        void Take()
        {
            var b = new GameObject("loan").transform; EnemyModels.ShortBlade(b); b.position = mo.blades[given % 12].position; b.localScale = Vector3.one * 1.3f; given++; loans.Add(b); Sfx.Play("shing", 1.1f + 0.08f * given, -6f);
        }
        IEnumerator FlyBack(Transform b, float T)
        {
            if (!b) yield break; var a = b.position; var q = b.rotation; Sfx.Play("arrow", 1.2f, -4f); for (float tt = 0f; tt < T; tt += dtA) { float u = tt / T; var to = AimPoint; b.position = Vector3.Lerp(a, to, u); b.rotation = Quaternion.Slerp(q, Quaternion.FromToRotation(Vector3.up, (to - a).normalized), u * 3f); Move(Vector3.zero); yield return null; }
            if (b) Destroy(b.gameObject);
        }

        /// 일식: 어두워지고 검은 태양이 뜸. 가로 검기 🔴 → 땅 가르기 🟡 → 대각선 검기 🔴 → 둥근 충격파 🟡 → 내려찍기 🔴
        IEnumerator Eclipse()
        {
            Dark(1f); Sfx.Play("bell", 0.5f, -3f); yield return BackOff(5.5f, 0.5f); var sun = BlackSun(); leanRate = 7f; leanTo = new Vector3(-14f, 0, 0); mo.R.To(0.5f, 1.95f, 0.1f, Q(-90f, 0f), 8f);
            for (float tt = 0f; tt < 0.7f; tt += dtA) { sun.localScale = Vector3.one * G.EaseOutBack(tt / 0.7f); PlaceSun(sun); FaceTo(M.player.transform.position, dtA, 8f); Move(Vector3.zero); yield return null; }
            far = true; yield return Cut("eclipse1", "right", 1.0f, 0f, 0f, STAND, 9f); yield return Split("eclipse2", 1.25f); yield return Rest(0.35f, 8f, null, "act"); yield return Cut("eclipse3", "diag", 0.95f, 0f, 0f, STAND, 9f); far = false;
            yield return Approach(3.6f, 0.4f, 11f); yield return Plant("eclipse4", 1.35f, 3.7f, 0); if (hitOk) { Dark(0f); yield break; }
            yield return Rest(0.25f, 8f, null, "act"); yield return Cut("eclipse5", "down", 1.05f, 0.3f); Dark(0f); Tw.Run(this, 0.3f, k => { if (sun) sun.localScale = Vector3.one * (1f - k); });
            if (hitOk) { Dizzy(2.8f, 6f); yield break; }
            yield return Breath(1.2f);
        }
        Transform BlackSun()
        {
            var g = new GameObject("blackSun").transform; props.Add(g); Toon.Add(g, Toon.Sphere(2.1f, 30), G.C("1a1020"), Vector3.zero, false); for (int i = 0; i < 2; i++) { var r = Toon.AddMat(g, Toon.Torus(2.15f + i * 0.25f, 2.4f + i * 0.3f), Toon.Unshaded(i == 0 ? G.C("fff0b0") : G.C("ff9a2c")), Vector3.zero, false); r.transform.localRotation = Quaternion.Euler(90f, 0, 0); }
            for (int i = 0; i < 16; i++) { var q = Quaternion.Euler(0, 0, i * 22.5f); var r = Toon.AddMat(g, Toon.Cyl(0f, 0.16f, i % 2 == 0 ? 1.5f : 0.8f, 5), Toon.Unshaded(G.C("ffb84a")), q * new Vector3(0, i % 2 == 0 ? 3.3f : 2.95f, 0), false); r.transform.localRotation = q; }
            g.localScale = Vector3.zero; return g;
        }
        void PlaceSun(Transform s) { var d = ToPlayer.normalized; s.position = transform.position - d * 11f + Vector3.up * 8.5f; s.rotation = Quaternion.LookRotation(d); }

        /// 땅 가르기: 노란 띠를 따라 달려가는 검기(쌍칼 고블린의 검기와 같은 규칙)
        public Vector3? splitDir;   // 땅을 가르려는 방향(봇이 띠 밖으로 비켜섬)
        IEnumerator Split(string mv, float w)
        {
            var lane = Sign(Telegraph.Kind.Lane, YELLOW); var dir = Fwd; splitDir = dir; leanRate = 8f; leanTo = Wind("up"); Sfx.Play("warn_spike", 0.8f, -4f);
            yield return Windup(w, "yellow", () => AimPoint + Vector3.up * 1.2f, q => { if (hitLeft > 0.3f) splitDir = dir = Fwd; lane.Lane(transform.position + dir * 0.8f, dir, 13f, SwordWave.LANE_W, q, 0.4f + 0.5f * q); }, null, 6f);
            ClearSigns(); splitDir = null; leanRate = 24f; leanTo = Swing("up"); Sfx.Play("slash_big", 0.8f); M.AddShake(0.4f); SwordWave.Fire(transform.position + dir * 1.6f, dir, 12f, this); CartoonFx.FoeCrack(transform.position + dir * 2.4f, 2.6f, 1.4f);
        }

        /// 천검낙하: 하늘에서 검이 쏟아짐. 붉은 원과 섬광이 있는 다섯 자루만 진짜. 패링하면 라메스에게 날아감
        IEnumerator SwordRain()
        {
            yield return BackOff(6f, 0.6f); far = true; leanRate = 8f; leanTo = new Vector3(-12f, 0, 0); mo.R.To(0.5f, 2f, 0.1f, Q(-90f, 0f), 8f); Sfx.Play("shing", 0.6f); StartCoroutine(FakeRain(actId = Time.time, 5.4f)); var p = M.player; int got = 0;
            for (int i = 0; i < 5; i++)
            {
                float w = i == 0 ? 1.4f : 0.92f; var mark = Sign(Telegraph.Kind.Circle, RED); var at = p.transform.position; var s = new GameObject("skySword").transform; props.Add(s); EnemyModels.ShortBlade(s, Toon.Mat(G.C("ff5a5a"), true, 0.9f)); s.localScale = Vector3.one * 4f; s.rotation = Quaternion.Euler(180f, Random.value * 180f, 0); kind = "red"; state = "wind"; bool cued = false;
                for (float tt = 0f; tt < w; tt += dtA)
                {
                    hitLeft = w - tt; if (hitLeft > 0.4f) at = p.transform.position; s.position = at + Vector3.up * (hitLeft > 0.24f ? 6.5f : 1.9f + 4.6f * (hitLeft / 0.24f)); mark.Circle(at, 1.4f, tt / w, 0.6f + 0.4f * tt / w); if (!cued && hitLeft <= FLARE_LEAD) { cued = true; FlashCue(at + Vector3.up * 2.4f, "red"); }
                    FaceTo(p.transform.position, dtA, 6f); Move(Vector3.zero); yield return null;
                }
                hitLeft = NONE; state = "act"; mark.Vanish(); signs.Remove(mark); SlamFx(at, 1.5f, false, 0.4f); bool ok = StrikeAt("rain" + (i + 1), at, 1.5f, 2.6f); if (ok) { got++; Return(s); } else { s.position = at + Vector3.up * 1.5f; Tw.Run(this, 0.3f, k => { if (s) s.localScale = Vector3.one * 4f * (1f - k); }, () => { if (s) Destroy(s.gameObject); }, 0.4f); }
            }
            far = false; if (got == 5) { yield return Rest(0.35f, 0f, null, "act"); Dizzy(2.4f, 4f); yield break; }
            yield return Breath(1.3f);
        }
        float actId;
        /// 튕겨 낸 검이 라메스에게 날아가 꽂힘
        void Return(Transform s)
        {
            var a = s.position; Tw.Run(this, 0.22f, k => { if (s) { s.position = Vector3.Lerp(a, AimPoint, k); s.rotation = Quaternion.FromToRotation(Vector3.up, (AimPoint - a).normalized); } }, () => { if (s) Destroy(s.gameObject); if (!dead) { CartoonFx.Star(AimPoint, 1.6f, 0.25f, 9, Fx.C_WHITE, GOLD, GOLD_D); Direct(Random.Range(10, 15)); } });
        }
        /// 장식으로 떨어지는 검(판정 없음, 플레이어 둘레 2.6m 안에는 안 떨어짐)
        IEnumerator FakeRain(float id, float dur)
        {
            var mat = Toon.Mat(G.C("b98a3a"), true, 0.02f); float end = Time.time + dur;
            while (Time.time < end && actId == id && !dead && Acting)
            {
                if (!Clock.Stopped) { var c = M.player.transform.position; var at = c + Quaternion.Euler(0, Random.value * 360f, 0) * Vector3.forward * Random.Range(2.8f, 9f); if (M.D.IsFloor(at)) { var s = new GameObject("fakeSword").transform; props.Add(s); EnemyModels.ShortBlade(s, mat); s.localScale = Vector3.one * 2.2f; s.rotation = Quaternion.Euler(180f + Random.Range(-12f, 12f), Random.value * 180f, 0); Tw.Run(s.gameObject.AddComponent<Dummy>(), 0.3f, k => { if (s) s.position = at + Vector3.up * (0.9f + 8f * (1f - k)); }, () => { if (!s) return; CartoonFx.Smoke(at + Vector3.up * 0.1f, 0.5f, G.C("f0dcb0"), G.C("c39a5c")); Destroy(s.gameObject, 0.7f); }); } }
                yield return new WaitForSeconds(0.11f);
            }
        }

        // ───────── 등장

        /// 빛기둥 속에서 걸어 나와 대검을 땅에 꽂음
        protected override IEnumerator Enter()
        {
            state = "scene"; FaceInstant(M.player.transform.position); mo.R.To(0.62f, 0.72f, 0.3f, mo.R.restQ, 30f); Sfx.Play("bell", 0.6f); Fx.Flare(AimPoint, GOLD, 9f); CartoonFx.Smoke(AimPoint, 2f, G.C("fff0c0"), GOLD_D); Fx.Ring(transform.position + Vector3.up * 0.2f, GOLD, 5f, true);
            for (float tt = 0f; tt < 0.9f; tt += dtA) { var v = PlayerDist > 6f ? Fwd * 2.4f : Vector3.zero; Walk(v, dtA); FaceTo(M.player.transform.position, dtA, 6f); Move(v); yield return null; }
            bodyUp = 0f; mo.FR.Home(); mo.FL.Home(); leanRate = 9f; leanTo = Wind("plant"); yield return Rest(0.45f, 6f, null, "scene"); leanRate = 26f; leanTo = Swing("plant"); var c = transform.position + Fwd; Sfx.Play("smash", 0.55f); Sfx.Play("roar", 1f, -4f); M.AddShake(0.8f); M.FovKick(0.6f); CartoonFx.FoeCrack(c, 4f, 2f); CartoonFx.Roar(transform.position + Vector3.up * 2.4f, GOLD, GOLD_D); Fx.Ring(c + Vector3.up * 0.15f, FIRE, 5.5f, true);
            yield return Rest(0.9f, 4f, null, "scene"); RestPose();
        }
    }
}
