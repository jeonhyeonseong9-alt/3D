using UnityEngine;

namespace Ptc
{
    /// 쌍칼 고블린(1-3부터, Godot 판 twin_goblin.gd의 규칙). 빨간 베기를 두 번 연달아 휘두름.
    /// 첫 베기를 패링해도 멈추지 않고 곧장 두 번째 베기가 들어옴(간격 0.5~0.64초로 매번 다름). 두 번째까지 패링해야 크게 휘청.
    /// 강공격(노란 빛, 패링 불가)은 원거리 X자 검기: 멀리 있으면 그 자리에서, 붙어 있으면 가끔 뒤로 빠진 뒤 날림.
    /// 검기가 지나갈 길은 바닥의 노란 띠로 미리 보이고, 안쪽 띠가 끝까지 차오르면 발사.
    public class TwinGoblin : Goblin
    {
        const float GAP_MIN = 0.5f, GAP_MAX = 0.64f, FIRST_PARRY_KNOCK = 2.5f;
        const float WAVE_MIN_D = 4f, WAVE_WIND = 1.15f, WAVE_LOCK = 0.35f, DASH_SPEED = 13f, DASH_TIME = 0.32f;
        const float WAVE_CHANCE = 0.35f, BACKDASH_CHANCE = 0.2f;

        int combo;   // 0 = 첫 베기 준비, 1 = 두 번째 베기 준비
        float gap = 0.56f, farCd = 3f, ghostT;
        bool heavyLast;   // 강공격은 두 번 연속으로 안 씀
        Transform bladeR, bladeL;
        Telegraph lane;
        Vector3 waveDir = Vector3.forward;
        float waveLen = 10f;

        public override float WindDur => state == "wave" ? WAVE_WIND : (kind == "red" && combo == 1 ? gap : base.WindDur);
        public override bool Telegraphing => state == "wind" || state == "wave";
        public override float HitIn => state == "wave" ? WAVE_WIND - t : base.HitIn;
        public bool WaveLocked => state == "wave" && t >= WAVE_WIND - WAVE_LOCK;
        public Vector3 WaveDir => waveDir;
        public int Combo => combo;

        /// 뒤로 빠지기 · 검기 준비 · 두 번째 베기 준비 중에는 슈퍼아머(강화 평타로 때려도 두 번째 베기가 끊기지 않음)
        public override string ArmorNow =>
            state == "backdash" || state == "wave" || (state == "wind" && kind == "red" && combo == 1) ? "super" : base.ArmorNow;

        public override void Build(int depth)
        {
            skinCol = G.C("e8945e");
            gripCol = G.C("5a3a2c");
            base.Build(depth);
            speed = Mathf.Min(speed + 0.4f, 4.4f);
        }

        protected override void Decorate()
        {
            bladeR = weapon;
            bladeL = MakeBlade(G.P(-0.55f, 0.6f, -0.05f), 0.56f);
            // 빨간 머리띠 + 뒤로 날리는 매듭: 초록 고블린과 한눈에 구별
            var red = G.C("d8344a");
            var band = Toon.Add(body, Toon.Cyl(0.47f, 0.5f, 0.11f, 24), red, G.P(0, 0.93f, 0));
            band.transform.localRotation = G.R(-0.12f, 0, 0);
            foreach (float sx in new[] { -1f, 1f })
            {
                var tail = Toon.Add(body, Toon.Box(new Vector3(0.08f, 0.3f, 0.03f)), red, G.P(0.09f * sx, 0.86f, 0.5f));
                tail.transform.localRotation = G.R(0.9f, 0, 0.35f * sx);
                var stripe = Toon.Add(body, Toon.Box(new Vector3(0.14f, 0.035f, 0.03f)), G.C("8a3a2a"), G.P(0.3f * sx, 0.62f, -0.42f), false);
                stripe.transform.localRotation = G.R(0, 0, 0.5f * sx);
            }
        }

        public override void GrantToken()
        {
            base.GrantToken();   // 보통은 다가가서 2연속 베기
            var p = M.player.transform.position;
            if (!heavyLast && Vector3.Distance(transform.position, p) >= WAVE_MIN_D && Random.value < WAVE_CHANCE && M.HasLos(transform.position, p))
            {
                heavyLast = true;
                StartWave();   // 멀리 있으면 그 자리에서 검기
            }
        }

        /// 바깥 원에서 기다리는 동안: 가끔 원거리 토큰을 받아 그 자리에서 X자 검기
        protected override void WaitExtra(float dt, float d)
        {
            if (engaged) return;
            farCd -= dt;
            if (farCd > 0f) return;
            farCd = Random.Range(3f, 6f);
            if (Random.value < WAVE_CHANCE && d >= WAVE_MIN_D && M.HasLos(transform.position, M.player.transform.position) && M.TryRangedToken(this))
            {
                farCd = Random.Range(6f, 9f);
                StartWave();
            }
        }

        protected override void StartWind()
        {
            combo = 0;
            weapon = bladeR;
            swingDir = 1f;
            if (!heavyLast && Random.value < BACKDASH_CHANCE)
            {
                heavyLast = true;
                StartBackdash();
                return;
            }
            heavyLast = false;
            state = "wind";
            t = 0f;
            flared = false;
            kind = "red";   // 근접 공격은 항상 빨강(패링 가능)
            Sfx.Play("warn", 1f, -9f);
        }

        protected override void Strike()
        {
            if (kind != "red" || combo == 1) { base.Strike(); return; }   // 두 번째 베기(여기서 토큰을 돌려줌)
            // 첫 베기: 토큰은 그대로 쥐고 곧장 왼손 베기 준비
            int hurt0 = M.stats["hurt"], par0 = M.stats["parry"];
            bool parried = RedHit(0.95f);
            LogStrike(G.Flat(M.player.transform.position - transform.position).magnitude, hurt0, par0);
            var first = bladeR;
            var q0 = first.localRotation;
            Tw.Run(first, 0.3f, k => first.localRotation = Quaternion.Slerp(q0, Quaternion.identity, k), null, 0.1f);
            if (parried)
            {
                var away = G.Flat(transform.position - M.player.transform.position);
                knock = (away.magnitude > 0.01f ? away.normalized : -Fwd) * FIRST_PARRY_KNOCK;
            }
            combo = 1;
            weapon = bladeL;
            SetWeaponRot(Quaternion.identity);
            swingDir = -1f;
            gap = Random.Range(GAP_MIN, GAP_MAX);
            t = 0f;
            flared = false;
            SetGlow("", 0f);
        }

        /// 두 번째 베기 준비 중에 플레이어가 물러나면 따라붙음
        protected override Vector3 WindStep(Vector3 to, float d) => combo == 1 && d > 1.9f ? M.NavDir(transform.position, M.player.transform.position) * 4.5f : Vector3.zero;

        protected override void TickExtra(float dt, Vector3 to, float d)
        {
            var p = M.player;
            if (state == "backdash")
            {
                // 뒤로 고속 이동(잔상) → 끝나거나 벽에 닿으면 검기 준비
                t += dt;
                FaceTo(p.transform.position, dt, 20f);
                var away = -to / Mathf.Max(d, 0.01f);
                var before = transform.position;
                Move(away * DASH_SPEED * (1f - 0.5f * t / DASH_TIME));
                bool blocked = (transform.position - before).magnitude < DASH_SPEED * dt * 0.3f;
                ghostT -= dt;
                if (ghostT <= 0f) { ghostT = 0.05f; Fx.Afterimage(transform.position, 0.75f, new Color(1f, 0.55f, 0.3f), 0.3f); }
                if (t >= DASH_TIME || (t > 0.1f && blocked)) StartWave();
                return;
            }
            if (state == "wave")
            {
                t += dt;
                float k = Mathf.Min(t / WAVE_WIND, 1f);
                bool locked = WaveLocked;
                if (!locked)
                {
                    FaceTo(p.transform.position, dt, 12f);
                    if (d > 0.1f) waveDir = to / d;
                    waveLen = M.RayLen(transform.position + Vector3.up * 0.95f, waveDir, 24f);
                }
                // 쌍칼을 머리 위로 X자로 모았다가(기 모으기) 한 번에 내리침
                float e = 1f - Mathf.Pow(1f - k, 2f);
                bladeR.localRotation = G.R(Mathf.Lerp(0f, 2.5f, e), 0, Mathf.Lerp(0f, -0.7f, e));
                bladeL.localRotation = G.R(Mathf.Lerp(0f, 2.5f, e), 0, Mathf.Lerp(0f, 0.7f, e));
                body.localPosition = new Vector3(Mathf.Sin(t * 50f) * 0.025f * k, body.localPosition.y, 0);
                if (!flared && t >= WAVE_WIND - FLARE_LEAD) { flared = true; FlashCue(transform.position + Vector3.up * 1.5f, "yellow"); }
                float flick = flared && (t % 0.08f) < 0.04f ? 1f : 0f;
                SetGlow("yellow", k * 0.8f + flick * 0.5f);
                if (lane)
                {
                    float la = locked ? ((t % 0.1f) < 0.05f ? 1f : 0.4f) : 0.3f + 0.4f * k;
                    lane.Lane(transform.position + waveDir * 0.4f, waveDir, Mathf.Max(waveLen - 0.4f, 0.5f), SwordWave.LANE_W, k, la);
                }
                Move(Vector3.zero);
                if (t >= WAVE_WIND) ReleaseWave();
                return;
            }
            Move(Vector3.zero);
        }

        void StartBackdash()
        {
            state = "backdash";
            t = 0f;
            ghostT = 0f;
            Sfx.Play("dash", 0.8f);
            Sfx.Play("vanish", 1.2f, -6f);
        }

        void StartWave()
        {
            state = "wave";
            t = 0f;
            flared = false;
            kind = "yellow";
            combo = 0;
            var to = G.Flat(M.player.transform.position - transform.position);
            if (to.magnitude > 0.1f) waveDir = to.normalized;
            ClearLane();
            lane = Telegraph.Make(Telegraph.Kind.Lane, YELLOW);
            Sfx.Play("warn_spike", 0.9f, -4f);
            Sfx.Play("charge", 1.3f, -6f);
        }

        void ReleaseWave()
        {
            state = "recover";
            t = 0f;
            GiveBackToken();
            SetGlow("", 0f);
            body.localPosition = new Vector3(0, body.localPosition.y, 0);
            SwordWave.Fire(transform.position + waveDir * 0.6f, waveDir, Mathf.Max(waveLen - 0.6f, 1f), this);
            ClearLane();
            // 내리치기 → 잠시 뒤 칼을 거둠
            var r = bladeR; var l = bladeL;
            var r0 = r.localRotation; var l0 = l.localRotation;
            var r1 = G.R(-1.4f, 0, 0.9f); var l1 = G.R(-1.4f, 0, -0.9f);
            Tw.Run(this, 0.08f, k => { r.localRotation = Quaternion.Slerp(r0, r1, k); l.localRotation = Quaternion.Slerp(l0, l1, k); }, () =>
                Tw.Run(this, 0.3f, k => { r.localRotation = Quaternion.Slerp(r1, Quaternion.identity, k); l.localRotation = Quaternion.Slerp(l1, Quaternion.identity, k); }, null, 0.3f));
            Fx.SlashArc(transform.position + Vector3.up * 0.9f, yaw, new Color(1f, 0.85f, 0.3f), 2.2f, true, 1f);
            Fx.SlashArc(transform.position + Vector3.up * 0.9f, yaw, new Color(1f, 0.85f, 0.3f), 2.2f, true, -1f);
            Sfx.Play("slash_big", 1.15f);
            Sfx.Play("swoosh", 0.6f);
            M.AddShake(0.25f);
        }

        void ClearLane()
        {
            if (lane) lane.Vanish(0.2f);
            lane = null;
        }

        public override void Interrupt(float tt)
        {
            base.Interrupt(tt);
            combo = 0;
            ClearLane();
            if (bladeR)
            {
                bladeR.localRotation = Quaternion.identity;
                bladeL.localRotation = Quaternion.identity;
                weapon = bladeR;
            }
            swingDir = 1f;
        }

        protected override void Die()
        {
            ClearLane();
            base.Die();
        }
    }
}
