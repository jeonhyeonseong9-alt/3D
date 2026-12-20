using UnityEngine;
using UnityEngine.AI;

namespace Ptc
{
    /// 해골 궁수(원거리, Godot 판 archer.gd의 규칙). 거리를 두고 옆걸음치다가, 공격 토큰을 받았을 때만 화살을 쏨.
    /// - 빨간 화살: 패링하면 쏜 궁수에게 되돌아감.  - 노란 마법 화살: 패링 불가, 회피.
    /// 겨누는 동안 화살이 날아갈 선을 레이저로 보여 주고, 쏘기 0.15초 전에 조준을 고정(레이저가 깜빡임) → 화살은 그 선 그대로 날아감.
    public class Archer : Enemy
    {
        const float WIND = 0.85f, WIND_YELLOW = 1.5f, RED_SPEED_K = 0.88f, YELLOW_SPEED_K = 1.08f, LOCK = 0.15f;

        float shootCd = 1.5f, strafe = 1f, yellowChance = 0.06f, arrowSpeed = 12f, flipCd;
        bool flared;
        Transform bow, nock;
        Telegraph laser;
        Vector3 aimDir = Vector3.forward;

        public override Vector3 AimPoint => transform.position + Vector3.up;
        public float Wind => kind == "yellow" ? WIND_YELLOW : WIND;
        public override bool Telegraphing => state == "aim";
        /// 화살이 손을 떠나기까지 남은 시간(날아오는 시간은 Arrow 쪽에서)
        public override float HitIn => state == "aim" ? Wind - t : float.PositiveInfinity;

        public override bool WantsToken
        {
            get
            {
                if (!alerted || reactT > 0f || dead || stun > 0f || state != "move" || shootCd > 0f) return false;
                var pp = M.player.transform.position;
                return Vector3.Distance(transform.position, pp) < 17f && M.HasLos(transform.position, pp);
            }
        }

        public override void Build(int depth)
        {
            Melee = false;
            state = "move";
            maxHp = 22 + depth * 3; hp = maxHp;   // 평타(10) 3대부터, 층마다 +6
            arrowSpeed = Mathf.Min(11f + depth * 0.4f, 15f);
            shootCd = Random.Range(0.8f, 2f);
            SetupBase(1.95f, 0.4f);
            var bone = G.C("f4efe6");
            var cloak = G.C("5a4a8a");
            Toon.Add(body, Toon.Cyl(0.22f, 0.4f, 0.75f, 18), cloak, G.P(0, 0.45f, 0));
            var ribs = Toon.Add(body, Toon.Sphere(0.2f, 14), bone, G.P(0, 0.72f, -0.17f), false);
            ribs.transform.localScale = new Vector3(1f, 0.8f, 0.4f);
            for (int i = 0; i < 3; i++)
                Toon.Add(body, Toon.Box(new Vector3(0.26f, 0.025f, 0.03f)), G.C("8a7fa0"), G.P(0, 0.64f + i * 0.07f, -0.25f), false);
            // 해골 머리 + 후드
            var head = Toon.Node(body, "head", G.P(0, 1.2f, 0)).transform;
            Toon.Add(head, Toon.Sphere(0.33f, 22), bone, Vector3.zero);
            var hood = Toon.Add(head, Toon.Sphere(0.36f, 22), cloak, G.P(0, 0.08f, 0.17f));
            hood.transform.localScale = new Vector3(1.05f, 0.95f, 0.85f);
            foreach (float sx in new[] { -1f, 1f })
            {
                var sock = Toon.Add(head, Toon.Sphere(0.085f, 12), G.C("2b2236"), G.P(0.12f * sx, -0.01f, -0.29f), false);
                sock.transform.localScale = new Vector3(1f, 1.15f, 0.5f);
                Toon.Add(head, Toon.Sphere(0.025f, 8), G.C("ff9ad1"), G.P(0.12f * sx, -0.01f, -0.33f), true, 2f);
            }
            var nose = Toon.Add(head, Toon.Cyl(0f, 0.035f, 0.06f, 3), G.C("2b2236"), G.P(0, -0.1f, -0.32f), false);
            nose.transform.localRotation = G.R(Mathf.PI, 0, 0);
            for (int i = 0; i < 4; i++)
                Toon.Add(head, Toon.Box(new Vector3(0.04f, 0.05f, 0.02f)), Color.white, G.P(-0.075f + i * 0.05f, -0.2f, -0.275f), false);
            // 활(공격 예고 때 빛나는 재질)
            bow = Toon.Node(body, "bow", G.P(-0.38f, 0.85f, -0.25f)).transform;
            var bm = Toon.Mat(G.C("a8693f"), true, 0f, 0.02f);
            glowMats.Add(bm);
            var seg = Toon.Cyl(0.03f, 0.03f, 0.2f, 6);
            for (int i = 0; i < 7; i++)
            {
                float a = Mathf.Lerp(-1.05f, 1.05f, i / 6f);
                var s = Toon.AddMat(bow, seg, bm, G.P(0, Mathf.Sin(a) * 0.48f, -Mathf.Cos(a) * 0.48f + 0.48f - 0.1f));
                s.transform.localRotation = G.R(a, 0, 0);
            }
            var str = Toon.Add(bow, Toon.Cyl(0.006f, 0.006f, 0.82f, 4), Color.white, G.P(0, 0, 0.1f), false);
            str.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            nock = Toon.Add(bow, Toon.Cyl(0.015f, 0.015f, 0.6f, 6), G.C("d8c8a8"), G.P(0, 0, -0.1f), false).transform;
            nock.localRotation = G.R(Mathf.PI / 2, 0, 0);
            nock.gameObject.SetActive(false);
            CollectMats(body);
            strafe = Random.value < 0.5f ? 1f : -1f;
        }

        public override void Interrupt(float tt)
        {
            base.Interrupt(tt);
            state = "move";
            shootCd = Mathf.Max(shootCd, 1f);
            nock.gameObject.SetActive(false);
            ClearLaser();
        }

        public override void GrantToken()
        {
            base.GrantToken();
            state = "aim";
            t = 0f;
            flared = false;
            kind = kind != "yellow" && Random.value < yellowChance ? "yellow" : "red";
            if (M.forceKind != "") kind = M.forceKind;
            nock.gameObject.SetActive(true);
            Sfx.Play(kind == "red" ? "warn" : "warn_spike", 1.15f, -10f);
            ClearLaser();
            laser = Telegraph.Make(Telegraph.Kind.Laser, kind == "red" ? RED : YELLOW);
            aimDir = PredictDir();
        }

        protected override void Tick(float dt)
        {
            var p = M.player;
            var to = G.Flat(p.transform.position - transform.position);
            float d = to.magnitude;
            FaceTo(p.transform.position, dt, 8f);
            switch (state)
            {
                case "move":
                {
                    shootCd -= dt;
                    var dir = to.normalized;
                    var side = new Vector3(-dir.z, 0, dir.x);
                    var v = side * strafe * 1.4f;
                    if (!M.HasLos(transform.position, p.transform.position))
                        v = M.NavDir(transform.position, p.transform.position) * 2.6f;   // 벽 너머면 보이는 곳까지 돌아옴
                    else if (d < (M.huddle ? 1.6f : 6f)) v += BackoffDir(-dir) * 2.6f;   // 끌림(몹몰이) 중엔 가까이 있어도 안 물러남                   // 너무 가까우면 물러남(뒤가 막혔으면 옆으로)
                    else if (d > 10f) v += M.NavDir(transform.position, p.transform.position) * 2.4f;
                    // 가려는 쪽이 막혔으면 옆걸음 방향을 바꿈(0.6초에 한 번까지 — 구석에서 떨지 않게)
                    flipCd -= dt;
                    if (flipCd <= 0f && v.magnitude > 0.1f && Blocked(v.normalized, 1f + radius))
                    {
                        flipCd = 0.6f;
                        strafe = -strafe;
                        v = side * strafe * 1.4f;
                    }
                    v += M.D.WallPush(transform.position, radius + 0.8f) * 1.8f;
                    Move(v);
                    break;
                }
                case "aim":
                {
                    t += dt;
                    float W = Wind;
                    float k = Mathf.Min(t / W, 1f);
                    if (kind == "yellow" && (t % 0.1f) < dt) Fx.Converge(Muzzle, YELLOW, 1.4f - k * 0.6f);
                    if (!flared && t >= W - FLARE_LEAD) { flared = true; FlashCue(bow.position, kind); }
                    float flick = flared && (t % 0.08f) < 0.04f ? 1f : 0f;
                    SetGlow(kind, k * 0.8f + flick * 0.4f);
                    nock.localPosition = G.P(0, 0, Mathf.Lerp(-0.1f, 0.12f, k));
                    // 레이저: 고정 전에는 플레이어를 따라가고, 고정 후에는 깜빡임
                    if (t < W - LOCK) aimDir = PredictDir();
                    float la = t >= W - LOCK ? ((t % 0.06f) < 0.03f ? 1f : 0.55f) : 0.35f + 0.45f * k;
                    if (laser) laser.Laser(Muzzle, aimDir, 30f, la);
                    Move(Vector3.zero);
                    if (t >= W) FireArrow();
                    break;
                }
                case "recover":
                    t += dt;
                    Move(Vector3.zero);
                    if (t > 0.45f) state = "move";
                    break;
            }
        }

        bool Blocked(Vector3 dir, float dist)
        {
            var from = transform.position;
            return NavMesh.Raycast(from, from + dir * dist, out _, Level.ENEMY_AREAS);
        }

        /// 물러날 방향: 뒤가 막혔으면 트인 옆쪽으로
        Vector3 BackoffDir(Vector3 back)
        {
            if (!Blocked(back, 1.6f)) return back;
            var s1 = new Vector3(-back.z, 0, back.x);
            if (!Blocked(s1, 1.6f)) return s1;
            if (!Blocked(-s1, 1.6f)) return -s1;
            return Vector3.zero;
        }

        void FireArrow()
        {
            state = "recover";
            GiveBackToken();   // 한 발 쏘면 토큰을 돌려줌
            t = 0f;
            SetGlow("", 0f);
            nock.gameObject.SetActive(false);
            shootCd = Random.Range(1.8f, 3f);
            Arrow.Fire(Muzzle, aimDir, arrowSpeed * (kind == "yellow" ? YELLOW_SPEED_K : RED_SPEED_K), kind == "yellow", this);
            ClearLaser();
            Sfx.Play("arrow", Random.Range(0.9f, 1.1f));
        }

        Vector3 Muzzle => bow.position + Vector3.up * 0.05f;

        /// 겨누는 방향: 플레이어의 지금 위치(움직임을 앞질러 예측하지 않음 — 레이저가 보여 주는 선 그대로 날아감)
        Vector3 PredictDir() => (M.player.Chest - Muzzle).normalized;

        void ClearLaser()
        {
            if (laser) laser.Vanish(0.12f);
            laser = null;
        }

        protected override void Die()
        {
            ClearLaser();
            base.Die();
        }
    }
}
