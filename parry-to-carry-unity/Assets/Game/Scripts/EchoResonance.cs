using UnityEngine;

namespace Ptc
{
    /// 메아리 「공명파」의 모습과, 대형 적(녹타 · 세트 · 라메스)에게 새기는 울림(사용자 2026-12-28).
    /// - 공명파: 얇은 돔 충격파가 한순간에 터져 퍼지고(메아리처럼 세 겹), 빛살과 먼지가 바깥으로 뻗고, 지나간 바닥이 갈라짐. 일반 충격파(납작한 고리 셋)와 다른 그림 · 소리. (처음 만든 「솟구치는 벽」은 파도 같다고 해서 바꿈)
    /// - 울림: 공명파마다 대형 적의 몸에 톱니 고리가 하나씩 새겨짐(최대 3). 라메스처럼 닿지 않는 거신에게도 땅을 타고 가서 새겨짐.
    ///   강화 평타 · 회전베기를 맞히면 모두 터짐(하나 45 · 둘 100 · 셋 170). 라메스는 평타만 맞혀도 터짐(때릴 틈이 짧아서).
    public static partial class Echo
    {
        public const int MARK_MAX = 3;
        public static int MarkDmg(int n) => n <= 0 ? 0 : n == 1 ? 45 : n == 2 ? 100 : 170;

        static void ResonanceFx(Vector3 c, float r)
        {
            EchoWall.Raise(c, r, 0f, 1f);
            EchoWall.Raise(c, r * 0.8f, 0.09f, 0.6f);    // 뒤따르는 메아리 두 겹
            EchoWall.Raise(c, r * 0.58f, 0.18f, 0.4f);
            for (int i = 0; i < 34; i++)   // 바닥을 스치며 바깥으로 뻗는 빛살
            {
                float a = (i + Random.value * 0.7f) / 34f * Mathf.PI * 2f, k0 = Random.Range(0.2f, 0.35f), k1 = Random.Range(0.6f, 1f);
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var y = Vector3.up * Random.Range(0.1f, 0.35f);
                Tw.Run(M, 0.01f, null, () => CartoonFx.Streak(c + d * r * k0 + y, c + d * r * k1 + y, Random.Range(0.1f, 0.3f), Random.Range(0.26f, 0.42f), false), EchoWall.HOLD + 0.03f, true);
            }
            for (int i = 0; i < 12; i++)   // 앞선에 밀려나는 먼지
            {
                float a = (i + Random.value * 0.5f) / 12f * Mathf.PI * 2f; var at = c + new Vector3(Mathf.Cos(a), 0.05f, Mathf.Sin(a)) * r * 0.86f;
                Tw.Run(M, 0.01f, null, () => CartoonFx.Smoke(at + Vector3.up * 0.3f, 0.9f, Fx.C_WHITE, G.C("b3bcec")), EchoWall.HOLD + EchoWall.GROW * 0.55f, true);
            }
            CartoonFx.Crack(c, 3.4f, 1.1f);
            for (int i = 0; i < 9; i++)
            {
                float a = (i + Random.value * 0.6f) / 9f * Mathf.PI * 2f, k = i % 3 == 0 ? 0.8f : i % 3 == 1 ? 0.55f : 0.32f;
                var at = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r * k;
                Tw.Run(M, 0.01f, null, () => { CartoonFx.Crack(at, Random.Range(1.6f, 2.4f), 0.8f); LinFx.QuakeRock(at); }, EchoWall.HOLD + EchoWall.GROW * k * 0.4f, true);   // 벽이 지나간 자리
            }
            Sfx.Play("reso", 1f, 2f);
            M.Hitstop(0.14f);
            M.AddShake(0.7f); M.FovKick(0.9f);
        }

        /// 공명파가 대형 적에게 울림을 새김. 닿지 않는 거신은 거리와 상관없이 땅을 타고 감. 연출 중에는 안 새김.
        static void Mark(Vector3 c, float r)
        {
            foreach (var e in M.enemies)
            {
                if (!(e is BigFoe b) || b.dead || b.InBarrage || b.ArmorNow == "hyper") continue;
                var to = G.Flat(b.transform.position - c);
                if (!b.OutOfReach && to.magnitude > r + b.radius) continue;
                float wait = EchoWall.HOLD + 0.1f;
                if (to.magnitude > 5f)
                {
                    int n = Mathf.Clamp(Mathf.RoundToInt(to.magnitude / 2.6f), 2, 9);
                    for (int i = 1; i <= n; i++)
                    {
                        var at = c + to * (i / (float)n); float s = 1.2f + i * 0.25f;
                        Tw.Run(M, 0.01f, null, () => { CartoonFx.Crack(at, s * 1.3f, 0.9f); LinFx.QuakeRock(at); }, EchoWall.HOLD + i * 0.045f, true);
                    }
                    wait += n * 0.045f;
                }
                Tw.Run(M, 0.01f, null, () =>
                {
                    if (b == null || b.dead) return;
                    b.echoMark = Mathf.Min(b.echoMark + 1, MARK_MAX);
                    M.stats["echo_mark"]++;
                    EchoMarks.On(b);
                    b.Echoed(0.35f);
                    CartoonFx.Star(b.MarkPos, b.MarkSize * 0.7f, 0.3f, 10, Fx.C_WHITE, COL, G.C("2f6bff"));
                    Sfx.Play("reso", 1.7f, -7f);
                    if (M.botOn) Debug.Log($"PTC_ECHO mark={b.echoMark} on {b.GetType().Name}");
                }, wait, true);
            }
        }

        /// 플레이어가 칼로 때림: 울림이 새겨진 대형 적이면 한꺼번에 터뜨림. 막히면(체력이 안 깎이면) 울림은 그대로.
        public static void OnStrike(Enemy e, Vector3 dir, bool heavy)
        {
            if (!On || !(e is BigFoe b) || b.echoMark <= 0 || b.dead || b.ArmorNow == "hyper" || (!heavy && !b.EasyMark)) return;
            int n = b.echoMark, dmg = MarkDmg(n), h = b.hp;
            Enemy.EchoHit = true; Enemy.PopTint = COL; Enemy.PopSize = 1.2f + 0.25f * n;
            try { b.TakeDamage(dmg, dir, false); }
            finally { Enemy.EchoHit = false; Enemy.PopTint = null; Enemy.PopSize = 0f; }
            if (b.hp >= h) return;
            b.echoMark = 0;
            M.stats["echo_pop"]++; M.stats["echo_pop_dmg"] += h - b.hp;
            var hit = b.AimPoint; float sz = b.MarkSize;
            for (int i = 0; i < n; i++)
            {
                int k = i;
                Tw.Run(M, 0.01f, null, () =>
                {
                    if (b == null) return;
                    var at = k == 0 ? hit : b.MarkPos; float s = k == 0 ? 2.6f : sz * (0.8f + 0.25f * k);
                    CartoonFx.Star(at, s, 0.36f, 12, Fx.C_WHITE, COL_LIGHT, COL);
                    CartoonFx.Halo(at, s * 1.25f, 0.42f, Fx.C_WHITE, COL, G.C("4a2be0"), 1, 0.04f);
                    Fx.Burst(at, COL, 16, 5f + s, 0.08f, 0.5f);
                    Sfx.Play("reso", 1.15f + 0.2f * k, -1f + k);
                    M.AddShake(0.3f + 0.12f * k);
                }, k * 0.09f, true);
            }
            b.Echoed(0.5f + 0.2f * n);
            CartoonFx.Focus(hit, 3.6f + n * 0.6f);
            M.Hitstop(0.1f + 0.04f * n); M.FovKick(0.5f + 0.2f * n);
            if (M.botOn) Debug.Log($"PTC_ECHO pop marks={n} dmg={h - b.hp} on {b.GetType().Name}");
        }
    }

    /// 충격파 돔 한 겹: 터지는 순간 거의 다 퍼지고(처음 0.1초에 절반) 끝에서 느려지며 앞선이 가늘어지다 사라짐. 히트스톱 중에도 움직임.
    public class EchoWall : MonoBehaviour
    {
        public const float HOLD = 0.04f, GROW = 0.5f, FADE = 0.26f;
        [System.NonSerialized] static Mesh mesh;
        Material m;
        float r, t, thick;

        /// thick = 앞선 굵기 · 진하기(1 = 첫 겹)
        public static void Raise(Vector3 c, float r, float delay, float thick)
        {
            var w = new GameObject("echoWall").AddComponent<EchoWall>();
            w.transform.position = new Vector3(c.x, 0.02f, c.z);
            w.r = r; w.t = -delay; w.thick = thick;
            w.m = new Material(Toon.EchoWallShader);
            w.m.SetFloat("_Seed", Random.value);
            w.gameObject.AddComponent<MeshFilter>().sharedMesh = Dome();
            var mr = w.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = w.m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            w.Step(0f);
        }

        void Update() => Step(Mathf.Min(Time.unscaledDeltaTime, 0.05f));

        void Step(float dt)
        {
            t += dt;
            float k = Mathf.Clamp01((t - HOLD) / GROW), o = Mathf.Clamp01((t - HOLD - GROW + 0.14f) / FADE), e = 1f - Mathf.Pow(1f - k, 3.2f);
            float R = Mathf.Lerp(0.9f, r, e);
            m.SetFloat("_R", R);
            m.SetFloat("_H", Mathf.Max(R * Mathf.Lerp(1f, 0.16f, Mathf.Clamp01(e * 1.15f)), 1.5f * thick));      // 공처럼 터져 납작하게 퍼짐
            m.SetFloat("_Air", (thick >= 1f ? 1f : 0.15f) * (1f - Mathf.Clamp01((e - 0.35f) / 0.5f)));   // 뒤따르는 겹은 앞선만
            m.SetFloat("_K", thick * Mathf.Lerp(1f, 0.75f, k) * (1f - 0.7f * o));
            m.SetFloat("_Fade", t < 0f ? 0f : (0.4f + 0.6f * thick) * (1f - o));
            if (o >= 1f) Destroy(gameObject);
        }

        void OnDestroy() { if (m) Destroy(m); }

        static Mesh Dome()
        {
            if (mesh) return mesh;
            const int N = 96, V = 20;
            var v = new System.Collections.Generic.List<Vector3>(); var q = new System.Collections.Generic.List<int>();
            for (int i = 0; i <= N; i++)
                for (int j = 0; j <= V; j++)
                {
                    float a = i * Mathf.PI * 2f / N, b = j * Mathf.PI * 0.5f / V;
                    v.Add(new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b)));
                    if (i == N || j == V) continue;
                    int s = i * (V + 1) + j;
                    q.AddRange(new[] { s, s + 1, s + V + 1, s + 1, s + V + 2, s + V + 1 });
                }
            mesh = new Mesh { name = "echoDome" };
            mesh.SetVertices(v); mesh.SetTriangles(q, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 40f);   // 셰이더가 키우므로 넉넉하게
            return mesh;
        }
    }

    /// 대형 적의 몸에 새겨진 울림: 화면을 보는 톱니 고리가 겹겹이(새긴 수만큼) 천천히 돌며 고동침. 다 터지거나 적이 쓰러지면 사라짐.
    public class EchoMarks : MonoBehaviour
    {
        BigFoe foe;
        readonly Transform[] ring = new Transform[Echo.MARK_MAX];
        readonly float[] k = new float[Echo.MARK_MAX];
        Material m;
        Mesh mesh;

        public static void On(BigFoe b)
        {
            foreach (var o in FindObjectsByType<EchoMarks>()) if (o.foe == b) return;
            var g = new GameObject("echoMarks").AddComponent<EchoMarks>();
            g.foe = b;
            g.m = Fx.InkMat(Echo.COL, false);
            g.mesh = LinFx.JagRing(4f, 1.15f);
            for (int i = 0; i < Echo.MARK_MAX; i++) { g.ring[i] = Toon.AddMat(g.transform, g.mesh, g.m, Vector3.zero, false).transform; g.ring[i].localScale = Vector3.zero; }
        }

        void LateUpdate()
        {
            if (foe == null || foe.dead || foe.echoMark <= 0) { Destroy(gameObject); return; }
            var cam = Camera.main; if (!cam) return;
            var p = foe.MarkPos; transform.position = p;
            var face = Quaternion.FromToRotation(Vector3.up, (cam.transform.position - p).normalized);
            float T = Time.time;
            for (int i = 0; i < ring.Length; i++)
            {
                k[i] = Mathf.MoveTowards(k[i], i < foe.echoMark ? 1f : 0f, Time.deltaTime * 4f);
                float s = foe.MarkSize * (0.45f + 0.3f * i) / 4f * G.EaseOutBack(k[i]) * (1f + 0.05f * Mathf.Sin(T * 5f - i * 0.9f));
                ring[i].localScale = new Vector3(s, 1f, s);
                ring[i].rotation = face * Quaternion.Euler(0f, T * (i % 2 == 0 ? 22f : -16f) + i * 40f, 0f);
            }
            m.SetColor("_BaseColor", G.A(Echo.COL, foe.echoMark >= Echo.MARK_MAX ? 0.85f + 0.15f * Mathf.Sin(T * 9f) : 0.95f));
        }

        void OnDestroy() { if (m) Destroy(m); if (mesh) Destroy(mesh); }
    }
}
