using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 녹타의 그림자 단검비 한 번(단검 고리 하나). Godot 판 dagger_rain.gd의 규칙과 숫자.
    /// 1) 플레이어 몸통 높이에 단검들이 하나씩 나타나 둥글게 둘러싸고 몸통을 겨눔. 고리는 끝까지 플레이어를 따라다님
    ///    → 달리기만 해서는 못 피하고, 타이밍으로만 파훼.
    /// 2) 첫 단검이 닿기 0.42초 전: 섬광, 단검들이 뒤로 살짝 물러나 떨림.
    /// 3) 단검들이 고리를 따라 아주 짧은 간격으로 차례차례 몸통으로 날아듦.
    /// 첫 단검이 닿는 순간 한 번에 판정:
    ///   yellow(일반 단검비) = 회피(구르기 무적)로 피하거나, 회심의 방패 + 차징 패링
    ///   red(연속 단검비의 한 고리) = 패링(차징 패링 포함)하면 남은 단검이 전부 튕겨 나감
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class DaggerRain : MonoBehaviour
    {
        const int N = 14;               // 단검 수
        const float RING_R = 2.3f;      // 몸통 둘레 고리 반지름
        const float RING_H = 0.95f;     // 몸통 높이
        const float PULL_R = 0.7f;      // 찌를 준비: 바깥쪽으로 물러나는 거리
        const float WARN = Enemy.FLARE_LEAD;
        const float FLIGHT = 0.14f;     // 단검 하나가 날아오는 시간
        const float SPREAD = 0.3f;      // 첫 단검 ~ 마지막 단검이 닿는 시간 차
        const float APPEAR = 0.45f;     // 단검들이 하나씩 나타나는 시간

        public string kind = "yellow";
        public int layer;               // 연속 단검비의 두 번째 고리 = 1(조금 더 넓고 높게, 반대로 돎)
        public float hitAt = 1.2f;      // 첫 단검이 닿는 시각(생성 후 초)
        public Boss boss;
        public float t;
        public bool done, resolved, parried, hurtPlayer;
        bool locked;
        int landed;
        Vector3 target;
        float spin0;
        readonly List<Transform> daggers = new List<Transform>();
        readonly List<float> landAt = new List<float>();
        readonly List<Vector3> from = new List<Vector3>();
        readonly List<int> st = new List<int>();   // 0 고리, 1 날아감, 2 끝남
        Telegraph mark;

        static GameMain M => GameMain.I;

        public static DaggerRain Spawn(Boss b, string kind, float hitAt, int layer)
        {
            var r = new GameObject("daggerRain").AddComponent<DaggerRain>();
            r.boss = b; r.kind = kind; r.hitAt = hitAt; r.layer = layer;
            r.Init();
            M.rains.Add(r);
            return r;
        }

        void Init()
        {
            var pp = M.player.transform.position;
            target = new Vector3(pp.x, 0, pp.z);
            spin0 = Random.value * Mathf.PI * 2f;
            var col = kind == "red" ? Enemy.RED : Enemy.YELLOW;
            var bm = Toon.Mat(Color.Lerp(col, G.C("f4f0ff"), 0.55f), true, 1.4f, 0.015f);   // 한 고리는 날 재질 하나를 같이 씀
            for (int i = 0; i < N; i++)
            {
                var d = MakeDagger(transform, col, bm);
                d.localScale = Vector3.zero;
                daggers.Add(d);
                landAt.Add(hitAt + SPREAD * i / (N - 1));   // 고리를 따라 차례차례
                from.Add(Vector3.zero);
                st.Add(0);
            }
            mark = Telegraph.Make(Telegraph.Kind.Circle, col);
            Sfx.Play("vanish", kind == "red" ? 1.6f : 1.3f, -8f);
        }

        /// 단검 하나(칼끝이 로컬 +Z: transform.LookAt으로 겨눔)
        [System.NonSerialized] static Mesh mBlade, mGuard, mGrip, mPommel;
        [System.NonSerialized] static Material matGuard, matGrip, matPommel;

        public static Transform MakeDagger(Transform parent, Color col, Material blade = null)
        {
            var n = new GameObject("dagger").transform;
            n.SetParent(parent, false);
            if (!mBlade)
            {
                mBlade = Toon.Box(new Vector3(0.11f, 0.035f, 0.78f)); mGuard = Toon.Box(new Vector3(0.36f, 0.07f, 0.07f));
                mGrip = Toon.Cyl(0.035f, 0.035f, 0.26f, 6); mPommel = Toon.Sphere(0.05f, 8);
                matGuard = Toon.Mat(G.C("2e2048"), true, 0f, 0.015f); matGrip = Toon.Mat(G.C("4a3570"), true, 0f, 0.015f); matPommel = Toon.Mat(G.C("ffcf4a"), false, 0.8f);
            }
            var bm = blade ? blade : Toon.Mat(Color.Lerp(col, G.C("f4f0ff"), 0.55f), true, 1.4f, 0.015f);
            Toon.AddMat(n, mBlade, bm, new Vector3(0, 0, 0.39f), false);
            Toon.AddMat(n, mGuard, matGuard, Vector3.zero, false);
            var grip = Toon.AddMat(n, mGrip, matGrip, new Vector3(0, 0, -0.14f), false);
            grip.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            Toon.AddMat(n, mPommel, matPommel, new Vector3(0, 0, -0.28f), false);
            return n;
        }

        /// 카메라 바로 앞(벽에 막혀 카메라가 당겨졌을 때)의 단검은 작게 줄여 화면을 가리지 않게
        public static float NearCam(Vector3 p)
        {
            var c = GameMain.I.cam.transform.position;
            return Mathf.Max(Mathf.Clamp01((Vector3.Distance(p, c) - 0.9f) / 1.2f), 0.02f);   // 0이 되면 처음 나타남으로 잘못 셈
        }

        public static void Point(Transform n, Vector3 at)
        {
            var d = at - n.position;
            if (d.magnitude < 0.05f) return;
            n.rotation = Quaternion.LookRotation(d, Mathf.Abs(d.normalized.y) < 0.95f ? Vector3.up : Vector3.forward);
        }

        Vector3 RingPos(int i, float pull)
        {
            float dir = layer == 1 ? -1f : 1f;
            float a = spin0 + Mathf.PI * 2f * i / N + t * 0.7f * dir;
            float r = RING_R + layer * 0.6f + PULL_R * pull;
            return target + new Vector3(Mathf.Cos(a) * r, RING_H + layer * 0.45f + Mathf.Sin(t * 6f + i) * 0.04f, Mathf.Sin(a) * r);
        }

        /// 첫 단검이 닿을 때까지 남은 시간(봇용). 판정이 끝났으면 무한대.
        public float TimeToHit => !resolved && t < hitAt ? hitAt - t : float.PositiveInfinity;

        void Update()
        {
            if (M.state != "play" || done) return;
            float dt = Time.deltaTime;
            t += dt;
            var p = M.player;
            var pp = p.transform.position;
            target = Vector3.Lerp(target, new Vector3(pp.x, 0, pp.z), G.Damp(14f, dt));   // 끝까지 따라감
            float warnT = hitAt - WARN;
            if (!locked && t >= warnT) Lock();
            float rr = RING_R + layer * 0.6f;
            if (mark)
            {
                if (locked) mark.Circle(target, rr, Mathf.Clamp01((t - warnT) / WARN), 0.85f);
                else mark.Circle(target, rr, 0f, 0.25f * Mathf.Clamp01(t / APPEAR));
            }
            float pull = locked ? Mathf.Pow(Mathf.Clamp01((t - warnT) / 0.18f), 0.4f) : 0f;   // 휙 물러남
            var aim = p.Chest;
            for (int i = 0; i < N; i++)
            {
                var d = daggers[i];
                if (st[i] == 0)
                {
                    d.localScale = Vector3.one * Mathf.Clamp01((t - APPEAR * i / N) / 0.12f);
                    var rp = RingPos(i, pull);
                    if (locked) rp += Random.insideUnitSphere * 0.03f * pull;   // 떨림
                    d.position = rp;
                    d.localScale *= NearCam(rp);
                    Point(d, aim);
                    if (t >= landAt[i] - FLIGHT)
                    {
                        st[i] = 1;
                        from[i] = rp;
                        if (i % 3 == 0) Sfx.Play("swoosh", Random.Range(1.4f, 1.7f), -12f);
                    }
                }
                else if (st[i] == 1)
                {
                    // 날아가는 중에도 몸통을 쫓음(칼끝이 몸통에 닿는 자리까지)
                    float k = Mathf.Clamp01((t - (landAt[i] - FLIGHT)) / FLIGHT);
                    var to = aim - (aim - from[i]).normalized * 0.55f;
                    d.position = Vector3.Lerp(from[i], to, k * k);   // 끝으로 갈수록 빨라짐
                    Point(d, aim);
                    if (k >= 1f) { st[i] = 2; Arrive(i); }
                }
            }
            if (t >= hitAt + SPREAD + 0.05f)
            {
                done = true;
                if (mark) { mark.Vanish(); mark = null; }
                Tw.Run(this, 0.5f, null, () => Destroy(gameObject));
            }
        }

        void Lock()
        {
            locked = true;
            if (boss) boss.Cue(M.player.Chest + Vector3.up * 1.3f, kind);
            Sfx.Play("swoosh", 0.7f, -4f);
        }

        /// 단검 하나가 몸통에 닿음. 첫 단검에서 판정, 나머지는 결과에 따라 튕기거나 지나감.
        void Arrive(int i)
        {
            var p = M.player;
            var d = daggers[i];
            landed++;
            if (!resolved)
            {
                resolved = true;
                var f = from[i];
                if (kind == "red") parried = p.TryParry(f);
                else
                {
                    parried = p.TryParry(f, true);   // 일반 단검비 = 강공격: 회심의 방패 + 차징 패링으로만
                    if (!parried && p.parryOn) M.DodgeOnlyWarn(p.Chest);
                }
                if (!parried && p.Hurt(f, 1)) hurtPlayer = true;
                if (M.botOn) Debug.Log($"PTC_RAIN kind={kind} layer={layer} parried={parried} hurt={hurtPlayer} dodge={p.dodgeT:0.00} parryOn={p.parryOn} cwin={p.cwinT:0.00}");
            }
            if (parried)
            {
                // 패링: 단검이 칼에 튕겨 나감
                Sfx.Play("clash", Random.Range(1.5f, 1.9f), -9f);
                Fx.Burst(d.position, G.C("fff4c0"), 6, 5f, 0.05f, 0.25f);
                var o = G.Flat(d.position - p.Chest);
                o = o.magnitude > 0.01f ? o.normalized : Vector3.right;
                var a = d.position; var b = a + o * 2.5f + Vector3.up * 2.2f; var r0 = d.rotation;
                Tw.Run(this, 0.45f, k =>
                {
                    float m = Mathf.Clamp01(k / 0.66f);
                    d.position = Vector3.Lerp(a, b, 1f - (1f - m) * (1f - m));
                    d.rotation = r0 * Quaternion.Euler(m * 340f, 0, 0);
                    d.localScale = Vector3.one * (k < 0.66f ? 1f : 1f - (k - 0.66f) / 0.34f);
                });
                return;
            }
            // 맞았거나 피함: 몸을 스치고 반대편으로 지나가 사라짐
            var a2 = d.position; var b2 = a2 + d.forward * 2.2f + Vector3.down * 0.6f;
            Tw.Run(this, 0.28f, k =>
            {
                float m = Mathf.Clamp01(k / 0.57f);
                d.position = Vector3.Lerp(a2, b2, m);
                d.localScale = Vector3.one * (k < 0.57f ? 1f : 1f - (k - 0.57f) / 0.43f);
            });
            if (hurtPlayer && landed == 1) Fx.Burst(p.Chest, G.C("ff5a7a"), 14, 5f, 0.06f, 0.35f);
            else if (landed % 3 == 0) Sfx.Play("swoosh", Random.Range(1.6f, 1.9f), -14f);
        }

        void OnDestroy()
        {
            if (mark) mark.Vanish(0.1f);
            if (M) M.rains.Remove(this);
        }
    }
}
