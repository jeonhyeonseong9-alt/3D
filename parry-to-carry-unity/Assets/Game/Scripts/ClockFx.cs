using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 태엽 이펙트: 톱니바퀴 메시 · 튀어나와 도는 톱니 · 정지하는 동안 발밑에 깔리는 시계판. 납작한 색 + 얇은 잉크.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class ClockFx
    {
        public static readonly Color BRASS = G.C("ffc93c"), PALE = G.C("fff0b8"), BRONZE = G.C("c9822e"), DIM = G.C("e0cf9a");
        /// 멈춘 적의 몸에 더하는 빛(굳은 느낌)
        public static readonly Color FREEZE = G.C("7f8fd0");

        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        /// 톱니바퀴(축 = 로컬 z, 가운데 원점). r = 이 끝까지 반지름, n = 이 수, d = 두께, hole = 구멍 반지름 비율
        public static Mesh Gear(float r, int n, float d, float hole)
        {
            string key = $"g{r}_{n}_{d}_{hole}";
            if (cache.TryGetValue(key, out var m) && m) return m;
            var v = new List<Vector3>(); var nr = new List<Vector3>(); var t = new List<int>(); var col = new List<Color>();
            int c = n * 4;
            float root = r * (1f - Mathf.Min(1.9f / n, 0.3f));
            var o = new Vector3[c]; var i0 = new Vector3[c];
            for (int i = 0; i < c; i++)
            {
                float step = Mathf.PI * 2f / n, a = step * (i / 4) + step * (i % 4 == 0 ? 0f : i % 4 == 1 ? 0.12f : i % 4 == 2 ? 0.42f : 0.54f);
                float rr = i % 4 == 1 || i % 4 == 2 ? r : root;
                var u = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                o[i] = u * rr; i0[i] = u * r * hole;
            }
            void Quad(Vector3 a, Vector3 b, Vector3 e, Vector3 f, Vector3 want)
            {
                var nn = Vector3.Cross(b - a, e - a).normalized;
                bool flip = Vector3.Dot(nn, want) < 0f;
                int k = v.Count;
                v.Add(a); v.Add(b); v.Add(e); v.Add(f);
                for (int j = 0; j < 4; j++) { nr.Add(flip ? -nn : nn); col.Add(Color.white); }
                if (!flip) t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                else t.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
            }
            var h = Vector3.forward * d * 0.5f;
            for (int i = 0; i < c; i++)
            {
                int j = (i + 1) % c;
                Quad(o[i] + h, o[j] + h, i0[j] + h, i0[i] + h, Vector3.forward);
                Quad(o[i] - h, o[j] - h, i0[j] - h, i0[i] - h, Vector3.back);
                Quad(o[i] - h, o[j] - h, o[j] + h, o[i] + h, o[i] + o[j]);
                Quad(i0[i] - h, i0[j] - h, i0[j] + h, i0[i] + h, -(i0[i] + i0[j]));
            }
            m = new Mesh { name = "gear" };
            m.SetVertices(v); m.SetNormals(nr); m.SetColors(col); m.SetTriangles(t, 0); m.RecalculateBounds();
            cache[key] = m;
            return m;
        }

        /// 톱니 하나가 튀어나와 화면을 보며 돌다가 작아져 사라짐
        public static void Pop(Vector3 pos, Vector3 vel, float size, float dur, Color c, float delay = 0f)
        {
            Tw.Run(null, 0.001f, null, () =>
            {
                var mat = Toon.Mat(c, true, 0.35f, 0.02f / Mathf.Max(size, 0.1f) * 0.6f);
                var g = Toon.AddMat(Fx.I.transform, Gear(1f, size > 0.35f ? 10 : 8, 0.28f, 0.42f), mat, pos, false);
                var t = g.transform;
                float spin = Random.Range(260f, 420f) * (Random.value < 0.5f ? 1f : -1f), a0 = Random.Range(0f, 360f);
                Tw.Run(g, dur, k =>
                {
                    var cam = Camera.main;
                    t.position = pos + vel * (dur * (1f - (1f - k) * (1f - k)));
                    t.rotation = (cam ? cam.transform.rotation : Quaternion.identity) * Quaternion.Euler(0f, 18f, a0 + spin * dur * k);
                    float s = k < 0.18f ? G.EaseOutBack(k / 0.18f) : 1f - G.EaseInQuad(Mathf.Clamp01((k - 0.55f) / 0.45f));
                    t.localScale = Vector3.one * Mathf.Max(size * s, 0.001f);
                }, () => { Object.Destroy(mat); Object.Destroy(g.gameObject); });
            }, delay, true);
        }

        static Color Pick(int i) => i % 3 == 0 ? BRASS : i % 3 == 1 ? BRONZE : PALE;

        /// 톱니 여러 개가 둘레로 튐
        public static void Burst(Vector3 pos, int n, float size)
        {
            float a0 = Random.value * 6.28f;
            var cam = Camera.main;
            for (int i = 0; i < n; i++)
            {
                float a = a0 + i * 6.283f / n;
                var d = cam ? cam.transform.right * Mathf.Cos(a) + cam.transform.up * Mathf.Sin(a) : new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Pop(pos + d * size * 0.6f, d * Random.Range(2.2f, 3.4f), size * Random.Range(0.6f, 1f), Random.Range(0.4f, 0.55f), Pick(i));
            }
            Fx.Burst(pos, BRASS, 6, 5f, 0.05f, 0.35f);
        }

        /// 태엽이 한 칸 감김(차징 패링 스택 · 감긴 태엽): 칼 옆에서 톱니 하나가 돎
        public static void Wind(Player p, int n)
        {
            Pop(p.transform.position + Vector3.up * (1.5f + 0.1f * n), Vector3.up * 0.9f, 0.16f + 0.06f * n, 0.6f, n >= 3 ? BRASS : BRONZE);
            p.LookKick(1f);
        }

        /// 정지하는 순간: 시계판이 펴지며 톱니가 사방으로
        public static void StopBurst(Player p)
        {
            var at = p.transform.position;
            Fx.Ring(at + Vector3.up * 0.1f, BRASS, 9f, true);
            Fx.Ring(at + Vector3.up * 0.1f, Fx.C_WHITE, 5f, true);
            Burst(p.Chest, 6, 0.4f);
            CartoonFx.Lines(p.Chest, 3.6f, BRASS);
            Sfx.Play("bell", 0.55f, 1f);
            Sfx.Play("stun", 0.45f, -4f);
            M.AddShake(0.35f); M.FovKick(0.9f); M.Hitstop(0.1f);
            Dial(at, 0f);
        }

        /// 역행: 지나온 자리를 거슬러 톱니가 찍히고 되돌아간 자리에서 고리가 퍼짐
        public static void Back(Player p, List<Vector3> path)
        {
            int step = Mathf.Max(1, path.Count / 9);
            for (int i = 0, k = 0; i < path.Count; i += step, k++) Pop(path[i] + Vector3.up * 0.7f, Vector3.up * 0.6f, 0.26f, 0.5f, Pick(k), k * 0.03f);
            Burst(p.Chest, 6, 0.45f);
            CartoonFx.Star(p.Chest, 2.2f, 0.45f, 12, Fx.C_WHITE, BRASS, BRONZE, 0);
            Sfx.Play("vanish", 0.7f); Sfx.Play("bell", 0.7f);
            M.AddShake(0.6f); M.FovKick(0.8f); M.Hitstop(0.25f);
        }

        static GameMain M => GameMain.I;

        // ───────── 정지하는 동안의 시계판(바늘이 한 바퀴 돌면 끝)

        const float DIAL_R = 2.1f;
        static Transform dial, hand;
        static Material dialMat, handMat;
        static float dialS;

        public static void Dial(Vector3 at, float k)
        {
            if (!dial)
            {
                dialMat = Fx.InkMat(BRASS); handMat = Fx.InkMat(G.C("ff7a3c"));
                dial = Toon.Node(null, "clockDial", Vector3.zero).transform;
                Toon.AddMat(dial, DialMesh(), dialMat, Vector3.zero, false);
                hand = Toon.AddMat(dial, HandMesh(), handMat, Vector3.up * 0.012f, false).transform;
                dialS = 0f;
            }
            if (!dial.gameObject.activeSelf) { dial.gameObject.SetActive(true); dialS = 0f; }
            dialS = Mathf.MoveTowards(dialS, 1f, Time.unscaledDeltaTime * 5f);
            dial.position = new Vector3(at.x, 0.075f, at.z);
            dial.localScale = Vector3.one * DIAL_R * Mathf.Max(G.EaseOutBack(dialS), 0.01f);
            dial.rotation = Quaternion.Euler(0f, M.camYaw * Mathf.Rad2Deg, 0f);   // 12시 = 화면 위쪽
            hand.localRotation = Quaternion.Euler(0f, 360f * k, 0f);
        }

        public static void DialOff() { if (dial) dial.gameObject.SetActive(false); }

        /// 정점 색(Ptc/Fx 잉크 모드): r = 색(1) / 잉크(0), g = 하얗게, a = 투명도
        static void Flat(List<Vector3> v, List<Color> c, List<int> t, Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color col)
        {
            int k = v.Count;
            v.Add(a); v.Add(b); v.Add(d); v.Add(e);
            for (int i = 0; i < 4; i++) c.Add(col);
            t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
        }

        static Mesh Done(string name, List<Vector3> v, List<Color> c, List<int> t)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 2.4f);
            return m;
        }

        static Mesh DialMesh()
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            Color ink = new Color(0, 0, 0, 0.9f), col = new Color(1, 0, 0, 1f), hi = new Color(1, 0.75f, 0, 1f), fill = new Color(1, 0, 0, 0.1f);
            void Band(float r0, float r1, Color q)
            {
                const int N = 72;
                for (int i = 0; i < N; i++)
                {
                    float a = i * Mathf.PI * 2f / N, b = (i + 1) * Mathf.PI * 2f / N;
                    Vector3 u = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)), w = new Vector3(Mathf.Sin(b), 0, Mathf.Cos(b));
                    Flat(v, c, t, u * r0, u * r1, w * r1, w * r0, q);
                }
            }
            Band(0f, 0.9f, fill);
            Band(0.9f, 0.912f, ink); Band(0.912f, 0.955f, col); Band(0.955f, 0.972f, hi); Band(0.972f, 0.986f, ink);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                bool big = i % 3 == 0;
                Vector3 u = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)), s = new Vector3(u.z, 0, -u.x);
                float w = big ? 0.026f : 0.014f, r0 = big ? 0.7f : 0.78f;
                Flat(v, c, t, u * (r0 - 0.012f) - s * (w + 0.012f), u * 0.872f - s * (w + 0.012f), u * 0.872f + s * (w + 0.012f), u * (r0 - 0.012f) + s * (w + 0.012f), ink);
                Flat(v, c, t, u * r0 - s * w, u * 0.86f - s * w, u * 0.86f + s * w, u * r0 + s * w, big ? hi : col);
            }
            return Done("clockDial", v, c, t);
        }

        static Mesh HandMesh()
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            Color ink = new Color(0, 0, 0, 1f), col = new Color(1, 0, 0, 1f);
            void Blade(float w, float r1, Color q)
            {
                Flat(v, c, t, new Vector3(-w * 0.6f, 0, -0.16f), new Vector3(-w, 0, 0.2f), new Vector3(w, 0, 0.2f), new Vector3(w * 0.6f, 0, -0.16f), q);
                Flat(v, c, t, new Vector3(-w, 0, 0.2f), new Vector3(0, 0, r1), new Vector3(0, 0, r1), new Vector3(w, 0, 0.2f), q);
            }
            Blade(0.052f, 0.74f, ink);
            for (int i = 0; i < v.Count; i++) v[i] += Vector3.down * 0.004f;
            Blade(0.034f, 0.69f, col);
            return Done("clockHand", v, c, t);
        }
    }
}
