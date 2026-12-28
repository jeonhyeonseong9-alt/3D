using System;
using TMPro;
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

    /// Esc로 여는 설정 창. 열려 있는 동안 게임이 멈춤. 겉모습은 다른 창과 같은 현판.
    public class SettingsMenu : MonoBehaviour
    {
        public bool IsOpen { get; private set; }
        GameMain m;
        CanvasGroup group;
        readonly System.Collections.Generic.List<Action> refresh = new System.Collections.Generic.List<Action>();   // 값을 다시 읽음
        readonly System.Collections.Generic.List<Action> themed = new System.Collections.Generic.List<Action>();    // 스테이지 색을 다시 입힘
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

        void Themed(Action a) { themed.Add(a); a(); }

        const float PW = 780f, IN = 66f;   // 판 너비, 안쪽 여백

        void Build()
        {
            UiArt.Setup(gameObject, 30);
            gameObject.AddComponent<GraphicRaycaster>();
            group = gameObject.AddComponent<CanvasGroup>();
            var veil = UiArt.Img(transform, null, new Color(0.07f, 0.04f, 0.15f, 0.62f));
            veil.raycastTarget = true;
            UiArt.Fill(veil);

            var plate = UiArt.At(UiArt.Img(transform, null, Color.white, true), 0.5f, 0.5f, 0, 0, PW, 740);
            plate.raycastTarget = true;
            Themed(() => plate.sprite = UiArt.Plate(UiArt.T));
            var panel = plate.transform;
            var top = UiArt.At(UiArt.Img(panel, UiArt.Diamond, Color.white), 0.5f, 1, 0, -7, 56, 56);
            var title = UiArt.Put(UiArt.Text(panel, "설정", UiArt.DISP, 58, Color.white, TextAlignmentOptions.Center, 6f), 0, 44, PW, 74);
            var (l, d, r) = UiArt.Divider(panel, 0.5f, 1, 0, -138, PW - IN * 2f);
            Themed(() => { top.color = d.color = UiArt.T.acc; l.color = r.color = UiArt.T.line; title.color = UiArt.T.tx; });

            float y = 172f;
            SliderRow(panel, ref y, "전체 음량", 0f, 1f, () => Settings.volume, v => { Settings.volume = v; Settings.Apply(); }, v => Mathf.RoundToInt(v * 100f) + "%", true);
            SliderRow(panel, ref y, "마우스 감도", 0.2f, 2.5f, () => Settings.sens, v => Settings.sens = v, v => v.ToString("0.00"));
            ToggleRow(panel, ref y, "마우스 상하 반전", () => Settings.invertY, v => Settings.invertY = v);
            SliderRow(panel, ref y, "시야각", 50f, 80f, () => Settings.fov, v => Settings.fov = Mathf.Round(v), v => Mathf.RoundToInt(v) + "°");
            SliderRow(panel, ref y, "화면 흔들림", 0f, 1f, () => Settings.shake, v => Settings.shake = v, v => Mathf.RoundToInt(v * 100f) + "%");

            float by = y + 26f;
            Button(panel, "계속하기", IN, by, 204, true, Close);
            Button(panel, "기본값", IN + 222, by, 204, false, () => { Settings.ResetDefaults(); RefreshAll(); });
            Button(panel, "마을로", IN + 444, by, 204, false, () => { if (m.Picking || m.Moving) return; Close(); m.EnterLobby(); });
            var foot = UiArt.Put(UiArt.Text(panel, "Esc  닫기", UiArt.BOLD, 19, Color.white, TextAlignmentOptions.Center), 0, by + 82, PW, 30);
            Themed(() => foot.color = UiArt.T.dim);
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
            foreach (var t in themed) t();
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
            if (m.Picking) m.player.inputEnabled = false;   // 설정창 뒤에 카드 창이 떠 있으면 마우스를 그대로 둠(잠그면 카드를 못 누름)
            else if (m.state != "dead") { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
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

        void Label(Transform panel, string s, float y)
        {
            var l = UiArt.Put(UiArt.Text(panel, s, UiArt.BOLD, 26, Color.white, TextAlignmentOptions.Left), IN, y, 260, 56);
            var ln = UiArt.Put(UiArt.Img(panel, null, Color.white), IN, y + 63, PW - IN * 2f, 2);
            Themed(() => { l.color = UiArt.T.tx; ln.color = G.A(UiArt.T.line, 0.28f); });
        }

        void SliderRow(Transform panel, ref float y, string label, float min, float max, Func<float> get, Action<float> set, Func<float, string> fmt, bool clickSound = false)
        {
            Label(panel, label, y);
            var val = UiArt.Put(UiArt.Text(panel, "", UiArt.DISP, 27, UiArt.GOLD, TextAlignmentOptions.Right), PW - IN - 100, y, 100, 56);

            var sr = UiArt.Put(UiArt.Node(panel, "slider"), 316, y + 11, 280, 34);
            var hit = UiArt.Img(sr, null, Color.clear);   // 줄 높이만큼 눌러도 잡히게 투명 판을 깔아 줌
            UiArt.Fill(hit); hit.rectTransform.offsetMin = new Vector2(0, -10); hit.rectTransform.offsetMax = new Vector2(0, 10);
            hit.raycastTarget = true;
            var bg = UiArt.Img(sr, UiArt.Bar, Color.white, true);
            UiArt.Fill(bg); bg.rectTransform.offsetMin = new Vector2(0, 8); bg.rectTransform.offsetMax = new Vector2(0, -8);
            var area = UiArt.Node(sr, "fillArea");
            UiArt.Fill(area); area.offsetMin = new Vector2(5, 13); area.offsetMax = new Vector2(-5, -13);
            var fill = UiArt.Img(area, null, Color.white); fill.rectTransform.sizeDelta = Vector2.zero;
            var ha = UiArt.Node(sr, "handleArea"); UiArt.Fill(ha); ha.offsetMin = new Vector2(12, 0); ha.offsetMax = new Vector2(-12, 0);
            var handle = UiArt.Img(ha, UiArt.Diamond, Color.white);
            handle.rectTransform.sizeDelta = new Vector2(44, 10);
            handle.raycastTarget = true;
            Themed(() => { fill.color = UiArt.T.line; handle.color = UiArt.T.acc; });

            var s = sr.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.minValue = min; s.maxValue = max;
            s.direction = Slider.Direction.LeftToRight;
            s.navigation = new Navigation { mode = Navigation.Mode.None };
            bool silent = false;
            s.onValueChanged.AddListener(v =>
            {
                if (silent) return;
                set(v);
                val.text = fmt(get());
                if (clickSound) Sfx.PlayNow("click", 1f, -4f);
            });
            refresh.Add(() => { silent = true; s.value = get(); val.text = fmt(get()); silent = false; });
            y += 72f;
        }

        void ToggleRow(Transform panel, ref float y, string label, Func<bool> get, Action<bool> set)
        {
            Label(panel, label, y);
            var box = UiArt.Put(UiArt.Img(panel, UiArt.Bar, Color.white, true), PW - IN - 88, y + 13, 88, 30);
            var on = UiArt.Img(box.transform, null, Color.white); UiArt.Fill(on, 6f);
            var knob = UiArt.At(UiArt.Img(box.transform, UiArt.Diamond, Color.white), 0, 0.5f, 0, 0, 46, 46);
            void Show()
            {
                bool v = get();
                knob.rectTransform.anchoredPosition = new Vector2(v ? 74 : 14, 0);
                on.enabled = v; on.color = UiArt.T.line;
                knob.color = v ? UiArt.T.acc : UiArt.T.dim;
            }
            UiArt.Click(box, () => { set(!get()); Show(); Sfx.PlayNow("click", 1.1f, -4f); });
            refresh.Add(Show);
            y += 72f;
        }

        void Button(Transform panel, string text, float x, float y, float w, bool primary, Action onClick)
        {
            var img = UiArt.Put(UiArt.Img(panel, UiArt.Btn, Color.white, true), x, y, w, 68);
            var t = UiArt.Text(img.transform, text, UiArt.BOLD, 24, Color.white, TextAlignmentOptions.Center);
            UiArt.Fill(t); t.rectTransform.offsetMin = new Vector2(0, 6);
            Themed(() => img.color = primary ? UiArt.T.acc : UiArt.T.b);
            UiArt.Click(img, onClick);
        }
    }
}
