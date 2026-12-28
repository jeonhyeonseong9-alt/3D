using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Ptc
{
    /// 거대한 돔이 덮은 지하 궁전. 칸 배치(Dungeon)는 그대로 쓰고 겉모습만 새로 지음.
    /// 방 = 안개 낭떠러지에서 솟은 돌섬(벽 · 무너진 벽 · 트인 난간이 섞임), 통로 = 다리. 모서리는 1m 깎아 계단 모양 가장자리가 곧은 빗변이 됨.
    public partial class Level
    {
        /// 시야를 막는 층: 트인 난간 너머(낭떠러지 건너)로는 예전 벽처럼 서로 못 봄
        public const int LosMask = (1 << 0) | (1 << BARS_LAYER);
        /// 2스테이지: 모래빛 피라미드. 1스테이지의 보라 · 파랑 바탕을 모래 · 금 · 터키석으로 바꿔 칠함(셰이더 PtcFog의 Warm과 같은 식)
        public static bool Sand;
        public static Color Warm(Color c)
        {
            if (!Sand) return c; var l = c.linear; float hi = Mathf.Max(l.r, Mathf.Max(l.g, l.b)), lo = Mathf.Min(l.r, Mathf.Min(l.g, l.b)), b = Mathf.Max(l.b, 1e-4f), w = G.Smooth(Mathf.Clamp01((l.b - Mathf.Max(l.r, l.g)) / b * 10f)); if (w <= 0f) return c;
            float lum = 0.2126f * l.r + 0.7152f * l.g + 0.0722f * l.b, s = (hi - lo) / Mathf.Max(hi, 1e-4f), k = G.Smooth(Mathf.Clamp01(((l.g - l.r) / b - 0.08f) / 0.16f));
            var d = Color.Lerp(new Color(1.62f, 0.89f, 0.22f), new Color(0.34f, 1.15f, 1.02f), k); var o = Color.Lerp(l, new Color(lum * Mathf.Lerp(1f, d.r, s), lum * Mathf.Lerp(1f, d.g, s), lum * Mathf.Lerp(1f, d.b, s)), w).gamma; o.a = c.a; return o;
        }
        static readonly Color AMB_V = G.C("949ff8") * 0.66f, FOG_V = G.C("403a90"), AMB_S = G.C("e6c49a") * 0.58f, FOG_S = G.C("a67f50");
        static readonly Color AMB_H1 = G.C("e0ab98") * 0.55f, AMB_H2 = G.C("e2bd92") * 0.56f, FOG_H1 = G.C("6e3a34"), FOG_H2 = G.C("8f6234");
        public static Color AMB => Town ? AMB_T : Hall == 1 ? AMB_H1 : Hall == 2 ? AMB_H2 : Sand ? AMB_S : AMB_V;
        public static Color FOG => Town ? FOG_T : Hall == 1 ? FOG_H1 : Hall == 2 ? FOG_H2 : Sand ? FOG_S : FOG_V;
        const float BASE_Y = -1.35f, MIST_Y = -8.4f, DEEP_Y = -9f, CHAMFER = 1f, WALL_T = 0.9f, EDGE_T = 0.6f;
        // BASE_Y 기둥 · 석상의 밑돌이 놓이는 높이, MIST_Y 안개 바닥 층, DEEP_Y 안개에 잠긴 돌의 밑동 끝
        const int R_CORR = -1, R_PREP = -2, R_CHEST = -3, R_DOOR = -4;

        class Side { public Vector3 a, b, n, ao, bo; public float len, u; public int region, loop; public Vector3 Dir => (b - a) / Mathf.Max(len, 0.001f); public Vector3 Dir2() => (b - a).normalized; }
        enum BK { Wall, Broken, Open }
        class Bay
        {
            public Side s; public float s0, s1, h0, h1; public BK kind; public bool must, gate, used; public MapStyle st; public int mod;   // mod 0 없음, 1 창, 2 벽감, 3 큰 조형물
            public float W => s1 - s0;
            public Vector3 At(float k) => s.a + s.Dir * Mathf.Lerp(s0, s1, k);
            public Vector3 Mid => At(0.5f);
            public Quaternion Rot => Quaternion.LookRotation(s.n);
        }
        class Mouth { public Vector3 a, b, outw; public int room; public bool chest; }

        readonly List<Side> sides = new List<Side>();
        readonly List<Bay> bays = new List<Bay>();
        readonly List<Mouth> mouths = new List<Mouth>();
        readonly Dictionary<int, MapStyle> styles = new Dictionary<int, MapStyle>();
        readonly Dictionary<MapStyle, MapMesh> floorM = new Dictionary<MapStyle, MapMesh>(), wallM = new Dictionary<MapStyle, MapMesh>();
        MapMesh stone, props, planks, far;   // 돌 구조물 · 조형물 · 널다리 · 먼 큰 기둥(그림자 없음)
        // 방 · 구역마다 메시를 나눔: 화면 밖 구역은 그리지 않음
        class Chunk { public readonly MapMesh stone = new MapMesh(), props = new MapMesh(), far = new MapMesh(); }
        readonly Dictionary<int, Chunk> chunks = new Dictionary<int, Chunk>();
        void Use(int key) { if (!chunks.TryGetValue(key, out var c)) chunks[key] = c = new Chunk(); stone = c.stone; props = c.props; far = c.far; }
        void UseAt(Vector3 p) => Use(1000 + Mathf.FloorToInt((p.x + 400f) / 26f) * 100 + Mathf.FloorToInt((p.z + 400f) / 26f));
        void Use(Bay b) { if (b.s.region == R_CORR) UseAt(b.Mid); else Use(b.s.region); }
        float[,] cutV; Texture2D ctl; Vector4 ctlRect;
        Mesh navFloor; Transform groundT;

        // ───────── 순서

        void BuildMap(Rng rng0)
        {
            var rng = new Rng(rng0.Randi());
            if (Town) { BuildTown(rng); return; }
            planks = new MapMesh(); Use(0);
            Trace();
            MakeCtl();
            PickStyles(rng);
            MakeBays(rng);
            MapFloor();
            MapMouths(rng);
            PickModules(rng);
            MapShell(rng);
            MapPrep(rng);
            MapGate(rng);
            MapChestRoom(rng);
            MapLights(rng);
            MapRooms(rng);
            MapChasm(rng);
            BakeMap();
            MapNav();
            MapMood();
        }

        // ───────── 섬 가장자리: 칸 경계를 따라 한 바퀴 돌고 모서리를 깎음(바닥은 늘 진행 방향의 오른쪽)

        static readonly Vector2Int[] DIRS4 = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        /// 칸 c가 방 안이고, 문간 · 준비방 · 상자방 · 출구 근처가 아님
        bool PropCell(Vector2Int c)
        {
            if (!D.IsFloorCell(c) || D.IsPrepCell(c) || D.IsChestCell(c) || D.IsCorridor(c)) return false;
            return c != D.gateCell && c != D.doorCell && c != D.startCell && (D.Center(c) - gatePos).magnitude >= 3.5f;
        }

        int Region(Vector2Int c)
        {
            if (c == D.doorCell) return R_DOOR;
            if (D.IsPrepCell(c)) return R_PREP;
            if (D.IsChestCell(c)) return R_CHEST;
            int r = D.RoomAt(c);
            return r >= 0 ? r : R_CORR;
        }

        bool F(int x, int y) => D.IsFloorCell(x, y);
        Vector3 VertW(Vector2 g) => new Vector3(D.origin.x + g.x * Dungeon.C, 0f, -(D.origin.y + g.y * Dungeon.C));

        void Trace()
        {
            var outE = new Dictionary<Vector2Int, List<(Vector2Int d, Vector2Int c)>>();
            void E(int x, int y, int dx, int dy, Vector2Int c)
            {
                var k = new Vector2Int(x, y);
                if (!outE.TryGetValue(k, out var l)) outE[k] = l = new List<(Vector2Int, Vector2Int)>();
                l.Add((new Vector2Int(dx, dy), c));
            }
            for (int y = 0; y < D.gh; y++)
                for (int x = 0; x < D.gw; x++)
                {
                    if (!F(x, y)) continue;
                    var c = new Vector2Int(x, y);
                    if (!F(x, y - 1)) E(x, y, 1, 0, c);
                    if (!F(x + 1, y)) E(x + 1, y, 0, 1, c);
                    if (!F(x, y + 1)) E(x + 1, y + 1, -1, 0, c);
                    if (!F(x - 1, y)) E(x, y + 1, 0, -1, c);
                }
            var loops = new List<List<(Vector2Int v, Vector2Int d, Vector2Int c)>>();
            foreach (var key in new List<Vector2Int>(outE.Keys))
                while (outE[key].Count > 0)
                {
                    var lp = new List<(Vector2Int v, Vector2Int d, Vector2Int c)>();
                    var v = key; var e = outE[key][0]; outE[key].RemoveAt(0);
                    lp.Add((v, e.d, e.c)); v += e.d;
                    while (v != key || lp.Count < 4)
                    {
                        var l = outE[v]; if (l.Count == 0) break;
                        int pick = 0;
                        for (int i = 0; i < l.Count; i++) if (l[i].c == lp[lp.Count - 1].c) pick = i;   // 대각선으로만 닿은 칸은 따로 돎
                        e = l[pick]; l.RemoveAt(pick);
                        lp.Add((v, e.d, e.c)); v += e.d;
                    }
                    int s = 0; while (s < lp.Count && lp[s].d == lp[(s + lp.Count - 1) % lp.Count].d) s++;
                    var rot = new List<(Vector2Int v, Vector2Int d, Vector2Int c)>();
                    for (int i = 0; i < lp.Count; i++) rot.Add(lp[(s + i) % lp.Count]);
                    loops.Add(rot);
                }
            // 모서리마다 깎는 길이
            cutV = new float[D.gw + 1, D.gh + 1];
            for (int x = 0; x <= D.gw; x++) for (int y = 0; y <= D.gh; y++) cutV[x, y] = -1f;
            var runs = new List<List<(int i, int j)>>();
            foreach (var lp in loops)
            {
                var rs = new List<(int, int)>(); int i = 0;
                while (i < lp.Count) { int j = i; while (j < lp.Count && lp[j].d == lp[i].d) j++; rs.Add((i, j)); i = j; }
                runs.Add(rs);
                for (int r = 0; r < rs.Count; r++)
                {
                    var (i0, j0) = rs[r]; var (i1, j1) = rs[(r + rs.Count - 1) % rs.Count];
                    var v = lp[i0].v; float cut = Mathf.Min(CHAMFER, Mathf.Min(j0 - i0, j1 - i1) * Dungeon.C * 0.5f);
                    if (Sharp(v, lp[i0].d, lp[i1].d)) cut = 0f;
                    cutV[v.x, v.y] = cutV[v.x, v.y] < 0f ? cut : Mathf.Min(cutV[v.x, v.y], cut);
                }
            }
            for (int q = 0; q < loops.Count; q++)
            {
                var lp = loops[q]; var rs = runs[q]; var ls = new List<Side>();
                void Add(Vector2 a, Vector2 b, int region)
                {
                    if ((b - a).magnitude < 0.004f) return;
                    var s = new Side { a = VertW(a), b = VertW(b), region = region, loop = q };
                    if (ls.Count > 0) { var p = ls[ls.Count - 1]; if (p.region == region && Vector3.Dot(p.Dir2(), s.Dir2()) > 0.9999f) { p.b = s.b; return; } }
                    ls.Add(s);
                }
                for (int r = 0; r < rs.Count; r++)
                {
                    var (i0, j0) = rs[r]; var prev = lp[(i0 + lp.Count - 1) % lp.Count]; var cur = lp[i0];
                    float c0 = cutV[cur.v.x, cur.v.y] / Dungeon.C; var vEnd = lp[j0 - 1].v + cur.d; float c1 = cutV[vEnd.x, vEnd.y] / Dungeon.C;
                    Vector2 V = cur.v, dp = prev.d, dc = cur.d;
                    if (c0 > 0f)
                    {
                        var mid = V + (dc - dp) * c0 * 0.5f; var g = (dp + dc).normalized; var inn = new Vector2(-g.y, g.x);
                        var cell = Vector2Int.FloorToInt(mid + inn * 0.2f);
                        Add(V - dp * c0, V + dc * c0, F(cell.x, cell.y) ? Region(cell) : Region(cur.c));
                    }
                    for (int k = i0; k < j0; k++)
                    {
                        float t0 = Mathf.Max(k - i0, c0), t1 = Mathf.Min(k - i0 + 1, j0 - i0 - c1);
                        if (t1 > t0) Add(V + dc * t0, V + dc * t1, Region(lp[k].c));
                    }
                }
                if (ls.Count > 1 && ls[0].region == ls[ls.Count - 1].region && Vector3.Dot(ls[0].Dir2(), ls[ls.Count - 1].Dir2()) > 0.9999f) { ls[0].a = ls[ls.Count - 1].a; ls.RemoveAt(ls.Count - 1); }
                float u = 0f;
                foreach (var s in ls) { s.len = (s.b - s.a).magnitude; var d = s.Dir; s.n = new Vector3(d.z, 0f, -d.x); s.u = u; u += s.len; }
                for (int i = 0; i < ls.Count; i++)
                {
                    var p = ls[(i + ls.Count - 1) % ls.Count]; var s = ls[i];
                    var o = s.a - (p.n + s.n) / (1f + Mathf.Max(Vector3.Dot(p.n, s.n), -0.5f)) * WALL_T;
                    s.ao = o; p.bo = o;
                }
                sides.AddRange(ls);
            }
        }

        /// 깎지 않는 모서리: 준비방 문간, 출구 옆, 통로가 방에 닿는 곳(기둥이 섬)
        bool Sharp(Vector2Int v, Vector2Int dCur, Vector2Int dPrev)
        {
            bool room = false, corr = false;
            for (int dy = -1; dy <= 0; dy++)
                for (int dx = -1; dx <= 0; dx++)
                {
                    var c = new Vector2Int(v.x + dx, v.y + dy);
                    if (c == D.doorCell || c == D.gateCell) return true;
                    if (!D.IsFloorCell(c)) continue;
                    if (Region(c) == R_CORR) corr = true; else room = true;
                }
            bool concave = dPrev.x * dCur.y - dPrev.y * dCur.x < 0;
            return concave && room && corr;
        }

        // ───────── 가장자리까지 거리 그림(바닥 그늘 · 이끼 · 테두리 타일이 씀): r 안쪽, g 바깥, 4m = 1

        bool InFloor(float gx, float gy)
        {
            int cx = Mathf.FloorToInt(gx), cy = Mathf.FloorToInt(gy); bool f = F(cx, cy);
            int vx = Mathf.RoundToInt(gx), vy = Mathf.RoundToInt(gy);
            if (vx < 0 || vy < 0 || vx > D.gw || vy > D.gh) return f;
            float cut = cutV[vx, vy]; if (cut <= 0f || (Mathf.Abs(gx - vx) + Mathf.Abs(gy - vy)) * Dungeon.C >= cut) return f;
            int ox = vx > cx ? 1 : -1, oy = vy > cy ? 1 : -1;
            if (f) return F(cx + ox, cy) || F(cx, cy + oy);
            return F(cx + ox, cy) && F(cx, cy + oy) && F(cx + ox, cy + oy);
        }

        void MakeCtl()
        {
            const float PAD = 6f, PX = 0.25f, BIN = 4f;
            float x0 = D.origin.x - PAD, z0 = -(D.origin.y + D.gh * Dungeon.C) - PAD, w = D.gw * Dungeon.C + PAD * 2f, h = D.gh * Dungeon.C + PAD * 2f;
            int W = Mathf.CeilToInt(w / PX), H = Mathf.CeilToInt(h / PX), bw = Mathf.CeilToInt(w / BIN) + 1, bh = Mathf.CeilToInt(h / BIN) + 1;
            var bin = new List<Side>[bw * bh];
            foreach (var s in sides)
            {
                int ax = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(s.a.x, s.b.x) - 4f - x0) / BIN), 0, bw - 1), bx = Mathf.Clamp(Mathf.FloorToInt((Mathf.Max(s.a.x, s.b.x) + 4f - x0) / BIN), 0, bw - 1);
                int az = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(s.a.z, s.b.z) - 4f - z0) / BIN), 0, bh - 1), bz = Mathf.Clamp(Mathf.FloorToInt((Mathf.Max(s.a.z, s.b.z) + 4f - z0) / BIN), 0, bh - 1);
                for (int j = az; j <= bz; j++) for (int i = ax; i <= bx; i++) (bin[j * bw + i] ??= new List<Side>()).Add(s);
            }
            var px = new byte[W * H * 2];
            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    float x = x0 + (i + 0.5f) * PX, z = z0 + (j + 0.5f) * PX, best = 16f;
                    var l = bin[Mathf.FloorToInt((z - z0) / BIN) * bw + Mathf.FloorToInt((x - x0) / BIN)];
                    if (l != null)
                        foreach (var s in l)
                        {
                            float dx = s.b.x - s.a.x, dz = s.b.z - s.a.z, k = Mathf.Clamp01(((x - s.a.x) * dx + (z - s.a.z) * dz) / (s.len * s.len));
                            float ex = s.a.x + dx * k - x, ez = s.a.z + dz * k - z, dd = ex * ex + ez * ez;
                            if (dd < best) best = dd;
                        }
                    byte q = (byte)Mathf.Clamp(Mathf.Sqrt(best) * 0.25f * 255f, 0f, 255f);
                    bool ins = InFloor((x - D.origin.x) / Dungeon.C, (-z - D.origin.y) / Dungeon.C);
                    px[(j * W + i) * 2] = ins ? q : (byte)0; px[(j * W + i) * 2 + 1] = ins ? (byte)0 : q;
                }
            ctl = new Texture2D(W, H, TextureFormat.RG16, false, true) { name = "mapCtl", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            ctl.SetPixelData(px, 0); ctl.Apply(false, true);
            ctlRect = new Vector4(x0, z0, 1f / (W * PX), 1f / (H * PX));
        }

        // ───────── 테마

        MapStyle Style(int region) => styles.TryGetValue(region, out var s) ? s : styles[R_CORR];

        void PickStyles(Rng rng)
        {
            styles[R_CORR] = MapStyle.Get("bridge"); styles[R_PREP] = MapStyle.Get("prep"); styles[R_DOOR] = styles[R_PREP]; styles[R_CHEST] = MapStyle.Get("vault");
            var bag = new List<string>(Sand ? MapStyle.SAND_ROOMS : MapStyle.ROOMS); rng.Shuffle(bag);
            if (TestThemes != null) for (int i = TestThemes.Length - 1; i >= 0; i--) { bag.Remove(TestThemes[i]); bag.Insert(0, TestThemes[i]); }
            for (int i = 0; i < D.rooms.Count; i++) styles[i] = MapStyle.Get(D.rooms[i].shape == "arena" ? "arena" : D.rooms[i].shape == "lobby" ? "throne" : bag[i % bag.Count]);
            foreach (var s in styles.Values)
            {
                if (s.floorMat) continue;
                s.floorMat = MapStyle.Mat(1, s.fA, s.fB, s.fC, s.fLine, s.moss, s.mossK, s.turn, s.row, s.wide, ctl, ctlRect);
                if (s.id != "bridge") { var bd = Color.Lerp(s.fB, s.wB, 0.42f); bd.a = 1f; s.floorMat.SetColor("_Band", bd); s.floorMat.SetColor("_BandHi", Color.Lerp(s.fA, s.cap, 0.42f)); }   // 벽 색을 섞은 테두리 타일
                s.wallMat = MapStyle.Mat(2, s.wA, s.wB, s.wC, s.wLine, s.moss, s.mossK, 0f, Sand ? 0.88f : 0.44f, Sand ? 1.84f : 0.92f, ctl, ctlRect);   // 2스테이지는 큰 돌덩이(걷히는 칸 0.44 · 0.92의 두 배라 잘린 선과 맞음)
                var wb = Color.Lerp(s.trim, s.wA, 0.35f); wb.a = 1f; s.wallMat.SetColor("_Band", wb); s.wallMat.SetColor("_BandHi", s.cap);   // 궁전 띠장식
            }
        }
        public static string[] TestThemes;   // 촬영 · 시험용: 방 번호 순서대로 테마 지정

        MapMesh FloorOf(MapStyle s) => floorM.TryGetValue(s, out var m) ? m : floorM[s] = new MapMesh();
        MapMesh WallOf(MapStyle s) => wallM.TryGetValue(s, out var m) ? m : wallM[s] = new MapMesh();

        // ───────── 벽 칸 나누기: 벽 · 무너진 벽 · 트인 난간

        bool FloorNear(Vector3 p, Vector3 outw, float maxd)
        {
            for (float d = 0.6f; d <= maxd; d += 0.8f) if (D.IsFloor(p + outw * d)) return true;
            return false;
        }

        void MakeBays(Rng rng)
        {
            var gateFace = D.Center(D.gateCell) + Vector3.forward * Dungeon.C * 0.5f;
            foreach (var s in sides)
            {
                bool hasGate = s.n.z < -0.9f && Mathf.Abs(s.a.z - gateFace.z) < 0.1f && gateFace.x > Mathf.Min(s.a.x, s.b.x) && gateFace.x < Mathf.Max(s.a.x, s.b.x);
                var cuts = new List<float> { 0f };
                if (hasGate)
                {
                    float g = Vector3.Dot(gateFace - s.a, s.Dir), g0 = Mathf.Max(g - 2.7f, 0f), g1 = Mathf.Min(g + 2.7f, s.len);
                    Divide(cuts, 0f, g0); if (g0 > 0.3f) cuts.Add(g0); else g0 = 0f;
                    if (s.len - g1 > 0.3f) { cuts.Add(g1); Divide(cuts, g1, s.len); }
                    cuts.Add(s.len);
                }
                else { Divide(cuts, 0f, s.len); cuts.Add(s.len); }
                for (int i = 0; i < cuts.Count - 1; i++)
                {
                    var b = new Bay { s = s, s0 = cuts[i], s1 = cuts[i + 1], st = Style(s.region) };
                    if (b.W < 0.01f) continue;
                    b.gate = hasGate && Mathf.Abs((b.Mid - gateFace).x) < 2.4f;
                    b.must = b.gate || s.region == R_PREP || s.region == R_CHEST || s.region == R_DOOR || FloorNear(b.Mid, -s.n, 3.2f) || FloorNear(b.At(0.1f), -s.n, 2.2f) || FloorNear(b.At(0.9f), -s.n, 2.2f);
                    if (s.region == R_CORR) b.kind = b.must ? BK.Wall : BK.Open;
                    bays.Add(b);
                }
            }
            if (Hall > 0) foreach (var b in bays) if (b.s.region == 0 && !b.must) b.kind = BK.Open;   // 신전 광장: 네 면 모두 낮은 난간, 그 너머에 거상
            // 방마다 바깥(돔 · 기둥 · 낭떠러지)이 보이는 트인 곳: 둘레의 약 38%, 이어진 2~3칸씩
            for (int r = Hall > 0 ? D.rooms.Count : 0; r < D.rooms.Count; r++)
            {
                var mine = bays.FindAll(b => b.s.region == r); float total = 0f; foreach (var b in mine) total += b.W;
                float want = total * (D.rooms[r].shape == "arena" ? 0.45f : 0.38f), got = 0f;
                for (int tryN = 0; tryN < 40 && got < want; tryN++)
                {
                    int i0 = rng.RangeI(0, mine.Count - 1), i = i0; float len = 0f, max = rng.Range(6f, 11f); var run = new List<Bay>();
                    while (len < max && run.Count < mine.Count)
                    {
                        var b = mine[i % mine.Count];
                        if (b.must || b.kind != BK.Wall || (run.Count > 0 && (run[run.Count - 1].At(1f) - b.At(0f)).sqrMagnitude > 0.05f)) break;
                        run.Add(b); len += b.W; i++;
                    }
                    if (len < 5f) continue;
                    var before = mine[(i0 + mine.Count - 1) % mine.Count]; var after = mine[(i0 + run.Count) % mine.Count];
                    if (before.kind == BK.Open || after.kind == BK.Open) continue;
                    foreach (var b in run) b.kind = BK.Open;
                    got += len;
                    foreach (var b in new[] { before, after })
                        if (!b.must && b.W > 2.4f && b.kind == BK.Wall && rng.Randf() < 0.6f) b.kind = BK.Broken;
                }
                // 안뜰(고리 방의 가운데 구멍)은 늘 트임
                if (D.rooms[r].shape == "ring" || D.rooms[r].shape == "loop" || D.rooms[r].shape == "sunhall") { var c = D.Center(Dungeon.Center(D.rooms[r].rect)); foreach (var b in mine) if (Vector3.Dot(b.s.n, G.Flat(b.Mid - c)) > 0.5f && (b.Mid - c).magnitude < 9f) b.kind = BK.Open; }
            }
            // 벽 높이: 칸 경계마다 조금씩 다르고, 무너진 칸은 트인 쪽으로 낮아짐
            Bay prev = null;
            for (int i = 0; i < bays.Count; i++)
            {
                var b = bays[i];
                b.h0 = prev != null && prev.s.loop == b.s.loop && (prev.At(1f) - b.At(0f)).sqrMagnitude < 0.05f && prev.kind == BK.Wall ? prev.h1 : rng.Range(3.1f, 3.6f);
                b.h1 = b.gate || (prev != null && prev.gate) ? 3.4f : rng.Range(3.05f, 3.65f);
                if (b.s.region == R_CORR) { b.h0 = b.h1 = 2.9f; }
                prev = b;
            }
            foreach (var b in bays)
                if (b.kind == BK.Broken) { bool openAfter = NextTo(b, 1f)?.kind == BK.Open; if (openAfter) b.h1 = rng.Range(0.9f, 1.5f); else b.h0 = rng.Range(0.9f, 1.5f); }
        }

        Bay NextTo(Bay b, float end)
        {
            var p = b.At(end);
            foreach (var o in bays) if (o != b && o.s.loop == b.s.loop && (o.At(1f - end) - p).sqrMagnitude < 0.02f) return o;
            return null;
        }

        static void Divide(List<float> cuts, float a, float b)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt((b - a) / 3.7f));
            for (int i = 1; i < n; i++) cuts.Add(Mathf.Lerp(a, b, i / (float)n));
        }

        // ───────── 바닥

        void MapFloor()
        {
            var nv = new List<Vector3>(); var nt = new List<int>();
            void Poly(List<Vector3> p, int region, Vector2Int cell)
            {
                int b0 = nv.Count; nv.AddRange(p);
                for (int i = 1; i < p.Count - 1; i++)
                {
                    if (Vector3.Cross(p[i] - p[0], p[i + 1] - p[0]).y >= 0f) { nt.Add(b0); nt.Add(b0 + i); nt.Add(b0 + i + 1); }
                    else { nt.Add(b0); nt.Add(b0 + i + 1); nt.Add(b0 + i); }
                }
                if (region == R_CORR && PlankAxis(cell, out bool alongX)) planks.Poly(p, Vector3.up, q => alongX ? new Vector2(q.z, q.x) : new Vector2(q.x, q.z));
                else FloorOf(Style(region)).Poly(p, Vector3.up);
            }
            float Cut(int x, int y) => Mathf.Max(cutV[x, y], 0f) / Dungeon.C;
            for (int y = 0; y < D.gh; y++)
                for (int x = 0; x < D.gw; x++)
                {
                    var c = new Vector2Int(x, y);
                    if (F(x, y))
                    {
                        var p = new List<Vector3>();
                        void Corner(int vx, int vy, int ox, int oy, Vector2 along0, Vector2 along1)
                        {
                            float k = !F(x + ox, y) && !F(x, y + oy) ? Cut(vx, vy) : 0f; var v = new Vector2(vx, vy);
                            if (k > 0f) { p.Add(VertW(v + along0 * k)); p.Add(VertW(v + along1 * k)); } else p.Add(VertW(v));
                        }
                        Corner(x, y, -1, -1, Vector2.up, Vector2.right);
                        Corner(x + 1, y, 1, -1, Vector2.left, Vector2.up);
                        Corner(x + 1, y + 1, 1, 1, Vector2.down, Vector2.left);
                        Corner(x, y + 1, -1, 1, Vector2.right, Vector2.down);
                        Poly(p, Region(c), c);
                    }
                    else
                        for (int k = 0; k < 4; k++)
                        {
                            int ox = (k & 1) != 0 ? 1 : -1, oy = (k & 2) != 0 ? 1 : -1;
                            if (!F(x + ox, y) || !F(x, y + oy) || !F(x + ox, y + oy)) continue;
                            int vx = x + (ox > 0 ? 1 : 0), vy = y + (oy > 0 ? 1 : 0); float q = Cut(vx, vy); if (q <= 0f) continue;
                            var dc = new Vector2Int(x + ox, y + oy); var v = new Vector2(vx, vy);
                            Poly(new List<Vector3> { VertW(v), VertW(v + new Vector2(-ox * q, 0)), VertW(v + new Vector2(0, -oy * q)) }, Region(dc), dc);
                        }
                }
            navFloor = new Mesh { name = "navFloor", indexFormat = IndexFormat.UInt32 };
            navFloor.SetVertices(nv); navFloor.SetTriangles(nt, 0); navFloor.RecalculateNormals(); navFloor.RecalculateBounds();
            var gb = GridBounds();
            groundT = Solid(gb.center + Vector3.down * 0.12f, new Vector3(gb.size.x + 24f, 0.2f, gb.size.z + 24f), 0, "ground").transform;
        }

        /// 곧은 통로면 널다리(판자를 길 가로로 깖), ㄱ자로 꺾이는 통로는 돌길
        bool PlankAxis(Vector2Int c, out bool alongX)
        {
            int Run(int dx, int dy) { int n = 0; for (int i = 1; i < 30; i++) { if (!F(c.x + dx * i, c.y + dy * i)) break; n++; } return n; }
            int rx = Run(1, 0) + Run(-1, 0) + 1, ry = Run(0, 1) + Run(0, -1) + 1;
            alongX = rx > ry; if (Sand) return false;   // 2스테이지는 널다리 대신 돌길
            return Mathf.Min(rx, ry) <= Dungeon.CORR_W;
        }

        // ───────── 벽

        static float Vary(Rng r, float k = 0.07f) => 1f + r.Range(-k, k);
        static Color Sh(Color c, float k) => new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f);
        static Color Mix(Color a, Color b, float k) => Color.Lerp(a, b, k);
        static readonly Vector3 UP = Vector3.up;

        struct Hole { public float x0, x1, y0, y1, rise; public float Arch(float s) { float h = (x1 - x0) * 0.5f, k = (s - x0 - h) / h; return y1 + rise * Mathf.Sqrt(Mathf.Max(1f - k * k, 0f)); } }

        /// 벽 한 면: 아래 yb, 위는 h0 → h1로 비스듬. 구멍(창 · 벽감)은 위가 둥긂
        static void Panel(MapMesh m, Vector3 o, Vector3 dx, Vector3 nn, float u0, float len, float yb, float h0, float h1, Hole? hole = null)
        {
            float Top(float s) => Mathf.Lerp(h0, h1, s / len);
            Vector3 P(float s, float y) => o + dx * s + UP * y;
            void Q(float a, float b, float ya0, float yb0, float ya1, float yb1)
            {
                if (b - a < 0.001f) return;
                m.Quad(P(a, ya0), P(b, yb0), P(b, yb1), P(a, ya1), nn, new Vector2(u0 + a, ya0), new Vector2(u0 + b, yb0), new Vector2(u0 + b, yb1), new Vector2(u0 + a, ya1));
            }
            if (hole == null) { Q(0f, len, yb, yb, Top(0f), Top(len)); return; }
            var h = hole.Value;
            Q(0f, h.x0, yb, yb, Top(0f), Top(h.x0)); Q(h.x1, len, yb, yb, Top(h.x1), Top(len)); Q(h.x0, h.x1, yb, yb, h.y0, h.y0);
            const int N = 12;
            for (int i = 0; i < N; i++) { float a = Mathf.Lerp(h.x0, h.x1, i / (float)N), b = Mathf.Lerp(h.x0, h.x1, (i + 1) / (float)N); Q(a, b, h.Arch(a), h.Arch(b), Top(a), Top(b)); }
        }

        /// 구멍 안쪽 면(두께 dep). back = 벽감 뒷벽
        static void Jamb(MapMesh m, Vector3 o, Vector3 dx, Vector3 nn, float u0, Hole h, float dep, bool back)
        {
            const int N = 12; var pts = new List<Vector2> { new Vector2(h.x0, h.y0) };
            for (int i = 0; i <= N; i++) { float s = Mathf.Lerp(h.x0, h.x1, i / (float)N); pts.Add(new Vector2(s, h.Arch(s))); }
            pts.Add(new Vector2(h.x1, h.y0));
            var c0 = m.col; var mid = new Vector2((h.x0 + h.x1) * 0.5f, (h.y0 + h.y1) * 0.5f); m.col = c0 * 0.8f;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 a = pts[i], b = pts[(i + 1) % pts.Count], e = b - a; if (e.sqrMagnitude < 1e-6f) continue;
                var pn = new Vector2(-e.y, e.x).normalized; if (Vector2.Dot(pn, mid - (a + b) * 0.5f) < 0f) pn = -pn;
                Vector3 A = o + dx * a.x + UP * a.y, B = o + dx * b.x + UP * b.y, Z = -nn * dep;
                m.Quad(A, B, B + Z, A + Z, dx * pn.x + UP * pn.y, new Vector2(u0 + a.x, a.y), new Vector2(u0 + b.x, b.y), new Vector2(u0 + b.x + dep, b.y), new Vector2(u0 + a.x + dep, a.y));
            }
            if (back)
            {
                m.col = c0 * 0.62f;
                for (int i = 0; i < N; i++) { float a = Mathf.Lerp(h.x0, h.x1, i / (float)N), b = Mathf.Lerp(h.x0, h.x1, (i + 1) / (float)N); Vector3 Z = o - nn * dep; m.Quad(Z + dx * a + UP * h.y0, Z + dx * b + UP * h.y0, Z + dx * b + UP * h.Arch(b), Z + dx * a + UP * h.Arch(a), nn, new Vector2(u0 + a, h.y0), new Vector2(u0 + b, h.y0), new Vector2(u0 + b, h.Arch(b)), new Vector2(u0 + a, h.Arch(a))); }
            }
            m.col = c0;
        }

        void MapShell(Rng r)
        {
            var piers = new List<Vector3>();
            foreach (var b in bays)
            {
                Use(b); var s = b.s; var w = WallOf(b.st); Vector3 dx = s.Dir, n = s.n; float len = b.W, u0 = s.u + b.s0; var o = b.At(0f); w.Frame(o, dx, n, u0, WALL_T * 0.5f);
                var ob0 = b.s0 < 0.01f ? s.ao : o - n * WALL_T; var ob1 = b.s1 > s.len - 0.01f ? s.bo : b.At(1f) - n * WALL_T; float olen = (ob1 - ob0).magnitude;
                bool wall = b.kind != BK.Open;
                // 충돌: 벽은 예전처럼 8m(카메라 팔도 막음), 트인 난간은 사람만 막음(카메라는 낭떠러지 위로 나감)
                float e0 = Convex(b, 0f) ? 0.25f : 0f, e1 = Convex(b, 1f) ? 0.25f : 0f, L = len + e0 + e1;
                var cc = o + dx * (len * 0.5f + (e1 - e0) * 0.5f) - n * 0.5f;
                Solid(cc + UP * (wall ? ROOM_H * 0.5f : 1.5f), new Vector3(L, wall ? ROOM_H : 3f, 1f), wall ? 0 : BARS_LAYER, wall ? "wall" : "rail").transform.rotation = Quaternion.LookRotation(n);
                if (!wall) { OpenEdge(b, r); continue; }
                if (b.gate) { GateWall(b, w); Foot(w, ob0, ob1, n, u0); TopFace(b, w, u0, 0f, len, Vector3.Dot(ob0 - o, dx), Vector3.Dot(ob1 - o, dx), 3.4f, 3.4f); continue; }

                if (b.kind == BK.Broken) { BrokenWall(b, w, ob0, ob1, u0, r); EndFace(b, w, ob0, ob1); Plinth(b, r); continue; }
                Hole? hole = null;
                if (b.mod == 1 || b.mod == 2)
                {
                    float hw = b.mod == 1 ? Mathf.Min(len * 0.5f - 0.55f, 0.72f) : Mathf.Min(len * 0.5f - 0.5f, 0.78f), mid = len * 0.5f;
                    hole = new Hole { x0 = mid - hw, x1 = mid + hw, y0 = b.mod == 1 ? 1.15f : 0.75f, y1 = b.mod == 1 ? 1.95f : 1.85f, rise = hw * 0.85f };
                    if (Sand) hole = new Hole { x0 = mid - hw * 0.94f, x1 = mid + hw * 0.94f, y0 = b.mod == 1 ? 1.1f : 0.75f, y1 = b.mod == 1 ? 2.02f : 1.98f, rise = 0f };   // 이집트식은 네모난 창
                }
                w.col = Color.white;
                Panel(w, o, dx, n, u0, len, 0f, b.h0, b.h1, hole);
                float hx = hole != null ? (len - olen) * 0.5f : 0f; Hole? back = null;
                if (b.mod == 1) { var h = hole.Value; float shift = Vector3.Dot(o - ob0, dx); back = new Hole { x0 = h.x0 + shift, x1 = h.x1 + shift, y0 = h.y0, y1 = h.y1, rise = h.rise }; }
                Panel(w, ob0, dx, -n, u0, olen, DEEP_Y, b.h0, b.h1, back);
                TopFace(b, w, u0, 0f, len, Vector3.Dot(ob0 - o, dx), Vector3.Dot(ob1 - o, dx), b.h0, b.h1); EndFace(b, w, ob0, ob1);
                if (hole != null) { Jamb(w, o, dx, n, u0, hole.Value, b.mod == 1 ? WALL_T : 0.55f, b.mod == 2); HoleTrim(b, hole.Value, r); }
                Caps(b, r); Plinth(b, r);
                if (b.mod == 0) Bumps(b, r);
            }
            // 칸 경계의 돌기둥: 벽이 끝나는 곳과 곧은 벽 가운데
            foreach (var b in bays)
            {
                if (b.gate || b.s.region == R_DOOR) continue; Use(b);
                foreach (float e in new[] { 0f, 1f })
                {
                    var o = NextTo(b, e); var p = b.At(e);
                    if (o != null && o.gate) continue;
                    bool w1 = b.kind != BK.Open, w2 = o != null && o.kind != BK.Open;
                    if (!w1 || (w2 && Vector3.Dot(b.s.n, o.s.n) < 0.99f)) continue;   // 꺾이는 모서리는 갓돌만
                    if (w1 && w2 && b.W + o.W < 5.2f) continue;
                    bool dup = false; foreach (var q in piers) if ((q - p).sqrMagnitude < 0.6f) { dup = true; break; }
                    if (dup || NearMouth(p, 1.2f)) continue;
                    piers.Add(p); pillars.Add(p - b.s.n * (WALL_T * 0.5f - 0.06f)); if (w2 && b.kind == BK.Wall && o.kind == BK.Wall && b.s.region != R_CORR) pierSpots.Add((p, b.s.n, b.s.region));
                    float h = Mathf.Min(e == 0f ? b.h0 : b.h1, 3.7f) + (w2 ? 0.12f : 0.25f);
                    float pu = b.s.u + (e == 0f ? b.s0 : b.s1); var pc = p + b.s.Dir * ((Mathf.Floor(pu / 0.92f) + 0.5f) * 0.92f - pu) - b.s.n * WALL_T * 0.5f;   // 곁에 있는 벽돌 칸과 같은 높이로 걷힘
                    Pier(p - b.s.n * (WALL_T * 0.5f - 0.06f), b.Rot, h, b.st, r, w2 ? 0.8f : 1f, WALL_T + 0.38f, pc, r.Randf() < 0.62f ? (r.Randf() < 0.62f ? 0 : r.RangeI(1, 2)) : -1, 1.05f);
                }
            }
        }

        static List<Vector2> Clip(List<Vector2> p, float v, float sg)
        {
            var o = new List<Vector2>();
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Count]; float da = (a.x - v) * sg, db = (b.x - v) * sg;
                if (da >= 0f) o.Add(a); if ((da >= 0f) != (db >= 0f)) o.Add(Vector2.Lerp(a, b, da / (da - db)));
            }
            return o;
        }

        /// 벽 윗면이자 걷혔을 때의 단면. 벽돌 칸마다 나눠 담으면 셰이더가 걷힌 높이로 낮춤. i = 방 쪽, j = 바깥쪽 모서리의 자리(벽을 따라 잰 길이)
        void TopFace(Bay b, MapMesh w, float u0, float i0, float i1, float j0, float j1, float h0, float h1)
        {
            Vector3 o = b.At(0f), dx = b.s.Dir, n = b.s.n; const float BW = 0.92f; float H(float s) => Mathf.Lerp(h0, h1, Mathf.InverseLerp(i0, i1, s));
            var quad = new List<Vector2> { new Vector2(i0, 0f), new Vector2(i1, 0f), new Vector2(j1, WALL_T), new Vector2(j0, WALL_T) }; float hi = Mathf.Max(i1, j1);
            for (float k = Mathf.Floor((u0 + Mathf.Min(i0, j0)) / BW); k * BW - u0 < hi - 0.002f; k++)
            {
                float a = k * BW - u0, e = a + BW; var p = Clip(Clip(quad, a, 1f), e, -1f); if (p.Count > 2) w.SecTop(p.ConvertAll(q => o + dx * q.x - n * q.y + UP * H(q.x)), k);
                if (e > hi - 0.01f) break;
                float d0 = 0f, d1 = WALL_T;   // 칸 경계가 벽 두께를 지나는 구간
                void Half(float c0, float c1) { if (Mathf.Abs(c1) < 1e-5f) { if (c0 < 0f) d1 = -1f; } else if (c1 > 0f) d0 = Mathf.Max(d0, -c0 / c1); else d1 = Mathf.Min(d1, -c0 / c1); }
                Half(e - i0, (i0 - j0) / WALL_T); Half(i1 - e, (j1 - i1) / WALL_T);
                if (d1 - d0 > 0.03f) w.SecSide(o + dx * e - n * d0, o + dx * e - n * d1, dx, k + 1f, H(e));
            }
        }

        /// 옆이 트인 벽 끝의 마구리
        void EndFace(Bay b, MapMesh w, Vector3 ob0, Vector3 ob1)
        {
            foreach (float e in new[] { 0f, 1f })
            {
                var x = NextTo(b, e); if (x != null && x.kind != BK.Open) continue; Vector3 a = b.At(e), c = e == 0f ? ob0 : ob1, dx = b.s.Dir * (e == 0f ? -1f : 1f); float h = e == 0f ? b.h0 : b.h1; if (b.kind == BK.Broken) h = Mathf.Min(h, 2.2f);
                w.Quad(a, c, c + UP * h, a + UP * h, dx, new Vector2(0f, 0f), new Vector2(WALL_T, 0f), new Vector2(WALL_T, h), new Vector2(0f, h));
            }
        }

        /// 무너진 벽: 벽돌 계단처럼 층층이 낮아짐. 층마다 옆면 · 윗면, 가끔 갓돌이 남음
        void BrokenWall(Bay b, MapMesh w, Vector3 ob0, Vector3 ob1, float u0, Rng r)
        {
            var m = stone; Vector3 dx = b.s.Dir, n = b.s.n, o = b.At(0f); float len = b.W; int k = Mathf.Max(3, Mathf.RoundToInt(len / 0.62f)); bool down = b.h1 < b.h0; float hi = Mathf.Max(b.h0, b.h1), lo = Mathf.Min(b.h0, b.h1);
            var S = new float[k + 1]; var H = new float[k]; for (int i = 0; i <= k; i++) S[i] = i == 0 ? 0f : i == k ? len : len * (i + r.Range(-0.22f, 0.22f)) / k;
            for (int i = 0; i < k; i++) { float t = (i + 0.5f) / k; if (!down) t = 1f - t; H[i] = Mathf.Max(0.5f, Mathf.Round((Mathf.Lerp(hi, lo, t) + r.Range(-0.3f, 0.3f)) / 0.44f) * 0.44f); }
            Vector3 Out(float s) => Vector3.Lerp(ob0, ob1, s / len);
            w.col = Color.white;
            for (int i = 0; i < k; i++)
            {
                float a = S[i], c = S[i + 1], h = H[i]; Vector3 oa = Out(a), oc = Out(c);
                Panel(w, o + dx * a, dx, n, u0 + a, c - a, 0f, h, h); Panel(w, oa, (oc - oa).normalized, -n, u0 + a, (oc - oa).magnitude, DEEP_Y, h, h);
                TopFace(b, w, u0, a, c, Vector3.Dot(oa - o, dx), Vector3.Dot(oc - o, dx), h, h);
                for (int e = 0; e < 2; e++)   // 옆 층보다 높은 쪽 옆면
                {
                    float s = e == 0 ? a : c, other = e == 0 ? (i > 0 ? H[i - 1] : h) : (i < k - 1 ? H[i + 1] : h); if (other >= h - 0.01f) continue; Vector3 f = o + dx * s, q = Out(s), nn = e == 0 ? -dx : dx;
                    w.Quad(f + UP * other, q + UP * other, q + UP * h, f + UP * h, nn, new Vector2(0f, other), new Vector2(WALL_T, other), new Vector2(WALL_T, h), new Vector2(0f, h));
                }
                m.back = 0f; m.Push(o + dx * (a + c) * 0.5f - n * WALL_T * 0.5f + UP * h, b.Rot * Quaternion.Euler(0, r.Range(-5f, 5f), r.Range(-4f, 4f))); m.back = 0.45f;
                if (r.Randf() < 0.45f) { m.col = Sh(b.st.cap, Vary(r)); m.Box(UP * 0.13f, new Vector3((c - a) * 0.94f, 0.32f, WALL_T + 0.16f), 0.07f, r, 0.03f); }
                else { m.col = Sh(b.st.wA, 1.03f * Vary(r)); m.Box(new Vector3(r.Range(-0.08f, 0.08f), 0.1f, r.Range(0.05f, 0.2f)), new Vector3((c - a) * 0.62f, 0.26f, 0.42f), 0.05f, r, 0.03f); if (r.Randf() < 0.5f) m.Box(new Vector3(r.Range(-0.1f, 0.1f), 0.08f, -0.24f), new Vector3((c - a) * 0.5f, 0.2f, 0.34f), 0.05f, r, 0.03f); }
                m.Pop();
            }
            // 아래에 떨어진 돌
            m.Push(b.At(down ? 0.78f : 0.22f) + n * 0.5f, b.Rot); RubblePile(m, Vector3.zero, 0.85f, b.st.wA, b.st.cap, r); m.Pop();
        }

        bool Convex(Bay b, float e)
        {
            bool atEnd = e < 0.5f ? b.s0 < 0.01f : b.s1 > b.s.len - 0.01f; if (!atEnd) return false;
            var o = NextTo(b, e); if (o == null) return false;
            return Vector3.Dot(o.s.n, e < 0.5f ? b.s.Dir : -b.s.Dir) > 0.01f;
        }

        bool NearMouth(Vector3 p, float r) { foreach (var m in mouths) if ((m.a - p).magnitude < r || (m.b - p).magnitude < r) return true; return false; }

        void Foot(MapMesh w, Vector3 ob0, Vector3 ob1, Vector3 n, float u0)
        {
            float l = (ob1 - ob0).magnitude; w.col = Color.white;
            Panel(w, ob0, (ob1 - ob0) / l, -n, u0, l, DEEP_Y, 3.4f, 3.4f);
        }

        /// 갓돌: 크기와 높이가 제각각인 돌을 한 줄로 얹음. 군데군데 빠지거나 두 겹
        void Caps(Bay b, Rng r)
        {
            float s = -0.05f, len = b.W + 0.05f; var m = stone;
            while (s < len - 0.2f)
            {
                float l = Mathf.Min(r.Range(0.62f, 1.2f), len - s); if (len - s - l < 0.35f) l = len - s;
                float k = Mathf.Clamp01((s + l * 0.5f) / b.W), y = Mathf.Lerp(b.h0, b.h1, k), h = r.Range(0.26f, 0.42f);
                if (r.Randf() > (b.kind == BK.Broken ? 0.3f : 0.07f))
                {
                    var p = b.At((s + l * 0.5f) / b.W) - b.s.n * (WALL_T * 0.5f - r.Range(-0.02f, 0.05f)) + UP * (y + h * 0.5f - 0.05f);
                    float tilt = -Mathf.Atan2(b.h1 - b.h0, b.W) * Mathf.Rad2Deg * (Vector3.Dot(b.Rot * Vector3.right, b.s.Dir) < 0f ? 1f : -1f);
                    m.back = 0f; m.Push(p, b.Rot * Quaternion.Euler(0f, r.Range(-2.5f, 2.5f), tilt + r.Range(-2f, 2f))); m.back = 0.45f;
                    if (Sand) { m.col = Sh(b.st.trim, Vary(r, 0.04f)); m.Box(UP * -0.02f, new Vector3(l - 0.02f, h * 0.7f, WALL_T + 0.06f), 0.04f, r, 0.01f, -0.1f); m.col = Sh(b.st.cap, Vary(r, 0.04f)); m.Box(UP * h * 0.45f, new Vector3(l - 0.03f, h * 0.42f, WALL_T + 0.34f), 0.05f, r, 0.015f); m.Pop(); s += l; continue; }
                    m.col = Sh(b.st.cap, Vary(r, 0.06f)); m.Box(Vector3.zero, new Vector3(l - 0.03f, h, WALL_T + r.Range(0.16f, 0.3f)), 0.07f, r, 0.025f);
                    if (b.kind == BK.Wall && r.Randf() < 0.13f) { m.col = Sh(b.st.cap, 0.93f * Vary(r)); m.Box(new Vector3(r.Range(-0.1f, 0.1f), h * 0.5f + 0.16f, 0f), new Vector3(l * 0.62f, 0.32f, WALL_T * 0.8f), 0.07f, r, 0.04f); }
                    m.Pop();
                }
                s += l;
            }
        }

        /// 벽 발치의 굽도리 돌
        void Plinth(Bay b, Rng r)
        {
            float s = 0f; var m = stone;
            while (s < b.W - 0.15f)
            {
                float l = Mathf.Min(r.Range(0.7f, 1.35f), b.W - s); if (b.W - s - l < 0.4f) l = b.W - s;
                float h = r.Range(0.3f, 0.4f);
                if (r.Randf() > 0.08f)
                {
                    m.Push(b.At((s + l * 0.5f) / b.W) + b.s.n * 0.02f, b.Rot);
                    m.col = Sand ? Sh(b.st.cap, 0.86f * Vary(r, 0.05f)) : Sh(b.st.trim, 0.9f * Vary(r, 0.06f)); m.Box(new Vector3(0f, h * 0.5f - 0.03f, 0f), new Vector3(l - 0.03f, h, 0.3f), 0.06f, r, 0.015f); m.Pop();
                }
                s += l;
            }
        }

        /// 벽에서 튀어나온 벽돌과 금
        void Bumps(Bay b, Rng r)
        {
            int k = Mathf.RoundToInt(b.W * r.Range(0.5f, 1f)); var m = stone;
            for (int i = 0; i < k; i++)
            {
                float a = r.Range(0.12f, 0.88f), y = r.Range(0.8f, Mathf.Lerp(b.h0, b.h1, a) - 0.5f); if (y < 0.8f) continue;
                m.back = 1.3f; m.Push(b.At(a) + UP * (Mathf.Round(y / 0.44f) * 0.44f + 0.22f), b.Rot); m.back = 0.45f;
                m.col = Sh(r.Randf() < 0.5f ? b.st.wA : b.st.trim, 1.02f * Vary(r, 0.05f));
                m.Box(Vector3.zero, new Vector3(r.Range(0.5f, 0.86f), 0.36f, r.Range(0.1f, 0.2f)), 0.05f, r, 0.02f); m.Pop();
            }
        }

        /// 창 · 벽감 둘레의 쐐기돌과 턱, 창에는 쇠창살
        void HoleTrim(Bay b, Hole h, Rng r)
        {
            if (Sand) { SandHole(b, h, r); return; }
            var m = stone; float mid = (h.x0 + h.x1) * 0.5f, hw = (h.x1 - h.x0) * 0.5f; Vector3 dx = b.s.Dir, n = b.s.n;
            const int N = 7; var q0 = Quaternion.LookRotation(n);
            for (int i = 0; i < N; i++)
            {
                float a = Mathf.PI * (i + 0.5f) / N, rr = 0.16f; var p = new Vector2(mid - Mathf.Cos(a) * (hw + rr), h.y1 + Mathf.Sin(a) * (h.rise + rr));
                var up2 = new Vector2(-Mathf.Cos(a) * h.rise, Mathf.Sin(a) * hw).normalized; bool key = i == N / 2;
                m.Push(b.At(0f) + dx * p.x + UP * (p.y + (key ? 0.05f : 0f)), Quaternion.LookRotation(n, dx * up2.x + UP * up2.y));
                m.col = Sh(key ? b.st.cap : b.st.trim, Vary(r, 0.05f));
                m.Box(new Vector3(0f, 0f, 0.02f), new Vector3((key ? 0.42f : 0.36f), key ? 0.48f : 0.34f, 0.22f), 0.045f, r, 0.012f); m.Pop();
            }
            foreach (float sx in new[] { -1f, 1f })
                for (float y = h.y0 + 0.16f; y < h.y1 - 0.05f; y += 0.34f)
                {
                    m.Push(b.At(0f) + dx * (mid + sx * (hw + 0.13f)) + UP * y, q0); m.col = Sh(b.st.trim, Vary(r, 0.05f));
                    m.Box(new Vector3(0, 0, 0.02f), new Vector3(0.3f, 0.32f, 0.2f), 0.045f, r, 0.012f); m.Pop();
                }
            m.Push(b.At(0f) + dx * mid + UP * (h.y0 - 0.08f), q0); m.col = Sh(b.st.cap, 0.98f);
            m.Box(new Vector3(0, 0, 0.06f), new Vector3(hw * 2f + 0.62f, 0.2f, 0.42f), 0.05f, r, 0.012f); m.Pop();
            if (b.mod == 1 && b.s.region != R_PREP && r.Randf() < 0.6f) StainedGlass(b, h, r);
            else if (b.mod == 1)
            {
                m.col = IRON_D; m.ink = 0.02f; var c = b.At(0f) - n * WALL_T * 0.45f;
                for (int i = 0; i < 4; i++)
                {
                    float x = Mathf.Lerp(h.x0, h.x1, (i + 0.5f) / 4f); if (r.Randf() < 0.12f) continue;
                    m.Rod(c + dx * x + UP * (h.y0 - 0.05f), c + dx * (x + r.Range(-0.03f, 0.03f)) + UP * (h.Arch(x) + 0.05f), 0.042f, 7);
                }
                m.Rod(c + dx * (h.x0 - 0.05f) + UP * (h.y0 + 0.62f), c + dx * (h.x1 + 0.05f) + UP * (h.y0 + 0.62f), 0.036f, 7); m.ink = 0.03f;
            }
        }
        static readonly Color IRON_D = G.C("545c96"), IRON_L = G.C("929edc");

        /// 쌓은 돌기둥(벽 사이 · 벽 끝). h = 전체 높이
        void Pier(Vector3 p, Quaternion rot, float h, MapStyle st, Rng r, float w, float d, Vector3? at = null, int fin = -1, float fs = 1f)
        {
            if (Sand) { SandPier(p, rot, h, st, r, w, d, at, fin, fs); return; }
            var m = stone; var c = at ?? p; m.tag = new Vector2(c.x, c.z); m.mode = 5f; m.Push(p, rot); float y = 0.4f;
            m.col = Sh(st.trim, 0.74f); float ik0 = m.ink; m.ink = 0f; m.Box(new Vector3(0f, h * 0.5f, 0f), new Vector3(w * 0.88f, h - 0.3f, d * 0.92f), 0.03f); m.ink = ik0;   // 돌 틈으로 안쪽이 비치지 않게 속기둥
            m.col = Sh(st.trim, 0.8f); m.Box(new Vector3(0, (DEEP_Y + 0.1f) * 0.5f, 0), new Vector3(w + 0.08f, 0.1f - DEEP_Y, d + 0.06f), 0.06f);
            m.col = Sh(st.trim, 0.9f); m.Box(new Vector3(0, 0.2f, 0), new Vector3(w + 0.24f, 0.46f, d + 0.2f), 0.08f, r, 0.02f);
            while (y < h - 0.36f)
            {
                float bh = r.Range(0.46f, 0.74f); if (h - 0.3f - y - bh < 0.3f) bh = h - 0.3f - y;
                m.col = Sh(st.trim, Vary(r, 0.06f)); m.Box(new Vector3(r.Range(-0.025f, 0.025f), y + bh * 0.5f, 0f), new Vector3(w * r.Range(0.92f, 1f), bh - 0.01f, d * r.Range(0.94f, 1f)), 0.07f, r, 0.022f);
                y += bh;
            }
            m.col = Sh(st.cap, 0.98f); m.Box(new Vector3(0, y + 0.15f, 0), new Vector3(w + 0.28f, 0.34f, d + 0.24f), 0.09f, r, 0.02f);
            if (fin >= 0) Finial(m, y + 0.3f, fs, st, fin);
            // 걷혔을 때의 단면 덮개(평소에는 갓돌 속에 숨음)
            float ik = m.ink, qx = w * 0.455f, qz = d * 0.465f; m.ink = 0f; m.mode = 6f; m.col = Sh(st.trim, 1f); y += 0.15f; var qu = new Vector2(0f, y);
            m.Quad(new Vector3(-qx, y, -qz), new Vector3(qx, y, -qz), new Vector3(qx, y, qz), new Vector3(-qx, y, qz), UP, qu, qu, qu, qu); m.ink = ik; m.mode = 0f; m.tag = null;
            m.Pop();
        }

        // ───────── 트인 가장자리: 바깥이 보이는 난간

        void OpenEdge(Bay b, Rng r)
        {
            var s = b.s; Vector3 n = s.n, dx = s.Dir; bool bridge = s.region == R_CORR; var m = stone; float len = b.W; var q = b.Rot;
            var cell = D.CellOf(b.Mid + n * 0.5f); bool plank = bridge && PlankAxis(cell, out _);
            if (plank)
            {
                // 널다리: 가장자리 통나무 보 + 안개 속으로 내려가는 기둥
                m.col = Sh(WOODB, Vary(r)); m.ink = 0.03f;
                m.Push(b.Mid - n * 0.14f + UP * -0.06f, q); m.Box(Vector3.zero, new Vector3(len + 0.06f, 0.42f, 0.34f), 0.07f, r, 0.015f); m.Pop();
                for (float t = 1f; t < len; t += 2.9f)
                {
                    var p = b.At(t / len) - n * 0.42f;
                    m.col = Sh(WOODC, Vary(r)); m.Tube(new[] { p + UP * DEEP_Y, p + UP * 0.05f }, k => Mathf.Lerp(0.2f, 0.16f, k), 9);
                    m.col = Sh(WOODB, 0.86f); m.Rod(p + UP * -0.35f, p + n * 2.4f + UP * (BASE_Y - 0.3f), 0.09f, 7);
                }
            }
            else
            {
                // 섬 옆면 + 가장자리 돌
                var w = WallOf(b.st); w.col = new Color(0.9f, 0.9f, 0.92f); var ob0 = b.s0 < 0.01f ? s.a + (s.ao - s.a) * (EDGE_T / WALL_T) : b.At(0f) - n * EDGE_T; var ob1 = b.s1 > s.len - 0.01f ? s.b + (s.bo - s.b) * (EDGE_T / WALL_T) : b.At(1f) - n * EDGE_T;
                float ol = (ob1 - ob0).magnitude; Panel(w, ob0, (ob1 - ob0) / ol, -n, s.u + b.s0, ol, DEEP_Y, 0.05f, 0.05f);
                m.ink = 0f; m.col = Sh(b.st.trim, 0.7f); m.Quad(b.At(0f), b.At(1f), ob1, ob0, UP, default, default, default, default); m.ink = 0.03f;
                float t = 0f;
                while (t < len - 0.1f)
                {
                    float l = Mathf.Min(r.Range(0.6f, 1.25f), len - t); if (len - t - l < 0.35f) l = len - t; float h = r.Range(0.18f, 0.27f);
                    m.Push(b.At((t + l * 0.5f) / len) - n * 0.29f, q * Quaternion.Euler(0, r.Range(-2f, 2f), 0)); m.col = Sh(Mix(b.st.trim, b.st.cap, 0.35f), Vary(r, 0.06f));
                    m.Box(new Vector3(0, h * 0.5f - 0.05f, 0), new Vector3(l - 0.03f, h + 0.1f, EDGE_T + 0.08f), 0.06f, r, 0.02f); m.Pop();
                    t += l;
                }
            }
            Rail(b, Sand ? (!bridge && b.st.edge == 3 ? 3 : 0) : plank ? 1 : bridge ? 0 : b.st.edge, r);
        }

        static readonly Color WOODA = G.C("a898d2"), WOODB = G.C("8879ba"), WOODC = G.C("695c9e"), ROPE = G.C("cccdf4");

        void Rail(Bay b, int kind, Rng r)
        {
            var m = stone; float len = b.W; Vector3 n = b.s.n; var q = b.Rot; float off = 0.3f;
            Vector3 At(float t) => b.At(t / len) - n * off;
            if (len < 1.2f && kind != 3) kind = kind == 0 ? 3 : kind;
            int spans = Mathf.Max(1, Mathf.RoundToInt(len / (kind == 0 ? 2.6f : 2.1f))); float sp = len / spans;
            switch (kind)
            {
                case 0:   // 돌난간: 기둥 + 항아리 살 + 손잡이돌. 가끔 이가 빠짐
                    for (int i = 0; i <= spans; i++)
                    {
                        if (i == spans && NextTo(b, 1f)?.kind == BK.Open) continue;
                        if (Sand) { m.Push(At(i * sp), q); m.col = Sh(Mix(b.st.wA, S_IVORY, 0.4f), Vary(r, 0.04f)); m.Box(new Vector3(0, 0.5f, 0), new Vector3(0.5f, 0.8f, 0.5f), 0.05f, r, 0.012f, 0.1f); m.col = b.st.trim; m.Box(new Vector3(0, 0.97f, 0), new Vector3(0.46f, 0.16f, 0.46f), 0.03f, null, 0f, -0.24f); m.Push(new Vector3(0, 1.05f, 0), Quaternion.Euler(0, 45f, 0)); m.col = S_GOLD; m.Lathe(Vector3.zero, 4, new[] { 0.32f, 0f, 0.01f, 0.32f }); m.Pop(); m.Pop(); continue; }
                        m.Push(At(i * sp), q); m.col = Sh(b.st.trim, Vary(r, 0.05f)); m.Box(new Vector3(0, 0.52f, 0), new Vector3(0.46f, 0.78f, 0.46f), 0.05f, r, 0.015f, 0.06f);
                        m.col = b.st.cap; m.Box(new Vector3(0, 0.96f, 0), new Vector3(0.6f, 0.16f, 0.6f), 0.05f); m.Ball(new Vector3(0, 1.16f, 0), new Vector3(0.19f, 0.17f, 0.19f), 12); m.Pop();
                    }
                    for (int i = 0; i < spans; i++)
                    {
                        bool gone = r.Randf() < 0.18f; int k = Mathf.Max(2, Mathf.RoundToInt((sp - 0.5f) / 0.42f));
                        for (int j = 0; j < k; j++)
                        {
                            if (gone && r.Randf() < 0.65f) continue;
                            m.col = Sh(b.st.trim, 1.03f * Vary(r, 0.04f));
                            if (Sand) { m.col = j % 2 == 0 ? b.st.trim : Sh(b.st.cap, 0.95f); m.Lathe(At((i * sp + 0.25f) + (sp - 0.5f) * (j + 0.5f) / k) + UP * 0.16f, 9, new[] { 0.1f, 0f, 0.1f, 0.06f, 0.055f, 0.1f, 0.05f, 0.3f, 0.075f, 0.36f, 0.13f, 0.5f, 0.12f, 0.53f }); continue; }   // 파피루스 봉오리 살
                            m.Lathe(At((i * sp + 0.25f) + (sp - 0.5f) * (j + 0.5f) / k) + UP * 0.16f, 9, new[] { 0.09f, 0f, 0.11f, 0.05f, 0.06f, 0.12f, 0.13f, 0.24f, 0.1f, 0.36f, 0.055f, 0.46f, 0.09f, 0.52f });
                        }
                        if (!gone) { m.Push(At((i + 0.5f) * sp), q); m.col = b.st.cap; m.Box(new Vector3(0, 0.74f, 0), new Vector3(sp - 0.44f, 0.15f, 0.36f), 0.05f, r, 0.012f); m.Pop(); }
                    }
                    break;
                case 1:   // 밧줄 난간: 삐뚤한 말뚝 + 늘어진 줄 두 가닥
                    var tops = new List<Vector3>();
                    for (int i = 0; i <= spans; i++)
                    {
                        var p = At(i * sp) + UP * -0.1f; var t = p + UP * r.Range(1.12f, 1.28f) + n * r.Range(-0.06f, 0.02f) + b.s.Dir * r.Range(-0.05f, 0.05f); tops.Add(t);
                        if (i == spans && NextTo(b, 1f)?.kind == BK.Open && NextTo(b, 1f).s.region == b.s.region) continue;
                        m.col = Sh(WOODC, Vary(r)); m.Tube(new[] { p, Vector3.Lerp(p, t, 0.6f), t }, k => Mathf.Lerp(0.14f, 0.11f, k), 9);
                        m.col = ROPE; m.Ring(Vector3.Lerp(p, t, 0.9f), UP, 0.13f, 0.035f, 10); m.Ring(Vector3.Lerp(p, t, 0.55f), UP, 0.14f, 0.035f, 10);
                    }
                    m.col = ROPE; m.ink = 0.02f;
                    for (int i = 0; i < spans; i++)
                        foreach (float h in new[] { 0.9f, 0.55f })
                        {
                            Vector3 a = Vector3.Lerp(At(i * sp) - UP * 0.1f, tops[i], h), c = Vector3.Lerp(At((i + 1) * sp) - UP * 0.1f, tops[i + 1], h);
                            m.Tube(MapMesh.Curve(4, a, Vector3.Lerp(a, c, 0.5f) - UP * r.Range(0.14f, 0.24f), c), k => 0.034f, 6);
                        }
                    m.ink = 0.03f;
                    break;
                case 2:   // 쇠사슬 난간
                    for (int i = 0; i <= spans; i++)
                    {
                        if (i == spans && NextTo(b, 1f)?.kind == BK.Open) continue;
                        var p = At(i * sp); m.col = IRON_D; m.Lathe(p + UP * 0.1f, 10, new[] { 0.2f, 0f, 0.2f, 0.1f, 0.1f, 0.18f, 0.085f, 0.86f, 0.13f, 0.92f, 0.13f, 0.98f }); m.col = IRON_L; m.Ball(p + UP * 1.18f, 0.15f, 10);
                    }
                    for (int i = 0; i < spans; i++) foreach (float h in new[] { 0.98f, 0.55f }) Chain(m, At(i * sp) + UP * h, At((i + 1) * sp) + UP * h, 0.22f, 0.075f);
                    break;
                case 3:   // 무너진 돌: 크기가 제각각
                    for (float t = 0.2f; t < len; t += r.Range(0.5f, 0.95f))
                    {
                        float h = r.Range(0.25f, 0.85f), w = r.Range(0.42f, 0.8f); m.Push(At(t) + UP * 0.1f, q * Quaternion.Euler(r.Range(-7f, 7f), r.Range(-25f, 25f), r.Range(-7f, 7f)));
                        m.col = Sh(Mix(b.st.trim, b.st.wA, r.Range(0f, 0.6f)), Vary(r)); m.Box(new Vector3(0, h * 0.5f, 0), new Vector3(w, h, r.Range(0.4f, 0.55f)), 0.09f, r, 0.05f, 0.14f); m.Pop();
                    }
                    break;
                default:   // 뾰족 말뚝
                    for (float t = 0.16f; t < len; t += 0.33f)
                    {
                        float h = r.Range(0.85f, 1.25f); var p = At(t); if (r.Randf() < 0.07f) continue;
                        m.col = Sh(r.Randf() < 0.5f ? WOODB : WOODC, Vary(r)); m.Lathe(p, 8, new[] { 0.155f, 0f, 0.15f, h - 0.24f, 0.02f, h });
                    }
                    m.col = ROPE; for (float h = 0.4f; h < 0.8f; h += 0.36f) m.Tube(new[] { At(0f) + n * 0.17f + UP * h, At(len) + n * 0.17f + UP * h }, k => 0.04f, 6);
                    break;
            }
        }

        /// 늘어진 사슬(고리를 번갈아 돌려 끼움)
        static void Chain(MapMesh m, Vector3 a, Vector3 b, float sag, float size)
        {
            float len = Vector3.Distance(a, b) + sag * 0.6f; int k = Mathf.Max(2, Mathf.RoundToInt(len / (size * 2.3f))); float ik = m.ink; m.ink = 0.016f; m.col = IRON_L;
            Vector3 P(float t) => Vector3.Lerp(a, b, t) - UP * (sag * 4f * t * (1f - t));
            for (int i = 0; i < k; i++)
            {
                Vector3 p = P((i + 0.5f) / k), d = (P((i + 1f) / k) - P(i / (float)k)).normalized, s = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.forward : UP).normalized;
                m.Push(p, Quaternion.LookRotation(i % 2 == 0 ? s : Vector3.Cross(d, s), d)); m.Ring(Vector3.zero, Vector3.forward, size, size * 0.3f, 9, 1.55f); m.Pop();
            }
            m.ink = ik;
        }

        // ───────── 다리 어귀의 아치문

        void MapMouths(Rng r)
        {
            // 방 칸에서 통로 칸으로 나가는 곧은 줄을 찾음
            foreach (var d in DIRS4)
            {
                var side = new Vector2Int(Mathf.Abs(d.y), Mathf.Abs(d.x));
                for (int y = 0; y < D.gh; y++)
                    for (int x = 0; x < D.gw; x++)
                    {
                        bool Is(Vector2Int q) => D.IsFloorCell(q) && Region(q) != R_CORR && Region(q) != R_DOOR && D.IsFloorCell(q + d) && Region(q + d) == R_CORR;
                        var c = new Vector2Int(x, y); if (!Is(c) || Is(c - side)) continue;
                        var e = c; while (Is(e + side)) e += side;
                        var outw = new Vector3(d.x, 0, -d.y); var sw = new Vector3(side.x, 0, -side.y); float h = Dungeon.C * 0.5f;
                        mouths.Add(new Mouth { a = D.Center(c) + outw * h - sw * h, b = D.Center(e) + outw * h + sw * h, outw = outw, room = Region(c), chest = Region(c) == R_CHEST });
                    }
            }
            foreach (var mo in mouths)
            {
                Use(mo.room); var st = Style(mo.room); float w = (mo.b - mo.a).magnitude; var dx = (mo.b - mo.a) / w; var rot = Quaternion.LookRotation(-mo.outw); var m = stone;
                float ph = 2.95f; bool broken = r.Randf() < 0.28f && !mo.chest;
                foreach (float s in new[] { -1f, 1f })
                {
                    var p = (s < 0f ? mo.a : mo.b) + dx * s * 0.42f + mo.outw * 0.42f;
                    Pier(p, rot, ph, st, r, 1.12f, 1.16f);
                    Solid(p + UP * 1.6f, new Vector3(1.15f, 3.2f, 1.2f), BARS_LAYER, "gatePost").transform.rotation = rot; posts.Add(p);
                }
                if (Sand) { Lintel((mo.a + mo.b) * 0.5f + mo.outw * 0.42f, rot, w + 2.0f, ph, 1.08f, 1f, st, r, broken); continue; }   // 이집트식 석문
                // 아치: 쐐기돌을 반원보다 납작하게. 머리 위라 카메라가 가까우면 사라짐
                const int N = 13; float hw = w * 0.5f + 0.3f, rise = 1.75f; var c = (mo.a + mo.b) * 0.5f + mo.outw * 0.42f; m.mode = 3f;
                for (int i = 0; i < N; i++)
                {
                    if (broken && i > 3 && i < 9 + r.RangeI(0, 1)) continue;
                    float a = Mathf.PI * (i + 0.5f) / N; bool key = i == N / 2;
                    var up2 = new Vector2(-Mathf.Cos(a) * rise, Mathf.Sin(a) * hw).normalized; var pos = c + dx * (-Mathf.Cos(a) * hw) + UP * (ph + 0.12f + Mathf.Sin(a) * rise);
                    float seg = Mathf.Sqrt(Mathf.Pow(Mathf.Sin(a) * hw, 2f) + Mathf.Pow(Mathf.Cos(a) * rise, 2f)) * Mathf.PI / N;
                    m.Push(pos, Quaternion.LookRotation(-mo.outw, dx * up2.x + UP * up2.y)); m.col = Sh(key ? st.accent : i % 2 == 0 ? st.trim : st.cap, Vary(r, 0.04f));
                    m.Box(new Vector3(0, key ? 0.1f : 0f, 0), new Vector3(seg + 0.02f, key ? 0.95f : 0.66f, key ? 1.12f : 0.94f), 0.07f, r, 0.02f); m.Pop();
                }
                if (!broken) { m.Push(c + UP * (ph + 0.12f + rise + 0.42f), Quaternion.LookRotation(-mo.outw)); Crest(m, st); m.Pop(); }
                m.mode = 0f;
            }
        }

        // ───────── 굽기 · 길찾기 · 빛

        void BakeMap()
        {
            foreach (var kv in floorM) kv.Value.Bake(transform, "floor_" + kv.Key.id, kv.Key.floorMat, false, false);
            foreach (var kv in wallM) kv.Value.Bake(transform, "wall_" + kv.Key.id, kv.Key.wallMat, true, false);
            var pl = MapStyle.Mat(3, Warm(G.C("a89ad6")), Warm(G.C("9b8ecb")), Warm(G.C("8e81bf")), Warm(G.C("40397c")), Color.green, 0f, 0f, 1f, 1f, ctl, ctlRect);
            planks.Bake(transform, "planks", pl, false, false);
            var pm = MapStyle.Mat(0, Color.white, Color.white, Color.white, Color.black, Color.green, 0f, 0f, 1f, 1f, ctl, ctlRect);
            var fm = new Material(pm); fm.SetFloat("_Dot", 0f);   // 큰 기둥 · 석상 · 샹들리에: 망점도 그림자도 없음
            foreach (var kv in chunks) { kv.Value.stone.Bake(transform, "stone" + kv.Key, pm); kv.Value.props.Bake(transform, "props" + kv.Key, pm); kv.Value.far.Bake(transform, "far" + kv.Key, fm, false); }
        }

        void MapNav()
        {
            Physics.SyncTransforms();
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(transform, (1 << 0) | (1 << BARS_LAYER), NavMeshCollectGeometry.PhysicsColliders, 1, new List<NavMeshBuildMarkup> { new NavMeshBuildMarkup { root = groundT, ignoreFromBuild = true } }, sources);
            sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = navFloor, transform = Matrix4x4.identity, area = 0 });
            BakeNavFrom(sources);
        }

        public static bool CutWalls = true;   // 촬영 · 시험용: 자유 카메라로 찍을 때 벽 걷기를 끔
        readonly List<Vector3> posts = new List<Vector3>(); float cutHold;
        /// 아치문 기둥과 벽 끝의 돌기둥은 카메라 검사에 걸리지 않아 따로 봄: 카메라와 몸 사이에 서서 가리면 참
        bool PostBetween(Vector3 p, Vector3 cam, float low = 0.6f, float grow = 0.42f)
        {
            var d = G.Flat(cam - p); float len = d.magnitude; if (len < 0.5f) return false; d /= len; float diag = Mathf.Abs(d.x) + Mathf.Abs(d.z);   // 비스듬히 보면 넓어짐
            bool Any(List<Vector3> l, float half) { foreach (var q in l) { var r = G.Flat(q - p); float a = Vector3.Dot(r, d), t = a / len; if (a > 0.3f && t < 1.05f && (r - d * a).magnitude < half + grow * Mathf.Max(1f - t, 0f) && Mathf.Lerp(p.y + low, cam.y, t) < 3.4f) return true; } return false; }
            return Any(posts, 0.7f * diag - 0.06f) || Any(pillars, 0.52f * diag - 0.04f);   // 갓돌까지 넣은 기둥 폭의 절반
        }
        public static bool CutFoe = true; readonly List<Vector3> pillars = new List<Vector3>(); float cutExt, extWant, extHold, cutSide;
        /// 가까운 적이 벽 · 기둥 뒤에 가려졌으면 그 앞까지 더 걷음(보스는 몸의 일부만 가려져도)
        bool FoeHidden(GameMain gm, Vector3 p, Vector3 cam, Vector3 f)
        {
            bool any = false; float need = 0f, side = 0f; var rt = new Vector3(f.z, 0f, -f.x); int reg = Region(D.CellOf(p));
            if (CutFoe) foreach (var e in gm.enemies)
            {
                if (!e || e.dead) continue; bool big = e is BigFoe; var q = e.transform.position; var r = G.Flat(q - p); float m = r.magnitude; if (m > (big ? 9f : 6.5f) || (m > 4.5f && Region(D.CellOf(q)) != reg) || Vector3.Dot(G.Flat(q - cam), f) < 1f) continue;
                int n = 0; for (int j = -1; j <= 1; j++) { var b = q + UP * (big ? 1.9f : 0.8f) + rt * ((big ? 0.9f : 0.35f) * j); if (Physics.Linecast(cam, b, GameMain.WALL_MASK, QueryTriggerInteraction.Ignore) || PostBetween(b, cam, 0f, 0f)) n++; }
                if (n < (big ? 1 : 2)) continue; any = true; need = Mathf.Max(need, Vector3.Dot(r, f) - 0.1f); side = Mathf.Max(side, Mathf.Abs(Vector3.Dot(r, rt)) + (big ? 1.3f : 0.8f));
            }
            float dt = Time.unscaledDeltaTime; if (any) { extHold = 0.35f; extWant = need; cutSide = cutExt < 0.05f ? side : Mathf.MoveTowards(cutSide, side, dt * 10f); } else if ((extHold -= dt) <= 0f) extWant = 0f;
            cutExt = Mathf.MoveTowards(cutExt, extWant, dt * (extWant > cutExt ? 18f : 6f)); return extHold > 0f;
        }
        float cutK, cutT; bool gateShown = true; readonly List<GameObject> gateExtra = new List<GameObject>();
        /// 매 프레임: 동굴 배경은 카메라를 따라가고, 카메라가 섬 밖이면 앞을 가리는 벽을 걷음
        void MapTick(GameMain gm)
        {
            var c = gm.cam.transform; sky.position = c.position; var f = G.Flat(c.forward).normalized; var p = gm.player.transform.position; var head = p + UP * 1.1f; var to = c.position - head;
            bool cut = CutWalls && !Town && (!D.IsFloor(c.position) || Region(D.CellOf(c.position)) != Region(D.CellOf(p)) || Physics.SphereCast(head, 0.35f, to.normalized, out _, to.magnitude, GameMain.WALL_MASK, QueryTriggerInteraction.Ignore)
                || Physics.Linecast(c.position, head, GameMain.WALL_MASK, QueryTriggerInteraction.Ignore) || PostBetween(p, c.position));   // 벽에 바짝 붙으면 공 모양 검사가 그 벽을 놓쳐서 반대쪽에서도 봄
            if (FoeHidden(gm, p, c.position, f)) cut |= CutWalls;
            if (cut) cutHold = 0.2f; else if ((cutHold -= Time.unscaledDeltaTime) > 0f) cut = CutWalls;   // 경계에서 깜빡이지 않게 잠깐 유지
            if (gateExtra.Count > 0)   // 문 간판 글자 · 눈동자 · 안쪽 빛은 다른 재질이라, 문이 잘릴 때 함께 감춤
            {
                bool show = !(cut && Vector3.Dot(gatePos - p, f) < 0.6f + cutExt); if (show != gateShown) { gateShown = show; foreach (var g in gateExtra) if (g) g.SetActive(show); }
            }
            cutT = Mathf.MoveTowards(cutT, cut ? 1f : 0f, Time.unscaledDeltaTime * (cut ? 7f : 3.5f)); cutK = Mathf.SmoothStep(0f, 1f, cutT);
            Shader.SetGlobalVector("_PtcCut", new Vector4(p.x, p.y, p.z, cutK)); Shader.SetGlobalVector("_PtcCutDir", new Vector4(f.x, f.z, cutExt, cutSide));
        }

        // 보스의 단검비 · 난타: 보랏빛 황혼으로 가라앉음(바닥과 예고는 계속 잘 보일 만큼만)
        static readonly Color MOOD_AV = G.C("6470cc") * 0.52f, MOOD_FV = G.C("222a72"), MOOD_AS = G.C("a4825e") * 0.52f, MOOD_FS = G.C("3a2618"); Light sun; const float SUN_I = 1.1f;
        public static Color AMB_MOOD => Sand ? MOOD_AS : MOOD_AV;
        public static Color FOG_MOOD => Sand ? MOOD_FS : MOOD_FV;
        /// 라메스의 일식 · 결투: 어두운 분위기 위에 보랏빛 어둠을 한 겹 더(0~1). 2스테이지 보스 방에서만 씀
        public float ecl, eclTo;
        void EclipseTo(float rd)
        {
            if (ecl == eclTo && ecl == 0f) return; ecl = Mathf.MoveTowards(ecl, eclTo, rd / 0.7f); float k = G.Smooth(ecl); Shader.SetGlobalFloat("_PtcEcl", k);
            RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, G.C("7a70c8") * 0.5f, 0.8f * k); RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, G.C("1e1838"), 0.9f * k);
            if (sun) { sun.intensity = Mathf.Lerp(sun.intensity, 0.4f, k); sun.color = Color.Lerp(G.C("fff0cf"), G.C("b9a8ff"), 0.8f * k); }
        }
        public void MoodTo(float e, float rd) { MoodTo(e); EclipseTo(rd); }
        void MoodTo(float e) { Shader.SetGlobalFloat("_PtcMood", e); var lit = LitNow; Shader.SetGlobalVector("_PtcLit", Vector4.Lerp(lit, new Vector4(lit.x + 0.22f, lit.y * 1.1f, lit.z, lit.w), e)); if (sun) sun.intensity = Mathf.Lerp(SUN_I, 0.62f, e); }

        public static Vector2 HAZE = new Vector2(10f, 0.042f);   // 먼 곳을 가리는 안개: 시작 거리(m) · 짙어지는 빠르기(20m 16%, 30m 51%, 40m 80%, 50m 94%)
        public static Vector4 TONE = new Vector4(1.5f, 0.43f, 0.76f, 0f);   // 지도 바탕색의 짙기 · 밝기
        // 큰 명암(그림을 재 보고 정한 값): 전체를 고르게 비추던 햇빛을 구석에서 빼고 방 가운데로 모음
        public static Vector4 LIT = new Vector4(0.26f, 2.2f, 0.2f, 3.4f);     // 구석의 햇빛, 가운데의 햇빛, 벽에서부터 밝아지는 거리(m)
        public static Vector4 LAMP = new Vector4(0.80f, 0.85f, 0.45f, 0.45f);   // 횃불이 닿는 거리(range의 비율), 세기, 물들이는 정도, 푸른 등불이 닿는 거리
        public static Vector4 INK = new Vector4(0.5f, 0.75f, 0.04f, 1.9f);      // 바닥 선의 짙기 · 굵기, 금 간 돌의 비율, 창빛의 세기
        public static Vector4 HAZEK = new Vector4(1.12f, 0.24f, 0f, 18f);       // 안개 밝기: 지평선, 위쪽, 바뀌는 높이(m)
        public static Vector4 DOMEK = new Vector4(1.7f, 0.38f, 0f, 0f);        // 안개 너머로 비치는 돔의 창빛, 벽기둥 그림자
        public static Vector2 HAZE_S = new Vector2(16f, 0.0205f); public static Vector4 HAZEK_S = new Vector4(1.06f, 0.5f, 2f, 34f);   // 2스테이지: 먼 석상과 문 너머 사막이 보이게 더 옅은 모래 안개
        public static Vector2 HAZE_G = new Vector2(30f, 0.0125f);   // 신전 광장: 북쪽 끝의 거상까지 또렷하게
        void MapMood()
        {
            Shader.SetGlobalVector("_PtcLit", LIT); Shader.SetGlobalVector("_PtcLamp", LAMP); Shader.SetGlobalVector("_PtcInk", INK); var hk = Sand ? HAZEK_S : HAZEK; Shader.SetGlobalVector("_PtcHazeK", D.rooms.Exists(q => q.shape == "arena") ? new Vector4(hk.x * (Sand ? 0.86f : 0.74f), hk.y, hk.z, hk.w) : hk);   // 보스 방: 뒤쪽을 가라앉혀 녹타의 윤곽이 뜨게
            Shader.SetGlobalVector("_PtcGod", new Vector4(Hall > 0 ? 1f : 0f, Hall == 1 ? 1f : 0f, Hall == 2 ? 1f : 0f, 0f));
            Shader.SetGlobalVector("_PtcDomeK", DOMEK); Shader.SetGlobalFloat("_PtcWarm", Sand ? 1f : 0f);
            var hz = Hall > 0 ? HAZE_G : Sand ? HAZE_S : HAZE; Shader.SetGlobalVector("_PtcTone", TONE); Shader.SetGlobalVector("_PtcHaze", new Vector4(hz.x, hz.y, Sand ? -60f : MIST_Y, 0f)); Shader.SetGlobalFloat("_PtcSkyOpen", 0f); Shader.SetGlobalFloat("_PtcEcl", 0f);   // 모래 바다에는 섬 아래의 안개가 없음
            RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = hz.x + 2f; RenderSettings.fogEndDistance = hz.x + 1.75f / hz.y;   // 캐릭터도 지도와 비슷하게 멀수록 안개에 묻힘
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (l.type == LightType.Directional) { sun = l; l.color = G.C(Sand ? "fff0cf" : "e8ebff"); l.intensity = SUN_I; l.shadowStrength = 0.8f; }
        }
    }
}
