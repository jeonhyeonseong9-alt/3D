using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 룬 문양(잉크 테두리 + 납작한 색면, 계열 문양과 같은 방식)
    public static partial class UiArt
    {
        static List<Vector2> Rot(List<Vector2> p, float deg, float x = 80f, float y = 80f)
        {
            float c = Mathf.Cos(deg * Mathf.Deg2Rad), s = Mathf.Sin(deg * Mathf.Deg2Rad); var l = new List<Vector2>();
            foreach (var q in p) { float a = q.x - x, b = q.y - y; l.Add(new Vector2(x + a * c - b * s, y + a * s + b * c)); }
            return l;
        }

        public static Sprite RuneIcon(string id)
        {
            var c = Rune.LIST[id].color; var pale = Color.Lerp(c, Color.white, 0.7f);
            return Bake("rune_" + id, 160, 160, 1.5f, 0f, () =>
            {
                const float w = 7f; Color hilt = G.C("8a6bd8"), white = Color.white;
                List<Vector2> Blade(float len) => Pts(70, 104, 80, 104 - len, 90, 104, 90, 112, 70, 112);
                switch (id)
                {
                    case Rune.SWING: return new[] { F(Curve(80, 80, 62, -0.95f, 0.75f, -0.9f, -0.5f, 0.1f, -1.1f, 1.05f, -0.75f, 0.35f, -0.55f, -0.35f, -0.1f, -0.95f, 0.75f), c, w), F(Rot(Pts(76, 60, 84, 60, 84, 134, 76, 134), -42f), pale, w * 0.8f) };
                    case Rune.PARRY: return new[] { F(Rot(Blade(88), -45f), white, w), F(Rot(Blade(88), 45f), c, w), F(Rot(Cham(56, 108, 48, 10, 3), -45f), hilt, 5f), F(Rot(Cham(56, 108, 48, 10, 3), 45f), hilt, 5f), F(Dia(80, 54, 13), pale, 5f) };
                    case Rune.FOCUS: return new[] { F(Band(80, 80, 56, 6, 20, 160), c, w), F(Band(80, 80, 56, 6, 200, 340), c, w), F(Dia(80, 80, 34), c, w), F(Dia(80, 80, 15), white) };
                    case Rune.MULTI: return new[] { F(Dia(40, 96, 27), pale, w), F(Dia(120, 96, 27), pale, w), F(Dia(80, 64, 36), c, w) };
                    case Rune.BIG:
                        {
                            var l = new List<Lay>(); var tri = Pts(80, 14, 100, 40, 60, 40);
                            for (int i = 0; i < 4; i++) l.Add(F(Rot(tri, 45f + 90f * i), pale, w));
                            l.Add(F(Disc(80, 80, 33), c, w)); l.Add(F(Disc(80, 80, 13), white)); return l.ToArray();
                        }
                    case Rune.BACK: return new[] { F(Band(80, 84, 44, 9, -200, 60), c, w), F(Pts(74, 100, 104, 144, 54, 144), pale, w) };
                    case Rune.FIRE: return new[] { F(Curve(80, 84, 60, 0.1f, -1.15f, 0.25f, -0.55f, 0.95f, -0.3f, 0.85f, 0.4f, 0.75f, 1.05f, -0.75f, 1.05f, -0.85f, 0.4f, -0.9f, -0.05f, -0.45f, -0.15f, -0.4f, -0.6f, -0.1f, -0.45f, -0.05f, -0.85f, 0.1f, -1.15f), c, w), F(Curve(80, 102, 32, 0f, -1f, 0.2f, -0.4f, 0.75f, -0.1f, 0.65f, 0.45f, 0.5f, 0.95f, -0.5f, 0.95f, -0.65f, 0.45f, -0.75f, -0.1f, -0.2f, -0.4f, 0f, -1f), G.C("ffe28a")) };
                    case Rune.SWORD: return new[] { F(Rot(Pts(24, 98, 60, 92, 60, 104), 45f), pale, 5f), F(Rot(Pts(100, 92, 136, 98, 100, 104), 45f), pale, 5f), F(Rot(Pts(66, 104, 80, 12, 94, 104), 45f), white, w), F(Rot(Pts(80, 30, 88, 104, 80, 104), 45f), c), F(Rot(Cham(54, 102, 52, 13, 4), 45f), G.C("ffd45c"), w), F(Rot(Cham(73, 116, 14, 26, 3), 45f), hilt, w) };
                    case Rune.BOLT: return new[] { F(Pts(92, 10, 38, 88, 72, 88, 58, 150, 124, 62, 88, 62, 112, 10), c, w), F(Pts(90, 22, 56, 76, 72, 76, 98, 22), pale) };
                    case Rune.ON_HIT: return new[] { F(Band(80, 80, 48, 7, 0, 360), c, w), F(Pts(74, 10, 86, 10, 86, 48, 74, 48), pale, 5f), F(Pts(74, 112, 86, 112, 86, 150, 74, 150), pale, 5f), F(Pts(10, 74, 48, 74, 48, 86, 10, 86), pale, 5f), F(Pts(112, 74, 150, 74, 150, 86, 112, 86), pale, 5f), F(Disc(80, 80, 13), white, 5f) };
                    default: return new[] { F(Curve(80, 80, 62, 0f, -1f, 0.35f, -0.75f, 0.6f, -0.7f, 0.85f, -0.7f, 0.9f, 0.2f, 0.5f, 0.8f, 0f, 1.1f, -0.5f, 0.8f, -0.9f, 0.2f, -0.85f, -0.7f, -0.6f, -0.7f, -0.35f, -0.75f, 0f, -1f), c, w), F(Band(80, 78, 24, 6, -190, 50), white, 5f), F(Pts(77, 88, 96, 114, 64, 114), white, 5f) };
                }
            });
        }
    }
}
