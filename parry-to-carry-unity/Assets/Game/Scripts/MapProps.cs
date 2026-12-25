using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ptc
{
    /// 던전의 조형물 모음. 모두 만화풍: 덩어리는 크고 삐뚤하게, 색은 또렷하게, 잉크 테두리.
    /// 좌표: 벽에 붙는 것은 (0,0,0) = 벽면 발치, +z = 방 안쪽, x = 벽을 따라. 홀로 서는 것은 가운데가 원점.
    public partial class Level
    {
        static readonly Color GOLD = G.C("ccd4fc"), GOLD_D = G.C("9aa6e8"), BONE = G.C("efe8fb"), BONE_D = G.C("cfc3e8"), DARK = G.C("2d2456"), LEAF = G.C("7d9cf4"), LEAF_D = G.C("6a74da"), WAX = G.C("f1ecff"), RED = G.C("a05cf0"), STRAW = G.C("bfb0ea");
        static readonly Color FIRE_V = G.C("ff3d3a"), FIRE_S = G.C("ff9a3e");   // 횃불 · 촛불의 불빛: 1스테이지 붉은빛, 2스테이지 금빛(불꽃 색은 셰이더 Ptc/Map)
        static Color FIRE_L => Sand ? FIRE_S : FIRE_V;
        static readonly Color TREASURE = G.C("efdcab");   // 보물만 옅은 금빛
        static readonly Color[] BOOKS = { G.C("8f6bff"), G.C("5f8df2"), G.C("b783f5"), G.C("6fb4f7"), G.C("7a5ad8"), G.C("c7a4ff"), G.C("4f6fdc"), G.C("9ab4ff") };
        static readonly Color[] POTION = { G.C("8fd6ff"), G.C("b98bff"), G.C("7fa4ff"), G.C("d9a6ff"), G.C("a9e4ff") };
        static readonly Color[] FLAGS = { G.C("8a5cf0"), G.C("6aa4ff"), G.C("a77df4"), G.C("4a74f0"), G.C("b8c4ff") };

        static T Pick<T>(Rng r, T[] a) => a[r.RangeI(0, a.Length - 1)];
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static void Bx(MapMesh m, Color c, float x, float y, float z, float sx, float sy, float sz, float bev = 0.04f, Rng r = null, float wob = 0f, float tap = 0f) { m.col = c; m.Box(V(x, y, z), V(sx, sy, sz), bev, r, wob, tap); }
        static void Lt(MapMesh m, Color c, Vector3 at, int seg, params float[] ry) { m.col = c; m.Lathe(at, seg, ry); }
        static void Bl(MapMesh m, Color c, float x, float y, float z, float rx, float ry, float rz, int seg = 12) { m.col = c; m.Ball(V(x, y, z), V(rx, ry, rz), seg); }

        /// 충돌 상자(지금 Push한 자리 기준). tall = 카메라 팔도 막음(키 큰 것), 아니면 사람만
        bool noBlk;   // 낭떠러지의 볼거리는 충돌 없음
        void Blk(MapMesh m, Vector3 c, Vector3 size, bool tall = false)
        {
            if (noBlk) return;
            var col = Solid(m.World(c), size, tall ? 0 : BARS_LAYER, "prop");
            col.transform.rotation = Quaternion.LookRotation(m.WorldDir(Vector3.forward), UP);
        }

        // ───────── 작은 것

        static void Flame(MapMesh m, Vector3 p, float s, Rng r, float cutY = 0f)
        {
            float ik = m.ink, g = m.glow; var c0 = m.col; m.ink = -(cutY > 0f ? cutY : Mathf.Max(0.01f, m.World(p).y)); m.glow = 1f; m.mode = 1f;   // 불꽃은 테두리가 없어 잉크 자리에 밑동 높이(음수)를 담음: 벽을 걷을 때 받침과 함께 남거나 함께 사라짐
            m.phase = r.Range(0f, 9f);
            m.sway = 0.13f * s; m.Lathe(p, 12, new[] { 0.03f * s, 0f, 0.12f * s, 0.03f * s, 0.176f * s, 0.11f * s, 0.18f * s, 0.2f * s, 0.146f * s, 0.32f * s, 0.096f * s, 0.44f * s, 0.05f * s, 0.56f * s, 0.004f * s, 0.7f * s });
            for (int i = 0; i < 3; i++) { float a = i * 2.1f + 0.5f, h = 0.26f + 0.07f * i; m.phase += 1.7f; m.Lathe(p + V(Mathf.Cos(a) * 0.135f, 0.13f + 0.03f * i, Mathf.Sin(a) * 0.135f) * s, 8, new[] { 0.02f * s, 0f, 0.06f * s, 0.05f * s, 0.045f * s, h * 0.5f * s, 0.004f * s, h * s }); }   // 곁불꽃
            m.col = c0; m.ink = ik; m.glow = g; m.mode = 0f; m.sway = 0f; m.phase = 0f;
        }

        static void Candle2(MapMesh m, Vector3 p, float h, Rng r, float rad = 0.055f)
        {
            m.col = WAX; m.Lathe(p, 9, new[] { rad * 1.35f, 0f, rad * 1.1f, 0.03f, rad, h * 0.6f, rad * 1.08f, h - 0.02f, rad * 0.8f, h });
            m.Ball(p + V(rad * 0.95f, h * 0.62f, 0f), V(rad * 0.35f, h * 0.2f, rad * 0.35f), 7);
            Flame(m, p + UP * (h + 0.005f), rad * 6.5f, r);
        }

        void Barrel2(MapMesh m, Vector3 at, Rng r, float s = 1f, bool lid = true)
        {
            m.Push(at, r.Range(0f, 360f), s); var c = Sh(r.Randf() < 0.5f ? WOODA : WOODB, Vary(r));
            m.col = c; m.Lathe(Vector3.zero, 24, new[] { 0.34f, 0f, 0.4f, 0.16f, 0.445f, 0.36f, 0.455f, 0.5f, 0.445f, 0.64f, 0.4f, 0.86f, 0.35f, 1f }, 0.022f, 12);
            Lt(m, Sh(c, 0.72f), UP * 0.985f, 14, 0.3f, 0f, 0.3f, 0.025f); m.ink = 0.018f;
            foreach (float y in new[] { 0.13f, 0.77f }) { float a = y < 0.5f ? 0.4f : 0.425f, b = y < 0.5f ? 0.43f : 0.4f; Lt(m, IRON_D, UP * y, 20, a, 0f, a + 0.02f, 0.012f, b + 0.02f, 0.088f, b, 0.1f); }
            m.ink = 0.026f; m.Pop();
        }

        void LyingBarrel(MapMesh m, Vector3 at, float rad, float len, float yaw, Rng r, Color? lidC = null)
        {
            float k = rad / 0.455f; m.Push(at + UP * rad, Quaternion.Euler(90f, yaw, 0f)); var c = Sh(WOODB, Vary(r)); m.col = c;
            m.Lathe(-UP * len * 0.5f, 26, new[] { 0.35f * k, 0f, 0.41f * k, len * 0.17f, 0.445f * k, len * 0.36f, 0.455f * k, len * 0.5f, 0.445f * k, len * 0.64f, 0.41f * k, len * 0.83f, 0.35f * k, len }, 0.02f, 14);
            foreach (float y in new[] { -0.36f, -0.17f, 0.17f, 0.36f }) { float q = Mathf.Lerp(0.455f, 0.385f, Mathf.Abs(y) * 2.4f) * k; Lt(m, IRON_D, UP * (y * len - 0.04f * k), 24, q, 0f, q + 0.025f * k, 0.012f, q + 0.025f * k, 0.09f * k, q, 0.1f * k); }
            Lt(m, lidC ?? Sh(WOODA, 1.05f), UP * (len * 0.5f - 0.01f), 22, 0.31f * k, 0f, 0.31f * k, 0.04f);
            m.Pop();
        }

        void Crate2(MapMesh m, Vector3 at, float s, float yaw, Rng r)
        {
            m.Push(at, yaw); var c = Sh(WOODA, Vary(r)); float h = s * 0.5f, t = s * 0.13f; m.ink = 0.022f;
            Bx(m, Sh(c, 0.82f), 0, h, 0, s * 0.94f, s * 0.94f, s * 0.94f, 0.02f);
            foreach (var f in new[] { 0f, 90f, 180f, 270f })
            {
                m.Push(UP * h, f);
                foreach (float x in new[] { -1f, 1f }) Bx(m, c, x * (h - t * 0.5f), 0, h - 0.02f, t, s, 0.07f, 0.015f, r, 0.006f);
                foreach (float y in new[] { -1f, 1f }) Bx(m, Sh(c, 1.05f), 0, y * (h - t * 0.5f), h - 0.01f, s, t, 0.08f, 0.015f, r, 0.006f);
                m.col = Sh(c, 0.95f); m.Box(V(0, 0, h - 0.03f), V(s * 1.12f, t * 0.9f, 0.05f), Quaternion.Euler(0, 0, 45f), 0.015f); m.Pop();
            }
            m.Push(UP * (s - 0.02f)); for (int i = 0; i < 4; i++) Bx(m, Sh(c, i % 2 == 0 ? 1.08f : 0.98f), (-1.5f + i) * s * 0.25f, 0.01f, 0, s * 0.235f, 0.05f, s * 1.01f, 0.012f, r, 0.004f); m.Pop();
            m.ink = 0.026f; m.Pop();
        }

        void Sack(MapMesh m, Vector3 at, float s, Rng r)
        {
            m.Push(at, r.Range(0f, 360f), s); var c = Sh(G.C("b9a8e2"), Vary(r)); m.col = c;
            m.Lathe(Vector3.zero, 14, new[] { 0.22f, 0f, 0.36f, 0.08f, 0.4f, 0.26f, 0.34f, 0.46f, 0.17f, 0.6f, 0.09f, 0.66f, 0.14f, 0.76f, 0.19f, 0.82f }, 0.05f, 5, 0.86f);
            m.col = Sh(ROPE, 0.85f); m.Ring(UP * 0.66f, UP, 0.1f, 0.03f, 9);
            m.ink = 0.012f; m.col = Pick(r, FLAGS); m.Box(V(0.1f, 0.3f, 0.325f), V(0.2f, 0.18f, 0.05f), Quaternion.Euler(-8f, 14f, 9f), 0.01f); m.ink = 0.026f; m.Pop();
        }

        static void Flask(MapMesh m, Vector3 at, float s, Color c, Rng r, int kind = -1)
        {
            if (kind < 0) kind = r.RangeI(0, 2); m.Push(at, 0f, s); m.glow = 0.22f; m.col = c; m.ink = 0.016f;
            if (kind == 0) m.Lathe(Vector3.zero, 12, new[] { 0.07f, 0f, 0.13f, 0.05f, 0.145f, 0.13f, 0.1f, 0.22f, 0.04f, 0.27f, 0.038f, 0.36f, 0.055f, 0.38f });
            else if (kind == 1) m.Lathe(Vector3.zero, 12, new[] { 0.14f, 0f, 0.145f, 0.02f, 0.05f, 0.24f, 0.042f, 0.33f, 0.06f, 0.35f });
            else m.Lathe(Vector3.zero, 12, new[] { 0.085f, 0f, 0.095f, 0.03f, 0.095f, 0.23f, 0.045f, 0.29f, 0.045f, 0.35f, 0.06f, 0.37f });
            m.glow = 0f; m.col = WOODB; m.Lathe(UP * 0.35f, 8, new[] { 0.034f, 0f, 0.044f, 0.08f }); m.glow = 0.5f; m.ink = 0f; m.col = Color.white; m.Ball(V(0.07f, 0.15f, 0.1f), V(0.018f, 0.04f, 0.02f), 6); m.glow = 0f; m.ink = 0.026f; m.Pop();
        }

        /// 귀여운 해골 머리(지름 약 1)
        static void SkullHead(MapMesh m, Vector3 at, Quaternion rot, float s, bool jaw = true, Color? eye = null, Color? bone = null)
        {
            m.Push(at, rot, s); var bc = bone ?? BONE; m.col = bc; m.Ball(V(0, 0.6f, 0), V(0.5f, 0.46f, 0.5f), 18, 0.05f, 3f);
            m.Box(V(0, 0.27f, 0.16f), V(0.56f, 0.28f, 0.5f), 0.1f); foreach (float x in new[] { -1f, 1f }) { m.col = bc; m.Ball(V(x * 0.33f, 0.38f, 0.26f), V(0.13f, 0.1f, 0.14f), 9); }
            float ik = m.ink; m.ink = 0f; m.col = DARK; foreach (float x in new[] { -1f, 1f }) m.Ball(V(x * 0.2f, 0.56f, 0.4f), V(0.145f, 0.17f, 0.11f), 12);
            m.Ball(V(0, 0.38f, 0.46f), V(0.045f, 0.06f, 0.05f), 7);
            if (eye.HasValue) { m.glow = 1f; m.col = eye.Value; foreach (float x in new[] { -1f, 1f }) m.Ball(V(x * 0.2f, 0.55f, 0.49f), V(0.05f, 0.06f, 0.04f), 8); m.glow = 0f; }
            m.ink = ik * 0.6f; m.col = Color.white; for (int i = 0; i < 5; i++) m.Box(V((i - 2f) * 0.1f, 0.13f, 0.385f), V(0.085f, i == 3 ? 0.07f : 0.12f, 0.06f), 0.02f);
            if (jaw) { m.ink = ik; m.col = BONE_D; m.Box(V(0, 0.03f, 0.14f), V(0.46f, 0.13f, 0.46f), 0.06f); }
            m.ink = ik; m.Pop();
        }

        static void Bone(MapMesh m, Vector3 a, Vector3 b, float w)
        {
            m.col = BONE; m.Rod(a, b, w, 7); var d = (b - a).normalized; var s = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : UP).normalized;
            foreach (var p in new[] { a, b }) foreach (float k in new[] { -1f, 1f }) m.Ball(p + s * w * 0.9f * k, w * 1.35f, 8);
        }

        static void BonePile(MapMesh m, Vector3 at, Rng r)
        {
            m.Push(at, r.Range(0f, 360f)); for (int i = 0; i < 5; i++) { float a = r.Range(0f, 6.28f), l = r.Range(0.2f, 0.34f), y = 0.05f + i * 0.035f; var c = V(r.Range(-0.2f, 0.2f), y, r.Range(-0.2f, 0.2f)); var d = V(Mathf.Cos(a), 0.08f, Mathf.Sin(a)) * l; Bone(m, c - d, c + d, 0.045f); }
            SkullHead(m, V(0.1f, 0.1f, 0.12f), Quaternion.Euler(-12f, 20f, 8f), 0.36f, false); m.Pop();
        }

        static void LeafAt(MapMesh m, Vector3 p, Vector3 dir, Vector3 nn, float s, Color c)
        {
            var side = Vector3.Cross(nn, dir).normalized; m.col = c; var pts = MapMesh.Pts(0f, 0f, 0.3f, 0.32f, 0.26f, 0.7f, 0f, 1f, -0.26f, 0.7f, -0.3f, 0.32f);
            for (int i = 0; i < pts.Length; i++) pts[i] *= s; m.Plate(p, side, dir, pts, nn); m.Plate(p, side, dir, pts, -nn);
        }

        /// 풀포기
        static void Grass(MapMesh m, Vector3 at, float s, Color c, Rng r)
        {
            for (int i = 0; i < 7; i++) { float a = r.Range(0f, 6.28f); var o = V(Mathf.Cos(a), 0f, Mathf.Sin(a)); LeafAt(m, at + o * 0.06f * s, (o * 0.55f + UP).normalized, V(-o.z, 0f, o.x), s * r.Range(0.22f, 0.4f), Sh(c, r.Range(0.85f, 1.15f))); }
        }

        void Mushroom(MapMesh m, Vector3 at, float h, float cap, Color c, Rng r, float glow = 0f)
        {
            m.Push(at, r.Range(0f, 360f)); float lean = r.Range(-0.18f, 0.18f) * h; var top = V(lean, h, r.Range(-0.08f, 0.08f) * h);
            m.col = G.C("ece4ff"); m.Tube(MapMesh.Curve(5, Vector3.zero, V(-lean * 0.35f, h * 0.45f, 0), top), k => cap * Mathf.Lerp(0.34f, 0.2f, Mathf.Sqrt(k)), 12);
            m.col = G.C("d9cdf6"); m.Lathe(top + UP * -h * 0.18f, 14, new[] { cap * 0.24f, 0f, cap * 0.42f, -cap * 0.1f, cap * 0.44f, -cap * 0.06f, cap * 0.22f, cap * 0.05f }, 0.08f, 7);
            m.Push(top, Quaternion.Euler(r.Range(-9f, 9f), 0, -lean / Mathf.Max(h, 0.01f) * 60f)); m.glow = glow; m.col = c;
            m.Lathe(Vector3.zero, 24, new[] { cap * 0.2f, cap * 0.02f, cap * 0.86f, -cap * 0.12f, cap, -cap * 0.05f, cap * 0.99f, cap * 0.1f, cap * 0.84f, cap * 0.36f, cap * 0.56f, cap * 0.57f, cap * 0.24f, cap * 0.67f, 0.001f, cap * 0.69f });
            m.ink = 0f; m.col = G.C("f3eeff");
            for (int i = 0; i < 9; i++)
            {
                float e = i == 0 ? 0.12f : i < 4 ? 0.62f : 1.12f, a = i * 2.4f; var d = V(Mathf.Sin(e) * Mathf.Cos(a), Mathf.Cos(e), Mathf.Sin(e) * Mathf.Sin(a));
                var p = V(d.x * cap * 0.98f, d.y * cap * 0.66f + cap * 0.03f, d.z * cap * 0.98f); float q = cap * (i < 4 ? 0.15f : 0.1f);
                m.Push(p, Quaternion.FromToRotation(UP, V(d.x, d.y * 1.5f, d.z).normalized)); m.Ball(Vector3.zero, V(q, q * 0.28f, q), 9); m.Pop();
            }
            m.glow = 0f; m.ink = 0.026f; m.Pop(); m.Pop();
        }

        void CrystalCluster(MapMesh m, Vector3 at, float s, Color c, Rng r, int n = 6)
        {
            m.Push(at, r.Range(0f, 360f)); m.col = G.C("6f62b8"); m.Lathe(Vector3.zero, 9, new[] { 0.62f * s, 0f, 0.55f * s, 0.12f * s, 0.3f * s, 0.24f * s }, 0.12f, 4);
            for (int i = 0; i < n; i++)
            {
                float a = i * 2.4f + r.Range(-0.3f, 0.3f), e = i == 0 ? r.Range(2f, 8f) : r.Range(18f, 42f), h = i == 0 ? 1.7f : r.Range(0.6f, 1.15f), w = i == 0 ? 0.27f : r.Range(0.13f, 0.2f), d = i == 0 ? 0f : 0.26f;
                m.glow = 0.3f; m.col = Sh(c, i == 0 ? 1.02f : r.Range(0.86f, 1.1f));
                m.Crystal(V(Mathf.Cos(a) * d, 0.08f, Mathf.Sin(a) * d) * s, Quaternion.Euler(Mathf.Sin(a) * e, 0, -Mathf.Cos(a) * e) * Quaternion.Euler(0, r.Range(0f, 60f), 0), w * s, h * s);
            }
            m.glow = 0f; m.Pop();
        }

        static void Coin(MapMesh m, Vector3 p, Quaternion q, float s) { m.Push(p, q, s); m.col = TREASURE; m.Lathe(Vector3.zero, 10, new[] { 0.085f, 0f, 0.09f, 0.008f, 0.09f, 0.022f, 0.085f, 0.03f }); m.Pop(); }

        void GoldHeap(MapMesh m, Vector3 at, float rad, float h, Rng r)
        {
            m.Push(at, r.Range(0f, 360f)); m.col = Sh(TREASURE, 0.86f); m.Ball(V(0, -h * 0.12f, 0), V(rad, h, rad * 0.9f), 20, 0.12f, r.Range(0f, 9f)); m.ink = 0.014f;
            for (int i = 0; i < 46; i++) { float a = r.Range(0f, 6.28f), k = Mathf.Sqrt(r.Randf()) * 1.12f, y = k < 1f ? Mathf.Sqrt(1f - k * k) * h - h * 0.1f : 0.01f; var o = V(Mathf.Cos(a) * k * rad, Mathf.Max(y, 0.01f), Mathf.Sin(a) * k * rad * 0.9f); Coin(m, o, Quaternion.Euler(r.Range(-38f, 38f), r.Range(0f, 360f), r.Range(-38f, 38f)), r.Range(0.9f, 1.25f)); }
            m.ink = 0.02f; for (int i = 0; i < 6; i++) { float a = r.Range(0f, 6.28f), k = r.Range(0.3f, 0.95f); m.glow = 0.35f; m.col = Pick(r, POTION); m.Crystal(V(Mathf.Cos(a) * k * rad, Mathf.Sqrt(1f - k * k) * h - h * 0.15f, Mathf.Sin(a) * k * rad * 0.9f), Quaternion.Euler(r.Range(-40f, 40f), r.Range(0f, 90f), r.Range(-40f, 40f)), 0.1f, 0.26f, 6, 0.4f, 0.4f); m.glow = 0f; }
            m.ink = 0.026f; Goblet(m, V(rad * 0.25f, h * 0.78f, 0.1f), Quaternion.Euler(14f, 0, -18f), 1f); m.Pop();
        }

        static void Goblet(MapMesh m, Vector3 p, Quaternion q, float s) { m.Push(p, q, s); m.col = TREASURE; m.ink = 0.018f; m.Lathe(Vector3.zero, 12, new[] { 0.13f, 0f, 0.12f, 0.03f, 0.035f, 0.07f, 0.035f, 0.17f, 0.12f, 0.24f, 0.15f, 0.42f, 0.13f, 0.43f }); m.col = RED; m.Ball(V(0, 0.32f, 0.135f), V(0.04f, 0.04f, 0.025f), 8); m.ink = 0.026f; m.Pop(); }

        static void Sword2(MapMesh m, Vector3 tip, Quaternion q, float s, Color grip)
        {
            m.Push(tip, q, s); m.ink = 0.018f; m.col = G.C("dfe9ff"); m.Slab(MapMesh.Pts(0f, 0f, 0.075f, 0.14f, 0.07f, 1f, -0.07f, 1f, -0.075f, 0.14f), -0.025f, 0.025f, 0.018f);
            Bx(m, GOLD, 0, 1.03f, 0, 0.34f, 0.075f, 0.09f, 0.025f); m.col = grip; m.Rod(V(0, 1.05f, 0), V(0, 1.27f, 0), 0.035f, 8); Bl(m, GOLD, 0, 1.31f, 0, 0.055f, 0.055f, 0.055f, 9); m.ink = 0.026f; m.Pop();
        }

        static void Axe2(MapMesh m, Vector3 at, Quaternion q, float s)
        {
            m.Push(at, q, s); m.ink = 0.018f; m.col = WOODC; m.Rod(Vector3.zero, UP * 1.2f, 0.04f, 8); m.col = G.C("cfdcf6");
            m.Slab(MapMesh.Pts(0.03f, 0.82f, 0.18f, 0.84f, 0.36f, 0.68f, 0.42f, 0.95f, 0.36f, 1.2f, 0.18f, 1.06f, 0.03f, 1.08f), -0.03f, 0.03f, 0.02f); m.ink = 0.026f; m.Pop();
        }

        static void Shield2(MapMesh m, Vector3 at, Quaternion q, float s, Color c, Color c2)
        {
            m.Push(at, q, s); m.Push(Vector3.zero, Quaternion.Euler(90f, 0, 0)); Lt(m, IRON_L, Vector3.zero, 20, 0.44f, 0f, 0.45f, 0.03f, 0.44f, 0.07f, 0.36f, 0.08f); Lt(m, c, UP * 0.05f, 20, 0.37f, 0f, 0.35f, 0.04f, 0.2f, 0.085f, 0.001f, 0.1f); m.Pop();
            m.ink = 0.012f; m.col = c2; for (int i = 0; i < 4; i++) m.Box(V(0, 0, 0.095f), V(0.56f, 0.085f, 0.05f), Quaternion.Euler(0, 0, 45f * i), 0.015f); m.ink = 0.02f; Bl(m, GOLD, 0, 0, 0.13f, 0.1f, 0.1f, 0.07f, 12); m.ink = 0.026f; m.Pop();
        }

        /// 걸개 천: 물결 + 금테 + 문장. torn = 아래가 찢김. 매단 곳 = (0, 0)
        void Cloth(MapMesh m, float w, float h, Color c, Color c2, int emblem, bool torn, Rng r)
        {
            float ph = r.Range(0f, 6f); m.phase = ph; m.sway = 0.045f; float[] cut = new float[13]; for (int i = 0; i < 13; i++) cut[i] = torn ? r.Range(0f, 0.3f) * (i % 2 == 0 ? 1f : 0.35f) : 0f; int notch = r.RangeI(0, 1);
            float Bot(float a) { float k = a * 12f; int i = Mathf.Min((int)k, 11); return h * (1f - Mathf.Lerp(cut[i], cut[i + 1], k - i)) - (torn ? 0f : notch == 0 ? (0.5f - Mathf.Abs(a - 0.5f)) * 0.55f : -(0.5f - Mathf.Abs(a - 0.5f)) * 0.5f); }
            Vector3 S(float a, float b, float lift) => V((a - 0.5f) * w * (1f - 0.05f * b), -Bot(a) * b, 0.07f + lift + 0.045f * Mathf.Sin(a * 9f + ph) * (0.35f + b * 0.65f));
            m.col = c2; m.Sheet(12, 10, (a, b) => S(a, b, 0f), (a, b) => b * b);
            m.col = c; m.Sheet(12, 10, (a, b) => S(0.93f - a * 0.86f, b * 0.95f, 0.012f), (a, b) => b * b, null, false);   // a를 뒤집어 방 쪽을 보게
            // 문장: 천의 곡면을 따라 붙임
            void Mark(Vector2[] p, Color k, float lift)
            {
                float ar = 0f; for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = p[(i + 1) % p.Length]; ar += a.x * b.y - b.x * a.y; } if (ar < 0f) System.Array.Reverse(p);
                var box = new Vector2(9f, -9f); foreach (var q in p) box = new Vector2(Mathf.Min(box.x, q.y), Mathf.Max(box.y, q.y));
                m.col = k; for (int i = 0; i < p.Length; i++) { Vector2 a = p[i], b = p[(i + 1) % p.Length], o = new Vector2(0f, (box.x + box.y) * 0.5f); Vector3 X(Vector2 q) => S(0.5f + q.x / w, (0.42f * h - q.y) / h, lift); m.Sheet(3, 3, (s, t) => X(Vector2.Lerp(Vector2.Lerp(a, b, s), o, t)), (s, t) => 0.2f, null, false); }
            }
            float e = Mathf.Min(w * 0.3f, 0.42f);
            if (emblem == 0) { Mark(MapMesh.Ngon(16, e, e), c2, 0.022f); Mark(MapMesh.Pts(0, e * 0.72f, e * 0.2f, e * 0.2f, e * 0.72f, 0, e * 0.2f, -e * 0.2f, 0, -e * 0.72f, -e * 0.2f, -e * 0.2f, -e * 0.72f, 0, -e * 0.2f, e * 0.2f), Sh(c, 0.9f), 0.032f); }
            else if (emblem == 1) { Mark(MapMesh.Ngon(14, e * 0.85f, e * 0.8f, 0, null, 0, 0, e * 0.12f), BONE, 0.022f); Mark(MapMesh.Pts(-e * 0.45f, -e * 0.4f, e * 0.45f, -e * 0.4f, e * 0.36f, -e * 1.02f, -e * 0.36f, -e * 1.02f), BONE, 0.022f); foreach (float x in new[] { -1f, 1f }) Mark(MapMesh.Ngon(10, e * 0.24f, e * 0.27f, 0, null, 0, x * e * 0.36f, e * 0.04f), DARK, 0.034f); }
            else { for (int i = 0; i < 3; i++) Mark(MapMesh.Pts(-w * 0.42f, 0.3f * h - i * 0.24f * h, 0, 0.18f * h - i * 0.24f * h, w * 0.42f, 0.3f * h - i * 0.24f * h, w * 0.42f, 0.2f * h - i * 0.24f * h, 0, 0.08f * h - i * 0.24f * h, -w * 0.42f, 0.2f * h - i * 0.24f * h), c2, 0.022f); }
            m.sway = 0f; m.phase = 0f; m.col = GOLD; m.Rod(V(-w * 0.5f - 0.14f, 0.02f, 0.08f), V(w * 0.5f + 0.14f, 0.02f, 0.08f), 0.045f, 9); foreach (float x in new[] { -1f, 1f }) m.Ball(V(x * (w * 0.5f + 0.17f), 0.02f, 0.08f), 0.085f, 10);
        }

        /// 두 점 사이에 늘어진 줄과 세모 깃발
        void Pennants(MapMesh m, Vector3 a, Vector3 b, float sag, Rng r)
        {
            float len = Vector3.Distance(a, b); int k = Mathf.Max(3, Mathf.RoundToInt(len / 0.42f)); Vector3 P(float t) => Vector3.Lerp(a, b, t) - UP * sag * 4f * t * (1f - t); var pts = new Vector3[13]; for (int i = 0; i < 13; i++) pts[i] = P(i / 12f);
            m.col = ROPE; m.ink = 0.014f; m.Tube(pts, t => 0.022f, 5); m.ink = 0.026f; m.sway = 0.07f; int c0 = r.RangeI(0, 4);
            for (int i = 0; i < k; i++) { Vector3 p = P((i + 0.12f) / k), q = P((i + 0.88f) / k), t = (p + q) * 0.5f - UP * 0.36f; m.phase = i * 0.8f; m.col = FLAGS[(i + c0) % 5]; m.Sheet(1, 3, (s, w) => Vector3.Lerp(Vector3.Lerp(p, q, s), t, w), (s, w) => w); }
            m.sway = 0f; m.phase = 0f;
        }

        void Vines(MapMesh m, float w, float h, Rng r, Color? flower = null)
        {
            int k = Mathf.Max(2, Mathf.RoundToInt(w / 0.4f)); m.sway = 0.05f;
            for (int i = 0; i < k; i++)
            {
                float x = (i + 0.5f) / k * w - w * 0.5f + r.Range(-0.1f, 0.1f), l = h * r.Range(0.35f, 0.85f), z = r.Range(0.08f, 0.16f); m.phase = r.Range(0f, 6f);
                var p = MapMesh.Curve(4, V(x, h + 0.25f, -0.25f), V(x + r.Range(-0.05f, 0.05f), h + 0.05f, z), V(x + r.Range(-0.14f, 0.14f), h - l * 0.5f, z * 0.9f), V(x + r.Range(-0.18f, 0.18f), h - l, z + 0.03f)); m.col = LEAF_D; m.ink = 0.014f; m.Tube(p, t => Mathf.Lerp(0.035f, 0.014f, t), 5, t => t);
                float sw = m.sway; for (int j = 3; j < p.Length; j++) { float t = j / (float)(p.Length - 1); var c = Sh(j % 3 == 0 ? LEAF_D : LEAF, r.Range(0.9f, 1.12f)); foreach (float s in new[] { -1f, 1f }) LeafAt(m, p[j] + V(0, 0, 0.03f), V(s, r.Range(-0.9f, -0.2f), 0.25f).normalized, V(0, 0.25f, 1f).normalized, r.Range(0.15f, 0.25f), c); if (flower.HasValue && r.Randf() < 0.14f) { m.sway = 0f; m.col = flower.Value; m.Ball(p[j] + V(0, 0, 0.08f), V(0.08f, 0.08f, 0.05f), 8); m.col = GOLD; m.Ball(p[j] + V(0, 0, 0.12f), 0.03f, 6); m.sway = sw; } }
            }
            m.sway = 0f; m.phase = 0f; m.ink = 0.026f;
        }

        void RubblePile(MapMesh m, Vector3 at, float s, Color c, Color c2, Rng r)
        {
            m.Push(at, r.Range(0f, 360f), s); int k = r.RangeI(4, 6);
            for (int i = 0; i < k; i++) { float a = i * 2.4f, d = i == 0 ? 0f : r.Range(0.25f, 0.5f), q = i == 0 ? 0.5f : r.Range(0.2f, 0.36f); m.Push(V(Mathf.Cos(a) * d, q * 0.36f, Mathf.Sin(a) * d), Quaternion.Euler(r.Range(-18f, 18f), r.Range(0f, 90f), r.Range(-18f, 18f))); m.col = Sh(r.Randf() < 0.5f ? c : c2, Vary(r)); m.Box(Vector3.zero, V(q * 1.3f, q * 0.85f, q), 0.06f, r, 0.04f, 0.1f); m.Pop(); }
            m.Pop();
        }

        static void Eyes(MapMesh m, Vector3 p, float s, Color c)   // 어둠 속 눈 두 개
        {
            m.glow = 1f; float ik = m.ink; m.ink = 0f; m.col = c; foreach (float x in new[] { -1f, 1f }) m.Ball(p + V(x * 0.11f * s, 0, 0), V(0.07f * s, 0.09f * s, 0.03f * s), 10); m.glow = 0f; m.col = DARK; foreach (float x in new[] { -1f, 1f }) m.Ball(p + V(x * 0.095f * s, 0f, 0.02f * s), V(0.025f * s, 0.045f * s, 0.02f * s), 7); m.ink = ik;
        }

        void Urn(MapMesh m, Vector3 at, float s, Color c, Color band, Rng r)
        {
            m.Push(at, r.Range(0f, 360f), s); m.col = c; m.Lathe(Vector3.zero, 16, new[] { 0.16f, 0f, 0.2f, 0.04f, 0.34f, 0.26f, 0.36f, 0.42f, 0.27f, 0.62f, 0.14f, 0.72f, 0.14f, 0.8f, 0.2f, 0.85f, 0.19f, 0.89f }); m.ink = 0f; Lt(m, band, UP * 0.3f, 16, 0.36f, 0f, 0.372f, 0.02f, 0.372f, 0.13f, 0.35f, 0.15f); Lt(m, DARK, UP * 0.88f, 12, 0.13f, 0f, 0.13f, 0.02f); m.ink = 0.026f; m.Pop();
        }

        // ───────── 벽에 붙는 큰 것 (폭 w 안에서)

        void GiantCask(MapMesh m, float w, Rng r, MapStyle st)
        {
            float R = 1.18f; LyingBarrel(m, V(0, 0.34f, 0.78f), R, 1.5f, 0f, r);
            foreach (float x in new[] { -0.78f, 0.78f }) { m.col = WOODC; m.Slab(MapMesh.Pts(x - 0.34f, 0f, x + 0.34f, 0f, x + 0.34f * Mathf.Sign(x), 0.74f, x - 0.34f * Mathf.Sign(x), 0.26f), 0.1f, 1.5f, 0.05f); }
            float cy = 0.34f + R; m.ink = 0.02f;
            for (int i = 0; i < 5; i++) { float x = (i - 2) * 0.32f, l = Mathf.Sqrt(Mathf.Max(0.66f - x * x, 0.01f)) * 2f; Bx(m, Sh(WOODA, i % 2 == 0 ? 1.06f : 0.95f), x, cy, 1.58f, 0.3f, l, 0.07f, 0.02f); }
            Bx(m, WOODC, 0, cy + 0.06f, 1.65f, 1.5f, 0.2f, 0.08f, 0.03f); m.ink = 0.026f;
            // 별 도장 + 꼭지 + 넘친 방울
            m.Push(V(0, cy + 0.06f, 1.7f), Quaternion.identity); m.col = st.accent; var star = new Vector2[10]; for (int i = 0; i < 10; i++) { float a = i * Mathf.PI / 5f + Mathf.PI * 0.5f, q = i % 2 == 0 ? 0.24f : 0.11f; star[i] = new Vector2(Mathf.Cos(a) * q, Mathf.Sin(a) * q); } m.Slab(star, -0.02f, 0.05f, 0.015f); m.Pop();
            m.col = GOLD_D; m.Rod(V(0, 0.82f, 1.5f), V(0, 0.8f, 1.98f), 0.065f, 9); m.Rod(V(0, 0.8f, 1.93f), V(0, 0.62f, 1.95f), 0.05f, 8); m.Rod(V(0, 0.82f, 1.82f), V(0, 1.02f, 1.82f), 0.035f, 7); m.Rod(V(-0.12f, 1.02f, 1.82f), V(0.12f, 1.02f, 1.82f), 0.04f, 7);
            m.ink = 0f; m.col = G.C("7a5ac8"); m.Push(V(0, 0.012f, 2.02f)); m.Flat(MapMesh.Ngon(14, 0.42f, 0.27f, 0.12f, r), 0f); m.Pop(); m.ink = 0.026f; m.col = G.C("8a68d8"); m.Lathe(V(0, 0.4f, 1.95f), 7, new[] { 0.012f, 0f, 0.04f, 0.04f, 0.012f, 0.12f });
            if (w > 3.4f) { Barrel2(m, V(-w * 0.5f + 0.42f, 0, 0.5f), r, 0.9f); m.Push(V(w * 0.5f - 0.35f, 0, 0.5f), Quaternion.Euler(-13f, 0, 4f)); Ladder(m, 2.7f); m.Pop(); }
            Blk(m, V(0, 1.2f, 0.85f), V(2.4f, 2.4f, 1.7f), true);
        }

        void Ladder(MapMesh m, float h) { m.col = WOODB; foreach (float x in new[] { -0.22f, 0.22f }) m.Rod(V(x, 0, 0), V(x * 0.85f, h, 0), 0.045f, 7); for (float y = 0.3f; y < h - 0.1f; y += 0.36f) { m.col = WOODA; m.Rod(V(-0.26f, y, 0), V(0.26f, y + 0.015f, 0), 0.034f, 6); } }

        /// 책장 · 약병 선반 · 술병 선반: 살짝 기운 틀 + 칸마다 물건
        void Shelf(MapMesh m, float w, float h, int kind, Rng r, MapStyle st)
        {
            float d = 0.46f; m.Push(V(0, 0, 0.06f), Quaternion.Euler(0, 0, r.Range(-1.6f, 1.6f))); var c = kind == 1 ? G.C("8f6bd8") : WOODB;
            Bx(m, Sh(c, 0.6f), 0, h * 0.5f, 0.05f, w - 0.1f, h - 0.1f, 0.08f, 0.02f);
            foreach (float x in new[] { -1f, 1f }) Bx(m, Sh(c, 1.02f), x * (w * 0.5f - 0.05f), h * 0.5f, d * 0.5f, 0.13f, h, d + 0.05f, 0.035f, r, 0.015f);
            int rows = Mathf.RoundToInt(h / 0.62f); float rh = (h - 0.16f) / rows;
            for (int i = 0; i <= rows; i++) Bx(m, Sh(c, i == rows ? 1.12f : 0.95f), 0, 0.09f + i * rh, d * 0.5f, i == rows || i == 0 ? w + 0.14f : w - 0.12f, i == rows ? 0.16f : 0.085f, i == rows ? d + 0.16f : d, 0.025f, r, 0.012f);
            m.col = GOLD; m.Slab(MapMesh.Pts(-w * 0.3f, 0f, w * 0.3f, 0f, w * 0.2f, 0.16f, 0f, 0.3f, -w * 0.2f, 0.16f).Shift(0, h), d * 0.5f, d * 0.5f + 0.1f, 0.03f);
            m.ink = 0.014f;
            for (int i = 0; i < rows; i++)
            {
                float y = 0.135f + i * rh, x = -w * 0.5f + 0.16f, end = w * 0.5f - 0.16f, room = rh - 0.12f;
                while (x < end - 0.05f)
                {
                    float roll = r.Randf();
                    if (kind == 0)
                    {
                        if (roll < 0.09f) { x += r.Range(0.12f, 0.3f); continue; }
                        if (roll < 0.15f && end - x > 0.34f) { for (int j = 0; j < 3; j++) Bx(m, Pick(r, BOOKS), x + 0.17f, y + 0.04f + j * 0.075f, d * 0.55f, 0.3f - j * 0.03f, 0.07f, 0.28f, 0.015f); x += 0.36f; continue; }
                        if (roll < 0.18f && end - x > 0.3f) { SkullHead(m, V(x + 0.14f, y, d * 0.5f), Quaternion.identity, 0.28f, false); m.ink = 0.014f; x += 0.32f; continue; }
                        float bw = Mathf.Min(r.Range(0.07f, 0.15f), end - x), bh = room * r.Range(0.72f, 1f); bool tilt = roll > 0.9f; var bc = Sh(Pick(r, BOOKS), Vary(r, 0.1f));
                        m.Push(V(x + bw * 0.5f, y, d * 0.55f), Quaternion.Euler(0, 0, tilt ? -9f : 0f)); Bx(m, bc, 0, bh * 0.5f, 0, bw - 0.008f, bh, 0.3f, 0.018f); m.ink = 0f; Bx(m, Mix(bc, GOLD, 0.75f), 0, bh * 0.76f, 0.005f, bw - 0.004f, bh * 0.07f, 0.3f, 0.01f); Bx(m, Mix(bc, GOLD, 0.75f), 0, bh * 0.2f, 0.005f, bw - 0.004f, bh * 0.05f, 0.3f, 0.01f); m.ink = 0.014f; m.Pop(); x += bw + (tilt ? 0.06f : 0.002f);
                    }
                    else if (kind == 1)
                    {
                        if (roll < 0.12f) { x += 0.2f; continue; }
                        if (roll < 0.2f) { SkullHead(m, V(x + 0.15f, y, d * 0.5f), Quaternion.Euler(0, r.Range(-20f, 20f), 0), 0.3f, false); m.ink = 0.014f; x += 0.34f; continue; }
                        Flask(m, V(x + 0.14f, y, d * 0.55f), Mathf.Min(room / 0.46f, 1.05f) * r.Range(0.85f, 1f), Pick(r, POTION), r); m.ink = 0.014f; x += r.Range(0.29f, 0.36f);
                    }
                    else { m.Push(V(x + 0.11f, y + 0.1f, 0.06f), Quaternion.Euler(90f, 0, 0)); Lt(m, Pick(r, new[] { G.C("7f9cf4"), G.C("7a4fc8"), G.C("5f7fe0"), G.C("a98cf0") }), Vector3.zero, 9, 0.09f, 0f, 0.095f, 0.02f, 0.095f, 0.3f, 0.04f, 0.4f, 0.038f, 0.5f, 0.05f, 0.52f); m.Pop(); x += 0.225f; }
                }
            }
            m.ink = 0.026f; m.Pop();
            if (kind == 0 && w > 2f) { m.Push(V(w * 0.34f, 0, 0.98f), Quaternion.Euler(-15f, 0, 2f)); Ladder(m, h * 0.96f); m.Pop(); }
            Blk(m, V(0, h * 0.5f, 0.3f), V(w + 0.1f, h, 0.62f), true);
        }

        void BookPile(MapMesh m, Vector3 at, int n, Rng r) { m.Push(at); for (int i = 0; i < n; i++) { float w = r.Range(0.4f, 0.56f), h = r.Range(0.1f, 0.15f); m.Push(V(r.Range(-0.05f, 0.05f), i * 0.135f + 0.07f, r.Range(-0.05f, 0.05f)), Quaternion.Euler(0, r.Range(-28f, 28f), 0)); var c = Pick(r, BOOKS); m.ink = 0.018f; Bx(m, c, 0, 0, 0, w, h, w * 0.72f, 0.025f); m.ink = 0f; Bx(m, G.C("f1ecff"), 0.02f, 0, 0.03f, w - 0.03f, h * 0.62f, w * 0.7f, 0.01f); m.Pop(); } m.ink = 0.026f; m.Pop(); }

        void Lectern(MapMesh m, Rng r, MapStyle st)   // 펼친 큰 책
        {
            Lt(m, WOODC, Vector3.zero, 10, 0.32f, 0f, 0.3f, 0.09f, 0.1f, 0.18f, 0.085f, 0.8f, 0.16f, 0.95f); m.Push(V(0, 1.04f, 0), Quaternion.Euler(24f, 0, 0)); Bx(m, WOODB, 0, 0, 0, 0.98f, 0.08f, 0.7f, 0.03f);
            Bx(m, RED, 0, 0.06f, 0, 0.9f, 0.05f, 0.6f, 0.02f); foreach (float s in new[] { -1f, 1f }) { float k = s; m.col = G.C("f3efff"); m.Sheet(6, 1, (a, b) => V(k * a * 0.42f, 0.1f + 0.08f * Mathf.Sin(a * 2.6f), (b - 0.5f) * 0.54f), null, null, false); for (int i = 0; i < 4; i++) { m.col = G.C("8f86c8"); m.Stroke(UP, 0.022f, V(k * 0.09f, 0.155f + 0.012f, 0.17f - i * 0.105f), V(k * 0.22f, 0.185f + 0.004f, 0.17f - i * 0.105f), V(k * 0.34f, 0.17f + 0.006f, 0.17f - i * 0.105f)); } }
            m.Pop(); Blk(m, V(0, 0.6f, 0), V(0.8f, 1.2f, 0.6f));
        }

        void Globe(MapMesh m, Vector3 at, float s, Rng r)
        {
            m.Push(at, r.Range(0f, 360f), s); Lt(m, WOODC, Vector3.zero, 12, 0.34f, 0f, 0.32f, 0.07f, 0.08f, 0.14f, 0.07f, 0.42f); m.Push(V(0, 0.88f, 0), Quaternion.Euler(0, 0, 23f)); Bl(m, G.C("6fa8f8"), 0, 0, 0, 0.42f, 0.42f, 0.42f, 20); m.ink = 0f; m.col = LEAF;
            for (int i = 0; i < 7; i++) { float a = i * 1.9f, e = r.Range(0.7f, 2.3f); var d = V(Mathf.Sin(e) * Mathf.Cos(a), Mathf.Cos(e), Mathf.Sin(e) * Mathf.Sin(a)); m.Push(d * 0.405f, Quaternion.FromToRotation(UP, d)); m.Ball(Vector3.zero, V(r.Range(0.1f, 0.19f), 0.035f, r.Range(0.09f, 0.16f)), 9, 0.25f, i); m.Pop(); }
            m.ink = 0.02f; m.col = GOLD; m.Ring(Vector3.zero, Vector3.forward, 0.48f, 0.03f, 22); m.Pop(); m.ink = 0.026f; m.Pop(); Blk(m, at + UP * 0.6f, V(0.8f, 1.2f, 0.8f) * s);
        }

        void Table(MapMesh m, float w, float d, float h, Rng r)
        {
            foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) Bx(m, WOODC, x * (w * 0.5f - 0.14f), h * 0.5f, z * (d * 0.5f - 0.13f), 0.14f, h, 0.14f, 0.03f, r, 0.015f, 0.12f);
            int k = 4; for (int i = 0; i < k; i++) Bx(m, Sh(WOODA, i % 2 == 0 ? 1.04f : 0.95f), 0, h + 0.04f, (i - (k - 1) * 0.5f) * d / k, w + r.Range(-0.06f, 0.06f), 0.1f, d / k - 0.01f, 0.025f, r, 0.01f);
        }

        void Cauldron(MapMesh m, Vector3 at, float s, Color brew, Rng r, bool tripod)
        {
            m.Push(at, r.Range(0f, 360f), s); for (int i = 0; i < 5; i++) { float a = i * 1.257f; m.col = Sh(WOODC, Vary(r)); m.Rod(V(Mathf.Cos(a) * 0.62f, 0.07f, Mathf.Sin(a) * 0.62f), V(Mathf.Cos(a) * 0.08f, 0.14f, Mathf.Sin(a) * 0.08f), 0.09f, 8); }
            Flame(m, V(0, 0.1f, 0), 1.5f, r); Flame(m, V(0.3f, 0.06f, 0.12f), 1f, r); Flame(m, V(-0.24f, 0.06f, 0.2f), 1.05f, r); Flame(m, V(0.02f, 0.06f, -0.32f), 1f, r);
            for (int i = 0; i < 3; i++) { float a = i * 2.094f + 0.5f; m.col = IRON_D; m.Rod(V(Mathf.Cos(a) * 0.62f, 0f, Mathf.Sin(a) * 0.62f), V(Mathf.Cos(a) * 0.44f, 0.55f, Mathf.Sin(a) * 0.44f), 0.06f, 7); }
            Lt(m, G.C("59508c"), UP * 0.38f, 24, 0.24f, 0f, 0.56f, 0.12f, 0.7f, 0.36f, 0.68f, 0.6f, 0.56f, 0.76f, 0.56f, 0.8f, 0.7f, 0.84f, 0.71f, 0.92f, 0.6f, 0.93f);
            m.ink = 0f; m.glow = 0.6f; Lt(m, brew, UP * 1.27f, 22, 0.59f, 0f, 0.59f, 0.03f); m.mode = 2f; for (int i = 0; i < 7; i++) { float a = i * 2.4f, d = 0.12f + 0.055f * i; m.sway = 0.03f; m.phase = i * 1.3f; m.col = Mix(brew, Color.white, 0.3f); m.Ball(V(Mathf.Cos(a) * d, 1.31f, Mathf.Sin(a) * d), r.Range(0.05f, 0.12f), 9); } m.mode = 0f; m.sway = 0f; m.glow = 0f; m.ink = 0.026f;
            m.col = brew; m.glow = 0.4f; m.Lathe(V(0.6f, 0.92f, 0.3f), 7, new[] { 0.02f, 0f, 0.07f, 0.06f, 0.05f, 0.3f }); m.glow = 0f; m.col = WOODA; m.Rod(V(-0.2f, 1.2f, 0.1f), V(-0.75f, 1.95f, 0.28f), 0.045f, 7);
            if (tripod) { foreach (float a in new[] { 0.3f, 2.4f, 4.5f }) { m.col = WOODB; m.Rod(V(Mathf.Cos(a) * 1.05f, 0, Mathf.Sin(a) * 1.05f), V(-Mathf.Cos(a) * 0.1f, 2.35f, -Mathf.Sin(a) * 0.1f), 0.06f, 7); } m.col = ROPE; m.Ring(UP * 2.16f, UP, 0.12f, 0.05f, 9); }
            m.Pop(); Blk(m, at + UP * 0.65f, V(1.4f, 1.3f, 1.4f) * s);
        }

        /// 감방: 돌기둥 사이 쇠창살, 안에 짚더미와 앉은 해골
        void Cell(MapMesh m, float w, Rng r, MapStyle st, bool open)
        {
            float d = 1.25f, h = 2.7f;
            foreach (float x in new[] { -1f, 1f }) { for (float y = 0.24f; y < h - 0.1f; y += 0.48f) Bx(m, Sh(st.trim, Vary(r)), x * (w * 0.5f - 0.2f), y, d * 0.5f, 0.44f, 0.47f, d, 0.06f, r, 0.02f); }
            Bx(m, st.cap, 0, h + 0.08f, d * 0.5f + 0.02f, w + 0.2f, 0.34f, d + 0.14f, 0.07f, r, 0.02f); m.col = IRON_L; for (int i = 0; i < 7; i++) m.Lathe(V((i - 3) * w / 7.6f, h + 0.24f, d), 7, new[] { 0.075f, 0f, 0.05f, 0.05f, 0.004f, 0.28f });
            float iw = w - 0.84f; m.col = IRON_L; int n = Mathf.RoundToInt(iw / 0.27f);
            for (int i = 0; i <= n; i++) { float x = -iw * 0.5f + iw * i / n; if (open && i > n * 0.55f && i < n) continue; m.Rod(V(x, 0, d - 0.12f), V(x + r.Range(-0.02f, 0.02f), h - 0.08f, d - 0.12f), 0.05f, 8); }
            foreach (float y in new[] { 0.55f, 1.85f }) { m.col = IRON_D; m.Box(V(open ? -iw * 0.22f : 0, y, d - 0.12f), V(open ? iw * 0.56f : iw, 0.13f, 0.15f), 0.03f); }
            if (open)
            {   // 열린 문짝
                m.Push(V(iw * 0.5f, 0, d - 0.1f), Quaternion.Euler(0, 62f, 0)); for (int i = 0; i < 5; i++) { m.col = IRON_L; m.Rod(V(-0.12f - i * 0.25f, 0.06f, 0), V(-0.12f - i * 0.25f, h - 0.25f, 0), 0.048f, 8); } foreach (float y in new[] { 0.3f, 1.2f, 2.2f }) Bx(m, IRON_D, -0.62f, y, 0, 1.2f, 0.12f, 0.13f, 0.03f); m.Pop();
            }
            else { Bx(m, GOLD_D, iw * 0.2f, 1.2f, d - 0.02f, 0.3f, 0.34f, 0.14f, 0.05f); m.ink = 0f; Bl(m, DARK, iw * 0.2f, 1.22f, d + 0.06f, 0.045f, 0.045f, 0.02f, 8); Bx(m, DARK, iw * 0.2f, 1.14f, d + 0.055f, 0.03f, 0.1f, 0.02f, 0.005f); m.ink = 0.026f; }
            m.col = STRAW; m.Ball(V(-iw * 0.2f, 0.05f, 0.5f), V(iw * 0.3f, 0.2f, 0.42f), 12, 0.3f, 2f); for (int i = 0; i < 12; i++) { float a = r.Range(0f, 6.28f); var o = V(-iw * 0.2f + Mathf.Cos(a) * iw * 0.26f, 0.13f, 0.5f + Mathf.Sin(a) * 0.36f); m.ink = 0.01f; m.Rod(o, o + V(Mathf.Cos(a) * 0.3f, r.Range(0.02f, 0.2f), Mathf.Sin(a) * 0.3f), 0.018f, 4); } m.ink = 0.026f;
            Skeleton(m, V(-iw * 0.2f, 0.18f, 0.32f), r);
            m.col = BONE; for (int i = 0; i < 6; i++) m.Stroke(Vector3.forward, 0.05f, V(iw * 0.12f + (i % 5) * 0.11f, i == 5 ? 1.5f : 1.82f, 0.06f), i == 5 ? V(iw * 0.12f + 0.5f, 1.86f, 0.06f) : V(iw * 0.12f + (i % 5) * 0.11f + 0.02f, 1.48f, 0.06f));   // 날짜 센 자국
            Blk(m, V(0, h * 0.5f, d * 0.5f), V(w, h, d), true); if (open) Blk(m, V(iw * 0.5f - 0.35f, 1f, d + 0.4f), V(0.8f, 2f, 0.9f));
        }

        void Skeleton(MapMesh m, Vector3 at, Rng r)
        {
            m.Push(at, r.Range(-20f, 20f)); m.col = BONE; m.ink = 0.018f; m.Tube(MapMesh.Curve(4, V(0, 0.05f, 0), V(0, 0.32f, -0.06f), V(0, 0.66f, 0.02f)), k => 0.045f, 7); for (int i = 0; i < 3; i++) m.Ring(V(0, 0.34f + i * 0.11f, 0.03f), V(0, 1, 0.12f), 0.17f - i * 0.012f, 0.026f, 13, 0.72f);
            Bl(m, BONE, 0, 0.08f, 0, 0.19f, 0.1f, 0.13f); foreach (float s in new[] { -1f, 1f }) { Bone(m, V(s * 0.12f, 0.08f, 0.05f), V(s * 0.24f, 0.36f, 0.36f), 0.036f); Bone(m, V(s * 0.24f, 0.36f, 0.36f), V(s * 0.27f, 0.02f, 0.62f), 0.034f); Bone(m, V(s * 0.2f, 0.62f, 0.02f), V(s * 0.31f, 0.36f, 0.16f), 0.03f); Bone(m, V(s * 0.31f, 0.36f, 0.16f), V(s * 0.24f, 0.4f, 0.4f), 0.027f); } m.ink = 0.022f;
            SkullHead(m, V(0, 0.64f, 0.06f), Quaternion.Euler(12f, r.Range(-20f, 20f), r.Range(-14f, 14f)), 0.46f); m.ink = 0.026f; m.Pop();
        }

        void HangCage(MapMesh m, Rng r)
        {
            Bx(m, IRON_D, 0, 3.02f, 0.06f, 0.3f, 0.4f, 0.12f, 0.03f); m.col = IRON_D; m.Tube(MapMesh.Curve(4, V(0, 3.0f, 0), V(0, 3.12f, 0.6f), V(0, 3.1f, 1.02f)), k => 0.06f, 8); m.Rod(V(0, 2.75f, 0.05f), V(0, 3.05f, 0.62f), 0.045f, 7);
            Chain(m, V(0, 3.06f, 0.98f), V(0, 2.72f, 0.98f), 0f, 0.075f); m.Push(V(0, 1.42f, 0.98f), Quaternion.Euler(3f, r.Range(0f, 45f), -3f)); Lt(m, IRON_D, Vector3.zero, 14, 0.44f, 0f, 0.47f, 0.05f, 0.44f, 0.1f); Lt(m, IRON_D, UP * 1.06f, 14, 0.36f, 0f, 0.36f, 0.05f, 0.12f, 0.22f, 0.04f, 0.26f);
            for (int i = 0; i < 9; i++) { float a = i * 0.698f; var o = V(Mathf.Cos(a), 0, Mathf.Sin(a)); m.col = IRON_L; m.Tube(MapMesh.Curve(3, o * 0.41f + UP * 0.08f, o * 0.5f + UP * 0.55f, o * 0.34f + UP * 1.08f), k => 0.032f, 6); } SkullHead(m, V(0, 0.1f, 0.02f), Quaternion.Euler(0, 20f, 10f), 0.5f); m.Pop();
        }

        void Shackles(MapMesh m, Rng r) { foreach (float x in new[] { -0.42f, 0.42f }) { m.col = IRON_D; m.Push(V(x, 2.15f, 0.04f), Quaternion.Euler(90f, 0, 0)); m.Lathe(Vector3.zero, 10, new[] { 0.13f, 0f, 0.13f, 0.05f }); m.Pop(); m.col = IRON_L; m.Ring(V(x, 2.1f, 0.12f), Vector3.right, 0.08f, 0.026f, 10); Chain(m, V(x, 2.03f, 0.12f), V(x * 1.3f, 1.3f, 0.14f), 0f, 0.06f); m.col = IRON_D; m.Ring(V(x * 1.32f, 1.16f, 0.15f), V(0.3f, 0.2f, 1f), 0.13f, 0.045f, 12); } }

        void Oven(MapMesh m, float w, Rng r, MapStyle st)   // 화덕
        {
            var c = st.trim; for (int i = 0; i < 3; i++) foreach (float x in new[] { -1f, 1f }) Bx(m, Sh(c, Vary(r)), x * 0.98f, 0.26f + i * 0.5f, 0.72f, 0.56f, 0.5f, 1.3f, 0.07f, r, 0.02f); Bx(m, Sh(c, 0.6f), 0, 0.8f, 0.34f, 1.6f, 1.6f, 0.5f, 0.05f); Bx(m, Sh(c, 0.9f), 0, 0.12f, 0.8f, 1.6f, 0.24f, 1.2f, 0.05f);
            const int N = 7; for (int i = 0; i < N; i++) { float a = Mathf.PI * (i + 0.5f) / N; m.Push(V(Mathf.Cos(a) * 0.86f, 1.36f + Mathf.Sin(a) * 0.52f, 0.74f), Quaternion.Euler(0, 0, a * Mathf.Rad2Deg - 90f)); m.col = Sh(i == 3 ? st.accent : st.cap, Vary(r, 0.04f)); m.Box(Vector3.zero, V(0.42f, 0.42f, 1.36f), 0.06f, r, 0.015f); m.Pop(); }
            Bx(m, c, 0, 2.2f, 0.62f, 2.3f, 0.4f, 1.16f, 0.08f, r, 0.02f); Bx(m, Sh(c, 0.94f), 0, 2.75f, 0.5f, 1.3f, 0.8f, 0.9f, 0.08f, r, 0.03f, 0.18f); Bx(m, st.cap, 0, 3.24f, 0.48f, 1.26f, 0.24f, 0.92f, 0.06f, r, 0.02f);
            for (int i = 0; i < 3; i++) { m.col = WOODC; m.Rod(V(-0.45f, 0.3f + i * 0.02f, 0.6f + i * 0.2f), V(0.45f, 0.34f, 0.72f + i * 0.14f), 0.09f, 8); } Flame(m, V(0, 0.4f, 0.78f), 2f, r); Flame(m, V(-0.34f, 0.36f, 0.82f), 1.4f, r); Flame(m, V(0.36f, 0.36f, 0.8f), 1.5f, r);
            Glow(m.World(V(0, 0.9f, 1.7f)), FIRE_L, 5.5f, 1.4f, true); Blk(m, V(0, 1.2f, 0.72f), V(2.5f, 2.4f, 1.44f), true);
            if (w > 3.6f) { m.Push(V(w * 0.5f - 0.36f, 0, 0.4f)); Barrel2(m, Vector3.zero, r, 0.75f); m.Pop(); }
        }

        void AlchemyBench(MapMesh m, float w, Rng r, MapStyle st)
        {
            w = Mathf.Min(w, 2.7f); m.Push(V(0, 0, 0.55f)); Table(m, w, 0.86f, 0.92f, r); float y = 1.02f; Flask(m, V(-w * 0.36f, y, 0.1f), 1.7f, POTION[0], r, 0); Flask(m, V(-w * 0.13f, y + 0.32f, -0.05f), 1.45f, POTION[1], r, 0); m.col = IRON_D; m.Ring(V(-w * 0.13f, y + 0.36f, -0.05f), UP, 0.17f, 0.025f, 12); foreach (float a in new[] { 0f, 2.1f, 4.2f }) m.Rod(V(-w * 0.13f + Mathf.Cos(a) * 0.24f, y, -0.05f + Mathf.Sin(a) * 0.24f), V(-w * 0.13f + Mathf.Cos(a) * 0.17f, y + 0.36f, -0.05f + Mathf.Sin(a) * 0.17f), 0.02f, 5); Flame(m, V(-w * 0.13f, y, -0.05f), 0.6f, r);
            m.ink = 0.014f; m.col = G.C("d8f4ff"); m.glow = 0.12f; m.Tube(MapMesh.Curve(6, V(-w * 0.13f, y + 0.95f, -0.05f), V(0.02f, y + 1.18f, -0.05f), V(0.2f, y + 0.95f, 0f), V(0.12f, y + 0.72f, 0.05f), V(0.32f, y + 0.6f, 0f), V(0.36f, y + 0.42f, 0f)), k => 0.032f, 7); m.glow = 0f; Flask(m, V(0.36f, y, 0f), 1.15f, POTION[2], r, 1);
            m.Push(V(w * 0.34f, y, 0.02f)); BookPile(m, Vector3.zero, 2, r); m.Pop(); Candle2(m, V(w * 0.44f, y, 0.28f), 0.2f, r); SkullHead(m, V(w * 0.2f, y, 0.26f), Quaternion.Euler(0, -14f, 0), 0.3f, false); Blk(m, V(0, 0.6f, 0), V(w, 1.2f, 0.9f)); m.Pop();
        }

        void Herbs(MapMesh m, float w, Rng r) { var a = V(-w * 0.5f, 2.9f, 0.14f); var b = V(w * 0.5f, 2.95f, 0.14f); m.col = ROPE; m.Tube(MapMesh.Curve(4, a, V(0, 2.72f, 0.16f), b), k => 0.025f, 5); int k2 = Mathf.RoundToInt(w / 0.42f); for (int i = 0; i < k2; i++) { float t = (i + 0.5f) / k2; var p = Vector3.Lerp(a, b, t) - UP * 0.2f * 4f * t * (1f - t); var c = i % 3 == 1 ? G.C("b87bff") : i % 3 == 2 ? G.C("7fb0ff") : LEAF; m.sway = 0.02f; m.phase = i; for (int j = 0; j < 8; j++) LeafAt(m, p + V((j - 3.5f) * 0.02f, -0.05f, 0.02f * (j % 3)), V((j - 3.5f) * 0.14f, -1f, 0.1f * (j % 2)).normalized, V(0, 0.1f, 1f).normalized, r.Range(0.34f, 0.52f), Sh(c, r.Range(0.85f, 1.12f))); m.sway = 0f; m.col = RED; m.Ring(p - UP * 0.06f, UP, 0.045f, 0.022f, 7); } }

        void MineCart(MapMesh m, float w, Rng r, MapStyle st)
        {
            m.Push(V(0, 0, 0.72f)); foreach (float z in new[] { -0.34f, 0.34f }) Bx(m, IRON_L, 0, 0.12f, z, w - 0.2f, 0.09f, 0.1f, 0.02f); for (float x = -w * 0.5f + 0.3f; x < w * 0.5f - 0.1f; x += 0.55f) Bx(m, Sh(WOODC, Vary(r)), x, 0.045f, 0, 0.2f, 0.1f, 1.15f, 0.03f, r, 0.02f);
            float cx = -w * 0.12f; foreach (float x in new[] { -0.4f, 0.4f }) foreach (float z in new[] { -0.36f, 0.36f }) { m.Push(V(cx + x, 0.33f, z), Quaternion.Euler(90f, 0, 0)); Lt(m, IRON_D, UP * -0.06f, 16, 0.2f, 0f, 0.21f, 0.02f, 0.21f, 0.1f, 0.2f, 0.12f); Lt(m, GOLD_D, UP * -0.09f, 8, 0.07f, 0f, 0.07f, 0.18f); m.Pop(); }
            Bx(m, WOODB, cx, 0.86f, 0, 1.3f, 0.74f, 0.86f, 0.05f, r, 0.012f, -0.14f); foreach (float y in new[] { 0.56f, 1.17f }) Bx(m, IRON_D, cx, y, 0, y < 1f ? 1.28f : 1.56f, 0.13f, y < 1f ? 0.92f : 1.08f, 0.03f); for (int i = 0; i < 6; i++) { float a = i * 1.05f; m.glow = 0.3f; m.col = i % 2 == 0 ? st.accent : st.accent2; m.Crystal(V(cx + Mathf.Cos(a) * 0.36f, 1.08f, Mathf.Sin(a) * 0.22f), Quaternion.Euler(Mathf.Sin(a) * 26f, i * 20f, -Mathf.Cos(a) * 26f), 0.17f, r.Range(0.45f, 0.75f)); m.glow = 0f; }
            m.Pop(); Pickaxe(m, V(w * 0.36f, 0f, 0.42f), Quaternion.Euler(-14f, 20f, 12f)); Blk(m, V(cx, 0.65f, 0.72f), V(1.5f, 1.3f, 1.1f));
        }

        static void Pickaxe(MapMesh m, Vector3 at, Quaternion q) { m.Push(at, q); m.col = WOODB; m.Rod(Vector3.zero, UP * 1.25f, 0.045f, 8); m.col = IRON_L; m.Tube(MapMesh.Curve(5, V(-0.52f, 0.98f, 0), V(0, 1.24f, 0), V(0.52f, 0.98f, 0)), k => 0.018f + 0.06f * Mathf.Sin(k * Mathf.PI), 8); m.Pop(); }

        void Sarcophagus(MapMesh m, float w, Rng r, MapStyle st)
        {
            m.Push(V(0, 0, 0.72f)); Bx(m, Sh(st.trim, 0.9f), 0, 0.12f, 0, 2.5f, 0.24f, 1.24f, 0.05f, r, 0.015f); Bx(m, st.trim, 0, 0.55f, 0, 2.24f, 0.66f, 0.98f, 0.06f, r, 0.015f, -0.03f); m.ink = 0f; Bx(m, G.C("3d2f63"), 0, 0.875f, 0, 2.02f, 0.03f, 0.78f, 0.005f); m.glow = 0.8f; Bx(m, st.accent2, 0.1f, 0.885f, 0.3f, 1.5f, 0.02f, 0.12f, 0.005f); m.glow = 0f; m.ink = 0.026f; for (int i = 0; i < 4; i++) { Bx(m, st.cap, (i - 1.5f) * 0.52f, 0.56f, 0.5f, 0.36f, 0.42f, 0.07f, 0.03f); }
            m.Push(V(0.12f, 1.0f, -0.12f), Quaternion.Euler(5f, 9f, 0)); Bx(m, st.cap, 0, 0, 0, 2.36f, 0.24f, 1.08f, 0.07f, r, 0.015f); Bl(m, st.trim, -0.72f, 0.2f, 0, 0.3f, 0.2f, 0.27f, 14); Bx(m, st.trim, 0.2f, 0.17f, 0, 1.3f, 0.2f, 0.6f, 0.09f, r, 0.02f, 0.2f); m.ink = 0f; m.col = DARK; foreach (float z in new[] { -0.1f, 0.1f }) m.Ball(V(-0.78f, 0.37f, z), V(0.06f, 0.04f, 0.05f), 8); m.ink = 0.026f; m.Push(V(0.24f, 0.3f, 0), Quaternion.Euler(0, 0, 90f)); Sword2(m, V(0, -0.72f, 0), Quaternion.Euler(0, 90f, 0), 0.9f, RED); m.Pop(); m.Pop(); Blk(m, V(0, 0.6f, 0), V(2.5f, 1.2f, 1.24f)); m.Pop();
            foreach (float x in new[] { -1f, 1f }) if (w > 3.2f) Candelabra(m, V(x * (w * 0.5f - 0.3f), 0, 0.5f), r);
        }

        void Candelabra(MapMesh m, Vector3 at, Rng r) { m.Push(at, r.Range(-30f, 30f)); Lt(m, IRON_D, Vector3.zero, 10, 0.26f, 0f, 0.24f, 0.06f, 0.05f, 0.14f, 0.04f, 1.2f, 0.08f, 1.26f); m.col = IRON_D; foreach (float s in new[] { -1f, 1f }) { m.Tube(MapMesh.Curve(4, V(0, 0.95f, 0), V(s * 0.24f, 0.92f, 0), V(s * 0.3f, 1.12f, 0)), k => 0.032f, 6); Lt(m, IRON_D, V(s * 0.3f, 1.1f, 0), 9, 0.05f, 0f, 0.11f, 0.04f); Candle2(m, V(s * 0.3f, 1.14f, 0), 0.2f, r); } Lt(m, IRON_D, UP * 1.24f, 9, 0.05f, 0f, 0.12f, 0.04f); Candle2(m, UP * 1.28f, 0.28f, r); m.Pop(); }

        void Coffin(MapMesh m, Rng r)   // 벽에 기댄 관: 뚜껑이 열리고 눈 두 개
        {
            var p = MapMesh.Pts(-0.3f, 0f, 0.3f, 0f, 0.52f, 1.5f, 0.3f, 2.1f, -0.3f, 2.1f, -0.52f, 1.5f); m.Push(V(0, 0, 0.42f), Quaternion.Euler(-7f, 0, 3f)); m.col = WOODC; m.Slab(p, -0.32f, 0.14f, 0.05f); m.col = DARK; m.ink = 0f; for (int i = 0; i < p.Length; i++) p[i] = new Vector2(p[i].x * 0.82f, 0.1f + p[i].y * 0.9f); m.Slab(p, 0.1f, 0.15f, 0.004f); m.ink = 0.026f; Eyes(m, V(0.05f, 1.5f, 0.17f), 1.15f, G.C("9fe0ff"));
            m.Push(V(0.62f, 0f, 0.26f), Quaternion.Euler(0, 48f, -5f)); m.col = WOODB; m.Slab(MapMesh.Pts(-0.3f, 0f, 0.3f, 0f, 0.52f, 1.5f, 0.3f, 2.1f, -0.3f, 2.1f, -0.52f, 1.5f), -0.05f, 0.06f, 0.03f); Bx(m, GOLD, 0, 1.35f, 0.08f, 0.12f, 0.7f, 0.05f, 0.02f); Bx(m, GOLD, 0, 1.45f, 0.08f, 0.46f, 0.12f, 0.05f, 0.02f); m.Pop(); m.Pop(); Blk(m, V(0.2f, 1f, 0.45f), V(1.7f, 2.1f, 0.9f), true);
        }

        void Tombs(MapMesh m, float w, Rng r, MapStyle st) { int k = Mathf.Max(2, Mathf.RoundToInt(w / 1.1f)); for (int i = 0; i < k; i++) { float x = (i + 0.5f) / k * w - w * 0.5f, h = r.Range(0.9f, 1.3f); m.Push(V(x, 0, r.Range(0.4f, 0.6f)), Quaternion.Euler(r.Range(-7f, 3f), r.Range(-8f, 8f), r.Range(-9f, 9f))); var q = new List<Vector2> { new Vector2(-0.34f, -0.05f), new Vector2(0.34f, -0.05f) }; for (int j = 0; j <= 8; j++) { float a = Mathf.PI * j / 8f; q.Add(new Vector2(Mathf.Cos(a) * 0.34f, h - 0.34f + Mathf.Sin(a) * 0.34f)); } m.col = Sh(i % 2 == 0 ? st.trim : st.cap, Vary(r)); m.Slab(q.ToArray(), -0.12f, 0.12f, 0.05f); m.ink = 0f; m.col = Sh(st.trim, 0.55f); if (i % 2 == 0) { m.Slab(MapMesh.Pts(-0.045f, h * 0.36f, 0.045f, h * 0.36f, 0.045f, h * 0.84f, -0.045f, h * 0.84f), 0.11f, 0.135f, 0.004f); m.Slab(MapMesh.Pts(-0.16f, h * 0.62f, 0.16f, h * 0.62f, 0.16f, h * 0.71f, -0.16f, h * 0.71f), 0.11f, 0.135f, 0.004f); } else for (int j = 0; j < 3; j++) m.Stroke(Vector3.forward, 0.05f, V(-0.2f, h * (0.66f - j * 0.13f), 0.13f), V(0.18f - j * 0.05f, h * (0.665f - j * 0.13f), 0.13f)); m.ink = 0.026f; m.Pop(); Grass(m, V(x + 0.3f, 0, 0.72f), 0.8f, LEAF_D, r); } Blk(m, V(0, 0.6f, 0.5f), V(w, 1.2f, 0.7f)); }

        void Knight(MapMesh m, Rng r, MapStyle st, bool headless)
        {
            var c = st.cap; var d = st.trim; m.Push(V(0, 0, 0.66f)); Bx(m, Sh(d, 0.9f), 0, 0.14f, 0, 1.12f, 0.28f, 1.06f, 0.06f, r, 0.015f); Bx(m, d, 0, 0.42f, 0, 0.92f, 0.3f, 0.88f, 0.05f, r, 0.015f); foreach (float s in new[] { -1f, 1f }) { Lt(m, c, V(s * 0.16f, 0.56f, 0), 10, 0.15f, 0f, 0.13f, 0.08f, 0.12f, 0.46f); Bl(m, d, s * 0.16f, 0.62f, 0.1f, 0.14f, 0.09f, 0.2f, 10); }
            Lt(m, d, UP * 0.92f, 14, 0.4f, 0f, 0.3f, 0.2f, 0.28f, 0.26f); Lt(m, c, UP * 1.16f, 14, 0.27f, 0f, 0.36f, 0.24f, 0.36f, 0.4f, 0.2f, 0.52f); foreach (float s in new[] { -1f, 1f }) { Bl(m, d, s * 0.4f, 1.58f, 0, 0.2f, 0.18f, 0.2f, 12); m.col = c; m.Tube(MapMesh.Curve(4, V(s * 0.44f, 1.5f, 0.02f), V(s * 0.46f, 1.22f, 0.16f), V(s * 0.12f, 1.22f, 0.42f)), k => 0.1f, 8); } Bl(m, d, 0, 1.24f, 0.44f, 0.14f, 0.12f, 0.12f, 10);
            Sword2(m, V(0, 0.55f, 0.47f), Quaternion.identity, 0.82f, d); if (!headless) { Lt(m, c, UP * 1.68f, 14, 0.2f, 0f, 0.27f, 0.08f, 0.28f, 0.3f, 0.22f, 0.44f, 0.001f, 0.54f); m.ink = 0f; Bx(m, DARK, 0, 1.92f, 0.25f, 0.34f, 0.06f, 0.1f, 0.01f); Bx(m, DARK, 0, 1.83f, 0.26f, 0.05f, 0.2f, 0.09f, 0.01f); m.ink = 0.026f; m.col = RED; m.Tube(MapMesh.Curve(4, V(0, 2.2f, 0), V(0, 2.5f, -0.12f), V(0, 2.36f, -0.42f)), k => 0.1f * (1f - k * 0.7f), 8); } else { m.col = Sh(d, 0.7f); m.Lathe(UP * 1.66f, 9, new[] { 0.16f, 0f, 0.13f, 0.05f }, 0.12f, 4); m.Push(V(0.85f, 0.2f, 0.4f), Quaternion.Euler(80f, 30f, 0)); Lt(m, c, UP * -0.25f, 14, 0.2f, 0f, 0.27f, 0.08f, 0.28f, 0.3f, 0.22f, 0.44f, 0.001f, 0.54f); m.Pop(); }
            Blk(m, V(0, 1f, 0), V(1.1f, 2f, 1.1f), true); m.Pop();
        }

        void BigSkull(MapMesh m, Vector3 at, float yaw, float s, Rng r, bool horns)
        {
            m.Push(at, yaw); m.ink = 0.036f; SkullHead(m, V(0, -0.04f, 0), Quaternion.Euler(-6f, 0, 5f), s, true, horns ? G.C("8fd6ff") : (Color?)null); if (horns) foreach (float x in new[] { -1f, 1f }) { m.col = BONE_D; m.Tube(MapMesh.Curve(5, V(x * 0.4f, 0.8f, 0) * s, V(x * 0.78f, 0.86f, 0.05f) * s, V(x * 0.86f, 1.2f, 0.1f) * s), k => 0.13f * s * (1f - k * 0.92f), 10); }
            m.ink = 0.026f; if (!horns) { Candle2(m, V(0.05f, 1.0f, 0) * s, 0.32f, r, 0.1f); m.col = WAX; m.Ball(V(0.05f, 1.02f, 0.04f) * s, V(0.22f, 0.07f, 0.24f) * s, 12); Grass(m, V(-0.2f * s, 0.42f * s, 0.5f * s), 0.9f, LEAF, r); } Blk(m, V(0, 0.5f, 0.05f) * s, V(1f, 1f, 1f) * s, s > 1.3f); m.Pop();
        }

        void Tent(MapMesh m, float w, Rng r, MapStyle st)
        {
            m.Push(V(0, 0, 0.95f)); float R = 1.35f, H = 2.5f; int N = 9; var a = G.C("a58cf2"); var b = G.C("7f68dc"); for (int i = 0; i < N; i++) { float a0 = i * Mathf.PI * 2f / N + 0.35f, a1 = (i + 1) * Mathf.PI * 2f / N + 0.35f; if (i == 1) continue; m.col = i % 2 == 0 ? a : b; Vector3 p0 = V(Mathf.Cos(a0) * R, 0, Mathf.Sin(a0) * R * 0.8f), p1 = V(Mathf.Cos(a1) * R, 0, Mathf.Sin(a1) * R * 0.8f), t = V(0, H, -0.1f); m.Sheet(3, 5, (u, k) => Vector3.Lerp(Vector3.Lerp(p0, p1, u), t, k) * (1f - 0.16f * Mathf.Sin(k * Mathf.PI) + 0f) + UP * (0.16f * Mathf.Sin(k * Mathf.PI) * k * H), null, null, true); m.col = WOODC; m.Tube(new[] { p0 * 1.03f, Vector3.Lerp(p0, t, 0.5f) * 0.96f + UP * 0.06f, t * 1.0f }, k => 0.05f, 6); }
            m.ink = 0f; m.col = DARK; m.Sheet(3, 4, (u, k) => Vector3.Lerp(Vector3.Lerp(V(-0.42f, 0.01f, R * 0.62f), V(0.62f, 0.01f, R * 0.62f), u), V(0.05f, 1.55f, 0.3f), k), null, null, false); m.ink = 0.026f; Eyes(m, V(0.12f, 0.55f, R * 0.6f), 1.2f, G.C("9fe0ff")); foreach (float s in new[] { -0.3f, 0.1f, 0.42f }) { m.col = WOODB; m.Rod(V(0, H - 0.25f, -0.1f), V(s, H + 0.5f, -0.1f + s * 0.4f), 0.05f, 6); } m.col = Pick(r, FLAGS); m.sway = 0.08f; m.Sheet(4, 2, (u, k) => V(0.42f + u * 0.6f, H + 0.52f - k * 0.34f * (1f - u * 0.6f), 0.07f + 0.05f * Mathf.Sin(u * 6f)), (u, k) => u); m.sway = 0f;
            m.col = STRAW; m.Box(V(-0.72f, 1.05f, 0.62f), V(0.34f, 0.3f, 0.04f), Quaternion.Euler(-24f, -32f, 12f), 0.01f); Blk(m, V(0, 1f, 0), V(2.4f, 2f, 1.9f), true); m.Pop();
        }

        void Totem(MapMesh m, Rng r, MapStyle st)
        {
            m.Push(V(0, 0, 0.55f)); float y = 0f; var cs = new[] { G.C("8a6be0"), G.C("6f9cf0"), G.C("c7b2ff") }; for (int i = 0; i < 3; i++)
            {
                float h = i == 2 ? 0.72f : 0.86f, w = 0.84f - i * 0.07f; m.Push(UP * y, r.Range(-7f, 7f)); Bx(m, cs[i], 0, h * 0.5f, 0, w, h - 0.02f, w * 0.9f, 0.13f, r, 0.02f); m.ink = 0.018f; foreach (float x in new[] { -1f, 1f }) { m.col = Color.white; m.Ball(V(x * w * 0.22f, h * 0.64f, w * 0.44f), V(0.13f, i == 1 ? 0.07f : 0.13f, 0.07f), 12); } m.ink = 0f; foreach (float x in new[] { -1f, 1f }) Bl(m, DARK, x * w * 0.2f, h * 0.63f, w * 0.44f + 0.055f, 0.05f, 0.05f, 0.03f, 8); Bx(m, DARK, 0, h * 0.27f, w * 0.44f, w * 0.56f, 0.17f, 0.06f, 0.03f); m.ink = 0.012f; for (int j = 0; j < 4; j++) { m.col = Color.white; m.Lathe(V((j - 1.5f) * w * 0.13f, h * 0.27f + (j % 2 == 0 ? 0.08f : -0.08f), w * 0.46f), 5, j % 2 == 0 ? new[] { 0.004f, -0.12f, 0.045f, 0f } : new[] { 0.045f, 0f, 0.004f, 0.12f }); } m.ink = 0.026f;
                if (i == 1) foreach (float x in new[] { -1f, 1f }) { m.col = cs[2]; m.Slab(MapMesh.Pts(x * 0.36f, 0.3f, x * 1.02f, 0.62f, x * 0.9f, 0.34f, x * 1.0f, 0.2f, x * 0.82f, 0.12f, x * 0.36f, 0.06f), -0.06f, 0.06f, 0.03f); } m.Pop(); y += h;
            }
            foreach (float x in new[] { -1f, 1f }) { m.col = BONE; m.Tube(MapMesh.Curve(4, V(x * 0.24f, y - 0.1f, 0), V(x * 0.5f, y + 0.12f, 0), V(x * 0.46f, y + 0.42f, 0.04f)), k => 0.1f * (1f - k * 0.9f), 8); } m.col = RED; for (int i = 0; i < 5; i++) LeafAt(m, V((i - 2) * 0.06f, y - 0.03f, 0), V((i - 2) * 0.3f, 1f, -0.1f).normalized, Vector3.forward, 0.55f, FLAGS[i]); Blk(m, V(0, 1.2f, 0), V(0.9f, 2.4f, 0.9f), true); m.Pop();
        }

        void WeaponRack(MapMesh m, float w, Rng r, MapStyle st)
        {
            w = Mathf.Min(w, 2.5f); foreach (float x in new[] { -1f, 1f }) { Bx(m, WOODC, x * (w * 0.5f - 0.1f), 0.72f, 0.32f, 0.16f, 1.44f, 0.18f, 0.04f, r, 0.015f); Bx(m, WOODC, x * (w * 0.5f - 0.1f), 0.07f, 0.42f, 0.2f, 0.14f, 0.72f, 0.04f); } Bx(m, WOODB, 0, 1.2f, 0.34f, w + 0.1f, 0.15f, 0.16f, 0.03f, r, 0.012f); Bx(m, WOODB, 0, 0.3f, 0.5f, w, 0.13f, 0.3f, 0.03f, r, 0.012f);
            int k = Mathf.RoundToInt((w - 0.5f) / 0.42f); for (int i = 0; i < k; i++) { float x = (i + 0.5f) / k * (w - 0.4f) - (w - 0.4f) * 0.5f; var q = Quaternion.Euler(-13f, 0, r.Range(-3f, 3f)); if (i % 3 == 2) Axe2(m, V(x, 0.32f, 0.6f), q, 1.15f); else if (i % 3 == 1) { m.Push(V(x, 0.3f, 0.6f), q); m.col = WOODB; m.Rod(Vector3.zero, UP * 1.7f, 0.035f, 7); Lt(m, G.C("dfe9ff"), UP * 1.66f, 6, 0.05f, 0f, 0.09f, 0.08f, 0.004f, 0.36f); m.col = RED; m.Ring(UP * 1.64f, UP, 0.05f, 0.03f, 8); m.Pop(); } else Sword2(m, V(x, 0.36f, 0.58f), q, 1.02f, Pick(r, FLAGS)); }
            Blk(m, V(0, 0.75f, 0.4f), V(w + 0.1f, 1.5f, 0.75f)); Shield2(m, V(0, 2.3f, 0.02f), Quaternion.Euler(0, 0, r.Range(-10f, 10f)), 1.05f, st.accent, st.cap);
        }

        void Drum(MapMesh m, Vector3 at, float s, Rng r) { m.Push(at, r.Range(0f, 360f), s); Lt(m, G.C("8a6be0"), Vector3.zero, 18, 0.36f, 0f, 0.4f, 0.08f, 0.4f, 0.62f, 0.36f, 0.7f); Lt(m, BONE, UP * 0.68f, 18, 0.4f, 0f, 0.41f, 0.05f, 0.37f, 0.08f); m.ink = 0f; for (int i = 0; i < 9; i++) { float a = i * 0.698f, b = a + 0.349f, c = a + 0.698f; Vector3 P(float q, float y) => V(Mathf.Cos(q) * 0.415f, y, Mathf.Sin(q) * 0.415f); m.col = GOLD; var nn = V(Mathf.Cos(b), 0, Mathf.Sin(b)); m.Stroke(nn, 0.06f, P(a, 0.14f), P(b, 0.56f)); m.Stroke(nn, 0.06f, P(b, 0.56f), P(c, 0.14f)); } m.ink = 0.026f; foreach (float x in new[] { -0.1f, 0.14f }) { m.col = WOODA; m.Rod(V(x - 0.25f, 0.79f, 0.1f), V(x + 0.28f, 0.82f, -0.12f), 0.026f, 6); Bl(m, RED, x + 0.3f, 0.83f, -0.13f, 0.065f, 0.065f, 0.065f, 8); } m.Pop(); Blk(m, at + UP * 0.35f * s, V(0.8f, 0.7f, 0.8f) * s); }

        void Signpost(MapMesh m, Vector3 at, Rng r, Color c) { m.Push(at, Quaternion.Euler(0, r.Range(-20f, 20f), r.Range(-5f, 5f))); m.col = WOODC; m.Rod(Vector3.zero, UP * 2.05f, 0.075f, 8); Bl(m, WOODB, 0, 2.08f, 0, 0.1f, 0.08f, 0.1f, 9); for (int i = 0; i < 2; i++) { float s = i == 0 ? 1f : -1f; m.Push(V(0, 1.72f - i * 0.42f, 0.08f), Quaternion.Euler(0, s * -12f, s * 6f)); m.col = i == 0 ? WOODA : c; m.Slab(MapMesh.Pts(-s * 0.35f, -0.16f, s * 0.55f, -0.17f, s * 0.82f, 0f, s * 0.55f, 0.17f, -s * 0.35f, 0.16f, -s * 0.27f, 0f), -0.04f, 0.04f, 0.02f); m.ink = 0f; m.col = DARK; m.Stroke(Vector3.forward, 0.055f, V(-s * 0.16f, 0.02f, 0.045f), V(s * 0.5f, 0f, 0.045f)); m.Stroke(Vector3.forward, 0.05f, V(s * 0.36f, 0.09f, 0.045f), V(s * 0.52f, 0f, 0.045f)); m.Stroke(Vector3.forward, 0.05f, V(s * 0.36f, -0.09f, 0.045f), V(s * 0.52f, 0f, 0.045f)); m.ink = 0.026f; m.Pop(); } m.Pop(); }

        static void Web(MapMesh m, Vector3 c, Vector3 u, Vector3 v2, float s) { m.col = G.C("f4f0ff"); var nn = Vector3.Cross(u, v2).normalized; for (int i = 0; i < 5; i++) { float a = i / 4f * Mathf.PI * 0.5f; m.Stroke(nn, 0.026f, c, c + (u * Mathf.Cos(a) + v2 * Mathf.Sin(a)) * s); m.Stroke(-nn, 0.026f, c, c + (u * Mathf.Cos(a) + v2 * Mathf.Sin(a)) * s); } for (int k = 1; k < 5; k++) for (int i = 0; i < 4; i++) { float a = i / 4f * Mathf.PI * 0.5f, b = (i + 1) / 4f * Mathf.PI * 0.5f, q = k / 5f * s; Vector3 A = c + (u * Mathf.Cos(a) + v2 * Mathf.Sin(a)) * q, B = c + (u * Mathf.Cos(b) + v2 * Mathf.Sin(b)) * q, M = (A + B) * 0.5f - (u * Mathf.Cos((a + b) * 0.5f) + v2 * Mathf.Sin((a + b) * 0.5f)) * q * 0.12f; m.Stroke(nn, 0.022f, A, M, B); m.Stroke(-nn, 0.022f, A, M, B); } }

        void Dummy(MapMesh m, Vector3 at, Rng r) { m.Push(at, r.Range(-25f, 25f)); m.col = WOODC; m.Rod(Vector3.zero, UP * 1.7f, 0.07f, 8); Bx(m, WOODC, 0, 0.06f, 0, 0.9f, 0.12f, 0.16f, 0.03f); Bx(m, WOODC, 0, 0.06f, 0, 0.16f, 0.12f, 0.9f, 0.03f); m.Rod(V(-0.62f, 1.3f, 0), V(0.62f, 1.34f, 0), 0.055f, 8); Lt(m, STRAW, UP * 0.72f, 14, 0.2f, 0f, 0.31f, 0.16f, 0.33f, 0.5f, 0.2f, 0.72f); m.col = RED; m.Ring(UP * 0.92f, UP, 0.32f, 0.045f, 16); Bl(m, G.C("cdbcf0"), 0, 1.68f, 0, 0.26f, 0.27f, 0.25f, 14); m.ink = 0f; foreach (float x in new[] { -0.1f, 0.1f }) { m.col = DARK; m.Stroke(Vector3.forward, 0.045f, V(x - 0.045f, 1.77f, 0.255f), V(x + 0.045f, 1.67f, 0.262f)); m.Stroke(Vector3.forward, 0.045f, V(x + 0.045f, 1.77f, 0.255f), V(x - 0.045f, 1.67f, 0.262f)); } m.Stroke(Vector3.forward, 0.04f, V(-0.1f, 1.57f, 0.25f), V(0f, 1.55f, 0.262f), V(0.1f, 1.57f, 0.25f)); m.ink = 0.026f; Shield2(m, V(0.6f, 1.2f, 0.1f), Quaternion.identity, 0.72f, G.C("6f9cf2"), Color.white); m.Pop(); Blk(m, at + UP * 0.8f, V(0.8f, 1.6f, 0.8f)); }

        static void Brazier(MapMesh m, Vector3 at, float s, Rng r) { m.Push(at, r.Range(0f, 360f), s); m.col = IRON_D; for (int i = 0; i < 3; i++) { float a = i * 2.094f; m.Tube(MapMesh.Curve(3, V(Mathf.Cos(a) * 0.4f, 0, Mathf.Sin(a) * 0.4f), V(Mathf.Cos(a) * 0.12f, 0.5f, Mathf.Sin(a) * 0.12f), V(Mathf.Cos(a) * 0.3f, 0.95f, Mathf.Sin(a) * 0.3f)), k => 0.045f, 7); } Lt(m, IRON_D, UP * 0.86f, 16, 0.14f, 0f, 0.36f, 0.12f, 0.44f, 0.32f, 0.38f, 0.33f); Lt(m, G.C("4a3f8c"), UP * 1.1f, 12, 0.36f, 0f, 0.3f, 0.08f); Flame(m, UP * 1.14f, 1.9f, r); Flame(m, V(0.18f, 1.12f, 0.05f), 1.2f, r); Flame(m, V(-0.16f, 1.12f, 0.1f), 1.25f, r); m.Pop(); }

        static void Lantern(MapMesh m, Vector3 at, float s, Color c) { m.Push(at, 0f, s); m.ink = 0.018f; Lt(m, IRON_D, Vector3.zero, 8, 0.15f, 0f, 0.16f, 0.04f, 0.13f, 0.06f); m.glow = 1f; m.ink = 0f; Lt(m, c, UP * 0.05f, 8, 0.115f, 0f, 0.14f, 0.12f, 0.115f, 0.27f); m.glow = 0f; m.ink = 0.018f; for (int i = 0; i < 4; i++) { float a = i * 1.571f + 0.39f; m.col = IRON_D; m.Tube(MapMesh.Curve(2, V(Mathf.Cos(a) * 0.14f, 0.04f, Mathf.Sin(a) * 0.14f), V(Mathf.Cos(a) * 0.17f, 0.17f, Mathf.Sin(a) * 0.17f), V(Mathf.Cos(a) * 0.14f, 0.33f, Mathf.Sin(a) * 0.14f)), k => 0.018f, 5); } Lt(m, IRON_D, UP * 0.32f, 8, 0.19f, 0f, 0.19f, 0.03f, 0.08f, 0.13f, 0.03f, 0.17f); m.Ring(UP * 0.53f, Vector3.right, 0.05f, 0.016f, 9); m.ink = 0.026f; m.Pop(); }

        void Glow(Vector3 p, Color c, float range, float inten, bool flicker = false)
        {
            var l = Toon.Node(transform, "glow", p).AddComponent<Light>(); l.type = LightType.Point; l.color = Warm(c); l.range = range; l.intensity = inten; l.shadows = LightShadows.None; if (flicker) torches.Add(l);
        }
    }

    static class MapPts { public static Vector2[] Shift(this Vector2[] p, float x, float y) { for (int i = 0; i < p.Length; i++) p[i] += new Vector2(x, y); return p; } }
}
