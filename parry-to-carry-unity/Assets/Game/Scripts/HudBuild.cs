using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ptc
{
    /// 전투 화면 짜기(사용자 2026-12-27). 왼쪽 위 체력 · 대시 · 패링과 오른쪽 위 층 · 남은 적 · 스택은 색유리,
    /// 보스 막대 · 미니맵 · 알림 · 쓰러짐 화면은 잉크 테두리 현판. 스테이지가 바뀌면 Retheme이 색을 갈아 끼움.
    public partial class Hud
    {
        readonly List<Image> hearts = new List<Image>(), heartFills = new List<Image>();
        readonly List<Image> stam = new List<Image>();
        readonly List<Image> relicSlots = new List<Image>(), relicIcons = new List<Image>();
        Image parryFill, flash, slowVeil, fade;
        TextMeshProUGUI floorText, leftText, linName, linNote, stackLabel, clickHint, bannerMain, bannerSub, deadStats, bossName, bossStun;
        Image linIcon;
        readonly Image[] gems = new Image[3], gemFills = new Image[3];
        readonly float[] gemPop = new float[3];
        int gemHave;
        CanvasGroup bannerGroup, deadGroup, bossGroup, hintGroup, vitals, info;
        RectTransform bossRoot, bossTick, finRoot;
        Image bossFill, bossTrail, bossBlood, finFill, finTime;
        readonly List<Action> retheme = new List<Action>();   // 스테이지 색이 바뀔 때 부를 것들
        bool themeSand;

        class Bar { public RectTransform r; public Image fill, trail, blood; public TextMeshProUGUI stun; }

        void Themed(Action a) { retheme.Add(a); a(); }
        void Retheme() { themeSand = Level.Sand; foreach (var a in retheme) a(); }

        public void Build(GameMain gm)
        {
            m = gm;
            UiArt.Setup(gameObject, 10);
            root = (RectTransform)transform;
            worldLayer = Rect("world", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            slowVeil = Img("slow", root, new Color(0.35f, 0.25f, 0.6f, 0f));
            Stretch(slowVeil.rectTransform);
            flash = Img("flash", root, new Color(1, 1, 1, 0));
            Stretch(flash.rectTransform);

            BuildVitals();
            BuildInfo();
            BuildHint();
            BuildMap();   // 오른쪽 아래: 미니맵(HudMap.cs)
            BuildBanner();
            BuildBoss();
            BuildFinisher();
            BuildDead();

            // 층을 옮길 때 화면을 덮는 검은 막
            fade = Img("fade", root, new Color(0.03f, 0.02f, 0.05f, 0f));
            Stretch(fade.rectTransform);
            themeSand = Level.Sand;
        }

        // ───────── 왼쪽 위: 깎은 유리 하트 + 대시 + 패링 준비 + 유물

        void BuildVitals()
        {
            var panel = Rect("vitals", root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -26), new Vector2(360, 230));
            panel.pivot = new Vector2(0, 1);
            vitals = panel.gameObject.AddComponent<CanvasGroup>();
            for (int i = 0; i < Player.MAX_HP / Player.HEART; i++)
            {
                var h = UiArt.Put(UiArt.Img(panel, UiArt.HeartEmpty, Color.white), i * 62, 0, 72, 64);
                var hf = UiArt.Img(h.transform, UiArt.Heart, Color.white);   // 채워진 부분: 반 칸이면 왼쪽 절반만
                hf.type = Image.Type.Filled; hf.fillMethod = Image.FillMethod.Horizontal; hf.fillOrigin = 0;
                Stretch(hf.rectTransform);
                hearts.Add(h); heartFills.Add(hf);
            }
            for (int i = 0; i < 2; i++) stam.Add(GlassBar(panel, 4 + i * 104, 72, 104, 28, G.C("8fdcff")));
            parryFill = GlassBar(panel, 4, 106, 208, 24, G.C("ffc65a"));
            var lb = UiArt.Put(UiArt.Text(panel, "패링", UiArt.BOLD, 19, Color.white, TextAlignmentOptions.Left, 3f), 220, 104, 70, 28);
            lb.color = G.C("ffe7b5");
            // 유물 칸: 열린 칸만 보임. 수정 파편은 다시 생기는 동안 흐리게.
            for (int i = 0; i < Relics.MAX_SLOTS; i++)
            {
                var s = UiArt.Put(UiArt.Img(panel, UiArt.Slot, Color.white), 4 + i * 60, 140, 54, 54);
                var ic = UiArt.Img(s.transform, null, Color.white);
                UiArt.Fill(ic, 10f);
                ic.preserveAspect = true;
                relicSlots.Add(s); relicIcons.Add(ic);
            }
        }

        static Image GlassBar(Transform parent, float x, float y, int w, int h, Color c)
        {
            var bg = UiArt.Put(UiArt.Img(parent, UiArt.GlassEmpty(w, h), Color.white), x, y, w, h);
            var f = UiArt.Img(bg.transform, UiArt.Glass(w, h), c);
            f.type = Image.Type.Filled; f.fillMethod = Image.FillMethod.Horizontal; f.fillOrigin = 0;
            Stretch(f.rectTransform);
            return f;
        }

        // ───────── 오른쪽 위: 유리판(층 · 남은 적) + 계열 문양 · 각인 수 + 스택 보석

        void BuildInfo()
        {
            var p = Rect("info", root, Vector2.one, Vector2.one, new Vector2(-28, -24), new Vector2(600, 240));
            p.pivot = Vector2.one;
            info = p.gameObject.AddComponent<CanvasGroup>();
            var pane = UiArt.At(UiArt.Img(p, null, Color.white), 1, 1, -150, -42, 300, 84);
            Themed(() => pane.sprite = UiArt.Panes(UiArt.T));
            floorText = UiArt.Put(UiArt.Text(pane.transform, "", UiArt.DISP, 38, Color.white, TextAlignmentOptions.Center, 4f), 4, 8, 104, 58);
            leftText = UiArt.Put(UiArt.Text(pane.transform, "", UiArt.BOLD, 26, Color.white, TextAlignmentOptions.Center, 3.5f), 110, 8, 184, 58);
            linIcon = UiArt.At(UiArt.Img(p, null, Color.white), 1, 1, -26, -112, 50, 50);
            linName = RightText(p, UiArt.BOLD, 25, -60, -112, 4f);
            for (int i = 0; i < 3; i++)
            {
                gems[i] = UiArt.At(UiArt.Img(p, UiArt.GemEmpty, Color.white), 1, 1, -24 - (2 - i) * 36, -158, 36, 40);
                gemFills[i] = UiArt.Img(gems[i].transform, UiArt.Gem, Color.white);
                Stretch(gemFills[i].rectTransform);
            }
            stackLabel = RightText(p, UiArt.BOLD, 22, -124, -158, 3.5f);
            linNote = RightText(p, UiArt.BOLD, 20, -8, -196, 3.2f);
            BuildRunes(p);
        }

        static TextMeshProUGUI RightText(Transform p, int font, float size, float x, float y, float ink) => UiArt.At(UiArt.Text(p, "", font, size, Color.white, TextAlignmentOptions.Right, ink), 1, 1, x - 250, y, 500, 34);

        /// 계열 문양 · 각인 수, 스택 보석(혈인 = 피로 물든, 태엽 = 정지, 유수검 = 파문, 메아리 = 공명파), 덧붙는 상태 한 줄
        void UpdateLineage()
        {
            var li = Lineage.Of(m.lineage);
            bool on = li != null;
            linIcon.enabled = on;
            int have = 0, max = 0; string label = "", note = "";
            if (on)
            {
                linIcon.sprite = UiArt.Emblem(m.lineage);
                string hex = ColorUtility.ToHtmlStringRGB(Color.Lerp(li.color, Color.white, 0.15f));
                linName.text = $"<color=#{hex}>{li.name}</color>  각인 {m.engr.Count}/{li.engr.Length}";
                if (m.lineage == Lineage.ECHO && m.Resonance) { label = li.resName; have = m.resCount; max = Echo.RES_EVERY; if (m.boss != null && !m.boss.dead && m.boss.echoMark > 0) note = $"새긴 울림 {m.boss.echoMark}/{Echo.MARK_MAX}"; }
                else if (m.Resonance) note = $"공명 {li.resName}";
                if (Rune.CanEdit) note = "<color=#ffe08a>Tab</color>  룬 바꾸기" + (note != "" ? "   " + note : "");
                if (m.lineage == Lineage.BLOOD)
                {
                    label = "피로 물든"; have = Blood.Maxed ? Blood.STACK_MAX : Blood.stacks; max = Blood.STACK_MAX;
                    if (Blood.uses > 0) label += Blood.Maxed ? $" ×{Blood.uses} 최대" : $" ×{Blood.uses}";
                }
                if (m.lineage == Lineage.CLOCK)
                {
                    if (m.Resonance && Clock.BackUsed) note += " (씀)";
                    label = Clock.Stopped ? $"정지 {Clock.stopT:0.0}" : Clock.CanStop ? "<color=#ffe08a>E</color>  정지" : "정지"; have = Clock.count; max = Clock.NEED;
                    if (Clock.wound > 0) note += $"   감김 +{Clock.wound * Clock.WOUND_DMG}";
                }
                if (m.lineage == Lineage.FLOW)
                {
                    label = Flow.ripple >= Flow.RIPPLE_MAX ? "<color=#8ff5e6>우클릭</color>  파문" : "파문"; have = Flow.ripple; max = Flow.RIPPLE_MAX;
                    if (Flow.on) note += "   <color=#8ff5e6>유수</color>" + (Flow.swell > 0 ? $" +{Flow.swell}" : "");
                    if (Flow.slash) note += "   <color=#e2fffb>흘려베기</color>";
                }
            }
            else if (Rune.On || m.InLobby)
            {
                linIcon.enabled = true; linIcon.sprite = UiArt.Emblem(Lineage.BASIC);
                linName.text = $"<color=#d8d0ff>기본 검</color>" + (Rune.On ? $"  룬 {Rune.owned.Count}" : "");
                if (Rune.CanEdit) note = "<color=#ffe08a>Tab</color>  룬 바꾸기";
            }
            else linName.text = "";
            stackLabel.text = label;
            linNote.text = note.Trim();
            linNote.rectTransform.anchoredPosition = new Vector2(linNote.rectTransform.anchoredPosition.x, max > 0 && Rune.On ? -248f : max > 0 || Rune.On ? -204f : -152f);
            runeRow.anchoredPosition = new Vector2(runeRow.anchoredPosition.x, max > 0 ? -204f : -162f);   // 스택 보석이 있으면 그 아래로
            for (int i = 0; i < 3; i++)
            {
                if (gems[i].gameObject.activeSelf != i < max) gems[i].gameObject.SetActive(i < max);
                gemFills[i].enabled = i < have;
                if (i < have && i >= gemHave) gemPop[i] = 1f;   // 새로 찬 칸은 잠깐 커짐
                if (on) gemFills[i].color = li.color;
            }
            gemHave = have;
        }

        // ───────── 아래: 조작 안내(누르는 키는 작은 현판)

        void BuildHint()
        {
            var r = Rect("hint", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 38), new Vector2(1000, 40));
            hintGroup = r.gameObject.AddComponent<CanvasGroup>();
            hintGroup.alpha = 0.8f;
            var keys = new[] { ("WASD", "이동"), ("좌클릭", "베기"), ("우클릭", "패링 · 길게 눌렀다 떼면 차징 패링"), ("Space", "회피"), ("Esc", "설정") };
            float x = 0f;
            foreach (var (k, what) in keys)
            {
                x = KeyCap(r, k, x, 0f) + 8f;
                var t = UiArt.Text(r, what, UiArt.BODY, 18, Color.white, TextAlignmentOptions.Left, 2.6f);
                float w = t.GetPreferredValues(what).x;
                UiArt.At(t, 0, 0.5f, x + w * 0.5f, 0, w, 30);
                x += w + 26f;
            }
            r.sizeDelta = new Vector2(x - 26f, 40);
            clickHint = UiArt.At(UiArt.Text(root, "화면을 클릭하면 시작합니다", UiArt.DISP, 38, UiArt.GOLD, TextAlignmentOptions.Center, 5f), 0.5f, 0.5f, 0, -170, 900, 60);
        }

        /// 키 모양 현판. 오른쪽 끝 x를 돌려줌
        float KeyCap(RectTransform r, string k, float x, float y, float size = 17f)
        {
            var t = UiArt.Text(r, k, UiArt.BOLD, size, Color.white, TextAlignmentOptions.Center);
            float w = Mathf.Max(t.GetPreferredValues(k).x + size * 1.5f, size * 2.1f), h = size * 2.1f;
            var b = UiArt.At(UiArt.Img(r, UiArt.Btn, Color.white, true), 0, 0.5f, x + w * 0.5f, y, w, h);
            b.pixelsPerUnitMultiplier = 1.7f;
            Themed(() => b.color = UiArt.T.b);
            t.transform.SetParent(b.transform, false);
            UiArt.Fill(t); t.rectTransform.offsetMin = new Vector2(0, 3);
            return x + w;
        }

        // ───────── 가운데: 짧은 알림(글자 + 마름모 줄)

        void BuildBanner()
        {
            var bn = Rect("banner", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 236), new Vector2(1200, 200));
            bannerGroup = bn.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;
            bannerMain = UiArt.At(UiArt.Text(bn, "", UiArt.DISP, 78, Color.white, TextAlignmentOptions.Center, 8f), 0.5f, 0.5f, 0, 30, 1600, 100);
            Rule(bn, 0.5f, 0.5f, 0, -34, 560);
            bannerSub = UiArt.At(UiArt.Text(bn, "", UiArt.BOLD, 26, Color.white, TextAlignmentOptions.Top, 4f), 0.5f, 0.5f, 0, -106, 980, 100);
            bannerSub.textWrappingMode = TextWrappingModes.Normal;
        }

        void Rule(Transform p, float ax, float ay, float x, float y, float w)
        {
            var (l, d, r) = UiArt.Divider(p, ax, ay, x, y, w);
            Themed(() => { l.color = r.color = UiArt.T.line; d.color = UiArt.T.acc; });
        }

        // ───────── 위 가운데: 보스 체력(이름 + 막대, 흰 마름모 = 2페이즈로 넘어가는 자리)

        void BuildBoss()
        {
            bossRoot = Rect("boss", root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(820, 120));
            bossRoot.pivot = new Vector2(0.5f, 1);
            bossGroup = bossRoot.gameObject.AddComponent<CanvasGroup>();
            bossName = UiArt.At(UiArt.Text(bossRoot, "", UiArt.DISP, 38, Color.white, TextAlignmentOptions.Center, 5f), 0.5f, 1, 0, -24, 820, 50);
            var frame = UiArt.At(UiArt.Img(bossRoot, UiArt.Bar, Color.white, true), 0.5f, 1, 0, -68, 800, 30);
            var bar = UiArt.Node(frame.transform, "bar");
            UiArt.Fill(bar, 5f);
            bossTrail = Strip(bar, new Color(1f, 0.95f, 0.9f, 1f));
            bossFill = Strip(bar, G.C("b06cff"));
            var hi = Img("hi", bar, new Color(1, 1, 1, 0.3f));   // 위쪽 밝은 줄: 납작한 두 톤
            hi.rectTransform.anchorMin = new Vector2(0, 0.62f); hi.rectTransform.anchorMax = Vector2.one; hi.rectTransform.offsetMin = hi.rectTransform.offsetMax = Vector2.zero;
            bossShine = hi.rectTransform;
            foreach (float x in new[] { -400f, 400f })
            {
                var d = UiArt.At(UiArt.Img(bossRoot, UiArt.Diamond, Color.white), 0.5f, 1, x, -68, 56, 56);
                Themed(() => d.color = UiArt.T.acc);
            }
            bossTick = UiArt.At(UiArt.Img(bar, UiArt.Diamond, Color.white), 0.6f, 0.5f, 0, 0, 26, 26).rectTransform;
            bossStun = UiArt.At(UiArt.Text(bossRoot, "어질어질", UiArt.DISP, 26, G.C("fff3a0"), TextAlignmentOptions.Center, 4f), 0.5f, 1, 0, -106, 300, 34);
            bossGroup.alpha = 0f;
        }
        RectTransform bossShine;

        static Image Strip(Transform parent, Color c)
        {
            var i = UiArt.Img(parent, WhiteSprite(), c);
            i.type = Image.Type.Filled; i.fillMethod = Image.FillMethod.Horizontal;
            Stretch(i.rectTransform);
            return i;
        }

        // ───────── 아래 가운데: 최종 공격 연타 게이지(금색) + 남은 시간(얇은 줄)

        void BuildFinisher()
        {
            finRoot = Rect("finisher", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 170), new Vector2(600, 100));
            UiArt.At(UiArt.Text(finRoot, "좌클릭 연타", UiArt.DISP, 34, UiArt.GOLD, TextAlignmentOptions.Center, 5f), 0.5f, 0.5f, 0, 34, 600, 44);
            var f = UiArt.At(UiArt.Img(finRoot, UiArt.Bar, Color.white, true), 0.5f, 0.5f, 0, -6, 600, 32);
            var inner = UiArt.Node(f.transform, "bar"); UiArt.Fill(inner, 5f);
            finFill = Strip(inner, Player.EMP_COL);
            var tb = UiArt.At(UiArt.Img(finRoot, UiArt.Bar, Color.white, true), 0.5f, 0.5f, 0, -34, 520, 14);
            tb.pixelsPerUnitMultiplier = 2f;
            var ti = UiArt.Node(tb.transform, "bar"); UiArt.Fill(ti, 4f);
            finTime = Strip(ti, new Color(1, 1, 1, 0.8f));
            foreach (float x in new[] { -300f, 300f })
            {
                var d = UiArt.At(UiArt.Img(finRoot, UiArt.Diamond, Color.white), 0.5f, 0.5f, x, -6, 54, 54);
                Themed(() => d.color = UiArt.T.acc);
            }
            finRoot.gameObject.SetActive(false);
        }

        // ───────── 쓰러짐

        TextMeshProUGUI againText;

        void BuildDead()
        {
            var dead = Img("dead", root, new Color(0.04f, 0.03f, 0.07f, 0.72f));
            Stretch(dead.rectTransform);
            deadGroup = dead.gameObject.AddComponent<CanvasGroup>();
            var plate = UiArt.At(UiArt.Img(dead.transform, null, Color.white, true), 0.5f, 0.5f, 0, 0, 760, 380);
            Themed(() => plate.sprite = UiArt.Plate(UiArt.T));
            var top = UiArt.At(UiArt.Img(plate.transform, UiArt.Diamond, Color.white), 0.5f, 1, 0, -7, 52, 52);
            Themed(() => top.color = UiArt.T.acc);
            UiArt.At(UiArt.Text(plate.transform, "쓰러졌다", UiArt.DISP, 88, G.C("ff7a86"), TextAlignmentOptions.Center, 9f), 0.5f, 0.5f, 0, 78, 700, 110);
            Rule(plate.transform, 0.5f, 0.5f, 0, 8, 520);
            deadStats = UiArt.At(UiArt.Text(plate.transform, "", UiArt.BOLD, 26, Color.white, TextAlignmentOptions.Center), 0.5f, 0.5f, 0, -38, 700, 40);
            Themed(() => deadStats.color = UiArt.T.tx);
            var row = Rect("again", plate.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -108), new Vector2(190, 50));
            float x = KeyCap(row, "R", 0f, 0f, 24f);
            againText = UiArt.At(UiArt.Text(row, "마을로", UiArt.BOLD, 28, UiArt.GOLD, TextAlignmentOptions.Left), 0, 0.5f, x + 84, 0, 140, 44);
            HideDead();
        }

        // ───────── 적 머리 위 체력 막대

        Bar MakeBar()
        {
            var r = Rect("hpbar", worldLayer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104, 17));
            var bg = UiArt.Img(r, UiArt.Bar, Color.white, true);
            bg.pixelsPerUnitMultiplier = 1.5f;
            Stretch(bg.rectTransform);
            var inner = UiArt.Node(r, "bar"); UiArt.Fill(inner, 3.5f);
            var trail = Strip(inner, new Color(0.98f, 0.96f, 1f, 1f));
            var fill = Strip(inner, G.C("ff5c78"));
            var stun = UiArt.At(UiArt.Text(r, "어질어질", UiArt.DISP, 22, G.C("fff3a0"), TextAlignmentOptions.Center, 3.5f), 0.5f, 0.5f, 0, 26, 200, 30);
            return new Bar { r = r, fill = fill, trail = trail, stun = stun, blood = BloodSeg(inner, 0f) };
        }
    }
}
