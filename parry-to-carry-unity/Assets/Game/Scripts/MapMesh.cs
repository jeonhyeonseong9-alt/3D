using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ptc
{
    /// 맵 조형물 붓: 도형을 하나씩 쌓아 한 메시로 합침. 정점마다 색 · 빛남 · 잉크 굵기 · 흔들림을 담아 재질 하나(Ptc/Map)로 그림
    /// → 구조물이 많아져도 그리는 횟수가 늘지 않음. 좌표는 Push한 자리 기준, 면의 앞뒤는 법선을 보고 스스로 맞춤.
    public class MapMesh
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Color32> c = new List<Color32>();
        readonly List<Vector4> x = new List<Vector4>();   // 잉크 굵기, 흔들림(m), 위상, 방식(0 천 · 덩굴, 1 불꽃, 2 둥실, 3 카메라가 가까우면 사라짐)
        readonly List<Vector2> uv = new List<Vector2>(), an = new List<Vector2>();   // an = 이 물건이 선 자리(xz): 카메라 앞을 막을 때 물건 단위로 한 높이로 잘림
        Vector2 anchor;
        public float back = 0.45f;   // Push한 물건은 자리를 등 뒤(벽 쪽)로 조금 물려 잡음: 벽이 걷히면 거기 붙은 것도 먼저 걷힘
        public Vector2? tag;   // 벽면은 자리 대신 벽이 뻗은 방향을 담음
        // 벽 메시 전용: 벽을 따라간 길이와 벽 가운데 선까지의 거리를 정점마다 담음 → 안쪽 면 · 바깥 면 · 창 속이 모두 같은 벽돌 칸에서 잘림
        bool wall; Vector3 wO, wD; float wU;
        public void Frame(Vector3 o, Vector3 dx, Vector3 n, float u0, float half) { wall = true; wO = o - n * half; wD = dx; wU = u0; tag = new Vector2(dx.x, dx.z); }
        float sec;   // 0 벽면, 1 윗면 덮개, 2 · 3 칸 사이 옆면의 아래 · 위
        Vector4 WallX(Vector3 p) { var d = wO - p; return new Vector4(wU - Vector3.Dot(d, wD), 0f, d.z * wD.x - d.x * wD.z, sec); }
        /// 벽 윗면 덮개: 벽이 걷히면 셰이더가 그 높이로 낮춰서, 잘린 벽이 속이 꽉 찬 돌로 보임. k = 벽돌 칸 번호
        public void SecTop(List<Vector3> p, float k) { sec = 1f; var u = new Vector2(k, 0f); Poly(p, Vector3.up, _ => u); sec = 0f; }
        /// 이웃한 두 칸의 높이가 다를 때 드러나는 옆면. h = 원래 벽 높이
        public void SecSide(Vector3 a, Vector3 b, Vector3 nn, float k, float h)
        {
            var u = new Vector2(k, h); sec = 2f; int p = P(a, nn, 0f, u), q = P(b, nn, 0f, u); sec = 3f; int r = P(b + Vector3.up * h, nn, 0f, u), s = P(a + Vector3.up * h, nn, 0f, u); sec = 0f; Q(p, q, r, s);
        }
        void A(Vector3 p) { if (stack.Count == 0) anchor = new Vector2(p.x, p.z); }
        readonly List<int> t = new List<int>();
        Matrix4x4 m = Matrix4x4.identity;
        readonly Stack<Matrix4x4> stack = new Stack<Matrix4x4>();

        public Color col = Color.white;
        public float ink = 0.026f, glow, sway, phase, mode;
        public int Count => v.Count;

        public MapMesh Push(Vector3 pos, Quaternion rot, float s = 1f) { A(pos - rot * Vector3.forward * back); stack.Push(m); m *= Matrix4x4.TRS(pos, rot, Vector3.one * s); return this; }
        public MapMesh Push(Vector3 pos, float yaw = 0f, float s = 1f) => Push(pos, Quaternion.Euler(0f, yaw, 0f), s);
        public void Pop() => m = stack.Pop();
        public Vector3 World(Vector3 p) => m.MultiplyPoint3x4(p);
        public Vector3 WorldDir(Vector3 d) => m.MultiplyVector(d).normalized;

        // ───────── 기본

        int P(Vector3 p, Vector3 nn, float sw, Vector2 u = default)
        {
            v.Add(m.MultiplyPoint3x4(p)); n.Add(m.MultiplyVector(nn).normalized);
            var k = col; k.a = glow; c.Add(k);
            x.Add(wall ? WallX(v[v.Count - 1]) : new Vector4(ink, sw, phase, mode)); uv.Add(u); an.Add(tag ?? anchor);
            return v.Count - 1;
        }

        int P(Vector3 p, Vector3 nn) => P(p, nn, sway);

        void T(int a, int b, int d)
        {
            if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[d] - v[a]), n[a] + n[b] + n[d]) < 0f) (b, d) = (d, b);
            t.Add(a); t.Add(b); t.Add(d);
        }

        void Q(int a, int b, int d, int e) { T(a, b, d); T(a, d, e); }

        /// 네 점 판(바닥 · 벽면). uv는 무늬 자리(m).
        public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 nn, Vector2 ua, Vector2 ub, Vector2 ud, Vector2 ue)
        {
            A((a + d) * 0.5f); Q(P(a, nn, 0f, ua), P(b, nn, 0f, ub), P(d, nn, 0f, ud), P(e, nn, 0f, ue));
        }

        public void Fan(Vector3 ctr, IList<Vector3> ring, Vector3 nn)
        {
            A(ctr); int o = P(ctr, nn, 0f), k = ring.Count, b = v.Count;
            for (int i = 0; i < k; i++) P(ring[i], nn, 0f);
            for (int i = 0; i < k; i++) T(o, b + i, b + (i + 1) % k);
        }

        /// 볼록한 판(바닥 칸). uvf = 무늬 자리
        public void Poly(IList<Vector3> p, Vector3 nn, Func<Vector3, Vector2> uvf = null)
        {
            A(p[0]); int b = v.Count;
            foreach (var q in p) P(q, nn, 0f, uvf != null ? uvf(q) : default);
            for (int i = 1; i < p.Count - 1; i++) T(b, b + i, b + i + 1);
        }

        // 면은 각지게, 잉크 테두리는 둥글게 부풀도록 테두리용 법선을 따로 담음(uv0에 8면체로 접어서 +2)
        int PO(Vector3 p, Vector3 nn, Vector3 on)
        {
            var d = m.MultiplyVector(on).normalized;
            float s = Mathf.Abs(d.x) + Mathf.Abs(d.y) + Mathf.Abs(d.z);
            float ox = d.x / s, oy = d.y / s;
            if (d.z < 0f) { float t = (1f - Mathf.Abs(oy)) * (ox >= 0f ? 1f : -1f); oy = (1f - Mathf.Abs(ox)) * (oy >= 0f ? 1f : -1f); ox = t; }
            return P(p, nn, sway, new Vector2(ox + 2f, oy + 2f));
        }

        // ───────── 도형

        /// 각진 결정: 옆면이 납작한 기둥 + 뾰족한 끝. rot의 위쪽으로 자람
        public void Crystal(Vector3 at, Quaternion rot, float r, float len, int sides = 6, float tip = 0.32f, float foot = 0.72f)
        {
            Push(at, rot);
            float y1 = len * (1f - tip);
            Vector3 D(int i) { float a = i * Mathf.PI * 2f / sides; return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = D(i), b = D(i + 1), nn = (a + b).normalized;
                float w = 1f + 0.16f * ((i & 1) == 0 ? 1f : -1f);
                var apex = new Vector3(r * 0.18f, len, r * 0.1f);
                Q(PO(a * r * foot, nn, a), PO(b * r * foot, nn, b), PO(b * r + Vector3.up * y1, nn, b), PO(a * r + Vector3.up * y1, nn, a));
                var tn = Vector3.Cross(b - a, apex - (a * r + Vector3.up * y1)).normalized; if (tn.y < 0f) tn = -tn;
                T(PO(a * r + Vector3.up * y1, tn, a), PO(b * r + Vector3.up * y1, tn, b), PO(apex, tn, Vector3.up));
            }
            Pop();
        }

        /// 바닥에 그린 고리(무늬). a0 ~ a1 = 각도(라디안)
        public void Annulus(Vector3 at, float r0, float r1, int seg = 40, float a0 = 0f, float a1 = Mathf.PI * 2f)
        {
            A(at); float ik = ink; ink = 0f; int b = v.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)seg); var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                P(at + d * r0, Vector3.up, 0f); P(at + d * r1, Vector3.up, 0f);
            }
            for (int i = 0; i < seg; i++) Q(b + i * 2, b + i * 2 + 1, b + i * 2 + 3, b + i * 2 + 2);
            ink = ik;
        }

        /// 모서리를 깎은 상자(돌 · 판자). wob = 귀퉁이가 삐뚤어지는 정도(m), taper = 위쪽이 좁아지는 비율(음수면 넓어짐)
        public void Box(Vector3 ctr, Vector3 size, float bevel = 0.04f, Rng r = null, float wob = 0f, float taper = 0f)
        { A(ctr);
            var h = size * 0.5f;
            bevel = Mathf.Min(bevel, 0.42f * Mathf.Min(size.x, Mathf.Min(size.y, size.z)));
            var cs = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                var q = new Vector3((i & 1) != 0 ? h.x : -h.x, (i & 2) != 0 ? h.y : -h.y, (i & 4) != 0 ? h.z : -h.z);
                if ((i & 2) != 0) { q.x *= 1f - taper; q.z *= 1f - taper; }
                if (r != null && wob > 0f) q += new Vector3(r.Range(-wob, wob), r.Range(-wob, wob), r.Range(-wob, wob));
                cs[i] = q;
            }
            var fn = new Vector3[6];
            for (int a = 0; a < 3; a++)
                for (int s = 0; s < 2; s++)
                {
                    int o = s << a, bb = 1 << ((a + 1) % 3), bc = 1 << ((a + 2) % 3);
                    var nn = Vector3.Cross(cs[o | bb | bc] - cs[o], cs[o | bc] - cs[o | bb]);
                    fn[a * 2 + s] = ((nn[a] > 0f) == (s == 1) ? nn : -nn).normalized;
                }
            int b0 = v.Count;
            for (int i = 0; i < 8; i++)
                for (int a = 0; a < 3; a++)
                {
                    int jb = i ^ (1 << ((a + 1) % 3)), jc = i ^ (1 << ((a + 2) % 3));
                    P(ctr + cs[i] + ((cs[jb] - cs[i]).normalized + (cs[jc] - cs[i]).normalized) * bevel, fn[a * 2 + ((i >> a) & 1)]);
                }
            int Id(int i, int a) => b0 + i * 3 + a;
            for (int a = 0; a < 3; a++)
            {
                int ba = 1 << a, a1 = (a + 1) % 3, a2 = (a + 2) % 3, bb = 1 << a1, bc = 1 << a2;
                for (int s = 0; s < 2; s++) { int o = s * ba; Q(Id(o, a), Id(o | bb, a), Id(o | bb | bc, a), Id(o | bc, a)); }
                for (int k = 0; k < 4; k++)
                {
                    int o = ((k & 1) != 0 ? bb : 0) | ((k & 2) != 0 ? bc : 0);
                    Q(Id(o, a1), Id(o | ba, a1), Id(o | ba, a2), Id(o, a2));
                }
            }
            for (int i = 0; i < 8; i++) T(Id(i, 0), Id(i, 1), Id(i, 2));
        }

        public void Box(Vector3 ctr, Vector3 size, Quaternion rot, float bevel = 0.04f, Rng r = null, float wob = 0f, float taper = 0f)
        {
            Push(ctr, rot); Box(Vector3.zero, size, bevel, r, wob, taper); Pop();
        }

        /// 돌림판: (반지름, 높이)를 아래 → 위로 늘어놓은 곡선을 돌림. 끝이 뚫려 있으면 뚜껑을 덮음. lobe = 골이 지는 정도, lobeN = 골 수
        public void Lathe(Vector3 at, int seg, float[] ry, float lobe = 0f, int lobeN = 0, float squash = 1f)
        { A(at);
            int k = ry.Length / 2, b0 = v.Count;
            Vector2 R(int i) { i = Mathf.Clamp(i, 0, k - 1); return new Vector2(ry[i * 2], ry[i * 2 + 1]); }
            for (int i = 0; i < k; i++)
            {
                var p = R(i); var d = R(i + 1) - R(i - 1);
                var nn = new Vector2(d.y, -d.x).normalized;
                if (i == 0 && p.x > 0.001f) nn = (nn + Vector2.down).normalized;
                if (i == k - 1 && p.x > 0.001f) nn = (nn + Vector2.up).normalized;
                float sw = sway; if (mode == 1f) { float hy = i / (float)(k - 1); sw *= 0.15f + 0.85f * hy; col = new Color(hy, 0f, 0f, 1f); }   // 불꽃: 위로 갈수록 크게 날름, 정점 색 r = 높이(색은 셰이더가 정함)
                for (int j = 0; j < seg; j++)
                {
                    float a = j * Mathf.PI * 2f / seg, ca = Mathf.Cos(a), sa = Mathf.Sin(a), rr = p.x * (1f + lobe * Mathf.Cos(a * lobeN));
                    P(at + new Vector3(ca * rr, p.y, sa * rr * squash), new Vector3(ca * nn.x, nn.y, sa * nn.x / squash), sw);
                }
            }
            for (int i = 0; i < k - 1; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = b0 + i * seg + j, b = b0 + i * seg + (j + 1) % seg;
                    Q(a, b, b + seg, a + seg);
                }
            if (R(0).x > 0.001f) { int o = P(at + Vector3.up * R(0).y, Vector3.down); for (int j = 0; j < seg; j++) T(o, b0 + j, b0 + (j + 1) % seg); }
            if (R(k - 1).x > 0.001f) { int o = P(at + Vector3.up * R(k - 1).y, Vector3.up); int e = b0 + (k - 1) * seg; for (int j = 0; j < seg; j++) T(o, e + j, e + (j + 1) % seg); }
        }

        /// 점들을 부드럽게 잇는 곡선(Catmull-Rom)
        public static Vector3[] Curve(int steps, params Vector3[] p)
        {
            var o = new List<Vector3>();
            for (int i = 0; i < p.Length - 1; i++)
            {
                Vector3 a = p[Mathf.Max(i - 1, 0)], b = p[i], d = p[i + 1], e = p[Mathf.Min(i + 2, p.Length - 1)];
                for (int s = 0; s < steps; s++)
                {
                    float k = s / (float)steps;
                    o.Add(0.5f * (2f * b + (d - a) * k + (2f * a - 5f * b + 4f * d - e) * k * k + (3f * b - a - 3f * d + e) * k * k * k));
                }
            }
            o.Add(p[p.Length - 1]);
            return o.ToArray();
        }

        /// 길을 따라가는 관(덩굴 · 밧줄 · 뿌리 · 뿔 · 고리). rad = 0~1 자리의 굵기, swayK = 흔들림이 걸리는 정도
        public void Tube(Vector3[] p, Func<float, float> rad, int seg = 8, Func<float, float> swayK = null)
        { A(p[p.Length / 2]);
            int k = p.Length, b0 = v.Count;
            var tan = (p[1] - p[0]).normalized;
            var side = Vector3.Cross(tan, Mathf.Abs(tan.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            for (int i = 0; i < k; i++)
            {
                var nt = (p[Mathf.Min(i + 1, k - 1)] - p[Mathf.Max(i - 1, 0)]).normalized;
                side = (Quaternion.FromToRotation(tan, nt) * side).normalized; tan = nt;
                var up = Vector3.Cross(side, tan);
                float s = i / (float)(k - 1), r = rad(s), w = swayK != null ? sway * swayK(s) : sway;
                for (int j = 0; j < seg; j++)
                {
                    float a = j * Mathf.PI * 2f / seg;
                    var d = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    P(p[i] + d * r, d, w);
                }
            }
            for (int i = 0; i < k - 1; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = b0 + i * seg + j, b = b0 + i * seg + (j + 1) % seg;
                    Q(a, b, b + seg, a + seg);
                }
            foreach (int e in new[] { 0, k - 1 })
            {
                float r = rad(e == 0 ? 0f : 1f);
                if (r < 0.003f) continue;
                var d = e == 0 ? (p[0] - p[1]).normalized : (p[k - 1] - p[k - 2]).normalized;
                int o = P(p[e] + d * r * 0.45f, d, swayK != null ? sway * swayK(e == 0 ? 0f : 1f) : sway);
                for (int j = 0; j < seg; j++) T(o, b0 + e * seg + j, b0 + e * seg + (j + 1) % seg);
            }
        }

        public void Rod(Vector3 a, Vector3 b, float r, int seg = 8) => Tube(new[] { a, b }, s => r, seg);

        /// 고리(사슬 · 손잡이 · 테). axis = 고리가 도는 축
        public void Ring(Vector3 at, Vector3 axis, float r, float thick, int seg = 16, float squash = 1f)
        { A(at);
            axis.Normalize();
            var a = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized; var b = Vector3.Cross(axis, a);
            int b0 = v.Count; const int S = 6;
            for (int i = 0; i < seg; i++)
            {
                float k = i * Mathf.PI * 2f / seg;
                var d = a * Mathf.Cos(k) + b * Mathf.Sin(k) * squash;
                for (int j = 0; j < S; j++)
                {
                    float q = j * Mathf.PI * 2f / S;
                    var nn = d.normalized * Mathf.Cos(q) + axis * Mathf.Sin(q);
                    P(at + d * r + nn * thick, nn);
                }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < S; j++)
                    Q(b0 + i * S + j, b0 + i * S + (j + 1) % S, b0 + (i + 1) % seg * S + (j + 1) % S, b0 + (i + 1) % seg * S + j);
        }

        /// 찌그러진 공. lump = 울퉁불퉁한 정도
        public void Ball(Vector3 at, Vector3 r, int seg = 14, float lump = 0f, float seed = 0f)
        { A(at);
            int rings = Mathf.Max(seg / 2, 4), b0 = v.Count;
            for (int i = 0; i <= rings; i++)
            {
                float a = Mathf.PI * i / rings;
                for (int j = 0; j < seg; j++)
                {
                    float b = Mathf.PI * 2f * j / seg;
                    var d = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                    float k = lump > 0f ? 1f + lump * (Mathf.PerlinNoise(d.x * 1.7f + seed + 9f, d.z * 1.7f + d.y * 1.3f + seed * 1.7f + 9f) - 0.5f) * 2f : 1f;
                    P(at + Vector3.Scale(d * k, r), new Vector3(d.x / r.x, d.y / r.y, d.z / r.z));
                }
            }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = b0 + i * seg + j, b = b0 + i * seg + (j + 1) % seg;
                    if (i > 0) T(a, b, b + seg);
                    if (i < rings - 1) T(a, b + seg, a + seg);
                    else if (i > 0) T(a, b, a + seg);
                }
        }

        public void Ball(Vector3 at, float r, int seg = 14) => Ball(at, Vector3.one * r, seg);

        /// 2D 도형(x, y)을 z0 ~ z1로 밀어낸 판(간판 · 톱니 · 방패 · 아치). 앞 = +z
        public void Slab(Vector2[] p, float z0, float z1, float bevel = 0.02f)
        {
            if (Area(p) < 0f) Array.Reverse(p);
            int k = p.Length, b0 = v.Count;
            bevel = Mathf.Min(bevel, (z1 - z0) * 0.45f);
            for (int i = 0; i < k; i++)
            {
                Vector2 e1 = (p[i] - p[(i + k - 1) % k]).normalized, e2 = (p[(i + 1) % k] - p[i]).normalized;
                Vector2 n1 = new Vector2(e1.y, -e1.x), n2 = new Vector2(e2.y, -e2.x), s = (n1 + n2).normalized;
                var q = p[i] - s * bevel / Mathf.Max(Vector2.Dot(s, n1), 0.35f);
                var sn = new Vector3(s.x, s.y, 0f);
                P(new Vector3(q.x, q.y, z1), Vector3.forward); P(new Vector3(p[i].x, p[i].y, z1 - bevel), sn);
                P(new Vector3(p[i].x, p[i].y, z0 + bevel), sn); P(new Vector3(q.x, q.y, z0), Vector3.back);
            }
            for (int i = 0; i < k; i++)
            {
                int a = b0 + i * 4, b = b0 + (i + 1) % k * 4;
                for (int j = 0; j < 3; j++) Q(a + j, b + j, b + j + 1, a + j + 1);
            }
            foreach (var (a, b, d) in Ears(p)) { T(b0 + a * 4, b0 + b * 4, b0 + d * 4); T(b0 + a * 4 + 3, b0 + b * 4 + 3, b0 + d * 4 + 3); }
        }

        /// 천 · 깃발 · 종이: 0~1 격자 함수. 앞뒤 두 면. 색 함수를 주면 무늬를 넣음
        public void Sheet(int nu, int nv, Func<float, float, Vector3> f, Func<float, float, float> sw = null, Func<float, float, Color> cf = null, bool both = true)
        { A(f(0.5f, 0.5f));
            float ik = ink; ink = 0f; var c0 = col;
            for (int face = 0; face < (both ? 2 : 1); face++)
            {
                int b0 = v.Count;
                for (int i = 0; i <= nu; i++)
                    for (int j = 0; j <= nv; j++)
                    {
                        float a = i / (float)nu, b = j / (float)nv; const float E = 0.02f;
                        var nn = Vector3.Cross(f(Mathf.Min(a + E, 1f), b) - f(Mathf.Max(a - E, 0f), b), f(a, Mathf.Min(b + E, 1f)) - f(a, Mathf.Max(b - E, 0f))).normalized;
                        if (nn.sqrMagnitude < 0.5f)   // 한 점으로 모이는 끝: 안쪽 자리의 법선을 씀
                        {
                            float a2 = Mathf.Lerp(a, 0.5f, 0.2f), b2 = Mathf.Lerp(b, 0.5f, 0.2f);
                            nn = Vector3.Cross(f(a2 + E, b2) - f(a2 - E, b2), f(a2, b2 + E) - f(a2, b2 - E)).normalized;
                            if (nn.sqrMagnitude < 0.5f) nn = Vector3.up;
                        }
                        if (face == 1) nn = -nn;
                        if (cf != null) { col = cf(a, b); if (face == 1) col = Color.Lerp(col, Color.black, 0.18f); }
                        P(f(a, b), nn, sw != null ? sway * sw(a, b) : 0f);
                    }
                for (int i = 0; i < nu; i++)
                    for (int j = 0; j < nv; j++) { int a = b0 + i * (nv + 1) + j; Q(a, a + nv + 1, a + nv + 2, a + 1); }
            }
            ink = ik; col = c0;
        }

        /// 평면 그림(바닥 무늬 · 벽 낙서): o에서 ux · uy 방향으로 놓은 2D 도형. 테두리 잉크 없음
        public void Plate(Vector3 o, Vector3 ux, Vector3 uy, Vector2[] p, Vector3? nrm = null)
        {
            float ik = ink; ink = 0f;
            var nn = nrm ?? Vector3.Cross(uy, ux).normalized; int b0 = v.Count;
            foreach (var q in p) P(o + ux * q.x + uy * q.y, nn, 0f);
            foreach (var (a, b, d) in Ears(Area(p) < 0f ? Rev(p) : p, Area(p) < 0f)) T(b0 + a, b0 + b, b0 + d);
            ink = ik;
        }

        /// 바닥에 놓는 납작한 도형(x, z)
        public void Flat(Vector2[] p, float y) => Plate(Vector3.up * y, Vector3.right, Vector3.forward, p);

        /// 끝이 가늘어지는 붓질(금 · 거미줄 · 낙서). w = 가운데 굵기
        public void Stroke(Vector3 nn, float w, params Vector3[] p)
        { A(p[0]);
            float ik = ink; ink = 0f; int b0 = v.Count, k = p.Length;
            for (int i = 0; i < k; i++)
            {
                var d = (p[Mathf.Min(i + 1, k - 1)] - p[Mathf.Max(i - 1, 0)]).normalized;
                var s = Vector3.Cross(nn, d).normalized; float a = i / (float)(k - 1), g = w * 0.5f * Mathf.Lerp(0.15f, 1f, Mathf.Sin(a * Mathf.PI));
                P(p[i] + s * g, nn, 0f); P(p[i] - s * g, nn, 0f);
            }
            for (int i = 0; i < k - 1; i++) Q(b0 + i * 2, b0 + i * 2 + 1, b0 + i * 2 + 3, b0 + i * 2 + 2);
            ink = ik;
        }

        // ───────── 2D 도우미

        public static Vector2[] Pts(params float[] a) { var o = new Vector2[a.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = new Vector2(a[i * 2], a[i * 2 + 1]); return o; }

        public static Vector2[] Ngon(int k, float rx, float ry, float jag = 0f, Rng r = null, float turn = 0f, float ox = 0f, float oy = 0f)
        {
            var o = new Vector2[k];
            for (int i = 0; i < k; i++)
            {
                float a = i * Mathf.PI * 2f / k + turn, s = r != null ? 1f + r.Range(-jag, jag) : 1f;
                o[i] = new Vector2(ox + Mathf.Cos(a) * rx * s, oy + Mathf.Sin(a) * ry * s);
            }
            return o;
        }

        static Vector2[] Rev(Vector2[] p) { var q = (Vector2[])p.Clone(); Array.Reverse(q); return q; }
        static float Area(Vector2[] p) { float s = 0f; for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = p[(i + 1) % p.Length]; s += a.x * b.y - b.x * a.y; } return s * 0.5f; }

        /// 귀 자르기 삼각 분할(반시계). flip = 뒤집은 배열로 넣었을 때 번호를 되돌림
        static List<(int, int, int)> Ears(Vector2[] p, bool flip = false)
        {
            var id = new List<int>(); for (int i = 0; i < p.Length; i++) id.Add(i);
            var o = new List<(int, int, int)>(); int guard = p.Length * p.Length + 8;
            float X(Vector2 a, Vector2 b, Vector2 d) => (b.x - a.x) * (d.y - a.y) - (b.y - a.y) * (d.x - a.x);
            int F(int i) => flip ? p.Length - 1 - i : i;
            for (int i = 0; id.Count > 3 && guard-- > 0; i++)
            {
                int k = id.Count, a = id[(i + k - 1) % k], b = id[i % k], d = id[(i + 1) % k];
                if (X(p[a], p[b], p[d]) <= 1e-7f) { if (guard > id.Count) continue; }
                bool clear = true;
                foreach (int q in id)
                    if (q != a && q != b && q != d && X(p[a], p[b], p[q]) >= 0f && X(p[b], p[d], p[q]) >= 0f && X(p[d], p[a], p[q]) >= 0f) { clear = false; break; }
                if (!clear) continue;
                o.Add((F(a), F(b), F(d))); id.RemoveAt(i % k); i = Mathf.Max(i % k - 2, -1);
            }
            if (id.Count == 3) o.Add((F(id[0]), F(id[1]), F(id[2])));
            return o;
        }

        // ───────── 굽기

        /// 한 메시로. 바닥에 가까운 정점은 조금 어둡게(땅에 붙어 보이게), 위쪽은 살짝 밝게.
        public MeshRenderer Bake(Transform parent, string name, Material mat, bool shadows = true, bool grade = true)
        {
            if (v.Count == 0) return null;
            if (grade)
                for (int i = 0; i < v.Count; i++)
                {
                    if (c[i].a > 90 || (x[i].x <= 0f && v[i].y < 0.06f)) continue;
                    float k = Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(v[i].y / 0.8f)) + 0.07f * Mathf.Clamp01((v[i].y - 0.8f) / 2.6f);
                    Color q = c[i]; float a = q.a; q *= k; q.a = a; c[i] = q;
                }
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetColors(c); mesh.SetUVs(0, uv); mesh.SetUVs(1, x); mesh.SetUVs(2, an); mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return r;
        }
    }
}
