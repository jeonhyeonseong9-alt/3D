using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 직접 그린 카툰 이펙트(에셋 없음, Ptc/CartoonFx 셰이더). 2026-12-22 사용자: 이 분위기로 게임 전체를 맞춤.
    /// 방향: 번지는 빛 대신 납작한 색면 3단(경계는 망점) + 얇은 잉크, 흐려지지 않고 파먹혀 조각나며 사라짐.
    public partial class CartoonFx : MonoBehaviour
    {
        const int IMPACT = 0, RING = 1, GLINT = 2, CUT = 3, SLASH = 4, FOCUS = 5, MOON = 6, SPLAT = 7, STREAK = 8, GATHER = 9, CRACK = 10, VORTEX = 11;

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
                core = Blood.PALE; main = layer == 0 ? Blood.CRIMSON : Blood.SCARLET; deep = shape == FOCUS ? Blood.PALE : layer == 0 ? Blood.WINE : BLOOD_DEEP;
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
            bool flat = shape == SLASH || shape == MOON || shape == SPLAT || shape == STREAK || shape == CRACK || shape == VORTEX;   // 공간에 눕는 판(나머지는 화면을 봄)
            m.SetFloat("_Bill", flat ? 0f : 1f);
            m.SetFloat("_ZT", flat ? 4f : 8f);
            m.renderQueue = shape == SPLAT || shape == CRACK || shape == VORTEX ? 2990 : 3400 + layer;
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

        /// 평타: 작은 가시 별. 강화 평타의 빨강 계열과 같은 색 조합(흰 → 노랑 → 빨강).
        public static void Hit(Vector3 pos)
        {
            var p = Near(pos, 0.5f);
            Draw(IMPACT, p, 1.05f, 0.3f, Fx.C_WHITE, T(R1), T(R2)).m.SetVector("_P", new Vector4(8, 0, 0, 0));
            Fx.Burst(p, B("ffb03a"), 5, 6f, 0.05f, 0.35f);
        }

        // 색 조합(사용자 2026-12-22): 평타 = 빨강 계열. 강화 평타 · 회전베기 = 빨강 계열 + 파랑 계열을 함께.
        const string R1 = "ffcf4a", R2 = "ff4a42", B1 = "5fdcff", B2 = "2f6bff";

        static int bigFrame = -1;

        /// 강화 평타 · 회전베기 타격: 빨강 계열 큰 별 위에 파랑 별, 그 위를 가르는 칼선 두 줄(하늘 · 노랑).
        /// 한 번에 여럿이 맞으면 첫 적에만 크게, 나머지는 번갈아 파랑 / 빨강 별 + 칼선 하나.
        public static void BigHit(Vector3 pos)
        {
            var p = Near(pos, 0.5f);
            bool first = bigFrame != Time.frameCount;
            bigFrame = Time.frameCount;
            bigN = first ? 0 : bigN + 1;
            float a = Random.Range(0.35f, 0.95f);
            if (first)
            {
                Draw(IMPACT, p, 1.7f, 0.38f, T("fff0b0"), T(R1), T(R2), 0, 0.03f).m.SetVector("_P", new Vector4(9, 0, 0, 0));
                Draw(CUT, p, 1.6f, 0.28f, Fx.C_WHITE, T(R1), T(R2), 3, 0.06f).m.SetVector("_P", new Vector4(0, Mathf.PI - a, 0, 0));
            }
            bool red = bigN % 2 == 1;
            Draw(IMPACT, p, first ? 1.15f : 0.95f, 0.32f, Fx.C_WHITE, T(red ? R1 : B1), T(red ? R2 : B2), 1).m.SetVector("_P", new Vector4(8, 0, 0, 0));
            Draw(CUT, p, first ? 1.8f : 1.2f, 0.28f, Fx.C_WHITE, T(red ? B1 : "7af0ff"), T(B2), 2).m.SetVector("_P", new Vector4(0, first ? a : Random.Range(0f, Mathf.PI), 0, 0));
            Fx.Burst(p, B("7af0ff"), first ? 7 : 3, 8f, 0.06f, 0.4f);
            Fx.Burst(p, B("ffb03a"), first ? 5 : 2, 8f, 0.06f, 0.4f);
        }
        static int bigN;

        /// 아주 센 한 방(회전베기 · 물기)의 집중선: 파랑 7 : 노랑 3. size = 바깥 끝까지의 반지름.
        public static void Focus(Vector3 pos, float size = 3.4f, float dur = 0.34f) =>
            Draw(FOCUS, pos, size, dur, Fx.C_WHITE, T("2f9bff"), T("ffd23a"), -3);

        /// 한 가지 색 집중선(패링 · 큰 연출)
        public static void Lines(Vector3 pos, float size, Color c) => Draw(FOCUS, pos, size, 0.26f, Fx.C_WHITE, G.A(c, 1f), G.A(c, 1f), -3);

        /// 별 하나(큰 연출용)
        public static void Star(Vector3 pos, float size, float dur, int spikes, Color core, Color main, Color deep, int layer = 0, float delay = 0f) =>
            Draw(IMPACT, Near(pos, 0.5f), size, dur, core, main, deep, layer, delay).m.SetVector("_P", new Vector4(spikes, 0, 0, 0));

        /// 퍼지는 고리(화면을 봄). 바닥 고리(Fx.Ring)와는 다름.
        public static void Halo(Vector3 pos, float size, float dur, Color core, Color main, Color deep, int layer = 0, float delay = 0f) =>
            Draw(RING, Near(pos, 0.3f), size, dur, core, main, deep, layer, delay);

        /// 반짝(기를 다 모았을 때 등)
        public static void Glint(Vector3 pos, float size, Color edge) => Draw(GLINT, Near(pos, 0.4f), size, 0.32f, Fx.C_WHITE, Fx.C_WHITE, edge, 4);

        /// 칼선 하나: 가운데 pos, 화면 안에서 ang(라디안), 길이 len
        public static void Cut(Vector3 pos, float ang, float len, float dur, Color core, Color main, Color deep, int layer = 2, float delay = 0f, float thick = 1f) =>
            Draw(CUT, pos, len * 0.52f, dur, core, main, deep, layer, delay).m.SetVector("_P", new Vector4(thick, ang, 0, 0));

        /// 메아리 평타 2타: 맞은 자리의 작은 파란 별
        public static void EchoHit(Vector3 pos)
        {
            var p = Near(pos, 0.55f);
            Draw(IMPACT, p, 0.95f, 0.28f, Fx.C_WHITE, T(B1), T(B2), 1).m.SetVector("_P", new Vector4(7, 0, 0, 0));
            Fx.Burst(p, T(B1), 3, 6f, 0.05f, 0.3f);
        }

        /// 메아리 평타 2타: 방금 휘두른 궤적이 파랗게 한 번 더 터짐
        public static void EchoArc(Vector3 pos, float yaw, float radius, float dir)
        {
            float sign = -dir;
            var it = Draw(SLASH, pos, radius, 0.26f, Fx.C_WHITE, T(B1), T(B2), 1);
            it.width = 0.3f;
            Set(it, pos, Quaternion.Euler(4f, yaw * Mathf.Rad2Deg, -11f * sign), sign, 1.2f, 2.5f);
            it.held = 0f;
        }

        /// 힘을 모음: 물방울꼴 선들이 가운데로 빨려 듦
        public static void Gather(Vector3 pos, float size, float dur) => Draw(GATHER, Near(pos, 0.3f), size, dur, Fx.C_WHITE, T(B1), T(B2), 2);

        /// 바닥에 눕힌 별(박차고 나간 자리)
        public static void GroundStar(Vector3 at, float size, float dur)
        {
            var it = Draw(IMPACT, new Vector3(at.x, 0.07f, at.z), size, dur, Fx.C_WHITE, T(B1), T(B2), -1);
            it.m.SetVector("_P", new Vector4(9, 0, 0, 0)); Flat(it);
        }

        /// 바닥을 따라 번지는 땅울림(반지름 r까지)
        public static void GroundWave(Vector3 at, float r)
        {
            var it = Draw(RING, new Vector3(at.x, 0.06f, at.z), r * 1.06f, 0.55f, Fx.C_WHITE, T(B1), T(B2), -1);
            Flat(it);
        }
        static void Flat(Item it) { it.m.SetFloat("_Bill", 0f); it.m.SetFloat("_ZT", 4f); it.t.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0); }

        /// 바닥이 갈라짐(반지름 약 size)
        public static void Crack(Vector3 at, float size, float dur)
        {
            var it = Draw(CRACK, new Vector3(at.x, 0.045f + Random.value * 0.01f, at.z), size, dur, Fx.C_WHITE, T(B1), T(B2));
            it.t.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
        }

        /// 곧은 궤적 한 줄(a = 꼬리, b = 머리): 진행 방향을 축으로 카메라를 보게 눕힘. hold = 매 프레임 StreakTo로 늘림.
        internal static Item Streak(Vector3 a, Vector3 b, float halfW, float dur, bool hold)
        {
            var it = Draw(STREAK, a, halfW, dur, Fx.C_WHITE, T(B1), T(B2), -2);
            StreakTo(it, a, b, halfW);
            if (!hold) it.held = 0f;
            return it;
        }

        internal static void StreakTo(Item it, Vector3 a, Vector3 b, float halfW)
        {
            it.held = 0.3f;
            var d = b - a; float len = Mathf.Max(d.magnitude, 0.05f); d /= len;
            var mid = (a + b) * 0.5f;
            var cam = Camera.main;
            var view = cam ? (cam.transform.position - mid).normalized : Vector3.up;
            float open = Mathf.Clamp01(Vector3.Dot(-d, G.Flat(view).normalized));   // 앞으로 달리면 꼬리가 카메라 쪽 → 몸을 가리지 않게 가늘고 낮게
            float w = halfW * (1f - 0.45f * open);
            it.t.SetPositionAndRotation(mid + Vector3.up * (0.6f - 0.35f * open), Quaternion.LookRotation(d, view));
            it.t.localScale = new Vector3(w, 1f, len * 0.5f);
            it.m.SetVector("_P", new Vector4(len * 0.5f / w, 0, 0, 0));
        }

        /// 끌림 소용돌이(계속 부르는 동안 유지)
        internal static void VortexAt(ref Item it, Vector3 pos, float size)
        {
            if (it == null || it.held <= 0f) it = Draw(VORTEX, pos, size, 0.3f, Fx.C_WHITE, T(B1), T(B2));
            it.held = 0.12f;
            it.t.position = pos;
            it.t.localScale = Vector3.one * Mathf.Max(size, 0.05f);
            it.m.SetFloat("_InkW", 0.011f);
            it.m.SetVector("_P", new Vector4(Time.time % 100f, 0, 0, 0));
        }

        /// 바닥 핏자국(반지름 약 size)
        public static void Splat(Vector3 at, float size, float life)
        {
            var it = Draw(SPLAT, new Vector3(at.x, 0.035f + Random.value * 0.01f, at.z), size * 1.35f, life, Blood.PALE, Blood.CRIMSON, Blood.WINE);
            it.t.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
        }

        // ───────── 날아가는 초승달(메아리 검기 · 혈인 가로 참격)

        /// half = 반폭(m), bow = 앞으로 불룩한 정도, th = 두께(둘 다 반폭 기준). 들고 가는 동안 Carry, 끝나면 Drop.
        internal static Item Moon(Vector3 pos, Vector3 dir, float face, float half, float bow, float th, float dur, Color core, Color main, Color deep, int layer, bool hold)
        {
            var it = Draw(MOON, pos, half, dur, core, main, deep, layer);
            it.m.SetVector("_P", new Vector4(bow, th, 0, 0));
            Carry(it, pos, dir, face, half);
            if (!hold) it.held = 0f;
            return it;
        }

        /// face 0 = 바닥과 나란히, 1 = 카메라를 봄(진행 방향은 그대로)
        internal static void Carry(Item it, Vector3 pos, Vector3 dir, float face, float half)
        {
            it.held = 0.3f;
            var cam = Camera.main;
            var up = cam ? Vector3.Lerp(Vector3.up, (cam.transform.position - pos).normalized, face) : Vector3.up;
            it.t.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, up));
            it.t.localScale = Vector3.one * half;
        }

        internal static void Drop(Item it) { it.held = 0f; }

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
            if (kind == 2)   // 바깥 파랑 계열 + 안쪽 빨강 계열(짙은 쪽은 보라로 이어 둘이 어울리게)
            {
                tr.a = Draw(SLASH, pos, radius * 1.08f, 0.34f, Fx.C_WHITE, T(B1), T(B2), 1);
                tr.b = Draw(SLASH, pos, radius * 0.8f, 0.36f, T("ffe08a"), T("ff5a42"), T("a02be0"), 0);
                tr.a.width = 0.36f; tr.b.width = 0.36f; tr.lagB = 0.5f;
            }
            else if (kind == 1)   // 바깥 빨강 계열 + 안쪽 파랑 계열
            {
                tr.a = Draw(SLASH, pos, radius * 1.08f, 0.26f, Fx.C_WHITE, T(R1), T(R2), 1);
                tr.b = Draw(SLASH, pos, radius * 0.76f, 0.28f, T("c8f4ff"), T("3a9bff"), T("5a35e8"), 0);
                tr.a.width = 0.4f; tr.b.width = 0.34f; tr.lagB = 0.28f;
            }
            else
            {
                tr.a = Draw(SLASH, pos, radius * 1.05f, 0.2f, Fx.C_WHITE, T(R1), T(R2), 1);
                tr.a.width = 0.4f;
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
            for (int i = 0; i < 28; i++) Draw(i % 12, at, 0.001f, 0.05f, Color.black, Color.black, Color.black);
        }
    }
}
