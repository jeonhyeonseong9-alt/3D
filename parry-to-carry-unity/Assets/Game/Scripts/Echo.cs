using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Ptc
{
    /// 메아리 계열(기획서 「계열과 각인 · 메아리」).
    /// 기본 규칙: 강화 평타가 앞으로 5m 세로 관통 검기(8~11). 회전베기가 끝날 때 반경 6m 충격파(7~9)로 적을 밀쳐냄.
    /// 각인: 울림 검기(부채꼴 3개, 한 적은 1개만) · 진동(충격파 12~15 + 0.5초 휘청) · 끌림(차징을 쥐는 동안 8m 안 적을 끌어옴, 보스 제외)
    ///       · 넓은 파문(충격파 · 검기 범위 +25%).
    /// 공명 「공명파」: 패링 3번마다 3번째 패링에서 반경 10m 충격파(13~17), 적이 준비하던 공격(섬광)을 끊음(보스 공격은 안 끊음).
    ///       3번째가 차징 패링이면 사방 8갈래 검기(각 9~11)를 더함.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class Echo
    {
        public static readonly Color COL = G.C("6ad1ff"), COL_LIGHT = G.C("c8f0ff");
        public const float WAVE_LEN = 5f, WAVE_SPEED = 22f, WAVE_W = 0.9f, FAN_DEG = 22f;
        public const float SHOCK_R = 6f, SHOCK_PUSH = 9f, QUAKE_STAGGER = 0.5f;
        public const float PULL_R = 8f, PULL_SPEED = 4.5f;
        public const float RES_R = 10f, RES_WAVE_LEN = 6f, WIDE = 1.25f;
        public static readonly Vector2Int DMG_WAVE = new Vector2Int(8, 11), DMG_SHOCK = new Vector2Int(7, 9), DMG_QUAKE = new Vector2Int(12, 15);
        public static readonly Vector2Int DMG_RES = new Vector2Int(13, 17), DMG_RES_WAVE = new Vector2Int(9, 11);
        public const int RES_EVERY = 3;

        static GameMain M => GameMain.I;
        public static bool On => M != null && M.lineage == Lineage.ECHO;
        static float Wide => M.HasEngr(Lineage.E_WIDE) ? WIDE : 1f;

        /// 강화 평타: 관통 검기(울림 검기면 부채꼴 3개, 한 적은 한 번만)
        public static void OnBigSlash(Player p)
        {
            if (!On) return;
            var hitSet = new HashSet<Enemy>();
            var from = p.transform.position + Vector3.up * 0.9f;
            float yaw = p.VisYaw;
            if (M.HasEngr(Lineage.E_FAN))
                foreach (float d in new[] { -FAN_DEG, 0f, FAN_DEG }) EchoWave.Fire(from, yaw + d * Mathf.Deg2Rad, WAVE_LEN * Wide, DMG_WAVE, hitSet);
            else EchoWave.Fire(from, yaw, WAVE_LEN * Wide, DMG_WAVE, hitSet);
            Sfx.Play("swoosh", 1.35f, -3f);
        }

        /// 회전베기 끝: 충격파로 밀쳐냄(진동이면 더 세고 0.5초 휘청)
        public static void OnSpinEnd(Player p)
        {
            if (!On || p.hp <= 0) return;
            bool quake = M.HasEngr(Lineage.E_QUAKE);
            float r = SHOCK_R * Wide;
            int n = Blast(p.transform.position, r, quake ? DMG_QUAKE : DMG_SHOCK, quake ? QUAKE_STAGGER : 0f, false);
            M.stats["echo_shock"] += n;
            Sfx.Play("smash", quake ? 0.85f : 1.05f, quake ? -2f : -6f);
        }

        /// 공명 「공명파」: 패링 3번마다(차징 패링 포함). 3번째가 차징 패링이면 8갈래 검기.
        public static void OnParry(Player p, bool charged)
        {
            if (!On || !M.Resonance) return;
            M.resCount++;
            if (M.resCount < RES_EVERY) return;
            M.resCount = 0;
            var c = p.transform.position;
            int n = Blast(c, RES_R * Wide, DMG_RES, 0f, true);
            M.stats["echo_res"]++;
            if (charged)
            {
                var hitSet = new HashSet<Enemy>();
                for (int i = 0; i < 8; i++) EchoWave.Fire(c + Vector3.up * 0.9f, p.VisYaw + i * Mathf.PI / 4f, RES_WAVE_LEN * Wide, DMG_RES_WAVE, hitSet);
            }
            Sfx.Play("bell", 0.9f, -4f);
            M.AddShake(0.45f);
            if (M.botOn) Debug.Log($"PTC_ECHO resonance charged={charged} hits={n}");
        }

        /// 둘레 충격파: 반경 r 안 적에게 대미지 + 밀쳐냄. stagger > 0이면 휘청. cut = 준비 중인 공격 끊기(보스 제외).
        static int Blast(Vector3 c, float r, Vector2Int dmg, float stagger, bool cut)
        {
            int n = 0;
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead) continue;
                var to = G.Flat(e.transform.position - c);
                if (to.magnitude > r + e.radius) continue;
                var dir = to.magnitude > 0.05f ? to.normalized : Vector3.forward;
                bool boss = e is Boss;
                bool wasThreat = e.Telegraphing;
                e.TakeDamage(G.Roll(dmg), dir, false);
                n++;
                if (e.dead) continue;
                if (e.ArmorNow == "" && !boss) e.knock = dir * SHOCK_PUSH;   // 슈퍼 · 하이퍼아머 · 보스는 안 밀림
                if (stagger > 0f && e.ArmorNow == "") e.Interrupt(stagger);
                if (cut && wasThreat && !boss && e.ArmorNow != "hyper") { e.Interrupt(0.6f); M.stats["echo_cut"]++; }
            }
            // 바닥을 따라 퍼지는 파문(가장자리가 범위)
            var g = c + Vector3.up * 0.12f;
            Fx.Ring(g, COL, r, true);
            Fx.Ring(g, COL_LIGHT, r * 0.6f, true);
            Fx.Burst(c + Vector3.up * 0.5f, COL, 16, r * 1.4f, 0.06f, 0.35f, 0f);
            M.AddShake(0.25f);
            return n;
        }

        /// 끌림: 차징 패링을 쥐고 있는 동안 8m 안 적을 끌어옴. 보스 제외. 근접 자리 3개가 차 있으면(안쪽에 못 드는 적) 바깥 원에서 멈춤.
        public static void UpdatePull(Player p, float dt)
        {
            if (!On || !M.HasEngr(Lineage.E_PULL) || !p.Charging) return;
            var pp = p.transform.position;
            float r = PULL_R;
            bool any = false;
            foreach (var e in M.enemies)
            {
                if (e == null || e.dead || e is Boss || !e.alerted) continue;
                var to = G.Flat(pp - e.transform.position);
                float d = to.magnitude;
                if (d > r || d < 0.05f) continue;
                float stop = e.Melee && !e.engaged ? GameMain.LOITER_R : GameMain.OUTER_R;
                if (d <= stop) continue;
                e.PullStep(to / d * Mathf.Min(PULL_SPEED * dt, d - stop));
                any = true;
            }
            if (any && Random.value < dt * 10f) Fx.Converge(pp + Vector3.up * 0.9f, COL, 2.5f);
        }
    }

    /// 메아리 검기: 세로로 선 초승달 칼날이 앞으로 날아가며 닿는 적을 모두 벰(관통). 벽에 닿으면 사라짐.
    public class EchoWave : MonoBehaviour
    {
        Vector3 from, dir;
        float len, t;
        Vector2Int dmg;
        HashSet<Enemy> hitSet;
        Transform blade;
        Material mat;
        [System.NonSerialized] static Mesh bladeMesh;

        static GameMain M => GameMain.I;

        public static void Fire(Vector3 from, float yaw, float len, Vector2Int dmg, HashSet<Enemy> hitSet)
        {
            var dir = G.Fwd(yaw);
            // 벽까지만
            var a = new Vector3(from.x, 0f, from.z);
            if (NavMesh.Raycast(a, a + dir * len, out var hit, NavMesh.AllAreas)) len = Mathf.Max(hit.distance, 0.6f);
            var w = new GameObject("echoWave").AddComponent<EchoWave>();
            w.from = from; w.dir = dir; w.len = len; w.dmg = dmg; w.hitSet = hitSet;
            w.Build(yaw);
        }

        void Build(float yaw)
        {
            if (!bladeMesh) bladeMesh = Toon.Box(new Vector3(0.12f, 1.5f, 0.55f));
            blade = new GameObject("blade").transform;
            blade.SetParent(transform, false);
            mat = Toon.Unshaded(new Color(Echo.COL_LIGHT.r, Echo.COL_LIGHT.g, Echo.COL_LIGHT.b, 0.85f), Toon.Blend.Add);
            Toon.AddMat(blade, bladeMesh, mat, Vector3.zero, false);
            transform.position = from;
            transform.rotation = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
            blade.localScale = new Vector3(1f, 0.3f, 1f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float prev = t * Echo.WAVE_SPEED;
            t += dt;
            float s = Mathf.Min(t * Echo.WAVE_SPEED, len);
            transform.position = from + dir * s;
            float k = s / Mathf.Max(len, 0.01f);
            blade.localScale = new Vector3(1f, Mathf.Lerp(0.3f, 1f, Mathf.Min(t * 12f, 1f)) * (1f - 0.35f * k), 1f);
            mat.SetColor("_BaseColor", new Color(Echo.COL_LIGHT.r, Echo.COL_LIGHT.g, Echo.COL_LIGHT.b, 0.85f * (1f - 0.6f * k)));
            if (Random.value < 0.5f) Fx.Burst(transform.position, Echo.COL, 2, 1.2f, 0.05f, 0.25f, 0f);
            // 지나온 구간(prev ~ s)에 닿은 적
            var a = new Vector3(from.x, 0f, from.z) + dir * Mathf.Max(prev - 0.3f, 0f);
            var b = new Vector3(from.x, 0f, from.z) + dir * s;
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead || hitSet.Contains(e)) continue;
                var ep = G.Flat(e.transform.position);
                if (DistToSeg(ep, a, b) > Echo.WAVE_W * 0.5f + e.radius) continue;
                hitSet.Add(e);
                e.TakeDamage(G.Roll(dmg), dir, false);
                M.stats["echo_wave"]++;
            }
            if (s >= len)
            {
                Fx.Burst(transform.position, Echo.COL, 6, 2f, 0.05f, 0.3f, 0f);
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

        void OnDestroy() { if (mat) Destroy(mat); }
    }
}
