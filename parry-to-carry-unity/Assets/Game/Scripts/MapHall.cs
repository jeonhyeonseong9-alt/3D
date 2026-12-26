using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 2스테이지 보스 방 「신의 광장」: 좌우 대칭의 긴 신전 광장. 북쪽 끝에 그 보스의 거대한 좌상과 큰 해, 양옆에 줄지어 선 수호 거상과 열주.
    /// 방 모양은 Dungeon.GenHall, 하늘(북쪽의 큰 창 · 해)은 PtcTomb.hlsl의 _PtcGod이 그림. 싸우는 바닥 위에는 아무것도 놓지 않음.
    public partial class Level
    {
        /// 0 = 보통 층, 1 = 세트(저녁놀의 투기장), 2 = 라메스(태양 신전)
        public static int Hall;
        public static Vector3 HallCenter; public const float GOD_PITCH = -0.07f, HALL_PITCH = -0.25f;   // 거상이 화면 안에 들어오게 덜 내려다보는 카메라의 첫 각도
        static readonly Color JACKAL = G.C("4d4552");
        readonly List<(GameObject g, Vector3 at)> hallFires = new List<(GameObject, Vector3)>(); readonly List<Material> hallEyes = new List<Material>();

        Vector3 HallC() { var rc = D.rooms[0].rect; return (D.Center(new Vector2Int(rc.x, rc.y)) + D.Center(new Vector2Int(rc.xMax - 1, rc.yMax - 1))) * 0.5f; }

        void GodHall(Rng r)
        {
            var c = HallCenter = HallC(); var rc = D.rooms[0].rect; float hx = rc.width * Dungeon.C * 0.5f, hz = rc.height * Dungeon.C * 0.5f; bool set = Hall == 1; float z0 = c.z + hz;
            UseAt(V(c.x, 0, z0 + 20f)); var m = far; m.ink = 0.06f; float k = 0.84f;
            // 북쪽: 문 뒤로 오르는 넓은 계단과 단
            if (set) for (int i = 0; i < 4; i++) Bx(m, Sh(i % 2 == 0 ? S_STONE : S_IVORY, k * 0.9f), c.x, SAND_Y + 0.5f + i * 0.95f, z0 + 17f + i * 1.2f, 46f - i * 3f, 1f, 25f - i * 0.4f, 0.12f);
            if (set) Bx(m, S_TEAL, c.x, SAND_Y + 4.0f, z0 + 21.2f, 36.4f, 0.35f, 24.4f, 0.08f); float top = SAND_Y + 4.1f;
            if (set)
            {
                Colossus(m, V(c.x, top, z0 + 21f), 180f, 1.62f, true, k);
                foreach (float x in new[] { -1f, 1f }) { Obelisk(m, V(c.x + x * 12.5f, top, z0 + 13f), 5.0f, r, 0.06f); m.ink = 0.06f; Colossus(m, V(c.x + x * 22.5f, SAND_Y, z0 + 13f), 180f - x * 16f, 1.02f, true, k * 0.92f); }
            }
            else
            {
                // 거신이 솟는 모래: 부풀어 오른 언덕이 허리를 감쌈. 몸은 RamesGod이 만듦
                m.ink = 0.05f; for (int i = 0; i < 15; i++) { float a = (i - 7) * 0.31f, q = 13f + r.Range(-1.5f, 1.5f); m.col = Sh(i % 2 == 0 ? G.C("dcae6c") : G.C("cf9d5a"), 1f); m.Ball(V(c.x + Mathf.Sin(a) * q * 1.25f, SAND_Y - 0.9f, z0 + 11f - Mathf.Cos(a) * q * 0.62f), V(r.Range(3.4f, 5f), r.Range(1.6f, 2.5f), r.Range(2.6f, 3.4f)), 16); }
                foreach (float x in new[] { -1f, 1f }) { Pylon(m, V(c.x + x * 38f, SAND_Y, z0 + 27f), 24f, 25f, x, 1.05f, 180f + x * 16f); Obelisk(m, V(c.x + x * 25f, SAND_Y, z0 + 8f), 4.6f, r, 0.06f); m.ink = 0.06f; }
            }
            // 양옆: 낮은 단 위에 선 거상과 그 뒤의 열주, 기둥머리를 잇는 들보
            foreach (float x in new[] { -1f, 1f })
            {
                float sx = c.x + x * (hx + 10.5f);
                for (int i = 0; i < (set ? 4 : 3); i++)
                {
                    float z = c.z - hz + 7f + i * 11f; UseAt(V(sx, 0, z)); far.ink = 0.055f; Bx(far, Sh(S_STONE, 0.8f), sx, SAND_Y + 0.7f, z, 6.6f, 1.6f, 10.9f, 0.12f, r, 0.03f); Bx(far, S_TEAL, sx, SAND_Y + 1.6f, z, 6f, 0.3f, 10.9f, 0.06f);
                    Guard(far, V(sx, SAND_Y + 1.7f, z), x > 0 ? -90f : 90f, 1.28f, set, 0.94f);
                    HallColumn(far, V(c.x + x * (hx + 17f), 0, z + 5.5f), 1.7f, 17.5f, r);
                    Bx(far, Sh(S_STONE, 0.8f), c.x + x * (hx + 17f), 18.2f, z, 3.6f, 1.6f, 11.2f, 0.1f); Bx(far, S_TEAL, c.x + x * (hx + 17f), 19.4f, z, 4.2f, 0.8f, 11.2f, 0.08f); Bx(far, S_GOLD, c.x + x * (hx + 17f), 17.2f, z, 3.8f, 0.4f, 11.2f, 0.06f);
                }
            }
            // 남쪽: 들어온 문 양옆의 탑문과 수호 거상(뒤돌아봐도 신전 안)
            foreach (float x in new[] { -1f, 1f })
            {
                var p = V(c.x + x * 15.5f, SAND_Y, c.z - hz - 15f); UseAt(p); Pylon(far, p, 21f, 21f, x, 0.98f, 0f); far.ink = 0.055f;
                foreach (float w in new[] { 9.5f, 18.5f }) { var q = V(c.x + x * w, SAND_Y, c.z - hz - 8.6f); Bx(far, Sh(S_STONE, 0.8f), q.x, SAND_Y + 0.7f, q.z, 6f, 1.6f, 5.4f, 0.12f, r, 0.03f); Guard(far, q + UP * 1.5f, 0f, 1.15f, set, 0.92f); }
            }
            // 난간 위의 불 그릇: 문을 나서면 앞에서부터 차례로 타오름
            for (int i = 0; i < (set ? 4 : 3); i++) foreach (float x in new[] { -1f, 1f }) FireBowl(V(c.x + x * (hx + 1.5f), 0f, c.z - hz + 7.5f + i * (set ? 9.6f : 6.4f)), r);
            foreach (float x in new[] { -1f, 1f }) FireBowl(V(c.x + x * (set ? 6.4f : 15f), 0f, z0 + 1.6f), r);
            far.ink = 0.026f; stone.ink = 0.026f; props.ink = 0.026f;
        }

        // ───────── 거상

        /// 신의 머리(목 = 원점, 앞 = +z). jackal = 세트의 긴 귀와 주둥이, 아니면 두건과 높은 관을 쓴 고양이
        void GodHead(MapMesh m, bool jackal, float k)
        {
            var skin = jackal ? Sh(JACKAL, k) : Sh(S_STONE, k); var gold = Sh(S_GOLD, k); var teal = Sh(S_TEAL, k);
            // 두건: 넓게 벌어져 어깨로 흘러내리는 줄무늬
            for (int i = 0; i < 7; i++) { float y = 1.45f - i * 0.42f, w = 1.05f + i * 0.17f; Bx(m, i % 2 == 0 ? teal : gold, 0, y, -0.42f, w * 2f, 0.42f, 0.95f, 0.1f); }
            foreach (float x in new[] { -1f, 1f }) for (int i = 0; i < 4; i++) Bx(m, i % 2 == 0 ? gold : teal, x * 1.28f, -0.45f - i * 0.4f, 0.42f, 0.62f, 0.4f, 0.4f, 0.08f);
            m.col = skin; m.Ball(V(0, 0.62f, 0.05f), V(1.0f, 0.95f, 0.88f), 20); m.col = gold; m.Box(V(0, 1.18f, 0.12f), V(1.95f, 0.26f, 1.65f), 0.09f);
            if (jackal)
            {
                m.col = skin; m.Tube(MapMesh.Curve(5, V(0, 0.5f, 0.55f), V(0, 0.42f, 1.25f), V(0, 0.28f, 1.95f)), q => Mathf.Lerp(0.5f, 0.23f, q), 12); m.col = Sh(S_BROWN, 0.5f); m.Ball(V(0, 0.4f, 2.08f), V(0.17f, 0.13f, 0.13f), 9);
                foreach (float x in new[] { -1f, 1f }) { m.Push(V(x * 0.56f, 1.2f, -0.1f), Quaternion.Euler(-5f, 0, x * -9f)); m.col = skin; m.Lathe(Vector3.zero, 12, new[] { 0.36f, 0f, 0.44f, 0.55f, 0.4f, 1.5f, 0.26f, 2.3f, 0.02f, 2.85f }, 0f, 0, 0.5f); m.col = gold; m.Lathe(V(0, 0.25f, 0.13f), 10, new[] { 0.16f, 0f, 0.25f, 0.4f, 0.22f, 1.2f, 0.02f, 2.0f }, 0f, 0, 0.5f); m.Lathe(UP * 0.12f, 12, new[] { 0.42f, 0f, 0.47f, 0.05f, 0.48f, 0.3f, 0.44f, 0.35f }, 0f, 0, 0.55f); m.Pop(); }
            }
            else
            {
                m.col = Sh(S_IVORY, k); m.Ball(V(0, 0.32f, 0.82f), V(0.42f, 0.3f, 0.26f), 14); m.col = Sh(S_BROWN, 0.6f); m.Ball(V(0, 0.46f, 1.06f), V(0.12f, 0.08f, 0.06f), 8);
                foreach (float x in new[] { -1f, 1f }) { m.Push(V(x * 0.98f, 1.15f, -0.2f), Quaternion.Euler(-4f, 0, x * -16f)); m.col = skin; m.Lathe(Vector3.zero, 12, new[] { 0.4f, 0f, 0.34f, 0.45f, 0.03f, 1.15f }, 0f, 0, 0.55f); m.Pop(); }
                m.col = Sh(S_CLAY, k); m.Lathe(V(0, 1.25f, -0.15f), 20, new[] { 0.72f, 0f, 0.84f, 0.1f, 0.98f, 0.95f, 0.9f, 1.0f }); m.col = Sh(S_IVORY, k); m.Lathe(V(0, 1.45f, -0.2f), 20, new[] { 0.66f, 0f, 0.7f, 0.7f, 0.46f, 1.7f, 0.3f, 2.15f, 0.36f, 2.4f, 0.03f, 2.72f });
                m.glow = 0.25f; m.col = S_GOLD; m.Push(V(0, 1.95f, 0.72f), Quaternion.Euler(90f, 0, 0)); m.Lathe(Vector3.zero, 18, new[] { 0.3f, 0f, 0.36f, 0.05f, 0.3f, 0.14f }); m.Pop(); m.glow = 0f;
            }
            float ik = m.ink; m.ink = 0f; m.col = Sh(S_BROWN, 0.45f); foreach (float x in new[] { -1f, 1f }) { m.Push(V(x * 0.42f, 0.74f, jackal ? 0.78f : 0.84f), Quaternion.Euler(0, x * 24f, x * 10f)); m.Ball(Vector3.zero, V(0.3f, 0.17f, 0.06f), 12); m.glow = 1f; m.col = jackal ? G.C("ff8a3c") : G.C("8ff6e6"); m.Ball(V(0, 0, 0.045f), V(0.2f, 0.1f, 0.04f), 12); m.glow = 0f; m.col = Sh(S_BROWN, 0.45f); m.Pop(); } m.ink = ik;
        }

        /// 목걸이: 어깨를 덮는 색띠 세 겹
        static void Collar(MapMesh m, Vector3 at, float R, float k) { Color[] c = { S_GOLD, S_TEAL, S_CLAY, S_GOLD }; for (int i = 0; i < 4; i++) { m.col = Sh(c[i], k); m.Lathe(at + UP * i * 0.13f, 22, new[] { R * (1f - i * 0.15f), 0f, R * (1f - i * 0.15f) - 0.06f, 0.16f, R * 0.3f, 0.2f }, 0f, 0, 0.74f); } }

        /// 왕좌에 앉아 두 손을 무릎에 얹은 거상(1배 = 관 끝까지 약 11.5m). at = 바닥, 앞 = +z
        void Colossus(MapMesh m, Vector3 at, float yaw, float s, bool jackal, float k)
        {
            m.Push(at, yaw, s); m.ink = 0.06f; var skin = Sh(jackal ? JACKAL : S_STONE, k); var gold = Sh(S_GOLD, k); var teal = Sh(S_TEAL, k); var stoneC = Sh(S_DARK, k * 1.05f);
            Bx(m, Sh(S_IVORY, k), 0, 0.3f, 0.5f, 5.6f, 0.6f, 7.2f, 0.12f); Bx(m, stoneC, 0, 2.05f, -0.9f, 4.7f, 3.0f, 3.6f, 0.14f); Bx(m, gold, 0, 3.6f, -0.9f, 4.9f, 0.3f, 3.8f, 0.08f); Bx(m, stoneC, 0, 5.0f, -2.5f, 4.4f, 6.6f, 0.7f, 0.12f, null, 0f, 0.06f); Bx(m, teal, 0, 8.35f, -2.5f, 4.5f, 0.45f, 1.0f, 0.1f, null, 0f, -0.1f);
            foreach (float x in new[] { -1f, 1f })
            {
                m.Push(V(x * 1.75f, 2.0f, 0.93f)); Glyph(m, Vector3.zero, 1.2f, jackal ? 1 : 0, gold); m.Pop();
                m.col = skin; m.Ball(V(x * 0.9f, 0.88f, 2.75f), V(0.52f, 0.36f, 0.95f), 14); m.Tube(new[] { V(x * 0.9f, 0.8f, 2.15f), V(x * 0.92f, 2.2f, 2.1f), V(x * 0.92f, 3.7f, 2.05f) }, q => Mathf.Lerp(0.5f, 0.64f, q), 14); m.Ball(V(x * 0.92f, 3.95f, 2.0f), V(0.7f, 0.58f, 0.7f), 14); m.Tube(new[] { V(x * 0.92f, 3.95f, 2.0f), V(x * 0.85f, 4.0f, -0.4f) }, q => Mathf.Lerp(0.66f, 0.78f, q), 14);
                m.col = gold; m.Lathe(V(x * 0.9f, 1.15f, 2.15f), 16, new[] { 0.56f, 0f, 0.64f, 0.06f, 0.64f, 0.5f, 0.56f, 0.56f });
                m.col = skin; m.Ball(V(x * 1.72f, 6.75f, -0.6f), V(0.72f, 0.66f, 0.7f), 14); m.Tube(MapMesh.Curve(6, V(x * 1.85f, 6.7f, -0.6f), V(x * 2.02f, 5.2f, -0.3f), V(x * 1.15f, 4.75f, 1.7f)), q => Mathf.Lerp(0.5f, 0.36f, q), 12);
                m.col = gold; if (jackal) { m.Ball(V(x * 1.05f, 4.95f, 1.95f), V(0.82f, 0.66f, 0.86f), 14); m.col = teal; m.Push(V(x * 1.35f, 4.85f, 1.15f), Quaternion.Euler(80f, -x * 30f, 0)); m.Lathe(UP * -0.18f, 16, new[] { 0.5f, 0f, 0.68f, 0.06f, 0.68f, 0.34f, 0.5f, 0.4f }); m.Pop(); } else { m.col = skin; m.Ball(V(x * 0.98f, 4.72f, 2.05f), V(0.44f, 0.24f, 0.56f), 12); }
                m.col = gold; m.Lathe(V(x * 1.9f, 5.95f, -0.56f), 16, new[] { 0.48f, 0f, 0.56f, 0.05f, 0.56f, 0.34f, 0.48f, 0.39f });
            }
            // 허리천 · 몸통 · 목걸이
            Bx(m, Sh(S_IVORY, k), 0, 4.45f, 0.7f, 3.3f, 0.5f, 2.7f, 0.2f); for (int i = 0; i < 5; i++) Bx(m, i % 2 == 0 ? gold : teal, 0, 3.95f - i * 0.5f, 2.42f, 0.86f - i * 0.05f, 0.5f, 0.26f, 0.06f);
            m.col = skin; m.Lathe(V(0, 4.1f, -0.65f), 22, new[] { 1.15f, 0f, 1.02f, 0.7f, 1.3f, 1.7f, 1.72f, 2.5f, 1.35f, 3.05f, 0.6f, 3.35f, 0.55f, 3.9f }, 0f, 0, 0.72f); m.col = gold; m.Lathe(V(0, 4.55f, -0.65f), 22, new[] { 1.12f, 0f, 1.22f, 0.06f, 1.2f, 0.36f, 1.08f, 0.4f }, 0f, 0, 0.76f); Collar(m, V(0, 6.62f, -0.55f), 1.95f, k);
            m.Push(V(0, 7.9f, -0.45f), Quaternion.Euler(4f, 0, 0), 1.12f); GodHead(m, jackal, k); m.Pop(); m.Pop();
        }

        /// 두 팔을 엇갈려 지팡이를 쥐고 선 수호 거상(1배 = 약 9.5m). 광장을 바라봄
        void Guard(MapMesh m, Vector3 at, float yaw, float s, bool jackal, float k)
        {
            m.Push(at, yaw, s); m.ink = 0.055f; var body = Sh(S_IVORY, k * 0.94f); var skin = Sh(jackal ? JACKAL : S_STONE, k); var gold = Sh(S_GOLD, k);
            Bx(m, Sh(S_DARK, k), 0, 0.35f, 0.1f, 3.3f, 0.7f, 3.0f, 0.1f); m.col = body; m.Lathe(UP * 0.7f, 20, new[] { 0.95f, 0f, 0.98f, 0.5f, 0.86f, 1.6f, 1.02f, 3.0f, 1.42f, 4.6f, 1.2f, 5.2f, 0.5f, 5.55f, 0.46f, 6.1f }, 0f, 0, 0.74f);
            m.col = Sh(S_IVORY, k * 0.7f); m.Ball(V(0, 0.95f, 0.75f), V(0.85f, 0.32f, 0.6f), 12); Color[] bd = { S_TEAL, S_GOLD, S_CLAY, S_GOLD }; for (int i = 0; i < 4; i++) { m.col = Sh(bd[i], k); float y = 1.7f + i * 0.72f, R = Mathf.Lerp(0.93f, 1.08f, i / 3f); m.Lathe(UP * y, 20, new[] { R - 0.05f, 0f, R + 0.05f, 0.04f, R + 0.07f, 0.24f, R - 0.02f, 0.28f }, 0f, 0, 0.76f); }
            foreach (float x in new[] { -1f, 1f }) { m.col = skin; m.Tube(MapMesh.Curve(6, V(x * 1.3f, 5.3f, 0.1f), V(x * 1.42f, 4.35f, 0.55f), V(-x * 0.35f, 4.75f + x * 0.12f, 1.12f)), q => Mathf.Lerp(0.36f, 0.27f, q), 10); m.Ball(V(-x * 0.42f, 4.78f + x * 0.12f, 1.15f), V(0.33f, 0.33f, 0.3f), 10); m.col = gold; m.Rod(V(-x * 0.5f, 3.4f, 1.28f), V(-x * 1.05f, 7.1f, 0.95f), 0.1f, 8); m.Ball(V(-x * 1.07f, 7.2f, 0.94f), 0.24f, 10); }
            Collar(m, V(0, 5.35f, 0.02f), 1.6f, k); m.Push(V(0, 6.55f, 0.08f), Quaternion.Euler(6f, 0, 0), 0.92f); GodHead(m, jackal, k); m.Pop(); m.Pop();
        }

        /// 신전 정면의 큰 탑문: 위로 좁아지는 벽 · 큰 벽화 · 나팔 처마 · 깃대
        void Pylon(MapMesh m, Vector3 at, float w, float h, float side, float k, float yaw = 180f)
        {
            m.Push(at, yaw); m.ink = 0.07f; m.glow = 0.16f; m.col = Sh(Mix(S_STONE, S_IVORY, 0.4f), k); m.Box(UP * h * 0.5f, V(w, h, 6f), 0.2f, null, 0f, 0.13f); m.glow = 0f; float tw = w * 0.87f; Bx(m, Sh(S_CLAY, k), 0, h - 1.6f, 0, tw + 0.5f, 0.7f, 5.6f, 0.08f); Bx(m, Sh(S_GOLD, k), 0, h - 0.8f, 0, tw + 0.6f, 0.7f, 5.7f, 0.08f); Bx(m, Sh(S_TEAL, k), 0, h + 0.7f, 0, tw, 2.2f, 5.4f, 0.12f, null, 0f, -0.12f); Bx(m, Sh(S_IVORY, k), 0, h + 2.1f, 0, tw * 1.15f, 0.7f, 6.6f, 0.1f);
            for (int j = 0; j < 2; j++) for (int i = 0; i < 3; i++) { m.Push(V((i - 1) * w * 0.27f, h * (0.42f + j * 0.28f), 3.12f - (0.42f + j * 0.28f) * 0.39f), Quaternion.Euler(-0.9f, 0, 0)); Glyph(m, Vector3.zero, 5.2f, (i + j * 2 + (side > 0 ? 1 : 0)) % 6, Sh(i % 2 == 0 ? G.C("2c8e86") : S_CLAY, k)); m.Pop(); }
            foreach (float x in new[] { -0.36f, 0.36f }) { m.ink = 0.05f; m.col = Sh(S_CLAY, k); m.Rod(V(x * w, 0, 3.7f), V(x * w, h + 6f, 3.4f), 0.22f, 8); m.col = S_GOLD; m.Ball(V(x * w, h + 6.2f, 3.4f), 0.45f, 10); m.col = Sh(x < 0f ? S_TEAL : S_CLAY, 1f); m.sway = 0.25f; m.phase = x * 9f; m.Slab(MapMesh.Pts(x * w + 0.2f, h + 5.6f, x * w + 4.4f, h + 4.7f, x * w + 0.2f, h + 3.4f), 3.3f, 3.45f, 0.02f); m.sway = 0f; m.phase = 0f; }
            m.Pop();
        }

        /// 날개 달린 큰 해(지름 약 6m, 날개 폭 약 19m). 앞 = +z
        void BigSun(MapMesh m, float s)
        {
            float ik = m.ink; m.ink = 0.06f; Color[] c = { S_TEAL, S_GOLD, S_CLAY };
            foreach (float x in new[] { -1f, 1f }) for (int j = 0; j < 3; j++) for (int i = 0; i < 6; i++) { float a = (16f - i * 6.5f - j * 4f) * Mathf.Deg2Rad, l = (9.6f - j * 2.4f - i * 0.75f) * s, w = 0.42f * s; var d = V(Mathf.Cos(a) * x, Mathf.Sin(a), 0); var n = V(-d.y, d.x, 0); var o = d * 2.4f * s + UP * (-i * 0.42f + 0.7f) * s; var e = o + d * (l - 2.4f * s); m.col = c[j]; m.Slab(new Vector2[] { o + n * w, e + n * w, e + d * 0.5f * s, e - n * w, o - n * w }, j * 0.14f, j * 0.14f + 0.12f, 0.03f); }
            m.Push(Vector3.zero, Quaternion.Euler(90f, 0, 0)); m.glow = 0.55f; m.col = S_GOLD; m.Lathe(UP * -0.1f, 40, new[] { 2.7f * s, 0f, 3.0f * s, 0.15f, 3.0f * s, 0.75f, 2.7f * s, 0.95f }); m.glow = 1f; m.ink = 0.03f; m.col = G.C("ffe9a8"); m.Lathe(UP * 0.7f, 40, new[] { 2.2f * s, 0f, 2.25f * s, 0.2f, 2.0f * s, 0.34f, 0.02f, 0.5f }); m.glow = 0f; m.Pop(); m.ink = ik;
        }

        void HallColumn(MapMesh m, Vector3 p, float R, float h, Rng r)
        {
            m.Push(V(p.x, SAND_Y - 0.4f, p.z)); m.ink = 0.055f; float H = h - SAND_Y, body = H * 0.76f; m.col = Sh(S_IVORY, 0.82f); m.Lathe(Vector3.zero, 24, new[] { R * 1.6f, 0f, R * 1.6f, 1.2f, R * 1.4f, 1.45f }); m.col = Sh(S_STONE, 0.8f); m.Lathe(UP * 1.4f, 24, new[] { R * 0.9f, 0f, R * 1.05f, 0.8f, R, body * 0.5f, R * 0.88f, body }, 0.045f, 8);
            Color[] bd = { S_CLAY, S_GOLD, S_TEAL, S_IVORY }; for (int j = 0; j < 2; j++) for (int i = 0; i < 4; i++) { m.col = Sh(bd[i], 0.86f); float y = (j == 0 ? 4.2f : body - 0.2f) + i * 0.42f, Q = R * (j == 0 ? 1.04f : 0.93f); m.Lathe(UP * y, 24, new[] { Q, 0f, Q * 1.05f, 0.05f, Q * 1.05f, 0.36f, Q, 0.42f }); }
            float y0 = body + 1.5f; var f = Flare(R * 0.88f, R * 1.95f, y0, H, 8); m.col = Sh(S_TEAL, 0.86f); m.Lathe(Vector3.zero, 24, f); m.ink = 0.025f; m.col = Sh(S_IVORY, 0.86f); FlareRibs(m, f, 12, 0.14f); m.ink = 0.026f; m.Pop();
        }

        /// 난간 바깥의 큰 불 그릇. 불꽃과 빛은 따로 만들어 두고 IgniteHall에서 켬
        void FireBowl(Vector3 p, Rng r)
        {
            UseAt(p); var m = stone; m.Push(p); m.ink = 0.03f; Bx(m, Sh(S_STONE, 0.9f), 0, (SAND_Y + 0.3f) * 0.5f, 0, 1.7f, 0.3f - SAND_Y, 1.7f, 0.08f, r, 0.015f); Bx(m, S_TEAL, 0, 0.42f, 0, 1.4f, 0.24f, 1.4f, 0.05f); m.col = S_IVORY; m.Lathe(UP * 0.54f, 16, new[] { 0.55f, 0f, 0.42f, 0.2f, 0.28f, 0.42f, 0.32f, 0.66f }); m.col = S_GOLD; m.Lathe(UP * 1.16f, 20, new[] { 0.26f, 0f, 0.72f, 0.26f, 0.86f, 0.55f, 0.78f, 0.6f }); m.ink = 0f; m.col = S_BROWN; m.Lathe(UP * 1.66f, 16, new[] { 0.76f, 0f, 0.76f, 0.04f }); m.ink = 0.026f; m.Pop();
            var g = Toon.Node(transform, "hallFire", Vector3.zero); var fm = new MapMesh(); Flame(fm, p + UP * 1.62f, 3.4f, r); fm.Bake(g.transform, "flame", MapStyle.Mat(0, Color.white, Color.white, Color.white, Color.black, Color.green, 0f, 0f, 1f, 1f, ctl, ctlRect), false);
            Glow(p + UP * 3f, FIRE_L, 15f, 1.8f, true); torches[torches.Count - 1].transform.SetParent(g.transform, true); g.gameObject.SetActive(false); hallFires.Add((g.gameObject, p + UP * 2.2f));
        }

        /// 문을 나서는 순간: 남쪽부터 두 줄로 불이 붙어 거상까지 이어짐
        public void IgniteHall()
        {
            for (int i = 0; i < hallFires.Count; i++) { var (g, at) = hallFires[i]; int k = i; Tw.Run(this, 0.01f, null, () => { if (!g) return; g.SetActive(true); Fx.Burst(at, G.C("ffb040"), 14, 5f, 0.12f, 0.5f); if (k % 2 == 0) Sfx.Play("smash", 0.8f + 0.08f * k, -9f); }, 0.15f + i / 2 * 0.24f); }
        }

        // ───────── 바닥: 가운데의 큰 해 문양과 남북으로 뻗은 참배길

        void HallFloor()
        {
            var m = props; var c = HallC(); float hz = D.rooms[0].rect.height * Dungeon.C * 0.5f; m.Push(c); m.ink = 0f; Color sand = G.C("9a8268"), dark = G.C("624c3b"), gold = G.C("ad8f66"), teal = G.C("6c8078");   // 신호(노랑 · 빨강 · 파랑)가 묻히지 않게 바닥은 차분하게
            foreach (float s in new[] { -1f, 1f })
            {
                float a = 9.2f * s, b = (hz - 0.4f) * s, lo = Mathf.Min(a, b), hi = Mathf.Max(a, b); m.col = dark; m.Flat(MapMesh.Pts(-2.6f, lo, 2.6f, lo, 2.6f, hi, -2.6f, hi), 0.006f); m.col = sand; m.Flat(MapMesh.Pts(-2.3f, lo, 2.3f, lo, 2.3f, hi, -2.3f, hi), 0.009f);
                for (float z = lo + 0.8f; z < hi - 1f; z += 1.7f) { m.col = teal; m.Flat(MapMesh.Pts(-1.9f, z, 0f, z + 0.9f, 1.9f, z, 1.9f, z + 0.45f, 0f, z + 1.35f, -1.9f, z + 0.45f), 0.012f); }
            }
            m.col = dark; m.Flat(MapMesh.Ngon(64, 9.3f, 9.3f), 0.013f); m.col = sand; m.Flat(MapMesh.Ngon(64, 9.05f, 9.05f), 0.016f);
            for (int i = 0; i < 24; i++) { float a = i * 15f * Mathf.Deg2Rad, w = 0.115f; Vector2 P(float rr, float t) => new Vector2(Mathf.Sin(t) * rr, Mathf.Cos(t) * rr); m.col = i % 2 == 0 ? teal : gold; m.Flat(new[] { P(7.75f, a - w), P(8.45f, a - w * 0.72f), P(8.85f, a), P(8.45f, a + w * 0.72f), P(7.75f, a + w) }, 0.019f); }
            m.col = dark; m.Annulus(UP * 0.02f, 7.4f, 7.62f, 64); m.col = gold; for (int i = 0; i < 16; i++) { float a = i * 22.5f * Mathf.Deg2Rad, L = i % 2 == 0 ? 7.1f : 5.4f; Vector2 P(float rr, float t) => new Vector2(Mathf.Sin(t) * rr, Mathf.Cos(t) * rr); m.col = i % 2 == 0 ? gold : teal; m.Flat(new[] { P(3.3f, a - 0.15f), P(L, a), P(3.3f, a + 0.15f) }, 0.02f); }
            m.col = dark; m.Flat(MapMesh.Ngon(48, 3.1f, 3.1f), 0.023f); m.col = gold; m.Flat(MapMesh.Ngon(48, 2.85f, 2.85f), 0.026f); m.col = dark; m.Annulus(UP * 0.029f, 2.2f, 2.34f, 48);
            m.Push(UP * 0.03f, Quaternion.Euler(-90f, 0, 0)); m.back = 0f; m.Pop(); m.ink = 0.026f; m.Pop();
        }
    }
}
