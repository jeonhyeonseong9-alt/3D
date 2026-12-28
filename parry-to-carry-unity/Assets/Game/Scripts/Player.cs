using UnityEngine;
using UnityEngine.InputSystem;

namespace Ptc
{
    /// 용사. Godot 판 player.gd의 이동·베기·패링·차징 패링·구르기를 그대로 옮김(유물·보스 전용 동작은 아직 없음).
    public partial class Player : MonoBehaviour
    {
        public const float SPEED = 5.4f;
        const float ATK_ANIM = 0.5f, ATK_WIND = 0.11f, ATK_SWEEP_END = 0.3f, ATK_HIT_T = 0.2f, ATK_CHAIN = 0.32f;
        static readonly Vector3 WIND_SWORD = new Vector3(-0.3f, 0f, -1.05f);
        static readonly Vector3 SWEEP_SWORD = new Vector3(-Mathf.PI / 2 + 0.12f, 0f, -Mathf.PI / 2);
        public const float PARRY_STARTUP = 0.08f, PARRY_ACTIVE = 0.36f;   // 0.12 · 0.3에서 넉넉하게(사용자 2026-12-29)
        /// 엇박 보정(양옆에서 조금 어긋난 신호): 받아 낸 뒤 GRACE초는 판정이 이어지고, LINK초 안에 다시 누르면 시전 없이 바로 판정
        public const float PARRY_GRACE = 0.2f, PARRY_LINK = 0.6f;
        public const float CHARGE_T = 0.6f, HOLD_POSE_T = 0.15f, CHARGE_WIN = 0.36f, SPIN_R = 3.0f;
        public static readonly Vector2Int DMG_NORMAL = new Vector2Int(8, 12), DMG_BIG = new Vector2Int(17, 23), DMG_SPIN = new Vector2Int(28, 36);
        public static readonly Color SPIN_COL = G.C("7af0ff");
        public const float PARRY_RECOVER = 0.35f, PARRY_BUFFER = 0.35f;
        public const float DODGE_SPEED = 19.9f, DODGE_TIME = 0.3f, ACCEL = 34f, PARRY_RECOIL = 4.5f;
        public const float STAMINA_MAX = 2f, STAMINA_REGEN = 1f;
        public const int HEART = 2, MAX_HP = 5 * HEART;   // 체력은 반 칸 단위(하트 1칸 = 2)
        static readonly Color SKIN = G.C("ffe1cc"), HAIR = G.C("f2789f"), DRESS = G.C("5b7cff"), BLADE = G.C("dfe8ff");
        public static readonly Color EMP_COL = G.C("ffcf4a");
        static readonly Vector3 REST_SWING = new Vector3(0, -0.25f, 0), REST_SWORD = new Vector3(-0.55f, 0f, -0.35f);
        static readonly Vector3 PARRY_SWING = new Vector3(0, 0.35f, 0), PARRY_SWORD = new Vector3(-0.7f, 0f, 0.36f);

        public int hp = MAX_HP;
        public bool inputEnabled;
        public Vector2 botMove;      // 테스트 봇 이동(월드 x, z)
        public bool botHold;         // 테스트 봇이 우클릭을 누르고 있는지
        public float stamina = STAMINA_MAX;
        internal float atkCd, atkHitT = -1f, atkT = -1f, atkDir = 1f, atkBuffer, atkT0, atkY0;
        Quaternion atkQ0;
        bool atkSnd, atkBig, atkSpin;
        public bool parryOn, parryHit;
        public float parryT = 9f, parryCd, parryBuffer;
        public float chargeT = -1f;
        public bool charged;
        public float cwinT;
        public bool spinReady, lastParryCharged, lastParryEvade;   // 마지막 패링: 차징 패링 · 유수검 회피패링
        float chargeFx;
        public float dodgeT, invuln, staggerT, dodgeRec;
        Vector3 dodgeDir;
        bool dashCarry;   // 직전 프레임까지 대시 속도로 움직였음
        public bool empowered;
        public bool camHide;
        public bool parryOnly;   // 녹타 최후의 발악: 패링만(이동 · 공격 · 구르기 · 차징 없음)
        public bool finisher;    // 최종 공격: 좌클릭 연타만
        float finDir = 1f, blownT = -1f, blownDur, blownH;
        Vector3 blownFrom, blownTo;
        float targetYaw, visYaw, visRotX, visRotZ, faceT;
        Vector3 push, lastPush, hv;
        float walkPhase, squash, time;

        CharacterController cc;
        public Transform vis;
        Transform swing, sword, legL, legR, tailL, tailR, cape;
        Material bladeMat;
        Transform chargeRing;
        Material ringMat;
        // 자세 트윈(뒤로 살짝 넘어갔다 돌아오는 Back 곡선)
        Quaternion poseSwFrom, poseSwTo, poseSdFrom, poseSdTo;
        float poseT = -1f, poseDur;

        static GameMain M => GameMain.I;

        public Vector3 Chest => transform.position + Vector3.up * 0.8f;
        public Vector3 Forward => G.Fwd(visYaw);
        public float VisYaw => visYaw;

        public void Build()
        {
            cc = gameObject.AddComponent<CharacterController>();
            cc.radius = 0.35f; cc.height = 1.4f; cc.center = new Vector3(0, 0.7f, 0);
            cc.skinWidth = 0.03f; cc.stepOffset = 0.2f; cc.minMoveDistance = 0f;
            vis = Toon.Node(transform, "vis", Vector3.zero).transform;
            BuildBody();
            BuildSword();
            var lg = Toon.Node(transform, "light", G.P(0, 2.4f, 0.6f));
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = G.C("ffd9b0"); l.intensity = 1.1f; l.range = 6f; l.shadows = LightShadows.None;
            ringMat = Toon.Unshaded(G.A(SPIN_COL, 0f), Toon.Blend.Add);
            chargeRing = Toon.AddMat(transform, Toon.Torus(0.9f, 1.05f), ringMat, new Vector3(0, 0.06f, 0), false).transform;
            shieldMat = Toon.Unshaded(new Color(0.55f, 1f, 0.9f, 0.16f), Toon.Blend.Add);
            shieldT = Toon.AddMat(transform, Toon.Sphere(0.85f, 24), shieldMat, new Vector3(0, 0.75f, 0), false).transform;
            shieldT.gameObject.SetActive(false);
            chargeRing.gameObject.SetActive(false);
            swing.localRotation = G.R(REST_SWING);
            sword.localRotation = G.R(REST_SWORD);
        }

        Transform Add(Transform p, Mesh m, Color c, Vector3 pos, bool outline = true) => Toon.Add(p, m, c, pos, outline).transform;

        void BuildBody()
        {
            if (BuildAsterBody()) return;   // 용사 모델(PlayerAster.cs)
            foreach (float sx in new[] { -1f, 1f })
            {
                var leg = Toon.Node(vis, "leg", G.P(0.11f * sx, 0.42f, 0)).transform;
                Add(leg, Toon.Capsule(0.075f, 0.4f), G.C("fff5f7"), G.P(0, -0.2f, 0));
                var boot = Add(leg, Toon.Sphere(0.1f, 14), G.C("8a5a3c"), G.P(0, -0.36f, -0.03f));
                boot.localScale = new Vector3(1f, 0.75f, 1.35f);
                if (sx < 0) legL = leg; else legR = leg;
            }
            Add(vis, Toon.Cyl(0.19f, 0.36f, 0.52f, 20), DRESS, G.P(0, 0.6f, 0));
            Add(vis, Toon.Cyl(0.2f, 0.21f, 0.06f, 20), G.C("8a5a3c"), G.P(0, 0.68f, 0), false);
            var collar = Add(vis, Toon.Torus(0.08f, 0.17f), Color.white, G.P(0, 0.86f, 0));
            collar.localScale = new Vector3(1f, 0.6f, 1f);
            cape = Toon.Node(vis, "cape", G.P(0, 0.86f, 0.14f)).transform;
            var cp = Add(cape, Toon.Box(new Vector3(0.46f, 0.56f, 0.035f)), G.C("d23c5a"), G.P(0, -0.28f, 0.06f));
            capeR = cp.GetComponent<Renderer>();
            cp.localRotation = G.R(0.18f, 0, 0);
            var al = Add(vis, Toon.Capsule(0.06f, 0.32f), SKIN, G.P(-0.27f, 0.68f, 0));
            al.localRotation = G.R(0, 0, -0.35f);
            var head = Toon.Node(vis, "head", G.P(0, 1.12f, 0)).transform;
            headT = head;
            Add(head, Toon.Sphere(0.36f, 28), SKIN, Vector3.zero);
            var hair = Add(head, Toon.Sphere(0.39f, 28), HAIR, G.P(0, 0.06f, 0.09f));
            hair.localScale = new Vector3(1.02f, 1f, 1f);
            for (int i = 0; i < 4; i++)
            {
                float bx = -0.19f + i * 0.125f;
                var bang = Add(head, Toon.Sphere(0.11f, 14), HAIR, G.P(bx, 0.19f - Mathf.Abs(bx) * 0.25f, -0.27f + Mathf.Abs(bx) * 0.18f), false);
                bang.localScale = new Vector3(1f, 0.85f, 0.6f);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                var e = Add(head, Toon.Sphere(0.065f, 14), G.C("3a2a5a"), G.P(0.13f * sx, -0.02f, -0.335f), false);
                e.localScale = new Vector3(0.85f, 1.35f, 0.5f);
                Add(head, Toon.Sphere(0.024f, 8), Color.white, G.P(0.13f * sx + 0.022f, 0.03f, -0.365f), false);
                var ch = Add(head, Toon.Sphere(0.05f, 10), G.C("ff9aaa"), G.P(0.21f * sx, -0.1f, -0.3f), false);
                ch.localScale = new Vector3(1.3f, 0.6f, 0.5f);
                var tail = Toon.Node(head, "tail", G.P(0.36f * sx, 0.12f, 0.1f)).transform;
                var tm = Add(tail, Toon.Sphere(0.15f, 16), HAIR, G.P(0.04f * sx, -0.2f, 0.02f));
                tm.localScale = new Vector3(0.8f, 1.5f, 0.8f);
                var rb = Add(tail, Toon.Sphere(0.07f, 10), G.C("ffd84a"), G.P(0, 0.02f, 0));
                rb.localScale = new Vector3(0.7f, 1f, 1.6f);
                if (sx < 0) tailL = tail; else tailR = tail;
            }
            var bow = Toon.Node(head, "bow", G.P(0, 0.36f, 0.3f)).transform;
            bow.localRotation = G.R(-0.6f, 0, 0);
            foreach (float sx in new[] { -1f, 1f })
            {
                var wing = Add(bow, Toon.Sphere(0.13f, 14), G.C("e8344f"), G.P(0.13f * sx, 0, 0));
                wing.localScale = new Vector3(1.3f, 0.85f, 0.45f);
                wing.localRotation = G.R(0, 0, 0.35f * sx);
                var bt = Add(bow, Toon.Box(new Vector3(0.07f, 0.24f, 0.03f)), G.C("e8344f"), G.P(0.06f * sx, -0.17f, 0.01f));
                bt.localRotation = G.R(0, 0, 0.3f * sx);
            }
            Add(bow, Toon.Sphere(0.06f, 10), G.C("ffd84a"), G.P(0, 0, 0.03f));
            var mouth = Add(head, Toon.Sphere(0.03f, 8), G.C("c2456a"), G.P(0, -0.13f, -0.345f), false);
            mouth.localScale = new Vector3(1.4f, 0.6f, 0.5f);
        }

        void BuildSword()
        {
            if (aster && BuildAsterSword()) return;
            swing = Toon.Node(vis, "swing", G.P(0, 0.7f, 0)).transform;
            sword = Toon.Node(swing, "sword", G.P(0.32f, -0.02f, -0.08f)).transform;
            Add(sword, Toon.Sphere(0.065f, 12), SKIN, Vector3.zero);
            Add(sword, Toon.Cyl(0.028f, 0.028f, 0.2f, 10), G.C("8a5a3c"), G.P(0, 0.02f, 0));
            Add(sword, Toon.Sphere(0.045f, 10), G.C("ffcf3a"), G.P(0, -0.1f, 0));
            Add(sword, Toon.Box(new Vector3(0.38f, 0.06f, 0.08f)), G.C("ffcf3a"), G.P(0, 0.13f, 0));
            bladeMat = Toon.Mat(BLADE, true, 0f, 0.02f);
            bladeRoot = Toon.Node(sword, "blade", G.P(0, 0.16f, 0)).transform;   // 혈인 피로 물든: 사거리만큼 이 마디가 길어짐
            Toon.AddMat(bladeRoot, Toon.Box(new Vector3(0.11f, 0.95f, 0.03f)), bladeMat, G.P(0, 0.47f, 0));
            var tip = Toon.AddMat(bladeRoot, Toon.Cyl(0f, 0.078f, 0.15f, 4), bladeMat, G.P(0, 1.015f, 0)).transform;
            tip.localRotation = G.R(0, Mathf.PI / 4, 0);
            tip.localScale = new Vector3(1f, 1f, 0.35f);
        }

        void SetBladeGlow(Color c, float energy)
        {
            bladeMat.SetColor("_EmissionColor", c * energy * 0.45f);
            lookGlow = c; lookEnergy = energy;   // 계열 검(톱니 · 물)도 같은 빛
            foreach (var m in lookMats) m.SetColor("_EmissionColor", c * energy * 0.45f);
        }

        public float ParryWindow => PARRY_ACTIVE;
        float sinceParry = 9f;   // 마지막으로 받아 낸 뒤 지난 시간
        bool Linked => sinceParry < PARRY_LINK;
        /// 아직 버튼을 떼지 않은 짧은 누름: 떼기 전에 공격이 닿아도 패링으로 침(누른 순간부터 판정)
        bool TapActive => chargeT >= (Linked ? 0f : PARRY_STARTUP) && chargeT < PARRY_STARTUP + ParryWindow && !parryOnly && !finisher && parryCd <= 0f && staggerT <= 0f && dodgeT <= 0f;
        public bool ParryActive => parryOn && parryT >= PARRY_STARTUP && parryT < PARRY_STARTUP + ParryWindow || sinceParry < PARRY_GRACE;
        public bool ChargedActive => cwinT > 0f;
        bool BiteDash => biteT >= 0f && biteT < BITE_START + BITE_DASH + 0.05f;   // 물기 돌진 중에도 회피처럼 무적(무시하는 공격은 그대로 맞음)
        public bool Iframes => dodgeT > 0f || SwingEvade || invuln > 0f || BiteDash;
        public int DmgNormal() => G.Roll(DMG_NORMAL);
        public int DmgBig() => G.Roll(DMG_BIG);
        public int DmgSpin() => G.Roll(DMG_SPIN);

        /// 층을 옮길 때: 캐릭터 컨트롤러를 잠깐 끄고 자리만 옮김
        public void Teleport(Vector3 p)
        {
            cc.enabled = false;
            transform.position = p;
            cc.enabled = true;
            push = Vector3.zero; hv = Vector3.zero;
            DashTrail.Clear(); Ghosts.Clear();
        }

        /// 큰 몸(보스)에 밀려남
        public void Nudge(Vector3 d)
        {
            if (cc.enabled) cc.Move(G.Flat(d));
        }

        public void ResetState()
        {
            hp = MAX_HP; stamina = STAMINA_MAX;
            EndTrail(); atkT = -1f; atkHitT = -1f; atkBuffer = 0f; parryOn = false; parryCd = 0f; parryBuffer = 0f; sinceParry = 9f;
            chargeT = -1f; charged = false; cwinT = 0f; spinReady = false; dodgeT = 0f; invuln = 0f; staggerT = 0f;
            push = Vector3.zero; hv = Vector3.zero; lastPush = Vector3.zero;
            SetEmpowered(false);
            chargeRing.gameObject.SetActive(false);
            vis.gameObject.SetActive(true);
            visRotX = 0; visRotZ = 0;
            vis.localPosition = Vector3.zero;
            swing.localRotation = G.R(REST_SWING);
            sword.localRotation = G.R(REST_SWORD);
            poseT = -1f;
            shieldUp = false; shieldCd = 0f;
            parryOnly = false; finisher = false; blownT = -1f;
            if (shieldT) shieldT.gameObject.SetActive(false);
            ClearBloodLook();
        }

        // ───────── 수정 파편 방어막: 공격 한 번을 막고 깨짐, 10초 뒤 다시 생김

        public bool shieldUp;
        public float shieldCd;
        Transform shieldT;
        Material shieldMat;

        /// 유물이 바뀌었을 때(얻음 / 판 초기화)
        public void OnRelicsChanged()
        {
            bool has = M.HasRelic(Relics.CRYSTAL);
            if (has && !shieldUp && shieldCd <= 0f) RaiseShield();
            if (!has) { shieldUp = false; shieldCd = 0f; }
            shieldT.gameObject.SetActive(shieldUp);
        }

        void RaiseShield()
        {
            shieldUp = true;
            Sfx.Play("pickup", 1.4f, -6f);
            Fx.Burst(transform.position + Vector3.up * 0.8f, Relics.ColorOf(Relics.CRYSTAL), 20, 3f, 0.06f, 0.4f, 0f);
        }

        void UpdateShield(float dt)
        {
            if (!M.HasRelic(Relics.CRYSTAL)) { if (shieldUp) OnRelicsChanged(); return; }
            if (!shieldUp)
            {
                shieldCd -= dt;
                if (shieldCd <= 0f) RaiseShield();
            }
            shieldT.gameObject.SetActive(shieldUp && !camHide);
            if (shieldUp) shieldT.localScale = Vector3.one * (1f + Mathf.Sin(time * 3f) * 0.03f);
        }

        bool ShieldBlock()
        {
            if (!shieldUp) return false;
            shieldUp = false;
            shieldCd = Relics.SHARD_REGEN;
            shieldT.gameObject.SetActive(false);
            invuln = 0.5f;
            squash = 0.12f;
            var c = Relics.ColorOf(Relics.CRYSTAL);
            Sfx.Play("break", 1.3f);
            Fx.Burst(transform.position + Vector3.up * 0.8f, c, 40, 7f, 0.08f, 0.5f);
            M.hud.PopText(Chest + Vector3.up, "막음!", c, 0.8f);
            M.AddShake(0.25f);
            M.stats["blocked"]++;
            return true;
        }

        public void SetEmpowered(bool on)
        {
            empowered = on;
            if (!on) { spinReady = false; Clock.moreBig = Clock.moreSpin = 0; }
            SetBladeGlow(GlowCol, on ? 2.6f : 0f);
            if (!on && Blood.Stained) SetBladeGlow(Blood.SCARLET, 0.8f);   // 피로 물든 뒤에는 검이 늘 붉게 빛남
        }

        void Update()
        {
            float dt = Time.deltaTime / Flow.WorldK;   // 유수 슬로우 중에도 플레이어는 원래 빠르기
            if (dt <= 0f) return;
            time += dt;
            if (hp <= 0) { UpdatePose(dt); return; }
            UpdateShield(dt);
            if (empowered && !charged) SetBladeGlow(GlowCol, 2.2f + Mathf.Sin(time * 14f) * 0.8f);
            UpdateBloodLook(dt);
            UpdateLook(dt);
            stamina = Flow.on ? Mathf.Min(stamina, StamMax) : Mathf.Min(stamina + dt / (Flow.On ? Flow.REGEN : STAMINA_REGEN), StamMax);   // 유수검: 1칸에 2초, 유수 중에는 저절로 안 참
            atkCd = Mathf.Max(atkCd - dt, 0f);
            parryCd = Mathf.Max(parryCd - dt, 0f);
            sinceParry += dt;
            invuln = Mathf.Max(invuln - dt, 0f);
            staggerT = Mathf.Max(staggerT - dt, 0f);
            dodgeRec = Mathf.Max(dodgeRec - dt, 0f);
            push = Vector3.MoveTowards(push, Vector3.zero, 22f * dt);
            if (parryOn)
            {
                parryT += dt;
                if (parryT >= PARRY_STARTUP + ParryWindow)
                {
                    parryOn = false;
                    if (chargeT < 0f)
                    {
                        if (!parryHit) parryCd = PARRY_RECOVER;
                        Pose(REST_SWING, REST_SWORD, 0.16f);
                    }
                }
            }
            UpdateCharge(dt);
            UpdateBlown(dt);
            var biteV = UpdateBite(dt);
            if (atkT >= 0f)
            {
                atkT += dt * atkRate;
                AttackAnim();
                if (atkHitT > 0f && atkT >= ATK_HIT_T)
                {
                    atkHitT = -1f;
                    if (atkSpin) DoSpin(); else if (atkKind == 2) DoTurn(); else if (atkKind == 3) DoThrust(); else if (atkKind == K_SLASH) DoFlowSlash(); else if (atkKind == K_STAB) DoStab(); else DoHit(atkBig);
                }
                if (atkT >= ATK_ANIM)
                {
                    atkT = -1f;
                    Pose(REST_SWING, REST_SWORD, 0.28f);
                }
            }
            else
            {
                visRotX = Mathf.Lerp(visRotX, 0f, G.Damp(12f, dt));
                visRotZ = Mathf.Lerp(visRotZ, 0f, G.Damp(12f, dt));
            }
            if (parryBuffer > 0f)
            {
                parryBuffer -= dt;
                if (inputEnabled && staggerT <= 0f && !parryOn && parryCd <= 0f && dodgeT <= 0f) PressParry();
            }
            if (atkBuffer > 0f)
            {
                atkBuffer -= dt;
                if (inputEnabled && staggerT <= 0f && !parryOn && (atkT < 0f || atkT >= Chain) && dodgeT <= DODGE_TIME * 0.5f)
                {
                    atkBuffer = 0f;
                    PressAttack();
                }
            }

            UpdateFlowBuffers(dt);

            Vector2 inp = Vector2.zero;
            var kb = Keyboard.current;
            bool live = inputEnabled && staggerT <= 0f && !M.botOn;
            if (live && kb != null)
            {
                if (kb.aKey.isPressed) inp.x -= 1f;
                if (kb.dKey.isPressed) inp.x += 1f;
                if (kb.wKey.isPressed) inp.y += 1f;
                if (kb.sKey.isPressed) inp.y -= 1f;
                inp = Vector2.ClampMagnitude(inp, 1f);
            }
            float yaw = M.camYaw;
            Vector3 fwd = G.Fwd(yaw), right = new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw));
            Vector3 dir = right * inp.x + fwd * inp.y;
            if (inputEnabled && botMove != Vector2.zero) dir = Vector3.ClampMagnitude(dir + new Vector3(botMove.x, 0, botMove.y), 1f);
            if (parryOnly || finisher || blownT >= 0f) dir = Vector3.zero;   // 난타 · 최종 공격 · 밀려나는 중에는 제자리
            if (live)
            {
                var ms = Mouse.current;
                if (ms != null && ms.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked) PressAttack();
                if (ms != null && ms.rightButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked) HoldParry();
                if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.leftShiftKey.wasPressedThisFrame)) PressDodge(dir);
                if (kb != null && kb.eKey.wasPressedThisFrame) PressStop();   // 태엽 정지
            }

            Vector3 h = hv - lastPush;
            if (biteV.HasValue) h = biteV.Value;   // 물기 돌진
            else if (dodgeT > 0f)
            {
                h = DashStep(dt);   // 웅크렸다가 튀어 나감
                dashCarry = true;
            }
            else if (glideT > 0f && atkT >= 0f) { h = glideV * Mathf.Min(1f, glideT / dt); glideT -= dt; glideCut = stabDash && glideT <= 0f; }   // 유수공격: 적 앞으로 미끄러짐 · 파문찌르기 돌진
            else
            {
                float mult = Flow.SpeedMul;   // 유수검 급류
                if (parryOn) mult = 0.25f;
                else if (chargeT >= HOLD_POSE_T || cwinT > 0f) mult = 0.35f;
                else if (atkT >= 0f) mult = 0.5f;
                // 대시가 끝나거나 베기로 끊긴 순간: 대시 속도를 버리고 바로 걷는 속도로(남기면 0.5~2.2m 미끄러짐, 사용자 2026-12-25)
                h = dashCarry ? dir * SPEED * mult : Vector3.MoveTowards(h, dir * SPEED * mult, ACCEL * dt);
                dashCarry = false;
            }
            lastPush = push;
            hv = h + push;
            var before = transform.position;
            cc.Move(hv * dt);
            var p = transform.position; p.y = 0f; transform.position = p;
            // 벽에 막힌 만큼은 속도에서 빼서(Godot move_and_slide처럼) 벽을 미는 관성이 쌓이지 않게
            var moved = G.Flat(transform.position - before) / dt;
            if (moved.magnitude < G.Flat(hv).magnitude * 0.98f) hv = moved;
            if (glideCut) { glideCut = false; hv = push; }   // 돌진은 정한 거리에서 딱 멈춤

            faceT = Mathf.Max(faceT - dt, 0f);
            if (inputEnabled && faceT <= 0f && !parryOn && chargeT < 0f && cwinT <= 0f) targetYaw = M.camYaw;
            visYaw = G.LerpAngle(visYaw, targetYaw, G.Damp(20f, dt));

            float spd = G.Flat(hv).magnitude;
            float k = Mathf.Clamp01(spd / SPEED);
            walkPhase += dt * (5f + spd * 1.8f);
            float lift = blownT >= 0f ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(blownT / blownDur)) * blownH : 0f;   // 포효에 밀려 붕 뜸
            vis.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(walkPhase)) * 0.06f * k + lift, 0);
            legL.localRotation = G.R(Mathf.Sin(walkPhase) * LegAmp * k, 0, 0);
            legR.localRotation = G.R(-Mathf.Sin(walkPhase) * LegAmp * k, 0, 0);
            tailL.localRotation = G.R(0.15f * k + Mathf.Sin(walkPhase * 0.5f) * 0.15f * k, 0, 0);
            tailR.localRotation = G.R(0.15f * k - Mathf.Sin(walkPhase * 0.5f) * 0.15f * k, 0, 0);
            cape.localRotation = G.R(0.35f * k + Mathf.Sin(walkPhase) * 0.06f, 0, 0);
            squash = Mathf.Lerp(squash, 0f, G.Damp(10f, dt));
            vis.localScale = Vector3.Scale(BODY_SCALE, new Vector3(1f + squash, 1f - squash, 1f + squash));
            float pk = M.press; if (pk > 0f) { float q = pk + 0.05f * Mathf.Sin(Time.time * 46f) * pk; vis.localScale = Vector3.Scale(vis.localScale, new Vector3(1f + 0.14f * q, 1f - 0.3f * q, 1f + 0.14f * q)); legL.localRotation = G.R(0.7f * q, 0, 0); legR.localRotation = G.R(-0.6f * q, 0, 0); }   // 짓눌려 주저앉음
            vis.localRotation = Quaternion.Euler(-visRotX * Mathf.Rad2Deg, visYaw * Mathf.Rad2Deg, visRotZ * Mathf.Rad2Deg);
            UpdatePose(dt);
            // 무적 중 깜빡임
            bool show = !camHide && (invuln <= 0f || (invuln % 0.14f) > 0.06f);
            if (vis.gameObject.activeSelf != show) vis.gameObject.SetActive(show);
        }

        void Face(Vector3 p)
        {
            var d = p - transform.position;
            if (new Vector2(d.x, d.z).magnitude < 0.01f) return;
            targetYaw = G.YawTo(d);
            visYaw = targetYaw;
            faceT = 0.4f;
        }

        public void PressAttack()
        {
            if (finisher) { M.FinisherClick(); return; }
            if (parryOnly) return;
            if (parryOn || staggerT > 0f || chargeT >= 0f || cwinT > 0f || hp <= 0 || biteT >= 0f) return;
            bool fast = false;
            if (dodgeT > 0f)
            {
                if (dodgeT > DODGE_TIME * 0.5f) { atkBuffer = 0.35f; return; }
                dodgeT = 0f; dodgeRec = 0f; fast = true;
            }
            else if (dodgeRec > 0f) fast = true;
            if (atkT >= 0f && atkT < Chain) { atkBuffer = 0.35f; return; }
            atkDir = atkT >= 0f && !turned ? -atkDir : 1f;   // 한 바퀴 돈 뒤에는 칼이 다시 오른쪽
            var best = Flow.slash ? AimSlash() : AimEnemy(3.4f);
            if (Flow.slash) { StartFlowSlash(best); return; }   // 유수검 흘려베기가 강화 평타보다 먼저
            atkSpin = spinReady;
            atkBig = empowered && !atkSpin;
            if (empowered)
            {
                int ms = Clock.moreSpin, mb = Clock.moreBig;
                SetEmpowered(false);
                Clock.Reload(this, ms, mb);   // 태엽 되감기: 한 번 더 남아 있으면 다시 충전
            }
            if (atkSpin && Blood.HasBite) { atkSpin = false; StartBite(); return; }   // 부가 능력: 회전베기 → 뱀파이어 물기
            atkKind = 0;
            if (!atkSpin && !atkBig && Blood.HasCombo)   // 부가 능력: 평타 4타 콤보
            {
                int step = Blood.NextCombo();
                atkKind = step == 2 ? 2 : step == 3 ? 3 : 0;
                atkDir = step == 1 ? -1f : 1f;
            }
            atkFast = !atkSpin && !atkBig && Clock.TakeLoose(out atkLast);   // 태엽 풀린 태엽: 회피 직후의 빠른 평타
            BeginSwing(fast ? ATK_WIND * 0.75f : 0f, atkFast ? Clock.LOOSE_RATE : 1f);
        }

        /// 카메라가 보는 쪽 부채꼴(좌우 half도 안)의 가까운 적에게만 조준을 맞춰 줌. 없으면 카메라 쪽을 봄.
        Enemy AimEnemy(float range, float half = 75f)
        {
            float near = half < 75f ? 0.1f : 0.8f;   // 이만큼 붙어 있으면 방향을 안 따짐. 유수공격은 거의 늘 따짐
            var camFwd = G.Fwd(M.camYaw);
            Enemy best = null;
            foreach (var e in M.enemies)
            {
                if (e == null || e.dead) continue;
                var to = G.Flat(e.transform.position - transform.position);
                float d = to.magnitude;
                if (d < range && (d < near || Vector3.Dot(camFwd, to / d) > Mathf.Cos(half * Mathf.Deg2Rad))) { range = d; best = e; }
            }
            if (best) Face(best.transform.position);
            else if (inputEnabled) { targetYaw = M.camYaw; visYaw = targetYaw; }
            return best;
        }

        /// 휘두르기 시작(t0 = 예비 동작을 건너뛴 시간, rate = 빠르기)
        void BeginSwing(float t0, float rate)
        {
            atkRate = rate;
            if (atkKind < K_SLASH) FlowSwingStart();
            if (Flow.On) Rune.press++;   // 유수검: 휘두르기 · 회피 한 번에 룬 줄도 한 번
            poseT = -1f;
            EndTrail();
            atkT0 = t0;
            atkT = atkT0;
            atkCd = Chain - atkT0;
            atkHitT = 1f;
            atkBuffer = 0f;
            atkY0 = -Mathf.DeltaAngle(0f, swing.localEulerAngles.y) * Mathf.Deg2Rad;
            atkQ0 = sword.localRotation;
            atkSnd = false;
            Sfx.Play("swoosh", 0.7f, -8f);
        }

        void CancelAttack()
        {
            if (FlowSwing) Flow.Refund(atkKind == K_STAB);   // 유수공격이 닿기 전에 끊김(패링 · 맞음): 쓰지 않은 것으로 봄
            if (glideT > 0f) { glideT = 0f; hv = lastPush; }   // 미끄러지던 속도도 함께 끊음(남기면 적을 지나쳐 10m 넘게 밀려감)
            EndTrail(); atkHitT = -1f; atkT = -1f; atkBuffer = 0f;
        }

        CartoonFx.Trail trail;
        /// 이번 공격이 한 바퀴 도는 동작인지(회전베기 · 혈인 돌려베기)
        bool turned => atkSpin || atkKind == 2;

        /// 베기 이펙트가 실제 칼끝을 따라가게: 휘두르기 시작할 때 만들고, 휘두르는 동안 각도를 넘김
        void FollowTrail()
        {
            if (atkT < ATK_WIND) return;
            if (atkT >= ATK_SWEEP_END) { EndTrail(); return; }
            var tip = bladeRoot.TransformPoint(new Vector3(0f, 1.2f, 0f)) - transform.position;
            float local = Mathf.Atan2(tip.x, tip.z) - visYaw;
            var pos = transform.position + Vector3.up * 0.7f;
            int kind = turned ? 2 : atkBig ? 1 : atkKind == K_SLASH ? 3 : 0;
            if (trail == null) trail = CartoonFx.Begin(kind, pos, visYaw, (atkSpin ? SPIN_R : turned ? 2.6f : atkBig ? 3.1f : atkKind == K_SLASH ? SLASH_REACH : 2.5f) * Blood.ReachMul, atkDir, local);
            else CartoonFx.Follow(trail, kind, pos, visYaw, local);
        }

        void EndTrail() { if (trail != null) { CartoonFx.Release(trail); trail = null; } }

        /// 대검 궤적: 예비 동작 → 큰 원을 그리며 휘두르기 → 관성으로 조금 더 돌다 멈춤. 몸도 휘두르는 쪽으로 실림.
        void AttackAnim()
        {
            float back = atkDir > 0f ? -1.35f : 2.95f;
            float end = atkDir > 0f ? 2.6f : -1.25f;
            var qWind = G.R(WIND_SWORD);
            var qSweep = G.R(SWEEP_SWORD);
            float yaw;
            if (atkKind == 3 || atkKind == K_STAB) { ThrustAnim(); return; }
            if (atkT < ATK_WIND)
            {
                float k = Mathf.Clamp01((atkT - atkT0) / Mathf.Max(ATK_WIND - atkT0, 0.001f));
                float e = Mathf.Sin(k * Mathf.PI * 0.5f);
                yaw = Mathf.Lerp(atkY0, back, e);
                sword.localRotation = Quaternion.Slerp(atkQ0, qWind, e);
            }
            else if (atkT < ATK_SWEEP_END)
            {
                if (!atkSnd)
                {
                    atkSnd = true;
                    Sfx.Play(atkBig || atkSpin ? "slash_big" : "slash", Random.Range(0.8f, 0.92f));
                }
                float k = (atkT - ATK_WIND) / (ATK_SWEEP_END - ATK_WIND);
                yaw = Mathf.Lerp(back, end, G.Smooth(k));
                if (turned) yaw = back + Mathf.PI * 2f * atkDir * G.Smooth(k);   // 평타와 같은 쪽으로 한 바퀴(사용자 2026-12-22: 반대로)
                sword.localRotation = Quaternion.Slerp(qWind, qSweep, Mathf.Min(k * 1.8f, 1f));
            }
            else
            {
                float k = (atkT - ATK_SWEEP_END) / (ATK_ANIM - ATK_SWEEP_END);
                if (turned) end = back + Mathf.PI * 2f * atkDir;
                yaw = Mathf.Lerp(end, end + 0.3f * atkDir, 1f - (1f - k) * (1f - k));
                sword.localRotation = qSweep;
            }
            swing.localRotation = G.R(0, yaw, 0);
            FollowTrail();
            float bodyK = Mathf.Sin(Mathf.PI * Mathf.Clamp01(atkT / ATK_ANIM));
            visRotX = -0.14f * bodyK;
            visRotZ = 0.1f * bodyK * atkDir;
        }

        void DoHit(bool big)
        {
            var fwd = Forward;
            float reach = (big ? 3.1f : 2.5f) * Blood.ReachMul;
            push += fwd * (big ? 3.2f : 2.2f);
            if (big && Blood.HasCleave) { BloodCleave.Fire(transform.position, visYaw); Sfx.Play("slash_big", 0.75f, -2f); return; }   // 부가 능력: 폭 6m 가로 참격
            bool hit = false;
            var echo = !big && Echo.On ? new System.Collections.Generic.List<Enemy>() : null;
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead) continue;
                var to = G.Flat(e.transform.position - transform.position);
                float d = to.magnitude;
                if (d > reach + e.radius) continue;
                if (d > 0.6f && Vector3.Dot(fwd, to / d) < (big ? -0.1f : 0.2f)) continue;
                if (!big && Clock.StoppedHit(e, atkLast)) { hit = true; continue; }   // 태엽 정지 중 평타: 대미지 대신 단검이 쌓임
                Blood.Hit(e, big ? DmgBig() : DmgNormal(), fwd, big, heavy: big, spin: big);   // 혈인이면 혈흔이 쌓임(강화 평타는 먼저 모두 터뜨림)
                if (big && Blood.Stained) LinFx.RazorCuts(e.AimPoint, 3, 1.8f, Blood.Awakened);   // 피로 물든 강화 평타: 면도날 참격선
                hit = true;
                if (!e.dead) echo?.Add(e);
                else if (big) ComicWord.Say(ComicWord.W.Slash, e.AimPoint + Vector3.up * 1f);
            }
            if (Blood.Stained) LinFx.BloodArc(transform.position + Vector3.up * 0.75f, visYaw, reach, big, atkDir, Blood.Awakened);   // 튀는 핏방울(궤적은 AttackAnim이 칼을 따라 그림)
            if (big && hit) ClockDial.Throw(this);   // 태엽: 등 뒤에 모인 초침 단검이 날아감
            if (big) Echo.OnBigSlash(this);   // 메아리: 관통 검기
            if (atkFast) M.stats["clock_fast"]++;
            if (hit && atkFast) M.HitFeel(atkLast ? 0.3f : 0.12f, atkLast ? 0.09f : 0.035f); else if (hit) M.OnPlayerHitEnemy(big);
            if (hit) Rune.OnSwing(this);   // 룬 「검격」
            if (echo != null && echo.Count > 0) Echo.OnNormalHit(this, echo, fwd, reach);   // 메아리: 궤적이 한 번 더 터짐
        }

        void DoSpin()
        {
            M.stats["spin"]++;
            bool hit = false;
            int wound = Clock.TakeWound();   // 태엽 감긴 태엽
            Enemy fell = null;
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead) continue;
                var to = G.Flat(e.transform.position - transform.position);
                if (to.magnitude > SPIN_R * Blood.ReachMul + e.radius) continue;
                Blood.Hit(e, DmgSpin() + wound, to.magnitude > 0.01f ? to : Forward, true, heavy: true, spin: true);   // 혈인: 혈흔을 터뜨린 뒤 새로 쌓임
                hit = true;
                if (e.dead && fell == null) fell = e;
            }
            if (hit) { Clock.OnSpinHit(this); ClockDial.Throw(this); }   // 태엽 정지 충전 · 초침 단검
            var c = transform.position + Vector3.up * 0.75f;
            float sr = SPIN_R * Blood.ReachMul;
            if (Blood.Stained) { LinFx.BloodArc(c, visYaw, sr, true, atkDir, false); LinFx.BloodArc(c, visYaw + Mathf.PI, sr, true, atkDir, false); }
            Fx.Ring(transform.position + Vector3.up * 0.15f, Blood.Tint(SPIN_COL), sr, true);
            Fx.Burst(c, Blood.Tint(SPIN_COL), 40, 8f, 0.07f, 0.5f);
            if (Echo.On) Tw.Run(this, 0.01f, null, () => Echo.OnSpinEnd(this), ATK_SWEEP_END - ATK_HIT_T);   // 메아리: 회전이 끝날 때 충격파
            M.AddShake(0.35f);
            if (fell) ComicWord.Say(ComicWord.W.Slash, fell.AimPoint + Vector3.up * 1f);
            if (hit) { CartoonFx.Focus(c, 3.6f); M.OnPlayerHitEnemy(true); }   // 집중선: 파랑 7 : 노랑 3
        }

        /// pre = 이미 버튼을 누르고 있던 시간(시전은 누른 순간부터 시작된 것으로 침)
        public void PressParry(float pre = 0f)
        {
            if (finisher) return;
            if (Flow.RightClick(this)) { parryBuffer = 0f; return; }   // 유수검: 유수 중에는 패링 대신 파문찌르기
            if (parryOn && parryHit) { }
            else if (parryOn || parryCd > 0f || dodgeT > 0f || staggerT > 0f) { parryBuffer = PARRY_BUFFER; return; }
            parryBuffer = 0f;
            Clock.DropLoose();   // 회피 · 평타 말고 다른 행동
            parryOn = true;
            Rune.press++;
            parryHit = false;
            parryT = Linked ? PARRY_STARTUP : Mathf.Min(pre, PARRY_STARTUP);
            cwinT = 0f;
            CancelAttack();
            var th = M.NearestThreat(Chest, 8f);
            if (th.HasValue) Face(th.Value);
            Pose(PARRY_SWING, PARRY_SWORD, Mathf.Max(PARRY_STARTUP, 0.04f));
            Sfx.Play("swoosh", Random.Range(0.9f, 1.15f), -4f);
        }

        /// 우클릭을 누름: CHARGE_T초 전에 떼면 그 순간 일반 패링, 더 누르고 있으면 차징(→ 떼면 차징 패링)
        public void HoldParry()
        {
            if (finisher || biteT >= 0f || Flow.RightClick(this)) return;
            if (parryOnly) { PressParry(); return; }   // 난타 중엔 차징이 없으니 누르는 순간 바로
            Clock.DropLoose();
            chargeT = 0f;
            charged = false;
        }

        public float ParryReadyK()
        {
            float total = PARRY_STARTUP + ParryWindow + PARRY_RECOVER;
            if (parryOn) return parryHit ? 1f : Mathf.Clamp01(parryT / total);
            if (parryCd > 0f) return Mathf.Clamp01(1f - parryCd / total);
            return 1f;
        }

        void UpdateCharge(float dt)
        {
            if (cwinT > 0f)
            {
                cwinT -= dt;
                if (cwinT <= 0f && !parryOn)
                {
                    parryCd = PARRY_RECOVER;
                    Pose(REST_SWING, REST_SWORD, 0.16f);
                }
            }
            if (chargeT < 0f)
            {
                bool v = cwinT > 0f;
                if (chargeRing.gameObject.activeSelf != v) chargeRing.gameObject.SetActive(v);
                if (v)
                {
                    ringMat.SetColor("_BaseColor", G.A(SPIN_COL, 0.9f));
                    chargeRing.localScale = Vector3.one * (1.25f + 0.15f * Mathf.Sin(time * 40f));
                }
                return;
            }
            var ms = Mouse.current;
            bool holding = botHold || (inputEnabled && !M.botOn && ms != null && ms.rightButton.isPressed);
            if (holding && (parryOnly || finisher)) { EndCharge(); return; }   // 난타 · 최종 공격이 시작됨: 아무 패링도 나가지 않음
            if (holding && (staggerT > 0f || dodgeT > 0f))
            {
                if (staggerT > 0f && chargeT > 0f)
                {
                    chargeT = 0f;
                    if (charged) { charged = false; SetEmpowered(empowered); }
                }
                chargeRing.gameObject.SetActive(false);
                return;
            }
            if (holding)
            {
                chargeT += dt;
                float k = Mathf.Clamp01((chargeT - HOLD_POSE_T) / (CHARGE_T - HOLD_POSE_T));
                bool show = chargeT >= HOLD_POSE_T;
                chargeRing.gameObject.SetActive(show);
                ringMat.SetColor("_BaseColor", G.A(SPIN_COL, 0.25f + 0.5f * k));
                chargeRing.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, k);
                chargeFx -= dt;
                if (chargeFx <= 0f && show)
                {
                    chargeFx = charged ? 0.16f : 0.09f;
                    Fx.Converge(transform.position + Vector3.up * 0.8f, SPIN_COL, 1.8f);
                }
                if (show && !parryOn && poseT < 0f && Quaternion.Angle(swing.localRotation, G.R(PARRY_SWING)) > 1f) Pose(PARRY_SWING, PARRY_SWORD, 0.1f);
                if (!charged && chargeT >= CHARGE_T)
                {
                    charged = true;
                    SetBladeGlow(Blood.Stained ? Blood.HOT : SPIN_COL, 3f);
                    Sfx.Play("charge", 1.6f, -4f);
                    Fx.Burst(transform.position + Vector3.up * 0.9f, Blood.Stained ? Blood.HOT : SPIN_COL, 14, 4f, 0.06f, 0.4f, 0f);
                    CartoonFx.Glint(bladeRoot.TransformPoint(new Vector3(0f, 0.9f, 0f)), 0.75f, Blood.Stained ? Blood.HOT : SPIN_COL);   // 칼끝 반짝
                }
                else if (charged) SetBladeGlow(Blood.Stained ? Blood.HOT : SPIN_COL, 2.4f + Mathf.Sin(time * 18f) * 0.8f);
                return;
            }
            bool was = charged;
            float held = chargeT;
            EndCharge();
            if (was)
            {
                cwinT = CHARGE_WIN;
                Rune.press++;
                parryOn = false;
                Pose(new Vector3(0, 0.5f, 0), new Vector3(-0.9f, 0f, 0.5f), 0.05f);
                Sfx.Play("swoosh", 1.35f, -2f);
            }
            else PressParry(held);
        }

        /// 파란 신호가 끝난 뒤: 쥐고 있던 차징을 조용히 거둠(손을 떼도 아무 패링도 나가지 않음)
        public void DropCharge() => EndCharge();

        void EndCharge()
        {
            chargeT = -1f;
            if (charged) { charged = false; SetEmpowered(empowered); }
            if (chargeRing) chargeRing.gameObject.SetActive(false);
        }

        /// 공격이 닿을 때 호출. 패링 판정 중이면 true. heavy = 노란 강공격(지금은 유물이 없어 항상 막지 못함)
        public bool TryParry(Vector3 from, bool heavy = false)
        {
            if (Flow.TryEvade(this, from, heavy)) return true;   // 유수검 회피패링
            bool ch = ChargedActive;
            if (heavy && !(ch && M.HasRelic(Relics.CRIT_SHIELD))) return false;   // 노란 강공격은 회심의 방패 + 차징 패링으로만
            bool open = ParryActive || ch;
            if (!open && !TapActive) return false;
            if (!open) { EndCharge(); Rune.press++; CancelAttack(); parryOn = true; parryT = PARRY_STARTUP; }   // 누르고 있던 짧은 누름이 그대로 패링이 됨
            bool again = parryBuffer > 0f && !ch;   // 첫 공격이 닿기 전에 미리 눌러 둔 두 번째 패링
            parryHit = true; sinceParry = 0f;
            if (heavy) M.stats["heavy_parry"]++;
            parryCd = 0f;
            lastParryCharged = ch; lastParryEvade = false;
            if (ch)
            {
                cwinT = 0f;
                parryOn = false;
                Pose(REST_SWING, REST_SWORD, 0.2f);
            }
            Face(from);
            if (ch) spinReady = true;
            SetEmpowered(true);
            var away = G.Flat(transform.position - from);
            if (away.magnitude > 0.01f) push = away.normalized * PARRY_RECOIL;
            squash = 0.12f;
            var spark = transform.position + Vector3.up * 0.95f + Forward * 0.55f;
            M.OnParry(spark, ch);
            Echo.OnParry(this, ch);   // 메아리 공명파(패링 3번마다)
            Clock.OnParry(this, ch);   // 태엽 되감기
            Rune.OnParry(this, ch);   // 룬 줄 시작
            if (again) { parryBuffer = 0f; parryOn = true; parryT = PARRY_STARTUP; Rune.press++; }   // 미뤄 두지 않고 판정을 바로 새로 엶
            return true;
        }

        public bool Hurt(Vector3 from, int dmg = 1, bool ignoreDodge = false)
        {
            if (dodgeT > 0f && !ignoreDodge) Flow.Dodged(this);
            if (((dodgeT > 0f || SwingEvade || BiteDash) && !ignoreDodge) || invuln > 0f || hp <= 0) return false;
            if (ShieldBlock()) return true;
            int guard = Clock.Guard(this);   // 태엽 방어: 다 모은 차징이 풀리며 1칸 덜 아픔
            if (guard > 0 && dmg <= guard)
            {
                EndCharge();
                invuln = 0.5f; squash = 0.12f;
                Fx.ParryText(Chest + Vector3.up * 0.25f, false, true, 0.6f);   // 작은 노란 「PARRY!」(사용자 2026-12-24)
                M.AddShake(0.25f);
                return true;
            }
            dmg -= guard;
            if (Clock.TryBack(this, dmg * HEART)) return true;   // 태엽 역행: 쓰러질 피해면 3초 전으로
            if (M.botOn) Debug.Log($"PTC_HURT {Bot.Why(this)}");
            hp = Mathf.Max(hp - dmg * HEART, 0);   // dmg는 하트 칸 수
            invuln = 0.8f;
            var away = G.Flat(transform.position - from);
            if (away.magnitude > 0.01f) push = away.normalized * (6f + dmg * 2f);
            squash = 0.25f;
            staggerT = 0.18f + dmg * 0.05f;
            CancelAttack();
            parryOn = false; sinceParry = 9f;
            EndCharge();
            cwinT = 0f;
            Pose(REST_SWING, REST_SWORD, 0.1f);
            M.OnPlayerHurt(dmg);
            return true;
        }

        public void PressDodge(Vector3 dir)
        {
            bool free = Clock.Stopped;   // 태엽 정지 중에는 스태미나가 안 듦
            if (parryOnly || finisher || blownT >= 0f || (stamina < 1f && !free) || dodgeT > 0f || hp <= 0 || biteT >= 0f) return;
            if (FlowSwing) { dodgeBuf = 0.3f; dodgeBufDir = dir; return; }   // 유수공격이 닿기 직전: 맞고 나서 바로 구름
            if (!free) stamina -= 1f;
            if (Flow.On) Rune.press++;
            dodgeFrom = transform.position;
            var d = dir;
            if (d.magnitude < 0.1f) d = -Forward;
            dodgeDir = d.normalized;
            dodgeT = DODGE_TIME;
            parryOn = false;
            EndCharge();
            cwinT = 0f;
            CancelAttack();
            Pose(REST_SWING, REST_SWORD, 0.1f);
            Clock.OnDodge();   // 풀린 태엽
            Flow.OnDodge(this);   // 유수검 회피패링 · 흘려베기 충전
            DashGather();
        }

        /// 회복(half = 하트 반 칸 수). 실제로 찼으면 true.
        public bool Heal(int half)
        {
            if (hp <= 0 || hp >= MAX_HP) return false;
            hp = Mathf.Min(hp + half, MAX_HP);
            return true;
        }

        void Pose(Vector3 sw, Vector3 sd, float dur)
        {
            poseSwFrom = swing.localRotation; poseSdFrom = sword.localRotation;
            poseSwTo = G.R(sw); poseSdTo = G.R(sd);
            poseDur = dur; poseT = 0f;
        }

        void UpdatePose(float dt)
        {
            if (poseT < 0f || atkT >= 0f) return;
            poseT += dt;
            float k = Mathf.Clamp01(poseT / poseDur);
            float e = G.EaseOutBack(k);
            swing.localRotation = Quaternion.SlerpUnclamped(poseSwFrom, poseSwTo, e);
            sword.localRotation = Quaternion.SlerpUnclamped(poseSdFrom, poseSdTo, e);
            if (k >= 1f) poseT = -1f;
        }

        // ───────── 녹타 전용(최종 단검비 · 최후의 발악 · 최종 공격)

        /// 기를 다 모은 채 우클릭을 계속 누르고 있음(최종 단검비의 파란 단검을 계속 막아 냄)
        /// 우클릭을 쥐고 있음(톡 누르는 일반 패링은 제외). 메아리 「끌림」.
        public bool Charging => chargeT >= HOLD_POSE_T && staggerT <= 0f && hp > 0;

        public bool ChargeHeld => chargeT >= 0f && charged && staggerT <= 0f;

        /// 파란 단검 하나를 막아 냄: 그쪽으로 칼을 돌려 튕김(기는 그대로 유지)
        /// count = 막은 횟수에 셀지(버티기의 마지막 확인은 새로 막은 것이 아니라 안 셈)
        public void BlockBlue(Vector3 from, bool count = true)
        {
            Face(from);
            squash = 0.08f;
            SetBladeGlow(SPIN_COL, 6f);
            if (count) M.stats["blue_block"]++;
        }

        /// 난타에 맞음: 하트 1개, 무적 시간 없음(다음 타도 패링해야 함)
        public void BarrageHurt(Vector3 from)
        {
            if (hp <= 0) return;
            if (ShieldBlock()) return;
            if (Clock.TryBack(this, HEART)) return;
            hp = Mathf.Max(hp - HEART, 0);
            invuln = 0f;
            var away = G.Flat(transform.position - from);
            if (away.magnitude > 0.01f) push = away.normalized * 2f;
            squash = 0.2f;
            staggerT = 0.1f;
            CancelAttack();
            parryOn = false;
            Pose(REST_SWING, REST_SWORD, 0.08f);
            M.OnPlayerHurt(1);
        }

        const float BLOWN_RECOVER = 0.35f;

        /// 포효 반동: 녹타의 포효에 밀려 투기장 가운데(to)로 붕 날아감. 그동안 조작 불가.
        public void RoarBlown(Vector3 to, Vector3 src)
        {
            CancelAttack();
            EndCharge();
            parryOn = false; parryBuffer = 0f; atkBuffer = 0f; dodgeT = 0f;
            hv = Vector3.zero; push = Vector3.zero; lastPush = Vector3.zero;
            blownFrom = transform.position;
            blownTo = new Vector3(to.x, 0f, to.z);
            float d = G.Flat(blownTo - blownFrom).magnitude;
            blownDur = d > 0.5f ? Mathf.Clamp(0.3f + d * 0.035f, 0.35f, 0.75f) : 0.3f;
            blownH = Mathf.Clamp(d * 0.08f, 0.25f, 0.9f);
            blownT = 0f;
            staggerT = blownDur + BLOWN_RECOVER;
            Face(src);
            faceT = blownDur + BLOWN_RECOVER + 0.2f;
            Pose(new Vector3(0, 1.1f, 0), new Vector3(-1.4f, 0f, 0.9f), 0.08f);   // 팔 · 검이 뒤로 휘날림
            squash = -0.15f;
            Sfx.Play("swoosh", 0.65f);
            Sfx.Play("dash", 0.7f, -6f);
        }

        void UpdateBlown(float dt)
        {
            if (blownT < 0f) return;
            blownT += dt;
            float k = Mathf.Clamp01(blownT / blownDur);
            float e = 1f - (1f - k) * (1f - k);
            var p = Vector3.Lerp(blownFrom, blownTo, e);
            cc.enabled = false;
            transform.position = new Vector3(p.x, 0f, p.z);
            cc.enabled = true;
            hv = Vector3.zero; push = Vector3.zero; lastPush = Vector3.zero;
            visRotX = -0.35f * Mathf.Sin(Mathf.PI * k);   // 뒤로 젖혀짐
            vis.localPosition = new Vector3(0, Mathf.Sin(Mathf.PI * k) * blownH, 0);
            if (k >= 1f)
            {
                blownT = -1f;
                visRotX = 0f;
                squash = 0.2f;
                Fx.Burst(transform.position + Vector3.up * 0.1f, Fx.C_WHITE, 18, 3f, 0.1f, 0.45f, 0f);
                Sfx.Play("hit", 0.6f, -8f);
                Pose(REST_SWING, REST_SWORD, 0.25f);
            }
        }

        /// 최종 공격 연타 한 번: 좌우 번갈아 빠르게 벰(보스 쪽을 봄)
        public void FinisherSwing(Vector3 target)
        {
            Face(target);
            finDir = -finDir;
            swing.localRotation = G.R(0, -1f * finDir, 0);
            Pose(new Vector3(0, 1.1f * finDir, 0), new Vector3(-Mathf.PI / 2f + 0.2f, 0f, -Mathf.PI / 2f * finDir), 0.07f);
            push += Forward * 0.6f;
            squash = 0.08f;
            var at = transform.position + Vector3.up * 0.75f;
            float dir = finDir, fy = visYaw;
            var tr = CartoonFx.Begin(1, at, fy, 2.6f, dir, 1.5f * dir);
            Tw.Run(this, 0.08f, k => CartoonFx.Follow(tr, 1, at, fy, Mathf.Lerp(1.5f, -1.4f, k) * dir), () => CartoonFx.Release(tr));
            Sfx.Play("slash", Random.Range(0.95f, 1.2f), -3f);
        }

        /// 쓰러짐: 앞으로 털썩 눕습니다.
        public void PlayDeath()
        {
            vis.gameObject.SetActive(true);
            float y = visYaw;
            Tw.Run(this, 0.35f, k =>
            {
                vis.localRotation = Quaternion.Euler(0, y * Mathf.Rad2Deg, 0) * Quaternion.Euler(Mathf.Lerp(0f, 80f, G.EaseOutBack(k)), 0, 0);
            });
        }
    }
}
