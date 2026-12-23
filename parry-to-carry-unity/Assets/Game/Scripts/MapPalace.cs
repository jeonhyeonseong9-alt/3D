using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 돔 궁전의 방에 놓는 궁전 가구와 벽 장식(왕좌 · 파이프 오르간 · 마법 거울 · 벽 분수 · 천구의 · 색유리창 · 기둥 꼭지 · 아치 꽃장식).
    /// 벽에 붙는 물건은 z = 0이 벽면, 앞(+z)이 방 쪽.
    public partial class Level
    {
        static readonly Color[] PANES = { G.C("7ea6ff"), G.C("a78cff"), G.C("bfe0ff"), G.C("8f7cf6"), G.C("93c6ff") };

        /// 왕좌: 세 단 받침 + 뾰족한 등받이 + 양옆 촛대
        void Throne(MapMesh m, float w, Rng r, MapStyle st)
        {
            Bx(m, Sh(st.trim, 0.86f), 0, 0.1f, 1.0f, 3.0f, 0.22f, 2.0f, 0.06f, r, 0.015f); Bx(m, st.trim, 0, 0.3f, 0.84f, 2.3f, 0.22f, 1.6f, 0.06f, r, 0.015f); var vel = G.C("6a4fd8");
            Bx(m, st.cap, 0, 0.66f, 0.62f, 1.28f, 0.54f, 1.04f, 0.08f, r, 0.012f); Bx(m, vel, 0, 0.97f, 0.66f, 1.02f, 0.16f, 0.86f, 0.07f);
            m.Push(V(0, 0, 0.2f)); m.col = st.cap; m.Slab(MapMesh.Pts(-0.66f, 0.4f, 0.66f, 0.4f, 0.74f, 2.2f, 0.56f, 2.56f, 0.24f, 2.62f, 0f, 3.12f, -0.24f, 2.62f, -0.56f, 2.56f, -0.74f, 2.2f), -0.12f, 0.12f, 0.05f); m.col = vel; m.Slab(MapMesh.Pts(-0.5f, 0.9f, 0.5f, 0.9f, 0.56f, 2.1f, 0.36f, 2.36f, 0f, 2.6f, -0.36f, 2.36f, -0.56f, 2.1f), 0.1f, 0.18f, 0.03f);
            m.glow = 0.5f; m.col = ICE; m.Crystal(V(0, 2.62f, 0.14f), Quaternion.identity, 0.11f, 0.4f, 6, 0.4f, 0.3f); m.glow = 0f; m.ink = 0.014f; m.col = SILVER; for (int i = 0; i < 5; i++) m.Ball(V((i % 2 == 0 ? -0.2f : 0.2f) * (i == 4 ? 0f : 1f), 1.35f + (i / 2) * 0.42f, 0.19f), V(0.045f, 0.045f, 0.03f), 7); m.ink = 0.026f; m.Pop();
            foreach (float x in new[] { -1f, 1f }) { Bx(m, st.cap, x * 0.66f, 1.12f, 0.62f, 0.2f, 0.16f, 0.98f, 0.06f); Bx(m, st.trim, x * 0.66f, 0.9f, 1.02f, 0.18f, 0.4f, 0.18f, 0.05f); m.glow = 0.35f; Bl(m, LILAC, x * 0.66f, 1.3f, 1.04f, 0.13f, 0.13f, 0.13f, 10); m.glow = 0f; m.Push(V(x * 1.32f, 0.02f, 0.62f)); Candelabra(m, Vector3.zero, r); m.Pop(); }
            Glow(m.World(V(0, 2f, 1.6f)), AZURE, 5.5f, 1.3f); Blk(m, V(0, 0.7f, 0.9f), V(2.9f, 1.4f, 1.8f)); Blk(m, V(0, 1.5f, 0.25f), V(1.5f, 3f, 0.5f), true);
        }

        /// 파이프 오르간: 가운데가 높은 관들 + 건반
        void Organ(MapMesh m, float w, Rng r, MapStyle st)
        {
            float hw = Mathf.Min(w * 0.5f - 0.12f, 1.55f); Bx(m, WOODC, 0, 0.5f, 0.4f, hw * 2f, 1f, 0.72f, 0.05f, r, 0.01f); Bx(m, WOODB, 0, 1.04f, 0.4f, hw * 2f + 0.16f, 0.12f, 0.84f, 0.04f); int n = 11;
            for (int i = 0; i < n; i++)
            {
                float k = i / (n - 1f) * 2f - 1f, h = Mathf.Lerp(2.15f, 1.0f, Mathf.Pow(Mathf.Abs(k), 0.8f)) + (i % 2) * 0.12f, rad = hw / n * 0.86f; var c = i % 2 == 0 ? SILVER : G.C("8f9af0"); m.ink = 0.02f; m.col = c; m.Lathe(V(k * (hw - 0.16f), 1.08f, 0.3f), 12, new[] { rad * 0.5f, 0f, rad, 0.16f, rad, h, rad * 0.84f, h + 0.02f });
                m.ink = 0f; m.col = DARK; m.Push(V(k * (hw - 0.16f), 1.34f, 0.3f + rad * 0.86f)); m.Slab(MapMesh.Pts(-rad * 0.5f, 0f, rad * 0.5f, 0f, 0f, 0.16f), -0.01f, 0.03f, 0.005f); m.Pop();
            }
            m.ink = 0.02f; Bx(m, WOODA, 0, 0.84f, 0.92f, hw * 1.35f, 0.07f, 0.42f, 0.02f); m.ink = 0.008f; int keys = 14; for (int i = 0; i < keys; i++) { float x = (i + 0.5f) / keys * hw * 1.24f - hw * 0.62f; Bx(m, G.C("f3efff"), x, 0.9f, 0.95f, hw * 1.2f / keys, 0.05f, 0.3f, 0.008f); if (i % 7 != 2 && i % 7 != 6) Bx(m, DARK, x + hw * 0.62f / keys, 0.94f, 0.89f, hw * 0.6f / keys, 0.05f, 0.18f, 0.008f); }
            m.ink = 0.026f; Bx(m, WOODB, 0, 0.46f, 1.5f, 0.86f, 0.1f, 0.36f, 0.04f); foreach (float x in new[] { -0.34f, 0.34f }) Bx(m, WOODC, x, 0.22f, 1.5f, 0.09f, 0.44f, 0.28f, 0.02f); foreach (float x in new[] { -1f, 1f }) Candle2(m, V(x * (hw - 0.12f), 1.1f, 0.68f), 0.26f, r);
            Glow(m.World(V(0, 1.9f, 1.4f)), G.C("b0a4ff"), 4.5f, 1f); Blk(m, V(0, 1f, 0.55f), V(hw * 2f, 2f, 1.1f), true);
        }

        /// 마법 거울: 은테 두른 큰 타원, 안쪽이 물결처럼 푸르게 빛남
        void Mirror(MapMesh m, Rng r)
        {
            m.Push(V(0, 0, 0.42f), Quaternion.Euler(-5f, 0, 0)); m.col = SILVER; m.Push(V(0, 1.62f, 0)); m.Ring(Vector3.zero, Vector3.forward, 0.8f, 0.12f, 30, 1.5f); m.ink = 0f; m.glow = 0.55f; m.col = G.C("7fb0ff"); m.Slab(MapMesh.Ngon(28, 0.78f, 1.17f), -0.03f, 0.01f, 0.01f);
            m.col = G.C("a8a0ff"); m.Slab(MapMesh.Ngon(24, 0.58f, 0.9f, 0f, null, 0f, 0.05f, -0.06f), 0f, 0.018f, 0.004f); m.col = G.C("c4e6ff"); m.Slab(MapMesh.Ngon(20, 0.34f, 0.56f, 0f, null, 0f, -0.06f, 0.08f), 0f, 0.026f, 0.004f); m.glow = 0.9f; m.col = Color.white; m.Stroke(Vector3.forward, 0.045f, V(-0.5f, 0.42f, 0.035f), V(-0.36f, 0.78f, 0.035f)); m.Stroke(Vector3.forward, 0.04f, V(-0.36f, 0.3f, 0.035f), V(-0.26f, 0.56f, 0.035f)); m.glow = 0f; m.ink = 0.026f;
            m.glow = 0.4f; m.col = LILAC; m.Crystal(V(0, 1.2f, 0.02f), Quaternion.identity, 0.14f, 0.5f, 6, 0.36f, 0.3f); m.glow = 0f; m.col = SILVER; foreach (float x in new[] { -1f, 1f }) { m.Tube(MapMesh.Curve(4, V(x * 0.14f, 1.28f, 0), V(x * 0.42f, 1.42f, 0), V(x * 0.62f, 1.2f, 0), V(x * 0.46f, 1.12f, 0)), k => 0.06f, 7); m.Tube(MapMesh.Curve(3, V(x * 0.55f, -0.95f, 0), V(x * 0.8f, -1.35f, 0.06f), V(x * 0.62f, -1.62f, 0.2f)), k => 0.08f, 8); } m.Pop(); m.Pop();
            Glow(m.World(V(0, 1.6f, 1.4f)), AZURE, 5f, 1.4f); Blk(m, V(0, 1.4f, 0.42f), V(1.7f, 2.8f, 0.6f), true);
        }

        /// 초승달 도형(바깥 반지름 R)
        static Vector2[] Crescent(float R)
        {
            var c = new List<Vector2>(); for (int i = 0; i <= 14; i++) { float a = Mathf.Lerp(62f, 298f, i / 14f) * Mathf.Deg2Rad; c.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R); }
            for (int i = 1; i < 13; i++) { float a = Mathf.Lerp(263.8f, 96.2f, i / 13f) * Mathf.Deg2Rad; c.Add(new Vector2(0.565f + Mathf.Cos(a) * 0.887f, Mathf.Sin(a) * 0.887f) * R); }
            return c.ToArray();
        }

        /// 달 제단: 아치 벽감 속에 빛나는 초승달과 별, 앞에는 촛불과 수정을 올린 반원 단
        void MoonShrine(MapMesh m, Rng r, MapStyle st)
        {
            var arch = new List<Vector2> { new Vector2(-0.98f, 0f), new Vector2(0.98f, 0f), new Vector2(0.98f, 1.75f) }; for (int i = 1; i < 12; i++) { float a = Mathf.PI * i / 12f; arch.Add(new Vector2(Mathf.Cos(a) * 0.98f, 1.75f + Mathf.Sin(a) * 1.05f)); } arch.Add(new Vector2(-0.98f, 1.75f)); var inner = new Vector2[arch.Count]; for (int i = 0; i < inner.Length; i++) inner[i] = new Vector2(arch[i].x * 0.8f, 0.3f + arch[i].y * 0.84f);
            m.col = st.cap; m.Slab(arch.ToArray(), 0f, 0.26f, 0.06f); m.ink = 0.018f; m.col = Mix(st.wC, G.C("3d3fae"), 0.55f); m.Slab(inner, 0.2f, 0.29f, 0.02f);
            m.glow = 0.62f; m.col = G.C("dfe8ff"); m.Push(V(0.06f, 1.96f, 0.28f), Quaternion.Euler(0, 0, -26f), 0.92f); m.Slab(Crescent(0.46f), 0f, 0.12f, 0.03f); m.Pop();
            foreach (var (x, y, z) in new[] { (0.26f, 2.02f, 0.13f), (0.44f, 1.52f, 0.09f), (-0.46f, 1.34f, 0.08f), (0.1f, 1.2f, 0.06f) }) { m.Push(V(x, y, 0.28f)); m.col = x < 0f ? LILAC : ICE; m.Slab(MapMesh.Pts(0, z, z * 0.24f, z * 0.24f, z, 0, z * 0.24f, -z * 0.24f, 0, -z, -z * 0.24f, -z * 0.24f, -z, 0, -z * 0.24f, z * 0.24f), 0f, 0.05f, 0.01f); m.Pop(); }
            m.glow = 0f; m.ink = 0.026f; m.Push(V(0, 0, 0.12f), Quaternion.Euler(-90f, 0, 0));   // 반원 단 두 층(판을 눕힘: 위 = +z)
            for (int k = 0; k < 2; k++) { float rx = k == 0 ? 1.26f : 0.96f, rz = k == 0 ? 1.06f : 0.78f; var q = new List<Vector2>(); for (int i = 0; i <= 14; i++) { float a = Mathf.PI * i / 14f; q.Add(new Vector2(Mathf.Cos(a) * rx, -Mathf.Sin(a) * rz)); } m.col = k == 0 ? Sh(st.trim, 0.94f) : st.cap; m.Slab(q.ToArray(), k * 0.28f, k * 0.28f + 0.28f, 0.05f); }
            m.Pop(); CrystalCluster(m, V(-0.12f, 0.56f, 0.44f), 0.34f, ICE, r, 5); foreach (var (x, z, h) in new[] { (-0.56f, 0.4f, 0.34f), (-0.36f, 0.64f, 0.2f), (0.52f, 0.46f, 0.28f), (0.98f, 0.5f, 0.24f) }) Candle2(m, V(x, x > 0.9f ? 0.28f : 0.56f, z), h, r, 0.07f);
            Glow(m.World(V(0, 1.6f, 1.6f)), ICE, 5f, 1.2f); Blk(m, V(0, 0.5f, 0.6f), V(2.5f, 1f, 1.15f)); Blk(m, V(0, 1.4f, 0.14f), V(1.9f, 2.8f, 0.3f), true);
        }

        /// 망원경: 세 발 위에서 비스듬히 돔 하늘을 봄
        void Telescope(MapMesh m, Vector3 at, float s, Rng r)
        {
            m.Push(at, r.Range(-32f, 32f), s); m.ink = 0.022f; m.col = WOODC; for (int i = 0; i < 3; i++) { float a = i * 2.094f + 0.52f; m.Rod(V(Mathf.Cos(a) * 0.48f, 0f, Mathf.Sin(a) * 0.48f), UP * 1.04f, 0.042f, 7); } Lt(m, IRON_D, UP * 0.98f, 10, 0.1f, 0f, 0.13f, 0.06f, 0.07f, 0.24f);
            m.Push(UP * 1.28f, Quaternion.Euler(-36f, 0, 0)); m.col = G.C("8290ee"); m.Tube(new[] { V(0, 0, -0.6f), V(0, 0, 0.14f) }, k => 0.095f, 12); m.col = G.C("a3b0f8"); m.Tube(new[] { V(0, 0, 0.1f), V(0, 0, 0.86f) }, k => 0.145f, 12); m.col = SILVER; m.Ring(V(0, 0, 0.12f), Vector3.forward, 0.15f, 0.032f, 16); m.Ring(V(0, 0, 0.86f), Vector3.forward, 0.155f, 0.036f, 16); m.Ring(V(0, 0, -0.6f), Vector3.forward, 0.1f, 0.03f, 14);
            m.ink = 0f; m.glow = 0.6f; m.col = ICE; m.Ball(V(0, 0, 0.87f), V(0.125f, 0.125f, 0.04f), 12); m.glow = 0f; m.ink = 0.026f; m.Pop(); m.Pop(); Blk(m, at + UP * 0.7f * s, V(0.9f, 1.4f, 0.9f) * s);
        }

        /// 천구의: 기울어진 고리 셋 속에서 별이 빛남
        void Armillary(MapMesh m, Vector3 at, float s, Rng r)
        {
            m.Push(at, r.Range(0f, 360f), s); Lt(m, WOODC, Vector3.zero, 12, 0.44f, 0f, 0.42f, 0.09f, 0.14f, 0.2f, 0.09f, 0.62f, 0.16f, 0.74f); m.Push(UP * 1.42f); m.ink = 0.02f; m.col = SILVER; m.Ring(Vector3.zero, V(0.1f, 0.2f, 1f), 0.7f, 0.04f, 30); m.col = G.C("8f9af0"); m.Ring(Vector3.zero, V(0.35f, 1f, 0.1f), 0.62f, 0.035f, 28); m.col = SILVER; m.Ring(Vector3.zero, V(1f, 0.35f, 0.2f), 0.54f, 0.03f, 26); m.Rod(V(-0.2f, -0.72f, 0), V(0.2f, 0.72f, 0), 0.02f, 6);
            m.glow = 0.8f; m.col = G.C("d4ecff"); m.Ball(Vector3.zero, 0.17f, 12); m.glow = 0.5f; m.col = LILAC; m.Ball(V(0.44f, 0.12f, 0.36f), 0.06f, 8); m.col = AZURE; m.Ball(V(-0.5f, -0.1f, 0.3f), 0.05f, 8); m.glow = 0f; m.ink = 0.026f; m.Pop(); m.Pop();
            Glow(m.World(at + UP * 1.5f * s), ICE, 4.5f, 1.1f); Blk(m, at + UP * 1f * s, V(1.1f, 2f, 1.1f) * s);
        }

        /// 돌기둥 꼭지: 양파 모양 작은 돔 / 빛구슬. Pier 안에서 부름(기둥과 함께 걷힘)
        static void Finial(MapMesh m, float y, float s, MapStyle st, int kind)
        {
            m.col = Sh(st.trim, 0.96f); m.Lathe(UP * y, 14, new[] { 0.3f * s, 0f, 0.3f * s, 0.08f * s, 0.2f * s, 0.16f * s, 0.18f * s, 0.24f * s });
            if (kind == 0) { m.col = Mix(st.accent, st.wB, 0.42f); m.Lathe(UP * (y + 0.2f * s), 16, new[] { 0.19f * s, 0f, 0.31f * s, 0.14f * s, 0.33f * s, 0.28f * s, 0.25f * s, 0.46f * s, 0.1f * s, 0.64f * s, 0.035f * s, 0.8f * s, 0.012f * s, 0.98f * s }); m.col = SILVER; m.Ball(UP * (y + 1.04f * s), 0.06f * s, 8); }
            else { m.glow = 0.75f; m.col = kind == 1 ? G.C("bfe2ff") : G.C("d2b8ff"); m.Ball(UP * (y + 0.42f * s), 0.23f * s, 14); m.glow = 0f; m.col = SILVER; m.Ring(UP * (y + 0.42f * s), V(0.3f, 1f, 0.1f), 0.29f * s, 0.028f * s, 20); }
        }

        /// 방 어귀 아치 꼭대기의 장식: 수정과 양쪽으로 말린 덩굴 무늬
        static void Crest(MapMesh m, MapStyle st)
        {
            m.glow = 0.4f; m.col = st.accent; m.Crystal(V(0, 0.42f, 0), Quaternion.identity, 0.2f, 0.95f, 6, 0.36f, 0.4f); m.glow = 0f; m.col = SILVER; m.Lathe(UP * 0.3f, 12, new[] { 0.3f, 0f, 0.32f, 0.1f, 0.2f, 0.24f });
            foreach (float x in new[] { -1f, 1f }) { m.Tube(MapMesh.Curve(5, V(x * 0.22f, 0.42f, 0), V(x * 0.62f, 0.74f, 0), V(x * 1.02f, 0.5f, 0), V(x * 0.94f, 0.18f, 0), V(x * 0.74f, 0.3f, 0)), k => Mathf.Lerp(0.09f, 0.05f, k), 8); m.Ball(V(x * 0.74f, 0.32f, 0), 0.09f, 9); }
        }

        /// 색유리창: 납선 사이에 푸른빛 · 보랏빛 유리. 창 너머에서 빛이 드는 듯 은은하게 빛남
        void StainedGlass(Bay b, Hole h, Rng r)
        {
            var m = stone; var dx = b.s.Dir; var n = b.s.n; var o = b.At(0f) - n * WALL_T * 0.42f; float w = h.x1 - h.x0; m.ink = 0f;
            Vector2[] Strip(float xa, float xb, float ya, float yb)   // 창 모양으로 위를 잘라 낸 네모
            {
                float t0 = Mathf.Min(yb, h.Arch(xa) - 0.02f), t1 = Mathf.Min(yb, h.Arch(xb) - 0.02f), tm = Mathf.Min(yb, h.Arch((xa + xb) * 0.5f) - 0.02f); if (Mathf.Max(t0, Mathf.Max(t1, tm)) - ya < 0.03f) return null;
                return MapMesh.Pts(xa, ya, xb, ya, xb, Mathf.Max(t1, ya + 0.005f), (xa + xb) * 0.5f, Mathf.Max(tm, ya + 0.006f), xa, Mathf.Max(t0, ya + 0.005f));
            }
            void Pane(Vector2[] p, Color c, float g, float lift) { if (p == null) return; m.glow = g; m.col = c; m.Plate(o + n * lift, dx, UP, p, n); }
            m.back = 0.45f; var c0 = m.tag; const int N = 5; for (int i = 0; i < N; i++) Pane(Strip(h.x0 + w * i / N, h.x0 + w * (i + 1) / N, h.y0, 9f), G.C("3c3492"), 0f, 0f);
            int q = r.RangeI(0, 4), k = 0; float[] ys = { h.y0 + 0.03f, h.y0 + 0.42f, h.y0 + 0.8f, h.y0 + 1.16f, 9f };
            for (int j = 0; j < 4; j++) for (int i = 0; i < 3; i++) { float xa = h.x0 + 0.03f + (w - 0.06f) * i / 3f + 0.018f, xb = h.x0 + 0.03f + (w - 0.06f) * (i + 1) / 3f - 0.018f; Pane(Strip(xa, xb, ys[j] + 0.018f, ys[j + 1] - 0.018f), Sh(PANES[(q + k * 2 + (k++ % 3 == 0 ? 1 : 0)) % PANES.Length], Vary(r, 0.05f)), 0.42f, 0.012f); }
            float cy = h.y0 + 0.62f, cx = (h.x0 + h.x1) * 0.5f, e = Mathf.Min(w * 0.3f, 0.36f); Vector2[] Star(float s) => MapMesh.Pts(cx, cy + e * s, cx + e * 0.26f * s, cy + e * 0.26f * s, cx + e * s, cy, cx + e * 0.26f * s, cy - e * 0.26f * s, cx, cy - e * s, cx - e * 0.26f * s, cy - e * 0.26f * s, cx - e * s, cy, cx - e * 0.26f * s, cy + e * 0.26f * s);
            Pane(Star(1.16f), G.C("3c3492"), 0f, 0.02f); Pane(Star(1f), G.C("e6f3ff"), 0.6f, 0.028f); m.glow = 0f; m.ink = 0.03f; m.tag = c0;
            Glow(b.Mid + n * 0.7f + UP * 1.7f, r.Randf() < 0.5f ? AZURE : LILAC, 4.2f, 0.9f);
        }
    }
}
