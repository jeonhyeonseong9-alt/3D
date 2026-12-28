using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ptc
{
    /// 걸어 다니는 로비(마을 광장, 겉모습은 MapTown): 던전 문 양옆 받침대에 검이 하나씩 꽂혀 있음. 들고 있는 검의 받침대는 비고, 잠긴 검은 어두운 그림자.
    /// 가까이 가면 아래에 현판이 떠 퀘스트(잠김) 또는 숙련도(열림)를 보여 줌. E = 들기 · 각인 고르기.
    public class Lobby : MonoBehaviour
    {
        class Stand { public string id; public Vector3 at; public Transform sword; public MeshRenderer disc; public Label3 name; public bool dark, busy; public Material[][] real; public Color col; }

        const float NEAR = 2.5f;
        static readonly string TEST = "test";
        GameMain m;
        readonly List<Stand> stands = new List<Stand>();
        readonly List<Material> mats = new List<Material>();
        readonly List<Mesh> meshes = new List<Mesh>();
        Material shade;
        Vector3 testAt;
        LobbyPanel panel;
        string near; float t;

        public Vector3 StandAt(string id) { foreach (var s in stands) if (s.id == id) return s.at; return transform.position; }

        public static Lobby Build(GameMain gm, Level level)
        {
            var g = new GameObject("Lobby"); g.transform.SetParent(level.transform, false);
            var l = g.AddComponent<Lobby>(); l.m = gm; l.Make(level); return l;
        }

        void Make(Level level)
        {
            var c = level.D.Center(Dungeon.Center(level.D.rooms[0].rect));
            shade = Toon.Mat(G.C("2b2350"), true, 0f, 0.012f); mats.Add(shade);
            var ids = new List<string> { Lineage.BASIC }; ids.AddRange(Lineage.ORDER);
            var spots = new[] { new Vector3(-6.6f, 0, 2.2f), new Vector3(-3.9f, 0, 5.2f), new Vector3(3.9f, 0, 5.2f), new Vector3(6.6f, 0, 2.2f), new Vector3(-6.6f, 0, -1.4f) };
            for (int i = 0; i < ids.Count && i < spots.Length; i++) stands.Add(MakeStand(ids[i], c + spots[i]));
            MakeTest(c + new Vector3(7f, 0, -3.8f));
            panel = LobbyPanel.Create();
            Refresh();
            foreach (var s in stands)   // 새로 열린 검: 그림자가 깨지며 빛남
            {
                if (s.id == Lineage.BASIC || !Progress.IsOpen(s.id) || Progress.D.shown.Contains(s.id)) continue;
                Dark(s, true); var st = s;
                Tw.Run(this, 0.01f, null, () => Reveal(st), 1.1f, true);
            }
        }

        static void Block(Transform p, Vector3 center, Vector3 size) { var b = new GameObject("block"); b.transform.SetParent(p, false); b.transform.localPosition = center; b.AddComponent<BoxCollider>().size = size; }

        Stand MakeStand(string id, Vector3 at)
        {
            var li = Lineage.Of(id); var s = new Stand { id = id, at = at, col = li != null ? li.color : G.C("cfc6ff") };
            var r = Toon.Node(transform, "stand_" + id, at).transform;
            Color a = G.C("a08f9c"), b = G.C("c4b3b2"), gold = G.C("ffcf6a");
            Toon.Add(r, Toon.Cyl(1.0f, 1.08f, 0.2f, 8), a, new Vector3(0, 0.1f, 0));
            Toon.Add(r, Toon.Cyl(0.76f, 0.84f, 0.2f, 8), b, new Vector3(0, 0.3f, 0));
            Toon.Add(r, Toon.Cyl(0.44f, 0.56f, 0.44f, 8), a, new Vector3(0, 0.62f, 0));
            Toon.Add(r, Toon.Cyl(0.6f, 0.5f, 0.14f, 8), b, new Vector3(0, 0.91f, 0));
            Toon.Add(r, Toon.Torus(0.5f, 0.58f, 32, 8), gold, new Vector3(0, 0.99f, 0), false, 0.15f);
            var dm = Toon.Mat(s.col, false, 0.9f); mats.Add(dm);
            s.disc = Toon.AddMat(r, Toon.Cyl(0.47f, 0.47f, 0.03f, 32), dm, new Vector3(0, 0.99f, 0), false);
            Block(r, new Vector3(0, 0.6f, 0), new Vector3(1.5f, 1.2f, 1.5f));
            // 검: 칼끝이 아래로 꽂힘
            s.sword = m.player.CopySword(r, id == Lineage.BASIC ? null : id, mats, meshes);
            s.sword.localRotation = Quaternion.Euler(0f, 24f, 180f);
            s.sword.localScale = Vector3.one * 1.35f;
            s.sword.localPosition = new Vector3(0, 2.42f, 0);
            var rs = s.sword.GetComponentsInChildren<MeshRenderer>(true); s.real = new Material[rs.Length][];
            for (int i = 0; i < rs.Length; i++) s.real[i] = rs[i].sharedMaterials;
            s.name = Label3.Make(li != null ? li.name : "기본 검", s.col, 54);
            s.name.transform.SetParent(transform, false); s.name.transform.position = at + Vector3.up * 3.25f; s.name.NoDepthTest = false;
            return s;
        }

        /// 시험용 출발: 모든 계열 · 층 · 각인 · 룬을 골라 바로 시작(기록 안 함)
        void MakeTest(Vector3 at)
        {
            testAt = at;
            var r = Toon.Node(transform, "testDesk", at).transform; r.localRotation = Quaternion.Euler(0, 24f, 0);
            Color wood = G.C("a8714c"), dark = G.C("6d4636");
            foreach (float x in new[] { -0.62f, 0.62f }) foreach (float z in new[] { -0.3f, 0.3f }) Toon.Add(r, Toon.Box(new Vector3(0.14f, 0.8f, 0.14f)), dark, new Vector3(x, 0.4f, z));
            Toon.Add(r, Toon.Box(new Vector3(1.6f, 0.13f, 0.92f)), wood, new Vector3(0, 0.86f, 0));
            var map = Toon.Add(r, Toon.Box(new Vector3(1.05f, 0.02f, 0.62f)), G.C("f1e4c8"), new Vector3(-0.1f, 0.94f, 0)); map.transform.localRotation = Quaternion.Euler(0, 7f, 0);
            foreach (float z in new[] { -0.31f, 0.31f }) { var roll = Toon.Add(map.transform, Toon.Cyl(0.05f, 0.05f, 1.12f, 10), G.C("d9bf94"), new Vector3(0, 0.03f, z)); roll.transform.localRotation = Quaternion.Euler(0, 0, 90f); }
            foreach (var p in new[] { new Vector3(-0.35f, 0.02f, 0.1f), new Vector3(0.02f, 0.02f, -0.08f), new Vector3(0.34f, 0.02f, 0.12f) }) Toon.Add(map.transform, Toon.Sphere(0.05f, 10), G.C("ff6a52"), p, false, 0.3f);
            Toon.Add(r, Toon.Cyl(0.09f, 0.1f, 0.2f, 10), G.C("ffcf6a"), new Vector3(0.62f, 1.02f, 0.22f)); Toon.Add(r, Toon.Sphere(0.07f, 10), G.C("ff9350"), new Vector3(0.62f, 1.19f, 0.22f), false, 1.6f);
            Block(r, new Vector3(0, 0.6f, 0), new Vector3(1.6f, 1.2f, 1f));
            var l = Label3.Make("시험용", G.C("b9b0e0"), 40); l.transform.SetParent(transform, false); l.transform.position = at + Vector3.up * 1.85f; l.NoDepthTest = false;
        }

        void Dark(Stand s, bool on)
        {
            s.dark = on;
            var rs = s.sword.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < rs.Length; i++)
            {
                if (!on) { rs[i].sharedMaterials = s.real[i]; continue; }
                var a = new Material[s.real[i].Length]; for (int k = 0; k < a.Length; k++) a[k] = shade; rs[i].sharedMaterials = a;
            }
            s.name.Modulate = on ? G.C("d9d0ea") : s.col;
        }

        /// 받침대 모습을 지금 기록에 맞춤
        public void Refresh()
        {
            foreach (var s in stands)
            {
                bool open = Progress.IsOpen(s.id), held = Progress.D.sword == s.id;
                if (s.dark == open) Dark(s, !open);
                if (s.sword.gameObject.activeSelf == held) s.sword.gameObject.SetActive(!held);
            }
            if (panel) panel.Show(near);
        }

        void Reveal(Stand s)
        {
            if (!this || !m.InLobby) return;
            Progress.D.shown.Add(s.id); Progress.Save();
            var at = s.at + Vector3.up * 1.7f;
            Dark(s, false);
            Fx.Flare(at, s.col, 4.5f); Fx.Burst(at, s.col, 46, 6f, 0.1f); Fx.Ring(s.at + Vector3.up * 0.1f, s.col, 4.5f, true);
            CartoonFx.Star(at, 2.6f, 0.4f, 11, Fx.C_WHITE, s.col, Color.Lerp(s.col, G.C("2a1450"), 0.4f));
            Sfx.Play("bell", 1f, 0f); Sfx.Play("shing", 0.8f, -1f); m.AddShake(0.35f);
            var sw = s.sword; var p0 = sw.localPosition; s.busy = true;
            Tw.Run(sw, 0.5f, k => sw.localPosition = p0 + Vector3.up * 0.5f * Mathf.Sin(k * Mathf.PI), () => s.busy = false);
            m.hud.Banner(Lineage.NameOf(s.id), "새 검을 들 수 있습니다", s.col, 2.2f);
        }

        void Update()
        {
            t += Time.deltaTime;
            var pp = m.player.transform.position; string now = null; float best = NEAR;
            foreach (var s in stands)
            {
                float d = G.Flat(pp - s.at).magnitude; if (d < best) { best = d; now = s.id; }
                bool open = Progress.IsOpen(s.id) && !s.dark, held = Progress.D.sword == s.id, ask = open && Progress.Pending(s.id) > 0;
                float glow = !open ? 0.05f : ask ? 1.1f + 0.7f * Mathf.Sin(t * 5f) : held ? 0.5f : 0.9f;   // 각인을 고를 수 있으면 깜빡임
                s.disc.sharedMaterial.SetColor("_BaseColor", open ? s.col : G.C("3a3068")); s.disc.sharedMaterial.SetColor("_EmissionColor", s.col * glow);
                if (open && !s.busy) s.sword.localPosition = new Vector3(0, 2.42f + 0.05f * Mathf.Sin(t * 1.8f + s.at.x), 0);
            }
            if (G.Flat(pp - testAt).magnitude < Mathf.Min(best, 2.1f)) now = TEST;
            if (m.Moving || !m.InLobby) now = null;
            if (now != near) { near = now; panel.Show(near); if (near != null) Sfx.Play("click", 1.5f, -14f); }
            panel.Hide(m.Paused);
            var kb = Keyboard.current;
            if (near != null && !m.Paused && !m.botOn && kb != null && kb.eKey.wasPressedThisFrame) Use(near);
        }

        /// E: 잠긴 검이면 안 됨, 다른 검이면 들고, 고를 각인이 있으면 각인 창
        public void Use(string id)
        {
            if (id == TEST) { m.StartRun(); return; }
            if (!Progress.IsOpen(id)) { Sfx.Play("nope", 1f, -5f); return; }
            if (Progress.D.sword != id) { m.TakeSword(id); return; }
            if (Progress.Pending(id) > 0) m.OpenMasteryPick(id);
        }

        void OnDestroy()
        {
            if (panel) Destroy(panel.gameObject);
            foreach (var x in mats) if (x) Destroy(x);
            foreach (var x in meshes) if (x) Destroy(x);
        }

        /// 받침대 앞 현판
        class LobbyPanel : MonoBehaviour
        {
            RectTransform box; CanvasGroup group; const float W = 860f, H = 300f; string shown; float a;

            public static LobbyPanel Create()
            {
                var g = new GameObject("LobbyPanel"); UiArt.Setup(g, 15); var p = g.AddComponent<LobbyPanel>();
                p.group = g.AddComponent<CanvasGroup>(); p.group.alpha = 0f; p.group.blocksRaycasts = false; return p;
            }

            public void Hide(bool off) { a = Mathf.MoveTowards(a, off || shown == null ? 0f : 1f, Time.unscaledDeltaTime * 8f); group.alpha = off ? 0f : a; }

            TextMeshProUGUI T(string s, int font, float size, Color c, float x, float y, float w, float h, TextAlignmentOptions al = TextAlignmentOptions.Left)
            {
                var o = UiArt.Put(UiArt.Text(box, s, font, size, c, al, font == UiArt.BODY ? 0f : 3f), x, y, w, h);
                if (font == UiArt.BODY) { o.textWrappingMode = TextWrappingModes.Normal; o.lineSpacing = 10f; }
                return o;
            }

            void Bar(float x, float y, float w, float k, Color c)
            {
                var bg = UiArt.Put(UiArt.Img(box, UiArt.Bar, Color.white, true), x, y, w, 22); var f = UiArt.Img(bg.transform, null, c);
                f.rectTransform.anchorMin = Vector2.zero; f.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(k), 1f); f.rectTransform.offsetMin = new Vector2(5, 5); f.rectTransform.offsetMax = new Vector2(k > 0f ? -5 : 5, -5);
            }

            public void Show(string id)
            {
                if (box) Destroy(box.gameObject);
                box = null; shown = id;
                if (id == null) return;
                var th = UiArt.T;
                box = UiArt.At(UiArt.Img(transform, UiArt.Plate(th), Color.white, true), 0.5f, 0, 0, 250, W, H).rectTransform;
                string act;
                if (id == TEST)
                {
                    T("시험용 출발", UiArt.DISP, 42, th.tx, 0, 52, W, 54, TextAlignmentOptions.Center);
                    T("계열 · 층 · 각인 · 룬을 마음대로 골라 바로 시작합니다. 퀘스트와 숙련도는 쌓이지 않습니다.", UiArt.BODY, 21, th.dim, 60, 122, W - 120, 60, TextAlignmentOptions.Center);
                    act = "고르기";
                }
                else
                {
                    var li = Lineage.Of(id); bool open = Progress.IsOpen(id), held = Progress.D.sword == id; int ask = Progress.Pending(id);
                    var col = Color.Lerp(li != null ? li.color : G.C("cfc6ff"), Color.white, 0.12f);
                    var em = UiArt.Put(UiArt.Img(box, UiArt.Emblem(id), open ? Color.white : new Color(0.45f, 0.42f, 0.6f)), 40, 34, 92, 92); em.preserveAspect = true;
                    T(li != null ? li.name : "기본 검", UiArt.DISP, 44, open ? col : th.dim, 152, 34, 380, 54);
                    T(li != null ? li.role : "룬을 엮어 싸우는 플레이", UiArt.BOLD, 21, th.tx, 152, 90, 460, 32);
                    if (!open)
                    {
                        var q = Progress.QUESTS[id];
                        T(q.rarity, UiArt.BOLD, 22, col, W - 260, 44, 220, 32, TextAlignmentOptions.Right);
                        T($"퀘스트 「{q.title}」", UiArt.BOLD, 22, UiArt.GOLD, 44, 142, 500, 32);
                        for (int i = 0; i < q.goals.Length; i++)
                        {
                            var go = q.goals[i]; int n = Mathf.Min(Progress.Of(go.id), go.need); float y = 184 + i * 36;
                            T(go.name, UiArt.BOLD, 20, th.tx, 44, y - 4, 330, 30); Bar(380, y, 330, n / (float)go.need, col); T($"{n} / {go.need}", UiArt.BOLD, 20, n >= go.need ? UiArt.GOLD : th.tx, W - 144, y - 4, 104, 30, TextAlignmentOptions.Right);
                        }
                        act = null;
                    }
                    else if (li == null)
                    {
                        T("룬을 한 줄로 늘어놓아 나만의 공격을 짭니다. 패링이나 평타가 줄을 터뜨립니다. 룬은 상자에서 얻고 전투 밖에서 Tab으로 바꿉니다. 이 검으로 싸우며 퀘스트를 채우면 다른 검이 열립니다.", UiArt.BODY, 20, th.dim, 44, 142, W - 88, 96, TextAlignmentOptions.TopLeft);
                        act = held ? null : "이 검 들기";
                    }
                    else
                    {
                        int lv = Progress.Level(id), xp = Progress.Of(id, false).xp; bool max = lv >= Progress.LEVELS.Length;
                        int lo = lv == 0 ? 0 : Progress.LEVELS[lv - 1], hi = max ? lo : Progress.LEVELS[lv];
                        T($"숙련도 {lv}", UiArt.DISP, 26, UiArt.GOLD, W - 300, 38, 260, 36, TextAlignmentOptions.Right);
                        T(max ? "모두 배움" : $"{xp} / {hi}", UiArt.BOLD, 18, th.dim, W - 300, 74, 260, 26, TextAlignmentOptions.Right);
                        Bar(W - 240, 102, 200, max ? 1f : (xp - lo) / (float)(hi - lo), col);
                        T(li.rule, UiArt.BODY, 19, th.dim, 44, 138, W - 88, 56, TextAlignmentOptions.TopLeft);
                        var got = Progress.Engr(id); float w = (W - 88) / 5f;
                        for (int i = 0; i < 5; i++)
                        {
                            bool res = i == 4, on = res ? got.Count >= Lineage.RES_NEED : got.Contains(li.engr[i]);
                            var d = UiArt.Put(UiArt.Img(box, UiArt.Diamond, on ? (res ? UiArt.GOLD : col) : G.C("2a2148")), 40 + w * i, 206, 26, 26);
                            T(res ? li.resName : Lineage.ENGR[li.engr[i]].name, UiArt.BOLD, 19, on ? th.tx : G.A(th.dim, 0.75f), 70 + w * i, 204, w - 30, 30);
                        }
                        act = !held ? "이 검 들기" : ask > 0 ? $"각인 고르기 ({ask})" : null;
                    }
                    if (held && act == null) T("들고 있는 검", UiArt.BOLD, 20, UiArt.GOLD, 0, H - 48, W, 30, TextAlignmentOptions.Center);
                    if (!open) T("잠김", UiArt.BOLD, 20, th.dim, 0, H - 44, W, 28, TextAlignmentOptions.Center);
                }
                if (act == null) return;
                var key = UiArt.At(UiArt.Img(box, UiArt.Diamond, th.acc), 0.5f, 0, -78, 30, 58, 58); UiArt.Fill(UiArt.Text(key.transform, "E", UiArt.DISP, 25, Color.white, TextAlignmentOptions.Center, 3f));
                UiArt.At(UiArt.Text(box, act, UiArt.BOLD, 25, UiArt.GOLD, TextAlignmentOptions.Left, 3.5f), 0.5f, 0, 100, 30, 280, 36);
            }
        }
    }

    public partial class Player
    {
        /// 로비 받침대에 꽂을 검: 그 계열 모습의 검을 그대로 복사(손은 빼고, 재질 · 메시는 따로 복사해 넘겨줌)
        public Transform CopySword(Transform parent, string lin, List<Material> mats, List<Mesh> meshes)
        {
            string was = lookOf;
            ApplyLineageLook(lin); lookTick?.Invoke(0.02f);
            var root = Toon.Node(parent, "sword", Vector3.zero).transform; var copied = new Dictionary<Material, Material>();
            foreach (var src in sword.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (src.name.Contains("hand")) continue;
                var g = new GameObject(src.name); g.transform.SetParent(root, false);
                var rel = sword.worldToLocalMatrix * src.transform.localToWorldMatrix;
                g.transform.localPosition = rel.GetColumn(3); g.transform.localRotation = rel.rotation; g.transform.localScale = rel.lossyScale;
                var mesh = src.GetComponent<MeshFilter>().sharedMesh;
                if (lookMeshes.Contains(mesh)) { mesh = Instantiate(mesh); meshes.Add(mesh); }
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var arr = src.sharedMaterials;
                for (int i = 0; i < arr.Length; i++) { if (!arr[i]) continue; if (!copied.TryGetValue(arr[i], out var c)) { c = new Material(arr[i]); copied[arr[i]] = c; mats.Add(c); } arr[i] = c; }
                g.AddComponent<MeshRenderer>().sharedMaterials = arr;
            }
            ApplyLineageLook(was);
            return root;
        }
    }
}
