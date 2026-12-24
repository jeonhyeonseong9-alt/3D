using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 보스 녹타: 큰 머리 + 통통한 몸통의 고블린 두목. 앞 = +z.
    /// 원칙(단검 사진 + 자료 조사): 큰 머리에 작고 통통한 몸통 · 큰 눈은 낮고 넓게 · 작은 입 · 짧은 팔다리에 큰 손발 · 날카로움은 칼 · 망토 끝 · 왕관에만.
    public static partial class EnemyModels
    {
        public class KingParts { public Transform root, head; public KingArm armR, armL; public readonly List<Material> eyes = new List<Material>(), blades = new List<Material>(); }

        /// 어깨 - 손 - 단검 한 벌. up 0 = 팔을 내리고 단검을 늘어뜨림, 1 = 팔을 들고 단검을 세움(공격)
        public class KingArm
        {
            public Transform arm, hand, hold; public Quaternion rest; public float up; float s;
            static readonly Vector3 SH = new Vector3(0.35f, 0.63f, 0.05f), DOWN = new Vector3(0.59f, 0.41f, 0.14f), UP = new Vector3(0.62f, 0.74f, 0.25f);
            public const float LEN = 0.338f;
            Vector3 M(Vector3 v) => new Vector3(v.x * s, v.y, v.z);
            public KingArm(float side) { s = side; }
            /// wrist = 공격 자세(손목 회전). 내린 팔에는 조금만 섞어 걸을 때 살랑이게 함
            public void Pose(Quaternion wrist)
            {
                var a = M(SH); var p = Vector3.Slerp(M(DOWN) - a, M(UP) - a, up);
                hand.localPosition = a + p; arm.localPosition = a;
                arm.localRotation = Quaternion.LookRotation(p, Vector3.up); arm.localScale = new Vector3(1f, 1f, p.magnitude / LEN);
                hand.localRotation = Quaternion.Slerp(Quaternion.identity, wrist, Mathf.Lerp(0.2f, 1f, up));
                hold.localRotation = Quaternion.Slerp(rest, Quaternion.identity, up);
            }
        }

        /// 천: 흰 광택 점만 빼고 색의 선명함(+18%)은 그대로
        static void Matte(Transform t)
        {
            var m = t.GetComponent<MeshRenderer>().sharedMaterial; var c = m.GetColor("_BaseColor"); float l = c.linear.r * 0.2127f + c.linear.g * 0.7152f + c.linear.b * 0.0722f;
            var k = Color.LerpUnclamped(new Color(l, l, l), c.linear, 1.18f); m.SetFloat("_Spec", 0f); m.SetColor("_BaseColor", new Color(Mathf.Max(k.r, 0f), Mathf.Max(k.g, 0f), Mathf.Max(k.b, 0f)).gamma);
        }

        /// 바깥 윤곽에만 가는 테두리 빛. minY 아래(망토 주름)에는 없음
        static void Rim(Transform t, float minY)
        {
            var r = t.GetComponent<MeshRenderer>(); var m = new Material(Shader.Find("Ptc/BossRim")); m.SetFloat("_MinY", minY);
            r.sharedMaterials = new[] { r.sharedMaterial, m };
        }

        /// 몸을 감싸는 얇은 천. at(가로 -1~1, 세로 0~1) = 바깥면 자리. 닫힌 덩어리라 테두리 선이 깨끗함
        static Mesh Cloth(int cols, int rows, float th, System.Func<float, float, Vector3> at)
        {
            var v = new List<Vector3>(); var t = new List<int>(); int ring = cols * 2;
            for (int j = 0; j < rows; j++)
            {
                float y = j / (rows - 1f);
                for (int i = 0; i < cols; i++) v.Add(at(i * 2f / (cols - 1f) - 1f, y));
                for (int i = cols - 1; i >= 0; i--) { var p = at(i * 2f / (cols - 1f) - 1f, y); var o = V(p.x, 0, p.z).normalized; v.Add(p - o * th); }
            }
            for (int j = 0; j < rows - 1; j++) for (int i = 0; i < ring; i++) { int a = j * ring + i, b = j * ring + (i + 1) % ring; t.AddRange(new[] { a, a + ring, b, b, a + ring, b + ring }); }
            for (int i = 0; i < cols - 1; i++)
            {
                int a = i, b = i + 1, c = ring - 1 - i, d = ring - 2 - i, e = (rows - 1) * ring;
                t.AddRange(new[] { a, b, c, b, d, c, e + a, e + c, e + b, e + b, e + c, e + d });
            }
            return Finish(v, t);
        }

        /// 두건 앞쪽 맞닿은 이음선이 보이지 않게 양 끝의 면 방향을 똑같이 맞춤
        static Mesh Seamless(int cols, int rows, Mesh m)
        {
            var n = m.normals; var v = m.vertices; int ring = cols * 2, closed = 0;
            for (int j = 0; j < rows; j++, closed++)
            {
                int a = j * ring, b = a + cols - 1; if ((v[a] - v[b]).sqrMagnitude > 1e-4f) break;
                var k = (n[a + 1] + n[b - 1]).normalized; n[a] = n[b] = k; n[a + ring - 1] = n[b + 1] = (n[a + ring - 2] + n[b + 2]).normalized;
            }
            bool Edge(int i) => i / ring < closed && (i % ring == 0 || i % ring == ring - 1 || i % ring == cols - 1 || i % ring == cols);
            var t = new List<int>(); var old = m.triangles;   // 맞닿은 자리 안쪽의 숨은 벽은 뺌(테두리 선이 새어 나오지 않게)
            for (int i = 0; i < old.Length; i += 3) if (!(Edge(old[i]) && Edge(old[i + 1]) && Edge(old[i + 2]))) { t.Add(old[i]); t.Add(old[i + 1]); t.Add(old[i + 2]); }
            m.SetTriangles(t, 0); m.normals = n; return m;
        }

        static float Saw(float x) => 1f - Mathf.Abs(Mathf.Repeat(x, 1f) * 2f - 1f);

        // ── 달걀 몸: 아래가 살짝 더 불룩함
        const float EGG_LO = 0.13f, EGG_HI = 1.4f, EGG_R = 0.69f, EGG_Z = 0.92f;
        static float Egg(float y)
        {
            float t = Mathf.Clamp01((y - EGG_LO) / (EGG_HI - EGG_LO));
            return EGG_R * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.86f))), 0.68f);
        }
        /// 몸 앞면 위의 점(얼굴 부품을 붙일 자리)
        static Vector3 OnEgg(float x, float y, float up = 0f) { float r = Egg(y); return V(x, y, r * EGG_Z * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / (r * r))) + up); }

        /// 두건 앞이 벌어진 정도(라디안). 위는 둥근 아치, 아래로 갈수록 벌어짐
        static float Gap(float y) => y > 1.13f ? 0f : y > 0.72f ? 0.98f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((y - 0.72f) / 0.41f, 2f))) : 0.98f + 0.55f * (0.72f - y);
        static float HoodR(float y) => Egg(Mathf.Min(y, 1.395f)) * 1.02f + 0.045f;

        const float HEAD = 0.72f, CHIN = 0.73f;   // 머리 크기 · 턱 높이

        public static KingParts King(Transform body, bool rim)
        {
            var o = new KingParts(); var g = o.root = Toon.Node(body, "king", Vector3.zero).transform;
            Color cl = G.C("4a3570"), cd = G.C("2e2048"), skin = G.C("6fae5c"), gold = G.C("ffcf4a"), dark = G.C("2a2036"), wrap = G.C("efe6d8");

            // 짧은 다리(통 넓은 반바지) + 큼직한 신발: 왼발이 살짝 앞
            foreach (float s in new[] { -1f, 1f })
            {
                float z = s < 0f ? 0.09f : -0.05f;
                Matte(Tube(g, "ks_leg" + s, cl, true, new[] { V(0.14f * s, 0.34f, z * 0.4f), V(0.18f * s, 0.27f, z * 0.6f), V(0.21f * s, 0.17f, z), V(0.21f * s, 0.16f, z) }, new[] { R(0.15f, 0.16f), R(0.165f, 0.17f), R(0.17f, 0.175f), R(0.08f, 0.08f) }, 24));
                Tube(g, "ks_shoe" + s, dark, true, new[] { V(0.21f * s, 0.095f, z - 0.16f), V(0.22f * s, 0.1f, z - 0.04f), V(0.25f * s, 0.095f, z + 0.14f), V(0.28f * s, 0.07f, z + 0.29f), V(0.3f * s, 0.06f, z + 0.39f) },
                    new[] { R(0.08f, 0.07f), R(0.14f, 0.1f), R(0.13f, 0.09f), R(0.075f, 0.055f), R(0.01f, 0.01f) }, 26);
            }
            // 통통한 몸통 + 고블린 배 무늬
            float[] by = { 0.2f, 0.23f, 0.38f, 0.56f, 0.72f, 0.82f, 0.88f }, bx = { 0.2f, 0.32f, 0.43f, 0.45f, 0.38f, 0.25f, 0.12f }, bz = { 0.18f, 0.29f, 0.385f, 0.4f, 0.33f, 0.22f, 0.11f };
            Add(g, Get("ks_torso", () => { var p = new Vector3[7]; var r = new Vector2[7]; for (int i = 0; i < 7; i++) { p[i] = V(0, by[i], 0); r[i] = R(bx[i], bz[i]); } return Loft(p, r, 44); }), skin, Vector3.zero);
            Ball(g, 0.25f, 0.155f, 0.06f, Color.Lerp(skin, Color.white, 0.5f), V(0, 0.565f, 0.348f), false);
            // 챔피언 벨트
            Tube(g, "ks_belt", dark, true, new[] { V(0, 0.285f, 0), V(0, 0.29f, 0), V(0, 0.34f, 0), V(0, 0.39f, 0), V(0, 0.395f, 0) }, new[] { R(0.36f, 0.32f), R(0.41f, 0.37f), R(0.435f, 0.392f), R(0.445f, 0.402f), R(0.38f, 0.34f) }, 44);
            Ball(g, 0.13f, 0.088f, 0.034f, gold, V(0, 0.34f, 0.4f)); Toon.Add(g, Toon.Sphere(0.036f, 14), G.C("ff4a6a"), V(0, 0.34f, 0.432f), false, 1.2f);

            // 등 뒤 망토(끝은 크고 뾰족하게) + 목도리
            var cape = Add(g, Get("ks_cape", () => Cloth(101, 30, 0.028f, (x, q) =>
            {
                float a = x * 1.62f, y = Mathf.Lerp(0.86f, 0.03f, q), r = Mathf.Lerp(0.27f, 0.66f, Mathf.Pow(q, 0.62f));
                float hem = (0.2f + 0.08f * Mathf.Abs(x)) * Saw(x * 2.5f + 0.5f) * Mathf.Pow(Mathf.Clamp01((q - 0.5f) / 0.5f), 1.3f);
                return V(Mathf.Sin(a) * r, y + hem, -Mathf.Cos(a) * r * 0.95f);
            })), cl, Vector3.zero); Matte(cape);
            Matte(Tube(g, "ks_scarf", cd, true, new[] { V(0, 0.72f, 0), V(0, 0.735f, 0), V(0, 0.8f, 0), V(0, 0.86f, 0), V(0, 0.875f, 0) }, new[] { R(0.3f, 0.27f), R(0.385f, 0.345f), R(0.4f, 0.36f), R(0.34f, 0.31f), R(0.2f, 0.2f) }, 44));

            KingHead(g, o, cl, cd, skin, gold, rim);
            foreach (float s in new[] { -1f, 1f })
            {
                var k = new KingArm(s) { arm = Toon.Node(g, "arm", Vector3.zero).transform };
                Tube(k.arm, "ks_arm", skin, true, new[] { Vector3.zero, V(0, 0.03f, KingArm.LEN * 0.5f), V(0, 0, KingArm.LEN) }, new[] { R(0.095f, 0.095f), R(0.09f, 0.09f), R(0.09f, 0.09f) }, 20);
                KingHand(g, s, k, o, wrap, gold, dark); k.Pose(Quaternion.identity); if (s > 0f) o.armR = k; else o.armL = k;
            }
            if (rim) Rim(cape, 0.45f);
            return o;
        }

        /// 두건 쓴 큰 머리. 달걀 머리 좌표(EGG_*)로 만든 뒤 통째로 줄여 턱을 목 위에 얹음
        static void KingHead(Transform root, KingParts o, Color cl, Color cd, Color skin, Color gold, bool rim)
        {
            var g = o.head = Toon.Node(root, "head", V(0, CHIN - EGG_LO * HEAD, 0.03f)).transform; g.localScale = Vector3.one * HEAD;
            Add(g, Get("kr_body", () =>
            {
                const int N = 17; var p = new Vector3[N]; var r = new Vector2[N];
                for (int i = 0; i < N; i++) { float y = Mathf.Lerp(EGG_LO, EGG_HI, 0.5f - 0.5f * Mathf.Cos(Mathf.PI * i / (N - 1f))), e = Mathf.Max(0.004f, Egg(y)); p[i] = V(0, y, 0); r[i] = R(e, e * EGG_Z); }
                return Loft(p, r, 48);
            }), skin, Vector3.zero);
            var hood = Add(g, Get("ks_hood", () => Seamless(121, 60, Cloth(121, 60, 0.03f, (x, q) =>
            {
                float y = Mathf.Lerp(1.43f, 0.24f, q), r = q < 0.005f ? 0.01f : HoodR(y), a = x * (Mathf.PI - Gap(y));
                return V(Mathf.Sin(a) * r, y, -Mathf.Cos(a) * r * EGG_Z);
            }))), cl, Vector3.zero); Matte(hood); if (rim) Rim(hood, 0.5f);
            Matte(Add(g, Get("ks_brim", () =>
            {
                const int N = 21; var p = new Vector3[N]; var r = new Vector2[N];
                for (int i = 0; i < N; i++)
                {
                    float k = i * 2f / (N - 1f) - 1f, s = Mathf.Sign(k), c = Mathf.Abs(k), y, gap;   // 가운데(위)에서 양옆 아래로
                    if (c < 0.62f) { float th = c / 0.62f * Mathf.PI * 0.5f; y = 0.72f + 0.41f * Mathf.Cos(th); gap = 0.98f * Mathf.Sin(th); } else { y = Mathf.Lerp(0.72f, 0.24f, (c - 0.62f) / 0.38f); gap = Gap(y); }
                    float a = Mathf.PI - gap, e = HoodR(y) - 0.005f; p[i] = V(Mathf.Sin(a) * e * s, y, -Mathf.Cos(a) * e * EGG_Z);
                    r[i] = R(0.055f, 0.055f);
                }
                return Loft(p, r, 14);
            }), cd, Vector3.zero));
            Matte(Tube(g, "kr_tip", cl, true, new[] { V(0, 1.24f, -0.12f), V(0, 1.42f, -0.24f), V(0.02f, 1.5f, -0.46f), V(0.06f, 1.4f, -0.68f), V(0.1f, 1.22f, -0.78f) }, new[] { R(0.36f, 0.3f), R(0.27f, 0.22f), R(0.15f, 0.14f), R(0.07f, 0.07f), R(0.004f, 0.004f) }, 32));
            KingFace(g, o, skin);
            foreach (float s in new[] { -1f, 1f })
                Tube(g, "kr_ear" + s, skin, true, new[] { V(0.5f * s, 0.98f, -0.04f), V(0.74f * s, 1.09f, -0.05f), V(0.97f * s, 1.02f, -0.06f), V(1.09f * s, 0.8f, -0.06f) }, new[] { R(0.1f, 0.08f), R(0.155f, 0.085f), R(0.14f, 0.075f), R(0.008f, 0.008f) }, 26);
            KingCrown(g, gold);
        }

        /// 옹졸한 얼굴. 고블린과 같은 부품(노란 눈 · 굵은 눈썹 · 송곳니 · 홍조)을 크게: 반쯤 내려온 눈꺼풀, 정면을 보는 눈동자. 입은 그리지 않고 송곳니만
        static void KingFace(Transform g, KingParts o, Color skin)
        {
            var lid = Get("kr_lid", () => Loft(new[] { V(0, 0, 0), V(0, 0.02f, 0), V(0, 0.45f, 0), V(0, 0.8f, 0), V(0, 0.97f, 0), V(0, 1f, 0) }, new[] { R(0.97f, 0.97f), R(1f, 1f), R(0.89f, 0.89f), R(0.6f, 0.6f), R(0.24f, 0.24f), R(0.01f, 0.01f) }, 30));
            var lidC = Color.Lerp(skin, Color.black, 0.17f);
            foreach (float s in new[] { -1f, 1f })
            {
                var at = OnEgg(0.215f * s, 0.7f, -0.015f); var turn = Quaternion.Euler(0, 16f * s, 0);
                var e = Toon.Node(g, "eye", at).transform; e.localRotation = turn;
                o.eyes.Add(Ball(e, 0.15f, 0.165f, 0.07f, G.C("fff3a0"), Vector3.zero, false).GetComponent<MeshRenderer>().sharedMaterial);
                Ball(e, 0.06f, 0.068f, 0.04f, INK, V(-0.02f * s, -0.022f, 0.052f), false);
                var up = Add(e, lid, lidC, V(0, 0.052f, 0.003f), false); up.localScale = V(0.163f, 0.128f, 0.082f); up.localRotation = Quaternion.Euler(0, 0, 9f * s);
                Brow(Add(g, Toon.Box(V(0.25f, 0.068f, 0.07f)), Color.Lerp(skin, Color.black, 0.6f), OnEgg(0.2f * s, 0.887f + (s > 0f ? 0.025f : 0f), 0.02f), false), Quaternion.Euler(-14f, 14f * s, 13f * s));
                Ball(g, 0.085f, 0.05f, 0.022f, G.C("ffb0bf"), OnEgg(0.38f * s, 0.515f, 0.004f), false).localRotation = Quaternion.Euler(0, 36f * s, 0);
                Add(g, Toon.Cyl(0f, 0.034f, 0.085f, 8), Color.white, OnEgg(0.055f * s, 0.463f, 0.014f), false).localRotation = G.R(Mathf.PI, 0, 0);
            }
        }

        static void Brow(Transform t, Quaternion q) { t.localRotation = q; Matte(t); }

        /// 몸에 비해 작은 왕관을 삐뚤게. 살 다섯 중 하나는 부러짐
        static void KingCrown(Transform g, Color gold)
        {
            var c = Toon.Node(g, "crown", V(0.13f, 1.43f, 0.06f)).transform; c.localRotation = Quaternion.Euler(10f, 0, -15f);
            Toon.Add(c, Get("kr_crown", () =>
            {
                var m = Loft(new[] { V(0, -0.07f, 0), V(0, -0.055f, 0), V(0, 0.03f, 0), V(0, 0.07f, 0) }, new[] { R(0.2f, 0.2f), R(0.21f, 0.21f), R(0.215f, 0.215f), R(0.225f, 0.225f) }, 100);
                var v = m.vertices;
                for (int i = 0; i < v.Length; i++)
                {
                    if (new Vector2(v[i].x, v[i].z).magnitude < 0.05f) { if (v[i].y > 0f) v[i].y = -0.02f; continue; }
                    float a = Mathf.Repeat(Mathf.Atan2(v[i].x, v[i].z) / (Mathf.PI * 2f), 1f) * 5f; int n = Mathf.FloorToInt(a + 0.5f) % 5;
                    float up = Mathf.Clamp01((v[i].y + 0.03f) / 0.1f), tooth = 1f - 2f * Mathf.Abs(a + 0.5f - Mathf.Floor(a + 0.5f) - 0.5f);
                    float hi = n == 4 ? Mathf.Min(tooth * 0.2f, 0.07f + 0.02f * Mathf.Sin(a * 40f)) : tooth * (n == 0 ? 0.24f : 0.19f), k = 1f + 0.16f * tooth * up;
                    v[i] = V(v[i].x * k, v[i].y + hi * up, v[i].z * k);
                }
                m.vertices = v; m.RecalculateNormals(); m.RecalculateBounds(); return m;
            }), gold, Vector3.zero, true, 0.25f);
            Toon.Add(c, Toon.Sphere(0.05f, 14), G.C("ff4a6a"), V(0, 0.02f, 0.215f), false, 1.4f);
        }

        /// 붕대 감은 통통한 주먹 + 넓적하고 삐뚤한 단검
        static void KingHand(Transform g, float s, KingArm k, KingParts o, Color wrap, Color gold, Color grip)
        {
            var w = k.hand = Toon.Node(g, "hand", Vector3.zero).transform;
            Ball(w, 0.165f, 0.15f, 0.165f, wrap, Vector3.zero);
            Tube(w, "kr_thumb" + s, wrap, true, new[] { V(-0.13f * s, -0.01f, 0.07f), V(-0.08f * s, 0.03f, 0.15f), V(0.03f * s, 0.05f, 0.175f), V(0.075f * s, 0.05f, 0.165f) }, new[] { R(0.05f, 0.05f), R(0.058f, 0.058f), R(0.055f, 0.055f), R(0.02f, 0.02f) }, 16);   // 칼자루를 감싼 엄지
            Add(w, Toon.Torus(0.125f, 0.165f), Color.Lerp(wrap, Color.black, 0.22f), V(0, -0.075f, 0), false).localRotation = Quaternion.Euler(8f, 0, 12f * s);   // 붕대 한 줄
            var h = k.hold = Toon.Node(w, "hold", Vector3.zero).transform; var tip = V(0.56f * s, -0.38f, 0.73f).normalized;   // 단검 끝은 앞쪽 바깥 아래로 늘어뜨리고, 날은 세워 쥠
            k.rest = Quaternion.LookRotation(Vector3.Cross(tip, Vector3.up) * -s, tip);
            Add(h, Toon.Cyl(0.045f, 0.045f, 0.26f, 12), grip, V(0, 0.08f, 0));
            Add(h, Toon.Capsule(0.05f, 0.36f), gold, V(0, 0.2f, 0)).localRotation = Quaternion.Euler(0, 0, 90f);
            var bm = Toon.Mat(G.C("d9dcef"), true, 0f, 0.015f); o.blades.Add(bm);
            Toon.AddMat(h, Get("kr_blade" + s, () => Loft(new[] { V(0, 0.2f, 0), V(0.015f * s, 0.34f, 0), V(-0.015f * s, 0.5f, 0), V(0.02f * s, 0.64f, 0), V(0.05f * s, 0.86f, 0) },
                new[] { R(0.09f, 0.032f), R(0.125f, 0.038f), R(0.115f, 0.036f), R(0.125f, 0.034f), R(0.003f, 0.003f) }, 20)), bm, Vector3.zero);
        }
    }
}
