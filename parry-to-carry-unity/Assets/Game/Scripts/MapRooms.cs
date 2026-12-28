using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ptc
{
    /// 돔 궁전 맵: 방 테마마다 무엇을 어디에 놓을지 + 준비방 · 출구 얼굴 문 · 보물방 · 등불.
    /// 싸우는 자리를 비우려고 큰 것은 벽에 붙이고, 방 가운데에는 납작한 무늬와 카펫만 둠.
    public partial class Level
    {
        readonly Dictionary<Bay, string> big = new Dictionary<Bay, string>();
        readonly List<(Vector3 p, Vector3 n, int region)> pierSpots = new List<(Vector3, Vector3, int)>();
        Transform sky; Transform[] gateLids; Material eyeMat;

        static (string id, float w)[] BigOf(string theme)
        {
            switch (theme)
            {
                case "prison": return new[] { ("cellOpen", 3.1f), ("cell", 3.1f), ("cage", 1.8f), ("cell", 3.1f), ("coffin", 2f) };
                case "library": return new[] { ("books", 2.4f), ("armillary", 1.7f), ("books", 2.4f), ("lectern", 1.6f), ("books", 2.2f) };
                case "throne": return new[] { ("throne", 3.1f), ("organ", 3f), ("knight", 1.6f), ("mirror", 1.8f), ("knight", 1.6f) };
                case "crystal": return new[] { ("crystals", 2.4f), ("mirror", 1.8f), ("crystals", 2.4f), ("cart", 2.9f) };
                case "moon": return new[] { ("moon", 2.6f), ("knight", 1.6f), ("armillary", 1.7f), ("moon", 2.6f), ("urns", 2f) };
                case "crypt": return new[] { ("sarc", 3f), ("knight", 1.6f), ("coffin", 2f), ("tombs", 2.4f), ("skull", 2.2f) };
                case "mushroom": return new[] { ("mush", 2.6f), ("mush", 2.6f), ("stump", 2f), ("urns", 2f) };
                default: return new (string, float)[0];
            }
        }

        void PickModules(Rng r)
        {
            for (int i = 0; i < D.rooms.Count; i++)
            {
                var st = Style(i); var list = Sand ? SandBig(st.id) : BigOf(st.id); var walls = bays.FindAll(b => b.s.region == i && b.kind == BK.Wall && !b.gate); int want = Mathf.Clamp(Mathf.RoundToInt(walls.Count * 0.5f), 2, 5), got = 0;
                r.Shuffle(walls);
                foreach (var (id, w) in list)
                {
                    if (got >= want) break;
                    Bay best = null; float score = -9f;
                    foreach (var b in walls)
                    {
                        if (b.mod != 0 || b.W < w || NearMouth(b.Mid, b.W * 0.5f + 0.7f) || (b.Mid - gatePosD()).magnitude < 4.6f) continue;
                        float s = b.W - w > 1.2f ? -0.5f : 0.5f; foreach (var o in walls) if (o.mod == 3 && (o.Mid - b.Mid).magnitude < 4.2f) s -= big[o] == id ? 2.5f : 1f; if (b.must) s += 0.35f;
                        if (s > score) { score = s; best = b; }
                    }
                    if (best == null) continue; best.mod = 3; big[best] = id; got++;
                }
                int k = r.RangeI(0, 3);
                foreach (var b in walls)
                {
                    if (b.mod != 0 || b.W < 2.3f) continue; k++;
                    b.mod = Sand ? (k % 3 != 0 ? 0 : b.must ? 2 : 1) : !b.must && k % 3 != 2 ? 1 : k % 3 == 0 ? 2 : 0;   // 2스테이지는 창보다 상형문자 석판이 많음
                }
            }
            foreach (var b in bays) if (b.s.region == R_CHEST && b.W >= 2.3f && b.kind == BK.Wall && !NearMouth(b.Mid, 2.4f)) b.mod = FloorNear(b.Mid, -b.s.n, 3f) ? 2 : 1;
            foreach (var b in bays) if (b.s.region == R_PREP && b.W >= 2.3f && b.kind == BK.Wall && !FloorNear(b.Mid, -b.s.n, 3f)) b.mod = Mathf.Abs(b.s.n.x) > 0.9f ? 1 : 0;
        }
        Vector3 gatePosD() => D.Center(D.gateCell) + Vector3.forward * Dungeon.C * 0.5f;

        // ───────── 방 꾸미기

        void MapRooms(Rng r)
        {
            var m = props;
            foreach (var kv in big)
            {
                Use(kv.Key); m = props; var b = kv.Key; float w = b.W; var st = b.st; m.Push(b.Mid, b.Rot);
                if (SandModule(m, kv.Value, w, r, st)) { m.Pop(); continue; }
                switch (kv.Value)
                {
                    case "cask": GiantCask(m, w, r, st); break;
                    case "wine": Shelf(m, Mathf.Min(w - 0.3f, 2.6f), 2.3f, 2, r, st); break;
                    case "books": Shelf(m, Mathf.Min(w - 0.25f, 3f), 2.85f, 0, r, st); break;
                    case "potions": Shelf(m, Mathf.Min(w - 0.3f, 2.5f), 2.35f, 1, r, st); break;
                    case "barrels":
                        LyingBarrel(m, V(-0.52f, 0, 0.62f), 0.46f, 1.05f, r.Range(-4f, 4f), r); LyingBarrel(m, V(0.46f, 0, 0.62f), 0.46f, 1.05f, r.Range(-4f, 4f), r); LyingBarrel(m, V(-0.03f, 0.8f, 0.6f), 0.46f, 1.05f, r.Range(-4f, 4f), r);
                        if (w > 2.8f) Barrel2(m, V(1.3f, 0, 0.62f), r, 0.95f); Blk(m, V(0, 0.8f, 0.6f), V(2f, 1.6f, 1.1f), true); break;
                    case "crates":
                        Crate2(m, V(-0.45f, 0, 0.6f), 1.05f, r.Range(-8f, 8f), r); Crate2(m, V(0.62f, 0, 0.55f), 0.85f, r.Range(-14f, 14f), r); Crate2(m, V(-0.36f, 1.05f, 0.56f), 0.74f, r.Range(-24f, 24f), r); Sack(m, V(0.66f, 0.84f, 0.55f), 0.7f, r); Blk(m, V(0.05f, 0.85f, 0.58f), V(2.1f, 1.7f, 1.05f), true); break;
                    case "cell": Cell(m, Mathf.Min(w - 0.1f, 3.6f), r, st, false); break;
                    case "cellOpen": Cell(m, Mathf.Min(w - 0.1f, 3.6f), r, st, true); break;
                    case "cage": HangCage(m, r); BonePile(m, V(0.2f, 0, 0.7f), r); break;
                    case "lectern": m.Push(V(0, 0, 0.75f)); Lectern(m, r, st); m.Pop(); BookPile(m, V(0.85f, 0, 0.5f), 5, r); BookPile(m, V(-0.8f, 0, 0.45f), 3, r); Cloth1(b, 1.3f, 1.7f, r); break;
                    case "globe": Globe(m, V(0, 0, 0.75f), 1.1f, r); BookPile(m, V(0.85f, 0, 0.5f), 4, r); break;
                    case "oven": Oven(m, w, r, st); break;
                    case "bench": AlchemyBench(m, w, r, st); Herbs(m, Mathf.Min(w - 0.5f, 2.6f), r); break;
                    case "cauldron": Cauldron(m, V(0, 0, 1.0f), 1f, POTION[0], r, false); Glow(m.World(V(0, 1.7f, 1.2f)), POTION[0], 4.5f, 1.1f); Herbs(m, Mathf.Min(w - 0.5f, 2.6f), r); break;
                    case "cart": MineCart(m, Mathf.Min(w, 3.6f), r, st); break;
                    case "crystals":
                        bool alt = r.Randf() < 0.5f; CrystalCluster(m, V(-0.25f, 0, 0.7f), 1.35f, alt ? st.accent : st.accent2, r, 7); CrystalCluster(m, V(0.95f, 0, 0.5f), 0.75f, alt ? st.accent2 : st.accent, r, 5); Glow(m.World(V(0, 1.3f, 1.3f)), alt ? st.accent : st.accent2, 5.5f, 1.5f); Blk(m, V(0.1f, 0.8f, 0.6f), V(2.2f, 1.6f, 1.1f), true); break;
                    case "urns": Urn(m, V(-0.55f, 0, 0.5f), 1.25f, G.C("8f78ea"), G.C("d4dcff"), r); Urn(m, V(0.3f, 0, 0.55f), 1f, G.C("6f9cf2"), G.C("e4ecff"), r); Urn(m, V(0.95f, 0, 0.45f), 0.72f, G.C("a582ee"), G.C("d9ccff"), r); Blk(m, V(0.1f, 0.5f, 0.5f), V(2f, 1f, 0.9f)); break;
                    case "sarc": Sarcophagus(m, w, r, st); Cloth1(b, 1.2f, 1.5f, r); break;
                    case "knight": Knight(m, r, st, r.Randf() < 0.3f); break;
                    case "coffin": Coffin(m, r); break;
                    case "tombs": Tombs(m, Mathf.Min(w - 0.5f, 3.2f), r, st); break;
                    case "skull": BigSkull(m, V(0, 0, 0.95f), r.Range(-14f, 14f), 1.55f, r, false); for (int i = 0; i < 4; i++) Candle2(m, V(-1.1f + i * 0.7f + (i > 1 ? 0.15f : 0f), 0, r.Range(1.2f, 1.6f)), r.Range(0.14f, 0.32f), r, 0.07f); break;
                    case "hornskull": BigSkull(m, V(0, 0, 0.95f), r.Range(-14f, 14f), 1.5f, r, true); break;
                    case "mush":
                        bool pk = r.Randf() < 0.5f; Mushroom(m, V(-0.3f, 0, 0.7f), r.Range(1.9f, 2.4f), r.Range(1.0f, 1.2f), pk ? st.accent : G.C("7fa0ff"), r); Mushroom(m, V(0.85f, 0, 0.75f), r.Range(1.0f, 1.3f), 0.62f, pk ? G.C("9f8cff") : st.accent, r); Mushroom(m, V(-1.1f, 0, 0.95f), 0.55f, 0.36f, st.accent2, r, 0.12f); Mushroom(m, V(0.3f, 0, 1.25f), 0.36f, 0.24f, st.accent, r); Grass(m, V(0.1f, 0, 1.1f), 1.3f, LEAF, r); Grass(m, V(-0.8f, 0, 1.15f), 1.2f, LEAF_D, r); Blk(m, V(0.1f, 0.6f, 0.65f), V(1.9f, 1.2f, 1.1f)); break;
                    case "stump":
                        m.col = WOODB; m.Lathe(V(0, 0, 0.75f), 14, new[] { 0.86f, 0f, 0.6f, 0.16f, 0.54f, 0.5f, 0.56f, 0.72f }, 0.09f, 5); Lt(m, STRAW, V(0, 0.715f, 0.75f), 14, 0.5f, 0f, 0.5f, 0.02f); m.ink = 0f; m.col = WOODB; foreach (float q in new[] { 0.14f, 0.27f, 0.4f }) m.Annulus(V(0, 0.74f, 0.75f), q, q + 0.028f, 20); m.ink = 0.026f; Axe2(m, V(0.16f, 0.6f, 0.8f), Quaternion.Euler(0, 20f, -38f), 1f); Mushroom(m, V(-0.72f, 0, 1.05f), 0.4f, 0.28f, st.accent, r); Mushroom(m, V(0.74f, 0, 0.9f), 0.52f, 0.34f, st.accent2, r); Blk(m, V(0, 0.4f, 0.75f), V(1.3f, 0.8f, 1.2f)); break;
                    case "throne": Throne(m, w, r, st); Cloth1(b, 1.5f, 1.9f, r); break;
                    case "organ": Organ(m, w, r, st); break;
                    case "mirror": Mirror(m, r); break;
                    case "moon": MoonShrine(m, r, st); break;
                    case "armillary": Armillary(m, V(0, 0, 0.85f), 1.05f, r); BookPile(m, V(0.95f, 0, 0.4f), 4, r); break;
                    case "tent": Tent(m, w, r, st); break;
                    case "totem": Totem(m, r, st); break;
                    case "cook": Cauldron(m, V(0, 0, 1.05f), 0.86f, G.C("8fd0ff"), r, true); BonePile(m, V(1.15f, 0, 0.55f), r); Glow(m.World(V(0, 0.9f, 1.8f)), FIRE_L, 5f, 1.3f, true); break;
                    case "rack": WeaponRack(m, w, r, st); break;
                }
                m.Pop();
            }
            // 벽 장식: 비어 있는 벽 칸
            foreach (var b in bays)
            {
                if (b.kind != BK.Wall || b.gate || b.W < 2f || b.s.region == R_DOOR || b.s.region == R_CORR) continue; Use(b); m = props;
                if (b.mod == 2) { Niche(b, r); continue; }
                if (b.mod != 0) continue;
                m.Push(b.Mid, b.Rot); var st = b.st; float q = r.Randf(); float h = Mathf.Min(b.h0, b.h1);
                if (Sand && st.id != "prep") { if (q < 0.5f && h > 2.6f) { m.Push(UP * 0.75f); HieroSlab(m, Mathf.Min(b.W - 0.5f, 2f), 1.7f, 3, 2, r); m.Pop(); } else Cloth1(b, 1.3f, 1.8f, r); m.Pop(); continue; }
                switch (st.id)
                {
                    case "prison": if (q < 0.55f) Shackles(m, r); else Cloth1(b, 1.2f, 1.7f, r); break;
                    case "mushroom": if (q < 0.7f) Vines(m, b.W - 0.4f, h, r, st.accent); else Cloth1(b, 1.2f, 1.7f, r); break;
                    case "library": if (q < 0.7f) Cloth1(b, 1.3f, 1.8f, r); else { m.Push(V(-0.45f, 2.05f, 0.04f)); Candelabra(m, V(0, -0.9f, 0.16f), r); m.Pop(); } break;
                    case "camp": case "prep": if (q < 0.45f) { m.Push(V(0, 2.05f, 0.02f)); Sword2(m, V(-0.62f, -0.62f, 0.05f), Quaternion.Euler(0, 0, -45f), 1.05f, RED); Sword2(m, V(0.62f, -0.62f, 0.1f), Quaternion.Euler(0, 0, 45f), 1.05f, RED); Shield2(m, V(0, 0, 0.12f), Quaternion.identity, 1.25f, st.accent, st.cap); m.Pop(); } else Cloth1(b, 1.3f, 1.8f, r); break;
                    default: if (q < 0.78f) Cloth1(b, r.Range(1.2f, 1.6f), r.Range(1.6f, 2f), r); else Vines(m, b.W - 0.5f, h, r); break;
                }
                m.Pop();
            }
            // 깃발 줄: 벽 위를 따라(준비방 · 알현실 · 투기장)
            foreach (var b in bays)
                if (b.kind == BK.Wall && !b.gate && b.W > 2.4f && (b.st.id == "prep" || (b.st.id == "arena" && Hall == 0) || (b.st.id == "throne" && r.Randf() < 0.6f)))
                    Pennants(PropsOf(b), b.At(0f) + b.s.n * 0.42f + UP * 3.15f, b.At(1f) + b.s.n * 0.42f + UP * 3.15f, 0.4f, r);
            for (int i = 0; i < D.rooms.Count; i++) { Use(i); if (Hall > 0) { HallFloor(); continue; } Fillers(i, r); FloorArt(i, r); Landmark(i, r); }
        }
        MapMesh PropsOf(Bay b) { Use(b); return props; }

        void Cloth1(Bay b, float w, float h, Rng r)
        {
            var st = b.st; props.Push(V(0, Mathf.Min(Mathf.Min(b.h0, b.h1) - 0.35f, 2.95f), 0.02f)); var cs = Sand ? new[] { G.C("2a948a"), G.C("b8512c"), G.C("37a59b"), G.C("c77f2c"), G.C("a8452c") } : new[] { G.C("7a5ae0"), G.C("4a74f0"), G.C("5f88f6"), G.C("8a5fe8"), G.C("4f66ea") }; var c = Pick(r, cs);
            Cloth(props, w, h, Sh(c, 0.96f), Sand ? S_GOLD : GOLD, Sand ? r.RangeI(0, 1) * 2 : r.RangeI(0, 2), r.Randf() < 0.4f, r); props.Pop();
        }

        void Niche(Bay b, Rng r)   // 벽감 안
        {
            var m = props; m.Push(b.Mid + UP * 0.76f - b.s.n * 0.27f, b.Rot); float q = r.Randf(); var st = b.st;
            if (st.id == "vault") { Goblet(m, Vector3.zero, Quaternion.identity, 1.7f); for (int i = 0; i < 6; i++) Coin(m, V(r.Range(-0.4f, 0.4f), 0.01f, r.Range(-0.1f, 0.25f)), Quaternion.Euler(r.Range(-12f, 12f), 0, r.Range(-12f, 12f)), 1.1f); }
            else if (q < 0.34f) { SkullHead(m, V(0, 0, 0), Quaternion.Euler(0, r.Range(-12f, 12f), 0), 0.72f); Candle2(m, V(-0.48f, 0, 0.05f), 0.3f, r); Candle2(m, V(0.48f, 0, 0.1f), 0.18f, r); }
            else if (q < 0.62f) { for (int i = 0; i < 5; i++) Candle2(m, V((i - 2) * 0.23f, 0, r.Range(-0.06f, 0.14f)), r.Range(0.16f, 0.5f), r, 0.06f); Glow(m.World(V(0, 0.8f, 0.7f)), FIRE_L, 3.6f, 0.9f); }
            else if (q < 0.82f) Urn(m, Vector3.zero, 1.05f, st.accent2, st.cap, r);
            else { m.ink = 0f; Bx(m, DARK, 0, 0.62f, -0.2f, 1.4f, 1.3f, 0.06f, 0.01f); m.ink = 0.026f; Eyes(m, V(0.1f, 0.5f, -0.12f), 1.3f, G.C("9fe0ff")); }
            m.Pop();
        }

        /// 구석과 벽가의 작은 것: 방마다 3~7무리, 같은 것이 잇따라 나오지 않게 돌아가며
        void Fillers(int room, Rng r)
        {
            var st = Style(room); var m = props; bool boss = D.rooms[room].shape == "arena"; var spots = new List<(Bay b, float x)>();
            foreach (var b in bays) if (b.s.region == room && b.W > 1.8f && b.mod != 3 && !b.gate && (b.kind != BK.Open || r.Randf() < 0.3f)) { spots.Add((b, -b.W * 0.5f + 0.8f)); spots.Add((b, b.W * 0.5f - 0.8f)); }
            r.Shuffle(spots); int want = Mathf.Clamp(Mathf.RoundToInt(spots.Count * 0.25f), 3, 7), got = 0, kind = r.RangeI(0, 3); var used = new List<Vector3>();
            foreach (var (b, x) in spots)
            {
                if (got >= want) break; var p = b.Mid + b.Rot * V(x, 0, 0.62f); bool ok = !NearMouth(p, 1.9f) && (p - gatePosD()).magnitude > 4.2f && (D.doorCell.x < 0 || (p - D.Center(D.doorCell)).magnitude > 3.4f);
                foreach (var u in used) if ((u - p).sqrMagnitude < 9f) ok = false; foreach (var o in big.Keys) if ((o.Mid - p).magnitude < o.W * 0.5f + 0.75f) ok = false; if (!ok) continue;
                used.Add(p); got++; kind = (kind + 1) % 4; m.Push(b.Mid, b.Rot); m.Push(V(x, 0, 0.55f), r.Range(-8f, 8f)); float q = r.Randf();
                if (boss) { RubblePile(m, V(0, 0, -0.1f), 0.9f, st.trim, st.cap, r); if (q < 0.4f) Grass(m, V(0.4f, 0, 0.2f), 1f, LEAF_D, r); }
                else if (Sand) SandFiller(m, st, kind, r);
                else switch (st.id)
                {
                    case "cellar":
                        if (kind == 0) { Barrel2(m, V(-0.25f, 0, 0), r, 1.05f); Barrel2(m, V(0.55f, 0, 0.1f), r, 0.72f); Blk(m, V(0.1f, 0.5f, 0), V(1.5f, 1f, 0.85f)); }
                        else if (kind == 1) { Sack(m, V(-0.3f, 0, 0), 1.05f, r); Sack(m, V(0.42f, 0, 0.06f), 0.85f, r); Sack(m, V(0.05f, 0.45f, -0.05f), 0.7f, r); Blk(m, V(0.05f, 0.4f, 0), V(1.4f, 0.8f, 0.8f)); }
                        else if (kind == 2) { Crate2(m, Vector3.zero, 0.8f, r.Range(-18f, 18f), r); for (int i = 0; i < 3; i++) Flask(m, V(-0.22f + i * 0.22f, 0.8f, 0.05f), 0.9f, Pick(r, new[] { G.C("8fb0ff"), G.C("9a6be4"), G.C("6f9cf0") }), r, 2); Blk(m, UP * 0.4f, V(0.85f, 0.8f, 0.85f)); }
                        else { Urn(m, V(-0.2f, 0, 0), 1.1f, G.C("8f7fe6"), GOLD, r); Urn(m, V(0.45f, 0, 0.1f), 0.75f, G.C("7f70d6"), G.C("d4dcff"), r); Blk(m, V(0.1f, 0.45f, 0), V(1.2f, 0.9f, 0.8f)); }
                        break;
                    case "prison":
                        if (kind == 0) BonePile(m, Vector3.zero, r); else if (kind == 1) { Bl(m, IRON_D, 0, 0.26f, 0, 0.27f, 0.27f, 0.27f, 14); Chain(m, V(0.2f, 0.32f, 0), V(0.85f, 0.06f, 0.32f), 0.04f, 0.065f); m.col = IRON_D; m.Ring(V(0.99f, 0.06f, 0.36f), V(0.1f, 1f, 0), 0.14f, 0.048f, 12); }
                        else if (kind == 2) { Barrel2(m, Vector3.zero, r, 0.9f); BonePile(m, V(0.7f, 0, 0.1f), r); Blk(m, UP * 0.45f, V(0.8f, 0.9f, 0.8f)); } else { Skeleton(m, V(0, 0.02f, -0.22f), r); } break;
                    case "library":
                        BookPile(m, Vector3.zero, kind % 2 == 0 ? 6 : 3, r); if (kind == 1) { BookPile(m, V(0.62f, 0, 0.05f), 2, r); Candle2(m, V(0.62f, 0.28f, 0.05f), 0.24f, r); } else if (kind == 2) { m.Push(V(0.6f, 0, 0)); m.col = WOODB; m.Lathe(Vector3.zero, 12, new[] { 0.2f, 0f, 0.27f, 0.42f, 0.25f, 0.43f }); for (int i = 0; i < 5; i++) { float a = i * 1.257f; m.col = BONE; m.Rod(V(Mathf.Cos(a) * 0.09f, 0.1f, Mathf.Sin(a) * 0.09f), V(Mathf.Cos(a) * 0.2f, 0.82f, Mathf.Sin(a) * 0.2f), 0.055f, 8); } m.Pop(); }
                        Blk(m, UP * 0.4f, V(0.7f, 0.8f, 0.6f)); break;
                    case "alchemy":
                        if (kind == 0 || kind == 2) { Crate2(m, Vector3.zero, 0.78f, r.Range(-20f, 20f), r); Flask(m, V(-0.14f, 0.79f, 0), 1.25f, Pick(r, POTION), r); Flask(m, V(0.2f, 0.79f, 0.06f), 1f, Pick(r, POTION), r); Blk(m, UP * 0.4f, V(0.85f, 0.8f, 0.85f)); } else if (kind == 1) { Urn(m, Vector3.zero, 1.15f, G.C("6fa0f4"), Color.white, r); Mushroom(m, V(0.55f, 0, 0.1f), 0.4f, 0.26f, RED, r); Blk(m, UP * 0.45f, V(0.8f, 0.9f, 0.8f)); } else { Sack(m, Vector3.zero, 1f, r); for (int i = 0; i < 4; i++) Mushroom(m, V(-0.12f + i * 0.09f, 0.62f, 0.05f), 0.16f, 0.1f, FLAGS[i], r); Blk(m, UP * 0.35f, V(0.8f, 0.7f, 0.8f)); } break;
                    case "crystal":
                        if (kind == 3) { Pickaxe(m, V(-0.1f, 0, -0.1f), Quaternion.Euler(-16f, 10f, 14f)); RubblePile(m, V(0.4f, 0, 0), 0.9f, G.C("7a6cc4"), st.trim, r); } else { CrystalCluster(m, Vector3.zero, kind == 0 ? 0.95f : 0.65f, kind % 2 == 0 ? st.accent : st.accent2, r, 5); Blk(m, UP * 0.5f, V(1f, 1f, 1f)); } break;
                    case "moon":
                        if (kind == 0) Candelabra(m, Vector3.zero, r); else if (kind == 1) Telescope(m, V(0, 0, 0.1f), 1.05f, r); else if (kind == 2) { Urn(m, V(-0.1f, 0, 0), 1.2f, G.C("6f86ea"), SILVER, r); Candle2(m, V(0.55f, 0, 0.15f), 0.3f, r); Blk(m, UP * 0.5f, V(0.85f, 1f, 0.85f)); } else { RubblePile(m, Vector3.zero, 0.95f, st.trim, st.cap, r); CrystalCluster(m, V(0.62f, 0, 0.1f), 0.45f, st.accent, r, 4); } break;
                    case "crypt": if (kind == 0) Candelabra(m, Vector3.zero, r); else if (kind == 1) { for (int i = 0; i < 6; i++) Candle2(m, V(r.Range(-0.42f, 0.42f), 0, r.Range(-0.2f, 0.25f)), r.Range(0.14f, 0.5f), r, 0.075f); } else if (kind == 2) { Urn(m, Vector3.zero, 1.15f, Mix(st.accent2, G.C("7452dc"), 0.6f), st.cap, r); Blk(m, UP * 0.45f, V(0.8f, 0.9f, 0.8f)); } else { m.Push(Vector3.zero, 0f, 0.75f); Tombs(m, 1f, r, st); m.Pop(); } break;
                    case "mushroom": Mushroom(m, Vector3.zero, r.Range(0.7f, 1.15f), r.Range(0.48f, 0.7f), kind % 2 == 0 ? st.accent : kind == 1 ? st.accent2 : G.C("86c4ff"), r); Mushroom(m, V(0.58f, 0, 0.15f), 0.38f, 0.25f, st.accent, r); Grass(m, V(-0.4f, 0, 0.2f), 1.3f, LEAF, r); break;
                    case "throne": if (kind == 0) Candelabra(m, Vector3.zero, r); else if (kind == 1) { Urn(m, V(-0.1f, 0, 0), 1.25f, G.C("7a6ae0"), GOLD, r); Blk(m, UP * 0.5f, V(0.85f, 1f, 0.85f)); } else if (kind == 2) { Crate2(m, Vector3.zero, 0.62f, r.Range(-16f, 16f), r); BookPile(m, UP * 0.62f, 2, r); Goblet(m, V(0.62f, 0, 0.1f), Quaternion.Euler(0, 0, 84f), 1.3f); Blk(m, UP * 0.35f, V(0.7f, 0.7f, 0.7f)); } else { RubblePile(m, V(0, 0, -0.1f), 0.85f, st.trim, st.cap, r); Candle2(m, V(0.62f, 0, 0.1f), 0.3f, r); } break;
                    default: if (kind == 0) Drum(m, Vector3.zero, 1.15f, r); else if (kind == 1) Signpost(m, V(0, 0, 0.1f), r, st.accent); else if (kind == 2) BonePile(m, Vector3.zero, r); else { Crate2(m, Vector3.zero, 0.85f, r.Range(-20f, 20f), r); Sack(m, V(0.75f, 0, 0.1f), 0.8f, r); Blk(m, V(0.2f, 0.4f, 0), V(1.3f, 0.8f, 0.85f)); } break;
                }
                m.Pop(); m.Pop();
            }
            // 벽 모서리 거미줄
            foreach (var b in bays) if (b.s.region == room && b.kind == BK.Wall && !b.gate && b.mod < 3 && b.s0 < 0.01f && r.Randf() < 0.22f && !boss) { m.Push(b.Mid, b.Rot); Web(m, V(b.W * 0.5f - 0.05f, 2.75f, 0.06f), V(-1f, 0, 0), V(0, -1f, 0), 1.25f); m.Pop(); }
        }

        /// 방 바닥 그림: 가운데 무늬 · 찢어진 카펫 · 부서진 판자 · 배수구 · 짚
        void FloorArt(int room, Rng r)
        {
            var st = Style(room); var m = props; var rc = D.rooms[room].rect; var c = D.Center(new Vector2Int(rc.x, rc.y)) * 0.5f + D.Center(new Vector2Int(rc.xMax - 1, rc.yMax - 1)) * 0.5f; string sh = D.rooms[room].shape;
            bool mid = D.IsFloor(c) && D.RoomAtPos(c) == room && D.WallDist(c, 5f) > 3.6f; var cells = D.RoomCells(room); r.Shuffle(cells);
            if (mid && (Sand && (st.id == "tomb" || st.id == "temple" || st.id == "cat" || st.id == "gold") || st.id == "crypt" || st.id == "arena" || st.id == "library" || st.id == "throne" || st.id == "moon")) Medallion(m, c, st.id == "arena" ? 5.2f : 2.7f, st, r);
            else if (mid && Sand) Rug(m, c, r.Range(-24f, 24f), 4.6f, 3f, st.id == "lotus" ? G.C("2f8f86") : G.C("b4532e"), r);
            else if (mid && (st.id == "prison" || st.id == "crystal" || st.id == "mushroom")) Rug(m, c, r.Range(-24f, 24f), 4.6f, 3f, st.id == "prison" ? G.C("5f5fdc") : st.id == "crystal" ? G.C("7a5ae2") : G.C("6c56de"), r);
            int planksN = st.id == "arena" ? 3 : 2, done = D.shape == "lobby" ? 99 : 0; var used = new List<Vector3> { c };
            foreach (var q in cells)
            {
                if (done >= planksN + 2) break; if (D.Openness(q) < 9 || !PropCell(q)) continue; var p = D.Center(q) + V(r.Range(-0.5f, 0.5f), 0, r.Range(-0.5f, 0.5f)); bool ok = true; foreach (var u in used) if ((u - p).magnitude < 4f) ok = false; if (!ok) continue; used.Add(p); done++;
                if (done <= planksN) Planks2(m, p, r); else if (done == planksN + 1) { if (st.id == "prison") Grate(m, p, r); else Rug(m, p, r.Range(0f, 360f), 2.6f, 1.7f, Sand ? Pick(r, new[] { G.C("2f8f86"), G.C("b4532e"), G.C("c98a34") }) : Pick(r, new[] { G.C("7e58e4"), G.C("6262e2"), G.C("9a58da") }), r); }
            }
        }

        static void Planks2(MapMesh m, Vector3 p, Rng r)
        {
            m.Push(p, r.Range(0f, 360f)); int k = r.RangeI(2, 4); m.ink = 0.016f;
            for (int i = 0; i < k; i++)
            {
                float l = r.Range(0.8f, 1.5f), w = r.Range(0.2f, 0.27f); m.Push(V(r.Range(-0.45f, 0.45f), 0.03f + i * 0.022f, r.Range(-0.45f, 0.45f)), Quaternion.Euler(90f, r.Range(-50f, 50f) + (i % 2) * 90f, 0)); m.col = Sh(i % 2 == 0 ? WOODA : WOODB, Vary(r));
                m.Slab(MapMesh.Pts(-l * 0.5f, -w * 0.5f, l * 0.42f, -w * 0.5f, l * 0.5f, -w * 0.18f, l * 0.4f, 0f, l * 0.56f, w * 0.22f, l * 0.44f, w * 0.5f, -l * 0.46f, w * 0.5f, -l * 0.54f, w * 0.16f, -l * 0.44f, -w * 0.08f), -0.028f, 0.028f, 0.012f);
                m.ink = 0f; m.col = WOODC; m.Stroke(Vector3.back, 0.018f, V(-l * 0.4f, w * 0.12f, -0.03f), V(l * 0.3f, w * 0.16f, -0.03f)); m.Stroke(Vector3.back, 0.015f, V(-l * 0.2f, -w * 0.2f, -0.03f), V(l * 0.36f, -w * 0.18f, -0.03f)); m.col = DARK; foreach (float s in new[] { -0.38f, 0.32f }) m.Ball(V(l * s, 0, -0.028f), V(0.022f, 0.022f, 0.012f), 6); m.ink = 0.016f; m.Pop();
            }
            m.ink = 0.026f; m.Pop();
        }

        /// 찢어진 카펫: 금테 · 본판 · 무늬 띠 · 술. 한쪽이 크게 뜯겨 나감
        static void Rug(MapMesh m, Vector3 p, float yaw, float w, float h, Color c, Rng r)
        {
            m.Push(p, yaw); int torn = r.RangeI(0, 1); float[] jag = new float[24]; for (int i = 0; i < 24; i++) jag[i] = r.Range(0.02f, 0.12f) + (i % 2) * 0.06f;
            Vector2[] Shape(float inset)
            {
                var o = new List<Vector2>(); float hw = w * 0.5f - inset, hh = h * 0.5f - inset;
                for (int i = 0; i <= 11; i++) { float k = i / 11f; o.Add(new Vector2(hw - jag[i] * 0.4f - (torn == 0 ? Mathf.Sin(k * 3.14f) * 0.16f * w * (0.7f + jag[i] * 3f) : 0f), Mathf.Lerp(-hh, hh, k))); }
                for (int i = 0; i <= 11; i++) { float k = i / 11f; o.Add(new Vector2(-hw + jag[12 + i] * 0.4f + (torn == 1 ? Mathf.Sin(k * 3.14f) * 0.13f * w * (0.7f + jag[12 + i] * 3f) : 0f), Mathf.Lerp(hh, -hh, k))); }
                return o.ToArray();
            }
            m.col = Sh(c, 0.5f); m.Flat(Shape(-0.035f), 0.004f); m.col = GOLD; m.Flat(Shape(0f), 0.008f); m.col = c; m.Flat(Shape(0.13f), 0.012f); m.col = Mix(c, Color.white, 0.42f);
            float q = torn == 0 ? -0.1f * w : 0.08f * w; foreach (float z in new[] { -1f, 1f }) { m.Push(V(q, 0, z * h * 0.33f)); m.Flat(MapMesh.Pts(-w * 0.28f, -0.045f, w * 0.28f, -0.045f, w * 0.28f, 0.045f, -w * 0.28f, 0.045f), 0.016f); m.Pop(); }
            m.Push(V(q, 0, 0)); m.col = GOLD; m.Flat(MapMesh.Pts(-h * 0.36f, 0, 0, -h * 0.22f, h * 0.36f, 0, 0, h * 0.22f), 0.016f); m.col = Mix(c, DARK, 0.25f); m.Flat(MapMesh.Pts(-h * 0.28f, 0, 0, -h * 0.17f, h * 0.28f, 0, 0, h * 0.17f), 0.02f); m.col = Mix(c, Color.white, 0.55f); m.Flat(MapMesh.Pts(-h * 0.13f, 0, 0, -h * 0.08f, h * 0.13f, 0, 0, h * 0.08f), 0.024f);
            foreach (float x in new[] { -1f, 1f }) { m.col = GOLD; m.Push(V(x * h * 0.5f, 0, 0)); m.Flat(MapMesh.Pts(-0.1f, 0, 0, -0.1f, 0.1f, 0, 0, 0.1f), 0.016f); m.Pop(); } m.Pop(); m.Pop();
        }

        void Medallion(MapMesh m, Vector3 p, float R, MapStyle st, Rng r)
        {
            m.Push(p, st.turn); Color ln = st.fLine, a = Mix(st.fA, Color.white, 0.2f), b = Mix(st.fC, st.accent2, 0.16f), g = Mix(st.cap, st.fA, 0.35f); float y = 0.005f; m.ink = 0f;
            m.col = ln; m.Annulus(V(0, y, 0), 0f, R, 56); m.col = a; m.Annulus(V(0, y + 0.003f, 0), R * 0.86f, R - 0.045f, 56); m.col = b; m.Annulus(V(0, y + 0.003f, 0), 0f, R * 0.86f - 0.045f, 56);
            m.col = ln; int n = st.id == "arena" ? 24 : 16; for (int i = 0; i < n; i++) { float t = i * Mathf.PI * 2f / n + 0.1f; var d = V(Mathf.Cos(t), 0, Mathf.Sin(t)); m.Stroke(UP, 0.05f, d * (R * 0.85f) + UP * (y + 0.006f), d * (R * 0.93f) + UP * (y + 0.006f), d * (R - 0.03f) + UP * (y + 0.006f)); }
            Vector2[] Star(int k, float r0, float r1, float turn) { var o = new Vector2[k * 2]; for (int i = 0; i < k * 2; i++) { float t = i * Mathf.PI / k + turn, q = i % 2 == 0 ? r0 : r1; o[i] = new Vector2(Mathf.Cos(t) * q, Mathf.Sin(t) * q); } return o; }
            m.col = ln; m.Flat(Star(8, R * 0.83f, R * 0.42f, 0.39f), y + 0.006f); m.col = Mix(st.fA, st.accent2, 0.2f); m.Flat(Star(8, R * 0.78f, R * 0.385f, 0.39f), y + 0.009f);
            m.col = ln; m.Flat(Star(4, R * 0.8f, R * 0.3f, 0f), y + 0.012f); m.col = g; m.Flat(Star(4, R * 0.74f, R * 0.265f, 0f), y + 0.015f); m.col = ln; m.Annulus(V(0, y + 0.018f, 0), 0f, R * 0.25f, 30); m.col = Mix(G.C("8d66e0"), st.fC, 0.4f); m.Annulus(V(0, y + 0.021f, 0), 0f, R * 0.215f, 30);
            m.col = Mix(g, Color.white, 0.15f); m.Flat(st.id == "moon" ? Crescent(R * 0.15f) : Star(4, R * 0.17f, R * 0.055f, 0.785f), y + 0.024f);   // 가운데는 웅덩이처럼 보이지 않게 별 · 초승달 문장
            m.ink = 0.026f; m.Pop();
        }

        static void Grate(MapMesh m, Vector3 p, Rng r) { m.Push(p, r.RangeI(0, 1) * 90f); m.ink = 0f; m.col = G.C("2f2a5a"); m.Flat(MapMesh.Pts(-0.62f, -0.62f, 0.62f, -0.62f, 0.62f, 0.62f, -0.62f, 0.62f), 0.006f); m.ink = 0.014f; for (int i = 0; i < 6; i++) Bx(m, IRON_L, (i - 2.5f) * 0.21f, 0.018f, 0, 0.09f, 0.035f, 1.2f, 0.012f); foreach (float s in new[] { -0.62f, 0.62f }) { Bx(m, IRON_D, s, 0.022f, 0, 0.12f, 0.045f, 1.36f, 0.015f); Bx(m, IRON_D, 0, 0.022f, s, 1.36f, 0.045f, 0.12f, 0.015f); } m.ink = 0.026f; m.Pop(); }

        // ───────── 준비방: 아늑한 출발 방 + 바닥에서 솟는 창살

        void MapPrep(Rng r)
        {
            if (D.doorCell.x < 0) return; Use(R_PREP); var m = props; var dc = D.Center(D.doorCell); doorPos = dc; var st = styles[R_PREP];
            foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) Pier(dc + V(x * 1.42f, 0, z * 0.86f), Quaternion.identity, 2.75f, st, r, 0.85f, 0.95f);
            if (Sand) Lintel(dc, Quaternion.identity, 3.9f, 2.75f, 0.92f, 0.62f, st, r, false);
            stone.mode = 3f; const int N = 7; if (!Sand) for (int i = 0; i < N; i++) { float a = Mathf.PI * (i + 0.5f) / N; bool key = i == 3; stone.Push(dc + V(-Mathf.Cos(a) * 1.42f, 2.86f + Mathf.Sin(a) * 0.86f, 0), Quaternion.Euler(0, 0, 90f - a * Mathf.Rad2Deg)); stone.col = Sh(key ? st.accent : i % 2 == 0 ? st.trim : st.cap, Vary(r, 0.04f)); stone.Box(V(0, 0, 0), V(0.62f, key ? 0.7f : 0.5f, key ? 2.2f : 2f), 0.07f, r, 0.015f); stone.Pop(); } stone.mode = 0f;
            var bm = new MapMesh(); bm.ink = 0.022f; for (int i = 0; i < 5; i++) { float x = -0.72f + i * 0.36f; bm.col = IRON_L; bm.Rod(V(x, -0.1f, 0), V(x, 2.35f, 0), 0.07f, 9); Lt(bm, GOLD_D, V(x, 2.3f, 0), 8, 0.11f, 0f, 0.1f, 0.08f, 0.004f, 0.42f); } foreach (float y in new[] { 0.5f, 1.75f }) Bx(bm, IRON_D, 0, y, 0, 1.9f, 0.16f, 0.17f, 0.04f);
            prepBars = new GameObject("prepBars").transform; prepBars.SetParent(transform, false); prepBars.position = dc + Vector3.down * 3f;
            var pm = MapStyle.Mat(0, Color.white, Color.white, Color.white, Color.black, Color.green, 0f, 0f, 1f, 1f, ctl, ctlRect); bm.Bake(prepBars, "bars", pm, true, false);
            prepCol = Solid(dc + UP * 1.5f, V(Dungeon.C, 3f, 0.4f), BARS_LAYER, "prepBarsCol"); prepCol.enabled = false;
            var c = D.Center(D.startCell); Rug(m, V(D.Center(new Vector2Int(D.prepRect.x + D.prepRect.width / 2, 0)).x, 0, c.z + 0.4f), 90f, 5f, 3f, Sand ? G.C("2f8f86") : G.C("6862e0"), r);
            // 구석: 허수아비 · 무기 거치대 · 짐
            var a0 = D.Center(new Vector2Int(D.prepRect.x, D.prepRect.yMax - 1)); var a1 = D.Center(new Vector2Int(D.prepRect.xMax - 1, D.prepRect.yMax - 1)); m.Push(a0 + V(0.15f, 0, 0.2f), 40f); Dummy(m, Vector3.zero, r); m.Pop();
            m.Push(a1 + V(-0.1f, 0, 0.1f), -35f); Crate2(m, V(-0.1f, 0, -0.1f), 0.85f, 12f, r); Crate2(m, V(-0.1f, 0.85f, -0.1f), 0.56f, -16f, r); Sack(m, V(0.62f, 0, 0.35f), 0.9f, r); Blk(m, V(0.1f, 0.6f, 0f), V(1.4f, 1.2f, 1f)); m.Pop();
            var b0 = D.Center(new Vector2Int(D.prepRect.x, D.prepRect.y)); m.Push(b0 + V(-0.45f, 0, -0.3f), 90f); Barrel2(m, Vector3.zero, r); Blk(m, UP * 0.5f, V(0.85f, 1f, 0.85f)); m.Pop();
        }

        // ───────── 출구: 잠자던 돌 얼굴. 이빨 창살이 내려가면 눈을 뜨고 입이 푸르게 빛남

        void GateWall(Bay b, MapMesh w) { w.col = Color.white; Panel(w, b.At(0f), b.s.Dir, b.s.n, b.s.u + b.s0, b.W, 0f, 3.4f, 3.4f); }

        void MapGate(Rng r)
        {
            var face = gatePosD(); gatePos = face + Vector3.back * 0.9f; var gt = new GameObject("gate").transform; gt.SetParent(transform, false); gt.position = face + Vector3.back * 0.55f; var st = Style(Region(D.gateCell));
            Use(Region(D.gateCell)); var m = props; m.Push(face, 180f); Color s1 = G.C("8f86ea"), s2 = G.C("7468d4"), s3 = G.C("b4acfa"); m.ink = 0.036f;
            foreach (float x in new[] { -1f, 1f })
            {
                Bx(m, s2, x * 2.02f, 0.5f, 0.55f, 1.04f, 1.06f, 1.3f, 0.16f, r, 0.03f); Bx(m, s1, x * 1.98f, 1.5f, 0.5f, 0.92f, 1.1f, 1.16f, 0.16f, r, 0.03f); Bx(m, s1, x * 2.02f, 2.5f, 0.52f, 1.02f, 1.1f, 1.2f, 0.18f, r, 0.03f);
                Bl(m, s3, x * 1.98f, 1.62f, 1.05f, 0.3f, 0.26f, 0.14f); m.ink = 0.024f; m.col = BONE; m.Lathe(V(x * 1.34f, 0f, 0.86f), 9, new[] { 0.17f, 0f, 0.15f, 0.28f, 0.07f, 0.58f, 0.004f, 0.78f }); m.ink = 0.036f;
                if (Sand) continue;   // 2스테이지는 뿔 대신 고양이 귀와 줄무늬 두건
                m.col = BONE_D; m.Tube(MapMesh.Curve(6, V(x * 1.9f, 3.9f, 0.4f), V(x * 2.75f, 4.12f, 0.45f), V(x * 3.0f, 4.95f, 0.55f)), k => 0.34f * (1f - k * 0.88f), 12); m.ink = 0.02f; m.col = GOLD; m.Ring(V(x * 2.36f, 4.02f, 0.42f), V(x, 0.28f, 0), 0.31f, 0.06f, 16); m.ink = 0.036f;
                m.col = s2; m.Slab(MapMesh.Pts(x * 2.35f, 2.75f, x * 3.35f, 3.35f, x * 3.05f, 2.75f, x * 3.2f, 2.3f, x * 2.75f, 2.2f, x * 2.35f, 2.05f), 0.3f, 0.5f, 0.06f);
            }
            if (Sand) CatGate(m, r);
            Bx(m, s1, 0, 3.52f, 0.55f, 4.7f, 1.16f, 1.3f, 0.26f, r, 0.03f, 0.05f); Bx(m, s2, 0, 2.98f, 0.72f, 3.3f, 0.36f, 1.2f, 0.14f, r, 0.02f); Bx(m, s3, 0, 4.18f, 0.5f, 2.3f, 0.5f, 1.06f, 0.18f, r, 0.03f, 0.2f);
            foreach (float x in new[] { -1f, 1f }) { m.ink = 0.02f; Bl(m, s2, x * 0.3f, 3.22f, 1.24f, 0.2f, 0.15f, 0.15f); m.ink = 0f; Bl(m, DARK, x * 0.3f, 3.19f, 1.36f, 0.09f, 0.07f, 0.05f, 9); m.ink = 0.03f; Bl(m, G.C("f2efff"), x * 1.12f, 3.72f, 1.12f, 0.46f, 0.44f, 0.26f, 18); }
            m.ink = 0.02f; m.col = Color.white; for (int i = 0; i < 6; i++) { float x = (i - 2.5f) * 0.52f; m.Lathe(V(x, 2.84f, 1.12f), 7, i == 0 || i == 5 ? new[] { 0.004f, -0.62f, 0.08f, -0.36f, 0.14f, 0f } : new[] { 0.004f, -0.3f, 0.07f, -0.16f, 0.12f, 0f }); }
            // 입에 매단 나무 간판
            m.Push(V(0, 2.3f, 1.36f), Quaternion.Euler(0, 0, -2f)); foreach (float x in new[] { -0.72f, 0.72f }) Chain(m, V(x, 0.2f, 0), V(x, 0.72f, -0.06f), 0.03f, 0.055f); m.ink = 0.024f; Bx(m, WOODB, 0, 0.14f, 0, 2.02f, 0.3f, 0.1f, 0.04f, r, 0.02f); Bx(m, WOODC, 0.03f, -0.14f, 0, 1.94f, 0.28f, 0.1f, 0.04f, r, 0.02f); m.ink = 0.012f; foreach (float x in new[] { -0.88f, 0.88f }) Bl(m, GOLD, x, 0.14f, 0.05f, 0.05f, 0.05f, 0.04f, 8); m.Pop();
            m.ink = 0.026f; m.Pop();
            // 혀 모양 붉은 카펫
            m.Push(face, 180f); var tg = new List<Vector2> { new Vector2(-0.95f, 0.1f), new Vector2(-1.02f, 3f) }; for (int i = 0; i <= 10; i++) { float a = Mathf.PI - Mathf.PI * i / 10f; tg.Add(new Vector2(Mathf.Cos(a) * 1.02f, 3.2f + Mathf.Sin(a) * 0.85f)); } tg.Add(new Vector2(0.95f, 0.1f)); var tp = tg.ToArray(); m.col = G.C("43359c"); m.Flat(tp, 0.004f); for (int i = 0; i < tp.Length; i++) tp[i] = new Vector2(tp[i].x * 0.91f, tp[i].y * 0.98f); m.col = G.C("8069e8"); m.Flat(tp, 0.008f); m.ink = 0f; m.col = G.C("6551d2"); m.Stroke(UP, 0.12f, V(0, 0.012f, 0.4f), V(0.03f, 0.012f, 1.8f), V(0, 0.012f, 3.5f)); m.ink = 0.026f; m.Pop();
            // 이빨 창살(열리면 내려감)
            gateBars = new GameObject("bars").transform; gateBars.SetParent(gt, false); var bm = new MapMesh { ink = 0.022f }; for (int i = 0; i < 6; i++) { float x = -1.2f + i * 0.48f; Lt(bm, i % 2 == 0 ? BONE : BONE_D, V(x, 0, 0.05f), 9, 0.17f, 0f, 0.17f, 1.7f, 0.12f, 2.25f, 0.005f, 2.75f); } Bx(bm, IRON_D, 0, 0.55f, 0.05f, 2.9f, 0.18f, 0.24f, 0.05f); Bx(bm, IRON_D, 0, 1.5f, 0.05f, 2.9f, 0.18f, 0.24f, 0.05f);
            var pm = MapStyle.Mat(0, Color.white, Color.white, Color.white, Color.black, Color.green, 0f, 0f, 1f, 1f, ctl, ctlRect); bm.Bake(gateBars, "teeth", pm, true, false);
            var portal = Toon.AddMat(gt, Toon.Box(V(3.1f, 2.9f, 0.02f)), Toon.Unshaded(G.C("7fc4ff")), V(0, 1.42f, 0.5f), false); portal.sharedMaterial.SetColor("_BaseColor", Warm(G.C("2b2a66"))); portalMat = portal.sharedMaterial;
            portalLight = Toon.Node(gt, "portalLight", V(0, 1.5f, -1.2f)).AddComponent<Light>(); portalLight.type = LightType.Point; portalLight.color = G.C("7fc4ff"); portalLight.range = 7f; portalLight.intensity = 0f;
            // 눈꺼풀(감긴 눈) · 눈동자
            eyeMat = Toon.Unshaded(Warm(G.C("2f2a5a"))); gateLids = new Transform[2]; for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -1.12f : 1.12f; var ey = Toon.AddMat(gt, Toon.Sphere(0.16f, 14), eyeMat, V(x * 0.96f, 3.7f, -0.76f), false); ey.transform.localScale = V(0.8f, 1.25f, 0.6f); gateExtra.Add(ey.gameObject);
                var lid = new MapMesh { ink = 0.024f }; lid.col = s3; lid.Lathe(Vector3.zero, 16, new[] { 0.5f, 0f, 0.49f, 0.12f, 0.4f, 0.3f, 0.24f, 0.42f, 0.001f, 0.48f }, 0f, 0, 0.72f); var lt = new GameObject("lid").transform; lt.SetParent(gt, false); lt.localPosition = V(x, 3.62f, -0.56f); lt.localRotation = Quaternion.Euler(-38f, 0, 0); lid.Bake(lt, "lidMesh", pm, false, false); gateLids[i] = lt;
            }
            var lab = Label3.Make(Town ? "던전" : "다음 층", G.C("f0eaff"), 58); lab.transform.SetParent(gt, false); lab.transform.localPosition = V(0, 2.3f, -0.9f); lab.transform.localRotation = Quaternion.Euler(0, 0, 2f); lab.NoDepthTest = false; lab.enabled = false;   // 간판 글자: 카메라를 따라 돌지 않음
            gateExtra.Add(lab.gameObject); gateExtra.Add(portal.gameObject);
            gateCol = Solid(face + V(0, 1.5f, -0.3f), V(3f, 3f, 0.3f), 0, "gateCol"); foreach (float x in new[] { -2f, 2f }) Solid(face + V(x, 1.5f, -0.55f), V(1.1f, 3f, 1.25f), BARS_LAYER, "gateJaw");
        }

        void OpenEyes()
        {
            if (gateLids == null) return; var ls = gateLids; var em = eyeMat;
            Tw.Run(this, 0.5f, k => { foreach (var l in ls) if (l) l.localRotation = Quaternion.Euler(Mathf.LerpUnclamped(-38f, 42f, G.EaseOutBack(k)), 0, 0); em.SetColor("_BaseColor", Color.Lerp(Warm(G.C("2f2a5a")), Sand ? G.C("2fc4b4") : G.C("4f8bff"), k)); });
        }

        // ───────── 보물방

        void MapChestRoom(Rng r)
        {
            if (D.chestRect.width <= 0) return; Use(R_CHEST); var m = props; var st = styles[R_CHEST]; var mid = D.Center(new Vector2Int(D.chestRect.x + D.chestRect.width / 2, D.chestRect.y + D.chestRect.height / 2)); var front = Vector3.forward; float bd = 1e9f; foreach (var c in D.chestCorr) { var p = D.Center(c); if ((p - mid).sqrMagnitude < bd) { bd = (p - mid).sqrMagnitude; front = G.Flat(p - mid).normalized; } } if (front.sqrMagnitude < 0.01f) front = Vector3.forward;
            Medallion(m, mid, 2.5f, st, r); var rot = Quaternion.LookRotation(front);
            foreach (var (x, z, s) in new[] { (-3.3f, -3.3f, 1.15f), (3.35f, -3.2f, 1f), (-3.5f, 2.4f, 0.7f) }) { m.Push(mid + rot * V(x, 0, z), rot); GoldHeap(m, Vector3.zero, 1.25f * s, 0.85f * s, r); Blk(m, V(0, 0.4f * s, 0), V(2f, 0.8f, 1.8f) * s); m.Pop(); }
            m.Push(mid + rot * V(3.6f, 0, 2.6f), rot); Urn(m, Vector3.zero, 1.2f, G.C("6f9cf2"), GOLD, r); Urn(m, V(-0.2f, 0, -0.85f), 0.85f, G.C("b58cf4"), GOLD, r); Blk(m, V(-0.1f, 0.5f, -0.4f), V(0.9f, 1f, 1.7f)); m.Pop(); Sword2(props, mid + rot * V(-3.0f, 0.5f, -2.9f), rot * Quaternion.Euler(0, 0, 18f), 1.25f, RED);
            Glow(mid + UP * 2.6f, G.C("c2c6ff"), 8f, 1.3f); MakeChest(mid, front);
        }

        // ───────── 등불: 벽 기둥의 횃불, 다리의 등롱

        void Sconce(Vector3 p, Vector3 n, Rng r)
        {
            var m = props; m.Push(p, Quaternion.LookRotation(n)); m.mode = 7f; Bx(m, IRON_D, 0, 0, 0.03f, 0.24f, 0.42f, 0.1f, 0.03f); m.col = IRON_D; m.Tube(MapMesh.Curve(4, V(0, -0.1f, 0.05f), V(0, -0.16f, 0.24f), V(0, 0.02f, 0.34f)), k => 0.045f, 7); Lt(m, IRON_D, V(0, 0f, 0.34f), 10, 0.07f, 0f, 0.17f, 0.1f, 0.2f, 0.2f, 0.17f, 0.21f); Flame(m, V(0, 0.18f, 0.34f), 1.45f, r, 2.3f); m.Pop();
            Glow(p + n * 1.2f + UP * 0.5f, FIRE_L, 8f, TORCH_I, true); Halo(p + n * 0.34f + UP * 0.6f, 1.25f, FIRE_L, 0.21f, true);
        }

        void MapLights(Rng r)
        {
            var placed = new List<Vector3>(); r.Shuffle(pierSpots); foreach (var (p, n, reg) in pierSpots) { bool ok = true; foreach (var q in placed) if ((q - p).magnitude < 6.5f) ok = false; if (!ok) continue; placed.Add(p); Use(reg); Sconce(p + UP * 2.05f + n * 0.26f, n, r); }
            int i = 0; foreach (var b in bays)
            {
                if (b.s.region != R_CORR || b.kind != BK.Open) continue; Use(b); var m = stone; for (float t = 1.9f; t < b.W; t += 4.6f)
                {
                    var p = b.At(t / b.W) - b.s.n * 0.32f; bool ok = true; foreach (var q in placed) if ((q - p).magnitude < 4.2f) ok = false; if (!ok) continue; placed.Add(p); i++;
                    if (Sand) { CausewayMark(b, p, i, r); continue; }
                    m.Push(p, b.Rot * Quaternion.Euler(0, 0, r.Range(-3f, 3f))); m.col = WOODC; m.Tube(MapMesh.Curve(4, V(0, -0.2f, 0), V(0.02f, 1.3f, 0.02f), V(0, 2.3f, 0.05f), V(0, 2.62f, 0.32f), V(0, 2.52f, 0.6f)), k => Mathf.Lerp(0.11f, 0.055f, k), 8); m.Pop();
                    var lp = p + b.s.n * 0.6f + UP * 1.88f; m.col = IRON_L; m.Rod(lp + UP * 0.54f, lp + UP * 0.7f, 0.016f, 5); props.Push(lp, b.Rot); Lantern(props, Vector3.zero, 1.15f, i % 2 == 0 ? G.C("b4dcff") : G.C("d0baff")); props.Pop(); Glow(lp + b.s.n * 0.5f + UP * 0.1f, G.C("a4b4ff"), 7.5f, 1.35f, true);
                }
            }
        }

    }
}
