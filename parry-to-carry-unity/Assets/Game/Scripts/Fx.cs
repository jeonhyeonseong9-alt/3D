using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 불꽃, 고리, 베기 궤적, 섬광 같은 연출(Godot 판 Fx3D).
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class Fx : MonoBehaviour
    {
        struct Part { public Transform t; public Vector3 v; public float age, life, s0, damp, grav; }
        static Fx _i;
        readonly List<Part> parts = new List<Part>();
        static Mesh _arc;

        public static Fx I
        {
            get
            {
                if (_i == null) _i = new GameObject("Fx").AddComponent<Fx>();
                return _i;
            }
        }

        public static void Burst(Vector3 pos, Color c, int amount = 24, float speed = 6f, float size = 0.07f, float life = 0.55f, float gravity = -12f)
        {
            var mesh = Toon.Sphere(size, 6);
            var mat = Toon.Unshaded(c);
            for (int i = 0; i < amount; i++)
            {
                var r = Toon.AddMat(I.transform, mesh, mat, pos, false);
                I.parts.Add(new Part
                {
                    t = r.transform,
                    v = Random.onUnitSphere * Random.Range(speed * 0.4f, speed),
                    life = life,
                    s0 = 1f,
                    damp = Random.Range(2f, 4f),
                    grav = gravity,
                });
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var p = parts[i];
                if (p.t == null) { parts.RemoveAt(i); continue; }
                p.age += dt;
                if (p.age >= p.life) { Destroy(p.t.gameObject); parts.RemoveAt(i); continue; }
                float sp = p.v.magnitude;
                if (sp > 0f) p.v = p.v / sp * Mathf.Max(sp - p.damp * dt, 0f);
                p.v.y += p.grav * dt;
                p.t.position += p.v * dt;
                p.t.localScale = Vector3.one * (1f - p.age / p.life);
                parts[i] = p;
            }
        }

        public static void Ring(Vector3 pos, Color c, float size = 1.6f, bool flat = false)
        {
            var m = Toon.Unshaded(c);
            var r = Toon.AddMat(I.transform, Toon.Torus(0.84f, 1f, 40, 6), m, pos, false);
            var t = r.transform;
            if (!flat && Camera.main)
                t.rotation = Quaternion.FromToRotation(Vector3.up, (Camera.main.transform.position - pos).normalized);
            t.localScale = Vector3.one * 0.2f;
            Tw.Run(r, 0.32f, k =>
            {
                t.localScale = Vector3.one * Mathf.Lerp(0.2f, size, G.EaseOutCubic(k));
                m.SetColor("_BaseColor", G.A(c, c.a * (1f - k)));
            }, () => Destroy(r.gameObject));
        }

        static Mesh ArcMesh()
        {
            if (_arc) return _arc;
            var v = new List<Vector3>(); var col = new List<Color>(); var tri = new List<int>();
            int n = 24;
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.Lerp(-1.5f, 1.5f, (float)i / n), a1 = Mathf.Lerp(-1.5f, 1.5f, (float)(i + 1) / n);
                var c0 = new Color(1, 1, 1, (float)i / n); var c1 = new Color(1, 1, 1, (float)(i + 1) / n);
                var in0 = G.P(Mathf.Sin(a0) * 0.45f, 0, -Mathf.Cos(a0) * 0.45f);
                var out0 = G.P(Mathf.Sin(a0), 0, -Mathf.Cos(a0));
                var in1 = G.P(Mathf.Sin(a1) * 0.45f, 0, -Mathf.Cos(a1) * 0.45f);
                var out1 = G.P(Mathf.Sin(a1), 0, -Mathf.Cos(a1));
                foreach (var (p, cc) in new[] { (in0, c0), (out0, c0), (out1, c1), (in0, c0), (out1, c1), (in1, c1) })
                {
                    tri.Add(v.Count); v.Add(p); col.Add(cc);
                }
            }
            _arc = new Mesh { name = "arc" };
            _arc.SetVertices(v); _arc.SetColors(col); _arc.SetTriangles(tri, 0);
            _arc.RecalculateNormals(); _arc.RecalculateBounds();
            return _arc;
        }

        /// 검 휘두르기 궤적. yaw = Unity 좌표의 바라보는 방향(라디안).
        public static void SlashArc(Vector3 pos, float yaw, Color c, float radius, bool big, float dir = 1f)
        {
            var m = Toon.Unshaded(c, Toon.Blend.Add);
            var r = Toon.AddMat(I.transform, ArcMesh(), m, pos, false);
            var t = r.transform;
            float gy = -yaw;   // Godot 각도로 계산한 뒤 변환
            float tilt = big ? 0.12f : 0f;
            float dur = big ? 0.3f : 0.24f;
            Tw.Run(r, dur, k =>
            {
                float ry = Mathf.Lerp(gy - 0.35f * dir, gy + 0.25f * dir, G.EaseOutQuad(k));
                t.localRotation = G.R(tilt, ry, -0.15f * dir);
                t.localScale = new Vector3(dir, 1f, 1f) * radius * Mathf.Lerp(0.85f, 1.05f, k);
                m.SetColor("_BaseColor", G.A(c, 1f - G.EaseInQuad(k)));
            }, () => Destroy(r.gameObject));
        }

        /// 공격 직전 섬광(빨강 = 패링 타이밍, 노랑 = 회피 타이밍). 벽 너머에서도 보임.
        public static void Flare(Vector3 pos, Color c, float size = 3.4f)
        {
            var m = new Material(Toon.FlareShader);
            m.SetColor("_BaseColor", c);
            m.renderQueue = 4000;
            var r = Toon.AddMat(I.transform, Toon.Quad(), m, pos, false);
            var t = r.transform;
            float spin0 = Random.Range(-0.15f, 0.15f);
            Tw.Run(r, 0.48f, k =>
            {
                float s = k * 0.48f;
                t.localScale = Vector3.one * Mathf.Lerp(size * 0.25f, size, G.EaseOutQuad(Mathf.Clamp01(s / 0.07f)));
                m.SetFloat("_RingR", Mathf.Lerp(0.15f, 0.85f, G.EaseOutCubic(Mathf.Clamp01(s / 0.32f))));
                m.SetFloat("_Spin", spin0 + Mathf.Lerp(0f, 0.35f, Mathf.Clamp01(s / 0.4f)));
                m.SetFloat("_Power", Mathf.Lerp(1.6f, 0f, G.EaseInQuad(Mathf.Clamp01((s - 0.06f) / 0.42f))));
            }, () => Destroy(r.gameObject));
            var lg = new GameObject("flareLight");
            lg.transform.SetParent(I.transform, false);
            lg.transform.position = pos;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.range = 5f; l.intensity = 6f; l.shadows = LightShadows.None;
            Tw.Run(lg, 0.3f, k => l.intensity = 6f * (1f - k), () => Destroy(lg));
        }

        /// 기 모으기: 주변에서 빛 알갱이가 중심으로 빨려 들어옵니다.
        public static void Converge(Vector3 center, Color c, float radius = 2.2f)
        {
            var m = Toon.Unshaded(c, Toon.Blend.Add);
            var r = Toon.AddMat(I.transform, Toon.Sphere(0.06f, 6), m, center, false);
            var t = r.transform;
            var dir = new Vector3(Random.Range(-1f, 1f), Random.Range(-0.2f, 1f), Random.Range(-1f, 1f)).normalized;
            var from = center + dir * radius;
            float s0 = Random.Range(0.8f, 1.6f);
            Tw.Run(r, 0.32f, k =>
            {
                t.position = Vector3.Lerp(from, center, G.EaseInQuad(k));
                t.localScale = Vector3.one * Mathf.Lerp(s0, 0.3f, k);
            }, () => Destroy(r.gameObject));
        }
    }
}
