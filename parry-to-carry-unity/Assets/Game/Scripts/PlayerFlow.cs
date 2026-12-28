using UnityEngine;

namespace Ptc
{
    /// 유수검 쪽 플레이어: 회피패링 판정 자리, 흘려베기(적 앞으로 미끄러지며 벰), 파문찌르기(길고 좁은 찌르기), 물 검.
    public partial class Player
    {
        const float SLASH_REACH = 4.1f, SLASH_GLIDE = 4.6f, STAB_REACH = 6.2f, STAB_HALF = 1.25f;
        const float STAB_DASH = 3f, STAB_DASH_V = 20f;   // 파문찌르기와 함께 앞으로 돌진: 거리 · 빠르기(처음부터 끝까지 같은 빠르기)
        const float SLASH_AIM = 52f, SLASH_BACK = 2.5f;   // 흘려베기만 조금 더 넓게 · 앞에 적이 없으면 바로 뒤(몸에서 이 거리 안)의 적도 벰(사용자 2026-12-27)
        const float FLOW_AIM = 45f;   // 유수공격이 따라가는 부채꼴: 보는 쪽 좌우 45°(사용자 2026-12-25, 예전에는 유수 중 뒤쪽 적까지)
        const int K_SLASH = 5, K_STAB = 6;   // atkKind

        Vector3 dodgeFrom;              // 회피를 시작한 자리
        float glideT; Vector3 glideV;   // 유수공격: 맞는 순간까지 미끄러져 들어감
        bool stabDash, glideCut;        // 파문찌르기 돌진 중 · 이번 프레임에 돌진이 끝남
        float dodgeBuf, stabBuf;        // 유수공격이 닿기 직전에 누른 회피 · 우클릭
        Vector3 dodgeBufDir;
        float flowSide = 1f;            // 흘려베기는 좌우로 번갈아

        public float StamMax => Flow.On ? 1f : STAMINA_MAX;
        public Vector3 DodgeDir => dodgeDir;
        /// 유수공격을 휘둘렀고 아직 닿기 전
        public bool FlowSwing => atkT >= 0f && atkHitT > 0f && atkKind >= K_SLASH;

        /// 유수검: 평타 · 흘려베기를 휘두르기 시작한 뒤 잠깐 회피와 같은 판정
        public bool SwingEvade => Flow.On && atkT >= 0f && atkKind != K_STAB
            && (atkKind == K_SLASH ? atkT - atkT0 < Flow.SLASH_EVADE * atkRate : swingLive && atkT - atkT0 < Flow.SWING_EVADE * atkRate);
        bool swingLive, swingCaught;   // 이번 평타에 판정이 있음 · 지난 평타가 공격을 받아 냄
        float swingAt = -9f;           // 지난 평타를 시작한 때(플레이어 시간)

        /// 평타 시작: 지난 평타가 공격을 받아 냈거나 SWING_REST만큼 쉬었을 때만 회피 판정이 붙음
        void FlowSwingStart()
        {
            swingLive = swingCaught || time - swingAt >= Flow.SWING_REST;
            swingCaught = false; swingAt = time;
        }
        public void SwingCaught() { if (dodgeT <= 0f) swingCaught = true; }

        /// 공격이 닿았는지 볼 때 쓰는 자리. 회피패링 중이면 회피를 시작한 자리가 더 가까울 때 그 자리로 봄
        /// (제자리에 있었으면 맞았을 공격을 회피로 받아 낸 것).
        public Vector3 ParrySpot(Vector3 src)
        {
            var now = transform.position;
            if (dodgeT <= 0f || !(Flow.Evading(this) || Flow.On && Flow.on)) return now;   // 유수 중에는 피하기 성공을 볼 때 씀(무적이라 맞지는 않음)
            return (dodgeFrom - src).sqrMagnitude < (now - src).sqrMagnitude ? dodgeFrom : now;
        }

        /// 회피패링 성공: 패링과 같은 손맛. heavy = 공명 「수룡」으로 노란 강공격을 받아 냄
        public void EvadeParry(Vector3 from, bool heavy)
        {
            lastParryCharged = heavy; lastParryEvade = true;
            parryBuffer = 0f;   // 구르는 동안 눌러 둔 패링이 뒤늦게 나와 흘려베기를 끊지 않게
            if (heavy) M.stats["heavy_parry"]++;
            Face(from);
            CartoonFx.wet = true;   // 패링 섬광도 물빛으로
            try { M.OnParry(transform.position + Vector3.up * 0.95f + Forward * 0.55f, heavy, true); }
            finally { CartoonFx.wet = false; }
            Rune.OnParry(this, false);   // 룬 「반격」 · 담긴 공격: 회피로 받아 낸 것도 패링
        }

        /// 흘려베기가 노릴 적: 보는 쪽 부채꼴 안에서 먼저 찾고, 없으면 바로 뒤에 붙은 가장 가까운 적
        Enemy AimSlash()
        {
            var best = AimEnemy(SLASH_GLIDE + SLASH_REACH, SLASH_AIM);
            if (best) return best;
            var camFwd = G.Fwd(M.camYaw); float near = SLASH_BACK;
            foreach (var e in M.enemies)
            {
                if (e == null || e.dead) continue;
                var to = G.Flat(e.transform.position - transform.position);
                float d = to.magnitude - e.radius;
                if (d < near && Vector3.Dot(camFwd, to) < 0f) { near = d; best = e; }
            }
            if (best) Face(best.transform.position);
            return best;
        }

        /// 흘려베기: best 앞까지 미끄러지며 벰
        void StartFlowSlash(Enemy best)
        {
            Flow.OnAttack(this, false);
            parryBuffer = 0f;
            atkSpin = atkBig = atkFast = false; atkLast = false;
            atkKind = K_SLASH;
            flowSide = -flowSide; atkDir = flowSide;
            BeginSwing(0.05f, 1.8f);   // 누르고 0.08초 뒤에 닿음(예전 0.14초)
            Glide(best, 1.2f, SLASH_GLIDE);
        }

        /// 파문찌르기: 앞으로 길고 좁게. 회피 앞 절반이나 흘려베기가 닿기 전에 누르면 잠깐 기다렸다가 나감.
        public void PressStab()
        {
            if (parryOnly || finisher || staggerT > 0f || hp <= 0) return;
            if (dodgeT > DODGE_TIME * 0.5f || FlowSwing) { stabBuf = 0.35f; return; }
            if (dodgeT > 0f) { dodgeT = 0f; dodgeRec = 0f; }
            stabBuf = 0f; parryBuffer = 0f; parryOn = false; cwinT = 0f;
            AimEnemy(STAB_DASH + STAB_REACH, FLOW_AIM);
            Flow.OnAttack(this, true);
            atkSpin = atkBig = atkFast = false; atkLast = false;
            atkKind = K_STAB; atkDir = 1f;
            BeginSwing(0.06f, 1.15f);   // 누르고 0.12초 뒤에 찌르며 돌진
        }

        /// 맞는 순간까지 대상 앞(gap)으로 미끄러짐. 대상이 없으면 앞으로 조금.
        void Glide(Enemy e, float gap, float max)
        {
            stabDash = false;
            var dir = Forward; float len = 1.2f;
            if (e)
            {
                var to = G.Flat(e.transform.position - transform.position);
                if (to.magnitude > 0.1f) dir = to.normalized;
                len = Mathf.Clamp(to.magnitude - e.radius - gap, 0f, max);
            }
            glideT = (ATK_HIT_T - atkT0) / atkRate;
            glideV = dir * (len / glideT);
        }

        /// 닿는 순간 미끄러지던 속도를 끊음(남겨 두면 적을 지나쳐 다음 베기가 빗나감)
        void EndGlide()
        {
            if (glideT > 0f) cc.Move(glideV * glideT);   // 판정이 이번 프레임 이동보다 먼저라, 남은 만큼 마저 들어감
            glideT = 0f;
            hv = lastPush + glideV * 0.08f;
        }

        void DoFlowSlash()
        {
            var fwd = Forward;
            EndGlide();
            bool hit = false;
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead) continue;
                var to = G.Flat(e.transform.position - transform.position);
                float d = to.magnitude;
                if (d > SLASH_REACH + e.radius || (d > 0.6f && Vector3.Dot(fwd, to / d) < 0f)) continue;
                WetHit(e, G.Roll(Flow.DMG_SLASH) + Flow.swell, fwd, false);
                FlowFx.Splash(e.AimPoint, fwd, 7);
                hit = true;
            }
            if (M.botOn) Debug.Log($"PTC_FLOW slash hit={hit} near={NearD():0.0} at={transform.position.ToString("0.0")}");
            Flow.OnHit(this, false, hit);
            if (hit) { M.HitFeel(0.2f, 0.06f); Rune.OnSwing(this); }
        }

        /// 가장 가까운 적까지의 거리(봇 기록용)
        float NearD()
        {
            float best = 99f;
            foreach (var e in M.enemies) if (e != null && !e.dead) best = Mathf.Min(best, G.Flat(e.transform.position - transform.position).magnitude);
            return best;
        }

        /// 유수공격 대미지: 타격 이펙트를 물빛 물보라로
        static void WetHit(Enemy e, int dmg, Vector3 dir, bool big)
        {
            CartoonFx.wet = true;
            try { Blood.Hit(e, dmg, dir, big, heavy: big); }
            finally { CartoonFx.wet = false; }
        }

        /// 찌르는 순간 돌진이 시작되고, 돌진할 길까지 한 번에 판정
        void DoStab()
        {
            var fwd = Forward;
            stabDash = true; glideCut = false;
            glideV = fwd * STAB_DASH_V; glideT = STAB_DASH / STAB_DASH_V;
            const float LANE = STAB_DASH + STAB_REACH;
            bool hit = false;
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead) continue;
                var to = G.Flat(e.transform.position - transform.position);
                float along = Vector3.Dot(to, fwd), lat = Mathf.Abs(Vector3.Dot(to, new Vector3(fwd.z, 0, -fwd.x)));
                if (along < -0.3f || along > LANE + e.radius || lat > STAB_HALF + e.radius) continue;
                WetHit(e, G.Roll(Flow.DMG_STAB), fwd, true);
                hit = true;
            }
            FlowFx.Stab(transform.position + Vector3.up * 0.8f, fwd, LANE);
            CartoonFx.WindLine(transform.position + fwd * 0.6f, transform.position + fwd * LANE, 1.1f, true);
            Sfx.Play("smash", 1.3f, -2f);
            if (M.botOn) Debug.Log($"PTC_FLOW stab hit={hit} near={NearD():0.0}");
            Flow.OnHit(this, true, hit);
            if (hit) { M.OnPlayerHitEnemy(true); Rune.OnStab(this); }
        }

        /// 유수공격이 닿기 직전에 누른 회피 · 우클릭을 이어서 처리
        void UpdateFlowBuffers(float dt)
        {
            if (dodgeBuf > 0f)
            {
                dodgeBuf -= dt;
                if (!FlowSwing) { dodgeBuf = 0f; PressDodge(dodgeBufDir); }
            }
            if (stabBuf > 0f)
            {
                stabBuf -= dt;
                if (dodgeT <= DODGE_TIME * 0.5f && !FlowSwing) { stabBuf = 0f; Flow.RightClick(this); }
            }
        }

        /// 유수검: 물줄기 하나가 출렁이며 검날을 이룸. 속에는 옅은 물줄기, 겉에는 물방울이 칼끝으로 흘러감.
        void BuildWaterBlade()
        {
            lookRoot = Toon.Node(bladeRoot, "waterBlade", Vector3.zero).transform;
            var water = LookMat(FlowFx.WATER); var pale = LookMat(FlowFx.PALE);
            var outer = new FlowFx.Stream(18, 8); var inner = new FlowFx.Stream(18, 6);
            lookMeshes.Add(outer.mesh); lookMeshes.Add(inner.mesh);
            Toon.AddMat(lookRoot, outer.mesh, water, Vector3.zero, false);
            Toon.AddMat(lookRoot, inner.mesh, pale, Vector3.zero, false);
            var drops = new Transform[4];
            for (int i = 0; i < drops.Length; i++) drops[i] = Toon.AddMat(lookRoot, Toon.Sphere(0.03f, 8), pale, Vector3.zero, false).transform;
            float ft = 0f;
            lookTick = dt =>
            {
                ft += dt * (Flow.slash ? 1.9f : 1f) * (1f + 2.5f * lookKick);
                float fat = 1f + (Flow.slash ? 0.22f : 0f) + 0.12f * Flow.ripple;
                outer.Set(ft, 0.088f * fat, 1.2f, 0.034f, 0f);
                inner.Set(ft, 0.034f * fat, 1.12f, 0.05f, 1.9f);
                for (int i = 0; i < drops.Length; i++)
                {
                    float v = Mathf.Repeat(ft * 0.85f + i * 0.27f, 1f), a = i * 2.4f + ft * 3f;
                    drops[i].localPosition = new Vector3(Mathf.Cos(a) * 0.11f, 0.1f + v * 1.1f, Mathf.Sin(a) * 0.07f);
                    drops[i].localScale = Vector3.one * (0.4f + 0.9f * Mathf.Sin(v * Mathf.PI));
                }
                var glow = lookGlow * lookEnergy * 0.45f;
                water.SetColor("_EmissionColor", glow + FlowFx.WATER * (Flow.slash ? 0.45f : 0.1f));
                pale.SetColor("_EmissionColor", glow + FlowFx.PALE * (Flow.slash ? 0.5f : 0.15f));
            };
        }
    }
}
