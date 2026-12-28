using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 만화풍 재질과 기본 도형(코드로 만든 메시)을 만드는 도우미. Godot 판 Toon과 같은 역할.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class Toon
    {
        public static readonly Color OUTLINE = G.C("2a2138");
        static Shader _toon, _fx, _flare;
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        public static Shader ToonShader => _toon ? _toon : (_toon = Load("Ptc/Toon"));
        public static Shader FxShader => _fx ? _fx : (_fx = Load("Ptc/Fx"));
        public static Shader FlareShader => _flare ? _flare : (_flare = Load("Ptc/Flare"));
        static Shader _cartoon;
        public static Shader CartoonShader => _cartoon ? _cartoon : (_cartoon = Load("Ptc/CartoonFx"));
        static Shader _word, _ghost, _signal, _dashGhost, _dashStreak;
        static Shader _map, _mapMist, _mapSky, _mapHalo;
        public static Shader MapShader => _map ? _map : (_map = Load("Ptc/Map"));
        public static Shader MapMistShader => _mapMist ? _mapMist : (_mapMist = Load("Ptc/MapMist"));
        public static Shader MapSkyShader => _mapSky ? _mapSky : (_mapSky = Load("Ptc/MapSky"));
        public static Shader MapHaloShader => _mapHalo ? _mapHalo : (_mapHalo = Load("Ptc/MapHalo"));
        public static Shader GhostShader => _ghost ? _ghost : (_ghost = Load("Ptc/Ghost"));
        public static Shader DashGhostShader => _dashGhost ? _dashGhost : (_dashGhost = Load("Ptc/DashGhost"));
        public static Shader DashStreakShader => _dashStreak ? _dashStreak : (_dashStreak = Load("Ptc/DashStreak"));
        public static Shader SignalShader => _signal ? _signal : (_signal = Load("Ptc/Signal"));
        public static Shader WordShader => _word ? _word : (_word = Load("Ptc/ComicWord"));

        static Shader _echoWall;
        static Shader _burn; public static Shader BurnShader => _burn ? _burn : (_burn = Load("Ptc/Burn"));   // 룬 바닥 불
        public static Shader EchoWallShader => _echoWall ? _echoWall : (_echoWall = Load("Ptc/EchoWall"));

        static Shader Load(string n)
        {
            var s = Shader.Find(n);
            if (s == null) Debug.LogError("셰이더를 찾지 못함: " + n);
            return s;
        }

        public static Material Mat(Color c, bool outline = true, float emission = 0f, float grow = 0.03f)
        {
            var m = new Material(ToonShader);
            m.SetColor("_BaseColor", c);
            m.SetColor("_EmissionColor", c * emission);
            m.SetFloat("_Outline", outline ? grow : 0f);
            m.SetColor("_OutlineColor", OUTLINE);
            return m;
        }

        public enum Blend { Alpha, Add }

        public static Material Unshaded(Color c, Blend b = Blend.Alpha, bool depthTest = true)
        {
            var m = new Material(FxShader);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Src", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_Dst", b == Blend.Add ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZTest", depthTest ? (float)UnityEngine.Rendering.CompareFunction.LessEqual : (float)UnityEngine.Rendering.CompareFunction.Always);
            m.renderQueue = 3000;
            return m;
        }

        public static GameObject Node(Transform parent, string name, Vector3 pos)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            return g;
        }

        public static MeshRenderer Add(Transform parent, Mesh mesh, Color c, Vector3 pos, bool outline = true, float emission = 0f)
        {
            return AddMat(parent, mesh, Mat(c, outline, emission), pos);
        }

        public static MeshRenderer AddMat(Transform parent, Mesh mesh, Material m, Vector3 pos, bool shadows = true)
        {
            var g = new GameObject(mesh.name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        // ───────── 메시 (모두 원점 중심, Godot 기본 도형과 같은 치수)

        public static Mesh Sphere(float r, int seg = 24)
        {
            string key = $"s{r}_{seg}";
            if (cache.TryGetValue(key, out var m) && m) return m;   // 플레이를 끝내면 메시가 지워지므로 살아 있을 때만
            int rings = Mathf.Max(seg / 2, 3);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= rings; i++)
            {
                float a = Mathf.PI * i / rings;
                for (int j = 0; j <= seg; j++)
                {
                    float b = Mathf.PI * 2f * j / seg;
                    var d = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                    v.Add(d * r); n.Add(d);
                }
            }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a0 = i * (seg + 1) + j, a1 = a0 + seg + 1;
                    t.Add(a0); t.Add(a0 + 1); t.Add(a1);
                    t.Add(a0 + 1); t.Add(a1 + 1); t.Add(a1);
                }
            return Store(key, "sphere", v, n, t);
        }

        /// 원기둥/원뿔(top·bottom 반지름이 다를 수 있음), 높이 h, 가운데가 원점
        public static Mesh Cyl(float top, float bottom, float h, int seg = 24)
        {
            string key = $"c{top}_{bottom}_{h}_{seg}";
            if (cache.TryGetValue(key, out var m) && m) return m;   // 플레이를 끝내면 메시가 지워지므로 살아 있을 때만
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            float slope = (bottom - top) / h;
            for (int j = 0; j <= seg; j++)
            {
                float b = Mathf.PI * 2f * j / seg;
                var dir = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                var nn = new Vector3(dir.x, slope, dir.z).normalized;
                v.Add(dir * top + Vector3.up * h * 0.5f); n.Add(nn);
                v.Add(dir * bottom - Vector3.up * h * 0.5f); n.Add(nn);
            }
            for (int j = 0; j < seg; j++)
            {
                int a = j * 2;
                t.Add(a); t.Add(a + 2); t.Add(a + 1);
                t.Add(a + 2); t.Add(a + 3); t.Add(a + 1);
            }
            Cap(v, n, t, top, h * 0.5f, seg, true);
            Cap(v, n, t, bottom, -h * 0.5f, seg, false);
            return Store(key, "cyl", v, n, t);
        }

        static void Cap(List<Vector3> v, List<Vector3> n, List<int> t, float r, float y, int seg, bool up)
        {
            if (r <= 0.0001f) return;
            int c = v.Count;
            var nn = up ? Vector3.up : Vector3.down;
            v.Add(new Vector3(0, y, 0)); n.Add(nn);
            for (int j = 0; j <= seg; j++)
            {
                float b = Mathf.PI * 2f * j / seg;
                v.Add(new Vector3(Mathf.Cos(b) * r, y, Mathf.Sin(b) * r)); n.Add(nn);
            }
            for (int j = 0; j < seg; j++)
            {
                if (up) { t.Add(c); t.Add(c + j + 2); t.Add(c + j + 1); }
                else { t.Add(c); t.Add(c + j + 1); t.Add(c + j + 2); }
            }
        }

        public static Mesh Box(Vector3 s)
        {
            string key = $"b{s.x}_{s.y}_{s.z}";
            if (cache.TryGetValue(key, out var m) && m) return m;   // 플레이를 끝내면 메시가 지워지므로 살아 있을 때만
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            Vector3 h = s * 0.5f;
            void Face(Vector3 nrm, Vector3 u, Vector3 w)
            {
                int c = v.Count;
                Vector3 o = Vector3.Scale(nrm, h);
                Vector3 uu = Vector3.Scale(u, h), ww = Vector3.Scale(w, h);
                v.Add(o - uu - ww); v.Add(o + uu - ww); v.Add(o + uu + ww); v.Add(o - uu + ww);
                for (int i = 0; i < 4; i++) n.Add(nrm);
                t.Add(c); t.Add(c + 2); t.Add(c + 1); t.Add(c); t.Add(c + 3); t.Add(c + 2);
            }
            Face(Vector3.up, Vector3.right, Vector3.forward);
            Face(Vector3.down, Vector3.forward, Vector3.right);
            Face(Vector3.right, Vector3.forward, Vector3.up);
            Face(Vector3.left, Vector3.up, Vector3.forward);
            Face(Vector3.forward, Vector3.up, Vector3.right);
            Face(Vector3.back, Vector3.right, Vector3.up);
            return Store(key, "box", v, n, t);
        }

        /// 도넛(반지름 inner~outer), XZ 평면에 누움
        public static Mesh Torus(float inner, float outer, int rings = 40, int segs = 12)
        {
            string key = $"t{inner}_{outer}_{rings}_{segs}";
            if (cache.TryGetValue(key, out var m) && m) return m;   // 플레이를 끝내면 메시가 지워지므로 살아 있을 때만
            float R = (inner + outer) * 0.5f, r = (outer - inner) * 0.5f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= rings; i++)
            {
                float a = Mathf.PI * 2f * i / rings;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (int j = 0; j <= segs; j++)
                {
                    float b = Mathf.PI * 2f * j / segs;
                    var nn = dir * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    v.Add(dir * R + nn * r); n.Add(nn);
                }
            }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < segs; j++)
                {
                    int a0 = i * (segs + 1) + j, a1 = a0 + segs + 1;
                    t.Add(a0); t.Add(a0 + 1); t.Add(a1);
                    t.Add(a0 + 1); t.Add(a1 + 1); t.Add(a1);
                }
            return Store(key, "torus", v, n, t);
        }

        /// 캡슐(반지름 r, 전체 높이 h) — 반구 두 개 + 원기둥
        public static Mesh Capsule(float r, float h, int seg = 16)
        {
            string key = $"p{r}_{h}_{seg}";
            if (cache.TryGetValue(key, out var m) && m) return m;   // 플레이를 끝내면 메시가 지워지므로 살아 있을 때만
            int half = seg / 2;
            float mid = Mathf.Max(h * 0.5f - r, 0f);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            int rows = 0;
            for (int i = 0; i <= half * 2 + 1; i++)
            {
                bool top = i <= half;
                float a = top ? Mathf.PI * 0.5f * i / half : Mathf.PI * 0.5f + Mathf.PI * 0.5f * (i - half - 1) / half;
                float yoff = top ? mid : -mid;
                for (int j = 0; j <= seg; j++)
                {
                    float b = Mathf.PI * 2f * j / seg;
                    var d = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                    v.Add(d * r + Vector3.up * yoff); n.Add(d);
                }
                rows++;
            }
            for (int i = 0; i < rows - 1; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a0 = i * (seg + 1) + j, a1 = a0 + seg + 1;
                    t.Add(a0); t.Add(a0 + 1); t.Add(a1);
                    t.Add(a0 + 1); t.Add(a1 + 1); t.Add(a1);
                }
            return Store(key, "capsule", v, n, t);
        }

        public static Mesh Quad()
        {
            if (cache.TryGetValue("quad", out var m) && m) return m;
            m = new Mesh { name = "quad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            cache["quad"] = m;
            return m;
        }

        static Mesh Store(string key, string name, List<Vector3> v, List<Vector3> n, List<int> t)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetNormals(n);
            var cols = new Color[v.Count];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
            m.colors = cols;
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            cache[key] = m;
            return m;
        }
    }
}
