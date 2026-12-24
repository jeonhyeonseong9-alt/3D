using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 태엽 정지 중 평타 4번마다 적 둘레에 놓이는 단검 8자루(사용자 2026-12-24).
    /// 배치는 녹타 최종 단검비의 피날레처럼 적을 감싼 반구. 멈춘 동안 떠서 겨누고 있다가, 그 적이 풀리면 묶음(8자루)마다 한꺼번에 날아가 꽂힘.
    public class ClockDaggers : MonoBehaviour
    {
        public const int PER = 8, DMG = 8;   // 한 묶음의 자루 수 · 대미지 합
        const float R = 3f, GAP = 0.03f, HOLD = 0.12f, SET_GAP = 0.07f, FLIGHT = 0.13f, PULL = 0.4f;
        static readonly float[] ROWS = { 0.08f, 0.45f, 0.85f, 1.2f };   // 피날레 반구의 줄 높이(라디안)

        class Blade { public Transform tr; public Vector3 dir, from; public float born, r; public int set; public bool shown; }
        readonly List<Blade> blades = new List<Blade>();
        Enemy target;
        Material mat;
        Vector3 aim;
        float t, fireT = -1f, spin0;
        int sets, landed;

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
                    tr = d, set = sets, born = t + GAP * j, r = R + target.radius + Random.Range(-0.35f, 0.55f),
                    dir = new Vector3(Mathf.Cos(e) * Mathf.Cos(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Sin(a)),
                });
            }
            sets++;
            M.stats["clock_dagger"]++;
        }

        /// 그 적이 풀림: 날아가기 시작
        public void Fire() { if (fireT < 0f) { fireT = t + HOLD; Sfx.Play("volley", 1.15f, 0f); } }

        void Update()
        {
            if (M == null) return;
            t += Time.deltaTime;
            if (target != null && !target.dead) aim = target.AimPoint;
            foreach (var b in blades)
            {
                if (!b.tr) continue;
                float go = fireT < 0f ? float.PositiveInfinity : fireT + b.set * SET_GAP;
                if (t < b.born && t < go) continue;
                if (!b.shown) { b.shown = true; Sfx.Play("shing", 1.1f + 0.05f * (b.set % 6), -13f); }
                if (t < go)
                {
                    float pull = PULL * Mathf.Clamp01((t - go + HOLD) / HOLD);   // 날아가기 직전 살짝 뒤로
                    b.from = aim + b.dir * (b.r + pull);
                    b.from.y = Mathf.Max(b.from.y, 0.25f);
                    b.tr.position = b.from;
                    b.tr.localScale = Vector3.one * Mathf.Clamp01((t - b.born) / 0.08f) * DaggerRain.NearCam(b.from);
                    DaggerRain.Point(b.tr, aim);
                    continue;
                }
                float k = Mathf.Clamp01((t - go) / FLIGHT);
                b.tr.position = Vector3.Lerp(b.from, aim - (aim - b.from).normalized * 0.5f, k * k);
                b.tr.localScale = Vector3.one;
                DaggerRain.Point(b.tr, aim);
                if (k >= 1f) { Destroy(b.tr.gameObject); b.tr = null; }
            }
            while (fireT >= 0f && landed < sets && t >= fireT + landed * SET_GAP + FLIGHT) { landed++; Land(); }
            if (fireT >= 0f && landed >= sets && t > fireT + sets * SET_GAP + FLIGHT + 0.05f) Destroy(gameObject);
        }

        /// 한 묶음이 꽂힘
        void Land()
        {
            Fx.Burst(aim, ClockFx.BRASS, 8, 6f, 0.05f, 0.3f);
            if (target == null || target.dead) return;
            Enemy.PopTint = ClockFx.BRASS; Enemy.PopSize = 0.7f;
            try { Blood.Hit(target, DMG, G.Flat(target.transform.position - M.player.transform.position), false); }
            finally { Enemy.PopTint = null; Enemy.PopSize = 0f; }
            if (M.botOn) Debug.Log("PTC_CLOCK daggers land");
        }

        void OnDestroy() { if (mat) Destroy(mat); }
    }
}
