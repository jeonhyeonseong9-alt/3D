using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ptc
{
    /// 보스 보상: 유물 카드 중 1장 고르기(기획서: 보스를 잡으면 유물 2개 중 1개, 고르지 않은 1개는 2스테이지 보스에서).
    /// 설정창과 같은 어두운 판 · 차분한 카드. 열려 있는 동안 게임은 멈춤. 클릭 또는 1 · 2 키.
    public class RelicPick : MonoBehaviour
    {
        static readonly Color BG = new Color(0.06f, 0.045f, 0.09f, 0.94f), CARD = new Color(0.2f, 0.17f, 0.27f, 1f);
        static readonly Color TXT = new Color(1f, 1f, 1f, 0.92f), DIM = new Color(1f, 1f, 1f, 0.55f);

        public bool IsOpen { get; private set; }
        GameMain m;
        CanvasGroup group;
        RectTransform panel;
        readonly List<GameObject> cards = new List<GameObject>();
        readonly List<string> ids = new List<string>();
        Action<string> done;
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

        /// 카드를 펼침. 고르면 done(id).
        public void Open(List<string> offer, Action<string> onPick)
        {
            foreach (var c in cards) Destroy(c);
            cards.Clear(); ids.Clear();
            ids.AddRange(offer);
            done = onPick;
            sub.text = offer.Count > 1 ? "고르지 않은 유물은 다음 스테이지 보스가 지니고 있습니다" : "";
            float w = 360f, gap = 40f;
            float x0 = (860f - (w * offer.Count + gap * (offer.Count - 1))) * 0.5f;
            for (int i = 0; i < offer.Count; i++) cards.Add(Card(offer[i], i, x0 + i * (w + gap), 150f, w));
            IsOpen = true;
            openT = 0f;
            m.player.inputEnabled = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            SetVisible(true);
            Tw.Run(this, 0.25f, k => { group.alpha = k; panel.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, k); }, null, 0f, true);
            Sfx.PlayNow("pickup", 0.8f, -4f);
        }

        GameObject Card(string id, int i, float x, float y, float w)
        {
            var info = Relics.LIST[id];
            var img = Img(panel, CARD);
            img.sprite = UiKit.Round(10); img.type = Image.Type.Sliced;
            Place(img.rectTransform, x, y, w, 300);
            var bar = Img(img.rectTransform, info.color);
            bar.raycastTarget = false;
            Place(bar.rectTransform, 0, 0, w, 4);
            var ic = Img(img.rectTransform, Color.white);
            ic.raycastTarget = false;
            ic.sprite = Relics.Icon(id); ic.preserveAspect = true;
            Place(ic.rectTransform, (w - 84) * 0.5f, 30, 84, 84);
            var ty = Lbl(img.rectTransform, $"{Relics.TYPE_NAME[info.type]} 유물", UiKit.F_BODY, 16, DIM, TextAnchor.MiddleCenter);
            Place(ty.rectTransform, 0, 128, w, 22);
            var nm = Lbl(img.rectTransform, info.name, UiKit.F_BOLD, 28, Color.Lerp(info.color, Color.white, 0.35f), TextAnchor.MiddleCenter);
            Place(nm.rectTransform, 0, 152, w, 38);
            var ds = Lbl(img.rectTransform, info.desc, UiKit.F_BODY, 17, TXT, TextAnchor.UpperCenter);
            ds.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(ds.rectTransform, 26, 200, w - 52, 80);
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

        public void Pick(int i)
        {
            if (!IsOpen || i < 0 || i >= ids.Count || openT < 0.3f) return;   // 열리자마자 잘못 눌리지 않게
            IsOpen = false;
            var id = ids[i];
            SetVisible(false);
            Sfx.PlayNow("click", 1.2f, -6f);
            if (m.state != "dead")
            {
                m.player.inputEnabled = true;
                if (!m.botOn) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            }
            done?.Invoke(id);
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
            }
            if (m.botOn && openT > 1.2f) Pick(0);   // 봇: 잠깐 보여 준 뒤 첫 카드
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
