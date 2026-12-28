using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 마을 꾸미기: 스폰 언덕(큰 꽃나무 · 돌아오는 돌진) · 마을 문 · 분수 광장 · 시장 좌판 · 동쪽 뜰 · 농가 · 나무와 가로등, 그리고 움직이는 것(TownLife)
    public partial class Level
    {
        readonly List<Transform> townSpin = new List<Transform>();
        Material waystone;

        void TownDeco(Vector3 c, Rng r)
        {
            Vector3 P(float x, float z) => c + V(x, 0, z);
            Spawn(P(0, -34f), r); TownArch(P(0, -21.9f), r); Fountain(c, r); Market(c, r); EastYard(c, r); Farm(c, r);
            // 가로등: 큰길 양쪽을 번갈아. 진짜 불빛은 길목에만
            int k = 0; foreach (var (x, z, yaw, lit) in new[] { (-10.4f, 10.6f, 135f, true), (10.4f, 10.6f, 225f, true), (-13.4f, -6.4f, 60f, true), (13.4f, -6.4f, 300f, true), (-21f, 4.6f, 180f, true), (-30.6f, 4.6f, 180f, true), (-23f, -4.6f, 0f, false), (-30f, -4.6f, 0f, false), (21f, 4.6f, 180f, true), (31.4f, 4.6f, 180f, true), (22.6f, -4.6f, 0f, false), (30.4f, -4.6f, 0f, false), (-4.6f, 18.6f, 90f, true), (4.6f, 18.6f, 270f, true), (-4.6f, -17.4f, 90f, true), (4.6f, -17.4f, 270f, true), (-50.4f, 8.4f, 135f, false), (50.4f, 8.4f, 225f, false), (-38f, -8.4f, 45f, true), (38f, -8.4f, 315f, true) })
            { UseAt(P(x, z)); LampPost(P(x, z), yaw, r, lit); k++; }
            // 깃발 줄: 거리를 가로질러
            foreach (var (x0, z0, x1, z1, y) in new[] { (-24.6f, 5.9f, -24.6f, -5.9f, 5f), (-30.8f, 5.9f, -30.4f, -5.9f, 4.6f), (24.8f, 5.9f, 24.8f, -5.9f, 5f), (31f, 5.9f, 30.6f, -5.9f, 4.6f), (-5.6f, -15.6f, 5.6f, -15.6f, 4.6f), (-5.6f, 15.6f, 5.6f, 15.6f, 5f) }) { UseAt(P(x0, z0)); Pennants(props, P(x0, z0) + UP * y, P(x1, z1) + UP * y, 0.4f, r); }
            // 화단 · 벤치 · 게시판
            foreach (var (x, z, yaw) in new[] { (-11.8f, -4.6f, 68f), (12f, -4.6f, 292f), (-6.6f, -12.6f, 28f), (6.8f, -12.4f, 331f), (-18f, 4.4f, 180f), (18f, -4.4f, 0f), (40f, 6.6f, 180f), (47f, 6.6f, 180f) }) if (!(x < -6f && z < -12f)) Bench(P(x, z), yaw, r);
            foreach (var (x, z, yaw, w) in new[] { (-6f, 13.6f, 25f, 2.6f), (6f, 13.6f, -25f, 2.6f), (-13f, -9.6f, 55f, 2f), (12.8f, -9.8f, -55f, 2f), (-6.3f, 18f, 90f, 5f), (6.3f, 18f, 90f, 5f), (-6.3f, -17.2f, 90f, 3f), (6.3f, -17.2f, 90f, 3f), (18.6f, 6f, 0f, 3f), (-18f, -6f, 0f, 3f), (39f, -9.8f, 0f, 3f), (-38.6f, 9.8f, 0f, 2.6f) }) Bed(P(x, z), yaw, w, r);
            NoticeBoard(P(-11.6f, -7.2f), 58f, r);
            // 골목 살림: 통 · 상자 · 수레 · 빨랫줄 · 건초 · 텃밭
            foreach (var (x, z) in new[] { (-23.6f, 6.2f), (-38.2f, 11f), (23.6f, 7f), (30.4f, -6.4f), (-29.8f, -6.4f), (39.6f, 11f), (-39.4f, -11f) }) { UseAt(P(x, z)); Barrel2(props, P(x, z), r, r.Range(0.85f, 1.05f)); Crate2(props, P(x + 1f, z + 0.2f), r.Range(0.65f, 0.9f), r.Range(-25f, 25f), r); if (r.Randf() < 0.6f) Sack(props, P(x + 0.4f, z + 0.95f), 0.9f, r); }
            Cart(P(-21.4f, -6.6f), 100f, r, 4); Cart(P(20.4f, 7f), 200f, r, 6); Cart(P(-8.6f, -36f), 40f, r, -1);
            Laundry(P(-29.4f, 13.4f), P(-23.6f, 13.8f), r); Laundry(P(30.4f, 14f), P(25f, 14.4f), r); Laundry(P(-30f, -13f), P(-24.4f, -13.4f), r); Laundry(P(29.4f, -14.2f), P(33.6f, -14.4f), r);
            foreach (var (x, z) in new[] { (-35f, 23f), (31f, 23.4f), (-32f, -22f), (31.4f, -21.4f) }) Garden(P(x, z), r.Range(-10f, 10f), 4f, 2.6f, r);
            // 나무
            foreach (var (x, z, s, t) in new[] { (-20.4f, 21f, 1.2f, 1), (22f, 22.6f, 1.15f, 0), (-14.6f, 24.6f, 1.1f, 0), (14.4f, 23.4f, 1f, 1), (-22f, 10.6f, 0.9f, 2), (22.8f, 11.6f, 0.95f, 1), (-20.4f, -12f, 1f, 1), (20.6f, -9.4f, 0.95f, 0), (-38.8f, 14f, 1.1f, 0), (38.6f, 14f, 1.1f, 2), (-38.6f, -14.4f, 1.1f, 2), (38.8f, -15f, 1.1f, 1), (-51f, 11.4f, 1.2f, 1), (52f, 9f, 1.1f, 0), (52.6f, -8.8f, 1.15f, 1), (-52f, -7f, 1f, 0), (-16f, -20f, 1f, 0), (16.6f, -20.4f, 1.05f, 1), (-45f, 20f, 1.3f, 2), (47f, 20.4f, 1.3f, 0), (-25f, -20.8f, 1f, 1), (22f, -21f, 1.1f, 2), (-14.6f, -31f, 1.1f, 0), (12f, -31.4f, 1.1f, 2), (16f, -40f, 1.3f, 1), (-15.4f, -42f, 1.3f, 2), (5.6f, -44.6f, 1.2f, 0), (-6f, -45f, 1.3f, 1), (-26f, -31f, 1.2f, 2), (25f, -30.6f, 1f, 1), (37f, -31f, 1.3f, 0), (-40f, -31.6f, 1.3f, 1), (-48f, -18.6f, 1.3f, 0), (50f, -18.8f, 1.3f, 2), (-24f, 36f, 1.5f, 0), (25f, 37f, 1.5f, 2), (-62f, 22f, 1.6f, 0), (62f, 22f, 1.6f, 1), (62f, 6f, 1.2f, 2), (62f, -7f, 1.2f, 0) })
            { UseAt(P(x, z)); Tree(P(x, z), s, t == 1 ? T_PINK : t == 0 ? T_GREEN : T_TEAL, r); }
            foreach (var (x, z) in new[] { (-10.8f, 18f), (11f, 19.6f), (-24f, -12.6f), (23.6f, -14f), (-40.2f, 9.8f), (41f, -10f), (7.8f, -30f), (-9.6f, -29.6f), (9.4f, -37f), (-17.6f, 7.4f), (30.6f, 12f) }) { UseAt(P(x, z)); Bush(P(x, z), r); }
            Use(0);
            var life = gameObject.AddComponent<TownLife>(); life.Setup(townSpin, waystone, P(0, -34f));
        }

        // ───────── 스폰 언덕: 큰 꽃나무 아래의 돌아오는 돌진

        void Spawn(Vector3 c, Rng r)
        {
            UseAt(c); var m = props; m.Push(c); m.ink = 0.03f;
            // 바닥 돌진: 고리 두 겹과 별
            m.ink = 0f; m.col = T_STONE2; m.Annulus(UP * 0.075f, 2.3f, 3.2f, 40); m.col = T_STONE3; m.Annulus(UP * 0.08f, 2.42f, 3.08f, 40); m.ink = 0.03f;
            foreach (float a in new[] { 44f, 78f, 112f, -44f, -78f, -112f })
            {
                m.Push(Quaternion.Euler(0, a, 0) * V(0, 0, 5.3f), a + 180f); float h = r.Range(1.7f, 2.6f); Bx(m, T_STONE2, 0, 0.14f, 0, 1.2f, 0.3f, 0.9f, 0.07f, r, 0.03f); Bx(m, Sh(T_ROCK2, Vary(r)), 0, h * 0.5f + 0.2f, 0, 0.82f, h, 0.5f, 0.1f, r, 0.05f, 0.18f); m.ink = 0f; m.glow = 0.75f; m.Push(V(0, h * 0.62f, 0.25f)); StarAt2(m, 0.2f); m.Pop(); m.glow = 0f; m.ink = 0.03f; m.col = T_GRASS2; m.Ball(V(0.1f, h + 0.2f, 0), V(0.36f, 0.12f, 0.26f), 8); Blk(m, V(0, 1f, 0), V(0.9f, 2f, 0.6f)); m.Pop();
            }
            m.Pop();
            // 큰 꽃나무: 가지가 스폰 자리 위로 뻗음
            var tp = c + V(-7.9f, 0, 1.6f); m.Push(tp); m.ink = 0.05f; m.col = T_WOOD; m.Tube(MapMesh.Curve(6, Vector3.zero, V(0.4f, 2.6f, 0.1f), V(1.1f, 5f, -0.2f), V(0.8f, 7.6f, 0)), k => 1.15f * (1f - k * 0.62f), 12); for (int i = 0; i < 6; i++) { float a = i * 1.05f + 0.3f; m.Tube(MapMesh.Curve(3, V(0, 0.7f, 0), V(Mathf.Cos(a) * 1.2f, 0.25f, Mathf.Sin(a) * 1.2f), V(Mathf.Cos(a) * 2.2f, -0.1f, Mathf.Sin(a) * 2.2f)), k => 0.42f * (1f - k * 0.7f), 7); }
            m.Tube(MapMesh.Curve(5, V(0.9f, 4.6f, -0.1f), V(3f, 6.4f, 0.4f), V(5.6f, 7.4f, 0.8f)), k => 0.46f * (1f - k * 0.6f), 9); m.Tube(MapMesh.Curve(5, V(0.9f, 5.2f, 0), V(-1.4f, 6.8f, -0.8f), V(-3f, 7.8f, -1.4f)), k => 0.4f * (1f - k * 0.6f), 8);
            m.sway = 0.05f; foreach (var (x, y, z, q, t) in new[] { (0.8f, 9.6f, 0f, 3f, 1f), (3.6f, 9f, 0.6f, 2.5f, 1.05f), (6.4f, 8.3f, 1f, 2f, 0.98f), (-2.6f, 8.8f, -1f, 2.4f, 0.95f), (1f, 8.4f, 2.8f, 2.2f, 1.03f), (1.2f, 8.3f, -2.8f, 2.2f, 0.92f), (0.6f, 11.6f, 0.2f, 2.1f, 1.08f), (4.4f, 8f, -1.8f, 1.7f, 0.93f), (-4.4f, 7.9f, 0.8f, 1.5f, 1f) }) { m.phase = x; m.col = Sh(t > 1f ? T_PINK2 : T_PINK, t); m.Ball(V(x, y, z), V(q, q * 0.74f, q), 14, 0.08f, x * 2f + y); } m.sway = 0f; m.phase = 0f;
            // 가지에 매단 등
            foreach (var (x, y, z) in new[] { (3.4f, 5.3f, 0.6f), (5.4f, 5.9f, 1.4f), (2.4f, 4.9f, -1.2f) }) { m.ink = 0.012f; m.col = ROPE; m.Rod(V(x, y + 0.3f, z), V(x, y + 2f, z), 0.02f, 4); m.ink = 0.02f; Lantern(m, V(x, y - 0.1f, z), 1.2f, T_LAMP); Halo(m.World(V(x, y + 0.1f, z)), 1f, T_LAMP, 0.35f); }
            m.ink = 0.03f; Blk(m, V(0.3f, 2.5f, 0), V(2f, 5f, 2f), true); m.Pop(); Glow(c + V(-3f, 4.4f, 1.5f), G.C("ffbf7a"), 9f, 1.4f, true); Glow(c + UP * 1.2f, G.C("8fd8ff"), 5f, 1.1f);
            // 떨어진 꽃잎 자리 · 꽃 무더기
            m.ink = 0f; for (int i = 0; i < 90; i++) { float a = r.Range(0f, 6.28f), d = r.Range(0.6f, 7f); m.Push(c + V(Mathf.Cos(a) * d - 1.6f, 0, Mathf.Sin(a) * d), r.Range(0f, 360f)); m.col = i % 3 == 0 ? T_PINK2 : T_PINK; m.Flat(MapMesh.Pts(-0.09f, 0f, 0f, -0.05f, 0.09f, 0f, 0f, 0.05f), 0.088f + 0.0004f * i); m.Pop(); } m.ink = 0.026f;
            for (int i = 0; i < 34; i++) { float a = r.Range(0f, 6.28f), d = r.Range(7.4f, 9.6f); var p = c + V(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d); if (D.IsFloor(p) || p.z - TownC.z > RIVER_Z - 3.6f) continue; Bloom(m, p, Pick(r, T_PETAL), r, 1.5f); }
            // 돌진의 빛(TownLife가 숨 쉬듯 밝힘)
            var g = new MapMesh { ink = 0f, glow = 1f }; g.Annulus(UP * 0.09f, 2.62f, 2.86f, 48); for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; g.Push(V(Mathf.Cos(a) * 1.75f, 0, Mathf.Sin(a) * 1.75f), -a * Mathf.Rad2Deg); g.Flat(MapMesh.Pts(-0.42f, 0f, 0f, -0.1f, 0.42f, 0f, 0f, 0.1f), 0.09f); g.Pop(); } waystone = Toon.Unshaded(G.C("9fe4ff")); var wt = new GameObject("waystone").transform; wt.SetParent(transform, false); wt.position = c; g.Bake(wt, "waystoneMesh", waystone, false, false).gameObject.isStatic = false;
        }
        static void StarAt2(MapMesh m, float s) { m.col = G.C("8fe0ff"); m.Slab(MapMesh.Pts(0, -s * 1.5f, s * 0.35f, -s * 0.35f, s, 0, s * 0.35f, s * 0.35f, 0, s * 1.5f, -s * 0.35f, s * 0.35f, -s, 0, -s * 0.35f, -s * 0.35f), 0f, 0.04f, 0.005f); }

        /// 다리를 건너면 서 있는 마을 문
        void TownArch(Vector3 at, Rng r)
        {
            UseAt(at); var m = props; m.Push(at, 180f); m.ink = 0.036f;
            foreach (float s in new[] { -1f, 1f })
            {
                m.Push(V(s * 4.5f, 0, 0)); Lt(m, T_STONE2, Vector3.zero, 12, 1.5f, 0f, 1.45f, 0.5f, 1.25f, 0.6f, 1.2f, 4.6f, 1.45f, 4.9f, 1.45f, 5.5f); for (int i = 0; i < 6; i++) { float a = i * 1.047f; Bx(m, T_STONE3, Mathf.Cos(a) * 1.25f, 5.65f, Mathf.Sin(a) * 1.25f, 0.5f, 0.5f, 0.5f, 0.06f); } Lt(m, T_ROOFS[1], UP * 5.7f, 12, 1.15f, 0f, 0.7f, 1.3f, 0.03f, 2.8f); m.col = TREASURE; m.Rod(UP * 8.3f, UP * 9.3f, 0.05f, 5); m.sway = 0.08f; m.col = T_ROOFS[0]; m.Sheet(4, 1, (u, w) => V(u * 1f, 9.2f - w * 0.5f, 0), (u, w) => u); m.sway = 0f; Pane(m, 0, 3.4f, 1.2f, 0.5f, 0.9f, T_STONE3);
                m.sway = 0.04f; m.col = G.C("7b57c2"); m.Sheet(1, 4, (u, w) => V((u - 0.5f) * 0.8f, 2.7f - w * 1.7f, 1.34f), (u, w) => w * 0.6f); m.sway = 0f; Blk(m, UP * 2.8f, V(2.4f, 5.6f, 2.4f), false); m.Pop();
            }
            // 아치: 위는 돌벽으로 채우고 앞뒤에 쐐기돌을 두름
            const int AN = 12; Vector2 Ar(float a, float k) => new Vector2(Mathf.Cos(a) * 3.3f * k, 3.3f + Mathf.Sin(a) * 1.35f * k); float ik = m.ink; m.ink = 0f; m.col = T_STONE;
            for (int i = 0; i < AN; i++) { var p = Ar(Mathf.PI * i / AN, 1f); var q = Ar(Mathf.PI * (i + 1) / AN, 1f); m.Slab(new[] { q, p, new Vector2(p.x, 5.7f), new Vector2(q.x, 5.7f) }, -0.5f, 0.5f, 0f); } m.ink = 0.02f;
            for (int i = 0; i < AN; i++) { float a0 = Mathf.PI * i / AN + 0.012f, a1 = Mathf.PI * (i + 1) / AN - 0.012f; m.col = Sh(i % 2 == 0 ? T_STONE3 : T_STONE2, Vary(r, 0.03f)); m.Slab(new[] { Ar(a1, 0.985f), Ar(a0, 0.985f), Ar(a0, 1.16f), Ar(a1, 1.16f) }, -0.62f, 0.62f, 0.02f); } m.ink = ik;
            Bx(m, T_STONE3, 0, 5.75f, 0, 6.6f, 0.4f, 1.5f, 0.07f, r, 0.02f); m.Push(V(0, 5.1f, 0.76f)); m.ink = 0.024f; m.col = G.C("6b4aa0"); m.Slab(MapMesh.Ngon(20, 0.62f, 0.62f), -0.04f, 0.06f, 0.02f); m.ink = 0f; m.glow = 0.5f; m.Push(V(0, 0, 0.07f)); StarAt(m, 0.46f); m.Pop(); m.glow = 0f; m.Pop(); m.ink = 0.02f;
            foreach (float s in new[] { -1f, 1f }) { Lantern(m, V(s * 1.7f, 3.55f, 0.85f), 1.3f, T_LAMP); m.col = IRON_D; m.Rod(V(s * 1.7f, 4f, 0.85f), V(s * 1.7f, 4.6f, 0.7f), 0.025f, 4); Halo(m.World(V(s * 1.7f, 3.8f, 0.9f)), 1.1f, T_LAMP, 0.38f); }
            Glow(m.World(V(0, 3.4f, 1.6f)), T_LAMP, 8f, 1.6f, true); m.ink = 0.026f; m.Pop();
        }

        // ───────── 분수 광장

        void Fountain(Vector3 c, Rng r)
        {
            UseAt(c); var m = props; m.Push(c); m.ink = 0.034f; Lt(m, T_STONE2, Vector3.zero, 24, 3.2f, 0f, 3.2f, 0.18f, 2.95f, 0.22f, 2.85f, 0.7f, 3.02f, 0.74f, 3.02f, 0.92f, 2.6f, 0.92f, 2.55f, 0.6f); Lt(m, T_STONE3, UP * 0.4f, 14, 0.6f, 0f, 0.42f, 0.3f, 0.34f, 1.1f, 0.7f, 1.3f, 1.35f, 1.55f, 1.35f, 1.72f, 1.18f, 1.72f, 1.1f, 1.6f);
            m.ink = 0f; m.col = T_WATER; m.Push(UP * 0.74f); m.Flat(MapMesh.Ngon(28, 2.62f, 2.62f), 0f); m.col = T_WATER2; m.Annulus(UP * 0.012f, 1.5f, 1.62f, 30); m.Annulus(UP * 0.012f, 2.1f, 2.18f, 30); m.Pop(); m.col = T_WATER2; m.Push(UP * 2.06f); m.Flat(MapMesh.Ngon(20, 1.2f, 1.2f), 0f); m.Pop();
            m.sway = 0.03f; for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; var d = V(Mathf.Cos(a), 0, Mathf.Sin(a)); m.phase = i; m.col = i % 2 == 0 ? G.C("cfe8fa") : T_WATER2; m.Tube(MapMesh.Curve(5, d * 1.25f + UP * 2.08f, d * 1.62f + UP * 1.9f, d * 1.95f + UP * 0.74f), k => 0.085f - 0.02f * k, 6); m.Ball(d * 1.97f + UP * 0.76f, V(0.24f, 0.06f, 0.24f), 8); } m.sway = 0f; m.phase = 0f;
            // 돌 속에 꽂힌 칼: 마을의 상징
            m.ink = 0.03f; m.col = T_ROCK2; m.Ball(UP * 2.2f, V(0.62f, 0.42f, 0.62f), 9, 0.14f, 2f); m.Push(UP * 2.35f); Sword2(m, Vector3.zero, Quaternion.Euler(180f, 0, 0), 0.01f, T_ROOFS[2]); Bx(m, G.C("dfe4f5"), 0, 0.75f, 0, 0.26f, 1.5f, 0.09f, 0.03f); Bx(m, TREASURE, 0, 1.55f, 0, 0.86f, 0.15f, 0.2f, 0.04f); m.col = T_ROOFS[2]; m.Rod(UP * 1.6f, UP * 2.08f, 0.075f, 8); Bl(m, TREASURE, 0, 2.18f, 0, 0.14f, 0.14f, 0.14f, 10); m.Pop();
            foreach (float a in new[] { 0f, 45f }) { m.Push(Vector3.zero, a); Blk(m, UP * 0.6f, V(4.9f, 1.2f, 4.9f)); m.Pop(); } m.ink = 0.026f; m.Pop();
        }

        void Bench(Vector3 p, float yaw, Rng r) { UseAt(p); var m = props; m.Push(p, yaw); m.ink = 0.022f; foreach (float x in new[] { -0.75f, 0.75f }) { Bx(m, T_STONE2, x, 0.22f, 0, 0.18f, 0.44f, 0.5f, 0.04f); Bx(m, T_WOOD3, x, 0.75f, -0.25f, 0.1f, 0.7f, 0.1f, 0.02f); } for (int i = 0; i < 3; i++) Bx(m, Sh(T_WOOD2, 0.95f + i * 0.04f), 0, 0.48f, -0.18f + i * 0.18f, 1.9f, 0.08f, 0.16f, 0.02f, r, 0.01f); foreach (float y in new[] { 0.76f, 0.98f }) Bx(m, T_WOOD2, 0, y, -0.29f, 1.9f, 0.16f, 0.07f, 0.02f, r, 0.01f); Blk(m, UP * 0.5f, V(1.9f, 1f, 0.6f)); m.ink = 0.026f; m.Pop(); }

        /// 화단: 돌 틀 안에 꽃과 둥근 관목
        void Bed(Vector3 p, float yaw, float w, Rng r)
        {
            UseAt(p); var m = props; m.Push(p, yaw); m.ink = 0.022f; Bx(m, T_STONE2, 0, 0.2f, 0, w, 0.42f, 1f, 0.06f, r, 0.02f); m.ink = 0f; Bx(m, G.C("6b4a42"), 0, 0.38f, 0, w - 0.24f, 0.1f, 0.76f, 0.02f); int n = Mathf.RoundToInt(w / 0.24f); var a = Pick(r, T_PETAL); var b = Pick(r, T_PETAL); for (int i = 0; i < n; i++) Bloom(m, V(((i + 0.5f) / n - 0.5f) * (w - 0.4f), 0.4f, r.Range(-0.25f, 0.28f)), i % 2 == 0 ? a : b, r, 1.35f); m.ink = 0.022f; foreach (float s in new[] { -1f, 1f }) Bl(m, T_GREEN, s * (w * 0.5f - 0.32f), 0.66f, 0, 0.3f, 0.32f, 0.3f, 9);
            if (D.IsFloor(p)) Blk(m, UP * 0.4f, V(w, 0.8f, 1f)); m.ink = 0.026f; m.Pop();
        }
        void Bush(Vector3 p, Rng r) { var m = props; m.Push(p, r.Range(0f, 360f)); m.ink = 0.028f; foreach (var (x, y, z, q) in new[] { (0f, 0.55f, 0f, 0.75f), (0.7f, 0.4f, 0.1f, 0.52f), (-0.62f, 0.42f, 0.2f, 0.56f) }) { m.col = Sh(T_GREEN, r.Range(0.9f, 1.08f)); m.Ball(V(x, y, z), V(q, q * 0.84f, q), 10, 0.08f, x * 5f); } m.ink = 0f; for (int i = 0; i < 7; i++) { float a = r.Range(0f, 6.28f); Bl(m, T_PETAL[i % 4], Mathf.Cos(a) * 0.62f, r.Range(0.6f, 1.05f), Mathf.Sin(a) * 0.62f, 0.08f, 0.08f, 0.08f, 6); } m.ink = 0.026f; m.Pop(); }

        void NoticeBoard(Vector3 p, float yaw, Rng r)
        {
            UseAt(p); var m = props; m.Push(p, yaw); m.ink = 0.026f; foreach (float x in new[] { -1.15f, 1.15f }) Bx(m, T_WOOD3, x, 1.15f, 0, 0.18f, 2.3f, 0.18f, 0.04f); Bx(m, T_WOOD2, 0, 1.45f, 0, 2.3f, 1.3f, 0.12f, 0.04f, r, 0.01f); foreach (float s in new[] { -1f, 1f }) { m.col = T_ROOFS[1]; m.Box(V(0, 2.42f, s * 0.24f), V(2.9f, 0.1f, 0.6f), Quaternion.Euler(s * 28f, 0, 0), 0.03f); } m.ink = 0.012f;
            for (int i = 0; i < 7; i++) { float x = -0.85f + (i % 4) * 0.56f + r.Range(-0.05f, 0.05f), y = i < 4 ? 1.75f : 1.18f; m.col = i % 3 == 0 ? G.C("ffe7b0") : G.C("fff8ea"); m.Box(V(x + (i < 4 ? 0 : 0.28f), y, 0.075f), V(0.4f, 0.46f, 0.02f), Quaternion.Euler(0, 0, r.Range(-7f, 7f)), 0.005f); Bl(m, T_ROOFS[0], x + (i < 4 ? 0 : 0.28f), y + 0.19f, 0.1f, 0.04f, 0.04f, 0.03f, 6); } m.ink = 0.026f; Blk(m, UP * 1f, V(2.5f, 2f, 0.4f)); m.Pop();
        }

        // ───────── 시장 · 뜰 · 농가

        void Stall(Vector3 p, float yaw, Color a, int goods, Rng r)
        {
            UseAt(p); var m = props; m.Push(p, yaw); m.ink = 0.026f; foreach (float x in new[] { -1.4f, 1.4f }) foreach (float z in new[] { -0.8f, 0.8f }) Bx(m, T_WOOD, x, z < 0f ? 1.35f : 1.2f, z, 0.13f, z < 0f ? 2.7f : 2.4f, 0.13f, 0.03f); Bx(m, T_WOOD2, 0, 0.82f, 0.45f, 3.1f, 0.14f, 1f, 0.04f, r, 0.01f); Bx(m, a, 0, 0.42f, 0.86f, 3f, 0.72f, 0.06f, 0.02f); Awning(m, 0, 2.95f, -0.95f, 3.5f, 2.1f, a, G.C("fff3e0")); for (int i = 0; i < 7; i++) Good(m, V(-1.25f + i * 0.42f, 0.9f, 0.5f), goods, i, r); noBlk = true; Crate2(m, V(-1f, 0, -0.45f), 0.6f, 12f, r); noBlk = false; m.ink = 0.02f; Lantern(m, V(1.2f, 1.75f, 0.75f), 0.9f, T_LAMP); Halo(m.World(V(1.2f, 1.95f, 0.8f)), 0.8f, T_LAMP, 0.3f); Blk(m, V(0, 0.7f, 0.1f), V(3.2f, 1.4f, 2f)); m.ink = 0.026f; m.Pop();
        }
        void Market(Vector3 c, Rng r)
        {
            Vector3 P(float x, float z) => c + V(x, 0, z);
            Stall(P(-41.4f, 5.4f), 200f, G.C("e0604f"), 4, r); Stall(P(-46.4f, 5.8f), 172f, G.C("5c9a4a"), 1, r); Stall(P(-41.6f, -5.6f), -18f, G.C("4a7fc0"), 8, r); Stall(P(-46.6f, -5.8f), 8f, G.C("8a5cc0"), 7, r); UseAt(P(-44f, 0)); LampPost(P(-44f, 0f), 90f, r, true); Pennants(props, P(-44f, 0f) + UP * 3.2f, P(-41.4f, 8.4f) + UP * 3.4f, 0.35f, r); Pennants(props, P(-44f, 0f) + UP * 3.2f, P(-41.4f, -8.4f) + UP * 3.4f, 0.35f, r); Pennants(props, P(-44f, 0f) + UP * 3.2f, P(-50f, 4f) + UP * 3.6f, 0.3f, r); Barrel2(props, P(-49.6f, -3.2f), r); Crate2(props, P(-49.4f, -4.6f), 0.8f, 14f, r); Sack(props, P(-49.8f, 3.8f), 1f, r); Use(0);
        }
        void EastYard(Vector3 c, Rng r)
        {
            // 뜰 가운데 둥근 화단의 나무, 학교 앞 그네
            var p = c + V(44f, 0, 0); UseAt(p); var m = props; Tree(p, 1.35f, T_PINK, r); m.Push(p); for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; m.Push(V(Mathf.Cos(a) * 1.7f, 0, Mathf.Sin(a) * 1.7f), 90f - a * Mathf.Rad2Deg); Bx(m, i % 2 == 0 ? T_STONE2 : T_STONE, 0, 0.24f, 0, 0.92f, 0.5f, 0.42f, 0.06f, r, 0.02f); m.Pop(); Bloom(m, V(Mathf.Cos(a + 0.2f) * 1.2f, 0.12f, Mathf.Sin(a + 0.2f) * 1.2f), T_PETAL[i % 4], r, 1.5f); } Blk(m, UP * 0.7f, V(3.2f, 1.4f, 3.2f)); m.Pop();
            m.Push(c + V(40.4f, 0, -6.6f), 20f); m.ink = 0.024f; foreach (float x in new[] { -1.5f, 1.5f }) foreach (float z in new[] { -0.6f, 0.6f }) { m.col = T_WOOD; m.Rod(V(x, 0, z), V(x, 2.6f, 0), 0.08f, 7); } m.Rod(V(-1.7f, 2.6f, 0), V(1.7f, 2.6f, 0), 0.09f, 7); foreach (float x in new[] { -0.7f, 0.7f }) { m.ink = 0.012f; m.col = ROPE; foreach (float s in new[] { -0.24f, 0.24f }) m.Rod(V(x + s, 0.55f, 0), V(x + s, 2.6f, 0), 0.02f, 4); m.ink = 0.024f; Bx(m, T_ROOFS[0], x, 0.52f, 0, 0.62f, 0.08f, 0.3f, 0.02f); } Blk(m, UP * 1f, V(3.4f, 2f, 1.3f)); m.ink = 0.026f; m.Pop(); Use(0);
        }
        void Garden(Vector3 p, float yaw, float w, float d, Rng r)
        {
            UseAt(p); var m = props; m.Push(p, yaw); m.ink = 0f; m.col = G.C("7a5648"); m.Flat(MapMesh.Pts(-w / 2, -d / 2, w / 2, -d / 2, w / 2, d / 2, -w / 2, d / 2), 0.06f); int rows = Mathf.RoundToInt(d / 0.85f); for (int j = 0; j < rows; j++) { float z = ((j + 0.5f) / rows - 0.5f) * d; m.ink = 0.014f; Bx(m, G.C("8d6554"), 0, 0.12f, z, w - 0.3f, 0.2f, 0.42f, 0.07f, r, 0.03f); int n = Mathf.RoundToInt(w / 0.62f); for (int i = 0; i < n; i++) { float x = ((i + 0.5f) / n - 0.5f) * (w - 0.5f); if (j % 3 == 0) Bl(m, G.C("a6d67a"), x, 0.32f, z, 0.19f, 0.16f, 0.19f, 7); else if (j % 3 == 1) { Bl(m, G.C("f08a3c"), x, 0.3f, z, 0.2f, 0.16f, 0.2f, 8); m.col = T_GRASS3; m.Rod(V(x, 0.42f, z), V(x + 0.03f, 0.56f, z), 0.025f, 4); } else { m.ink = 0f; Grass(m, V(x, 0.2f, z), 1.15f, G.C("9cd06c"), r); m.ink = 0.014f; } } } m.ink = 0.026f; m.Pop(); Fence(p, yaw, w + 0.9f, d + 0.9f, r);
        }
        void Fence(Vector3 p, float yaw, float w, float d, Rng r)
        {
            var m = props; m.Push(p, yaw); m.ink = 0.018f; void Run(Vector3 a, Vector3 b) { float len = (b - a).magnitude; int n = Mathf.Max(2, Mathf.RoundToInt(len / 0.62f)); var q = Quaternion.LookRotation(Vector3.Cross((b - a).normalized, UP)); for (int i = 0; i <= n; i++) { m.Push(Vector3.Lerp(a, b, i / (float)n), q); m.col = Sh(G.C("e9d9c6"), Vary(r, 0.04f)); m.Slab(MapMesh.Pts(-0.1f, 0f, 0.1f, 0f, 0.1f, 0.7f, 0f, 0.84f, -0.1f, 0.7f), -0.035f, 0.035f, 0.01f); m.Pop(); } m.col = G.C("cdb9a8"); foreach (float y in new[] { 0.26f, 0.55f }) m.Rod(a + UP * y, b + UP * y, 0.04f, 5); }
            float x = w * 0.5f, z = d * 0.5f; Run(V(-x, 0, -z), V(x, 0, -z)); Run(V(x, 0, -z), V(x, 0, z)); Run(V(-x, 0, z), V(-x, 0, -z)); Run(V(-x, 0, z), V(-0.6f, 0, z)); Run(V(0.6f, 0, z), V(x, 0, z)); m.ink = 0.026f; m.Pop(); Use(0);
        }
        void Cart(Vector3 p, float yaw, Rng r, int goods)
        {
            UseAt(p); var m = props; m.Push(p, yaw); m.ink = 0.026f; Bx(m, T_WOOD2, 0, 0.72f, 0, 1.3f, 0.12f, 2f, 0.03f, r, 0.01f); foreach (float s in new[] { -1f, 1f }) { Bx(m, T_WOOD, s * 0.65f, 0.95f, 0, 0.08f, 0.4f, 2f, 0.02f); m.col = T_WOOD3; m.Rod(V(s * 0.5f, 0.72f, 0.9f), V(s * 0.42f, 0.5f, 2.3f), 0.05f, 6); m.Push(V(s * 0.8f, 0.5f, -0.2f)); m.Ring(Vector3.zero, Vector3.right, 0.46f, 0.07f, 16); for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 4f; m.Rod(V(0, Mathf.Cos(a) * 0.44f, Mathf.Sin(a) * 0.44f), V(0, -Mathf.Cos(a) * 0.44f, -Mathf.Sin(a) * 0.44f), 0.03f, 4); } m.Pop(); }
            if (goods < 0) { m.col = G.C("e6c56e"); m.Ball(V(0, 1.1f, 0), V(0.72f, 0.5f, 1.05f), 11, 0.1f, 3f); } else for (int i = 0; i < 6; i++) Good(m, V((i % 2 - 0.5f) * 0.6f, 0.8f, (i / 2 - 1) * 0.6f), goods, i, r); m.ink = 0.026f; if (D.IsFloor(p)) Blk(m, UP * 0.7f, V(1.9f, 1.4f, 2.4f)); m.Pop(); Use(0);
        }
        void Laundry(Vector3 a, Vector3 b, Rng r)
        {
            UseAt(a); var m = props; m.ink = 0.02f; m.col = T_WOOD; foreach (var q in new[] { a, b }) m.Rod(q, q + UP * 2.5f, 0.06f, 6); var u = (b - a).normalized; float len = (b - a).magnitude; m.ink = 0.01f; m.col = ROPE; m.Tube(MapMesh.Curve(6, a + UP * 2.4f, (a + b) * 0.5f + UP * 2.2f, b + UP * 2.4f), k => 0.018f, 4); m.ink = 0.02f; m.sway = 0.08f; float t = 0.6f; int i = 0;
            while (t < len - 1f) { float w = r.Range(0.55f, 1.1f), h = r.Range(0.7f, 1.2f), t0 = t; m.phase = i; m.col = new[] { G.C("fff6ea"), T_ROOFS[1], T_PINK2, G.C("f4d27a"), T_ROOFS[3] }[i++ % 5]; m.Sheet(1, 3, (s, v) => a + u * (t0 + s * w) + UP * (2.4f - 0.8f * (t0 + s * w) / len * (1f - (t0 + s * w) / len) - v * h), (s, v) => v); t += w + 0.18f; }
            m.sway = 0f; m.phase = 0f; m.ink = 0.026f; Use(0);
        }
        void Farm(Vector3 c, Rng r)
        {
            // 강 남쪽: 밭 두 뙈기 · 헛간 · 건초, 강가의 나루와 쪽배
            Vector3 P(float x, float z) => c + V(x, 0, z); Garden(P(-29f, -44f), 4f, 9f, 5f, r); Garden(P(-14.5f, -36.6f), -6f, 3.4f, 4.4f, r); Garden(P(28f, -43f), -5f, 8f, 4.4f, r);
            var m = Lot(P(-40f, -46f), 30f, 0.036f); Foot(m, 7f, 8f, r); Walls(m, 7f, 8f, 0.4f, 3.4f, G.C("b9524a"), PLAIN, r, T_WOOD); Gable(m, 7f, 8f, 3.8f, 3.4f, G.C("b9524a"), T_ROOFS[6], r, G.C("f3e6d8"), false, 0.5f, 6); Bx(m, T_WOOD3, 0, 1.6f, 4.05f, 2.8f, 2.8f, 0.1f, 0.03f); foreach (float s in new[] { -1f, 1f }) { m.col = G.C("f3e6d8"); m.Box(V(0, 1.6f, 4.12f), V(0.2f, 3.6f, 0.06f), Quaternion.Euler(0, 0, s * 43f), 0.02f); } EndLot();
            foreach (var (x, z) in new[] { (-21f, -42f), (-22.4f, -41f), (19f, -41f), (33.6f, -38.6f) }) { UseAt(P(x, z)); props.Push(P(x, z) + UP * 0.62f, r.Range(0f, 180f)); props.ink = 0.028f; props.col = G.C("e6c56e"); props.Rod(V(-0.55f, 0, 0), V(0.55f, 0, 0), 0.62f, 14); props.ink = 0.012f; props.col = G.C("c79f49"); foreach (float s in new[] { -0.56f, 0.56f }) foreach (float q in new[] { 0.2f, 0.42f }) props.Ring(V(s, 0, 0), Vector3.right, q, 0.02f, 14); props.ink = 0.026f; props.Pop(); }
            m = Lot(P(12.5f, -23.4f), 180f, 0.026f); for (int i = 0; i < 6; i++) Bx(m, Sh(T_WOOD2, Vary(r)), 0, 0.02f, i * 0.42f, 1.7f, 0.1f, 0.38f, 0.02f, r, 0.02f); foreach (float x in new[] { -0.8f, 0.8f }) foreach (float z in new[] { 0.2f, 2f }) { m.col = T_WOOD3; m.Rod(V(x, -1f, z), V(x, 0.5f, z), 0.1f, 7); } EndLot();
            foreach (var (x, z, yaw) in new[] { (15.6f, -24.6f, 82f), (-13.6f, -25.8f, 100f) }) { m = Lot(P(x, z), yaw, 0.026f); m.col = T_ROOFS[x > 0 ? 0 : 1]; m.Sheet(6, 10, (s, w) => { float a = (s - 0.5f) * Mathf.PI, t = (w - 0.5f) * 2f, b = 0.72f * Mathf.Sqrt(Mathf.Max(1f - t * t * 0.94f, 0.02f)); return V(Mathf.Sin(a) * b, -0.32f - Mathf.Cos(a) * 0.42f + t * t * 0.2f, t * 1.6f); }); foreach (float z2 in new[] { -0.5f, 0.45f }) Bx(m, T_WOOD2, 0, -0.42f, z2, 1.1f, 0.07f, 0.26f, 0.02f); m.col = T_WOOD; m.Rod(V(-0.9f, -0.2f, -0.6f), V(0.5f, -0.36f, 0.9f), 0.035f, 5); EndLot(); }
        }
        void Tree(Vector3 at, float s, Color c, Rng r)
        {
            var m = props; m.Push(at, r.Range(0f, 360f), s); m.ink = 0.035f; m.col = T_WOOD; m.Tube(MapMesh.Curve(4, Vector3.zero, V(0.1f, 1.1f, 0), V(-0.05f, 2.3f, 0.05f)), k => 0.3f * (1f - k * 0.45f), 9); m.sway = 0.03f; m.phase = r.Range(0f, 6f);
            foreach (var (x, y, z, q, k) in new[] { (0f, 3.5f, 0f, 1.35f, 1f), (-0.95f, 2.85f, 0.25f, 0.95f, 0.93f), (0.95f, 2.95f, -0.2f, 1f, 0.95f), (0.1f, 2.75f, 0.85f, 0.85f, 0.9f), (0.25f, 4.4f, -0.1f, 0.85f, 1.08f) }) { m.col = Sh(c, k); m.Ball(V(x, y, z), V(q, q * 0.88f, q), 12, 0.09f, x * 3f + y); }
            m.sway = 0f; m.phase = 0f; m.ink = 0.026f; m.Pop();
        }
        Vector3 LampPost(Vector3 at, float yaw, Rng r, bool lit = true)
        {
            var m = props; m.Push(at, yaw); Lt(m, T_STONE2, Vector3.zero, 10, 0.34f, 0f, 0.32f, 0.2f, 0.2f, 0.28f); m.col = T_WOOD3; m.Rod(UP * 0.2f, UP * 3.3f, 0.085f, 8); m.Tube(MapMesh.Curve(5, UP * 3.1f, V(0, 3.62f, 0.2f), V(0, 3.5f, 0.72f)), k => 0.05f, 7); Lantern(m, V(0, 2.82f, 0.72f), 1.3f, T_LAMP);
            var w = m.World(V(0, 3.05f, 0.72f)); if (lit) Glow(w, T_LAMP, 8f, 1.7f, true); Halo(w, 1.25f, T_LAMP, 0.42f); var top = m.World(UP * 3.3f); m.Pop(); Solid(at + UP * 1.5f, V(0.4f, 3f, 0.4f), BARS_LAYER, "lamp"); return top;
        }
        void WeaponRack2(MapMesh m, Rng r)
        {
            foreach (float x in new[] { -0.9f, 0.9f }) { Bx(m, T_WOOD, x, 0.62f, 0, 0.15f, 1.24f, 0.16f, 0.04f); Bx(m, T_WOOD, x, 0.07f, 0.05f, 0.2f, 0.14f, 0.7f, 0.04f); } Bx(m, T_WOOD2, 0, 1.08f, 0.02f, 2.1f, 0.14f, 0.15f, 0.03f); Bx(m, T_WOOD2, 0, 0.3f, 0.2f, 2.1f, 0.12f, 0.3f, 0.03f);
            for (int i = 0; i < 3; i++) { m.Push(V(-0.55f + i * 0.55f, 0.38f, 0.24f)); if (i == 1) Axe2(m, Vector3.zero, Quaternion.Euler(-11f, 0, 0), 1f); else Sword2(m, Vector3.zero, Quaternion.Euler(-11f, 0, 0), 1f, T_ROOFS[i]); m.Pop(); }
            Blk(m, UP * 0.7f, V(2.1f, 1.4f, 0.8f));
        }
    }

    /// 마을의 움직임: 방앗간 날개, 돌진의 숨 쉬는 빛, 플레이어 둘레에 흩날리는 꽃잎
    public class TownLife : MonoBehaviour
    {
        List<Transform> spin; Material stone, pet; Mesh mesh; Vector3 home; Transform[] ps; Vector3[] at; float[] seed; float t, flash;
        public void Setup(List<Transform> blades, Material way, Vector3 spawn)
        {
            spin = blades; stone = way; home = spawn; pet = Toon.Unshaded(G.C("ff9db4"));
            mesh = new Mesh { name = "petal" }; mesh.SetVertices(new List<Vector3> { new Vector3(-0.075f, 0, 0), new Vector3(0, 0.01f, 0.045f), new Vector3(0.075f, 0, 0), new Vector3(0, 0.01f, -0.045f) }); mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3, 2, 1, 0, 3, 2, 0 }, 0); mesh.RecalculateNormals();
            const int N = 44; ps = new Transform[N]; at = new Vector3[N]; seed = new float[N];
            for (int i = 0; i < N; i++) { ps[i] = Toon.AddMat(transform, mesh, pet, home, false).transform; seed[i] = Random.value * 10f; at[i] = new Vector3(Random.Range(-11f, 11f), Random.Range(0f, 7f), Random.Range(-11f, 11f)); }
        }
        /// 돌아온 순간: 돌진이 환하게 빛남
        public void Arrive() => flash = 1f;
        void Update()
        {
            var gm = GameMain.I; if (!gm || !gm.player) return; float dt = Time.deltaTime; t += dt; flash = Mathf.MoveTowards(flash, 0f, dt * 0.6f); foreach (var b in spin) if (b) b.Rotate(0, 0, 14f * dt, Space.Self);
            if (stone) stone.SetColor("_BaseColor", G.C("9fe4ff") * (0.75f + 0.2f * Mathf.Sin(t * 1.7f) + flash * 1.6f));
            var pp = gm.player.transform.position; float near = Mathf.InverseLerp(26f, 10f, (pp - home).magnitude);   // 큰 꽃나무에서 멀수록 드물게
            for (int i = 0; i < ps.Length; i++)
            {
                float s = seed[i]; at[i] += new Vector3(0.55f + 0.5f * Mathf.Sin(t * 0.9f + s), -0.55f - 0.12f * Mathf.Sin(t * 2f + s * 2f), 0.35f * Mathf.Cos(t * 0.7f + s)) * dt; var o = at[i] - new Vector3(pp.x - home.x, 0, pp.z - home.z);
                if (at[i].y < 0f) at[i].y += 7f; if (o.x > 11f) at[i].x -= 22f; else if (o.x < -11f) at[i].x += 22f; if (o.z > 11f) at[i].z -= 22f; else if (o.z < -11f) at[i].z += 22f;
                bool on = i < Mathf.Lerp(12f, ps.Length, near); if (ps[i].gameObject.activeSelf != on) ps[i].gameObject.SetActive(on); if (!on) continue;
                ps[i].position = home + at[i]; ps[i].rotation = Quaternion.Euler(t * 90f + s * 60f, s * 80f + t * 40f, t * 70f);
            }
        }
        void OnDestroy() { if (mesh) Destroy(mesh); if (pet) Destroy(pet); }
    }
}
