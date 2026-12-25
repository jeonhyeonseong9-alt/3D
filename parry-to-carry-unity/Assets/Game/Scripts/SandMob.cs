using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Ptc
{
    /// 2스테이지 잡몹의 공통 행동. 기다릴 때는 고블린처럼 플레이어를 둘러싸고(원거리는 궁수처럼 거리를 두고), 공격 차례(토큰)를 받으면
    /// 패턴 하나를 골라 그 패턴의 시작 거리까지 다가간 뒤 대본(EnemyAct)대로 공격함. 체력 · 피해는 2-1(깊이 13) ~ 2-5(깊이 21) 기준.
    public abstract class SandMob : Enemy
    {
        protected struct Pat { public string id; public float weight, start; public bool yellow; public Pat(string i, float w, float s, bool y = false) { id = i; weight = w; start = s; yellow = y; } }

        public float atkCd = 0.8f;
        protected float speed = 3f, hop, sway, strafe = 1f, flipCd, nearR = 6f, farR = 10f;
        protected string pat = ""; string lastPat = "";
        protected EnemyModels.SandParts mo;
        protected Vector3 lean, leanTo; protected float leanRate = 10f, bodyUp;   // 몸통 기울기(x 앞뒤, y 비틀기, z 옆)
        protected float parryStun = 1.5f, parryPush = 7f, redR = 3.6f, yellowR = 3.2f;

        protected abstract Pat[] Pats { get; }
        protected abstract IEnumerator Run(string id);

        public override bool Telegraphing => hitLeft < 90f;
        public override float HitIn => hitLeft;
        public override float RedR => redR;
        public override float YellowR => yellowR;
        public override string ArmorNow => Acting && kind == "yellow" && hitLeft < 90f ? "super" : "";
        public override bool WantsToken
        {
            get
            {
                if (dead || !alerted || reactT > 0f || stun > 0f || state != "wait" || atkCd > 0f) return false;
                if (Melee) return engaged;
                var pp = M.player.transform.position; return PlayerDist < 15f && M.HasLos(transform.position, pp);
            }
        }

        public override void GrantToken()
        {
            base.GrantToken(); state = "approach"; t = 0f;
            float total = 0f; foreach (var p in Pats) total += Weight(p);
            float r = Random.value * total; pat = Pats[0].id;
            foreach (var p in Pats) { r -= Weight(p); if (r <= 0f && Weight(p) > 0f) { pat = p.id; break; } }
            if (M.forcePat != "") foreach (var p in Pats) if (p.id == M.forcePat) pat = p.id;
            lastPat = pat;
        }

        /// 같은 노란 공격은 연달아 쓰지 않고, 방금 쓴 패턴은 덜 나옴
        float Weight(Pat p) => M.forceKind != "" && p.yellow != (M.forceKind == "yellow") ? 0f : p.id != lastPat ? p.weight : p.yellow ? 0f : p.weight * 0.4f;
        float StartR { get { foreach (var p in Pats) if (p.id == pat) return p.start; return 2.3f; } }

        public override void Interrupt(float tt)
        {
            base.Interrupt(tt);
            StopAct(); state = "wait"; atkCd = Mathf.Max(atkCd, 0.8f); RestPose();
        }

        protected virtual void RestPose() { mo.R?.Home(); mo.L?.Home(); leanTo = Vector3.zero; bodyUp = 0f; body.localScale = Vector3.one; }

        protected override void Die() { StopAct(); base.Die(); }
        protected virtual void OnDestroy() => ClearSigns();

        /// 패링당함: 휘청이며 밀려남
        protected void Parried(float k = 1f)
        {
            var away = -ToPlayer; away = away.magnitude > 0.01f ? away.normalized : -Fwd;
            Interrupt(parryStun * k); knock = away * parryPush; stunVisible = true;
            if (mo.R != null) mo.R.To(mo.R.rest.x + 0.12f, mo.R.rest.y + 0.35f, mo.R.rest.z - 0.35f); leanTo = new Vector3(-16f, 0, 0);
        }

        /// 연속 공격의 중간을 패링당함: 살짝 튕기고 이어서 침
        protected void Nudged() { var a = -ToPlayer; knock = (a.magnitude > 0.01f ? a.normalized : -Fwd) * 2.2f; }

        protected override void IdleAnim(Vector3 v, float dt) => Walk(v, dt);

        protected virtual void Walk(Vector3 v, float dt)
        {
            if (v.magnitude > 0.3f) { hop += dt * (6f + v.magnitude * 1.5f); bodyUp = Mathf.Abs(Mathf.Sin(hop)) * 0.11f; leanTo = new Vector3(0, 0, Mathf.Sin(hop) * 4f); }
            else { bodyUp = Mathf.Lerp(bodyUp, 0f, G.Damp(10f, dt)); leanTo = Vector3.zero; }
        }

        protected override void Tick(float dt)
        {
            if (Acting)
            {
                bool on = StepAct(dt);
                if (!on && state != "wait") { GiveBackToken(); state = "wait"; benchT = Goblin.BENCH_T; atkCd = Random.Range(1.4f, 2.6f); SetGlow("", 0f); ClearSigns(); RestPose(); }
                return;
            }
            var p = M.player; var to = ToPlayer; float d = to.magnitude;
            if (state == "approach")
            {
                FaceTo(p.transform.position, dt, 14f); t += dt;
                bool go = d < StartR && (StartR < 3f || M.HasLos(transform.position, p.transform.position));
                var target = p.transform.position - to.normalized * GameMain.INNER_R; var off = G.Flat(target - transform.position);
                var v = !go && off.magnitude > 0.2f ? M.NavDir(transform.position, target) * speed * 1.3f : Vector3.zero;
                Walk(v, dt); Move(v);
                if (go) { state = "act"; Play(Run(pat)); }
                else if (t > 3.5f) { GiveBackToken(); state = "wait"; atkCd = 0.5f; }
                return;
            }
            atkCd -= dt; benchT -= dt;
            if (Melee) Surround(dt, to, d); else KeepAway(dt, to, d);
        }

        /// 근접: 포위 자리를 따라 돌고, 안쪽 적은 가끔 한 발 들어왔다 빠짐(고블린과 같음)
        void Surround(float dt, Vector3 to, float d)
        {
            var pp = M.player.transform.position; FaceTo(pp, dt); sway += dt;
            var target = M.SlotWorld(this); var outv = G.Flat(target - pp);
            if (outv.magnitude > 0.01f && engaged) target = pp + outv.normalized * Mathf.Max(outv.magnitude + Mathf.Sin(sway * 1.7f + hop) * 0.45f, GameMain.INNER_R + 0.7f);
            var off = G.Flat(target - transform.position); var v = Vector3.zero;
            if (off.magnitude > 0.15f) { float sp = off.magnitude > 1.5f ? speed : 2.3f; if (!engaged) sp = Mathf.Min(sp, speed * 0.55f); v = M.NavDir(transform.position, target) * Mathf.Min(sp, off.magnitude * 5f); }
            if (d < GameMain.INNER_R + 0.5f + radius * 0.4f || (!engaged && d < M.OuterR + 0.6f)) v -= to.normalized * 2f;
            v += M.Separation(this) * 1.5f + M.D.WallPush(transform.position, radius + 0.6f) * 1.4f;
            Walk(v, dt); Move(v);
        }

        /// 원거리: 거리를 두고 옆걸음(궁수와 같음)
        void KeepAway(float dt, Vector3 to, float d)
        {
            var pp = M.player.transform.position; FaceTo(pp, dt, 8f); var dir = to.normalized; var side = new Vector3(-dir.z, 0, dir.x); var v = side * strafe * 1.3f;
            if (!M.HasLos(transform.position, pp)) v = M.NavDir(transform.position, pp) * 2.6f;
            else if (d < (M.huddle ? 2.6f : nearR)) v += Back(-dir) * 2.5f;
            else if (d > farR) v += M.NavDir(transform.position, pp) * 2.4f;
            flipCd -= dt;
            if (flipCd <= 0f && v.magnitude > 0.1f && Blocked(v.normalized, 1f + radius)) { flipCd = 0.6f; strafe = -strafe; v = side * strafe * 1.3f; }
            v += M.D.WallPush(transform.position, radius + 0.8f) * 1.8f; Walk(v, dt); Move(v);
        }

        bool Blocked(Vector3 dir, float dist) => NavMesh.Raycast(transform.position, transform.position + dir * dist, out _, Level.ENEMY_AREAS);
        Vector3 Back(Vector3 b) { if (!Blocked(b, 1.6f)) return b; var s = new Vector3(-b.z, 0, b.x); return !Blocked(s, 1.6f) ? s : !Blocked(-s, 1.6f) ? -s : Vector3.zero; }

        void LateUpdate()
        {
            if (dead || mo == null || Clock.Frozen(this)) return;
            float dt = Time.deltaTime; mo.R?.Step(dt); mo.L?.Step(dt);
            lean = Vector3.Lerp(lean, leanTo, G.Damp(leanRate, dt)); body.localRotation = Quaternion.Euler(lean); var lp = body.localPosition; lp.y = bodyUp; body.localPosition = lp;
            Pose(dt);
        }
        protected virtual void Pose(float dt) { }

        protected void Setup(int hp0, float sp, float barY, float r, float h)
        {
            maxHp = hp = hp0; speed = sp; state = "wait"; SetupBase(barY, r, h); hop = Random.value * 6.28f; strafe = Random.value < 0.5f ? 1f : -1f; atkCd = Random.Range(0.6f, 1.8f);
        }
        protected void Finish(EnemyModels.SandParts p) { mo = p; glowMats.AddRange(p.glow); CollectMats(body); }
        protected static Quaternion Q(float x, float y = 0f, float z = 0f) => Quaternion.Euler(x, y, z);
    }

    // ───────── 미라 병사

    /// 🔴 붕대 휘두르기 · 🔴 붕대를 길게 뻗기(5.6m 띠) · 🟡 양팔 내려치기
    public class Mummy : SandMob
    {
        static Pat[] P => new[] { new Pat("swing", 3f, 2.3f), new Pat("reach", 3f, 5f), new Pat("slam", 1.5f, 2.2f, true) };
        protected override Pat[] Pats => P;
        const float LEN = 5.6f;
        Transform band; float bandL;

        public override void Build(int depth)
        {
            Setup(44 + depth * 2, 2.7f, 1.7f, 0.45f, 1.2f); Finish(EnemyModels.Mummy(body));
            band = EnemyModels.Bandage(transform, mo.glow[0]); band.gameObject.SetActive(false);
        }
        protected override IEnumerator Run(string id) => id == "reach" ? Reach() : id == "slam" ? Slam() : Swing();
        protected override void RestPose() { base.RestPose(); if (band) band.gameObject.SetActive(false); }

        IEnumerator Swing()
        {
            redR = 3.6f; Sfx.Play("warn", 1f, -9f); mo.R.To(0.6f, 0.95f, -0.25f, Q(-40f), 9f); leanTo = new Vector3(-6f, 28f, 0);
            yield return Windup(0.8f, "red", () => mo.R.t.position + Vector3.up * 0.35f);
            mo.R.To(-0.25f, 0.55f, 0.62f, Q(20f), 40f); leanTo = new Vector3(8f, -32f, 0); leanRate = 24f;
            CartoonFx.EnemySlash(transform.position + Vector3.up * 0.75f, yaw, 1f, 2.8f, false, false); Sfx.Play("slash", 0.85f);
            if (StrikeRed("swing", 3f, 3.6f)) { Parried(); yield break; }
            yield return Rest(0.3f); leanRate = 10f; RestPose(); yield return Rest(0.45f);
        }

        IEnumerator Reach()
        {
            redR = 7f; Sfx.Play("warn", 0.85f, -8f); var lane = Sign(Telegraph.Kind.Lane, RED); var dir = Fwd; float tt = 0f; const float W = 1.05f;
            mo.R.To(0.42f, 0.8f, -0.42f, Q(-20f), 8f); mo.L.To(-0.3f, 0.7f, 0.5f, 8f); leanTo = new Vector3(-12f, 20f, 0);
            yield return Windup(W, "red", () => mo.R.t.position + Vector3.up * 0.35f, q => { tt = q * W; if (tt < W - 0.2f) dir = Fwd; lane.Lane(transform.position + dir * 0.5f, dir, LEN, 1.1f, q, 0.5f + 0.4f * q); }, null, 9f);
            ClearSigns(); mo.R.To(0.12f, 0.72f, 0.85f, Q(0), 40f); leanTo = new Vector3(14f, -14f, 0);
            band.gameObject.SetActive(true); band.position = transform.position + Vector3.up * 0.72f + dir * 0.6f; band.rotation = Quaternion.LookRotation(dir); bandL = LEN - 0.6f;
            Tw.Run(this, 0.3f, k => { if (band) band.localScale = new Vector3(1f, 1f, bandL * (k < 0.25f ? k * 4f : 1f - (k - 0.25f) / 0.75f)); }, () => { if (band) band.gameObject.SetActive(false); });
            ThrustFx(transform.position + Vector3.up * 0.72f + dir * 0.6f, dir, bandL, 0.3f); Sfx.Play("slash", 0.7f);
            if (StrikeLane("reach", transform.position, dir, LEN, 0.55f)) { Parried(); yield break; }
            yield return Rest(0.35f); RestPose(); yield return Rest(0.55f);
        }

        IEnumerator Slam()
        {
            yellowR = 3.6f; const float R0 = 2.3f; Sfx.Play("warn_spike", 0.8f, -4f); Sfx.Play("charge"); var mark = Sign(Telegraph.Kind.Circle, YELLOW); var c = transform.position + Fwd * 0.9f;
            mo.R.To(0.25f, 1.45f, 0f, Q(-60f), 6f); mo.L.To(-0.25f, 1.45f, 0f, Q(-60f), 6f); leanTo = new Vector3(-14f, 0, 0);
            yield return Windup(1.5f, "yellow", () => AimPoint + Vector3.up * 0.7f, q => { if (q < 0.72f) c = transform.position + Fwd * 0.9f; mark.Circle(c, R0, 1f - (1f - q) * (1f - q), q); body.localScale = new Vector3(1f - 0.07f * q, 1f + 0.12f * q, 1f - 0.07f * q); }, null, 5f);
            ClearSigns(); body.localScale = Vector3.one; mo.R.To(0.22f, 0.15f, 0.72f, Q(40f), 40f); mo.L.To(-0.22f, 0.15f, 0.72f, Q(40f), 40f); leanTo = new Vector3(26f, 0, 0); SlamFx(c, R0, true);
            if (StrikeYellow("slam", c, R0)) { Parried(); yield break; }
            yield return Rest(0.5f); RestPose(); yield return Rest(0.4f);
        }
    }

    // ───────── 코브라

    /// 🔴 빠른 물기 · 🔴 몸을 젖히고 기다렸다가 물기(기다리는 시간이 매번 다름) · 🟡 꼬리 휘돌리기
    public class Cobra : SandMob
    {
        static Pat[] P => new[] { new Pat("bite", 3f, 2.9f), new Pat("sway", 2.6f, 2.9f), new Pat("tail", 1.5f, 2.2f, true) };
        protected override Pat[] Pats => P;
        Vector3 nk, nkTo; float nkZ, nkZTo, nkRate = 8f, spinY;

        public override void Build(int depth) { Setup(38 + depth * 2, 3.1f, 1.75f, 0.5f, 1.2f); Finish(EnemyModels.Cobra(body)); redR = 4f; }
        protected override IEnumerator Run(string id) => id == "sway" ? Bite(Random.Range(1.2f, 1.9f), true) : id == "tail" ? Tail() : Bite(0.68f, false);
        protected override void RestPose() { base.RestPose(); nkTo = Vector3.zero; nkZTo = 0f; nkRate = 8f; }
        protected override void Walk(Vector3 v, float dt) { hop += dt * (3f + v.magnitude * 1.6f); bodyUp = 0f; leanTo = Vector3.zero; if (!Acting) nkTo = new Vector3(0, Mathf.Sin(hop) * 9f, Mathf.Sin(hop * 0.8f) * 7f); }
        protected override void Pose(float dt)
        {
            float k = G.Damp(nkRate, dt); nk = Vector3.Lerp(nk, nkTo, k); nkZ = Mathf.Lerp(nkZ, nkZTo, k); mo.neck.localRotation = Quaternion.Euler(nk); mo.neck.localPosition = new Vector3(0, 0.42f, -0.04f + nkZ);
            mo.head.localRotation = Quaternion.Slerp(Quaternion.Inverse(Quaternion.Euler(nk.x, 0, nk.z)), Quaternion.identity, 0.35f); if (spinY > 0f) { spinY = Mathf.Max(spinY - dt * 1300f, 0f); body.localRotation *= Quaternion.Euler(0, spinY, 0); }
        }

        IEnumerator Bite(float w, bool wait)
        {
            Sfx.Play("warn", wait ? 0.8f : 1.2f, -8f); nkRate = 9f; nkTo = new Vector3(wait ? -34f : -22f, 0, 0); nkZTo = -0.12f; float tt = 0f;
            yield return Windup(w, "red", () => mo.head.position + Vector3.up * 0.4f, q => { tt = q * w; if (wait) nkTo = new Vector3(-34f, Mathf.Sin(tt * 5f) * 8f, Mathf.Sin(tt * 5f) * 10f); }, () => tt > w - 0.14f && PlayerDist > 1.9f ? Fwd * 13f : Vector3.zero, 10f);
            nkRate = 38f; nkTo = new Vector3(62f, 0, 0); nkZTo = 0.34f; ThrustFx(transform.position + Vector3.up * 0.9f + Fwd * 0.5f, Fwd, 1.5f, 0.34f); Sfx.Play("slash", 1.25f);
            if (StrikeRed(wait ? "sway" : "bite", 2.9f, 4f)) { nkTo = new Vector3(-40f, 0, 0); Parried(); yield break; }
            yield return Rest(0.25f); RestPose(); yield return Rest(0.6f);
        }

        IEnumerator Tail()
        {
            yellowR = 3.2f; const float R0 = 2.7f; Sfx.Play("warn_spike", 1f, -4f); Sfx.Play("charge", 1.2f); var mark = Sign(Telegraph.Kind.Circle, YELLOW); nkTo = new Vector3(24f, 0, 0);
            yield return Windup(1.45f, "yellow", () => AimPoint + Vector3.up * 0.7f, q => { float e = 1f - (1f - q) * (1f - q); mark.Circle(transform.position, R0, e, q); body.localScale = new Vector3(1f + 0.12f * e, 1f - 0.16f * e, 1f + 0.12f * e); leanTo = new Vector3(0, 70f * e, 0); }, null, 0f);
            ClearSigns(); body.localScale = Vector3.one; leanTo = Vector3.zero; spinY = 360f; Fx.Ring(transform.position + Vector3.up * 0.15f, YELLOW, R0, true); CartoonFx.EnemySpin(transform.position + Vector3.up * 0.35f, yaw, R0); Sfx.Play("smash", 1f); M.AddShake(0.35f);
            if (StrikeYellow("tail", transform.position, R0)) { Parried(); yield break; }
            yield return Rest(0.3f); RestPose(); yield return Rest(0.55f);
        }
    }

    // ───────── 아누비스 병사

    /// 🔴🔴 창 두 번 찌르기 · 🔴 달려들며 찌르기(띠) · 🟡 창 크게 휘두르기
    public class Anubis : SandMob
    {
        static Pat[] P => new[] { new Pat("double", 3f, 3.1f), new Pat("lunge", 2.4f, 6.2f), new Pat("sweep", 1.5f, 2.6f, true) };
        protected override Pat[] Pats => P;
        float spinY;

        public override void Build(int depth) { Setup(56 + depth * 2, 3f, 2.05f, 0.45f, 1.4f); Finish(EnemyModels.Anubis(body)); redR = 4.4f; }
        protected override IEnumerator Run(string id) => id == "lunge" ? Lunge() : id == "sweep" ? Sweep() : Double();
        protected override void Pose(float dt) { if (spinY > 0f) { spinY = Mathf.Max(spinY - dt * 1200f, 0f); body.localRotation *= Quaternion.Euler(0, -spinY, 0); } }

        void Back(float k = 10f) { mo.R.To(0.36f, 0.72f, -0.45f, Q(0, -3f), k); mo.L.To(-0.12f, 0.68f, 0.32f, k); leanTo = new Vector3(-4f, 26f, 0); }
        bool Thrust(string mv)
        {
            mo.R.To(0.14f, 0.72f, 0.75f, Q(0, -3f), 45f); mo.L.To(-0.2f, 0.66f, 0.1f, 30f); leanTo = new Vector3(8f, -20f, 0); ThrustFx(transform.position + Vector3.up * 0.8f + Fwd * 1.1f, Fwd, 2.3f, 0.26f); Sfx.Play("slash", 1.1f);
            return StrikeRed(mv, 3.7f, 4.4f, 0.35f);
        }

        IEnumerator Double()
        {
            Sfx.Play("warn", 1f, -9f); Back(); yield return Windup(0.82f, "red", () => mo.tip.position + Vector3.up * 0.3f);
            if (Thrust("double1")) Nudged();
            for (float w = 0f; w < 0.12f; w += dtA) { Move(Vector3.zero); yield return null; }
            Back(16f); yield return Windup(0.6f, "red", () => mo.tip.position + Vector3.up * 0.3f, null, () => PlayerDist > 3f ? Fwd * 3f : Vector3.zero, 10f);
            if (Thrust("double2")) { Parried(); yield break; }
            yield return Rest(0.35f); RestPose(); yield return Rest(0.5f);
        }

        IEnumerator Lunge()
        {
            redR = 8f; Sfx.Play("warn", 0.8f, -7f); var lane = Sign(Telegraph.Kind.Lane, RED); var dir = Fwd; float tt = 0f, run = 0f; const float W = 1.15f, D = 0.2f;
            Back(8f); yield return Windup(W, "red", () => mo.tip.position + Vector3.up * 0.3f,
                q => { tt = q * W; if (tt < W - D - 0.12f) { dir = Fwd; run = Mathf.Clamp(PlayerDist - 2f, 0f, 4.6f); } if (tt < W - D) lane.Lane(transform.position, dir, run + 3.2f, 1.1f, tt / (W - D), 0.5f + 0.4f * q); else { mo.R.To(0.14f, 0.72f, 0.75f, Q(0, -3f), 40f); leanTo = new Vector3(14f, -14f, 0); } },
                () => tt > W - D ? dir * (run / D) : Vector3.zero, 9f);
            ClearSigns(); redR = 4.4f; ThrustFx(transform.position + Vector3.up * 0.8f + dir * 1.1f, dir, 2.4f, 0.3f); Sfx.Play("slash_big", 1.15f, -3f);
            if (StrikeRed("lunge", 3.6f, 4.4f, 0.3f)) { Parried(); yield break; }
            yield return Rest(0.4f); RestPose(); yield return Rest(0.6f);
        }

        IEnumerator Sweep()
        {
            yellowR = 3.7f; const float R0 = 3.2f; Sfx.Play("warn_spike", 0.9f, -4f); Sfx.Play("charge", 0.9f); var mark = Sign(Telegraph.Kind.Circle, YELLOW); mo.R.To(0.5f, 0.75f, -0.2f, Q(0, 100f), 8f); mo.L.To(0.1f, 0.72f, 0.3f, 8f);
            yield return Windup(1.6f, "yellow", () => AimPoint + Vector3.up * 0.9f, q => { float e = 1f - (1f - q) * (1f - q); mark.Circle(transform.position, R0, e, q); leanTo = new Vector3(8f * e, 60f * e, 0); }, null, 0f);
            ClearSigns(); spinY = 360f; leanTo = Vector3.zero; mo.R.To(0.5f, 0.7f, 0.2f, Q(0, 80f), 40f); Fx.Ring(transform.position + Vector3.up * 0.15f, YELLOW, R0, true); CartoonFx.EnemySpin(transform.position + Vector3.up * 0.7f, yaw, R0); Sfx.Play("smash", 0.9f); M.AddShake(0.45f);
            if (StrikeYellow("sweep", transform.position, R0)) { Parried(); yield break; }
            yield return Rest(0.4f); RestPose(); yield return Rest(0.6f);
        }
    }

    // ───────── 석상 수호자

    /// 체력이 많고 느림. 🔴 느린 주먹 · 🔴🔴 두 손 번갈아 내려치기 · 🟡 땅을 내려쳐 둥근 충격파
    public class Guardian : SandMob
    {
        static Pat[] P => new[] { new Pat("punch", 2.6f, 2.8f), new Pat("alt", 2.6f, 2.6f), new Pat("pound", 1.6f, 3.4f, true) };
        protected override Pat[] Pats => P;

        public override void Build(int depth) { Setup(104 + depth * 3, 2.1f, 2.35f, 0.75f, 1.9f); Finish(EnemyModels.Guardian(body)); redR = 4.6f; parryStun = 1.9f; parryPush = 4f; }
        public override Vector3 AimPoint => transform.position + Vector3.up * 1.05f;
        protected override IEnumerator Run(string id) => id == "alt" ? Alt() : id == "pound" ? Pound() : Punch();

        IEnumerator Punch()
        {
            Sfx.Play("warn", 0.65f, -5f); mo.R.To(0.72f, 1.05f, -0.55f, Q(0), 6f); mo.L.To(-0.5f, 0.85f, 0.5f, 6f); leanTo = new Vector3(-6f, 34f, 0);
            yield return Windup(1.2f, "red", () => mo.R.t.position + Vector3.up * 0.6f, null, () => PlayerDist > 2.6f ? Fwd * 1.4f : Vector3.zero, 5f);
            mo.R.To(0.05f, 0.95f, 1.45f, Q(0), 36f); leanTo = new Vector3(12f, -26f, 0); ThrustFx(transform.position + Vector3.up * 0.95f + Fwd * 0.9f, Fwd, 1.9f, 0.55f); Sfx.Play("slash_big", 0.6f); M.AddShake(0.3f);
            if (StrikeRed("punch", 3.4f, 4.6f, 0.3f)) { Parried(); yield break; }
            yield return Rest(0.5f); RestPose(); yield return Rest(0.7f);
        }

        IEnumerator Alt()
        {
            for (int i = 0; i < 2; i++)
            {
                var a = i == 0 ? mo.R : mo.L; float s = i == 0 ? 1f : -1f; if (i == 0) Sfx.Play("warn", 0.7f, -5f);
                a.To(0.5f * s, 1.95f, 0f, Q(-30f), 8f); leanTo = new Vector3(-8f, 10f * s, -6f * s); yield return Windup(i == 0 ? 1.05f : 0.82f, "red", () => a.t.position + Vector3.up * 0.4f, null, () => PlayerDist > 2.4f ? Fwd * 1.8f : Vector3.zero, 6f);
                a.To(0.34f * s, 0.3f, 1.15f, Q(50f), 38f); leanTo = new Vector3(20f, -10f * s, 0); SlamFx(transform.position + Fwd * 1.7f, 1.5f, false, 0.35f);
                if (StrikeRed("alt" + (i + 1), 3.3f, 4.6f, 0.2f)) { if (i == 1) { Parried(); yield break; } Nudged(); }
            }
            yield return Rest(0.5f); RestPose(); yield return Rest(0.6f);
        }

        IEnumerator Pound()
        {
            yellowR = 2.9f; const float R0 = 2.3f; Sfx.Play("warn_spike", 0.65f, -3f); Sfx.Play("charge", 0.7f); var mark = Sign(Telegraph.Kind.Circle, YELLOW); mo.R.To(0.35f, 2.15f, 0.1f, Q(-40f), 5f); mo.L.To(-0.35f, 2.15f, 0.1f, Q(-40f), 5f); leanTo = new Vector3(-12f, 0, 0);
            yield return Windup(1.6f, "yellow", () => AimPoint + Vector3.up * 1.6f, q => mark.Circle(transform.position, R0, 1f - (1f - q) * (1f - q), q), null, 3f);
            ClearSigns(); mo.R.To(0.35f, 0.25f, 0.95f, Q(50f), 40f); mo.L.To(-0.35f, 0.25f, 0.95f, Q(50f), 40f); leanTo = new Vector3(24f, 0, 0); SlamFx(transform.position + Fwd * 0.5f, R0, true, 0.6f);
            if (StrikeYellow("pound", transform.position, R0)) { Parried(); yield break; }
            // 한 박자 뒤 둥근 충격파: 떠나는 순간 섬광을 한 번 더(내려치기를 피한 사람이 다시 준비할 수 있게)
            yield return Rest(0.4f, 0f); FlashCue(transform.position + Vector3.up * 0.9f, "yellow"); Sfx.Play("smash", 0.6f, -4f); ShockRing.Fire(transform.position, 0.8f, 6.5f, 7f, this, 1);
            yield return Rest(0.5f, 0f); RestPose(); yield return Rest(0.6f);
        }
    }
}
