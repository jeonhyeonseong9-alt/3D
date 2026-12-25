using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ptc
{
    /// 오른쪽 아래 미니맵(사용자 2026-12-25). 층 전체를 북쪽이 위로 고정해 보여 줌. 가 본 방은 밝게, 안 가 본 방은 어둡게.
    /// 플레이어 = 보는 쪽을 가리키는 흰 화살표, 적 = 빨간 점(보스는 크게), 상자 = 노란 네모, 출구 = 하늘색 네모(적을 다 잡으면 밝아짐).
    public partial class Hud
    {
        const float MAP_BOX = 230f, MAP_PAD = 12f;
        const int MAP_PX = 6;   // 한 칸(2m)의 픽셀 수
        static readonly Color32 MAP_NONE = new Color32(0, 0, 0, 0), MAP_EDGE = new Color32(205, 192, 240, 210),
            MAP_FLOOR = new Color32(120, 104, 176, 215), MAP_DARK = new Color32(72, 60, 112, 190);
        static readonly Color32 SAND_EDGE = new Color32(240, 220, 178, 210), SAND_FLOOR = new Color32(146, 108, 64, 220), SAND_DARK = new Color32(88, 64, 40, 195);   // 2스테이지: 사암

        RectTransform mapBox, mapArea, mapMe;
        RawImage mapImg;
        Texture2D mapTex;
        Image mapGate, mapChest;
        readonly List<Image> mapDots = new List<Image>();
        readonly HashSet<int> mapSeen = new HashSet<int>();
        Dungeon mapD;
        RectInt mapRect;       // 바닥이 있는 칸 범위
        float mapCheck; int mapSum;

        void BuildMap()
        {
            var bg = Img("map", root, new Color(0.06f, 0.045f, 0.09f, 0.55f));
            bg.sprite = UiKit.Round(10); bg.type = Image.Type.Sliced;
            mapBox = bg.rectTransform;
            mapBox.anchorMin = mapBox.anchorMax = mapBox.pivot = new Vector2(1, 0);
            mapBox.sizeDelta = new Vector2(MAP_BOX, MAP_BOX);
            mapBox.anchoredPosition = new Vector2(-32, 32);
            mapArea = Rect("area", mapBox, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            mapImg = new GameObject("cells", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            mapImg.transform.SetParent(mapArea, false);
            mapImg.raycastTarget = false;
            Stretch(mapImg.rectTransform);
            mapGate = MapMark(G.C("8fe6ff"), 10f, UiKit.Round(2));
            mapChest = MapMark(G.C("ffd84a"), 9f, UiKit.Round(2));
            var me = MapMark(Color.white, 24f, MapArrow());
            mapMe = me.rectTransform;
        }

        Image MapMark(Color c, float size, Sprite s)
        {
            var i = Img("mark", mapArea, c);
            i.sprite = s;
            i.rectTransform.anchorMin = i.rectTransform.anchorMax = Vector2.zero;
            i.rectTransform.sizeDelta = Vector2.one * size;
            return i;
        }

        /// 위쪽을 가리키는 화살표
        static Sprite MapArrow()
        {
            const int n = 48;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / n - 0.5f), v = (y + 0.5f) / n;
                    float edge = Mathf.Min((0.95f - v) * 0.46f - u, v - (0.06f + 0.22f * (1f - u / 0.42f)));   // 꼬리가 파인 세모
                    float a = Mathf.Clamp01(edge * n * 0.7f), ink = Mathf.Clamp01((edge - 0.07f) * n * 0.7f);
                    byte g = (byte)(30 + 225 * ink);
                    px[y * n + x] = new Color32(g, g, g, (byte)(255 * a));
                }
            t.SetPixels32(px); t.Apply();
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        Vector2 MapPos(Vector3 p)
        {
            float x = (p.x - mapD.origin.x) / Dungeon.C - mapRect.x, y = (-p.z - mapD.origin.y) / Dungeon.C - mapRect.y;
            var s = mapArea.sizeDelta;
            return new Vector2(x / mapRect.width * s.x, (1f - y / mapRect.height) * s.y);
        }

        void DrawMap()
        {
            int x0 = mapD.gw, y0 = mapD.gh, x1 = 0, y1 = 0;
            for (int y = 0; y < mapD.gh; y++)
                for (int x = 0; x < mapD.gw; x++)
                    if (mapD.IsFloorCell(x, y)) { x0 = Mathf.Min(x0, x); y0 = Mathf.Min(y0, y); x1 = Mathf.Max(x1, x); y1 = Mathf.Max(y1, y); }
            if (x1 < x0) return;
            mapRect = new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
            int w = mapRect.width * MAP_PX + 2, h = mapRect.height * MAP_PX + 2;
            var px = new Color32[w * h];
            Color32 lit = Level.Sand ? SAND_FLOOR : MAP_FLOOR, dim = Level.Sand ? SAND_DARK : MAP_DARK, edge = Level.Sand ? SAND_EDGE : MAP_EDGE;
            // 칸 색: 가 본 방은 밝게, 복도는 이어진 방 중 하나라도 가 봤으면 밝게(복도는 옆 칸으로 판단)
            Color32 At(int ix, int iy)
            {
                int cx = Mathf.FloorToInt((ix - 1) / (float)MAP_PX) + mapRect.x, cy = Mathf.FloorToInt((iy - 1) / (float)MAP_PX) + mapRect.y;
                if (!mapD.IsFloorCell(cx, cy)) return MAP_NONE;
                int r = mapD.RoomAt(new Vector2Int(cx, cy));
                return r < 0 || mapSeen.Contains(r) ? lit : dim;
            }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = At(x, y);
                    if (c.a == 0 && (At(x - 1, y).a > 0 || At(x + 1, y).a > 0 || At(x, y - 1).a > 0 || At(x, y + 1).a > 0)) c = edge;   // 벽 선
                    px[(h - 1 - y) * w + x] = c;   // 칸 y는 남쪽으로 커짐
                }
            if (mapTex) Destroy(mapTex);
            mapTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            mapTex.SetPixels32(px); mapTex.Apply();
            mapImg.texture = mapTex;
            float k = (MAP_BOX - MAP_PAD * 2f) / Mathf.Max(mapRect.width, mapRect.height);
            mapArea.sizeDelta = new Vector2(mapRect.width, mapRect.height) * k;
        }

        void UpdateMap()
        {
            bool on = m.D != null && m.player.hp > 0 && !m.Picking;
            if (mapBox.gameObject.activeSelf != on) mapBox.gameObject.SetActive(on);
            if (!on) return;
            bool redraw = false;
            if (mapD != m.D) { mapD = m.D; mapSeen.Clear(); redraw = true; mapSum = -1; }
            int room = mapD.RoomAtPos(m.player.transform.position);
            if (room >= 0 && mapSeen.Add(room)) redraw = true;
            if ((mapCheck -= Time.unscaledDeltaTime) <= 0f)   // 문이 닫히거나 칸이 막히면 다시 그림
            {
                mapCheck = 0.5f;
                int sum = 0;
                foreach (var c in mapD.cells) sum += c;
                if (sum != mapSum) { mapSum = sum; redraw = true; }
            }
            if (redraw) DrawMap();

            mapMe.anchoredPosition = MapPos(m.player.transform.position);
            mapMe.localRotation = Quaternion.Euler(0f, 0f, -m.camYaw * Mathf.Rad2Deg);
            bool open = m.state == "cleared";
            mapGate.rectTransform.anchoredPosition = MapPos(m.level.gatePos);
            mapGate.color = new Color(0.56f, 0.9f, 1f, open ? 1f : 0.45f);
            bool chest = m.level.HasChest && !m.level.chestOpened;
            if (mapChest.enabled != chest) mapChest.enabled = chest;
            if (chest) mapChest.rectTransform.anchoredPosition = MapPos(m.level.chestPos);
            int n = 0;
            foreach (var e in m.enemies)
            {
                if (e == null || e.dead) continue;
                if (n == mapDots.Count) { mapDots.Add(MapMark(G.C("ff4d5e"), 8f, UiKit.Round(4))); mapMe.SetAsLastSibling(); }
                var d = mapDots[n++];
                if (!d.enabled) d.enabled = true;
                d.rectTransform.sizeDelta = Vector2.one * (e is BigFoe ? 14f : 8f);
                d.rectTransform.anchoredPosition = MapPos(e.transform.position);
            }
            for (; n < mapDots.Count; n++) if (mapDots[n].enabled) mapDots[n].enabled = false;
        }
    }
}
