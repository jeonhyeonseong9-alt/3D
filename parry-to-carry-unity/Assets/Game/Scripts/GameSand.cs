using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 2스테이지 「태양신의 피라미드」의 층 구성: 층마다 나오는 적, 함정 배치, 정예 보상, 파란 신호(버티기).
    /// 2-1 미라 · 스카라베 · 코브라 / 2-2 + 아누비스 · 사제 · 함정 / 2-3 정예 세트 / 2-4 + 석상 수호자 / 2-5 여섯 모두 / 2-6 라메스
    public partial class GameMain
    {
        public readonly List<ShockRing> rings = new List<ShockRing>();
        public readonly List<Trap> traps = new List<Trap>();

        // 파란 신호(세트의 천공붕권 · 태양신의 결투): blueIn초 뒤에 닿고, 다 모은 차징을 쥐고 있으면 막음
        public bool blueOn; public float blueIn;
        float monoEnd;
        /// 가장 큰 순간에만: 잠깐 흑백
        public void Mono(float s) => monoEnd = Time.realtimeSinceStartup + s;

        /// 층마다 적 수와 비율(미라, 스카라베, 코브라, 아누비스, 사제, 석상)
        static int[] SAND_N => new[] { 13, 14, 15, 15, 17 };
        static float[] SandMix(int sub) => sub == 1 ? new[] { 4f, 3f, 3f, 0f, 0f, 0f } : sub == 2 ? new[] { 2.5f, 2f, 2f, 2.5f, 2f, 0f } : sub == 4 ? new[] { 2f, 1.5f, 1.5f, 2.5f, 2f, 1.6f } : new[] { 2f, 2f, 2f, 2.5f, 2f, 2f };

        void ClearSand()
        {
            foreach (var r in rings.ToArray()) if (r) Destroy(r.gameObject);
            foreach (var x in traps.ToArray()) if (x) Destroy(x.gameObject);
            rings.Clear(); traps.Clear(); blueOn = false; Shader.SetGlobalFloat("_PtcSkyOpen", 0f);
        }

        void SpawnSand(Rng rng)
        {
            int sub = SubOf(floor), n = SAND_N[Mathf.Clamp(sub - 1, 0, 4)], depth = DepthOf(floor); var mix = SandMix(sub); float sum = 0f; foreach (var x in mix) sum += x;
            var kinds = new List<int>(); for (int k = 0; k < 6; k++) for (int i = Mathf.RoundToInt(mix[k] / sum * n); i > 0; i--) kinds.Add(k); while (kinds.Count < n) kinds.Add(rng.RangeI(0, sub == 1 ? 2 : 3)); rng.Shuffle(kinds);
            var cells = new List<Vector2Int>(); var spawn = D.Center(D.spawnCell);
            foreach (var c in D.FloorCells())
            {
                if (D.IsChestCell(c) || D.IsPrepCell(c) || D.IsCorridor(c) || D.RoomAt(c) == D.startRoom || D.Openness(c) < 9) continue;
                var p = D.Center(c); if ((p - spawn).magnitude < 10f || (p - level.gatePos).magnitude < 4f) continue; cells.Add(c);
            }
            rng.Shuffle(cells); var used = new List<Vector3>();
            foreach (var c in cells)
            {
                if (enemies.Count >= n) break;
                var pos = D.Center(c) + new Vector3(rng.Range(-0.5f, 0.5f), 0, rng.Range(-0.5f, 0.5f)); if (used.Exists(u => (u - pos).sqrMagnitude < 2.6f * 2.6f)) continue;
                pos = OnNav(pos, pos); used.Add(pos); SpawnMob(kinds[enemies.Count % kinds.Count], pos, depth).FaceInstant(pos + new Vector3(rng.Range(-1f, 1f), 0, rng.Range(-1f, 1f)));
            }
            if (sub >= 2) SpawnTraps(rng, sub);
        }

        public static readonly string[] MOBS = { "Mummy", "Scarab", "Cobra", "Anubis", "CatPriest", "Guardian" };
        public Enemy SpawnMob(int kind, Vector3 pos, int depth)
        {
            var g = new GameObject(MOBS[kind]) { layer = CHAR_LAYER }; g.transform.position = pos;
            Enemy e = kind == 0 ? g.AddComponent<Mummy>() : kind == 1 ? g.AddComponent<Scarab>() : kind == 2 ? g.AddComponent<Cobra>() : kind == 3 ? g.AddComponent<Anubis>() : kind == 4 ? g.AddComponent<CatPriest>() : (Enemy)g.AddComponent<Guardian>();
            e.Build(depth); e.SetHome(pos); enemies.Add(e); return e;
        }

        // ───────── 함정

        /// 방마다 하나(큰 방은 둘까지), 바위는 곧은 복도에. 출구 · 상자 · 준비방 · 문 앞은 비움
        void SpawnTraps(Rng rng, int sub)
        {
            int kind = rng.RangeI(0, 2);
            foreach (var rm in D.rooms)
            {
                if (rm.id == D.startRoom && D.rooms.Count > 1) continue;
                int n = rm.rect.width * rm.rect.height >= 90 ? rm.shape == "gallery" ? 4 : 2 : 1; if (rng.Randf() < (sub == 2 ? 0.25f : 0.1f)) n--;
                for (int i = 0; i < n; i++) for (int tries = 0; tries < 3; tries++) { kind = (kind + 1) % 3; if (kind == 0 ? PutDart(rm, rng) : kind == 1 ? PutSun(rm, rng) : PutSpikes(rm, rng)) break; }
            }
            int bl = 0; foreach (var l in D.links) if (bl < 2 && PutBoulder(l.a, l.b, rng)) bl++;
        }

        T NewTrap<T>(string n) where T : Trap { var x = new GameObject(n).AddComponent<T>(); x.transform.SetParent(level.transform, false); traps.Add(x); return x; }
        bool FarFromAll(Vector3 p, float d) { if ((p - level.gatePos).magnitude < 5f) return false; foreach (var x in traps) if (G.Flat(x.transform.position - p).magnitude < d) return false; return true; }

        /// 방의 벽 가운데 곧게 6칸 이상 트인 자리
        bool FindWall(Dungeon.Room rm, Rng rng, int need, out Vector2Int cell, out Vector2Int into)
        {
            var cs = D.RoomCells(rm.id); rng.Shuffle(cs); var ds = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            foreach (var c in cs) foreach (var d in ds)
            {
                var side = new Vector2Int(d.y, d.x); if (D.IsFloorCell(c - d) || !D.IsFloorCell(c + side) || !D.IsFloorCell(c - side) || D.IsFloorCell(c - d + side) || D.IsFloorCell(c - d - side)) continue;
                int k = 0; while (k < need && D.IsFloorCell(c + d * (k + 1)) && D.RoomAt(c + d * (k + 1)) == rm.id) k++;
                if (k < need || !FarFromAll(D.Center(c), 5f)) continue; cell = c; into = d; return true;
            }
            cell = into = Vector2Int.zero; return false;
        }
        static Vector3 Dir(Vector2Int d) => new Vector3(d.x, 0, -d.y);   // 칸의 y는 남쪽이 +
        bool PutDart(Dungeon.Room rm, Rng rng) { if (!FindWall(rm, rng, 4, out var c, out var d)) return false; var v = Dir(d); NewTrap<DartTrap>("dartTrap").Build(D.Center(c) - v * (Dungeon.C * 0.5f), v, rm.id); return true; }
        bool PutSun(Dungeon.Room rm, Rng rng) { if (!FindWall(rm, rng, 3, out var c, out var d)) return false; var v = Dir(d); NewTrap<SunTrap>("sunTrap").Build(D.Center(c) - v * 0.35f, v, rm.id); return true; }
        bool PutSpikes(Dungeon.Room rm, Rng rng)
        {
            var cs = D.RoomCells(rm.id); rng.Shuffle(cs); foreach (var c in cs) { var p = D.Center(c); if (D.Openness(c) < 9 || !FarFromAll(p, 5f) || (p - D.Center(D.spawnCell)).magnitude < 7f) continue; NewTrap<SpikeTrap>("spikeTrap").Build(p, rm.id); return true; }
            return false;
        }
        /// 두 방을 잇는 곧은 복도(8m 이상)의 가운데 줄
        bool PutBoulder(int ra, int rb, Rng rng)
        {
            foreach (var d in new[] { Vector2Int.right, Vector2Int.up })
            {
                var side = new Vector2Int(d.y, d.x);
                foreach (var c in D.FloorCells())
                {
                    if (!Mid(c, side) || Mid(c - d, side)) continue;   // 줄의 시작
                    int k = 0; while (Mid(c + d * (k + 1), side)) k++;
                    if (k < 3) continue; Vector3 a = D.Center(c), b = D.Center(c + d * k); if (!FarFromAll((a + b) * 0.5f, 8f) || (a - D.Center(D.spawnCell)).magnitude < 8f || (b - D.Center(D.spawnCell)).magnitude < 8f) continue;
                    if (rng.Randf() < 0.5f) (a, b) = (b, a); NewTrap<BoulderTrap>("boulderTrap").Build(a, b); return true;
                }
            }
            return false;
        }
        bool Mid(Vector2Int c, Vector2Int side) => D.IsCorridor(c) && D.IsCorridor(c + side) && D.IsCorridor(c - side) && !D.IsFloorCell(c + side * 2) && !D.IsFloorCell(c - side * 2);

        // ───────── 신호가 겹치지 않게

        /// 지금부터 hit초 뒤에 닿을 공격이 다른 공격과 0.45초 안으로 겹치나
        public bool Clash(float hit)
        {
            foreach (var e in enemies) if (e && !e.dead && e.Telegraphing && Mathf.Abs(e.HitIn - hit) < 0.45f) return true;
            foreach (var a in arrows) if (a && !a.deflected && Mathf.Abs(Vector3.Distance(a.transform.position, player.Chest) / Mathf.Max(a.spd, 1f) - hit) < 0.45f) return true;
            foreach (var r in rings) if (r && Mathf.Abs(r.TimeToHit - hit) < 0.45f) return true;
            foreach (var x in traps) if (x && x.armed && Mathf.Abs(x.HitIn - hit) < 0.45f) return true;
            return false;
        }
        /// 함정 예고가 뜬 동안 새 공격 차례를 잠깐 미룸
        public void HoldTokens(float s) => tokenGap = Mathf.Max(tokenGap, Mathf.Min(s - 0.5f, 1.2f));

        // ───────── 정예 세트의 보상: 각인 카드 확정(3장 중 1장). 물약은 출구 앞 상자에서.

        void EliteReward()
        {
            engrFloor = floor;   // 상자를 먼저 열어도 각인이 두 번 나오지 않고 늘 물약
            Tw.Run(this, 0.01f, null, () =>
            {
                if (state == "dead") return;
                bossReward = false; if (Rune.On) { OpenRunePick(); return; } var li = Lineage.Of(lineage); if (li == null || engr.Count >= li.engr.Length) return;
                OpenEngrPick(true);
            }, 1.8f, true);
        }

        // ───────── 파란 신호

        /// 파란 공격이 닿는 순간: 다 모은 차징을 쥐고 있었으면 true. 끝나면 쥐고 있던 차징을 거둬, 손을 떼도 패링이 저절로 나가지 않게 함
        public bool BlueHit(Vector3 from, bool last, bool count = true)
        {
            var p = player; bool ok = p.ChargeHeld || p.ChargedActive;
            if (ok) p.BlockBlue(from, count);
            if (last) { blueOn = false; p.DropCharge(); }
            return ok;
        }
    }
}
