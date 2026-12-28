using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 로비 = 해 질 녘 마을(사용자 2026-12-29 「좀더 큰 마을로, 여러 건물로 알차게, 스폰되는 부분도 느낌있게」).
    /// 남쪽 꽃나무 언덕(스폰) → 돌다리 → 마을 문 → 분수 광장(검 받침대) → 북쪽 바위의 던전 입구가 한 줄로 보이고, 서쪽은 시장 거리, 동쪽은 학교 · 예배당 거리.
    /// 이 파일 = 빛 · 땅 · 강 · 바위산, MapTownBuild = 건물, MapTownDeco = 광장 · 스폰 언덕 · 소품.
    public partial class Level
    {
        /// 지금 로비 마을인가: 빛 · 안개 · 하늘이 던전과 다름
        public static bool Town;
        static readonly Color AMB_T = G.C("c9b3e6") * 0.62f, FOG_T = G.C("d98f9c");
        static readonly Vector4 LIT_T = new Vector4(1.25f, 1.25f, 0.2f, 3.4f);
        static Vector4 LitNow => Town ? LIT_T : LIT;

        static readonly Color T_GRASS = G.C("7fa86a"), T_GRASS2 = G.C("90b874"), T_GRASS3 = G.C("6c9560"), T_STONE = G.C("c9b7b0"), T_STONE2 = G.C("b8a4a4"), T_STONE3 = G.C("d9c9bd"), T_GROUT = G.C("8f7b80");
        static readonly Color T_WOOD = G.C("7d5140"), T_WOOD2 = G.C("9c6a4c"), T_WOOD3 = G.C("5d3b34"), T_LAMP = G.C("ffb04a"), T_ROCK = G.C("8d7fae"), T_ROCK2 = G.C("a698c4"), T_WATER = G.C("5b86c9"), T_WATER2 = G.C("86b3e4");
        static readonly Color T_PINK = G.C("f08fa8"), T_PINK2 = G.C("f7aebb"), T_GREEN = G.C("6fa862"), T_TEAL = G.C("5c9a78");
        static readonly Color[] T_WALLS = { G.C("f3e2c6"), G.C("efd2bd"), G.C("e4d8e6"), G.C("f1dcae"), G.C("d9e2d2"), G.C("f0c9b4") };
        static readonly Color[] T_ROOFS = { G.C("d8654e"), G.C("5f7fc4"), G.C("8a62b4"), G.C("4f9a8c"), G.C("cf8a45"), G.C("b5546c"), G.C("6b7390") };
        static readonly Color[] T_PETAL = { G.C("ff8fa3"), G.C("ffd36b"), G.C("fff2e4"), G.C("c79bff") };
        public const float RIVER_Z = -25f, RIVER_W = 2.6f;   // 강 가운데 · 반폭(마을 가운데에서)
        public Vector3 TownC => D.Center(D.hub);

        void BuildTown(Rng rng)
        {
            planks = new MapMesh(); Use(0);
            Trace(); MakeCtl(); PickStyles(rng); MapFloor(); floorM.Clear();   // 걷는 자리 · 길찾기 그물만 쓰고 바닥 그림은 새로
            var c = TownC;
            TownEdge(c, rng); TownGround(c, rng); TownRock(c, rng); MapGate(rng); TownBuildings(c, rng); TownDeco(c, rng);
            var dome = new Material(Shader.Find("Ptc/TownSky")); sky = Toon.AddMat(transform, Toon.Sphere(40f, 32), dome, c, false).transform; sky.gameObject.name = "sky";
            var mf = sky.GetComponent<MeshRenderer>(); mf.receiveShadows = false; mf.localBounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
            domeC = c; BuildHalos(); BakeMap(); MapNav(); MapMood();
            Shader.SetGlobalFloat("_PtcPoolN", 0f); Shader.SetGlobalVector("_PtcLit", LIT_T); Shader.SetGlobalVector("_PtcTone", new Vector4(1.12f, 0.72f, 0f, 0f));
            Shader.SetGlobalVector("_PtcHazeK", new Vector4(1f, 0.8f, 2f, 26f)); Shader.SetGlobalVector("_PtcHaze", new Vector4(44f, 0.011f, MIST_Y, 0f));
            RenderSettings.fogStartDistance = 50f; RenderSettings.fogEndDistance = 150f;
            if (sun) sun.color = G.C("ffd2a6");
        }

        // ───────── 가장자리: 걷는 자리의 끝은 낮은 돌턱, 다리는 난간. 둘 다 사람만 막음

        void TownEdge(Vector3 c, Rng r)
        {
            foreach (var s in sides)
            {
                var mid = (s.a + s.b) * 0.5f; var o = mid - c; var rot = Quaternion.LookRotation(s.n); bool bridge = Mathf.Abs(o.z - RIVER_Z) < 4.1f && Mathf.Abs(o.x) < 4f;
                Solid(mid - s.n * 0.3f + UP * 1.5f, V(s.len + 0.7f, 3f, 0.6f), BARS_LAYER, "edge").transform.rotation = rot;
                if ((mid - D.Center(D.gateCell)).magnitude < 4f && o.z > 20f) continue;
                UseAt(mid); var m = props; m.Push(mid - s.n * 0.18f, rot); m.ink = 0.02f;
                if (bridge)
                {
                    Bx(m, T_STONE2, 0, 0.36f, 0, s.len + 0.1f, 0.9f, 0.36f, 0.05f, r, 0.015f); Bx(m, T_STONE3, 0, 0.88f, 0, s.len + 0.3f, 0.16f, 0.52f, 0.05f, r, 0.015f);
                    if (s.len > 3f) foreach (float x in new[] { -0.5f, 0f, 0.5f }) { Bx(m, T_STONE, x * s.len, 0.55f, 0, 0.6f, 1.3f, 0.6f, 0.06f, r, 0.015f); Bl(m, T_STONE3, x * s.len, 1.32f, 0, 0.24f, 0.2f, 0.24f, 10); }
                }
                else { int n = Mathf.Max(1, Mathf.RoundToInt(s.len / 1.5f)); for (int i = 0; i < n; i++) Bx(m, Sh(i % 2 == 0 ? T_STONE2 : T_STONE, Vary(r, 0.05f)), ((i + 0.5f) / n - 0.5f) * s.len, 0.09f, 0, s.len / n - 0.05f, 0.26f, 0.34f, 0.05f, r, 0.015f); }
                m.ink = 0.026f; m.Pop();
            }
            Use(0);
        }

        // ───────── 땅

        void TownGround(Vector3 c, Rng r)
        {
            var m = new MapMesh { ink = 0f }; var tint = new[] { T_STONE, T_STONE2, T_STONE3, T_STONE };
            void Disc(Vector3 at, float rx, float rz, Color k, float y, float jag, int n = 22) { m.Push(at, r.Range(0f, 360f)); m.col = k; m.Flat(MapMesh.Ngon(n, rx, rz, jag, r), y); m.Pop(); }
            void Rect(float x0, float z0, float x1, float z1, Color k, float y) { m.Push(c); m.col = k; m.Flat(MapMesh.Pts(x0, z0, x1, z0, x1, z1, x0, z1), y); m.Pop(); }
            // 풀밭은 강을 사이에 두고 두 장, 강둑은 돌
            float n0 = RIVER_Z + RIVER_W, s0 = RIVER_Z - RIVER_W; Rect(-120f, n0, 120f, 110f, T_GRASS, 0f); Rect(-120f, -110f, 120f, s0, T_GRASS, 0f);
            Rect(-120f, s0 - 0.1f, 120f, n0 + 0.1f, T_WATER, -0.75f);
            for (int i = 0; i < 70; i++) { float x = r.Range(-60f, 60f), z = RIVER_Z + r.Range(-2f, 2f), w = r.Range(0.6f, 2.2f); m.Push(c + V(x, 0, z)); m.col = i % 3 == 0 ? G.C("cfe6f7") : T_WATER2; m.Flat(MapMesh.Pts(-w, 0f, 0f, -0.07f, w, 0f, 0f, 0.07f), -0.72f + 0.0004f * i); m.Pop(); }
            for (float x = -60f; x < 60f; x += 1.7f) foreach (float s in new[] { -1f, 1f }) { if (Mathf.Abs(x) < 3.9f) continue; UseAt(c + V(x, 0, RIVER_Z)); props.ink = 0.018f; props.Push(c + V(x, 0, RIVER_Z + s * (RIVER_W + 0.12f))); Bx(props, Sh(r.Randf() < 0.5f ? T_STONE2 : T_STONE, Vary(r, 0.06f)), 0, -0.42f, 0, 1.68f, r.Range(0.95f, 1.12f), r.Range(0.5f, 0.75f), 0.08f, r, 0.03f); props.Pop(); props.ink = 0.026f; }
            Use(0);
            int k0 = 0; for (int i = 0; i < 110; i++) { var p = V(r.Range(-70f, 70f), 0, r.Range(-55f, 45f)); if (Mathf.Abs(p.z - RIVER_Z) < 6.5f) continue; Disc(c + p, r.Range(1.6f, 4f), r.Range(1.2f, 2.6f), i % 2 == 0 ? T_GRASS2 : T_GRASS3, 0.004f + 0.0003f * k0++, 0.14f); }
            // 길: 줄눈 색을 깔고 그 위에 돌을 줄지어 놓음(가끔 빠진 자리)
            void Cobble(float x0, float z0, float x1, float z1)
            {
                Rect(x0, z0, x1, z1, T_GROUT, 0.042f); bool alongX = x1 - x0 > z1 - z0; float u0 = alongX ? x0 : z0, u1 = alongX ? x1 : z1, v0 = alongX ? z0 : x0, v1 = alongX ? z1 : x1; int rows = Mathf.RoundToInt((v1 - v0) / 0.98f); float h = (v1 - v0) / rows;
                for (int j = 0; j < rows; j++) for (float u = u0 + 0.04f; u < u1 - 0.3f;)
                {
                    float w = Mathf.Min(r.Range(1f, 1.75f), u1 - u); if (u1 - u - w < 0.4f) w = u1 - u; float a = u + 0.035f, b = u + w - 0.035f, e = v0 + j * h + 0.035f, f = e + h - 0.07f, q = 0.11f; u += w; if (r.Randf() < 0.025f) continue;
                    m.Push(c); m.col = Sh(tint[r.RangeI(0, 3)], Vary(r, 0.05f));
                    m.Flat(alongX ? MapMesh.Pts(a + q, e, b - q, e, b, e + q, b, f - q, b - q, f, a + q, f, a, f - q, a, e + q) : MapMesh.Pts(e + q, a, f - q, a, f, a + q, f, b - q, f - q, b, e + q, b, e, b - q, e, a + q), 0.07f); m.Pop();
                }
            }
            void Rings(Vector3 at, float r0, float R)
            {
                m.Push(at); m.col = T_GROUT; m.Flat(MapMesh.Ngon(48, R + 0.15f, R + 0.15f), 0.046f); m.Pop();
                for (float a0 = r0; a0 < R - 0.5f; a0 += 0.96f)
                {
                    float a1 = a0 + 0.89f; int n = Mathf.RoundToInt(6.283f * a0 / 1.4f); float off = r.Range(0f, 1f); bool band = Mathf.Abs(a0 - r0 - 0.96f * 7f) < 0.1f;
                    for (int i = 0; i < n; i++)
                    {
                        float t0 = (i + off) * 6.283f / n, t1 = t0 + 6.283f / n - 0.075f / a0, e = 0.12f / a0; var p = new List<Vector2>(); void Pt(float a, float q) => p.Add(new Vector2(Mathf.Cos(a) * q, Mathf.Sin(a) * q));
                        Pt(t0 + e, a0); Pt((t0 + t1) * 0.5f, a0); Pt(t1 - e, a0); Pt(t1, a0 + 0.12f); Pt(t1, a1 - 0.12f); Pt(t1 - e, a1); Pt((t0 + t1) * 0.5f, a1); Pt(t0 + e, a1); Pt(t0, a1 - 0.12f); Pt(t0, a0 + 0.12f);
                        m.Push(at); m.col = band ? Sh(i % 2 == 0 ? G.C("d98a5c") : G.C("c9767c"), Vary(r, 0.04f)) : Sh(tint[r.RangeI(0, 3)], Vary(r, 0.05f)); m.Flat(p.ToArray(), 0.074f); m.Pop();
                    }
                }
            }
            Cobble(-37f, -5f, -13f, 5f); Cobble(13f, -5f, 37f, 5f); Cobble(-51f, -9f, -37f, 9f); Cobble(37f, -9f, 51f, 9f); Cobble(-5f, 13f, 5f, 23.4f); Cobble(-5f, -21f, 5f, -13f); Cobble(-3.2f, -29.4f, 3.2f, -21f);
            Rings(c, 3.4f, 15f);
            // 스폰 언덕의 흙길과 디딤돌
            Disc(c + V(0, 0, -35f), 4.6f, 4.2f, G.C("a9b98a"), 0.044f, 0.08f, 30); for (int i = 0; i < 5; i++) for (int j = -1; j <= 1; j += 2) { m.Push(c + V(j * 0.7f + r.Range(-0.15f, 0.15f), 0, -30f - i * 0.9f), r.Range(0f, 360f)); m.col = Sh(tint[i % 4], Vary(r)); m.Flat(MapMesh.Ngon(9, 0.55f, 0.42f, 0.08f, r), 0.07f); m.Pop(); }
            m.Bake(transform, "townGround", TownMat(), false, false).gameObject.isStatic = false;
            // 풀포기 · 들꽃: 걷는 자리 밖
            for (int i = 0; i < 520; i++)
            {
                var p = V(r.Range(-56f, 56f), 0, r.Range(-46f, 26f)); if (D.IsFloor(c + p) || Mathf.Abs(p.z - RIVER_Z) < 3.4f) continue; UseAt(c + p); var g = props; g.ink = 0f;
                g.Push(c + p); Grass(g, Vector3.zero, r.Range(0.6f, 1f), i % 3 == 0 ? G.C("b4d68c") : G.C("9cc67e"), r); if (i % 3 == 0) Bloom(g, V(0.18f, 0, 0.1f), Pick(r, T_PETAL), r); g.Pop(); g.ink = 0.026f;
            }
            Use(0);
        }
        Material TownMat() => MapStyle.Mat(0, Color.white, Color.white, Color.white, Color.black, Color.green, 0f, 0f, 1f, 1f, ctl, ctlRect);

        static void Bloom(MapMesh m, Vector3 at, Color c, Rng r, float s = 1f)
        {
            float h = r.Range(0.24f, 0.36f) * s, ik = m.ink; m.ink = 0f; m.col = T_GRASS3; m.Rod(at, at + UP * h, 0.018f * s, 4); m.col = c;
            for (int i = 0; i < 5; i++) { float a = i * 1.257f; m.Ball(at + V(Mathf.Cos(a) * 0.07f * s, h, Mathf.Sin(a) * 0.07f * s), V(0.05f, 0.032f, 0.05f) * s, 5); }
            m.col = G.C("ffcf5a"); m.Ball(at + UP * (h + 0.022f * s), 0.036f * s, 5); m.ink = ik;
        }

        // ───────── 북쪽 끝: 바위산에 박힌 던전 입구, 그 위로 옛 궁전의 탑

        void TownRock(Vector3 c, Rng r)
        {
            var gp = D.Center(D.gateCell) + V(0, 0, Dungeon.C * 0.5f); UseAt(gp); var m = props; m.ink = 0.05f; m.Push(gp);
            foreach (var (x, y, z, s) in new[] { (-4.4f, 0.8f, 2.2f, 2.7f), (4.5f, 0.7f, 2.3f, 2.6f), (-3.2f, 3.6f, 3.2f, 2.7f), (3.3f, 3.6f, 3.4f, 2.7f), (0f, 5.4f, 4.2f, 3.3f), (-7.6f, 0.2f, 5.6f, 3f), (7.8f, 0.2f, 5.8f, 3.1f), (0f, 2f, 5.4f, 5f), (-5.6f, 4.2f, 7.4f, 4f), (5.8f, 4f, 7.6f, 4.1f), (0f, 7.4f, 8.6f, 4.8f), (-12f, 1.5f, 10f, 4.6f), (12f, 1.5f, 10f, 4.6f) })
            { m.col = Sh(r.Randf() < 0.5f ? T_ROCK : T_ROCK2, Vary(r, 0.05f)); m.Ball(V(x, y, z), V(s, s * 0.86f, s * 0.8f), 9, 0.16f, r.Range(0f, 9f)); }
            m.col = T_GRASS2; foreach (var (x, y, z, s) in new[] { (0f, 8.3f, 3.9f, 1.9f), (-3.4f, 5.7f, 3f, 1.5f), (3.6f, 5.7f, 3.2f, 1.5f), (-7.4f, 2.6f, 5.4f, 1.8f), (7.8f, 2.7f, 5.6f, 1.8f), (-12f, 5.3f, 9.6f, 2.6f), (12f, 5.3f, 9.6f, 2.6f) }) m.Ball(V(x, y, z), V(s, 0.42f, s * 0.86f), 12, 0.1f, x);
            // 궁전 탑: 멀리 보랏빛 실루엣
            m.ink = 0.07f; var ts = G.C("8c7cc0"); foreach (var (x, z, h, w) in new[] { (0f, 18f, 25f, 3.4f), (-8f, 21f, 19f, 2.5f), (8f, 21f, 20.5f, 2.5f), (-15f, 26f, 15f, 2.2f), (15f, 26f, 14.5f, 2.2f) })
            {
                Lt(m, Sh(ts, Vary(r, 0.04f)), V(x, 0, z), 12, w * 1.1f, 0f, w, h * 0.5f, w * 0.96f, h - 0.5f, w * 1.25f, h, w * 1.25f, h + 0.9f, w * 1.1f, h + 0.9f); Lt(m, G.C("6a55b0"), V(x, h + 0.9f, z), 12, w * 1.36f, 0f, w * 0.8f, w * 1.2f, w * 0.34f, w * 2.4f, 0.02f, w * 3.6f);
                m.ink = 0f; m.glow = 0.6f; for (int i = -1; i <= 1; i++) Bl(m, T_LAMP, x + i * w * 0.5f, h - 2.2f - Mathf.Abs(i) * 1.6f, z - w * (i == 0 ? 0.97f : 0.84f), 0.26f, 0.5f, 0.1f, 10); m.glow = 0f; m.ink = 0.07f;
            }
            Lt(m, Sh(ts, 0.95f), V(0, 0, 27f), 16, 10f, 0f, 10f, 12f, 10.6f, 12.6f); m.col = G.C("7863bd"); m.Ball(V(0, 12.5f, 27f), V(10f, 8f, 10f), 20);
            m.Pop(); m.ink = 0.026f;
            foreach (float s in new[] { -1f, 1f }) { m.Push(gp + V(s * 3.4f, 0, -0.9f)); Brazier(m, Vector3.zero, 0.95f, r); Glow(m.World(UP * 1.6f), T_LAMP, 6f, 1.5f, true); m.Pop(); Solid(gp + V(s * 3.4f, 0.7f, -0.9f), V(0.9f, 1.4f, 0.9f), BARS_LAYER, "brazier"); }
            Use(0); far.ink = 0f; for (int i = 0; i < 18; i++) { float q = i * 0.349f + r.Range(-0.1f, 0.1f), R = r.Range(92f, 108f); far.Push(c + V(Mathf.Cos(q) * R, -5f, Mathf.Sin(q) * R)); far.col = Sh(i % 2 == 0 ? T_GRASS3 : T_TEAL, 0.92f); far.Ball(Vector3.zero, V(r.Range(20f, 27f), r.Range(12f, 19f), 17f), 16); far.Pop(); } far.ink = 0.026f;
        }
    }
}
