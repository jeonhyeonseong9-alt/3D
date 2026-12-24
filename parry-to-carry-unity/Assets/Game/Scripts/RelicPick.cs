using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ptc
{
    /// 카드 고르기 창(보스 유물 · 출발 계열 · 상자 각인). 설정창과 같은 어두운 판 · 차분한 카드.
    /// 열려 있는 동안 게임은 멈춤. 클릭 또는 숫자 키. 잠긴 카드(준비 중)는 고를 수 없음.
    public class RelicPick : MonoBehaviour
    {
        static readonly Color BG = new Color(0.06f, 0.045f, 0.09f, 0.94f), CARD = new Color(0.2f, 0.17f, 0.27f, 1f);
        static readonly Color TXT = new Color(1f, 1f, 1f, 0.92f), DIM = new Color(1f, 1f, 1f, 0.55f);

        public class CardInfo { public string kind, name, desc, glyph, lockText; public Color color; public Sprite icon; public bool locked; }
        /// 카드 아래 한 줄짜리 고르기(출발 층 등): 「라벨  <  값  >」. step(-1 · +1)으로 바꾸고 value()로 다시 읽음.
        public class Stepper { public string label; public Func<string> value; public Action<int> step; public int row; }   // row: 몇째 줄

        public bool IsOpen { get; private set; }
        public int botPrefer = -1;   // 봇이 고를 카드(OpenCards마다 -1로 돌아감)
        GameMain m;
        CanvasGroup group;
        RectTransform panel;
        readonly List<GameObject> cards = new List<GameObject>();
        readonly List<CardInfo> infos = new List<CardInfo>();
        readonly List<(Text t, Stepper s)> stepTexts = new List<(Text, Stepper)>();
        Action<int> done;
        float openT;
        Text title, sub;

        public static RelicPick Create(GameMain gm)
        {
            var go = new GameObject("RelicPick");
            var p = go.AddComponent<RelicPick>();
            p.m = gm;
            p.Build();
            return p;
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 25;
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            group = gameObject.AddComponent<CanvasGroup>();
            var root = (RectTransform)transform;
            var veil = Img(root, new Color(0f, 0f, 0f, 0.5f));
            veil.rectTransform.anchorMin = Vector2.zero; veil.rectTransform.anchorMax = Vector2.one;
            veil.rectTransform.offsetMin = veil.rectTransform.offsetMax = Vector2.zero;
            panel = Img(root, BG).rectTransform;
            panel.sizeDelta = new Vector2(860, 500);
            title = Lbl(panel, "유물 하나를 고르세요", UiKit.F_DISP, 40, TXT, TextAnchor.MiddleCenter);
            Place(title.rectTransform, 0, 40, 860, 56);
            sub = Lbl(panel, "", UiKit.F_BODY, 19, DIM, TextAnchor.MiddleCenter);
            Place(sub.rectTransform, 0, 96, 860, 30);
            SetVisible(false);
        }

        const float CARD_H = 340f;   // 16:9 화면에서 설명 5줄까지

        /// 유물 카드를 펼침(보스 보상). 고르면 done(id).
        public void Open(List<string> offer, Action<string> onPick)
        {
            var cs = new List<CardInfo>();
            foreach (var id in offer)
            {
                var r = Relics.LIST[id];
                cs.Add(new CardInfo { kind = $"{Relics.TYPE_NAME[r.type]} 유물", name = r.name, desc = r.desc, color = r.color, icon = Relics.Icon(id) });
            }
            OpenCards("유물 하나를 고르세요", offer.Count > 1 ? "고르지 않은 유물은 다음 스테이지 보스가 지니고 있습니다" : "", cs, i => onPick(offer[i]));
        }

        /// 아무 카드나 펼침. 고르면 done(카드 번호).
        public void OpenCards(string head, string subText, List<CardInfo> offer, Action<int> onPick, List<Stepper> steppers = null)
        {
            foreach (var c in cards) Destroy(c);
            cards.Clear(); infos.Clear(); stepTexts.Clear();
            botPrefer = -1;
            infos.AddRange(offer);
            done = onPick;
            title.text = head;
            sub.text = subText;
            int n = offer.Count;
            float w = n >= 4 ? 300f : n == 3 ? 330f : 360f, gap = n >= 4 ? 26f : 36f;
            float pw = Mathf.Max(860f, w * n + gap * (n - 1) + 80f);
            int ns = steppers?.Count ?? 0, rows = 0;
            for (int i = 0; i < ns; i++) rows = Mathf.Max(rows, steppers[i].row + 1);
            panel.sizeDelta = new Vector2(pw, CARD_H + 200f + 70f * rows);
            Place(title.rectTransform, 0, 40, pw, 56);
            Place(sub.rectTransform, 0, 96, pw, 30);
            float x0 = (pw - (w * n + gap * (n - 1))) * 0.5f;
            for (int i = 0; i < n; i++) cards.Add(Card(offer[i], i, x0 + i * (w + gap), 150f, w));
            // 고르기 줄: 카드 아래 가운데에 나란히
            const float SW = 300f, SG = 40f;
            for (int r = 0; r < rows; r++)
            {
                var line = steppers.FindAll(s => s.row == r);
                float sx = (pw - (SW * line.Count + SG * Mathf.Max(line.Count - 1, 0))) * 0.5f;
                for (int i = 0; i < line.Count; i++) cards.Add(StepRow(line[i], sx + i * (SW + SG), 150f + CARD_H + 28f + 62f * r, SW));
            }
            IsOpen = true;
            openT = 0f;
            m.player.inputEnabled = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            SetVisible(true);
            Tw.Run(this, 0.25f, k => { if (!IsOpen) return;   // 켜질 때 멈칫하면 고른 뒤에도 이 연출이 남아 창이 다시 보였음
                group.alpha = k; panel.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, k); }, null, 0f, true);
            Sfx.PlayNow("pickup", 0.8f, -4f);
        }

        GameObject Card(CardInfo info, int i, float x, float y, float w)
        {
            var img = Img(panel, CARD);
            img.sprite = UiKit.Round(10); img.type = Image.Type.Sliced;
            Place(img.rectTransform, x, y, w, CARD_H);
            var bar = Img(img.rectTransform, info.color);
            bar.raycastTarget = false;
            Place(bar.rectTransform, 0, 0, w, 4);
            if (info.icon != null)
            {
                var ic = Img(img.rectTransform, Color.white);
                ic.raycastTarget = false;
                ic.sprite = info.icon; ic.preserveAspect = true;
                Place(ic.rectTransform, (w - 84) * 0.5f, 30, 84, 84);
            }
            else
            {
                // 아이콘이 없는 카드(계열 · 각인): 동그라미 안에 글자 하나
                var ring = Img(img.rectTransform, new Color(info.color.r, info.color.g, info.color.b, 0.18f));
                ring.raycastTarget = false; ring.sprite = UiKit.Round(42); ring.type = Image.Type.Sliced;
                Place(ring.rectTransform, (w - 84) * 0.5f, 30, 84, 84);
                var gl = Lbl(ring.rectTransform, info.glyph ?? "", UiKit.F_DISP, 38, Color.Lerp(info.color, Color.white, 0.3f), TextAnchor.MiddleCenter);
                Place(gl.rectTransform, 0, 0, 84, 84);
            }
            var ty = Lbl(img.rectTransform, info.kind, UiKit.F_BODY, 16, DIM, TextAnchor.MiddleCenter);
            Place(ty.rectTransform, 0, 128, w, 22);
            var nm = Lbl(img.rectTransform, info.name, UiKit.F_BOLD, 28, Color.Lerp(info.color, Color.white, 0.35f), TextAnchor.MiddleCenter);
            Place(nm.rectTransform, 0, 152, w, 38);
            var ds = Lbl(img.rectTransform, info.desc, UiKit.F_BODY, 17, TXT, TextAnchor.UpperCenter);
            ds.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(ds.rectTransform, 22, 200, w - 44, CARD_H - 210);
            if (info.locked)
            {
                // 잠긴 카드: 흐리게 + 아래에 「준비 중」
                var cg = img.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0.45f;
                var lk = Lbl(img.rectTransform, info.lockText ?? "준비 중", UiKit.F_BOLD, 16, DIM, TextAnchor.MiddleCenter);
                Place(lk.rectTransform, 0, CARD_H - 36, w, 24);
                return img.gameObject;
            }
            var key = Lbl(img.rectTransform, (i + 1).ToString(), UiKit.F_BOLD, 15, DIM, TextAnchor.MiddleLeft);
            Place(key.rectTransform, 14, 10, 30, 20);
            var b = img.gameObject.AddComponent<Button>();
            var cb = b.colors;
            cb.normalColor = new Color(0.68f, 0.68f, 0.68f);
            cb.highlightedColor = Color.white;   // 올리면 카드가 조금 밝아짐
            cb.selectedColor = new Color(0.68f, 0.68f, 0.68f);
            cb.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            cb.colorMultiplier = 1f;
            b.colors = cb;
            b.targetGraphic = img;
            b.onClick.AddListener(() => Pick(i));
            return img.gameObject;
        }

        GameObject StepRow(Stepper s, float x, float y, float w)
        {
            var row = new GameObject("step", typeof(RectTransform));
            row.transform.SetParent(panel, false);
            Place((RectTransform)row.transform, x, y, w, 44);
            var lb = Lbl(row.transform, s.label, UiKit.F_BODY, 19, DIM, TextAnchor.MiddleLeft);
            Place(lb.rectTransform, 0, 0, 100, 44);
            var val = Lbl(row.transform, s.value(), UiKit.F_BOLD, 24, TXT, TextAnchor.MiddleCenter);
            Place(val.rectTransform, 160, 0, 80, 44);
            StepBtn(row.transform, "<", 110, () => { s.step(-1); RefreshSteps(); });
            StepBtn(row.transform, ">", 246, () => { s.step(1); RefreshSteps(); });
            stepTexts.Add((val, s));
            return row;
        }

        void StepBtn(Transform parent, string txt, float x, Action onClick)
        {
            var img = Img(parent, Color.white);
            img.sprite = UiKit.Round(8); img.type = Image.Type.Sliced;
            Place(img.rectTransform, x, 0, 44, 44);
            var t = Lbl(img.rectTransform, txt, UiKit.F_BOLD, 22, TXT, TextAnchor.MiddleCenter);
            Place(t.rectTransform, 0, 0, 44, 44);
            var b = img.gameObject.AddComponent<Button>();
            var cb = b.colors;
            cb.normalColor = new Color(1f, 1f, 1f, 0.1f); cb.highlightedColor = new Color(1f, 1f, 1f, 0.22f); cb.selectedColor = new Color(1f, 1f, 1f, 0.1f);
            cb.pressedColor = new Color(1f, 1f, 1f, 0.32f); cb.colorMultiplier = 1f;
            b.colors = cb;
            b.targetGraphic = img;
            b.onClick.AddListener(() => { Sfx.PlayNow("click", 1.4f, -10f); onClick(); });
        }

        void RefreshSteps() { foreach (var (t, s) in stepTexts) t.text = s.value(); }

        public void Pick(int i)
        {
            if (!IsOpen || i < 0 || i >= infos.Count || infos[i].locked || openT < 0.3f) return;   // 열리자마자 잘못 눌리지 않게
            IsOpen = false;
            SetVisible(false);
            Sfx.PlayNow("click", 1.2f, -6f);
            if (m.state != "dead")
            {
                m.player.inputEnabled = true;
                if (!m.botOn) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            }
            done?.Invoke(i);
        }

        void Update()
        {
            if (!IsOpen) return;
            openT += Time.unscaledDeltaTime;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) Pick(0);
                else if (kb.digit2Key.wasPressedThisFrame) Pick(1);
                else if (kb.digit3Key.wasPressedThisFrame) Pick(2);
                else if (kb.digit4Key.wasPressedThisFrame) Pick(3);
            }
            if (m.botOn && openT > 1.2f) Pick(botPrefer >= 0 && botPrefer < infos.Count && !infos[botPrefer].locked ? botPrefer : infos.FindIndex(c => !c.locked));   // 봇: 잠깐 보여 준 뒤 정해 둔 카드 또는 고를 수 있는 첫 카드
        }

        void SetVisible(bool v)
        {
            group.alpha = v ? 1f : 0f;
            group.interactable = v;
            group.blocksRaycasts = v;
        }

        static Image Img(Transform parent, Color c)
        {
            var g = new GameObject("img", typeof(RectTransform), typeof(Image));
            g.transform.SetParent(parent, false);
            var i = g.GetComponent<Image>();
            i.color = c;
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
    }
}
