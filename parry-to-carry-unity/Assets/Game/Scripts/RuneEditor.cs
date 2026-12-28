using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ptc
{
    /// 룬 줄 편집창(Tab, 전투 밖에서만). 위 = 6칸 줄과 「무엇이 일어나는지」 한 문장, 아래 = 가진 룬.
    /// 누르면 첫 빈칸에 들어가고, 줄의 룬을 누르면 빠짐. 끌어서 원하는 칸에 놓거나 두 칸을 서로 바꿀 수 있음. 여는 동안 게임은 멈춤.
    public class RuneEditor : MonoBehaviour
    {
        public bool IsOpen { get; private set; }
        public bool Busy => IsOpen || closed == Time.frameCount;   // 닫은 그 프레임의 Esc · Tab이 다른 창을 열지 않게
        int closed = -1;
        GameMain m;
        CanvasGroup group;
        RectTransform panel, content;
        TextMeshProUGUI tell, why, descName, desc;
        Image ghost;
        string fresh;   // 방금 얻은 룬(금색 줄)
        float openT;
        readonly RectTransform[] slots = new RectTransform[Rune.SLOTS];

        const float W = 1240f, H = 850f, SLOT = 128f, GAP = 44f, TILE = 84f;

        public static RuneEditor Create(GameMain gm)
        {
            var e = new GameObject("RuneEditor").AddComponent<RuneEditor>();
            e.m = gm; e.Build();
            return e;
        }

        void Build()
        {
            UiArt.Setup(gameObject, 26);
            gameObject.AddComponent<GraphicRaycaster>();
            group = gameObject.AddComponent<CanvasGroup>();
            var veil = UiArt.Img(transform, null, new Color(0.07f, 0.04f, 0.15f, 0.7f)); veil.raycastTarget = true; UiArt.Fill(veil);
            panel = UiArt.At(UiArt.Node(transform, "panel"), 0.5f, 0.5f, 0, 0, W, H);
            Show(false);
        }

        // ───────── 열기 · 닫기

        /// got = 방금 얻은 룬(표시용)
        public void Open(string got = null)
        {
            if (IsOpen || !Rune.On) return;
            IsOpen = true; fresh = got; openT = 0f;
            m.player.inputEnabled = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            Redraw(); Show(true);
            Sfx.PlayNow("pickup", 0.9f, -8f);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false; closed = Time.frameCount;
            Show(false);
            if (m.state != "dead") { m.player.inputEnabled = true; Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            Sfx.PlayNow("click", 1.2f, -6f);
        }

        void Show(bool v) { group.alpha = v ? 1f : 0f; group.interactable = group.blocksRaycasts = v; }

        void Update()
        {
            if (!IsOpen || m.menu.IsOpen) return;
            if (Cursor.lockState != CursorLockMode.None) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            var r = ((RectTransform)transform).rect;
            openT += Time.unscaledDeltaTime;
            panel.localScale = Vector3.one * Mathf.Min(1f, r.height / (H + 40f), r.width / (W + 60f)) * Mathf.Lerp(0.97f, 1f, openT / 0.2f);
            var kb = Keyboard.current;
            if (kb != null && openT > 0.1f && (kb.tabKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) Close();
        }

        // ───────── 그리기(바뀔 때마다 다시)

        void Redraw()
        {
            if (content) Destroy(content.gameObject);
            var th = UiArt.T;
            content = UiArt.Node(panel, "content"); UiArt.Fill(content);
            var plate = UiArt.Img(content, UiArt.Plate(th), Color.white, true); UiArt.Fill(plate);
            UiArt.At(UiArt.Img(content, UiArt.Diamond, th.acc), 0.5f, 1, 0, -7, 56, 56);
            UiArt.Put(UiArt.Text(content, "룬 조합", UiArt.DISP, 52, th.tx, TextAlignmentOptions.Center, 6f), 0, 34, W, 66);
            UiArt.Divider(content, 0.5f, 1, 0, -118, 640);

            // 줄 6칸: 작동하는 칸끼리 금색 줄로 이어짐
            float x0 = (W - SLOT * 6 - GAP * 5) * 0.5f, y0 = 152f;
            int last = -1; for (int i = 0; i < Rune.SLOTS; i++) if (Rune.now.good[i]) last = i;
            for (int i = 0; i < Rune.SLOTS - 1; i++)
                UiArt.Put(UiArt.Img(content, UiArt.Rule, i < last ? UiArt.GOLD : G.A(th.line, 0.35f), true), x0 + SLOT + i * (SLOT + GAP) + 2, y0 + SLOT * 0.5f - 5, GAP - 4, 10);
            for (int i = 0; i < Rune.SLOTS; i++)
            {
                string id = Rune.line[i]; bool ok = Rune.now.good[i];
                var s = Tile(content, id, x0 + i * (SLOT + GAP), y0, SLOT, id != null && !ok ? 0.45f : 1f, id != null && id == fresh);
                slots[i] = s.rectTransform;
                UiArt.Put(UiArt.Text(content, id != null ? Rune.LIST[id].name : (i + 1).ToString(), UiArt.BOLD, 22, id == null ? G.A(th.dim, 0.5f) : ok ? th.tx : th.dim, TextAlignmentOptions.Center), x0 + i * (SLOT + GAP) - 20, y0 + SLOT + 6, SLOT + 40, 30);
                if (id != null) { int n = i; Hook(s, id, i, () => { Rune.line[n] = null; Changed(); }); }
            }

            // 한 문장 풀이 + 막힌 까닭
            tell = UiArt.Put(UiArt.Text(content, Rune.now.Works ? Rune.Tell(Rune.now) : "아직 작동하지 않습니다", UiArt.BOLD, 26, Rune.now.Works ? UiArt.GOLD : th.dim, TextAlignmentOptions.Center), 60, y0 + SLOT + 48, W - 120, 36);
            tell.enableAutoSizing = true; tell.fontSizeMin = 18; tell.fontSizeMax = 26;
            why = UiArt.Put(UiArt.Text(content, Rune.now.why, UiArt.BOLD, 21, G.C("ff9f8a"), TextAlignmentOptions.Center), 60, y0 + SLOT + 84, W - 120, 30);

            // 가진 룬: 종류마다 한 묶음
            float gy = 418f; float gx = 70f;
            for (int k = 0; k < 4; k++)
            {
                float cx = gx + k * 282f;
                UiArt.Put(UiArt.Text(content, Rune.KIND_NAME[k], UiArt.BOLD, 25, th.tx, TextAlignmentOptions.Left), cx, gy, 200, 34);
                UiArt.Put(UiArt.Img(content, null, G.A(th.line, 0.4f)), cx, gy + 38, 254, 2);
                int n = 0;
                foreach (var id in Rune.ORDER)
                {
                    if ((int)Rune.LIST[id].kind != k || !Rune.owned.Contains(id)) continue;
                    int left = Rune.Left(id); string rid = id; float tx = cx + n * (TILE + 1f);
                    var t = Tile(content, id, tx, gy + 54, TILE, left > 0 ? 1f : 0.28f, id == fresh && left > 0);
                    if (left > 1) UiArt.Put(UiArt.Text(content, "×" + left, UiArt.DISP, 22, Color.white, TextAlignmentOptions.Right, 4f), tx, gy + 54 + TILE - 28, TILE - 4, 28);
                    var nm = UiArt.Put(UiArt.Text(content, Rune.LIST[id].name, UiArt.BOLD, 18, th.dim, TextAlignmentOptions.Center), tx - 8, gy + 54 + TILE + 4, TILE + 16, 26);
                    nm.enableAutoSizing = true; nm.fontSizeMin = 13; nm.fontSizeMax = 18;
                    Hook(t, id, -1, left > 0 ? () => { for (int i = 0; i < Rune.SLOTS; i++) if (Rune.line[i] == null) { Rune.line[i] = rid; Changed(); return; } Sfx.PlayNow("nope", 1f, -6f); } : (System.Action)null);
                    n++;
                }
                if (n == 0) UiArt.Put(UiArt.Text(content, "아직 없음", UiArt.BODY, 19, G.A(th.dim, 0.6f), TextAlignmentOptions.Left), cx, gy + 80, 200, 30);
            }

            // 설명
            var box = UiArt.Put(UiArt.Img(content, UiArt.Bar, Color.white, true), 70, 616, W - 140, 96); box.pixelsPerUnitMultiplier = 0.8f;
            descName = UiArt.Put(UiArt.Text(content, "", UiArt.DISP, 28, Color.white, TextAlignmentOptions.Left, 3f), 98, 622, 190, 84);
            desc = UiArt.Put(UiArt.Text(content, "", UiArt.BODY, 21, th.dim, TextAlignmentOptions.Left), 290, 622, W - 390, 84); desc.textWrappingMode = TextWrappingModes.Normal;
            Tip(fresh);

            float by = 738f;
            Btn("추천 배치", 70, by, 200, false, () => { Rune.AutoArrange(); Changed(); });
            Btn("비우기", 288, by, 160, false, () => { for (int i = 0; i < Rune.SLOTS; i++) Rune.line[i] = null; Changed(); });
            Btn("완료  Tab", W - 70 - 240, by, 240, true, Close);
            UiArt.Put(UiArt.Text(content, "누르면 끼우고 빼기  ·  끌어서 자리 바꾸기", UiArt.BODY, 19, G.A(th.dim, 0.8f), TextAlignmentOptions.Center), 460, by + 18, 460, 30);

            ghost = UiArt.At(UiArt.Img(content, null, new Color(1, 1, 1, 0.9f)), 0.5f, 0.5f, 0, 0, 104, 104); ghost.enabled = false;
        }

        void Tip(string id)
        {
            descName.text = id == null ? "" : Rune.LIST[id].name; desc.text = id == null ? "룬에 마우스를 올리면 설명이 나옵니다" : (id == fresh ? "새로 얻음 · " : "") + Rune.LIST[id].desc;
            UiArt.Put(desc, id == null ? 98 : 290, 622, id == null ? W - 196 : W - 390, 84); desc.alignment = id == null ? TextAlignmentOptions.Center : TextAlignmentOptions.Left;
            if (id != null) descName.color = Rune.LIST[id].color;
        }

        void Btn(string text, float x, float y, float w, bool main, System.Action go)
        {
            var img = UiArt.Put(UiArt.Img(content, UiArt.Btn, main ? UiArt.T.acc : UiArt.T.b, true), x, y, w, 64);
            var t = UiArt.Text(img.transform, text, UiArt.BOLD, 23, Color.white, TextAlignmentOptions.Center); UiArt.Fill(t); t.rectTransform.offsetMin = new Vector2(0, 6);
            UiArt.Click(img, () => { Sfx.PlayNow("click", 1.3f, -8f); go(); });
        }

        /// 룬 한 칸: 종류 색 테두리 판 + 문양
        public static Image Tile(Transform parent, string id, float x, float y, float size, float a, bool gold)
        {
            var s = UiArt.Put(UiArt.Img(parent, UiArt.RuneSlot, id == null ? G.C("2a2148") : Color.Lerp(Rune.LIST[id].color, G.C("2a1450"), 0.62f)), x, y, size, size);
            if (gold) UiArt.Fill(UiArt.Img(s.transform, UiArt.RuneRing, UiArt.GOLD), -size * 0.06f);
            if (id != null) UiArt.Fill(UiArt.Img(s.transform, UiArt.RuneIcon(id), Color.white), size * 0.14f);
            if (a < 1f) s.gameObject.AddComponent<CanvasGroup>().alpha = a;
            return s;
        }

        void Changed() { Rune.Refresh(); Sfx.PlayNow("click", Rune.now.Works ? 1.7f : 1.2f, -8f); Redraw(); }

        // ───────── 누르기 · 끌기

        void Hook(Image img, string id, int from, System.Action click)
        {
            img.raycastTarget = true;
            var g = img.gameObject.AddComponent<Grab>(); g.ed = this; g.id = id; g.from = from; g.click = click;
        }

        int SlotAt(Vector2 screen) { for (int i = 0; i < Rune.SLOTS; i++) if (slots[i] && RectTransformUtility.RectangleContainsScreenPoint(slots[i], screen, null)) return i; return -1; }

        /// from(-1 = 가방)에서 to(-1 = 줄 밖)로
        void Drop(string id, int from, int to)
        {
            if (to == from) return;
            if (from >= 0) { string old = to >= 0 ? Rune.line[to] : null; Rune.line[from] = old; if (to >= 0) Rune.line[to] = id; }
            else if (to >= 0) Rune.line[to] = id;
            Changed();
        }

        class Grab : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            public RuneEditor ed; public string id; public int from; public System.Action click;
            bool drag;
            public void OnPointerEnter(PointerEventData e) => ed.Tip(id);
            public void OnPointerClick(PointerEventData e) { if (!drag) click?.Invoke(); }
            public void OnBeginDrag(PointerEventData e) { if (click == null) return; drag = true; ed.ghost.sprite = UiArt.RuneIcon(id); ed.ghost.enabled = true; ed.ghost.transform.position = e.position; }
            public void OnDrag(PointerEventData e) { if (drag) ed.ghost.transform.position = e.position; }
            public void OnEndDrag(PointerEventData e) { if (!drag) return; drag = false; ed.ghost.enabled = false; ed.Drop(id, from, ed.SlotAt(e.position)); }
        }
    }

    public static partial class UiArt
    {
        /// 룬 칸(색을 입혀 씀) · 새 룬 테두리
        public static Sprite RuneSlot => Bake("runeslot", 128, 128, 1.5f, 0f, () => new[] { F(Cham(5, 5, 118, 118, 26), Color.white, 7f), S(Cham(15, 15, 98, 98, 20), new Color(1f, 1f, 1f, 0.55f), 2.5f) });
        public static Sprite RuneRing => Bake("runering", 128, 128, 1.5f, 0f, () => new[] { S(Cham(5, 5, 118, 118, 26), Color.white, 6f) });
    }
}
