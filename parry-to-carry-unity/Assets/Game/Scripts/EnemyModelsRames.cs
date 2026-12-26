using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 보스 라메스: 파라오 두건과 높은 관을 쓴 고양이 전사. 황금 갑옷 · 청록 망토 · 황금 조각으로 이어진 대검. 앞 = +z.
    public static partial class EnemyModels
    {
        public static GodParts Pharaoh(Transform g)
        {
            var o = new GodParts(); Color fur = G.C("b8703a"), cream = G.C("f4dfb8"), gold2 = G.C("d99a2a");
            o.FR = Foot(g, 1f, V(0.17f, 0.52f, 0), V(0.23f, 0.1f, 0.05f), 0.11f, E_GOLD, gold2, true); o.FL = Foot(g, -1f, V(0.17f, 0.52f, 0), V(0.23f, 0.1f, 0.05f), 0.11f, E_GOLD, gold2, true);
            Tube(g, "rm_body", fur, true, new[] { V(0, 0.46f, 0), V(0, 0.5f, 0), V(0, 0.66f, 0), V(0, 0.9f, 0.01f), V(0, 1.05f, 0), V(0, 1.13f, 0) }, new[] { R(0.18f, 0.16f), R(0.24f, 0.2f), R(0.27f, 0.22f), R(0.4f, 0.28f), R(0.32f, 0.23f), R(0.13f, 0.13f) }, 34);
            Tube(g, "rm_plate", E_GOLD, true, new[] { V(0, 0.7f, 0), V(0, 0.705f, 0), V(0, 0.88f, 0.012f), V(0, 1.0f, 0.005f), V(0, 1.005f, 0) }, new[] { R(0.24f, 0.2f), R(0.31f, 0.255f), R(0.42f, 0.305f), R(0.365f, 0.265f), R(0.25f, 0.2f) }, 34);
            Add(g, Get("rm_wing", () => Slab(0.022f, -0.3f, 0.99f, -0.08f, 0.9f, 0.08f, 0.9f, 0.3f, 0.99f, 0.22f, 0.83f, 0.06f, 0.77f, -0.06f, 0.77f, -0.22f, 0.83f)), E_TEAL, V(0, 0, 0.305f)); Ball(g, 0.085f, 0.085f, 0.04f, E_CLAY, V(0, 0.86f, 0.325f));
            Tube(g, "rm_skirt", E_IVORY, true, new[] { V(0, 0.2f, 0), V(0, 0.205f, 0), V(0, 0.4f, 0), V(0, 0.58f, 0), V(0, 0.59f, 0) }, new[] { R(0.24f, 0.22f), R(0.43f, 0.39f), R(0.35f, 0.31f), R(0.26f, 0.22f), R(0.16f, 0.14f) }, 38); Ring(g, 0.395f, 0.445f, E_GOLD, V(0, 0.225f, 0), Quaternion.identity, 0.91f);
            Ring(g, 0.215f, 0.3f, E_GOLD, V(0, 0.59f, 0), Quaternion.identity, 0.84f, true); Add(g, Get("rm_flap", () => Slab(0.022f, -0.12f, 0.58f, 0.12f, 0.58f, 0.1f, 0.2f, 0, 0.1f, -0.1f, 0.2f)), E_TEAL, V(0, 0, 0.315f)).localRotation = Quaternion.Euler(-13f, 0, 0); Ball(g, 0.075f, 0.075f, 0.03f, E_GOLD, V(0, 0.585f, 0.27f));
            // 망토
            var cape = o.cape = Toon.Node(g, "cape", V(0, 1.04f, -0.02f)).transform;
            Matte(Add(cape, Get("rm_cape", () => Cloth(81, 24, 0.026f, (x, q) => { float a = x * 1.18f, y = Mathf.Lerp(0f, -0.96f, q), r = Mathf.Lerp(0.34f, 0.72f, Mathf.Pow(q, 0.7f)); return V(Mathf.Sin(a) * r, y + 0.05f * q * Mathf.Cos(x * 14f), -Mathf.Cos(a) * r * 0.92f - 0.02f * q * Mathf.Cos(x * 14f)); })), G.C("2a9c94"), Vector3.zero));
            Ring(g, 0.15f, 0.39f, E_GOLD, V(0, 1.055f, 0.01f), Quaternion.Euler(9f, 0, 0), 0.8f, true); Ring(g, 0.25f, 0.315f, E_TEAL, V(0, 1.095f, 0.02f), Quaternion.Euler(9f, 0, 0), 0.8f);
            foreach (float s in new[] { 1f, -1f })
            {
                Ball(g, 0.235f, 0.19f, 0.235f, E_GOLD, V(0.47f * s, 1.08f, 0)); Ring(g, 0.19f, 0.25f, E_TEAL, V(0.485f * s, 1.02f, 0), Quaternion.Euler(0, 0, -16f * s), 1f, true); Ball(g, 0.16f, 0.12f, 0.17f, gold2, V(0.55f * s, 0.95f, 0));
                for (int i = 0; i < 5; i++) Add(g, Toon.Box(V(0.13f, 0.105f, 0.19f)), i % 2 == 0 ? E_TEAL : E_GOLD, V((0.33f + i * 0.012f) * s, 1.4f - i * 0.105f, 0.07f)).localRotation = Quaternion.Euler(0, 0, 4f * s);   // 두건의 늘어진 줄무늬
            }
            // 머리 · 두건 · 관
            o.head = CatHead(g, V(0, 1.37f, 0.09f), 1.02f, fur, cream, o, G.C("8af6ec"), true); var h = o.head;
            Ball(h, 0.375f, 0.3f, 0.29f, E_TEAL, V(0, 0.05f, -0.1f)); for (int i = 0; i < 3; i++) Ring(h, 0.335f - i * 0.03f, 0.37f - i * 0.03f, E_GOLD, V(0, 0.07f + i * 0.07f, -0.1f), Quaternion.Euler(-14f, 0, 0), 0.8f);
            Ring(h, 0.27f, 0.345f, E_GOLD, V(0, 0.155f, -0.01f), Quaternion.Euler(-10f, 0, 0), 0.92f, true);
            Tube(h, "rm_crown", E_IVORY, true, new[] { V(0, 0.18f, -0.04f), V(0, 0.2f, -0.04f), V(0, 0.36f, -0.055f), V(0, 0.54f, -0.075f), V(0, 0.64f, -0.085f), V(0, 0.72f, -0.09f), V(0, 0.765f, -0.09f) }, new[] { R(0.17f, 0.16f), R(0.2f, 0.19f), R(0.175f, 0.165f), R(0.105f, 0.1f), R(0.085f, 0.08f), R(0.095f, 0.09f), R(0.006f, 0.006f) }, 28);
            Ring(h, 0.165f, 0.215f, E_GOLD, V(0, 0.27f, -0.047f), Quaternion.identity, 0.95f, true); Ball(h, 0.08f, 0.08f, 0.035f, G.C("ff8a3c"), V(0, 0.27f, 0.165f)); Ring(h, 0.075f, 0.11f, E_GOLD, V(0, 0.27f, 0.165f), Quaternion.Euler(90f, 0, 0), 1f, true);
            // 등 뒤의 해 고리와 열두 칼날(2페이즈에 나타남)
            var rg = o.ring = Toon.Node(g, "ring", V(0, 1.2f, -0.44f)).transform; Ring(rg, 0.58f, 0.7f, E_GOLD, Vector3.zero, Quaternion.Euler(90f, 0, 0), 1f, true); for (int i = 0; i < 12; i++) { var q = Quaternion.Euler(0, 0, i * 30f + 15f); Add(rg, Toon.Cyl(0f, 0.05f, 0.15f, 6), E_GOLD, q * V(0, 0.75f, 0)).localRotation = q; }
            for (int i = 0; i < 12; i++) { var q = Quaternion.Euler(0, 0, i * 30f); var b = Toon.Node(rg, "blade", q * V(0, 0.95f, 0)).transform; b.localRotation = q; ShortBlade(b); b.localScale = Vector3.zero; o.blades.Add(b); }
            // 해에서 뻗는 두 날개(여섯 깃 × 2). 각도는 RamesBoss.Pose가 정함
            foreach (float s in new[] { 1f, -1f }) for (int i = 0; i < 6; i++)
            {
                float L = 1.5f - i * 0.13f; int k = i; var f = Toon.Node(g, "wing", V(0.2f * s, 1.12f, -0.52f - i * 0.012f)).transform; o.wings.Add(f);
                Add(f, Get("rm_fea" + i, () => Slab(0.014f, -0.05f, 0.3f, 0.05f, 0.3f, 0.13f, L * 0.72f, 0.09f, L * 0.94f, 0f, L, -0.09f, L * 0.94f, -0.13f, L * 0.72f)), E_GOLD, Vector3.zero); Add(f, Get("rm_feb" + i, () => Slab(0.018f, -0.045f, L * 0.6f, 0.045f, L * 0.6f, 0.075f, L * 0.78f, 0f, L * 0.92f, -0.075f, L * 0.78f)), i % 2 == 0 ? E_TEAL : E_CLAY, Vector3.zero, false);
            }
            // 팔 · 건틀릿 · 대검
            o.R = MakeLimb(g, 1f, V(0.46f, 1.02f, 0), V(0.62f, 0.72f, 0.3f), 0.1f, fur); o.L = MakeLimb(g, -1f, V(0.46f, 1.02f, 0), V(0.6f, 0.66f, 0.2f), 0.1f, fur);
            foreach (var l in new[] { o.R, o.L }) { Ball(l.t, 0.135f, 0.13f, 0.14f, E_GOLD, Vector3.zero); Ring(l.t, 0.11f, 0.17f, E_TEAL, V(0, 0, -0.12f), Quaternion.Euler(90f, 0, 0), 1f, true); }
            o.R.restQ = o.R.q = Quaternion.Euler(-122f, 14f, 0); o.sword = Toon.Node(o.R.t, "sword", Vector3.zero).transform; Greatsword(o.sword, o.glow, o.parts); o.tip = Toon.Node(o.sword, "tip", V(0, 0, 1.95f)).transform;
            o.limbs.AddRange(new[] { o.R, o.L, o.FR, o.FL }); foreach (var l in o.limbs) l.Step(9f); return o;
        }

        /// 황금 조각들이 틈을 두고 떠서 이어진 대검(칼끝 = +z, 길이 약 2)
        static void Greatsword(Transform t, List<Material> glow, List<Transform> parts)
        {
            Add(t, Toon.Cyl(0.038f, 0.038f, 0.5f, 12), E_TEAL, V(0, 0, 0.02f)).localRotation = Quaternion.Euler(90f, 0, 0); Ball(t, 0.07f, 0.07f, 0.07f, E_CLAY, V(0, 0, -0.26f));
            Ring(t, 0.1f, 0.16f, E_GOLD, V(0, 0, 0.3f), Quaternion.Euler(0, 0, 90f), 1f, true); Ball(t, 0.05f, 0.1f, 0.1f, G.C("ff8a3c"), V(0, 0, 0.3f)); foreach (float s in new[] { -1f, 1f }) Add(t, Get("rm_guard" + s, () => Loft(new[] { V(0, 0.1f * s, 0.3f), V(0, 0.26f * s, 0.34f), V(0, 0.38f * s, 0.46f) }, new[] { R(0.05f, 0.07f), R(0.045f, 0.055f), R(0.005f, 0.005f) }, 14)), E_GOLD, Vector3.zero);
            var m = Toon.Mat(G.C("ffcf4a"), true, 0.12f); glow?.Add(m); float z = 0.44f;
            for (int i = 0; i < 6; i++)
            {
                float len = i == 5 ? 0.4f : 0.23f, w = 0.2f - i * 0.014f; var p = Toon.Node(t, "piece", V(0, 0, z)).transform; parts?.Add(p); int k = i;
                Toon.AddMat(p, Get("rm_piece" + i, () => k == 5 ? Loft(new[] { V(0, 0, 0), V(0, 0, 0.02f), V(0, 0, 0.16f), V(0, 0, len) }, new[] { R(0.02f, w * 0.7f), R(0.04f, w), R(0.036f, w * 0.72f), R(0.003f, 0.004f) }, 4) : Loft(new[] { V(0, 0, 0), V(0, 0, 0.02f), V(0, 0, len - 0.02f), V(0, 0, len) }, new[] { R(0.02f, w * 0.8f), R(0.042f, w), R(0.042f, w * 0.96f), R(0.02f, w * 0.76f) }, 4)), m, Vector3.zero); z += len + 0.035f;
            }
        }

        /// 짧은 황금 칼날 하나(등 뒤의 칼날 · 하늘에서 떨어지는 검 · 플레이어에게 넘어온 칼날). 칼끝 = +y
        public static void ShortBlade(Transform t, Material m = null)
        {
            var c = G.C("ffcf4a"); var r = Toon.AddMat(t, Get("rm_short", () => Loft(new[] { V(0, -0.06f, 0), V(0, -0.04f, 0), V(0, 0.3f, 0), V(0, 0.5f, 0) }, new[] { R(0.03f, 0.015f), R(0.075f, 0.028f), R(0.06f, 0.025f), R(0.003f, 0.003f) }, 4)), m ? m : Toon.Mat(c, true, 0.15f), Vector3.zero);
            var h = Toon.AddMat(t, Toon.Cyl(0.02f, 0.02f, 0.16f, 8), m ? m : Toon.Mat(E_TEAL), V(0, -0.13f, 0)); var gd = Toon.AddMat(t, Toon.Box(V(0.2f, 0.035f, 0.05f)), m ? m : Toon.Mat(E_GOLD), V(0, -0.055f, 0)); foreach (var x in new[] { r, h, gd }) x.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// 던져진 대검(부메랑) · 부서졌다 다시 모이는 대검
        public static void SwordCopy(Transform t, List<Material> glow) => Greatsword(t, glow, null);
    }
}
