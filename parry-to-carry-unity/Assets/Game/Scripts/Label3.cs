using TMPro;
using UnityEngine;

namespace Ptc
{
    /// 월드에 떠 있는 글자(Godot Label3D): TextMeshPro(거리장 글꼴)라 테두리가 글자 모양 그대로 깔끔함.
    /// 항상 카메라를 바라봄. 크기는 Godot 기준(글자 크기 × 0.007m). noDepthTest = 벽 너머에서도 보임.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class Label3 : MonoBehaviour
    {
        const float PIXEL = 0.007f;
        static TMP_FontAsset _font;
        static Shader _overlay, _normal;
        public TextMeshPro tmp;
        Color color = Color.white, outlineCol = Toon.OUTLINE;
        float alpha = 1f, outlineAlpha = 1f;
        bool noDepth = true;

        /// 한글 글꼴(Black Han Sans)을 실행 중에 거리장 글꼴로 만듦: 쓰는 글자만 그때그때 아틀라스에 추가
        public static TMP_FontAsset Font
        {
            get
            {
                if (_font == null)
                {
                    _font = TMP_FontAsset.CreateFontAsset(UiKit.F_DISP, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
                    _font.name = "BlackHanSans SDF (runtime)";
                }
                return _font;
            }
        }

        public static Label3 Make(string s, Color c, int size = 96)
        {
            var g = new GameObject("label3");
            var l = g.AddComponent<Label3>();
            var tg = new GameObject("text");
            tg.transform.SetParent(g.transform, false);
            var t = tg.AddComponent<TextMeshPro>();
            t.font = Font;
            t.fontSize = size * PIXEL * 10f;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.rectTransform.sizeDelta = new Vector2(4f, 1f);
            t.text = s;
            t.fontMaterial.EnableKeyword("OUTLINE_ON");
            t.outlineWidth = 0.32f;   // Godot outline_size = 글자 크기 × 0.24 와 비슷한 굵기
            t.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            l.tmp = t;
            l.color = c;
            l.NoDepthTest = true;
            return l;
        }

        public bool NoDepthTest
        {
            get => noDepth;
            set
            {
                noDepth = value;
                if (_overlay == null) _overlay = Shader.Find("TextMeshPro/Distance Field Overlay");
                if (_normal == null) _normal = Shader.Find("TextMeshPro/Distance Field");
                var m = tmp.fontMaterial;
                var sh = value ? _overlay : _normal;
                if (sh && m.shader != sh) m.shader = sh;
                Apply();
            }
        }

        public string Text { get => tmp.text; set => tmp.text = value; }
        public Color Modulate { get => color; set { color = value; Apply(); } }
        public float Alpha { get => alpha; set { alpha = value; Apply(); } }
        public float OutlineAlpha { get => outlineAlpha; set { outlineAlpha = value; Apply(); } }

        void Apply()
        {
            if (!tmp) return;
            tmp.color = G.A(color, color.a * alpha);
            tmp.outlineColor = G.A(outlineCol, outlineAlpha * alpha);
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam) transform.rotation = cam.transform.rotation;
        }
    }
}
