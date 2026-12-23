using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Ptc
{
    /// 던전 한 층의 뼈대: 짓는 순서 · 충돌 상자 · 준비방 창살 · 출구 문 · 상자 · 길찾기 그물(NavMesh). 겉모습(돔 궁전)은 Map*.cs가 지음.
    /// 칸 배치는 Dungeon(Godot 판 dungeon.gd를 옮긴 것)이 정하고, 여기서는 Unity 방식으로 만듦:
    /// 적 길찾기는 실행 중에 굽는 NavMesh.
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
            lv.BuildMap(rng);
            lv.startPos = d.Center(d.startCell);
            return lv;
        }

        Bounds GridBounds()
        {
            float w = D.gw * Dungeon.C, h = D.gh * Dungeon.C;
            var c = new Vector3(D.origin.x + w * 0.5f, 0f, -(D.origin.y + h * 0.5f));
            return new Bounds(c, new Vector3(w, 0f, h));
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

        // ───────── 상자방: 적이 생기지 않는 작은 방(긴 길 하나로만 이어짐). 가운데 상자, 양옆 횃불, 깔개.

        public bool HasChest => chest != null;
        public Vector3 chestPos;
        public bool chestOpened;
        Transform chest, chestLid;
        Light chestLight;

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
            OpenEyes();
        }

        void Update()
        {
            t += Time.deltaTime;
            if (sky && GameMain.I.cam) MapTick(GameMain.I);
            for (int i = 0; i < torches.Count; i++)
                torches[i].intensity = TORCH_I + Mathf.Sin(t * 9f + i * 1.7f) * 0.15f + Mathf.Sin(t * 23f + i) * 0.1f;
        }

        // ───────── 길찾기(NavMesh): 벽 충돌 상자로 실행 중에 구움. 준비방은 적이 못 들어가는 구역.

        void BakeNavFrom(List<NavMeshBuildSource> sources)
        {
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
