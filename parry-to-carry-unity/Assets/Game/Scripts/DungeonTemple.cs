using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 2스테이지 층의 구조. 1스테이지(방을 무작위로 나눔)와 달리 이집트 신전 · 무덤의 평면을 그대로 따름.
    /// way = 참배길: 앞마당 → 기둥 홀(양옆 예배당) → 둥근 안뜰 → 성소가 한 줄로 이어짐 · sun = 태양 신전: 큰 원형 홀 둘레의 작은 방들
    /// pyramid = 피라미드: 묘실을 감싼 네모난 회랑 · ankh = 앙크: 자루 → 가로대의 두 방 → 둥근 고리
    public partial class Dungeon
    {
        public static readonly string[] TEMPLES = { "way", "sun", "pyramid", "ankh" };
        public static string ForcePlan = "";   // 시험용: 이 구조만 나옴
        bool flipX; int planW;

        bool GenTemple(string plan, Rng rng)
        {
            flipX = rng.Randf() < 0.5f; int exit;
            switch (plan)
            {
                case "way":
                    Plan(27, 42); exit = Rm(9, 0, 9, 7, "hall"); { int court = Rm(8, 9, 11, 11, "round"), hall = Rm(7, 22, 13, 11, "columns"), a = Rm(0, 24, 5, 6, "hall"), b = Rm(22, 24, 5, 6, "hall"), st = Rm(9, 35, 9, 7, "hall"); Way(exit, court, 12, 7, 3, 2); Way(court, hall, 12, 20, 3, 2); Way(hall, st, 12, 33, 3, 2); Way(a, hall, 5, 25, 2, 3); Way(hall, b, 20, 25, 2, 3); startRoom = st; }
                    break;
                case "sun":
                    Plan(37, 34); exit = Rm(15, 0, 7, 7, "octagon"); { int sun = Rm(11, 10, 15, 15, "sunhall"), w = Rm(0, 14, 7, 7, "octagon"), e = Rm(30, 14, 7, 7, "octagon"), st = Rm(14, 28, 9, 6, "hall"), nw = Rm(1, 2, 8, 6, "hall"), se = Rm(28, 26, 8, 7, "hall"); Way(exit, sun, 17, 7, 3, 3); Way(sun, st, 17, 25, 3, 3); Way(w, sun, 7, 16, 4, 3); Way(sun, e, 26, 16, 4, 3); Way(nw, w, 2, 8, 3, 6); Way(nw, exit, 9, 3, 6, 3); Way(e, se, 32, 21, 3, 5); Way(st, se, 23, 29, 5, 3); startRoom = st; }
                    break;
                case "pyramid":
                    Plan(23, 41); exit = Rm(7, 0, 9, 7, "hall"); { int ring = Rm(0, 9, 23, 23, "gallery"), tomb = Rm(7, 16, 9, 9, "octagon"), st = Rm(7, 34, 9, 7, "hall"); Way(exit, ring, 10, 7, 3, 2); Way(ring, tomb, 10, 14, 3, 2); Way(tomb, ring, 10, 25, 3, 2); Way(ring, st, 10, 32, 3, 2); startRoom = st; }
                    break;
                default:
                    Plan(31, 48); exit = Rm(7, 0, 17, 15, "loop"); { int mid = Rm(11, 17, 9, 8, "hall"), a = Rm(0, 18, 9, 6, "hall"), b = Rm(22, 18, 9, 6, "hall"), stem = Rm(11, 27, 9, 12, "columns"), st = Rm(11, 41, 9, 7, "hall"); Way(exit, mid, 14, 15, 3, 2); Way(a, mid, 9, 19, 2, 3); Way(mid, b, 20, 19, 2, 3); Way(mid, stem, 14, 25, 3, 2); Way(stem, st, 14, 39, 3, 2); startRoom = st; }
                    break;
            }
            var rc = rooms[startRoom].rect; spawnCell = new Vector2Int(Center(rc).x, rc.yMax - 1); if (!Connected() || !PrepFree(spawnCell)) return false;
            gateCell = GateIn(exit); if (gateCell == Vector2Int.zero) return false; exitRoom = exit; rewardRoom = -1; return AddChestRoom(rng);
        }

        void Plan(int w, int h) { Alloc(w, h); planW = w; shape = "bsp"; }

        /// 방 하나를 팜. 좌표는 설계도의 칸(왼쪽 위가 0, 0). 좌우가 뒤집힌 판이면 x를 뒤집음
        int Rm(int x, int y, int w, int h, string shp)
        {
            int id = rooms.Count; var r = new RectInt((flipX ? planW - x - w : x) + 1, y + 1, w, h); rooms.Add(new Room { id = id, rect = r, shape = shp });
            for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) if (Inside(shp, i, j, w, h)) { int k = (r.y + j) * gw + r.x + i; cells[k] = 1; roomOf[k] = id; }
            return id;
        }
        static bool Inside(string s, int x, int y, int w, int h)
        {
            float ex = (x - (w - 1) * 0.5f) / (w * 0.5f), ey = (y - (h - 1) * 0.5f) / (h * 0.5f); int dx = Mathf.Min(x, w - 1 - x), dy = Mathf.Min(y, h - 1 - y);
            switch (s)
            {
                case "round": return ex * ex + ey * ey <= 1.02f;
                case "sunhall": return ex * ex + ey * ey <= 1.02f && !(Mathf.Abs(x - w / 2) <= 1 && Mathf.Abs(y - h / 2) <= 1);   // 가운데에 오벨리스크가 솟은 큰 원
                case "octagon": return dx + dy >= 2;
                case "gallery": return dx < 5 || dy < 5;                       // 네모난 회랑
                case "loop": { float ix = (x - (w - 1) * 0.5f) / (w * 0.5f - 4.4f), iy = (y - (h - 1) * 0.5f) / (h * 0.5f - 4.4f); return ex * ex + ey * ey <= 1.03f && ix * ix + iy * iy > 1f; }
                case "columns": return !(dx == 3 && y % 4 == 2 && dy >= 2);    // 두 줄로 늘어선 굵은 기둥
            }
            return true;
        }
        /// 두 방을 잇는 통로(설계도의 네모)
        void Way(int a, int b, int x, int y, int w, int h)
        {
            int x0 = (flipX ? planW - x - w : x) + 1; for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) { int k = (y + 1 + j) * gw + x0 + i; if (cells[k] == 0) cells[k] = 1; } links.Add((a, b, false));
        }
    }
}
