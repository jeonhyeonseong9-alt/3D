using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Ptc
{
    /// 혈인 「피로 물든」 이펙트: 혈액으로 휘두르는 베기 궤적 · 면도날 같은 가는 참격선 · 폭 6m 가로 참격 · 뱀파이어 턱 · 피로 물든 사용.
    /// 색은 Blood의 검붉은 팔레트(와인 · 선홍 · 밝은 핏빛 · 옅은 핏빛 흰색 · 형광 분홍). 모두 Ptc/Fx 잉크 모드.
    public static partial class LinFx
    {
        static Mesh _bloodArc, _razor;

        // ───────── 혈액 베기 궤적

        /// 혈액을 휘두른 궤적: 끈적하게 울퉁불퉁한 바깥 가장자리(잉크) · 진한 핏빛 몸 · 끊긴 흰 광택 · 꼬리로 갈수록 옅어짐.
        /// 궤적을 따라 핏방울이 바깥으로 흩뿌려지고 바닥에 작은 핏자국이 남음. rich = 부가 능력(분홍 겹 궤적 · 반짝임 더).
        public static void BloodArc(Vector3 pos, float yaw, float radius, bool big, float dir, bool rich)
        {
            ArcLayer(pos, yaw, radius, big, dir, Blood.CRIMSON, 0f, 1f);
            if (rich)
            {
                ArcLayer(pos + Vector3.up * 0.12f, yaw, radius * 1.08f, big, dir, Blood.HOT, 0.035f, 0.55f);   // 한 박자 늦게 따라오는 분홍 겹
                ArcLayer(pos - Vector3.up * 0.1f, yaw, radius * 0.86f, big, dir, Blood.WINE, 0.02f, 0.8f);
            }
            float tilt = big ? 0.12f : 0f;
            var rot0 = G.R(tilt, -yaw + 0.25f * dir, -0.15f * dir);
            int drops = (big ? 12 : 8) + (rich ? 6 : 0);
            for (int i = 0; i < drops; i++)
            {
                float a = Random.Range(-1.1f, 1.3f);
                var lp = new Vector3(Mathf.Sin(a) * dir, 0, Mathf.Cos(a)) * radius * Random.Range(0.85f, 1.05f);
                var wp = pos + rot0 * lp;
                var outw = (wp - pos).normalized;
                var tan = rot0 * new Vector3(Mathf.Cos(a) * dir, 0, -Mathf.Sin(a)) * -1f;
                var v = outw * Random.Range(1.5f, 3.5f) + tan * Random.Range(1f, 3f) + Vector3.up * Random.Range(0.5f, 2.5f);
                var c = i % 5 == 0 ? Blood.PALE : i % 2 == 0 ? Blood.CRIMSON : Blood.WINE;
                Tw.Run(null, 0.01f, null, () => Fx.Drop(wp, v, c, Random.Range(0.05f, big ? 0.11f : 0.08f)), Random.Range(0.02f, 0.12f));
            }
            for (int i = 0; i < (big ? 3 : 2); i++)
            {
                float a = Random.Range(-0.8f, 1.2f);
                var wp = pos + rot0 * (new Vector3(Mathf.Sin(a) * dir, 0, Mathf.Cos(a)) * radius * Random.Range(0.7f, 1.1f));
                Tw.Run(null, 0.01f, null, () => Splat(wp, Random.Range(0.22f, 0.38f), 0.9f), 0.2f + Random.Range(0f, 0.1f));
            }
            if (rich)
                for (int i = 0; i < 4; i++)
                {
                    float a = Random.Range(-1.2f, 1.2f);
                    var wp = pos + rot0 * (new Vector3(Mathf.Sin(a) * dir, 0, Mathf.Cos(a)) * radius);
                    Fx.Sparkle(wp, i % 2 == 0 ? Blood.PALE : Blood.HOT, big ? 0.09f : 0.07f);
                }
        }

        static void ArcLayer(Vector3 pos, float yaw, float radius, bool big, float dir, Color c, float delay, float alpha)
        {
            var m = Fx.InkMat(G.A(c, 0f));
            var r = Toon.AddMat(Fx.I.transform, BloodArcMesh(), m, pos, false);
            var t = r.transform;
            float gy = -yaw;
            float tilt = big ? 0.12f : 0f;
            float dur = big ? 0.34f : 0.28f;
            t.localScale = Vector3.zero;
            Tw.Run(r, dur, k =>
            {
                float ry = Mathf.Lerp(gy - 0.35f * dir, gy + 0.25f * dir, G.EaseOutQuad(k));
                t.localRotation = G.R(tilt, ry, -0.15f * dir);
                t.localScale = new Vector3(dir, 1f, 1f) * radius * Mathf.Lerp(0.85f, 1.05f, k);
                // 끈적하게: 끝나 갈 때 바로 사라지지 않고 조금 남았다가 옅어짐
                m.SetColor("_BaseColor", G.A(c, alpha * (1f - Mathf.Clamp01((k - 0.45f) / 0.55f))));
            }, () => { Object.Destroy(m); Object.Destroy(r.gameObject); }, delay);
        }

        /// 혈액 궤적 메시(반지름 1, -1.5 ~ 1.5 rad). 바깥 가장자리가 출렁이고 군데군데 방울이 매달림.
        static Mesh BloodArcMesh()
        {
            if (_bloodArc) return _bloodArc;
            var rnd = new System.Random(5);
            var v = new List<Vector3>(); var col = new List<Color>(); var t = new List<int>();
            int n = 44;
            var bump = new float[n + 1];
            for (int i = 0; i <= n; i++) bump[i] = 0.04f * Mathf.Sin(i * 0.9f) + 0.025f * Mathf.Sin(i * 2.3f + 1f);
            // 매달린 방울(바깥으로 볼록하게 튀어나온 곳)
            for (int j = 0; j < 6; j++)
            {
                int c = 8 + rnd.Next(n - 10);
                for (int i = Mathf.Max(0, c - 2); i <= Mathf.Min(n, c + 2); i++) bump[i] += 0.09f * (1f - Mathf.Abs(i - c) / 2.5f);
            }
            float[] rs = { 0.5f, 0.76f, 0.9f, 0.95f, 1f };
            for (int i = 0; i < n; i++)
            {
                float k0 = (float)i / n, k1 = (float)(i + 1) / n;
                float a0 = Mathf.Lerp(-1.5f, 1.5f, k0), a1 = Mathf.Lerp(-1.5f, 1.5f, k1);
                bool gloss = (i / 3) % 3 != 2;   // 흰 광택은 끊어지며 이어짐
                for (int b = 0; b < 4; b++)
                {
                    float R(float rr, int ii, float kk) => Mathf.Lerp(rr, 1f, (1f - kk) * 0.6f) + (rr > 0.9f ? bump[ii] * kk : 0f);
                    float in0 = R(rs[b], i, k0), out0 = R(rs[b + 1], i, k0), in1 = R(rs[b], i + 1, k1), out1 = R(rs[b + 1], i + 1, k1);
                    Color Band(float k, bool inner) => b switch
                    {
                        0 => new Color(1, 0, 0, (inner ? 0f : 0.6f) * k),
                        1 => new Color(1, 0.05f, 0, 0.95f * k),
                        2 => gloss ? new Color(1, 0.75f, 0, Mathf.Min(1f, k * 1.3f)) : new Color(1, 0.05f, 0, Mathf.Min(1f, k * 1.3f)),
                        _ => new Color(0, 0, 0, Mathf.Min(1f, k * 1.5f)),
                    };
                    var d0 = new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0)); var d1 = new Vector3(Mathf.Sin(a1), 0, Mathf.Cos(a1));
                    int s = v.Count;
                    v.Add(d0 * in0); col.Add(Band(k0, true));
                    v.Add(d0 * out0); col.Add(Band(k0, false));
                    v.Add(d1 * out1); col.Add(Band(k1, false));
                    v.Add(d1 * in1); col.Add(Band(k1, true));
                    t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
                }
            }
            _bloodArc = new Mesh { name = "bloodArc" };
            _bloodArc.SetVertices(v); _bloodArc.SetColors(col); _bloodArc.SetTriangles(t, 0);
            _bloodArc.RecalculateNormals(); _bloodArc.RecalculateBounds();
            return _bloodArc;
        }

        // ───────── 면도날 참격선(가는 선이 순식간에 그어졌다 사라짐)

        /// 가운데를 지나는 가는 참격선 n개(화면 쪽을 봄). 선이 순식간에 그어지며 조금 미끄러지고, 가늘어지며 사라진 뒤 핏방울이 튐.
        public static void RazorCuts(Vector3 center, int n, float len, bool rich = false)
        {
            var cam = Camera.main;
            if (!cam) return;
            for (int i = 0; i < n; i++)
            {
                float ang = Random.Range(0f, 180f);
                var off = cam.transform.rotation * new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(-0.25f, 0.25f), 0) * len * 0.4f;
                var c = rich && i % 3 == 2 ? Blood.HOT : Blood.CRIMSON;
                float dl = i * 0.025f;
                Tw.Run(null, 0.01f, null, () => Razor(center + off, ang, len * Random.Range(0.8f, 1.15f), c, 0.28f), dl, true);
            }
            Tw.Run(null, 0.01f, null, () =>
            {
                for (int i = 0; i < 6; i++)
                {
                    var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 0.5f + 0.2f;
                    Fx.Drop(center, d * Random.Range(2f, 4.5f), i % 3 == 0 ? Blood.PALE : Blood.CRIMSON, Random.Range(0.05f, 0.09f));
                }
            }, 0.08f, true);
        }

        /// 선 하나(가운데 pos, 화면 안에서 ang도, 길이 len)
        static void Razor(Vector3 pos, float ang, float len, Color c, float life)
        {
            var cam = Camera.main;
            if (!cam) return;
            var m = Fx.InkMat(c, false);
            m.renderQueue = 3995;
            var r = Toon.AddMat(Fx.I.transform, RazorMesh(), m, pos, false);
            var t = r.transform;
            var q = cam.transform.rotation * Quaternion.Euler(0, 0, ang);
            t.rotation = q;
            var axis = q * Vector3.right;
            Tw.Run(r, life, k =>
            {
                float grow = Mathf.Clamp01(k / 0.15f);
                float thin = 1f - Mathf.Clamp01((k - 0.3f) / 0.7f);
                t.position = pos + axis * len * 0.15f * k;   // 그어진 방향으로 살짝 미끄러짐
                t.localScale = new Vector3(len * G.EaseOutCubic(grow), 0.5f + 0.5f * thin, 1f);
                m.SetColor("_BaseColor", G.A(c, thin));
            }, () => { Object.Destroy(m); Object.Destroy(r.gameObject); }, 0f, true);
        }

        /// 길이 1(x), 두께 약 0.07의 양끝이 뾰족한 선: 잉크 · 색 · 흰 심
        static Mesh RazorMesh()
        {
            if (_razor) return _razor;
            var v = new List<Vector3>(); var col = new List<Color>(); var t = new List<int>();
            void Dia(float w, Color c, float z)
            {
                int s = v.Count;
                v.Add(new Vector3(-0.5f, 0, z)); v.Add(new Vector3(0, w, z)); v.Add(new Vector3(0.5f, 0, z)); v.Add(new Vector3(0, -w, z));
                for (int i = 0; i < 4; i++) col.Add(c);
                t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
            }
            Dia(0.04f, new Color(0, 0, 0, 1), 0f);
            Dia(0.026f, new Color(1, 0, 0, 1), 0f);
            Dia(0.011f, new Color(1, 1, 0, 1), 0f);
            _razor = new Mesh { name = "razor" };
            _razor.SetVertices(v); _razor.SetColors(col); _razor.SetTriangles(t, 0);
            _razor.RecalculateBounds();
            return _razor;
        }

        /// 가로 참격을 날리는 순간: 앞쪽 폭 w에 걸쳐 가는 참격선이 그물처럼 엇갈려 번쩍임
        public static void CleaveNet(Vector3 from, Vector3 dir, float w)
        {
            var right = new Vector3(dir.z, 0, -dir.x);
            for (int i = 0; i < 7; i++)
            {
                var p = from + Vector3.up * Random.Range(0.6f, 1.4f) + dir * Random.Range(1f, 2.6f) + right * Random.Range(-w * 0.4f, w * 0.4f);
                float ang = (i % 2 == 0 ? 20f : 160f) + Random.Range(-14f, 14f);
                var c = i % 3 == 0 ? Blood.HOT : Blood.CRIMSON;
                float dl = i * 0.015f;
                Tw.Run(null, 0.01f, null, () => Razor(p, ang, w * Random.Range(0.35f, 0.55f), c, 0.22f), dl, true);
            }
        }

        // ───────── 바닥 핏자국(방울 없이)

        static void Splat(Vector3 at, float size, float life)
        {
            var m = Fx.InkMat(Blood.COL);
            var r = Toon.AddMat(Fx.I.transform, SplatMesh(Random.Range(0, SPLAT_N)), m, new Vector3(at.x, 0.035f, at.z), false);
            var t = r.transform;
            t.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            Tw.Run(r, life, k =>
            {
                float s = k < 0.08f ? Mathf.Lerp(0.3f, 1.1f, k / 0.08f) : Mathf.Lerp(1.1f, 1f, Mathf.Clamp01((k - 0.08f) / 0.1f));
                t.localScale = Vector3.one * size * s;
                m.SetColor("_BaseColor", G.A(Blood.COL, 1f - Mathf.Clamp01((k - 0.55f) / 0.45f)));
            }, () => { Object.Destroy(m); Object.Destroy(r.gameObject); });
        }

        // ───────── 피로 물든 사용

        /// 피로 물든: 발밑 큰 핏자국 · 겹 고리 · 솟구쳐 흩어지는 핏줄기 · 검붉은 섬광. awaken = 4번째(부가 능력): 참격선 · 분홍 고리 · 더 큰 섬광.
        public static void Frenzy(Player p, bool awaken)
        {
            var c = p.transform.position;
            var chest = c + Vector3.up * 0.9f;
            BloodSplat(chest, awaken ? 2.2f : 1.6f);
            Fx.Ring(c + Vector3.up * 0.1f, Blood.CRIMSON, awaken ? 4.5f : 3.2f, true);
            Tw.Run(null, 0.06f, null, () => Fx.Ring(c + Vector3.up * 0.12f, Blood.PALE, awaken ? 3.4f : 2.4f, true));
            Fx.Flare(chest, Blood.CRIMSON, awaken ? 7f : 4.5f);
            int n = awaken ? 40 : 26;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n + Random.Range(-0.1f, 0.1f);
                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var v = o * Random.Range(1.5f, 3.5f) + Vector3.up * Random.Range(6f, 9.5f);
                var col = i % 4 == 0 ? Blood.PALE : i % 2 == 0 ? Blood.CRIMSON : Blood.WINE;
                Fx.Drop(c + o * 0.4f + Vector3.up * 0.3f, v, awaken && i % 5 == 0 ? Blood.HOT : col, Random.Range(0.07f, 0.12f));
            }
            Fx.Burst(chest, Blood.CRIMSON, awaken ? 30 : 18, 6f, 0.08f, 0.5f);
            Sfx.Play("smash", 0.75f, -2f);
            Sfx.Play("bell", 0.6f, -6f);
            var M = GameMain.I;
            M.AddShake(awaken ? 0.6f : 0.4f);
            M.Hitstop(awaken ? 0.16f : 0.1f);
            if (awaken)
            {
                Fx.Ring(c + Vector3.up * 0.14f, Blood.HOT, 5.5f, true);
                Fx.ImpactLines(chest, G.A(Blood.CRIMSON, 0.9f), 3.2f);
                RazorCuts(chest, 6, 2.6f, true);
                Fx.Flare(chest + Vector3.up * 0.4f, Blood.HOT, 5f);
            }
        }
    }

    public partial class Fx
    {
        /// 반짝이는 별 하나(제자리에서 돌며 반짝)
        public static void Sparkle(Vector3 pos, Color c, float size) => Spawn(K_STAR, pos, Random.onUnitSphere * 0.8f, c, size, 0.32f, 0f, 2f);
    }

    /// 부가 능력 강화 평타: 폭 6m의 얇은 가로 참격이 앞으로 날아감(벽까지). 지나간 적은 면도날 참격선에 베임. 한 적은 한 번만.
    public class BloodCleave : MonoBehaviour
    {
        const float SPEED = 30f;
        Vector3 from, dir, right;
        float len, t, ghostT;
        Material mat, mat2;
        readonly HashSet<Enemy> hit = new HashSet<Enemy>();
        [System.NonSerialized] static Mesh blade;
        static GameMain M => GameMain.I;

        public static void Fire(Vector3 from, float yaw)
        {
            var dir = G.Fwd(yaw);
            float len = Blood.CLEAVE_LEN * Blood.ReachMul;
            var a = new Vector3(from.x, 0f, from.z);
            if (NavMesh.Raycast(a, a + dir * len, out var nh, NavMesh.AllAreas)) len = Mathf.Max(nh.distance, 1.2f);
            var w = new GameObject("bloodCleave").AddComponent<BloodCleave>();
            w.from = a; w.dir = dir; w.right = new Vector3(dir.z, 0, -dir.x); w.len = len;
            w.Build(yaw);
            LinFx.CleaveNet(a, dir, Blood.CLEAVE_W);
        }

        /// 가로로 긴 초승달(XZ 평면, 폭 1 · 앞으로 0.16 불룩): 앞 날은 흰 심, 몸은 선홍, 테두리 잉크, 양끝 가늘게
        static Mesh Blade()
        {
            if (blade) return blade;
            var v = new List<Vector3>(); var col = new List<Color>(); var t = new List<int>();
            int n = 36;
            float[] fr = { -1f, -0.55f, 0.1f, 0.55f, 1f };   // 뒤 잉크 → 몸 → 흰 날 → 앞 잉크
            Color[] cs = { new Color(0, 0, 0, 1), new Color(1, 0, 0, 0.95f), new Color(1, 1, 0, 1), new Color(0, 0, 0, 1) };
            for (int i = 0; i < n; i++)
            {
                float x0 = Mathf.Lerp(-0.5f, 0.5f, (float)i / n), x1 = Mathf.Lerp(-0.5f, 0.5f, (float)(i + 1) / n);
                float Bow(float x) => 0.16f * (1f - 4f * x * x);
                float Th(float x) => 0.07f * Mathf.Pow(1f - 4f * x * x, 0.6f) + 0.004f;
                for (int b = 0; b < 4; b++)
                {
                    int s = v.Count;
                    v.Add(new Vector3(x0, 0, Bow(x0) + fr[b] * Th(x0))); v.Add(new Vector3(x0, 0, Bow(x0) + fr[b + 1] * Th(x0)));
                    v.Add(new Vector3(x1, 0, Bow(x1) + fr[b + 1] * Th(x1))); v.Add(new Vector3(x1, 0, Bow(x1) + fr[b] * Th(x1)));
                    for (int q = 0; q < 4; q++) col.Add(cs[b]);
                    t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
                }
            }
            blade = new Mesh { name = "cleave" };
            blade.SetVertices(v); blade.SetColors(col); blade.SetTriangles(t, 0);
            blade.RecalculateBounds();
            return blade;
        }

        void Build(float yaw)
        {
            transform.position = from + Vector3.up * 0.95f;
            transform.rotation = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
            mat = Fx.InkMat(Blood.CRIMSON); mat.renderQueue = 3002;
            mat2 = Fx.InkMat(G.A(Blood.HOT, 0.6f)); mat2.renderQueue = 3001;
            var a = Toon.AddMat(transform, Blade(), mat, Vector3.zero, false).transform;
            a.localScale = new Vector3(Blood.CLEAVE_W, 1f, Blood.CLEAVE_W);
            var b = Toon.AddMat(transform, Blade(), mat2, new Vector3(0, 0.3f, -0.25f), false).transform;   // 위로 겹친 분홍 날
            b.localScale = new Vector3(Blood.CLEAVE_W * 0.85f, 1f, Blood.CLEAVE_W * 0.8f);
            var c = Toon.AddMat(transform, Blade(), mat2, new Vector3(0, -0.35f, -0.4f), false).transform;
            c.localScale = new Vector3(Blood.CLEAVE_W * 0.7f, 1f, Blood.CLEAVE_W * 0.7f);
            transform.localScale = new Vector3(0.5f, 1f, 1f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float prev = t * SPEED;
            t += dt;
            float s = Mathf.Min(t * SPEED, len);
            transform.position = from + dir * s + Vector3.up * 0.95f;
            transform.localScale = new Vector3(Mathf.Lerp(0.5f, 1f, Mathf.Min(t * 12f, 1f)), 1f, 1f);   // 날아가며 확 벌어짐
            float k = s / Mathf.Max(len, 0.01f);
            float fade = 1f - Mathf.Pow(k, 4f);
            mat.SetColor("_BaseColor", G.A(Blood.CRIMSON, fade));
            mat2.SetColor("_BaseColor", G.A(Blood.HOT, 0.6f * fade));
            ghostT -= dt;
            if (ghostT <= 0f && s < len)
            {
                ghostT = 0.03f;
                LinFx.Ghost(Blade(), transform.position, transform.rotation, new Vector3(Blood.CLEAVE_W * transform.localScale.x, 1f, Blood.CLEAVE_W), Blood.CRIMSON);
            }
            if (Random.value < 0.7f)
                Fx.Drop(transform.position + right * Random.Range(-2.8f, 2.8f), dir * 3f + Vector3.up * Random.Range(0f, 2f), Random.value < 0.3f ? Blood.PALE : Blood.CRIMSON, 0.06f);
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead || hit.Contains(e)) continue;
                var to = G.Flat(e.transform.position) - from;
                float along = Vector3.Dot(to, dir), lat = Mathf.Abs(Vector3.Dot(to, right));
                if (along < prev - 0.6f || along > s + 0.6f || lat > Blood.CLEAVE_W * 0.5f + e.radius) continue;
                hit.Add(e);
                Blood.Hit(e, G.Roll(Blood.DMG_CLEAVE) + Blood.BonusDmg, dir, true, heavy: true);
                LinFx.RazorCuts(e.AimPoint, 4, 2f, true);
                M.stats["blood_cleave"]++;
            }
            if (hit.Count > 0 && t < dt * 1.5f) M.OnPlayerHitEnemy(true);
            if (s >= len) Destroy(gameObject);
        }

        void OnDestroy() { if (mat) Destroy(mat); if (mat2) Destroy(mat2); }
    }

    /// 뱀파이어 물기: 플레이어 앞에 날카로운 송곳니가 난 윗턱 · 아래턱이 벌어진 채 따라가다가 돌진이 끝나는 순간 콱 닫힘.
    public class BloodJaws : MonoBehaviour
    {
        Transform upper, lower, follow;
        float t, snapT = -1f;
        bool snapped;
        readonly List<Material> mats = new List<Material>();
        [System.NonSerialized] static Mesh gum;

        public static BloodJaws Open(Transform player)
        {
            var j = new GameObject("bloodJaws").AddComponent<BloodJaws>();
            j.follow = player;
            j.Build();
            j.Place();
            return j;
        }

        /// 말굽 모양 잇몸(앞이 +z, 폭 2 · 깊이 1 단위, 두께 0.12)
        static Mesh Gum()
        {
            if (gum) return gum;
            var v = new List<Vector3>(); var t = new List<int>(); var col = new List<Color>();
            int n = 24;
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(-1.75f, 1.75f, (float)i / n);
                var c = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                var o = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a) * 1.0f);
                v.Add(c * 0.86f + Vector3.up * 0.07f); v.Add(o * 1.06f + Vector3.up * 0.07f);
                v.Add(o * 1.06f - Vector3.up * 0.07f); v.Add(c * 0.86f - Vector3.up * 0.07f);
                for (int q = 0; q < 4; q++) col.Add(Color.white);
            }
            for (int i = 0; i < n; i++)
            {
                int a = i * 4, b = a + 4;
                for (int f = 0; f < 4; f++)
                {
                    int f1 = (f + 1) % 4;
                    t.AddRange(new[] { a + f, b + f, b + f1, a + f, b + f1, a + f1 });
                }
            }
            // 양끝 막기
            t.AddRange(new[] { 0, 1, 2, 0, 2, 3 });
            int e = n * 4; t.AddRange(new[] { e, e + 2, e + 1, e, e + 3, e + 2 });
            for (int i = 0; i < t.Count; i += 3) { int s = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = s; }   // Unity 앞면 = 시계 방향(뒤집혀 있으면 외곽선 껍질만 검게 보임)
            gum = new Mesh { name = "jawGum" };
            gum.SetVertices(v); gum.SetColors(col); gum.SetTriangles(t, 0);
            gum.RecalculateNormals(); gum.RecalculateBounds();
            return gum;
        }

        Transform Jaw(bool top)
        {
            var hinge = new GameObject(top ? "upper" : "lower").transform;
            hinge.SetParent(transform, false);
            hinge.localPosition = new Vector3(0, top ? 0.1f : -0.1f, -0.55f);   // 경첩은 뒤쪽
            var body = new GameObject("jaw").transform;
            body.SetParent(hinge, false);
            body.localPosition = new Vector3(0, 0, 0.55f);
            body.localScale = new Vector3(0.78f, 1f, 0.72f);
            var gm = Toon.Mat(top ? Blood.CRIMSON : G.C("a3102f"), true, 0.25f, 0.025f);
            var tm = Toon.Mat(Blood.PALE, true, 0.15f, 0.015f);
            mats.Add(gm); mats.Add(tm);
            Toon.AddMat(body, Gum(), gm, Vector3.zero, false);
            // 이빨: 잇몸을 따라 안쪽 가장자리에, 다른 턱 쪽을 향해. 앞쪽 양옆은 길고 날카로운 송곳니.
            int n = 11;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Lerp(-1.45f, 1.45f, (float)i / (n - 1));
                bool fang = Mathf.Abs(Mathf.Abs(a) - 0.62f) < 0.15f;
                float h = fang ? 0.42f : 0.17f + 0.04f * Mathf.Cos(a * 3f), r = fang ? 0.075f : 0.05f;
                var p = new Vector3(Mathf.Sin(a) * 0.94f, top ? -0.07f : 0.07f, Mathf.Cos(a) * 0.94f);
                var tooth = Toon.AddMat(body, Toon.Cyl(0f, r, h, 5), tm, p + Vector3.up * (top ? -h * 0.5f : h * 0.5f), false).transform;
                tooth.localScale = new Vector3(1f / 0.78f, 1f, 1f / 0.72f);
                tooth.localRotation = Quaternion.Euler(top ? 180f : 0f, 0, 0) * Quaternion.Euler(Mathf.Cos(a) * (top ? -8f : 8f), 0, 0);
            }
            return hinge;
        }

        void Build()
        {
            upper = Jaw(true);
            lower = Jaw(false);
            transform.localScale = Vector3.zero;
        }

        void Place()
        {
            if (!follow) return;
            var fwd = follow.forward;
            var vis = follow.Find("vis");
            if (vis) fwd = vis.forward;
            fwd.y = 0; fwd.Normalize();
            transform.position = follow.position + fwd * 1.15f + Vector3.up * 0.85f;
            transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
        }

        /// 돌진이 끝나 콱 닫힘
        public void Snap() { if (snapT < 0f) snapT = 0f; }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            if (snapT < 0f)
            {
                Place();
                float k = Mathf.Clamp01(t / 0.09f);
                transform.localScale = Vector3.one * (0.9f * G.EaseOutBack(k));
                float open = 42f * G.EaseOutCubic(k) + Mathf.Sin(t * 30f) * 2f;
                upper.localRotation = Quaternion.Euler(-open, 0, 0);
                lower.localRotation = Quaternion.Euler(open * 0.8f, 0, 0);
                if (t > 1f) Snap();   // 혹시 안 닫히면
                return;
            }
            snapT += dt;
            float c = Mathf.Clamp01(snapT / 0.05f);
            float open2 = Mathf.Lerp(42f, -3f, c) + (c >= 1f ? 3f * Mathf.Clamp01((snapT - 0.05f) / 0.06f) : 0f);
            upper.localRotation = Quaternion.Euler(-open2, 0, 0);
            lower.localRotation = Quaternion.Euler(open2 * 0.8f, 0, 0);
            if (c >= 1f && !snapped)
            {
                snapped = true;
                transform.localScale = Vector3.one * 1.05f;   // 닫히는 순간 찌그러지듯 커짐
            }
            if (snapT > 0.16f)
            {
                float k = Mathf.Clamp01((snapT - 0.16f) / 0.22f);
                transform.localScale = Vector3.one * 1.05f * (1f - G.EaseInQuad(k));
                if (Random.value < 0.5f) Fx.Drop(transform.position + Random.insideUnitSphere * 0.4f, Vector3.down * 1f, Blood.CRIMSON, 0.06f);
                if (k >= 1f) Destroy(gameObject);
            }
        }

        void OnDestroy() { foreach (var m in mats) if (m) Destroy(m); }
    }
}
