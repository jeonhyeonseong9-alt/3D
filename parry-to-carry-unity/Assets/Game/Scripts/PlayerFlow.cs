using UnityEngine;

namespace Ptc
{
    /// 유수검 쪽 플레이어: 회피패링 판정 자리, 흘려베기(적 앞으로 미끄러지며 벰), 파문찌르기(길고 좁은 찌르기), 물 검.
    public partial class Player
    {
        const float SLASH_REACH = 2.9f, SLASH_GLIDE = 4.6f, STAB_REACH = 5.6f, STAB_HALF = 0.9f;
        const int K_SLASH = 5, K_STAB = 6;   // atkKind

        Vector3 dodgeFrom;              // 회피를 시작한 자리
        float glideT; Vector3 glideV;   // 유수공격: 맞는 순간까지 미끄러져 들어감
        float dodgeBuf, stabBuf;        // 유수공격이 닿기 직전에 누른 회피 · 우클릭
        Vector3 dodgeBufDir;
        float flowSide = 1f;            // 흘려베기는 좌우로 번갈아

        public float StamMax => Flow.On ? 1f : STAMINA_MAX;
        public Vector3 DodgeDir => dodgeDir;
        /// 유수공격을 휘둘렀고 아직 닿기 전
        public bool FlowSwing => atkT >= 0f && atkHitT > 0f && atkKind >= K_SLASH;

        /// 공격이 닿았는지 볼 때 쓰는 자리. 회피패링 중이면 회피를 시작한 자리가 더 가까울 때 그 자리로 봄
        /// (제자리에 있었으면 맞았을 공격을 회피로 받아 낸 것).
        public Vector3 ParrySpot(Vector3 src)
        {
            var now = transform.position;
            if (!Flow.Evading(this)) return now;
            return (dodgeFrom - src).sqrMagnitude < (now - src).sqrMagnitude ? dodgeFrom : now;
        }

        /// 회피패링 성공: 패링과 같은 손맛. heavy = 공명 「수룡」으로 노란 강공격을 받아 냄
        public void EvadeParry(Vector3 from, bool heavy)
        {
            lastParryCharged = heavy;
            parryBuffer = 0f;   // 구르는 동안 눌러 둔 패링이 뒤늦게 나와 흘려베기를 끊지 않게
            if (heavy) M.stats["heavy_parry"]++;
            Face(from);
            M.OnParry(transform.position + Vector3.up * 0.95f + Forward * 0.55f, heavy);
        }

        /// 흘려베기: best 앞까지 미끄러지며 벰
        void StartFlowSlash(Enemy best)
        {
            Flow.OnAttack(this, false);
            parryBuffer = 0f;
            atkSpin = atkBig = atkFast = false; atkBonus = 0;
            atkKind = K_SLASH;
            flowSide = -flowSide; atkDir = flowSide;
            BeginSwing(0f, 1.45f);
            Glide(best, 1.2f, SLASH_GLIDE);
        }

        /// 파문찌르기: 앞으로 길고 좁게. 회피 앞 절반이나 흘려베기가 닿기 전에 누르면 잠깐 기다렸다가 나감.
        public void PressStab()
        {
            if (parryOnly || finisher || staggerT > 0f || hp <= 0) return;
            if (dodgeT > DODGE_TIME * 0.5f || FlowSwing) { stabBuf = 0.35f; return; }
            if (dodgeT > 0f) { dodgeT = 0f; dodgeRec = 0f; }
            stabBuf = 0f; parryBuffer = 0f; parryOn = false; cwinT = 0f;
            var best = AimEnemy(STAB_REACH + 1.6f);
            Flow.OnAttack(this, true);
            atkSpin = atkBig = atkFast = false; atkBonus = 0;
            atkKind = K_STAB; atkDir = 1f;
            BeginSwing(0f, 1.15f);
            Glide(best, 2.6f, 2.4f);
        }

        /// 맞는 순간까지 대상 앞(gap)으로 미끄러짐. 대상이 없으면 앞으로 조금.
        void Glide(Enemy e, float gap, float max)
        {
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
                Blood.Hit(e, G.Roll(Flow.DMG_SLASH) + Flow.swell, fwd, false);
                FlowFx.Splash(e.AimPoint, fwd, 7);
                hit = true;
            }
            if (M.botOn) Debug.Log($"PTC_FLOW slash hit={hit} near={NearD():0.0} at={transform.position.ToString("0.0")}");
            Flow.OnHit(this, false, hit);
            if (hit) M.HitFeel(0.2f, 0.06f);
        }

        /// 가장 가까운 적까지의 거리(봇 기록용)
        float NearD()
        {
            float best = 99f;
            foreach (var e in M.enemies) if (e != null && !e.dead) best = Mathf.Min(best, G.Flat(e.transform.position - transform.position).magnitude);
            return best;
        }

        void DoStab()
        {
            var fwd = Forward;
            EndGlide();
            push += fwd * 4f;
            bool hit = false;
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead) continue;
                var to = G.Flat(e.transform.position - transform.position);
                float along = Vector3.Dot(to, fwd), lat = Mathf.Abs(Vector3.Dot(to, new Vector3(fwd.z, 0, -fwd.x)));
                if (along < -0.3f || along > STAB_REACH + e.radius || lat > STAB_HALF + e.radius) continue;
                Blood.Hit(e, G.Roll(Flow.DMG_STAB), fwd, true, heavy: true);
                CartoonFx.BigHit(e.AimPoint);
                hit = true;
            }
            FlowFx.Stab(transform.position + Vector3.up * 0.8f, fwd, STAB_REACH);
            CartoonFx.WindLine(transform.position + fwd * 0.6f, transform.position + fwd * STAB_REACH * 1.1f, 0.8f, true);
            Sfx.Play("smash", 1.3f, -2f);
            if (M.botOn) Debug.Log($"PTC_FLOW stab hit={hit} near={NearD():0.0}");
            Flow.OnHit(this, true, hit);
            if (hit) M.OnPlayerHitEnemy(true);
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
