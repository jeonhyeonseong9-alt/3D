using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Ptc
{
    /// 메아리 계열(기획서 「계열과 각인 · 메아리」).
    /// 기본 규칙: 강화 평타가 앞으로 10m 반달 관통 검기(8~11, 폭 1m · 높이 3.6m). 회전베기가 끝날 때 반경 6m 충격파(7~9)로 적을 밀쳐냄.
    /// 각인: 울림 검기(부채꼴 3개, 한 적은 1개만) · 진동(충격파 뒤 6초 동안 그 자리에 반경 8m 지진, 0.3초마다 5)
    ///       · 끌림(차징이 다 모인 뒤(0.6초) 쥐고 있는 동안 블랙홀처럼 바로 둘레까지 끌어옴(몹몰이). 끌려오는 동안 공격 준비는 취소, 둘레에 선 적은 공격함. 보스 제외)
    ///       · 넓은 파문(충격파 · 검기 범위 +25%).
    /// 패링 · 차징 패링에 성공할 때마다도 같은 충격파(약하게 밀침, 공격 준비 중인 적은 안 밀림). 평타에 맞은 적은 궤적이 한 번 더 터져 4~6을 더 받음(히트스톱 없음).
    /// 공명 「공명파」: 패링 3번마다 3번째 패링에서 충격파 대신 반경 10m 충격파(17~21), 적이 준비하던 공격(섬광)을 끊음(보스 공격은 안 끊음).
    ///       3번째가 차징 패링이면 사방 8갈래 검기(각 13~15)를 더함. 모습(충격파 돔)과 대형 적에게 새기는 울림은 EchoResonance.cs.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class Echo
    {
        public static readonly Color COL = G.C("6ad1ff"), COL_LIGHT = G.C("c8f0ff");
        public const float WAVE_LEN = 10f, WAVE_SPEED = 24f, WAVE_W = 1f, WAVE_H = 3.6f, FAN_DEG = 22f;
        public const float SHOCK_R = 6f, SHOCK_PUSH = 9f;
        public const float QUAKE_R = 8f, QUAKE_TIME = 6f, QUAKE_TICK = 0.3f;
        public const int QUAKE_DMG = 5;
        public const float PULL_R = 8f, PULL_SPEED = 8f, PULL_KEEP_R = 16f, PULL_STOP_PAD = 0.4f, PULL_ACCEL = 1.2f;
        public const float RES_R = 10f, RES_WAVE_LEN = 8f, WIDE = 1.25f;
        public static readonly Vector2Int DMG_WAVE = new Vector2Int(8, 11), DMG_SHOCK = new Vector2Int(7, 9);
        public static readonly Vector2Int DMG_RES = new Vector2Int(17, 21), DMG_RES_WAVE = new Vector2Int(13, 15);
        public static readonly Vector2Int DMG_TWIN = new Vector2Int(4, 6);
        public const float TWIN_DELAY = 0.12f, PARRY_PUSH_K = 0.4f;
        public const int RES_EVERY = 3;

        static GameMain M => GameMain.I;
        public static bool On => M != null && M.lineage == Lineage.ECHO;
        static float Wide => M.HasEngr(Lineage.E_WIDE) ? WIDE : 1f;

        /// 강화 평타: 관통 검기(울림 검기면 부채꼴 3개, 한 적은 한 번만)
        public static void OnBigSlash(Player p)
        {
            if (!On) return;
            var hitSet = new HashSet<Enemy>();
            var from = p.transform.position;
            float yaw = p.VisYaw;
            if (M.HasEngr(Lineage.E_FAN))
                foreach (float d in new[] { -FAN_DEG, 0f, FAN_DEG }) EchoWave.Fire(from, yaw + d * Mathf.Deg2Rad, WAVE_LEN * Wide, DMG_WAVE, hitSet);
            else EchoWave.Fire(from, yaw, WAVE_LEN * Wide, DMG_WAVE, hitSet);
            Sfx.Play("swoosh", 1.35f, -3f);
        }

        /// 회전베기 끝: 충격파로 밀쳐냄. 진동이면 그 자리에 6초 지진.
        public static void OnSpinEnd(Player p)
        {
            if (!On || p.hp <= 0) return;
            var c = p.transform.position;
            int n = Blast(c, SHOCK_R * Wide, DMG_SHOCK, false);
            M.stats["echo_shock"] += n;
            Sfx.Play("smash", 1.05f, -6f);
            if (M.HasEngr(Lineage.E_QUAKE)) EchoQuake.Begin(c, QUAKE_R * Wide);
        }

        /// 평타 2타: 맞은 적에게 잠깐 뒤 궤적이 파랗게 한 번 더 터짐(4~6, 히트스톱 · 밀림 없음)
        public static void OnNormalHit(Player p, List<Enemy> hits, Vector3 dir, float reach)
        {
            float yaw = p.VisYaw, side = p.atkDir;
            Tw.Run(M, 0.01f, null, () =>
            {
                if (!On || p.hp <= 0) return;
                CartoonFx.EchoArc(p.transform.position + Vector3.up * 0.85f, yaw, reach * 1.12f, side);
                Sfx.Play("hit_enemy", 1.5f, -8f);
                foreach (var e in hits)
                {
                    if (e == null || e.dead) continue;
                    Enemy.EchoHit = true; Enemy.PopTint = COL; Enemy.PopSize = 0.55f;
                    try { e.TakeDamage(G.Roll(DMG_TWIN), dir, false); }
                    finally { Enemy.EchoHit = false; Enemy.PopTint = null; Enemy.PopSize = 0f; }
                    M.stats["echo_twin"]++;
                }
            }, TWIN_DELAY);
        }

        /// 패링 · 차징 패링마다 충격파. 공명 「공명파」: 패링 3번마다(차징 패링 포함). 3번째가 차징 패링이면 8갈래 검기.
        public static void OnParry(Player p, bool charged)
        {
            if (!On) return;
            var c = p.transform.position;
            if (M.Resonance) M.resCount++;
            if (!M.Resonance || M.resCount < RES_EVERY)
            {
                if (M.boss != null && M.boss.InBarrage) { Fx.Ring(c + Vector3.up * 0.12f, COL, SHOCK_R * 0.6f, true); return; }   // 난타: 보스가 무적이라 고리만
                int k = Blast(c, SHOCK_R * Wide, DMG_SHOCK, false, PARRY_PUSH_K);
                M.stats["echo_parry"] += k;
                Sfx.Play("smash", 1.25f, -10f);
                return;
            }
            M.resCount = 0;
            // 「PARRY!」와 겹치지 않게 조금 뒤, 머리 위 높은 곳에
            Tw.Run(M, 0.1f, null, () => ComicWord.Say(ComicWord.W.Kaboom, c + Vector3.up * 2.6f, 1f), 0f, true);
            int n = Blast(c, RES_R * Wide, DMG_RES, true);
            ResonanceFx(c, RES_R * Wide);
            Mark(c, RES_R * Wide);
            M.stats["echo_res"]++;
            if (charged)
            {
                var hitSet = new HashSet<Enemy>();
                for (int i = 0; i < 8; i++) EchoWave.Fire(c, p.VisYaw + i * Mathf.PI / 4f, RES_WAVE_LEN * Wide, DMG_RES_WAVE, hitSet);
            }
            if (M.botOn) Debug.Log($"PTC_ECHO resonance charged={charged} hits={n}");
        }

        /// 둘레 충격파: 반경 r 안 적에게 대미지 + 밀쳐냄. cut = 준비 중인 공격 끊기(보스 제외).
        static int Blast(Vector3 c, float r, Vector2Int dmg, bool cut, float pushK = 1f)
        {
            int n = 0;
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead) continue;
                var to = G.Flat(e.transform.position - c);
                if (to.magnitude > r + e.radius) continue;
                var dir = to.magnitude > 0.05f ? to.normalized : Vector3.forward;
                bool boss = e is BigFoe;
                bool wasThreat = e.Telegraphing;
                e.TakeDamage(G.Roll(dmg), dir, false);
                n++;
                if (e.dead) { if (!cut) ComicWord.Say(ComicWord.W.Slash, e.AimPoint + Vector3.up * 1f); continue; }   // 공명파는 KABOOM!이 대신함
                if (e.ArmorNow == "" && !boss) e.knock = pushK < 1f && wasThreat ? Vector3.zero : dir * SHOCK_PUSH * pushK;   // 슈퍼 · 하이퍼아머 · 보스는 안 밀림
                if (cut && wasThreat && !boss && e.ArmorNow != "hyper") { e.Interrupt(0.6f); M.stats["echo_cut"]++; }
            }
            // 바닥을 따라 퍼지는 파문(가장자리가 범위)
            var g = c + Vector3.up * 0.12f;
            if (cut) return n;   // 공명파는 충격파 돔이 대신함(ResonanceFx)
            LinFx.EchoRipple(g, r);
            Fx.Burst(c + Vector3.up * 0.5f, COL, 16, r * 1.4f, 0.06f, 0.35f, 0f);
            M.AddShake(0.25f);
            return n;
        }

        // 끌림에 붙잡힌 적: 한 번 8m 안에 들어오면, 쥐고 있는 동안은 멀어져도(16m까지) 계속 끌려옴
        static float pullFx;
        static int pullN;
        static readonly HashSet<Enemy> caught = new HashSet<Enemy>();

        /// 끌림(몹몰이): 차징이 다 모인 뒤(우클릭 0.6초) 쥐고 있는 동안 블랙홀처럼 주변 적을 플레이어 바로 둘레까지 끌어옴. 보스 제외.
        /// 한 번 8m 안에 들어온 적은 플레이어가 움직여도 16m까지 계속 따라 끌려옴(멀수록 빠르게).
        /// 쥐고 있는 동안은 포위 원을 좁혀(GameMain.huddle) 끌려온 적이 제자리로 돌아가지 않고 붙어 있음.
        /// 끌려오는 중인 적은 새 공격을 못 하고, 공격 준비 중이던 적은 그 공격이 취소되며 끌려옴(끌림은 안 끊김).
        /// 다 끌려와 둘레에 선 적은 그 자리에서 공격 순서를 받아 공격하므로 쥐고 있어도 패링할 수 있음.
        public static void UpdatePull(Player p, float dt)
        {
            M.huddle = false;
            if (!On || !M.HasEngr(Lineage.E_PULL) || !p.ChargeHeld || p.hp <= 0) { caught.Clear(); LinFx.Vortex(p.transform.position, false, dt); return; }
            M.huddle = true;
            LinFx.Vortex(p.transform.position, true, dt);   // 발밑 소용돌이
            var pp = p.transform.position;
            caught.RemoveWhere(e => e == null || e.dead);
            foreach (var e in M.enemies)
            {
                if (e == null || e.dead || e is BigFoe) continue;
                var to = G.Flat(pp - e.transform.position);
                float d = to.magnitude;
                if (!caught.Contains(e))
                {
                    if (d > PULL_R) continue;
                    caught.Add(e);
                    if (!e.alerted) e.Alert(0.1f, false);
                }
                if (d > PULL_KEEP_R) { caught.Remove(e); continue; }
                // 멈추는 곳 = 좁혀진 포위 원(안쪽 3마리 2.3m, 나머지 3m, 궁수도 가까이). 조금 여유를 둬서 둘레에 선 적은 다시 안 끌림.
                float stop = (e.Melee && e.engaged ? GameMain.HUDDLE_OUTER : GameMain.HUDDLE_LOITER) + PULL_STOP_PAD;
                if (d <= stop) continue;   // 둘레에 온 적은 자유롭게 공격(이미 공격 중이면 그대로)
                if (e.Telegraphing || e.hasToken) e.Interrupt(0.15f);   // 끌려오는 적의 공격 준비는 취소
                float sp = PULL_SPEED + d * PULL_ACCEL;   // 멀리 있을수록 빨리 빨려 옴
                e.PullStep(to / d * Mathf.Min(sp * dt, d - stop));
            }
            pullFx -= dt;
            if (caught.Count == 0 || pullFx > 0f) return;
            pullFx = 0.09f;
            // 끌려오는 적마다 돌아가며: 몸에서 플레이어 쪽으로 빨려 드는 줄기
            int at = pullN++ % caught.Count, n = 0;
            foreach (var e in caught)
            {
                if (n++ != at) continue;
                var to = G.Flat(pp - e.transform.position);
                if (to.magnitude < 2.6f) break;
                var a = e.transform.position + new Vector3(to.z, 0f, -to.x).normalized * Random.Range(-0.5f, 0.5f) + Vector3.up * Random.Range(0.1f, 0.6f);
                CartoonFx.Streak(a, a + to.normalized * Mathf.Min(to.magnitude * 0.7f, 2.6f), 0.24f, 0.3f, false);
                break;
            }
        }
    }

    /// 메아리 검기: 위에서 보면 반달(앞으로 불룩), 옆으로 1m · 높이 3.6m의 칼날이 날아가며 닿는 적을 모두 벰(관통). 벽에 닿으면 사라짐.
    public class EchoWave : MonoBehaviour
    {
        Vector3 from, dir;
        float len, t, ghostT;
        Vector2Int dmg;
        HashSet<Enemy> hitSet;
        CartoonFx.Item main, under;

        static GameMain M => GameMain.I;

        public static void Fire(Vector3 from, float yaw, float len, Vector2Int dmg, HashSet<Enemy> hitSet)
        {
            var dir = G.Fwd(yaw);
            var a = new Vector3(from.x, 0f, from.z);
            if (NavMesh.Raycast(a, a + dir * len, out var hit, NavMesh.AllAreas)) len = Mathf.Max(hit.distance, 0.8f);   // 벽까지만
            var w = new GameObject("echoWave").AddComponent<EchoWave>();
            w.from = a; w.dir = dir; w.len = len; w.dmg = dmg; w.hitSet = hitSet;
            w.Build();
        }

        // 검기 = 앞으로 불룩한 초승달 두 겹: 앞 = 흰 날 · 하늘, 뒤 · 아래 = 파랑 · 남보라. 꼬리는 결대로 갈라짐.
        const float FACE = 0.55f, HALF = Echo.WAVE_W * 1.45f;

        void Build()
        {
            var p = from + Vector3.up * 0.95f;
            under = CartoonFx.Moon(p, dir, FACE, HALF * 0.4f, 0.95f, 0.7f, 0.2f, Echo.COL, G.C("2f6bff"), G.C("4a2be0"), 0, true);
            main = CartoonFx.Moon(p, dir, FACE, HALF * 0.4f, 0.95f, 0.85f, 0.22f, Fx.C_WHITE, Echo.COL, G.C("2f6bff"), 1, true);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float prev = t * Echo.WAVE_SPEED;
            t += dt;
            float s = Mathf.Min(t * Echo.WAVE_SPEED, len);
            transform.position = from + dir * s;
            float grow = HALF * Mathf.Lerp(0.4f, 1f, Mathf.Min(t * 10f, 1f));   // 휘두르는 순간 확 커짐
            var at = transform.position + Vector3.up * 0.95f;
            CartoonFx.Carry(main, at, dir, FACE, grow);
            CartoonFx.Carry(under, at - dir * 0.55f + Vector3.down * 0.15f, dir, FACE, grow * 0.8f);
            // 지나간 자리에 가는 초승달을 띄엄띄엄 남김(속도감)
            ghostT -= dt;
            if (ghostT <= 0f && s < len)
            {
                ghostT = 0.09f;
                CartoonFx.Moon(at - dir * 1.3f, dir, FACE, grow * 0.6f, 0.95f, 0.3f, 0.2f, Echo.COL, G.C("2f6bff"), G.C("4a2be0"), -1, false);
            }
            if (Random.value < 0.5f)
                Fx.Burst(transform.position + new Vector3(dir.z, 0, -dir.x) * Random.Range(-0.4f, 0.4f) + Vector3.up * Random.Range(0.5f, 1.4f), Echo.COL, 2, 1.2f, 0.05f, 0.25f, 0f);
            // 지나온 구간(prev ~ s)에 닿은 적(폭 1m)
            var a = from + dir * Mathf.Max(prev - 0.4f, 0f);
            var b = from + dir * (s + 0.6f);
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead || hitSet.Contains(e)) continue;
                var ep = G.Flat(e.transform.position);
                if (DistToSeg(ep, a, b) > Echo.WAVE_W * 0.5f + e.radius) continue;
                hitSet.Add(e);
                e.TakeDamage(G.Roll(dmg), dir, false);
                M.stats["echo_wave"]++;
                if (e.dead) ComicWord.Say(ComicWord.W.Slash, e.AimPoint + Vector3.up * 1f);
            }
            if (s >= len)
            {
                Fx.Burst(transform.position + Vector3.up * 1f, Echo.COL, 8, 2.5f, 0.06f, 0.3f, 0f);
                CartoonFx.Drop(main); CartoonFx.Drop(under);
                Destroy(gameObject);
            }
        }

        static float DistToSeg(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            float l = ab.sqrMagnitude;
            float u = l > 0.0001f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / l) : 0f;
            return Vector3.Distance(p, a + ab * u);
        }
    }

    /// 진동: 충격파 자리에 6초 동안 반경 8m 지진(0.3초마다 5). 새 충격파가 나오면 이전 지진은 끝나고 새 자리로.
    /// 잦은 약한 피해라 숫자 · 소리 · 밀림 없이(Enemy.Quiet) 적이 살짝 번쩍이기만 함.
    public class EchoQuake : MonoBehaviour
    {
        [System.NonSerialized] static EchoQuake cur;
        float r, t, tick;
        int floor0;
        Material rim;
        Transform rimT;
        int beatN;

        static GameMain M => GameMain.I;

        public static void Begin(Vector3 c, float r)
        {
            if (cur) Destroy(cur.gameObject);
            var q = new GameObject("echoQuake").AddComponent<EchoQuake>();
            q.transform.position = new Vector3(c.x, 0.04f, c.z);
            q.r = r;
            q.floor0 = M.floor;
            q.Build();
            cur = q;
        }

        void Build()
        {
            // 범위 테두리: 땅이 뜯긴 것처럼 삐죽삐죽한 고리(바깥 끝 = 범위)
            rim = Fx.InkMat(G.A(Echo.COL, 1f));
            rim.SetFloat("_Dis", 1f);
            rimT = Toon.AddMat(transform, LinFx.JagRing(r, 0.7f), rim, Vector3.zero, false).transform;
            CartoonFx.Crack(transform.position, r * 0.5f, 0.7f);   // 시작: 가운데에서 크게 갈라짐
        }

        void Update()
        {
            if (M == null || M.floor != floor0 || M.state == "dead") { Destroy(gameObject); return; }   // 층이 바뀌거나 쓰러지면 끝
            if (M.state != "play" && M.state != "cleared") return;
            float dt = Time.deltaTime;
            t += dt;
            float left = Echo.QUAKE_TIME - t;
            float a = Mathf.Clamp01(t / 0.3f) * Mathf.Clamp01(left / 0.8f);   // 켜지고 꺼질 때 부드럽게
            float beat = 1f - Mathf.Clamp01(tick / Echo.QUAKE_TICK);           // 0.3초마다 한 번씩 울컥
            rim.SetColor("_BaseColor", G.A(Echo.COL, a));
            rimT.localPosition = new Vector3(Mathf.Sin(t * 71f), 0f, Mathf.Cos(t * 63f)) * 0.05f * (1f - beat);   // 박자마다 부르르
            rimT.localScale = Vector3.one * (1f + 0.02f * (1f - beat));
            tick += dt;
            if (tick >= Echo.QUAKE_TICK) { tick -= Echo.QUAKE_TICK; Hit(); }
            if (left <= 0f) Destroy(gameObject);
        }

        void Hit()
        {
            var c = transform.position;
            Enemy.Quiet = true;
            try
            {
                foreach (var e in M.enemies.ToArray())
                {
                    if (e == null || e.dead) continue;
                    if (G.Flat(e.transform.position - c).magnitude > r + e.radius) continue;
                    e.TakeDamage(Echo.QUAKE_DMG, Vector3.forward, false);
                    M.stats["echo_quake"]++;
                }
            }
            finally { Enemy.Quiet = false; }
            // 박자마다: 바닥이 갈라지고 돌덩이가 솟았다 꺼짐. 두 박자마다 땅울림이 가운데에서 테두리까지 번짐.
            if (beatN++ % 2 == 0) CartoonFx.GroundWave(c, r);
            for (int i = 0; i < 6; i++)
            {
                var o = Random.insideUnitCircle * r * 0.88f;
                var at = c + new Vector3(o.x, 0f, o.y);
                if (i == 0) CartoonFx.Crack(at, Random.Range(1.3f, 1.8f), 0.6f);
                LinFx.QuakeRock(at + new Vector3(Random.Range(-0.4f, 0.4f), 0f, Random.Range(-0.4f, 0.4f)));
            }
        }

        void OnDestroy()
        {
            if (cur == this) cur = null;
            if (rimT) Destroy(rimT.GetComponent<MeshFilter>().sharedMesh);
            if (rim) Destroy(rim);
        }
    }
}
