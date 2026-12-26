using UnityEngine;

namespace Ptc
{
    /// 2스테이지 층의 가운데 상징물: 원형 홀 = 해를 인 큰 오벨리스크 · 앙크 고리 = 거대한 황금 앙크 · 피라미드 = 묘실 위에 떠 있는 황금 갓돌과 네 오벨리스크.
    /// 모두 바닥이 뚫린 자리의 모래에서 솟으므로 길을 막지 않음
    public partial class Level
    {
        void Landmark(int room, Rng r)
        {
            string sh = D.rooms[room].shape; if (!Sand || sh != "sunhall" && sh != "loop" && sh != "gallery") return; var rc = D.rooms[room].rect; var m = props; var c = (D.Center(new Vector2Int(rc.x, rc.y)) + D.Center(new Vector2Int(rc.xMax - 1, rc.yMax - 1))) * 0.5f; var g = c + UP * SAND_Y;
            if (sh == "sunhall")
            {
                m.Push(g, 180f); Obelisk(m, Vector3.zero, 3.7f, r, 0.05f); m.Pop(); m.Push(g + UP * 12.4f); m.ink = 0.05f; m.col = G.C("ff9a4a"); m.glow = 0.3f; m.Ball(Vector3.zero, V(1.15f, 1.15f, 0.4f), 26); m.glow = 0.08f;
                for (int i = 0; i < 20; i++) { m.Push(Vector3.zero, Quaternion.Euler(0, 0, i * 18f)); Bx(m, S_GOLD, 0, 1.42f, 0, 0.5f, 0.24f, 0.4f, 0.04f); if (i % 2 == 0) Bx(m, i % 4 == 0 ? S_TEAL : S_GOLD, 0, 1.95f, 0, 0.2f, 0.85f, 0.16f, 0.05f); m.Pop(); } m.glow = 0f; m.Pop();
            }
            else if (sh == "loop")
            {
                for (int i = 0; i < 3; i++) Bx(m, i % 2 == 0 ? S_STONE : S_IVORY, c.x, SAND_Y + 0.6f + i * 1.0f, c.z, 7f - i * 1.7f, 1.1f, 6f - i * 1.5f, 0.12f);
                m.Push(c + UP * (SAND_Y + 3f)); m.ink = 0.05f; m.glow = 0.1f; Bx(m, S_GOLD, 0, 1.8f, 0, 1.0f, 3.8f, 0.8f, 0.14f); Bx(m, S_GOLD, 0, 4.0f, 0, 5f, 1.0f, 0.84f, 0.14f); foreach (float s in new[] { -1f, 1f }) Bx(m, S_TEAL, s * 2.05f, 4.0f, 0, 0.36f, 1.12f, 0.95f, 0.06f);
                for (int i = 0; i < 22; i++) { float a = (i + 0.5f) / 22f * Mathf.PI * 2f; var p = V(Mathf.Sin(a) * 1.55f, 6.55f - Mathf.Cos(a) * 2.05f, 0); var t = V(Mathf.Cos(a) * 1.55f, Mathf.Sin(a) * 2.05f, 0); m.Push(p, Quaternion.Euler(0, 0, Mathf.Atan2(t.y, t.x) * Mathf.Rad2Deg)); Bx(m, i % 11 == 5 ? S_TEAL : S_GOLD, 0, 0, 0, 0.66f, 0.85f, 0.8f, 0.08f); m.Pop(); }
                m.glow = 0.4f; m.col = G.C("ff9a4a"); m.Ball(V(0, 4.0f, -0.42f), V(0.42f, 0.42f, 0.2f), 18); m.glow = 0f; m.Pop();
            }
            else
            {
                foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) { m.Push(g + V(x * 10.6f, 0, z * 10.6f), 180f); Obelisk(m, Vector3.zero, 3f, r, 0.05f); m.Pop(); }
                m.Push(c + UP * 6.2f, 45f); m.ink = 0.06f; m.glow = 0.16f; m.col = S_GOLD; m.Lathe(Vector3.zero, 4, new[] { 0.02f, -2.4f, 4.6f, -0.35f, 4.6f, 0.35f, 0.02f, 5.2f }); m.glow = 0f; m.col = S_TEAL; m.Lathe(Vector3.zero, 4, new[] { 4.72f, -0.22f, 4.78f, -0.18f, 4.78f, 0.18f, 4.72f, 0.22f }); m.Pop();
                Glow(c + UP * 3.4f, G.C("ffc65a"), 7f, 1.2f);
            }
            m.ink = 0.026f;
        }
    }
}
