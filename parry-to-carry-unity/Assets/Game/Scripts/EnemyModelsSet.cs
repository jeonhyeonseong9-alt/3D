using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 2-3 정예 세트: 가슴을 펴고 내려다보는 키 큰 자칼 격투가. 팔꿈치와 무릎이 굽는 긴 팔다리, 판금 건틀릿, 챔피언 벨트. 앞 = +z.
    public static partial class EnemyModels
    {
        const float TALL = 0.2f; static readonly Color SET_GOLD = G.C("eda63a"), SET_FUR = G.C("454068"), SET_LIT = G.C("5a5486"), SET_DARK = G.C("2c2844"), SET_RED = G.C("c23f38"), SET_RED2 = G.C("8c2a33"), SET_PALE = G.C("ffd996"), SET_BRONZE = G.C("b87328");

        /// 마디가 둘인 팔다리. k = 굵기, 앞쪽 마디 끝(손목 · 발목)에 붙일 것은 wrist에
        static Limb Joint2(Transform g, float s, Vector3 sh, Vector3 rest, float l1, float l2, string key, Vector2[] up, Vector2[] lo, Color c, Vector3 pole)
        {
            var l = new Limb { shoulder = V(sh.x * s, sh.y, sh.z), rest = V(rest.x * s, rest.y, rest.z), l1 = l1, l2 = l2, pole = V(pole.x * s, pole.y, pole.z), poleTo = V(pole.x * s, pole.y, pole.z) }; l.pole0 = l.pole; var z = new[] { V(0, 0, 0), V(0, 0, 0.18f), V(0, 0, 0.42f), V(0, 0, 0.75f), V(0, 0, 1f) };
            l.arm = Toon.Node(g, "upper", l.shoulder).transform; Tube(l.arm, key + "_up", c, true, z, up, 20); l.fore = Toon.Node(g, "fore", l.shoulder).transform; Tube(l.fore, key + "_lo", c, true, z, lo, 20); l.elbow = Toon.Node(g, "elbow", l.shoulder).transform; Ball(l.elbow, up[4].x * 1.12f, up[4].x * 1.12f, up[4].x * 1.12f, c, Vector3.zero);
            l.wrist = Toon.Node(g, "wrist", l.rest).transform; l.t = Toon.Node(g, "hand", l.rest).transform; l.to = l.rest; l.Step(1f); return l;
        }

        /// 건틀릿의 주먹: 손등 판 · 두 마디씩 말아 쥔 네 손가락 · 앞을 감싼 엄지 · 너클 징 · 손등의 해. s = 1 오른손
        static Transform WarFist(Transform hand, float s, List<Material> glow)
        {
            var t = Toon.Node(hand, "gauntlet", Vector3.zero).transform; var gm = Toon.Mat(G.C("ffb04a"), true, 0.7f); glow?.Add(gm);
            Tube(t, "st_palm", SET_DARK, true, new[] { V(0, 0, -0.17f), V(0, 0, -0.13f), V(0, 0, 0.0f), V(0, -0.005f, 0.13f), V(0, -0.01f, 0.18f) }, new[] { R(0.08f, 0.08f), R(0.125f, 0.115f), R(0.185f, 0.135f), R(0.19f, 0.13f), R(0.12f, 0.08f) }, 26);
            for (int i = 0; i < 4; i++)
            {
                float x = (0.141f - i * 0.094f) * s, k = i == 1 ? 1.06f : i == 3 ? 0.92f : 1f; var f = Toon.Node(t, "finger", V(x, 0, 0)).transform; f.localScale = Vector3.one * k;
                Tube(f, "st_f0", SET_GOLD, true, new[] { V(0, 0.125f, 0.10f), V(0, 0.12f, 0.13f), V(0, 0.08f, 0.215f), V(0, 0.0f, 0.255f), V(0, -0.03f, 0.255f) }, new[] { R(0.03f, 0.03f), R(0.049f, 0.049f), R(0.054f, 0.054f), R(0.05f, 0.05f), R(0.03f, 0.03f) }, 14);
                Tube(f, "st_f1", SET_BRONZE, true, new[] { V(0, -0.015f, 0.25f), V(0, -0.04f, 0.245f), V(0, -0.11f, 0.205f), V(0, -0.125f, 0.12f), V(0, -0.12f, 0.09f) }, new[] { R(0.03f, 0.03f), R(0.047f, 0.047f), R(0.049f, 0.049f), R(0.045f, 0.045f), R(0.02f, 0.02f) }, 14);
                Ball(f, 0.056f, 0.05f, 0.056f, SET_PALE, V(0, 0.098f, 0.17f)); var sp = Add(f, Toon.Cyl(0f, 0.036f, 0.12f, 4), SET_PALE, V(0, 0.105f, 0.25f)); sp.localRotation = Quaternion.Euler(74f, 0, 0);
            }
            Tube(t, s > 0 ? "st_thR" : "st_thL", SET_GOLD, true, new[] { V(-0.17f * s, -0.02f, -0.03f), V(-0.19f * s, -0.045f, 0.03f), V(-0.17f * s, -0.105f, 0.15f), V(-0.09f * s, -0.12f, 0.245f), V(-0.0f * s, -0.105f, 0.275f), V(0.02f * s, -0.1f, 0.275f) }, new[] { R(0.04f, 0.04f), R(0.062f, 0.062f), R(0.058f, 0.058f), R(0.052f, 0.052f), R(0.04f, 0.04f), R(0.015f, 0.015f) }, 14);
            // 손등: 겹친 판 둘과 해
            Tube(t, "st_back", SET_GOLD, true, new[] { V(0, 0.05f, -0.16f), V(0, 0.055f, -0.14f), V(0, 0.07f, 0.0f), V(0, 0.07f, 0.1f), V(0, 0.065f, 0.125f) }, new[] { R(0.09f, 0.05f), R(0.13f, 0.08f), R(0.195f, 0.095f), R(0.19f, 0.09f), R(0.12f, 0.05f) }, 24); Ring(t, 0.062f, 0.092f, SET_BRONZE, V(0, 0.16f, -0.01f), Quaternion.Euler(-4f, 0, 0), 1f, true); Toon.AddMat(t, Toon.Sphere(0.066f, 16), gm, V(0, 0.155f, -0.01f)).transform.localScale = V(1f, 0.6f, 1f); return t;
        }
        /// 팔뚝을 감싼 완갑(손목이 원점, 팔꿈치 쪽 = -z): 층층이 벌어진 판 · 빛나는 틈 · 팔꿈치 쪽 칼날 지느러미
        static Transform WarCuff(Transform wrist, float s, List<Material> glow)
        {
            var t = Toon.Node(wrist, "cuff", Vector3.zero).transform; var gm = Toon.Mat(G.C("ffb04a"), true, 0.7f); glow?.Add(gm);
            for (int i = 0; i < 3; i++) { float z = -0.1f - i * 0.105f, r = 0.115f + i * 0.026f; Tube(t, "st_cuff" + i, i == 1 ? SET_BRONZE : SET_GOLD, true, new[] { V(0, 0, z + 0.03f), V(0, 0, z + 0.02f), V(0, 0, z - 0.05f), V(0, 0, z - 0.11f), V(0, 0, z - 0.12f) }, new[] { R(r * 0.8f, r * 0.8f), R(r, r), R(r * 1.08f, r * 1.08f), R(r * 1.24f, r * 1.24f), R(r * 1.0f, r * 1.0f) }, 24); if (i > 0) { var g = Toon.AddMat(t, Toon.Torus(r * 0.98f, r * 1.12f), gm, V(0, 0, z + 0.022f), false).transform; g.localRotation = Quaternion.Euler(90f, 0, 0); } }
            var cap = Add(t, Toon.Cyl(0.172f, 0.172f, 0.012f, 24), SET_DARK, V(0, 0, -0.432f), false); cap.localRotation = Quaternion.Euler(90f, 0, 0);
            Ring(t, 0.1f, 0.135f, E_TEAL, V(0, 0, -0.055f), Quaternion.Euler(90f, 0, 0), 1f, true);
            for (int i = 0; i < 3; i++) { var fn = Add(t, Get("st_fin", () => Slab(0.028f, -0.05f, 0f, 0.055f, 0f, 0.0f, 0.1f, -0.13f, 0.2f)), SET_PALE, V(0.0f, 0.12f + i * 0.02f, -0.16f - i * 0.1f)); fn.localRotation = Quaternion.Euler(0, 90f, 0); fn.localScale = Vector3.one * (0.8f + 0.2f * i); }
            for (int i = 0; i < 4; i++) { var q = Quaternion.Euler(0, 0, 45f + i * 90f); Ball(t, 0.02f, 0.02f, 0.02f, SET_PALE, q * V(0, 0.155f, -0.225f), false); } return t;
        }

        /// 세트. gold를 주면 온몸이 그 재질(분신)
        public static GodParts SetGod(Transform g, Material gold = null)
        {
            var o = new GodParts(); Color fur = SET_FUR, lit = SET_LIT, dk = SET_DARK;
            // 다리: 왼발이 앞, 오른발이 뒤
            Vector2[] th = { R(0.12f, 0.12f), R(0.142f, 0.145f), R(0.142f, 0.15f), R(0.1f, 0.105f), R(0.08f, 0.08f) }, sh = { R(0.082f, 0.082f), R(0.1f, 0.108f), R(0.105f, 0.118f), R(0.068f, 0.072f), R(0.058f, 0.058f) };
            o.FR = Joint2(g, 1f, V(0.13f, 0.62f + TALL, 0), V(0.27f, 0.085f, -0.1f), 0.4f, 0.4f, "st_leg", th, sh, fur, V(0.35f, 0f, 1f)); o.FL = Joint2(g, -1f, V(0.13f, 0.62f + TALL, 0), V(0.25f, 0.085f, 0.15f), 0.4f, 0.4f, "st_leg", th, sh, fur, V(0.35f, 0f, 1f));
            foreach (var l in new[] { o.FR, o.FL })
            {
                Tube(l.t, "st_foot", dk, true, new[] { V(0, -0.02f, -0.1f), V(0, -0.02f, -0.07f), V(0, -0.015f, 0.05f), V(0, -0.03f, 0.18f), V(0, -0.035f, 0.23f) }, new[] { R(0.04f, 0.04f), R(0.075f, 0.066f), R(0.088f, 0.07f), R(0.092f, 0.052f), R(0.05f, 0.03f) }, 18); for (int i = 0; i < 3; i++) Ball(l.t, 0.03f, 0.026f, 0.035f, SET_PALE, V((i - 1) * 0.055f, -0.045f, 0.225f - Mathf.Abs(i - 1) * 0.02f));
                for (int i = 0; i < 2; i++) Ring(l.wrist, 0.052f, 0.082f, E_IVORY, V(0, 0, -0.045f - i * 0.05f), Quaternion.Euler(90f + (i == 0 ? 6f : -7f), 0, 0), 1.15f, i == 0);
                var sg = Tube(l.wrist, "st_shin", SET_GOLD, true, new[] { V(0, 0, -0.12f), V(0, 0, -0.13f), V(0, 0, -0.2f), V(0, 0, -0.3f), V(0, 0, -0.36f) }, new[] { R(0.05f, 0.04f), R(0.075f, 0.055f), R(0.095f, 0.065f), R(0.105f, 0.07f), R(0.04f, 0.02f) }, 18); sg.localPosition = V(0, 0.052f, 0); Ball(l.wrist, 0.03f, 0.022f, 0.05f, SET_RED, V(0, 0.115f, -0.24f)); Ball(l.elbow, 0.085f, 0.07f, 0.085f, SET_GOLD, V(0, 0.02f, 0.05f));
            }
            // 몸: 가는 허리에서 넓은 등과 어깨로 벌어짐
            Tube(g, "st_body", fur, true, new[] { V(0, 0.55f, 0), V(0, 0.58f, 0), V(0, 0.68f, 0), V(0, 0.82f, 0.005f), V(0, 0.97f, 0), V(0, 1.08f, -0.01f), V(0, 1.15f, -0.01f) }, new[] { R(0.14f, 0.12f), R(0.185f, 0.15f), R(0.178f, 0.145f), R(0.265f, 0.19f), R(0.335f, 0.22f), R(0.26f, 0.175f), R(0.1f, 0.1f) }, 36);
            foreach (float s in new[] { 1f, -1f })
            {
                var pc = Ball(g, 0.155f, 0.108f, 0.075f, lit, V(0.128f * s, 0.965f, 0.172f)); pc.localRotation = Quaternion.Euler(-6f, 14f * s, -8f * s); for (int i = 0; i < 3; i++) Ball(g, 0.06f - i * 0.005f, 0.043f, 0.03f, lit, V(0.056f * s, 0.835f - i * 0.075f, 0.178f - i * 0.018f), false);
                Ball(g, 0.128f, 0.08f, 0.1f, fur, V(0.15f * s, 1.115f, -0.02f)).localRotation = Quaternion.Euler(0, 0, -24f * s); Ball(g, 0.128f, 0.132f, 0.128f, lit, V(0.345f * s, 1.035f, 0f));
                Add(g, Get("st_mark", () => Slab(0.012f, -0.09f, 0f, 0.09f, 0.035f, 0.08f, 0.05f, -0.09f, 0.022f)), SET_GOLD, V(0.17f * s, 0.845f, 0.172f), false).localRotation = Quaternion.Euler(0, 24f * s, 28f * s);
            }
            // 챔피언 벨트와 짧은 허리천
            Tube(g, "st_kilt", SET_RED2, true, new[] { V(0, 0.4f, 0), V(0, 0.405f, 0), V(0, 0.5f, 0), V(0, 0.6f, 0), V(0, 0.61f, 0) }, new[] { R(0.22f, 0.2f), R(0.31f, 0.29f), R(0.265f, 0.24f), R(0.205f, 0.17f), R(0.15f, 0.12f) }, 34); Ring(g, 0.285f, 0.322f, SET_GOLD, V(0, 0.408f, 0), Quaternion.identity, 0.94f);
            Tube(g, "st_belt", SET_BRONZE, true, new[] { V(0, 0.565f, 0), V(0, 0.57f, 0), V(0, 0.615f, 0), V(0, 0.66f, 0), V(0, 0.665f, 0) }, new[] { R(0.17f, 0.14f), R(0.222f, 0.185f), R(0.228f, 0.19f), R(0.21f, 0.175f), R(0.16f, 0.13f) }, 34); Ball(g, 0.128f, 0.105f, 0.035f, SET_GOLD, V(0, 0.615f, 0.19f)); Ring(g, 0.056f, 0.08f, SET_RED, V(0, 0.615f, 0.222f), Quaternion.Euler(90f, 0, 0), 1f, true); var bm = Toon.Mat(G.C("ffb04a"), true, 0.6f); o.glow.Add(bm); Toon.AddMat(g, Toon.Sphere(0.05f, 16), bm, V(0, 0.615f, 0.222f)).transform.localScale = V(1f, 1f, 0.5f);
            foreach (float s in new[] { 1f, -1f }) Ball(g, 0.05f, 0.058f, 0.025f, SET_PALE, V(0.165f * s, 0.615f, 0.13f)).localRotation = Quaternion.Euler(0, 48f * s, 0);
            Add(g, Get("st_flap2", () => Slab(0.02f, -0.085f, 0f, 0.085f, 0f, 0.07f, -0.27f, 0f, -0.34f, -0.07f, -0.27f)), SET_RED, V(0, 0.55f, 0.225f)).localRotation = Quaternion.Euler(-13f, 0, 0); Ring(g, 0.03f, 0.048f, SET_GOLD, V(0, 0.33f, 0.292f), Quaternion.Euler(77f, 0, 0));
            // 오른쪽 어깨: 겹친 판 셋과 뿔
            var pa = Toon.Node(g, "pauldron", V(0.375f, 1.06f, 0)).transform; pa.localRotation = Quaternion.Euler(0, 0, -16f); for (int i = 2; i >= 0; i--) { var pl = Ball(pa, 0.175f - i * 0.006f, 0.11f, 0.185f - i * 0.008f, i == 1 ? SET_BRONZE : SET_GOLD, V(0.035f * i, 0.055f - i * 0.075f, 0)); pl.localRotation = Quaternion.Euler(0, 0, -12f * i); } for (int i = 0; i < 3; i++) { var sp = Add(pa, Toon.Cyl(0f, 0.05f - i * 0.006f, 0.22f - i * 0.04f, 6), SET_PALE, V(-0.03f + i * 0.085f, 0.2f - i * 0.055f, 0)); sp.localRotation = Quaternion.Euler(0, 0, -8f - i * 32f); } Ball(pa, 0.045f, 0.045f, 0.025f, SET_RED, V(0.03f, 0.05f, 0.175f));
            // 목의 붉은 천과 길게 날리는 두 갈래
            Ring(g, 0.1f, 0.215f, SET_RED, V(0, 1.15f, 0.0f), Quaternion.Euler(8f, 0, 0), 1.15f, true); var cp = o.cape = Toon.Node(g, "scarf", V(-0.04f, 1.14f, -0.15f)).transform;
            foreach (float sd in new[] { 1f, -1f }) { float s1 = sd; Matte(Add(cp, Get("st_scarf" + sd, () => Cloth(9, 24, 0.02f, (x, q) => V(s1 * (0.05f + 0.2f * q) + x * Mathf.Lerp(0.06f, 0.125f, q), -0.34f * q + 0.07f * Mathf.Sin(q * 7f + s1), -0.04f - (s1 > 0 ? 1.15f : 0.9f) * Mathf.Pow(q, 0.9f)))), sd > 0f ? SET_RED : SET_RED2, Vector3.zero)); }
            Tube(g, "st_tail2", fur, true, new[] { V(0, 0.54f, -0.14f), V(0.04f, 0.46f, -0.32f), V(0.1f, 0.56f, -0.47f), V(0.12f, 0.74f, -0.46f) }, new[] { R(0.045f, 0.045f), R(0.05f, 0.05f), R(0.055f, 0.055f), R(0.012f, 0.012f) }, 14);
            o.head = JackalHead(g, V(0, 1.31f, 0.08f), 0.7f, fur, SET_GOLD, o, true); 
            // 팔: 어깨 → 팔꿈치 → 손. 왼 주먹은 허리에 얹고 오른팔은 늘어뜨림(가드를 올리지 않는 여유)
            Vector2[] ua = { R(0.088f, 0.088f), R(0.112f, 0.112f), R(0.115f, 0.118f), R(0.084f, 0.086f), R(0.07f, 0.07f) }, fa = { R(0.072f, 0.072f), R(0.094f, 0.094f), R(0.092f, 0.092f), R(0.066f, 0.066f), R(0.056f, 0.056f) };
            o.R = Joint2(g, 1f, V(0.36f, 1.03f, 0), V(0.56f, 0.5f, 0.12f), 0.35f, 0.38f, "st_arm", ua, fa, fur, V(0.9f, 0f, -0.7f)); o.L = Joint2(g, -1f, V(0.36f, 1.03f, 0), V(0.37f, 0.66f, 0.1f), 0.35f, 0.38f, "st_arm", ua, fa, fur, V(1f, 0.1f, -0.35f));
            o.R.restQ = o.R.q = Quaternion.Euler(72f, 8f, 0); o.L.restQ = o.L.q = Quaternion.Euler(38f, 62f, 0);
            foreach (var l in new[] { o.R, o.L })
            {
                // 건틀릿 속의 붕대 감은 맨주먹
                Ball(l.t, 0.095f, 0.09f, 0.1f, E_IVORY, V(0, 0, 0.02f)); for (int i = 0; i < 4; i++) Ball(l.t, 0.026f, 0.034f, 0.024f, lit, V(-0.063f + i * 0.042f, 0.005f, 0.105f), false); Ring(l.t, 0.082f, 0.1f, G.C("d8c49a"), V(0, 0, 0.02f), Quaternion.Euler(74f, 0, 0), 1.2f); for (int i = 0; i < 3; i++) Ring(l.wrist, 0.05f, 0.08f, i == 1 ? G.C("d8c49a") : E_IVORY, V(0, 0, -0.07f - i * 0.042f), Quaternion.Euler(90f + (i - 1) * 9f, 0, 0), 1.2f, i == 0);
                Ring(l.elbow, 0.062f, 0.095f, SET_GOLD, Vector3.zero, Quaternion.Euler(90f, 0, 0), 1f);
            }
            o.gR = WarFist(o.R.t, 1f, o.glow); o.gL = WarFist(o.L.t, -1f, o.glow); o.cR = WarCuff(o.R.wrist, 1f, o.glow); o.cL = WarCuff(o.L.wrist, -1f, o.glow);
            o.limbs.AddRange(new[] { o.R, o.L, o.FR, o.FL });
            // 다리가 길어진 만큼 윗몸을 통째로 올림
            var lg = new HashSet<Transform>(); foreach (var l in new[] { o.FR, o.FL }) foreach (var x in new[] { l.t, l.arm, l.fore, l.elbow, l.wrist }) lg.Add(x); foreach (Transform x in g) if (!lg.Contains(x)) x.localPosition += Vector3.up * TALL; foreach (var l in new[] { o.R, o.L }) { l.shoulder.y += TALL; l.off = Vector3.up * TALL; l.to = l.rest + l.off; }
            if (gold) { foreach (var r in g.GetComponentsInChildren<MeshRenderer>()) { r.sharedMaterial = gold; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } o.glow.Clear(); o.eyes.Clear(); }
            foreach (var l in o.limbs) l.Step(9f); return o;
        }
        /// 가드를 든 손의 기울기(너클이 위 · 안쪽을 봄)
        public static Quaternion GUARD(float s) => Quaternion.Euler(-48f, -16f * s, 12f * s);

        // ───────── 러쉬의 주먹: 진짜 팔과 똑같은 건틀릿 · 완갑 · 팔뚝을 색마다 한 덩어리로 합쳐 여러 개를 싸게 그림

        public class Baked { public readonly List<(Mesh m, Material mat)> parts = new List<(Mesh, Material)>(); }
        /// 물건 하나를 같은 색끼리 합침(원본은 지움)
        static Baked Bake(Transform src)
        {
            var o = new Baked(); var by = new Dictionary<string, (List<CombineInstance> l, Material m)>(); var inv = src.worldToLocalMatrix;
            foreach (var f in src.GetComponentsInChildren<MeshFilter>()) { var m = f.GetComponent<MeshRenderer>().sharedMaterial; string k = m.GetColor("_BaseColor") + "|" + (m.HasProperty("_Outline") && m.GetFloat("_Outline") > 0f) + m.HasProperty("_EmissionColor"); if (!by.TryGetValue(k, out var e)) by[k] = e = (new List<CombineInstance>(), m); e.l.Add(new CombineInstance { mesh = f.sharedMesh, transform = inv * f.transform.localToWorldMatrix }); }
            foreach (var e in by.Values) { var m = new Mesh { name = "rushFist" }; m.CombineMeshes(e.l.ToArray(), true, true); m.RecalculateBounds(); o.parts.Add((m, e.m)); } Object.DestroyImmediate(src.gameObject); return o;
        }
        /// 주먹부터 팔꿈치 위까지. bare = 건틀릿을 벗은 붕대 주먹
        public static Baked RushArm(bool bare, bool stub = false)
        {
            var r = new GameObject("rushArm").transform; var a = Toon.Node(r, "arm", Vector3.zero).transform; if (stub) Ball(a, 0.13f, 0.13f, 0.24f, SET_FUR, V(0, 0, -0.26f)); else Tube(a, "st_rusharm", SET_FUR, true, new[] { V(0, 0, -1.9f), V(0, 0, -1.85f), V(0, 0, -1.2f), V(0, 0, -0.65f), V(0, 0, -0.2f), V(0, 0, 0f) }, new[] { R(0.01f, 0.01f), R(0.06f, 0.06f), R(0.13f, 0.13f), R(0.15f, 0.15f), R(0.1f, 0.1f), R(0.07f, 0.07f) }, 14);
            if (!bare) { WarFist(r, 1f, null); for (int i = 0; i < 2; i++) { float z = -0.2f - i * 0.16f, q = 0.135f + i * 0.03f; Tube(r, "st_rcuff" + i, i == 0 ? SET_GOLD : SET_BRONZE, true, new[] { V(0, 0, z + 0.05f), V(0, 0, z + 0.04f), V(0, 0, z - 0.07f), V(0, 0, z - 0.15f), V(0, 0, z - 0.16f) }, new[] { R(q * 0.8f, q * 0.8f), R(q, q), R(q * 1.08f, q * 1.08f), R(q * 1.2f, q * 1.2f), R(q * 0.9f, q * 0.9f) }, 20); } Ring(r, 0.12f, 0.165f, SET_RED, V(0, 0, -0.14f), Quaternion.Euler(90f, 0, 0), 1.1f, true); }
            else { Ball(r, 0.17f, 0.15f, 0.17f, E_IVORY, V(0, 0, 0.02f)); for (int i = 0; i < 4; i++) Ball(r, 0.048f, 0.06f, 0.045f, SET_LIT, V(-0.115f + i * 0.077f, 0.01f, 0.17f)); for (int i = 0; i < 4; i++) Ring(r, 0.09f, 0.14f, i % 2 == 0 ? G.C("d8c49a") : E_IVORY, V(0, 0, -0.14f - i * 0.075f), Quaternion.Euler(90f + (i % 2) * 9f, 0, 0), 1.2f, true); }
            return Bake(r);
        }
        public static Transform Spawn(Baked b, out MeshRenderer[] rs) { var t = new GameObject("rushFist").transform; rs = new MeshRenderer[b.parts.Count]; for (int i = 0; i < rs.Length; i++) rs[i] = Toon.AddMat(t, b.parts[i].m, b.parts[i].mat, Vector3.zero, false); return t; }
    }
}
