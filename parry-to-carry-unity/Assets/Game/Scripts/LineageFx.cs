using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 계열 능력 만화 이펙트: 메아리(잔상 검기 · 겹쳐 퍼지는 파문 · 지진 돌덩이 · 끌림 소용돌이), 혈인(핏방울 튀김).
    /// 모두 Ptc/Fx 잉크 모드(정점 색 r = 색 / 잉크, g = 하얗게)로 그림.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class LinFx
    {
        static readonly Color INK = G.C("2a2138"), STONE = G.C("9a8fbf");
        static float vortexK;

        // ───────── 메아리

        /// 메아리 파문: 같은 자리에서 고리가 세 번 이어 퍼짐(바깥 고리가 범위)
        public static void EchoRipple(Vector3 ground, float r)
        {
            Fx.Ring(ground, Echo.COL, r, true);
            Tw.Run(null, 0.07f, null, () => Fx.Ring(ground, Fx.C_WHITE, r * 0.78f, true));
            Tw.Run(null, 0.14f, null, () => Fx.Ring(ground, Echo.COL, r * 0.55f, true));
        }

        static readonly Vector3[] ROCK = { new Vector3(0.34f, 0.75f, 0.3f), new Vector3(0.26f, 0.5f, 0.34f), new Vector3(0.42f, 0.95f, 0.36f) };
        static Material rockA, rockB;

        /// 지진 돌덩이: 바닥을 뚫고 비스듬히 솟았다가 다시 꺼짐(잉크 테두리 뿔 두 개)
        public static void QuakeRock(Vector3 at)
        {
            if (!rockA) { rockA = Toon.Mat(STONE, true, 0f, 0.035f); rockB = Toon.Mat(Echo.COL, true, 0.5f, 0.03f); }
            var g = new GameObject("rock");
            g.transform.SetParent(Fx.I.transform, false);
            g.transform.SetPositionAndRotation(at, Quaternion.Euler(Random.Range(-22f, 22f), Random.Range(0f, 360f), Random.Range(-22f, 22f)));
            var mesh = Toon.Cyl(0.12f, 1f, 1f, 5);
            var sz = ROCK[Random.Range(0, 3)] * Random.Range(1f, 1.45f);
            var a = Toon.AddMat(g.transform, mesh, rockA, new Vector3(0, sz.y * 0.35f, 0), false); a.transform.localScale = sz;
            var b = Toon.AddMat(g.transform, mesh, rockB, new Vector3(sz.x * 1.1f, sz.y * 0.18f, 0.1f), false); b.transform.localScale = sz * 0.5f;
            var p1 = at; var p0 = at + Vector3.down * sz.y * 1.1f;
            g.transform.position = p0;
            Tw.Run(g.transform, 0.46f, k => g.transform.position = Vector3.LerpUnclamped(p0, p1, k < 0.3f ? G.EaseOutBack(k / 0.3f) : 1f - G.EaseInQuad(Mathf.Clamp01((k - 0.5f) / 0.5f))),
                () => Object.Destroy(g), Random.Range(0f, 0.12f));
            Fx.Burst(at + Vector3.up * 0.1f, STONE, 2, 3.4f, 0.08f, 0.45f, -14f);
        }

        /// 바닥에 까는 삐죽삐죽한 만화 고리(바깥 끝 = r, 띠 폭 약 w): 잉크 · 색 · 흰 줄 · 잉크. 쓴 쪽에서 메시를 지워야 함.
        public static Mesh JagRing(float r, float w)
        {
            var v = new List<Vector3>(); var col = new List<Color>(); var t = new List<int>();
            float[] fr = { 0f, 0.22f, 0.62f, 0.8f, 1f };
            Color ink = new Color(0, 0, 0, 1);
            Color[] cs = { ink, new Color(1, 0, 0, 1), new Color(1, 0.9f, 0, 1), ink };
            int n = Mathf.RoundToInt(r * 9f) / 2 * 2;
            var rnd = new System.Random(7);
            var inR = new float[n]; var outR = new float[n];
            for (int i = 0; i < n; i++)
            {
                float z = i % 2 == 0 ? 1f : 0f, h = (float)rnd.NextDouble();
                outR[i] = r - (1f - z) * w * (0.5f + 0.5f * h);
                inR[i] = outR[i] - w * (0.25f + 0.75f * z * h);   // 굵기가 들쭉날쭉
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                var p0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)); var p1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                for (int b = 0; b < 4; b++)
                {
                    int s = v.Count;
                    v.Add(p0 * Mathf.Lerp(inR[i], outR[i], fr[b])); v.Add(p0 * Mathf.Lerp(inR[i], outR[i], fr[b + 1]));
                    v.Add(p1 * Mathf.Lerp(inR[j], outR[j], fr[b + 1])); v.Add(p1 * Mathf.Lerp(inR[j], outR[j], fr[b]));
                    for (int q = 0; q < 4; q++) col.Add(cs[b]);
                    t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
                }
            }
            var m = new Mesh { name = "jagRing" };
            m.SetVertices(v); m.SetColors(col); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        static CartoonFx.Item vortex;

        /// 끌림 소용돌이: 쥐고 있는 동안 발밑에서 나선 팔이 돌며 안으로 빨려 듦(CartoonFx VORTEX). 놓거나 안 불리면 저절로 풀려 사라짐.
        public static void Vortex(Vector3 pos, bool on, float dt)
        {
            if (!on) { if (vortex != null) { CartoonFx.Drop(vortex); vortex = null; } vortexK = 0f; return; }
            vortexK = Mathf.MoveTowards(vortexK, 1f, dt * 5f);
            CartoonFx.VortexAt(ref vortex, new Vector3(pos.x, 0.05f, pos.z), 4.6f * G.EaseOutCubic(vortexK));
        }

        // ───────── 혈인

        /// 혈흔이 터짐: 발밑 바닥에 둥근 핏자국(잉크 테두리 · 흰 반짝임 · 둘레 방울)이 철퍽 퍼졌다 옅어지고, 핏방울이 튀어 떨어짐.
        /// 화면을 보는 판은 쓰지 않음(대미지 숫자 뒤에 스티커처럼 보이지 않게).
        public static void BloodSplat(Vector3 at, float size)
        {
            CartoonFx.Splat(at, size, 1.1f);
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

    }

    public partial class Fx
    {
        /// 떨어지는 방울 하나(중력 큼)
        public static void Drop(Vector3 pos, Vector3 vel, Color c, float size) => Spawn(K_DOT, pos, vel, c, size, 0.55f, -16f, 0.5f);
    }
}
