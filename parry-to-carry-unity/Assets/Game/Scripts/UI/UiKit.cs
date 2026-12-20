using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ptc
{
    /// 만화풍 UI 도구(Godot 판 ui_kit.gd + Hud.sb/lbl): 두꺼운 잉크 테두리 + 아래로 떨어지는 그림자,
    /// 누르는 맛이 있는 버튼, 기울어진 리본 띠. 모든 화면이 같은 모양을 쓰도록 여기 모아 둠.
    /// Godot Control 좌표(왼쪽 위 기준, 아래로 +y)를 uGUI에 옮길 때: 기준 해상도 1280x720, 위쪽 기준 앵커.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class UiKit
    {
        public static readonly Color INK = G.C("2a2138"), GOLD = G.C("ffd84a"), CREAM = G.C("fff4d6");
        public static readonly Color ORANGE = G.C("ff7a3c"), PURPLE = G.C("6a5f82"), PANEL = G.C("241c33");

        static Font _disp, _body, _bold;
        public static Font F_DISP => _disp ? _disp : (_disp = Resources.Load<Font>("Fonts/BlackHanSans-Regular"));
        public static Font F_BODY => _body ? _body : (_body = Resources.Load<Font>("Fonts/Pretendard-SemiBold"));
        public static Font F_BOLD => _bold ? _bold : (_bold = Resources.Load<Font>("Fonts/Pretendard-ExtraBold"));

        static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();
        static readonly Dictionary<int, Sprite> rounds = new Dictionary<int, Sprite>();

        /// Resources/Icons/*.png(Godot SVG를 4배로 구운 그림)를 스프라이트로
        public static Sprite Icon(string name)
        {
            if (icons.TryGetValue(name, out var s) && s) return s;
            var t = Resources.Load<Texture2D>("Icons/" + name);
            if (t == null) { Debug.LogError("아이콘 없음: " + name); return null; }
            s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
            icons[name] = s;
            return s;
        }

        /// 둥근 사각형(9칸 늘이기) 흰 스프라이트. r = 모서리 반지름(px).
        public static Sprite Round(int r)
        {
            r = Mathf.Max(r, 0);
            if (rounds.TryGetValue(r, out var s) && s) return s;
            int n = r * 2 + 4;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            float c0 = r, c1 = n - r;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float dx = fx < c0 ? c0 - fx : (fx > c1 ? fx - c1 : 0f);
                    float dy = fy < c0 ? c0 - fy : (fy > c1 ? fy - c1 : 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = r <= 0 ? 1f : Mathf.Clamp01(r - d + 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r + 1, r + 1, r + 1, r + 1));
            rounds[r] = s;
            return s;
        }

        // ───────── 기본 노드

        public static RectTransform Node(Transform parent, string name = "node")
        {
            var g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(parent, false);
            return (RectTransform)g.transform;
        }

        /// 화면 전체를 덮음
        public static void Full(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
            r.pivot = new Vector2(0.5f, 0.5f);
        }

        /// 앵커(0~1, Godot 기준 = 위가 0)와 위치(px, Godot 기준 = 아래로 +)
        public static void Place(RectTransform r, float ax, float ay, float px, float py, float pivotX = 0f, float pivotY = 0f)
        {
            r.anchorMin = r.anchorMax = new Vector2(ax, 1f - ay);
            r.pivot = new Vector2(pivotX, 1f - pivotY);
            r.anchoredPosition = new Vector2(px, -py);
        }

        public static Image Rect(Transform parent, Color c, string name = "rect")
        {
            var r = Node(parent, name);
            var i = r.gameObject.AddComponent<Image>();
            i.color = c;
            i.raycastTarget = false;
            return i;
        }

        public static Image Rounded(Transform parent, Color c, int radius, string name = "round")
        {
            var i = Rect(parent, c, name);
            if (radius > 0) { i.sprite = Round(radius); i.type = Image.Type.Sliced; }
            return i;
        }

        public static LayoutElement Size(Component c, float w = -1, float h = -1)
        {
            var le = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            if (w >= 0) { le.minWidth = w; le.preferredWidth = w; }
            if (h >= 0) { le.minHeight = h; le.preferredHeight = h; }
            var rt = (RectTransform)c.transform;
            var sd = rt.sizeDelta;
            if (w >= 0) sd.x = w;
            if (h >= 0) sd.y = h;
            rt.sizeDelta = sd;
            return le;
        }

        // ───────── 상자(Godot StyleBoxFlat + PanelContainer)

        /// 판: bg 색, 반지름 r, 테두리 bw(색 bc), 아래쪽만 drop만큼 더 두꺼움, 안쪽 여백 pad.
        public class Box
        {
            public RectTransform rt;
            public Image border, bg;
            public LayoutGroup layout;
            public int bw, drop, pad, r;
            public Transform Content => rt;
            public void SetBg(Color c) { bg.color = c; }
            public void SetBorder(Color c) { if (border) border.color = c; }
        }

        /// 판을 만들고 그 안에 가로/세로로 자식을 쌓음(vertical = 세로)
        public static Box Panel(Transform parent, Color bg, int r = 16, int bw = 0, Color? bc = null, int drop = 0, int pad = 0, bool vertical = true, float sep = 0f, string name = "panel")
        {
            var b = new Box { rt = Node(parent, name), bw = bw, drop = drop, pad = pad, r = r };
            if (bw > 0 || drop > 0)
            {
                b.border = Rounded(b.rt, bc ?? INK, r, "border");
                Full(b.border.rectTransform);
                b.border.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            }
            b.bg = Rounded(b.rt, bg, Mathf.Max(r - bw, 0), "bg");
            var br = b.bg.rectTransform;
            br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one;
            br.offsetMin = new Vector2(bw, bw + drop);
            br.offsetMax = new Vector2(-bw, -bw);
            b.bg.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            HorizontalOrVerticalLayoutGroup lg = vertical ? b.rt.gameObject.AddComponent<VerticalLayoutGroup>() : (HorizontalOrVerticalLayoutGroup)b.rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            lg.padding = new RectOffset(bw + pad, bw + pad, bw + pad, bw + drop + pad);
            lg.spacing = sep;
            lg.childAlignment = TextAnchor.MiddleCenter;
            lg.childControlWidth = true; lg.childControlHeight = true;
            lg.childForceExpandWidth = false; lg.childForceExpandHeight = false;
            b.layout = lg;
            var fit = b.rt.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return b;
        }

        /// 자식 크기에 맞추지 않는 고정 크기 판(막대 바탕 등)
        public static Box FixedPanel(Transform parent, Vector2 size, Color bg, int r = 16, int bw = 0, Color? bc = null, int drop = 0, string name = "fixed")
        {
            var b = new Box { rt = Node(parent, name), bw = bw, drop = drop, r = r };
            b.rt.sizeDelta = size;
            if (bw > 0 || drop > 0)
            {
                b.border = Rounded(b.rt, bc ?? INK, r, "border");
                Full(b.border.rectTransform);
            }
            b.bg = Rounded(b.rt, bg, Mathf.Max(r - bw, 0), "bg");
            var br = b.bg.rectTransform;
            br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one;
            br.offsetMin = new Vector2(bw, bw + drop);
            br.offsetMax = new Vector2(-bw, -bw);
            Size(b.rt, size.x, size.y);
            return b;
        }

        /// 세로·가로 쌓기(Godot VBox/HBox). 크기는 자식에 맞춤.
        public static RectTransform VBox(Transform parent, float sep = 0f, TextAnchor align = TextAnchor.UpperCenter, string name = "vbox") => Stack(parent, true, sep, align, name);
        public static RectTransform HBox(Transform parent, float sep = 0f, TextAnchor align = TextAnchor.MiddleLeft, string name = "hbox") => Stack(parent, false, sep, align, name);

        static RectTransform Stack(Transform parent, bool vertical, float sep, TextAnchor align, string name)
        {
            var r = Node(parent, name);
            HorizontalOrVerticalLayoutGroup lg = vertical ? r.gameObject.AddComponent<VerticalLayoutGroup>() : (HorizontalOrVerticalLayoutGroup)r.gameObject.AddComponent<HorizontalLayoutGroup>();
            lg.spacing = sep;
            lg.childAlignment = align;
            lg.childControlWidth = true; lg.childControlHeight = true;
            lg.childForceExpandWidth = false; lg.childForceExpandHeight = false;
            var fit = r.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return r;
        }

        /// 여백(Godot MarginContainer)
        public static RectTransform Margin(Transform parent, int l, int r, int t, int b)
        {
            var n = HBox(parent, 0, TextAnchor.MiddleCenter, "margin");
            n.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(l, r, t, b);
            return n;
        }

        /// 글자(Godot Hud.lbl). outline = 테두리 굵기(px, Godot outline_size)
        public static Text Lbl(Transform parent, string text, Font font, int size, Color color, int outline = 0, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var r = Node(parent, "lbl");
            var t = r.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.text = text;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.lineSpacing = 1f;
            if (outline > 0) AddOutline(t, outline, INK);
            return t;
        }

        public static void AddOutline(Graphic g, int outline, Color c)
        {
            float d = outline * 0.5f;
            var o1 = g.gameObject.AddComponent<Outline>(); o1.effectDistance = new Vector2(d * 0.5f, d * 0.5f); o1.effectColor = c;
            var o2 = g.gameObject.AddComponent<Outline>(); o2.effectDistance = new Vector2(d, d); o2.effectColor = c;
        }

        /// 글자 그림자(Godot font_shadow_color + shadow_offset_y). 테두리를 단 뒤에 부르면 그림자도 테두리 두께만큼 굵어짐.
        public static void AddShadow(Graphic g, float offY, Color c)
        {
            var s = g.gameObject.AddComponent<Shadow>();
            s.effectDistance = new Vector2(0, -offY);
            s.effectColor = c;
        }

        /// 여러 줄 글자(폭 고정, 자동 줄바꿈)
        public static Text Para(Transform parent, string text, Font font, int size, Color color, float width, int outline = 0, TextAnchor align = TextAnchor.UpperLeft)
        {
            var t = Lbl(parent, text, font, size, color, outline, align);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            Size(t, width);
            return t;
        }

        // ───────── 버튼

        /// 큰 버튼(Godot Hud.big_button + UiKit.button): 글자 테두리 + 아래 그림자 + 누르는 맛
        public class Btn
        {
            public RectTransform rt;
            public Button button;
            public Box box;
            public Text label;
            public Color color;
            bool disabled;
            public bool Disabled
            {
                get => disabled;
                set
                {
                    disabled = value;
                    button.interactable = !value;
                    box.SetBg(value ? Darken(color, 0.45f) : color);
                    label.color = value ? new Color(1, 1, 1, 0.45f) : Color.white;
                }
            }
        }

        public static Btn Button(Transform parent, string text, Color color, int w = 280, int h = 74, int fontSize = 34, Action onClick = null)
        {
            var b = new Btn { color = color };
            b.box = FixedPanel(parent, new Vector2(w, h), color, 24, 4, INK, 8, "button");
            b.rt = b.box.rt;
            b.label = Lbl(b.rt, text, F_DISP, fontSize, Color.white, 12, TextAnchor.MiddleCenter);
            var lr = b.label.rectTransform;
            lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one;
            lr.offsetMin = new Vector2(0, 8); lr.offsetMax = Vector2.zero;
            b.box.bg.raycastTarget = true;
            b.button = b.rt.gameObject.AddComponent<Button>();
            b.button.targetGraphic = b.box.bg;
            b.button.transition = Selectable.Transition.None;
            var nav = b.button.navigation; nav.mode = Navigation.Mode.None; b.button.navigation = nav;
            if (onClick != null) b.button.onClick.AddListener(() => onClick());
            var j = b.rt.gameObject.AddComponent<Juicy>();
            j.btn = b;
            return b;
        }

        public static Color Darken(Color c, float k) => Color.Lerp(c, Color.black, k);
        public static Color Lighten(Color c, float k) => Color.Lerp(c, Color.white, k);

        /// 누르는 맛: 올리면 살짝 커지며 기울고, 누르면 납작해졌다가 튕겨 돌아옴
        public class Juicy : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
        {
            [System.NonSerialized] public Btn btn;
            public float tilt = -2f;
            Vector3 sFrom, sTo = Vector3.one; float rFrom, rTo; float t = 1f, dur = 0.12f; int ease;
            bool hover;

            void Go(Vector3 s, float r, float d, int e)
            {
                sFrom = transform.localScale; rFrom = transform.localEulerAngles.z; if (rFrom > 180f) rFrom -= 360f;
                sTo = s; rTo = r; dur = d; t = 0f; ease = e;
            }

            public void OnPointerEnter(PointerEventData e)
            {
                if (btn != null && btn.Disabled) return;
                hover = true;
                Go(Vector3.one * 1.06f, tilt, 0.12f, 1);
                btn?.box.SetBg(btn.Disabled ? Darken(btn.color, 0.45f) : Lighten(btn.color, 0.15f));
                Sfx.Play("click", 1.8f, -16f);
            }

            public void OnPointerExit(PointerEventData e)
            {
                hover = false;
                Go(Vector3.one, 0f, 0.12f, 0);
                if (btn != null) btn.box.SetBg(btn.Disabled ? Darken(btn.color, 0.45f) : btn.color);
            }

            public void OnPointerDown(PointerEventData e)
            {
                if (btn != null && btn.Disabled) return;
                Go(new Vector3(1.1f, 0.9f, 1f), transform.localEulerAngles.z, 0.05f, 0);
                btn?.box.SetBg(Darken(btn.color, 0.08f));
            }

            public void OnPointerUp(PointerEventData e)
            {
                if (btn != null && btn.Disabled) return;
                Go(Vector3.one * (hover ? 1.06f : 1f), hover ? tilt : 0f, 0.18f, 2);
                btn?.box.SetBg(hover ? Lighten(btn.color, 0.15f) : btn.color);
            }

            void Update()
            {
                if (t >= 1f) return;
                t = Mathf.Min(t + Time.unscaledDeltaTime / dur, 1f);
                float k = ease == 1 ? G.EaseOutBack(t) : ease == 2 ? Elastic(t) : t;
                transform.localScale = Vector3.LerpUnclamped(sFrom, sTo, k);
                transform.localEulerAngles = new Vector3(0, 0, Mathf.LerpUnclamped(rFrom, rTo, k));
            }
        }

        public static float Elastic(float k)
        {
            if (k <= 0f) return 0f;
            if (k >= 1f) return 1f;
            const float c4 = 2f * Mathf.PI / 3f;
            return Mathf.Pow(2f, -10f * k) * Mathf.Sin((k * 10f - 0.75f) * c4) + 1f;
        }

        public static float Bounce(float x)
        {
            const float n1 = 7.5625f, d1 = 2.75f;
            if (x < 1f / d1) return n1 * x * x;
            if (x < 2f / d1) { x -= 1.5f / d1; return n1 * x * x + 0.75f; }
            if (x < 2.5f / d1) { x -= 2.25f / d1; return n1 * x * x + 0.9375f; }
            x -= 2.625f / d1; return n1 * x * x + 0.984375f;
        }

        /// 기울어진 리본 띠 위의 글자
        public static Box Ribbon(Transform parent, string text, Color bg, int size = 22, Color? fg = null, float tiltDeg = -2.5f)
        {
            var p = Panel(parent, bg, 10, 3, INK, 4, 0, false);
            var m = Margin(p.rt, 18, 18, 4, 4);
            Lbl(m, text, F_DISP, size, fg ?? Color.white, 8, TextAnchor.MiddleCenter);
            p.rt.localEulerAngles = new Vector3(0, 0, -tiltDeg);
            return p;
        }

        /// 빛 색깔 규칙(빨강 패링 · 노랑 회피 · 파랑 차징 유지)
        public static RectTransform ColorLegend(Transform parent, int size = 15)
        {
            var h = HBox(parent, 14);
            Lbl(h, "● 빨간 빛 = 패링", F_BOLD, size, Lighten(Goblin.RED, 0.25f), 4);
            Lbl(h, "● 노란 빛 = 회피", F_BOLD, size, Goblin.YELLOW, 4);
            Lbl(h, "● 파란 빛 = 차징 패링 유지", F_BOLD, size, Lighten(new Color(0.3f, 0.62f, 1f), 0.25f), 4);
            return h;
        }

        /// 글자 하나짜리 그림(아이콘) 상자
        public static Image Icon(Transform parent, Sprite s, float size)
        {
            var i = Rect(parent, Color.white, "icon");
            i.sprite = s;
            i.preserveAspect = true;
            Size(i, size, size);
            return i;
        }
    }

    /// 해 모양 빛줄기(천천히 돎). 시작 화면 로고 뒤.
    public class Rays : MaskableGraphic
    {
        public Color col = new Color(1f, 0.85f, 0.3f, 0.10f);
        public int count = 16;
        public float speed = 0.08f;
        float t;

        void Update() { t += Time.unscaledDeltaTime; SetVerticesDirty(); }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r0 = rectTransform.rect;
            var c = r0.center;
            float r = r0.size.magnitude;
            for (int i = 0; i < count; i++)
            {
                float a0 = Mathf.PI * 2f * i / count + t * speed;
                float a1 = a0 + Mathf.PI * 2f / count * 0.5f;
                int b = vh.currentVertCount;
                vh.AddVert(c, col, Vector2.zero);
                vh.AddVert(c + new Vector2(Mathf.Cos(a0), -Mathf.Sin(a0)) * r, col, Vector2.zero);
                vh.AddVert(c + new Vector2(Mathf.Cos(a1), -Mathf.Sin(a1)) * r, col, Vector2.zero);
                vh.AddTriangle(b, b + 1, b + 2);
            }
        }
    }
}
