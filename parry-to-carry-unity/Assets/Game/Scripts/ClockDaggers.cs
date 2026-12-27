using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 태엽 정지 중 평타 2번마다 적 둘레에 놓이는 단검 8자루, 한 자루 2~3(사용자 2026-12-25).
    /// 배치는 녹타 최종 단검비의 피날레처럼 적을 감싼 반구. 멈춘 동안 떠서 겨누고 있다가, 정지가 끝나는 순간 모두 한꺼번에 꽂힘.
    public class ClockDaggers : MonoBehaviour
    {
        public const int PER = 8;   // 한 묶음의 자루 수
        public static readonly Vector2Int DMG = new Vector2Int(2, 3);   // 한 자루
        const float R = 3f, GAP = 0.03f, FLIGHT = 0.07f;
        static readonly float[] ROWS = { 0.08f, 0.45f, 0.85f, 1.2f };   // 피날레 반구의 줄 높이(라디안)

        class Blade { public Transform tr; public Vector3 dir, from, at; public float born, r; public int set; public bool shown; }
        readonly List<Blade> blades = new List<Blade>();
        Enemy target;
        Material mat;
        Vector3 aim;
        float t, fireT = -1f, spin0;
        int sets;

        static GameMain M => GameMain.I;

        public static ClockDaggers For(Enemy e)
        {
            var c = new GameObject("clockDaggers").AddComponent<ClockDaggers>();
            c.target = e; c.aim = e.AimPoint;
            c.spin0 = Random.value * Mathf.PI * 2f;
            c.mat = Toon.Mat(ClockFx.PALE, true, 0f, 0.015f);
            c.mat.SetColor("_EmissionColor", ClockFx.BRASS * 0.7f);
            return c;
        }

        /// 한 묶음 더: 빈 방향을 메우며 둘레에 고르게
        public void AddSet()
        {
            for (int j = 0; j < PER; j++)
            {
                float a = spin0 + Mathf.PI * 2f * (j + Random.Range(-0.12f, 0.12f)) / PER + sets * 2.39996f;
                float e = ROWS[(j + sets) % ROWS.Length] + Random.Range(-0.08f, 0.08f);
                var d = DaggerRain.MakeDagger(transform, ClockFx.PALE, mat);
                d.localScale = Vector3.zero;
                blades.Add(new Blade
                {
                    tr = d, set = sets, at = aim, born = t + GAP * j, r = R + target.radius + Random.Range(-0.35f, 0.55f),
                    dir = new Vector3(Mathf.Cos(e) * Mathf.Cos(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Sin(a)),
                });
            }
            sets++;
            M.stats["clock_dagger"]++;
        }

        /// 그 적이 풀림: 날아가기 시작
        public void Fire() { if (fireT < 0f) { fireT = t; Sfx.Play("volley", 1.15f, 0f); } }

        void Update()
        {
            if (M == null) return;
            t += Time.deltaTime;
            if (target != null && !target.dead) aim = target.AimPoint;
            foreach (var b in blades)
            {
                if (!b.tr) continue;
                var aim = target is RamesBoss ? b.at : this.aim;   // 라메스는 맞는 자리가 플레이어를 따라다녀서, 단검은 벤 곳에 그대로 남음
                float go = fireT < 0f ? float.PositiveInfinity : fireT;
                if (t < b.born && t < go) continue;
                if (!b.shown) { b.shown = true; Sfx.Play("shing", 1.1f + 0.05f * (b.set % 6), -13f); }
                if (t < go)
                {
                    b.from = aim + b.dir * b.r;
                    b.from.y = Mathf.Max(b.from.y, 0.25f);
                    b.tr.position = b.from;
                    b.tr.localScale = Vector3.one * Mathf.Clamp01((t - b.born) / 0.08f) * DaggerRain.NearCam(b.from);
                    DaggerRain.Point(b.tr, aim);
                    continue;
                }
                float k = Mathf.Clamp01((t - go) / FLIGHT);
                if (b.from == Vector3.zero) b.from = aim + b.dir * b.r;   // 놓이자마자 풀림
                b.tr.position = Vector3.Lerp(b.from, aim - (aim - b.from).normalized * 0.5f, k * k);
                b.tr.localScale = Vector3.one;
                DaggerRain.Point(b.tr, aim);
                if (k >= 1f) { Destroy(b.tr.gameObject); b.tr = null; }
            }
            if (fireT >= 0f && t >= fireT + FLIGHT) { Land(); Destroy(gameObject); }
        }

        /// 자루 수만큼 한 자루 대미지를 더함
        public static int Roll(int n) { int d = 0; for (int i = 0; i < n; i++) d += Random.Range(DMG.x, DMG.y + 1); return d; }

        /// 모두 꽂힘: 숫자 하나로
        void Land()
        {
            Fx.Burst(aim, ClockFx.BRASS, Mathf.Min(8 + 3 * sets, 30), 7f, 0.05f, 0.35f);
            if (target == null || target.dead) return;
            int dmg = Roll(PER * sets);
            M.stats["clock_knife_dmg"] += dmg;
            Enemy.PopTint = ClockFx.BRASS; Enemy.PopSize = 1.2f;
            try { Blood.Hit(target, dmg, G.Flat(target.transform.position - M.player.transform.position), sets >= 3); }
            finally { Enemy.PopTint = null; Enemy.PopSize = 0f; }
            if (M.botOn) Debug.Log($"PTC_CLOCK daggers land n={PER * sets} dmg={dmg}");
        }

        void OnDestroy() { if (mat) Destroy(mat); }
    }
}
