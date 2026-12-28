using UnityEngine;
using UnityEngine.UI;

namespace Ptc
{
    /// 전투 화면의 룬 줄(오른쪽 위, 기본 검일 때만): 끼운 6칸을 작게. 줄이 시작되면 왼쪽부터 차례로 밝아짐.
    public partial class Hud
    {
        readonly RectTransform[] runeTiles = new RectTransform[Rune.SLOTS];
        readonly Image[] runeBack = new Image[Rune.SLOTS], runeIcon = new Image[Rune.SLOTS];
        RectTransform runeRow;

        void BuildRunes(Transform p)
        {
            runeRow = UiArt.At(UiArt.Node(p, "runes"), 1, 1, -138, -162, 276, 46);
            for (int i = 0; i < Rune.SLOTS; i++)
            {
                runeBack[i] = UiArt.Put(UiArt.Img(runeRow, UiArt.RuneSlot, Color.white), i * 46, 0, 44, 44); runeTiles[i] = runeBack[i].rectTransform;
                runeIcon[i] = UiArt.Img(runeBack[i].transform, null, Color.white); UiArt.Fill(runeIcon[i], 6f);
            }
        }

        void UpdateRunes()
        {
            bool on = Rune.On;
            if (runeRow.gameObject.activeSelf != on) runeRow.gameObject.SetActive(on);
            if (!on) return;
            float since = Time.unscaledTime - Rune.firedAt;
            for (int i = 0; i < Rune.SLOTS; i++)
            {
                string id = Rune.line[i]; bool ok = Rune.now.good[i];
                float pop = ok ? Mathf.Clamp01(1f - Mathf.Abs(since - 0.05f * i - 0.08f) / 0.14f) : 0f;
                runeIcon[i].enabled = id != null;
                if (id != null) { var s = UiArt.RuneIcon(id); if (runeIcon[i].sprite != s) runeIcon[i].sprite = s; runeIcon[i].color = new Color(1f, 1f, 1f, ok ? 1f : 0.35f); }
                var c = id == null ? G.C("2a2148") : Color.Lerp(Rune.LIST[id].color, G.C("2a1450"), ok ? 0.62f : 0.85f);
                runeBack[i].color = Color.Lerp(c, Color.white, pop * 0.7f);
                runeTiles[i].localScale = Vector3.one * (1f + 0.16f * pop);
            }
        }
    }
}
