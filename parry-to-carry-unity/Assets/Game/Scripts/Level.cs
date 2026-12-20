using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Ptc
{
    /// 던전 한 층의 겉모습과 충돌: 바닥 타일 · 벽 · 준비방(창살문) · 출구 철창문 · 횃불 · 길찾기 그물(NavMesh).
    /// 칸 배치는 Dungeon(Godot 판 dungeon.gd를 옮긴 것)이 정하고, 여기서는 Unity 방식으로 만듦:
    /// 같은 재질은 한 메시로 합치고(그리는 횟수↓), 적 길찾기는 실행 중에 굽는 NavMesh.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class Level : MonoBehaviour
    {
        public const float WALL_H = 3.6f, ROOM_H = 8f;
        const float TORCH_I = 1.5f;
        public const int PREP_AREA = 3;   // 준비방: 적은 못 들어가는 길찾기 구역
        public const int ENEMY_AREAS = NavMesh.AllAreas & ~(1 << PREP_AREA);
        public const int BARS_LAYER = 1;  // TransparentFX: 사람은 막고 카메라 팔은 통과

        [System.NonSerialized] public Dungeon D;
        public Vector3 startPos, gatePos, doorPos;
        public readonly List<Light> torches = new List<Light>();
        Transform prepBars, gateBars;
        BoxCollider prepCol, gateCol;
        Light portalLight;
        NavMeshDataInstance nav;
        float t;

        static readonly Color FLOOR_A = G.C("7563b4"), FLOOR_B = G.C("6a58a6"), UNDER = G.C("2b2240");
        static readonly Color WALL = G.C("a067c0"), WALL_UP = G.C("5a4688"), CAP = G.C("f0b54a"), IRON = G.C("7f8cb0"), FRAME = G.C("2f8f9a");

        // ───────── 메시 합치기

        class Batch
        {
            public readonly List<CombineInstance> list = new List<CombineInstance>();
            public void Add(Mesh m, Vector3 pos, Vector3 scale) =>
                list.Add(new CombineInstance { mesh = m, transform = Matrix4x4.TRS(pos, Quaternion.identity, scale) });
        }

        MeshRenderer Bake(Batch b, Material m, string name, bool shadows = true)
        {
            var g = new GameObject(name);
            g.transform.SetParent(transform, false);
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32, name = name };
            mesh.CombineMeshes(b.list.ToArray(), true, true);
            mesh.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return r;
        }

        BoxCollider Solid(Vector3 center, Vector3 size, int layer = 0, string name = "solid")
        {
            var g = new GameObject(name) { layer = layer };
            g.transform.SetParent(transform, false);
            g.transform.position = center;
            var c = g.AddComponent<BoxCollider>();
            c.size = size;
            return c;
        }

        // ───────── 짓기

        public static Level Build(Dungeon d, Rng rng)
        {
            var lv = new GameObject("Level").AddComponent<Level>();
            lv.D = d;
            lv.BuildFloor();
            lv.BuildWalls();
            lv.BuildPrep();
            lv.BuildGate();
            lv.BuildTorches(rng);
            lv.BuildChestRoom();
            lv.BuildProps(rng);
            lv.BakeNav();
            lv.startPos = d.Center(d.startCell);
            return lv;
        }

        Bounds GridBounds()
        {
            float w = D.gw * Dungeon.C, h = D.gh * Dungeon.C;
            var c = new Vector3(D.origin.x + w * 0.5f, 0f, -(D.origin.y + h * 0.5f));
            return new Bounds(c, new Vector3(w, 0f, h));
        }

        void BuildFloor()
        {
            var unit = Toon.Box(Vector3.one);
            var a = new Batch(); var b = new Batch();
            var tile = new Vector3(1.92f, 0.1f, 1.92f);
            for (int y = 0; y < D.gh; y++)
                for (int x = 0; x < D.gw; x++)
                {
                    if (!D.IsFloorCell(x, y)) continue;
                    var c = D.Center(new Vector2Int(x, y)) + Vector3.down * 0.05f;
                    (((x + y) & 1) == 0 ? a : b).Add(unit, c, tile);
                }
            Bake(a, Toon.EnvMat(FLOOR_A, false), "floorA").shadowCastingMode = ShadowCastingMode.Off;
            Bake(b, Toon.EnvMat(FLOOR_B, false), "floorB").shadowCastingMode = ShadowCastingMode.Off;
            // 틈새(어두운 판) + 바닥 충돌
            var gb = GridBounds();
            var under = new Batch();
            under.Add(unit, gb.center + Vector3.down * 0.12f, new Vector3(gb.size.x + 4f, 0.2f, gb.size.z + 4f));
            Bake(under, Toon.EnvMat(UNDER, false), "under", false);
            Solid(gb.center + Vector3.down * 0.12f, new Vector3(gb.size.x + 4f, 0.2f, gb.size.z + 4f), 0, "ground");
        }

        bool IsWallCell(int x, int y)
        {
            if (D.IsFloorCell(x, y)) return false;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (D.IsFloorCell(x + dx, y + dy)) return true;
            return false;
        }

        /// 벽: 바닥에 닿은 빈 칸을 가로줄 단위로 묶어 상자 하나로(아래 3.6m는 그림자 있음, 그 위는 어두운 윗벽)
        void BuildWalls()
        {
            var unit = Toon.Box(Vector3.one);
            var low = new Batch(); var up = new Batch(); var cap = new Batch();
            for (int y = -1; y <= D.gh; y++)
            {
                int x = -1;
                while (x <= D.gw)
                {
                    if (!IsWallCell(x, y)) { x++; continue; }
                    int x0 = x;
                    while (x <= D.gw && IsWallCell(x, y)) x++;
                    int n = x - x0;
                    var a = D.Center(new Vector2Int(x0, y));
                    var b = D.Center(new Vector2Int(x - 1, y));
                    var c = (a + b) * 0.5f;
                    float len = n * Dungeon.C;
                    low.Add(unit, c + Vector3.up * WALL_H * 0.5f, new Vector3(len, WALL_H, Dungeon.C));
                    up.Add(unit, c + Vector3.up * (WALL_H + (ROOM_H - WALL_H) * 0.5f), new Vector3(len, ROOM_H - WALL_H, Dungeon.C));
                    cap.Add(unit, c + Vector3.up * WALL_H, new Vector3(len + 0.1f, 0.22f, Dungeon.C + 0.2f));
                    Solid(c + Vector3.up * ROOM_H * 0.5f, new Vector3(len, ROOM_H, Dungeon.C), 0, "wall");
                }
            }
            var wl = Toon.EnvMat(WALL, true, 0f, 0.04f); wl.SetFloat("_Scratch", 1f);
            var wu = Toon.EnvMat(WALL_UP, false); wu.SetFloat("_Scratch", 1f);
            Bake(low, wl, "walls");
            Bake(up, wu, "wallsUp", false);
            Bake(cap, Toon.EnvMat(CAP, false), "wallCaps", false);
        }

        /// 준비방: 북쪽 문(창살이 위에 숨어 있다가 나가면 쾅 내려옴) + 붉은 깔개
        void BuildPrep()
        {
            if (D.doorCell.x < 0) return;
            var dc = D.Center(D.doorCell);
            doorPos = dc;
            var frame = Toon.EnvMat(FRAME, true, 0f, 0.04f);
            var lintel = Toon.AddMat(transform, Toon.Box(new Vector3(Dungeon.C, ROOM_H - 3f, Dungeon.C)), Toon.EnvMat(WALL_UP, false), dc + Vector3.up * (3f + (ROOM_H - 3f) * 0.5f), false);
            Toon.AddMat(transform, Toon.Box(new Vector3(Dungeon.C + 0.1f, 0.3f, Dungeon.C + 0.2f)), frame, dc + Vector3.up * 3f);
            foreach (float sx in new[] { -1f, 1f })
                Toon.AddMat(transform, Toon.Box(new Vector3(0.3f, 3f, 0.5f)), frame, dc + new Vector3(sx * 0.85f, 1.5f, 0f));
            prepBars = new GameObject("prepBars").transform;
            prepBars.SetParent(transform, false);
            prepBars.position = dc + Vector3.up * 3f;
            var iron = Toon.EnvMat(IRON, true, 0f, 0.025f);
            for (int i = 0; i < 5; i++) Toon.AddMat(prepBars, Toon.Cyl(0.07f, 0.07f, 2.9f, 8), iron, new Vector3(-0.64f + i * 0.32f, 1.45f, 0f));
            Toon.AddMat(prepBars, Toon.Box(new Vector3(1.7f, 0.14f, 0.14f)), iron, new Vector3(0, 2.3f, 0));
            Toon.AddMat(prepBars, Toon.Box(new Vector3(1.7f, 0.14f, 0.14f)), iron, new Vector3(0, 0.6f, 0));
            prepCol = Solid(dc + Vector3.up * 1.5f, new Vector3(Dungeon.C, 3f, 0.4f), BARS_LAYER, "prepBarsCol");
            prepCol.enabled = false;
            var rugPos = D.Center(D.startCell) + Vector3.up * 0.005f;
            Toon.AddMat(transform, Toon.Box(new Vector3(3.5f, 0.01f, 5.3f)), Toon.EnvMat(G.C("c99a3a"), false), rugPos, false);
            Toon.AddMat(transform, Toon.Box(new Vector3(3.2f, 0.01f, 5f)), Toon.EnvMat(G.C("7a2f3f"), false), rugPos + Vector3.up * 0.006f, false);
        }

        public void ClosePrep()
        {
            if (prepBars == null) return;
            prepCol.enabled = true;
            var tr = prepBars;
            var y0 = tr.position.y; var y1 = D.Center(D.doorCell).y;
            Tw.Run(tr, 0.22f, k => { var p = tr.position; p.y = Mathf.Lerp(y0, y1, k * k); tr.position = p; }, () =>
            {
                Sfx.Play("smash", 0.8f);
                GameMain.I.AddShake(0.25f);
                Fx.Burst(tr.position + Vector3.up * 0.1f, G.C("8a7fa0"), 18, 3.5f, 0.08f, 0.5f);
            });
        }

        /// 출구: 북쪽 벽면의 철창문. 방을 정리하면 창살이 바닥으로 내려가고 푸른 빛이 켜짐.
        void BuildGate()
        {
            var gc = D.Center(D.gateCell);
            var face = gc + Vector3.forward * Dungeon.C * 0.5f;
            gatePos = face + Vector3.back * 0.9f;
            var g = new GameObject("gate").transform;
            g.SetParent(transform, false);
            g.position = face + Vector3.back * 0.55f;
            var frame = Toon.EnvMat(FRAME, true, 0f, 0.04f);
            foreach (float sx in new[] { -1f, 1f })
                Toon.AddMat(g, Toon.Box(new Vector3(0.4f, 3f, 1.2f)), frame, new Vector3(1.6f * sx, 1.5f, 0));
            Toon.AddMat(g, Toon.Box(new Vector3(3.6f, 0.4f, 1.2f)), frame, new Vector3(0, 3.1f, 0));
            gateBars = new GameObject("bars").transform;
            gateBars.SetParent(g, false);
            var iron = Toon.EnvMat(IRON, true, 0f, 0.025f);
            for (int i = 0; i < 7; i++) Toon.AddMat(gateBars, Toon.Cyl(0.06f, 0.06f, 2.8f, 8), iron, new Vector3(-1.2f + i * 0.4f, 1.4f, 0.05f));
            Toon.AddMat(gateBars, Toon.Box(new Vector3(2.9f, 0.12f, 0.12f)), iron, new Vector3(0, 2.2f, 0.05f));
            var portal = Toon.AddMat(g, Toon.Box(new Vector3(2.8f, 2.8f, 0.02f)), Toon.Unshaded(G.C("3fd2ff")), new Vector3(0, 1.4f, 0.45f), false);
            portal.sharedMaterial.SetColor("_BaseColor", G.C("1a3a50"));
            portalMat = portal.sharedMaterial;
            portalLight = Toon.Node(g, "portalLight", new Vector3(0, 1.5f, -1f)).AddComponent<Light>();
            portalLight.type = LightType.Point; portalLight.color = G.C("3fd2ff"); portalLight.range = 7f; portalLight.intensity = 0f;
            var lab = Label3.Make("다음 층", G.C("bff0ff"), 72);
            lab.transform.SetParent(g, false);
            lab.transform.localPosition = new Vector3(0, 3.6f, -0.3f);
            lab.NoDepthTest = false;
            gateCol = Solid(face + new Vector3(0, 1.5f, -0.3f), new Vector3(3f, 3f, 0.3f), 0, "gateCol");
        }
        // ───────── 상자방: 적이 생기지 않는 작은 방(긴 길 하나로만 이어짐). 가운데 상자, 양옆 횃불, 깔개.

        public bool HasChest => chest != null;
        public Vector3 chestPos;
        public bool chestOpened;
        Transform chest, chestLid;
        Light chestLight;

        void BuildChestRoom()
        {
            if (D.chestRect.width <= 0 || D.chestRect.height <= 0) return;
            var cc = new Vector2Int(D.chestRect.x + D.chestRect.width / 2, D.chestRect.y + D.chestRect.height / 2);
            var mid = D.Center(cc);
            // 앞면(자물쇠)이 들어오는 길 쪽을 보게: 상자방에 붙은 복도 칸 방향
            var front = Vector3.forward;
            float bd = float.PositiveInfinity;
            foreach (var c in D.chestCorr)
            {
                var p = D.Center(c);
                float dd = (p - mid).sqrMagnitude;
                if (dd < bd) { bd = dd; front = G.Flat(p - mid).normalized; }
            }
            if (front.sqrMagnitude < 0.01f) front = Vector3.forward;
            // 깔개(금테 + 보라)
            var trim = Toon.AddMat(transform, Toon.Box(new Vector3(4.6f, 0.02f, 4.6f)), Toon.EnvMat(G.C("c99a3a"), false), mid + Vector3.up * 0.01f, false);
            trim.transform.rotation = Quaternion.LookRotation(front);
            var rug = Toon.AddMat(transform, Toon.Box(new Vector3(4.2f, 0.02f, 4.2f)), Toon.EnvMat(G.C("3d2a6a"), false), mid + Vector3.up * 0.02f, false);
            rug.transform.rotation = Quaternion.LookRotation(front);
            // 양옆 벽 횃불
            var across = new Vector3(front.z, 0, -front.x);
            foreach (float s in new[] { -1f, 1f })
            {
                var outw = across * s;
                var wc = D.CellOf(mid + outw * (Dungeon.C * (Dungeon.CHEST_W / 2)));
                var tp = D.Center(wc) + outw * (Dungeon.C * 0.5f - 0.15f) + Vector3.up * 2.3f;
                Torch(tp, -outw);
            }
            var glow = Toon.Node(transform, "chestGlow", mid + Vector3.up * 2.6f).AddComponent<Light>();
            glow.type = LightType.Point; glow.color = G.C("ffd27a"); glow.intensity = 1.1f; glow.range = 7f; glow.shadows = LightShadows.None;
            MakeChest(mid, front);
        }

        /// 상자 모델(Godot 판 좌표 그대로: G.P로 -z 앞 → Unity +z 앞). front = 자물쇠가 보는 쪽.
        void MakeChest(Vector3 pos, Vector3 front)
        {
            chestPos = pos;
            chest = Toon.Node(transform, "chest", pos).transform;
            chest.rotation = Quaternion.LookRotation(front);
            Toon.Add(chest, Toon.Box(new Vector3(1.1f, 0.6f, 0.7f)), G.C("a8693f"), G.P(0, 0.3f, 0));
            Toon.Add(chest, Toon.Box(new Vector3(1.14f, 0.1f, 0.74f)), G.C("ffcf3a"), G.P(0, 0.5f, 0), false);
            chestLid = Toon.Node(chest, "lid", G.P(0, 0.6f, 0.35f)).transform;
            var lid = Toon.Add(chestLid, Toon.Cyl(0.36f, 0.36f, 1.1f, 16), G.C("b8794a"), G.P(0, 0, -0.35f));
            lid.transform.localRotation = Quaternion.Euler(0, 0, 90f);
            lid.transform.localScale = new Vector3(1f, 1f, 0.9f);
            Toon.Add(chest, Toon.Box(new Vector3(0.18f, 0.22f, 0.06f)), G.C("ffcf3a"), G.P(0, 0.55f, -0.37f), false, 0.6f);
            chestLight = Toon.Node(chest, "light", new Vector3(0, 1.2f, 0)).AddComponent<Light>();
            chestLight.type = LightType.Point; chestLight.color = G.C("ffd27a"); chestLight.intensity = 1.2f; chestLight.range = 4f; chestLight.shadows = LightShadows.None;
            var col = chest.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.35f, 0); col.size = new Vector3(1.1f, 0.7f, 0.7f);
        }

        /// 보스 층: 보스를 쓰러뜨린 뒤 출구 앞(문 길을 막지 않게 옆으로)에 상자가 튀어나옴
        public void SpawnChest()
        {
            if (chest != null) return;
            var gp = gatePos;
            var pos = gp + Vector3.back * 1.4f;
            foreach (var off in new[] { new Vector3(2.1f, 0, -1.6f), new Vector3(-2.1f, 0, -1.6f), new Vector3(2.2f, 0, -2.6f), new Vector3(-2.2f, 0, -2.6f), new Vector3(2.4f, 0, -3.6f), new Vector3(-2.4f, 0, -3.6f), new Vector3(0, 0, -3.2f) })
            {
                var p = gp + off;
                if (OnNav(p) && OnNav(p + Vector3.right * 0.7f) && OnNav(p - Vector3.right * 0.7f)) { pos = p; break; }
            }
            pos.y = 0f;
            MakeChest(pos, Vector3.back);
            var tr = chest;
            Tw.Run(this, 0.35f, k => tr.localScale = Vector3.one * Mathf.Lerp(0.1f, 1f, G.EaseOutBack(k)));
            Fx.Burst(pos + Vector3.up * 0.5f, Fx.C_YELLOW, 30, 5f, 0.08f);
            Sfx.Play("pop", 0.8f);
        }

        static bool OnNav(Vector3 p) => UnityEngine.AI.NavMesh.SamplePosition(p, out var h, 0.3f, UnityEngine.AI.NavMesh.AllAreas) && G.Flat(h.position - p).magnitude < 0.3f;

        /// 상자 열기: 뚜껑이 뒤로 젖혀지고 빛이 새어 나옴(보상은 GameMain에서)
        public void OpenChest()
        {
            if (chest == null || chestOpened) return;
            chestOpened = true;
            var lid = chestLid;
            Tw.Run(this, 0.3f, k => lid.localRotation = Quaternion.Euler(Mathf.LerpUnclamped(0f, -109f, G.EaseOutBack(k)), 0, 0));
            var l = chestLight;
            Tw.Run(this, 0.6f, k => l.intensity = Mathf.Lerp(1.2f, 0.4f, k));
        }

        Material portalMat;

        public void OpenGate()
        {
            if (gateCol) gateCol.enabled = false;
            var tr = gateBars;
            Tw.Run(tr, 1f, k => tr.localPosition = Vector3.down * WALL_H * k * k);
            Tw.Run(this, 0.8f, k =>
            {
                portalLight.intensity = 2.5f * k;
                portalMat.SetColor("_BaseColor", Color.Lerp(G.C("1a3a50"), G.C("3fd2ff"), k));
            });
            Sfx.Play("door", 0.8f);
        }

        /// 횃불: 벽을 따라 7m 이상 띄워서(방이 많을수록 많이), 준비방에는 둘
        void BuildTorches(Rng rng)
        {
            var cand = new List<(Vector3 pos, Vector3 inward, bool prep)>();
            var dirs = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            for (int y = 0; y < D.gh; y++)
                for (int x = 0; x < D.gw; x++)
                {
                    var c = new Vector2Int(x, y);
                    if (!D.IsFloorCell(c) || c == D.doorCell || c == D.gateCell) continue;
                    foreach (var d in dirs)
                    {
                        if (D.IsFloorCell(c + d)) continue;
                        // 칸 y가 커지면 남쪽(Unity -z)
                        var outw = new Vector3(d.x, 0, -d.y);
                        var p = D.Center(c) + outw * (Dungeon.C * 0.5f - 0.08f) + Vector3.up * 2.2f;
                        cand.Add((p, -outw, D.IsPrepCell(c)));
                    }
                }
            rng.Shuffle(cand);
            var placed = new List<Vector3>();
            int prepN = 0, want = 6 + 3 * D.rooms.Count;
            foreach (var cd in cand)
            {
                if (cd.prep) { if (prepN >= 2) continue; }
                else if (placed.Count - prepN >= want) continue;
                bool ok = true;
                foreach (var q in placed) if ((q - cd.pos).sqrMagnitude < (cd.prep ? 9f : 49f)) { ok = false; break; }
                if (!ok) continue;
                if ((cd.pos - gatePos).sqrMagnitude < 4f) continue;
                placed.Add(cd.pos);
                if (cd.prep) prepN++;
                Torch(cd.pos, cd.inward);
            }
        }

        static Material _ember;

        void Torch(Vector3 p, Vector3 inward)
        {
            var tn = Toon.Node(transform, "torch", p).transform;
            tn.rotation = Quaternion.LookRotation(inward);
            Toon.Add(tn, Toon.Box(new Vector3(0.14f, 0.3f, 0.14f)), G.C("3a3240"), Vector3.zero);
            var stick = Toon.Add(tn, Toon.Cyl(0.05f, 0.04f, 0.45f, 8), G.C("8a5a3c"), new Vector3(0, 0.1f, 0.18f));
            stick.transform.localRotation = Quaternion.Euler(28f, 0, 0);
            var flamePos = new Vector3(0, 0.38f, 0.3f);
            var flame = Toon.Add(tn, Toon.Sphere(0.12f, 12), G.C("ffb347"), flamePos, false, 4f);
            flame.transform.localScale = new Vector3(1f, 1.5f, 1f);
            flame.shadowCastingMode = ShadowCastingMode.Off;
            // 불티: Unity 파티클 시스템
            var ps = Toon.Node(tn, "embers", flamePos).AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 0.8f; main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            main.startSize = 0.06f; main.startColor = G.C("ffcf6a"); main.gravityModifier = -0.15f;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 16;
            var em = ps.emission; em.rateOverTime = 12f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 20f; sh.radius = 0.04f;
            sh.rotation = new Vector3(-90f, 0, 0);
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(G.C("ff7a2a"), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            if (_ember == null) _ember = Toon.Unshaded(Color.white, Toon.Blend.Add);
            rend.sharedMaterial = _ember;
            var l = Toon.Node(tn, "light", flamePos + new Vector3(0, 0.2f, 1f)).AddComponent<Light>();
            // URP 점광원은 가까이에서 훨씬 밝아져 벽에 주황 얼룩이 생김 → Godot보다 벽에서 더 떼고 조금 어둡게
            l.type = LightType.Point; l.color = G.C("ff9a3c"); l.range = 9.5f; l.intensity = TORCH_I; l.shadows = LightShadows.None;
            torches.Add(l);
        }

        void Update()
        {
            t += Time.deltaTime;
            for (int i = 0; i < torches.Count; i++)
                torches[i].intensity = TORCH_I + Mathf.Sin(t * 9f + i * 1.7f) * 0.15f + Mathf.Sin(t * 23f + i) * 0.1f;
        }

        // ───────── 길찾기(NavMesh): 벽 충돌 상자로 실행 중에 구움. 준비방은 적이 못 들어가는 구역.

        void BakeNav()
        {
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(transform, 1 << 0, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            if (D.doorCell.x >= 0)
            {
                var r = D.prepRect;
                var a = D.Center(new Vector2Int(r.x, r.y)); var b = D.Center(new Vector2Int(r.xMax - 1, r.yMax - 1));
                var dc = D.Center(D.doorCell);
                var mn = Vector3.Min(Vector3.Min(a, b), dc) - new Vector3(1f, 1f, 1f);
                var mx = Vector3.Max(Vector3.Max(a, b), dc) + new Vector3(1f, 3f, 1f);
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.ModifierBox,
                    transform = Matrix4x4.Translate((mn + mx) * 0.5f),
                    size = mx - mn,
                    area = PREP_AREA,
                });
            }
            var st = NavMesh.GetSettingsByID(0);
            st.agentRadius = 0.45f; st.agentHeight = 1.4f; st.agentClimb = 0.3f;
            var gb = GridBounds();
            gb.Expand(new Vector3(4f, 10f, 4f));
            var data = NavMeshBuilder.BuildNavMeshData(st, sources, gb, Vector3.zero, Quaternion.identity);
            if (data == null) { Debug.LogError("PTC NavMesh 굽기 실패"); return; }
            nav = NavMesh.AddNavMeshData(data);
        }

        void OnDestroy()
        {
            if (nav.valid) nav.Remove();
        }
    }
}
