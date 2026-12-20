using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 그림자 단검비 5번째: 최종 단검비(Godot 판 dagger_finale.gd의 규칙과 숫자).
    /// 1) 몸통 둘레(28자루) → 머리 위(22자루)에 단검이 아주 짧은 간격으로 하나씩 모임(자루마다 각도 · 거리 · 높이가 조금씩 다름)
    /// 2) 파란 경고 + 2.6초 동안 기를 모음(단검이 파랗게 달아오름)
    /// 3) 한 자루씩 무작위 순서 · 불규칙한 간격으로 발사(점점 빨라짐). 찌르기 직전 살짝 뒤로 빠지며 끝에 빛을 모음.
    ///    차징을 다 모은 채 우클릭을 '누르고 있으면' 전부 막음. 못 막으면 고리(몸통 · 머리 위)마다 하트 1개.
    /// 4) 피날레: 반구 전체(54자루)에 단검을 펼쳐 한꺼번에 발사. 빨간 섬광에 맞춰 차징 패링을 '떼야' 막음
    ///    (계속 누르고 있거나 일반 패링 · 구르기로는 못 막음, 하트 2개).
    /// 고리와 반구는 끝까지 플레이어를 따라다님.
    public class DaggerFinale : MonoBehaviour
    {
        const int N_BODY = 28, N_HEAD = 22;
        const float GATHER_GAP = 0.045f;
        const float BODY_R = 2.7f, BODY_H = 0.95f, HEAD_R = 2.0f, HEAD_H = 2.75f;
        const float PAUSE = 0.25f, CHARGE = 2.6f;
        const float GAP0 = 0.09f, GAP1 = 0.05f;
        const float WINDUP = 0.2f, WIND_PULL = 0.45f, FLIGHT = 0.13f, AFTER_SEQ = 0.6f;
        const float DOME_R = 3.4f, DOME_APPEAR = 0.7f, DOME_HOLD = 1.2f, WARN = Enemy.FLARE_LEAD, DOME_FLIGHT = 0.12f;
        static readonly (float el, int n)[] DOME_ROWS = { (0f, 18), (0.42f, 16), (0.85f, 12), (1.22f, 7), (1.5708f, 1) };
        const int SEQ_DMG = 1, FINALE_DMG = 2;
        static readonly Color VIOLET = G.C("b9a6ff"), VIOLET_E = G.C("8a6cff");

        public Boss boss;
        public float t;
        public bool done;
        public string phase = "gather";   // gather → charge → fire → dome → finale → end
        public int blocked, seqHits;
        public bool finaleParried, finaleHurt;
        public float warnAt, fireAt, domeAt, cueAt, hitAt;
        Vector3 center;

        class Blade { public Transform tr; public int ring, idx; public Vector3 jit, from; public bool wound; public float appear, launch; public int st; }
        readonly List<Blade> seq = new List<Blade>();
        readonly bool[] ringHurt = new bool[2];
        class Dome { public Transform tr; public Vector3 dir, from; public float appear, rj; }
        readonly List<Dome> dome = new List<Dome>();
        Material blade;
        Telegraph mark;
        float spin0, chargeFx;
        bool cued, volley, resolved;

        static GameMain M => GameMain.I;

        public static DaggerFinale Spawn(Boss b)
        {
            var f = new GameObject("daggerFinale").AddComponent<DaggerFinale>();
            f.boss = b;
            f.Init();
            M.finale = f;
            return f;
        }

        void Init()
        {
            var pp = M.player.transform.position;
            center = new Vector3(pp.x, 0, pp.z);
            spin0 = Random.value * Mathf.PI * 2f;
            blade = Toon.Mat(VIOLET, true, 0f, 0.015f);
            blade.SetColor("_EmissionColor", VIOLET_E * 0.8f);
            int n = N_BODY + N_HEAD;
            for (int i = 0; i < n; i++)
            {
                int ring = i < N_BODY ? 0 : 1;
                var d = DaggerRain.MakeDagger(transform, VIOLET, blade);
                d.localScale = Vector3.zero;
                seq.Add(new Blade
                {
                    tr = d, ring = ring, idx = ring == 0 ? i : i - N_BODY, appear = GATHER_GAP * i,
                    jit = ring == 0 ? new Vector3(Random.Range(-0.42f, 0.42f), Random.Range(-0.7f, 0.8f), Random.Range(-0.38f, 0.5f))
                                    : new Vector3(Random.Range(-0.42f, 0.42f), Random.Range(-0.5f, 0.6f), Random.Range(-0.3f, 0.45f)),
                });
            }
            warnAt = GATHER_GAP * n + PAUSE;
            fireAt = warnAt + CHARGE;
            // 찌르는 순서는 무작위, 간격도 들쭉날쭉(가끔 두 자루가 거의 같이)
            var order = new List<int>();
            for (int i = 0; i < n; i++) order.Add(i);
            for (int i = n - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (order[i], order[j]) = (order[j], order[i]); }
            float lt = fireAt + WINDUP, last = lt;
            for (int k = 0; k < n; k++)
            {
                seq[order[k]].launch = lt;
                last = lt;
                float g = Mathf.Lerp(GAP0, GAP1, (float)k / (n - 1));
                lt += Random.value < 0.14f ? 0.015f : g * Random.Range(0.35f, 1.65f);
            }
            domeAt = last + FLIGHT + AFTER_SEQ;
            cueAt = domeAt + DOME_APPEAR + DOME_HOLD;
            hitAt = cueAt + WARN;
            mark = Telegraph.Make(Telegraph.Kind.Circle, Enemy.BLUE);
            Sfx.Play("vanish", 1.1f, -6f);
        }

        Vector3 RingPos(Blade b)
        {
            var j = b.jit;
            int i = seq.IndexOf(b);
            float bob = Mathf.Sin(t * 5f + i) * 0.04f;
            if (b.ring == 0)
            {
                float a = spin0 + Mathf.PI * 2f * (b.idx + j.x) / N_BODY + t * 0.45f;
                float r = BODY_R + j.y;
                return center + new Vector3(Mathf.Cos(a) * r, BODY_H + j.z + bob, Mathf.Sin(a) * r);
            }
            float a2 = -spin0 + Mathf.PI * 2f * (b.idx + j.x) / N_HEAD - t * 0.6f;
            float r2 = HEAD_R + j.y;
            return center + new Vector3(Mathf.Cos(a2) * r2, HEAD_H + j.z + bob, Mathf.Sin(a2) * r2);
        }

        static Vector3 AimOf(int ring, Player p) => ring == 0 ? p.Chest + Vector3.up * 0.15f : p.transform.position + Vector3.up * 1.55f;

        /// 다음 파란 단검(또는 피날레)이 닿을 때까지 남은 시간(봇용)
        public float TimeToHit
        {
            get
            {
                float best = float.PositiveInfinity;
                foreach (var b in seq) if (b.st < 2) best = Mathf.Min(best, b.launch + FLIGHT - t);
                if (!float.IsPositiveInfinity(best)) return best;
                return !resolved ? hitAt - t : float.PositiveInfinity;
            }
        }

        /// 파란 단검이 아직 날아올 차례인지(= 누르고 버텨야 하는 구간)
        public bool InSequence { get { foreach (var b in seq) if (b.st < 2) return true; return false; } }

        void Update()
        {
            if (M.state != "play" || done) return;
            float dt = Time.deltaTime;
            t += dt;
            var p = M.player;
            var pp = p.transform.position;
            center = Vector3.Lerp(center, new Vector3(pp.x, 0, pp.z), G.Damp(14f, dt));
            UpdatePhase(p, dt);
            UpdateSeq(p);
            UpdateDome(p);
            if (mark)
            {
                if (phase == "charge") mark.Circle(center, BODY_R, Mathf.Clamp01((t - warnAt) / CHARGE), 0.85f);
                else if (phase == "fire") mark.Circle(center, BODY_R, 1f, 0.5f + 0.3f * Mathf.Sin(t * 20f));
                else if (phase == "gather") mark.Circle(center, BODY_R, 0f, 0.3f);
                else if (phase == "dome" || phase == "finale") mark.Circle(center, DOME_R, Mathf.Clamp01((t - domeAt) / (hitAt - domeAt)), 0.75f);
            }
        }

        void UpdatePhase(Player p, float dt)
        {
            if (phase == "gather" && t >= warnAt)
            {
                phase = "charge";
                // 파란 경고: 아주 길게 기를 모음 → 차징 패링을 다 모은 채 누르고 있어야 함
                if (boss) boss.Cue(p.Chest + Vector3.up * 1.4f, "blue");
                Sfx.Play("charge", 0.58f);
                Sfx.Play("roar", 1.5f, -10f);
                M.hud.Banner("버텨라!", "파란 빛 = 우클릭(차징 패링)을 계속 누르고 있기", Color.Lerp(Enemy.BLUE, Color.white, 0.2f), 1.8f);
            }
            else if (phase == "charge")
            {
                float k = Mathf.Clamp01((t - warnAt) / CHARGE);
                blade.SetColor("_BaseColor", Color.Lerp(VIOLET, Color.Lerp(Enemy.BLUE, Color.white, 0.45f), k));
                float e = 0.8f + 3.2f * k + Mathf.Sin(t * (10f + 30f * k)) * 0.6f * k;
                blade.SetColor("_EmissionColor", Color.Lerp(VIOLET_E, Enemy.BLUE, Mathf.Min(k * 3f, 1f)) * e * 0.45f);
                chargeFx -= dt;
                if (chargeFx <= 0f)
                {
                    chargeFx = Mathf.Lerp(0.12f, 0.04f, k);
                    Fx.Converge(p.Chest + Vector3.up * 0.6f, Color.Lerp(Enemy.BLUE, Color.white, 0.3f), 3.2f);
                }
                if (t >= fireAt) phase = "fire";
            }
            else if (phase == "fire" && t >= domeAt) { phase = "dome"; SpawnDome(); }
            else if (phase == "dome" && t >= cueAt) phase = "finale";
        }

        void UpdateSeq(Player p)
        {
            float trem = phase == "charge" ? 0.04f * Mathf.Clamp01((t - warnAt) / CHARGE) : 0f;
            for (int i = 0; i < seq.Count; i++)
            {
                var b = seq[i];
                var d = b.tr;
                var aim = AimOf(b.ring, p);
                if (b.st == 0 && t < b.appear) continue;
                if (b.st == 0)
                {
                    if (d.localScale == Vector3.zero)
                    {
                        // 하나씩 '스링' 모임(음이 점점 높아짐)
                        Sfx.Play("shing", 0.85f + 0.7f * i / seq.Count, -9f);
                        Fx.Burst(RingPos(b), VIOLET, 5, 2.5f, 0.05f, 0.25f, 0f);
                    }
                    d.localScale = Vector3.one * Mathf.Clamp01((t - b.appear) / 0.08f);
                    var rp = RingPos(b);
                    if (trem > 0f) rp += Random.insideUnitSphere * trem;
                    // 찌르기 직전: 살짝 뒤로 빠지며 떨고, 칼끝에 파란 빛이 모임
                    float w0 = b.launch - WINDUP;
                    if (phase == "fire" && t >= w0)
                    {
                        float wk = Mathf.Clamp01((t - w0) / WINDUP);
                        var back = rp - aim;
                        back = back.magnitude > 0.01f ? back.normalized : Vector3.up;
                        rp += back * WIND_PULL * Mathf.Pow(wk, 0.4f);
                        rp += Random.insideUnitSphere * 0.035f * wk;
                        if (!b.wound)
                        {
                            b.wound = true;
                            var tip = rp - back * 0.75f;
                            Fx.Flare(tip, Color.Lerp(Enemy.BLUE, Color.white, 0.35f), 0.9f);
                            if (i % 2 == 0) Sfx.Play("glint", Random.Range(1.5f, 1.9f), -17f);
                        }
                    }
                    d.position = rp;
                    d.localScale *= DaggerRain.NearCam(rp);
                    DaggerRain.Point(d, aim);
                    if (phase == "fire" && t >= b.launch)
                    {
                        b.st = 1;
                        b.from = rp;
                        if (i % 2 == 0) Sfx.Play("swoosh", Random.Range(1.5f, 1.8f), -13f);
                    }
                }
                else if (b.st == 1)
                {
                    float k = Mathf.Clamp01((t - b.launch) / FLIGHT);
                    var to = aim - (aim - b.from).normalized * 0.55f;
                    d.position = Vector3.Lerp(b.from, to, k * k);
                    DaggerRain.Point(d, aim);
                    if (k >= 1f) { b.st = 2; Arrive(b, p); }
                }
            }
        }

        /// 파란 단검 하나가 닿음: 차징을 모은 채 누르고 있으면(또는 막 뗀 차징 판정 중이면) 튕겨 냄
        void Arrive(Blade b, Player p)
        {
            var d = b.tr;
            if (p.ChargeHeld || p.ChargedActive)
            {
                blocked++;
                p.BlockBlue(b.from);
                var spark = d.position + (d.position - p.Chest).normalized * 0.1f;
                M.OnRainBlock(spark, blocked, seq.Count);
                var o = d.position - p.Chest;
                o = o.magnitude > 0.01f ? o.normalized : Vector3.up;
                var a = d.position; var e = a + o * 3f + Vector3.up * 2f; var r0 = d.rotation;
                Tw.Run(this, 0.44f, k =>
                {
                    float m = Mathf.Clamp01(k / 0.72f);
                    d.position = Vector3.Lerp(a, e, 1f - (1f - m) * (1f - m));
                    d.rotation = r0 * Quaternion.Euler(m * 400f, m * 170f, 0);
                    d.localScale = Vector3.one * (k < 0.72f ? 1f : 1f - (k - 0.72f) / 0.28f);
                });
                return;
            }
            if (!ringHurt[b.ring] && p.Hurt(b.from, SEQ_DMG))
            {
                ringHurt[b.ring] = true;
                seqHits++;
                Fx.Burst(p.Chest, G.C("ff5a7a"), 16, 6f, 0.06f, 0.35f);
            }
            var a2 = d.position; var b2 = a2 + d.forward * 2f;
            Tw.Run(this, 0.24f, k =>
            {
                float m = Mathf.Clamp01(k / 0.58f);
                d.position = Vector3.Lerp(a2, b2, m);
                d.localScale = Vector3.one * (k < 0.58f ? 1f : 1f - (k - 0.58f) / 0.42f);
            });
        }

        void SpawnDome()
        {
            int total = 0;
            foreach (var r in DOME_ROWS) total += r.n;
            int m = 0;
            float off = Random.value * Mathf.PI * 2f;
            foreach (var row in DOME_ROWS)
            {
                for (int j = 0; j < row.n; j++)
                {
                    // 줄마다 고르게 놓되, 자루마다 각도 · 높이 · 거리를 조금씩 흐트러뜨림(바닥 아래로는 안 내려감)
                    float a = off + Mathf.PI * 2f * (j + Random.Range(-0.4f, 0.4f)) / row.n + row.el * 1.3f;
                    float e = row.n > 1 ? Mathf.Clamp(row.el + Random.Range(-0.12f, 0.12f), 0.02f, 1.45f) : row.el;
                    var d = DaggerRain.MakeDagger(transform, Enemy.BLUE, blade);
                    d.localScale = Vector3.zero;
                    dome.Add(new Dome
                    {
                        tr = d, dir = new Vector3(Mathf.Cos(e) * Mathf.Cos(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Sin(a)),
                        rj = Random.Range(-1f, 1.1f), appear = domeAt + DOME_APPEAR * m / total,   // 아래 줄부터 위로 나선
                    });
                    m++;
                }
            }
            Sfx.Play("vanish", 0.7f, -2f);
            Sfx.Play("roar", 1.8f, -8f);
        }

        Vector3 DomePos(Dome d, float pull)
        {
            var c = center + Vector3.up * BODY_H;
            var dir = Quaternion.AngleAxis((t - domeAt) * 0.25f * Mathf.Rad2Deg, Vector3.up) * d.dir;
            return c + dir * (DOME_R + d.rj + pull);
        }

        void UpdateDome(Player p)
        {
            if (dome.Count == 0) return;
            var aim = p.Chest + Vector3.up * 0.1f;
            // 섬광: 차징 패링을 '뗄' 순간 — 단검들이 빨갛게 바뀌며 뒤로 물러남
            if (!cued && t >= cueAt)
            {
                cued = true;
                if (boss) boss.Cue(p.Chest + Vector3.up * 1.6f, "red");
                Fx.Flare(p.Chest + Vector3.up, Color.Lerp(Enemy.RED, Color.white, 0.2f), 7f);
                Sfx.Play("swoosh", 0.6f);
                blade.SetColor("_BaseColor", G.C("ffd0d8"));
                blade.SetColor("_EmissionColor", Enemy.RED * 5f * 0.45f);
            }
            if (!volley && t >= hitAt - DOME_FLIGHT)
            {
                volley = true;
                Sfx.Play("volley", 1f, 3f);
                Sfx.Play("smash", 0.55f);
                M.AddShake(0.35f);
                foreach (var d in dome) d.from = d.tr.position;
            }
            float pull = cued ? 0.6f * Mathf.Pow(Mathf.Clamp01((t - cueAt) / 0.2f), 0.4f) : 0f;
            if (!cued && phase == "dome") blade.SetColor("_EmissionColor", Enemy.BLUE * (3f + Mathf.Sin(t * 24f)) * 0.45f);
            if (!resolved)
            {
                for (int i = 0; i < dome.Count; i++)
                {
                    var d = dome[i];
                    if (t < d.appear) continue;
                    if (d.tr.localScale == Vector3.zero && i % 3 == 0) Sfx.Play("shing", 1.1f + 0.6f * i / dome.Count, -11f);
                    d.tr.localScale = Vector3.one * Mathf.Clamp01((t - d.appear) / 0.08f);
                    if (!volley)
                    {
                        var q = DomePos(d, pull);
                        if (cued) q += Random.insideUnitSphere * 0.05f;
                        d.tr.position = q;
                        d.tr.localScale *= DaggerRain.NearCam(q);
                    }
                    else
                    {
                        float k = Mathf.Clamp01((t - (hitAt - DOME_FLIGHT)) / DOME_FLIGHT);
                        var to = aim - (aim - d.from).normalized * 0.6f;
                        d.tr.position = Vector3.Lerp(d.from, to, k * k);
                    }
                    DaggerRain.Point(d.tr, aim);
                }
            }
            if (!resolved && t >= hitAt) { resolved = true; Finale(p); }
            if (resolved && !done && t >= hitAt + 1.2f)
            {
                done = true;
                phase = "end";
                if (mark) { mark.Vanish(); mark = null; }
                Destroy(gameObject);
            }
        }

        /// 피날레 판정: 차징 패링을 뗀 직후(판정 중)여야만 막음
        void Finale(Player p)
        {
            var c = p.Chest;
            if (p.ChargedActive && p.TryParry(c + p.Forward))
            {
                finaleParried = true;
                M.OnFinaleParry(c);
                foreach (var d in dome)
                {
                    var tr = d.tr;
                    var o = tr.position - c;
                    o = o.magnitude > 0.01f ? o.normalized : Vector3.up;
                    var a = tr.position; var e = a + o * Random.Range(6f, 9f) + Vector3.up * 1.5f; var r0 = tr.rotation;
                    var spin = new Vector3(Random.Range(460f, 800f), Random.Range(-230f, 230f), 0);
                    Tw.Run(this, 0.75f, k =>
                    {
                        float m = Mathf.Clamp01(k / 0.73f);
                        tr.position = Vector3.Lerp(a, e, 1f - Mathf.Pow(1f - m, 3f));
                        tr.rotation = r0 * Quaternion.Euler(spin * m);
                        tr.localScale = Vector3.one * (k < 0.73f ? 1f : 1f - (k - 0.73f) / 0.27f);
                    });
                }
                if (mark) { mark.Vanish(); mark = null; }
            }
            else
            {
                if (p.parryOn || p.ChargeHeld) M.hud.PopText(c + Vector3.up * 0.9f, "차징 패링을 떼야 해요!", Color.Lerp(Enemy.RED, Color.white, 0.3f), 0.8f);
                if (p.Hurt(c + p.Forward * 2f, FINALE_DMG, true)) { finaleHurt = true; M.OnFinaleHit(c); }
                foreach (var d in dome)
                {
                    var tr = d.tr; var s0 = tr.localScale;
                    Tw.Run(this, 0.18f, k => tr.localScale = s0 * (1f - k));
                }
            }
            if (M.botOn) Debug.Log($"PTC_FINALE blocked={blocked}/{seq.Count} seqHits={seqHits} finaleParried={finaleParried} hurt={finaleHurt}");
        }

        void OnDestroy()
        {
            if (mark) mark.Vanish(0.1f);
            if (M && M.finale == this) M.finale = null;
        }
    }
}
