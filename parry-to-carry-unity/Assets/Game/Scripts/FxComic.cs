using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 만화 이펙트 재료: 「PARRY!」 색(흰 · 노랑 · 진분홍 · 하늘 · 파랑)과 잉크 테두리가 들어간 메시들.
    /// 메시 정점 색 규칙(Ptc/Fx의 _InkMode): r = 색칠(1) / 잉크(0), g = 하얗게 섞는 정도, a = 투명도.
    public partial class Fx
    {
        public static readonly Color C_WHITE = G.C("fff8e8"), C_YELLOW = G.C("ffd84a"), C_PINK = G.C("ff4f6d"),
            C_CYAN = G.C("7af0ff"), C_BLUE = G.C("2f6bff");

        const byte K_DOT = 0, K_SHARD = 1, K_STAR = 2;
        static Mesh _dot, _shardM, _star, _ringA, _ringB, _arc2;
        static readonly Dictionary<Mesh, Mesh> tinted = new Dictionary<Mesh, Mesh>();

        /// 잉크 모드 무광 재질(알파 섞기)
        public static Material InkMat(Color c, bool depthTest = true)
        {
            var m = Toon.Unshaded(c, Toon.Blend.Alpha, depthTest);
            m.SetFloat("_InkMode", 1f);
            return m;
        }

        /// 기존 도형(정점 색 흰색)을 잉크 모드에서 「색칠」로 보이게 정점 색만 바꾼 사본
        public static Mesh Tinted(Mesh src)
        {
            if (tinted.TryGetValue(src, out var m) && m) return m;
            m = Object.Instantiate(src);
            var cols = new Color[m.vertexCount];
            for (int i = 0; i < cols.Length; i++) cols[i] = new Color(1f, 0f, 0f, 1f);
            m.colors = cols;
            tinted[src] = m;
            return m;
        }

        /// 파편 색: 대부분 주어진 색, 가끔 흰색, 가끔 어울리는 반대 색(빨강 계열 → 하늘, 파랑 계열 → 분홍, 나머지 → 노랑)
        static Color PickColor(Color c)
        {
            float u = Random.value;
            if (u < 0.16f) return C_WHITE;
            if (u < 0.3f) return Accent(c);
            return c;
        }

        static Color Accent(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out _);
            if (s < 0.25f) return C_YELLOW;
            if (h < 0.06f || h > 0.85f) return C_CYAN;
            if (h > 0.42f && h < 0.75f) return C_PINK;
            if (h < 0.2f) return C_PINK;
            return C_YELLOW;
        }

        static Mesh DotMesh() => _dot ? _dot : (_dot = Tinted(Toon.Sphere(1f, 6)));

        /// 길쭉한 마름모 조각(앞쪽 끝이 하얗게). 날아가는 방향(+z)으로 늘어남.
        static Mesh ShardMesh()
        {
            if (_shardM) return _shardM;
            var v = new List<Vector3>(); var col = new List<Color>(); var t = new List<int>();
            var tip = new Vector3(0, 0, 1f); var tail = new Vector3(0, 0, -0.8f);
            var eq = new[] { new Vector3(0.32f, 0, 0), new Vector3(0, 0.32f, 0), new Vector3(-0.32f, 0, 0), new Vector3(0, -0.32f, 0) };
            Color cc = new Color(1, 0, 0, 1), cw = new Color(1, 0.85f, 0, 1);
            for (int i = 0; i < 4; i++)
            {
                var a = eq[i]; var b = eq[(i + 1) % 4];
                foreach (var (p, c) in new[] { (tip, cw), (a, cc), (b, cc), (tail, cc), (b, cc), (a, cc) })
                { t.Add(v.Count); v.Add(p); col.Add(c); }
            }
            _shardM = new Mesh { name = "fxShard" };
            _shardM.SetVertices(v); _shardM.SetColors(col); _shardM.SetTriangles(t, 0);
            _shardM.RecalculateBounds();
            return _shardM;
        }

        /// 네 갈래 별(화면을 봄). 잉크 별을 조금 크게 뒤에 깔고, 가운데는 하얗게 반짝.
        static Mesh StarMesh()
        {
            if (_star) return _star;
            var v = new List<Vector3>(); var col = new List<Color>(); var t = new List<int>();
            void Star(float s, float z, Color edge, Color mid)
            {
                int c0 = v.Count;
                v.Add(new Vector3(0, 0, z)); col.Add(mid);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    float r = (i % 2 == 0 ? 1f : 0.3f) * s;
                    v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z)); col.Add(edge);
                }
                for (int i = 0; i < 8; i++) { t.Add(c0); t.Add(c0 + 1 + i); t.Add(c0 + 1 + (i + 1) % 8); }
            }
            Star(1.3f, 0.02f, new Color(0, 0, 0, 1), new Color(0, 0, 0, 1));
            Star(1f, 0f, new Color(1, 0, 0, 1), new Color(1, 0.8f, 0, 1));
            _star = new Mesh { name = "fxStar" };
            _star.SetVertices(v); _star.SetColors(col); _star.SetTriangles(t, 0);
            _star.RecalculateBounds();
            return _star;
        }

        /// 납작한 고리(XZ 평면, 반지름 1): 안팎 테두리는 잉크, 가운데는 색, 안쪽 가장자리는 하얗게.
        /// dashed = 12조각으로 끊긴 고리
        static Mesh RingMesh(bool dashed)
        {
            if (dashed ? _ringB : _ringA) return dashed ? _ringB : _ringA;
            var v = new List<Vector3>(); var col = new List<Color>(); var t = new List<int>();
            float[] rs = { 0.78f, 0.81f, 0.86f, 0.96f, 1f };
            Color ink = new Color(0, 0, 0, 1);
            Color[] cs = { ink, new Color(1, 0.9f, 0, 1), new Color(1, 0, 0, 1), ink };
            int n = 48;
            for (int i = 0; i < n; i++)
            {
                if (dashed && i % 4 == 3) continue;
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                for (int b = 0; b < 4; b++)
                {
                    var p0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                    var p1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                    var q = new[] { p0 * rs[b], p0 * rs[b + 1], p1 * rs[b + 1], p1 * rs[b] };
                    int s = v.Count;
                    foreach (var p in q) { v.Add(p); col.Add(cs[b]); }
                    t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
                }
            }
            var m = new Mesh { name = dashed ? "fxRingDash" : "fxRing" };
            m.SetVertices(v); m.SetColors(col); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            if (dashed) _ringB = m; else _ringA = m;
            return m;
        }

        /// 베기 궤적(반지름 1, -1.5 ~ 1.5 rad): 안쪽은 옅은 색 → 진한 색 → 흰 날 → 바깥 잉크 테두리.
        /// 휘두른 방향 뒤쪽(시작)일수록 옅어지고 가늘어짐.
        static Mesh ArcMesh2()
        {
            if (_arc2) return _arc2;
            var v = new List<Vector3>(); var col = new List<Color>(); var t = new List<int>();
            float[] rs = { 0.42f, 0.74f, 0.88f, 0.95f, 1f };
            int n = 28;
            for (int i = 0; i < n; i++)
            {
                float k0 = (float)i / n, k1 = (float)(i + 1) / n;
                float a0 = Mathf.Lerp(-1.5f, 1.5f, k0), a1 = Mathf.Lerp(-1.5f, 1.5f, k1);
                for (int b = 0; b < 4; b++)
                {
                    // 시작 쪽은 안쪽 띠가 바깥으로 밀려 궤적이 가늘어짐
                    float in0 = Mathf.Lerp(rs[b], 1f, (1f - k0) * 0.55f), out0 = Mathf.Lerp(rs[b + 1], 1f, (1f - k0) * 0.55f);
                    float in1 = Mathf.Lerp(rs[b], 1f, (1f - k1) * 0.55f), out1 = Mathf.Lerp(rs[b + 1], 1f, (1f - k1) * 0.55f);
                    Color Band(float k, bool inner) => b switch
                    {
                        0 => new Color(1, 0, 0, (inner ? 0f : 0.55f) * k),
                        1 => new Color(1, 0, 0, 0.92f * k),
                        2 => new Color(1, 1, 0, Mathf.Min(1f, k * 1.4f)),
                        _ => new Color(0, 0, 0, Mathf.Min(1f, k * 1.4f)),
                    };
                    var d0 = new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0)); var d1 = new Vector3(Mathf.Sin(a1), 0, Mathf.Cos(a1));   // 예전 G.P(sin, 0, -cos)와 같은 방향(앞쪽)
                    int s = v.Count;
                    v.Add(d0 * in0); col.Add(Band(k0, true));
                    v.Add(d0 * out0); col.Add(Band(k0, false));
                    v.Add(d1 * out1); col.Add(Band(k1, false));
                    v.Add(d1 * in1); col.Add(Band(k1, true));
                    t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
                }
            }
            _arc2 = new Mesh { name = "fxArc" };
            _arc2.SetVertices(v); _arc2.SetColors(col); _arc2.SetTriangles(t, 0);
            _arc2.RecalculateNormals(); _arc2.RecalculateBounds();
            return _arc2;
        }
    }
}
