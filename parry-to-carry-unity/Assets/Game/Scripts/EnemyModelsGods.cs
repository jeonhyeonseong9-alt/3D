using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 2스테이지의 큰 적 둘: 정예 세트(검은 자칼 권투가) · 보스 라메스(고양이 파라오). 앞 = +z. 크기는 부르는 쪽에서 곱함.
    public static partial class EnemyModels
    {
        public class GodParts : SandParts
        {
            public Limb FR, FL; public readonly List<Limb> limbs = new List<Limb>(); public Transform ring, gR, gL, sword, cape;
            public readonly List<Transform> blades = new List<Transform>(), wings = new List<Transform>();
        }

        static readonly Color SET_FUR = G.C("454068"), SET_DARK = G.C("34304f");

        static Limb Foot(Transform g, float s, Vector3 hip, Vector3 rest, float r, Color leg, Color shoe, bool band)
        {
            var l = MakeLimb(g, s, hip, rest, r, leg); Ball(l.t, r * 1.45f, r * 0.95f, r * 2.1f, shoe, V(0, 0, r * 0.5f)); if (band) Ring(l.t, r * 1.0f, r * 1.42f, E_GOLD, V(0, r * 1.35f, -r * 0.2f), Quaternion.identity); return l;
        }

        /// 큰 황금 건틀릿(손 마디의 자식)
        static Transform Gauntlet(Transform hand, List<Material> glow, float k)
        {
            var t = Toon.Node(hand, "gauntlet", Vector3.zero).transform; t.localScale = Vector3.one * k; var m = Toon.Mat(E_GOLD); glow?.Add(m);
            Toon.AddMat(t, Get("st_gaunt", () => Loft(new[] { V(0, 0, -0.3f), V(0, 0, -0.26f), V(0, 0, -0.08f), V(0, 0, 0.06f), V(0, 0, 0.2f), V(0, 0, 0.26f) }, new[] { R(0.12f, 0.12f), R(0.17f, 0.17f), R(0.14f, 0.14f), R(0.24f, 0.225f), R(0.225f, 0.205f), R(0.13f, 0.12f) }, 26)), m, Vector3.zero);
            Ring(t, 0.13f, 0.2f, E_TEAL, V(0, 0, -0.25f), Quaternion.Euler(90f, 0, 0), 1f, true); Ball(t, 0.075f, 0.05f, 0.075f, E_CLAY, V(0, 0.215f, 0.06f));
            for (int i = 0; i < 4; i++) Ball(t, 0.052f, 0.055f, 0.04f, G.C("ffe08a"), V(-0.135f + i * 0.09f, 0.06f, 0.225f)); return t;
        }

        /// 세트: 넓은 어깨와 가는 허리, 한쪽 어깨의 황금 갑옷, 청록 허리천, 큰 건틀릿, 등 뒤의 황금 고리. gold를 주면 온몸이 그 재질(분신)
        public static GodParts SetGod(Transform g, Material gold = null)
        {
            var o = new GodParts(); Color fur = SET_FUR, dk = SET_DARK;
            o.FR = Foot(g, 1f, V(0.14f, 0.5f, 0), V(0.2f, 0.085f, 0.04f), 0.09f, fur, dk, true); o.FL = Foot(g, -1f, V(0.14f, 0.5f, 0), V(0.2f, 0.085f, 0.04f), 0.09f, fur, dk, true);
            Tube(g, "st_body", fur, true, new[] { V(0, 0.44f, 0), V(0, 0.48f, 0), V(0, 0.62f, 0), V(0, 0.84f, 0.01f), V(0, 0.98f, 0), V(0, 1.05f, 0) }, new[] { R(0.15f, 0.13f), R(0.2f, 0.16f), R(0.225f, 0.175f), R(0.35f, 0.235f), R(0.29f, 0.2f), R(0.1f, 0.1f) }, 32);
            Ball(g, 0.14f, 0.1f, 0.06f, Color.Lerp(fur, Color.white, 0.12f), V(0.13f, 0.84f, 0.205f), false); Ball(g, 0.14f, 0.1f, 0.06f, Color.Lerp(fur, Color.white, 0.12f), V(-0.13f, 0.84f, 0.205f), false);
            Tube(g, "st_skirt", E_TEAL, true, new[] { V(0, 0.27f, 0), V(0, 0.275f, 0), V(0, 0.42f, 0), V(0, 0.55f, 0), V(0, 0.56f, 0) }, new[] { R(0.2f, 0.18f), R(0.36f, 0.32f), R(0.3f, 0.26f), R(0.225f, 0.19f), R(0.15f, 0.13f) }, 34);
            Ring(g, 0.19f, 0.255f, E_GOLD, V(0, 0.555f, 0), Quaternion.identity, 0.85f, true); Add(g, Get("st_flap", () => Slab(0.02f, -0.1f, 0.54f, 0.1f, 0.54f, 0.085f, 0.2f, 0, 0.12f, -0.085f, 0.2f)), E_GOLD, V(0, 0, 0.27f)).localRotation = Quaternion.Euler(-14f, 0, 0);
            Ring(g, 0.12f, 0.3f, E_GOLD, V(0, 0.995f, 0.01f), Quaternion.Euler(12f, 0, 0), 0.85f, true); Ring(g, 0.2f, 0.245f, E_TEAL, V(0, 1.045f, 0.02f), Quaternion.Euler(12f, 0, 0), 0.85f); Ball(g, 0.055f, 0.055f, 0.03f, E_CLAY, V(0, 0.94f, 0.255f));
            // 오른쪽 어깨에만 갑옷
            Ball(g, 0.21f, 0.18f, 0.21f, E_GOLD, V(0.4f, 1.02f, 0)); Ring(g, 0.165f, 0.225f, E_TEAL, V(0.415f, 0.955f, 0), Quaternion.Euler(0, 0, -18f), 1f, true); Add(g, Toon.Cyl(0f, 0.075f, 0.24f, 8), G.C("ffe08a"), V(0.47f, 1.24f, 0)).localRotation = Quaternion.Euler(0, 0, -20f);
            Tube(g, "st_tail", fur, true, new[] { V(0, 0.46f, -0.16f), V(0.05f, 0.42f, -0.36f), V(0.14f, 0.56f, -0.52f), V(0.18f, 0.76f, -0.5f) }, new[] { R(0.05f, 0.05f), R(0.055f, 0.055f), R(0.06f, 0.06f), R(0.012f, 0.012f) }, 14);
            o.head = JackalHead(g, V(0, 1.23f, 0.06f), 0.9f, fur, E_GOLD, o, true); Ring(o.head, 0.265f, 0.3f, E_GOLD, V(0, 0.12f, 0), Quaternion.Euler(-10f, 0, 0), 0.98f, true);
            o.R = MakeLimb(g, 1f, V(0.35f, 0.95f, 0), V(0.42f, 0.8f, 0.4f), 0.085f, fur); o.L = MakeLimb(g, -1f, V(0.35f, 0.95f, 0), V(0.36f, 0.88f, 0.5f), 0.085f, fur);
            foreach (var l in new[] { o.R, o.L }) { Ball(l.t, 0.115f, 0.11f, 0.12f, fur, Vector3.zero); Ring(l.t, 0.09f, 0.135f, E_GOLD, V(0, 0, -0.1f), Quaternion.Euler(90f, 0, 0), 1f, true); }
            o.gR = Gauntlet(o.R.t, o.glow, 1f); o.gL = Gauntlet(o.L.t, o.glow, 1f);
            // 왼쪽 어깨의 작은 덧댐 · 두 귀 사이의 해 · 허리에서 길게 휘날리는 두 갈래 천
            Ball(g, 0.165f, 0.13f, 0.17f, E_TEAL, V(-0.385f, 1.0f, 0)); Ring(g, 0.13f, 0.175f, E_GOLD, V(-0.395f, 0.955f, 0), Quaternion.Euler(0, 0, 18f), 1f, true);
            Ball(o.head, 0.1f, 0.1f, 0.045f, G.C("ff8a3c"), V(0, 0.4f, 0.02f)); Ring(o.head, 0.095f, 0.14f, E_GOLD, V(0, 0.4f, 0.02f), Quaternion.Euler(90f, 0, 0), 1f, true);
            var cp = o.cape = Toon.Node(g, "sash", V(0, 0.56f, -0.2f)).transform;
            foreach (float sd in new[] { 1f, -1f }) { float s1 = sd; Matte(Add(cp, Get("st_sash" + sd, () => Cloth(9, 22, 0.02f, (x, q) => V(s1 * (0.13f + 0.2f * q) + x * Mathf.Lerp(0.085f, 0.15f, q), -0.5f * q, -0.06f - 1.0f * Mathf.Pow(q, 0.9f) + 0.05f * Mathf.Sin(q * 9f + s1)))), sd > 0f ? G.C("c8483c") : G.C("2a9c94"), Vector3.zero)); }
            var rg = o.ring = Toon.Node(g, "ring", V(0, 1.12f, -0.36f)).transform; Ring(rg, 0.62f, 0.75f, E_GOLD, Vector3.zero, Quaternion.Euler(90f, 0, 0), 1f, true); Ring(rg, 0.5f, 0.55f, E_TEAL, Vector3.zero, Quaternion.Euler(90f, 0, 0), 1f);
            for (int i = 0; i < 12; i++) { bool big = i % 3 == 0; var q = Quaternion.Euler(0, 0, i * 30f); var s = Add(rg, Toon.Cyl(0f, big ? 0.1f : 0.05f, big ? 0.4f : 0.18f, 6), big ? E_GOLD : E_TEAL, q * V(0, big ? 0.92f : 0.82f, 0)); s.localRotation = q; }
            o.limbs.AddRange(new[] { o.R, o.L, o.FR, o.FL });
            if (gold) { foreach (var r in g.GetComponentsInChildren<MeshRenderer>()) { r.sharedMaterial = gold; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } o.glow.Clear(); o.eyes.Clear(); }
            foreach (var l in o.limbs) l.Step(9f); return o;
        }

        /// 떠다니는 황금 주먹(무한권의 헛주먹)
        public static Transform GoldFist(Transform g, Material m) { var t = Gauntlet(g, null, 0.9f); foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) { r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } return t; }
    }
}
