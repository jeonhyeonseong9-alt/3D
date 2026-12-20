using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ptc
{
    /// 방 꾸미기(조형물): 나무통 · 상자 · 부서진 판자 · 찢어진 카펫 · 돌무더기 · 벽 깃발 · 빛나는 수정.
    /// 키가 있는 것(통 · 상자 · 수정)은 벽에 붙여 놓고 충돌 상자를 달아 길찾기 그물을 구울 때 피해 가게 함.
    /// 납작한 것(판자 · 카펫 · 돌 부스러기)은 충돌 없이 바닥에만. 보스 층은 납작한 것과 깃발만.
    public partial class Level
    {
        static readonly Color WOOD = G.C("c08a4e"), WOOD_D = G.C("8e5c33"), WOOD_L = G.C("dba567"), BAND = G.C("4d4466");
        static readonly Color STONE = G.C("9a8fbf"), STONE_D = G.C("7a6fa0");
        static readonly Color[] CLOTH = { G.C("ff4f6d"), G.C("2fb7c4"), G.C("ffb83a"), G.C("8f5bff") };
        static readonly Color[] RUG = { G.C("e8445e"), G.C("2a9fb0"), G.C("7a4fe0") };   // 금 테두리와 겹치지 않게 금색은 뺌
        static readonly Color[] CRYSTAL = { G.C("5ff0ff"), G.C("ff6fb5"), G.C("ffd84a") };
        static readonly Vector2Int[] DIRS4 = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        Material _wood, _woodD, _woodL, _band, _stone, _stoneD;

        void PropMats()
        {
            _wood = Toon.EnvMat(WOOD, true, 0f, 0.025f); _woodD = Toon.EnvMat(WOOD_D, true, 0f, 0.02f); _woodL = Toon.EnvMat(WOOD_L, false);
            _band = Toon.EnvMat(BAND, false); _stone = Toon.EnvMat(STONE, true, 0f, 0.02f); _stoneD = Toon.EnvMat(STONE_D, true, 0f, 0.02f);
        }

        /// 칸 c가 방 안이고, 문간 · 준비방 · 상자방 · 출구 근처가 아님
        bool PropCell(Vector2Int c)
        {
            if (!D.IsFloorCell(c) || D.IsPrepCell(c) || D.IsChestCell(c) || D.IsCorridor(c)) return false;
            if (c == D.gateCell || c == D.doorCell || c == D.startCell) return false;
            if ((D.Center(c) - gatePos).magnitude < 3.5f) return false;
            return true;
        }

        void BuildProps(Rng rng)
        {
            PropMats();
            bool boss = D.rooms.Count == 1 && D.rooms[0].shape == "arena";
            // 벽을 따라 놓을 자리: 바깥쪽이 벽이고, 안쪽으로 두 칸이 바닥, 벽을 따라 양옆도 바닥(곧은 벽)
            var wallSpots = new List<(Vector2Int c, Vector2Int d)>();
            var inner = new List<Vector2Int>();
            for (int y = 0; y < D.gh; y++)
                for (int x = 0; x < D.gw; x++)
                {
                    var c = new Vector2Int(x, y);
                    if (!PropCell(c)) continue;
                    if (D.Openness(c) >= 9) inner.Add(c);
                    foreach (var d in DIRS4)
                    {
                        if (D.IsFloorCell(c + d)) continue;
                        if (!D.IsFloorCell(c - d) || !D.IsFloorCell(c - d * 2)) continue;
                        var side = new Vector2Int(d.y, d.x);
                        if (!D.IsFloorCell(c + side) || !D.IsFloorCell(c - side)) continue;
                        wallSpots.Add((c, d));
                    }
                }
            rng.Shuffle(wallSpots);
            rng.Shuffle(inner);
            var used = new List<Vector3>();
            bool Free(Vector3 p, float r)
            {
                foreach (var u in used) if ((u - p).sqrMagnitude < r * r) return false;
                foreach (var t in torches) if (G.Flat(t.transform.position - p).sqrMagnitude < 1.6f * 1.6f) return false;
                return true;
            }

            int rooms = Mathf.Max(D.rooms.Count, 1);
            int wantTall = boss ? 0 : 3 * rooms, wantBanner = 2 * rooms + (boss ? 4 : 0), wantCrystal = boss ? 0 : rooms, wantRubble = 2 * rooms;
            int tall = 0, banner = 0, crystal = 0, rubble = 0;
            foreach (var (c, d) in wallSpots)
            {
                var outw = new Vector3(d.x, 0, -d.y);
                var along = new Vector3(-outw.z, 0, outw.x);
                var basePos = D.Center(c) + outw * 0.42f + along * rng.Range(-0.45f, 0.45f);
                if (banner < wantBanner && Free(basePos, 2.6f))
                {
                    Banner(D.Center(c) + outw * (Dungeon.C * 0.5f - 0.04f), -outw, CLOTH[rng.RangeI(0, CLOTH.Length - 1)], rng);
                    used.Add(basePos); banner++;
                    continue;
                }
                if (tall < wantTall && Free(basePos, 2.2f))
                {
                    float r = rng.Randf();
                    if (r < 0.4f) Barrels(basePos, outw, rng);
                    else Crates(basePos, outw, rng);
                    used.Add(basePos); tall++;
                    continue;
                }
                if (crystal < wantCrystal && Free(basePos, 3f))
                {
                    Crystals(basePos, CRYSTAL[rng.RangeI(0, CRYSTAL.Length - 1)], rng);
                    used.Add(basePos); crystal++;
                    continue;
                }
                if (rubble < wantRubble && Free(basePos, 1.6f))
                {
                    Rubble(basePos, rng);
                    used.Add(basePos); rubble++;
                }
            }
            // 방 안쪽: 찢어진 카펫과 부서진 판자(납작해서 충돌 없음)
            int wantRug = rooms + (boss ? 1 : 0), wantPlank = 2 * rooms + (boss ? 2 : 0), rug = 0, plank = 0;
            foreach (var c in inner)
            {
                var p = D.Center(c) + new Vector3(rng.Range(-0.4f, 0.4f), 0, rng.Range(-0.4f, 0.4f));
                if (rug < wantRug && Free(p, 4.5f) && D.Openness(c) >= 9)
                {
                    TornRug(p, rng.Range(0f, 360f), RUG[rng.RangeI(0, RUG.Length - 1)], rng);
                    used.Add(p); rug++;
                    continue;
                }
                if (plank < wantPlank && Free(p, 2.4f))
                {
                    BrokenPlanks(p, rng);
                    used.Add(p); plank++;
                }
            }
        }

        // ───────── 하나씩

        void Barrels(Vector3 p, Vector3 outw, Rng rng)
        {
            var n = Toon.Node(transform, "barrels", p).transform;
            int k = rng.RangeI(1, 2);
            for (int i = 0; i < k; i++)
            {
                var q = new Vector3(i == 0 ? 0f : 0.62f * (rng.Randf() < 0.5f ? -1f : 1f), 0, i == 0 ? 0f : -0.15f);
                q = Quaternion.LookRotation(outw) * q;
                Barrel(n, q, rng);
            }
            Solid(p + Vector3.up * 0.5f, new Vector3(k == 1 ? 0.8f : 1.5f, 1f, 0.8f), 0, "barrelCol").transform.rotation = Quaternion.LookRotation(outw);
        }

        void Barrel(Transform parent, Vector3 lp, Rng rng)
        {
            var b = Toon.Node(parent, "barrel", lp).transform;
            b.localRotation = Quaternion.Euler(0, rng.Range(0f, 360f), 0);
            Toon.AddMat(b, Toon.Cyl(0.33f, 0.3f, 0.9f, 14), _wood, new Vector3(0, 0.45f, 0));
            Toon.AddMat(b, Toon.Cyl(0.31f, 0.31f, 0.02f, 14), _woodL, new Vector3(0, 0.905f, 0), false);
            foreach (float y in new[] { 0.18f, 0.72f })
                Toon.AddMat(b, Toon.Cyl(0.345f, 0.335f, 0.07f, 14), _band, new Vector3(0, y, 0), false);
            // 세로 판자 줄(만화 잉크 선)
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                var s = Toon.AddMat(b, Toon.Box(new Vector3(0.025f, 0.86f, 0.02f)), _woodD, new Vector3(Mathf.Sin(a) * 0.325f, 0.45f, Mathf.Cos(a) * 0.325f), false);
                s.transform.localRotation = Quaternion.Euler(0, a * Mathf.Rad2Deg, 0);
                s.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        void Crates(Vector3 p, Vector3 outw, Rng rng)
        {
            var n = Toon.Node(transform, "crates", p).transform;
            n.rotation = Quaternion.LookRotation(outw) * Quaternion.Euler(0, rng.Range(-12f, 12f), 0);
            Crate(n, new Vector3(0, 0, 0), 0.8f);
            if (rng.Randf() < 0.6f) Crate(n, new Vector3(rng.Range(-0.12f, 0.12f), 0.8f, 0.05f), 0.6f, rng.Range(-20f, 20f));
            else Crate(n, new Vector3(0.75f, 0, 0.1f), 0.55f, rng.Range(-25f, 25f));
            if (rng.Randf() < 0.5f) Candle(n, new Vector3(-0.22f, 0.8f, -0.2f));
            Solid(p + Vector3.up * 0.5f, new Vector3(1.4f, 1f, 0.9f), 0, "crateCol").transform.rotation = n.rotation;
        }

        void Crate(Transform parent, Vector3 lp, float s, float yaw = 0f)
        {
            var c = Toon.Node(parent, "crate", lp).transform;
            c.localRotation = Quaternion.Euler(0, yaw, 0);
            Toon.AddMat(c, Toon.Box(Vector3.one * s), _wood, new Vector3(0, s * 0.5f, 0));
            // 모서리 틀 + X자 판자
            float h = s * 0.5f, t = s * 0.09f;
            foreach (var f in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                var face = Toon.Node(c, "face", new Vector3(0, h, 0) + f * (h + 0.005f)).transform;
                face.localRotation = Quaternion.LookRotation(f);
                foreach (float y in new[] { -h + t * 0.5f, h - t * 0.5f })
                    Toon.AddMat(face, Toon.Box(new Vector3(s, t, 0.02f)), _woodD, new Vector3(0, y, 0), false);
                var x = Toon.AddMat(face, Toon.Box(new Vector3(s * 1.3f, t * 0.8f, 0.02f)), _woodD, Vector3.zero, false);
                x.transform.localRotation = Quaternion.Euler(0, 0, 45f);
                x.transform.localScale = new Vector3(0.95f, 1f, 1f);
            }
        }

        void Candle(Transform parent, Vector3 lp)
        {
            var c = Toon.Node(parent, "candle", lp).transform;
            Toon.Add(c, Toon.Cyl(0.05f, 0.055f, 0.22f, 10), G.C("fff1d6"), new Vector3(0, 0.11f, 0));
            var f = Toon.Add(c, Toon.Sphere(0.04f, 8), G.C("ffcf4a"), new Vector3(0, 0.27f, 0), false, 4f);
            f.transform.localScale = new Vector3(1f, 1.6f, 1f);
            f.shadowCastingMode = ShadowCastingMode.Off;
        }

        void Crystals(Vector3 p, Color col, Rng rng)
        {
            var n = Toon.Node(transform, "crystals", p).transform;
            var m = Toon.EnvMat(col, true, 0.55f, 0.025f);
            m.SetFloat("_Spec", 1f);
            Toon.AddMat(n, Toon.Cyl(0.42f, 0.5f, 0.16f, 7), _stoneD, new Vector3(0, 0.08f, 0));
            int k = rng.RangeI(3, 4);
            for (int i = 0; i < k; i++)
            {
                float a = i * Mathf.PI * 2f / k + rng.Range(-0.3f, 0.3f);
                float h = i == 0 ? 1.1f : rng.Range(0.45f, 0.8f);
                var cr = Toon.AddMat(n, Shard(), m, i == 0 ? new Vector3(0, 0.1f, 0) : new Vector3(Mathf.Cos(a) * 0.24f, 0.1f, Mathf.Sin(a) * 0.24f));
                cr.transform.localScale = new Vector3(0.22f, h, 0.22f) * (i == 0 ? 1.2f : 1f);
                cr.transform.localRotation = i == 0 ? Quaternion.identity : Quaternion.Euler(Mathf.Sin(a) * 25f, 0, -Mathf.Cos(a) * 25f);
            }
            var l = Toon.Node(n, "glow", new Vector3(0, 0.9f, 0)).AddComponent<Light>();
            l.type = LightType.Point; l.color = col; l.range = 5f; l.intensity = 1.4f; l.shadows = LightShadows.None;
            Solid(p + Vector3.up * 0.5f, new Vector3(0.9f, 1f, 0.9f), 0, "crystalCol");
        }

        /// 위아래로 뾰족한 육각 기둥(수정): 높이 1, 굵기 1 기준, 바닥이 y=0
        static Mesh _shard;
        static Mesh Shard()
        {
            if (_shard) return _shard;
            var v = new List<Vector3>(); var t = new List<int>();
            int s = 6;
            var ring0 = new Vector3[s]; var ring1 = new Vector3[s];
            for (int i = 0; i < s; i++)
            {
                float a = i * Mathf.PI * 2f / s;
                ring0[i] = new Vector3(Mathf.Cos(a) * 0.5f, 0.08f, Mathf.Sin(a) * 0.5f);
                ring1[i] = new Vector3(Mathf.Cos(a) * 0.5f, 0.72f, Mathf.Sin(a) * 0.5f);
            }
            var top = new Vector3(0, 1f, 0); var bot = Vector3.zero;
            void Tri(Vector3 a, Vector3 b, Vector3 c) { t.Add(v.Count); v.Add(a); t.Add(v.Count); v.Add(b); t.Add(v.Count); v.Add(c); }
            for (int i = 0; i < s; i++)
            {
                int j = (i + 1) % s;
                Tri(ring1[i], top, ring1[j]);
                Tri(ring0[i], ring1[i], ring1[j]); Tri(ring0[i], ring1[j], ring0[j]);
                Tri(ring0[j], bot, ring0[i]);
            }
            _shard = new Mesh { name = "crystal" };
            _shard.SetVertices(v); _shard.SetTriangles(t, 0);
            _shard.RecalculateNormals(); _shard.RecalculateBounds();
            var cols = new Color[v.Count]; for (int i = 0; i < cols.Length; i++) cols[i] = Color.white; _shard.colors = cols;
            return _shard;
        }

        void Rubble(Vector3 p, Rng rng)
        {
            var n = Toon.Node(transform, "rubble", p).transform;
            int k = rng.RangeI(4, 7);
            for (int i = 0; i < k; i++)
            {
                var q = new Vector3(rng.Range(-0.45f, 0.45f), 0, rng.Range(-0.35f, 0.35f));
                float s = rng.Range(0.12f, i == 0 ? 0.3f : 0.2f);
                var r = Toon.AddMat(n, Toon.Sphere(1f, 6), rng.Randf() < 0.5f ? _stone : _stoneD, q + Vector3.up * s * 0.4f);
                r.transform.localScale = new Vector3(s * rng.Range(1f, 1.5f), s * rng.Range(0.6f, 0.9f), s * rng.Range(1f, 1.4f));
                r.transform.localRotation = Quaternion.Euler(rng.Range(-15f, 15f), rng.Range(0f, 360f), rng.Range(-15f, 15f));
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (rng.Randf() < 0.5f)   // 깨진 통 판자 하나
            {
                var st = Toon.AddMat(n, Toon.Box(new Vector3(0.12f, 0.03f, 0.7f)), _wood, new Vector3(0.3f, 0.03f, 0.2f));
                st.transform.localRotation = Quaternion.Euler(0, rng.Range(0f, 360f), 6f);
            }
        }

        void BrokenPlanks(Vector3 p, Rng rng)
        {
            var n = Toon.Node(transform, "planks", p).transform;
            n.rotation = Quaternion.Euler(0, rng.Range(0f, 360f), 0);
            int k = rng.RangeI(2, 4);
            for (int i = 0; i < k; i++)
            {
                float len = rng.Range(0.6f, 1.2f);
                var pl = Toon.Node(n, "plank", new Vector3(rng.Range(-0.4f, 0.4f), 0.03f + i * 0.012f, rng.Range(-0.4f, 0.4f))).transform;
                pl.localRotation = Quaternion.Euler(0, rng.Range(-60f, 60f) + (i % 2) * 90f, i == k - 1 ? rng.Range(4f, 9f) : 0f);
                var m = rng.Randf() < 0.5f ? _wood : _woodL;
                Toon.AddMat(pl, Toon.Box(new Vector3(len, 0.05f, 0.2f)), m, Vector3.zero, false).shadowCastingMode = ShadowCastingMode.Off;
                // 부러진 끝: 비스듬히 잘린 조각 + 나뭇결 줄
                var tip = Toon.AddMat(pl, Toon.Box(new Vector3(0.22f, 0.05f, 0.1f)), m, new Vector3(len * 0.5f + 0.06f, 0, 0.05f), false);
                tip.transform.localRotation = Quaternion.Euler(0, 28f, 0);
                tip.shadowCastingMode = ShadowCastingMode.Off;
                Toon.AddMat(pl, Toon.Box(new Vector3(len * 0.8f, 0.052f, 0.018f)), _woodD, new Vector3(-0.05f, 0.001f, 0.03f), false).shadowCastingMode = ShadowCastingMode.Off;
                // 못
                Toon.AddMat(pl, Toon.Box(new Vector3(0.035f, 0.054f, 0.035f)), _band, new Vector3(-len * 0.4f, 0.002f, 0f), false).shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        void TornRug(Vector3 p, float yaw, Color col, Rng rng)
        {
            var n = Toon.Node(transform, "tornRug", p + Vector3.up * 0.008f).transform;
            n.rotation = Quaternion.Euler(0, yaw, 0);
            float w = rng.Range(2.4f, 3.4f), h = rng.Range(1.6f, 2.2f);
            int seed = rng.Randi();
            var trim = Toon.EnvMat(G.C("ffcf5a"), false);
            var body = Toon.EnvMat(col, false);
            var stripe = Toon.EnvMat(Color.Lerp(col, Color.white, 0.45f), false);
            Toon.AddMat(n, RagMesh(w, h, seed, 0.06f), trim, Vector3.zero, false).shadowCastingMode = ShadowCastingMode.Off;
            Toon.AddMat(n, RagMesh(w - 0.22f, h - 0.22f, seed, 0f), body, Vector3.up * 0.004f, false).shadowCastingMode = ShadowCastingMode.Off;
            // 가운데 무늬 띠 두 줄(카펫보다 조금 짧게)
            foreach (float z in new[] { -h * 0.22f, h * 0.22f })
                Toon.AddMat(n, Toon.Box(new Vector3(w * 0.55f, 0.002f, 0.12f)), stripe, new Vector3(-w * 0.08f, 0.008f, z), false).shadowCastingMode = ShadowCastingMode.Off;
            Toon.AddMat(n, Toon.Box(new Vector3(0.34f, 0.002f, 0.34f)), trim, new Vector3(-w * 0.08f, 0.009f, 0), false).transform.localRotation = Quaternion.Euler(0, 45f, 0);
        }

        /// 가장자리가 들쭉날쭉하고 한쪽 귀퉁이가 크게 찢겨 나간 납작한 천(위를 보는 면 하나 + 아래 면)
        static Mesh RagMesh(float w, float h, int seed, float grow)
        {
            var r = new System.Random(seed);
            var v = new List<Vector3> { Vector3.zero };
            int per = 14;
            int tornSide = r.Next(4);
            for (int s = 0; s < 4; s++)
                for (int i = 0; i < per; i++)
                {
                    float k = (float)i / per;
                    Vector3 q = s switch
                    {
                        0 => new Vector3(-w * 0.5f + w * k, 0, h * 0.5f),
                        1 => new Vector3(w * 0.5f, 0, h * 0.5f - h * k),
                        2 => new Vector3(w * 0.5f - w * k, 0, -h * 0.5f),
                        _ => new Vector3(-w * 0.5f, 0, -h * 0.5f + h * k),
                    };
                    float jag = (float)r.NextDouble() * 0.09f + (i % 2) * 0.05f;
                    // 찢긴 쪽: 가운데가 크게 파임
                    if (s == tornSide) jag += Mathf.Sin(k * Mathf.PI) * (0.25f + (float)r.NextDouble() * 0.2f) * (s % 2 == 0 ? h : w) * 0.5f;
                    var inward = -q; inward.y = 0; inward = inward.normalized;
                    v.Add(q + inward * (jag - grow));
                }
            var t = new List<int>();
            int m = v.Count - 1;
            for (int i = 0; i < m; i++)
            {
                int a = 1 + i, b = 1 + (i + 1) % m;
                t.Add(0); t.Add(a); t.Add(b);
                t.Add(0); t.Add(b); t.Add(a);
            }
            var mesh = new Mesh { name = "rag" };
            mesh.SetVertices(v); mesh.SetTriangles(t, 0);
            var nrm = new Vector3[v.Count]; for (int i = 0; i < nrm.Length; i++) nrm[i] = Vector3.up;
            mesh.normals = nrm;
            var cols = new Color[v.Count]; for (int i = 0; i < cols.Length; i++) cols[i] = Color.white; mesh.colors = cols;
            mesh.RecalculateBounds();
            return mesh;
        }

        void Banner(Vector3 wallPos, Vector3 inward, Color col, Rng rng)
        {
            var n = Toon.Node(transform, "banner", wallPos + Vector3.up * 2.95f).transform;
            n.rotation = Quaternion.LookRotation(inward);
            var cloth = Toon.EnvMat(col, false, 0.05f);   // 납작한 천: 뒤집힌 껍질 테두리를 쓰면 앞면을 덮어 버림
            var gold = Toon.EnvMat(G.C("ffcf5a"), true, 0.1f, 0.02f);
            Toon.AddMat(n, Toon.Cyl(0.04f, 0.04f, 1.2f, 8), gold, new Vector3(0, 0.05f, 0.06f), false).transform.localRotation = Quaternion.Euler(0, 0, 90f);
            foreach (float sx in new[] { -0.62f, 0.62f }) Toon.AddMat(n, Toon.Sphere(0.06f, 8), gold, new Vector3(sx, 0.05f, 0.06f), false);
            Toon.AddMat(n, BannerMesh(1f, 1.5f, rng.Randf() < 0.35f), cloth, new Vector3(0, 0, 0.05f), false);
            // 문장: 금 테 원 + 가운데 마름모
            Toon.AddMat(n, Toon.Cyl(0.24f, 0.24f, 0.02f, 20), gold, new Vector3(0, -0.6f, 0.075f), false).transform.localRotation = Quaternion.Euler(90f, 0, 0);
            var dia = Toon.AddMat(n, Toon.Box(new Vector3(0.2f, 0.2f, 0.025f)), Toon.EnvMat(Color.Lerp(col, Color.white, 0.55f), false), new Vector3(0, -0.6f, 0.09f), false);
            dia.transform.localRotation = Quaternion.Euler(0, 0, 45f);
        }

        /// 위가 y=0, 아래로 내려오는 천. 끝은 제비꼬리(V자). torn = 한쪽 꼬리가 짧게 찢김
        static Mesh BannerMesh(float w, float h, bool torn)
        {
            float hw = w * 0.5f, tail = 0.32f;
            var v = new List<Vector3>
            {
                new Vector3(-hw, 0, 0), new Vector3(hw, 0, 0),
                new Vector3(hw, -h * (torn ? 0.78f : 1f), 0), new Vector3(0.18f, -h + tail * 0.7f, 0),
                new Vector3(0, -h + tail, 0),
                new Vector3(-0.18f, -h + tail * 0.7f, 0), new Vector3(-hw, -h, 0),
            };
            var t = new List<int>();
            for (int i = 1; i < v.Count - 1; i++) { t.Add(0); t.Add(i + 1); t.Add(i); t.Add(0); t.Add(i); t.Add(i + 1); }
            var mesh = new Mesh { name = "banner" };
            mesh.SetVertices(v); mesh.SetTriangles(t, 0);
            var nrm = new Vector3[v.Count]; for (int i = 0; i < nrm.Length; i++) nrm[i] = Vector3.forward;
            mesh.normals = nrm;
            var cols = new Color[v.Count]; for (int i = 0; i < cols.Length; i++) cols[i] = Color.white; mesh.colors = cols;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
