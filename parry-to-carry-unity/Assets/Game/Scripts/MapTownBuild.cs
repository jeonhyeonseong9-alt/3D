using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 마을 건물. 모두 「앞 = +z」로 지어 Lot으로 자리 · 방향을 잡음. 벽 · 지붕 · 창 · 차양 · 간판을 조립해 크기와 쓰임이 다른 집을 만듦
    public partial class Level
    {
        // ───────── 부품

        void Pane(MapMesh m, float x, float y, float z, float w, float h, Color frame, bool lit = true)
        {
            float ik = m.ink; m.ink = 0.02f; Bx(m, frame, x, y, z, w + 0.2f, h + 0.2f, 0.12f, 0.03f); m.ink = 0f; m.glow = lit ? 0.62f : 0.05f; Bx(m, lit ? T_LAMP : G.C("7f8fc0"), x, y, z + 0.055f, w, h, 0.05f, 0.01f); m.glow = 0f;
            Bx(m, frame, x, y, z + 0.09f, 0.06f, h, 0.04f, 0.01f); Bx(m, frame, x, y, z + 0.09f, w, 0.06f, 0.04f, 0.01f); m.ink = ik;
        }
        /// 창 한 줄: n개, 폭 span에 고르게. 덧창 · 꽃상자
        void Panes(MapMesh m, int n, float span, float y, float z, float w, float h, Color frame, Rng r, Color? shutter = null, bool box = false)
        {
            for (int i = 0; i < n; i++)
            {
                float x = n == 1 ? 0f : (i / (n - 1f) - 0.5f) * span; Pane(m, x, y, z, w, h, frame, r.Randf() < 0.8f);
                if (shutter is Color s) foreach (float k in new[] { -1f, 1f }) Bx(m, s, x + k * (w * 0.5f + 0.3f), y, z + 0.03f, 0.34f, h + 0.16f, 0.08f, 0.03f);
                if (box) { Bx(m, T_WOOD, x, y - h * 0.5f - 0.2f, z + 0.2f, w + 0.3f, 0.22f, 0.3f, 0.04f); for (int j = 0; j < 3; j++) Bloom(m, V(x + (j - 1) * w * 0.36f, y - h * 0.5f - 0.12f, z + 0.22f), Pick(r, T_PETAL), r, 0.8f); }
            }
        }
        void Door(MapMesh m, float x, float z, float hw, float top, Color leaf, Color frame, Rng r, bool step = true)
        {
            m.col = frame; m.Slab(Arch(x, 0.5f, hw + 0.16f, top + 0.12f), z, z + 0.12f, 0.03f); m.col = leaf; m.Slab(Arch(x, 0.5f, hw, top), z + 0.05f, z + 0.17f, 0.02f); float ik = m.ink; m.ink = 0f;
            int n = hw > 0.8f ? 5 : 3; for (int i = 1; i < n; i++) Bx(m, Sh(leaf, 0.7f), x + (i / (float)n - 0.5f) * hw * 2f, top * 0.55f, z + 0.175f, 0.035f, top * 0.85f, 0.02f, 0.004f);
            m.ink = 0.02f; if (hw > 0.8f) foreach (float s in new[] { -0.14f, 0.14f }) Bl(m, G.C("ffcf5a"), x + s, 1.3f, z + 0.21f, 0.06f, 0.06f, 0.06f, 8); else Bl(m, G.C("ffcf5a"), x + hw * 0.66f, 1.35f, z + 0.21f, 0.06f, 0.06f, 0.06f, 8); m.ink = ik;
            if (step) Bx(m, T_STONE3, x, 0.14f, z + 0.5f, hw * 2f + 0.5f, 0.28f, 0.9f, 0.07f, r, 0.02f);
        }
        static Vector2[] Arch(float x, float y, float hw, float top)
        {
            var p = new List<Vector2> { new Vector2(x - hw, y - 0.3f), new Vector2(x + hw, y - 0.3f) }; for (int i = 0; i <= 8; i++) { float a = Mathf.PI * i / 8f; p.Add(new Vector2(x + Mathf.Cos(a) * hw, top + Mathf.Sin(a) * hw * 0.72f)); } return p.ToArray();
        }

        const int TIMBER = 0, BRICK = 1, STONE = 2, PLAIN = 3;
        /// 벽 한 층. mat: 뼈대나무 회벽 / 벽돌 / 돌 / 회벽
        void Walls(MapMesh m, float w, float d, float y, float h, Color c, int mat, Rng r, Color beam)
        {
            float hw = w * 0.5f, hd = d * 0.5f, ik = m.ink; if (mat != PLAIN) m.ink = 0f; Bx(m, c, 0, y + h * 0.5f, 0, w, h, d, 0.05f); m.ink = ik;   // 모서리는 뼈대나무 · 귀돌이 테두리를 맡음(겹친 선이 점선처럼 보이지 않게)
            // 옆벽: 가운데 창 하나와 가로대
            if (h > 2f && h < 3.3f && d > 4f) foreach (float s in new[] { -1f, 1f }) { m.Push(V(s * hw, 0, 0), s * 90f); if (mat == TIMBER) { Bx(m, beam, 0, y + h * 0.28f, 0.03f, d, 0.14f, 0.1f, 0.03f); foreach (float q in new[] { -1f, 1f }) Bx(m, beam, q * d * 0.22f, y + h * 0.5f, 0.03f, 0.14f, h, 0.1f, 0.03f); } Pane(m, 0, y + h * 0.58f, 0.04f, 0.85f, 0.95f, beam, r.Randf() < 0.75f); m.Pop(); }
            if (mat == TIMBER)
            {
                foreach (float x in new[] { -1f, 1f }) { foreach (float z in new[] { -1f, 1f }) Bx(m, beam, x * hw, y + h * 0.5f, z * hd, 0.24f, h, 0.24f, 0.04f, r, 0.01f); m.col = beam; m.Box(V(x * (hw - 0.55f), y + h * 0.5f, hd + 0.02f), V(0.14f, h * 0.98f, 0.08f), Quaternion.Euler(0, 0, x * -16f), 0.02f); }
                foreach (float k in new[] { 0f, 1f }) { Bx(m, beam, 0, y + h * k, hd + 0.02f, w + 0.24f, 0.2f, 0.16f, 0.03f); foreach (float x in new[] { -1f, 1f }) Bx(m, beam, x * (hw + 0.02f), y + h * k, 0, 0.16f, 0.2f, d + 0.2f, 0.03f); }
            }
            else if (mat != PLAIN)
            {
                var q = mat == BRICK ? T_STONE3 : Sh(c, 1.12f); int n = Mathf.Max(2, Mathf.RoundToInt(h / 0.5f)); m.ink = 0.018f;
                foreach (float x in new[] { -1f, 1f }) for (int i = 0; i < n; i++) { float s = i % 2 == 0 ? 0.62f : 0.4f; Bx(m, Sh(q, Vary(r, 0.05f)), x * (hw - s * 0.5f + 0.06f), y + (i + 0.5f) * h / n, hd - 0.1f, s, h / n - 0.05f, 0.34f, 0.04f); }
                m.ink = 0f; int k = Mathf.RoundToInt(w * h * (mat == BRICK ? 0.9f : 0.5f)); for (int i = 0; i < k; i++) Bx(m, Sh(c, r.Randf() < 0.5f ? 0.88f : 1.1f), r.Range(-hw + 0.8f, hw - 0.8f), y + r.Range(0.2f, h - 0.2f), hd + 0.012f, mat == BRICK ? 0.42f : r.Range(0.5f, 0.8f), mat == BRICK ? 0.18f : 0.32f, 0.03f, 0.02f);
                m.ink = ik; Bx(m, q, 0, y + h, 0, w + 0.22f, 0.18f, d + 0.22f, 0.05f);
            }
            m.ink = ik;
        }
        void Foot(MapMesh m, float w, float d, Rng r, float h = 0.5f) => Bx(m, T_STONE2, 0, h * 0.5f, 0, w + 0.24f, h, d + 0.24f, 0.08f, r, 0.02f);

        /// 박공 지붕. side = 처마가 앞을 봄(긴 집)
        void Gable(MapMesh m, float w, float d, float y, float rh, Color wall, Color roof, Rng r, Color beam, bool side = false, float over = 0.5f, int rows = 5)
        {
            if (side) { m.Push(Vector3.zero, 90f); (w, d) = (d, w); }
            float hw = w * 0.5f, hd = d * 0.5f; m.col = wall; m.Slab(MapMesh.Pts(-hw, y - 0.06f, hw, y - 0.06f, 0f, y + rh), -hd, hd, 0.02f); Bx(m, beam, 0, y + rh * 0.42f, hd + 0.03f, 0.18f, rh * 0.84f, 0.12f, 0.03f);
            float ang = Mathf.Atan2(rh, hw), len = hw / Mathf.Cos(ang) + over;
            foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < rows; i++)
            {
                float t = (i + 0.5f) * len / rows; var dir = V(s * Mathf.Cos(ang), -Mathf.Sin(ang), 0); var nn = V(s * Mathf.Sin(ang), Mathf.Cos(ang), 0);
                m.Push(V(0, y + rh, 0) + dir * t + nn * (0.13f + 0.02f * (rows - 1 - i)), Quaternion.Euler(0, 0, -s * ang * Mathf.Rad2Deg - s * 3f)); m.col = Sh(roof, (i % 2 == 0 ? 1.05f : 0.92f) * Vary(r, 0.03f)); m.Box(Vector3.zero, V(len / rows + 0.12f, 0.17f, d + over * 2f - (i % 2) * 0.09f), 0.05f, r, 0.012f); m.Pop();
            }
            m.col = Sh(roof, 0.78f); m.Rod(V(0, y + rh + 0.22f, -hd - over - 0.05f), V(0, y + rh + 0.22f, hd + over + 0.05f), 0.15f, 8); if (side) m.Pop();
        }
        /// 네모 지붕: 위로 갈수록 좁아지는 단
        void Hip(MapMesh m, float w, float d, float y, float rh, Color roof, Rng r, float top = 0.12f, int rows = 4)
        {
            for (int i = 0; i < rows; i++) { float a = Mathf.Lerp(1f, top, i / (float)rows), b = Mathf.Lerp(1f, top, (i + 1f) / rows), h = rh / rows; float ww = (w + 0.9f) * a, dd = (d + 0.9f) * a; Bx(m, Sh(roof, (i % 2 == 0 ? 1.03f : 0.92f) * Vary(r, 0.02f)), 0, y + h * (i + 0.5f), 0, ww, h + 0.06f, dd, 0.05f, r, 0.01f, 1f - b / a + 0.03f); }
        }
        void Chimney(MapMesh m, Vector3 at, float s, Rng r, bool smoke = true)
        {
            float ik = m.ink; Bx(m, T_STONE2, at.x, at.y, at.z, 0.7f * s, 1.9f * s, 0.7f * s, 0.06f, r, 0.02f); Bx(m, T_STONE3, at.x, at.y + 0.98f * s, at.z, 0.9f * s, 0.22f, 0.9f * s, 0.05f);
            if (smoke) { m.ink = 0.018f; m.mode = 2f; for (int i = 0; i < 4; i++) { m.sway = 0.08f + 0.05f * i; m.phase = i * 1.3f + at.x; float q = (0.24f + 0.13f * i) * s; Bl(m, G.C("f0dfe6"), at.x + 0.08f * i * i, at.y + (1.4f + i * 0.62f) * s, at.z, q, q * 0.86f, q, 9); } m.sway = 0f; m.phase = 0f; m.mode = 0f; }
            m.ink = ik;
        }
        void Dormer(MapMesh m, float x, float y, float z, Color wall, Color roof, Rng r, Color beam) { m.Push(V(x, y, z)); Walls(m, 1.3f, 1.4f, 0f, 1.1f, wall, PLAIN, r, beam); Gable(m, 1.3f, 1.4f, 1.1f, 0.65f, wall, roof, r, beam, false, 0.22f, 2); Pane(m, 0, 0.55f, 0.72f, 0.6f, 0.65f, beam); m.Pop(); }

        /// 줄무늬 차양
        void Awning(MapMesh m, float x, float y, float z, float w, float dep, Color a, Color b)
        {
            int n = Mathf.Max(4, Mathf.RoundToInt(w / 0.46f)); if (n % 2 == 0) n++; float k = w / n, ik = m.ink; m.ink = 0.02f;
            for (int i = 0; i < n; i++) { float px = x + (i + 0.5f - n * 0.5f) * k; m.col = i % 2 == 0 ? a : b; m.Box(V(px, y - dep * 0.22f, z + dep * 0.5f), V(k + 0.005f, 0.07f, dep * 1.08f), Quaternion.Euler(24f, 0, 0), 0.015f); m.Ball(V(px, y - dep * 0.46f, z + dep * 0.98f), V(k * 0.5f, 0.17f, 0.05f), 8); }
            m.col = T_WOOD3; foreach (float s in new[] { -1f, 1f }) m.Rod(V(x + s * w * 0.48f, y - dep * 0.75f, z), V(x + s * w * 0.48f, y - dep * 0.42f, z + dep * 0.9f), 0.035f, 5); m.ink = ik;
        }
        /// 이름 간판(카메라를 따라 돌지 않음)
        void Board(MapMesh m, string text, float x, float y, float z, Color c, float k = 1f)
        {
            float w = (text.Length * 0.6f + 0.7f) * k, ik = m.ink; m.ink = 0.024f; Bx(m, T_WOOD3, x, y, z, w + 0.16f, 0.98f * k, 0.1f, 0.05f); Bx(m, c, x, y, z + 0.05f, w, 0.82f * k, 0.1f, 0.04f); m.ink = ik;
            var l = Label3.Make(text, G.C("fff6e2"), Mathf.RoundToInt(80 * k)); l.transform.SetParent(transform, false); l.transform.position = m.World(V(x, y, z + 0.14f)); l.transform.rotation = Quaternion.LookRotation(-m.WorldDir(Vector3.forward), UP); l.NoDepthTest = false; l.enabled = false;
        }
        /// 가게 앞: 큰 진열창과 진열대
        void ShopWindow(MapMesh m, float x, float z, float w, Color frame, Rng r, int goods)
        {
            Pane(m, x, 1.75f, z, w, 1.3f, frame); float ik = m.ink; Bx(m, T_WOOD2, x, 0.82f, z + 0.42f, w + 0.3f, 0.14f, 0.8f, 0.04f, r, 0.01f); foreach (float s in new[] { -1f, 1f }) Bx(m, T_WOOD, x + s * w * 0.45f, 0.4f, z + 0.66f, 0.12f, 0.8f, 0.12f, 0.03f);
            int n = Mathf.Max(3, Mathf.RoundToInt(w / 0.42f)); for (int i = 0; i < n; i++) Good(m, V(x + ((i + 0.5f) / n - 0.5f) * w, 0.9f, z + 0.45f), goods, i, r); m.ink = ik;
        }
        /// 물건: 0 빵, 1 꽃, 2 물약, 3 옷감, 4 과일, 5 책, 6 소포, 7 수정, 8 생선
        void Good(MapMesh m, Vector3 p, int kind, int i, Rng r)
        {
            m.ink = 0.014f;
            switch (kind)
            {
                case 0: if (i % 3 == 0) Bl(m, G.C("e0a45c"), p.x, p.y + 0.11f, p.z, 0.2f, 0.13f, 0.14f, 10); else { m.col = G.C("d08f48"); m.Tube(MapMesh.Curve(3, p + V(-0.2f, 0.07f, 0.1f), p + V(0f, 0.12f, 0f), p + V(0.2f, 0.07f, 0.1f)), k => 0.08f * (1f - Mathf.Abs(k - 0.5f)), 7); } break;
                case 1: Lt(m, G.C("c9764f"), p, 8, 0.1f, 0f, 0.15f, 0.2f, 0.16f, 0.24f); for (int j = 0; j < 3; j++) Bloom(m, p + V((j - 1) * 0.08f, 0.18f, (j % 2) * 0.07f), T_PETAL[(i + j) % 4], r, 1.1f); break;
                case 2: Flask(m, p, 1f, Pick(r, new[] { G.C("ff6f91"), G.C("63d2ff"), G.C("8be07a"), G.C("c08bff"), G.C("ffc857") }), r, i % 3); break;
                case 3: m.col = T_ROOFS[i % 6]; m.Push(p + UP * 0.12f, 90f); m.Rod(V(-0.28f, 0, 0), V(0.28f, 0, 0), 0.12f, 9); m.Pop(); break;
                case 4: { var fc = new[] { G.C("ff5d5d"), G.C("ffb13d"), G.C("a6d65a"), G.C("b46be0") }[i % 4]; Bx(m, T_WOOD2, p.x, p.y + 0.08f, p.z, 0.38f, 0.18f, 0.5f, 0.03f); for (int a = 0; a < 5; a++) Bl(m, Sh(fc, Vary(r)), p.x + (a % 3 - 1) * 0.11f, p.y + 0.22f + (a > 2 ? 0.07f : 0f), p.z + (a / 3 - 0.5f) * 0.2f, 0.08f, 0.08f, 0.08f, 6); break; }
                case 5: BookPile(m, p, r.RangeI(2, 4), r); break;
                case 6: Bx(m, G.C("c99a66"), p.x, p.y + 0.14f, p.z, 0.32f, 0.28f, 0.3f, 0.03f, r, 0.02f); Bx(m, G.C("e8544f"), p.x, p.y + 0.14f, p.z, 0.06f, 0.3f, 0.32f, 0.01f); break;
                case 7: m.glow = 0.35f; m.col = T_PETAL[(i * 3) % 4]; m.Crystal(p, Quaternion.Euler(0, 0, r.Range(-12f, 12f)), 0.09f, r.Range(0.26f, 0.42f), 5); m.glow = 0f; break;
                default: Bl(m, G.C("8fb4d8"), p.x, p.y + 0.06f, p.z, 0.08f, 0.06f, 0.22f, 9); m.col = G.C("7397c4"); m.Push(p + V(0, 0.06f, -0.24f)); m.Slab(MapMesh.Pts(-0.1f, -0.03f, 0f, 0.02f, 0.1f, -0.03f, 0.05f, 0.05f, -0.05f, 0.05f), -0.06f, 0.06f, 0.01f); m.Pop(); break;
            }
        }
        void DoorLamp(MapMesh m, float x, float y, float z) { m.col = IRON_D; m.Rod(V(x, y + 0.55f, z), V(x, y + 0.55f, z + 0.45f), 0.03f, 5); Lantern(m, V(x, y, z + 0.4f), 0.95f, T_LAMP); Halo(m.World(V(x, y + 0.2f, z + 0.45f)), 0.9f, T_LAMP, 0.32f); }

        MapMesh Lot(Vector3 p, float yaw, float ink = 0.03f) { UseAt(p); props.Push(p, yaw); props.ink = ink; return props; }
        void EndLot() { props.ink = 0.026f; props.Pop(); Use(0); }

        // ───────── 크고 이름 있는 건물

        /// 구청: 돌 두 층, 기둥 현관, 가운데 시계탑
        void TownHall(Vector3 p, float yaw, Rng r)
        {
            var m = Lot(p, yaw, 0.036f); var roof = T_ROOFS[2]; var st = G.C("e6d9d2"); Foot(m, 13f, 7.6f, r, 0.8f); Walls(m, 13f, 7.6f, 0.8f, 3.5f, st, STONE, r, T_WOOD); Walls(m, 12.4f, 7.2f, 4.3f, 3f, Sh(st, 0.97f), STONE, r, T_WOOD); Hip(m, 12.4f, 7.2f, 7.4f, 2.6f, roof, r, 0.35f);
            for (int i = 0; i < 6; i++) if (i != 2 && i != 3) Pane(m, (i - 2.5f) * 2.1f, 2.6f, 3.82f, 1f, 1.7f, T_STONE3); Panes(m, 6, 10.4f, 5.8f, 3.62f, 1f, 1.5f, T_STONE3, r);
            // 계단 · 기둥 현관 · 발코니
            for (int i = 0; i < 4; i++) Bx(m, Sh(T_STONE3, 1f - i * 0.03f), 0, 0.1f + i * 0.2f, 6.1f - i * 0.36f, 5.4f, 0.22f, 0.9f, 0.05f, r, 0.01f);
            Bx(m, T_STONE3, 0, 0.42f, 4.4f, 5.4f, 0.8f, 1.6f, 0.06f); foreach (float x in new[] { -2.3f, -0.95f, 0.95f, 2.3f }) Lt(m, G.C("f3e9e2"), V(x, 0.8f, 4.75f), 12, 0.34f, 0f, 0.34f, 0.14f, 0.24f, 0.2f, 0.21f, 2.7f, 0.34f, 2.85f, 0.36f, 3.02f); Bx(m, G.C("f3e9e2"), 0, 4f, 4.5f, 5.6f, 0.36f, 1.7f, 0.06f); Bx(m, G.C("f3e9e2"), 0, 4.72f, 5.2f, 5.4f, 0.12f, 0.14f, 0.03f); for (int i = 0; i < 11; i++) Lt(m, G.C("f3e9e2"), V((i - 5) * 0.52f, 4.18f, 5.2f), 7, 0.07f, 0f, 0.1f, 0.22f, 0.05f, 0.5f);
            m.Push(V(0, 0.7f, 0)); Door(m, 0, 3.8f, 0.95f, 2.1f, T_WOOD2, T_STONE3, r, false); m.Pop(); Board(m, "구청", 0, 3.98f, 5.36f, G.C("6b4aa0"), 0.72f);
            // 시계탑
            Walls(m, 3.6f, 3.6f, 7.2f, 6.2f, st, STONE, r, T_WOOD); Bx(m, T_STONE3, 0, 13.5f, 0, 4.3f, 0.4f, 4.3f, 0.08f); Hip(m, 3.5f, 3.5f, 13.7f, 4.6f, roof, r, 0.04f, 5); m.col = TREASURE; m.Rod(UP * 18f, UP * 19.6f, 0.06f, 6); Bl(m, TREASURE, 0, 18.4f, 0, 0.2f, 0.2f, 0.2f, 10); m.col = G.C("8a62d8"); m.sway = 0.1f; m.Sheet(5, 2, (s, w) => V(s * 1.7f, 19.5f - w * 0.8f, 0), (s, w) => s); m.sway = 0f;
            for (int k = 0; k < 4; k++) { m.Push(Vector3.zero, k * 90f); m.Push(V(0, 11.7f, 1.8f), Quaternion.Euler(90f, 0, 0)); Lt(m, TREASURE, Vector3.zero, 24, 1.3f, -0.02f, 1.3f, 0.12f, 1.12f, 0.16f); m.ink = 0f; m.glow = 0.4f; Lt(m, G.C("fff0cc"), Vector3.zero, 24, 1.1f, 0f, 1.1f, 0.17f); m.glow = 0f; m.Pop(); for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; Bx(m, T_WOOD3, Mathf.Sin(a) * 0.92f, 11.7f + Mathf.Cos(a) * 0.92f, 1.98f, i % 3 == 0 ? 0.13f : 0.07f, i % 3 == 0 ? 0.13f : 0.07f, 0.03f, 0.01f); } m.col = T_WOOD3; m.Box(V(0.2f, 11.88f, 2f), V(0.1f, 0.66f, 0.04f), Quaternion.Euler(0, 0, -48f), 0.01f); m.Box(V(-0.12f, 12.06f, 2f), V(0.07f, 0.86f, 0.04f), Quaternion.Euler(0, 0, 18f), 0.01f); m.ink = 0.036f; Pane(m, 0, 9f, 1.85f, 0.7f, 1.4f, T_STONE3); m.Pop(); }
            foreach (float x in new[] { -4.9f, 4.9f }) { m.Push(V(x, 6.9f, 3.75f)); m.sway = 0.05f; m.col = G.C("7b57c2"); m.Sheet(1, 5, (s, w) => V((s - 0.5f) * 0.9f, -w * 2.4f, 0.1f), (s, w) => w); m.sway = 0f; Bx(m, TREASURE, 0, 0.04f, 0.1f, 1.1f, 0.1f, 0.1f, 0.02f); Bl(m, TREASURE, 0, -1f, 0.13f, 0.22f, 0.22f, 0.04f, 10); m.Pop(); }
            foreach (float x in new[] { -3.2f, 3.2f }) { m.Push(V(x, 0, 5.2f)); Lt(m, T_STONE3, Vector3.zero, 10, 0.42f, 0f, 0.5f, 0.5f, 0.42f, 0.56f); Bl(m, T_GREEN, 0, 0.95f, 0, 0.52f, 0.58f, 0.52f, 10); m.Pop(); }
            DoorLamp(m, -3.2f, 2.6f, 3.8f); DoorLamp(m, 3.2f, 2.6f, 3.8f); Blk(m, V(0, 3.6f, 0), V(13.2f, 7.2f, 7.8f), true); Blk(m, V(0, 11f, 0), V(3.6f, 8f, 3.6f), true); Blk(m, V(0, 0.6f, 5.2f), V(5.8f, 1.2f, 2.8f)); EndLot();
        }

        /// 여관: 위로 갈수록 튀어나오는 세 층 나무집
        void Inn(Vector3 p, float yaw, Rng r)
        {
            var m = Lot(p, yaw, 0.034f); var wall = T_WALLS[0]; var roof = T_ROOFS[0]; Foot(m, 9.4f, 6.8f, r); Walls(m, 9.4f, 6.8f, 0.5f, 3.1f, T_STONE, STONE, r, T_WOOD); Walls(m, 10f, 7.5f, 3.6f, 2.6f, wall, TIMBER, r, T_WOOD); Walls(m, 10.4f, 8.1f, 6.2f, 2.3f, Sh(wall, 0.97f), TIMBER, r, T_WOOD); Gable(m, 10.4f, 8.1f, 8.5f, 4f, wall, roof, r, T_WOOD, true, 0.6f, 6);
            Panes(m, 4, 7.4f, 5f, 3.8f, 0.95f, 1.15f, T_WOOD, r, T_ROOFS[3], true); Panes(m, 5, 8f, 7.4f, 4.1f, 0.8f, 0.95f, T_WOOD, r); foreach (float x in new[] { -2.6f, 2.6f }) Dormer(m, x, 9.3f, 2.7f, wall, roof, r, T_WOOD);
            Door(m, 0, 3.4f, 0.9f, 2.1f, T_WOOD2, T_WOOD3, r); foreach (float x in new[] { -3f, 3f }) Pane(m, x, 2.05f, 3.45f, 1.9f, 1.3f, T_WOOD3); Board(m, "여관", 0, 3.75f, 4f, G.C("b5483e"), 0.95f); DoorLamp(m, -1.5f, 2.3f, 3.45f); DoorLamp(m, 1.5f, 2.3f, 3.45f);
            Barrel2(m, V(-4.1f, 0, 4.2f), r, 1f); Barrel2(m, V(-4.9f, 0, 4.5f), r, 0.85f); Chimney(m, V(3.4f, 11.9f, -1.6f), 1.1f, r); noBlk = true; foreach (float x in new[] { 3.4f }) { Bx(m, T_WOOD2, x, 0.62f, 5f, 1.5f, 0.12f, 0.8f, 0.04f); Bx(m, T_WOOD, x, 0.3f, 5f, 0.2f, 0.6f, 0.5f, 0.03f); foreach (float s in new[] { -0.35f, 0.3f }) Goblet(m, V(x + s, 0.68f, 5f), Quaternion.identity, 1f); foreach (float s in new[] { -1f, 1f }) Bx(m, T_WOOD2, x + s * 1.1f, 0.38f, 5f, 0.42f, 0.1f, 0.42f, 0.04f); } noBlk = false;
            Blk(m, V(0, 4.2f, 0.4f), V(10.2f, 8.4f, 7.6f), true); EndLot();
        }

        /// 모험가 길드: 큰 통나무 회관, 문 위에 엇갈린 칼과 방패
        void Guild(Vector3 p, float yaw, Rng r)
        {
            var m = Lot(p, yaw, 0.036f); var roof = T_ROOFS[1]; var wall = T_WALLS[1]; Foot(m, 10.4f, 6.6f, r); Walls(m, 10.4f, 6.6f, 0.5f, 3.6f, T_WOOD2, PLAIN, r, T_WOOD3); m.ink = 0.02f; for (int i = 0; i < 6; i++) foreach (float s in new[] { -1f, 1f }) { m.col = Sh(T_WOOD2, 0.9f + 0.05f * (i % 3)); m.Rod(V(s * 1.45f, 0.85f + i * 0.58f, 3.3f), V(s * 5.45f, 0.85f + i * 0.58f, 3.3f), 0.27f, 7); } m.ink = 0.036f; Gable(m, 10.4f, 6.6f, 4.1f, 4.4f, wall, roof, r, T_WOOD3, false, 0.9f, 7);
            m.Push(V(0, 6.3f, 3.42f)); Shield2(m, V(0, -0.1f, 0.14f), Quaternion.identity, 1.8f, G.C("5f7fc4"), G.C("ffcf5a")); foreach (float s in new[] { -1f, 1f }) Sword2(m, V(s * 1.15f, -1.1f, 0.06f), Quaternion.Euler(0, 0, s * 42f), 1.7f, T_ROOFS[0]); m.Pop();
            Door(m, 0, 3.4f, 1.1f, 2.2f, T_WOOD, T_WOOD3, r); Board(m, "모험가 길드", 0, 4.15f, 3.75f, G.C("3f5f9e"), 0.85f); foreach (float x in new[] { -3.4f, 3.4f }) { Pane(m, x, 2.2f, 3.58f, 1.5f, 1.2f, T_WOOD3); } foreach (float x in new[] { -4.4f, 4.4f }) { m.Push(V(x, 0, 4.6f)); m.col = T_WOOD3; m.Rod(Vector3.zero, UP * 4.6f, 0.08f, 7); m.sway = 0.07f; m.col = G.C("5f7fc4"); m.Sheet(1, 5, (s, w) => V(0.08f + s * 0.95f, 4.4f - w * 2f, 0), (s, w) => w * 0.8f); m.sway = 0f; Bl(m, TREASURE, 0, 4.7f, 0, 0.13f, 0.13f, 0.13f, 8); m.Pop(); }
            DoorLamp(m, -1.6f, 2.5f, 3.6f); DoorLamp(m, 1.6f, 2.5f, 3.6f); Chimney(m, V(-3.2f, 7.2f, -1f), 1.1f, r); Blk(m, V(0, 2.6f, 0), V(10.6f, 5.2f, 6.8f), true); Blk(m, V(0, 6.2f, 0), V(5f, 3f, 7f), true); EndLot();
        }

        /// 대장간: 돌집 옆에 열린 화덕 칸
        void Smithy(Vector3 p, float yaw, Rng r)
        {
            var m = Lot(p, yaw, 0.034f); var st = G.C("a59cb0"); m.Push(V(2.1f, 0, 0)); Foot(m, 5.4f, 6f, r); Walls(m, 5.4f, 6f, 0.5f, 3f, st, STONE, r, T_WOOD); Gable(m, 5.4f, 6f, 3.5f, 2.6f, T_WALLS[1], T_ROOFS[6], r, T_WOOD3); Door(m, -1.1f, 3.05f, 0.7f, 2.1f, T_WOOD, T_WOOD3, r); Pane(m, 1.2f, 2.1f, 3.05f, 1.1f, 1.1f, T_WOOD3); Board(m, "대장간", 0, 3.75f, 3.25f, G.C("4c4568"), 0.85f); DoorLamp(m, -2.1f, 2.3f, 3.1f); Blk(m, V(0, 2.4f, 0), V(5.6f, 4.8f, 6.2f), true); m.Pop();
            // 화덕 칸
            foreach (float x in new[] { -4.9f, -0.8f }) Bx(m, T_WOOD3, x, 1.6f, 2.5f, 0.3f, 3.2f, 0.3f, 0.05f, r, 0.02f); for (int i = 0; i < 5; i++) { m.col = Sh(T_ROOFS[6], i % 2 == 0 ? 1.02f : 0.9f); m.Box(V(-2.7f, 3.35f + (4 - i) * 0.2f, -1.9f + i * 1.25f), V(4.9f, 0.16f, 1.4f), Quaternion.Euler(9f, 0, 0), 0.04f); }
            Bx(m, T_STONE2, -3f, 1.1f, -1.6f, 3.4f, 2.2f, 1.8f, 0.1f, r, 0.03f); Bx(m, T_STONE2, -3f, 4f, -1.8f, 1.5f, 5.2f, 1.3f, 0.08f, r, 0.03f, 0.2f); Bx(m, T_STONE3, -3f, 6.65f, -1.8f, 1.5f, 0.28f, 1.35f, 0.05f); m.ink = 0f; m.glow = 0.95f; m.col = G.C("ff7a2e"); m.Slab(Arch(-3f, 0.8f, 0.75f, 1.2f), -0.72f, -0.62f, 0.01f); m.col = G.C("ffd25a"); m.Slab(Arch(-3f, 0.72f, 0.45f, 0.95f), -0.62f, -0.58f, 0.01f); m.glow = 0f; m.ink = 0.034f; Glow(m.World(V(-3f, 1.2f, 0.6f)), G.C("ff8a3c"), 7f, 2.4f, true); Halo(m.World(V(-3f, 1.1f, -0.3f)), 1.7f, G.C("ff8a3c"), 0.45f); Chimney(m, V(-3f, 6.9f, -1.8f), 1.1f, r);
            Anvil(m, V(-2.6f, 0, 1.4f), 20f, r); Barrel2(m, V(-4.4f, 0, 1.3f), r, 0.95f, false); m.Push(V(-1.3f, 0, 3.6f)); noBlk = true; WeaponRack2(m, r); noBlk = false; m.Pop(); Blk(m, V(-2.7f, 1f, 0.6f), V(4.6f, 2f, 5f)); EndLot();
        }
        void Anvil(MapMesh m, Vector3 at, float yaw, Rng r) { m.Push(at, yaw); Bx(m, T_WOOD3, 0, 0.3f, 0, 0.7f, 0.6f, 0.6f, 0.06f, r, 0.02f); m.col = G.C("57527a"); m.Slab(MapMesh.Pts(-0.3f, 0.6f, 0.3f, 0.6f, 0.16f, 0.74f, 0.16f, 0.86f, 0.62f, 0.98f, 0.62f, 1.1f, -0.42f, 1.1f, -0.42f, 0.98f, -0.16f, 0.86f, -0.16f, 0.74f), -0.17f, 0.17f, 0.03f); m.Pop(); }

        /// 가게: 크기 · 벽 · 지붕 · 차양 색 · 파는 물건이 저마다 다름
        void Shop(Vector3 p, float yaw, string name, float w, float d, int floors, int mat, int wall, int roof, int goods, Color sign, Rng r, bool side = false)
        {
            var m = Lot(p, yaw); var wc = mat == BRICK ? G.C("c9806c") : mat == STONE ? T_STONE : T_WALLS[wall]; float hd = d * 0.5f; Foot(m, w, d, r, 0.4f); Walls(m, w, d, 0.4f, 3f, wc, mat, r, T_WOOD); float y = 3.4f, dd = d;
            for (int f = 1; f < floors; f++) { dd += 0.6f; Walls(m, w + 0.3f, dd, y, 2.4f, T_WALLS[(wall + f) % 6], TIMBER, r, T_WOOD); Panes(m, w > 6f ? 3 : 2, w * 0.56f, y + 1.3f, dd * 0.5f + 0.05f, 0.85f, 1f, T_WOOD, r, T_ROOFS[(roof + 2) % 6], f == 1); y += 2.4f; }
            float ww = floors > 1 ? w + 0.3f : w; Gable(m, ww, dd, y, side ? dd * 0.42f : ww * 0.46f, T_WALLS[wall], T_ROOFS[roof], r, T_WOOD, side); if (!side) { m.ink = 0.02f; Pane(m, 0, y + ww * 0.15f, dd * 0.5f + 0.06f, 0.7f, 0.7f, T_WOOD); m.ink = 0.03f; } else Dormer(m, -w * 0.18f, y + 0.5f, dd * 0.22f, T_WALLS[wall], T_ROOFS[roof], r, T_WOOD);
            float dx = -w * 0.3f; Door(m, dx, hd + 0.02f, 0.62f, 2f, Sh(T_ROOFS[(roof + 3) % 6], 0.9f), T_WOOD3, r); ShopWindow(m, w * 0.17f, hd + 0.03f, w * 0.44f, T_WOOD3, r, goods); Awning(m, w * 0.17f, 3.05f, hd + 0.05f, w * 0.56f, 1.35f, sign, G.C("fff3e0"));
            Board(m, name, floors > 1 ? 0 : -w * 0.02f, floors > 1 ? 3.62f : 3.5f, (floors > 1 ? hd + 0.3f : hd) + 0.16f, sign, 0.8f); DoorLamp(m, dx - 0.95f, 2.15f, hd + 0.03f); if (r.Randf() < 0.7f) Chimney(m, V(w * 0.26f, y + 1.7f, -d * 0.2f), 0.95f, r, goods == 0 || r.Randf() < 0.5f);
            Blk(m, V(0, (y + 1.2f) * 0.5f, 0), V(w + 0.3f, y + 1.2f, dd), true); Blk(m, V(w * 0.17f, 0.5f, hd + 0.5f), V(w * 0.5f, 1f, 0.8f)); EndLot();
        }

        /// 마법 상점: 살짝 기운 둥근 탑, 별 박힌 고깔 지붕
        void MagicTower(Vector3 p, float yaw, Rng r)
        {
            var m = Lot(p, yaw, 0.034f); var wc = G.C("d8cdea"); var rc = G.C("5a48a8"); Lt(m, T_STONE2, Vector3.zero, 18, 3.1f, 0f, 3.05f, 0.6f, 2.85f, 0.65f); Lt(m, wc, UP * 0.6f, 18, 2.75f, 0f, 2.55f, 3f, 2.5f, 5.4f, 3.05f, 6.2f, 3.05f, 8f); Lt(m, T_WOOD, UP * 6.6f, 18, 3.12f, 0f, 3.16f, 0.1f, 3.16f, 0.24f, 3.1f, 0.3f);
            m.Push(UP * 8.4f, Quaternion.Euler(4f, 0, -5f)); Lt(m, rc, Vector3.zero, 18, 3.7f, -0.15f, 3.6f, 0.1f, 2.4f, 1.9f, 1.3f, 4.2f, 0.5f, 6.4f); m.col = rc; m.Tube(MapMesh.Curve(5, UP * 6.2f, V(0.15f, 7.2f, 0), V(1.1f, 7.7f, 0.2f)), k => 0.5f * (1f - k * 0.86f), 9); m.ink = 0.02f; Bl(m, TREASURE, 1.15f, 7.7f, 0.2f, 0.26f, 0.26f, 0.26f, 10); m.ink = 0f; m.glow = 0.5f; for (int i = 0; i < 16; i++) { float a = i * 2.4f, h = 0.6f + i * 0.33f, rad = Mathf.Lerp(3.3f, 0.75f, h / 6.2f) + 0.04f; m.Push(V(Mathf.Cos(a) * rad, h, Mathf.Sin(a) * rad), 90f - a * Mathf.Rad2Deg); StarAt(m, i % 3 == 0 ? 0.3f : 0.18f); m.Pop(); } m.glow = 0f; m.ink = 0.034f; m.Pop();
            Door(m, 0, 2.62f, 0.72f, 2f, G.C("6a55c4"), T_WOOD3, r); Pane(m, 0, 4.6f, 2.55f, 0.9f, 1.1f, T_WOOD); foreach (float a in new[] { -48f, 48f }) { m.Push(Vector3.zero, a); Pane(m, 0, 2.2f, 2.62f, 0.9f, 1.2f, T_WOOD); Pane(m, 0, 7.6f, 3.05f, 0.9f, 0.9f, T_WOOD); m.Pop(); } Board(m, "마법 상점", 0, 3.45f, 2.95f, G.C("5a48a8"), 0.78f); DoorLamp(m, 1.2f, 2.1f, 2.5f);
            foreach (float s in new[] { -1f, 1f }) { m.Push(V(s * 2.7f, 0, 2.5f)); CrystalCluster(m, Vector3.zero, 0.8f, s < 0 ? G.C("9d7bff") : G.C("66d6ff"), r); m.Pop(); } Blk(m, UP * 4f, V(5.2f, 8f, 5.2f), true); EndLot();
        }
        static void StarAt(MapMesh m, float s) { var st = new Vector2[10]; for (int i = 0; i < 10; i++) { float a = i * Mathf.PI / 5f, q = i % 2 == 0 ? s : s * 0.45f; st[i] = new Vector2(Mathf.Sin(a) * q, Mathf.Cos(a) * q); } m.col = G.C("ffe08a"); m.Slab(Flip(st), 0f, 0.05f, 0.005f); }
        static Vector2[] Flip(Vector2[] p) { System.Array.Reverse(p); return p; }

        /// 예배당: 색유리 둥근 창과 종탑
        void Chapel(Vector3 p, float yaw, Rng r)
        {
            var m = Lot(p, yaw, 0.036f); var st = G.C("ece0d6"); var roof = T_ROOFS[1]; Foot(m, 7f, 11f, r, 0.6f); Walls(m, 7f, 11f, 0.6f, 4.2f, st, STONE, r, T_WOOD); Gable(m, 7f, 11f, 4.8f, 4f, st, roof, r, T_STONE3, false, 0.45f, 6);
            for (int i = 0; i < 8; i++) { m.ink = 0f; m.glow = 0.6f; float a0 = i * Mathf.PI / 4f; m.col = new[] { G.C("ff7f9c"), G.C("ffc857"), G.C("6fc8ff"), G.C("a58bff") }[i % 4]; m.Slab(MapMesh.Pts(0, 5.9f, Mathf.Sin(a0 + 0.76f) * 1.1f, 5.9f + Mathf.Cos(a0 + 0.76f) * 1.1f, Mathf.Sin(a0 + 0.38f) * 1.17f, 5.9f + Mathf.Cos(a0 + 0.38f) * 1.17f, Mathf.Sin(a0) * 1.1f, 5.9f + Mathf.Cos(a0) * 1.1f), 5.52f, 5.6f, 0.005f); } m.glow = 0f; m.ink = 0.03f; m.col = T_STONE3; m.Ring(V(0, 5.9f, 5.58f), Vector3.forward, 1.25f, 0.16f, 24); m.ink = 0.036f;
            Door(m, 0, 5.52f, 1f, 2.3f, T_WOOD2, T_STONE3, r); Board(m, "예배당", 0, 4.15f, 5.72f, G.C("4f74b8"), 0.78f); foreach (float s in new[] { -1f, 1f }) { m.Push(V(s * 3.5f, 0, 0), s * 90f); for (int i = -1; i <= 1; i++) Pane(m, i * 3f, 2.9f, 0.04f, 0.8f, 2.2f, T_STONE3); m.Pop(); }
            // 종탑
            m.Push(V(0, 0, 1.2f)); Walls(m, 2.9f, 2.9f, 7.6f, 3f, st, STONE, r, T_WOOD); foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) Bx(m, st, x * 1.2f, 11.8f, z * 1.2f, 0.42f, 2.4f, 0.42f, 0.05f); m.ink = 0.03f; Lt(m, TREASURE, UP * 11.2f, 14, 0.72f, 0f, 0.62f, 0.14f, 0.46f, 0.7f, 0.2f, 0.98f, 0.06f, 1.05f); Bl(m, IRON_D, 0, 11.15f, 0, 0.13f, 0.13f, 0.13f, 8); m.ink = 0.036f; Hip(m, 2.9f, 2.9f, 13f, 3.8f, roof, r, 0.04f, 5); m.col = TREASURE; m.Rod(UP * 16.6f, UP * 18f, 0.07f, 6); m.Rod(V(-0.4f, 17.4f, 0), V(0.4f, 17.4f, 0), 0.07f, 6); m.Pop();
            Blk(m, V(0, 3.6f, 0), V(7.2f, 7.2f, 11.2f), true); EndLot();
        }

        /// 학교: 길고 낮은 벽돌집, 종과 깃대, 칠판
        void School(Vector3 p, float yaw, Rng r)
        {
            var m = Lot(p, yaw, 0.032f); Foot(m, 11f, 5.6f, r); Walls(m, 11f, 5.6f, 0.5f, 3.1f, G.C("cf8a72"), BRICK, r, T_WOOD); Gable(m, 11f, 5.6f, 3.6f, 2.4f, T_WALLS[0], T_ROOFS[3], r, T_WOOD, true); m.Push(V(0, 0, 1.3f)); Walls(m, 3.4f, 4f, 0.5f, 3.8f, G.C("d8967c"), BRICK, r, T_WOOD); Gable(m, 3.4f, 4f, 4.3f, 1.7f, T_WALLS[0], T_ROOFS[3], r, T_WOOD, false, 0.4f, 3); Door(m, 0, 2.02f, 0.85f, 2f, G.C("4f7fb4"), T_WOOD3, r); Board(m, "학교", 0, 3.6f, 2.12f, G.C("3f7f72"), 0.85f); m.Pop();
            Bx(m, T_WALLS[0], 0, 6.7f, 0.4f, 1.3f, 1.2f, 1.3f, 0.05f); Hip(m, 1.3f, 1.3f, 7.3f, 1.4f, T_ROOFS[3], r, 0.05f, 3); Bl(m, TREASURE, 0, 6.7f, 1.1f, 0.3f, 0.32f, 0.1f, 10); foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < 2; i++) Pane(m, s * (2.7f + i * 1.6f), 2.2f, 2.84f, 1f, 1.4f, T_STONE3);
            m.Push(V(-4.6f, 0, 4.2f), 12f); foreach (float x in new[] { -0.7f, 0.7f }) Bx(m, T_WOOD, x, 0.75f, 0, 0.1f, 1.5f, 0.1f, 0.02f); Bx(m, T_WOOD2, 0, 1.15f, 0.02f, 1.7f, 1.05f, 0.1f, 0.03f); m.ink = 0f; Bx(m, G.C("3e6a5c"), 0, 1.15f, 0.06f, 1.5f, 0.86f, 0.06f, 0.01f); m.col = Color.white; m.Stroke(Vector3.forward, 0.04f, V(-0.5f, 1.3f, 0.1f), V(-0.2f, 1.4f, 0.1f), V(0.1f, 1.25f, 0.1f), V(0.5f, 1.35f, 0.1f)); m.Stroke(Vector3.forward, 0.04f, V(-0.5f, 1f, 0.1f), V(0.3f, 1f, 0.1f)); m.ink = 0.032f; m.Pop(); Blk(m, V(0, 2.4f, 0), V(11.2f, 4.8f, 5.8f), true); Blk(m, V(0, 2f, 2.4f), V(3.6f, 4f, 2f), true); EndLot();
        }

        /// 은행: 작은 신전 모양
        void Bank(Vector3 p, float yaw, Rng r)
        {
            var m = Lot(p, yaw, 0.032f); var st = G.C("efe6dc"); Foot(m, 7f, 6f, r, 0.7f); Walls(m, 6.4f, 5f, 0.7f, 3.5f, st, STONE, r, T_WOOD); for (int i = 0; i < 4; i++) Lt(m, st, V((i - 1.5f) * 1.75f, 0.7f, 3.1f), 12, 0.36f, 0f, 0.36f, 0.14f, 0.26f, 0.2f, 0.22f, 3.1f, 0.36f, 3.3f, 0.38f, 3.5f); Bx(m, st, 0, 4.4f, 0.4f, 7.2f, 0.45f, 6.4f, 0.06f); Gable(m, 7f, 6.2f, 4.6f, 1.7f, st, T_ROOFS[4], r, st, false, 0.35f, 4); Lt2(m, V(0, 5.2f, 3.35f)); m.Push(UP * 0.5f); Door(m, 0, 2.55f, 0.85f, 2f, G.C("8a6a3a"), TREASURE, r, false); m.Pop(); for (int i = 0; i < 3; i++) Bx(m, T_STONE3, 0, 0.1f + i * 0.2f, 4.3f - i * 0.34f, 4f, 0.22f, 0.8f, 0.04f); Board(m, "은행", 0, 4.42f, 3.72f, G.C("a87a2c"), 0.62f); Blk(m, V(0, 2.8f, 0.2f), V(7.2f, 5.6f, 6.4f), true); EndLot();
        }
        void Lt2(MapMesh m, Vector3 at) { m.Push(at, Quaternion.Euler(90f, 0, 0)); Lt(m, TREASURE, Vector3.zero, 18, 0.5f, 0f, 0.5f, 0.1f, 0.4f, 0.13f); m.Pop(); }

        /// 방앗간: 날개는 TownLife가 돌림
        void Windmill(Vector3 p, float yaw, Rng r)
        {
            var m = Lot(p, yaw, 0.036f); Lt(m, T_STONE2, Vector3.zero, 12, 3.6f, 0f, 3.5f, 1.6f, 3.3f, 1.7f); Lt(m, T_WALLS[0], UP * 1.6f, 12, 3.2f, 0f, 2.3f, 8f); Lt(m, T_WOOD, UP * 9.3f, 12, 2.6f, 0f, 2.7f, 0.12f, 2.7f, 0.4f); Lt(m, T_ROOFS[0], UP * 9.7f, 12, 2.8f, 0f, 2.1f, 1.3f, 0.9f, 2.7f, 0.03f, 3.3f); Door(m, 0, 3.35f, 0.75f, 2f, T_WOOD2, T_WOOD3, r); Pane(m, 0, 4.7f, 2.75f, 0.9f, 1.1f, T_WOOD); Pane(m, 0, 7f, 2.5f, 0.7f, 0.9f, T_WOOD); Board(m, "방앗간", 0, 3.3f, 3.45f, G.C("b5483e"), 0.7f); noBlk = true; Sack(m, V(-1.8f, 0, 3.9f), 1f, r); Sack(m, V(-2.5f, 0, 3.5f), 0.85f, r); noBlk = false; m.col = IRON_D; m.Rod(V(0, 8.9f, 2f), V(0, 8.9f, 3.6f), 0.18f, 9);
            var hub = new GameObject("blades").transform; hub.SetParent(transform, false); hub.SetPositionAndRotation(m.World(V(0, 8.9f, 3.5f)), Quaternion.Euler(0, yaw, 0)); var b = new MapMesh { ink = 0.03f }; Bl(b, T_WOOD3, 0, 0, 0, 0.42f, 0.42f, 0.3f, 12);
            for (int i = 0; i < 4; i++) { b.Push(Vector3.zero, Quaternion.Euler(0, 0, i * 90f + 20f)); Bx(b, T_WOOD, 0, 3f, 0, 0.2f, 6f, 0.16f, 0.03f); b.ink = 0.02f; Bx(b, G.C("fff1dc"), 0.62f, 3.6f, 0.02f, 1.05f, 4.4f, 0.05f, 0.01f); for (int k = 0; k < 6; k++) Bx(b, T_WOOD2, 0.58f, 1.5f + k * 0.84f, 0.05f, 1.2f, 0.09f, 0.08f, 0.01f); Bx(b, T_WOOD2, 1.14f, 3.6f, 0.05f, 0.09f, 4.4f, 0.08f, 0.01f); b.ink = 0.03f; b.Pop(); }
            b.Bake(hub, "bladeMesh", TownMat(), true, false).gameObject.isStatic = false; townSpin.Add(hub); Blk(m, UP * 4.5f, V(5.8f, 9f, 5.8f), true); EndLot();
        }

        // ───────── 살림집: 다섯 가지 모양 × 크기 · 색

        void Home(Vector3 p, float yaw, int kind, Rng r, bool near = true)
        {
            var m = Lot(p, yaw, near ? 0.03f : 0.05f); int a = r.RangeI(0, 5), b = r.RangeI(0, 6); var wall = T_WALLS[a]; var roof = T_ROOFS[b]; var sh = T_ROOFS[(b + 2) % 6]; float w, d, top;
            switch (kind)
            {
                case 0: w = r.Range(4.2f, 5f); d = 4.4f; top = 3.4f; Foot(m, w, d, r); Walls(m, w, d, 0.4f, 2.7f, wall, TIMBER, r, T_WOOD); Gable(m, w, d, 3.1f, w * 0.52f, wall, roof, r, T_WOOD); Door(m, -w * 0.22f, d * 0.5f, 0.55f, 1.9f, T_WOOD2, T_WOOD, r); m.Push(V(w * 0.22f, 0, 0)); Panes(m, 1, 0, 1.9f, d * 0.5f + 0.03f, 0.95f, 1f, T_WOOD, r, near ? sh : (Color?)null, near); m.Pop(); Chimney(m, V(w * 0.26f, 4.4f, -d * 0.2f), 0.9f, r); break;   // 작은 오두막
                case 1: w = r.Range(3.6f, 4.2f); d = 4.6f; top = 7.6f; Foot(m, w, d, r); Walls(m, w, d, 0.4f, 2.8f, T_STONE, STONE, r, T_WOOD); Walls(m, w + 0.3f, d + 0.5f, 3.2f, 2.3f, wall, TIMBER, r, T_WOOD); Walls(m, w + 0.5f, d + 0.8f, 5.5f, 2.1f, wall, TIMBER, r, T_WOOD); Gable(m, w + 0.5f, d + 0.8f, 7.6f, w * 0.72f, wall, roof, r, T_WOOD); Door(m, 0, d * 0.5f, 0.6f, 1.95f, sh, T_WOOD3, r); Panes(m, 2, w * 0.5f, 4.4f, d * 0.5f + 0.3f, 0.75f, 0.95f, T_WOOD, r, null, near); Panes(m, 2, w * 0.5f, 6.6f, d * 0.5f + 0.45f, 0.7f, 0.85f, T_WOOD, r); break;   // 좁고 높은 집
                case 2: w = r.Range(7.2f, 8.4f); d = 4.8f; top = 3.6f; Foot(m, w, d, r); Walls(m, w, d, 0.4f, 2.8f, wall, TIMBER, r, T_WOOD); Gable(m, w, d, 3.2f, 2.5f, wall, roof, r, T_WOOD, true); Door(m, 0, d * 0.5f, 0.62f, 1.95f, T_WOOD2, T_WOOD, r); foreach (float x in new[] { -0.31f, 0.31f }) { m.Push(V(x * w, 0, 0)); Panes(m, 1, 0, 1.95f, d * 0.5f + 0.03f, 1f, 1f, T_WOOD, r, near ? sh : (Color?)null, near); m.Pop(); } if (near) foreach (float x in new[] { -0.25f, 0.25f }) Dormer(m, x * w, 3.7f, 1.1f, wall, roof, r, T_WOOD); Chimney(m, V(w * 0.36f, 5.6f, -0.3f), 0.95f, r); break;   // 긴 집
                case 3: w = 5.4f; d = 5f; top = 5.8f; Foot(m, w, d, r); Walls(m, w, d, 0.4f, 2.8f, G.C("c98c78"), BRICK, r, T_WOOD); Walls(m, w + 0.2f, d + 0.2f, 3.2f, 2.4f, wall, PLAIN, r, T_WOOD); Hip(m, w + 0.2f, d + 0.2f, 5.6f, 2.4f, roof, r, 0.2f); Door(m, -1.3f, d * 0.5f, 0.6f, 1.95f, sh, T_WOOD3, r); Pane(m, 1f, 2f, d * 0.5f + 0.04f, 1.5f, 1.1f, T_WOOD); Panes(m, 3, 3.4f, 4.5f, d * 0.5f + 0.14f, 0.75f, 1f, T_WOOD, r, null, near); Chimney(m, V(1.6f, 6.6f, -1f), 0.95f, r); break;   // 벽돌 이층집
                default: w = 5.2f; d = 5.2f; top = 3.2f; Lt(m, T_STONE2, Vector3.zero, 14, 2.75f, 0f, 2.7f, 0.5f); Lt(m, wall, UP * 0.4f, 14, 2.5f, 0f, 2.4f, 2.4f); Lt(m, G.C("d9b56a"), UP * 2.7f, 14, 3.35f, -0.3f, 3.3f, 0f, 2.5f, 1.2f, 1.3f, 2.4f, 0.1f, 3.1f); Lt(m, G.C("b98f4a"), UP * 5.6f, 10, 0.42f, 0f, 0.5f, 0.2f, 0.2f, 0.5f); Door(m, 0, 2.4f, 0.6f, 1.75f, T_WOOD2, T_WOOD, r); foreach (float q in new[] { -46f, 46f }) { m.Push(Vector3.zero, q); Pane(m, 0, 1.75f, 2.4f, 0.75f, 0.8f, T_WOOD); m.Pop(); } break;   // 둥근 초가집
            }
            if (near) { DoorLamp(m, kind == 0 ? -w * 0.22f - 0.85f : 1f, 1.95f, d * 0.5f); Blk(m, V(0, (top + 1f) * 0.5f, 0), V(w + 0.2f, top + 1f, d + 0.4f), true); }
            EndLot();
        }

        // ───────── 배치(광장 분수에서 잰 미터)

        void TownBuildings(Vector3 c, Rng r)
        {
            Vector3 P(float x, float z) => c + V(x, 0, z);
            // 광장 네 귀퉁이
            TownHall(P(17f, 16f), 225f, r); Inn(P(-16.4f, 15.6f), 135f, r); Guild(P(-15.6f, -15.2f), 45f, r); Smithy(P(15.4f, -14.8f), 315f, r);
            // 서쪽 시장 거리
            Shop(P(-27.4f, 8.3f), 180f, "빵집", 6f, 5f, 2, TIMBER, 3, 4, 0, G.C("d9822b"), r); Shop(P(-34.2f, 8.1f), 180f, "꽃집", 5f, 4.6f, 1, PLAIN, 5, 3, 1, G.C("e0648c"), r); Shop(P(-26.6f, -8.2f), 0f, "옷 가게", 5.6f, 4.8f, 2, PLAIN, 2, 5, 3, G.C("8a5cc0"), r); Shop(P(-33.4f, -8.3f), 0f, "물약 가게", 6.4f, 5f, 1, STONE, 1, 2, 2, G.C("3f9a86"), r, true);
            Shop(P(-44f, 13.2f), 180f, "식료품점", 8.4f, 6f, 1, BRICK, 0, 0, 4, G.C("5c9a4a"), r, true); Shop(P(-44.4f, -13f), 0f, "생선 가게", 5.6f, 5f, 2, TIMBER, 4, 1, 8, G.C("4a7fc0"), r); Windmill(P(-57.5f, 2f), 90f, r);
            // 동쪽 거리
            Shop(P(28f, 8.3f), 180f, "서점", 5.4f, 5f, 2, BRICK, 1, 3, 5, G.C("8c5a3c"), r); Bank(P(35f, 11f), 180f, r); MagicTower(P(26.6f, -9f), 0f, r); Shop(P(33.6f, -8.3f), 0f, "우체국", 6.2f, 5f, 1, TIMBER, 3, 0, 6, G.C("d2503f"), r, true);
            School(P(44f, 13.6f), 180f, r); Shop(P(44.4f, -13.2f), 0f, "치료소", 7f, 5.4f, 2, PLAIN, 2, 3, 2, G.C("4fae94"), r); Chapel(P(58.5f, 0f), 270f, r);
            // 살림집: 큰길 뒤 골목
            foreach (var (x, z, yaw, k) in new[] { (-8.8f, 21f, 100f, 0), (9.6f, 25.5f, 250f, 1), (-10.5f, 27f, 120f, 2), (-26f, 17.5f, 170f, 1), (-31.5f, 16.5f, 190f, 3), (-37f, 19.5f, 175f, 4), (27.5f, 18.5f, 190f, 3), (34f, 18f, 175f, 1), (-26.5f, -16.5f, 10f, 4), (-33f, -17f, -8f, 0), (26.5f, -17.4f, 5f, 2), (35.4f, -16.8f, -10f, 1), (-9.6f, -19f, 65f, 4), (9.8f, -19.2f, 290f, 0), (-52f, 15f, 140f, 1), (-53f, -11.5f, 40f, 0), (53.5f, 13.6f, 215f, 0), (53.6f, -13f, 320f, 4), (-22f, 25.5f, 165f, 0), (25f, 27f, 200f, 4) })
                Home(P(x, z), yaw, k, r);
            // 강 남쪽: 농가와 어부 집
            Home(P(-20f, -36f), 60f, 2, r); Home(P(20.5f, -35f), 300f, 4, r); Home(P(29f, -33f), 340f, 0, r); Home(P(-31f, -34.5f), 20f, 1, r); Home(P(13.5f, -46f), 330f, 3, r); Home(P(-13f, -47f), 30f, 0, r);
            // 뒷줄: 지붕만 보임
            foreach (var (x, z) in new[] { (-17f, 34f), (-30f, 28f), (-42f, 25f), (-54f, 25f), (-66f, 14f), (-68f, -8f), (-60f, -19f), (-41f, -20f), (17f, 35f), (32f, 27f), (43f, 24f), (55f, 24f), (67f, 14f), (68f, -12f), (60f, -20f), (43f, -21f), (-40f, -40f), (40f, -41f), (0f, -56f) })
                Home(P(x, z), G.YawTo(P(0, 0) - P(x, z)) * Mathf.Rad2Deg, r.RangeI(0, 3), r, false);
        }
    }
}
