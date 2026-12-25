using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ptc
{
    /// 화면 표시(uGUI, 코드로 만듦). 차분한 표시만: 하트·스태미나·패링 준비, 적 체력 막대, 대미지 숫자, 짧은 안내.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class Hud : MonoBehaviour
    {
        public static Font F_BODY, F_BOLD, F_DISP;
        static readonly Color INK = G.C("16111f");
        GameMain m;
        RectTransform root, worldLayer;
        readonly List<Image> hearts = new List<Image>(), heartFills = new List<Image>();
        readonly List<Image> stam = new List<Image>();
        Image parryFill, flash, slowVeil;
        Text stat, lin, hint, clickHint, bannerMain, bannerSub;
        readonly List<Image> relicSlots = new List<Image>(), relicIcons = new List<Image>();
        CanvasGroup bannerGroup, deadGroup;
        Text deadStats;
        float flashA, flashDecay = 4f, bannerT = -1f, bannerHold;
        Color flashCol = Color.white;
        Sprite heartSprite;
        int shownHp = -1;
        float heartPop;

        readonly Image[] ripple = new Image[Flow.RIPPLE_MAX], rippleFill = new Image[Flow.RIPPLE_MAX];
        readonly float[] ripplePop = new float[Flow.RIPPLE_MAX];
        int rippleN;

        class Bar { public RectTransform r; public Image fill, trail, blood; public Text stun; }
        readonly Dictionary<Enemy, Bar> bars = new Dictionary<Enemy, Bar>();
        class Pop { public RectTransform r; public Text t; public Vector3 world; public float age, k; public Color c; }
        readonly List<Pop> pops = new List<Pop>();

        public void Build(GameMain gm)
        {
            m = gm;
            F_BODY = Resources.Load<Font>("Fonts/Pretendard-SemiBold");
            F_BOLD = Resources.Load<Font>("Fonts/Pretendard-ExtraBold");
            F_DISP = Resources.Load<Font>("Fonts/BlackHanSans-Regular");
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 0.5f;
            root = (RectTransform)transform;
            worldLayer = Rect("world", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            heartSprite = MakeHeart();

            slowVeil = Img("slow", root, new Color(0.35f, 0.25f, 0.6f, 0f));
            Stretch(slowVeil.rectTransform);
            flash = Img("flash", root, new Color(1, 1, 1, 0));
            Stretch(flash.rectTransform);

            // 왼쪽 위: 하트 + 스태미나 + 패링 준비
            var panel = Rect("vitals", root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -32), new Vector2(330, 112));
            panel.pivot = new Vector2(0, 1);
            for (int i = 0; i < Player.MAX_HP / Player.HEART; i++)
            {
                var h = Img("heart", panel, Color.white);
                h.sprite = heartSprite;
                var r = h.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(40, 40);
                r.anchoredPosition = new Vector2(22 + i * 48, -22);
                hearts.Add(h);
                h.color = new Color(0.25f, 0.2f, 0.32f, 0.9f);
                var hf = Img("heart_fill", r, G.C("ff5c78"));   // 채워진 부분: 반 칸이면 왼쪽 절반만
                hf.sprite = heartSprite;
                hf.type = Image.Type.Filled; hf.fillMethod = Image.FillMethod.Horizontal; hf.fillOrigin = 0;
                Stretch(hf.rectTransform);
                heartFills.Add(hf);
            }
            for (int i = 0; i < 2; i++)
            {
                var bg = Img("stam_bg", panel, new Color(0.08f, 0.06f, 0.12f, 0.75f));
                var r = bg.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 0.5f);
                r.sizeDelta = new Vector2(70, 9);
                r.anchoredPosition = new Vector2(2 + i * 76, -58);
                var f = Img("stam", r, G.C("9fd8ff"));
                Stretch(f.rectTransform);
                f.type = Image.Type.Filled; f.fillMethod = Image.FillMethod.Horizontal;
                f.sprite = WhiteSprite();
                stam.Add(f);
            }
            var plbl = Label(panel, "패링", 15, new Color(1, 1, 1, 0.7f), TextAnchor.MiddleLeft, F_BOLD);
            plbl.rectTransform.anchorMin = plbl.rectTransform.anchorMax = new Vector2(0, 1);
            plbl.rectTransform.pivot = new Vector2(0, 0.5f);
            plbl.rectTransform.sizeDelta = new Vector2(60, 20);
            plbl.rectTransform.anchoredPosition = new Vector2(2, -80);
            var pbg = Img("parry_bg", panel, new Color(0.08f, 0.06f, 0.12f, 0.75f));
            var pr = pbg.rectTransform;
            pr.anchorMin = pr.anchorMax = new Vector2(0, 1); pr.pivot = new Vector2(0, 0.5f);
            pr.sizeDelta = new Vector2(104, 6);
            pr.anchoredPosition = new Vector2(48, -80);
            parryFill = Img("parry", pr, G.C("ffd27a"));
            Stretch(parryFill.rectTransform);
            parryFill.type = Image.Type.Filled; parryFill.fillMethod = Image.FillMethod.Horizontal; parryFill.sprite = WhiteSprite();

            // 유물 칸: 패링 막대 아래. 열린 칸만 보이고, 빈 칸은 테두리만. 수정 파편은 다시 생기는 동안 흐리게.
            for (int i = 0; i < Relics.MAX_SLOTS; i++)
            {
                var sbg = Img("relic_slot", panel, new Color(0.08f, 0.06f, 0.12f, 0.75f));
                var r = sbg.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 0.5f);
                r.sizeDelta = new Vector2(34, 34);
                r.anchoredPosition = new Vector2(2 + i * 40, -110);
                var ol = sbg.gameObject.AddComponent<Outline>();
                ol.effectColor = new Color(1, 1, 1, 0.25f); ol.effectDistance = new Vector2(1, -1);
                var ic = Img("relic_icon", r, Color.white);
                Stretch(ic.rectTransform);
                ic.rectTransform.offsetMin = new Vector2(4, 4); ic.rectTransform.offsetMax = new Vector2(-4, -4);
                ic.preserveAspect = true;
                relicSlots.Add(sbg); relicIcons.Add(ic);
            }

            // 오른쪽 위: 기록
            stat = Label(root, "", 18, new Color(1, 1, 1, 0.75f), TextAnchor.UpperRight, F_BODY);
            var sr = stat.rectTransform;
            sr.anchorMin = sr.anchorMax = new Vector2(1, 1); sr.pivot = new Vector2(1, 1);
            sr.sizeDelta = new Vector2(600, 30); sr.anchoredPosition = new Vector2(-36, -34);
            // 그 아래: 계열 · 각인 수 · 공명 충전(차분한 한 줄)
            lin = Label(root, "", 16, new Color(1, 1, 1, 0.6f), TextAnchor.UpperRight, F_BODY);
            var lr = lin.rectTransform;
            lr.anchorMin = lr.anchorMax = new Vector2(1, 1); lr.pivot = new Vector2(1, 1);
            lr.sizeDelta = new Vector2(600, 26); lr.anchoredPosition = new Vector2(-36, -62);

            // 아래: 조작
            hint = Label(root, "WASD 이동     좌클릭 베기     우클릭 패링 (길게 눌렀다 떼면 차징 패링)     Space 구르기     Esc 설정",
                17, new Color(1, 1, 1, 0.5f), TextAnchor.LowerCenter, F_BODY);
            var hr = hint.rectTransform;
            hr.anchorMin = new Vector2(0, 0); hr.anchorMax = new Vector2(1, 0); hr.pivot = new Vector2(0.5f, 0);
            hr.sizeDelta = new Vector2(0, 30); hr.anchoredPosition = new Vector2(0, 24);
            clickHint = Label(root, "화면을 클릭하면 시작합니다", 26, new Color(1, 1, 1, 0.9f), TextAnchor.MiddleCenter, F_BOLD);
            clickHint.rectTransform.sizeDelta = new Vector2(800, 50);
            clickHint.rectTransform.anchoredPosition = new Vector2(0, -160);

            BuildMap();   // 오른쪽 아래: 미니맵(HudMap.cs)

            // 가운데: 짧은 알림(띠 없이 글자만)
            var bn = Rect("banner", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 230), new Vector2(1000, 140));
            bannerGroup = bn.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;
            bannerMain = Label(bn, "", 54, Color.white, TextAnchor.MiddleCenter, F_DISP);
            bannerMain.rectTransform.sizeDelta = new Vector2(1000, 80);
            bannerMain.rectTransform.anchoredPosition = new Vector2(0, 18);
            bannerSub = Label(bn, "", 20, new Color(1, 1, 1, 0.7f), TextAnchor.MiddleCenter, F_BODY);
            bannerSub.rectTransform.sizeDelta = new Vector2(1000, 30);
            bannerSub.rectTransform.anchoredPosition = new Vector2(0, -36);

            // 위 가운데: 보스 체력(이름 + 얇은 막대, 60% 눈금 = 2페이즈)
            bossRoot = Rect("boss", root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(720, 60));
            bossRoot.pivot = new Vector2(0.5f, 1);
            bossGroup = bossRoot.gameObject.AddComponent<CanvasGroup>();
            bossName = Label(bossRoot, "", 22, new Color(1, 1, 1, 0.92f), TextAnchor.MiddleCenter, F_BOLD);
            bossName.rectTransform.anchorMin = bossName.rectTransform.anchorMax = new Vector2(0.5f, 1);
            bossName.rectTransform.sizeDelta = new Vector2(720, 28); bossName.rectTransform.anchoredPosition = new Vector2(0, -14);
            var bb = Img("bg", bossRoot, new Color(0.08f, 0.06f, 0.12f, 0.85f));
            var bbr = bb.rectTransform;
            bbr.anchorMin = bbr.anchorMax = new Vector2(0.5f, 1); bbr.sizeDelta = new Vector2(720, 10); bbr.anchoredPosition = new Vector2(0, -38);
            bossTrail = Img("trail", bbr, new Color(1f, 0.95f, 0.9f, 0.9f));
            Stretch(bossTrail.rectTransform);
            bossTrail.type = Image.Type.Filled; bossTrail.fillMethod = Image.FillMethod.Horizontal; bossTrail.sprite = WhiteSprite();
            bossFill = Img("fill", bbr, G.C("b06cff"));
            Stretch(bossFill.rectTransform);
            bossFill.type = Image.Type.Filled; bossFill.fillMethod = Image.FillMethod.Horizontal; bossFill.sprite = WhiteSprite();
            var tick = Img("tick", bbr, new Color(1, 1, 1, 0.55f));
            tick.rectTransform.anchorMin = tick.rectTransform.anchorMax = new Vector2(0.6f, 0.5f);
            tick.rectTransform.sizeDelta = new Vector2(2, 16);
            bossTick = tick.rectTransform;
            bossStun = Label(bossRoot, "어질어질", 18, G.C("fff3a0"), TextAnchor.MiddleCenter, F_BOLD);
            bossStun.rectTransform.anchorMin = bossStun.rectTransform.anchorMax = new Vector2(0.5f, 1);
            bossStun.rectTransform.sizeDelta = new Vector2(200, 24); bossStun.rectTransform.anchoredPosition = new Vector2(0, -60);
            bossGroup.alpha = 0f;

            // 아래 가운데: 최종 공격 연타 게이지(금색) + 남은 시간(얇은 줄)
            finRoot = Rect("finisher", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(560, 70));
            finGroup = finRoot.gameObject.AddComponent<CanvasGroup>();
            var fl = Label(finRoot, "좌클릭 연타", 22, new Color(1, 1, 1, 0.9f), TextAnchor.MiddleCenter, F_BOLD);
            fl.rectTransform.sizeDelta = new Vector2(560, 28); fl.rectTransform.anchoredPosition = new Vector2(0, 22);
            var fb = Img("bg", finRoot, new Color(0.08f, 0.06f, 0.12f, 0.85f));
            fb.rectTransform.sizeDelta = new Vector2(560, 14); fb.rectTransform.anchoredPosition = new Vector2(0, -4);
            finFill = Img("fill", fb.rectTransform, Player.EMP_COL);
            Stretch(finFill.rectTransform);
            finFill.type = Image.Type.Filled; finFill.fillMethod = Image.FillMethod.Horizontal; finFill.sprite = WhiteSprite();
            var tb = Img("time_bg", finRoot, new Color(0.08f, 0.06f, 0.12f, 0.6f));
            tb.rectTransform.sizeDelta = new Vector2(560, 3); tb.rectTransform.anchoredPosition = new Vector2(0, -18);
            finTime = Img("time", tb.rectTransform, new Color(1, 1, 1, 0.55f));
            Stretch(finTime.rectTransform);
            finTime.type = Image.Type.Filled; finTime.fillMethod = Image.FillMethod.Horizontal; finTime.sprite = WhiteSprite();
            finRoot.gameObject.SetActive(false);

            // 쓰러짐
            var dead = Img("dead", root, new Color(0.04f, 0.03f, 0.07f, 0.72f));
            Stretch(dead.rectTransform);
            deadGroup = dead.gameObject.AddComponent<CanvasGroup>();
            var dt1 = Label(dead.rectTransform, "쓰러졌다", 72, G.C("ff8a8a"), TextAnchor.MiddleCenter, F_DISP);
            dt1.rectTransform.sizeDelta = new Vector2(900, 100); dt1.rectTransform.anchoredPosition = new Vector2(0, 60);
            deadStats = Label(dead.rectTransform, "", 22, new Color(1, 1, 1, 0.8f), TextAnchor.MiddleCenter, F_BODY);
            deadStats.rectTransform.sizeDelta = new Vector2(900, 40); deadStats.rectTransform.anchoredPosition = new Vector2(0, -10);
            var dt2 = Label(dead.rectTransform, "R  다시 시작", 24, Color.white, TextAnchor.MiddleCenter, F_BOLD);
            dt2.rectTransform.sizeDelta = new Vector2(900, 40); dt2.rectTransform.anchoredPosition = new Vector2(0, -70);
            HideDead();

            // 층을 옮길 때 화면을 덮는 검은 막
            fade = Img("fade", root, new Color(0.03f, 0.02f, 0.05f, 0f));
            Stretch(fade.rectTransform);
        }

        Image fade;
        RectTransform bossRoot;
        CanvasGroup bossGroup;
        Text bossName, bossStun;
        RectTransform bossTick;
        Image bossFill, bossTrail;
        Image bossBlood;
        RectTransform finRoot;
        CanvasGroup finGroup;
        Image finFill, finTime;

        public void ShowFinisher(bool on)
        {
            if (finRoot == null) return;
            finRoot.gameObject.SetActive(on);
            if (on) { finFill.fillAmount = 0f; finTime.fillAmount = 1f; }
        }

        public void SetFinisher(float gauge, float timeK)
        {
            finFill.fillAmount = gauge;
            finTime.fillAmount = Mathf.Clamp01(timeK);
            finFill.color = Color.Lerp(Player.EMP_COL, Color.white, gauge > 0.85f ? 0.4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 18f)) : 0f);
        }

        /// 보스 막대: 보스가 살아 있는 동안 위에 뜨고, 쓰러지면 천천히 사라짐
        void UpdateBossBar(float rd)
        {
            var b = m.boss;
            bool on = b != null && !b.dead && m.prepDone;
            bossGroup.alpha = Mathf.MoveTowards(bossGroup.alpha, on ? 1f : 0f, rd * (on ? 3f : 1.5f));
            if (b == null) return;
            bossName.text = b.Title;
            bossTick.anchorMin = bossTick.anchorMax = new Vector2(b.BarTick, 0.5f);
            bossFill.fillAmount = b.hpShown;
            if (!bossBlood) bossBlood = BloodSeg(bossFill.rectTransform.parent as RectTransform, 0f);
            SetBloodSeg(bossBlood, b);
            bossTrail.fillAmount = b.hpTrail;
            bossFill.color = b.phase2 ? b.BarCol2 : b.BarCol;
            bossStun.gameObject.SetActive(b.state == "groggy" || (b.stunVisible && b.stun > 0f));   // 최종 공격(쓰러짐) 동안에도 표시
        }

        public void Fade(float to, float dur, System.Action done = null)
        {
            float from = fade.color.a;
            Tw.Run(this, dur, k => fade.color = new Color(0.03f, 0.02f, 0.05f, Mathf.Lerp(from, to, k)), done, 0f, true);
        }

        // 혈인: 체력 막대 끝에 쌓인 혈흔만큼 진홍색 칸(회전베기로 터지면 그만큼 깎임). 체력보다 많으면 끝까지.
        Image BloodSeg(RectTransform bar, float pad)
        {
            var i = Img("blood", bar, Blood.BAR);
            i.sprite = WhiteSprite();
            i.rectTransform.pivot = new Vector2(0f, 0.5f);
            i.rectTransform.offsetMin = new Vector2(pad, pad); i.rectTransform.offsetMax = new Vector2(-pad, -pad);
            i.gameObject.SetActive(false);
            return i;
        }

        static void SetBloodSeg(Image seg, Enemy e)
        {
            bool on = e.blood > 0 && !e.dead && e.maxHp > 0;
            if (seg.gameObject.activeSelf != on) seg.gameObject.SetActive(on);
            if (!on) return;
            float x1 = Mathf.Clamp01(e.hpShown), x0 = Mathf.Clamp01(x1 - (float)e.blood / e.maxHp);
            var r = seg.rectTransform;
            var p = r.offsetMin; var q = r.offsetMax;
            r.anchorMin = new Vector2(x0, 0f); r.anchorMax = new Vector2(x1, 1f);
            r.offsetMin = new Vector2(0f, p.y); r.offsetMax = new Vector2(0f, q.y);
            seg.color = e.blood >= e.hp ? Blood.BAR_KILL : Blood.BAR;   // 터지면 쓰러뜨릴 만큼 쌓였으면 옅은 분홍
        }

        // ───────── 만들기 도우미

        static Sprite _white;
        static Sprite WhiteSprite()
        {
            if (_white) return _white;
            var tex = new Texture2D(4, 4);
            var px = new Color[16]; for (int i = 0; i < 16; i++) px[i] = Color.white;
            tex.SetPixels(px); tex.Apply();
            _white = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            return _white;
        }

        static Sprite MakeHeart()
        {
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int inside = 0, edge = 0;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                        {
                            float u = ((x + (sx + 0.5f) / 3f) / N - 0.5f) * 2.7f;
                            float v = ((y + (sy + 0.5f) / 3f) / N - 0.47f) * 2.7f;
                            float a = u * u + v * v - 1f;
                            float f = a * a * a - u * u * v * v * v;
                            if (f <= 0f) inside++;
                            // 테두리: 조금 더 큰 하트
                            float u2 = u * 0.86f, v2 = (v + 0.05f) * 0.86f;
                            float a2 = u2 * u2 + v2 * v2 - 1f;
                            if (a2 * a2 * a2 - u2 * u2 * v2 * v2 * v2 <= 0f) edge++;
                        }
                    float fin = inside / 9f, ed = edge / 9f;
                    var c = Color.Lerp(new Color(INK.r, INK.g, INK.b, ed), Color.white, fin);
                    c.a = Mathf.Max(ed, fin);
                    px[y * N + x] = c;
                }
            tex.SetPixels(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
        }

        static RectTransform Rect(string n, Transform parent, Vector2 amin, Vector2 amax, Vector2 pos, Vector2 size)
        {
            var g = new GameObject(n, typeof(RectTransform));
            var r = (RectTransform)g.transform;
            r.SetParent(parent, false);
            r.anchorMin = amin; r.anchorMax = amax; r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero; }

        static Image Img(string n, Transform parent, Color c)
        {
            var g = new GameObject(n, typeof(RectTransform), typeof(Image));
            g.transform.SetParent(parent, false);
            var im = g.GetComponent<Image>();
            im.color = c;
            im.raycastTarget = false;
            return im;
        }

        string LineageText()
        {
            var li = Lineage.Of(m.lineage);
            if (li == null) return "";
            string s = $"<color=#{ColorUtility.ToHtmlStringRGB(li.color)}>{li.name}</color>";
            if (li.engr.Length > 0) s += $"     각인 {m.engr.Count}/{li.engr.Length}";
            if (m.Resonance && m.lineage == Lineage.ECHO) s += $"     {li.resName} {new string('●', m.resCount)}{new string('○', Echo.RES_EVERY - m.resCount)}";
            else if (m.Resonance) s += $"     {li.resName}";
            if (m.lineage == Lineage.BLOOD)   // 피로 물든: 스택 ●●○(다 모이면 저절로), 쌓인 횟수
            {
                s += $"     피로 물든 {new string('●', Blood.stacks)}{new string('○', Blood.STACK_MAX - Blood.stacks)}";
                if (Blood.uses > 0) s += $"  ×{Blood.uses}";
            }
            if (m.lineage == Lineage.CLOCK)   // 정지: 회전베기 ●●○, 1칸부터 (E). 멈춘 동안은 남은 시간
            {
                if (m.Resonance && Clock.BackUsed) s += "(씀)";
                if (Clock.Stopped) s += $"     <color=#ffc93c>정지 {Clock.stopT:0.0}</color>";
                else s += $"     정지 {new string('●', Clock.count)}{new string('○', Clock.NEED - Clock.count)}";
                if (Clock.CanStop) s += " <color=#ffc93c>(E)</color>";
                if (Clock.wound > 0) s += $"     감김 +{Clock.wound * Clock.WOUND_DMG}";
            }
            if (m.lineage == Lineage.FLOW)   // 파문 ●●○, 흘려베기(좌클릭) · 파문찌르기(우클릭)가 준비되면 색으로
            {
                s += $"     파문 {new string('●', Flow.ripple)}{new string('○', Flow.RIPPLE_MAX - Flow.ripple)}";
                if (Flow.ripple >= Flow.RIPPLE_MAX) s += " <color=#43e0d2>(우클릭)</color>";
                if (Flow.on) s += "     <color=#43e0d2>유수</color>" + (Flow.swell > 0 ? $" +{Flow.swell}" : "");
                if (Flow.slash) s += "     <color=#e2fffb>흘려베기</color>";
            }
            return s;
        }

        static Text Label(Transform parent, string s, int size, Color c, TextAnchor a, Font f)
        {
            var g = new GameObject("text", typeof(RectTransform), typeof(Text));
            g.transform.SetParent(parent, false);
            var t = g.GetComponent<Text>();
            t.font = f; t.fontSize = size; t.color = c; t.alignment = a; t.text = s;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var o = g.AddComponent<Outline>();
            o.effectColor = new Color(INK.r, INK.g, INK.b, 0.85f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        // ───────── 사건

        public void FlashParry(float a) { flashCol = new Color(1f, 0.96f, 0.85f); flashA = a * 0.55f; flashDecay = 5f; }
        public void FlashHurt() { flashCol = new Color(1f, 0.2f, 0.25f); flashA = 0.35f; flashDecay = 3f; }
        public void SetSlow(float k) { if (slowVeil) slowVeil.color = new Color(0.25f, 0.15f, 0.45f, k * 0.12f); }

        public void Banner(string main, string sub, Color c, float hold = 1.4f)
        {
            bannerMain.text = main; bannerMain.color = c;
            bannerSub.text = sub;
            bannerT = 0f; bannerHold = hold;
        }

        readonly Stack<Text> popFree = new Stack<Text>();
        float textT;
        readonly List<Enemy> gone = new List<Enemy>();

        public void PopText(Vector3 world, string s, Color c, float k)
        {
            Text t;   // 숫자는 자주 떠서 다시 씀(새로 만들면 메모리가 쌓여 정리할 때 프레임이 튐)
            if (popFree.Count > 0) { t = popFree.Pop(); t.text = s; t.color = c; t.rectTransform.localScale = Vector3.zero; }
            else { t = Label(worldLayer, s, 44, c, TextAnchor.MiddleCenter, F_DISP); t.rectTransform.sizeDelta = new Vector2(400, 60); }
            pops.Add(new Pop { r = t.rectTransform, t = t, world = world, k = k, c = c });
        }

        public void ShowDead(GameMain gm)
        {
            deadGroup.alpha = 0f;
            deadGroup.gameObject.SetActive(true);
            deadStats.text = $"{GameMain.FloorName(gm.floor)}까지 내려감     처치 {gm.stats["kills"]}     패링 {gm.stats["parry"]}";
            Tw.Run(this, 0.6f, k => deadGroup.alpha = k, null, 0.5f, true);
        }

        public void HideDead() { deadGroup.gameObject.SetActive(false); }

        // ───────── 매 프레임

        bool ToScreen(Vector3 world, out Vector2 local)
        {
            local = Vector2.zero;
            var cam = Camera.main;
            if (!cam) return false;
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0.1f) return false;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(worldLayer, sp, null, out local);
        }

        void Update()
        {
            float rd = Time.unscaledDeltaTime;
            var p = m.player;
            // 하트: 잃으면 잠깐 흔들림
            if (shownHp != p.hp) { if (shownHp > p.hp) heartPop = 1f; shownHp = p.hp; }
            heartPop = Mathf.Max(heartPop - rd * 3f, 0f);
            for (int i = 0; i < hearts.Count; i++)
            {
                heartFills[i].fillAmount = Mathf.Clamp01((p.hp - i * Player.HEART) / (float)Player.HEART);
                bool lost = i == p.hp / Player.HEART;   // 방금 닳은 칸
                float s = 1f;
                if (lost && heartPop > 0f) s = 1f + heartPop * 0.35f;
                hearts[i].rectTransform.localScale = Vector3.one * s;
                hearts[i].rectTransform.localRotation = Quaternion.Euler(0, 0, lost ? Mathf.Sin(heartPop * 30f) * 12f * heartPop : 0f);
            }
            for (int i = 0; i < relicSlots.Count; i++)
            {
                bool open = i < m.slotsOpen;
                relicSlots[i].gameObject.SetActive(open);
                if (!open) continue;
                string id = i < m.equipped.Count ? m.equipped[i] : null;
                var ic = relicIcons[i];
                ic.enabled = id != null;
                if (id == null) continue;
                ic.sprite = Relics.Icon(id);
                float a = id == Relics.CRYSTAL && !p.shieldUp ? 0.3f : 1f;   // 방어막이 다시 생기는 중
                ic.color = new Color(1f, 1f, 1f, a);
            }
            for (int i = 0; i < stam.Count; i++)
            {
                bool use = i < p.StamMax;   // 유수검은 회피가 1칸
                var bar = stam[i].transform.parent.gameObject;
                if (bar.activeSelf != use) bar.SetActive(use);
                float f = Mathf.Clamp01(p.stamina - i);
                stam[i].fillAmount = f;
                stam[i].color = f >= 1f ? G.C("9fd8ff") : new Color(0.62f, 0.85f, 1f, 0.45f);
            }
            float pk = p.ParryReadyK();
            parryFill.fillAmount = pk;
            parryFill.color = p.ChargedActive || p.charged ? Player.SPIN_COL : (pk >= 1f ? G.C("ffd27a") : new Color(1f, 0.82f, 0.48f, 0.45f));
            textT -= rd;
            if (textT <= 0f)   // 글자는 0.1초마다만 새로 만듦
            {
                textT = 0.1f;
                stat.text = m.level ? $"{GameMain.FloorName(m.floor)}     남은 적 {m.Remaining}     처치 {m.stats["kills"]}     패링 {m.stats["parry"]}" : "";
                lin.text = LineageText();
            }
            clickHint.gameObject.SetActive(!m.botOn && !m.Paused && m.state != "dead" && Cursor.lockState != CursorLockMode.Locked);

            flashA = Mathf.Max(flashA - rd * flashDecay, 0f);
            flash.color = new Color(flashCol.r, flashCol.g, flashCol.b, flashA);

            if (bannerT >= 0f)
            {
                bannerT += rd;
                float a = bannerT < 0.15f ? bannerT / 0.15f : (bannerT < 0.15f + bannerHold ? 1f : 1f - (bannerT - 0.15f - bannerHold) / 0.4f);
                bannerGroup.alpha = Mathf.Clamp01(a);
                bannerGroup.transform.localScale = Vector3.one * (1f + 0.06f * (1f - Mathf.Clamp01(bannerT / 0.2f)));
                if (a <= 0f && bannerT > 0.3f) bannerT = -1f;
            }

            UpdateBossBar(rd);
            // 적 체력 막대
            foreach (var e in m.enemies)
            {
                if (e == null || e is BigFoe) continue;
                float by = Mathf.Max(e.BarY, 1.75f);   // 키 큰 적은 머리 위로
                if (!bars.TryGetValue(e, out var b)) bars[e] = b = MakeBar();
                var cam = Camera.main;
                bool on = !e.dead && (e.alerted || e.hp < e.maxHp) && cam && (e.transform.position - cam.transform.position).sqrMagnitude < 26f * 26f
                    && !Physics.Linecast(cam.transform.position, e.transform.position + Vector3.up * by, 1, QueryTriggerInteraction.Ignore)
                    && ToScreen(e.transform.position + Vector3.up * by, out var lp);
                b.r.gameObject.SetActive(on);
                if (!on) continue;
                ToScreen(e.transform.position + Vector3.up * by, out lp);
                b.r.anchoredPosition = lp;
                b.fill.fillAmount = e.hpShown;
                b.trail.fillAmount = e.hpTrail;
                b.stun.gameObject.SetActive(e.stunVisible && e.stun > 0f);
                SetBloodSeg(b.blood, e);
            }
            gone.Clear();
            foreach (var kv in bars) if (kv.Key == null || kv.Key.dead) { Destroy(kv.Value.r.gameObject); gone.Add(kv.Key); }
            foreach (var g in gone) bars.Remove(g);

            UpdateRipple(p, rd);
            UpdateMap();

            // 대미지 숫자: 커지며 나타났다가 위로 떠오르며 사라짐
            for (int i = pops.Count - 1; i >= 0; i--)
            {
                var pp = pops[i];
                pp.age += Time.deltaTime;
                float sc = pp.age < 0.12f ? Mathf.Lerp(0.3f, 1f, G.EaseOutBack(pp.age / 0.12f)) : 1f;
                float rise = pp.age < 0.12f ? 0f : Mathf.Clamp01((pp.age - 0.12f) / 0.55f) * 0.9f;
                float a = 1f - Mathf.Clamp01((pp.age - 0.32f) / 0.4f);
                if (pp.age > 0.67f || !ToScreen(pp.world + Vector3.up * rise, out var lp2))
                {
                    if (pp.age > 0.67f) { pp.t.text = ""; popFree.Push(pp.t); pops.RemoveAt(i); }
                    continue;
                }
                pp.r.anchoredPosition = lp2;
                pp.r.localScale = Vector3.one * sc * pp.k;
                pp.t.color = new Color(pp.c.r, pp.c.g, pp.c.b, a);
            }
        }

        /// 유수검 파문: 플레이어 바로 옆에 물방울 3칸(유수 중이거나 파문이 있을 때). 3칸이 다 차면 하얗게 빛남.
        void UpdateRipple(Player p, float rd)
        {
            bool on = Flow.On && p.hp > 0 && (Flow.on || Flow.ripple > 0);
            var cam = Camera.main;
            Vector2 lp = Vector2.zero;
            on = on && cam && ToScreen(p.Chest + cam.transform.right * -1.0f + Vector3.up * 0.25f, out lp);
            if (!on && !ripple[0]) return;
            if (!ripple[0])
            {
                var sp = MakeDrop();
                for (int i = 0; i < ripple.Length; i++)
                {
                    ripple[i] = Img("ripple", worldLayer, new Color(0.16f, 0.2f, 0.36f, 0.85f));
                    ripple[i].sprite = sp;
                    var r = ripple[i].rectTransform;
                    r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(56, 56);
                    rippleFill[i] = Img("ripple_fill", r, Color.white);
                    rippleFill[i].sprite = sp;
                    Stretch(rippleFill[i].rectTransform);
                }
            }
            bool full = Flow.ripple >= Flow.RIPPLE_MAX;
            for (int i = 0; i < ripple.Length; i++)
            {
                if (ripple[i].gameObject.activeSelf != on) ripple[i].gameObject.SetActive(on);
                if (on && i < Flow.ripple && i >= rippleN) ripplePop[i] = 1f;   // 새로 찬 칸은 톡 튐
                ripplePop[i] = Mathf.Max(ripplePop[i] - rd * 4f, 0f);
                if (!on) continue;
                ripple[i].rectTransform.anchoredPosition = lp + new Vector2(0f, (i - 1) * 54f);   // 아래부터 참
                float glow = full ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f - i * 0.8f) : 0f;
                ripple[i].rectTransform.localScale = Vector3.one * (1f + 0.5f * ripplePop[i] + 0.08f * glow);
                rippleFill[i].enabled = i < Flow.ripple;
                rippleFill[i].color = Color.Lerp(FlowFx.WATER, FlowFx.PALE, Mathf.Max(glow, ripplePop[i]));
            }
            rippleN = Flow.ripple;
        }

        /// 물방울 그림(잉크 테두리)
        static Sprite MakeDrop()
        {
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[N * N];
            // 가운데가 아래로 치우친 원 + 위로 뾰족한 꼭지. +면 안쪽
            float D(float x, float y)
            {
                float circle = 0.56f - Mathf.Sqrt(x * x + (y + 0.26f) * (y + 0.26f));
                float k = Mathf.Clamp01((y + 0.05f) / 0.87f);
                float tip = y > -0.05f && y < 0.82f ? 0.52f * Mathf.Pow(1f - k, 1.25f) - Mathf.Abs(x) : -1f;
                return Mathf.Max(circle, tip);
            }
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = D((x + 0.5f) / N * 2f - 1f, (y + 0.5f) / N * 2f - 1f) * N * 0.5f;
                    float fin = Mathf.Clamp01(d - 3f), ed = Mathf.Clamp01(d + 0.5f);
                    var c = Color.Lerp(INK, Color.white, fin); c.a = ed;
                    px[y * N + x] = c;
                }
            tex.SetPixels(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
        }

        Bar MakeBar()
        {
            var r = Rect("hpbar", worldLayer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96, 11));
            var bg = Img("bg", r, new Color(0.08f, 0.06f, 0.12f, 0.9f));
            Stretch(bg.rectTransform);
            var trail = Img("trail", r, new Color(0.98f, 0.96f, 1f, 1f));
            Stretch(trail.rectTransform);
            trail.rectTransform.offsetMin = new Vector2(2, 2); trail.rectTransform.offsetMax = new Vector2(-2, -2);
            trail.type = Image.Type.Filled; trail.fillMethod = Image.FillMethod.Horizontal; trail.sprite = WhiteSprite();
            var fill = Img("fill", r, new Color(1f, 0.36f, 0.45f, 1f));
            Stretch(fill.rectTransform);
            fill.rectTransform.offsetMin = new Vector2(2, 2); fill.rectTransform.offsetMax = new Vector2(-2, -2);
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.sprite = WhiteSprite();
            var stun = Label(r, "어질어질", 20, G.C("fff3a0"), TextAnchor.MiddleCenter, F_BOLD);
            stun.rectTransform.sizeDelta = new Vector2(200, 30);
            stun.rectTransform.anchoredPosition = new Vector2(0, 24);
            var blood = BloodSeg(r, 2f);
            return new Bar { r = r, fill = fill, trail = trail, stun = stun, blood = blood };
        }
    }
}
