using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 2스테이지 「태양신의 피라미드」의 조형물: 고양이 석상 · 상형문자 석판 · 오벨리스크 · 연꽃 화분 · 쏟아지는 모래 · 떠 있는 금장식.
    /// 색은 처음부터 모래 · 금 · 터키석 · 상아(보라 바탕을 바꿔 칠하는 Warm은 이미 따뜻한 색을 건드리지 않음). 첫 판이라 단순하게 두고 다듬어 갈 것.
    public partial class Level
    {
        static readonly Color S_STONE = G.C("d9ac6c"), S_DARK = G.C("a87b48"), S_IVORY = G.C("f4e6c4"), S_TEAL = G.C("45b0a6"), S_GOLD = G.C("ffc648"), S_SAND = G.C("e8c284"), S_BROWN = G.C("6e4a2a"), S_CLAY = G.C("c8643c"), S_PINK = G.C("ffb2bf");

        static (string id, float w)[] SandBig(string theme)
        {
            switch (theme)
            {
                case "tomb": return new[] { ("sarc", 3f), ("hiero", 2.3f), ("catS", 1.8f), ("urns", 2f), ("catS", 1.8f) };
                case "temple": return new[] { ("obelisk", 1.7f), ("hiero", 2.3f), ("obelisk", 1.7f), ("sandfall", 2.2f), ("catS", 1.8f) };
                case "cat": return new[] { ("catS", 1.8f), ("hiero", 2.3f), ("catS", 1.8f), ("lotusS", 1.8f), ("catS", 1.8f) };
                case "gold": return new[] { ("goldS", 2.4f), ("catG", 1.8f), ("goldS", 2.4f), ("urns", 2f), ("sarc", 3f) };
                case "scribe": return new[] { ("hiero", 2.3f), ("books", 2.4f), ("hiero", 2.3f), ("urns", 2f), ("catS", 1.8f) };
                case "lotus": return new[] { ("lotusS", 1.8f), ("sandfall", 2.2f), ("lotusS", 1.8f), ("obelisk", 1.7f), ("urns", 2f) };
                default: return new (string, float)[0];
            }
        }

        /// 벽에 붙는 큰 것(맡은 것이면 참)
        bool SandModule(MapMesh m, string id, float w, Rng r, MapStyle st)
        {
            switch (id)
            {
                case "catS": CatStatue(m, V(0, 0, 0.85f), r.Range(-8f, 8f), 1.12f, r.Randf() < 0.3f ? G.C("5c6a70") : S_STONE, r); Blk(m, V(0, 1.2f, 0.8f), V(1.4f, 2.4f, 1.5f), true); return true;
                case "catG": CatStatue(m, V(0, 0, 0.85f), r.Range(-8f, 8f), 1.05f, S_GOLD, r); Blk(m, V(0, 1.2f, 0.8f), V(1.4f, 2.4f, 1.5f), true); Glow(m.World(V(0, 1.6f, 1.8f)), S_GOLD, 4.5f, 0.9f); return true;
                case "hiero": HieroSlab(m, Mathf.Min(w - 0.3f, 2.7f), 2.55f, 3, 4, r); Blk(m, V(0, 1.2f, 0.2f), V(Mathf.Min(w - 0.3f, 2.7f), 2.4f, 0.5f), true); return true;
                case "obelisk": Obelisk(m, V(0, 0, 0.75f), 1f, r); Blk(m, V(0, 1.4f, 0.75f), V(1.1f, 2.8f, 1.1f), true); return true;
                case "lotusS": LotusPot(m, V(-0.1f, 0, 0.7f), 1.35f, r); LotusPot(m, V(0.75f, 0, 0.6f), 0.8f, r); Blk(m, V(0.2f, 0.6f, 0.65f), V(1.8f, 1.2f, 1.1f)); return true;
                case "goldS":
                    GoldHeap(m, V(0, 0, 0.75f), 1.15f, 0.8f, r); Urn(m, V(1.05f, 0, 0.45f), 1.05f, S_TEAL, S_GOLD, r); Urn(m, V(-1.1f, 0, 0.45f), 0.8f, S_CLAY, S_GOLD, r);
                    Blk(m, V(0, 0.4f, 0.65f), V(2.3f, 0.8f, 1.3f)); Glow(m.World(V(0, 1.3f, 1.4f)), S_GOLD, 5f, 1.1f); return true;
                case "sandfall": SandFall(m, r); Blk(m, V(0, 0.3f, 0.6f), V(1.6f, 0.6f, 1.1f)); return true;
            }
            return false;
        }

        /// 앉은 고양이 석상(받침까지 약 2.1m). 앞 = +z
        static void CatStatue(MapMesh m, Vector3 at, float yaw, float s, Color c, Rng r, float ink = 0.03f, bool foot = true)
        {
            m.Push(at, yaw, s); m.ink = ink;
            if (foot) { Bx(m, S_IVORY, 0, 0.12f, 0, 1.2f, 0.24f, 1.3f, 0.05f, r, 0.012f); Bx(m, S_TEAL, 0, 0.31f, 0, 1.0f, 0.14f, 1.1f, 0.04f); }
            m.Push(UP * (foot ? 0.38f : 0f));
            m.col = c; m.Push(V(0, 0, -0.12f), Quaternion.Euler(5f, 0, 0)); m.Lathe(Vector3.zero, 18, new[] { 0.42f, 0f, 0.48f, 0.16f, 0.45f, 0.42f, 0.35f, 0.76f, 0.26f, 1.02f, 0.2f, 1.18f }); m.Pop();
            foreach (float x in new[] { -1f, 1f })
            {
                m.col = c; m.Ball(V(x * 0.32f, 0.22f, -0.02f), V(0.2f, 0.27f, 0.34f), 12); m.Tube(MapMesh.Curve(4, V(x * 0.14f, 0.86f, 0.14f), V(x * 0.15f, 0.46f, 0.29f), V(x * 0.15f, 0.07f, 0.32f)), k => Mathf.Lerp(0.12f, 0.09f, k), 8); m.Ball(V(x * 0.15f, 0.07f, 0.4f), V(0.11f, 0.08f, 0.15f), 9);
                m.Push(V(x * 0.19f, 1.5f, -0.02f), Quaternion.Euler(-6f, 0, x * -10f)); m.Lathe(Vector3.zero, 9, new[] { 0.13f, 0f, 0.1f, 0.15f, 0.012f, 0.38f }, 0f, 0, 0.55f); m.Pop();
            }
            m.col = c; m.Tube(MapMesh.Curve(6, V(0.05f, 0.1f, -0.56f), V(0.5f, 0.08f, -0.42f), V(0.6f, 0.08f, 0.08f), V(0.42f, 0.09f, 0.42f)), k => Mathf.Lerp(0.085f, 0.06f, k), 8);
            m.Ball(V(0, 1.36f, 0.06f), V(0.34f, 0.28f, 0.3f), 16); m.Ball(V(0, 1.27f, 0.33f), V(0.13f, 0.09f, 0.09f), 10);
            m.col = S_GOLD; m.Ring(V(0, 1.03f, 0.0f), V(0, 1f, 0.22f).normalized, 0.27f, 0.06f, 18); m.Ball(V(0, 0.9f, 0.29f), V(0.09f, 0.11f, 0.05f), 10);
            m.ink = 0f; m.glow = 0.75f; m.col = G.C("7ff0e2"); foreach (float x in new[] { -1f, 1f }) { m.Push(V(x * 0.14f, 1.41f, 0.315f), Quaternion.Euler(0, x * 22f, x * 14f)); m.Ball(Vector3.zero, V(0.075f, 0.045f, 0.025f), 9); m.Pop(); } m.glow = 0f;
            m.col = S_BROWN; m.Ball(V(0, 1.31f, 0.415f), V(0.035f, 0.025f, 0.02f), 7);
            m.ink = 0.026f; m.Pop(); m.Pop();
        }

        /// 그림 글자 하나(해 · 눈 · 앙크 · 물결 · 고양이 · 풍뎅이). at = 가운데, 앞 = +z
        static void Glyph(MapMesh m, Vector3 at, float s, int kind, Color c)
        {
            m.Push(at, Quaternion.identity, s); float ik = m.ink; m.ink = 0f; m.col = c; var F = Vector3.forward;
            Vector3[] Arc(float ox, float oy, float rx, float ry, float a0, float a1, int n) { var o = new Vector3[n + 1]; for (int i = 0; i <= n; i++) { float a = Mathf.Lerp(a0, a1, i / (float)n) * Mathf.Deg2Rad; o[i] = V(ox + Mathf.Cos(a) * rx, oy + Mathf.Sin(a) * ry, 0); } return o; }
            switch (kind)
            {
                case 0: m.Ball(Vector3.zero, V(0.2f, 0.2f, 0.05f), 14); for (int i = 0; i < 8; i++) { float a = i * 0.7854f; m.Stroke(F, 0.11f, V(Mathf.Cos(a) * 0.27f, Mathf.Sin(a) * 0.27f, 0), V(Mathf.Cos(a) * 0.36f, Mathf.Sin(a) * 0.36f, 0), V(Mathf.Cos(a) * 0.45f, Mathf.Sin(a) * 0.45f, 0)); } break;
                case 1: m.Stroke(F, 0.13f, Arc(0, -0.16f, 0.46f, 0.36f, 160f, 20f, 8)); m.Stroke(F, 0.11f, Arc(0, 0.16f, 0.46f, 0.32f, 200f, 340f, 8)); m.Ball(V(0, 0.01f, 0), V(0.12f, 0.12f, 0.04f), 10); m.Stroke(F, 0.12f, V(-0.05f, -0.15f, 0), V(-0.1f, -0.32f, 0), V(-0.28f, -0.42f, 0)); break;
                case 2: m.Stroke(F, 0.14f, Arc(0, 0.22f, 0.15f, 0.2f, -90f, 270f, 14)); m.Stroke(F, 0.16f, V(0, 0.05f, 0), V(0, -0.2f, 0), V(0, -0.46f, 0)); m.Stroke(F, 0.16f, V(-0.28f, -0.03f, 0), V(0, -0.03f, 0), V(0.28f, -0.03f, 0)); break;
                case 3: for (int k = 0; k < 3; k++) { var p = new Vector3[9]; for (int i = 0; i < 9; i++) p[i] = V(-0.44f + i * 0.11f, 0.24f - k * 0.24f + (i % 2 == 0 ? -0.05f : 0.05f), 0); m.Stroke(F, 0.12f, p); } break;
                case 4: m.Ball(V(0, -0.06f, 0), V(0.3f, 0.25f, 0.04f), 14); foreach (float x in new[] { -1f, 1f }) m.Slab(MapMesh.Pts(x * 0.06f, 0.1f, x * 0.29f, 0f, x * 0.27f, 0.38f), -0.02f, 0.03f, 0.01f); m.col = S_IVORY; foreach (float x in new[] { -1f, 1f }) m.Ball(V(x * 0.12f, -0.03f, 0.04f), V(0.05f, 0.06f, 0.02f), 8); break;
                default: m.Ball(V(0, -0.06f, 0), V(0.22f, 0.28f, 0.05f), 14); m.Ball(V(0, 0.28f, 0), V(0.12f, 0.1f, 0.04f), 10); foreach (float x in new[] { -1f, 1f }) for (int k = 0; k < 3; k++) m.Stroke(F, 0.09f, V(x * 0.2f, 0.1f - k * 0.17f, 0), V(x * 0.34f, 0.15f - k * 0.17f, 0), V(x * 0.43f, 0.03f - k * 0.17f, 0)); m.col = S_IVORY; m.Stroke(F, 0.05f, V(0, 0.18f, 0.055f), V(0, -0.05f, 0.06f), V(0, -0.32f, 0.045f)); break;
            }
            m.ink = ik; m.Pop();
        }

        static Color GlyphCol(Rng r) { float q = r.Randf(); return q < 0.45f ? S_BROWN : q < 0.75f ? G.C("2c8e86") : S_CLAY; }

        /// 상형문자 석판: 상아색 판에 그림 글자 cols × rows
        void HieroSlab(MapMesh m, float w, float h, int cols, int rows, Rng r)
        {
            float hw = w * 0.5f; Bx(m, S_DARK, 0, 0.14f, 0.16f, w + 0.18f, 0.28f, 0.34f, 0.05f, r, 0.012f);
            m.col = S_TEAL; m.Slab(MapMesh.Pts(-hw, 0.26f, hw, 0.26f, hw, h - 0.3f, hw * 0.72f, h, -hw * 0.72f, h, -hw, h - 0.3f), 0.02f, 0.2f, 0.05f);
            m.col = S_IVORY; m.Slab(MapMesh.Pts(-hw + 0.14f, 0.36f, hw - 0.14f, 0.36f, hw - 0.14f, h - 0.36f, hw * 0.66f, h - 0.13f, -hw * 0.66f, h - 0.13f, -hw + 0.14f, h - 0.36f), 0.1f, 0.26f, 0.04f);
            float cw = (w - 0.4f) / cols, ch = (h - 0.72f) / rows; int k0 = r.RangeI(0, 5);
            for (int y = 0; y < rows; y++) for (int x = 0; x < cols; x++) Glyph(m, V(-hw + 0.2f + (x + 0.5f) * cw, 0.46f + (y + 0.5f) * ch, 0.275f), Mathf.Min(cw, ch) * 0.92f, (k0 + x * 2 + y * 3 + (r.Randf() < 0.3f ? 1 : 0)) % 6, GlyphCol(r));
        }

        /// 오벨리스크(약 3.1m)
        static void Obelisk(MapMesh m, Vector3 at, float s, Rng r, float ink = 0.03f)
        {
            m.Push(at, 0f, s); m.ink = ink; Bx(m, S_IVORY, 0, 0.14f, 0, 1.1f, 0.28f, 1.1f, 0.05f, r, 0.012f); Bx(m, S_DARK, 0, 0.36f, 0, 0.86f, 0.18f, 0.86f, 0.04f);
            Bx(m, S_STONE, 0, 1.5f, 0, 0.66f, 2.1f, 0.66f, 0.05f, r, 0.01f, 0.26f); m.Push(UP * 2.54f, 45f); m.col = S_GOLD; m.glow = 0.12f; m.Lathe(Vector3.zero, 4, new[] { 0.36f, 0f, 0.012f, 0.5f }); m.glow = 0f; m.Pop();
            for (int i = 0; i < 4; i++) { float y = 0.78f + i * 0.44f; m.Push(V(0, y, 0.345f - (y - 0.45f) * 0.042f), Quaternion.identity); Glyph(m, Vector3.zero, 0.36f, r.RangeI(0, 5), GlyphCol(r)); m.Pop(); }
            m.ink = 0.026f; m.Pop();
        }

        /// 연꽃 화분
        void LotusPot(MapMesh m, Vector3 at, float s, Rng r)
        {
            m.Push(at, r.Range(0f, 360f), s); m.col = S_TEAL; m.Lathe(Vector3.zero, 16, new[] { 0.2f, 0f, 0.24f, 0.05f, 0.36f, 0.26f, 0.38f, 0.42f, 0.34f, 0.5f, 0.38f, 0.56f }); m.ink = 0f; Lt(m, S_GOLD, UP * 0.3f, 16, 0.375f, 0f, 0.385f, 0.02f, 0.39f, 0.08f, 0.385f, 0.1f); Lt(m, S_BROWN, UP * 0.545f, 14, 0.33f, 0f, 0.33f, 0.02f); m.ink = 0.022f;
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.09f + 0.4f, h = 0.95f + 0.22f * i; var tip = V(Mathf.Cos(a) * 0.24f, h, Mathf.Sin(a) * 0.24f); m.col = G.C("5f9a5c"); m.Tube(MapMesh.Curve(4, V(Mathf.Cos(a) * 0.08f, 0.54f, Mathf.Sin(a) * 0.08f), V(Mathf.Cos(a) * 0.12f, 0.75f, Mathf.Sin(a) * 0.12f), tip), k => 0.035f, 6);
                m.Push(tip); for (int k = 0; k < 9; k++) { bool inr = k >= 5; m.Push(Vector3.zero, Quaternion.Euler(0, (inr ? 45f : 0f) + k * (inr ? 90f : 72f), 0) * Quaternion.Euler(inr ? 16f : 46f, 0, 0)); m.col = inr ? G.C("fff0ee") : S_PINK; m.Ball(UP * 0.14f, V(0.065f, 0.17f, 0.035f), 8); m.Pop(); } Bl(m, S_GOLD, 0, 0.07f, 0, 0.06f, 0.06f, 0.06f, 8); m.Pop();
            }
            m.col = G.C("6fae66"); for (int i = 0; i < 3; i++) { float a = i * 2.09f + 1.4f; m.Push(V(Mathf.Cos(a) * 0.3f, 0.62f, Mathf.Sin(a) * 0.3f), Quaternion.Euler(Mathf.Sin(a) * 14f, 0, -Mathf.Cos(a) * 14f)); m.Ball(Vector3.zero, V(0.22f, 0.035f, 0.2f), 12); m.Pop(); }
            m.ink = 0.026f; m.Pop();
        }

        /// 벽 틈에서 쏟아지는 모래와 모래 더미
        void SandFall(MapMesh m, Rng r)
        {
            Bx(m, S_IVORY, 0, 2.86f, 0.1f, 1.0f, 0.62f, 0.26f, 0.06f, r, 0.015f); m.ink = 0f; Bx(m, S_BROWN, 0, 2.84f, 0.24f, 0.62f, 0.32f, 0.03f, 0.01f); m.ink = 0.02f;
            m.glow = 0.1f; m.col = S_SAND; m.sway = 0.03f; m.phase = r.Range(0f, 6f); m.Tube(MapMesh.Curve(5, V(0, 2.8f, 0.2f), V(0, 2.62f, 0.52f), V(0, 1.5f, 0.66f), V(0, 0.3f, 0.68f)), k => Mathf.Lerp(0.2f, 0.13f, k) + 0.02f * Mathf.Sin(k * 20f), 9); m.sway = 0f; m.phase = 0f; m.glow = 0f; m.ink = 0.026f;
            SandPile(m, V(0, 0, 0.66f), 1f, r);
        }
        static void SandPile(MapMesh m, Vector3 at, float s, Rng r)
        {
            m.Push(at, r.Range(0f, 360f), s); m.col = S_SAND; m.Lathe(Vector3.zero, 20, new[] { 1.0f, 0f, 0.84f, 0.09f, 0.5f, 0.3f, 0.2f, 0.47f, 0.02f, 0.52f }, 0.05f, 5); m.col = Sh(S_SAND, 0.9f); for (int i = 0; i < 4; i++) { float a = i * 1.7f; m.Ball(V(Mathf.Cos(a) * 1.02f, 0.02f, Mathf.Sin(a) * 1.02f), V(0.12f, 0.06f, 0.1f), 7); } m.Pop();
        }

        /// 떠 있는 금장식: 앙크 · 해 원반 · 고리
        void GoldFloat(Vector3 p, Rng r)
        {
            var m = props; m.mode = 2f; m.sway = 0.14f; m.phase = r.Range(0f, 6f); m.Push(p, r.Range(0f, 360f), r.Range(0.9f, 1.3f)); m.ink = 0.024f; m.glow = 0.16f; m.col = S_GOLD; int k = r.RangeI(0, 2);
            if (k == 0) { m.Ring(V(0, 0.42f, 0), Vector3.forward, 0.22f, 0.07f, 18); m.Box(V(0, -0.14f, 0), V(0.15f, 0.62f, 0.13f), 0.04f); m.Box(V(0, 0.12f, 0), V(0.6f, 0.15f, 0.13f), 0.04f); }
            else if (k == 1) { m.Push(Vector3.zero, Quaternion.Euler(90f, 0, 0)); m.Lathe(UP * -0.05f, 20, new[] { 0.34f, 0f, 0.38f, 0.05f, 0.34f, 0.1f }); m.Pop(); for (int i = 0; i < 8; i++) { float a = i * 0.7854f; m.Box(V(Mathf.Cos(a) * 0.52f, Mathf.Sin(a) * 0.52f, 0), V(0.2f, 0.09f, 0.08f), Quaternion.Euler(0, 0, a * Mathf.Rad2Deg), 0.03f); } }
            else { m.Ring(Vector3.zero, V(0.2f, 1f, 0.1f).normalized, 0.44f, 0.07f, 22); m.col = S_TEAL; m.Ball(Vector3.zero, 0.17f, 12); }
            m.glow = 0f; m.Pop(); m.mode = 0f; m.sway = 0f; m.phase = 0f; m.ink = 0.026f; Halo(p, 0.95f, S_GOLD, 0.10f, false, true);
        }

        /// 낭떠러지에서 솟아 섬을 바라보는 큰 고양이 석상(약 12m)
        void GiantCat(MapMesh m, Vector3 p, float yaw, Rng r)
        {
            float tilt = r.Randf() < 0.3f ? r.Range(-7f, 7f) : 0f; m.Push(V(p.x, SAND_Y - 0.5f, p.z), Quaternion.Euler(0f, yaw + r.Range(-6f, 6f), tilt)); m.ink = 0.05f; Bx(m, S_IVORY, 0, 0.8f, 0, 6.4f, 1.6f, 7f, 0.16f, r, 0.03f); Bx(m, S_TEAL, 0, 1.75f, 0, 5.5f, 0.5f, 6f, 0.1f);
            for (int i = 0; i < 5; i++) { m.Push(V(-2.4f + i * 1.2f, 0.95f, 3.52f)); Glyph(m, Vector3.zero, 0.95f, r.RangeI(0, 5), GlyphCol(r)); m.Pop(); }
            CatStatue(m, UP * 2f, 0f, 5.2f, r.Randf() < 0.3f ? G.C("60707a") : S_STONE, r, 0.05f, false); m.ink = 0.026f; m.Pop(); Mound(m, p + Quaternion.Euler(0, yaw, 0) * V(r.Range(-2f, 2f), 0, -1f), 6.2f, r);
        }

        /// 돔에서 안개 바다로 길게 떨어지는 모래 줄기
        void SandStream(MapMesh m, Vector3 p, Rng r)
        {
            float top = DomeY(p) - 1f; m.ink = 0f; m.glow = 0.22f; m.col = S_SAND; m.sway = 0.05f; m.phase = r.Range(0f, 6f); var q = new Vector3[8]; for (int i = 0; i < 8; i++) q[i] = V(p.x, Mathf.Lerp(top, SAND_Y + 0.5f, i / 7f), p.z); float w = r.Range(0.18f, 0.32f); m.Tube(q, k => w * (1f + 0.25f * Mathf.Sin(k * 17f)), 7); m.sway = 0f; m.phase = 0f; m.glow = 0f; m.ink = 0.026f; Mound(m, p, 2.4f, r);
        }

        /// 바위섬의 볼거리(맡은 것이면 참): 큰 오벨리스크 · 작은 피라미드
        bool SandLandmark(MapMesh m, string id, Vector3 at, Vector3 look, Rng r)
        {
            if (id == "columns") { var sd = Vector3.Cross(UP, G.Flat(look).normalized); foreach (float x in new[] { -4.2f, 0f, 4.2f }) PapyrusColumn(far, at + sd * x, 1.2f, r); return true; }   // 나란히 선 기둥 셋
            if (id == "obelisk") { Obelisk(m, UP * -0.5f, 3.6f, r, 0.05f); for (int i = 0; i < 3; i++) { float a = i * 2.1f + 0.5f; Marble(m, V(Mathf.Cos(a) * 2.5f, 0, Mathf.Sin(a) * 2.2f), r.Range(0.5f, 0.8f), r); } return true; }
            if (id == "pyramid")
            {
                for (int i = 0; i < 6; i++) { float w = 5.4f - i * 0.86f; Bx(m, Sh(i % 2 == 0 ? S_STONE : S_DARK, 1f), 0, 0.35f + i * 0.72f, 0, w, 0.74f, w, 0.07f, r, 0.03f); }
                m.Push(UP * 4.3f, 45f); m.col = S_GOLD; m.glow = 0.15f; m.Lathe(Vector3.zero, 4, new[] { 0.85f, 0f, 0.02f, 1.1f }); m.glow = 0f; m.Pop(); return true;
            }
            return false;
        }

        /// 구석과 벽가의 작은 것
        void SandFiller(MapMesh m, MapStyle st, int kind, Rng r)
        {
            switch (st.id == "lotus" ? kind == 1 ? 4 : kind : st.id == "gold" ? kind == 3 ? 5 : kind : kind)
            {
                case 0: Urn(m, V(-0.15f, 0, 0), 1.1f, S_CLAY, S_GOLD, r); Urn(m, V(0.5f, 0, 0.08f), 0.78f, S_TEAL, S_IVORY, r); Blk(m, V(0.1f, 0.45f, 0), V(1.2f, 0.9f, 0.8f)); break;
                case 1: CatStatue(m, V(0, 0, -0.05f), r.Range(-14f, 14f), 0.6f, r.Randf() < 0.4f ? S_GOLD : S_STONE, r); Blk(m, UP * 0.6f, V(0.75f, 1.2f, 0.8f)); break;
                case 2: SandPile(m, Vector3.zero, 0.75f, r); if (r.Randf() < 0.6f) { m.Push(V(0.1f, 0.26f, 0.12f), Quaternion.Euler(24f, 0, 20f)); Urn(m, Vector3.zero, 0.6f, S_CLAY, S_IVORY, r); m.Pop(); } break;
                case 3: Crate2(m, Vector3.zero, 0.75f, r.Range(-18f, 18f), r); for (int i = 0; i < 5; i++) Coin(m, V(r.Range(-0.25f, 0.25f), 0.77f + i * 0.005f, r.Range(-0.2f, 0.2f)), Quaternion.Euler(r.Range(-8f, 8f), 0, r.Range(-8f, 8f)), 1.1f); Blk(m, UP * 0.4f, V(0.85f, 0.8f, 0.85f)); break;
                case 4: LotusPot(m, Vector3.zero, 0.95f, r); Blk(m, UP * 0.4f, V(0.8f, 0.8f, 0.8f)); break;
                default: GoldHeap(m, Vector3.zero, 0.7f, 0.5f, r); Blk(m, UP * 0.2f, V(1.2f, 0.4f, 1f)); break;
            }
        }
    }
}
