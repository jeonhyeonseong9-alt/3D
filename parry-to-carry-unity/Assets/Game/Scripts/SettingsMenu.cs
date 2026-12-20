using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Ptc
{
    /// 설정 값(PlayerPrefs에 저장되어 다음 실행에도 남음)
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class Settings
    {
        public const float DEF_VOLUME = 0.55f, DEF_SENS = 0.75f, DEF_FOV = 62f, DEF_SHAKE = 1f;
        public static float volume = DEF_VOLUME;   // 전체 음량 0~1
        public static float sens = DEF_SENS;       // 마우스 감도 배율
        public static bool invertY;
        public static float fov = DEF_FOV;         // 시야각(도)
        public static float shake = DEF_SHAKE;     // 화면 흔들림 0~1

        public static void Load()
        {
            volume = PlayerPrefs.GetFloat("ptc.volume", DEF_VOLUME);
            sens = PlayerPrefs.GetFloat("ptc.sens", DEF_SENS);
            invertY = PlayerPrefs.GetInt("ptc.invertY", 0) == 1;
            fov = PlayerPrefs.GetFloat("ptc.fov", DEF_FOV);
            shake = PlayerPrefs.GetFloat("ptc.shake", DEF_SHAKE);
            Apply();
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat("ptc.volume", volume);
            PlayerPrefs.SetFloat("ptc.sens", sens);
            PlayerPrefs.SetInt("ptc.invertY", invertY ? 1 : 0);
            PlayerPrefs.SetFloat("ptc.fov", fov);
            PlayerPrefs.SetFloat("ptc.shake", shake);
            PlayerPrefs.Save();
        }

        public static void Apply() { Sfx.master = volume; }

        public static void ResetDefaults()
        {
            volume = DEF_VOLUME; sens = DEF_SENS; invertY = false; fov = DEF_FOV; shake = DEF_SHAKE;
            Apply();
        }
    }

    /// Esc로 여는 설정 창. 열려 있는 동안 게임이 멈춤.
    /// 겉모습은 UI 방향(T-005)이 정해지기 전이라 어두운 반투명 판 + 흰 글자로 담백하게.
    public class SettingsMenu : MonoBehaviour
    {
        static readonly Color BG = new Color(0.06f, 0.045f, 0.09f, 0.94f), LINE = new Color(1f, 1f, 1f, 0.08f);
        static readonly Color TXT = new Color(1f, 1f, 1f, 0.92f), DIM = new Color(1f, 1f, 1f, 0.5f), ACC = G.C("ffd27a");

        public bool IsOpen { get; private set; }
        GameMain m;
        CanvasGroup group;
        readonly System.Collections.Generic.List<Action> refresh = new System.Collections.Generic.List<Action>();
        bool inputWas;

        public static SettingsMenu Create(GameMain gm)
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                DontDestroyOnLoad(es);
            }
            var go = new GameObject("SettingsMenu");
            var s = go.AddComponent<SettingsMenu>();
            s.m = gm;
            s.Build();
            return s;
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            group = gameObject.AddComponent<CanvasGroup>();

            var root = (RectTransform)transform;
            var veil = Img(root, new Color(0f, 0f, 0f, 0.55f));
            Stretch(veil.rectTransform);

            var panel = Img(root, BG).rectTransform;
            panel.sizeDelta = new Vector2(720, 680);
            panel.anchoredPosition = Vector2.zero;

            var title = Lbl(panel, "설정", UiKit.F_DISP, 46, TXT, TextAnchor.MiddleLeft);
            Place(title.rectTransform, 56, 52, 400, 60);
            var sub = Lbl(panel, "일시정지", UiKit.F_BODY, 20, DIM, TextAnchor.MiddleRight);
            Place(sub.rectTransform, 664 - 300, 52, 300, 60);
            var line = Img(panel, LINE).rectTransform;
            Place(line, 56, 96, 608, 2);

            float y = 140f;
            SliderRow(panel, ref y, "전체 음량", 0f, 1f, () => Settings.volume, v => { Settings.volume = v; Settings.Apply(); }, v => Mathf.RoundToInt(v * 100f) + "%", true);
            SliderRow(panel, ref y, "마우스 감도", 0.2f, 2.5f, () => Settings.sens, v => Settings.sens = v, v => v.ToString("0.00"));
            ToggleRow(panel, ref y, "마우스 상하 반전", () => Settings.invertY, v => Settings.invertY = v);
            SliderRow(panel, ref y, "시야각", 50f, 80f, () => Settings.fov, v => Settings.fov = Mathf.Round(v), v => Mathf.RoundToInt(v) + "°");
            SliderRow(panel, ref y, "화면 흔들림", 0f, 1f, () => Settings.shake, v => Settings.shake = v, v => Mathf.RoundToInt(v * 100f) + "%");

            float by = y + 40f;
            Button(panel, "계속하기", 56, by, 190, true, Close);
            Button(panel, "기본값", 265, by, 190, false, () => { Settings.ResetDefaults(); RefreshAll(); });
            Button(panel, "1-1부터 다시", 474, by, 190, false, () => { Close(); m.StartRun(1); });
            var foot = Lbl(panel, "Esc  닫기", UiKit.F_BODY, 17, DIM, TextAnchor.MiddleCenter);
            Place(foot.rectTransform, 56, by + 84, 608, 30);

            SetVisible(false);
        }

        // ───────── 열기 · 닫기

        public void Toggle() { if (IsOpen) Close(); else Open(); }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            inputWas = m.player.inputEnabled;
            m.player.inputEnabled = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            AudioListener.pause = true;
            RefreshAll();
            SetVisible(true);
            Sfx.PlayNow("click", 1f, -6f);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Settings.Save();
            AudioListener.pause = false;
            m.player.inputEnabled = inputWas && m.state != "dead";
            SetVisible(false);
            if (m.state != "dead") { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            Sfx.PlayNow("click", 1.2f, -6f);
        }

        void SetVisible(bool v)
        {
            group.alpha = v ? 1f : 0f;
            group.interactable = v;
            group.blocksRaycasts = v;
        }

        void RefreshAll() { foreach (var r in refresh) r(); }

        // ───────── 줄 만들기

        void SliderRow(RectTransform panel, ref float y, string label, float min, float max, Func<float> get, Action<float> set, Func<float, string> fmt, bool clickSound = false)
        {
            var l = Lbl(panel, label, UiKit.F_BOLD, 24, TXT, TextAnchor.MiddleLeft);
            Place(l.rectTransform, 56, y, 240, 52);
            var val = Lbl(panel, "", UiKit.F_BODY, 22, ACC, TextAnchor.MiddleRight);
            Place(val.rectTransform, 664 - 90, y, 90, 52);

            var sr = Node(panel, "slider");
            Place(sr, 300, y + 16, 260, 20);
            var bg = Img(sr, new Color(1f, 1f, 1f, 0.14f));
            bg.rectTransform.anchorMin = new Vector2(0, 0.5f); bg.rectTransform.anchorMax = new Vector2(1, 0.5f);
            bg.rectTransform.sizeDelta = new Vector2(0, 6);
            var fillArea = Node(sr, "fillArea");
            fillArea.anchorMin = new Vector2(0, 0.5f); fillArea.anchorMax = new Vector2(1, 0.5f);
            fillArea.sizeDelta = new Vector2(0, 6);
            var fill = Img(fillArea, ACC);
            fill.rectTransform.sizeDelta = Vector2.zero;
            var handleArea = Node(sr, "handleArea");
            Stretch(handleArea);
            handleArea.offsetMin = new Vector2(9, 0); handleArea.offsetMax = new Vector2(-9, 0);
            var handle = Img(handleArea, Color.white);
            handle.sprite = UiKit.Round(9);
            handle.type = Image.Type.Sliced;
            handle.rectTransform.sizeDelta = new Vector2(18, 0);

            var s = sr.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.minValue = min; s.maxValue = max;
            s.direction = Slider.Direction.LeftToRight;
            var cb = s.colors; cb.highlightedColor = ACC; cb.pressedColor = ACC; s.colors = cb;
            // 슬라이더 전체(글자 줄 높이)를 눌러도 잡히게 투명 판을 깔아 줌
            var hit = Img(sr, new Color(0, 0, 0, 0));
            hit.rectTransform.SetAsFirstSibling();
            Stretch(hit.rectTransform);
            hit.rectTransform.offsetMin = new Vector2(0, -16); hit.rectTransform.offsetMax = new Vector2(0, 16);
            hit.raycastTarget = true;

            bool silent = false;
            s.onValueChanged.AddListener(v =>
            {
                if (silent) return;
                set(v);
                val.text = fmt(get());
                if (clickSound) Sfx.PlayNow("click", 1f, -4f);
            });
            refresh.Add(() => { silent = true; s.value = get(); val.text = fmt(get()); silent = false; });
            Row(panel, y);
            y += 70f;
        }

        void ToggleRow(RectTransform panel, ref float y, string label, Func<bool> get, Action<bool> set)
        {
            var l = Lbl(panel, label, UiKit.F_BOLD, 24, TXT, TextAnchor.MiddleLeft);
            Place(l.rectTransform, 56, y, 300, 52);
            var box = Img(panel, new Color(1f, 1f, 1f, 0.14f));
            Place(box.rectTransform, 664 - 74, y + 12, 74, 28);
            box.sprite = UiKit.Round(14); box.type = Image.Type.Sliced;
            var knob = Img(box.rectTransform, Color.white);
            knob.sprite = UiKit.Round(11); knob.type = Image.Type.Sliced;
            var kr = knob.rectTransform;
            kr.anchorMin = kr.anchorMax = new Vector2(0, 0.5f);
            kr.sizeDelta = new Vector2(22, 22);
            var btn = box.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            void Show()
            {
                bool on = get();
                kr.anchoredPosition = new Vector2(on ? 63 : 11, 0);
                box.color = on ? ACC : new Color(1f, 1f, 1f, 0.14f);
                knob.color = on ? G.C("2a2138") : Color.white;
            }
            btn.onClick.AddListener(() => { set(!get()); Show(); Sfx.PlayNow("click", 1.1f, -4f); });
            refresh.Add(Show);
            Row(panel, y);
            y += 70f;
        }

        void Row(RectTransform panel, float y)
        {
            var ln = Img(panel, LINE).rectTransform;
            Place(ln, 56, y + 62, 608, 1);
        }

        void Button(RectTransform panel, string text, float x, float y, float w, bool primary, Action onClick)
        {
            var img = Img(panel, primary ? ACC : new Color(1f, 1f, 1f, 0.1f));
            img.sprite = UiKit.Round(8); img.type = Image.Type.Sliced;
            Place(img.rectTransform, x, y, w, 56);
            var t = Lbl(img.rectTransform, text, UiKit.F_BOLD, 22, primary ? G.C("2a2138") : TXT, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform);
            var b = img.gameObject.AddComponent<Button>();
            var cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.86f, 0.86f, 0.86f);   // 올리면 살짝 어두워짐
            cb.selectedColor = Color.white;
            cb.pressedColor = new Color(0.7f, 0.7f, 0.7f);
            cb.colorMultiplier = 1f;
            b.colors = cb;
            b.targetGraphic = img;
            b.onClick.AddListener(() => onClick());
        }

        // ───────── uGUI 도우미(왼쪽 위 기준 좌표)

        static RectTransform Node(Transform parent, string name)
        {
            var g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(parent, false);
            return (RectTransform)g.transform;
        }

        static Image Img(Transform parent, Color c)
        {
            var g = new GameObject("img", typeof(RectTransform), typeof(Image));
            g.transform.SetParent(parent, false);
            var i = g.GetComponent<Image>();
            i.color = c;
            i.raycastTarget = true;
            return i;
        }

        static Text Lbl(Transform parent, string s, Font f, int size, Color c, TextAnchor a)
        {
            var g = new GameObject("text", typeof(RectTransform), typeof(Text));
            g.transform.SetParent(parent, false);
            var t = g.GetComponent<Text>();
            t.font = f; t.fontSize = size; t.color = c; t.alignment = a; t.text = s;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0, 1);
            r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }
    }
}
