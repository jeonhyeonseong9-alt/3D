using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 계열 능력 만화 이펙트: 메아리(잔상 검기 · 겹쳐 퍼지는 파문 · 바닥 금 · 끌림 소용돌이), 혈인(핏방울 튀김).
    /// 모두 Ptc/Fx 잉크 모드(정점 색 r = 색 / 잉크, g = 하얗게)로 그림.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class LinFx
    {
        static readonly Color INK = G.C("2a2138"), STONE = G.C("9a8fbf");
        static Transform vortex;
        static Material vortexA, vortexB;
        static float vortexK;

        // ───────── 메아리

        /// 메아리 파문: 같은 자리에서 고리가 세 번 이어 퍼짐(바깥 고리가 범위)
        public static void EchoRipple(Vector3 ground, float r)
        {
            Fx.Ring(ground, Echo.COL, r, true);
            Tw.Run(null, 0.07f, null, () => Fx.Ring(ground, Fx.C_WHITE, r * 0.78f, true));
            Tw.Run(null, 0.14f, null, () => Fx.Ring(ground, Echo.COL, r * 0.55f, true));
        }

        /// 검기가 지나간 자리에 남는 잔상(옅은 하늘색 반달이 잠깐 남았다 사라짐)
        public static void Ghost(Mesh crescent, Vector3 pos, Quaternion rot, Vector3 scale, Color? color = null)
        {
            var gc = color ?? Echo.COL;
            var m = Fx.InkMat(G.A(gc, 0.4f));
            var r = Toon.AddMat(Fx.I.transform, crescent, m, pos, false);
            r.transform.rotation = rot;
            r.transform.localScale = scale;
            Tw.Run(r, 0.2f, k =>
            {
                m.SetColor("_BaseColor", G.A(gc, 0.4f * (1f - k)));
                r.transform.localScale = new Vector3(scale.x * (1f + 0.25f * k), scale.y * (1f - 0.3f * k), scale.z);
            }, () => { Object.Destroy(m); Object.Destroy(r.gameObject); });
        }

        /// 진동 한 박자: 바닥에 지그재그 금이 갔다가 사라지고, 돌 부스러기가 튀어 오름
        public static void QuakeCrack(Vector3 at)
        {
            var mesh = CrackMesh(Random.Range(0, int.MaxValue));
            var m = Fx.InkMat(Echo.COL);
            var r = Toon.AddMat(Fx.I.transform, mesh, m, new Vector3(at.x, 0.03f, at.z), false);
            r.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            r.transform.localScale = Vector3.one * 0.2f;
            Tw.Run(r, 0.5f, k =>
            {
                r.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 1f, G.EaseOutCubic(Mathf.Clamp01(k * 4f)));
                m.SetColor("_BaseColor", G.A(Echo.COL, 1f - G.EaseInQuad(k)));
            }, () => { Object.Destroy(m); Object.Destroy(mesh); Object.Destroy(r.gameObject); });
            Fx.Burst(at + Vector3.up * 0.1f, STONE, 4, 3f, 0.07f, 0.45f, -14f);
        }

        /// 가운데에서 세 갈래로 뻗는 지그재그 금(반지름 약 1.1m). 잉크 띠 안에 하늘색 빛줄기.
        static Mesh CrackMesh(int seed)
        {
            var rnd = new System.Random(seed);
            var v = new List<Vector3>(); var col = new List<Color>(); var t = new List<int>();
            float R() => (float)rnd.NextDouble();
            void Seg(Vector3 a, Vector3 b, float w, Color c)
            {
                var d = (b - a).normalized; var s = new Vector3(-d.z, 0, d.x) * w;
                int i = v.Count;
                v.Add(a + s); v.Add(a - s); v.Add(b - s * 0.6f); v.Add(b + s * 0.6f);
                for (int k = 0; k < 4; k++) col.Add(c);
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }
            int arms = 3;
            for (int a = 0; a < arms; a++)
            {
                float ang = (a + R() * 0.5f) / arms * Mathf.PI * 2f;
                var p = Vector3.zero;
                float w = 0.07f;
                for (int s = 0; s < 4; s++)
                {
                    ang += (R() - 0.5f) * 1.1f;
                    var q = p + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * (0.22f + R() * 0.12f);
                    Seg(p, q, w, new Color(0, 0, 0, 1));                                  // 잉크
                    Seg(p + Vector3.up * 0.002f, q + Vector3.up * 0.002f, w * 0.4f, new Color(1, 0.5f, 0, 1));   // 빛줄기
                    p = q; w *= 0.75f;
                }
            }
            var m = new Mesh { name = "crack" };
            m.SetVertices(v); m.SetColors(col); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// 바닥에 까는 얇은 만화 고리(XZ 평면, 바깥 반지름 r, 띠 폭 w): 잉크 · 흰 줄 · 색 · 잉크. dashEvery > 0이면 그 수마다 한 칸 비움.
        /// 매번 새 메시라 쓴 쪽에서 지워야 함.
        public static Mesh BandRing(float r, float w, int dashEvery)
        {
            var v = new List<Vector3>(); var col = new List<Color>(); var t = new List<int>();
            float[] fr = { 0f, 0.2f, 0.35f, 0.8f, 1f };
            Color ink = new Color(0, 0, 0, 1);
            Color[] cs = { ink, new Color(1, 0.9f, 0, 1), new Color(1, 0, 0, 1), ink };
            int n = Mathf.Clamp(Mathf.RoundToInt(r * 14f), 48, 160);
            for (int i = 0; i < n; i++)
            {
                if (dashEvery > 0 && i % dashEvery == dashEvery - 1) continue;
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                var p0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)); var p1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                for (int b = 0; b < 4; b++)
                {
                    float r0 = r - w + w * fr[b], r1 = r - w + w * fr[b + 1];
                    int s = v.Count;
                    v.Add(p0 * r0); v.Add(p0 * r1); v.Add(p1 * r1); v.Add(p1 * r0);
                    for (int q = 0; q < 4; q++) col.Add(cs[b]);
                    t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
                }
            }
            var m = new Mesh { name = "bandRing" };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetColors(col); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// 끌림 소용돌이: 쥐고 있는 동안 발밑에서 끊긴 고리 두 개가 서로 반대로 돌며 안쪽으로 조여듦.
        /// 한동안 불리지 않으면(방을 다 깨서 끌림이 안 돌 때 등) 스스로 사라짐(VortexView).
        public static void Vortex(Vector3 pos, bool on, float dt)
        {
            vortexK = Mathf.MoveTowards(vortexK, on ? 1f : 0f, dt * (on ? 5f : 3f));
            if (vortexK <= 0f) { if (vortex) vortex.gameObject.SetActive(false); return; }
            if (!vortex)
            {
                vortex = new GameObject("echoVortex").transform;
                vortex.gameObject.AddComponent<VortexView>();
                vortexA = Fx.InkMat(Echo.COL);
                vortexB = Fx.InkMat(Fx.C_WHITE);
                var mesh = DashedRing();
                Toon.AddMat(vortex, mesh, vortexA, Vector3.zero, false).transform.localScale = Vector3.one * 2.6f;
                Toon.AddMat(vortex, mesh, vortexB, Vector3.up * 0.005f, false).transform.localScale = Vector3.one * 1.6f;
            }
            vortex.gameObject.SetActive(true);
            VortexView.last = Time.frameCount;
            vortex.position = new Vector3(pos.x, 0.05f, pos.z);
            float t = Time.time;
            var a = vortex.GetChild(0); var b = vortex.GetChild(1);
            a.localRotation = Quaternion.Euler(0, t * 220f, 0);
            b.localRotation = Quaternion.Euler(0, -t * 320f, 0);
            float pulse = 1f - Mathf.Repeat(t * 2.2f, 1f) * 0.25f;   // 바깥에서 안으로 조여드는 느낌
            a.localScale = Vector3.one * 2.6f * pulse * vortexK;
            b.localScale = Vector3.one * 1.6f * (1.1f - (pulse - 0.75f)) * vortexK;
            vortexA.SetColor("_BaseColor", G.A(Echo.COL, 0.85f * vortexK));
            vortexB.SetColor("_BaseColor", G.A(Fx.C_WHITE, 0.7f * vortexK));
        }

        /// 소용돌이용 끊긴 고리: 6조각, 조각마다 앞쪽이 굵고 꼬리가 가늘어지는 갈고리 모양(잉크 테두리)
        static Mesh _dash;
        static Mesh DashedRing()
        {
            if (_dash) return _dash;
            var v = new List<Vector3>(); var col = new List<Color>(); var t = new List<int>();
            int pieces = 6, n = 10;
            for (int p = 0; p < pieces; p++)
                for (int i = 0; i < n; i++)
                {
                    float k0 = (float)i / n, k1 = (float)(i + 1) / n;
                    float a0 = (p + k0 * 0.7f) / pieces * Mathf.PI * 2f, a1 = (p + k1 * 0.7f) / pieces * Mathf.PI * 2f;
                    float w0 = 0.04f + 0.12f * k0, w1 = 0.04f + 0.12f * k1;
                    // 갈고리 꼬리는 안쪽으로 말려 듦
                    float r0 = 1f - 0.18f * (1f - k0), r1 = 1f - 0.18f * (1f - k1);
                    var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                    foreach (var (wi, c) in new[] { (1f, new Color(0, 0, 0, 1)), (0.55f, new Color(1, 0, 0, 1)) })
                    {
                        int s = v.Count;
                        v.Add(d0 * (r0 - w0 * wi)); v.Add(d0 * (r0 + w0 * wi)); v.Add(d1 * (r1 + w1 * wi)); v.Add(d1 * (r1 - w1 * wi));
                        for (int q = 0; q < 4; q++) col.Add(c);
                        float y = wi < 1f ? 0.003f : 0f;
                        for (int q = 0; q < 4; q++) v[s + q] += Vector3.up * y;
                        t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
                    }
                }
            _dash = new Mesh { name = "vortexRing" };
            _dash.SetVertices(v); _dash.SetColors(col); _dash.SetTriangles(t, 0);
            _dash.RecalculateBounds();
            return _dash;
        }

        // ───────── 혈인

        /// 혈흔이 터짐: 발밑 바닥에 둥근 핏자국(잉크 테두리 · 흰 반짝임 · 둘레 방울)이 철퍽 퍼졌다 옅어지고, 핏방울이 튀어 떨어짐.
        /// 화면을 보는 판은 쓰지 않음(대미지 숫자 뒤에 스티커처럼 보이지 않게).
        public static void BloodSplat(Vector3 at, float size)
        {
            var m = Fx.InkMat(Blood.COL);
            var r = Toon.AddMat(Fx.I.transform, SplatMesh(Random.Range(0, SPLAT_N)), m, new Vector3(at.x, 0.035f, at.z), false);
            var t = r.transform;
            t.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            Tw.Run(r, 1.1f, k =>
            {
                float s = k < 0.07f ? Mathf.Lerp(0.3f, 1.12f, k / 0.07f) : Mathf.Lerp(1.12f, 1f, Mathf.Clamp01((k - 0.07f) / 0.1f));
                t.localScale = Vector3.one * size * s;
                m.SetColor("_BaseColor", G.A(Blood.COL, 1f - Mathf.Clamp01((k - 0.55f) / 0.45f)));
            }, () => { Object.Destroy(m); Object.Destroy(r.gameObject); });
            for (int i = 0; i < 8; i++)
            {
                var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 0.6f + 0.35f;
                Fx.Drop(at, d * Random.Range(2.5f, 5f), i % 4 == 0 ? Fx.C_WHITE : i % 2 == 0 ? Blood.COL : Blood.DARK, Random.Range(0.06f, 0.1f));
            }
        }

        /// 혈흔이 쌓일 때: 작은 방울 두어 개
        public static void BloodDrip(Vector3 at, int n = 2)
        {
            for (int i = 0; i < n; i++)
            {
                var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y);
                Fx.Drop(at, d * Random.Range(1.2f, 2.5f), Blood.DARK, 0.05f);
            }
        }

        const int SPLAT_N = 3;
        static Mesh[] _splats = new Mesh[SPLAT_N];   // readonly + 초기값이면 AutoStaticsCleanup 생성기가 실패해 전체 정적 초기화가 빠짐

        /// 둥근 핏자국(XZ 평면, 가운데 반지름 약 0.8): 울퉁불퉁한 큰 방울 + 둘레 작은 방울들, 각각 잉크 테두리.
        /// 가운데 위쪽에 흰 반짝임. 그리는 순서(잉크 → 색 → 반짝임)대로 겹침.
        static Mesh SplatMesh(int variant)
        {
            if (_splats[variant]) return _splats[variant];
            var rnd = new System.Random(17 + variant * 31);
            float R() => (float)rnd.NextDouble();
            var v = new List<Vector3>(); var col = new List<Color>(); var t = new List<int>();
            var blobs = new List<(Vector3 c, float r, float p1, float p2)>();
            float ph = R() * 6.28f;
            blobs.Add((Vector3.zero, 0.8f, ph, R() * 6.28f));
            int sat = 5 + rnd.Next(3);
            for (int i = 0; i < sat; i++)
            {
                float a = (i + R() * 0.6f) / sat * Mathf.PI * 2f, d = 1.05f + R() * 0.45f;
                blobs.Add((new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * d, 0.08f + R() * 0.12f, R() * 6.28f, R() * 6.28f));
            }
            void Disc(Vector3 c, float rad, float p1, float p2, float grow, Color edge, Color mid, bool wobble)
            {
                const int n = 28;
                int c0 = v.Count;
                v.Add(c); col.Add(mid);
                for (int i = 0; i < n; i++)
                {
                    float a = i * Mathf.PI * 2f / n;
                    float w = wobble ? 1f + 0.14f * Mathf.Sin(3f * a + p1) + 0.07f * Mathf.Sin(5f * a + p2) : 1f;
                    v.Add(c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (rad * w + grow)); col.Add(edge);
                }
                for (int i = 0; i < n; i++) { t.Add(c0); t.Add(c0 + 1 + (i + 1) % n); t.Add(c0 + 1 + i); }
            }
            var ink = new Color(0, 0, 0, 1);
            foreach (var b in blobs) Disc(b.c, b.r, b.p1, b.p2, 0.07f, ink, ink, b.r > 0.5f);                          // 잉크 테두리
            foreach (var b in blobs) Disc(b.c, b.r, b.p1, b.p2, 0f, new Color(1, 0, 0, 1), new Color(1, 0.18f, 0, 1), b.r > 0.5f);   // 핏빛
            Disc(new Vector3(-0.28f, 0, 0.26f), 0.13f, 0, 0, 0f, new Color(1, 1, 0, 1), new Color(1, 1, 0, 1), false);      // 반짝임
            Disc(new Vector3(-0.08f, 0, 0.4f), 0.05f, 0, 0, 0f, new Color(1, 1, 0, 1), new Color(1, 1, 0, 1), false);
            var m = new Mesh { name = "bloodSplat" };
            m.SetVertices(v); m.SetColors(col); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return _splats[variant] = m;
        }
    }

    /// 소용돌이가 몇 프레임 동안 갱신되지 않으면 숨김(일시정지 · 방 정리 · 층 이동 중)
    public class VortexView : MonoBehaviour
    {
        [System.NonSerialized] public static int last;
        void LateUpdate()
        {
            if (Time.frameCount - last > 2) { LinFx.HideVortex(); }
        }
    }

    public static partial class LinFx
    {
        public static void HideVortex()
        {
            vortexK = 0f;
            if (vortex) vortex.gameObject.SetActive(false);
        }
    }

    public partial class Fx
    {
        /// 떨어지는 방울 하나(중력 큼)
        public static void Drop(Vector3 pos, Vector3 vel, Color c, float size) => Spawn(K_DOT, pos, vel, c, size, 0.55f, -16f, 0.5f);
    }
}
