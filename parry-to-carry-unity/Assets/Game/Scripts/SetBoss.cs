using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 2-3 정예 황금권왕 「세트」: 주먹으로만 싸우는 검은 자칼.
    /// 금빛 질주(4타) · 왕의 유희(황금 구슬 주고받기) · 황금의 도발(평타를 받아치기) · 신기루(분신 셋 + 진짜) · 무한권(7타)
    /// 50% 황금해방(건틀릿을 벗고 빨라짐) 뒤에 시간차 격투 · 왕의 반격이 더해지고, 20%에서 한 번 천공붕권(빨강 5타 → 파랑 버티기).
    public class SetBoss : SandBoss
    {
        static readonly Color GOLD = G.C("ffd45c"), GOLD_D = G.C("d08a1c");
        public override string Title => "황금권왕 세트";
        public override Color TitleCol => GOLD;
        public override Color BarCol => G.C("eeb22e");
        public override Color BarCol2 => G.C("ff8a3c");
        protected override float FinalK => 0.2f;
        static Pat[] P => new[] { new Pat("dash", 3f), new Pat("rally", 2.2f), new Pat("taunt", 1.8f), new Pat("clones", 2.4f), new Pat("flurry", 2.2f), new Pat("echo", 2.6f, true), new Pat("counter", 2f, true) };
        protected override Pat[] Pats => P;

        const float HIT = 3.1f, PAR = 4.9f;
        readonly List<SandClone> clones = new List<SandClone>(); readonly List<Transform> fists = new List<Transform>();
        Transform orb; CartoonFx.Item orbTrail; bool bare; Material fistMat;

        public override void Build(int floor)
        {
            Setup(1120, 1.72f, 3.75f, 0.66f, 2.6f); mo = EnemyModels.SetGod(body); glowMats.AddRange(mo.glow); CollectMats(body); vis.gameObject.SetActive(false); keep = 3.8f; speed = 3.6f;
        }

        protected override IEnumerator Run(string id) => id == "rally" ? Rally() : id == "taunt" ? Taunt() : id == "clones" ? Clones() : id == "flurry" ? Flurry() : id == "echo" ? EchoStep() : id == "counter" ? Counter() : Dash();

        protected override void Clean()
        {
            foreach (var c in clones) if (c) Destroy(c.gameObject); clones.Clear(); foreach (var f in fists) if (f) Destroy(f.gameObject); fists.Clear();
            if (orb) Destroy(orb.gameObject); orb = null; if (orbTrail != null) { CartoonFx.Drop(orbTrail); orbTrail = null; }
        }
        /// 격투 자세: 몸을 옆으로 틀어 왼쪽 어깨를 앞에
        protected override void RestPose() { base.RestPose(); leanTo = new Vector3(7f, 20f, 0f); }
        protected override void Pose(float dt)
        {
            // 서 있을 때는 발끝으로 통통 뛰며 두 주먹을 까딱임. 머리는 몸이 틀어져도 늘 앞을 봄
            hop = Mathf.Lerp(hop, state == "chase" ? 1f : 0f, G.Damp(8f, dt)); float w = Time.time * (bare ? 9.5f : 7.5f); if (hop > 0.02f) { var lp = body.localPosition; lp.y += Mathf.Abs(Mathf.Sin(w)) * 0.07f * size * hop; body.localPosition = lp; if (state == "chase") { var r = mo.R.rest; mo.R.To(r.x, r.y + 0.03f * Mathf.Sin(w * 2f), r.z + 0.03f * Mathf.Sin(w), 14f); r = mo.L.rest; mo.L.To(r.x, r.y + 0.03f * Mathf.Sin(w * 2f + 1f), r.z + 0.07f * Mathf.Cos(w), 14f); } }
            mo.head.localRotation = Quaternion.Slerp(mo.head.localRotation, Quaternion.Inverse(body.localRotation) * Quaternion.Euler(6f, 0, 0), stun > 0f ? 0f : G.Damp(16f, dt)); mo.cape.localRotation = Quaternion.Lerp(mo.cape.localRotation, Quaternion.Euler(Mathf.Clamp(transform.InverseTransformDirection(cc.velocity).z * 4f, -5f, 42f) + Mathf.Sin(Time.time * 2.6f) * 3f, 0, 0), G.Damp(7f, dt));
        }
        float hop;

        // ───────── 주먹 자세(분신도 함께 씀). st = straight 곧은 주먹 · hook 훅 · back 회전 백블로 · upper 어퍼컷 · drop 뛰어 내려찍기

        public static Vector3 Wind(EnemyModels.GodParts m, string st, int s)
        {
            var a = s > 0 ? m.R : m.L; var b = s > 0 ? m.L : m.R; a.poleTo = a.pole0; b.poleTo = b.pole0; b.To(-0.2f * s, 1.08f, 0.46f, EnemyModels.GUARD(-s), 9f);   // 치지 않는 손은 늘 턱 앞에
            switch (st)
            {
                case "hook": a.poleTo = new Vector3(s, 0.35f, -0.5f); a.To(0.78f * s, 1.08f, -0.06f, Quaternion.Euler(0, 24f * s, 0), 9f); return new Vector3(4f, 58f * s, -4f * s);
                case "back": a.poleTo = new Vector3(s, 0.2f, 0.4f); a.To(-0.26f * s, 1.06f, 0.4f, Quaternion.Euler(0, -86f * s, 0), 9f); b.To(-0.42f * s, 0.92f, 0.1f, EnemyModels.GUARD(-s), 9f); return new Vector3(8f, -72f * s, 0);
                case "upper": a.poleTo = new Vector3(0.5f * s, -0.4f, -1f); a.To(0.36f * s, 0.56f, 0.02f, Quaternion.Euler(-24f, 0, 0), 9f); return new Vector3(26f, 34f * s, 8f * s);
                case "drop": a.poleTo = new Vector3(s, 0.6f, -0.4f); a.To(0.22f * s, 1.72f, -0.12f, Quaternion.Euler(-100f, 0, 0), 9f); b.To(-0.34f * s, 1.04f, 0.55f, Quaternion.identity, 9f); return new Vector3(-18f, 16f * s, 0);
                default: a.poleTo = new Vector3(0.8f * s, -0.3f, -0.9f); a.To(0.4f * s, 1.02f, -0.24f, Quaternion.Euler(-4f, 0, 0), 9f); return new Vector3(2f, 46f * s, 0);
            }
        }
        public static Vector3 Swing(EnemyModels.GodParts m, string st, int s)
        {
            var a = s > 0 ? m.R : m.L; var b = s > 0 ? m.L : m.R;
            switch (st)
            {
                case "hook": a.To(-0.2f * s, 1.12f, 0.95f, Quaternion.Euler(0, -72f * s, 0), 42f); return new Vector3(8f, -46f * s, 6f * s);
                case "back": a.To(0.72f * s, 1.08f, 0.78f, Quaternion.Euler(0, 50f * s, 0), 42f); return new Vector3(4f, 28f * s, 0);
                case "upper": a.poleTo = new Vector3(0.3f * s, -0.6f, 1f); a.To(0.06f * s, 1.68f, 0.56f, Quaternion.Euler(-84f, 0, 0), 42f); return new Vector3(-14f, -26f * s, -6f * s);
                case "drop": a.To(0.04f * s, 0.24f, 0.86f, Quaternion.Euler(72f, 0, 0), 45f); b.To(-0.5f * s, 1.05f, -0.2f, Quaternion.Euler(-20f, 0, 0), 30f); return new Vector3(34f, -12f * s, 0);
                default: a.poleTo = new Vector3(0.6f * s, -0.4f, 0f); a.To(-0.04f * s, 1.12f, 1.16f, Quaternion.identity, 45f); b.To(-0.2f * s, 1.14f, 0.2f, EnemyModels.GUARD(-s), 30f); return new Vector3(14f, -38f * s, 0);
            }
        }
        /// 뛰어 내려찍기의 높이(끝에서 0)
        public static float Jump(float q, float h) => q < 0.18f ? 0f : q < 0.6f ? h * Mathf.Sin((q - 0.18f) / 0.42f * Mathf.PI * 0.5f) : q < 0.85f ? h : h * (1f - (q - 0.85f) / 0.15f * ((q - 0.85f) / 0.15f));

        void SwingFx(string st, int s, Vector3 at, Vector3 f, float yw, bool yellow = false)
        {
            if (st == "hook" || st == "back") { CartoonFx.EnemySlash(at + Vector3.up * 1.25f, yw, s, 3.1f, true, yellow); Sfx.Play("slash_big", 1.15f, -3f); }
            else if (st == "upper") { ThrustFx(at + f * 1f + Vector3.up * 0.4f, (Vector3.up + f * 0.35f).normalized, 2.2f, 0.45f, yellow); Sfx.Play("slash_big", 1.4f, -3f); }
            else if (st == "drop") SlamFx(at + f * 1.3f, yellow ? 2.4f : 2f, yellow, 0.5f);
            else { ThrustFx(at + Vector3.up * 1.35f + f * 0.9f, f, 2f, 0.5f, yellow); Sfx.Play("slash_big", 1.3f, -3f); }
        }

        /// 주먹 한 번: 준비 → 닿기 rush초 전에 플레이어 앞으로 파고듦 → 타격. 패링당했으면 hitOk
        IEnumerator Fist(string mv, string st, int s, float w, float ang = 0f, float rush = 0.24f, int dmg = 1)
        {
            var dir = Around(ang); leanRate = 10f; var h = s > 0 ? mo.R : mo.L; leanTo = Wind(mo, st, s);
            yield return Windup(w, "red", () => h.t.position + Vector3.up * 0.55f, q => { if (st == "drop") bodyUp = Jump(q, 2.6f); else if (st == "upper") bodyUp = -0.12f; else bodyUp = 0f; }, () => hitLeft < rush || st == "drop" && hitLeft < w * 0.7f ? RushV(dir, 1.95f, hitLeft) : Vector3.zero, 14f);
            bodyUp = st == "upper" ? 0.3f : 0f; leanRate = 26f; leanTo = Swing(mo, st, s); if (st == "back") spinY = -330f * s; SwingFx(st, s, transform.position, Fwd, yaw);
            hitOk = StrikeRed(mv, HIT, PAR, -0.3f, dmg); if (hitOk) Nudged();
        }
        IEnumerator Breath(float t) { yield return Rest(0.3f); RestPose(); yield return Rest(t); }

        // ───────── 패턴

        /// 금빛 질주: 곧은 주먹 → 옆으로 파고드는 왼손 훅 → 회전 백블로 → 뛰어 내려찍기. 마지막을 패링하면 크게 날아감
        IEnumerator Dash()
        {
            Sfx.Play("charge", 1.1f, -5f); float k = phase2 ? 0.92f : 1f;
            yield return Fist("dash1", "straight", 1, 1.05f * k); yield return Fist("dash2", "hook", -1, 0.72f * k, 48f, 0.34f); yield return Fist("dash3", "back", 1, 0.74f * k); yield return Fist("dash4", "drop", 1, 1.1f);
            if (hitOk) { Dizzy(2.1f, 13f); yield break; }
            yield return Breath(1f);
        }

        /// 왕의 유희: 황금 구슬 주고받기. 패링할 때마다 커지고 빨라지며, 네 번째에 세트가 못 받음(차징 패링은 두 번으로 침)
        IEnumerator Rally()
        {
            yield return BackOff(6f, 0.6f); far = true; state = "act"; orb = new GameObject("rallyOrb").transform; Toon.Add(orb, Toon.Sphere(0.36f, 22), G.C("ffcf4a"), Vector3.zero, true, 0.9f); Toon.Add(orb, Toon.Torus(0.42f, 0.52f), G.C("ff7a3c"), Vector3.zero, true, 0.4f); Sfx.Play("charge", 1.3f, -3f);
            mo.R.To(0.3f, 1.55f, 0.35f, 9f); mo.L.To(-0.3f, 1.55f, 0.35f, 9f);
            for (float tt = 0f; tt < 0.75f; tt += dtA) { FaceTo(M.player.transform.position, dtA, 12f); orb.position = transform.position + Vector3.up * 2.75f; orb.localScale = Vector3.one * G.EaseOutBack(Mathf.Min(tt / 0.6f, 1f)); Move(Vector3.zero); yield return null; }
            var T = new[] { 1f, 0.86f, 0.76f, 0.68f }; int n = 0, side = 1;
            while (true)
            {
                leanRate = 26f; leanTo = Swing(mo, "straight", side); SwingFx("straight", side, transform.position, Fwd, yaw); orb.position = transform.position + Vector3.up * 1.35f + Fwd * 1.5f;
                yield return OrbOut("rally" + (n + 1), T[Mathf.Min(n, 3)]);
                if (!hitOk) { CartoonFx.EnemyPop(orb.position, 1.5f, false); Sfx.Play("break", 0.9f, -4f); Clean(); yield return Breath(0.9f); yield break; }
                n += M.player.lastParryCharged ? 2 : 1; var a = orb.position; side = -side; bool end = n >= 4; orb.localScale = Vector3.one * (1f + 0.2f * n); if (!end) { leanRate = 10f; leanTo = Wind(mo, "straight", side); }
                for (float tt = 0f; tt < (end ? 0.26f : 0.36f); tt += dtA) { float u = tt / (end ? 0.26f : 0.36f); orb.position = Vector3.Lerp(a, transform.position + Vector3.up * 1.4f + Fwd * (end ? 0.2f : 1.4f), u); FaceTo(M.player.transform.position, dtA, 12f); Trail(Player.EMP_COL, G.C("ff7416"), orb.position - a); Move(Vector3.zero); yield return null; }
                if (!end) continue;
                var at = orb.position; Clean(); CartoonFx.Star(at, 3.2f, 0.4f, 11, Fx.C_WHITE, GOLD, GOLD_D); Fx.Burst(at, GOLD, 30, 10f, 0.1f, 0.8f); Fx.Ring(at, GOLD, 4f); Sfx.Play("smash", 0.9f); M.HitFeel(0.6f, 0.09f); Direct(40); Dizzy(2.5f, 11f); yield break;
            }
        }
        void Trail(Color c, Color d, Vector3 dir) { if (dir.sqrMagnitude > 0.0001f) CartoonFx.FlyTrail(ref orbTrail, orb.position, dir.normalized, 1.9f, 0.34f, c, d); }

        /// 구슬이 T초 뒤에 플레이어에게 닿음(플레이어를 따라감). 2.4m 안에서 패링하면 되돌아감
        IEnumerator OrbOut(string mv, float T)
        {
            hitOk = false; kind = "red"; state = "wind"; var a = orb.position; bool cued = false, hurt = false; var p = M.player;
            for (float tt = 0f; ;)
            {
                tt += dtA; float u = Mathf.Min(tt / T, 1f); hitLeft = Mathf.Max(T - tt, 0f); FaceTo(p.transform.position, dtA, 12f); var was = orb.position; orb.position = Vector3.Lerp(a, p.Chest, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.45f; orb.Rotate(260f * dtA, 420f * dtA, 0f); Trail(RED, G.C("a01040"), orb.position - was);
                if (!cued && hitLeft <= FLARE_LEAD) { cued = true; FlashCue(orb.position + Vector3.up * 0.4f, "red"); }
                Move(Vector3.zero);
                if ((orb.position - p.Chest).magnitude < 2.4f && p.TryParry(orb.position)) { hitOk = true; break; }
                if (u >= 1f) { hurt = p.Hurt(orb.position, 1); break; }
                yield return null;
            }
            hitLeft = NONE; state = "act"; if (M.botOn) Debug.Log($"PTC_STRIKE who=SetBoss move={mv} kind=red d=0 parryOn={p.parryOn} charged={p.charged} dodge={p.dodgeT:0.00} -> parried={hitOk} hurt={hurt}");
        }

        /// 황금의 도발: 두 팔을 벌려 평타를 유도 → 칼을 받아 밀치고 카운터. 카운터를 패링하면 중심을 잃고, 그때 강화 평타를 맞으면 멀리 날아감
        IEnumerator Taunt()
        {
            yield return Approach(2.9f, 0.9f); bait = true; caught = false; state = "bait"; Sfx.Play("charge", 0.8f, -8f);
            for (float tt = 0f; tt < 1.8f && !caught; tt += dtA) { float b = Mathf.Sin(tt * 9f); mo.R.To(0.95f, 1.05f + 0.05f * b, 0.25f, Quaternion.Euler(-60f, 0, 0), 9f); mo.L.To(-0.95f, 1.05f - 0.05f * b, 0.25f, Quaternion.Euler(-60f, 0, 0), 9f); leanTo = new Vector3(-9f, 6f * b, 0); FaceTo(M.player.transform.position, dtA, 8f); Move(PlayerDist > 3.2f ? Fwd * 1.6f : Vector3.zero); yield return null; }
            bait = false; if (caught) Catch(); yield return Fist(caught ? "tauntcounter" : "tauntjab", caught ? "straight" : "hook", 1, caught ? 0.78f : 0.85f);
            if (hitOk) { Dizzy(2.6f, 3f); toss = true; yield break; }
            yield return Breath(0.9f);
        }

        /// 플레이어의 칼을 건틀릿으로 받아 밀쳐 냄
        void Catch()
        {
            var p = M.player; var d = ToPlayer.normalized; var at = transform.position + d * 1.4f + Vector3.up * 1.2f; CartoonFx.Star(at, 1.9f, 0.3f, 9, Fx.C_WHITE, GOLD, GOLD_D); Fx.Ring(at, GOLD, 2.4f); Fx.Burst(at, GOLD, 14, 8f, 0.07f, 0.4f); Sfx.Play("clash", 0.7f); Sfx.Play("bell", 1.5f, -8f); M.HitFeel(0.35f, 0.05f);
            Tw.Run(this, 0.16f, k => p.Nudge(d * 9f * Time.deltaTime)); if (M.botOn) Debug.Log("PTC_SET caught sword");
        }

        /// 신기루: 분신 셋이 차례로(왼쪽 질주 · 오른쪽 어퍼컷 · 앞 내려찍기) → 진짜의 곧은 주먹. 패링한 분신은 황금 유리처럼 깨짐
        IEnumerator Clones()
        {
            yield return BackOff(5.5f, 0.6f); far = true; state = "act"; mo.R.To(-0.12f, 1f, 0.42f, 9f); mo.L.To(0.12f, 0.92f, 0.42f, 9f); Sfx.Play("vanish", 1.1f); var pp = M.player.transform.position; var angs = new[] { -52f, 52f, 0f };
            for (int i = 0; i < 3; i++) { var at = M.OnNav(pp + Around(angs[i]) * (i == 2 ? 4.4f : 5.2f), pp); var c = SandClone.Make(at, size); c.Look(pp); clones.Add(c); CartoonFx.Smoke(at + Vector3.up * 1f, 1.1f, G.C("ffe9a8"), GOLD_D); }
            for (float tt = 0f; tt < 0.45f; tt += dtA) { FaceTo(M.player.transform.position, dtA, 10f); foreach (var c in clones) c.Look(M.player.transform.position); Move(Vector3.zero); yield return null; }
            yield return CloneHit(clones[0], "clone1", "straight", 1, 0.95f, false); yield return CloneHit(clones[0], "clone2", "upper", -1, 0.78f, false); yield return CloneHit(clones[0], "clone3", "drop", 1, 1.2f, true);
            far = false; yield return Fist("clone4", "straight", 1, 0.95f, 0f, 0.3f); if (hitOk) { Dizzy(2.2f, 9f); yield break; }
            yield return Breath(1f);
        }

        /// 분신 하나의 공격
        IEnumerator CloneHit(SandClone c, string mv, string st, int s, float w, bool yellow)
        {
            var p = M.player; kind = yellow ? "yellow" : "red"; state = "wind"; bool cued = false; const float R0 = 2.4f; var mark = yellow ? Sign(Telegraph.Kind.Circle, YELLOW) : null; c.leanTo = Wind(c.mo, st, s); var dir = G.Flat(c.transform.position - p.transform.position).normalized; var land = c.transform.position; c.Glow(yellow ? YELLOW : RED);
            for (float tt = 0f; ;)
            {
                tt += dtA; hitLeft = Mathf.Max(w - tt, 0f); float q = Mathf.Min(tt / w, 1f); FaceTo(p.transform.position, dtA, 8f); c.Look(p.transform.position); Move(Vector3.zero);
                if (!cued && hitLeft <= FLARE_LEAD) { cued = true; FlashCue(c.Hand(s) + Vector3.up * 0.55f, kind); }
                if (yellow) { if (q < 0.6f) land = M.OnNav(p.transform.position + dir * 1.2f, c.transform.position); c.up = Jump(q, 2.6f); mark.Circle(land, R0, q, 0.5f + 0.5f * q); if (q > 0.15f) c.Slide(land, hitLeft, dtA); }
                else if (hitLeft < 0.28f) c.Slide(M.OnNav(p.transform.position + dir * 1.9f, c.transform.position), hitLeft, dtA);
                if (tt >= w) break; yield return null;
            }
            hitLeft = NONE; state = "act"; ClearSigns(); c.up = 0f; c.leanTo = Swing(c.mo, st, s); SwingFx(st, s, yellow ? land - c.Fwd * 1.3f : c.transform.position, c.Fwd, c.yaw, yellow); bool ok = yellow ? StrikeYellow(mv, land, R0) : StrikeAt(mv, c.transform.position, HIT, PAR); clones.Remove(c); c.Vanish(ok);
        }

        /// 무한권: 수십 개의 헛주먹 속에 진짜는 일곱 번(붉은 섬광). 패링할 때마다 헛주먹이 부서짐
        IEnumerator Flurry()
        {
            if (!fistMat) fistMat = Toon.Mat(G.C("d99a2c"), true, 0.05f); int left = 57; for (int i = 0; i < left; i++) { var f = new GameObject("fist").transform; EnemyModels.GoldFist(f, fistMat); f.localScale = Vector3.zero; fists.Add(f); } float a0 = Time.time; Sfx.Play("charge", 0.9f, -3f); var kill = new[] { 3, 5, 7, 10, 12, 15, 99 }; fistOn = true; StartCoroutine(FistDance(a0));
            for (int i = 0; i < 7; i++)
            {
                yield return Fist("flurry" + (i + 1), "straight", i % 2 == 0 ? 1 : -1, i == 0 ? 1.25f : i == 4 ? 1f : phase2 ? 0.6f : 0.64f, 0f, 0.2f);   // 넷 · 한 박 쉬고 · 셋(한 번 늦어도 다시 박자를 잡게)
                if (hitOk) for (int j = 0; j < kill[i] && fists.Count > 0; j++) { var f = fists[fists.Count - 1]; fists.RemoveAt(fists.Count - 1); if (j % 3 == 0) Fx.Burst(f.position, GOLD, 5, 5f, 0.07f, 0.4f); Destroy(f.gameObject); }
            }
            fistOn = false; bool ok = hitOk; Clean(); if (ok) { Dizzy(2.4f, 10f); yield break; }
            yield return Breath(1.1f);
        }
        bool fistOn;
        /// 헛주먹의 움직임(보이기만 함)
        IEnumerator FistDance(float a0)
        {
            while (fistOn && fists.Count > 0 && !dead)
            {
                if (!Clock.Frozen(this)) { var q = Quaternion.LookRotation(Fwd); float g = Mathf.Clamp01((Time.time - a0) / 0.8f) * 0.62f * size; for (int i = 0; i < fists.Count; i++) { if (!fists[i]) continue; float ph = i * 2.399f, r = 0.45f + (i % 7) * 0.17f, z = Mathf.Abs(Mathf.Sin(Time.time * (7f + i % 4) + ph)); fists[i].position = transform.position + q * new Vector3(Mathf.Cos(ph) * r * 1.5f, 1.35f + Mathf.Sin(ph) * r * 0.75f, 0.2f + z * 1.25f); fists[i].rotation = q; fists[i].localScale = Vector3.one * g; } }
                yield return null;
            }
        }

        /// 시간차 격투(2페이즈): 세트의 주먹 → 잔상이 같은 주먹을 한 박자 늦게 → 마무리 어퍼컷
        IEnumerator EchoStep()
        {
            yield return Fist("echo1", "straight", 1, 0.95f); far = true; var c = SandClone.Make(transform.position, size); clones.Add(c); c.Look(M.player.transform.position); knock = Vector3.zero;
            for (float tt = 0f; tt < 0.12f; tt += dtA) { Move(Around(70f) * 14f); Ghost(); yield return null; }
            yield return CloneHit(c, "echo2", "straight", 1, 0.62f, false); far = false; yield return Fist("echo3", "upper", -1, 1.05f, 0f, 0.3f); if (hitOk) { Dizzy(2.2f, 9f); yield break; }
            yield return Breath(0.9f);
        }

        /// 왕의 반격(2페이즈): 기다리다가 플레이어의 평타를 받아치고 강한 주먹. 패링하면 다시 자세를 잡고, 세 번 주고받으면 밀려남
        IEnumerator Counter()
        {
            yield return Approach(3f, 0.9f);
            for (int n = 0; n < 3; n++)
            {
                bait = true; caught = false; state = "bait"; mo.R.To(0.14f, 1.02f, 0.5f, Quaternion.Euler(-70f, -20f, 0), 14f); mo.L.To(-0.14f, 0.96f, 0.56f, Quaternion.Euler(-70f, 20f, 0), 14f); leanTo = new Vector3(6f, 0, 0); leanRate = 14f;
                for (float tt = 0f; tt < 1.6f && !caught; tt += dtA) { FaceTo(M.player.transform.position, dtA, 12f); Move(PlayerDist > 3.4f ? Fwd * 2.2f : Vector3.zero); yield return null; }
                bait = false; if (!caught) { yield return Fist("counterjab", "hook", -1, 0.85f); if (hitOk) { Dizzy(1.6f, 6f); yield break; } yield return Breath(0.8f); yield break; }
                Catch(); Fx.ParryText(AimPoint + Vector3.up * 0.5f, false, false, 0.9f, null, true); yield return Fist("counter" + (n + 1), "straight", n % 2 == 0 ? 1 : -1, 0.78f, 0f, 0.26f); if (!hitOk) { yield return Breath(0.9f); yield break; }
                yield return Rest(0.12f);
            }
            Dizzy(2.8f, 13f);
        }

        // ───────── 등장 · 황금해방 · 천공붕권

        /// 하늘에서 떨어져 둥근 모래 물결 → 손짓
        protected override IEnumerator Enter()
        {
            state = "scene"; FaceInstant(M.player.transform.position); bodyUp = 12f; mo.R.To(0.3f, 0.3f, 0.6f, 20f); mo.L.To(-0.5f, 1.1f, -0.3f, 20f); leanTo = new Vector3(30f, 0, 0); Sfx.Play("swoosh", 0.6f);
            for (float tt = 0f; tt < 0.5f; tt += dtA) { float u = tt / 0.5f; bodyUp = 12f * (1f - u * u); Move(Vector3.zero); yield return null; }
            bodyUp = 0f; Land(3.2f); yield return Rest(0.55f, 6f, null, "scene"); RestPose(); yield return Rest(0.25f, 6f, null, "scene");
            M.hud.Banner("GOLDEN FIST — SET", "황금권왕 세트", GOLD, 1.3f);
            for (float tt = 0f; tt < 0.7f; tt += dtA) { mo.R.To(0.3f, 0.98f, 0.95f, Quaternion.Euler(-70f + 26f * Mathf.Sin(tt * 18f), 0, 0), 16f); leanTo = new Vector3(-6f, -14f, 0); FaceTo(M.player.transform.position, dtA, 8f); Move(Vector3.zero); yield return null; }
            RestPose();
        }
        /// 천공붕권의 연타를 받아칠 때마다: KANG! · KLANG! · KANG! · KLANG! · CRACK!
        static readonly List<ComicWord.W> SKY = new List<ComicWord.W> { ComicWord.W.Kang, ComicWord.W.Klang, ComicWord.W.Kang, ComicWord.W.Klang, ComicWord.W.Crack };
        void Land(float r)
        {
            var at = transform.position; Sfx.Play("smash", 0.6f); M.AddShake(0.75f); M.FovKick(0.6f); CartoonFx.FoeCrack(at, r * 0.9f, 1.4f); Fx.Ring(at + Vector3.up * 0.15f, G.C("ffe0a0"), r * 1.7f, true); Fx.Burst(at + Vector3.up * 0.3f, G.C("e8c890"), 26, 8f, 0.1f, 0.8f);
            for (int i = 0; i < 9; i++) CartoonFx.Smoke(at + Quaternion.Euler(0, i * 40f, 0) * Vector3.forward * r * 0.7f + Vector3.up * 0.2f, 1.1f, G.C("f6e4bb"), G.C("c9a266"));
        }

        /// 황금해방: 무거운 건틀릿이 떨어지고 몸이 가벼워짐
        protected override IEnumerator PhaseTwo()
        {
            for (float tt = 0f; tt < 0.6f; tt += dtA) { float k = tt / 0.6f; mo.R.To(0.5f, 0.55f, 0.3f, 9f); mo.L.To(-0.5f, 0.55f, 0.3f, 9f); leanTo = new Vector3(18f * k, 0, 0); body.localScale = Vector3.one * size * (1f + 0.02f * Mathf.Sin(tt * 70f)); FaceTo(M.player.transform.position, dtA, 6f); if (tt % 0.08f < dtA) Fx.Converge(AimPoint, GOLD, 2.6f); Move(Vector3.zero); yield return null; }
            body.localScale = Vector3.one * size; mo.cR.SetParent(mo.gR, true); mo.cL.SetParent(mo.gL, true); Shed(mo.gR, 1f); Shed(mo.gL, -1f); bare = true; speed = 4.6f; mo.R.To(1f, 1.15f, 0.1f, 22f); mo.L.To(-1f, 1.15f, 0.1f, 22f); leanTo = new Vector3(-18f, 0, 0); leanRate = 18f;
            Sfx.Play("roar", 1.35f); M.AddShake(0.7f); M.FovKick(0.6f); Fx.Ring(transform.position + Vector3.up * 0.2f, GOLD, 7f, true); CartoonFx.Roar(transform.position + Vector3.up * 1.7f, GOLD, GOLD_D); foreach (var m in mo.eyes) m.SetColor("_BaseColor", G.C("ff9a3c")); M.hud.Banner("세트가 건틀릿을 벗었다!", "더 빨라집니다", GOLD, 1.4f);
            yield return Rest(1.1f, 4f, null, "scene"); RestPose();
        }
        /// 건틀릿 하나가 바닥에 쿵 떨어져 금이 가고 사라짐
        void Shed(Transform g, float s)
        {
            if (!g) return; g.SetParent(null, true); var a = g.position; var b = transform.position + transform.right * s * 1.5f + Fwd * 0.5f + Vector3.up * 0.3f; var q = g.rotation; float k0 = g.localScale.x;
            Tw.Run(g.gameObject.AddComponent<Dummy>(), 0.34f, k => { if (g) { g.position = Vector3.Lerp(a, b, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.7f; g.rotation = q * Quaternion.Euler(200f * k, 0, 0); } }, () => { if (!g) return; Sfx.Play("smash", 0.75f, -2f); M.AddShake(0.35f); CartoonFx.FoeCrack(b, 1.6f, 1.6f); CartoonFx.Smoke(b, 0.9f, G.C("f6e4bb"), G.C("c9a266")); Destroy(g.gameObject, 3f); });
        }

        /// 천공붕권(20%에서 한 번): 빠른 빨강 5타 → 솟구쳐 → 파란 주먹(기를 다 모은 채 계속 쥐고 있으면 받아 냄)
        protected override IEnumerator Final()
        {
            M.SetBossMood(true); Sfx.Play("charge", 0.7f); M.hud.Banner("천공붕권", "", GOLD, 0.7f); var st = new[] { "straight", "hook", "straight", "hook", "upper" };
            for (int i = 0; i < 5; i++) { yield return Fist("sky" + (i + 1), st[i], i % 2 == 0 ? 1 : -1, i == 0 ? 1.15f : 0.6f, 0f, 0.2f); if (hitOk) ComicWord.Say(SKY[i], Fx.TakeParry(M.player.Chest + Vector3.up) + Vector3.up * (i == 4 ? 0.2f : 1.1f), i == 4 ? 2f : 1.6f); }
            yield return Rest(0.5f, 8f, null, "scene");   // CRACK!이 「버텨라!」와 겹치지 않게 한숨 돌림
            // 솟구침 + 파란 신호
            var p = M.player; const float T = 3.2f; M.blueOn = true; M.blueIn = T; kind = "blue"; far = true; FlashCue(AimPoint + Vector3.up * 1f, "blue"); Sfx.Play("swoosh", 0.7f); M.hud.Banner("버텨라!", "파란 빛 = 우클릭(차징 패링)을 계속 누르고 있기", Color.Lerp(BLUE, Color.white, 0.2f), 1.8f); var mark = Sign(Telegraph.Kind.Circle, BLUE);
            mo.R.To(0.25f, 1.75f, 0f, Quaternion.Euler(-70f, 0, 0), 9f); mo.L.To(-0.5f, 0.8f, 0.3f, 9f); leanTo = new Vector3(-16f, 0, 0); bool cue2 = false;
            while (M.blueIn > 0f)
            {
                M.blueIn -= dtA; float gone = T - M.blueIn; bodyUp = M.blueIn < 0.16f ? 7f * Mathf.Max(M.blueIn, 0f) / 0.16f : 7f * G.Smooth(Mathf.Clamp01(gone / 0.7f)); mark.Circle(p.transform.position, 2.3f, Mathf.Clamp01(gone / T), 1f); SetGlow("blue", 1f); Move(RushV(Around(0f), 1.3f, Mathf.Max(M.blueIn, 0.12f)) * (gone > 0.5f ? 1f : 0f)); FaceTo(p.transform.position, dtA, 12f);
                if (!cue2 && M.blueIn < FLARE_LEAD) { cue2 = true; FlashCue(transform.position + Vector3.up * 5.5f, "blue"); }
                yield return null;
            }
            ClearSigns(); SetGlow("", 0f); bodyUp = 0f; leanRate = 30f; leanTo = Swing(mo, "drop", 1); bool ok = M.BlueHit(transform.position, true); if (M.botOn) Debug.Log($"PTC_BLUE {(ok ? "ok" : "fail")}");
            M.SetBossMood(false); Land(2.6f);
            if (ok) { M.OnFinaleParry(p.Chest + ToPlayer.normalized * -0.8f); CartoonFx.Focus(p.Chest, 6f, 0.5f); M.Mono(0.32f); Fx.ParryText(p.Chest + Vector3.up * 0.4f, true, false, 1.35f, "PARRY!!!"); p.spinReady = true; p.SetEmpowered(true); Direct(60); Dizzy(3.6f, 13f); yield break; }
            p.Hurt(transform.position, 2, true); yield return Breath(1.2f);
        }
    }

    /// Tw가 붙을 자리(따로 떨어져 나간 조각)
    public class Dummy : MonoBehaviour { }

    /// 황금 유리빛 세트(신기루 분신 · 잔상). 스스로는 아무것도 안 하고 세트의 대본이 움직임
    public class SandClone : MonoBehaviour
    {
        static readonly Color CLONE = G.C("e09a3e");   // 노란 신호와 헷갈리지 않게 호박색
        public EnemyModels.GodParts mo; public float yaw, up; public Vector3 leanTo; Vector3 lean; Transform body; Material mat; bool gone;
        public Vector3 Fwd => G.Fwd(yaw);
        public Vector3 Hand(int s) => (s > 0 ? mo.R : mo.L).t.position;
        public static SandClone Make(Vector3 at, float size)
        {
            var c = new GameObject("clone").AddComponent<SandClone>(); c.transform.position = at; c.body = Toon.Node(c.transform, "body", Vector3.zero).transform; c.body.localScale = Vector3.one * size; c.mat = Toon.Mat(CLONE, true, 0.12f); c.mo = EnemyModels.SetGod(c.body, c.mat); return c;
        }
        public void Look(Vector3 p) { var d = G.Flat(p - transform.position); if (d.sqrMagnitude > 0.01f) yaw = G.YawTo(d); transform.rotation = Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0); }
        public void Slide(Vector3 to, float left, float dt) => transform.position = Vector3.MoveTowards(transform.position, new Vector3(to.x, 0, to.z), Mathf.Min((to - transform.position).magnitude / Mathf.Max(left, 0.03f), 36f) * dt);
        public void Glow(Color c) => mat.SetColor("_EmissionColor", Color.Lerp(CLONE, c, 0.7f) * 0.6f);
        void LateUpdate()
        {
            if (gone || Clock.Stopped) return; float dt = Time.deltaTime; foreach (var l in mo.limbs) l.Step(dt); lean = Vector3.Lerp(lean, leanTo, G.Damp(18f, dt)); body.localRotation = Quaternion.Euler(lean); body.localPosition = Vector3.up * up;
        }
        /// 패링당하면 황금 유리처럼 깨지고, 아니면 스르르 사라짐
        public void Vanish(bool broken)
        {
            gone = true; var at = transform.position + Vector3.up * 1.3f;
            if (broken) { for (int i = 0; i < 3; i++) Fx.Burst(at + Vector3.up * (i - 1) * 0.5f, i == 1 ? Color.white : G.C("ffd45c"), 14, 9f, 0.12f, 0.7f); Fx.Ring(at, G.C("ffd45c"), 3f); Sfx.Play("break", 1.5f); Destroy(gameObject); return; }
            Tw.Run(this, 0.3f, k => { if (body) body.localScale *= 1f - 0.12f * k; }, () => Destroy(gameObject), 0.18f); CartoonFx.Smoke(at, 0.9f, G.C("ffe9a8"), G.C("d08a1c"));
        }
    }
}
