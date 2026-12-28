using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 로비 = 해 질 녘 작은 마을 광장(사용자 2026-12-28 「좀더 마을느낌으로」): 둥근 돌바닥 광장을 집이 둘러싸고, 북쪽 끝 바위에 던전으로 들어가는 돌 얼굴 문.
    /// 던전의 벽 · 돔은 짓지 않고, 조형물 붓(MapMesh)과 재질(Ptc/Map)만 함께 씀.
    public partial class Level
    {
        /// 지금 로비 마을인가: 빛 · 안개 · 하늘이 던전과 다름
        public static bool Town;
        static readonly Color AMB_T = G.C("c9b3e6") * 0.62f, FOG_T = G.C("d98f9c");
        static readonly Vector4 LIT_T = new Vector4(1.25f, 1.25f, 0.2f, 3.4f);
        static Vector4 LitNow => Town ? LIT_T : LIT;

        static readonly Color T_GRASS = G.C("7fa86a"), T_GRASS2 = G.C("90b874"), T_GRASS3 = G.C("6c9560"), T_STONE = G.C("c9b7b0"), T_STONE2 = G.C("b8a4a4"), T_STONE3 = G.C("d9c9bd"), T_GROUT = G.C("8f7b80");
        static readonly Color T_WOOD = G.C("7d5140"), T_WOOD2 = G.C("9c6a4c"), T_WOOD3 = G.C("5d3b34"), T_LAMP = G.C("ffb04a"), T_ROCK = G.C("8d7fae"), T_ROCK2 = G.C("a698c4");
        static readonly Color[] T_WALLS = { G.C("f3e2c6"), G.C("efd2bd"), G.C("e4d8e6"), G.C("f1dcae") };
        static readonly Color[] T_ROOFS = { G.C("d8654e"), G.C("5f7fc4"), G.C("8a62b4"), G.C("4f9a8c"), G.C("cf8a45") };
        static readonly Color[] T_PETAL = { G.C("ff8fa3"), G.C("ffd36b"), G.C("fff2e4"), G.C("c79bff") };

        void BuildTown(Rng rng)
        {
            planks = new MapMesh(); Use(0);
            Trace(); MakeCtl(); PickStyles(rng); MapFloor(); floorM.Clear();   // 걷는 자리 · 길찾기 그물만 쓰고 바닥 그림은 새로
            var c = D.Center(Dungeon.Center(D.rooms[0].rect));
            foreach (var s in sides)   // 광장 가장자리: 사람만 막음
                Solid((s.a + s.b) * 0.5f - s.n * 0.3f + UP * 1.5f, V(s.len + 0.7f, 3f, 0.6f), BARS_LAYER, "edge").transform.rotation = Quaternion.LookRotation(s.n);
            TownGround(c, rng); TownRock(c, rng); MapGate(rng); TownHouses(c, rng); TownThings(c, rng);
            var dome = new Material(Shader.Find("Ptc/TownSky")); sky = Toon.AddMat(transform, Toon.Sphere(40f, 32), dome, c, false).transform; sky.gameObject.name = "sky";
            var mf = sky.GetComponent<MeshRenderer>(); mf.receiveShadows = false; mf.localBounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
            domeC = c; BuildHalos(); BakeMap(); MapNav(); MapMood();
            Shader.SetGlobalFloat("_PtcPoolN", 0f); Shader.SetGlobalVector("_PtcLit", LIT_T); Shader.SetGlobalVector("_PtcTone", new Vector4(1.12f, 0.72f, 0f, 0f));
            Shader.SetGlobalVector("_PtcHazeK", new Vector4(1f, 0.8f, 2f, 26f)); Shader.SetGlobalVector("_PtcHaze", new Vector4(26f, 0.018f, MIST_Y, 0f));
            RenderSettings.fogStartDistance = 34f; RenderSettings.fogEndDistance = 110f;
            if (sun) sun.color = G.C("ffd2a6");
        }

        // ───────── 땅: 풀밭 + 둥근 돌바닥 광장 + 문으로 가는 길

        void TownGround(Vector3 c, Rng r)
        {
            var m = new MapMesh { ink = 0f };
            void Disc(Vector3 at, float rx, float rz, Color k, float y, float jag, int n = 22) { m.Push(at, r.Range(0f, 360f)); m.col = k; m.Flat(MapMesh.Ngon(n, rx, rz, jag, r), y); m.Pop(); }
            m.col = T_GRASS; m.Push(c); m.Flat(MapMesh.Ngon(40, 95f, 95f), 0f); m.Pop();
            for (int i = 0; i < 46; i++) { float a = r.Range(0f, 6.28f), d = r.Range(12f, 38f); Disc(c + V(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d), r.Range(1.2f, 3.6f), r.Range(1f, 2.4f), i % 2 == 0 ? T_GRASS2 : T_GRASS3, 0.004f + 0.0004f * i, 0.14f); }
            const float R = 10.2f; Disc(c, R + 0.5f, R - 0.6f, T_GROUT, 0.03f, 0.025f, 44); m.Push(c + V(0, 0, 8.4f)); m.col = T_GROUT; m.Flat(MapMesh.Pts(-2f, -3f, 2f, -3f, 1.8f, 4f, -1.8f, 4f), 0.031f); m.Pop();
            foreach (float s in new[] { -1f, 1f }) { m.Push(c + V(s * 12.2f, 0, 2.6f), s * 6f); m.col = T_GROUT; m.Flat(MapMesh.Pts(-3.4f, -1.1f, 3.4f, -1f, 3.4f, 1f, -3.4f, 1.1f), 0.029f); m.Pop(); }
            // 광장 돌: 가운데 별무늬 돌판을 고리로 둘러쌈. 돌마다 크기와 색이 조금씩 다름
            m.ink = 0f; var tint = new[] { T_STONE, T_STONE2, T_STONE3, T_STONE };
            for (int k = 0; k < 9; k++)
            {
                float r0 = 1.9f + k * 0.94f, r1 = r0 + 0.86f; int n = Mathf.RoundToInt(6.283f * r0 / 1.35f); float off = r.Range(0f, 1f);
                for (int i = 0; i < n; i++)
                {
                    float a0 = (i + off) * 6.283f / n, a1 = a0 + 6.283f / n - 0.075f / r0, z = 0.94f; var p = new List<Vector2>();
                    void Pt(float a, float q) => p.Add(new Vector2(Mathf.Cos(a) * q, Mathf.Sin(a) * q * z));
                    float e = 0.12f / r0; Pt(a0 + e, r0); Pt((a0 + a1) * 0.5f, r0); Pt(a1 - e, r0); Pt(a1, r0 + 0.12f); Pt(a1, r1 - 0.12f); Pt(a1 - e, r1); Pt((a0 + a1) * 0.5f, r1); Pt(a0 + e, r1); Pt(a0, r1 - 0.12f); Pt(a0, r0 + 0.12f);
                    m.Push(c); m.col = Sh(tint[r.RangeI(0, 3)], Vary(r, 0.05f)); m.Flat(p.ToArray(), 0.05f); m.Pop();
                }
            }
            m.Push(c); m.col = T_STONE3; m.Flat(MapMesh.Ngon(32, 1.8f, 1.7f), 0.05f); m.col = G.C("d98a5c"); var st = new Vector2[16]; for (int i = 0; i < 16; i++) { float a = i * Mathf.PI / 8f, q = i % 2 == 1 ? 0.52f : i % 4 == 0 ? 1.55f : 1.05f; st[i] = new Vector2(Mathf.Sin(a) * q, Mathf.Cos(a) * q * 0.94f); } m.Flat(Flip(st), 0.054f); m.col = T_STONE; m.Flat(MapMesh.Ngon(20, 0.34f, 0.32f), 0.058f); m.Pop();
            void Step(Vector3 p, float s) { m.Push(p, r.Range(0f, 360f)); m.col = Sh(tint[r.RangeI(0, 3)], Vary(r, 0.05f)); m.Flat(MapMesh.Ngon(9, s, s * 0.78f, 0.08f, r), 0.05f); m.Pop(); }
            for (int i = 0; i < 4; i++) for (int j = -1; j <= 1; j++) Step(c + V(j * 1.12f + (i % 2) * 0.25f, 0, 10.4f + i * 0.86f), 0.5f);
            foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < 5; i++) for (int j = 0; j < 2; j++) Step(c + V(s * (10.6f + i * 1.05f), 0, 2.1f + j * 0.98f + (i % 2) * 0.2f), 0.46f);
            var pm = TownMat(); m.Bake(transform, "townGround", pm, false, false).gameObject.isStatic = false;
            // 풀포기 · 들꽃: 돌바닥 밖에만
            var g = props; g.ink = 0f;
            for (int i = 0; i < 150; i++)
            {
                float a = r.Range(0f, 6.28f), d = r.Range(11f, 24f); var p = c + V(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d * 0.94f); if (Mathf.Abs(p.x - c.x) < 3f && p.z > c.z) continue;
                g.Push(p); Grass(g, Vector3.zero, r.Range(0.6f, 1f), i % 3 == 0 ? G.C("b4d68c") : G.C("9cc67e"), r); if (i % 3 == 0) Bloom(g, V(0.18f, 0, 0.1f), Pick(r, T_PETAL), r); g.Pop();
            }
            g.ink = 0.026f;
        }
        static Vector2[] Flip(Vector2[] p) { System.Array.Reverse(p); return p; }
        Material TownMat() => MapStyle.Mat(0, Color.white, Color.white, Color.white, Color.black, Color.green, 0f, 0f, 1f, 1f, ctl, ctlRect);

        static void Bloom(MapMesh m, Vector3 at, Color c, Rng r, float s = 1f)
        {
            float h = r.Range(0.24f, 0.36f) * s, ik = m.ink; m.ink = 0f; m.col = T_GRASS3; m.Rod(at, at + UP * h, 0.018f * s, 5); m.ink = 0.012f; m.col = c;
            for (int i = 0; i < 5; i++) { float a = i * 1.257f; m.Ball(at + V(Mathf.Cos(a) * 0.07f * s, h, Mathf.Sin(a) * 0.07f * s), V(0.05f, 0.032f, 0.05f) * s, 7); }
            m.ink = 0f; m.col = G.C("ffcf5a"); m.Ball(at + UP * (h + 0.022f * s), 0.036f * s, 7); m.ink = ik;
        }

        // ───────── 집

        void Pane(MapMesh m, float x, float y, float z, float w, float h, Color frame)
        {
            m.ink = 0.02f; Bx(m, frame, x, y, z, w + 0.2f, h + 0.2f, 0.12f, 0.03f); m.ink = 0f; m.glow = 0.62f; Bx(m, T_LAMP, x, y, z + 0.055f, w, h, 0.05f, 0.01f); m.glow = 0f;
            Bx(m, frame, x, y, z + 0.09f, 0.06f, h, 0.04f, 0.01f); Bx(m, frame, x, y, z + 0.09f, w, 0.06f, 0.04f, 0.01f); m.ink = 0.026f;
        }

        /// 박공집: 앞(+z)이 광장 쪽. kind = 0 살림집, 1 대장간, 2 주막
        void House(Vector3 at, float yaw, float w, float d, float h, Color wall, Color roof, Rng r, bool near, int kind = 0)
        {
            var m = props; m.Push(at, yaw); m.ink = near ? 0.03f : 0.05f; float y0 = h + 0.35f, rh = w * 0.5f, hw = w * 0.5f, hd = d * 0.5f; var beam = kind == 2 ? T_WOOD3 : T_WOOD;
            Bx(m, T_STONE2, 0, 0.3f, 0, w + 0.24f, 0.62f, d + 0.24f, 0.08f, r, 0.02f); Bx(m, wall, 0, h * 0.5f + 0.35f, 0, w, h, d, 0.05f);
            m.col = wall; m.Slab(MapMesh.Pts(-hw, y0 - 0.06f, hw, y0 - 0.06f, 0f, y0 + rh), -hd, hd, 0.02f);
            // 뼈대 나무
            foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) Bx(m, beam, x * hw, h * 0.5f + 0.5f, z * hd, 0.26f, h - 0.1f, 0.26f, 0.04f, r, 0.012f);
            Bx(m, beam, 0, y0, hd + 0.02f, w + 0.3f, 0.24f, 0.2f, 0.04f); Bx(m, beam, 0, y0 + rh * 0.42f, hd + 0.03f, 0.2f, rh * 0.84f, 0.14f, 0.03f);
            foreach (float x in new[] { -1f, 1f }) { m.col = beam; m.Box(V(x * hw * 0.42f, y0 + rh * 0.24f, hd + 0.03f), V(0.17f, rh * 0.62f, 0.12f), Quaternion.Euler(0, 0, x * -38f), 0.03f); Bx(m, beam, x * hw, y0, 0, 0.2f, 0.22f, d + 0.2f, 0.04f); }
            // 지붕: 겹쳐 내려오는 널 다섯 줄, 줄마다 색이 조금 다름
            float ang = Mathf.Atan2(rh, hw), len = hw / Mathf.Cos(ang) + 0.62f; const int N = 5;
            foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < N; i++)
            {
                float t = (i + 0.5f) * len / N; var dir = V(s * Mathf.Cos(ang), -Mathf.Sin(ang), 0); var nn = V(s * Mathf.Sin(ang), Mathf.Cos(ang), 0);
                m.Push(V(0, y0 + rh, 0) + dir * t + nn * (0.13f + 0.05f * (N - 1 - i) * 0.4f), Quaternion.Euler(0, 0, -s * ang * Mathf.Rad2Deg - s * 3f)); m.col = Sh(roof, (i % 2 == 0 ? 1.04f : 0.93f) * Vary(r, 0.03f)); m.Box(Vector3.zero, V(len / N + 0.12f, 0.17f, d + 1.05f), 0.05f, r, 0.012f); m.Pop();
            }
            m.col = Sh(roof, 0.78f); m.Rod(V(0, y0 + rh + 0.24f, -hd - 0.6f), V(0, y0 + rh + 0.24f, hd + 0.6f), 0.16f, 9);
            // 문 · 창
            float dx = kind == 0 ? -w * 0.2f : w * 0.17f; m.col = beam; m.Slab(Arch(dx, 0.62f, 0.76f, 2.35f), hd, hd + 0.12f, 0.03f); m.col = Sh(kind == 1 ? T_WOOD : T_WOOD2, 1.05f); m.Slab(Arch(dx, 0.62f, 0.6f, 2.2f), hd + 0.05f, hd + 0.17f, 0.02f);
            m.ink = 0f; foreach (float x in new[] { -0.2f, 0.2f }) Bx(m, T_WOOD3, dx + x, 1.35f, hd + 0.175f, 0.035f, 1.4f, 0.02f, 0.004f); m.ink = 0.02f; Bl(m, G.C("ffcf5a"), dx + 0.4f, 1.45f, hd + 0.21f, 0.06f, 0.06f, 0.06f, 9); m.ink = 0.03f;
            Bx(m, T_STONE3, dx, 0.15f, hd + 0.55f, 1.7f, 0.3f, 0.9f, 0.07f, r, 0.02f); float wx = kind == 0 ? w * 0.24f : -w * 0.24f; Pane(m, wx, 2.05f, hd + 0.04f, 1.05f, 1.05f, beam);
            foreach (float s in new[] { -1f, 1f }) { Bx(m, Sh(roof, 0.95f), wx + s * 0.9f, 2.05f, hd + 0.07f, 0.4f, 1.25f, 0.09f, 0.03f); m.Push(V(s * hw, 0, 0), s * 90f); Pane(m, 0, 2.05f, 0.04f, 1f, 1f, beam); m.Pop(); }
            Bx(m, beam, wx, 1.36f, hd + 0.24f, 1.35f, 0.24f, 0.32f, 0.04f); for (int i = 0; i < 4; i++) Bloom(m, V(wx - 0.48f + i * 0.32f, 1.46f, hd + 0.26f), T_PETAL[(i + kind) % 4], r, 0.85f);
            m.ink = 0.02f; Bl(m, beam, 0, y0 + rh * 0.36f, hd + 0.08f, 0.46f, 0.46f, 0.07f, 20); m.ink = 0f; m.glow = 0.62f; Bl(m, T_LAMP, 0, y0 + rh * 0.36f, hd + 0.13f, 0.32f, 0.32f, 0.05f, 18); m.glow = 0f; Bx(m, beam, 0, y0 + rh * 0.36f, hd + 0.18f, 0.05f, 0.62f, 0.03f, 0.01f); Bx(m, beam, 0, y0 + rh * 0.36f, hd + 0.18f, 0.62f, 0.05f, 0.03f, 0.01f); m.ink = 0.03f;
            // 굴뚝 · 몽글몽글한 연기
            var ch = V(w * 0.26f, y0 + rh * 0.62f, -d * 0.16f); Bx(m, T_STONE2, ch.x, ch.y + 0.35f, ch.z, 0.72f, 1.9f, 0.72f, 0.06f, r, 0.02f); Bx(m, T_STONE3, ch.x, ch.y + 1.32f, ch.z, 0.92f, 0.24f, 0.92f, 0.05f);
            if (kind != 0 || r.Randf() < 0.6f) { m.ink = 0.018f; m.mode = 2f; for (int i = 0; i < 4; i++) { m.sway = 0.08f + 0.05f * i; m.phase = i * 1.3f; float q = 0.24f + 0.13f * i; Bl(m, G.C("f0dfe6"), ch.x + 0.16f * i * i * 0.5f, ch.y + 1.85f + i * 0.62f, ch.z, q, q * 0.86f, q, 12); } m.sway = 0f; m.phase = 0f; m.mode = 0f; m.ink = 0.03f; }
            if (near)
            {
                float lx = dx + (dx < 0f ? -1f : 1f) * 0.98f; m.col = IRON_D; m.Rod(V(lx, 2.75f, hd), V(lx, 2.75f, hd + 0.5f), 0.035f, 6); Lantern(m, V(lx, 2.14f, hd + 0.42f), 1.05f, T_LAMP); Glow(m.World(V(lx, 2.2f, hd + 1.1f)), T_LAMP, 7f, 1.5f, true); Halo(m.World(V(lx, 2.35f, hd + 0.45f)), 0.9f, T_LAMP, 0.35f);
                if (kind > 0)   // 매단 간판: 모루 · 술잔
                {
                    float sx = -dx * 0.2f - 0.1f; m.col = IRON_D; m.Rod(V(sx, 3.3f, hd), V(sx, 3.3f, hd + 1.25f), 0.045f, 7); m.Push(V(sx, 2.72f, hd + 0.75f), 90f); foreach (float x in new[] { -0.3f, 0.3f }) { m.col = IRON_D; m.Rod(V(x, 0.36f, 0), V(x, 0.56f, 0), 0.02f, 5); }
                    m.col = T_WOOD2; m.Slab(MapMesh.Ngon(20, 0.5f, 0.42f), -0.05f, 0.05f, 0.02f); m.ink = 0.012f; foreach (float s in new[] { 1f, -1f }) { m.Push(Vector3.zero, s > 0f ? 0f : 180f); m.col = kind == 1 ? G.C("4a4668") : G.C("ffcf5a"); m.Slab(kind == 1 ? MapMesh.Pts(-0.2f, -0.2f, 0.2f, -0.2f, 0.1f, -0.1f, 0.1f, 0.02f, 0.3f, 0.12f, 0.3f, 0.19f, -0.22f, 0.19f, -0.32f, 0.13f, -0.1f, 0.02f, -0.1f, -0.1f) : MapMesh.Pts(-0.17f, -0.22f, 0.13f, -0.22f, 0.16f, 0.18f, -0.2f, 0.18f), 0.05f, 0.09f, 0.01f); m.Pop(); } m.ink = 0.03f; m.Pop();
                }
                Blk(m, V(0, 2.5f, 0), V(w + 0.3f, 5f, d + 0.3f), true); Blk(m, V(0, y0 + rh * 0.5f, 0), V(w * 0.55f, rh, d + 0.6f), true);
            }
            m.ink = 0.026f; m.Pop();
        }
        static Vector2[] Arch(float x, float y, float hw, float top)
        {
            var p = new List<Vector2> { new Vector2(x - hw, y - 0.3f), new Vector2(x + hw, y - 0.3f) }; for (int i = 0; i <= 8; i++) { float a = Mathf.PI * i / 8f; p.Add(new Vector2(x + Mathf.Cos(a) * hw, top + Mathf.Sin(a) * hw * 0.72f)); } return p.ToArray();
        }

        void TownHouses(Vector3 c, Rng r)
        {
            void H(float x, float z, float w, float d, float h, int wall, int roof, int kind = 0, bool near = true) { var p = c + V(x, 0, z); House(p, G.YawTo(c - p) * Mathf.Rad2Deg, w, d, h, T_WALLS[wall], T_ROOFS[roof], r, near, kind); }
            H(-17.4f, 5.4f, 6.2f, 5.4f, 3.3f, 0, 0, 2); H(-17.6f, -4.4f, 5.4f, 5f, 3f, 2, 3); H(17.4f, 5.4f, 6.2f, 5.4f, 3.2f, 3, 1, 1); H(17.6f, -4.4f, 5.4f, 5f, 3.1f, 1, 2);
            H(-11.6f, 15.6f, 5.4f, 5f, 3.5f, 1, 4); H(11.6f, 15.6f, 5.4f, 5f, 3.4f, 0, 0); H(-11.5f, -18.5f, 5.6f, 5f, 3.1f, 3, 1); H(11.5f, -18.5f, 5.6f, 5f, 3.2f, 0, 4);
            var far2 = new[] { (-26f, 13f), (-28f, 0f), (-25f, -13f), (26f, 13f), (28f, 0f), (25f, -13f), (-21f, 24f), (21f, 24f), (0f, -27f), (-31f, 21f), (31f, 21f) };   // 뒷줄: 지붕만 보임
            int k = 0; foreach (var (x, z) in far2) { k++; UseAt(c + V(x, 0, z)); H(x, z, r.Range(5f, 6.4f), 5f, r.Range(2.9f, 4.2f), k % 4, (k * 3) % 5, 0, false); } Use(0);
        }

        // ───────── 북쪽 끝: 바위산에 박힌 던전 입구, 그 위로 옛 궁전의 탑

        void TownRock(Vector3 c, Rng r)
        {
            var gp = D.Center(D.gateCell) + V(0, 0, Dungeon.C * 0.5f); var m = props; m.ink = 0.05f; m.Push(gp);
            foreach (var (x, y, z, s) in new[] { (-4.4f, 0.8f, 2.2f, 2.7f), (4.5f, 0.7f, 2.3f, 2.6f), (-3.2f, 3.6f, 3.2f, 2.7f), (3.3f, 3.6f, 3.4f, 2.7f), (0f, 5.4f, 4.2f, 3.3f), (-7.4f, 0.2f, 4.6f, 3f), (7.6f, 0.2f, 4.8f, 3.1f), (0f, 2f, 5.4f, 5f), (-5.6f, 4.2f, 7.4f, 4f), (5.8f, 4f, 7.6f, 4.1f), (0f, 7.4f, 8.6f, 4.8f) })
            { m.col = Sh(r.Randf() < 0.5f ? T_ROCK : T_ROCK2, Vary(r, 0.05f)); m.Ball(V(x, y, z), V(s, s * 0.86f, s * 0.8f), 9, 0.16f, r.Range(0f, 9f)); }
            m.col = T_GRASS2; foreach (var (x, y, z, s) in new[] { (0f, 8.3f, 3.9f, 1.9f), (-3.4f, 5.7f, 3f, 1.5f), (3.6f, 5.7f, 3.2f, 1.5f), (-7.2f, 2.6f, 4.4f, 1.8f), (7.6f, 2.7f, 4.6f, 1.8f) }) m.Ball(V(x, y, z), V(s, 0.42f, s * 0.86f), 12, 0.1f, x);
            // 궁전 탑: 멀리 보랏빛 실루엣
            m.ink = 0.07f; var ts = G.C("8c7cc0"); foreach (var (x, z, h, w) in new[] { (0f, 16f, 21f, 3f), (-7f, 19f, 16f, 2.2f), (7f, 19f, 17.5f, 2.2f), (-12.5f, 23f, 12.5f, 1.9f), (12.5f, 23f, 12f, 1.9f) })
            {
                Lt(m, Sh(ts, Vary(r, 0.04f)), V(x, 0, z), 12, w * 1.1f, 0f, w, h * 0.5f, w * 0.96f, h - 0.5f, w * 1.25f, h, w * 1.25f, h + 0.9f, w * 1.1f, h + 0.9f); Lt(m, G.C("6a55b0"), V(x, h + 0.9f, z), 12, w * 1.36f, 0f, w * 0.8f, w * 1.2f, w * 0.34f, w * 2.4f, 0.02f, w * 3.6f);
                m.ink = 0f; m.glow = 0.6f; for (int i = -1; i <= 1; i++) Bl(m, T_LAMP, x + i * w * 0.5f, h - 2.2f - Mathf.Abs(i) * 1.6f, z - w * (i == 0 ? 0.97f : 0.84f), 0.26f, 0.5f, 0.1f, 10); m.glow = 0f; m.ink = 0.07f;
            }
            Lt(m, Sh(ts, 0.95f), V(0, 0, 24f), 16, 9f, 0f, 9f, 11f, 9.6f, 11.6f); m.col = G.C("7863bd"); m.Ball(V(0, 11.5f, 24f), V(9f, 7f, 9f), 20);
            m.Pop(); m.ink = 0.026f;
            foreach (float s in new[] { -1f, 1f }) { m.Push(gp + V(s * 3.3f, 0, -0.5f)); Brazier(m, Vector3.zero, 0.95f, r); Glow(m.World(UP * 1.6f), T_LAMP, 6f, 1.5f, true); m.Pop(); Solid(gp + V(s * 3.3f, 0.7f, -0.5f), V(0.9f, 1.4f, 0.9f), BARS_LAYER, "brazier"); }
        }

        // ───────── 나무 · 가로등 · 우물 · 좌판

        void Tree(Vector3 at, float s, Color c, Rng r)
        {
            var m = props; m.Push(at, r.Range(0f, 360f), s); m.ink = 0.035f; m.col = T_WOOD; m.Tube(MapMesh.Curve(4, Vector3.zero, V(0.1f, 1.1f, 0), V(-0.05f, 2.3f, 0.05f)), k => 0.3f * (1f - k * 0.45f), 9); m.sway = 0.03f; m.phase = r.Range(0f, 6f);
            foreach (var (x, y, z, q, k) in new[] { (0f, 3.5f, 0f, 1.35f, 1f), (-0.95f, 2.85f, 0.25f, 0.95f, 0.93f), (0.95f, 2.95f, -0.2f, 1f, 0.95f), (0.1f, 2.75f, 0.85f, 0.85f, 0.9f), (0.25f, 4.4f, -0.1f, 0.85f, 1.08f) }) { m.col = Sh(c, k); m.Ball(V(x, y, z), V(q, q * 0.88f, q), 12, 0.09f, x * 3f + y); }
            m.sway = 0f; m.phase = 0f; m.ink = 0.026f; m.Pop();
        }

        Vector3 LampPost(Vector3 at, float yaw, Rng r)
        {
            var m = props; m.Push(at, yaw); Lt(m, T_STONE2, Vector3.zero, 10, 0.34f, 0f, 0.32f, 0.2f, 0.2f, 0.28f); m.col = T_WOOD3; m.Rod(UP * 0.2f, UP * 3.3f, 0.085f, 8); m.Tube(MapMesh.Curve(5, UP * 3.1f, V(0, 3.62f, 0.2f), V(0, 3.5f, 0.72f)), k => 0.05f, 7); Lantern(m, V(0, 2.82f, 0.72f), 1.3f, T_LAMP);
            var w = m.World(V(0, 3.05f, 0.72f)); Glow(w, T_LAMP, 8f, 1.7f, true); Halo(w, 1.25f, T_LAMP, 0.42f); var top = m.World(UP * 3.3f); m.Pop(); Solid(at + UP * 1.5f, V(0.4f, 3f, 0.4f), BARS_LAYER, "lamp"); return top;
        }

        void TownThings(Vector3 c, Rng r)
        {
            var m = props; var st = styles[0];
            // 가로등 네 개를 잇는 깃발 줄
            var a = LampPost(c + V(-9.2f, 0, 6.6f), 125f, r); var b = LampPost(c + V(9.2f, 0, 6.6f), -125f, r); var e = LampPost(c + V(-9.6f, 0, -6.4f), 55f, r); var f = LampPost(c + V(9.6f, 0, -6.4f), -55f, r);
            Pennants(m, a, c + V(-13.8f, 4.1f, 2.2f), 0.35f, r); Pennants(m, b, c + V(13.8f, 4.1f, 2.2f), 0.35f, r); Pennants(m, a, c + V(-2.7f, 4.6f, 12.4f), 0.4f, r); Pennants(m, b, c + V(2.7f, 4.6f, 12.4f), 0.4f, r); Pennants(m, e, c + V(-14.6f, 3.6f, -4f), 0.3f, r); Pennants(m, f, c + V(14.6f, 3.6f, -4f), 0.3f, r);
            // 우물
            var wp = c + V(-7.4f, 0, -4.2f); m.Push(wp, 20f); m.ink = 0.03f; for (int i = 0; i < 2; i++) for (int k = 0; k < 9; k++) { float q = (k + i * 0.5f) * 0.698f; m.Push(V(Mathf.Cos(q) * 0.92f, 0.24f + i * 0.44f, Mathf.Sin(q) * 0.92f), -q * Mathf.Rad2Deg + 90f); m.col = Sh(k % 2 == 0 ? T_STONE : T_STONE2, Vary(r)); m.Box(Vector3.zero, V(0.66f, 0.44f, 0.36f), 0.07f, r, 0.02f); m.Pop(); }
            m.ink = 0f; m.col = G.C("4b6fb0"); m.Push(UP * 0.62f); m.Flat(MapMesh.Ngon(18, 0.8f, 0.8f), 0f); m.Pop(); m.ink = 0.03f; foreach (float x in new[] { -0.95f, 0.95f }) Bx(m, T_WOOD, x, 1.35f, 0, 0.17f, 2.3f, 0.17f, 0.04f); m.col = T_WOOD2; m.Rod(V(-1.05f, 1.9f, 0), V(1.05f, 1.9f, 0), 0.09f, 8); m.col = ROPE; m.Rod(V(0, 1.85f, 0), V(0, 1.25f, 0), 0.025f, 5); Lt(m, T_WOOD2, UP * 0.92f, 12, 0.17f, 0f, 0.21f, 0.34f);
            foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < 3; i++) { m.Push(V(0, 3f - i * 0.24f, s * (0.2f + i * 0.33f)), Quaternion.Euler(s * 36f, 0, 0)); m.col = Sh(T_ROOFS[0], i % 2 == 0 ? 1.03f : 0.93f); m.Box(Vector3.zero, V(2.5f, 0.12f, 0.48f), 0.04f); m.Pop(); }
            Blk(m, UP * 0.6f, V(2.1f, 1.2f, 2.1f)); m.ink = 0.026f; m.Pop();
            // 대장간 앞: 모루와 무기 거치대, 허수아비 / 주막 앞: 통과 탁자
            m.Push(c + V(12.2f, 0, 0.2f), -90f); WeaponRack2(m, r); m.Pop(); m.Push(c + V(11.4f, 0, 6f), -120f); Bx(m, T_WOOD3, 0, 0.3f, 0, 0.7f, 0.6f, 0.6f, 0.06f, r, 0.02f); m.col = G.C("57527a"); m.Slab(MapMesh.Pts(-0.3f, 0.6f, 0.3f, 0.6f, 0.16f, 0.74f, 0.16f, 0.86f, 0.62f, 0.98f, 0.62f, 1.1f, -0.42f, 1.1f, -0.42f, 0.98f, -0.16f, 0.86f, -0.16f, 0.74f), -0.17f, 0.17f, 0.03f); Blk(m, UP * 0.5f, V(1.1f, 1f, 0.7f)); m.Pop();
            Dummy(m, c + V(11.6f, 0, -3f), r); Solid(c + V(11.6f, 0.8f, -3f), V(0.7f, 1.6f, 0.7f), BARS_LAYER, "dummy");
            foreach (var (x, z, s) in new[] { (-12.2f, 6.4f, 1.05f), (-11.4f, 7.2f, 0.9f), (-12.4f, -0.4f, 1f) }) { Barrel2(m, c + V(x, 0, z), r, s); Solid(c + V(x, 0.5f, z), V(0.9f, 1f, 0.9f), BARS_LAYER, "barrel"); }
            foreach (var (x, z) in new[] { (-12.3f, 0.7f), (12.4f, -5.4f) }) { Crate2(m, c + V(x, 0, z), 0.85f, r.Range(-20f, 20f), r); Sack(m, c + V(x + 0.3f, 0, z - 0.9f), 0.9f, r); }
            Signpost(m, c + V(3.4f, 0, 9.6f), r, T_ROOFS[4]);
            // 나무: 꽃나무 두 그루가 눈에 띄고 나머지는 초록
            var pink = G.C("f08fa8"); var green = G.C("6fa862"); var teal = G.C("5c9a78");
            foreach (var (x, z, s, k) in new[] { (-14.4f, 11f, 1.15f, 1), (14.4f, 11f, 1.1f, 0), (-6.6f, 14.4f, 1f, 2), (7f, 14.4f, 0.95f, 0), (-15f, -9.6f, 1.15f, 0), (15f, -9.6f, 1.2f, 1), (-5f, -16.5f, 1f, 2), (5f, -16.5f, 1.05f, 0), (-22f, 9f, 1.3f, 0), (22f, 9f, 1.3f, 2), (-22.5f, -8f, 1.3f, 2), (22.5f, -8f, 1.3f, 0), (-17f, 20f, 1.4f, 0), (17f, 20f, 1.4f, 2), (0f, -21f, 1.2f, 1) })
            { UseAt(c + V(x, 0, z)); Tree(c + V(x, 0, z), s, k == 1 ? pink : k == 0 ? green : teal, r); } Use(0); m = props;
            // 낮은 울타리: 집 사이
            void Fence(Vector3 p, Vector3 q) { float len = (q - p).magnitude; int n = Mathf.Max(2, Mathf.RoundToInt(len / 0.62f)); var rot = Quaternion.LookRotation(Vector3.Cross((q - p).normalized, UP)); m.Push(p, rot); m.Pop(); for (int i = 0; i <= n; i++) { m.Push(Vector3.Lerp(p, q, i / (float)n), rot); m.col = Sh(G.C("e9d9c6"), Vary(r, 0.04f)); m.Slab(MapMesh.Pts(-0.11f, 0f, 0.11f, 0f, 0.11f, 0.78f, 0f, 0.94f, -0.11f, 0.78f), -0.04f, 0.04f, 0.015f); m.Pop(); } m.col = G.C("cdb9a8"); foreach (float y in new[] { 0.28f, 0.6f }) m.Rod(p + UP * y, q + UP * y, 0.045f, 6); }
            Fence(c + V(-8.6f, 0, -13.2f), c + V(-1.4f, 0, -13.8f)); Fence(c + V(1.4f, 0, -13.8f), c + V(8.6f, 0, -13.2f)); Fence(c + V(-15.2f, 0, 1.6f), c + V(-15.4f, 0, -0.9f)); Fence(c + V(15.2f, 0, 1.6f), c + V(15.4f, 0, -0.9f));
            // 먼 언덕
            far.ink = 0f; for (int i = 0; i < 16; i++) { float q = i * 0.393f + r.Range(-0.1f, 0.1f), R = r.Range(58f, 72f); far.mode = 0f; far.Push(c + V(Mathf.Cos(q) * R, -4f, Mathf.Sin(q) * R)); far.col = Sh(i % 2 == 0 ? T_GRASS3 : teal, 0.92f); far.Ball(Vector3.zero, V(r.Range(15f, 21f), r.Range(9f, 14f), 14f), 16); far.Pop(); } far.ink = 0.026f;
        }

        void WeaponRack2(MapMesh m, Rng r)
        {
            foreach (float x in new[] { -0.9f, 0.9f }) { Bx(m, T_WOOD, x, 0.62f, 0, 0.15f, 1.24f, 0.16f, 0.04f); Bx(m, T_WOOD, x, 0.07f, 0.05f, 0.2f, 0.14f, 0.7f, 0.04f); } Bx(m, T_WOOD2, 0, 1.08f, 0.02f, 2.1f, 0.14f, 0.15f, 0.03f); Bx(m, T_WOOD2, 0, 0.3f, 0.2f, 2.1f, 0.12f, 0.3f, 0.03f);
            for (int i = 0; i < 3; i++) { m.Push(V(-0.55f + i * 0.55f, 0.38f, 0.24f)); if (i == 1) Axe2(m, Vector3.zero, Quaternion.Euler(-11f, 0, 0), 1f); else Sword2(m, Vector3.zero, Quaternion.Euler(-11f, 0, 0), 1f, T_ROOFS[i]); m.Pop(); }
            Blk(m, UP * 0.7f, V(2.1f, 1.4f, 0.8f));
        }
    }
}
