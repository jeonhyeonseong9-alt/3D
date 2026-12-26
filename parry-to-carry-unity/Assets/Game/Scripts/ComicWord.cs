using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Ptc
{
    /// 만화 의성어(사용자 2026-12-22). 색은 위 → 아래로 이어지고(주황 → 보라, 빨강 → 주황) 경계는 가로로 놓인 점무늬.
    /// 넣은 곳: SLASH(회전베기 · 메아리 검기로 쓰러뜨림) · BONK(튕긴 화살에 궁수가 쓰러짐) · KABOOM(공명파 · 녹타 최후의 일격)
    ///   · CRASH(차징 패링으로 녹타가 무너짐) · CHOOOMP(물기로 쓰러뜨림) · GULP / SIGH / GRRR(피로 물든을 쓸 때마다 차례로).
    ///   · KANG / KLANG / CRACK(세트의 천공붕권 5타를 받아칠 때, 사용자 2026-12-26 "일단 넣어봐").
    /// 움직임은 단어마다 다름: 글자마다 위치 · 회전 · 크기를 매 프레임 계산(Anim).
    public class ComicWord : MonoBehaviour
    {
        public enum W { Slash, Bonk, Kaboom, Crash, Chomp, Gulp, Sigh, Grrr, Kang, Klang, Crack }

        static TMP_FontAsset _font;
        const string LETTERS = "ABCDGHIKLMNOPRSU!.";
        static readonly Vector2 DEPTH_DIR = new Vector2(0.6f, -0.8f);

        static string Text(W w) => w switch
        {
            W.Slash => "SLASH!", W.Bonk => "BONK!", W.Kaboom => "KABOOM!", W.Crash => "CRASH!",
            W.Chomp => "CHOOOMP!", W.Gulp => "GULP...", W.Sigh => "SIGH...", W.Kang => "KANG!", W.Klang => "KLANG!", W.Crack => "CRACK!", _ => "GRRR...",
        };
        static bool OrangePurple(W w) => w == W.Slash || w == W.Bonk;
        /// 전체 길이(초)
        static float Life(W w) => w switch { W.Slash => 0.9f, W.Bonk => 0.95f, W.Kaboom => 1.05f, W.Crash => 1.05f, W.Chomp => 1.0f, W.Gulp => 1.35f, W.Sigh => 1.6f, W.Kang => 0.55f, W.Klang => 0.55f, W.Crack => 0.85f, _ => 1.3f };

        static TMP_FontAsset Font()
        {
            if (_font && _font.atlasTexture) return _font;
            _font = TMP_FontAsset.CreateFontAsset(UiKit.F_DISP, 120, 16, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
            _font.name = "ComicWord SDF (runtime)";
            _font.TryAddCharacters(LETTERS);
            return _font;
        }

        /// 글자 하나의 기본 놓임새: u = 단어 안 위치 0~1, i = 순서
        static (float y, float rot, float sx, float sy, float shear) Style(W w, float u, int i)
        {
            float m = i % 2 == 0 ? 1f : -1f;
            switch (w)
            {
                case W.Slash: return (0f, 0f, 1f, 1.05f, 0.3f);
                case W.Bonk: return (0.1f * Mathf.Sin(u * Mathf.PI), 9f * m * (1f - u * 0.4f), i == 1 ? 1.2f : 1f, i == 1 ? 1.2f : 1f, 0f);
                case W.Kang: case W.Klang: return (0f, 0f, 1f, 1.1f - 0.15f * u, w == W.Kang ? 0.2f : -0.14f);
                case W.Crack: return (0.05f * m, -7f * m, 1f, 1.08f, 0f);
                case W.Crash: return (0.09f * m, -10f * m, 1.02f, 1.05f + 0.1f * m, 0f);
                case W.Chomp: { float o = i >= 2 && i <= 4 ? 1f : 0f; return (0f, 0f, 1f + 0.12f * o, 1f + 0.16f * o, 0f); }
                case W.Gulp: return (-0.02f * i, 0f, 1f, 1f - 0.12f * u, 0f);
                case W.Sigh: return (0.05f * Mathf.Sin(u * 5f), 4f * Mathf.Sin(u * 6f), 0.92f, 0.92f, 0.18f);
                case W.Grrr: return (0.03f * m, 5f * m, 0.95f + 0.2f * u, 0.95f + 0.3f * u, -0.12f);
                default: return (0f, (0.5f - u) * 22f, 0.9f + 0.32f * Mathf.Sin(u * Mathf.PI), 0.9f + 0.55f * Mathf.Sin(u * Mathf.PI), 0f);
            }
        }

        // 글자판 하나(겹 · 반쪽마다 따로): 기준점 c 둘레의 네 꼭짓점
        struct Quad { public Vector2 c, a, b, d, e, off; public float side; public int i; }
        readonly List<Quad> quads = new List<Quad>();
        readonly List<Vector3> verts = new List<Vector3>();
        Mesh mesh;
        int count;

        void Build()
        {
            var f = Font();
            string s = Text(w);
            count = s.Length;
            float em = 1f / f.faceInfo.pointSize, pad = f.atlasPadding;
            float aw = f.atlasTexture.width, ah = f.atlasTexture.height;
            float cap = f.characterLookupTable['H'].glyph.metrics.horizontalBearingY * em;   // 대문자 높이
            var uv0 = new List<Vector2>(); var uv1 = new List<Vector4>(); var uv2 = new List<Vector2>(); var tri = new List<int>();
            var gl = new List<(Vector2 c, Vector2[] o, Vector2[] uv, float[] gy)>();
            float x = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                var g = f.characterLookupTable[s[i]].glyph;
                var me = g.metrics; var gr = g.glyphRect;
                var st = Style(w, i / (float)(s.Length - 1), i);
                float gw = me.width * em * st.sx, gh = me.height * em * st.sy;
                float px = pad * em * st.sx, py = pad * em * st.sy;
                float midY = (me.horizontalBearingY - me.height * 0.5f) * em;   // 글줄에서 글자 가운데까지(점은 아래에 붙음)
                var c = new Vector2(x + gw * 0.5f, (midY - cap * 0.5f) * st.sy + st.y);
                var o = new Vector2[4]; var uv = new Vector2[4]; var gy = new float[4];
                for (int k = 0; k < 4; k++)
                {
                    float kx = k == 0 || k == 3 ? -1f : 1f, ky = k < 2 ? -1f : 1f;
                    var q = new Vector2(kx * (gw * 0.5f + px), ky * (gh * 0.5f + py));
                    gy[k] = (midY + ky * (me.height * 0.5f + pad) * em) / cap;      // 글자 안 높이(0 아래 ~ 1 위): 색 경계가 글자마다 가운데에 가로로
                    q.x += q.y * st.shear;
                    o[k] = Rot(q, st.rot);
                    uv[k] = new Vector2((kx < 0 ? gr.x - pad : gr.x + gr.width + pad) / aw, (ky < 0 ? gr.y - pad : gr.y + gr.height + pad) / ah);
                }
                gl.Add((c, o, uv, gy));
                x += gw + (s[i] == '.' ? 0.1f : 0.035f);
            }
            float half = halfW = (x - 0.035f) * 0.5f;
            bool halves = w == W.Slash || w == W.Chomp;   // 위아래 반쪽을 따로 움직이는 단어
            float cutA = w == W.Slash ? 0.05f : 0f;
            var nrm = new Vector2(-Mathf.Sin(cutA), Mathf.Cos(cutA));
            void Put(int i, float layer, Vector2 off, float side)
            {
                var (c0, o, uv, gy) = gl[i];
                var c = c0 - new Vector2(half, 0f);
                int b = quads.Count * 4;
                quads.Add(new Quad { c = c, a = o[0], b = o[1], d = o[2], e = o[3], off = off, side = side, i = i });
                for (int k = 0; k < 4; k++)
                {
                    var q = c + o[k];
                    uv0.Add(uv[k]); uv1.Add(new Vector4(gy[k], q.x, q.y, layer + side * 0.25f));
                    uv2.Add(new Vector2(side == 0f ? 1f : Vector2.Dot(q, nrm) * side, 0f));
                    verts.Add(q + off);
                }
                tri.Add(b); tri.Add(b + 2); tri.Add(b + 1); tri.Add(b); tri.Add(b + 3); tri.Add(b + 2);
            }
            if (w == W.Kaboom)   // 큰 폭발만 보라색 입체 그림자(그림자 잉크 → 그림자 색)
                for (int layer = 0; layer < 2; layer++)
                    for (int k = 12; k >= 1; k--)
                        for (int i = 0; i < count; i++) Put(i, layer, DEPTH_DIR * 0.24f * k / 12f, 0f);
            for (int i = 0; i < count; i++)
                if (halves) { Put(i, 2f, Vector2.zero, 1f); Put(i, 2f, Vector2.zero, -1f); }
                else Put(i, 2f, Vector2.zero, 0f);
            mesh = new Mesh { name = "word_" + w };
            mesh.MarkDynamic();
            mesh.SetVertices(verts); mesh.SetUVs(0, uv0); mesh.SetUVs(1, uv1); mesh.SetUVs(2, uv2); mesh.SetTriangles(tri, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 12f);
        }

        static Vector2 Rot(Vector2 p, float deg)
        {
            float a = deg * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a);
            return new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
        }
        static float K(float t, float a, float b) => Mathf.Clamp01((t - a) / (b - a));
        static float Back(float k) => k <= 0f ? 0f : G.EaseOutBack(k);

        // ───────── 단어마다 다른 움직임

        /// i번째 글자의 (이동, 회전°, 크기). split = 위쪽 반(+1) · 아래쪽 반(-1)이 벌어지는 양.
        void Anim(int i, out Vector2 off, out float rot, out Vector2 scl, out Vector2 split)
        {
            float t = age, u = i / (float)(count - 1), m = i % 2 == 0 ? 1f : -1f;
            off = Vector2.zero; rot = 0f; scl = Vector2.one; split = Vector2.zero;
            switch (w)
            {
                case W.Slash:   // 옆에서 휙 들어왔다가 → 칼선이 지나가고 → 가로로 반이 잘려 위아래가 서로 미끄러짐
                {
                    float k = G.EaseOutCubic(K(t, 0f, 0.1f));
                    off.x = -1.1f * (1f - k); scl = new Vector2(1f + 0.5f * (1f - k), 1f);
                    float c = G.EaseOutCubic(K(t, 0.24f, 0.44f));
                    split = new Vector2(0.2f * c + 0.5f * K(t, 0.62f, 0.9f), 0.055f * c + 0.12f * K(t, 0.62f, 0.9f));
                    break;
                }
                case W.Bonk:   // 위에서 콩 떨어져 납작해졌다가 어질어질 흔들림
                {
                    float s = i * 0.02f, k = K(t, s, s + 0.1f);
                    off.y = 1.1f * (1f - k * k);
                    float q = K(t, s + 0.1f, s + 0.34f), b = Mathf.Sin(q * Mathf.PI * 2.5f) * (1f - q);
                    if (k >= 1f) { scl = new Vector2(1f + 0.45f * b, 1f - 0.5f * b); off.y = -0.2f * b + 0.14f * Mathf.Abs(Mathf.Sin(q * Mathf.PI)); }
                    rot = 13f * Mathf.Sin(t * 17f + i * 0.9f) * K(t, 0.25f, 0.4f) * (1f - K(t, 0.5f, 0.95f) * 0.5f);
                    break;
                }
                case W.Kaboom:   // 점에서 확 터져 커지고 덜덜 떨다가 글자가 사방으로 날아감
                {
                    float k = K(t, 0f, 0.13f);
                    float s = k < 1f ? 1.3f * G.EaseOutCubic(k) : Mathf.Lerp(1.3f, 1f, G.EaseOutCubic(K(t, 0.13f, 0.28f)));
                    float j = 0.07f * Mathf.Exp(-4f * t);
                    off = new Vector2(Mathf.Sin(t * 95f + i * 2.1f), Mathf.Cos(t * 83f + i * 3.7f)) * j;
                    float o = G.EaseInQuad(K(t, 0.72f, 1.05f));
                    off += new Vector2((u - 0.5f) * 3.4f, 0.7f * m + 0.4f) * o + quadC(i) * (s - 1f);
                    rot = (u - 0.5f) * -70f * o + 20f * m * o;
                    scl = Vector2.one * (s + 0.35f * o);
                    break;
                }
                case W.Crash:   // 글자가 하나씩 쾅쾅 박히고, 끝에는 와르르 무너져 떨어짐
                {
                    float s = i * 0.035f, k = K(t, s, s + 0.07f);
                    scl = Vector2.one * Mathf.Lerp(2f, 1f, k); if (k <= 0f) scl = Vector2.zero;
                    off = new Vector2(0.5f * m, 0.7f) * (1f - k);
                    if (k >= 1f) off += new Vector2(Mathf.Sin(t * 90f + i), Mathf.Cos(t * 77f + i)) * 0.05f * (1f - K(t, s + 0.07f, s + 0.25f));
                    float o = K(t, 0.6f + 0.05f * ((i * 3) % 5), 1.05f);
                    off += new Vector2(0.15f * m * o, -2f * o * o);
                    rot = -75f * m * o * (0.6f + u);
                    break;
                }
                case W.Kang: case W.Klang:   // 쇠가 맞부딪침: 쾅 박히고 종처럼 좌우로 울림
                {
                    float k = K(t, 0f, 0.06f), r = Mathf.Exp(-7f * Mathf.Max(t - 0.06f, 0f));
                    scl = Vector2.one * Mathf.Lerp(1.8f, 1f, k); off = quadC(i) * (scl.x - 1f);
                    if (k >= 1f) { off.x += 0.09f * r * Mathf.Sin(t * 75f + i * 0.5f); rot = 5f * r * Mathf.Sin(t * 60f + i); }
                    break;
                }
                case W.Crack:   // 쾅 박혔다가 가운데가 쩍 갈라져 두 쪽으로 벌어짐
                {
                    float k = K(t, 0f, 0.06f), c = G.EaseOutCubic(K(t, 0.16f, 0.3f)), o = G.EaseInQuad(K(t, 0.55f, 0.85f)), s = i < count / 2 ? -1f : 1f;
                    scl = Vector2.one * Mathf.Lerp(2f, 1f, k); off = quadC(i) * (scl.x - 1f);
                    off += new Vector2(s * (0.16f * c + 0.3f * o), -0.05f * s * c - 0.9f * o); rot = -s * (6f * c + 22f * o);
                    break;
                }
                case W.Chomp:   // 이빨 모양으로 위아래가 벌어졌다가 콱! 한 번 더 우적
                {
                    float open = t < 0.16f ? Back(K(t, 0f, 0.13f)) : 1f - K(t, 0.16f, 0.2f);
                    if (t > 0.4f) open = Mathf.Max(open, 0.45f * Mathf.Sin(K(t, 0.4f, 0.56f) * Mathf.PI));
                    split.y = 0.42f * open;
                    float hit = Mathf.Max(Bump(t, 0.2f, 0.16f), 0.6f * Bump(t, 0.56f, 0.14f));
                    scl = new Vector2(1f + 0.22f * hit, 1f - 0.3f * hit);
                    off = quadC(i) * 0.12f * hit;
                    float o = G.EaseInQuad(K(t, 0.8f, 1f));
                    scl *= 1f - o; off -= quadC(i) * o;
                    break;
                }
                case W.Gulp:   // 꿀꺽: 불룩한 덩어리가 왼쪽 → 오른쪽으로 넘어가고, 글자가 차례로 삼켜짐
                {
                    float k = Back(K(t, i * 0.02f, i * 0.02f + 0.12f));
                    float p = Mathf.Lerp(-0.25f, 1.25f, K(t, 0.25f, 0.8f)), b = Mathf.Exp(-Mathf.Pow((u - p) * 4.2f, 2f));
                    scl = new Vector2(1f + 0.3f * b, 1f + 0.65f * b) * k;
                    float o = G.EaseInQuad(K(t, 0.8f + u * 0.25f, 1.05f + u * 0.25f));
                    scl *= 1f - o; off.y = -0.45f * o; off.x = 0.2f * o;
                    break;
                }
                case W.Sigh:   // 한숨: 힘없이 떠오르며 글자 사이가 벌어지고 천천히 흩어짐
                {
                    float k = G.Smooth(K(t, i * 0.06f, i * 0.06f + 0.3f));
                    scl = Vector2.one * (0.55f + 0.45f * k) * (k > 0f ? 1f : 0f);
                    off = new Vector2(0.16f * t * (u - 0.3f) * 2f + 0.05f * Mathf.Sin(t * 3.2f + i * 0.7f), 0.34f * t * t + 0.06f * Mathf.Sin(t * 2.6f + i * 0.8f) - 0.12f * (1f - k));
                    rot = 7f * Mathf.Sin(t * 2.4f + i * 0.6f);
                    break;
                }
                default:   // GRRR: 으르렁 — 낮게 깔려 부들부들 떨며 점점 커짐
                {
                    float g = K(t, 0f, 0.95f), a = 0.02f + 0.055f * g;
                    float n = Mathf.Floor(t * 40f);
                    off = new Vector2(Mathf.Sin(n * 12.9f + i * 7.1f), Mathf.Sin(n * 78.2f + i * 3.3f)) * a;
                    rot = 5f * g * Mathf.Sin(n * 37.7f + i * 5.7f);
                    float s = Back(K(t, i * 0.05f, i * 0.05f + 0.12f)) * Mathf.Lerp(0.8f, 1.15f, g);
                    float o = K(t, 1.12f, 1.3f);
                    scl = new Vector2(s * (1f + 0.4f * o), s * (1f - o)); off += quadC(i) * (Mathf.Lerp(0.8f, 1.15f, g) - 1f + 0.4f * o);
                    break;
                }
            }
        }
        static float Bump(float t, float at, float len) => t < at ? 0f : 1f - G.EaseOutCubic(Mathf.Clamp01((t - at) / len));
        Vector2 quadC(int i) { var q = quads[quads.Count - (count - i) * (w == W.Slash || w == W.Chomp ? 2 : 1)]; return new Vector2(q.c.x, 0f); }

        W w;
        Material mat;
        float age, size, tilt;
        bool cutDone;
        float halfW;
        const float SCALE = 0.58f;   // 전체 크기(사용자 2026-12-22: 커서 패링이 가려짐)

        /// 뜨는 순간 한 번만 자리를 정함: 「PARRY!」와 겹치면 위로 비킴. 그 뒤로는 게임 공간에 그대로 박혀 있음(카메라를 돌리면 화면 밖으로 나감).
        void Place(Camera cam, Vector3 pos)
        {
            float z = Mathf.Max(cam.WorldToViewportPoint(pos).z, 0.5f);
            float s = size * SCALE * Mathf.Clamp(z / 6f, 0.3f, 1f);   // 바로 앞에서 떠도 화면을 덮지 않게
            var vp = cam.WorldToViewportPoint(pos);
            float vh = 2f * z * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float hx = halfW * s / (vh * cam.aspect), hy = 0.55f * s / vh;
            if (Fx.ParryScreen(cam, out var pc, out var ph) && Mathf.Abs(vp.y - pc.y) < hy + ph.y && Mathf.Abs(vp.x - pc.x) < hx + ph.x)
                pos += cam.transform.up * (pc.y + hy + ph.y - vp.y) * vh;
            transform.position = pos;
            transform.localScale = Vector3.one * s;
        }
        static ComicWord cur;
        static float lastT;

        /// 게임에서 부르는 곳은 모두 이것: 한 번에 하나만. SLASH · BONK는 앞 의성어 뒤 1.2초 안에는 안 뜸(남발 방지), 나머지는 앞 것을 지우고 뜸.
        public static void Say(W w, Vector3 pos, float size = 1f)
        {
            float now = Time.unscaledTime;
            if (lastT > now) lastT = -10f;   // 새로 플레이를 시작함
            bool minor = w == W.Slash || w == W.Bonk;
            if (minor && now - lastT < 1.2f && lastT > 0f) return;
            if (cur) Destroy(cur.gameObject);
            lastT = now;
            cur = Show(w, pos, size, Random.value < 0.5f ? 5f : -4f);
            if (GameMain.I.botOn) Debug.Log("PTC_WORD " + w);
        }

        /// 공간에 의성어를 띄움. size 1 = 글자 높이 약 0.4m. 실제 시간 기준이라 히트스톱 중에도 움직임.
        public static ComicWord Show(W w, Vector3 pos, float size = 1f, float tilt = 5f)
        {
            var g = new GameObject("word " + w);
            g.transform.SetParent(Fx.I.transform, false);
            g.transform.position = pos;
            var cw = g.AddComponent<ComicWord>();
            cw.w = w; cw.size = size; cw.tilt = w == W.Slash || w == W.Gulp ? tilt * 0.4f : tilt;
            cw.Build();
            cw.mat = new Material(Toon.WordShader);
            cw.mat.renderQueue = 3390;   // 타격 이펙트 · 공격 섬광 · 「PARRY!」보다 뒤(신호를 가리지 않게)
            cw.mat.SetTexture("_MainTex", Font().atlasTexture);
            cw.mat.SetColor("_A", OrangePurple(w) ? G.C("ff7416") : G.C("f0203c"));   // 위
            cw.mat.SetColor("_B", OrangePurple(w) ? G.C("7d30ee") : G.C("ff7e16"));   // 아래
            cw.mat.SetColor("_Sh", G.C("6a2be0"));
            cw.mat.SetFloat("_Zig", w == W.Chomp ? 1f : 0f);
            g.AddComponent<MeshFilter>().sharedMesh = cw.mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = cw.mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (Camera.main) cw.Place(Camera.main, pos);
            cw.LateUpdate();
            return cw;
        }

        void LateUpdate()
        {
            age += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float life = Life(w);
            if (age >= life) { Destroy(gameObject); return; }
            for (int n = 0, vi = 0; n < quads.Count; n++, vi += 4)
            {
                var q = quads[n];
                Anim(q.i, out var off, out var rot, out var scl, out var split);
                var c = q.c + off + q.off * scl.x + split * q.side;
                verts[vi] = c + Rot(Vector2.Scale(q.a, scl), rot); verts[vi + 1] = c + Rot(Vector2.Scale(q.b, scl), rot);
                verts[vi + 2] = c + Rot(Vector2.Scale(q.d, scl), rot); verts[vi + 3] = c + Rot(Vector2.Scale(q.e, scl), rot);
            }
            mesh.SetVertices(verts, 0, verts.Count, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            float o = w == W.Sigh ? K(age, 0.75f, life) : w == W.Slash ? K(age, 0.62f, life) : w == W.Kaboom || w == W.Crash ? K(age, life - 0.22f, life) : w == W.Bonk || w == W.Crack ? K(age, life - 0.2f, life) : w == W.Kang || w == W.Klang ? K(age, life - 0.15f, life) : 0f;
            mat.SetFloat("_T", o);
            var cam = Camera.main;
            if (!cam) return;
            transform.rotation = cam.transform.rotation * Quaternion.Euler(0, 0, tilt);
            if (w == W.Slash && !cutDone && age >= 0.2f)   // 반을 가르는 칼선
            {
                cutDone = true;
                CartoonFx.Cut(transform.position - cam.transform.forward * 0.3f, (tilt + 3f) * Mathf.Deg2Rad, 5.4f * transform.localScale.x, 0.26f, Fx.C_WHITE, G.C("ffe08a"), G.C("ff7416"), 700, 0f, 0.38f);
            }
        }

        void OnDestroy() { if (mat) Destroy(mat); if (mesh) Destroy(mesh); if (cur == this) cur = null; }
    }
}
