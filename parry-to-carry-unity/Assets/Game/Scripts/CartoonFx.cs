using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 직접 그린 카툰 이펙트(에셋 없음, Ptc/CartoonFx 셰이더). 2026-12-22 사용자: 이 분위기로 게임 전체를 맞춤.
    /// 방향: 번지는 빛 대신 납작한 색면 3단(경계는 망점) + 얇은 잉크, 흐려지지 않고 파먹혀 조각나며 사라짐.
    public partial class CartoonFx : MonoBehaviour
    {
        const int IMPACT = 0, RING = 1, GLINT = 2, CUT = 3, SLASH = 4;

        internal class Item { public Transform t; public MeshRenderer r; public Material m; public float age, dur, delay, head, len, width, held; }
        readonly List<Item> live = new List<Item>();
        readonly Stack<Item> free = new Stack<Item>();
        static CartoonFx _i;
        static Mesh _quad;
        static CartoonFx I => _i ? _i : (_i = new GameObject("CartoonFx").AddComponent<CartoonFx>());

        static Mesh Quad()
        {
            if (_quad) return _quad;
            _quad = new Mesh { name = "cartoonQuad" };
            _quad.SetVertices(new[] { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1) });
            _quad.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            _quad.bounds = new Bounds(Vector3.zero, Vector3.one * 2.9f);   // 카메라를 보게 돌려도 잘리지 않게
            return _quad;
        }

        static Item Draw(int shape, Vector3 pos, float size, float dur, Color core, Color main, Color deep, int layer = 0, float delay = 0f)
        {
            if (Blood.Stained)   // 피로 물든 뒤: 모두 핏빛 3단(뒤에 깔리는 겹은 더 어둡게)
            {
                core = Blood.PALE; main = layer == 0 ? Blood.CRIMSON : Blood.SCARLET; deep = layer == 0 ? Blood.WINE : BLOOD_DEEP;
            }
            var it = I.free.Count > 0 ? I.free.Pop() : null;
            if (it == null)
            {
                var g = new GameObject("fx");
                g.transform.SetParent(I.transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = Quad();
                it = new Item { t = g.transform, r = g.AddComponent<MeshRenderer>(), m = new Material(Toon.CartoonShader) };
                it.r.sharedMaterial = it.m;
                it.r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                it.r.receiveShadows = false;
            }
            it.age = 0f; it.dur = dur; it.delay = delay; it.held = 0f; it.len = 0f;
            it.t.SetPositionAndRotation(pos, Quaternion.identity);
            it.t.localScale = Vector3.one * size;
            var m = it.m;
            m.SetFloat("_Shape", shape); m.SetFloat("_T", 0f); m.SetFloat("_Seed", Random.value);
            m.SetColor("_C0", core); m.SetColor("_C1", main); m.SetColor("_C2", deep);
            m.SetFloat("_InkW", Mathf.Clamp(0.03f / size, 0.008f, 0.03f));   // 크기가 달라도 선 굵기는 비슷하게
            m.SetFloat("_Bill", shape == SLASH ? 0f : 1f);
            m.SetFloat("_ZT", shape == SLASH ? 4f : 8f);
            m.renderQueue = 3400 + layer;
            it.r.enabled = delay <= 0f;
            it.t.gameObject.SetActive(true);
            I.live.Add(it);
            return it;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;   // 히트스톱 · 슬로우 중에도 그림은 계속 넘어감
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var it = live[i];
                if (it.delay > 0f) { it.delay -= dt; if (it.delay > 0f) continue; it.r.enabled = true; }
                if (it.held > 0f) { it.held -= Time.deltaTime; continue; }   // 칼을 따라가는 중(놓치면 저절로 풀림)
                it.age += dt;
                if (it.age >= it.dur) { it.t.gameObject.SetActive(false); live.RemoveAt(i); free.Push(it); continue; }
                float k = it.age / it.dur;
                it.m.SetFloat("_T", k);
                if (it.len > 0f) it.m.SetVector("_P", new Vector4(it.width, it.len, it.head + 0.35f * (1f - (1f - k) * (1f - k)), 0f));   // 휘두른 관성으로 조금 더
            }
        }

        void OnDestroy()
        {
            foreach (var it in live) Destroy(it.m);
            foreach (var it in free) Destroy(it.m);
        }

        static Color BLOOD_DEEP = G.C("8a0f2c");
        static Color T(string hex) => G.C(hex);
        static Color B(string hex) => Blood.Tint(G.C(hex));   // 조각(Fx.Burst) 색
        static Vector3 Near(Vector3 pos, float k)
        {
            var cam = Camera.main;
            return cam ? pos + (cam.transform.position - pos).normalized * k : pos;
        }

        /// 평타: 작은 가시 별. 노랑 메인, 진분홍 가장자리, 하늘색 조각.
        public static void Hit(Vector3 pos)
        {
            var p = Near(pos, 0.5f);
            Draw(IMPACT, p, 1.05f, 0.3f, Fx.C_WHITE, T("ffc62e"), T("ff4f6d")).m.SetVector("_P", new Vector4(8, 0, 0, 0));
            Fx.Burst(p, B("7af0ff"), 5, 6f, 0.05f, 0.35f);
        }

        static int bigFrame = -1;

        /// 강화 평타: 파랑 가시 별 뒤에 보라 별, 그 위를 가르는 칼선 두 줄. 한 번에 여럿이 맞으면 첫 적에만 크게, 나머지는 파랑 별 + 칼선 하나.
        public static void BigHit(Vector3 pos)
        {
            var p = Near(pos, 0.5f);
            bool first = bigFrame != Time.frameCount;
            bigFrame = Time.frameCount;
            float a = Random.Range(0.35f, 0.95f);
            if (first)
            {
                Draw(IMPACT, p, 1.55f, 0.38f, T("e0c8ff"), T("a56bff"), T("7a3cf0"), 0, 0.04f).m.SetVector("_P", new Vector4(9, 0, 0, 0));
                Draw(CUT, p, 1.6f, 0.28f, Fx.C_WHITE, T("d08bff"), T("8a4dff"), 3, 0.06f).m.SetVector("_P", new Vector4(0, Mathf.PI - a, 0, 0));
            }
            Draw(IMPACT, p, first ? 1.25f : 0.95f, 0.32f, Fx.C_WHITE, T("4cb8ff"), T("2f6bff"), 1).m.SetVector("_P", new Vector4(8, 0, 0, 0));
            Draw(CUT, p, first ? 1.8f : 1.2f, 0.28f, Fx.C_WHITE, T("7af0ff"), T("2f6bff"), 2).m.SetVector("_P", new Vector4(0, first ? a : Random.Range(0f, Mathf.PI), 0, 0));
            Fx.Burst(p, B("7af0ff"), first ? 10 : 5, 8f, 0.06f, 0.4f);
        }

        /// 패링: 노랑 큰 별 + 분홍 고리 + 흰 반짝. 차징 = 회전베기와 같은 하늘 · 파랑 별에 보라 · 분홍 고리(사용자 2026-12-22).
        public static void Parry(Vector3 pos, bool charged)
        {
            var p = Near(pos, 0.5f);
            if (charged)
            {
                Draw(RING, p, 2.9f, 0.5f, Fx.C_WHITE, T("b06bff"), T("6a2be0"), 0, 0.05f);
                Draw(IMPACT, p, 2.0f, 0.42f, Fx.C_WHITE, T("5fdcff"), T("2f6bff"), 1).m.SetVector("_P", new Vector4(12, 0, 0, 0));
                Draw(RING, p, 2.0f, 0.42f, T("ffe6f8"), T("ff9ade"), T("b06bff"), 2, 0.08f);
            }
            else
            {
                Draw(RING, p, 2.1f, 0.42f, Fx.C_WHITE, T("ff6f9c"), T("e0305f"), 0, 0.04f);
                Draw(IMPACT, p, 1.75f, 0.38f, Fx.C_WHITE, T("ffd23a"), T("ff8a1f"), 1).m.SetVector("_P", new Vector4(10, 0, 0, 0));
            }
            Draw(GLINT, p, charged ? 1.25f : 1.0f, 0.3f, Fx.C_WHITE, Fx.C_WHITE, T(charged ? "c8f4ff" : "fff0a0"), 4);
            Fx.Burst(p, B(charged ? "7af0ff" : "ffd84a"), charged ? 22 : 16, 9f, 0.06f, 0.5f);
            Fx.Burst(p, B(charged ? "c58bff" : "ff4f6d"), 10, 7f, 0.05f, 0.45f);
        }

        // ───────── 칼을 따라가는 궤적: Player가 휘두르는 동안 매 프레임 칼끝 각도를 넘기고, 끝나면 Release → 파먹히며 사라짐

        public class Trail { internal Item a, b; internal float start, head, sign, lagB; internal bool open; }

        /// kind 0 = 평타, 1 = 강화 평타, 2 = 한 바퀴(회전베기 · 돌려베기). dir = Player.atkDir(1 = 오른쪽 → 왼쪽).
        /// local = 지금 칼끝 각도(몸 앞 = 0, 오른쪽 = +).
        public static Trail Begin(int kind, Vector3 pos, float yaw, float radius, float dir, float local)
        {
            var tr = new Trail { sign = -dir, open = true };
            tr.start = tr.head = local * tr.sign;
            if (kind == 2)
            {
                tr.a = Draw(SLASH, pos, radius * 1.08f, 0.34f, Fx.C_WHITE, T("5fdcff"), T("2f6bff"), 1);
                tr.b = Draw(SLASH, pos, radius * 0.78f, 0.36f, T("ffc4ec"), T("b06bff"), T("6a2be0"), 0);
                tr.a.width = 0.36f; tr.b.width = 0.34f; tr.lagB = 0.55f;
            }
            else
            {
                tr.a = kind == 1
                    ? Draw(SLASH, pos, radius * 1.08f, 0.26f, Fx.C_WHITE, T("ffcf4a"), T("ff5a4a"), 1)
                    : Draw(SLASH, pos, radius * 1.05f, 0.2f, Fx.C_WHITE, T("7af0ff"), T("3a7bff"), 1);
                tr.a.width = kind == 1 ? 0.46f : 0.4f;
            }
            Follow(tr, kind, pos, yaw, local);
            return tr;
        }

        public static void Follow(Trail tr, int kind, Vector3 pos, float yaw, float local)
        {
            if (tr == null || !tr.open) return;
            // 각도를 이어 붙임(한 바퀴 넘게 돌아도). 뒤로는 안 감.
            float d = Mathf.DeltaAngle(tr.head * Mathf.Rad2Deg, local * tr.sign * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            tr.head += Mathf.Max(d, 0f);
            float swept = tr.head - tr.start;
            // 칼은 시작하는 쪽이 높고 지나가며 낮아짐 → 궤적 판도 그쪽을 들어 올림
            var rot = Quaternion.Euler(kind == 2 ? 0f : 4f, yaw * Mathf.Rad2Deg, kind == 2 ? 0f : -11f * tr.sign);
            Set(tr.a, pos, rot, tr.sign, tr.head, Mathf.Min(swept + 0.15f, kind == 2 ? 5.2f : 2.9f));
            if (tr.b != null) Set(tr.b, pos - Vector3.up * 0.12f, rot, tr.sign, tr.head - tr.lagB, Mathf.Clamp(swept - tr.lagB, 0.05f, 4.4f));
        }

        static void Set(Item it, Vector3 pos, Quaternion rot, float sign, float head, float len)
        {
            it.held = 0.4f; it.head = head; it.len = len;
            it.t.SetPositionAndRotation(pos, rot);
            float s = it.t.localScale.y;
            it.t.localScale = new Vector3(s * sign, s, s);
            it.m.SetVector("_P", new Vector4(it.width, len, head, 0f));
        }

        public static void Release(Trail tr)
        {
            if (tr == null || !tr.open) return;
            tr.open = false;
            tr.a.held = 0f;
            if (tr.b != null) tr.b.held = 0f;
        }

        /// 게임을 켤 때 한 번: 자주 쓰는 만큼 미리 만들고 아주 작게 한 번 그려, 첫 타격 때 프레임이 튀지 않게
        public static void Prewarm()
        {
            if (I.free.Count + I.live.Count >= 28) return;
            var cam = Camera.main;
            var at = cam ? cam.transform.position + cam.transform.forward * 3f : Vector3.zero;
            for (int i = 0; i < 28; i++) Draw(i % 5, at, 0.001f, 0.05f, Color.black, Color.black, Color.black);
        }
    }
}
