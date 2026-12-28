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
        static readonly Color A = G.C("ff9a3d"), B = G.C("ffd84a");
        static GameMain M => GameMain.I;
        float r, k, left; readonly List<Transform> fl = new List<Transform>(); readonly List<float> size = new List<float>();

        public static void ClearAll() { foreach (var b in all.ToArray()) if (b) Destroy(b.gameObject); all.Clear(); next.Clear(); }

        public static void Drop(Vector3 at, float radius, float coef)
        {
            at = G.Flat(at);
            foreach (var b in all) if (b && (b.transform.position - at).magnitude < Mathf.Max(b.r, radius) * 0.6f && b.r >= radius * 0.9f) { b.left = LIFE; b.k = Mathf.Max(b.k, coef); return; }
            if (all.Count >= MAX) { Destroy(all[0].gameObject); all.RemoveAt(0); }
            var n = new GameObject("runeburn").AddComponent<RuneBurn>(); n.transform.position = at; n.r = radius; n.k = coef; n.left = LIFE; all.Add(n);
            int c = Mathf.Clamp(Mathf.RoundToInt(radius * 4.5f), 5, 16);
            for (int i = 0; i < c; i++)
            {
                float a = i * 2.4f, d = radius * 0.9f * Mathf.Sqrt((i + 0.5f) / c), h = Random.Range(0.45f, 0.8f);
                var f = Toon.Node(n.transform, "f", new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d)).transform;
                Shade(Toon.Add(f, Toon.Cyl(0f, 0.19f, h, 5), A, new Vector3(0, h * 0.5f, 0), true, 1.1f)); Shade(Toon.Add(f, Toon.Cyl(0f, 0.11f, h * 0.55f, 5), B, new Vector3(0, h * 0.28f, -0.12f), false, 1.5f));
                f.localScale = Vector3.zero; n.fl.Add(f); n.size.Add(Random.Range(0.8f, 1.25f));
            }
        }
        static void Shade(MeshRenderer m) => m.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            left -= dt; if (left <= 0f || M.state != "play" && M.state != "cleared") { Destroy(gameObject); return; }
            float s = Mathf.Clamp01((LIFE - left) * 8f) * Mathf.Clamp01(left * 2.5f);
            for (int i = 0; i < fl.Count; i++) { float w = Mathf.Sin(Time.time * (11f + i % 4) + i * 1.9f); fl[i].localScale = new Vector3(1f - 0.12f * w, 1f + 0.28f * w, 1f - 0.12f * w) * size[i] * s; fl[i].localRotation = Quaternion.Euler(w * 7f, i * 70f, 0f); }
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

        void OnDestroy() => all.Remove(this);
    }
}
