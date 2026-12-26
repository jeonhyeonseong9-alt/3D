using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 돔 궁전 맵: 섬들을 통째로 덮은 거대한 돔 궁전. 돔 벽과 천장 그림은 셰이더(PtcDome.hlsl)가 맡고,
    /// 그 앞에 서는 것(돔을 받치는 기둥 고리 · 돔까지 닿는 큰 기둥 · 샹들리에 · 수호 석상 · 바위섬 · 빛줄기)은 여기서 지음.
    /// 섬 아래는 안개가 깔린 깊은 낭떠러지. 기둥도 석상도 밑동이 안개 속으로 사라짐.
    public partial class Level
    {
        static readonly Color ROCK = G.C("8481d6"), ROCK2 = G.C("a39fec"), ROCK3 = G.C("c8c5fb"), LILAC = G.C("c9a6ff"), ICE = G.C("a8d8ff"), AZURE = G.C("7fb0ff");
        Vector3 domeC; float domeR;
        readonly List<Vector4> pools = new List<Vector4>(), poolDirs = new List<Vector4>();   // 빛이 모이는 자리: x, z, 반지름, 종류(1 방 한가운데, 2 창빛) / 창빛의 방향 xz, 너비 · 길이의 절반

        /// 돔의 자리와 크기: 모든 섬을 넉넉히 덮음
        void DomeSetup()
        {
            Vector3 lo = Vector3.one * 1e9f, hi = -lo; foreach (var s in sides) { lo = Vector3.Min(lo, s.a); hi = Vector3.Max(hi, s.a); }
            domeC = (lo + hi) * 0.5f; domeC.y = 0f; float far = 0f; foreach (var s in sides) far = Mathf.Max(far, G.Flat(s.a - domeC).magnitude);
            domeR = Mathf.Max(66f, far + 30f); Shader.SetGlobalVector("_PtcDome", new Vector4(domeC.x, domeC.z, domeR, BASE_Y));
        }
        /// 그 자리에서 돔 천장까지의 높이(월드 y)
        float DomeY(Vector3 p) { if (Sand) return TombY(p); float q = Mathf.Clamp01(G.Flat(p - domeC).magnitude / domeR); return BASE_Y + domeR / 80f * (33.6f + 52.8f * Mathf.Sqrt(1f - q * q)); }

        /// 섬 가장자리까지의 거리(섬 안이면 음수)
        float Shore(Vector3 p) { float best = 1e9f; foreach (var s in sides) { var d = s.b - s.a; float k = Mathf.Clamp01(Vector3.Dot(p - s.a, d) / (s.len * s.len)); best = Mathf.Min(best, G.Flat(s.a + d * k - p).sqrMagnitude); } return Mathf.Sqrt(best) * (D.IsFloor(p) ? -1f : 1f); }
        Side NearSide(Vector3 p) { Side o = null; float best = 1e9f; foreach (var s in sides) { var d = s.b - s.a; float k = Mathf.Clamp01(Vector3.Dot(p - s.a, d) / (s.len * s.len)), q = G.Flat(s.a + d * k - p).sqrMagnitude; if (q < best) { best = q; o = s; } } return o; }

        /// 섬 아래 낭떠러지의 안개: 맨 아래는 불투명한 한 겹(빈 곳이 보이지 않게), 그 위로 뭉게 안개 두 겹이 천천히 흐름
        void Mist()
        {
            if (Sand) { SandSea(); return; }
            for (int i = 0; i < 3; i++)
            {
                var w = new Material(Toon.MapMistShader); w.SetFloat("_Layer", i);
                if (i > 0) { w.SetFloat("_Alpha", i == 1 ? 0.7f : 0.5f); w.SetFloat("_Src", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); w.SetFloat("_Dst", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); w.SetFloat("_ZW", 0f); w.renderQueue = 2900 + i; }
                var q = Toon.AddMat(transform, Toon.Box(V(domeR * 2.1f, 0.02f, domeR * 2.1f)), w, V(domeC.x, i == 0 ? MIST_Y : i == 1 ? -5.6f : -3.3f, domeC.z), false); q.gameObject.name = "mist" + i; q.receiveShadows = false;
            }
        }

        void MapChasm(Rng r)
        {
            DomeSetup(); var gb = GridBounds(); Mist();
            sky = Toon.AddMat(transform, Toon.Sphere(40f, 32), new Material(Toon.MapSkyShader), gb.center, false).transform; sky.gameObject.name = "dome"; var mf = sky.GetComponent<MeshRenderer>(); mf.receiveShadows = false; mf.localBounds = new Bounds(Vector3.zero, Vector3.one * 2000f);

            var taken = new List<Vector3>(); bool Clear(Vector3 p, float d) { foreach (var o in taken) if (G.Flat(o - p).magnitude < d) return false; return true; }
            Vector3 At(float rad, float deg) => V(domeC.x + Mathf.Sin(deg * Mathf.Deg2Rad) * rad, BASE_Y, domeC.z + Mathf.Cos(deg * Mathf.Deg2Rad) * rad);
            // 돔을 받치는 기둥 고리: 돔 벽의 갈비와 줄을 맞춰 24개. 벌어진 기둥머리가 서로 맞닿아 거대한 아치가 됨
            float ra = domeR - 8f, half = ra * Mathf.Sin(Mathf.PI / 24f), up = domeR / 80f;
            if (!Sand) for (int i = 0; i < 24; i++) { var p = At(ra, (i + 0.5f) * 15f); UseAt(p); RingColumn(far, p, 2.05f * up, half * 1.03f, 31.2f * up, (i + 0.5f) * 15f + 180f, r); taken.Add(p); }
            if (Hall > 0) { GodHall(r); Motes(r); HallLight(); BuildHalos(); return; }
            // 돔까지 닿는 큰 기둥: 안쪽 고리마다 줄지어. 섬과는 떨어짐
            var hang = new List<Vector3>();
            for (int ring = 1; ring < 5; ring++)
            {
                float rr = ra - ring * 16.5f; if (rr < 12f) break; int n = rr > 50f ? 12 : rr > 30f ? 12 : 8; float off = ring % 2 == 1 ? 0f : 0.5f;
                for (int i = 0; i < n; i++)
                {
                    var p = At(rr, (i + off) * 360f / n); float s = Shore(p); if (s > 8.2f && Clear(p, 10f)) { UseAt(p); if (Sand) PapyrusColumn(far, p, r.Range(1.25f, 1.6f), r); else GrandColumn(p, r.Range(1.45f, 1.85f), r); taken.Add(p); }
                    var h = At(rr, (i + off + 0.5f) * 360f / n); if (Shore(h) > 4.5f) hang.Add(h);
                }
            }
            // 수호 석상: 트인 난간 너머 안개 속에서 솟아 섬을 바라봄
            int statues = 0; var spots = new List<(Vector3 p, float sc)>();
            foreach (var b in bays) if (b.kind == BK.Open && b.W > 1.5f && b.s.region >= 0) for (float d = 7f; d <= 13f; d += 2f) { var p = b.Mid - b.s.n * d; p.y = BASE_Y; float s = Shore(p); if (s > 5.6f && G.Flat(p - domeC).magnitude < ra - 9f) spots.Add((p, Mathf.Abs(s - 8.5f) + r.Range(0f, 2.5f))); }
            spots.Sort((a, b) => a.sc.CompareTo(b.sc));
            foreach (var (p, _) in spots) { if (statues >= 6 || !Clear(p, 7.5f)) continue; bool ok = true; foreach (var o in statueAt) if (G.Flat(o - p).magnitude < 17f) ok = false; if (!ok) continue; statues++; statueAt.Add(p); taken.Add(p); UseAt(p); var s = NearSide(p); var look = (s.a + s.b) * 0.5f - p; float gy = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg; if (Sand) GiantCat(far, p, gy, r); else Guardian(far, p, gy, 1.18f, r); }
            Landmarks(r, gb, taken);
            // 낭떠러지 위의 샹들리에: 기둥 사이마다
            int lamps = 0; foreach (var h in hang) { if (lamps >= 14 || !Clear(h, 5.5f)) continue; lamps++; UseAt(h); var hp = h + UP * (r.Range(8.6f, 10.4f) - BASE_Y); float hr = r.Range(1.7f, 2.3f); Chandelier(far, hp, hr, r, false); Halo(hp - UP * 0.4f, hr * 1.7f, HALO, 0.17f, false, true); }
            // 허공에 떠 있는 것: 등불 · 부서진 대리석. 어지럽지 않게 섬 가까이에 드문드문
            float x0 = gb.min.x - 9f, x1 = gb.max.x + 9f, z0 = gb.min.z - 9f, z1 = gb.max.z + 9f; int lan = 0, deb = 0; var air = new List<Vector3>();
            for (int i = 0; i < 600 && lan + deb < 18; i++)
            {
                var p = V(r.Range(x0, x1), 0f, r.Range(z0, z1)); float s = Shore(p); if (s < 2.4f || s > 9f || !Clear(p, 4.2f)) continue; bool ok = true; foreach (var o in air) if ((o - p).magnitude < 7f) ok = false; if (!ok) continue; air.Add(p); UseAt(p);
                if (lan <= deb) { lan++; if (Sand) GoldFloat(p + UP * r.Range(-0.3f, 2.1f), r); else FloatLamp(p + UP * r.Range(-0.5f, 1.9f), r); }
                else { deb++; far.mode = 2f; far.sway = r.Range(0.1f, 0.2f); far.phase = r.Range(0f, 6f); far.Push(p + UP * r.Range(-3.4f, -1.3f), Quaternion.Euler(r.Range(-16f, 16f), 0f, r.Range(-16f, 16f))); Marble(far, Vector3.zero, r.Range(0.5f, 0.95f), r); far.Pop(); far.mode = 0f; far.sway = 0f; far.phase = 0f; far.ink = 0.026f; }
            }
            if (Sand) { int fall = 0; foreach (var h in hang) { if (fall >= 6 || Shore(h) < 5f || !Clear(h, 3f) || r.Randf() < 0.5f) continue; fall++; UseAt(h); SandStream(far, h + V(2.6f, 0f, 1.4f), r); } }
            Motes(r); LightShafts(r);
            // 방마다 천장에서 내려온 샹들리에(카메라가 가까우면 사라짐) + 돔 한가운데의 대샹들리에
            foreach (var rm in D.rooms) { Use(rm.id); var c = D.Center(new Vector2Int(rm.rect.x, rm.rect.y)) * 0.5f + D.Center(new Vector2Int(rm.rect.xMax - 1, rm.rect.yMax - 1)) * 0.5f; float cr = rm.shape == "arena" ? 2.5f : 1.75f; Chandelier(far, c + UP * 6.9f, cr, r, true); Halo(c + UP * 6.4f, cr * 1.7f, HALO, 0.15f, false, true); if (pools.Count < 16) { pools.Add(new Vector4(c.x, c.z, Mathf.Min(Mathf.Min(rm.rect.width, rm.rect.height) * 0.62f, rm.shape == "arena" ? 9f : 4.7f), 1f)); poolDirs.Add(Vector4.zero); } }
            Vector4[] pl = new Vector4[16], pd = new Vector4[16]; for (int i = 0; i < pools.Count; i++) { pl[i] = pools[i]; pd[i] = poolDirs[i]; } Shader.SetGlobalVectorArray("_PtcPool", pl); Shader.SetGlobalVectorArray("_PtcPoolD", pd); Shader.SetGlobalFloat("_PtcPoolN", pools.Count);
            UseAt(domeC); GrandChandelier(far, domeC + UP * 19f, 6.2f, r); Halo(domeC + UP * 20.5f, 11f, HALO, 0.12f, false, true); BuildHalos();
        }
        /// 신전 광장의 빛: 싸우는 한가운데에 넓게 모이고, 천창과 북쪽 해에서 빛줄기가 내려옴
        void HallLight()
        {
            var c = HallC(); pools.Add(new Vector4(c.x, c.z, 13f, 1f)); poolDirs.Add(Vector4.zero);
            Vector4[] pl = new Vector4[16], pd = new Vector4[16]; for (int i = 0; i < pools.Count && i < 16; i++) { pl[i] = pools[i]; pd[i] = poolDirs[i]; } Shader.SetGlobalVectorArray("_PtcPool", pl); Shader.SetGlobalVectorArray("_PtcPoolD", pd); Shader.SetGlobalFloat("_PtcPoolN", Mathf.Min(pools.Count, 16));
            foreach (float x in new[] { -1f, 0f, 1f }) Beam(c + V(x * 7f, 3f, 6f), c + V(x * 15f, 34f, 48f), 2.6f, 1.6f, 0f, 1.1f);
        }
        readonly List<Vector3> statueAt = new List<Vector3>();

        // ───────── 등불 번짐: 샹들리에는 얼음빛, 횃불은 붉은빛. 모두 한 메시
        static readonly Color HALO = G.C("a9bcff");
        readonly List<Vector3> hv = new List<Vector3>(), hs = new List<Vector3>(); readonly List<Vector2> hu = new List<Vector2>(); readonly List<Color> hc = new List<Color>(); readonly List<int> ht = new List<int>();
        void Halo(Vector3 p, float rad, Color c, float k, bool onWall = false, bool soft = false)
        {
            c = Warm(c).linear; c.a = k; int b = hv.Count; for (int j = 0; j < 4; j++) { hv.Add(p); hu.Add(new Vector2(j == 0 || j == 3 ? -1f : 1f, j < 2 ? -1f : 1f)); hs.Add(V(rad, b * 0.43f, onWall ? 1f : soft ? -1f : 0f)); hc.Add(c); }
            ht.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
        }
        /// 창에서 비스듬히 쏟아지는 빛줄기(여덟모 기둥). w = 굵기, a = 밝기(아래 0, 위 1, 가운데는 1). 바닥에 닿기 전에 스러져 싸우는 자리를 가리지 않음
        void Beam(Vector3 lo, Vector3 hi, float w0, float w1, float a0, float a1)
        {
            var d = (hi - lo).normalized; var sx = Vector3.Cross(d, UP); sx = sx.sqrMagnitude < 0.001f ? Vector3.right : sx.normalized; var sy = Vector3.Cross(sx, d); const int N = 8; int b = hv.Count; var c = Warm(SHAFT).linear;
            for (int i = 0; i <= N; i++) for (int j = 0; j < 3; j++) { float a = i * Mathf.PI * 2f / N, t = j == 0 ? 0f : j == 1 ? 0.3f : 1f; var o = sx * Mathf.Cos(a) + sy * Mathf.Sin(a); hv.Add(Vector3.Lerp(lo, hi, t) + o * Mathf.Lerp(w0, w1, t)); hu.Add(Vector2.zero); hs.Add(Vector3.zero); c.a = SHAFT_A * (j == 0 ? a0 : j == 1 ? 1f : a1); hc.Add(c); }
            for (int i = 0; i < N; i++) for (int j = 0; j < 2; j++) { int k = b + i * 3 + j; ht.AddRange(new[] { k, k + 1, k + 4, k, k + 4, k + 3 }); }
        }
        void BuildHalos()
        {
            if (hv.Count == 0) return;
            var me = new Mesh { name = "halos" }; me.SetVertices(hv); me.SetUVs(0, hu); me.SetUVs(1, hs); me.SetColors(hc); me.SetTriangles(ht, 0); me.bounds = new Bounds(domeC, Vector3.one * 400f);
            var q = Toon.AddMat(transform, me, new Material(Toon.MapHaloShader), Vector3.zero, false); q.gameObject.name = "halos";
        }

        // ───────── 기둥

        /// 안개 속으로 내려가는 밑동: 밑돌과 같은 굵기로 이어지다가 두 군데 턱이 진 여덟모 탑. top = 밑돌 아래 끝(밑돌 높이에서 잰 깊이), s = 지금 붓의 배율
        static void Deep(MapMesh m, float R, float top, float s = 1f)
        {
            float lo = (DEEP_Y - BASE_Y) / s; float[] T(params float[] q) { for (int i = 1; i < q.Length; i += 2) q[i] = q[i] / s - lo; return q; }
            m.col = Sh(ROCK, 0.86f); m.Lathe(UP * lo, 8, T(R * 1.24f, DEEP_Y - BASE_Y, R * 1.16f, -4.55f, R * 1.24f, -4.4f, R * 1.24f, -4.0f, R * 1.1f, -3.85f, R * 1.06f, -2.35f, R * 1.14f, -2.2f, R * 1.14f, -1.85f, R * 1.01f, -1.7f, R * 0.99f, -top * s + 0.1f));
        }

        /// 나팔꽃처럼 벌어지는 옆선: 반지름 a → b, 높이 y0 → y1
        static float[] Flare(float a, float b, float y0, float y1, int n) { var o = new float[(n + 1) * 2]; for (int i = 0; i <= n; i++) { float t = 1f - Mathf.Pow(1f - i / (float)n, 1.6f); o[i * 2] = a + (b - a) * (1f - Mathf.Sqrt(1f - t * t * 0.985f)) / 0.8775f; o[i * 2 + 1] = Mathf.Lerp(y0, y1, t); } return o; }

        /// 벌어진 기둥머리를 따라 펼쳐지는 갈비
        static void FlareRibs(MapMesh m, float[] f, int n, float w, float turn = 0f)
        {
            int k = f.Length / 2; for (int i = 0; i < n; i++) { float a = (i + turn) * Mathf.PI * 2f / n; var p = new Vector3[k]; for (int j = 0; j < k; j++) p[j] = V(Mathf.Cos(a) * (f[j * 2] + w * 0.25f), f[j * 2 + 1] - w * 0.2f, Mathf.Sin(a) * (f[j * 2] + w * 0.25f)); m.Tube(p, t => w * Mathf.Lerp(0.75f, 1.1f, t), 5); }
        }

        static void ColumnFoot(MapMesh m, float R)
        {
            Deep(m, R * 1.95f, 0.5f);
            m.col = Sh(ROCK, 0.92f); m.Lathe(UP * -0.6f, 8, new[] { R * 1.95f, 0f, R * 1.95f, 1.25f, R * 1.85f, 1.4f }); m.col = ROCK; m.Lathe(UP * 0.7f, 8, new[] { R * 1.66f, 0f, R * 1.66f, 0.75f, R * 1.56f, 0.88f });
            m.col = ROCK3; m.Lathe(UP * 1.5f, 20, new[] { R * 1.3f, 0f, R * 1.42f, 0.14f, R * 1.42f, 0.38f, R * 1.24f, 0.56f }); m.col = ROCK; m.Lathe(UP * 2.0f, 20, new[] { R * 1.2f, 0f, R * 1.12f, 0.4f, R * 1.02f, 0.5f });
        }

        void Band(MapMesh m, float y, float R) { m.col = ROCK3; m.Lathe(UP * y, 20, new[] { R * 1.0f, 0f, R * 1.13f, 0.1f, R * 1.13f, 0.34f, R * 1.0f, 0.44f }); }

        /// 돔을 받치는 고리의 기둥: 높이 h에서 이웃과 맞닿을 만큼 벌어짐
        void RingColumn(MapMesh m, Vector3 p, float R, float F, float h, float yaw, Rng r)
        {
            m.Push(p, yaw); m.ink = 0.05f; ColumnFoot(m, R); float neck = h * 0.62f; m.col = ROCK2; m.Lathe(UP * 2.3f, 20, new[] { R, 0f, R * 0.95f, neck * 0.5f, R * 0.93f, neck - 2.3f }, 0.045f, 10);
            Band(m, 6.4f, R); Band(m, neck - 0.6f, R * 0.95f); var f = Flare(R * 0.93f, F, neck, h, 9); m.col = ROCK2; m.Lathe(Vector3.zero, 24, f); m.ink = 0.03f; m.col = ROCK3; FlareRibs(m, f, 12, 0.17f, 0.5f);
            m.ink = 0.026f; m.Pop();
        }

        /// 돔 천장까지 닿는 큰 기둥(벌어진 기둥머리를 층층이). 일부는 부러짐. 기둥마다 걸개 천 · 수정 · 빛나는 버섯
        void GrandColumn(Vector3 p, float R, Rng r)
        {
            var m = far; m.Push(p, r.Range(0f, 45f)); m.ink = 0.05f; ColumnFoot(m, R); float t0 = r.Range(0.96f, 1.04f), dress = r.Randf();
            if (r.Randf() < 0.16f)
            {
                float h = r.Range(5f, 9f); m.col = Sh(ROCK2, t0); m.Lathe(UP * 2.3f, 20, new[] { R, 0f, R * 0.96f, h }, 0.05f, 10); m.col = Sh(ROCK2, 0.86f); for (int i = 0; i < 6; i++) { float a = i * 1.047f; m.Push(V(Mathf.Cos(a) * R * 0.55f, 2.3f + h, Mathf.Sin(a) * R * 0.55f), Quaternion.Euler(r.Range(-13f, 13f), r.Range(0f, 90f), r.Range(-13f, 13f))); m.Box(Vector3.zero, V(R * 0.8f, r.Range(0.6f, 1.9f), R * 0.72f), 0.12f, r, 0.1f); m.Pop(); }
                Band(m, 5.2f, R); m.ink = 0.03f; CrystalCluster(m, V(R * 0.1f, 2.1f + h, 0f), 1.5f, r.Randf() < 0.5f ? ICE : LILAC, r, 6); m.ink = 0.026f; m.Pop(); return;
            }
            float top = DomeY(p) - BASE_Y; m.col = Sh(ROCK2, t0); m.Lathe(UP * 2.3f, 20, new[] { R, 0f, R * 0.95f, 5f, R * 0.94f, 11.4f }, 0.05f, 10); Band(m, 4.9f, R); Band(m, 9.6f, R * 0.97f); Band(m, 13.4f, R * 0.95f);
            float F = R * 3.7f; var f = Flare(R * 0.94f, F, 13.7f, 21.4f, 9); m.col = Sh(ROCK2, t0); m.Lathe(Vector3.zero, 24, f); m.ink = 0.03f; m.col = ROCK3; FlareRibs(m, f, 10, 0.13f); m.ink = 0.05f; m.col = ROCK; m.Lathe(UP * 21.2f, 24, new[] { F * 0.98f, 0f, F * 1.02f, 0.25f, F * 1.02f, 0.8f, F * 0.9f, 1.1f });
            // 위층: 가늘어진 기둥이 돔까지
            float R2 = R * 0.8f, y2 = 22.2f; if (top > y2 + 8f)
            {
                m.col = ROCK3; m.Lathe(UP * y2, 16, new[] { R2 * 1.5f, 0f, R2 * 1.5f, 0.7f, R2 * 1.1f, 1.1f }); m.col = Sh(ROCK2, 0.97f * t0); m.Lathe(UP * (y2 + 1f), 16, new[] { R2, 0f, R2 * 0.94f, top - y2 - 7f }, 0.05f, 8); for (float y = y2 + 9f; y < top - 9f; y += 10f) Band(m, y, R2 * 0.98f);
                var g = Flare(R2 * 0.94f, R2 * 3.8f, top - 6.4f, top + 0.6f, 7); m.col = Sh(ROCK2, 0.95f); m.Lathe(Vector3.zero, 18, g); m.ink = 0.03f; m.col = ROCK3; FlareRibs(m, g, 8, 0.12f); m.ink = 0.05f;
            }
            m.Pop();
            // 꾸밈: 섬 쪽으로 늘어뜨린 긴 걸개 천 / 발치의 수정 / 돌아 올라가는 빛버섯
            var s = NearSide(p); var to = G.Flat((s.a + s.b) * 0.5f - p).normalized; m = props; m.Push(p, Quaternion.LookRotation(to));
            if (dress < 0.5f) { m.Push(V(0f, 12.7f, R * 1.06f)); m.ink = 0.03f; bool v = r.Randf() < 0.5f; Cloth(m, R * 1.5f, 7.4f, v ? G.C("7a5ae0") : G.C("5a7cf0"), v ? G.C("d9ccff") : G.C("d4e4ff"), 0, r.Randf() < 0.3f, r); m.Pop(); }
            else if (dress < 0.72f) { m.ink = 0.03f; CrystalCluster(m, V(R * 1.25f, 0.5f, R * 0.95f), 1.7f, ICE, r, 7); CrystalCluster(m, V(-R * 1.35f, 0.4f, R * 0.7f), 1.15f, LILAC, r, 5); }
            else if (dress < 0.88f) { m.ink = 0.03f; var c = r.Randf() < 0.5f ? ICE : LILAC; for (int i = 0; i < 7; i++) { float t = i * 0.5f - 0.6f, y = 2.7f + i * 0.5f; m.glow = 0.42f; m.col = c; m.Ball(V(Mathf.Sin(t) * R, y, Mathf.Cos(t) * R), V(0.44f + 0.12f * (i % 3), 0.15f, 0.44f + 0.12f * (i % 3)), 12); } m.glow = 0f; }
            if (dress < 0.5f || dress > 0.8f) foreach (float x in new[] { -1f, 1f }) { m.Push(V(x * R * 0.74f, 3.5f, R * 0.7f), Quaternion.Euler(0f, x * 46f, 0f), 2.1f); m.ink = 0.03f; Torch(m, r); Halo(m.World(V(0, 0.5f, 0.34f)), 1.9f, FIRE_L, 0.34f); m.Pop(); }
            m.ink = 0.026f; m.Pop();
        }
        /// 벽걸이 횃불(불빛 없이 모양만). 벽면 = z 0
        static void Torch(MapMesh m, Rng r) { Bx(m, IRON_D, 0, 0, 0.03f, 0.24f, 0.42f, 0.1f, 0.03f); m.col = IRON_D; m.Tube(MapMesh.Curve(4, V(0, -0.1f, 0.05f), V(0, -0.16f, 0.24f), V(0, 0.02f, 0.34f)), k => 0.045f, 7); Lt(m, IRON_D, V(0, 0f, 0.34f), 10, 0.07f, 0f, 0.17f, 0.1f, 0.2f, 0.2f, 0.17f, 0.21f); Flame(m, V(0, 0.18f, 0.34f), 1.45f, r); }

        // ───────── 샹들리에

        /// 두 단짜리 궁전 샹들리에: 굽은 팔 · 등 · 수정 방울. 줄은 돔 천장까지
        void Chandelier(MapMesh m, Vector3 p, float R, Rng r, bool near)
        {
            if (Sand) { SunLamp(m, p, R * 0.92f, r, near); return; }
            m.Push(p, r.Range(0f, 60f)); m.mode = near ? 3f : 0f; int n = R > 2.1f ? 8 : 6; float ls = Mathf.Lerp(1.05f, 1.55f, Mathf.InverseLerp(1.4f, 2.5f, R));
            m.ink = 0.03f; m.col = SILVER; m.Ring(Vector3.zero, UP, R, 0.085f, 28); m.Ring(UP * R * 0.52f, UP, R * 0.52f, 0.07f, 20); m.Lathe(UP * (-R * 0.42f), 12, new[] { 0.02f, 0f, R * 0.11f, R * 0.12f, R * 0.15f, R * 0.3f, R * 0.07f, R * 0.52f, R * 0.06f, R * 1.02f, R * 0.13f, R * 1.12f, R * 0.05f, R * 1.3f });
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n; var d = V(Mathf.Cos(a), 0, Mathf.Sin(a)); var d2 = V(Mathf.Cos(a + Mathf.PI / n), 0, Mathf.Sin(a + Mathf.PI / n));
                m.ink = 0.022f; m.col = SILVER; m.Tube(MapMesh.Curve(4, d * R * 0.1f + UP * R * 0.06f, d * R * 0.5f - UP * R * 0.2f, d * R), k => 0.04f, 6); m.Tube(MapMesh.Curve(3, d * R, d * R * 0.82f + UP * R * 0.38f, d * R * 0.52f + UP * R * 0.52f), k => 0.03f, 5); m.Rod(d * R * 0.52f + UP * R * 0.52f, UP * R * 0.86f, 0.028f, 5);
                m.Push(d * R + UP * (-0.05f - 0.55f * ls), a * -57.3f); Lantern(m, Vector3.zero, ls, i % 2 == 0 ? G.C("b8ddff") : G.C("d3bcff")); m.Pop();
                m.ink = 0.014f; m.glow = 0.3f; m.col = i % 2 == 0 ? ICE : LILAC; m.Crystal(d2 * R + UP * (-0.09f - 0.34f * ls), Quaternion.identity, 0.075f * ls, 0.34f * ls, 5, 0.3f, 0.2f); m.Crystal(d * R * 0.52f + UP * (R * 0.52f - 0.36f * ls), Quaternion.identity, 0.06f * ls, 0.3f * ls, 5, 0.3f, 0.2f); m.glow = 0f;
            }
            m.ink = 0.02f; m.glow = 0.5f; m.col = G.C("dbeaff"); m.Ball(UP * (-R * 0.42f), 0.1f * ls + 0.05f, 10); m.glow = 0f;
            float up = DomeY(p) - p.y; Chain(m, UP * R * 0.86f, UP * Mathf.Min(up, 11f), 0f, 0.17f); if (up > 11f) { m.ink = 0.02f; m.col = IRON_L; m.Rod(UP * 10.9f, UP * up, 0.06f, 5); }
            m.mode = 0f; m.ink = 0.026f; m.Pop();
        }
        static readonly Color SILVER = G.C("c5c9f5");

        /// 돔 한가운데 천창에서 내려온 세 단짜리 대샹들리에
        void GrandChandelier(MapMesh m, Vector3 p, float R, Rng r)
        {
            if (Sand) { SunLamp(m, p, R, r, false); return; }
            m.Push(p); m.ink = 0.05f; float[] rr = { R, R * 0.66f, R * 0.36f }, yy = { 0f, R * 0.44f, R * 0.78f }; int[] nn = { 16, 10, 6 };
            m.col = SILVER; m.Lathe(UP * (-R * 0.34f), 14, new[] { 0.05f, 0f, R * 0.08f, R * 0.1f, R * 0.13f, R * 0.24f, R * 0.05f, R * 0.44f, R * 0.045f, R * 1.0f, R * 0.1f, R * 1.12f, R * 0.035f, R * 1.3f });
            for (int t = 0; t < 3; t++)
            {
                m.ink = 0.05f; m.col = SILVER; m.Ring(UP * yy[t], UP, rr[t], 0.2f, 40); m.col = ROCK3; m.Ring(UP * (yy[t] + 0.34f), UP, rr[t] * 0.985f, 0.09f, 40);
                for (int i = 0; i < nn[t]; i++)
                {
                    float a = i * Mathf.PI * 2f / nn[t]; var d = V(Mathf.Cos(a), 0, Mathf.Sin(a)); var d2 = V(Mathf.Cos(a + Mathf.PI / nn[t]), 0, Mathf.Sin(a + Mathf.PI / nn[t])); m.ink = 0.036f; m.col = SILVER;
                    if (i % 2 == 0) m.Tube(MapMesh.Curve(4, UP * (yy[t] - R * 0.12f) + d * R * 0.05f, d * rr[t] * 0.5f + UP * (yy[t] - R * 0.16f), d * rr[t] + UP * yy[t]), k => 0.1f, 6);
                    m.Push(d * rr[t] + UP * (yy[t] + 0.3f), a * -57.3f); Lantern(m, Vector3.zero, 2.7f, i % 2 == 0 ? G.C("c4e4ff") : G.C("d9c4ff")); m.Pop();
                    m.ink = 0.02f; m.glow = 0.34f; m.col = i % 2 == 0 ? ICE : LILAC; m.Crystal(d2 * rr[t] + UP * (yy[t] - 1.35f), Quaternion.identity, 0.24f, 1.2f, 6, 0.3f, 0.2f); m.glow = 0f;
                }
                if (t < 2) for (int i = 0; i < 8; i++) { float a = i * 0.7854f; var d = V(Mathf.Cos(a), 0, Mathf.Sin(a)); m.ink = 0.03f; m.col = SILVER; m.Rod(d * rr[t] + UP * yy[t], d * rr[t + 1] + UP * yy[t + 1], 0.07f, 6); }
            }
            m.ink = 0.03f; m.glow = 0.8f; m.col = G.C("d8ecff"); m.Ball(UP * (-R * 0.36f), R * 0.12f, 16); m.glow = 0f; for (int i = 0; i < 4; i++) { float a = i * 1.571f; m.col = IRON_L; m.Rod(V(Mathf.Cos(a), 0, Mathf.Sin(a)) * rr[2] + UP * yy[2], UP * R * 1.5f, 0.07f, 6); }
            m.Rod(UP * R * 1.5f, UP * (DomeY(p) - p.y), 0.12f, 6); m.ink = 0.026f; m.Pop();
        }

        // ───────── 수호 석상

        /// 칼을 짚고 선 두건 석상(약 13m). 두건 속 두 눈이 푸르게 빛남
        void Guardian(MapMesh m, Vector3 p, float yaw, float s, Rng r)
        {
            m.Push(p, yaw + r.Range(-6f, 6f), s); m.ink = 0.05f; float tl = r.Randf() < 0.25f ? r.Range(-7f, 7f) : 0f;
            Deep(m, 2.5f, 0.9f, s); m.col = Sh(ROCK, 0.92f); m.Lathe(UP * -1f, 8, new[] { 2.5f, 0f, 2.5f, 1.5f, 2.3f, 1.7f }); m.col = ROCK; m.Lathe(UP * 0.6f, 8, new[] { 2.1f, 0f, 2.1f, 0.9f, 1.95f, 1.05f }); m.col = ROCK3; m.Lathe(UP * 1.6f, 20, new[] { 1.8f, 0f, 1.92f, 0.12f, 1.92f, 0.34f, 1.75f, 0.46f });
            m.Push(UP * 2f, Quaternion.Euler(0f, 0f, tl));
            // 망토: 어깨에서 발치까지 주름지며 넓게 퍼짐
            m.col = ROCK; m.Lathe(V(0, 0, -0.36f), 28, new[] { 1.86f, 0f, 1.74f, 0.6f, 1.46f, 2.4f, 1.3f, 4.2f, 1.34f, 5.0f, 1.1f, 5.7f, 0.5f, 6.1f }, 0.07f, 14, 0.8f);
            // 치마 갑옷 · 허리띠 · 가슴 갑옷과 별 문장
            m.col = ROCK2; m.Lathe(V(0, 0, 0.16f), 24, new[] { 1.42f, 0f, 1.32f, 0.5f, 1.08f, 2.2f, 0.9f, 3.6f }, 0.08f, 12); m.col = SILVER; m.Lathe(V(0, 3.48f, 0.16f), 20, new[] { 0.94f, 0f, 1.04f, 0.08f, 1.04f, 0.32f, 0.92f, 0.4f });
            m.col = ROCK3; m.Lathe(V(0, 3.82f, 0.16f), 22, new[] { 0.86f, 0f, 1.04f, 0.6f, 1.16f, 1.2f, 1.02f, 1.75f, 0.5f, 2.15f }, 0f, 0, 0.86f); m.ink = 0.02f; m.glow = 0.5f; m.col = ICE; m.Box(V(0, 5.28f, 1.12f), V(0.3f, 0.3f, 0.12f), Quaternion.Euler(-14f, 0, 45f), 0.02f); m.glow = 0f; m.ink = 0.05f;
            foreach (float x in new[] { -1f, 1f })
            {
                m.col = ROCK2; m.Tube(MapMesh.Curve(6, V(x * 1.36f, 5.1f, 0.12f), V(x * 1.52f, 4.4f, 0.5f), V(x * 0.95f, 4.22f, 1.08f), V(x * 0.26f, 4.5f, 1.5f)), k => Mathf.Lerp(0.36f, 0.24f, k), 10);
                m.col = SILVER; m.Ring(V(x * 0.62f, 4.32f, 1.3f), V(-x * 0.72f, 0.3f, 0.5f).normalized, 0.27f, 0.07f, 14); m.col = ROCK3; m.Ball(V(x * 0.17f, 4.58f, 1.52f), V(0.27f, 0.23f, 0.27f), 10);
                m.col = ROCK2; m.Ball(V(x * 1.42f, 5.02f, 0.1f), V(0.54f, 0.4f, 0.56f), 14); m.col = ROCK3; m.Ball(V(x * 1.34f, 5.42f, 0.08f), V(0.64f, 0.5f, 0.66f), 16); m.col = SILVER; m.Ring(V(x * 1.37f, 5.24f, 0.09f), V(x * 0.3f, 1f, 0f).normalized, 0.62f, 0.07f, 20);
            }
            // 칼: 날이 은은하게 빛남
            m.glow = 0.22f; m.col = G.C("b9cdff"); m.Slab(MapMesh.Pts(-0.27f, 3.5f, -0.24f, 0.7f, 0f, 0.02f, 0.24f, 0.7f, 0.27f, 3.5f), 1.45f, 1.59f, 0.05f); m.glow = 0f; m.col = SILVER; m.Box(V(0, 3.6f, 1.52f), V(1.75f, 0.24f, 0.3f), 0.08f); m.Rod(V(0, 3.6f, 1.52f), V(0, 4.5f, 1.52f), 0.12f, 9); m.glow = 0.6f; m.col = ICE; m.Ball(V(0, 4.94f, 1.52f), 0.2f, 10); m.glow = 0f;
            // 머리: 목 보호대 · 투구 · 십자 눈 틈 속의 빛나는 눈 · 높은 관
            m.col = SILVER; m.Lathe(V(0, 5.78f, 0.1f), 18, new[] { 0.62f, 0f, 0.7f, 0.1f, 0.62f, 0.3f, 0.5f, 0.4f }); m.col = ROCK3; m.Lathe(V(0, 6.0f, 0.12f), 20, new[] { 0.44f, 0f, 0.56f, 0.24f, 0.63f, 0.6f, 0.62f, 1.1f, 0.5f, 1.45f, 0.24f, 1.68f, 0.01f, 1.76f });
            m.ink = 0f; m.col = DARK; m.Box(V(0, 6.8f, 0.68f), V(0.86f, 0.19f, 0.22f), 0.03f); m.Box(V(0, 6.5f, 0.68f), V(0.13f, 0.62f, 0.2f), 0.03f); m.glow = 1f; m.col = ICE; foreach (float x in new[] { -1f, 1f }) m.Ball(V(x * 0.21f, 6.8f, 0.78f), V(0.1f, 0.06f, 0.05f), 8); m.glow = 0f; m.ink = 0.04f;
            m.col = SILVER; m.Ring(V(0, 7.16f, 0.12f), UP, 0.66f, 0.1f, 20); for (int i = 0; i < 10; i++) { float a = i * Mathf.PI / 5f + Mathf.PI / 2f; m.Lathe(V(Mathf.Cos(a) * 0.66f, 7.16f, 0.12f + Mathf.Sin(a) * 0.66f), 6, new[] { 0.12f, 0f, 0.1f, 0.28f, 0.005f, i == 0 ? 1.2f : i % 2 == 0 ? 0.92f : 0.6f }); }
            m.Pop(); m.ink = 0.026f; m.Pop();
        }

        // ───────── 낭떠러지의 볼거리

        /// 안개 속에서 솟은 바위섬: 키가 제각각인 여섯모 돌기둥 무리. 윗면 높이 = 0
        static void Crag(MapMesh m, float rx, float rz, Rng r)
        {
            const float S = 1.25f; float ik = m.ink, lo = DEEP_Y - BASE_Y; m.ink = 0.045f; int nx = Mathf.CeilToInt((rx + S) / (S * 1.5f)), nz = Mathf.CeilToInt((rz + S) / (S * 1.732f));
            for (int i = -nx; i <= nx; i++) for (int j = -nz; j <= nz; j++)
            {
                float x = i * S * 1.5f, z = (j + ((i & 1) == 0 ? 0f : 0.5f)) * S * 1.732f, q = Mathf.Sqrt(x * x / (rx * rx) + z * z / (rz * rz)); if (q > 1.45f) continue;
                float top = q < 0.86f ? r.Range(-0.1f, 0.05f) : -0.35f - r.Range(0f, 0.9f) - (q - 0.86f) * 4.6f; m.col = Sh(ROCK, r.Range(0.84f, 0.98f)); m.Lathe(V(x, lo, z), 6, new[] { S * 1.02f, 0f, S * 0.985f, top - lo - 0.12f, S * 0.86f, top - lo });
            }
            m.ink = ik;
        }

        /// 바위섬에 남은 옛 궁전: 무너진 아치 · 꽂힌 거대한 칼 · 수정 군락 · 반쯤 묻힌 해골
        void Landmarks(Rng r, Bounds gb, List<Vector3> taken)
        {
            var ids = Sand ? new List<string> { "obelisk", "columns", "pyramid" } : new List<string> { "sword", "arch", "crystal", "skull" }; r.Shuffle(ids); noBlk = true; var mine = new List<Vector3>();
            foreach (var id in ids)
            {
                Vector3 best = default; float score = -1f; for (int i = 0; i < (id == "skull" ? 240 : 90); i++)
                {
                    var p = V(r.Range(gb.min.x - 8f, gb.max.x + 8f), BASE_Y, r.Range(gb.min.z - 8f, gb.max.z + 10f)); float s = Shore(p); if (s < (id == "arch" ? 8f : 6f) || s > 13f || (p - D.Center(D.startCell)).magnitude < 14f) continue; if (id == "skull") { var f0 = NearSide(p); var lk = (f0.a + f0.b) * 0.5f - p; bool back = false; foreach (var o in sides) { var d = o.a - p; if (d.sqrMagnitude < 28f * 28f && Vector3.Dot(d, lk) < 0f) { back = true; break; } } if (back) continue; }   // 뒷모습만 보이는 자리는 피함
                    float near = 30f, any = 30f; foreach (var q in mine) near = Mathf.Min(near, (q - p).magnitude); foreach (var q in taken) any = Mathf.Min(any, G.Flat(q - p).magnitude); if (near < 13f || any < 6.2f) continue; float sc = near - s; if (sc > score) { score = sc; best = p; }
                }
                if (score < 0f) continue; if (Sand) best.y = SAND_Y; mine.Add(best); taken.Add(best); UseAt(best); var m = props; var side = NearSide(best); var look = (side.a + side.b) * 0.5f - best; m.Push(best, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg + r.Range(-14f, 14f)); m.ink = 0.05f; far.Push(best, id == "arch" ? Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg : r.Range(0f, 60f)); if (Sand) { } else if (id == "arch") Crag(far, 6.2f, 2.3f, r); else Crag(far, 3f, 3f, r); far.Pop(); if (Sand && id != "columns") Mound(far, best, id == "pyramid" ? 5.4f : 4.4f, r);
                if (!SandLandmark(m, id, best, look, r)) switch (id)
                {
                    case "sword":
                        m.Push(V(0, -1.2f, 0), Quaternion.Euler(9f, 25f, -13f)); m.glow = 0.12f; m.col = G.C("a9bcf6"); m.Slab(MapMesh.Pts(-0.62f, 0f, 0.62f, 0f, 0.7f, 7.2f, -0.7f, 7.2f), -0.16f, 0.16f, 0.12f); m.glow = 0.4f; m.col = ICE; m.ink = 0f; m.Box(V(0, 3.9f, 0), V(0.14f, 6.2f, 0.36f), 0.04f); m.glow = 0f; m.ink = 0.05f; m.col = SILVER; m.Box(V(0, 7.35f, 0), V(3.3f, 0.5f, 0.6f), 0.16f); foreach (float x in new[] { -1f, 1f }) m.Ball(V(x * 1.7f, 7.35f, 0), 0.36f, 12); m.col = G.C("6a58c8"); m.Rod(V(0, 7.5f, 0), V(0, 9.4f, 0), 0.24f, 10); m.glow = 0.5f; m.col = LILAC; m.Ball(V(0, 9.7f, 0), 0.42f, 12); m.glow = 0f; m.Pop();
                        for (int i = 0; i < 4; i++) { float a = i * 1.7f; Marble(m, V(Mathf.Cos(a) * 1.9f, 0, Mathf.Sin(a) * 1.7f), r.Range(0.5f, 0.85f), r); } break;
                    case "crystal": for (int i = 0; i < 5; i++) { float a = i * 1.257f, d = i == 0 ? 0f : r.Range(1.7f, 2.5f); CrystalCluster(m, V(Mathf.Cos(a) * d, -0.3f, Mathf.Sin(a) * d), i == 0 ? 3.1f : r.Range(1.1f, 1.8f), i % 2 == 0 ? ICE : LILAC, r, 7); } Glow(m.World(V(0, 2.4f, 1.5f)), AZURE, 12f, 1.5f); break;
                    case "skull":
                        // 뒤에서 보아도 해골로 읽히게 뿔과 뒤통수의 금을 더함
                        var sq = Quaternion.Euler(-9f, 0, 11f); SkullHead(m, V(0, -1.1f, 0), sq, 5.0f, false, ICE, G.C("a8b2f0")); m.Push(V(0, -1.1f, 0), sq, 5f);
                        foreach (float x in new[] { -1f, 1f }) { m.col = ROCK2; m.Tube(MapMesh.Curve(7, V(x * 0.36f, 0.8f, 0.04f), V(x * 0.74f, 0.96f, -0.06f), V(x * 0.9f, 1.3f, -0.08f), V(x * 0.72f, 1.62f, 0.02f)), k => 0.115f * (1f - k * 0.92f), 10); m.col = SILVER; m.Ring(V(x * 0.5f, 0.87f, 0f), V(x * 0.9f, 0.4f, -0.1f).normalized, 0.115f, 0.022f, 12); }
                        Vector3 Bk(float az, float el) { az *= Mathf.Deg2Rad; el *= Mathf.Deg2Rad; return V(Mathf.Sin(az) * Mathf.Cos(el) * 0.5f, Mathf.Sin(el) * 0.46f, Mathf.Cos(az) * Mathf.Cos(el) * 0.5f) * 1.03f + UP * 0.6f; }
                        float ik = m.ink; m.ink = 0f; m.col = G.C("6a5bb8"); foreach (var cr in new[] { new[] { 176f, 70f, 166f, 52f, 184f, 40f, 172f, 18f, 180f, 4f }, new[] { 184f, 40f, 204f, 34f, 212f, 18f }, new[] { 120f, 62f, 128f, 44f, 118f, 26f } }) { var ps = new Vector3[cr.Length / 2]; var nn = Vector3.zero; for (int i = 0; i < ps.Length; i++) { ps[i] = Bk(cr[i * 2], cr[i * 2 + 1]); nn += ps[i] - UP * 0.6f; } m.Stroke(nn.normalized, 0.05f, ps); }
                        m.ink = ik; m.Pop(); m.ink = 0.03f; CrystalCluster(m, V(-0.9f, 3.5f, -0.2f), 1.1f, LILAC, r, 6); for (int i = 0; i < 3; i++) Candle2(m, V(0.5f + i * 0.42f, 3.28f - i * 0.22f, 0.5f - i * 0.36f), 0.5f - i * 0.1f, r, 0.13f); break;
                    default:   // 무너진 아치
                        for (int i = -1; i <= 1; i++) { float h = i == 1 ? 3f : 4.6f; var pc = V(i * 3.9f, 0, 0); m.Push(pc); m.col = ROCK; m.Box(UP * 0.1f, V(1.9f, 0.9f, 1.9f), 0.1f, r, 0.03f); m.col = ROCK2; m.Lathe(UP * 0.4f, 14, new[] { 0.66f, 0f, 0.6f, h - 0.4f }, 0.05f, 7); m.col = ROCK3; if (i < 1) m.Box(UP * (h + 0.28f), V(1.7f, 0.5f, 1.65f), 0.1f, r, 0.03f); m.Pop(); }
                        for (int j = 0; j < 9; j++) { float a = Mathf.PI * (j + 0.5f) / 9f; m.Push(V(-1.95f - Mathf.Cos(a) * 1.85f, 5.05f + Mathf.Sin(a) * 1.5f, 0), Quaternion.Euler(0, 0, 90f - a * Mathf.Rad2Deg)); m.col = Sh(j % 2 == 0 ? ROCK2 : ROCK3, Vary(r, 0.04f)); m.Box(Vector3.zero, V(0.84f, 0.72f, 1.3f), 0.09f, r, 0.03f); m.Pop(); }
                        Marble(m, V(3.2f, 0, 1.9f), 0.9f, r); break;
                }
                m.Pop(); m.ink = 0.026f;
            }
            noBlk = false;
        }

        /// 허공에 떠 있는 등불
        void FloatLamp(Vector3 p, Rng r)
        {
            var m = props; m.mode = 2f; m.sway = 0.13f; m.phase = r.Range(0f, 6f); m.Push(p, r.Range(0f, 60f)); Lantern(m, Vector3.zero, 1.5f, r.Randf() < 0.6f ? G.C("b8ddff") : G.C("d3bcff")); m.Pop(); m.mode = 0f; m.sway = 0f; m.phase = 0f; m.ink = 0.026f; Halo(p + UP * 0.4f, 1.25f, HALO, 0.14f, false, true);
        }

        /// 부서진 대리석 조각
        static void Marble(MapMesh m, Vector3 p, float s, Rng r)
        {
            m.Push(p, r.Range(0f, 360f)); float k = r.Randf(); m.ink = 0.03f;
            if (k < 0.4f) { m.Push(UP * s * 0.05f, Quaternion.Euler(r.Range(-9f, 9f), 0f, 82f + r.Range(-8f, 8f))); m.col = ROCK2; m.Lathe(UP * -s, 14, new[] { s * 0.5f, 0f, s * 0.47f, s * 2.1f }, 0.06f, 7); m.col = ROCK3; m.Lathe(UP * s * 1.05f, 14, new[] { s * 0.5f, 0f, s * 0.62f, s * 0.1f, s * 0.62f, s * 0.32f }); m.Pop(); }
            else for (int i = 0; i < 3; i++) { float q = i == 0 ? s : s * r.Range(0.4f, 0.6f), a = i * 2.2f, d = i == 0 ? 0f : s * 1.05f; m.Push(V(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d), Quaternion.Euler(r.Range(-14f, 14f), r.Range(0f, 90f), r.Range(-14f, 14f))); m.col = Sh(i == 1 ? ROCK3 : ROCK2, Vary(r)); m.Box(UP * q * 0.12f, V(q * 1.45f, q * 1.05f, q * 1.1f), q * 0.12f, r, q * 0.06f); m.Pop(); }
            m.Pop();
        }

        // ───────── 빛

        /// 낭떠러지 위를 떠도는 작은 빛
        void Motes(Rng r)
        {
            int n = 0; for (int i = 0; i < 900 && n < 45; i++)
            {
                var p = V(r.Range(domeC.x - domeR, domeC.x + domeR), BASE_Y, r.Range(domeC.z - domeR, domeC.z + domeR)); float s = Shore(p); if (s < 1.6f || s > 11f) continue; n++; UseAt(p); var m = props; m.mode = 2f; m.sway = r.Range(0.15f, 0.45f); m.phase = r.Range(0f, 6.28f); m.ink = 0f; m.glow = 1f; m.col = r.Randf() < 0.6f ? G.C("bfe2ff") : G.C("d6bcff");
                float z = r.Range(0.05f, 0.12f), y = 0.5f + r.Randf() * r.Randf() * 8f; m.Ball(p + UP * y, V(z * 0.42f, z * 1.5f, z * 0.42f), 5); m.Ball(p + UP * y, V(z * 1.2f, z * 0.36f, z * 0.36f), 5); m.Ball(p + UP * y, V(z * 0.36f, z * 0.36f, z * 1.2f), 5);
            }
            foreach (var c in chunks.Values) { c.props.mode = 0f; c.props.sway = 0f; c.props.phase = 0f; c.props.glow = 0f; c.props.ink = 0.026f; }
        }

        /// 돔의 창 고리와 천창에서 비스듬히 내려오는 큰 빛줄기(옅은 더하기 색)
        void LightShafts(Rng r)
        {
            float turn = r.Range(0f, 360f); int k = 0;
            foreach (var rm in D.rooms)
            {
                var cs = D.RoomCells(rm.id); if (cs.Count == 0) continue; var p = D.Center(cs[r.RangeI(0, cs.Count - 1)]); p = Vector3.Lerp(p, D.Center(new Vector2Int(rm.rect.x, rm.rect.y)) * 0.5f + D.Center(new Vector2Int(rm.rect.xMax - 1, rm.rect.yMax - 1)) * 0.5f, 0.45f); float deg = turn + 38f * k++, rad = domeR * 0.97f; var hi = V(domeC.x + Mathf.Sin(deg * Mathf.Deg2Rad) * rad, 0f, domeC.z + Mathf.Cos(deg * Mathf.Deg2Rad) * rad); hi.y = BASE_Y + 38f * domeR / 80f; hi = p + (hi - p) * 0.92f;
                float w = r.Range(1.5f, 2.3f); Beam(p, hi, w, w * 0.7f, 0f, 0.4f); Beam(p + V(w * 1.7f, 0f, w * 0.5f), hi, w * 0.42f, w * 0.3f, 0f, 0.4f); if (pools.Count < 16) { var dr = G.Flat(p - hi).normalized; pools.Add(new Vector4(p.x, p.z, w, 2f)); poolDirs.Add(new Vector4(dr.x, dr.z, w * 0.95f, w * 2.1f)); }
            }
            Beam(domeC + UP * 9f, V(domeC.x, DomeY(domeC), domeC.z), domeR * 0.13f, domeR * 0.07f, 0f, 1.2f);   // 천창에서 내려오는 가장 큰 빛기둥
        }
        static readonly Color SHAFT = G.C("c4d2ff"); const float SHAFT_A = 0.034f;
    }
}
