using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ptc
{
    /// 카드 고르기 창(보스 유물 · 시험용 출발 · 상자 룬 · 숙련도 각인). 모서리를 깎은 현판 카드가 던전 위에 바로 놓임.
    /// 열려 있는 동안 게임은 멈춤. 클릭 또는 숫자 키. 잠긴 카드(준비 중)는 고를 수 없음.
    public class RelicPick : MonoBehaviour
    {
        /// kind = 이름 아래 한 줄, emblem = 계열 문양(또는 "heal"), icon = 유물 그림
        public class CardInfo { public string kind, name, desc, emblem, lockText; public Color color; public Sprite icon; public bool locked; }
        /// 카드 아래 한 줄짜리 고르기(출발 층 등): 「라벨  ◀  값  ▶」. step(-1 · +1)으로 바꾸고 value()로 다시 읽음.
        public class Stepper { public string label; public Func<string> value; public Action<int> step; public int row; }   // row: 몇째 줄

        public bool IsOpen { get; private set; }
        public int botPrefer = -1;   // 봇이 고를 카드(OpenCards마다 -1로 돌아감)
        GameMain m;
        CanvasGroup group;
        RectTransform panel;
        readonly List<GameObject> cards = new List<GameObject>();
        readonly List<CardInfo> infos = new List<CardInfo>();
        readonly List<(TextMeshProUGUI t, Stepper s)> stepTexts = new List<(TextMeshProUGUI, Stepper)>();
        Action<int> done;
        float openT;
        TextMeshProUGUI title, sub;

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
            UiArt.Setup(gameObject, 25);
            gameObject.AddComponent<GraphicRaycaster>();
            group = gameObject.AddComponent<CanvasGroup>();
            var veil = UiArt.Img(transform, null, new Color(0.07f, 0.04f, 0.15f, 0.66f));
            veil.raycastTarget = true;
            UiArt.Fill(veil);
            panel = UiArt.At(UiArt.Node(transform, "panel"), 0.5f, 0.5f, 0, 0, 1920, 1080);
            title = UiArt.At(UiArt.Text(panel, "", UiArt.DISP, 70, Color.white, TextAlignmentOptions.Center, 8f), 0.5f, 1, 0, -96, 1400, 90);
            sub = UiArt.At(UiArt.Text(panel, "", UiArt.BOLD, 23, Color.white, TextAlignmentOptions.Center, 3.5f), 0.5f, 1, 0, -188, 1500, 34);
            SetVisible(false);
        }

        /// 화면이 옆으로 길거나 좁아도 다 들어오게 줄이는 배율
        float Fit { get { var r = ((RectTransform)transform).rect; return Mathf.Min(1f, r.height / 1060f, r.width / wide); } }
        float wide = 1560f;   // 카드가 다 들어가는 데 필요한 폭

        const float CARD_W = 340f, CARD_H = 580f;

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
            title.text = head; title.color = UiArt.T.tx;
            sub.text = subText; sub.color = UiArt.T.dim;
            var rule = UiArt.Divider(panel, 0.5f, 1, 0, -152, 620);
            cards.Add(rule.l.gameObject); cards.Add(rule.d.gameObject); cards.Add(rule.r.gameObject);
            int n = offer.Count, rows = 0;
            foreach (var s in steppers ?? new List<Stepper>()) rows = Mathf.Max(rows, s.row + 1);
            float gap = n >= 4 ? 26f : 44f, y = rows > 0 ? 226f : 268f, x0 = 960f - (CARD_W * n + gap * (n - 1)) * 0.5f;
            wide = Mathf.Max(1560f, CARD_W * n + gap * (n - 1) + 60f);
            for (int i = 0; i < n; i++) cards.Add(Card(offer[i], i, x0 + i * (CARD_W + gap), y));
            // 고르기 줄: 카드 아래 가운데에 나란히
            const float SW = 330f, SG = 36f;
            for (int r = 0; r < rows; r++)
            {
                var line = steppers.FindAll(s => s.row == r);
                float sx = 960f - (SW * line.Count + SG * Mathf.Max(line.Count - 1, 0)) * 0.5f;
                for (int i = 0; i < line.Count; i++) cards.Add(StepRow(line[i], sx + i * (SW + SG), y + CARD_H + 46f + 66f * r, SW));
            }
            IsOpen = true;
            openT = 0f;
            m.player.inputEnabled = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            SetVisible(true);
            Tw.Run(this, 0.25f, k => { if (!IsOpen) return;   // 켜질 때 멈칫하면 고른 뒤에도 이 연출이 남아 창이 다시 보였음
                group.alpha = k; }, null, 0f, true);
            Sfx.PlayNow("pickup", 0.8f, -4f);
        }

        /// 카드 한 장. 바깥(누르는 자리)은 가만히 있고 안쪽 그림만 떠올라, 가장자리에서 떨리지 않음
        GameObject Card(CardInfo info, int i, float x, float y)
        {
            var th = UiArt.T;
            var hit = UiArt.Put(UiArt.Img(panel, null, Color.clear), x, y, CARD_W, CARD_H);
            hit.raycastTarget = true;
            var v = UiArt.Node(hit.transform, "view"); UiArt.Fill(v);
            UiArt.Fill(UiArt.Img(v, UiArt.Card(th), Color.white, true));
            UiArt.Put(UiArt.Img(v, UiArt.Head((int)CARD_W), Color.Lerp(info.color, G.C("2a1450"), 0.42f)), 0, 0, CARD_W, 258);
            var line = UiArt.Img(v, UiArt.CardLine(2.5f), th.line, true); UiArt.Fill(line);
            var gold = UiArt.Img(v, UiArt.CardLine(5f), UiArt.GOLD, true); UiArt.Fill(gold);
            if (info.icon != null)
            {
                var ic = UiArt.Put(UiArt.Img(v, info.icon, Color.white), (CARD_W - 136) * 0.5f, 46, 136, 136);
                ic.preserveAspect = true;
            }
            else UiArt.Put(UiArt.Img(v, UiArt.Emblem(info.emblem), Color.white), (CARD_W - 156) * 0.5f, 34, 156, 156);
            UiArt.Put(UiArt.Text(v, info.name, UiArt.DISP, 50, Color.Lerp(info.color, Color.white, 0.12f), TextAlignmentOptions.Center, 6f), 0, 262, CARD_W, 60);
            UiArt.Put(UiArt.Text(v, info.kind, UiArt.BOLD, 20, th.tx, TextAlignmentOptions.Center), 0, 322, CARD_W, 30);
            var ln = UiArt.Put(UiArt.Img(v, null, th.line), 52, 366, CARD_W - 104, 2.5f);
            UiArt.At(UiArt.Img(ln.transform, UiArt.Diamond, info.color), 0.5f, 0.5f, 0, 0, 24, 24);
            var ds = UiArt.Put(UiArt.Text(v, info.desc, UiArt.BODY, 20, th.dim, TextAlignmentOptions.Top), 30, 386, CARD_W - 60, CARD_H - 386 - 36);
            ds.textWrappingMode = TextWrappingModes.Normal;
            ds.enableAutoSizing = true; ds.fontSizeMin = 16; ds.fontSizeMax = 20; ds.lineSpacing = 12f;
            var key = UiArt.At(UiArt.Img(v, UiArt.Diamond, th.b), 0.5f, 0, 0, 14, 72, 72);
            UiArt.Fill(UiArt.Text(key.transform, (i + 1).ToString(), UiArt.DISP, 27, Color.white, TextAlignmentOptions.Center));
            if (info.locked)
            {
                // 잠긴 카드: 흐리게 + 번호 대신 「준비 중」
                gold.enabled = false; key.gameObject.SetActive(false);
                UiArt.At(UiArt.Text(v, info.lockText ?? "준비 중", UiArt.BOLD, 20, th.dim, TextAlignmentOptions.Center), 0.5f, 0, 0, 40, CARD_W, 30);
                hit.gameObject.AddComponent<CanvasGroup>().alpha = 0.45f;
                return hit.gameObject;
            }
            var h = hit.gameObject.AddComponent<CardHover>();
            h.view = v; h.gold = gold; h.key = key; h.off = th.b; h.on = th.acc; h.click = () => Pick(i);
            return hit.gameObject;
        }

        /// 마우스를 올린 카드: 살짝 떠오르고 금색 줄 + 번호 마름모가 밝아짐
        class CardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
        {
            public RectTransform view; public Image gold, key; public Color off, on; public Action click;
            bool over; float k;
            void Start() => Show();
            public void OnPointerEnter(PointerEventData e) { over = true; Sfx.PlayNow("click", 1.6f, -16f); }
            public void OnPointerExit(PointerEventData e) => over = false;
            public void OnPointerClick(PointerEventData e) => click?.Invoke();
            void Update()
            {
                float to = over ? 1f : 0f;
                if (k == to) return;
                k = Mathf.MoveTowards(k, to, Time.unscaledDeltaTime * 9f);
                Show();
            }
            void Show()
            {
                view.anchoredPosition = new Vector2(0f, 16f * k);
                gold.color = new Color(UiArt.GOLD.r, UiArt.GOLD.g, UiArt.GOLD.b, k);
                key.color = Color.Lerp(off, on, k);
            }
        }

        GameObject StepRow(Stepper s, float x, float y, float w)
        {
            var row = UiArt.Put(UiArt.Node(panel, "step"), x, y, w, 50);
            UiArt.Put(UiArt.Text(row, s.label, UiArt.BOLD, 22, UiArt.T.dim, TextAlignmentOptions.Right, 3f), 0, 0, 100, 50);
            var val = UiArt.Put(UiArt.Text(row, s.value(), UiArt.DISP, 27, UiArt.T.tx, TextAlignmentOptions.Center, 4f), 168, 0, 106, 50);
            StepBtn(row, true, 116, () => { s.step(-1); RefreshSteps(); });
            StepBtn(row, false, 276, () => { s.step(1); RefreshSteps(); });
            stepTexts.Add((val, s));
            return row.gameObject;
        }

        void StepBtn(Transform parent, bool left, float x, Action onClick)
        {
            var img = UiArt.Put(UiArt.Img(parent, UiArt.Btn, UiArt.T.b, true), x, 0, 50, 52);
            img.pixelsPerUnitMultiplier = 1.4f;
            var a = UiArt.At(UiArt.Img(img.transform, UiArt.Arrow, Color.white), 0.5f, 0.5f, 0, 3, 24, 24);
            if (left) a.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            UiArt.Click(img, () => { Sfx.PlayNow("click", 1.4f, -10f); onClick(); });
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
            if (!IsOpen || m.menu.IsOpen) return;   // 설정창이 위에 있으면 기다림(숫자 키로 잘못 고르지 않게)
            if (!m.botOn && Cursor.lockState != CursorLockMode.None) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }   // 카드 창에서는 마우스가 늘 보임
            openT += Time.unscaledDeltaTime;
            panel.localScale = Vector3.one * Fit * Mathf.Lerp(0.97f, 1f, openT / 0.25f);   // 창 크기는 켠 첫 순간에 아직 안 정해져 있어 매번 다시 잼
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) Pick(0);
                else if (kb.digit2Key.wasPressedThisFrame) Pick(1);
                else if (kb.digit3Key.wasPressedThisFrame) Pick(2);
                else if (kb.digit4Key.wasPressedThisFrame) Pick(3);
                else if (kb.digit5Key.wasPressedThisFrame) Pick(4);
            }
            if (m.botOn && openT > 1.2f) Pick(botPrefer >= 0 && botPrefer < infos.Count && !infos[botPrefer].locked ? botPrefer : infos.FindIndex(c => !c.locked));   // 봇: 잠깐 보여 준 뒤 정해 둔 카드 또는 고를 수 있는 첫 카드
        }

        void SetVisible(bool v)
        {
            group.alpha = v ? 1f : 0f;
            group.interactable = v;
            group.blocksRaycasts = v;
        }
    }
}
