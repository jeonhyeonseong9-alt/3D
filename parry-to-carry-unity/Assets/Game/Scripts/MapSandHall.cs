using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 2스테이지 「태양신의 피라미드」의 뼈대: 이집트식 석문 · 기둥 · 창 · 갓돌 · 난간, 모래 바다에 반쯤 묻힌 파피루스 기둥, 떠 있는 해 장식, 고양이 얼굴 출구.
    /// 뒷배경(피라미드 안쪽 벽 · 문 너머의 사막 · 모래 바다 무늬)은 셰이더 PtcTomb.hlsl이 그림.
    public partial class Level
    {
        const float SAND_Y = -2.6f;   // 모래 바다의 높이(섬 바닥 = 0)

        /// 피라미드 천장까지의 높이(월드 y). 셰이더의 TWH · TPH와 같은 값
        float TombY(Vector3 p) { float q = Mathf.Clamp01(Mathf.Max(Mathf.Abs(p.x - domeC.x), Mathf.Abs(p.z - domeC.z)) / domeR); return BASE_Y + domeR / 80f * (26f + 92f * (1f - q)); }

        /// 섬 아래를 채운 모래 바다(평평한 한 판, 언덕 무늬는 셰이더)
        void SandSea()
        {
            var w = new Material(Toon.MapMistShader); w.SetFloat("_Layer", 0f); var q = Toon.AddMat(transform, Toon.Box(V(domeR * 2f, 0.02f, domeR * 2f)), w, V(domeC.x, SAND_Y, domeC.z), false); q.gameObject.name = "sandSea"; q.receiveShadows = false;
        }

        // ───────── 섬 위: 기둥 · 석문 · 창

        /// 벽 사이의 네모 기둥: 위로 좁아지는 몸통 + 칠한 띠 + 나팔처럼 벌어진 머리. 규칙(걷힘 · 단면)은 Pier와 같음
        void SandPier(Vector3 p, Quaternion rot, float h, MapStyle st, Rng r, float w, float d, Vector3? at, int fin, float fs)
        {
            var m = stone; var c = at ?? p; m.tag = new Vector2(c.x, c.z); m.mode = 5f; m.Push(p, rot); var body = Mix(st.wA, S_IVORY, 0.45f); float ik = m.ink;
            m.col = Sh(st.wC, 0.92f); m.Box(new Vector3(0, (DEEP_Y + 0.1f) * 0.5f, 0), new Vector3(w + 0.1f, 0.1f - DEEP_Y, d + 0.08f), 0.06f);
            m.col = Sh(st.cap, 0.92f); m.Box(new Vector3(0, 0.19f, 0), new Vector3(w + 0.26f, 0.44f, d + 0.22f), 0.06f, r, 0.015f);
            float t = h - 0.94f; m.col = Sh(body, Vary(r, 0.03f)); m.Box(new Vector3(0, 0.38f + (t - 0.38f) * 0.5f, 0), new Vector3(w, t - 0.34f, d), 0.06f, r, 0.012f, 0.1f);
            float kw = w * 0.93f, kd = d * 0.93f; Color[] band = { S_CLAY, S_GOLD, st.trim }; m.ink = 0.012f; for (int i = 0; i < 3; i++) { m.col = band[i]; m.Box(new Vector3(0, t + 0.05f + i * 0.11f, 0), new Vector3(kw + 0.02f, 0.115f, kd + 0.02f), 0.015f); } m.ink = ik;
            m.col = st.trim; m.Box(new Vector3(0, h - 0.42f, 0), new Vector3(kw, 0.4f, kd), 0.05f, null, 0f, -0.3f); m.col = Sh(st.cap, 0.98f); m.Box(new Vector3(0, h - 0.1f, 0), new Vector3(w + 0.34f, 0.26f, d + 0.3f), 0.06f, r, 0.012f);
            if (h > 2.6f && r.Randf() < 0.55f) { m.Push(new Vector3(0, 0.62f + (t - 0.62f) * 0.52f, d * 0.5f - 0.035f), Quaternion.Euler(-1.6f, 0, 0)); Glyph(m, Vector3.zero, Mathf.Min(w * 0.62f, 0.62f), r.RangeI(0, 5), GlyphCol(r)); m.Pop(); }
            if (fin >= 0) { float y = h + 0.02f; m.col = S_GOLD; if (fin == 0) { m.Push(new Vector3(0, y, 0), Quaternion.Euler(0, 45f, 0)); m.Lathe(Vector3.zero, 4, new[] { 0.36f * fs, 0f, 0.012f, 0.46f * fs }); m.Pop(); } else { m.Box(new Vector3(0, y + 0.06f, 0), new Vector3(0.34f, 0.12f, 0.3f), 0.03f); m.Ball(new Vector3(0, y + 0.36f * fs, 0), new Vector3(0.27f, 0.27f, 0.09f) * fs, 16); } }
            // 걷혔을 때의 단면 덮개
            float qx = w * 0.455f, qz = d * 0.465f, qy = h - 0.12f; m.ink = 0f; m.mode = 6f; m.col = body; var qu = new Vector2(0f, qy); m.Quad(new Vector3(-qx, qy, -qz), new Vector3(qx, qy, -qz), new Vector3(qx, qy, qz), new Vector3(-qx, qy, qz), UP, qu, qu, qu, qu);
            m.ink = ik; m.mode = 0f; m.tag = null; m.Pop();
        }

        /// 날개 달린 해(문 위 장식). 앞뒤 어느 쪽에서 봐도 보이게 두께를 관통시킴
        static void WingedSun(MapMesh m, float s, float th)
        {
            float ik = m.ink; m.ink = 0.022f; Color[] c = { S_TEAL, S_CLAY, S_IVORY };
            foreach (float x in new[] { -1f, 1f }) for (int i = 0; i < 3; i++) { float y = 0.2f - i * 0.17f, l = 1.75f - i * 0.42f; m.col = c[i]; m.Slab(MapMesh.Pts(x * 0.2f * s, (y + 0.1f) * s, x * l * s, (y + 0.2f) * s, x * (l + 0.06f) * s, (y + 0.06f) * s, x * 0.2f * s, (y - 0.1f) * s), -th + i * 0.02f, th - i * 0.02f, 0.03f); }
            m.col = S_GOLD; m.glow = 0.14f; m.Push(Vector3.zero, Quaternion.Euler(90f, 0, 0)); m.Lathe(UP * -(th + 0.06f), 22, new[] { 0.3f * s, 0f, 0.36f * s, 0.05f, 0.36f * s, th * 2f + 0.07f, 0.3f * s, th * 2f + 0.12f }); m.Pop(); m.glow = 0f; m.ink = ik;
        }

        /// 석문의 들보: 넓은 돌 + 칠한 띠 + 나팔 처마. part = 0 온전, 1 가운데가 무너짐. 머리 위라 카메라가 가까우면 사라짐
        void Lintel(Vector3 c, Quaternion rot, float len, float y, float dep, float s, MapStyle st, Rng r, bool broken)
        {
            var m = stone; m.mode = 3f; m.Push(c, rot); var body = Mix(st.wA, S_IVORY, 0.35f); float ik = m.ink;
            void Part(float a, float b)
            {
                float x = (a + b) * 0.5f, l = b - a; m.ink = ik; m.col = Sh(body, Vary(r, 0.03f)); m.Box(V(x, y + 0.36f * s, 0), V(l, 0.72f * s, dep), 0.06f, r, 0.015f);
                m.ink = 0.012f; m.col = S_CLAY; m.Box(V(x, y + 0.66f * s, 0), V(l + 0.03f, 0.1f * s, dep + 0.04f), 0.02f); m.col = S_GOLD; m.Box(V(x, y + 0.76f * s, 0), V(l + 0.04f, 0.1f * s, dep + 0.06f), 0.02f); m.ink = ik;
                m.col = st.trim; m.Box(V(x, y + 1.02f * s, 0), V(l, 0.44f * s, dep), 0.05f, null, 0f, -0.16f); m.col = st.cap; m.Box(V(x, y + 1.33f * s, 0), V(l + 0.42f * s, 0.2f * s, dep * 1.34f), 0.05f, r, 0.015f);
                m.ink = 0f; m.col = S_IVORY; int n = Mathf.Max(1, Mathf.RoundToInt(l / (0.34f * s))); foreach (float z in new[] { -1f, 1f }) for (int i = 0; i < n; i++) { float px = a + (i + 0.5f) * l / n; m.Stroke(V(0, 0.3f, z).normalized, 0.09f * s, V(px, y + 0.86f * s, z * (dep * 0.5f + 0.02f)), V(px, y + 1.03f * s, z * (dep * 0.55f + 0.03f)), V(px, y + 1.2f * s, z * (dep * 0.59f + 0.03f))); } m.ink = ik;
            }
            float h = len * 0.5f; if (!broken) { Part(-h, h); m.Push(V(0, y + 0.42f * s, 0)); WingedSun(m, 1.15f * s, dep * 0.5f + 0.05f); m.Pop(); }
            else { Part(-h, -h + len * 0.3f); Part(h - len * 0.24f, h); }
            m.Pop(); m.mode = 0f;
        }

        /// 창 · 벽감의 네모 틀: 들보 · 옆기둥 · 턱. 창에는 돌 창살과 그 너머의 햇빛
        void SandHole(Bay b, Hole h, Rng r)
        {
            var m = stone; float mid = (h.x0 + h.x1) * 0.5f, hw = (h.x1 - h.x0) * 0.5f, hh = h.y1 - h.y0; Vector3 dx = b.s.Dir, n = b.s.n; m.Push(b.At(0f) + dx * mid, Quaternion.LookRotation(n));
            foreach (float x in new[] { -1f, 1f }) { m.col = Mix(b.st.wA, S_IVORY, 0.4f); m.Box(V(x * (hw + 0.13f), h.y0 + hh * 0.5f, 0.03f), V(0.3f, hh + 0.1f, 0.22f), 0.04f, r, 0.01f); }
            m.col = b.st.trim; m.Box(V(0, h.y1 + 0.2f, 0.05f), V(hw * 2f + 0.62f, 0.34f, 0.26f), 0.04f, null, 0f, -0.08f); m.col = b.st.cap; m.Box(V(0, h.y1 + 0.43f, 0.07f), V(hw * 2f + 0.86f, 0.15f, 0.36f), 0.04f, r, 0.01f); m.Box(V(0, h.y0 - 0.09f, 0.06f), V(hw * 2f + 0.66f, 0.2f, 0.4f), 0.05f, r, 0.012f);
            m.col = S_GOLD; m.Ball(V(0, h.y1 + 0.2f, 0.2f), V(0.12f, 0.12f, 0.05f), 12);
            if (b.mod == 1)
            {
                m.ink = 0f; m.glow = 0.5f; m.col = G.C("ffe0a0"); m.Plate(V(0, h.y0 + hh * 0.5f, -WALL_T * 0.55f), Vector3.right, UP, MapMesh.Pts(-hw - 0.02f, -hh * 0.5f - 0.02f, hw + 0.02f, -hh * 0.5f - 0.02f, hw + 0.02f, hh * 0.5f + 0.02f, -hw - 0.02f, hh * 0.5f + 0.02f), Vector3.forward); m.glow = 0f; m.ink = 0.02f;
                m.col = Mix(b.st.wA, S_IVORY, 0.2f); int k = 3; for (int i = 0; i < k; i++) m.Box(V((i - 1) * hw * 0.62f, h.y0 + hh * 0.5f, -WALL_T * 0.38f), V(0.15f, hh + 0.04f, 0.16f), 0.03f, r, 0.008f);
                m.ink = 0.03f; if (b.s.region != R_PREP) Glow(b.Mid + n * 0.7f + UP * 1.7f, G.C("ffcf7a"), 4.2f, 0.9f);
            }
            m.Pop();
        }

        /// 돌길 옆에 줄지어 앉은 고양이 석상(난간 바깥의 받침 위)과 불 그릇
        void CausewayMark(Bay b, Vector3 p, int i, Rng r)
        {
            var m = stone; var q = p - b.s.n * 0.62f; m.Push(q, b.Rot); m.col = Sh(b.st.wB, 0.95f); m.Box(V(0, (DEEP_Y - 0.05f) * 0.5f, 0), V(1.12f, -DEEP_Y - 0.05f, 1.1f), 0.06f, r, 0.015f); m.col = b.st.cap; m.Box(V(0, 0.06f, 0), V(1.3f, 0.24f, 1.26f), 0.05f, r, 0.012f); m.Pop();
            if (i % 2 == 0) { CatStatue(stone, q + UP * 0.16f, b.Rot.eulerAngles.y, 0.78f, r.Randf() < 0.2f ? G.C("5c6a70") : S_STONE, r); return; }
            m = props; m.Push(q + UP * 0.16f, b.Rot); m.col = S_IVORY; m.Lathe(Vector3.zero, 14, new[] { 0.34f, 0f, 0.3f, 0.12f, 0.17f, 0.26f, 0.15f, 0.9f, 0.2f, 1.0f }); m.col = S_GOLD; m.Lathe(UP * 0.98f, 16, new[] { 0.16f, 0f, 0.4f, 0.16f, 0.46f, 0.3f, 0.42f, 0.32f }); m.ink = 0f; m.col = S_BROWN; m.Lathe(UP * 1.24f, 14, new[] { 0.4f, 0f, 0.4f, 0.03f }); m.ink = 0.026f; Flame(m, UP * 1.24f, 1.7f, r); m.Pop();
            Glow(q + b.s.n * 0.9f + UP * 1.7f, FIRE_L, 7.5f, 1.35f, true); Halo(q + UP * 1.8f, 1.3f, FIRE_L, 0.2f);
        }

        // ───────── 모래 바다 위의 큰 것

        /// 파피루스 기둥(약 12~17m): 다발처럼 골이 진 몸통 · 칠한 띠 · 꽃처럼 벌어진 머리. 밑동은 모래에 묻힘. 일부는 부러짐
        void PapyrusColumn(MapMesh m, Vector3 p, float R, Rng r)
        {
            var s = NearSide(p); var to = G.Flat((s.a + s.b) * 0.5f - p); float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, lo = SAND_Y - 0.6f; bool cut = r.Randf() < 0.24f; float h = cut ? r.Range(3.6f, 7f) : r.Range(12.5f, 16.5f), t0 = r.Range(0.94f, 1.05f);
            m.Push(V(p.x, lo, p.z), Quaternion.Euler(cut ? r.Range(-5f, 5f) : 0f, yaw, cut ? r.Range(-5f, 5f) : 0f)); m.ink = 0.05f;
            m.col = S_IVORY; m.Lathe(Vector3.zero, 24, new[] { R * 1.5f, 0f, R * 1.5f, 0.95f, R * 1.36f, 1.15f }); m.col = Sh(S_STONE, t0); float body = cut ? h : h * 0.74f; m.Lathe(UP * 1.1f, 24, new[] { R * 0.86f, 0f, R * 1.02f, 0.7f, R * 1.0f, body * 0.5f, R * 0.86f, body }, 0.045f, 8);
            m.col = S_TEAL; m.Lathe(UP * 1.12f, 24, new[] { R * 1.0f, 0f, R * 1.09f, 0.35f, R * 1.07f, 0.75f, R * 1.03f, 0.8f }, 0.045f, 8);
            int gl = cut ? 1 : 3; for (int i = 0; i < gl; i++) { float y = 3.6f + i * 2.1f; if (y > body - 0.6f) break; m.Push(V(0, y, R * 1.0f)); Glyph(m, Vector3.zero, 1.55f, r.RangeI(0, 5), GlyphCol(r)); m.Pop(); }
            if (cut) { m.col = Sh(S_STONE, 0.86f); for (int i = 0; i < 5; i++) { float a = i * 1.26f; m.Push(V(Mathf.Cos(a) * R * 0.5f, body + 1.05f, Mathf.Sin(a) * R * 0.5f), Quaternion.Euler(r.Range(-12f, 12f), r.Range(0f, 90f), r.Range(-12f, 12f))); m.Box(Vector3.zero, V(R * 0.75f, r.Range(0.5f, 1.3f), R * 0.7f), 0.08f, r, 0.05f); m.Pop(); } m.Push(V(R * 2.3f, 0.75f, R * 0.6f), Quaternion.Euler(0, r.Range(0f, 90f), 84f)); m.col = Sh(S_STONE, t0); m.Lathe(Vector3.zero, 20, new[] { R * 0.9f, -1.1f, R * 0.88f, 1.1f }, 0.045f, 8); m.Pop(); }
            else
            {
                Color[] bd = { S_CLAY, S_GOLD, S_TEAL, S_IVORY, S_CLAY }; for (int i = 0; i < 5; i++) { m.col = bd[i]; m.ink = 0.03f; m.Lathe(UP * (body + 0.1f + i * 0.36f), 24, new[] { R * 0.9f, 0f, R * 0.96f, 0.05f, R * 0.96f, 0.31f, R * 0.9f, 0.36f }); }
                m.ink = 0.05f; float y0 = body + 1.9f, y1 = h + 1.1f; var f = Flare(R * 0.86f, R * 1.95f, y0, y1, 8); m.col = S_TEAL; m.Lathe(Vector3.zero, 24, f); m.ink = 0.025f; m.col = S_IVORY; FlareRibs(m, f, 12, 0.13f); m.ink = 0.05f; m.col = S_GOLD; m.Lathe(UP * (y1 - 0.05f), 24, new[] { R * 1.93f, 0f, R * 2.0f, 0.1f, R * 2.0f, 0.3f, R * 1.86f, 0.36f }); m.col = Sh(S_STONE, 0.96f); m.Box(UP * (y1 + 0.75f), V(R * 2.1f, 0.9f, R * 2.1f), 0.1f, r, 0.03f);
            }
            m.ink = 0.026f; m.Pop(); Mound(m, p, R * 2.5f, r);
        }

        /// 큰 것의 밑동에 쌓인 모래 언덕
        static void Mound(MapMesh m, Vector3 p, float rad, Rng r)
        {
            m.Push(V(p.x + r.Range(-0.4f, 0.4f), SAND_Y - 0.05f, p.z + r.Range(-0.4f, 0.4f)), r.Range(0f, 360f)); float ik = m.ink; m.ink = 0f; m.col = G.C("d9ab6b"); m.Lathe(Vector3.zero, 22, new[] { rad, 0f, rad * 0.8f, 0.12f, rad * 0.5f, 0.5f, rad * 0.24f, 0.86f, 0.02f, 0.98f }, 0.08f, 3); m.ink = ik; m.Pop();
        }

        /// 떠 있는 해 장식: 금 고리 + 빛나는 해 + 여덟 갈래 빛살(샹들리에 자리)
        void SunLamp(MapMesh m, Vector3 p, float R, Rng r, bool near)
        {
            m.Push(p, r.Range(0f, 45f)); m.mode = near ? 3f : 2f; if (!near) { m.sway = 0.18f; m.phase = r.Range(0f, 6f); } m.ink = 0.03f; m.glow = 0.3f; m.col = S_GOLD; m.Ring(Vector3.zero, UP, R * 0.62f, R * 0.055f, 28); m.ink = 0.022f; m.col = S_TEAL; m.Ring(UP * R * 0.02f, UP, R * 0.76f, R * 0.03f, 28);
            for (int i = 0; i < 8; i++) { float a = i * 45f; m.Push(Quaternion.Euler(0, a, 0) * V(0, 0, R * 0.8f), Quaternion.Euler(0, a, 0) * Quaternion.Euler(90f, 0, 0)); m.col = i % 2 == 0 ? S_GOLD : S_IVORY; m.Lathe(Vector3.zero, 6, new[] { R * 0.085f, 0f, R * 0.075f, R * 0.12f, 0.006f, R * (i % 2 == 0 ? 0.5f : 0.34f) }); m.Pop(); if (i % 2 == 0) { m.col = S_GOLD; m.Rod(Quaternion.Euler(0, a, 0) * V(0, 0, R * 0.22f), Quaternion.Euler(0, a, 0) * V(0, 0, R * 0.62f), R * 0.025f, 6); } }
            m.ink = 0f; m.glow = 0.9f; m.col = G.C("ffd98a"); m.Ball(Vector3.zero, R * 0.24f, 16); m.glow = 0f; m.mode = 0f; m.sway = 0f; m.phase = 0f; m.ink = 0.026f; m.Pop();
        }

        /// 출구의 고양이 얼굴: 뿔 대신 귀, 줄무늬 두건, 이마의 해(MapGate 안에서 부름)
        void CatGate(MapMesh m, Rng r)
        {
            foreach (float x in new[] { -1f, 1f })
            {
                m.ink = 0.036f; m.col = G.C("d9ac6c"); m.Slab(MapMesh.Pts(x * 0.95f, 4.05f, x * 2.35f, 4.0f, x * 2.2f, 5.5f), 0.2f, 0.78f, 0.1f); m.ink = 0.018f; m.col = S_CLAY; m.Slab(MapMesh.Pts(x * 1.35f, 4.2f, x * 2.12f, 4.16f, x * 2.06f, 5.0f), 0.74f, 0.84f, 0.03f);
                m.ink = 0.03f; for (int i = 0; i < 6; i++) { float w = 0.62f + i * 0.05f; Bx(m, i % 2 == 0 ? S_TEAL : S_GOLD, x * (2.52f + i * 0.05f), 3.72f - i * 0.62f, 0.42f, w, 0.6f, 0.8f, 0.06f, r, 0.015f); }
                m.ink = 0f; m.col = S_BROWN; for (int i = 0; i < 3; i++) { float y = 3.34f - i * 0.12f; m.Stroke(V(0, 0, 1f), 0.075f, V(x * 0.62f, y, 1.3f), V(x * 1.1f, y + 0.02f - i * 0.05f, 1.32f), V(x * 1.62f, y + 0.08f - i * 0.12f, 1.24f)); }
            }
            m.ink = 0.02f; m.col = S_CLAY; m.Slab(MapMesh.Pts(-0.2f, 3.38f, 0.2f, 3.38f, 0f, 3.18f), 1.18f, 1.34f, 0.04f); m.col = S_GOLD; m.glow = 0.2f; m.Ball(V(0, 4.55f, 1.0f), V(0.34f, 0.34f, 0.12f), 16); m.glow = 0f; m.ink = 0.036f;
        }
    }
}
