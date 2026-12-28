using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 화염구가 터진 바닥에 남는 불(3초). 0.5초마다 밟은 적을 조금씩 태움.
    /// 가까이 겹치면 하나로 합쳐 다시 타오르고, 한 적은 0.5초에 한 번만 데어서 다중 · 검격으로 쌓이지 않음. 발동 · 연결도 켜지 않음.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class RuneBurn : MonoBehaviour
    {
        const float LIFE = 3f, TICK = 0.5f, DMG = 2f; const int MAX = 6;
        static readonly List<RuneBurn> all = new List<RuneBurn>();
        static readonly Dictionary<Enemy, float> next = new Dictionary<Enemy, float>();
        static readonly Color A = G.C("ff9a3d");
        static int layer;
        static GameMain M => GameMain.I;
        float r, k, left; Material floor;

        public static void ClearAll() { foreach (var b in all.ToArray()) if (b) Destroy(b.gameObject); all.Clear(); next.Clear(); }

        public static void Drop(Vector3 at, float radius, float coef)
        {
            at = G.Flat(at);
            foreach (var b in all) if (b && (b.transform.position - at).magnitude < Mathf.Max(b.r, radius) * 0.6f && b.r >= radius * 0.9f) { b.left = LIFE; b.k = Mathf.Max(b.k, coef); return; }
            if (all.Count >= MAX) { Destroy(all[0].gameObject); all.RemoveAt(0); }
            var n = new GameObject("runeburn").AddComponent<RuneBurn>(); n.transform.position = at; n.r = radius; n.k = coef; n.left = LIFE; all.Add(n);
            n.Pad();
        }

        /// 납작한 장판(PtcBurn 셰이더): 안은 비치고 둘레에만 불꽃 혀가 일렁임. 솟는 불꽃은 어지러워서 안 씀(사용자 2026-12-28)
        void Pad()
        {
            floor = new Material(Toon.BurnShader); floor.SetFloat("_R", r); floor.SetFloat("_Seed", Random.Range(0f, 50f)); floor.SetFloat("_Life", 0f);
            Toon.AddMat(transform, Toon.Cyl(1f, 1f, 0.004f, 40), floor, new Vector3(0, 0.03f + 0.002f * (++layer % 6), 0), false).transform.localScale = new Vector3(r * 1.12f, 1f, r * 1.12f);
        }

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            left -= dt; if (left <= 0f || M.state != "play" && M.state != "cleared") { Destroy(gameObject); return; }
            float s = Mathf.Clamp01((LIFE - left) * 8f) * Mathf.Clamp01(left * 2.5f);
            floor.SetFloat("_Life", s);
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead || e is BigFoe g && g.OutOfReach || G.Flat(e.transform.position - transform.position).magnitude > r + e.radius * 0.5f) continue;
                if (next.TryGetValue(e, out float at) && Time.time < at) continue;
                next[e] = Time.time + TICK; int h = e.hp, d = Mathf.Max(1, Mathf.RoundToInt(DMG * k));
                Enemy.Quiet = true; try { e.TakeDamage(d, Vector3.forward, false); } finally { Enemy.Quiet = false; }
                int real = h - Mathf.Max(e.hp, 0); if (real <= 0) continue;
                M.stats["rune_dmg"] += real; M.stats["rune_burn"] += real;
                M.hud.PopText(e.AimPoint + Vector3.up * 0.8f, d.ToString(), A, 0.42f);
            }
        }

        void OnDestroy() { all.Remove(this); if (floor) Destroy(floor); }
    }
}
