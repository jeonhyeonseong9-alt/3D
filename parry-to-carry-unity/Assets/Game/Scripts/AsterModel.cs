using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Ptc
{
    /// 용사 모델(사용자 Blender 파일 「용사5」의 Aster). tools/blender/export_aster.py가 만든 Resources/Models/aster.bytes를 읽음.
    /// 부위: body · legL · legR · cape(기준점 = 붙는 곳) · hand · hilt · blade(검 공간: 손잡이 = 원점, 칼끝 = +y).
    /// 색은 Blender 재질의 색 띠(밝은 쪽)를 옮겨 와 PtcToon으로 칠함. 눈 · 볼은 UV 텍스처.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class AsterModel
    {
        public class Part { public string name; public Vector3 pivot; public Mesh mesh; public string[] mats; }

        static Dictionary<string, Part> parts;
        static Dictionary<string, Vector3> anchors;
        static Texture2D eyes;

        /// Blender 재질 이름 → 색(Blender 색 띠의 두 번째 칸 = 중간 밝기, 선형 값 → 쓸 때 감마로 바꿈). 피부만 밝은 칸.
        static Dictionary<string, Color> COL = new Dictionary<string, Color>   // readonly 금지(AutoStaticsCleanup 생성기)
        {
            { "blue", new Color(0.149f, 0.14f, 0.394f) }, { "blush", new Color(0.724f, 0.485f, 0.666f) },
            { "dusk", new Color(0.045f, 0.038f, 0.111f) }, { "edge", new Color(0.521f, 0.455f, 0.726f) },
            { "gold", new Color(0.618f, 0.413f, 0.394f) }, { "ice", new Color(0.744f, 0.66f, 0.854f) },
            { "ink", new Color(0.106f, 0.064f, 0.156f) }, { "milk", new Color(0.784f, 0.63f, 0.803f) },
            { "night", new Color(0.068f, 0.059f, 0.168f) }, { "pewter", new Color(0.349f, 0.299f, 0.465f) },
            { "ribbon", new Color(0.085f, 0.071f, 0.214f) }, { "rose", new Color(0.764f, 0.596f, 0.781f) },
            { "skin", new Color(0.993f, 0.882f, 0.887f) }, { "steel", new Color(0.248f, 0.208f, 0.394f) },
            { "tan", new Color(0.385f, 0.269f, 0.282f) }, { "trim", new Color(0.673f, 0.591f, 0.803f) },
        };
        public const string EYES = "Aster · Eyes & cheeks";

        public static Color ColorOf(string mat) => COL.TryGetValue(mat, out var c) ? c.gamma : Color.white;

        public static bool Load()
        {
            if (parts != null)
            {
                bool alive = true;
                foreach (var p in parts.Values) if (!p.mesh) { alive = false; break; }   // 플레이를 끝내면 실행 중 만든 메시가 지워짐
                if (alive) return true;
            }
            var ta = Resources.Load<TextAsset>("Models/aster");
            if (!ta) return false;
            parts = new Dictionary<string, Part>();
            anchors = new Dictionary<string, Vector3>();
            using (var r = new BinaryReader(new MemoryStream(ta.bytes)))
            {
                if (new string(r.ReadChars(4)) != "PTCM") return false;
                int np = r.ReadInt32();
                for (int i = 0; i < np; i++)
                {
                    var p = new Part { name = Str(r), pivot = V3(r) };
                    int nv = r.ReadInt32();
                    var pos = new Vector3[nv]; var nor = new Vector3[nv]; var uv = new Vector2[nv];
                    for (int k = 0; k < nv; k++) pos[k] = V3(r);
                    for (int k = 0; k < nv; k++) nor[k] = V3(r);
                    for (int k = 0; k < nv; k++) uv[k] = new Vector2(r.ReadSingle(), r.ReadSingle());
                    if (p.name == "body") WidenBackOfHead(pos, nor);
                    Deepen(p, pos, nor);
                    int ns = r.ReadInt32();
                    var m = new Mesh { name = "aster_" + p.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    m.vertices = pos; m.normals = nor; m.uv = uv;
                    m.subMeshCount = ns;
                    p.mats = new string[ns];
                    for (int s = 0; s < ns; s++)
                    {
                        p.mats[s] = Str(r);
                        int nt = r.ReadInt32();
                        var tri = new int[nt];
                        for (int k = 0; k < nt; k++) tri[k] = r.ReadInt32();
                        for (int k = 0; k < nt; k += 3) { int sw = tri[k + 1]; tri[k + 1] = tri[k + 2]; tri[k + 2] = sw; }   // 축을 바꿔 뒤집힌 앞면을 되돌림(Unity 앞면 = 시계 방향)
                        m.SetTriangles(tri, s, false);
                    }
                    m.RecalculateBounds();
                    p.mesh = m;
                    parts[p.name] = p;
                }
                int na = r.ReadInt32();
                for (int i = 0; i < na; i++) { var an = Str(r); var av = V3(r); av.z -= Back(av.z); anchors[an] = av; }
            }
            if (!eyes) eyes = AddGlint(Resources.Load<Texture2D>("Models/AsterEyes"));
            return true;
        }

        public static Part Get(string name) => parts != null && parts.TryGetValue(name, out var p) ? p : null;
        public static Vector3 Anchor(string name) => anchors != null && anchors.TryGetValue(name, out var v) ? v : Vector3.zero;

        /// 부위 메시를 parent 아래에 붙임(재질은 부위 · 재질마다 새로). 만든 재질은 mats에 이름별로 모음.
        public static MeshRenderer Attach(Transform parent, string name, Vector3 localPos, Dictionary<string, List<Material>> mats, float outline = 0.012f)
        {
            var p = Get(name);
            if (p == null) return null;
            var go = new GameObject("aster_" + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = p.mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var arr = new Material[p.mats.Length];
            for (int i = 0; i < arr.Length; i++)
            {
                string mn = p.mats[i];
                var m = Toon.Mat(mn == EYES ? Color.white : ColorOf(mn), true, 0f, outline);
                if (mn == EYES && eyes) { m.SetTexture("_BaseMap", eyes); m.SetVector("_TriScale", new Vector4(0, 0, 0, -1f)); m.SetFloat("_Spec", 0.3f); }
                arr[i] = m;
                if (mats != null)
                {
                    if (!mats.TryGetValue(mn, out var l)) mats[mn] = l = new List<Material>();
                    l.Add(m);
                }
            }
            mr.sharedMaterials = arr;
            return mr;
        }

        /// 뒤통수 폭을 넓힘(사용자 조정 2026-12-21): 머리 높이에서 뒤로 갈수록 좌우로 최대 HEAD_BACK_WIDEN만큼 벌림. 얼굴 쪽은 그대로.
        public const float HEAD_BACK_WIDEN = 0.12f;
        static void WidenBackOfHead(Vector3[] pos, Vector3[] nor)
        {
            for (int i = 0; i < pos.Length; i++)
            {
                var v = pos[i];
                float h = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.95f, 1.1f, v.y));   // 목 위부터
                float b = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.06f, -0.2f, v.z));   // 머리 가운데보다 뒤
                float s = 1f + HEAD_BACK_WIDEN * h * b;
                if (s <= 1.0001f) continue;
                pos[i] = new Vector3(v.x * s, v.y, v.z);
                var n = nor[i];
                nor[i] = new Vector3(n.x / s, n.y, n.z).normalized;
            }
        }

        /// 옆에서 본 몸 두께를 뒤쪽으로 아주 조금 늘림(사용자 조정 2026-12-23, 「용사 수정」 그림의 화살표). 앞면은 그대로, 묶은 머리는 모양 그대로 밀리기만 함.
        /// 망토는 어깨에 겹치는 부분만 몸과 똑같이 움직이고(다르게 움직이면 겹친 면이 어긋나 점선이 생김), 뒤로 펄럭이는 부분은 모양 그대로 밀리기만 함. 검 · 손도 모양은 그대로.
        public const float DEEPEN = 0.09f;
        static float Back(float z) => DEEPEN * Mathf.Clamp(0.12f - z, 0f, 0.3f);
        static void Deepen(Part p, Vector3[] pos, Vector3[] nor)
        {
            if (p.name == "blade" || p.name == "hilt") return;   // 손을 따라감
            float pz = p.pivot.z;
            if (p.name != "body") p.pivot.z = pz - Back(pz);   // 몸은 늘 원점에 붙으므로 기준점을 옮기면 다리 · 망토와 어긋남
            if (p.name == "hand") return;
            for (int i = 0; i < pos.Length; i++)
            {
                float z = pz + pos[i].z;
                pos[i].z = z - Back(z) - p.pivot.z;
                if (z < 0.12f && z > -0.18f) nor[i] = new Vector3(nor[i].x, nor[i].y, nor[i].z / (1f + DEEPEN)).normalized;
            }
        }

        /// 눈동자에 작은 안광(사용자 2026-12-23): 왼쪽 위 큰 점 + 오른쪽 아래 작은 점. 원본 그림은 두고 실행 중 복사본에만 그림.
        static Texture2D AddGlint(Texture2D src)
        {
            if (!src) return null;
            int w = src.width, h = src.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "AsterEyesGlint", wrapMode = src.wrapMode, anisoLevel = 4 };
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            foreach (float u in new[] { 0.282f, 0.658f })   // 두 눈동자의 왼쪽(화면 기준)
            {
                Dot(t, u, 0.312f, 0.0165f, 0.0225f);
                Dot(t, u + 0.062f, 0.247f, 0.0085f, 0.0105f);
            }
            t.Apply(true, true);
            return t;
        }

        /// 가장자리가 부드러운 흰 타원(좌표 · 크기는 그림 크기에 대한 비율)
        static void Dot(Texture2D t, float u, float v, float ru, float rv)
        {
            int w = t.width, h = t.height;
            for (int y = (int)((v - rv) * h) - 1; y <= (v + rv) * h + 1; y++)
                for (int x = (int)((u - ru) * w) - 1; x <= (u + ru) * w + 1; x++)
                {
                    float dx = (x / (float)w - u) / ru, dy = (y / (float)h - v) / rv;
                    float a = Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) * ru * w * 0.7f);
                    if (a > 0f) t.SetPixel(x, y, Color.Lerp(t.GetPixel(x, y), Color.white, a));
                }
        }

        static string Str(BinaryReader r) { int n = r.ReadInt32(); return System.Text.Encoding.UTF8.GetString(r.ReadBytes(n)); }
        static Vector3 V3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    }
}
