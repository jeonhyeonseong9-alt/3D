using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Ptc
{
    /// 만화 의성어(사용자 2026-12-22). 아직 게임 어디에서도 부르지 않음: 언제 · 어디에 넣을지 사용자 확인 뒤 연결.
    /// 색 조합 두 가지: 주황 → 보라, 빨강 → 주황(가로로 이어지고 경계는 점무늬). 큰 폭발(KABOOM!)만 보라색 입체 그림자.
    /// 글자마다 크기 · 기울기를 달리해 단어의 느낌을 냄(커지는 WHAM, 삐뚤빼뚤 CRASH, 내려앉는 THUD, 잘린 SLASH …).
    public class ComicWord : MonoBehaviour
    {
        public enum W { Slash, Wham, Crash, Thud, Bonk, Kaboom }

        static TMP_FontAsset _font;
        static Dictionary<W, Mesh> meshes = new Dictionary<W, Mesh>();
        const string LETTERS = "ABCDHKLMNORSTUW!";
        static readonly Vector2 DEPTH_DIR = new Vector2(0.6f, -0.8f);

        static string Text(W w) => w switch { W.Slash => "SLASH!", W.Wham => "WHAM!", W.Crash => "CRASH!", W.Thud => "THUD!", W.Bonk => "BONK!", _ => "KABOOM!" };
        static bool RedOrange(W w) => w == W.Wham || w == W.Crash || w == W.Kaboom;

        static TMP_FontAsset Font()
        {
            if (_font && _font.atlasTexture) return _font;
            _font = TMP_FontAsset.CreateFontAsset(UiKit.F_DISP, 120, 16, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
            _font.name = "ComicWord SDF (runtime)";
            _font.TryAddCharacters(LETTERS);
            return _font;
        }

        /// 글자 하나의 놓임새: u = 단어 안 위치 0~1, i = 순서
        static (float y, float rot, float sx, float sy, float shear) Style(W w, float u, int i)
        {
            float m = i % 2 == 0 ? 1f : -1f;
            switch (w)
            {
                case W.Slash: return (0.16f * (u - 0.5f), 0f, 1f, 0.95f + 0.2f * u, 0.32f);
                case W.Wham: return (0f, 5f - 8f * u, 0.86f + 0.42f * u, 0.8f + 0.62f * u, 0.12f);
                case W.Crash: return (0.09f * m, -10f * m, 1.02f, 1.05f + 0.1f * m, 0f);
                case W.Thud: return (-0.05f * i, i >= 3 ? -9f : 2f * m, 1.2f, 1.02f, 0f);
                case W.Bonk: return (0.12f * Mathf.Sin(u * Mathf.PI), 9f * m * (1f - u * 0.4f), i == 1 ? 1.22f : 1f, i == 1 ? 1.22f : 1f, 0f);
                default: return (0f, (0.5f - u) * 22f, 0.9f + 0.32f * Mathf.Sin(u * Mathf.PI), 0.9f + 0.55f * Mathf.Sin(u * Mathf.PI), 0f);
            }
        }

        static Mesh Build(W w)
        {
            if (meshes.TryGetValue(w, out var old) && old) return old;
            var f = Font();
            string s = Text(w);
            float em = 1f / f.faceInfo.pointSize, pad = f.atlasPadding;
            float aw = f.atlasTexture.width, ah = f.atlasTexture.height;
            // 1) 글자 자리(가운데 맞춤)
            var quads = new List<(Vector2[] p, Vector2[] uv, Vector2 c, float x0, float x1)>();
            float x = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                var g = f.characterLookupTable[s[i]].glyph;
                var me = g.metrics; var gr = g.glyphRect;
                float u = i / (float)(s.Length - 1);
                var st = Style(w, u, i);
                float gw = me.width * em * st.sx, gh = me.height * em * st.sy;
                float px = pad * em * st.sx, py = pad * em * st.sy;
                var c = new Vector2(x + gw * 0.5f, 0f);
                var q = new Vector2[4]; var uv = new Vector2[4];
                for (int k = 0; k < 4; k++)
                {
                    float kx = k == 0 || k == 3 ? -1f : 1f, ky = k < 2 ? -1f : 1f;
                    var o = new Vector2(kx * (gw * 0.5f + px), ky * (gh * 0.5f + py));
                    o.x += o.y * st.shear;
                    float a = st.rot * Mathf.Deg2Rad;
                    o = new Vector2(o.x * Mathf.Cos(a) - o.y * Mathf.Sin(a), o.x * Mathf.Sin(a) + o.y * Mathf.Cos(a));
                    q[k] = c + o + Vector2.up * st.y;
                    uv[k] = new Vector2((kx < 0 ? gr.x - pad : gr.x + gr.width + pad) / aw, (ky < 0 ? gr.y - pad : gr.y + gr.height + pad) / ah);
                }
                quads.Add((q, uv, c + Vector2.up * st.y, x, x + gw));
                x += gw + 0.035f;   // 테두리가 맞닿을 만큼 촘촘하게
            }
            float half = (x - 0.035f) * 0.5f;

            // 2) 겹: 그림자 잉크 → 그림자 색 → 앞면(글자 순서대로, 뒤 글자 테두리가 앞 글자 위로)
            var v = new List<Vector3>(); var uv0 = new List<Vector2>(); var uv1 = new List<Vector4>(); var uv2 = new List<Vector4>(); var tri = new List<int>();
            void Put(int i, float layer, Vector2 off, float cutSide)
            {
                var (p, uv, c, _, _) = quads[i];
                var mid = new Vector2(half, 0f);
                // SLASH: 비스듬한 선으로 위아래가 잘려 어긋남
                var along = new Vector2(Mathf.Cos(0.2f), Mathf.Sin(0.2f)); var nrm = new Vector2(-along.y, along.x);
                var sh = cutSide == 0f ? Vector2.zero : along * 0.055f * cutSide;
                int b = v.Count;
                for (int k = 0; k < 4; k++)
                {
                    var q = p[k] - mid;
                    float cut = cutSide == 0f ? 1f : Vector2.Dot(q, nrm) * cutSide - 0.018f;
                    float gx = q.x / (half * 2f) + 0.5f;
                    v.Add(q + off + sh); uv0.Add(uv[k]);
                    uv1.Add(new Vector4(gx, q.x, q.y, layer));
                    uv2.Add(new Vector4(cut, c.x - half + off.x + sh.x, c.y + off.y + sh.y, i));
                }
                tri.Add(b); tri.Add(b + 2); tri.Add(b + 1); tri.Add(b); tri.Add(b + 3); tri.Add(b + 2);
            }
            if (w == W.Kaboom)
            {
                const int N = 16; const float D = 0.24f;
                for (int layer = 0; layer < 2; layer++)
                    for (int k = N; k >= 1; k--)
                        for (int i = 0; i < quads.Count; i++) Put(i, layer, DEPTH_DIR * D * k / N, 0f);
            }
            for (int i = 0; i < quads.Count; i++)
                if (w == W.Slash) { Put(i, 2f, Vector2.zero, 1f); Put(i, 2f, Vector2.zero, -1f); }
                else Put(i, 2f, Vector2.zero, 0f);
            var m = new Mesh { name = "word_" + w };
            m.SetVertices(v); m.SetUVs(0, uv0); m.SetUVs(1, uv1); m.SetUVs(2, uv2); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return meshes[w] = m;
        }

        Material mat;
        float age, hold, size, tilt;

        /// 공간에 의성어를 띄움. size 1 = 글자 높이 약 0.7m. hold = 다 나온 뒤 머무는 시간(초). 실제 시간 기준이라 히트스톱 중에도 움직임.
        public static ComicWord Show(W w, Vector3 pos, float size = 1f, float tilt = 6f, float hold = 0.4f)
        {
            var g = new GameObject("word " + w);
            g.transform.SetParent(Fx.I.transform, false);
            g.transform.position = pos;
            var cw = g.AddComponent<ComicWord>();
            cw.size = size * (w == W.Kaboom ? 1.35f : 1f); cw.tilt = tilt; cw.hold = hold;
            cw.mat = new Material(Toon.WordShader);
            cw.mat.SetTexture("_MainTex", Font().atlasTexture);
            cw.mat.SetColor("_A", RedOrange(w) ? G.C("f0203c") : G.C("ff7416"));
            cw.mat.SetColor("_B", RedOrange(w) ? G.C("ff7e16") : G.C("7d30ee"));
            cw.mat.SetColor("_Sh", G.C("6a2be0"));
            g.AddComponent<MeshFilter>().sharedMesh = Build(w);
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = cw.mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cw.LateUpdate();
            return cw;
        }

        void LateUpdate()
        {
            age += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            const float IN = 0.22f, OUT = 0.2f;
            float k = Mathf.Clamp01((age - IN - hold) / OUT);
            mat.SetFloat("_Age", age);
            mat.SetFloat("_T", k);
            transform.localScale = Vector3.one * size * (1f + 0.05f * Mathf.Clamp01((age - IN) / Mathf.Max(hold, 0.01f)) + 0.1f * k);
            var cam = Camera.main;
            if (cam) transform.rotation = cam.transform.rotation * Quaternion.Euler(0, 0, tilt);
            if (k >= 1f) Destroy(gameObject);
        }

        void OnDestroy() { if (mat) Destroy(mat); }
    }
}
