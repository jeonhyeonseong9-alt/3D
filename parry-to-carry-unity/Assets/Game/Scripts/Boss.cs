using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Ptc
{
    /// 보스: 그림자 단검왕 「녹타」 (스테이지 마지막 층 1-6 · 2-6 …, 1대1 결투). Godot 판 boss.gd의 규칙과 숫자.
    /// 보라 망토 · 후드 밖으로 삐져나온 큰 귀 · 찌그러진 왕관 · 빛나는 눈 · 양손의 휜 단검. 키는 플레이어의 약 2.5배.
    /// 걷지 않고 짧게 휙휙 대시(잔상)하며 둘레를 도는 암살자.
    /// 아머: 등장 · 포효 · 쓰러짐 = 하이퍼아머(피해 · 이상효과 없음), 고속 이동 · 돌진 · 뒤로 빠지기 = 슈퍼아머(피해만 받음).
    ///
    /// 1페이즈(체력 100~60%): 찌르기 · 엇박 4연타(빠른 베기 셋 → 한참 멈칫한 뒤 찌르기) · 짧은 2연타 · 돌진 찌르기 · 회전 베기(노랑)
    /// 원거리: 단검 세 갈래 투척(빨강, 레이저로 궤도 표시, 패링하면 녹타에게 되돌아감) · 장거리 돌진(빨강, 바닥 빨간 띠)
    /// 2페이즈(60% 이하): 더 자주 휙휙 움직이고, 연속 베기가 빨라지고, 멈칫했다 치는 페이크, 플레이어 뒤로 그림자 걸음 기습, 돌진 2연속.
    /// 라운드 6에서 더할 것: 그림자 단검비(최종 단검비 포함), 최후의 발악(패링 전용 난타) → 좌클릭 연타 마무리.
    /// 지금은 체력이 0이 되면 바로 쓰러짐.
    public class Boss : Enemy
    {
        public const string TITLE = "그림자 단검왕 녹타";
        public static readonly Color EYE = G.C("c9a0ff"), EYE_RAGE = G.C("ff4a6a");
        static readonly Color CLOAK = G.C("4a3570"), CLOAK_D = G.C("2e2048"), SKIN = G.C("6fae5c"), GOLD = G.C("ffcf4a"), SMOKE = G.C("6a3aa0");
        const float SCALE = 2.4f;
        const float REACH = 3.7f;          // 단검에 맞는 거리
        const float PARRY_REACH = 4.6f;    // 패링 판정 거리(넉넉하게, 방향 무관)
        const float RANGED_D = 7f;
        const float PHASE2_K = 0.6f;
        const float SPIN_R = 3.6f;
        const float THROW_T = 0.85f, THROW_LOCK = 0.15f, AFTER_THROW = 1.1f, DAGGER_SPEED = 15f;
        const float FLIT_SPEED = 15f, FLIT_T = 0.22f;
        const float RETREAT_DIST = 7f, RETREAT_T = 0.42f;
        const float CHARGE_WIND = 1f, CHARGE_WIND2 = 0.7f, CHARGE_LOCK = 0.3f, CHARGE_RUSH = 0.3f, CHARGE_W = 2.2f;
        public const int BOSS_EVERY = 6;

        /// 녹타의 공격 패턴. 가장 덜 쓴 패턴을 우선 골라 골고루 쓰고, 같은 패턴은 MAX_REPEAT번까지만 연속으로 씀.
        /// ("rain" = 그림자 단검비는 라운드 6에서 더함)
        static readonly string[] PATTERNS = { "offbeat", "short", "dash_stab", "stab", "spin", "charge", "throw" };
        static readonly HashSet<string> MELEE_PATS = new HashSet<string> { "offbeat", "short", "dash_stab", "stab", "spin" };
        const int MAX_REPEAT = 2;

        class Step { public float w; public string move, kind = "red"; public bool feint, offbeat; public float rec; }

        public bool phase2;
        public float speed = 3.3f;
        public readonly List<string> patternLog = new List<string>();
        public int heavyParried;
        float actionCd = 1.2f;
        List<Step> seq = new List<Step>();
        int stepI;
        Step cur;
        bool flared, roarDone;
        string nextState = "chase";
        float ghostT, recDur = 0.9f, afterDur;

        Transform handR, handL, head;
        readonly List<Material> eyeMats = new List<Material>();
        Vector3 poseR, poseL, curR, curL;
        float twist, curTwist, poseRate = 10f, bob, lean, roll, curLean, curRoll, spinT = -1f, bodyY;

        readonly List<Telegraph> marks = new List<Telegraph>(), lasers = new List<Telegraph>();
        readonly Vector3[] throwDirs = new Vector3[3];

        readonly Dictionary<string, int> patCount = new Dictionary<string, int>();
        string lastPat = "", pending = "";
        int patRun;
        float pendingT;

        float dashT, flitCd = 0.6f, side = 1f;
        Vector3 dashDir;
        string retreatNext = "";
        int chargesLeft;
        float chargeW = CHARGE_WIND, chargeStop, blinkT;
        Vector3 chargeDir = Vector3.forward, chargeFrom;
        bool chargeHit, chargeParried, stepBehind, hidden;

        public override Vector3 AimPoint => transform.position + Vector3.up * 1.6f;
        public override bool WantsToken => false;
        public bool IsThreat => state == "wind" || state == "throw" || state == "charge";
        public override bool Telegraphing => IsThreat;

        /// 다음 타격까지 남은 시간(봇 · 화면 경고용). 단검 투척은 화살 쪽에서 다룸.
        public override float HitIn
        {
            get
            {
                if (state == "wind" && cur != null) return cur.w - t;
                if (state == "charge" && blinkT <= 0f && !chargeHit) return chargeW + CHARGE_RUSH - t;
                return float.PositiveInfinity;
            }
        }

        public override string ArmorNow
        {
            get
            {
                if (state == "intro" || state == "roar" || state == "dying") return "hyper";
                if (state == "retreat" || state == "charge" || state == "step" || dashT > 0f) return "super";
                if (state == "wind" && cur != null && cur.move == "dash" && t > cur.w - 0.3f) return "super";
                return "";
            }
        }

        // ───────── 만들기

        public override void Build(int floor)
        {
            int tier = Mathf.Max(floor / BOSS_EVERY, 1);
            maxHp = 1000 + (tier - 1) * 400; hp = maxHp;   // 2-6부터 보스마다 +400
            speed = 3.3f + (tier - 1) * 0.3f;
            Melee = false;
            alerted = true;   // 보스는 처음부터 플레이어를 노림(시야 판정 없음)
            state = "intro";
            SetupBase(3.4f, 1.0f, 3f);
            radius = 1.45f;   // 망토 폭(겹침 방지 · 피격 거리)
            glow.transform.localPosition = G.P(0, 2.2f, -1f);
            glow.range = 7f;
            body.localScale = Vector3.one * SCALE;
            BuildModel();
            CollectMats(body);
        }

        void BuildModel()
        {
            // 장화
            foreach (float sx in new[] { -1f, 1f })
            {
                var boot = Toon.Add(body, Toon.Sphere(0.14f, 12), G.C("2a2036"), G.P(0.17f * sx, 0.07f, -0.05f));
                boot.transform.localScale = new Vector3(1f, 0.6f, 1.4f);
            }
            // 망토(아래로 퍼지는 원뿔) + 너덜너덜한 밑단
            Toon.Add(body, Toon.Cyl(0.22f, 0.6f, 0.95f, 24), CLOAK, G.P(0, 0.5f, 0));
            for (int i = 0; i < 11; i++)
            {
                float a = Mathf.PI * 2f * i / 11f;
                var tat = Toon.Add(body, Toon.Box(new Vector3(0.17f, 0.15f + 0.05f * (i % 3), 0.04f)), CLOAK_D, G.P(Mathf.Sin(a) * 0.58f, 0.05f, Mathf.Cos(a) * 0.58f));
                tat.transform.localRotation = G.R(0.25f, a, 0.2f * (i % 2 == 0 ? 1f : -1f));
            }
            // 동글동글한 배(망토 앞이 벌어져 보임)
            var belly = Toon.Add(body, Toon.Sphere(0.36f, 20), SKIN, G.P(0, 0.52f, -0.26f));
            belly.transform.localScale = new Vector3(1f, 0.95f, 0.55f);
            Toon.Add(body, Toon.Torus(0.2f, 0.32f), CLOAK_D, G.P(0, 0.98f, 0));
            Toon.Add(body, Toon.Sphere(0.06f, 10), GOLD, G.P(0, 0.93f, -0.3f), true, 0.6f);
            // 머리: 후드 + 어두운 얼굴 + 빛나는 눈 + 큰 코 + 삐져나온 귀 + 찌그러진 왕관
            head = Toon.Node(body, "head", G.P(0, 1.22f, 0)).transform;
            var hood = Toon.Add(head, Toon.Sphere(0.46f, 24), CLOAK, G.P(0, 0.03f, 0.06f));
            hood.transform.localScale = new Vector3(1.05f, 1.02f, 1f);
            var face = Toon.Add(head, Toon.Sphere(0.3f, 18), G.C("1a1226"), G.P(0, -0.04f, -0.3f), false);
            face.transform.localScale = new Vector3(1f, 0.88f, 0.5f);
            foreach (float sx in new[] { -1f, 1f })
            {
                var eye = Toon.Add(head, Toon.Sphere(0.07f, 12), EYE, G.P(0.12f * sx, 0f, -0.45f), false, 3f);
                eye.transform.localScale = new Vector3(1.25f, 0.75f, 0.5f);
                eyeMats.Add(eye.sharedMaterial);
                var brow = Toon.Add(head, Toon.Box(new Vector3(0.14f, 0.03f, 0.03f)), G.C("0e0a16"), G.P(0.12f * sx, 0.08f, -0.46f), false);
                brow.transform.localRotation = G.R(0, 0, -0.45f * sx);
                var ear = Toon.Add(head, Toon.Cyl(0f, 0.13f, 0.62f, 12), SKIN, G.P(0.52f * sx, 0.06f, 0.02f));
                ear.transform.localRotation = G.R(0, 0, -1.25f * sx);
                var tooth = Toon.Add(head, Toon.Cyl(0f, 0.03f, 0.07f, 6), Color.white, G.P(0.06f * sx, -0.18f, -0.42f), false);
                tooth.transform.localRotation = G.R(Mathf.PI, 0, 0);
            }
            Toon.Add(head, Toon.Sphere(0.075f, 12), SKIN, G.P(0, -0.09f, -0.46f));
            var tip = Toon.Add(head, Toon.Cyl(0f, 0.17f, 0.38f, 14), CLOAK, G.P(0, 0.4f, 0.22f));
            tip.transform.localRotation = G.R(0.7f, 0, 0);
            var crown = Toon.Node(head, "crown", G.P(0.04f, 0.44f, -0.04f)).transform;
            crown.localRotation = G.R(-0.1f, 0f, 0.2f);   // 비뚤어진 왕관
            Toon.Add(crown, Toon.Cyl(0.2f, 0.18f, 0.12f, 16), GOLD, Vector3.zero, true, 0.3f);
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI * 2f * i / 4f + 0.4f;
                Toon.Add(crown, Toon.Cyl(0f, 0.05f, i != 2 ? 0.15f : 0.08f, 6), GOLD, G.P(Mathf.Sin(a) * 0.17f, 0.12f, Mathf.Cos(a) * 0.17f), true, 0.3f);
            }
            Toon.Add(crown, Toon.Sphere(0.045f, 8), G.C("ff4a6a"), G.P(0, 0f, -0.19f), false, 1.5f);
            handR = Hand(1f);
            handL = Hand(-1f);
        }

        /// 손 + 휜 단검(손 기준 +Y로 뻗음). 날 재질은 공격 예고 때 빛남.
        Transform Hand(float sx)
        {
            var h = Toon.Node(body, "hand", G.P(0.56f * sx, 0.62f, -0.16f)).transform;
            var sleeve = Toon.Add(h, Toon.Cyl(0.15f, 0.1f, 0.34f, 12), CLOAK, G.P(0.02f * sx, -0.02f, 0.12f));
            sleeve.transform.localRotation = G.R(1.1f, 0, 0);
            Toon.Add(h, Toon.Sphere(0.12f, 12), SKIN, Vector3.zero);
            Toon.Add(h, Toon.Cyl(0.03f, 0.03f, 0.18f, 6), G.C("5a3a2c"), G.P(0, 0.1f, 0));
            Toon.Add(h, Toon.Box(new Vector3(0.2f, 0.035f, 0.06f)), GOLD, G.P(0, 0.2f, 0));
            var bm = Toon.Mat(G.C("d9dcef"), true, 0f, 0.015f);
            glowMats.Add(bm);
            Toon.AddMat(h, Toon.Box(new Vector3(0.085f, 0.3f, 0.025f)), bm, G.P(0, 0.36f, 0));
            var b2 = Toon.AddMat(h, Toon.Box(new Vector3(0.075f, 0.26f, 0.025f)), bm, G.P(0.035f * sx, 0.6f, 0));
            b2.transform.localRotation = G.R(0, 0, -0.28f * sx);
            var tp = Toon.AddMat(h, Toon.Cyl(0f, 0.04f, 0.1f, 4), bm, G.P(0.075f * sx, 0.77f, 0));
            tp.transform.localRotation = G.R(0, 0, -0.28f * sx);
            return h;
        }

        // ───────── 피해 / 경직

        public override void TakeDamage(int dmg, Vector3 dir, bool big)
        {
            if (dead) return;
            if (ArmorNow == "hyper") { ArmorPop(); return; }
            hp -= dmg;
            if (ArmorNow == "super") ArmorPop();
            else knock = G.Flat(dir).normalized * (big ? 1.2f : 0.5f);
            Flash();
            Sfx.Play("hit_enemy", Random.Range(0.75f, 0.9f));
            Fx.Burst(AimPoint, big ? G.C("ffcf4a") : Color.white, big ? 34 : 16, 6f, 0.08f);
            M.hud.PopText(AimPoint + Vector3.up * 1.6f, dmg.ToString(), big ? G.C("ffcf4a") : Color.white, big ? 1.1f : 0.75f);
            if (hp <= 0)
            {
                hp = 0;
                FinalBlow();   // 라운드 6: 여기서 최후의 발악(난타)으로
            }
            else if (!phase2 && hp <= maxHp * PHASE2_K) StartRoar(true);
        }

        /// 아머로 막았을 때: 몸이 살짝 번쩍이고 둔탁한 소리
        void ArmorPop()
        {
            Flash(0.5f);
            Sfx.Play("clash", 0.55f, -10f);
            Fx.Burst(AimPoint, ARMOR_COL, 8, 3f, 0.06f, 0.3f);
        }

        public override void Interrupt(float tt)
        {
            base.Interrupt(tt);
            ClearMarks();
            ResetMotion();
            seq.Clear();
            state = "chase";
            actionCd = Mathf.Max(actionCd, 0.6f);
            poseR = poseL = Vector3.zero;
            twist = 0f;
        }

        void ClearMarks()
        {
            foreach (var m in marks) if (m) m.Vanish(0.15f);
            marks.Clear();
            foreach (var l in lasers) if (l) l.Vanish(0.1f);
            lasers.Clear();
        }

        /// 고속 이동 도중 끊겼을 때 몸 상태를 되돌림
        void ResetMotion()
        {
            dashT = 0f; blinkT = 0f; lean = 0f; roll = 0f; bodyY = 0f;
            Show(true);
        }

        void Show(bool on) { hidden = !on; vis.gameObject.SetActive(on); }

        void Ghost(float dt, float every = 0.04f)
        {
            ghostT -= dt;
            if (ghostT <= 0f) { ghostT = every; Fx.Afterimage(transform.position, SCALE * 0.95f, new Color(0.55f, 0.3f, 1f), 0.32f); }
        }

        bool PathClear(Vector3 from, Vector3 to) => !NavMesh.Raycast(from, to, out _, Level.ENEMY_AREAS);

        protected override void Die()
        {
            ClearMarks();
            Show(true);
            base.Die();
            M.OnBossDefeated(this);
        }

        // ───────── 매 프레임

        /// 손 · 몸 자세를 목표 자세로 부드럽게(타격 순간은 poseRate를 높여 휙)
        void LateUpdate()
        {
            if (dead || body == null) return;
            float dt = Time.deltaTime;
            float k = 1f - Mathf.Exp(-poseRate * dt);
            curR = Vector3.Lerp(curR, poseR, k);
            curL = Vector3.Lerp(curL, poseL, k);
            curTwist = Mathf.LerpAngle(curTwist * Mathf.Rad2Deg, twist * Mathf.Rad2Deg, k) * Mathf.Deg2Rad;
            curLean = Mathf.Lerp(curLean, lean, G.Damp(12f, dt));
            curRoll = Mathf.Lerp(curRoll, roll, G.Damp(12f, dt));
            handR.localRotation = G.R(curR.x, curR.y, curR.z);
            handL.localRotation = G.R(curL.x, curL.y, curL.z);
            float spin = 0f;
            if (spinT >= 0f) { spinT += dt; spin = -Mathf.PI * 2f * Mathf.Clamp01(spinT / 0.3f); if (spinT >= 0.3f) spinT = -1f; }
            body.localRotation = G.R(curLean, curTwist + spin, curRoll);
            var lp = body.localPosition; lp.y = bodyY; body.localPosition = lp;
        }

        protected override void Tick(float dt)
        {
            if (state == "dying") { Move(Vector3.zero); return; }
            if (!M.prepDone) { Move(Vector3.zero); return; }   // 플레이어가 준비방에서 나올 때까지 기다림(나오면 등장 포효)
            var p = M.player;
            var to = G.Flat(p.transform.position - transform.position);
            float d = to.magnitude;
            switch (state)
            {
                case "intro":
                    t += dt;
                    FaceTo(p.transform.position, dt, 4f);
                    if (!roarDone) { roarDone = true; RoarFx(1f); }
                    body.localScale = Vector3.one * SCALE * (1f + 0.04f * Mathf.Sin(t * 30f) * Mathf.Max(1f - t, 0f));
                    Move(Vector3.zero);
                    if (t > 1.4f) { body.localScale = Vector3.one * SCALE; state = "chase"; actionCd = 0.6f; }
                    break;
                case "roar":
                    t += dt;
                    Move(Vector3.zero);
                    body.localScale = Vector3.one * SCALE * (1f + 0.05f * Mathf.Sin(t * 34f) * Mathf.Max(1.2f - t, 0f));
                    if (t > 1.2f) { body.localScale = Vector3.one * SCALE; state = nextState; actionCd = 0.4f; }
                    break;
                case "chase": Chase(dt, to, d); break;
                case "wind": Wind(dt, to, d); break;
                case "recover":
                    t += dt;
                    FaceTo(p.transform.position, dt, 3f);
                    Move(Vector3.zero);
                    if (t > recDur)
                    {
                        poseRate = 6f; lean = 0f; poseR = poseL = Vector3.zero; twist = 0f;
                        state = "chase";
                    }
                    break;
                case "throw": Throw(dt); break;
                case "aftercast":
                    t += dt;
                    FaceTo(p.transform.position, dt, 6f);
                    Move(Vector3.zero);
                    if (t > 0.35f) { poseRate = 5f; poseR = new Vector3(0.6f, 0, -0.4f); poseL = new Vector3(0.6f, 0, 0.4f); }
                    if (t >= afterDur) AfterRanged();
                    break;
                case "retreat": Retreat(dt); break;
                case "charge": Charge(dt); break;
                case "step":
                    t += dt;
                    Move(Vector3.zero);
                    if (t >= 0.22f) StepAppear();
                    break;
                default: Move(Vector3.zero); break;
            }
            // 보스는 무거워서 플레이어를 밀어냄(캐릭터끼리는 물리 충돌이 없음)
            if (!hidden && d < radius + 0.4f && d > 0.001f) p.Nudge(to / d * (radius + 0.4f - d));
        }

        void Walk(Vector3 v, float dt)
        {
            if (v.magnitude > 0.3f)
            {
                bob += dt * (5f + v.magnitude);
                bodyY = Mathf.Abs(Mathf.Sin(bob)) * 0.12f;
                poseR = new Vector3(0.3f + Mathf.Sin(bob) * 0.2f, 0, -0.2f);
                poseL = new Vector3(0.3f - Mathf.Sin(bob) * 0.2f, 0, 0.2f);
            }
            else bodyY = Mathf.Lerp(bodyY, 0f, G.Damp(10f, dt));
        }

        // ───────── 암살자 이동: 걷지 않고 짧게 휙휙 대시(잔상)하며 둘레를 돎

        void Chase(float dt, Vector3 to, float d)
        {
            var pp = M.player.transform.position;
            FaceTo(pp, dt, 10f);
            actionCd -= dt;
            var v = Vector3.zero;
            if (dashT > 0f)
            {
                dashT -= dt;
                v = dashDir * FLIT_SPEED;
                Ghost(dt, 0.035f);
                if (HitWall || dashT <= 0f) { dashT = 0f; lean = 0f; poseRate = 10f; }
            }
            else
            {
                flitCd -= dt;
                var u = to / Mathf.Max(d, 0.01f);
                // 대시 사이에는 몸을 낮춘 채 천천히 옆걸음, 멀면 다가감
                v = Vector3.Cross(u, Vector3.up) * side * 1.1f;
                if (d > 5f) v += M.NavDir(transform.position, pp) * speed * 0.7f;
                Walk(v, dt);
                if (flitCd <= 0f && d > 1.8f) PickFlit(u, d);
            }
            Move(v);
            if (actionCd <= 0f && dashT <= 0f) Choose(d);
        }

        void PickFlit(Vector3 u, float d)
        {
            var pp = M.player.transform.position;
            if (Random.value < 0.35f) side = -side;
            // 옆으로 돌되, 멀면 파고들고 가까우면 살짝 빠짐
            float radial = d > 5f ? 1.1f : d > 3.4f ? 0.45f : d < 2.6f ? -0.6f : 0f;
            var bas = (Vector3.Cross(u, Vector3.up) * side + u * radial).normalized;
            float dist = FLIT_SPEED * FLIT_T;
            var dir = bas;
            for (int i = 0; i < 7; i++)
            {
                var c = Quaternion.AngleAxis(Mathf.Ceil(i / 2f) * 0.55f * (i % 2 == 0 ? 1f : -1f) * Mathf.Rad2Deg, Vector3.up) * bas;
                var e = transform.position + c * dist;
                if (PathClear(transform.position, e) && Vector3.Distance(e, pp) > 2f) { dir = c; break; }
            }
            dashDir = dir;
            dashT = FLIT_T;
            ghostT = 0f;
            flitCd = phase2 ? Random.Range(0.25f, 0.55f) : Random.Range(0.4f, 0.8f);
            lean = 0.35f;
            poseRate = 14f;
            poseR = new Vector3(-0.9f, 0, -0.7f);   // 단검을 뒤로 젖히고 달림
            poseL = new Vector3(-0.9f, 0, 0.7f);
            Sfx.Play("swoosh", Random.Range(0.6f, 0.75f), -6f);
            Fx.Burst(transform.position + Vector3.up * 0.3f, SMOKE, 10, 3f, 0.1f, 0.35f, 0f);
        }

        // ───────── 행동 고르기

        string PickPattern()
        {
            var list = new List<string>(PATTERNS);
            if (phase2) list.Add("step");   // 2페이즈: 그림자 걸음(뒤로 돌아 찌르기)
            int mn = int.MaxValue;
            foreach (var p in list) mn = Mathf.Min(mn, patCount.TryGetValue(p, out var c) ? c : 0);
            var cands = new List<string>();
            var ws = new List<float>();
            float total = 0f;
            foreach (var p in list)
            {
                if (p == lastPat && patRun >= MAX_REPEAT) continue;
                int c = patCount.TryGetValue(p, out var cc) ? cc : 0;
                float w = 1f / Mathf.Pow(1f + c - mn, 3f);
                cands.Add(p); ws.Add(w); total += w;
            }
            float r = Random.value * total;
            string pick = cands[cands.Count - 1];
            for (int i = 0; i < cands.Count; i++) { r -= ws[i]; if (r <= 0f) { pick = cands[i]; break; } }
            patCount[pick] = (patCount.TryGetValue(pick, out var n) ? n : 0) + 1;
            if (pick == lastPat) patRun++; else { lastPat = pick; patRun = 1; }
            patternLog.Add(pick);
            return pick;
        }

        void Choose(float d)
        {
            var pat = pending;
            if (pat == "") { pat = PickPattern(); pendingT = 0f; }
            pending = "";
            RunPattern(pat, d);
        }

        /// 고른 패턴을 거리에 맞춰 실행. 원거리 패턴인데 가까우면 뒤로 크게 빠진 뒤 던지고,
        /// 근접 패턴인데 멀면 다가가는 동안 미뤄 둠(오래 걸리면 그림자 걸음으로 붙음).
        void RunPattern(string pat, float d)
        {
            if (MELEE_PATS.Contains(pat))
            {
                float reach = pat == "spin" ? 3.9f : 6f;
                if (d > reach)
                {
                    pending = pat;
                    pendingT += 0.25f;
                    actionCd = 0.25f;
                    if (pendingT > 2.5f) { pending = ""; StartStep(false); }   // 그림자 걸음으로 붙어 찌르기(이번 패턴 대신)
                    return;
                }
            }
            if (M.botOn) Debug.Log($"PTC_BOSS pattern={pat} d={d:0.0} phase2={phase2} hp={hp}");
            switch (pat)
            {
                case "offbeat": Combo(OffbeatCombo()); break;
                case "short": Combo(new List<Step> { new Step { w = 0.6f, move = "slash_r" }, new Step { w = 0.5f, move = "slash_l" } }); break;
                case "dash_stab": Combo(new List<Step> { new Step { w = 0.8f, move = "dash" } }); break;
                case "stab": Combo(new List<Step> { new Step { w = 0.75f, move = d < 3.9f ? "stab" : "dash" } }); break;
                case "spin": Combo(new List<Step> { new Step { w = 1.5f, move = "spin", kind = "yellow" } }); break;
                case "charge": if (d > 4.6f) StartCharge(); else StartRetreat("charge"); break;
                case "throw": if (d > RANGED_D) StartThrow(); else StartRetreat("throw"); break;
                case "step": StartStep(true); break;
            }
        }

        /// 엇박 4연타: 빠른 베기 세 번(오른손 · 왼손 · 오른손) 뒤, 단검을 치켜든 채 떨며 한참 멈칫했다가 찌르기.
        /// 섬광은 언제나 타격 0.42초 전이라 마지막 박자는 섬광을 보고 맞추면 됨.
        List<Step> OffbeatCombo()
        {
            float f = phase2 ? 0.92f : 1f;
            return new List<Step>
            {
                new Step { w = 0.62f * f, move = "slash_r" }, new Step { w = 0.47f * f, move = "slash_l" }, new Step { w = 0.47f * f, move = "slash_r" },
                new Step { w = 1.15f, move = "stab", feint = true, offbeat = true },
            };
        }

        void Combo(List<Step> steps)
        {
            seq = steps;
            // 2페이즈: 연속 공격 중 한 타를 멈칫했다가 늦게(섬광은 언제나 타격 0.42초 전이라 정직함)
            if (phase2 && seq.Count > 1 && seq.Count < 4 && Random.value < 0.6f)
            {
                int i = Random.Range(1, seq.Count);
                seq[i].w += 0.38f;
                seq[i].feint = true;
            }
            stepI = 0;
            BeginStep();
        }

        void BeginStep()
        {
            cur = seq[stepI];
            cur.rec = phase2 ? 0.7f : 0.95f;
            kind = cur.kind;
            state = "wind";
            t = 0f;
            flared = false;
            poseRate = 9f;
            switch (cur.move)
            {
                case "slash_r": poseR = new Vector3(1.8f, 0, -0.5f); twist = 0.45f; break;
                case "slash_l": poseL = new Vector3(1.8f, 0, 0.5f); twist = -0.45f; break;
                case "stab":
                case "dash": poseR = new Vector3(1.2f, 0, 0f); poseL = new Vector3(0.4f, 0, 0.3f); twist = 0.25f; break;
                case "spin":
                    poseR = new Vector3(0, 0, -1.6f); poseL = new Vector3(0, 0, 1.6f); twist = 0f;
                    marks.Add(Telegraph.Make(Telegraph.Kind.Circle, YELLOW));
                    Sfx.Play("charge", 1.1f, -3f);
                    break;
            }
            if (cur.offbeat)
            {
                // 엇박: 단검을 머리 위로 높이 치켜들고 몸을 젖힌 채 멈칫
                poseRate = 7f;
                poseR = new Vector3(2.7f, 0, -0.3f); poseL = new Vector3(0.6f, 0, 0.6f);
                twist = 0.55f; lean = -0.2f;
            }
            else lean = 0f;
            if (stepI == 0) Sfx.Play(cur.kind == "red" ? "warn" : "warn_spike", 0.8f, -6f);
        }

        void Wind(float dt, Vector3 to, float d)
        {
            var p = M.player;
            t += dt;
            float w = cur.w, k = Mathf.Min(t / w, 1f);
            var mv = cur.move;
            if (mv != "spin") FaceTo(p.transform.position, dt, 7f);
            var v = Vector3.zero;
            var u = to / Mathf.Max(d, 0.01f);
            if (mv == "dash" && t > w - 0.24f && d > 2.2f) { v = u * 17f; Ghost(dt, 0.04f); }                // 돌진
            else if (stepI == 0 && d > 2.8f && mv != "spin" && t < w - 0.2f) { v = u * 11f; Ghost(dt, 0.04f); }  // 중거리에서 휙 파고들며 첫 베기
            else if (d > 3f && mv != "spin") v = u * 3.2f;                                                   // 연속 베기 중에도 거리를 좁힘
            if (mv == "spin")
            {
                if (marks.Count > 0 && marks[0]) marks[0].Circle(transform.position, SPIN_R, k, 0.4f + 0.5f * k);
                body.localScale = Vector3.Scale(Vector3.one * SCALE, new Vector3(1f + 0.1f * k, 1f - 0.1f * k, 1f + 0.1f * k));
                if ((t % 0.07f) < dt) Fx.Converge(AimPoint, YELLOW, 3.4f);
            }
            var lp = body.localPosition;
            lp.x = cur.feint && t > w - 0.75f && t < w - 0.42f ? Mathf.Sin(t * 70f) * 0.04f : 0f;   // 멈칫(손을 든 채 떨림)
            body.localPosition = lp;
            if (!flared && t >= w - FLARE_LEAD)
            {
                flared = true;
                var hand = mv == "slash_l" ? handL : handR;
                FlashCue(hand.position + Vector3.up, cur.kind);
            }
            float flick = flared && (t % 0.08f) < 0.04f ? 1f : 0f;
            SetGlow(cur.kind, k * 0.8f + flick * 0.5f);
            Move(v);
            if (t >= w) StrikeStep();
        }

        void StrikeStep()
        {
            var p = M.player;
            var to = G.Flat(p.transform.position - transform.position);
            float d = to.magnitude;
            SetGlow("", 0f);
            poseRate = 40f;
            var mv = cur.move;
            bool parried = false;
            int hurt0 = M.stats["hurt"], par0 = M.stats["parry"];
            if (cur.kind == "red")
            {
                switch (mv)
                {
                    case "slash_r": poseR = new Vector3(-1.5f, 0, 0.7f); twist = -0.5f; break;
                    case "slash_l": poseL = new Vector3(-1.5f, 0, -0.7f); twist = 0.5f; break;
                    default: poseR = new Vector3(-1.6f, 0, 0); twist = -0.2f; break;
                }
                Fx.SlashArc(transform.position + Vector3.up * 1.3f, yaw, new Color(1f, 0.4f, 0.5f), 3.6f, true, mv == "slash_l" ? -1f : 1f);
                Sfx.Play("slash_big", Random.Range(0.75f, 0.85f), -2f);
                if (d < PARRY_REACH && p.TryParry(AimPoint)) { parried = true; knock = -to.normalized * 2.2f; }
                else if (d < REACH && (d < 1.2f || Vector3.Dot(Fwd, to / Mathf.Max(d, 0.01f)) > 0f)) p.Hurt(transform.position, 1);
            }
            else
            {
                // 노랑 회전 베기
                spinT = 0f;
                body.localScale = Vector3.one * SCALE;
                ClearMarks();
                Fx.Ring(transform.position + Vector3.up * 0.15f, YELLOW, SPIN_R, true);
                Fx.Burst(transform.position + Vector3.up, YELLOW, 60, 10f, 0.09f, 0.6f);
                Sfx.Play("smash", 0.7f);
                M.AddShake(0.6f);
                if (d < SPIN_R + 0.3f)
                {
                    // 회심의 방패 + 차징 패링이면 강공격(회전 베기)도 받아냄 → 크게 휘청(반격 기회)
                    if (p.TryParry(AimPoint, true))
                    {
                        heavyParried++;
                        LogStrike(mv, d, hurt0, par0);
                        var kv = -to.normalized * 4f;
                        Interrupt(1.5f);
                        knock = kv;
                        stunVisible = true;
                        return;
                    }
                    if (p.parryOn) M.DodgeOnlyWarn(p.Chest);
                    p.Hurt(transform.position, 2);
                }
            }
            LogStrike(mv, d, hurt0, par0);
            stepI++;
            if (parried && stepI >= seq.Count)
            {
                // 마지막 타를 패링당하면 크게 휘청(반격 기회)
                var kv = -to.normalized * 4f;
                Interrupt(1.3f);
                knock = kv;
                stunVisible = true;
                return;
            }
            if (stepI < seq.Count) BeginStep();
            else
            {
                state = "recover";
                t = 0f;
                recDur = cur.rec;
                actionCd = phase2 ? Random.Range(0.3f, 0.9f) : Random.Range(0.6f, 1.3f);
            }
        }

        void LogStrike(string mv, float d, int hurt0, int par0)
        {
            if (!M.botOn) return;
            var p = M.player;
            Debug.Log($"PTC_STRIKE who=Boss move={mv} kind={kind} d={d:0.00} parryOn={p.parryOn} charged={p.charged} dodge={p.dodgeT:0.00} -> parried={M.stats["parry"] > par0} hurt={M.stats["hurt"] > hurt0}");
        }

        // ───────── 원거리: 단검 세 갈래 투척(빨강)

        void StartThrow()
        {
            state = "throw";
            t = 0f;
            flared = false;
            kind = "red";
            poseRate = 8f;
            poseR = new Vector3(2.2f, 0, -0.6f); poseL = new Vector3(2.2f, 0, 0.6f);
            ClearMarks();
            for (int i = 0; i < 3; i++) { lasers.Add(Telegraph.Make(Telegraph.Kind.Laser, RED)); throwDirs[i] = Fwd; }
            Sfx.Play("warn", 0.8f, -6f);
        }

        Vector3 ThrowFrom => transform.position + Vector3.up * 1.7f + Fwd * 0.8f;

        void Throw(float dt)
        {
            var p = M.player;
            t += dt;
            float k = Mathf.Min(t / THROW_T, 1f);
            Move(Vector3.zero);
            bool locked = t >= THROW_T - THROW_LOCK;
            if (!locked)
            {
                FaceTo(p.transform.position, dt, 10f);
                var c = (p.Chest - ThrowFrom).normalized;
                for (int i = 0; i < 3; i++) throwDirs[i] = Quaternion.AngleAxis((i - 1) * 0.22f * Mathf.Rad2Deg, Vector3.up) * c;
            }
            for (int i = 0; i < lasers.Count; i++)
            {
                float a = locked ? ((t % 0.06f) < 0.03f ? 1f : 0.55f) : 0.35f + 0.45f * k;
                if (lasers[i]) lasers[i].Laser(ThrowFrom, throwDirs[i], 30f, a);
            }
            if (!flared && t >= THROW_T - FLARE_LEAD) { flared = true; FlashCue(ThrowFrom + Vector3.up * 0.4f, "red"); }
            SetGlow("red", k);
            if (t >= THROW_T)
            {
                poseRate = 30f;
                poseR = new Vector3(-1.2f, 0, 0.3f); poseL = new Vector3(-1.2f, 0, -0.3f);
                SetGlow("", 0f);
                for (int i = 0; i < 3; i++) Arrow.Fire(ThrowFrom, throwDirs[i], DAGGER_SPEED, false, this, true);
                ClearMarks();
                Sfx.Play("arrow", 0.8f);
                Sfx.Play("swoosh", 0.7f);
                Aftercast(AFTER_THROW);   // 날아오는 단검부터 대응할 수 있게 잠깐 멈춤
            }
        }

        /// 원거리 공격 직후: 던진 자세를 풀며 잠깐 지켜봄(이 동안은 공격하지 않음)
        void Aftercast(float dur) { state = "aftercast"; t = 0f; afterDur = dur; }

        /// 원거리 공격 뒤에는 그림자 걸음으로 다시 붙거나, 멀면 가끔 그대로 돌진해 옴
        void AfterRanged()
        {
            var pp = M.player.transform.position;
            if (Vector3.Distance(transform.position, pp) > 5.5f && Random.value < 0.35f) { StartCharge(); return; }
            StartStep(phase2 && Random.value < 0.5f);
        }

        // ───────── 거리 두기: 뒤로 크게 뛰어 빠진 뒤 원거리 공격

        void StartRetreat(string next = "")
        {
            var pp = M.player.transform.position;
            var away = G.Flat(transform.position - pp);
            away = away.magnitude < 0.1f ? -Fwd : away.normalized;
            // 벽이 있으면 조금씩 틀어서 빈 쪽으로
            var dir = away;
            for (int i = 0; i < 9; i++)
            {
                var c = Quaternion.AngleAxis(Mathf.Ceil(i / 2f) * 0.4f * (i % 2 == 0 ? 1f : -1f) * Mathf.Rad2Deg, Vector3.up) * away;
                if (PathClear(transform.position, transform.position + c * RETREAT_DIST)) { dir = c; break; }
            }
            dashDir = dir;
            state = "retreat";
            t = 0f;
            ghostT = 0f;
            retreatNext = next != "" ? next : (Random.value < 0.55f ? "throw" : "charge");
            poseRate = 12f;
            poseR = new Vector3(2f, 0, -1f); poseL = new Vector3(2f, 0, 1f);   // 양팔을 벌리고 뒤로 공중제비
            lean = -0.45f;
            Sfx.Play("swoosh", 0.55f, -2f);
            Sfx.Play("vanish", 1.5f, -6f);
            Fx.Burst(transform.position + Vector3.up * 0.4f, SMOKE, 18, 4f, 0.1f, 0.4f, 0f);
        }

        void Retreat(float dt)
        {
            var p = M.player;
            t += dt;
            FaceTo(p.transform.position, dt, 12f);
            var v = Vector3.zero;
            if (t < RETREAT_T)
            {
                float k = t / RETREAT_T;
                v = dashDir * (RETREAT_DIST / RETREAT_T) * (1.5f - k);   // 처음에 빠르고 끝에 느리게
                bodyY = Mathf.Sin(k * Mathf.PI) * 1.1f;
                Ghost(dt, 0.035f);
                if (HitWall) t = RETREAT_T;
            }
            else
            {
                bodyY = 0f;
                lean = 0f;
                if (t >= RETREAT_T + 0.16f)   // 착지 후 아주 잠깐
                {
                    if (retreatNext == "throw") StartThrow();
                    else StartCharge();
                }
            }
            Move(v);
        }

        // ───────── 장거리 돌진(빨강): 바닥 빨간 띠로 길을 보여 주고 순식간에 파고듦

        void StartCharge(int count = -1)
        {
            if (count < 0) count = phase2 ? 2 : 1;
            chargesLeft = count;
            ClearMarks();
            state = "charge";
            kind = "red";
            t = 0f;
            flared = false;
            chargeHit = false;
            chargeParried = false;
            blinkT = 0f;
            chargeW = count >= (phase2 ? 2 : 1) ? CHARGE_WIND : CHARGE_WIND2;
            marks.Add(Telegraph.Make(Telegraph.Kind.Lane, RED));
            poseRate = 9f;
            poseR = new Vector3(1.5f, 0, 0f);    // 단검을 앞으로 겨눔
            poseL = new Vector3(-0.8f, 0, 0.6f);
            twist = 0.3f;
            lean = 0.5f;                          // 몸을 낮게
            Sfx.Play("warn", 0.7f, -5f);
        }

        void Charge(float dt)
        {
            var p = M.player;
            t += dt;
            // 연속 돌진: 잠깐 사라졌다가 옆쪽 먼 곳에 나타남
            if (blinkT > 0f)
            {
                blinkT -= dt;
                Move(Vector3.zero);
                if (blinkT <= 0f) ChargeReappear();
                return;
            }
            float w = chargeW, H = w + CHARGE_RUSH;
            var lane = marks.Count > 0 ? marks[0] : null;
            if (t < w)
            {
                bool locked = t >= w - CHARGE_LOCK;
                var to = G.Flat(p.transform.position - transform.position);
                if (!locked && to.magnitude > 0.1f) { chargeDir = to.normalized; chargeStop = Mathf.Max(to.magnitude - 1.5f, 0.5f); }
                yaw = G.LerpAngle(yaw, G.YawTo(chargeDir), G.Damp(14f, dt));
                float k = t / w;
                body.localScale = Vector3.Scale(Vector3.one * SCALE, new Vector3(1f + 0.06f * k, 1f - 0.08f * k, 1f + 0.06f * k));
                float ll = M.RayLen(transform.position + Vector3.up * 0.5f, chargeDir, chargeStop + 4f);
                if (lane)
                {
                    float a = locked ? ((t % 0.08f) < 0.04f ? 1f : 0.5f) : 0.35f + 0.5f * k;
                    lane.Lane(transform.position, chargeDir, ll, CHARGE_W, k, a);
                }
                Move(Vector3.zero);
                chargeFrom = transform.position;
                chargeStop = Mathf.Min(chargeStop, ll - 1.2f);   // 벽 앞에서 멈춤(몸 반지름만큼 여유)
            }
            else if (t < H)
            {
                // 파고들기(처음 빠르고, 타격 순간 앞에서 멈춤)
                body.localScale = Vector3.one * SCALE;
                poseRate = 20f;
                float k = (t - w) / CHARGE_RUSH;
                float e = 1f - (1f - k) * (1f - k);
                var target = chargeFrom + chargeDir * Mathf.Max(chargeStop, 0f) * e;
                if (cc.enabled) lastFlags = cc.Move(G.Flat(target - transform.position));
                Ghost(dt, 0.025f);
                if (lane) { lane.Vanish(0.15f); marks.Clear(); }
            }
            else if (!chargeHit) ChargeStrike();
            else if (t < H + 0.22f && !chargeParried) Move(chargeDir * 9f * (1f - (t - H) / 0.22f));   // 빗나가면 관성으로 조금 더 미끄러짐
            else
            {
                Move(Vector3.zero);
                if (chargesLeft > 1)
                {
                    chargesLeft--;
                    blinkT = 0.2f;
                    Vanish();
                }
                else if (t >= H + 0.5f)
                {
                    lean = 0f; twist = 0f; poseRate = 6f; poseR = poseL = Vector3.zero;
                    state = "recover";
                    t = 0f;
                    recDur = phase2 ? 0.5f : 0.7f;
                    actionCd = Random.Range(0.4f, 0.9f);
                }
            }
            if (!flared && t >= H - FLARE_LEAD) { flared = true; FlashCue(handR.position + Vector3.up, "red"); }
            SetGlow(!chargeHit ? "red" : "", Mathf.Clamp01(t / H));
        }

        void ChargeStrike()
        {
            var p = M.player;
            chargeHit = true;
            SetGlow("", 0f);
            lean = 0.2f;
            poseR = new Vector3(-1.6f, 0, 0);
            poseRate = 40f;
            Fx.SlashArc(transform.position + Vector3.up * 1.3f, yaw, new Color(1f, 0.4f, 0.5f), 3.6f, true, 1f);
            Sfx.Play("slash_big", Random.Range(0.7f, 0.8f), -1f);
            int hurt0 = M.stats["hurt"], par0 = M.stats["parry"];
            // 띠 안에 있으면 맞음(띠 밖으로 피했으면 스쳐 지나감)
            var rel = G.Flat(p.transform.position - chargeFrom);
            float along = Vector3.Dot(rel, chargeDir);
            float lat = (rel - chargeDir * along).magnitude;
            bool inLane = lat < CHARGE_W * 0.5f + 0.45f && along > -0.5f && along < chargeStop + 2.6f;
            float d = G.Flat(p.transform.position - transform.position).magnitude;
            if ((inLane || d < PARRY_REACH) && d < PARRY_REACH + 1f && p.TryParry(AimPoint))
            {
                chargeParried = true;
                knock = -chargeDir * 7f;   // 크게 튕겨남(슈퍼아머라 어질어질은 없음)
            }
            else if (inLane && d < REACH + 0.6f) p.Hurt(transform.position, 1);
            LogStrike("charge", d, hurt0, par0);
        }

        /// 연속 돌진 두 번째: 플레이어 옆쪽(약 70~110°) 먼 곳에 나타나 다시 겨눔
        void ChargeReappear()
        {
            var pp = G.Flat(M.player.transform.position);
            var u = G.Flat(transform.position - pp);
            u = u.magnitude > 0.1f ? u.normalized : Vector3.forward;
            float sd = Random.value < 0.5f ? 1f : -1f;
            var spot = pp + u * 6.5f;
            for (int i = 0; i < 8; i++)
            {
                float a = (Random.Range(1.2f, 1.9f) + i * 0.35f) * sd * (i % 2 == 0 ? 1f : -1f);
                var c = pp + Quaternion.AngleAxis(a * Mathf.Rad2Deg, Vector3.up) * u * 6.5f;
                if (OnFloor(c) && PathClear(pp, c)) { spot = c; break; }
            }
            Teleport(spot);
            Show(true);
            FaceInstant(pp);
            Fx.Burst(transform.position + Vector3.up, SMOKE, 30, 5f, 0.12f, 0.5f, 2f);
            Sfx.Play("vanish", 1.3f);
            StartCharge(chargesLeft);
        }

        bool OnFloor(Vector3 p) => NavMesh.SamplePosition(p, out var h, 0.6f, Level.ENEMY_AREAS) && G.Flat(h.position - p).magnitude < 0.6f;

        // ───────── 그림자 걸음(사라졌다가 플레이어 곁에 나타남)

        void StartStep(bool behind)
        {
            state = "step";
            t = 0f;
            stepBehind = behind;
            Vanish();
        }

        void Vanish()
        {
            Fx.Afterimage(transform.position, SCALE * 0.95f, new Color(0.55f, 0.3f, 1f), 0.45f);
            Fx.Burst(transform.position + Vector3.up, SMOKE, 30, 5f, 0.12f, 0.5f, 2f);
            Sfx.Play("vanish", 0.9f);
            Show(false);
            SetGlow("", 0f);
        }

        void StepAppear()
        {
            var pp = G.Flat(M.player.transform.position);
            var cf = G.Fwd(M.camYaw);   // 카메라가 보는 방향
            Vector3 bas;
            if (stepBehind) bas = Quaternion.AngleAxis((Mathf.PI + Random.Range(-0.7f, 0.7f)) * Mathf.Rad2Deg, Vector3.up) * cf;   // 화면 뒤쪽(등 뒤)에서 기습
            else bas = G.Flat(transform.position - pp).normalized;
            if (bas.magnitude < 0.1f) bas = cf;
            var spot = pp + bas * 2.5f;
            for (int i = 0; i < 8; i++)
            {
                var c = pp + Quaternion.AngleAxis(i * 0.8f * (i % 2 == 0 ? 1f : -1f) * Mathf.Rad2Deg, Vector3.up) * bas * 2.5f;
                if (OnFloor(c) && OnFloor(pp + (c - pp) * 1.4f)) { spot = c; break; }
            }
            Teleport(spot);
            FaceInstant(pp);
            Show(true);
            Fx.Burst(transform.position + Vector3.up, SMOKE, 30, 5f, 0.12f, 0.5f, 2f);
            Sfx.Play("vanish", 1.3f);
            if (M.botOn) Debug.Log($"PTC_BOSS step behind={stepBehind}");
            Combo(new List<Step> { new Step { w = 0.72f, move = "stab" } });
        }

        // ───────── 2페이즈 / 포효

        void StartRoar(bool toPhase2)
        {
            ClearMarks();
            ResetMotion();
            body.localScale = Vector3.one * SCALE;
            seq.Clear();
            SetGlow("", 0f);
            stun = 0f; stunVisible = false;
            state = "roar";
            t = 0f;
            nextState = "chase";
            if (toPhase2)
            {
                phase2 = true;
                speed += 0.9f;
                foreach (var m in eyeMats) { m.SetColor("_BaseColor", EYE_RAGE); m.SetColor("_EmissionColor", EYE_RAGE * 3f); }
                M.hud.Banner("녹타가 분노했다!", "더 빠르고, 더 교활해집니다", EYE_RAGE, 1.4f);
                if (M.botOn) Debug.Log($"PTC_BOSS phase2 hp={hp}");
            }
            RoarFx(1f);
        }

        void RoarFx(float k)
        {
            Sfx.Play("roar", 1f);
            M.AddShake(0.8f * k);
            M.FovKick(0.6f * k);
            Fx.Ring(transform.position + Vector3.up * 0.2f, G.C("b06cff"), 7f, true);
            Fx.Ring(transform.position + Vector3.up * 0.2f, Color.white, 4.5f, true);
            poseRate = 12f;
            poseR = new Vector3(2.4f, 0, -0.9f); poseL = new Vector3(2.4f, 0, 0.9f);
            Tw.Run(this, 1f, null, () => { if (state == "roar" || state == "intro" || state == "chase") { poseR = poseL = Vector3.zero; } });
        }

        // ───────── 쓰러짐(라운드 6에서는 최후의 발악 · 좌클릭 연타 뒤에 부름)

        public void FinalBlow()
        {
            if (state == "dying") return;
            ClearMarks();
            ResetMotion();
            seq.Clear();
            state = "dying";
            stun = 0f; stunVisible = false;
            SetGlow("", 0f);
            M.Slowmo(1.8f);
            M.AddShake(1f);
            M.FovKick(1f);
            M.Hitstop(0.18f);
            Sfx.Play("slash_big", 0.7f, 2f);
            Sfx.Play("break", 0.7f);
            Sfx.Play("clash", 0.8f);
            Fx.Flare(AimPoint, Player.EMP_COL, 9f);
            Fx.Burst(AimPoint, G.C("ffe9a0"), 120, 14f, 0.1f, 0.9f);
            Fx.Burst(AimPoint, G.C("b06cff"), 60, 9f, 0.12f, 1f);
            Fx.Ring(transform.position + Vector3.up * 0.2f, Player.EMP_COL, 8f, true);
            // 무릎을 꿇듯 기울었다가 사라짐
            Tw.Run(this, 0.5f, k => { lean = 0.35f * k; bodyY = -0.35f * k; }, null, 0f, true);
            Tw.Run(this, 0.01f, null, () => { hp = 0; Die(); }, 0.7f, true);
        }
    }
}
