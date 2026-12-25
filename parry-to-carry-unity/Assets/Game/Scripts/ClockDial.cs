using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 태엽 「초침 단검」(사용자 2026-12-25): 패링하면 등 뒤 시계판에 단검이 1자루, 차징 패링은 3자루 꽂힘(최대 12 = 시계의 열두 자리).
    /// 강화 평타나 회전베기가 맞으면 모두 가장 가까운 적에게 날아가 꽂힘(한 자루 7~9, 메아리의 패링 충격파와 같은 세기). 멈춘 동안 던지면 정지가 풀릴 때 한꺼번에 들어감.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class ClockDial
    {
        public const int MAX = 12;
        public static readonly Vector2Int DMG = new Vector2Int(7, 9);
        const float R = 0.5f, SIZE = 0.42f, FLIGHT = 0.16f, GAP = 0.025f, RANGE = 9f;

        static Transform root;              // 플레이어 몸에 붙은 시계판(몸이 돌면 같이 돎)
        static Material ringMat, bladeMat;
        static readonly List<Transform> knives = new List<Transform>();
        static GameMain M => GameMain.I;
        public static int Count => knives.Count;

        static void Build(Player p)
        {
            ringMat = Toon.Mat(ClockFx.BRASS, true, 0.3f, 0.01f);
            bladeMat = Toon.Mat(ClockFx.PALE, true, 0f, 0.012f);
            bladeMat.SetColor("_EmissionColor", ClockFx.BRASS * 0.6f);
            root = Toon.Node(p.vis, "clockDial", new Vector3(0f, 0.85f, -0.42f)).transform;
            var ring = Toon.AddMat(root, Toon.Torus(R - 0.035f, R - 0.01f, 36, 6), ringMat, Vector3.zero, false).transform;
            ring.localRotation = Quaternion.Euler(90f, 0f, 0f);   // 등에 세워진 고리
        }

        public static void Add(Player p, int n)
        {
            if (!root) { knives.Clear(); Build(p); }
            root.gameObject.SetActive(true);
            for (int i = 0; i < n && knives.Count < MAX; i++)
            {
                var d = DaggerRain.MakeDagger(root, ClockFx.PALE, bladeMat);
                float a = knives.Count * Mathf.PI * 2f / MAX;   // 12시부터 시계 방향(뒤에서 볼 때)
                var o = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                d.localPosition = o * (R + 0.1f);
                d.localRotation = Quaternion.LookRotation(o, Vector3.back);   // 칼끝이 바깥으로
                d.localScale = Vector3.zero;
                float wait = 0.05f * i;
                Tw.Run(d, 0.16f, k => d.localScale = Vector3.one * (SIZE * G.EaseOutBack(k)), null, wait);
                knives.Add(d);
                M.stats["clock_dial"]++;
            }
            Sfx.Play("shing", 1.2f + 0.04f * knives.Count, -11f);
        }

        /// 강화 평타 · 회전베기가 맞음: 모두 날아감
        public static void Throw(Player p)
        {
            if (!Clock.On || knives.Count == 0 || !root) return;
            Enemy best = null; float bd = RANGE;
            foreach (var e in M.enemies)
            {
                if (e == null || e.dead) continue;
                float d = G.Flat(e.transform.position - p.transform.position).magnitude;
                if (d < bd) { bd = d; best = e; }
            }
            if (!best) return;
            int n = knives.Count;
            var aim = best.AimPoint;
            var mat = bladeMat;
            for (int i = 0; i < n; i++)
            {
                var t = knives[i];
                if (!t) continue;
                t.SetParent(Fx.I.transform, true);
                var from = t.position; var rot0 = t.rotation; float s0 = SIZE;
                Tw.Run(t, FLIGHT, k =>
                {
                    if (best && !best.dead) aim = best.AimPoint;
                    float u = k * k;
                    t.position = Vector3.Lerp(from, aim, u);
                    t.localScale = Vector3.one * Mathf.Lerp(s0, 0.8f, Mathf.Min(k * 3f, 1f));
                    var to = aim - from;
                    if (to.sqrMagnitude > 0.01f) t.rotation = Quaternion.Slerp(rot0, Quaternion.LookRotation(to), Mathf.Min(k * 4f, 1f));
                }, () => Object.Destroy(t.gameObject), GAP * i);
            }
            knives.Clear();
            root.gameObject.SetActive(false);
            Sfx.Play("volley", 1.3f, -3f);
            Tw.Run(M, 0.01f, null, () =>
            {
                Fx.Burst(aim, ClockFx.BRASS, 8, 6f, 0.05f, 0.3f);
                if (!best || best.dead) return;
                int dmg = 0;
                for (int i = 0; i < n; i++) dmg += G.Roll(DMG);
                M.stats["clock_dial_dmg"] += dmg;
                Enemy.PopTint = ClockFx.BRASS; Enemy.PopSize = 0.85f;
                try { Blood.Hit(best, dmg, G.Flat(best.transform.position - p.transform.position), false); }
                finally { Enemy.PopTint = null; Enemy.PopSize = 0f; }
                if (M.botOn) Debug.Log($"PTC_CLOCK dial n={n} dmg={dmg}");
            }, FLIGHT + GAP * (n - 1));
        }

        /// 판을 새로 시작
        public static void Clear()
        {
            foreach (var t in knives) if (t) Object.Destroy(t.gameObject);
            knives.Clear();
            if (root) root.gameObject.SetActive(false);
        }
    }
}
