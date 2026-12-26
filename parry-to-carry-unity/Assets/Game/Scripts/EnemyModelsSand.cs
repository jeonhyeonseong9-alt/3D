using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 손 하나: 목표 자리 · 각도로 부드럽게 따라가고, 어깨에서 손까지 팔이 따라 늘어남(2스테이지 적 공통)
    public class Limb
    {
        public Transform t, arm; public Vector3 rest, to, shoulder; public Quaternion restQ = Quaternion.identity, q = Quaternion.identity; public float rate = 10f;
        // 마디가 둘인 팔다리(세트): 어깨 → elbow → 손. pole = 팔꿈치가 향하는 쪽
        public Transform fore, elbow, wrist; public float l1, l2; public Vector3 pole, poleTo, pole0, off;   // off = 키가 커진 만큼 모든 자리를 옮김
        public void To(float x, float y, float z, Quaternion r, float k = 14f) { to = new Vector3(x, y, z) + off; q = r; rate = k; }
        public void To(float x, float y, float z, float k = 14f) => To(x, y, z, restQ, k);
        public void Home(float k = 8f) { to = rest + off; q = restQ; rate = k; poleTo = pole0; }
        public void Step(float dt)
        {
            float k = 1f - Mathf.Exp(-rate * dt);
            t.localPosition = Vector3.Lerp(t.localPosition, to, k); t.localRotation = Quaternion.Slerp(t.localRotation, q, k);
            if (!arm) return; if (fore) { Bend(k); return; }
            var d = t.localPosition - shoulder; float l = d.magnitude; arm.localPosition = shoulder;
            if (l > 0.01f) arm.localRotation = Quaternion.LookRotation(d);
            arm.localScale = new Vector3(1f, 1f, Mathf.Max(l, 0.01f));
        }
        /// 두 마디가 굽는 자리를 구함. 닿지 않을 만큼 멀면 두 마디가 함께 늘어남
        void Bend(float k)
        {
            pole = Vector3.Lerp(pole, poleTo, k); var a = shoulder; var c = t.localPosition; var d = c - a; float l = Mathf.Max(d.magnitude, 0.05f), g = Mathf.Max(1f, l / (l1 + l2) * 1.001f), p = l1 * g, r = l2 * g; var n = d / l; var o = pole - n * Vector3.Dot(pole, n); o = o.sqrMagnitude > 1e-4f ? o.normalized : Vector3.up;
            float x = Mathf.Clamp((p * p + l * l - r * r) / (2f * l), -p, p); var e = a + n * x + o * Mathf.Sqrt(Mathf.Max(p * p - x * x, 0f)); var u = e - a; var f = c - e; if (u.sqrMagnitude < 1e-6f || f.sqrMagnitude < 1e-6f) return;
            var qu = Quaternion.LookRotation(u, -o); var qf = Quaternion.LookRotation(f, o); arm.localPosition = a; arm.localRotation = qu; arm.localScale = new Vector3(1f, 1f, u.magnitude); fore.localPosition = e; fore.localRotation = qf; fore.localScale = new Vector3(1f, 1f, f.magnitude); elbow.localPosition = e; elbow.localRotation = qf; wrist.localPosition = c; wrist.localRotation = qf;
        }
    }

    /// 2스테이지 잡몹 여섯의 몸: 미라 병사 · 스카라베 · 코브라 · 아누비스 병사 · 고양이 사제 · 석상 수호자. 앞 = +z.
    /// 1스테이지 적과 같은 원칙: 무섭지 않게, 둥글고 단순하게, 큰 머리에 짧은 팔다리.
    public static partial class EnemyModels
    {
        public class SandParts
        {
            public Limb R, L; public Transform head, tip, spin, neck; public Quaternion headQ = Quaternion.identity;
            public readonly List<Material> glow = new List<Material>(), eyes = new List<Material>(); public readonly List<Transform> parts = new List<Transform>();
        }

        static readonly Color E_GOLD = G.C("f6bf3c"), E_TEAL = G.C("35aca0"), E_IVORY = G.C("f3e6c8"), E_CLAY = G.C("d0573a"), E_EYE = G.C("fff3a0");

        /// 팔(길이 1짜리 관을 늘여 씀) + 손 마디
        static Limb MakeLimb(Transform g, float s, Vector3 sh, Vector3 rest, float r, Color c)
        {
            var l = new Limb { shoulder = V(sh.x * s, sh.y, sh.z), rest = V(rest.x * s, rest.y, rest.z) };
            l.arm = Toon.Node(g, "arm", l.shoulder).transform; Tube(l.arm, "sd_arm" + r, c, true, new[] { Vector3.zero, V(0, 0, 0.5f), V(0, 0, 1f) }, new[] { R(r, r), R(r * 0.95f, r * 0.95f), R(r, r) }, 18);
            l.t = Toon.Node(g, "hand", l.rest).transform; l.to = l.rest; l.Step(1f); return l;
        }

        static Transform Ring(Transform p, float inner, float outer, Color c, Vector3 at, Quaternion q, float flat = 1f, bool ink = false)
        {
            var t = Add(p, Toon.Torus(inner, outer), c, at, ink); t.localRotation = q; t.localScale = V(1f, 1f, flat); return t;
        }

        static void Eyes(Transform g, float x, float y, float z, float r, Color c, SandParts o, bool angry = false)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                o?.eyes.Add(Ball(g, r, r * 1.1f, r * 0.5f, c, V(x * s, y, z), false).GetComponent<MeshRenderer>().sharedMaterial);
                Ball(g, r * 0.45f, r * 0.55f, r * 0.3f, INK, V((x - r * 0.12f) * s, y - r * 0.05f, z + r * 0.42f), false);
                if (angry) Add(g, Toon.Box(V(r * 2f, r * 0.42f, 0.04f)), INK, V(x * s, y + r * 1.05f, z + 0.01f), false).localRotation = Quaternion.Euler(0, 0, 14f * s);
            }
        }

        // ───────── 미라 병사: 붕대로 둘둘 감은 작은 병사

        public static SandParts Mummy(Transform g)
        {
            var o = new SandParts(); Color wrap = G.C("efe2c4"), line = G.C("cdb88c");
            Tube(g, "mm_body", wrap, true, new[] { V(0, 0.12f, 0), V(0, 0.16f, 0), V(0, 0.38f, 0), V(0, 0.56f, 0), V(0, 0.76f, 0), V(0, 0.96f, 0), V(0, 1.14f, 0), V(0, 1.21f, 0) },
                new[] { R(0.15f, 0.14f), R(0.25f, 0.23f), R(0.3f, 0.27f), R(0.28f, 0.25f), R(0.37f, 0.33f), R(0.385f, 0.345f), R(0.24f, 0.22f), R(0.004f, 0.004f) }, 36);
            foreach (var b in new[] { V(0.262f, 0.24f, 7f), V(0.29f, 0.42f, -9f), V(0.31f, 0.62f, 6f), V(0.372f, 0.73f, -5f), V(0.35f, 1.03f, 9f), V(0.27f, 1.12f, -10f) })
                Ring(g, b.x - 0.012f, b.x + 0.022f, line, V(0, b.y, 0), Quaternion.Euler(b.z, 0, b.z * 0.8f), 0.9f);
            Ball(g, 0.29f, 0.105f, 0.1f, G.C("3a2c3c"), V(0, 0.87f, 0.27f), false); Eyes(g, 0.115f, 0.875f, 0.335f, 0.062f, E_EYE, o);
            foreach (float s in new[] { -1f, 1f }) Ball(g, 0.12f, 0.08f, 0.16f, wrap, V(0.15f * s, 0.075f, 0.05f));
            Tube(g, "mm_tail", wrap, true, new[] { V(0.1f, 1.1f, -0.2f), V(0.2f, 1.16f, -0.36f), V(0.28f, 1.02f, -0.5f), V(0.4f, 1.04f, -0.6f) }, new[] { R(0.02f, 0.05f), R(0.018f, 0.06f), R(0.018f, 0.06f), R(0.012f, 0.03f) }, 14);
            var hand = Toon.Mat(wrap); o.glow.Add(hand);
            foreach (float s in new[] { 1f, -1f })
            {
                var l = MakeLimb(g, s, V(0.27f, 0.56f, 0.04f), V(0.36f, 0.6f, 0.36f), 0.075f, wrap); if (s > 0) o.R = l; else o.L = l;
                Toon.AddMat(l.t, Toon.Sphere(1f, 24), hand, Vector3.zero).transform.localScale = V(0.12f, 0.11f, 0.13f); Ring(l.t, 0.1f, 0.13f, line, V(0, 0, -0.05f), Quaternion.Euler(90f, 0, 0));
                Tube(l.t, "mm_loose", wrap, true, new[] { V(0, -0.06f, -0.03f), V(0.03f, -0.18f, -0.06f), V(-0.01f, -0.28f, -0.03f) }, new[] { R(0.05f, 0.014f), R(0.05f, 0.014f), R(0.03f, 0.01f) }, 12);
            }
            return o;
        }

        /// 길게 뻗는 붕대(길이 1, +z)
        public static Transform Bandage(Transform g, Material m) { var t = Toon.Node(g, "bandage", Vector3.zero).transform; Toon.AddMat(t, Get("mm_bandage", () => Loft(new[] { Vector3.zero, V(0.05f, 0.02f, 0.3f), V(-0.05f, -0.02f, 0.65f), V(0, 0, 1f) }, new[] { R(0.07f, 0.05f), R(0.1f, 0.03f), R(0.1f, 0.03f), R(0.12f, 0.1f) }, 14)), m, Vector3.zero); return t; }

        // ───────── 스카라베: 동글동글한 황금 딱정벌레

        public static SandParts Scarab(Transform g)
        {
            var o = new SandParts(); var ball = o.spin = Toon.Node(g, "ball", V(0, 0.5f, 0)).transform; var shell = Toon.Mat(E_GOLD); o.glow.Add(shell); Color dk = G.C("8a5a24");
            Toon.AddMat(ball, Get("sc_shell", () => Loft(new[] { V(0, -0.02f, -0.58f), V(0, 0, -0.52f), V(0, 0.02f, -0.3f), V(0, 0.02f, 0), V(0, 0, 0.24f), V(0, -0.04f, 0.36f) }, new[] { R(0.004f, 0.004f), R(0.24f, 0.2f), R(0.44f, 0.37f), R(0.5f, 0.43f), R(0.42f, 0.36f), R(0.2f, 0.18f) }, 40)), shell, Vector3.zero);
            Tube(ball, "sc_line", dk, false, new[] { V(0, 0.35f, 0.24f), V(0, 0.452f, 0), V(0, 0.4f, -0.3f), V(0, 0.2f, -0.52f) }, new[] { R(0.014f, 0.012f), R(0.018f, 0.014f), R(0.018f, 0.014f), R(0.008f, 0.008f) }, 10);
            Tube(ball, "sc_neck", E_TEAL, true, new[] { V(0, 0, 0.2f), V(0, 0, 0.26f), V(0, -0.01f, 0.36f), V(0, -0.02f, 0.4f) }, new[] { R(0.42f, 0.36f), R(0.45f, 0.39f), R(0.4f, 0.34f), R(0.28f, 0.24f) }, 36);
            foreach (float s in new[] { -1f, 1f }) Ball(ball, 0.1f, 0.03f, 0.13f, G.C("ffe08a"), V(0.2f * s, 0.385f, -0.06f), false).localRotation = Quaternion.Euler(0, 0, -26f * s);
            var h = o.head = Toon.Node(ball, "head", V(0, -0.06f, 0.44f)).transform; Ball(h, 0.25f, 0.21f, 0.18f, G.C("c98a2c"), Vector3.zero); Eyes(h, 0.12f, 0.05f, 0.14f, 0.075f, Color.white, o);
            Tube(h, "sc_horn", dk, true, new[] { V(0, 0.14f, 0.06f), V(0, 0.26f, 0.14f), V(0, 0.38f, 0.16f) }, new[] { R(0.06f, 0.06f), R(0.045f, 0.045f), R(0.008f, 0.008f) }, 14);
            for (int i = 0; i < 6; i++)
            {
                float s = i % 2 == 0 ? -1f : 1f, z = 0.26f - i / 2 * 0.28f; var l = Toon.Node(ball, "leg", V(0.34f * s, -0.22f, z)).transform; o.parts.Add(l);
                Tube(l, "sc_leg" + s, dk, true, new[] { Vector3.zero, V(0.2f * s, 0.05f, 0), V(0.3f * s, -0.24f, 0.02f) }, new[] { R(0.05f, 0.05f), R(0.045f, 0.045f), R(0.02f, 0.02f) }, 12);
            }
            return o;
        }

        // ───────── 코브라: 똬리를 튼 보라 뱀

        public static SandParts Cobra(Transform g)
        {
            var o = new SandParts(); Color v = G.C("8a5fc8"), belly = G.C("ffe2a0"), dk = G.C("5f3f98");
            Ring(g, 0.16f, 0.5f, v, V(0, 0.15f, -0.02f), Quaternion.identity, 1f, true); Ring(g, 0.06f, 0.38f, v, V(0.02f, 0.37f, -0.03f), Quaternion.Euler(4f, 0, -5f), 1f, true);
            foreach (float a in new[] { 20f, 95f, 170f, 250f, 320f }) { var q = Quaternion.Euler(0, a, 0); Ring(g, 0.145f, 0.19f, E_GOLD, q * V(0, 0, 0.33f) + V(0, 0.15f, -0.02f), q * Quaternion.Euler(0, 0, 90f)); }
            Tube(g, "cb_tail", v, true, new[] { V(-0.3f, 0.1f, -0.36f), V(-0.52f, 0.12f, -0.42f), V(-0.68f, 0.24f, -0.34f) }, new[] { R(0.1f, 0.1f), R(0.07f, 0.07f), R(0.01f, 0.01f) }, 14); Ball(g, 0.05f, 0.05f, 0.05f, E_GOLD, V(-0.68f, 0.24f, -0.34f));
            var n = o.neck = Toon.Node(g, "neck", V(0, 0.42f, -0.04f)).transform;
            Tube(n, "cb_neck", v, true, new[] { V(0, -0.08f, 0), V(0, 0.2f, -0.06f), V(0, 0.5f, 0), V(0, 0.7f, 0.1f) }, new[] { R(0.17f, 0.17f), R(0.15f, 0.14f), R(0.13f, 0.12f), R(0.12f, 0.11f) }, 24);
            Tube(n, "cb_hood", v, true, new[] { V(0, 0.18f, -0.03f), V(0, 0.24f, -0.04f), V(0, 0.46f, -0.03f), V(0, 0.68f, 0.02f), V(0, 0.84f, 0.07f), V(0, 0.88f, 0.08f) }, new[] { R(0.08f, 0.03f), R(0.17f, 0.06f), R(0.36f, 0.07f), R(0.34f, 0.07f), R(0.16f, 0.06f), R(0.05f, 0.03f) }, 32);
            for (int i = 0; i < 4; i++) Ball(n, 0.13f - i * 0.008f, 0.032f, 0.03f, i % 2 == 0 ? E_GOLD : belly, V(0, 0.3f + i * 0.1f, 0.06f + i * 0.02f), false);
            foreach (float s in new[] { -1f, 1f }) Ball(n, 0.055f, 0.075f, 0.02f, dk, V(0.23f * s, 0.56f, 0.045f), false);
            var fang = Toon.Mat(G.C("9a6ad8")); o.glow.Add(fang); var h = o.head = Toon.Node(n, "head", V(0, 0.82f, 0.16f)).transform;
            Toon.AddMat(h, Get("cb_head", () => Loft(new[] { V(0, 0, -0.18f), V(0, 0.01f, -0.12f), V(0, 0.02f, 0.02f), V(0, -0.02f, 0.18f), V(0, -0.04f, 0.27f), V(0, -0.045f, 0.29f) }, new[] { R(0.05f, 0.05f), R(0.15f, 0.12f), R(0.21f, 0.15f), R(0.15f, 0.1f), R(0.06f, 0.045f), R(0.01f, 0.01f) }, 28)), fang, Vector3.zero);
            foreach (float s in new[] { -1f, 1f }) { o.eyes.Add(Ball(h, 0.06f, 0.062f, 0.045f, E_EYE, V(0.135f * s, 0.075f, 0.08f), false).GetComponent<MeshRenderer>().sharedMaterial); Ball(h, 0.018f, 0.045f, 0.03f, INK, V(0.145f * s, 0.075f, 0.115f), false); Add(h, Toon.Cyl(0f, 0.022f, 0.07f, 6), Color.white, V(0.05f * s, -0.095f, 0.21f), false).localRotation = G.R(Mathf.PI, 0, 0); }
            Tube(h, "cb_tongue", E_CLAY, false, new[] { V(0, -0.07f, 0.26f), V(0, -0.08f, 0.36f), V(0.03f, -0.06f, 0.43f) }, new[] { R(0.014f, 0.008f), R(0.014f, 0.008f), R(0.004f, 0.004f) }, 8);
            Add(h, Toon.Cyl(0f, 0.07f, 0.12f, 5), E_GOLD, V(0, 0.2f, -0.02f)); return o;
        }

        // ───────── 자칼 머리(아누비스 병사 · 세트가 함께 씀)

        static Transform JackalHead(Transform g, Vector3 at, float k, Color fur, Color trim, SandParts o, bool angry)
        {
            var h = Toon.Node(g, "head", at).transform; h.localScale = Vector3.one * k; Color inner = Color.Lerp(fur, Color.white, 0.22f);
            Ball(h, 0.27f, 0.25f, 0.27f, fur, Vector3.zero);
            Tube(h, "jk_snout", fur, true, new[] { V(0, -0.04f, 0.12f), V(0, -0.05f, 0.24f), V(0, -0.075f, 0.42f), V(0, -0.08f, 0.52f), V(0, -0.08f, 0.54f) }, new[] { R(0.17f, 0.14f), R(0.15f, 0.12f), R(0.095f, 0.08f), R(0.065f, 0.055f), R(0.01f, 0.01f) }, 26);
            Ball(h, 0.055f, 0.04f, 0.04f, INK, V(0, -0.045f, 0.53f), false);
            foreach (float s in new[] { -1f, 1f })
            {
                Tube(h, "jk_ear" + s, fur, true, new[] { V(0.13f * s, 0.16f, -0.02f), V(0.17f * s, 0.32f, -0.03f), V(0.19f * s, 0.5f, -0.04f), V(0.195f * s, 0.62f, -0.04f) }, new[] { R(0.1f, 0.06f), R(0.105f, 0.055f), R(0.065f, 0.04f), R(0.006f, 0.006f) }, 22);
                Tube(h, "jk_earin" + s, trim, false, new[] { V(0.145f * s, 0.24f, 0.02f), V(0.17f * s, 0.34f, 0.022f), V(0.185f * s, 0.48f, 0.004f) }, new[] { R(0.05f, 0.014f), R(0.058f, 0.014f), R(0.012f, 0.008f) }, 14);
                Tube(h, "jk_line" + s, trim, false, new[] { V(0.21f * s, 0.05f, 0.18f), V(0.25f * s, 0.0f, 0.12f), V(0.262f * s, -0.07f, 0.06f) }, new[] { R(0.016f, 0.012f), R(0.016f, 0.012f), R(0.008f, 0.008f) }, 10);   // 눈가의 금빛 화장
            }
            Eyes(h, 0.13f, 0.06f, 0.215f, 0.062f, E_EYE, o, angry); return h;
        }

        // ───────── 아누비스 병사

        public static SandParts Anubis(Transform g)
        {
            var o = new SandParts(); Color fur = G.C("4d4870"), dk = G.C("3a3558");
            foreach (float s in new[] { -1f, 1f }) { Tube(g, "an_leg" + s, fur, true, new[] { V(0.13f * s, 0.32f, 0), V(0.14f * s, 0.2f, 0), V(0.14f * s, 0.08f, 0) }, new[] { R(0.09f, 0.09f), R(0.085f, 0.085f), R(0.08f, 0.08f) }, 18); Ball(g, 0.11f, 0.07f, 0.16f, dk, V(0.14f * s, 0.065f, 0.05f)); }
            Tube(g, "an_body", fur, true, new[] { V(0, 0.34f, 0), V(0, 0.4f, 0), V(0, 0.6f, 0), V(0, 0.74f, 0), V(0, 0.82f, 0) }, new[] { R(0.18f, 0.16f), R(0.23f, 0.2f), R(0.27f, 0.22f), R(0.22f, 0.18f), R(0.1f, 0.1f) }, 30);
            Tube(g, "an_skirt", E_TEAL, true, new[] { V(0, 0.2f, 0), V(0, 0.205f, 0), V(0, 0.34f, 0), V(0, 0.45f, 0), V(0, 0.46f, 0) }, new[] { R(0.2f, 0.18f), R(0.34f, 0.31f), R(0.28f, 0.25f), R(0.24f, 0.21f), R(0.16f, 0.14f) }, 32);
            Ring(g, 0.2f, 0.25f, E_GOLD, V(0, 0.455f, 0), Quaternion.identity, 0.9f); Add(g, Get("an_cloth", () => Slab(0.02f, -0.09f, 0.45f, 0.09f, 0.45f, 0.07f, 0.17f, -0.07f, 0.17f)), E_GOLD, V(0, 0, 0.3f));
            Ring(g, 0.13f, 0.29f, E_GOLD, V(0, 0.76f, 0.01f), Quaternion.Euler(10f, 0, 0), 0.92f, true); Ring(g, 0.2f, 0.235f, E_TEAL, V(0, 0.81f, 0.015f), Quaternion.Euler(10f, 0, 0), 0.92f);
            o.head = JackalHead(g, V(0, 1.04f, 0.04f), 1f, fur, E_GOLD, o, false);
            o.R = MakeLimb(g, 1f, V(0.24f, 0.7f, 0.02f), V(0.42f, 0.52f, 0.18f), 0.065f, fur); o.L = MakeLimb(g, -1f, V(0.24f, 0.7f, 0.02f), V(0.4f, 0.5f, 0.12f), 0.065f, fur);
            foreach (var l in new[] { o.R, o.L }) { Ball(l.t, 0.09f, 0.085f, 0.09f, fur, Vector3.zero); Ring(l.t, 0.075f, 0.11f, E_GOLD, V(0, 0, -0.09f), Quaternion.Euler(90f, 0, 0)); }
            // 창: 손 마디의 +z가 창끝. 쉴 때는 세워 듦
            o.R.restQ = o.R.q = Quaternion.Euler(-78f, 0, 0); var sp = Toon.Mat(E_GOLD); o.glow.Add(sp);
            Add(o.R.t, Toon.Cyl(0.028f, 0.028f, 1.75f, 12), G.C("8a5530"), V(0, 0, 0.12f)).localRotation = Quaternion.Euler(90f, 0, 0);
            Toon.AddMat(o.R.t, Get("an_tip", () => Loft(new[] { V(0, 0, 0.98f), V(0, 0, 1.02f), V(0, 0, 1.12f), V(0, 0, 1.4f) }, new[] { R(0.03f, 0.03f), R(0.1f, 0.03f), R(0.13f, 0.035f), R(0.004f, 0.004f) }, 16)), sp, Vector3.zero); Ring(o.R.t, 0.03f, 0.06f, E_TEAL, V(0, 0, 0.94f), Quaternion.Euler(90f, 0, 0));
            o.tip = Toon.Node(o.R.t, "tip", V(0, 0, 1.35f)).transform; o.R.Step(9f); return o;
        }

        // ───────── 고양이 머리(사제 · 석상 · 라메스)

        static Transform CatHead(Transform g, Vector3 at, float k, Color fur, Color inner, SandParts o, Color eye, bool angry)
        {
            var h = Toon.Node(g, "head", at).transform; h.localScale = Vector3.one * k; Ball(h, 0.34f, 0.29f, 0.3f, fur, Vector3.zero); Ball(h, 0.13f, 0.085f, 0.08f, Color.Lerp(fur, Color.white, 0.5f), V(0, -0.085f, 0.25f), false);
            Ball(h, 0.03f, 0.022f, 0.02f, G.C("e07a7a"), V(0, -0.045f, 0.322f), false);
            foreach (float s in new[] { -1f, 1f })
            {
                Tube(h, "ct_ear" + s, fur, true, new[] { V(0.17f * s, 0.15f, 0), V(0.215f * s, 0.28f, 0), V(0.25f * s, 0.41f, -0.01f) }, new[] { R(0.12f, 0.06f), R(0.085f, 0.045f), R(0.006f, 0.006f) }, 20);
                Tube(h, "ct_earin" + s, inner, false, new[] { V(0.185f * s, 0.21f, 0.045f), V(0.215f * s, 0.28f, 0.036f), V(0.238f * s, 0.355f, 0.018f) }, new[] { R(0.06f, 0.012f), R(0.045f, 0.012f), R(0.008f, 0.008f) }, 12);
                for (int i = 0; i < 2; i++) Add(h, Toon.Cyl(0.006f, 0.006f, 0.2f, 5), Color.Lerp(fur, Color.white, 0.6f), V(0.3f * s, -0.07f - i * 0.05f, 0.2f), false).localRotation = Quaternion.Euler(0, 24f * s, (84f + i * 14f) * s);
            }
            Eyes(h, 0.145f, 0.035f, 0.262f, 0.07f, eye, o, angry); return h;
        }

        // ───────── 고양이 사제

        public static SandParts Priest(Transform g)
        {
            var o = new SandParts(); Color fur = G.C("f2e4cf"), robe = G.C("f7f0df"), sash = G.C("d0573a");
            Tube(g, "pr_robe", robe, true, new[] { V(0, 0.02f, 0), V(0, 0.05f, 0), V(0, 0.32f, 0), V(0, 0.62f, 0), V(0, 0.74f, 0), V(0, 0.78f, 0) }, new[] { R(0.3f, 0.28f), R(0.4f, 0.37f), R(0.32f, 0.3f), R(0.25f, 0.22f), R(0.16f, 0.15f), R(0.06f, 0.06f) }, 34);
            Ring(g, 0.375f, 0.415f, E_GOLD, V(0, 0.09f, 0), Quaternion.identity, 0.92f); Add(g, Get("pr_sash", () => Slab(0.018f, -0.085f, 0.68f, 0.085f, 0.68f, 0.1f, 0.1f, 0f, 0.04f, -0.1f, 0.1f)), sash, V(0, 0, 0.335f)).localRotation = Quaternion.Euler(-9f, 0, 0);
            Ring(g, 0.1f, 0.3f, E_TEAL, V(0, 0.71f, 0.01f), Quaternion.Euler(8f, 0, 0), 0.9f, true); Ring(g, 0.24f, 0.29f, E_GOLD, V(0, 0.735f, 0.015f), Quaternion.Euler(8f, 0, 0), 0.9f);
            o.head = CatHead(g, V(0, 1f, 0.03f), 1f, fur, G.C("f0a8a0"), o, G.C("7ff0e0"), false);
            Ring(o.head, 0.27f, 0.315f, E_GOLD, V(0, 0.13f, 0), Quaternion.Euler(-8f, 0, 0), 0.92f); Ball(o.head, 0.075f, 0.075f, 0.03f, G.C("ff8a3c"), V(0, 0.2f, 0.265f)); foreach (float s in new[] { -1f, 1f }) Ring(o.head, 0.035f, 0.055f, E_GOLD, V(0.31f * s, 0.24f, 0.03f), Quaternion.Euler(0, 0, 90f));
            Tube(g, "pr_tail", fur, true, new[] { V(0, 0.14f, -0.3f), V(0.1f, 0.2f, -0.52f), V(0.2f, 0.42f, -0.56f), V(0.16f, 0.58f, -0.5f) }, new[] { R(0.055f, 0.055f), R(0.055f, 0.055f), R(0.055f, 0.055f), R(0.03f, 0.03f) }, 16);
            o.R = MakeLimb(g, 1f, V(0.2f, 0.62f, 0.02f), V(0.42f, 0.52f, 0.24f), 0.075f, robe); o.L = MakeLimb(g, -1f, V(0.2f, 0.62f, 0.02f), V(0.36f, 0.48f, 0.2f), 0.075f, robe);
            foreach (var l in new[] { o.R, o.L }) { Ball(l.t, 0.075f, 0.07f, 0.075f, fur, Vector3.zero); Ring(l.t, 0.06f, 0.1f, E_GOLD, V(0, 0, -0.06f), Quaternion.Euler(90f, 0, 0)); }
            // 지팡이: 손 마디의 +y가 위. 머리에 해
            var sun = Toon.Mat(G.C("ffb03c"), true, 0.5f); o.glow.Add(sun); Add(o.R.t, Toon.Cyl(0.026f, 0.03f, 1.35f, 12), E_GOLD, V(0, 0.12f, 0)); Ring(o.R.t, 0.13f, 0.17f, E_GOLD, V(0, 0.95f, 0), Quaternion.Euler(90f, 0, 0), 1f, true);
            Toon.AddMat(o.R.t, Toon.Sphere(0.105f, 20), sun, V(0, 0.95f, 0)); foreach (float s in new[] { -1f, 1f }) Add(o.R.t, Toon.Cyl(0f, 0.04f, 0.14f, 8), E_TEAL, V(0.2f * s, 0.95f, 0)).localRotation = Quaternion.Euler(0, 0, -90f * s);
            o.tip = Toon.Node(o.R.t, "tip", V(0, 0.95f, 0)).transform; return o;
        }

        // ───────── 석상 수호자: 고양이 얼굴의 돌 거인

        public static SandParts Guardian(Transform g)
        {
            var o = new SandParts(); Color st = G.C("d9ad6c"), dk = G.C("b3854a");
            foreach (float s in new[] { -1f, 1f }) Tube(g, "gd_leg" + s, dk, true, new[] { V(0.27f * s, 0.02f, 0.02f), V(0.27f * s, 0.06f, 0.02f), V(0.26f * s, 0.3f, 0), V(0.24f * s, 0.46f, 0) }, new[] { R(0.2f, 0.22f), R(0.25f, 0.27f), R(0.21f, 0.21f), R(0.15f, 0.15f) }, 8);
            Tube(g, "gd_body", st, true, new[] { V(0, 0.38f, 0), V(0, 0.42f, 0), V(0, 0.75f, 0), V(0, 1.12f, 0), V(0, 1.34f, 0), V(0, 1.38f, 0) }, new[] { R(0.3f, 0.26f), R(0.44f, 0.37f), R(0.5f, 0.41f), R(0.62f, 0.47f), R(0.5f, 0.39f), R(0.34f, 0.28f) }, 10);
            Tube(g, "gd_belt", E_GOLD, true, new[] { V(0, 0.52f, 0), V(0, 0.525f, 0), V(0, 0.66f, 0), V(0, 0.665f, 0) }, new[] { R(0.4f, 0.34f), R(0.505f, 0.425f), R(0.525f, 0.44f), R(0.42f, 0.35f) }, 10); Ball(g, 0.1f, 0.1f, 0.04f, E_TEAL, V(0, 0.59f, 0.44f));
            Add(g, Get("gd_wing", () => Slab(0.03f, -0.42f, 1.22f, -0.1f, 1.1f, 0.1f, 1.1f, 0.42f, 1.22f, 0.3f, 1.0f, 0.08f, 0.92f, -0.08f, 0.92f, -0.3f, 1.0f)), E_TEAL, V(0, 0, 0.45f)); Ball(g, 0.12f, 0.12f, 0.05f, E_CLAY, V(0, 1.03f, 0.47f));
            foreach (var c in new[] { V(-0.3f, 0.84f, 0.39f), V(0.34f, 0.92f, 0.38f) }) Add(g, Toon.Box(V(0.16f, 0.02f, 0.03f)), dk, c, false).localRotation = Quaternion.Euler(0, c.x * 60f, c.x * 90f);
            o.head = CatHead(g, V(0, 1.56f, 0.1f), 0.92f, st, dk, o, G.C("6ff5ea"), true); foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < 3; i++) Add(o.head, Toon.Box(V(0.1f, 0.12f, 0.36f)), i % 2 == 0 ? E_TEAL : E_GOLD, V((0.36f + i * 0.015f) * s, 0.04f - i * 0.125f, -0.04f));
            o.R = MakeLimb(g, 1f, V(0.56f, 1.14f, 0), V(0.82f, 0.62f, 0.2f), 0.16f, dk); o.L = MakeLimb(g, -1f, V(0.56f, 1.14f, 0), V(0.82f, 0.62f, 0.2f), 0.16f, dk);
            foreach (var l in new[] { o.R, o.L })
            {
                var fist = Toon.Mat(st); o.glow.Add(fist); Toon.AddMat(l.t, Get("gd_fist", () => Loft(new[] { V(0, 0, -0.24f), V(0, 0, -0.2f), V(0, 0, 0.02f), V(0, 0, 0.22f), V(0, 0, 0.27f) }, new[] { R(0.16f, 0.16f), R(0.25f, 0.25f), R(0.31f, 0.3f), R(0.27f, 0.26f), R(0.16f, 0.15f) }, 8)), fist, Vector3.zero);
                Ring(l.t, 0.21f, 0.3f, E_GOLD, V(0, 0, -0.22f), Quaternion.Euler(90f, 0, 0), 1f, true); for (int i = 0; i < 3; i++) Add(l.t, Toon.Box(V(0.02f, 0.18f, 0.03f)), dk, V(-0.1f + i * 0.1f, 0.02f, 0.268f), false);
            }
            return o;
        }
    }
}
