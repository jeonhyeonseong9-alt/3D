using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 몬스터 공통(Godot 판 enemy.gd의 규칙): 체력 · 피격 깜빡임 · 밀려남 · 경직 · 공격 예고 빛 · 보초와 경계 · 공격 토큰 · 아머.
    /// 예고 빛: "red" = 패링 가능, "yellow" = 회피 또는 차징 패링, "blue" = 차징 패링을 누르고 버티기(보스).
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public abstract partial class Enemy : MonoBehaviour
    {
        public static readonly Color RED = new Color(1f, 0.18f, 0.22f), YELLOW = new Color(1f, 0.82f, 0.15f), BLUE = new Color(0.3f, 0.62f, 1f);
        public static readonly Color ARMOR_COL = new Color(1f, 0.55f, 0.1f);
        public const float FLARE_LEAD = 0.5f, REACT_T = 0.55f;

        public int hp = 30, maxHp = 30;
        public bool dead;
        public float radius = 0.5f, stun;
        public Vector3 knock;
        /// 맞아서 밀리는 빠르기(평타 · 큰 공격). 한 번 맞을 때 약 0.07m · 0.27m. 경직 면역: 큰 공격으로 끊긴 뒤 이 시간 동안은 큰 공격에도 공격을 안 멈춤.
        public const float KNOCK = 2f, KNOCK_BIG = 4f, FLINCH_IMMUNE = 2.5f;
        public float flinchT;
        public float noAtkT;            // 메아리 「끌림」: 끌려오는 그 순간만 새 공격 못 시작함
        public static bool Quiet;       // 지진처럼 잦은 약한 피해: 숫자 · 소리 · 밀림 없이
        public int blood;               // 혈인: 쌓인 혈흔(회전베기에 터짐)
        public float bloodT;            // 혈흔이 사라지기까지
        public static Color? PopTint;   // 대미지 숫자 색을 잠깐 바꿈(혈흔 터짐 등)
        public static float PopSize;    // 0이면 기본 크기
        public bool hasToken, alerted, engaged;
        public float hearT = -1f, reactT, benchT;
        public float waitT;   // 공격 차례를 기다린 시간(오래 기다린 적이 먼저)
        public string state = "wait", kind = "red";
        public float t;
        public bool stunVisible;
        public float hpShown = 1f, hpTrail = 1f;
        public float BarY { get; protected set; } = 1.75f;
        public bool Melee { get; protected set; } = true;   // 근접 적만 포위 자리 · 근접 토큰을 씀

        protected float yaw;
        protected CharacterController cc;
        protected Transform vis, body;
        protected Light glow;
        protected readonly List<Material> flashMats = new List<Material>(), glowMats = new List<Material>();
        protected readonly List<Color> flashBase = new List<Color>();
        readonly HpTrail trail = new HpTrail();
        float flash;
        Vector3 home, idleTo;
        float idleT;
        bool outlineOn;
        List<MeshRenderer> outlineRends;
        static Material _hull;

        protected static GameMain M => GameMain.I;
        public virtual Vector3 AimPoint => transform.position + Vector3.up * 0.9f;
        public Vector3 Fwd => G.Fwd(yaw);
        /// 공격이 닿기까지 남은 시간(봇 · 화면 경고용). 공격 준비 중이 아니면 무한대.
        public virtual float HitIn => float.PositiveInfinity;
        public virtual bool Telegraphing => false;
        /// "" = 없음, "super" = 피해는 받지만 밀림 · 경직 없음, "hyper" = 피해도 없음
        public virtual string ArmorNow => "";
        public virtual bool WantsToken => false;

        public abstract void Build(int depth);

        protected void SetupBase(float barY, float bodyR, float height = 1.2f)
        {
            BarY = barY;
            radius = bodyR;
            cc = gameObject.AddComponent<CharacterController>();
            cc.radius = bodyR; cc.height = Mathf.Max(height, bodyR * 2f); cc.center = new Vector3(0, cc.height * 0.5f, 0);
            cc.skinWidth = 0.03f; cc.minMoveDistance = 0f;
            vis = Toon.Node(transform, "vis", Vector3.zero).transform;
            body = Toon.Node(vis, "body", Vector3.zero).transform;
            glow = Toon.Node(transform, "glow", G.P(0, 1.3f, -0.4f)).AddComponent<Light>();
            glow.type = LightType.Point; glow.range = 4.5f; glow.intensity = 0f; glow.shadows = LightShadows.None;
        }

        /// 몸 재질을 모아 둠(맞으면 하얗게 깜빡임). 무기 재질(glowMats)은 빼고.
        protected void CollectMats(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                var m = r.sharedMaterial;
                if (m == null || glowMats.Contains(m) || flashMats.Contains(m) || !m.HasProperty("_EmissionColor")) continue;
                flashMats.Add(m);
                flashBase.Add(m.GetColor("_EmissionColor"));
            }
        }

        public void FaceInstant(Vector3 p) { yaw = G.YawTo(p - transform.position); }
        public void SetHome(Vector3 p) { home = p; idleTo = p; idleT = Random.Range(0.5f, 2.5f); }

        public void SetGlow(string k, float amt)
        {
            if (k == "")
            {
                glow.intensity = 0f;
                foreach (var m in glowMats) m.SetColor("_EmissionColor", Color.black);
                return;
            }
            var c = k == "red" ? RED : k == "blue" ? BLUE : YELLOW;
            glow.color = c;
            glow.intensity = 1f + amt * 5f;
            foreach (var m in glowMats) m.SetColor("_EmissionColor", c * (0.6f + amt * 3f) * 0.45f);
        }

        public static bool EchoHit;   // 메아리 평타 2타: 파란 별, 더 밀지 않음

        public virtual void TakeDamage(int dmg, Vector3 dir, bool big)
        {
            if (dead) return;
            if (ArmorNow == "hyper") return;
            hp -= dmg;
            if (!alerted) Alert(0.15f);
            if (Quiet) { flash = Mathf.Max(flash, 0.35f); if (hp <= 0) Die(); return; }
            if (!EchoHit) knock = G.Flat(dir).normalized * (big ? KNOCK_BIG : KNOCK);
            flash = 1f;
            Sfx.Play("hit_enemy", Random.Range(0.9f, 1.1f));
            if (EchoHit) CartoonFx.EchoHit(AimPoint); else if (big) CartoonFx.BigHit(AimPoint); else CartoonFx.Hit(AimPoint);
            M.hud.PopText(AimPoint + Vector3.up * (EchoHit ? 1.15f : 0.7f), dmg.ToString(), PopTint ?? (big ? G.C("ffcf4a") : Color.white), PopSize > 0f ? PopSize : big ? 0.9f : 0.6f);
            if (ArmorNow == "super") knock = Vector3.zero;
            else if (big && !Blood.NoFlinch && flinchT <= 0f) { Interrupt(0.6f); flinchT = FLINCH_IMMUNE; }   // 한 번 끊기면 2.5초 동안은 다시 안 끊김(연타로 계속 묶이지 않게)
            if (hp <= 0) Die();
        }

        /// 룬에 맞음(피해는 Quiet로 들어와 다른 효과를 다시 켜지 않음): 번쩍이고 밀리며, 센 룬이면 강화 평타처럼 공격이 끊김(2.5초에 한 번)
        public virtual void RuneHurt(int dmg, Vector3 push, bool strong)
        {
            int h = hp;
            Quiet = true;
            try { TakeDamage(dmg, Vector3.forward, false); } finally { Quiet = false; }
            if (dead || hp >= h) return;
            flash = 1f;
            if (ArmorNow == "super") return;
            knock = push;
            if (strong && flinchT <= 0f) { Interrupt(0.6f); flinchT = FLINCH_IMMUNE; }
        }

        /// 공격을 끊고 잠깐 멈춤(하위 클래스에서 상태 정리). 토큰도 돌려줌.
        public virtual void Interrupt(float tt)
        {
            stun = Mathf.Max(stun, tt);
            SetGlow("", 0f);
            GiveBackToken();
        }

        /// 기절(회중시계 등). 아머가 있으면 안 걸림.
        public void StunFor(float tt)
        {
            if (dead || ArmorNow != "") return;
            Interrupt(tt);
            stunVisible = true;
        }

        public virtual void GrantToken() { hasToken = true; }

        protected void GiveBackToken()
        {
            if (hasToken) { hasToken = false; M.ReleaseToken(this); }
        }

        /// 공격 타이밍 섬광: 잉크 테두리 별 + 고리 + 전용 효과음(빨강이면 이때 패링, 노랑이면 이때 회피)
        public float cueT = -9f;   // 마지막 섬광 시각(시험 기록)
        protected void FlashCue(Vector3 pos, string k)
        {
            CartoonFx.Cue(pos, k == "blue" ? BLUE : k == "red" ? RED : YELLOW, k == "blue" ? 1.35f : 1f);
            cueT = Time.time; if (M.botOn) Bot.Saw(k, this, null);
            if (k == "blue") { Sfx.Play("glint", 0.62f); Sfx.Play("glint_y", 0.8f, -4f); }
            else Sfx.Play(k == "red" ? "glint" : "glint_y");
        }

        protected virtual void Die()
        {
            dead = true;
            GiveBackToken();
            SetGlow("", 0f);
            SetOutline(false);
            stunVisible = false;
            cc.enabled = false;
            M.OnEnemyDown(this);
            Sfx.Play("pop", Random.Range(0.9f, 1.1f));
            CartoonFx.Smoke(AimPoint, 1f, G.C("c9b8ff"), G.C("7a5cd0"));   // 펑 하고 사라짐
            Fx.Burst(AimPoint, G.C("b9a6ff"), 12, 6f, 0.1f, 0.7f);
            Tw.Run(this, 0.25f, k =>
            {
                vis.localScale = k < 0.4f ? Vector3.Lerp(Vector3.one, new Vector3(1.4f, 0.3f, 1.4f), k / 0.4f)
                                          : Vector3.Lerp(new Vector3(1.4f, 0.3f, 1.4f), Vector3.zero, (k - 0.4f) / 0.6f);
            }, () => Destroy(gameObject));
        }

        protected CollisionFlags lastFlags;
        protected bool HitWall => (lastFlags & CollisionFlags.Sides) != 0;

        protected void Move(Vector3 v)
        {
            if (!cc.enabled) return;
            lastFlags = cc.Move((v + knock) * Time.deltaTime);
            var p = transform.position; p.y = 0f; transform.position = p;
        }

        /// 메아리 「끌림」: 그만큼 끌려옴(벽에는 막힘). 끌려오는 그 순간만 새 공격을 못 시작함(0.1초, 매 프레임 다시 채움).
        /// 이미 공격 중인(토큰 · 섬광) 적은 Echo.UpdatePull이 끌지 않으므로 그 공격은 그대로 패링할 수 있음.
        public void PullStep(Vector3 d)
        {
            if (!cc.enabled || dead) return;
            noAtkT = 0.1f;
            cc.Move(new Vector3(d.x, 0f, d.z));
            var p = transform.position; p.y = 0f; transform.position = p;
        }

        /// 곧바로 옮김(순간이동 · 사라졌다 나타나기)
        public void Teleport(Vector3 p)
        {
            bool on = cc.enabled;
            cc.enabled = false;
            transform.position = new Vector3(p.x, 0f, p.z);
            cc.enabled = on;
        }

        /// 맞았을 때 몸이 하얗게 번쩍
        protected void Flash(float a = 1f) { flash = Mathf.Max(flash, a); }

        protected void FaceTo(Vector3 target, float dt, float rate = 10f)
        {
            var d = target - transform.position;
            if (new Vector2(d.x, d.z).magnitude > 0.01f) yaw = G.LerpAngle(yaw, G.YawTo(d), G.Damp(rate, dt));
        }

        // ───────── 매 프레임

        void Update()
        {
            float dt = Time.deltaTime;
            if (dead || dt <= 0f) return;
            if (Clock.Frozen(this)) { FrozenStep(dt); return; }   // 태엽 정지: 그 자리에 굳음
            if (frozen) { frozen = false; flash = Mathf.Max(flash, 0.35f); }   // 풀리는 순간 번쩍(몸 빛도 되돌아옴)
            if (noAtkT > 0f) noAtkT -= dt;
            if (flinchT > 0f) flinchT -= dt;
            transform.rotation = Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0);
            if (Common(dt)) return;
            if (M.state != "play" && M.state != "cleared") { Move(Vector3.zero); return; }
            if (SentryStep(dt)) return;
            if (!hasToken) waitT += dt;
            Tick(dt);
        }

        bool frozen;

        /// 태엽 정지 중에도 옮겨야 하는 맞는 자리(몸이 커서 플레이어를 따라다니는 라메스)
        protected virtual void FrozenSpot(float dt) { }

        /// 태엽 정지 중: 움직이지 않고 체력 막대와 맞은 번쩍임만. 몸은 차가운 빛으로 굳음.
        void FrozenStep(float dt)
        {
            frozen = true;
            hpShown = Mathf.Max(hp, 0) / (float)Mathf.Max(maxHp, 1);
            hpTrail = trail.Step(hpShown, Time.unscaledDeltaTime);
            FrozenSpot(dt);
            flash = Mathf.Max(flash - dt * 6f, 0f);
            for (int i = 0; i < flashMats.Count; i++) flashMats[i].SetColor("_EmissionColor", flashBase[i] + ClockFx.FREEZE * 0.22f + Color.white * flash * 0.7f);
        }

        /// 정지 중에 맞음: 대미지는 나중에 들어가고 번쩍이기만
        public void HeldFlash() { flash = 1f; }

        /// 하위 클래스의 행동(보초 · 경직이 아닐 때만 불림)
        protected abstract void Tick(float dt);

        /// 공통 처리. 경직 중이면 true.
        bool Common(float dt)
        {
            float f = Mathf.Max(hp, 0) / (float)Mathf.Max(maxHp, 1);
            hpShown = f;
            hpTrail = trail.Step(f, Time.unscaledDeltaTime);
            bool sa = ArmorNow == "super";
            if (sa != outlineOn) SetOutline(sa);
            if (flash > 0f)
            {
                flash = Mathf.Max(flash - dt * 6f, 0f);
                for (int i = 0; i < flashMats.Count; i++) flashMats[i].SetColor("_EmissionColor", flashBase[i] + Color.white * flash * 0.7f);
            }
            knock = Vector3.MoveTowards(knock, Vector3.zero, 30f * dt);
            if (stun > 0f)
            {
                stun -= dt;
                vis.localRotation = G.R(0, 0, Mathf.Sin(stun * 18f) * 0.12f);
                if (stun <= 0f) { vis.localRotation = Quaternion.identity; stunVisible = false; }
                Move(Vector3.zero);
                return true;
            }
            return false;
        }

        // ───────── 보초 · 경계

        /// 아직 플레이어를 못 봤으면 제자리 근처를 어슬렁거림. 막 알아챈 순간("!")은 노려봄. true면 평소 행동을 건너뜀.
        bool SentryStep(float dt)
        {
            if (alerted)
            {
                if (reactT <= 0f) return false;
                reactT -= dt;
                FaceTo(M.player.transform.position, dt, 9f);
                IdleAnim(Vector3.zero, dt);
                Move(Vector3.zero);
                return true;
            }
            if (hearT > 0f) { hearT -= dt; if (hearT <= 0f) { Alert(0.35f, false); return true; } }
            if (M.CanSeePlayer(this)) { Alert(); return true; }
            idleT -= dt;
            if (idleT <= 0f)
            {
                idleT = Random.Range(1.6f, 3.6f);
                if (Random.value < 0.6f) idleTo = M.OnNav(home + new Vector3(Random.Range(-2.5f, 2.5f), 0, Random.Range(-2.5f, 2.5f)), home);
                else { idleTo = transform.position; yaw += Random.Range(-1.6f, 1.6f); }   // 두리번
            }
            var off = G.Flat(idleTo - transform.position);
            var v = off.magnitude > 0.3f ? M.NavDir(transform.position, idleTo) * 1.2f : Vector3.zero;
            if (v != Vector3.zero) FaceTo(transform.position + v, dt, 5f);
            IdleAnim(v, dt);
            Move(v);
            return true;
        }

        protected virtual void IdleAnim(Vector3 v, float dt) { }

        /// 플레이어를 알아챔: 머리 위에 빨간 "!" + react초 뒤 공격 시작. 길로 12m 안의 동료도 깨어남(shout).
        public void Alert(float react = REACT_T, bool shout = true)
        {
            if (alerted || dead) return;
            alerted = true;
            hearT = -1f;
            reactT = react;
            var l = Label3.Make("!", RED, 150);
            l.transform.SetParent(transform, false);
            l.transform.localPosition = Vector3.up * (BarY + 0.75f);
            var lt = l.transform;
            lt.localScale = Vector3.one * 0.2f;
            Tw.Run(l, 0.12f, k => lt.localScale = Vector3.one * Mathf.LerpUnclamped(0.2f, 1.15f, G.EaseOutBack(k)), () =>
                Tw.Run(l, 0.08f, k => lt.localScale = Vector3.one * Mathf.Lerp(1.15f, 1f, k), () =>
                    Tw.Run(l, 0.25f, k => l.Alpha = 1f - k, () => Destroy(l.gameObject), 0.55f)));
            Sfx.Play("glint", 1.6f, -10f);
            if (shout) M.OnEnemyAlert(this);
        }

        // ───────── 슈퍼아머 주황 테두리(몸 위에 조금 크게 겹쳐 그리는 뒤집힌 껍질)

        void SetOutline(bool on)
        {
            outlineOn = on;
            if (_hull == null)
            {
                _hull = new Material(Shader.Find("Ptc/Hull"));
                _hull.SetColor("_BaseColor", ARMOR_COL);
                _hull.SetFloat("_Grow", 0.09f);
            }
            if (outlineRends == null)
            {
                outlineRends = new List<MeshRenderer>();
                foreach (var r in vis.GetComponentsInChildren<MeshRenderer>()) outlineRends.Add(r);
            }
            foreach (var r in outlineRends)
            {
                if (r == null) continue;
                var ms = new List<Material>();
                r.GetSharedMaterials(ms);
                ms.Remove(_hull);
                if (on) ms.Add(_hull);
                r.SetSharedMaterials(ms);
            }
        }
    }
}
