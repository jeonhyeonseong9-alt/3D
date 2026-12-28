using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 직접 그린 카툰 이펙트(에셋 없음, Ptc/CartoonFx 셰이더). 2026-12-22 사용자: 이 분위기로 게임 전체를 맞춤.
    /// 방향: 번지는 빛 대신 납작한 색면 3단(경계는 망점) + 얇은 잉크, 흐려지지 않고 파먹혀 조각나며 사라짐.
    public partial class CartoonFx : MonoBehaviour
    {
        const int IMPACT = 0, RING = 1, GLINT = 2, CUT = 3, SLASH = 4, FOCUS = 5, MOON = 6, SPLAT = 7, STREAK = 8, GATHER = 9, CRACK = 10, VORTEX = 11, PUFF = 12, GUST = 13, SHOCK = 14, SONIC = 15, WAVE = 16, SPLASH = 17;

        internal static bool wet;   // 유수검이 때리는 동안: 모든 색을 물빛으로, 가시 별은 물보라로

        internal class Item { public Transform t; public MeshRenderer r; public MeshFilter f; public Material m; public float age, dur, delay, head, len, width, held, lag; public Vector3 vel, off; public Transform follow; }
        readonly List<Item> live = new List<Item>();
        readonly Stack<Item> free = new Stack<Item>();
        static CartoonFx _i;
        static Mesh _quad, _dish, _wave;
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

        /// 뒤로 휜 접시(축 +y): 소닉 링이 옆에서 봐도 고리로 보이게
        static Mesh Dish()
        {
            if (_dish) return _dish;
            const int SEG = 40, RINGS = 8;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= RINGS; i++)
                for (int j = 0; j <= SEG; j++)
                {
                    float r = i / (float)RINGS, a = j * Mathf.PI * 2f / SEG;
                    v.Add(new Vector3(Mathf.Sin(a) * r, -0.12f * r * r, Mathf.Cos(a) * r));
                    if (i == RINGS || j == SEG) continue;
                    int k = i * (SEG + 1) + j;
                    t.AddRange(new[] { k, k + SEG + 1, k + 1, k + 1, k + SEG + 1, k + SEG + 2 });
                }
            _dish = new Mesh { name = "cartoonDish" };
            _dish.SetVertices(v); _dish.SetTriangles(t, 0); _dish.RecalculateBounds();
            return _dish;
        }

        /// 풍압 연기의 판: (x, z) = (꼬리 0 → 머리 1, 안쪽 발 0 → 바깥 발 1). 물결 모양은 셰이더가 세움.
        static Mesh Wave()
        {
            if (_wave) return _wave;
            const int U = 200, W = 16;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= U; i++)
                for (int j = 0; j <= W; j++)
                {
                    v.Add(new Vector3(i / (float)U, 0f, j / (float)W));
                    if (i == U || j == W) continue;
                    int k = i * (W + 1) + j;
                    t.AddRange(new[] { k, k + 1, k + W + 1, k + 1, k + W + 2, k + W + 1 });
                }
            _wave = new Mesh { name = "cartoonWave" };
            _wave.SetVertices(v); _wave.SetTriangles(t, 0);
            _wave.bounds = new Bounds(Vector3.up, new Vector3(14f, 5f, 14f));
            return _wave;
        }

        static Item Draw(int shape, Vector3 pos, float size, float dur, Color core, Color main, Color deep, int layer = 0, float delay = 0f)
        {
            if (Blood.Stained && !raw)   // 피로 물든 뒤: 모두 핏빛 3단(뒤에 깔리는 겹은 더 어둡게)
            {
                core = Blood.PALE; main = layer == 0 ? Blood.CRIMSON : Blood.SCARLET; deep = shape == FOCUS ? Blood.PALE : layer == 0 ? Blood.WINE : BLOOD_DEEP;
            }
            if (wet && !raw)
            {
                core = FlowFx.PALE; main = layer == 2 ? FlowFx.PALE : FlowFx.WATER; deep = FlowFx.DEEP;
                if (shape == IMPACT) shape = SPLASH;
            }
            var it = I.free.Count > 0 ? I.free.Pop() : null;
            if (it == null)
            {
                var g = new GameObject("fx");
                g.transform.SetParent(I.transform, false);
                var mf = g.AddComponent<MeshFilter>();
                it = new Item { t = g.transform, f = mf, r = g.AddComponent<MeshRenderer>(), m = new Material(Toon.CartoonShader) };
                it.r.sharedMaterial = it.m;
                it.r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                it.r.receiveShadows = false;
            }
            it.f.sharedMesh = shape == SONIC ? Dish() : shape == GUST ? Wave() : Quad();
            it.age = 0f; it.dur = dur; it.delay = delay; it.held = 0f; it.len = 0f; it.lag = 0f; it.vel = Vector3.zero; it.follow = null;
            it.t.SetPositionAndRotation(pos, Quaternion.identity);
            it.t.localScale = Vector3.one * size;
            var m = it.m;
            m.SetFloat("_Shape", shape); m.SetFloat("_T", 0f); m.SetFloat("_Seed", Random.value);
            m.SetColor("_C0", core); m.SetColor("_C1", main); m.SetColor("_C2", deep);
            m.SetFloat("_InkW", Mathf.Clamp(0.03f / size, 0.008f, 0.03f));   // 크기가 달라도 선 굵기는 비슷하게
            bool flat = shape == SLASH || shape == MOON || shape == SPLAT || shape == STREAK || shape == CRACK || shape == VORTEX || shape >= GUST && shape != SPLASH;   // 공간에 눕는 판(나머지는 화면을 봄)
            m.SetFloat("_Bill", flat ? 0f : 1f);
            m.SetFloat("_ZT", flat ? 4f : 8f);
            m.SetFloat("_ZW", shape == GUST ? 1f : 0f); m.SetFloat("_Ste", shape == GUST ? 64f : 0f);   // 스텐실: 적의 바닥 예고가 연기 위로 보이게(Ptc/Signal)
            m.renderQueue = shape == SPLAT || shape == CRACK || shape == VORTEX ? 2990 : shape == GUST ? 2994 : 3400 + layer;   // 연기는 부피가 있어 깊이를 남기고 다른 이펙트보다 먼저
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
                if (it.follow) it.t.position = Vector3.Lerp(it.t.position, it.follow.position + it.off, G.Damp(it.lag, dt));   // 뒤처졌다가 쫓아감
                if (it.vel != Vector3.zero) it.t.position += it.vel * dt * (1f - k) * (1f - k);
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
        static Color B(string hex) => Blood.Tint(wet ? FlowFx.WATER : G.C(hex));   // 조각(Fx.Burst) 색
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


        /// 바닥에 눕힌 별(박차고 나간 자리)
        public static void GroundStar(Vector3 at, float size, float dur)
        {
            var it = Draw(IMPACT, new Vector3(at.x, 0.07f, at.z), size, dur, Fx.C_WHITE, T(B1), T(B2), -1);
            it.m.SetVector("_P", new Vector4(9, 0, 0, 0)); Flat(it);
        }

        /// 바닥에 퍼지는 충격 고리(바깥 = 반지름 r). 색 하나만 받아 어울리는 짙은 색을 골라 3단으로. 부르는 쪽 색 그대로(핏빛으로 안 바꿈).
        public static void GroundRing(Vector3 at, Color c, float r)
        {
            c.a = 1f;
            Color.RGBToHSV(c, out float h, out float s, out float v);
            Color main = c, deep;
            if (s < 0.2f) { main = T("dcd6ff"); deep = T("9a90ee"); }                         // 흰 고리
            else deep = Color.HSVToRGB(Mathf.Repeat(h + (h > 0.05f && h < 0.2f ? -0.07f : h > 0.4f && h < 0.65f ? 0.09f : -0.03f), 1f), Mathf.Clamp01(s * 1.2f + 0.15f), v * 0.88f);
            var it = Foe(SHOCK, at, r / 0.95f, 0.42f, Fx.C_WHITE, main, deep, -2);
            it.t.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
        }

        // ───────── 풍압(사용자 2026-12-23): 칼을 휘두르면 바닥을 쓸고 지나가는 연기 물결. 참고 영상을 프레임 단위로 재서 맞춤:
        // 칼보다 조금 늦게 가는 선으로 시작 → 머리 쪽이 솟으며 굵어짐 → 칼이 멈춘 뒤에도 조금 더 밀려감 → 구멍이 뚫리며 갈래로 끊김.
        // 칼 궤적보다 2배쯤 오래 남음. 평타 = 낮고 가는 물결, 강화 = 크게 솟는 물결 + 뭉게구름, 한 바퀴 = 몸 둘레를 다 두르는 물결 + 뭉게구름.

        const string W1 = "ffffff", W2 = "b3bcec";   // 연기 · 옅은 그늘
        const float WIND_Y = 0.03f, WIND_LAG = 0.24f;

        /// 연기 두 색을 넣음. 피로 물든 뒤에도 흰 연기 그대로(사용자 2026-12-23): Draw가 입힌 핏빛을 덮어씀.
        static Item Smoky(Item it)
        {
            it.m.SetColor("_C0", T(W1)); it.m.SetColor("_C1", T(W1)); it.m.SetColor("_C2", T(W2));
            return it;
        }

        static Item WaveAt(float pw, Vector3 pos, float r, float halfW, float high, float dur, float lumps, float delay = 0f)
        {
            var it = Smoky(Draw(GUST, pos, 1f, dur, Fx.C_WHITE, Fx.C_WHITE, Fx.C_WHITE, -3, delay));
            it.width = pw;
            it.m.SetVector("_Q", new Vector4(r, halfW, high, lumps));
            return it;
        }

        /// 곧은 바람(찌르기 · 물기 돌진): a → b. 몸 쪽은 뾰족하고 끝은 몽글하게 솟는 연기 둔덕 + 옆에 작은 줄기 하나(돌진은 양옆으로 갈라짐)
        public static void WindLine(Vector3 a, Vector3 b, float halfW, bool dust)
        {
            a.y = b.y = WIND_Y;
            var d = b - a; float len = d.magnitude;
            if (len < 0.3f) return;
            var side = Vector3.Cross(Vector3.up, d / len);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f, k = i == 0 || dust ? 1f : 0.55f;
                var it = WaveAt(1f, a + d * (i == 0 ? 0f : 0.2f) + side * s * halfW * 0.8f, 0f, 0.36f * k, 0.5f * k, dust ? 0.7f : 0.62f, 3f + len * 1.4f, i * 0.03f);
                it.t.rotation = Quaternion.LookRotation(d / len + side * s * (dust ? 0.08f : 0.16f), Vector3.up);
                it.t.localScale = new Vector3(-s, 1f, 1f);   // 위쪽이 바깥으로 쏠리게
                it.m.SetVector("_P", new Vector4(1f, len * (i == 0 ? 1f : 0.8f), 0f, 1f));
            }
            if (!dust) return;
            for (int i = 0; i < 6; i++) Dust(Vector3.Lerp(a, b, 0.3f + 0.13f * i) + side * (i % 2 == 0 ? halfW : -halfW), side * (i % 2 == 0 ? 1f : -1f), 0.3f);
        }

        /// 바닥에서 밀려나는 작은 뭉게구름(연기와 같은 두 색, 테두리 없음)
        static void Dust(Vector3 at, Vector3 dir, float size)
        {
            size *= Random.Range(0.8f, 1.2f);
            at.y = size * 0.6f;
            var it = Smoky(Draw(PUFF, at, size, Random.Range(0.45f, 0.6f), Fx.C_WHITE, Fx.C_WHITE, Fx.C_WHITE, -4));
            it.m.SetFloat("_ZT", 4f); it.m.SetFloat("_InkW", 0f);
            it.vel = dir * Random.Range(1.8f, 3f) + Vector3.up * 0.3f;
        }

        /// 소닉 링: 대쉬로 튀어 나갈 때 하나. 몸이 뚫고 나간 고리가 등 뒤에서 뒤처졌다가 쫓아오며 퍼지다 끊김(사용자 2026-12-23).
        public static void SonicRing(Transform body, Vector3 dir)
        {
            var up = Vector3.up * 0.9f;   // 다 퍼져도 바닥에 잘리지 않는 높이 · 크기
            var it = Draw(SONIC, body.position + up, 0.98f, 0.4f, Fx.C_WHITE, T("a8ecff"), T("4a9bff"), 1);
            it.follow = body; it.off = up - dir * 0.7f; it.lag = 15f;
            var cam = Camera.main;   // 옆으로 달려도 줄이 아니라 고리로 보이게 축을 카메라 쪽으로 살짝 기울임
            var view = cam ? (cam.transform.position - it.t.position).normalized : dir;
            if (Vector3.Dot(view, dir) < 0f) view = -view;
            it.t.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.RotateTowards(dir, view, Mathf.Max(Vector3.Angle(dir, view) - 50f, 0f) * Mathf.Deg2Rad, 0f));
        }

        /// 물창이 뚫고 지나간 물 고리
        internal static void WaterRing(Vector3 at, Vector3 dir, float size, float delay)
        {
            var it = Draw(SONIC, at, size, 0.4f, Fx.C_WHITE, FlowFx.WATER, FlowFx.DEEP, 1, delay);
            it.t.rotation = Quaternion.FromToRotation(Vector3.up, dir);
        }

        /// 물보라 한 덩이(화면을 봄)
        internal static void WaterBurst(Vector3 at, float size, float dur, float delay) =>
            Draw(SPLASH, Near(at, 0.4f), size, dur, Fx.C_WHITE, FlowFx.WATER, FlowFx.DEEP, 1, delay).m.SetVector("_P", new Vector4(11, 0, 0, 0));

        /// 바닥을 따라 번지는 땅울림(반지름 r까지)
        public static void GroundWave(Vector3 at, float r)
        {
            GroundRing(new Vector3(at.x, 0.06f, at.z), T(B1), r);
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

        internal static void StreakTo(Item it, Vector3 a, Vector3 b, float halfW, float lift = 0.6f)
        {
            it.held = 0.3f;
            var d = b - a; float len = Mathf.Max(d.magnitude, 0.05f); d /= len;
            var mid = (a + b) * 0.5f;
            var cam = Camera.main;
            var view = cam ? (cam.transform.position - mid).normalized : Vector3.up;
            float open = Mathf.Clamp01(Vector3.Dot(-d, G.Flat(view).normalized));   // 앞으로 달리면 꼬리가 카메라 쪽 → 몸을 가리지 않게 가늘고 낮게
            float w = halfW * (1f - 0.45f * open);
            it.t.SetPositionAndRotation(mid + Vector3.up * lift * (1f - 0.58f * open), Quaternion.LookRotation(d, view));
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

        // ───────── 적(2단계). 신호 색을 따르고, 피로 물든 뒤에도 핏빛으로 바뀌지 않음(raw).

        static bool raw;
        static Item Foe(int shape, Vector3 pos, float size, float dur, Color core, Color main, Color deep, int layer = 0, float delay = 0f)
        {
            raw = true;
            try { return Draw(shape, pos, size, dur, core, main, deep, layer, delay); }
            finally { raw = false; }
        }
        const string ER1 = "ff4a5e", ER2 = "e01848", EY1 = "ffd23a", EY2 = "ff7a12";   // 적 빨강(산호 → 진홍) · 노랑(노랑 → 주황)

        /// 적 베기: 위에서 비스듬히 내려긋는 초승달. dir 1 = 오른쪽 위 → 왼쪽 아래.
        /// 보라 던전에서 묻히지 않게 비슷한 계열을 겹침(사용자 2026-12-23): 바깥 산호빨강 + 가운데 주황 · 노랑 + 안쪽 분홍, 녹타(big)는 안쪽이 밝은 보라.
        public static void EnemySlash(Vector3 pos, float yaw, float dir, float radius, bool big, bool yellow)
        {
            float dur = big ? 0.36f : 0.32f;
            var a = Foe(SLASH, pos, radius * 1.1f, dur, Fx.C_WHITE, T(yellow ? EY1 : ER1) * 1.3f, T(yellow ? EY2 : ER2) * 1.15f, 3);
            var b = Foe(SLASH, pos, radius * 0.9f, dur + 0.03f, T("fff6c8"), T(yellow ? "fff07a" : "ffb52e") * 1.25f, T(yellow ? "ffb01f" : "ff6a1f") * 1.15f, 2);
            var c = Foe(SLASH, pos, radius * 0.7f, dur + 0.06f, T(big ? "f6e4ff" : "ffe3ee"), T(big ? "c98bff" : yellow ? "ff9a3a" : "ff8ab4") * 1.2f, T(big ? "8a3dff" : yellow ? "f0501f" : "f0307a"), 1);
            a.width = big ? 0.4f : 0.46f; b.width = 0.36f; c.width = 0.34f;
            float roll = dir > 0f ? -142f : -38f;
            var rot = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, roll);
            float end = Mathf.Min(1.35f, Mathf.Asin(Mathf.Clamp01(pos.y / (radius * Mathf.Abs(Mathf.Sin(roll * Mathf.Deg2Rad))))) + 0.1f);   // 바닥에 닿는 곳까지
            Tw.Run(null, 0.07f, k =>
            {
                float h = Mathf.Lerp(-1.25f, end, k);
                Set(a, pos, rot, 1f, h, h + 1.45f);
                Set(b, pos, rot, 1f, h - 0.14f, Mathf.Max(h + 1.3f, 0.1f));
                Set(c, pos, rot, 1f, h - 0.3f, Mathf.Max(h + 1.1f, 0.1f));
            }, () =>
            {
                a.held = b.held = c.held = 0f;
                var tip = pos + rot * new Vector3(Mathf.Sin(end), 0f, Mathf.Cos(end)) * radius;   // 칼끝이 멈춘 자리에서 불꽃
                Fx.Burst(tip, T(yellow ? "ffd23a" : "ffb52e"), big ? 9 : 6, 6f, 0.07f, 0.35f);
            });
        }

        /// 적 회전베기: 노랑 · 주황 두 겹이 한 바퀴 돌고 바닥에 별이 찍힘
        public static void EnemySpin(Vector3 pos, float yaw, float radius)
        {
            var a = Foe(SLASH, pos, radius * 1.08f, 0.4f, Fx.C_WHITE, T(EY1) * 1.3f, T(EY2) * 1.15f, 2);
            var b = Foe(SLASH, pos, radius * 0.78f, 0.42f, T("fff0c0"), T("ffa02a") * 1.2f, T("ff4a2e"), 1);
            a.width = 0.4f; b.width = 0.4f;
            var rot = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
            Tw.Run(null, 0.2f, k =>
            {
                float h = 6.2f * k;
                Set(a, pos, rot, -1f, h, Mathf.Clamp(h, 0.1f, 5.2f));
                Set(b, pos - Vector3.up * 0.1f, rot, -1f, h - 0.4f, Mathf.Clamp(h - 0.4f, 0.1f, 4.8f));
            }, () => a.held = b.held = 0f);
            var s = Foe(IMPACT, new Vector3(pos.x, 0.07f, pos.z), radius * 0.85f, 0.42f, Fx.C_WHITE, T(EY1) * 1.25f, T(EY2), -1);
            s.m.SetVector("_P", new Vector4(11, 0, 0, 0)); Flat(s);
        }

        /// 화살 · 단검이 부딪혀 사라짐
        public static void EnemyPop(Vector3 pos, float size, bool yellow)
        {
            Foe(IMPACT, Near(pos, 0.2f), size, 0.28f, G.C("fff4ec"), T(yellow ? EY1 : ER1), T(yellow ? EY2 : ER2), 1).m.SetVector("_P", new Vector4(7, 0, 0, 0));
            Fx.Burst(pos, T(yellow ? EY1 : ER1), 5, 4f, 0.05f, 0.3f);
        }

        /// 날아가는 것(화살 · 단검) 뒤의 궤적. 매 프레임 부르고, 다 쓰면 Drop.
        internal static void FlyTrail(ref Item it, Vector3 pos, Vector3 dir, float len, float halfW, Color main, Color deep)
        {
            if (it == null || it.held <= 0f) it = Foe(STREAK, pos, halfW, 0.16f, G.C("fff4ec"), main, deep, -2);
            it.m.SetColor("_C1", main); it.m.SetColor("_C2", deep);
            StreakTo(it, pos - dir * len, pos, halfW, 0f);
        }

        /// 쌍칼 고블린 X자 검기: 진행 방향을 마주 보는 초승달 두 개가 엇갈려 돎
        internal static void CrossWave(ref Item a, ref Item b, Vector3 pos, Vector3 dir, float spin, float half, bool blue)
        {
            if (a == null || a.held <= 0f) a = Cross(half, 0.16f, blue, 1);
            if (b == null || b.held <= 0f) b = Cross(half, 0.16f, blue, 1);
            PutCross(a, pos, dir, spin + 0.785f, half); PutCross(b, pos, dir, spin - 0.785f, half);
            a.held = b.held = 0.2f;
        }
        internal static void CrossGhost(Vector3 pos, Vector3 dir, float spin, float half, bool blue)
        {
            foreach (float s in new[] { 0.785f, -0.785f }) PutCross(Cross(half, 0.2f, blue, -1), pos, dir, spin + s, half);
        }
        static Item Cross(float half, float dur, bool blue, int layer)
        {
            var it = Foe(MOON, Vector3.zero, half, dur, layer > 0 ? Fx.C_WHITE : T(blue ? B1 : EY1), T(blue ? B1 : EY1), T(blue ? B2 : EY2), layer);
            it.m.SetVector("_P", new Vector4(0.3f, layer > 0 ? 0.34f : 0.2f, 0, 0));
            return it;
        }
        static void PutCross(Item it, Vector3 pos, Vector3 dir, float ang, float half)
        {
            it.t.SetPositionAndRotation(pos, Quaternion.LookRotation(Quaternion.AngleAxis(ang * Mathf.Rad2Deg, dir) * Vector3.up, -dir));
            it.t.localScale = Vector3.one * half;
        }

        /// 만화 연기: 몽실한 덩어리 몇 개가 밖으로 밀려 나가며 구멍 나 사라짐
        public static void Smoke(Vector3 pos, float size, Color main, Color deep)
        {
            int n = size > 1.3f ? 7 : 5;
            float a0 = Random.value * 6.28f;
            for (int i = 0; i < n; i++)
            {
                float a = a0 + i * 6.283f / n;
                var cam = Camera.main;
                var d = cam ? cam.transform.right * Mathf.Cos(a) + cam.transform.up * Mathf.Sin(a) * 0.8f : new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                var it = Foe(PUFF, pos + d * size * 0.25f, size * Random.Range(0.42f, 0.62f), Random.Range(0.36f, 0.52f), Color.Lerp(main, Color.white, 0.55f), main, deep, -4);
                it.m.SetFloat("_ZT", 4f);
                it.vel = d * size * Random.Range(2.2f, 3.4f);
            }
        }

        /// 녹타 포효: 보라 집중선 + 퍼지는 고리 두 겹
        public static void Roar(Vector3 pos)
        {
            Foe(FOCUS, pos, 6f, 0.55f, Fx.C_WHITE, T("a05cff"), T("ff6fb0"), -3);
            Foe(RING, pos, 3.6f, 0.5f, T("f0dcff"), T("a05cff"), T("4a1f9a"), -1);
            Foe(RING, pos, 2.4f, 0.5f, Fx.C_WHITE, T("ff9ade"), T("a05cff"), 0, 0.12f);
        }

        /// 보스가 낸 바닥 균열(2스테이지): 메아리의 파란 균열과 헷갈리지 않게 호박색 → 갈색
        public static void FoeCrack(Vector3 at, float size, float dur)
        {
            var it = Foe(CRACK, new Vector3(at.x, 0.045f + Random.value * 0.01f, at.z), size, dur, T("fff0c8"), T("f09a3c"), T("7a3c14"));
            it.t.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
        }

        /// 2스테이지 포효(세트 · 라메스): 같은 모양, 색만 다르게
        public static void Roar(Vector3 pos, Color main, Color deep)
        {
            Foe(FOCUS, pos, 6f, 0.55f, Fx.C_WHITE, main, deep, -3);
            Foe(RING, pos, 3.6f, 0.5f, Fx.C_WHITE, main, deep, -1);
            Foe(RING, pos, 2.4f, 0.5f, Fx.C_WHITE, main, deep, 0, 0.12f);
        }

        static Vector3 cueA, cueB; static float cueTA = -9f, cueTB = -9f;   // 가장 최근 신호 둘
        /// 이 자리에 신호가 떠 있는지(플레이어 이펙트가 신호 위에 겹치지 않게)
        public static bool CueNear(Vector3 at, float r) => Time.time - cueTA < 0.5f && G.Flat(cueA - at).magnitude < r || Time.time - cueTB < 0.5f && G.Flat(cueB - at).magnitude < r;

        /// 신호 섬광: 잉크 테두리 네 갈래 빛 + 별 + 고리(신호 색) 뒤로 같은 색 빛이 번짐. 어두운 색은 섞지 않음(사용자 2026-12-23: 더 밝게)
        public static void Cue(Vector3 pos, Color c, float k, bool soft = false)
        {
            cueB = cueA; cueTB = cueTA; cueA = pos; cueTA = Time.time;
            var hi = Color.Lerp(c, Color.white, 0.35f) * 1.35f; var mid = c * 1.3f; float g = soft ? 0.72f : 1f; hi *= g; mid *= g;   // soft = 돌아오는 룬(적의 신호보다 덜 눈에 띄게)
            k *= 1.3f;
            Fx.Flare(pos, soft ? c * 0.5f : c, 3.4f * k);   // 번지는 빛 + 둘레를 비추는 조명
            Foe(RING, pos, 1.5f * k, 0.4f, Fx.C_WHITE, hi, mid, 598);
            Foe(IMPACT, pos, 0.95f * k, 0.36f, Fx.C_WHITE, hi, mid, 599).m.SetVector("_P", new Vector4(8, 0, 0, 0));
            Foe(GLINT, pos, 2.2f * k, 0.46f, Fx.C_WHITE * (1.5f * g), Color.Lerp(c, Color.white, 0.6f) * (1.4f * g), mid, 600);
        }

        internal static Mesh Plane => Quad();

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

        public class Trail { internal Item a, b, wind; internal float yaw, reach, start, head, sign, lagB; internal bool open; internal int kind; }

        /// kind 0 = 평타, 1 = 강화 평타, 2 = 한 바퀴(회전베기 · 돌려베기), 3 = 유수검 흘려베기. dir = Player.atkDir(1 = 오른쪽 → 왼쪽).
        /// local = 지금 칼끝 각도(몸 앞 = 0, 오른쪽 = +).
        public static Trail Begin(int kind, Vector3 pos, float yaw, float radius, float dir, float local)
        {
            var tr = new Trail { sign = -dir, open = true, kind = kind };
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
            else if (kind == 3)   // 유수검 흘려베기: 청록 물결 + 안쪽 옅은 물결
            {
                tr.a = Draw(WAVE, pos, radius * 1.2f, 0.34f, Fx.C_WHITE, FlowFx.WATER, FlowFx.DEEP, 1);
                tr.b = Draw(WAVE, pos, radius * 0.84f, 0.38f, FlowFx.PALE, G.C("8ff2e6"), FlowFx.WATER, 0);
                tr.a.width = 0.42f; tr.b.width = 0.3f; tr.lagB = 0.34f;
            }
            else
            {
                tr.a = Draw(SLASH, pos, radius * 1.05f, 0.2f, Fx.C_WHITE, T(R1), T(R2), 1);
                tr.a.width = 0.4f;
            }
            tr.reach = radius;
            tr.wind = kind == 0 || kind == 3 ? WaveAt(0f, pos, radius, 0.22f, 0.26f, 0.4f, 12f) : kind == 1 ? WaveAt(1f, pos, radius, 0.42f, 0.58f, 0.6f, 14f) : WaveAt(2f, pos, radius, 0.46f, 0.66f, 0.7f, 26f);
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
            var rot = Quaternion.Euler(kind == 2 ? 0f : kind == 3 ? 1f : 4f, yaw * Mathf.Rad2Deg, kind == 2 ? 0f : (kind == 3 ? -5f : -11f) * tr.sign);   // 흘려베기는 넓어서 덜 기울임(끝이 바닥에 묻히지 않게)
            Set(tr.a, pos, rot, tr.sign, tr.head, Mathf.Min(swept + 0.15f, kind == 2 ? 5.2f : 2.9f));
            tr.yaw = yaw;
            if (kind == 3 && Time.deltaTime > 0f)   // 칼끝에서 흩날리는 물방울
            {
                float a = yaw + tr.head * tr.sign;
                var o = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                for (int i = 0; i < 2; i++) FlowFx.Drip(pos + o * tr.reach * Random.Range(0.7f, 1f), o * 3f + new Vector3(o.z, 0f, -o.x) * tr.sign * 5f + Vector3.up * Random.Range(1f, 3f), i == 0 ? FlowFx.WATER : FlowFx.PALE, Random.Range(0.06f, 0.12f));
            }
            Set(tr.wind, new Vector3(pos.x, WIND_Y, pos.z), Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f), tr.sign, tr.head - WIND_LAG, Mathf.Clamp(swept - WIND_LAG, 0.05f, kind == 2 ? 5.7f : kind == 1 ? 3.3f : 2.4f));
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
            tr.wind.held = 0f;
            float swept = Mathf.Min(tr.head - tr.start, 5.6f);
            int n = swept < 0.5f ? 0 : tr.kind == 2 ? 9 : tr.kind == 1 ? 5 : 0;   // 먼지구름: 바람이 지나간 바깥쪽에서 밀려남
            for (int i = 0; i < n; i++)
            {
                float a = tr.yaw + (tr.head - swept * (tr.kind == 2 ? i / (float)n : 0.12f * i)) * tr.sign;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                Dust(tr.wind.t.position + d * tr.reach * 1.2f, d, 0.36f);
            }
            if (tr.b != null) tr.b.held = 0f;
        }

        /// 게임을 켤 때 한 번: 자주 쓰는 만큼 미리 만들고 아주 작게 한 번 그려, 첫 타격 때 프레임이 튀지 않게
        public static void Prewarm()
        {
            if (I.free.Count + I.live.Count >= 28) return;
            var cam = Camera.main;
            var at = cam ? cam.transform.position + cam.transform.forward * 3f : Vector3.zero;
            for (int i = 0; i < 28; i++) Draw(i % 18, at, 0.001f, 0.05f, Color.black, Color.black, Color.black);
        }
    }
}
