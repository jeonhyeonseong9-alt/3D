using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ptc
{
    /// 화면 UI의 그림과 글자(사용자 2026-12-27: 전체는 「궁전 현판」, 왼쪽 위 · 오른쪽 위만 「스테인드글라스」).
    /// 도형은 점 목록으로 적고 여기서 한 번만 그림으로 구움(잉크 테두리 + 납작한 색면). 1스테이지는 보라, 2스테이지는 청록 · 금색.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class UiArt
    {
        public class Theme { public string id; public Color a, b, line, acc, tx, dim, paneL, paneR; }
        static Theme palace, sand;
        public static Theme T
        {
            get
            {
                palace ??= new Theme { id = "v", a = G.C("2c1f57"), b = G.C("4a3a8c"), line = G.C("b7a2f2"), acc = G.C("ff6a4d"), tx = G.C("f4eeff"), dim = G.C("cdc0f0"), paneL = G.C("6b3fb8"), paneR = G.C("2f5fc0") };
                sand ??= new Theme { id = "e", a = G.C("1d3f52"), b = G.C("2f6b7e"), line = G.C("f0c35a"), acc = G.C("e0693a"), tx = G.C("fff4d8"), dim = G.C("ecd9ac"), paneL = G.C("c97a2b"), paneR = G.C("1f7f7c") };
                return Level.Sand ? sand : palace;
            }
        }
        public static Color INK => new Color(0.086f, 0.067f, 0.122f, 1f);
        public static Color GOLD => new Color(1f, 0.89f, 0.66f, 1f);

        // ───────── 도형

        /// 점으로 이은 도형 한 겹. clip = 첫 겹 안쪽만 칠함
        public class Lay { public List<Vector2> p; public Color fill = Color.clear, ink = Color.clear; public float w; public bool clip; }
        public static Lay F(List<Vector2> p, Color fill, float w = 0f, bool clip = false) => new Lay { p = p, fill = fill, ink = INK, w = w, clip = clip };
        public static Lay S(List<Vector2> p, Color line, float w, bool clip = false) => new Lay { p = p, ink = line, w = w, clip = clip };
        public static List<Vector2> Pts(params float[] v) { var l = new List<Vector2>(); for (int i = 0; i + 1 < v.Length; i += 2) l.Add(new Vector2(v[i], v[i + 1])); return l; }
        /// 모서리를 깎은 네모
        public static List<Vector2> Cham(float x, float y, float w, float h, float c) => Pts(x + c, y, x + w - c, y, x + w, y + c, x + w, y + h - c, x + w - c, y + h, x + c, y + h, x, y + h - c, x, y + c);
        /// 양 끝이 뾰족한 막대
        public static List<Vector2> Hex(float x, float y, float w, float h, float c) => Pts(x, y + h * 0.5f, x + c, y, x + w - c, y, x + w, y + h * 0.5f, x + w - c, y + h, x + c, y + h);
        public static List<Vector2> Dia(float x, float y, float r) => Pts(x, y - r, x + r, y, x, y + r, x - r, y);
        public static List<Vector2> Disc(float x, float y, float r, int n = 40) { var l = new List<Vector2>(); for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2f / n; l.Add(new Vector2(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r)); } return l; }
        static List<Vector2> Band(float x, float y, float r, float th, float a0, float a1)
        {
            var l = new List<Vector2>();
            for (int i = 0; i <= 14; i++) { float a = Mathf.Lerp(a0, a1, i / 14f) * Mathf.Deg2Rad; l.Add(new Vector2(x + Mathf.Cos(a) * (r + th), y + Mathf.Sin(a) * (r + th))); }
            for (int i = 14; i >= 0; i--) { float a = Mathf.Lerp(a0, a1, i / 14f) * Mathf.Deg2Rad; l.Add(new Vector2(x + Mathf.Cos(a) * (r - th), y + Mathf.Sin(a) * (r - th))); }
            return l;
        }
        /// 이어지는 3차 곡선: 시작점 뒤로 (조절점 2 + 끝점)씩
        static List<Vector2> Curve(float x, float y, float s, params float[] v)
        {
            var l = new List<Vector2>(); var a = new Vector2(v[0], v[1]); l.Add(a);
            for (int i = 2; i + 5 < v.Length; i += 6)
            {
                Vector2 b = new Vector2(v[i], v[i + 1]), c = new Vector2(v[i + 2], v[i + 3]), d = new Vector2(v[i + 4], v[i + 5]);
                for (int k = 1; k <= 12; k++) { float t = k / 12f, u = 1f - t; l.Add(a * (u * u * u) + b * (3f * u * u * t) + c * (3f * u * t * t) + d * (t * t * t)); }
                a = d;
            }
            for (int i = 0; i < l.Count; i++) l[i] = new Vector2(x, y) + l[i] * s;
            return l;
        }

        static readonly Dictionary<string, Sprite> baked = new Dictionary<string, Sprite>();

        /// 도형 겹들을 w×h(화면 단위, y는 아래로) 그림으로 구움. scale = 한 단위의 픽셀 수, cut = 늘일 때 지킬 가장자리
        static Sprite Bake(string key, int w, int h, float scale, float cut, Func<Lay[]> make)
        {
            if (baked.TryGetValue(key, out var sp) && sp) return sp;
            var lays = make();
            int W = Mathf.RoundToInt(w * scale), H = Mathf.RoundToInt(h * scale);
            var px = new Color[W * H];
            var ink0 = INK; ink0.a = 0f;
            for (int i = 0; i < px.Length; i++) px[i] = ink0;
            var first = lays[0].p.ToArray();
            foreach (var l in lays)
            {
                var pts = l.p.ToArray();
                float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f;
                foreach (var q in l.p) { x0 = Mathf.Min(x0, q.x); y0 = Mathf.Min(y0, q.y); x1 = Mathf.Max(x1, q.x); y1 = Mathf.Max(y1, q.y); }
                float m = l.w * 0.5f + 1f;
                int ax = Mathf.Max(0, (int)((x0 - m) * scale)), bx = Mathf.Min(W - 1, (int)((x1 + m) * scale) + 1);
                int ay = Mathf.Max(0, (int)((y0 - m) * scale)), by = Mathf.Min(H - 1, (int)((y1 + m) * scale) + 1);
                System.Threading.Tasks.Parallel.For(ay, by + 1, y =>   // 줄마다 따로 칠해도 되므로 여러 코어로 나눔(한 코어면 켤 때 2초 멈춤)
                {
                    for (int x = ax; x <= bx; x++)
                    {
                        float ux = (x + 0.5f) / scale, uy = (y + 0.5f) / scale;
                        float d = Sd(pts, ux, uy);
                        float cf = l.fill.a * Mathf.Clamp01(d * scale + 0.5f), cs = l.w > 0f ? l.ink.a * Mathf.Clamp01((l.w * 0.5f - Mathf.Abs(d)) * scale + 0.5f) : 0f;
                        if (cf <= 0f && cs <= 0f) continue;
                        if (l.clip) { float k = Mathf.Clamp01(Sd(first, ux, uy) * scale + 0.5f); cf *= k; cs *= k; }
                        int at = (H - 1 - y) * W + x;
                        px[at] = Over(Over(px[at], l.fill, cf), l.ink, cs);
                    }
                });
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, name = key };
            tex.SetPixels(px); tex.Apply(true, true);
            sp = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f * scale, 0, SpriteMeshType.FullRect, Vector4.one * cut * scale);
            sp.name = key;
            return baked[key] = sp;
        }

        static Color Over(Color a, Color b, float k)
        {
            if (k <= 0f) return a;
            float o = k + a.a * (1f - k);
            var c = (b * k + a * (a.a * (1f - k))) / o; c.a = o;
            return c;
        }

        /// 도형 가장자리까지 거리(안쪽이 +)
        static float Sd(Vector2[] p, float x, float y)
        {
            float best = 1e9f; bool ins = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            {
                float ax = p[j].x, ay = p[j].y, ex = p[i].x - ax, ey = p[i].y - ay, qx = x - ax, qy = y - ay, len = ex * ex + ey * ey;
                float t = len > 0f ? Mathf.Clamp01((qx * ex + qy * ey) / len) : 0f, dx = qx - ex * t, dy = qy - ey * t;
                best = Mathf.Min(best, dx * dx + dy * dy);
                if ((p[i].y > y) != (ay > y) && x < (ax - p[i].x) * (y - p[i].y) / (ay - p[i].y) + p[i].x) ins = !ins;
            }
            return ins ? Mathf.Sqrt(best) : -Mathf.Sqrt(best);
        }

        // ───────── 그림들(현판)

        /// 현판: 잉크 테두리 + 안쪽 가는 줄(늘여 씀)
        public static Sprite Plate(Theme t) => Bake("plate_" + t.id, 100, 106, 2f, 34f, () => new[] { F(Cham(4, 10, 92, 92, 16), INK, 5f), F(Cham(4, 4, 92, 92, 16), t.a, 5f), S(Cham(13, 13, 74, 74, 12), t.line, 2.5f) });
        /// 고르기 카드 판(테두리가 더 굵고 모서리가 큼)
        public static Sprite Card(Theme t) => Bake("card_" + t.id, 120, 130, 2f, 46f, () => new[] { F(Cham(5, 15, 110, 110, 26), INK, 7f), F(Cham(5, 5, 110, 110, 26), t.a, 7f) });
        public static Sprite CardLine(float w) => Bake("cardline" + w, 120, 120, 2f, 46f, () => new[] { S(Cham(17, 17, 86, 86, 20), Color.white, w) });
        /// 카드 머리(색을 입혀 씀): 아래가 뾰족
        public static Sprite Head(int w) => Bake("head" + w, w, 258, 1.5f, 0f, () => new[] { F(Pts(31, 5, w - 31, 5, w - 5, 31, w - 5, 212, w * 0.5f, 250, 5, 212, 5, 31), Color.white, 7f) });
        /// 색을 입혀 쓰는 단추 · 막대 판
        public static Sprite Btn => Bake("btn", 60, 66, 2f, 22f, () => new[] { F(Cham(3, 8, 54, 54, 12), INK, 5f), F(Cham(3, 3, 54, 54, 12), Color.white, 5f) });
        public static Sprite Bar => Bake("bar", 60, 26, 2f, 12f, () => new[] { F(Cham(2.5f, 2.5f, 55, 21, 7), G.C("1d1530"), 5f) });
        public static Sprite Diamond => Bake("dia", 44, 44, 2f, 0f, () => new[] { F(Dia(22, 22, 17), Color.white, 5f) });
        public static Sprite Arrow => Bake("arrow", 24, 24, 3f, 0f, () => new[] { F(Pts(7, 4, 19, 12, 7, 20), Color.white) });   // 오른쪽 세모
        public static Sprite Dot => Bake("dot", 20, 20, 3f, 0f, () => new[] { F(Disc(10, 10, 8, 24), Color.white, 3.5f) });
        /// 가운데 마름모가 들어갈 가로줄(잉크 + 색)
        public static Sprite Rule => Bake("rule", 40, 10, 2f, 6f, () => new[] { F(Hex(1, 0.5f, 38, 9, 3), INK), F(Hex(4, 3, 32, 4, 2), Color.white) });

        // ───────── 그림들(스테인드글라스): 왼쪽 위 · 오른쪽 위

        static List<Vector2> HeartPath(float x, float y, float s) => Curve(x, y, s, 0f, 0.95f, -1.5f, -0.05f, -0.95f, -1.05f, 0f, -0.35f, 0.95f, -1.05f, 1.5f, -0.05f, 0f, 0.95f);
        public static Sprite Heart => Bake("heart", 72, 64, 2f, 0f, () =>
        {
            const float x = 36f, y = 31f, s = 27f; var h = HeartPath(x, y, s);
            Vector2 c = new Vector2(x, y + 2f);
            List<Vector2> Fan(float ax, float ay, float bx, float by) => Pts(c.x, c.y, x + ax * s, y + ay * s, x + bx * s, y + by * s);
            return new[] { F(h, G.C("e2375a")), F(Fan(-2f, -0.35f, -0.9f, -2f), G.C("ffa3b5"), 0f, true), F(Fan(-0.9f, -2f, 0f, -1.4f), G.C("ff7892"), 0f, true), F(Fan(0f, -1.4f, 0.9f, -2f), G.C("ff5c7b"), 0f, true),
                F(Fan(0.9f, -2f, 2f, -0.35f), G.C("ee4566"), 0f, true), F(Fan(2f, -0.35f, 0f, 2f), G.C("b3203f"), 0f, true),
                S(Fan(-2f, -0.35f, -0.9f, -2f), INK, 2f, true), S(Fan(0f, -1.4f, 0.9f, -2f), INK, 2f, true), S(Fan(2f, -0.35f, 0f, 2f), INK, 2f, true), S(h, INK, 6f) };
        });
        public static Sprite HeartEmpty => Bake("heart0", 72, 64, 2f, 0f, () => new[] { F(HeartPath(36, 31, 27), G.C("2a2148"), 6f) });
        /// 색유리 막대(색을 입혀 씀). 위쪽은 밝은 면
        public static Sprite Glass(int w, int h) => Bake($"glass{w}x{h}", w, h, 2f, 0f, () =>
        {
            var p = Hex(3, 3, w - 6, h - 6, (h - 6) * 0.6f);
            return new[] { F(p, new Color(0.8f, 0.8f, 0.8f)), F(Pts(0, 0, w, 0, w, h * 0.45f, 0, h * 0.45f), Color.white, 0f, true), S(p, INK, 5f) };
        });
        public static Sprite GlassEmpty(int w, int h) => Bake($"glass0{w}x{h}", w, h, 2f, 0f, () => new[] { F(Hex(3, 3, w - 6, h - 6, (h - 6) * 0.6f), G.C("2a2148"), 5f) });
        /// 스택 한 칸: 네 면으로 깎은 색유리(색을 입혀 씀)
        public static Sprite Gem => Bake("gem", 36, 40, 2f, 0f, () =>
        {
            var p = Pts(18, 3, 32, 20, 18, 37, 4, 20);
            return new[] { F(p, new Color(0.82f, 0.82f, 0.82f)), F(Pts(18, 20, 4, 20, 18, 3), Color.white, 0f, true), F(Pts(18, 20, 32, 20, 18, 37), new Color(0.6f, 0.6f, 0.6f), 0f, true), S(Pts(4, 20, 32, 20, 32, 20.1f), INK, 1.2f, true), S(p, INK, 5f) };
        });
        public static Sprite GemEmpty => Bake("gem0", 36, 40, 2f, 0f, () => new[] { F(Pts(18, 3, 32, 20, 18, 37, 4, 20), G.C("2a2148"), 5f) });
        /// 오른쪽 위 유리판: 왼쪽 = 층, 오른쪽 = 남은 적. 아래가 살짝 둥긂
        public static Sprite Panes(Theme t) => Bake("panes_" + t.id, 300, 84, 2f, 0f, () =>
        {
            var o = Pts(4, 4, 296, 4, 296, 66); for (int i = 1; i <= 10; i++) { float k = i / 10f; o.Add(new Vector2(296 - 292 * k, 66 + 12 * Mathf.Sin(k * Mathf.PI))); }
            return new[] { F(o, t.paneR), F(Pts(0, 0, 112, 0, 104, 90, 0, 90), t.paneL, 5f, true), F(Pts(0, 0, 40, 0, 0, 40), Color.Lerp(t.paneL, Color.white, 0.35f), 4f, true), F(Pts(300, 44, 300, 90, 252, 90), Color.Lerp(t.paneR, INK, 0.35f), 4f, true), S(o, INK, 7f) };
        });
        public static Sprite Slot => Bake("slot", 54, 54, 2f, 0f, () => new[] { F(Cham(3, 3, 48, 48, 14), G.C("2a2148"), 5f), S(Cham(9, 9, 36, 36, 10), G.C("8d7ad0"), 2f) });

        // ───────── 계열 문양

        public static Sprite Emblem(string id)
        {
            var li = Lineage.Of(id);
            var c = li != null ? li.color : id == Lineage.BASIC ? G.C("cfc6ff") : G.C("ff7a9a");
            var pale = Color.Lerp(c, Color.white, 0.75f);
            return Bake("emb_" + id, 160, 160, 2f, 0f, () =>
            {
                const float x = 80f, y = 80f, s = 62f, w = 7f;
                if (id == Lineage.ECHO)   // 울림: 가운데 구슬에서 양옆으로 퍼지는 물결
                    return new[] { F(Band(x, y, 62, 7, -48, 48), c, w), F(Band(x, y, 62, 7, 132, 228), c, w), F(Band(x, y, 39, 7, -48, 48), c, w), F(Band(x, y, 39, 7, 132, 228), c, w), F(Disc(x, y, 18), pale, w) };
                if (id == Lineage.BLOOD)
                    return new[] { F(Curve(x, y, s, 0f, -1.05f, 0.2f, -0.5f, 0.75f, -0.1f, 0.68f, 0.38f, 0.62f, 1.1f, -0.62f, 1.1f, -0.68f, 0.38f, -0.75f, -0.1f, -0.2f, -0.5f, 0f, -1.05f), c, w), F(Band(x, y + s * 0.3f, s * 0.42f, 4f, 95, 170), pale) };
                if (id == Lineage.CLOCK)
                {
                    var g = new List<Vector2>();
                    for (int k = 0; k < 32; k++) { float a = k * Mathf.PI / 16f - 0.1f, r = k % 4 < 2 ? s : s * 0.76f; g.Add(new Vector2(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r)); }
                    return new[] { F(g, c, w), F(Disc(x, y, s * 0.48f), Color.white, w * 0.8f), F(Pts(x - 3, y - 21, x + 3, y - 21, x + 3, y - 2, x + 15, y + 6, x + 12, y + 11, x - 3, y + 3), INK) };
                }
                if (id == Lineage.FLOW)
                    return new[] { F(Curve(x, y + 4f, s, -1.05f, 0.68f, -0.9f, -0.65f, 0f, -1.15f, 0.72f, -0.55f, 0.2f, -0.6f, -0.05f, -0.15f, 0.35f, 0.12f, 0.6f, 0.28f, 0.8f, 0.2f, 1.05f, 0.05f, 1.05f, 0.3f, 1.05f, 0.5f, 1.05f, 0.68f), c, w),
                        F(Curve(x, y + 4f, s, -0.72f, 0.4f, -0.62f, -0.2f, -0.35f, -0.52f, 0f, -0.66f, -0.22f, -0.42f, -0.45f, -0.1f, -0.52f, 0.4f, -0.58f, 0.46f, -0.66f, 0.46f, -0.72f, 0.4f), pale) };
                if (id == Lineage.BASIC)   // 기본 검: 비스듬히 세운 칼 한 자루
                {
                    List<Vector2> Q(params float[] p)
                    {
                        var g = new List<Vector2>();
                        for (int k = 0; k < p.Length; k += 2) g.Add(new Vector2(x + (p[k] - p[k + 1]) * 0.7071f, y + (p[k] + p[k + 1]) * 0.7071f));
                        return g;
                    }
                    return new[] { F(Q(-7, 34, 7, 34, 7, 62, -7, 62), G.C("8a6bd8"), w), F(Q(-12, 30, 0, -70, 12, 30), Color.white, w), F(Q(0, -52, 7, 28, 0, 28), c), F(Q(-27, 24, 27, 24, 27, 36, -27, 36), G.C("ffd45c"), w) };
                }
                return new[] { F(HeartPath(x, y, s), c, w), F(Band(x - s * 0.42f, y - s * 0.22f, s * 0.24f, 4f, 170, 265), pale) };   // 회복
            });
        }

        // ───────── 글자(TextMeshPro: 테두리가 글자 모양 그대로 또렷함)

        public const int BODY = 0, BOLD = 1, DISP = 2;
        static readonly TMP_FontAsset[] fonts = new TMP_FontAsset[3];
        static readonly Dictionary<int, Material> mats = new Dictionary<int, Material>();
        static TMP_FontAsset FontOf(int k)
        {
            if (fonts[k] && fonts[k].atlasTexture) return fonts[k];
            var src = k == BODY ? UiKit.F_BODY : k == BOLD ? UiKit.F_BOLD : UiKit.F_DISP;
            var f = TMP_FontAsset.CreateFontAsset(src, k == DISP ? 72 : 48, k == DISP ? 14 : 12, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048);
            f.name = "Ui SDF " + k;
            return fonts[k] = f;
        }

        /// ink = 글자 바깥으로 나오는 잉크 테두리 굵기(화면 단위, 0 = 없음)
        public static TextMeshProUGUI Text(Transform parent, string s, int font, float size, Color c, TextAlignmentOptions a, float ink = 0f)
        {
            var g = new GameObject("text", typeof(RectTransform));
            g.transform.SetParent(parent, false);
            var t = g.AddComponent<TextMeshProUGUI>();
            var f = FontOf(font);
            t.font = f; t.fontSize = size; t.color = c; t.alignment = a;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            if (ink > 0f)
            {
                // 테두리는 바깥으로만: 글자를 부풀린 만큼(dilate) 같은 굵기의 테두리로 되덮음
                int v = Mathf.RoundToInt(Mathf.Min(ink / size * (font == DISP ? 72f / 14f : 48f / 12f), 0.5f) * 50f), key = font * 100 + v;
                if (!mats.TryGetValue(key, out var m) || !m)
                {
                    m = new Material(f.material);
                    m.EnableKeyword("OUTLINE_ON");
                    m.SetFloat(ShaderUtilities.ID_FaceDilate, v / 50f); m.SetFloat(ShaderUtilities.ID_OutlineWidth, v / 50f);
                    m.SetColor(ShaderUtilities.ID_OutlineColor, INK);
                    ShaderUtilities.UpdateShaderRatios(m);
                    mats[key] = m;
                }
                t.fontSharedMaterial = m;
            }
            t.text = s;
            if (ink > 0f) InkText.Add(t);
            return t;
        }

        // ───────── 놓기 도우미

        public static Image Img(Transform parent, Sprite s, Color c, bool sliced = false)
        {
            var g = new GameObject("img", typeof(RectTransform), typeof(Image));
            g.transform.SetParent(parent, false);
            var i = g.GetComponent<Image>();
            i.sprite = s; i.color = c; i.raycastTarget = false;
            if (sliced) i.type = Image.Type.Sliced;
            return i;
        }

        /// 부모의 ax, ay(0~1) 자리에서 가운데가 (x, y)만큼 떨어진 곳(y는 위가 +)
        public static C At<C>(C c, float ax, float ay, float x, float y, float w, float h) where C : Component
        {
            var r = (RectTransform)c.transform;
            r.anchorMin = r.anchorMax = new Vector2(ax, ay); r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h);
            return c;
        }

        /// 왼쪽 위 기준(y는 아래로)
        public static C Put<C>(C c, float x, float y, float w, float h) where C : Component => At(c, 0f, 1f, x + w * 0.5f, -y - h * 0.5f, w, h);

        public static RectTransform Node(Transform parent, string name) { var g = new GameObject(name, typeof(RectTransform)); g.transform.SetParent(parent, false); return (RectTransform)g.transform; }
        public static void Fill(Component c, float pad = 0f) { var r = (RectTransform)c.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.one * pad; r.offsetMax = Vector2.one * -pad; }

        /// 누를 수 있게: 올리면 밝아지고 누르면 어두워짐
        public static void Click(Image img, Action onClick)
        {
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            var cb = b.colors;
            cb.normalColor = cb.selectedColor = new Color(0.86f, 0.86f, 0.86f); cb.highlightedColor = Color.white; cb.pressedColor = new Color(0.66f, 0.66f, 0.66f);
            b.colors = cb;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.targetGraphic = img;
            b.onClick.AddListener(() => onClick());
        }

        /// 제목 아래 장식: ── ◆ ──. (x, y) = 가운데
        public static (Image l, Image d, Image r) Divider(Transform parent, float ax, float ay, float x, float y, float w)
        {
            float half = w * 0.5f - 26f;
            var l = At(Img(parent, Rule, T.line, true), ax, ay, x - 26f - half * 0.5f, y, half, 10f);
            var r = At(Img(parent, Rule, T.line, true), ax, ay, x + 26f + half * 0.5f, y, half, 10f);
            var d = At(Img(parent, Diamond, T.acc), ax, ay, x, y, 34f, 34f);
            return (l, d, r);
        }

        public static void Setup(GameObject go, int order)
        {
            TMP_Settings.useModernHangulLineBreakingRules = true;   // 낱말 가운데서 줄을 바꾸지 않음
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3;
            var sc = go.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 0.5f;
        }
    }
}
