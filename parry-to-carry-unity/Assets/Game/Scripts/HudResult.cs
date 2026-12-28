using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Ptc
{
    /// 정산창(사용자 2026-12-29): 쓰러진 뒤에만 뜸. 이번 판 기록 · 숙련도가 얼마나 올랐는지 · 새로 얻은 보상. 싸우는 동안에는 숙련도 알림을 띄우지 않음
    public partial class Hud
    {
        const float RW = 980f, RH = 640f;
        RectTransform result;

        void BuildDead()
        {
            var dead = Img("dead", root, new Color(0.04f, 0.03f, 0.07f, 0.72f));
            Stretch(dead.rectTransform);
            deadGroup = dead.gameObject.AddComponent<CanvasGroup>();
            HideDead();
        }

        public void HideDead() { deadGroup.gameObject.SetActive(false); if (result) Destroy(result.gameObject); result = null; }

        public void ShowDead(GameMain gm)
        {
            HideDead();
            deadGroup.alpha = 0f;
            deadGroup.gameObject.SetActive(true);
            var th = UiArt.T;
            result = UiArt.At(UiArt.Img(deadGroup.transform, UiArt.Plate(th), Color.white, true), 0.5f, 0.5f, 0, 0, RW, RH).rectTransform; var box = result;
            TextMeshProUGUI T(string s, int font, float size, Color c, float x, float y, float w, float h, TextAlignmentOptions al = TextAlignmentOptions.Left, float ink = 3f) => UiArt.Put(UiArt.Text(box, s, font, size, c, al, ink), x, y, w, h);
            UiArt.At(UiArt.Img(box, UiArt.Diamond, th.acc), 0.5f, 1, 0, -7, 52, 52);
            T("모험 정산", UiArt.DISP, 62, UiArt.GOLD, 0, 34, RW, 76, TextAlignmentOptions.Center, 7f);
            T($"{GameMain.FloorName(gm.floor)}에서 쓰러졌다", UiArt.BOLD, 24, G.C("ff9aa4"), 0, 108, RW, 34, TextAlignmentOptions.Center);

            // 이번 판 기록 네 칸
            int sec = Mathf.Max(0, Mathf.RoundToInt(gm.RunTime));
            var cells = new[] { ("처치", gm.stats["kills"].ToString()), ("패링", gm.stats["parry"].ToString()), ("보스 격파", gm.stats["bosses"].ToString()), ("시간", $"{sec / 60}:{sec % 60:00}") };
            float cw = (RW - 120f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                T(cells[i].Item2, UiArt.DISP, 46, th.tx, 60 + cw * i, 156, cw, 56, TextAlignmentOptions.Center, 5f);
                T(cells[i].Item1, UiArt.BOLD, 20, th.dim, 60 + cw * i, 210, cw, 28, TextAlignmentOptions.Center);
            }
            Rule(box, 0.5f, 1f, 0, -256, RW - 140);

            // 숙련도
            var li = Lineage.Of(gm.lineage); System.Action<float> fill = null; const float Y = 278f;
            if (gm.testRun || li == null)
                T(gm.testRun ? "시험용 출발이라 숙련도와 보상이 기록되지 않습니다" : "기본 검은 숙련도가 없습니다", UiArt.BOLD, 23, th.dim, 0, Y + 32, RW, 34, TextAlignmentOptions.Center);
            else
            {
                var col = Color.Lerp(li.color, Color.white, 0.12f); int now = Progress.Of(gm.lineage, false).xp, was = now - Progress.runXp;
                var em = UiArt.Put(UiArt.Img(box, UiArt.Emblem(gm.lineage), Color.white), 66, Y + 4, 96, 96); em.preserveAspect = true;
                T(li.name, UiArt.DISP, 36, col, 184, Y, 260, 46); var lv = T("", UiArt.DISP, 30, UiArt.GOLD, 390, Y + 4, 250, 42);
                var add = T("", UiArt.DISP, 38, col, RW - 320, Y - 2, 256, 48, TextAlignmentOptions.Right, 5f);
                var bg = UiArt.Put(UiArt.Img(box, UiArt.Bar, Color.white, true), 184, Y + 50, RW - 248, 28);
                Bar2(bg.transform, G.A(col, 0.4f), out var older); Bar2(bg.transform, col, out var bar);
                var need = T("", UiArt.BOLD, 19, th.dim, RW - 324, Y + 82, 260, 28, TextAlignmentOptions.Right);
                var parts = new List<string>(); if (Progress.runKill > 0) parts.Add($"처치 +{Progress.runKill}"); if (Progress.runFloor > 0) parts.Add($"층 정리 +{Progress.runFloor}"); if (Progress.runBoss > 0) parts.Add($"보스 +{Progress.runBoss}");
                T(string.Join("   ·   ", parts), UiArt.BOLD, 19, th.tx, 184, Y + 82, 480, 28);
                int last = Progress.LevelAt(was), first = last;
                fill = k =>
                {
                    int v = Mathf.RoundToInt(Mathf.Lerp(was, now, k)), l = Progress.LevelAt(v); bool max = l >= Progress.LEVELS.Length; int lo = l == 0 ? 0 : Progress.LEVELS[l - 1], hi = max ? lo : Progress.LEVELS[l];
                    float K(int x) => max ? 1f : Mathf.Clamp01((x - lo) / (float)(hi - lo));
                    bar.anchorMax = new Vector2(K(v), 1f); older.anchorMax = new Vector2(K(now), 1f); bar.gameObject.SetActive(K(v) > 0.01f); older.gameObject.SetActive(K(now) > 0.01f);
                    add.text = $"+{v - was}"; need.text = max ? "모두 배움" : $"{v} / {hi}"; lv.text = l > first ? $"숙련도 {first} → {l}" : $"숙련도 {l}";
                    if (l > last) { last = l; Sfx.Play("bell", 1.2f, -3f); var t = lv.rectTransform; Tw.Run(this, 0.3f, q => { if (t) t.localScale = Vector3.one * (1f + 0.22f * Mathf.Sin(q * Mathf.PI)); }, null, 0f, true); }
                };
                fill(0f);
            }
            Rule(box, 0.5f, 1f, 0, -410, RW - 140);

            // 얻은 보상
            T("얻은 보상", UiArt.BOLD, 23, UiArt.GOLD, 66, 428, 300, 32);
            var got = new List<(string emblem, string head, string sub, Color c)>();
            if (!gm.testRun)
            {
                foreach (var id in Progress.runOpen) got.Add((id, $"새 검 「{Lineage.LIST[id].name}」", "마을 받침대에서 들 수 있습니다", Lineage.LIST[id].color));
                int up = li == null ? 0 : Mathf.Min(Progress.LevelAt(Progress.Of(gm.lineage, false).xp) - Progress.LevelAt(Progress.Of(gm.lineage, false).xp - Progress.runXp), Progress.Pending(gm.lineage));
                if (up > 0) got.Add((gm.lineage, $"{li.name} 각인 {up}개", "마을 받침대에서 고를 수 있습니다", li.color));
            }
            if (got.Count == 0) T("이번에는 새로 얻은 보상이 없습니다", UiArt.BOLD, 21, th.dim, 0, 482, RW, 32, TextAlignmentOptions.Center);
            float gw = (RW - 120f) / Mathf.Max(got.Count, 2);
            for (int i = 0; i < got.Count; i++)
            {
                var g = got[i]; float x = 66 + gw * i; bool small = got.Count > 2; var em = UiArt.Put(UiArt.Img(box, UiArt.Emblem(g.emblem), Color.white), x, 470, 62, 62); em.preserveAspect = true;
                T(g.head, UiArt.BOLD, small ? 19 : 24, Color.Lerp(g.c, Color.white, 0.2f), x + 76, 470, gw - 80, 34); T(g.sub, UiArt.BOLD, small ? 13 : 18, th.dim, x + 76, 503, gw - 80, 28);
            }

            var row = Rect("again", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -RH * 0.5f + 54f), new Vector2(190, 50));
            float kx = KeyCap(row, "R", 0f, 0f, 24f);
            UiArt.At(UiArt.Text(row, gm.testRun ? "다시 시작" : "마을로", UiArt.BOLD, 28, UiArt.GOLD, TextAlignmentOptions.Left), 0, 0.5f, kx + 84, 0, 140, 44);

            Tw.Run(this, 0.6f, k => deadGroup.alpha = k, null, 0.7f, true);
            if (fill != null) Tw.Run(box, 1.3f, k => fill(1f - (1f - k) * (1f - k)), null, 1.5f, true);
        }

        static void Bar2(Transform bg, Color c, out RectTransform r)
        {
            var f = UiArt.Img(bg, null, c); r = f.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(6, 6); r.offsetMax = new Vector2(-6, -6);
        }
    }
}
