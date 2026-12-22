using UnityEngine;

namespace Ptc
{
    /// 칼 든 고블린(근접, Godot 판 goblin.gd의 규칙).
    /// 공격 토큰이 없으면 플레이어 둘레 바깥에서 서성이고, 토큰을 받으면 들어와 한 번 휘두른 뒤 물러납니다.
    /// - 빨간 빛 베기: 패링 가능(패링당하면 크게 휘청)  - 노란 빛 회전베기: 패링 불가, 주변 전체. 회피로 피하기.
    /// 쌍칼 고블린(TwinGoblin)이 이어받아 쓰도록 공격 단계마다 바꿀 수 있는 자리(virtual)를 둠.
    public partial class Goblin : Enemy
    {
        protected const float WIND_RED = 0.65f, WIND_YELLOW = 1.9f, PARRY_KNOCK = 7f, SPIN_R = 2.9f, HEAVY_CHANCE = 0.2f;
        public const float BENCH_T = 2.5f;

        public float atkCd = 0.6f;
        protected float hop, sway, speed = 3f, sparkT;
        protected bool flared;
        protected Color skinCol = G.C("7fcf6a"), gripCol = G.C("8a5a3c");
        protected Transform weapon;
        protected float swingDir = 1f;
        Transform ring, aura, disc;
        Material ringMat, auraMat, discMat;
        Quaternion weaponRot = Quaternion.identity;

        public virtual float WindDur => kind == "red" ? WIND_RED : WIND_YELLOW;
        public override bool Telegraphing => state == "wind";
        public override float HitIn => state == "wind" ? WindDur - t : float.PositiveInfinity;
        public override string ArmorNow => state == "wind" && kind == "yellow" ? "super" : "";
        public override bool WantsToken => !dead && alerted && engaged && reactT <= 0f && stun <= 0f && state == "wait" && atkCd <= 0f;

        public override void Build(int depth)
        {
            maxHp = 35 + depth * 4; hp = maxHp;
            speed = Mathf.Min(2.8f + depth * 0.12f, 4f);
            SetupBase(1.75f, 0.5f);
            var skin = skinCol;
            var b = Toon.Add(body, Toon.Sphere(0.52f, 24), skin, G.P(0, 0.62f, 0));
            b.transform.localScale = new Vector3(1f, 0.95f, 0.95f);
            var belly = Toon.Add(body, Toon.Sphere(0.36f, 18), Color.Lerp(skin, Color.white, 0.55f), G.P(0, 0.5f, -0.24f), false);
            belly.transform.localScale = new Vector3(1f, 0.9f, 0.5f);
            foreach (float sx in new[] { -1f, 1f })
            {
                var ear = Toon.Add(body, Toon.Cyl(0f, 0.13f, 0.45f, 12), skin, G.P(0.5f * sx, 0.85f, 0));
                ear.transform.localRotation = G.R(0, 0, -1.2f * sx);
                var e = Toon.Add(body, Toon.Sphere(0.11f, 14), G.C("fff3a0"), G.P(0.17f * sx, 0.78f, -0.43f), false);
                e.transform.localScale = new Vector3(1f, 1.1f, 0.5f);
                Toon.Add(body, Toon.Sphere(0.05f, 10), G.C("2b2236"), G.P(0.17f * sx, 0.77f, -0.48f), false);
                var brow = Toon.Add(body, Toon.Box(new Vector3(0.18f, 0.045f, 0.04f)), Color.Lerp(skin, Color.black, 0.6f), G.P(0.17f * sx, 0.92f, -0.45f), false);
                brow.transform.localRotation = G.R(0, 0, -0.35f * sx);
                var foot = Toon.Add(body, Toon.Sphere(0.13f, 12), Color.Lerp(skin, Color.black, 0.3f), G.P(0.22f * sx, 0.08f, -0.05f));
                foot.transform.localScale = new Vector3(1f, 0.6f, 1.3f);
                var tooth = Toon.Add(body, Toon.Cyl(0f, 0.035f, 0.08f, 6), Color.white, G.P(0.08f * sx, 0.6f, -0.49f), false);
                tooth.transform.localRotation = G.R(Mathf.PI, 0, 0);
            }
            weapon = MakeBlade(G.P(0.55f, 0.6f, -0.05f), 0.62f);
            ringMat = Toon.Unshaded(new Color(1f, 0.82f, 0.15f, 0f));
            ring = Toon.AddMat(transform, Toon.Torus(SPIN_R - 0.12f, SPIN_R), ringMat, new Vector3(0, 0.05f, 0), false).transform;
            hop = Random.value * Mathf.PI * 2f;
            auraMat = Toon.Unshaded(new Color(1f, 0.85f, 0.2f, 0f), Toon.Blend.Add);
            aura = Toon.AddMat(transform, Toon.Sphere(0.95f, 24), auraMat, new Vector3(0, 0.65f, 0), false).transform;
            aura.gameObject.SetActive(false);
            discMat = Toon.Unshaded(new Color(1f, 0.8f, 0.15f, 0f));
            disc = Toon.AddMat(transform, Toon.Cyl(SPIN_R, SPIN_R, 0.02f, 40), discMat, new Vector3(0, 0.04f, 0), false).transform;
            disc.gameObject.SetActive(false);
            Decorate();
            CollectMats(body);
        }

        /// 손에 든 칼 하나(손 · 손잡이 · 코등이 · 날). 날 재질은 공격 예고 때 빛남.
        protected Transform MakeBlade(Vector3 pos, float len)
        {
            var w = Toon.Node(body, "blade", pos).transform;
            Toon.Add(w, Toon.Sphere(0.11f, 12), skinCol, Vector3.zero);
            Toon.Add(w, Toon.Cyl(0.035f, 0.035f, 0.22f, 8), gripCol, G.P(0, 0.1f, 0));
            Toon.Add(w, Toon.Box(new Vector3(0.24f, 0.04f, 0.06f)), G.C("8a8aa0"), G.P(0, 0.22f, 0));
            var bm = Toon.Mat(G.C("c9cfe0"), true, 0f, 0.02f);
            Toon.AddMat(w, Toon.Box(new Vector3(0.14f, len, 0.035f)), bm, G.P(0, 0.22f + len * 0.5f, 0));
            glowMats.Add(bm);
            return w;
        }

        /// 하위 클래스가 몸에 꾸밈을 더하는 자리
        protected virtual void Decorate() { }

        public override void Interrupt(float tt)
        {
            base.Interrupt(tt);
            state = "wait";
            atkCd = Mathf.Max(atkCd, 0.8f);
            weaponRot = Quaternion.identity;
            if (weapon) weapon.localRotation = Quaternion.identity;
            body.localRotation = Quaternion.identity;
            ringMat.SetColor("_BaseColor", new Color(1f, 0.82f, 0.15f, 0f));
            ChargeOff();
        }

        public override void GrantToken() { base.GrantToken(); state = "approach"; t = 0f; }

        protected override void Die()
        {
            ChargeOff();
            ring.gameObject.SetActive(false);
            base.Die();
        }

        protected override void IdleAnim(Vector3 v, float dt) => WalkAnim(v, dt);

        protected override void Tick(float dt)
        {
            weapon.localRotation = weaponRot;
            var p = M.player;
            var to = G.Flat(p.transform.position - transform.position);
            float d = to.magnitude;
            switch (state)
            {
                case "wait":
                {
                    FaceTo(p.transform.position, dt);
                    atkCd -= dt; sway += dt; benchT -= dt;
                    // 포위 자리를 따라 플레이어 주위를 돌고, 안쪽 적은 가끔 한 발 들어왔다 빠지는 견제 동작
                    var target = M.SlotWorld(this);
                    var outv = G.Flat(target - p.transform.position);
                    if (outv.magnitude > 0.01f && engaged)
                    {
                        float feint = Mathf.Sin(sway * 1.7f + hop) * 0.45f;
                        target = p.transform.position + outv.normalized * Mathf.Max(outv.magnitude + feint, GameMain.INNER_R + 0.7f);
                    }
                    var off = G.Flat(target - transform.position);
                    var v = Vector3.zero;
                    if (off.magnitude > 0.15f)
                    {
                        float sp = off.magnitude > 1.5f ? speed : 2.3f;
                        if (!engaged) sp = Mathf.Min(sp, speed * 0.55f);   // 바깥 원의 적은 천천히 서성임
                        v = M.NavDir(transform.position, target) * Mathf.Min(sp, off.magnitude * 5f);
                    }
                    if (d < GameMain.INNER_R + 0.5f || (!engaged && d < M.OuterR + 0.6f)) v += -to.normalized * 2f;
                    v += M.Separation(this) * 1.5f;
                    v += M.D.WallPush(transform.position, radius + 0.6f) * 1.4f;
                    WaitExtra(dt, d);
                    if (state != "wait") break;
                    WalkAnim(v, dt);
                    Move(v);
                    break;
                }
                case "approach":
                {
                    FaceTo(p.transform.position, dt, 14f);
                    t += dt;
                    var target = p.transform.position - to.normalized * GameMain.INNER_R;
                    var off = G.Flat(target - transform.position);
                    var v = off.magnitude > 0.2f ? M.NavDir(transform.position, target) * speed * 1.3f : Vector3.zero;
                    WalkAnim(v, dt);
                    Move(v);
                    if (d < 2.3f) StartWind();
                    else if (t > 3.5f) { GiveBackToken(); state = "wait"; atkCd = 0.5f; }
                    break;
                }
                case "wind":
                {
                    t += dt;
                    float dur = WindDur;
                    float k = Mathf.Min(t / dur, 1f);
                    if (kind == "red")
                    {
                        FaceTo(p.transform.position, dt, 6f);
                        weaponRot = G.R(Mathf.Lerp(0f, 1.7f, 1f - Mathf.Pow(1f - k, 3f)), 0, 0);
                    }
                    else Charge(k, dt);
                    if (!flared && t >= dur - FLARE_LEAD)
                    {
                        flared = true;
                        FlashCue(weapon.position + Vector3.up * 0.45f, kind);
                    }
                    float flick = flared && (t % 0.08f) < 0.04f ? 1f : 0f;
                    SetGlow(kind, k * 0.8f + flick * 0.5f);
                    body.localPosition = new Vector3(Mathf.Sin(t * 60f) * 0.03f * k, body.localPosition.y, 0);
                    Move(WindStep(to, d));
                    if (t >= dur) Strike();
                    break;
                }
                case "recover":
                {
                    t += dt;
                    if (t > 0.3f)
                    {
                        weaponRot = Quaternion.Slerp(weaponRot, Quaternion.identity, G.Damp(6f, dt));
                        body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.identity, G.Damp(8f, dt));
                    }
                    Move(Vector3.zero);
                    if (t > 0.75f) { state = "wait"; benchT = BENCH_T; atkCd = Random.Range(1.4f, 2.6f); }
                    break;
                }
                default:
                    TickExtra(dt, to, d);
                    break;
            }
        }

        /// 하위 클래스만의 상태(쌍칼: 뒤로 빠지기 · 검기)
        protected virtual void TickExtra(float dt, Vector3 to, float d) { Move(Vector3.zero); }
        /// 바깥 원에서 기다리는 동안 하위 클래스가 할 일
        protected virtual void WaitExtra(float dt, float d) { }
        /// 공격 준비 중의 움직임(쌍칼: 두 번째 베기 전 따라붙기)
        protected virtual Vector3 WindStep(Vector3 to, float d) => Vector3.zero;

        protected void SetWeaponRot(Quaternion q) { weaponRot = q; if (weapon) weapon.localRotation = q; }

        protected void WalkAnim(Vector3 v, float dt)
        {
            var lp = body.localPosition;
            if (v.magnitude > 0.3f)
            {
                hop += dt * (6f + v.magnitude * 1.5f);
                lp.y = Mathf.Abs(Mathf.Sin(hop)) * 0.13f;
            }
            else lp.y = Mathf.Lerp(lp.y, 0f, G.Damp(10f, dt));
            body.localPosition = lp;
        }

        protected virtual void StartWind()
        {
            state = "wind";
            t = 0f;
            flared = false;
            kind = kind != "yellow" && Random.value < HEAVY_CHANCE ? "yellow" : "red";
            if (M.forceKind != "") kind = M.forceKind;
            if (kind == "red") Sfx.Play("warn", 1f, -9f);
            else { Sfx.Play("warn_spike", 0.8f, -4f); Sfx.Play("charge"); }
        }

        protected virtual void Strike()
        {
            var p = M.player;
            state = "recover";
            GiveBackToken();
            t = 0f;
            SetGlow("", 0f);
            body.localPosition = new Vector3(0, body.localPosition.y, 0);
            float d = G.Flat(p.transform.position - transform.position).magnitude;
            int hurt0 = M.stats["hurt"], par0 = M.stats["parry"];
            if (kind == "red")
            {
                if (RedHit()) Parried();
            }
            else
            {
                var q0 = body.localRotation;
                Tw.Run(this, 0.25f, k => body.localRotation = q0 * G.R(0, -Mathf.PI * 2f * k, 0));
                ringMat.SetColor("_BaseColor", new Color(1f, 0.82f, 0.15f, 0f));
                ChargeOff();
                Fx.Ring(transform.position + Vector3.up * 0.15f, new Color(1f, 0.85f, 0.3f), SPIN_R, true);
                Sfx.Play("smash", 0.8f);
                Sfx.Play("hit", 0.7f);
                CartoonFx.EnemySpin(transform.position + Vector3.up * 0.6f, yaw, SPIN_R);
                Fx.Burst(transform.position + Vector3.up * 0.6f, new Color(1f, 0.86f, 0.3f), 14, 8f, 0.08f, 0.5f);
                M.AddShake(0.5f);
                M.FovKick(0.4f);
                if (d < SPIN_R + 0.3f)
                {
                    // 회심의 방패 + 차징 패링이면 회전베기도 패링처럼 받아냄
                    if (p.TryParry(transform.position + Vector3.up * 0.8f, true)) { Parried(); LogStrike(d, hurt0, par0); return; }
                    if (p.parryOn) M.DodgeOnlyWarn(p.Chest);
                    p.Hurt(transform.position, 2);
                }
            }
            LogStrike(d, hurt0, par0);
        }

        protected void LogStrike(float d, int hurt0, int par0)
        {
            var p = M.player;
            if (M.botOn) Debug.Log($"PTC_STRIKE who={GetType().Name} kind={kind} d={d:0.00} parryOn={p.parryOn} charged={p.charged} dodge={p.dodgeT:0.00} -> parried={M.stats["parry"] > par0} hurt={M.stats["hurt"] > hurt0}");
        }

        /// 빨간 베기 한 번. 패링당했으면 true(반동은 부르는 쪽에서).
        protected bool RedHit(float pitch = 0.8f)
        {
            var p = M.player;
            var to = G.Flat(p.transform.position - transform.position);
            float d = to.magnitude;
            var q0 = weaponRot; var q1 = G.R(-1.6f, 0, 0);
            var w = weapon;
            Tw.Run(this, 0.07f, k => { weaponRot = Quaternion.Slerp(q0, q1, k); if (w) w.localRotation = weaponRot; });
            CartoonFx.EnemySlash(transform.position + Vector3.up * 0.8f, yaw, swingDir, 2.8f, false, false);
            Sfx.Play("slash", pitch);
            // 패링 판정은 넉넉하게(3.6m, 방향 무관), 맞는 판정은 3.0m 앞쪽
            if (d < 3.6f && p.TryParry(transform.position + Vector3.up * 0.8f)) return true;
            if (d < 3f && (d < 0.6f || Vector3.Dot(Fwd, to / d) > 0.1f)) p.Hurt(transform.position, 1);
            return false;
        }

        protected virtual void Parried()
        {
            weaponRot = G.R(-0.6f, 0, 0.8f);
            var away = G.Flat(transform.position - M.player.transform.position);
            var kv = (away.magnitude > 0.01f ? away.normalized : -Fwd) * PARRY_KNOCK;
            Interrupt(1.5f);
            knock = kv;
            stunVisible = true;
        }

        /// 노란 강공격 준비: 몸을 웅크리며 부풀고, 빛이 빨려 들어오며, 바닥 원판이 범위까지 차오름
        void Charge(float k, float dt)
        {
            float e = 1f - Mathf.Pow(1f - k, 2f);
            if (Signals.Cartoon)   // 시안: 바닥 표시 하나로
            {
                if (!sigMark) sigMark = Telegraph.Make(Telegraph.Kind.Circle, YELLOW);
                sigMark.Circle(transform.position, SPIN_R, e, k);
            }
            weaponRot = G.R(0, 0, Mathf.Lerp(0f, -1.7f, e));
            body.localRotation = G.R(0, Mathf.Lerp(0f, 1.1f, e), 0);
            float shake = Mathf.Sin(t * (30f + 40f * k)) * 0.05f * k;
            body.localScale = new Vector3(1f + 0.18f * e + shake, 1f - 0.16f * e, 1f + 0.18f * e - shake);
            body.localPosition = new Vector3(body.localPosition.x, 0f, 0f);
            ringMat.SetColor("_BaseColor", new Color(1f, 0.82f, 0.15f, 0.3f + 0.55f * k));
            ring.localScale = Vector3.one * Mathf.Lerp(0.75f, 1f, e);
            disc.gameObject.SetActive(!Signals.Cartoon);
            discMat.SetColor("_BaseColor", new Color(1f, 0.8f, 0.15f, 0.08f + 0.2f * k));
            disc.localScale = new Vector3(Mathf.Max(e, 0.02f), 1f, Mathf.Max(e, 0.02f));
            aura.gameObject.SetActive(!Signals.Cartoon);
            if (Signals.Cartoon) ringMat.SetColor("_BaseColor", Color.clear);
            auraMat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.2f, 0.06f + 0.32f * k));
            aura.localScale = Vector3.one * (0.8f + 0.5f * e + Mathf.Sin(t * 22f) * 0.06f * k);
            sparkT -= dt;
            if (sparkT <= 0f)
            {
                sparkT = Mathf.Lerp(0.09f, 0.03f, k);
                Fx.Converge(transform.position + Vector3.up * 0.7f, new Color(1f, 0.86f, 0.3f), 2.4f - k * 0.6f);
            }
        }

        Telegraph sigMark;
        void OnDestroy() { if (sigMark) Destroy(sigMark.gameObject); }

        void ChargeOff()
        {
            if (sigMark) { sigMark.Vanish(); sigMark = null; }
            if (aura == null) return;
            aura.gameObject.SetActive(false);
            disc.gameObject.SetActive(false);
            body.localScale = Vector3.one;
        }
    }
}
