using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// Godot RandomNumberGenerator와 같은 쓰임새(randf, randf_range, randi_range는 양끝 포함).
    public class Rng
    {
        readonly System.Random r;
        public Rng(int seed) { r = new System.Random(seed); }
        public float Randf() => (float)r.NextDouble();
        public float Range(float a, float b) => a + (b - a) * (float)r.NextDouble();
        public int RangeI(int a, int b) => r.Next(a, b + 1);
        public int Randi() => r.Next();
        public void Shuffle<T>(IList<T> a)
        {
            for (int i = a.Count - 1; i > 0; i--)
            {
                int j = RangeI(0, i);
                (a[i], a[j]) = (a[j], a[i]);
            }
        }
    }

    /// 던전 지도(2m 칸, 1 = 바닥, 0 = 벽) + 길찾기. Godot 판 dungeon.gd를 그대로 옮김.
    /// 칸 좌표·내부 계산은 Godot 좌표(x, z)로 하고, 밖으로 주고받는 위치만 Unity 좌표(z 부호 반대)로 바꿉니다.
    /// 칸 y가 작을수록 북쪽(Godot -z = Unity +z).
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class Dungeon
    {
        public class Room { public int id; public RectInt rect; public string shape; }
        public class Link { public int ra, rb; public List<Vector2Int> cells; public int len; public float score; public Vector2Int a, b; }

        public const float C = 2f;
        public const int ROOM_MIN = 6, ROOM_MAX = 14, LEAF_MIN = ROOM_MIN + 2, CORR_W = 3;
        public const float STEER_R = 0.75f, LEAF_AREA = 132f;
        static readonly string[] ROOM_SHAPES = { "hall", "hall", "octagon", "octagon", "cross", "ell", "tee", "ring" };
        public static readonly Dictionary<string, string> SHAPE_NAMES = new Dictionary<string, string> {
            { "hall", "큰 홀" }, { "cross", "십자 방" }, { "ring", "회랑" }, { "ell", "ㄱ자 방" }, { "tee", "T자 방" },
            { "octagon", "팔각 방" }, { "arena", "보스 투기장" }, { "bsp", "던전" } };

        public int gw, gh;
        public byte[] cells = new byte[0];
        public Vector2 origin;   // 칸 (0,0)의 Godot x, z 모서리
        public string shape = "";
        public Vector2Int spawnCell, gateCell;
        public readonly List<Room> rooms = new List<Room>();
        public int[] roomOf = new int[0];
        public readonly List<(int a, int b, bool loop)> links = new List<(int, int, bool)>();
        public int startRoom, exitRoom, rewardRoom = -1;
        public const int PREP_W = 5, PREP_H = 5;
        public RectInt prepRect;
        public Vector2Int doorCell = new Vector2Int(-1, -1);
        public Vector2Int startCell;
        public bool doorClosed;
        public const int CHEST_W = 5, CHEST_D = 5, CHEST_CORR = 4;
        public RectInt chestRect;
        public readonly List<Vector2Int> chestCorr = new List<Vector2Int>();
        public Vector2Int chestDir;
        readonly Dictionary<Vector2Int, int[]> fields = new Dictionary<Vector2Int, int[]>();

        static readonly Vector2Int[] D4 = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };

        // ───────── Rect2i 도우미
        public static bool Has(RectInt r, Vector2Int c) => c.x >= r.x && c.y >= r.y && c.x < r.xMax && c.y < r.yMax;
        public static Vector2Int Center(RectInt r) => new Vector2Int(r.x + r.width / 2, r.y + r.height / 2);
        public static bool HasArea(RectInt r) => r.width > 0 && r.height > 0;

        public bool IsFloorCell(int x, int y) => x >= 0 && y >= 0 && x < gw && y < gh && cells[y * gw + x] == 1;
        public bool IsFloorCell(Vector2Int c) => IsFloorCell(c.x, c.y);

        public Vector2Int CellOf(Vector3 p) => new Vector2Int(Mathf.FloorToInt((p.x - origin.x) / C), Mathf.FloorToInt((-p.z - origin.y) / C));

        /// 칸 가운데(Unity 좌표)
        public Vector3 Center(Vector2Int c) => new Vector3(origin.x + (c.x + 0.5f) * C, 0f, -(origin.y + (c.y + 0.5f) * C));

        public bool IsFloor(Vector3 p) => IsFloorCell(CellOf(p));

        public int RoomAt(Vector2Int c)
        {
            if (c.x < 0 || c.y < 0 || c.x >= gw || c.y >= gh) return -1;
            return roomOf[c.y * gw + c.x];
        }

        public int RoomAtPos(Vector3 p) => RoomAt(CellOf(p));
        public bool IsCorridor(Vector2Int c) => IsFloorCell(c) && RoomAt(c) < 0 && !IsPrepCell(c) && !IsChestCell(c);
        public bool IsChestCell(Vector2Int c) => Has(chestRect, c);

        public List<Vector2Int> FloorCells(bool includePrep = false)
        {
            var o = new List<Vector2Int>();
            for (int y = 0; y < gh; y++)
                for (int x = 0; x < gw; x++)
                    if (cells[y * gw + x] == 1 && (includePrep || !IsPrepCell(new Vector2Int(x, y)))) o.Add(new Vector2Int(x, y));
            return o;
        }

        public List<Vector2Int> RoomCells(int r)
        {
            var o = new List<Vector2Int>();
            var rc = rooms[r].rect;
            for (int y = rc.y; y < rc.yMax; y++)
                for (int x = rc.x; x < rc.xMax; x++)
                    if (IsFloorCell(x, y) && roomOf[y * gw + x] == r) o.Add(new Vector2Int(x, y));
            return o;
        }

        public bool IsPrepCell(Vector2Int c) => Has(prepRect, c) || c == doorCell;
        public bool InPrep(Vector3 p) => IsPrepCell(CellOf(p));

        public void BlockCell(Vector2Int c) { cells[c.y * gw + c.x] = 0; fields.Clear(); }

        public bool TryBlock(Vector2Int c)
        {
            if (!IsFloorCell(c)) return false;
            cells[c.y * gw + c.x] = 0;
            if (!Connected()) { cells[c.y * gw + c.x] = 1; return false; }
            fields.Clear();
            return true;
        }

        public void CloseDoor()
        {
            if (doorCell.x < 0 || doorClosed) return;
            doorClosed = true;
            cells[doorCell.y * gw + doorCell.x] = 0;
            fields.Clear();
        }

        public int Openness(Vector2Int c, int r = 1)
        {
            int n = 0;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                    if (IsFloorCell(c.x + dx, c.y + dy)) n++;
            return n;
        }

        /// 가장 가까운 벽까지 거리(m, 최대 maxd)
        public float WallDist(Vector3 p, float maxd = 3f)
        {
            var c = CellOf(p);
            int r = Mathf.CeilToInt(maxd / C) + 1;
            float px = p.x, pz = -p.z, best = maxd;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    var n = c + new Vector2Int(dx, dy);
                    if (IsFloorCell(n)) continue;
                    float x0 = origin.x + n.x * C, z0 = origin.y + n.y * C;
                    float qx = Mathf.Clamp(px, x0, x0 + C), qz = Mathf.Clamp(pz, z0, z0 + C);
                    best = Mathf.Min(best, new Vector2(px - qx, pz - qz).magnitude);
                }
            return best;
        }

        /// 벽에서 밀어내는 힘(수평, Unity 좌표, 크기 0~1)
        public Vector3 WallPush(Vector3 p, float maxd = 1.2f)
        {
            var c = CellOf(p);
            int r = Mathf.CeilToInt(maxd / C) + 1;
            float px = p.x, pz = -p.z;
            var acc = Vector2.zero;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    var n = c + new Vector2Int(dx, dy);
                    if (IsFloorCell(n)) continue;
                    float x0 = origin.x + n.x * C, z0 = origin.y + n.y * C;
                    var q = new Vector2(Mathf.Clamp(px, x0, x0 + C), Mathf.Clamp(pz, z0, z0 + C));
                    var away = new Vector2(px, pz) - q;
                    float d = away.magnitude;
                    if (d < maxd && d > 0.001f) acc += away / d * ((maxd - d) / maxd);
                }
            acc = Vector2.ClampMagnitude(acc, 1f);
            return new Vector3(acc.x, 0f, -acc.y);
        }

        // ───────── 생성

        public void Generate(Rng rng, string forceShape = "", int nRooms = 5)
        {
            fields.Clear(); rooms.Clear(); links.Clear();
            rewardRoom = -1; chestRect = new RectInt(); chestCorr.Clear(); chestDir = Vector2Int.zero;
            if (forceShape == "arena") GenArena(); else if (forceShape == "hall") GenHall(17, 21, 3); else if (forceShape == "god") GenHall(21, 14, 4);
            else
            {
                bool ok = false, temple = System.Array.IndexOf(TEMPLES, forceShape) >= 0; if (temple && ForcePlan != "") forceShape = ForcePlan;
                for (int attempt = 0; attempt < 30; attempt++)
                {
                    rooms.Clear(); links.Clear(); chestRect = new RectInt(); chestCorr.Clear();
                    if (temple && attempt < 6 ? GenTemple(forceShape, rng) : GenBsp(rng, nRooms)) { ok = true; break; }
                }
                if (!ok)
                {
                    Debug.LogWarning("BSP 실패 → 방 2개로");
                    rooms.Clear(); links.Clear();
                    GenBsp(rng, 2);
                }
            }
            AddPrepRoom();
        }

        void Alloc(int W, int H)
        {
            gw = W + 2; gh = H + 2;
            cells = new byte[gw * gh];
            roomOf = new int[gw * gh];
            for (int i = 0; i < roomOf.Length; i++) roomOf[i] = -1;
            origin = new Vector2(-gw * C * 0.5f, -gh * C * 0.5f);
        }

        /// 로비: 준비방 없이 마을(102 × 62m 안에 광장 · 거리 · 다리 · 스폰 언덕, 겉모습은 MapTown)
        public Vector2Int hub;   // 마을 가운데(분수) 칸
        public void GenerateLobby()
        {
            fields.Clear(); rooms.Clear(); links.Clear(); rewardRoom = -1; chestRect = new RectInt(); chestCorr.Clear(); prepRect = new RectInt();
            const int W = 51, H = 31; Alloc(W, H); shape = "lobby"; hub = new Vector2Int(26, 12);
            // 마을 가운데(분수)에서 잰 미터. +z = 북쪽
            bool In(float x, float z) => x * x + z * z < 14.6f * 14.6f                                  // 분수 광장
                || Mathf.Abs(x) <= 4f && z >= -20f && z <= 22f                                          // 남북 큰길
                || Mathf.Abs(x) <= 2f && z >= -30f && z <= -20f                                         // 돌다리
                || Mathf.Abs(x) <= 36f && Mathf.Abs(z) <= 4f                                            // 동서 거리
                || Mathf.Abs(x) >= 38f && Mathf.Abs(x) <= 50f && Mathf.Abs(z) <= 8f                     // 서쪽 시장 · 동쪽 뜰
                || x * x + (z + 34f) * (z + 34f) < 6.4f * 6.4f;                                         // 스폰 언덕
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                if (In((x + 1 - hub.x) * C, (hub.y - y - 1) * C)) { cells[(y + 1) * gw + x + 1] = 1; roomOf[(y + 1) * gw + x + 1] = 0; }
            rooms.Add(new Room { id = 0, rect = new RectInt(1, 1, W, H), shape = "lobby" }); startRoom = exitRoom = 0;
            PickSpawnAndGate(); doorCell = new Vector2Int(-1, -1); startCell = hub + new Vector2Int(0, 17);
        }

        void GenArena()
        {
            int W = 13, H = 15;
            Alloc(W, H);
            shape = "arena";
            float cx = (W - 1) * 0.5f, cy = (H - 1) * 0.5f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float ex = (x - cx) / (W * 0.5f), ey = (y - cy) / (H * 0.5f);
                    if (ex * ex + ey * ey <= 1f)
                    {
                        cells[(y + 1) * gw + (x + 1)] = 1;
                        roomOf[(y + 1) * gw + (x + 1)] = 0;
                    }
                }
            rooms.Add(new Room { id = 0, rect = new RectInt(1, 1, W, H), shape = "arena" });
            startRoom = 0; exitRoom = 0;
            PickSpawnAndGate();
        }

        /// 2스테이지 보스 방: 세트 = 남북으로 긴 신전 광장(34 × 42m), 라메스 = 거신 앞의 옆으로 넓은 단(42 × 28m). 모서리만 비스듬히 깎음
        void GenHall(int W, int H, int K)
        {
            Alloc(W, H); shape = "arena";
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                if (Mathf.Min(x, W - 1 - x) + Mathf.Min(y, H - 1 - y) < K) continue;
                cells[(y + 1) * gw + (x + 1)] = 1; roomOf[(y + 1) * gw + (x + 1)] = 0;
            }
            rooms.Add(new Room { id = 0, rect = new RectInt(1, 1, W, H), shape = "arena" }); startRoom = 0; exitRoom = 0; PickSpawnAndGate(); if (W > H) gateCell.x -= 5;   // 거신이 솟는 가운데를 비워 둠
        }

        void PickSpawnAndGate()
        {
            int cx = gw / 2;
            for (int y = gh - 1; y >= 0; y--)
            {
                int best = -1;
                for (int x = 0; x < gw; x++)
                    if (IsFloorCell(x, y) && IsFloorCell(x, y - 1) && (best < 0 || Mathf.Abs(x - cx) < Mathf.Abs(best - cx))) best = x;
                if (best >= 0) { spawnCell = new Vector2Int(best, y); break; }
            }
            for (int y = 0; y < gh; y++)
            {
                var bestRun = new Vector2Int(-1, 0);
                int x = 0;
                while (x < gw)
                {
                    if (IsFloorCell(x, y) && !IsFloorCell(x, y - 1))
                    {
                        int s = x;
                        while (x < gw && IsFloorCell(x, y) && !IsFloorCell(x, y - 1)) x++;
                        if (x - s > bestRun.y) bestRun = new Vector2Int(s, x - s);
                    }
                    else x++;
                }
                if (bestRun.y >= 3) { gateCell = new Vector2Int(bestRun.x + bestRun.y / 2, y); return; }
            }
        }

        // ───────── BSP

        class BNode { public RectInt r; public int a = -1, b = -1, room = -1, k; public string dir = ""; }

        bool GenBsp(Rng rng, int nRooms)
        {
            shape = "bsp";
            nRooms = Mathf.Max(nRooms, 2);
            float total = nRooms * LEAF_AREA * rng.Range(0.92f, 1.08f);
            float aspect = rng.Range(0.85f, 1.3f);
            int W = Mathf.Max(Mathf.RoundToInt(Mathf.Sqrt(total / aspect)), LEAF_MIN * 2);
            int H = Mathf.Max(Mathf.RoundToInt(total / W), LEAF_MIN * 2);
            Alloc(W, H);
            var nodes = new List<BNode> { new BNode { r = new RectInt(1, 1, W, H), k = nRooms } };
            var leaves = new List<int>();
            var todo = new List<int> { 0 };
            while (todo.Count > 0)
            {
                int ni = todo[0]; todo.RemoveAt(0);
                var r = nodes[ni].r;
                int k = nodes[ni].k;
                if (k <= 1) { leaves.Add(ni); continue; }
                int ka = k / 2;
                if (k % 2 == 1 && rng.Randf() < 0.5f) ka = k - ka;
                int kb = k - ka;
                string dir = r.width > r.height || (r.width == r.height && rng.Randf() < 0.5f) ? "v" : "h";
                int len = dir == "v" ? r.width : r.height;
                int lo = LEAF_MIN, hi = len - LEAF_MIN;
                if (hi < lo)
                {
                    dir = dir == "v" ? "h" : "v";
                    len = dir == "v" ? r.width : r.height;
                    hi = len - LEAF_MIN;
                    if (hi < lo) return false;
                }
                int cut = Mathf.Clamp(GRound(len * (float)ka / k * rng.Range(0.88f, 1.12f)), lo, hi);
                var ra = dir == "v" ? new RectInt(r.x, r.y, cut, r.height) : new RectInt(r.x, r.y, r.width, cut);
                var rb = dir == "v" ? new RectInt(r.x + cut, r.y, r.width - cut, r.height) : new RectInt(r.x, r.y + cut, r.width, r.height - cut);
                nodes[ni].dir = dir;
                nodes[ni].a = nodes.Count; nodes.Add(new BNode { r = ra, k = ka });
                nodes[ni].b = nodes.Count; nodes.Add(new BNode { r = rb, k = kb });
                todo.Add(nodes[ni].a); todo.Add(nodes[ni].b);
            }
            foreach (int li in leaves)
            {
                var lr = nodes[li].r;
                var inner = new RectInt(lr.x + 1, lr.y + 1, lr.width - 2, lr.height - 2);
                int w = Mathf.Min(inner.width, ROOM_MAX), h = Mathf.Min(inner.height, ROOM_MAX);
                int x0 = inner.x + rng.RangeI(0, inner.width - w);
                int y0 = inner.y + rng.RangeI(0, inner.height - h);
                int id = rooms.Count;
                string shp = ROOM_SHAPES[rng.Randi() % ROOM_SHAPES.Length];
                rooms.Add(new Room { id = id, rect = new RectInt(x0, y0, w, h), shape = shp });
                nodes[li].room = id;
            }
            foreach (var rm in rooms) rm.shape = CarveRoom(rm, rng);
            var order = new List<int>();
            for (int i = 0; i < nodes.Count; i++) if (nodes[i].a >= 0) order.Add(i);
            order.Reverse();
            foreach (int ni in order)
            {
                var A = SubtreeRooms(nodes, nodes[ni].a);
                var B = SubtreeRooms(nodes, nodes[ni].b);
                var best = BestLink(A, B, 99) ?? LLink(A, B);
                CarveLink(best);
                links.Add((best.ra, best.rb, false));
            }
            int nLoops = rooms.Count <= 5 ? 1 : 2;
            for (int k = 0; k < nLoops; k++)
            {
                var cands = new List<(int s, Link lk)>();
                for (int a = 0; a < rooms.Count; a++)
                    for (int b = a + 1; b < rooms.Count; b++)
                    {
                        if (Linked(a, b)) continue;
                        int hops = Hops(a, b);
                        if (hops < 3) continue;
                        var lk = BestLink(new List<int> { a }, new List<int> { b }, 4);
                        if (lk == null) continue;
                        cands.Add((hops * 10 - lk.len, lk));
                    }
                if (cands.Count == 0) break;
                cands.Sort((p, q) => q.s.CompareTo(p.s));
                var pick = cands[0].lk;
                CarveLink(pick);
                links.Add((pick.ra, pick.rb, true));
            }
            if (!Connected()) return false;
            if (!PickStart()) return false;
            PickExitAndReward();
            if (gateCell == Vector2Int.zero) return false;
            if (!AddChestRoom(rng)) return false;
            return true;
        }

        /// Godot round(): 0.5는 0에서 먼 쪽으로
        static int GRound(float v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);

        string CarveRoom(Room rm, Rng rng)
        {
            var r = rm.rect;
            int w = r.width, h = r.height;
            string shp = rm.shape;
            int id = rm.id;
            if (shp == "ring" && (w < 13 || h < 13)) shp = "cross";
            if (shp == "cross" && (w < 10 || h < 10)) shp = "ell";
            if (shp == "ell" && (w < 10 || h < 10)) shp = "tee";
            if (shp == "tee" && (w < 10 || h < 9)) shp = "octagon";
            if (shp == "octagon" && Mathf.Min(w, h) < 8) shp = "hall";
            Func<int, int, bool> keep = (x, y) => true;
            switch (shp)
            {
                case "octagon":
                    {
                        int cut = Mathf.Clamp(Mathf.Min(w, h) / 4, 2, 3);
                        keep = (x, y) => Mathf.Min(x, w - 1 - x) + Mathf.Min(y, h - 1 - y) >= cut;
                        break;
                    }
                case "cross":
                    {
                        int aw = Mathf.Max(6, GRound(w * 0.55f)), ah = Mathf.Max(6, GRound(h * 0.55f));
                        int ax = (w - aw) / 2, ay = (h - ah) / 2;
                        keep = (x, y) => (x >= ax && x < ax + aw) || (y >= ay && y < ay + ah);
                        break;
                    }
                case "ell":
                    {
                        int cw = w - Mathf.Max(6, GRound(w * 0.55f)), ch = h - Mathf.Max(6, GRound(h * 0.55f));
                        bool right = rng.Randf() < 0.5f, top = rng.Randf() < 0.5f;
                        keep = (x, y) =>
                        {
                            bool inX = right ? x >= w - cw : x < cw;
                            bool inY = top ? y < ch : y >= h - ch;
                            return !(inX && inY);
                        };
                        break;
                    }
                case "tee":
                    {
                        int sw = Mathf.Max(6, GRound(w * 0.5f)), bh = Mathf.Max(6, GRound(h * 0.5f));
                        int sx = (w - sw) / 2;
                        bool barTop = rng.Randf() < 0.5f;
                        keep = (x, y) => (barTop ? y < bh : y >= h - bh) || (x >= sx && x < sx + sw);
                        break;
                    }
                case "ring":
                    {
                        const int cw2 = 4;
                        keep = (x, y) => x < cw2 || y < cw2 || x >= w - cw2 || y >= h - cw2;
                        break;
                    }
            }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (keep(x, y))
                    {
                        int gx = r.x + x, gy = r.y + y;
                        cells[gy * gw + gx] = 1;
                        roomOf[gy * gw + gx] = id;
                    }
            return shp;
        }

        List<int> SubtreeRooms(List<BNode> nodes, int ni)
        {
            if (nodes[ni].a < 0) return new List<int> { nodes[ni].room };
            var o = SubtreeRooms(nodes, nodes[ni].a);
            o.AddRange(SubtreeRooms(nodes, nodes[ni].b));
            return o;
        }

        Link BestLink(List<int> A, List<int> B, int maxLen)
        {
            Link best = null;
            foreach (int ra in A)
                foreach (int rb in B)
                {
                    var a = rooms[ra].rect; var b = rooms[rb].rect;
                    foreach (bool horiz in new[] { true, false })
                    {
                        int lo = horiz ? Mathf.Max(a.y, b.y) : Mathf.Max(a.x, b.x);
                        int hi = horiz ? Mathf.Min(a.yMax, b.yMax) - CORR_W : Mathf.Min(a.xMax, b.xMax) - CORR_W;
                        if (hi < lo) continue;
                        float mid = (lo + hi) * 0.5f;
                        for (int s = lo; s <= hi; s++)
                        {
                            var lk = Straight(ra, rb, s, horiz);
                            if (lk == null || lk.len > maxLen) continue;
                            float score = lk.len * 10f + Mathf.Abs(s - mid);
                            if (best == null || score < best.score) { lk.score = score; best = lk; }
                        }
                    }
                }
            return best;
        }

        Link Straight(int ra, int rb, int s, bool horiz)
        {
            var a = rooms[ra].rect; var b = rooms[rb].rect;
            bool aFirst = horiz ? a.x < b.x : a.y < b.y;
            int r1 = aFirst ? ra : rb, r2 = aFirst ? rb : ra;
            int e1 = -1, e2 = 1 << 20;
            for (int k = 0; k < CORR_W; k++)
            {
                int line = s + k, last1 = -1, first2 = -1;
                int L = horiz ? gw : gh;
                for (int t = 0; t < L; t++)
                {
                    var c = horiz ? new Vector2Int(t, line) : new Vector2Int(line, t);
                    int rid = RoomAt(c);
                    if (rid == r1 && IsFloorCell(c)) last1 = t;
                    if (rid == r2 && IsFloorCell(c) && first2 < 0) first2 = t;
                }
                if (last1 < 0 || first2 < 0 || first2 <= last1) return null;
                e1 = k == 0 ? Mathf.Max(e1, last1) : Mathf.Min(e1, last1);
                e2 = k == 0 ? Mathf.Min(e2, first2) : Mathf.Max(e2, first2);
            }
            if (e2 <= e1) return null;
            var cs = new List<Vector2Int>();
            for (int t = e1 + 1; t < e2; t++)
                for (int k = 0; k < CORR_W; k++)
                {
                    var c = horiz ? new Vector2Int(t, s + k) : new Vector2Int(s + k, t);
                    if (IsFloorCell(c)) continue;
                    cs.Add(c);
                }
            foreach (var c in cs)
                foreach (var d in new[] { Vector2Int.zero, new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) })
                {
                    var n = c + d;
                    int rid = RoomAt(n);
                    if (rid >= 0 && rid != ra && rid != rb && IsFloorCell(n)) return null;
                }
            return new Link { ra = ra, rb = rb, cells = cs, len = e2 - e1 - 1 };
        }

        Link LLink(List<int> A, List<int> B)
        {
            Link best = null;
            float bd = float.PositiveInfinity;
            foreach (int ra in A)
                foreach (int rb in B)
                {
                    var ca = Center(rooms[ra].rect); var cb = Center(rooms[rb].rect);
                    int d = Mathf.Abs(ca.x - cb.x) + Mathf.Abs(ca.y - cb.y);
                    if (d < bd) { bd = d; best = new Link { ra = ra, rb = rb, a = NearestFloor(ra, ca), b = NearestFloor(rb, cb) }; }
                }
            var cs = new List<Vector2Int>();
            var p = best.a; var q = best.b;
            int x = p.x, y = p.y;
            while (x != q.x)
            {
                x += Math.Sign(q.x - x);
                for (int k = 0; k < CORR_W; k++) cs.Add(new Vector2Int(x, y + k));
            }
            while (y != q.y)
            {
                y += Math.Sign(q.y - y);
                for (int k = 0; k < CORR_W; k++) cs.Add(new Vector2Int(x + k, y));
            }
            best.cells = cs;
            best.len = cs.Count / CORR_W;
            return best;
        }

        Vector2Int NearestFloor(int r, Vector2Int c)
        {
            var best = c; int bd = 1 << 20;
            foreach (var f in RoomCells(r))
            {
                int d = Mathf.Abs(f.x - c.x) + Mathf.Abs(f.y - c.y);
                if (d < bd) { bd = d; best = f; }
            }
            return best;
        }

        void CarveLink(Link lk)
        {
            foreach (var c in lk.cells)
                if (c.x >= 1 && c.y >= 1 && c.x < gw - 1 && c.y < gh - 1 && !IsFloorCell(c)) cells[c.y * gw + c.x] = 1;
        }

        bool Linked(int a, int b)
        {
            foreach (var l in links) if ((l.a == a && l.b == b) || (l.a == b && l.b == a)) return true;
            return false;
        }

        public List<int> Neighbors(int r)
        {
            var o = new List<int>();
            foreach (var l in links) { if (l.a == r) o.Add(l.b); else if (l.b == r) o.Add(l.a); }
            return o;
        }

        int Hops(int a, int b)
        {
            var d = new Dictionary<int, int> { { a, 0 } };
            var q = new List<int> { a };
            while (q.Count > 0)
            {
                int c = q[0]; q.RemoveAt(0);
                if (c == b) return d[c];
                foreach (int n in Neighbors(c)) if (!d.ContainsKey(n)) { d[n] = d[c] + 1; q.Add(n); }
            }
            return 99;
        }

        bool PickStart()
        {
            var order = new List<int>();
            for (int i = 0; i < rooms.Count; i++) order.Add(i);
            order.Sort((a, b) => rooms[b].rect.yMax.CompareTo(rooms[a].rect.yMax));
            foreach (int r in order)
            {
                var rc = rooms[r].rect;
                int cx = Center(rc).x;
                for (int y = rc.yMax - 1; y > rc.y; y--)
                {
                    var xs = new List<int>();
                    for (int x = rc.x; x < rc.xMax; x++)
                        if (RoomAt(new Vector2Int(x, y)) == r && IsFloorCell(x, y) && IsFloorCell(x, y - 1) && RoomAt(new Vector2Int(x, y - 1)) == r) xs.Add(x);
                    if (xs.Count == 0) continue;
                    xs.Sort((a, b) => Mathf.Abs(a - cx).CompareTo(Mathf.Abs(b - cx)));
                    foreach (int x in xs)
                        if (PrepFree(new Vector2Int(x, y))) { startRoom = r; spawnCell = new Vector2Int(x, y); return true; }
                    break;
                }
            }
            return false;
        }

        bool PrepFree(Vector2Int sp)
        {
            for (int y = sp.y + 1; y < sp.y + 3 + PREP_H; y++)
                for (int x = sp.x - PREP_W / 2 - 1; x < sp.x + PREP_W / 2 + 2; x++)
                    if (IsFloorCell(x, y)) return false;
            return true;
        }

        void PickExitAndReward()
        {
            var f = Bfs(spawnCell);
            var dist = new List<int>();
            for (int r = 0; r < rooms.Count; r++)
            {
                int best = 1 << 20;
                foreach (var c in RoomCells(r)) { int v = f[c.y * gw + c.x]; if (v >= 0) best = Mathf.Min(best, v); }
                dist.Add(best);
            }
            var order = new List<int>();
            for (int i = 0; i < rooms.Count; i++) order.Add(i);
            order.Sort((a, b) => dist[b].CompareTo(dist[a]));
            gateCell = Vector2Int.zero;
            foreach (int r in order)
            {
                if (r == startRoom && rooms.Count > 1) continue;
                var g = GateIn(r);
                if (g != Vector2Int.zero) { exitRoom = r; gateCell = g; break; }
            }
            rewardRoom = -1;
            int bestd = -1;
            for (int r = 0; r < rooms.Count; r++)
            {
                if (r == startRoom || r == exitRoom) continue;
                bool deadEnd = Neighbors(r).Count == 1;
                int s = dist[r] + (deadEnd ? 1000 : 0);
                if (s > bestd) { bestd = s; rewardRoom = r; }
            }
            if (rewardRoom < 0) rewardRoom = exitRoom;
        }

        // ───────── 상자방

        bool AddChestRoom(Rng rng)
        {
            var f = Bfs(spawnCell);
            var dist = new Dictionary<int, int>();
            for (int r = 0; r < rooms.Count; r++)
            {
                int best = 1 << 20;
                foreach (var c in RoomCells(r)) { int v = f[c.y * gw + c.x]; if (v >= 0) best = Mathf.Min(best, v); }
                dist[r] = best;
            }
            var order = new List<int>();
            for (int r = 0; r < rooms.Count; r++) if (r != startRoom && r != exitRoom) order.Add(r);
            order.Sort((a, b) => dist[b].CompareTo(dist[a]));
            if (!order.Contains(exitRoom)) order.Add(exitRoom);
            if (!order.Contains(startRoom)) order.Add(startRoom);
            var dirs = new List<Vector2Int> { new Vector2Int(-1, 0), new Vector2Int(1, 0) };
            if (rng.Randf() < 0.5f) dirs.Reverse();
            dirs.Add(new Vector2Int(0, -1));
            dirs.Add(new Vector2Int(0, 1));
            foreach (int r in order)
                foreach (var d in dirs)
                {
                    var plan = ChestPlan(r, d);
                    if (plan != null) { CarveChest(plan.Value); rewardRoom = r; return true; }
                }
            return false;
        }

        struct ChestPlanT { public List<Vector2Int> corr, room; public Vector2Int dir; }

        ChestPlanT? ChestPlan(int r, Vector2Int d)
        {
            var rc = rooms[r].rect;
            var across = new Vector2Int(Mathf.Abs(d.y), Mathf.Abs(d.x));
            bool horiz = d.x != 0;
            int t0 = horiz ? rc.y : rc.x, t1 = horiz ? rc.yMax : rc.xMax;
            var edge = new Dictionary<int, Vector2Int>();
            for (int t = t0; t < t1; t++)
            {
                int depthLo = horiz ? rc.x : rc.y, depthHi = horiz ? rc.xMax : rc.yMax;
                bool fwd = d.x < 0 || d.y < 0;
                for (int k = fwd ? depthLo : depthHi - 1; fwd ? k < depthHi : k > depthLo - 1; k += fwd ? 1 : -1)
                {
                    var c = horiz ? new Vector2Int(k, t) : new Vector2Int(t, k);
                    if (RoomAt(c) == r && IsFloorCell(c)) { edge[t] = c; break; }
                }
            }
            int mid = (t0 + t1) / 2;
            var cands = new List<int>();
            for (int t = t0; t < t1 - CORR_W + 1; t++)
            {
                bool ok = true;
                for (int k = 0; k < CORR_W; k++)
                {
                    if (!edge.ContainsKey(t + k)) { ok = false; break; }
                    var e = edge[t + k];
                    var e0 = edge.ContainsKey(t) ? edge[t] : e;
                    if ((horiz && e.x != e0.x) || (!horiz && e.y != e0.y)) { ok = false; break; }
                }
                if (ok) cands.Add(t);
            }
            cands.Sort((a, b) => Mathf.Abs(a + CORR_W / 2 - mid).CompareTo(Mathf.Abs(b + CORR_W / 2 - mid)));
            var forbid = ChestForbidden();
            foreach (int t in cands)
            {
                var corr = new List<Vector2Int>();
                for (int k = 0; k < CORR_W; k++)
                {
                    var e = edge[t + k];
                    for (int s = 1; s <= CHEST_CORR; s++) corr.Add(e + d * s);
                }
                var cline = edge[t + CORR_W / 2];
                var room = new List<Vector2Int>();
                for (int s = CHEST_CORR + 1; s < CHEST_CORR + CHEST_D + 1; s++)
                    for (int j = -(CHEST_W / 2); j < CHEST_W / 2 + 1; j++) room.Add(cline + d * s + across * j);
                var mine = new HashSet<Vector2Int>(corr);
                foreach (var c in room) mine.Add(c);
                bool ok2 = true;
                var all = new List<Vector2Int>(corr); all.AddRange(room);
                foreach (var c in all)
                {
                    if (IsFloorCell(c) || forbid.Contains(c)) { ok2 = false; break; }
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            var n = c + new Vector2Int(dx, dy);
                            if (mine.Contains(n) || forbid.Contains(n))
                            {
                                if (forbid.Contains(n)) ok2 = false;
                                continue;
                            }
                            if (IsFloorCell(n) && RoomAt(n) != r) ok2 = false;
                            else if (IsFloorCell(n) && RoomAt(n) == r && !ChestMouth(c, d, edge, t)) ok2 = false;
                        }
                    if (!ok2) break;
                }
                if (ok2) return new ChestPlanT { corr = corr, room = room, dir = d };
            }
            return null;
        }

        bool ChestMouth(Vector2Int c, Vector2Int d, Dictionary<int, Vector2Int> edge, int t)
        {
            for (int k = 0; k < CORR_W; k++) if (c == edge[t + k] + d) return true;
            return false;
        }

        HashSet<Vector2Int> ChestForbidden()
        {
            var o = new HashSet<Vector2Int>();
            for (int y = spawnCell.y + 1; y < spawnCell.y + 3 + PREP_H + 1; y++)
                for (int x = spawnCell.x - PREP_W / 2 - 2; x < spawnCell.x + PREP_W / 2 + 3; x++) o.Add(new Vector2Int(x, y));
            if (gateCell != Vector2Int.zero)
                for (int y = gateCell.y - 3; y < gateCell.y; y++)
                    for (int x = gateCell.x - 3; x < gateCell.x + 4; x++) o.Add(new Vector2Int(x, y));
            return o;
        }

        void CarveChest(ChestPlanT plan)
        {
            var all = new List<Vector2Int>(plan.corr); all.AddRange(plan.room);
            var mn = new Vector2Int(1 << 20, 1 << 20); var mx = new Vector2Int(-(1 << 20), -(1 << 20));
            foreach (var c in all) { mn = Vector2Int.Min(mn, c); mx = Vector2Int.Max(mx, c); }
            int gl = Mathf.Max(0, 1 - mn.x), gt = Mathf.Max(0, 1 - mn.y), gr = Mathf.Max(0, mx.x - (gw - 2)), gb = Mathf.Max(0, mx.y - (gh - 2));
            Grow(gl, gt, gr, gb);
            var off = new Vector2Int(gl, gt);
            chestCorr.Clear();
            foreach (var c in plan.corr) { var q = c + off; cells[q.y * gw + q.x] = 1; chestCorr.Add(q); }
            var rmn = new Vector2Int(1 << 20, 1 << 20); var rmx = new Vector2Int(-(1 << 20), -(1 << 20));
            foreach (var c in plan.room)
            {
                var q = c + off; cells[q.y * gw + q.x] = 1;
                rmn = Vector2Int.Min(rmn, q); rmx = Vector2Int.Max(rmx, q);
            }
            chestRect = new RectInt(rmn, rmx - rmn + Vector2Int.one);
            chestDir = plan.dir;
            fields.Clear();
        }

        void Grow(int l, int t, int r, int b)
        {
            if (l + t + r + b == 0) return;
            int nw = gw + l + r, nh = gh + t + b;
            var nc = new byte[nw * nh];
            var nr = new int[nw * nh];
            for (int i = 0; i < nr.Length; i++) nr[i] = -1;
            for (int y = 0; y < gh; y++)
                for (int x = 0; x < gw; x++)
                {
                    nc[(y + t) * nw + x + l] = cells[y * gw + x];
                    nr[(y + t) * nw + x + l] = roomOf[y * gw + x];
                }
            cells = nc; roomOf = nr; gw = nw; gh = nh;
            var off = new Vector2Int(l, t);
            foreach (var rm in rooms) rm.rect = new RectInt(rm.rect.position + off, rm.rect.size);
            spawnCell += off; gateCell += off;
            origin = new Vector2(-gw * C * 0.5f, -gh * C * 0.5f);
            fields.Clear();
        }

        Vector2Int GateIn(int r)
        {
            var rc = rooms[r].rect;
            int cx = Center(rc).x;
            for (int y = rc.y; y < rc.yMax; y++)
            {
                var best = Vector2Int.zero; int bd = 1 << 20;
                int x = rc.x;
                while (x < rc.xMax)
                {
                    if (GateOk(new Vector2Int(x, y), r))
                    {
                        int s = x;
                        while (x < rc.xMax && GateOk(new Vector2Int(x, y), r)) x++;
                        if (x - s >= 3)
                        {
                            int m = s + (x - s) / 2;
                            if (Mathf.Abs(m - cx) < bd) { bd = Mathf.Abs(m - cx); best = new Vector2Int(m, y); }
                        }
                    }
                    else x++;
                }
                if (best != Vector2Int.zero) return best;
            }
            return Vector2Int.zero;
        }

        bool GateOk(Vector2Int c, int r) => RoomAt(c) == r && IsFloorCell(c) && !IsFloorCell(c.x, c.y - 1) && IsFloorCell(c.x, c.y + 1) && IsFloorCell(c.x, c.y + 2);

        void AddPrepRoom()
        {
            doorClosed = false;
            int sy = spawnCell.y;
            int need = sy + 2 + PREP_H + 1;
            if (need > gh)
            {
                var nc = new byte[gw * need];
                var nr = new int[gw * need];
                for (int i = 0; i < nr.Length; i++) nr[i] = -1;
                for (int i = 0; i < cells.Length; i++) { nc[i] = cells[i]; nr[i] = roomOf[i]; }
                cells = nc; roomOf = nr; gh = need;
            }
            doorCell = new Vector2Int(spawnCell.x, sy + 1);
            cells[doorCell.y * gw + doorCell.x] = 1;
            int x0 = Mathf.Clamp(spawnCell.x - PREP_W / 2, 1, gw - 1 - PREP_W);
            prepRect = new RectInt(x0, sy + 2, PREP_W, PREP_H);
            for (int y = prepRect.y; y < prepRect.yMax; y++)
                for (int x = prepRect.x; x < prepRect.xMax; x++) cells[y * gw + x] = 1;
            startCell = new Vector2Int(spawnCell.x, sy + 2 + PREP_H / 2);
            origin = new Vector2(-gw * C * 0.5f, -gh * C * 0.5f);
        }

        bool Connected()
        {
            var all = FloorCells();
            if (all.Count == 0) return false;
            var f = Bfs(all[0]);
            foreach (var c in all) if (f[c.y * gw + c.x] < 0) return false;
            return true;
        }

        // ───────── 시야 / 길찾기

        public bool HasLos(Vector3 a, Vector3 b)
        {
            var d = new Vector2(b.x - a.x, b.z - a.z);
            int n = Mathf.CeilToInt(d.magnitude / 0.4f);
            for (int i = 1; i < n; i++)
            {
                float t = (float)i / n;
                if (!IsFloor(new Vector3(a.x + d.x * t, 0, a.z + d.y * t))) return false;
            }
            return true;
        }

        public bool HasClearPath(Vector3 a, Vector3 b, float r = 0.45f)
        {
            if (!HasLos(a, b)) return false;
            var d = new Vector3(b.x - a.x, 0, b.z - a.z);
            if (d.magnitude < 0.01f) return true;
            var side = new Vector3(-d.z, 0, d.x).normalized * r;
            return HasLos(a + side, b + side) && HasLos(a - side, b - side);
        }

        int[] Bfs(Vector2Int start)
        {
            var f = new int[gw * gh];
            for (int i = 0; i < f.Length; i++) f[i] = -1;
            if (!IsFloorCell(start)) return f;
            f[start.y * gw + start.x] = 0;
            var q = new List<Vector2Int> { start };
            int head = 0;
            while (head < q.Count)
            {
                var c = q[head++];
                int dist = f[c.y * gw + c.x];
                foreach (var d in D4)
                {
                    var n = c + d;
                    if (IsFloorCell(n) && f[n.y * gw + n.x] < 0) { f[n.y * gw + n.x] = dist + 1; q.Add(n); }
                }
            }
            return f;
        }

        int[] Field(Vector2Int target)
        {
            if (!fields.TryGetValue(target, out var f))
            {
                if (fields.Count > 24) fields.Clear();
                f = Bfs(target);
                fields[target] = f;
            }
            return f;
        }

        /// 바닥을 따라 걸어서 가는 거리(m). 못 가면 Infinity.
        public float PathDist(Vector3 a, Vector3 b)
        {
            var ca = FloorNear(CellOf(a)); var cb = FloorNear(CellOf(b));
            if (ca.x < 0 || cb.x < 0) return float.PositiveInfinity;
            var f = Field(cb);
            int v = f[ca.y * gw + ca.x];
            return v < 0 ? float.PositiveInfinity : v * C;
        }

        public Vector2Int FloorNear(Vector2Int c)
        {
            if (IsFloorCell(c)) return c;
            foreach (var d in new[] { new Vector2Int(0, 1), new Vector2Int(0, -1), new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(1, 1), new Vector2Int(-1, -1), new Vector2Int(1, -1), new Vector2Int(-1, 1) })
                if (IsFloorCell(c + d)) return c + d;
            return new Vector2Int(-1, -1);
        }

        static readonly Vector2Int[] D8 = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1), new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1) };

        /// from에서 to로 가려면 지금 어느 쪽으로 걸어야 하는지(Unity 좌표 단위 벡터)
        public Vector3 Steer(Vector3 from, Vector3 to)
        {
            var direct = new Vector3(to.x - from.x, 0, to.z - from.z);
            if (direct.magnitude < 0.01f) return Vector3.zero;
            if (HasClearPath(from, to, STEER_R)) return direct.normalized;
            var tc = FloorNear(CellOf(to));
            var c = FloorNear(CellOf(from));
            if (c.x < 0 || tc.x < 0) return direct.normalized;
            var f = Field(tc);
            var best = c;
            int bestD = f[c.y * gw + c.x];
            foreach (var d in D8)
            {
                var n = c + d;
                if (!IsFloorCell(n)) continue;
                if (d.x != 0 && d.y != 0 && (!IsFloorCell(c.x + d.x, c.y) || !IsFloorCell(c.x, c.y + d.y))) continue;
                int nd = f[n.y * gw + n.x];
                if (nd >= 0 && nd < bestD) { bestD = nd; best = n; }
            }
            if (best == c) return direct.normalized;
            var aim = Center(best);
            var nxt = best;
            foreach (var d in D4)
            {
                var n2 = best + d;
                if (IsFloorCell(n2) && f[n2.y * gw + n2.x] >= 0 && f[n2.y * gw + n2.x] < f[nxt.y * gw + nxt.x]) nxt = n2;
            }
            if (nxt != best && HasClearPath(from, Center(nxt), STEER_R)) aim = Center(nxt);
            var dir = new Vector3(aim.x - from.x, 0, aim.z - from.z);
            return dir.magnitude > 0.01f ? dir.normalized : direct.normalized;
        }

        public int LowestRoom()
        {
            int best = 0;
            for (int r = 0; r < rooms.Count; r++) if (rooms[r].rect.yMax > rooms[best].rect.yMax) best = r;
            return best;
        }
    }
}
