using System.Collections;
using UnityEngine;

namespace Ptc
{
    /// 2스테이지의 정예 세트 · 보스 라메스가 함께 쓰는 틀: 거리를 재며 걷기 → 패턴(대본) → 숨 고르기, 체력 경계, 피해 처리.
    /// 체력 경계는 맞는 순간 바로 바꾸지 않고 프레임 끝에 바꿈(제 공격을 처리하는 도중에 맞아도 새 국면이 덮이지 않게. 녹타와 같은 방식).
    /// 한 번에 크게 맞아 경계를 여러 개 넘으면 2페이즈 → 마지막 기술 순서로 하나씩 함. 마지막 기술을 쓰기 전에는 쓰러지지 않음.
    public abstract class SandBoss : BigFoe
    {
        protected struct Pat { public string id; public float w; public bool late; public Pat(string i, float weight, bool l = false) { id = i; w = weight; late = l; } }   // late = 2페이즈부터

        protected EnemyModels.GodParts mo;
        protected float speed = 3.4f, keep = 4f, actionCd = 0.8f, bodyUp, hop, strafe = 1f, flipT, spinY, leanRate = 10f, size = 1f, ghostT;
        protected Vector3 lean, leanTo;
        protected string pat = "", last = "";
        protected bool scene, finalDone, entered, bait, caught, far, hitOk, toss;
        int turning; float hallWait = 1.25f;

        protected abstract Pat[] Pats { get; }
        protected abstract IEnumerator Run(string id);
        protected abstract IEnumerator Enter();      // 등장
        protected abstract IEnumerator PhaseTwo();   // 체력 50% 이하
        protected abstract IEnumerator Final();      // 체력 FinalK 이하에서 한 번
        protected abstract float FinalK { get; }
        protected virtual float Tempo => phase2 ? 0.75f : 1f;   // 패턴 사이 쉬는 시간

        public override bool WantsToken => false;
        public override bool Telegraphing => hitLeft < 90f;
        public override float HitIn => hitLeft;
        public override bool AboutToAct => state == "chase" && actionCd < 0.35f;
        public override bool Scene => scene;
        public override string ArmorNow => scene || !entered ? "hyper" : "";
        public override Vector3 AimPoint => transform.position + Vector3.up * (size + Mathf.Min(bodyUp, 1.5f));
        public override float RedR => far ? 99f : 5.8f;      // far = 분신 · 공 · 칼날처럼 몸과 떨어진 공격
        public override float YellowR => far ? 99f : 5f;
        public override float BarTick => 0.5f;

        protected void Setup(int hp0, float sz, float barY, float bodyR, float height)
        {
            maxHp = hp = hp0; size = sz; Melee = false; alerted = true; state = "intro"; SetupBase(barY, bodyR, height); radius = bodyR + 0.2f; body.localScale = Vector3.one * size;
        }

        // ───────── 피해

        public override void TakeDamage(int dmg, Vector3 dir, bool big)
        {
            if (dead || (turning & 4) != 0) return;
            if (ArmorNow == "hyper") { if (!Quiet) Pop(); return; }
            if (bait && !Quiet && !EchoHit) { caught = true; Pop(); return; }   // 도발 · 왕의 반격: 칼을 받아 냄
            hp -= dmg;
            if (hp < 1 && (!finalDone || Quiet)) hp = 1;
            if (!phase2 && hp <= maxHp * BarTick) turning |= 1;
            if (!finalDone && hp <= maxHp * FinalK) turning |= 2;
            if (hp <= 0) { hp = 0; turning |= 4; }
            if (Quiet) return;
            knock = G.Flat(dir).normalized * (big ? (toss && stun > 0f ? 13f : 1.2f) : 0.5f); if (big) toss = false;
            Flash(); Sfx.Play("hit_enemy", Random.Range(0.75f, 0.9f));
            if (EchoHit) CartoonFx.EchoHit(AimPoint); else if (big) CartoonFx.BigHit(AimPoint); else CartoonFx.Hit(AimPoint);
            M.hud.PopText(AimPoint + Vector3.up * 1.3f, dmg.ToString(), PopTint ?? (big ? G.C("ffcf4a") : Color.white), PopSize > 0f ? PopSize * 1.2f : big ? 1.1f : 0.75f);
        }

        /// 연출의 마무리 타격(공 되돌리기 · 천공붕권 · 태양신의 결투)처럼 아머를 무시하고 들어가는 피해
        protected void Direct(int dmg) { scene = false; bait = false; TakeDamage(dmg, -ToPlayer, true); }

        void Pop() { Flash(0.5f); Sfx.Play("clash", 0.6f, -9f); Fx.Burst(AimPoint, G.C("ffd76a"), 8, 4f, 0.06f, 0.3f); }

        void Turn()
        {
            if ((turning & 4) != 0) { turning = 0; Die(); return; }
            if (scene || !entered) return;   // 연출 중이면 끝난 뒤에
            if ((turning & 1) != 0) { turning &= ~1; phase2 = true; Switch(PhaseTwo()); if (M.botOn) Debug.Log($"PTC_BOSS phase2 hp={hp}"); return; }
            if ((turning & 2) != 0) { turning &= ~2; finalDone = true; Switch(Final()); if (M.botOn) Debug.Log($"PTC_BOSS final hp={hp}"); }
        }

        void Switch(IEnumerator it) { Interrupt(0f); stun = 0f; stunVisible = false; vis.localRotation = Quaternion.identity; scene = true; state = "scene"; Play(it); }

        public override void Interrupt(float tt)
        {
            base.Interrupt(tt);
            StopAct(); Clean(); state = "chase"; scene = bait = caught = far = false; actionCd = Mathf.Max(actionCd, 0.7f); RestPose();
        }

        /// 분신 · 공 · 칼날처럼 몸 밖에 꺼내 둔 것을 치움(끊김 · 쓰러짐 · 층 이동)
        protected virtual void Clean() { }
        protected virtual void RestPose() { foreach (var l in mo.limbs) l.Home(); leanTo = Vector3.zero; leanRate = 10f; bodyUp = 0f; if (body) body.localScale = Vector3.one * size; }

        protected override void Die()
        {
            StopAct(); Clean(); scene = false; M.blueOn = false; M.SetBossMood(false); base.Die(); M.OnBossDefeated(this);
        }
        protected virtual void OnDestroy() { ClearSigns(); Clean(); }

        /// 크게 휘청임: 마음껏 때릴 틈
        protected void Dizzy(float tt, float push = 6f)
        {
            var a = -ToPlayer; a = a.magnitude > 0.01f ? a.normalized : -Fwd; Interrupt(tt); knock = a * push; stunVisible = true; leanTo = new Vector3(-16f, 0, 0);
            if (M.botOn) Debug.Log($"PTC_BOSS dizzy pat={pat} t={tt:0.0}");
        }
        /// 연속 공격의 중간을 패링당함
        protected void Nudged(float k = 2.6f) { var a = -ToPlayer; knock = (a.magnitude > 0.01f ? a.normalized : -Fwd) * k; }

        // ───────── 매 프레임

        protected override void Tick(float dt)
        {
            if (!M.prepDone || (!entered && !Acting && (hallWait -= dt) > 0f)) { Move(Vector3.zero); return; }   // 불이 붙고 거상이 드러날 때까지 잠깐 기다림
            var p = M.player; var to = ToPlayer; float d = to.magnitude;
            if (!entered && !Acting) { vis.gameObject.SetActive(true); Play(Enter()); }
            if (Acting)
            {
                if (!StepAct(dt) && !dead) { if (!entered) { entered = true; actionCd = 0.5f; } if (state != "chase") { state = "chase"; actionCd = Random.Range(0.8f, 1.3f) * Tempo; scene = bait = far = false; Clean(); ClearSigns(); SetGlow("", 0f); RestPose(); } }
            }
            else Chase(dt, to, d);
            if (d < radius + 0.4f && d > 0.001f && bodyUp < 1f) p.Nudge(to / d * (radius + 0.4f - d));   // 무거워서 밀어냄
        }

        void Chase(float dt, Vector3 to, float d)
        {
            var pp = M.player.transform.position; FaceTo(pp, dt, 7f); actionCd -= dt; flipT -= dt; if (flipT <= 0f) { flipT = Random.Range(1.2f, 2.4f); strafe = -strafe; }
            var dir = to.normalized; var side = new Vector3(-dir.z, 0, dir.x) * strafe;
            var v = d > keep + 1f ? M.NavDir(transform.position, pp) * speed : d < keep - 1f ? (side - dir) * speed * 0.6f : side * speed * 0.5f;
            v = Roam(v + M.D.WallPush(transform.position, radius + 1f) * 1.6f); Walk(v, dt); Move(v);
            if (actionCd > 0f || M.player.hp <= 0) return;
            float total = 0f; foreach (var q in Pats) total += Weight(q); float r = Random.value * total; pat = Pats[0].id;
            foreach (var q in Pats) { if (Weight(q) <= 0f) continue; pat = q.id; r -= Weight(q); if (r <= 0f) break; }
            if (M.forcePat != "") foreach (var q in Pats) if (q.id == M.forcePat) pat = q.id;
            last = pat; patternLog.Add(pat); state = "act"; if (M.botOn) Debug.Log($"PTC_BOSS pattern={pat}"); Play(Run(pat));
        }
        protected virtual Vector3 Roam(Vector3 v) => v;   // 공격하지 않을 때 돌아다니는 길을 바꿀 때
        float Weight(Pat q) => q.late && !phase2 || q.id == last ? 0f : patternLog.Contains(q.id) ? q.w : q.w * 2.5f;   // 아직 안 보여 준 패턴이 먼저

        protected virtual void Walk(Vector3 v, float dt)
        {
            float s = v.magnitude; if (s < 0.3f) { bodyUp = Mathf.Lerp(bodyUp, 0f, G.Damp(10f, dt)); mo.FR?.Home(); mo.FL?.Home(); return; }
            hop += dt * (4.5f + s * 1.3f); bodyUp = Mathf.Abs(Mathf.Sin(hop)) * 0.07f * size; var l = transform.InverseTransformDirection(v / s) * 0.2f; float a = Mathf.Sin(hop), b = Mathf.Cos(hop);
            if (mo.FR != null) { var r0 = mo.FR.rest; mo.FR.To(r0.x + l.x * a, r0.y + Mathf.Max(b, 0f) * 0.12f, r0.z + l.z * a, 20f); r0 = mo.FL.rest; mo.FL.To(r0.x - l.x * a, r0.y + Mathf.Max(-b, 0f) * 0.12f, r0.z - l.z * a, 20f); }
        }

        void LateUpdate()
        {
            if (dead || !body || mo == null || Clock.Frozen(this)) return;
            if (turning != 0) Turn();
            if (dead) return;
            float dt = Time.deltaTime; foreach (var l in mo.limbs) l.Step(dt);
            lean = Vector3.Lerp(lean, leanTo, G.Damp(leanRate, dt)); if (spinY != 0f) spinY = Mathf.MoveTowards(spinY, 0f, dt * 1500f);
            body.localRotation = Quaternion.Euler(lean) * Quaternion.Euler(0, spinY, 0); var lp = body.localPosition; lp.y = bodyUp; body.localPosition = lp; Pose(dt);
        }
        protected virtual void Pose(float dt) { }

        // ───────── 대본에서 부르는 토막

        /// 플레이어에서 본 내 방향을 ang도 돌린 방향
        protected Vector3 Around(float ang) { var a = -ToPlayer; a = a.magnitude > 0.05f ? a.normalized : -Fwd; return Quaternion.Euler(0, ang, 0) * a; }
        /// left초 안에 플레이어 곁(방향 dir, 거리 stand)에 닿는 속도
        protected Vector3 RushV(Vector3 dir, float stand, float left)
        {
            var at = M.OnNav(M.player.transform.position + dir * stand, transform.position); var v = Vector3.ClampMagnitude(G.Flat(at - transform.position) / Mathf.Max(left, 0.03f), 36f);
            if (v.magnitude > 5f) Ghost(); return v;
        }
        protected virtual void Ghost() { ghostT -= dtA; if (ghostT > 0f) return; ghostT = 0.045f; Ghosts.Snap(vis, G.C("e0a868"), G.C("8a5a30"), 0.22f); }

        /// dist보다 멀면 다가감(최대 t초)
        protected IEnumerator Approach(float dist, float max, float sp = 7f)
        {
            state = "act"; for (float tt = 0f; tt < max && PlayerDist > dist; tt += dtA) { FaceTo(M.player.transform.position, dtA, 12f); var v = M.NavDir(transform.position, M.player.transform.position) * sp; Walk(v, dtA); Move(v); yield return null; }
            bodyUp = 0f; mo.FR?.Home(); mo.FL?.Home();
        }
        /// dist까지 뒤로 물러남
        protected IEnumerator BackOff(float dist, float max, float sp = 13f)
        {
            state = "act"; if (PlayerDist < dist) Sfx.Play("dash", 0.9f, -4f);
            for (float tt = 0f; tt < max && PlayerDist < dist; tt += dtA) { FaceTo(M.player.transform.position, dtA, 12f); var v = Around(0f) + M.D.WallPush(transform.position, 3f) * 1.2f; Move(v.normalized * sp); Ghost(); if (HitWall && tt > 0.12f) break; yield return null; }
        }

        /// from 자리에서 날아온 빨간 타격(분신 · 공)
        protected bool StrikeAt(string mv, Vector3 from, float hitR, float parryR, int dmg = 1)
        {
            var p = M.player; int h0 = M.stats["hurt"], p0 = M.stats["parry"]; float d = G.Flat(p.transform.position - from).magnitude; bool ok = G.Flat(p.ParrySpot(from) - from).magnitude < parryR && p.TryParry(from + Vector3.up);
            if (!ok && d < hitR) p.Hurt(from, dmg);
            if (M.botOn) Debug.Log($"PTC_STRIKE who={GetType().Name} move={mv} kind=red d={d:0.00} parryOn={p.parryOn} charged={p.charged} dodge={p.dodgeT:0.00} cue={Time.time - cueT:0.00} -> parried={M.stats["parry"] > p0} hurt={M.stats["hurt"] > h0}");
            return ok;
        }
    }
}
