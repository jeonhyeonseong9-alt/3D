using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 불꽃, 고리, 베기 궤적, 섬광 같은 연출(Godot 판 Fx3D).
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class Fx : MonoBehaviour
    {
        struct Part { public Transform t; public Vector3 v; public float age, life, s0, damp, grav, delay, spin; public MeshRenderer burst; public byte kind; }
        static Fx _i;
        readonly List<Part> parts = new List<Part>();
        const int MaxIdleBursts = 192;
        readonly Stack<MeshRenderer> idleBursts = new Stack<MeshRenderer>(MaxIdleBursts);
        Transform burstRoot;
        Material burstMaterial;
        MaterialPropertyBlock burstColor;
        Mesh burstMesh;

        public static Fx I
        {
            get
            {
                if (_i == null) _i = new GameObject("Fx").AddComponent<Fx>();
                return _i;
            }
        }

        /// 파편 한 번: 마름모 조각(날아가는 쪽으로 늘어남) · 잉크 테두리 별(돌며 반짝) · 동그란 알갱이를 섞고,
        /// 색도 대부분 주어진 색에 흰색 · 어울리는 반대 색을 조금씩 섞음(만화 이펙트)
        public static void Burst(Vector3 pos, Color c, int amount = 24, float speed = 6f, float size = 0.07f, float life = 0.55f, float gravity = -12f)
        {
            if (amount <= 0) return;
            for (int i = 0; i < amount; i++)
            {
                float r = Random.value;
                byte kind = r < 0.45f ? K_SHARD : r < 0.75f ? K_DOT : K_STAR;
                if (kind == K_STAR && i % 2 == 1) kind = K_SHARD;   // 별은 너무 많지 않게
                Spawn(kind, pos, Random.onUnitSphere * Random.Range(speed * 0.4f, speed), PickColor(c), size, life * (kind == K_STAR ? 0.8f : 1f), gravity * (kind == K_STAR ? 0.3f : 1f));
            }
        }

        /// 이펙트 조각 하나(풀에서 꺼내 씀)
        static void Spawn(byte kind, Vector3 pos, Vector3 vel, Color col, float size, float life, float gravity, float damp = -1f)
        {
            var fx = I;
            if (!fx.burstRoot)
            {
                fx.burstRoot = new GameObject("Burst").transform;
                fx.burstRoot.SetParent(fx.transform, false);
                fx.burstMesh = DotMesh();
                fx.burstMaterial = InkMat(Color.white);
                fx.burstColor = new MaterialPropertyBlock();
            }
            var rend = fx.idleBursts.Count > 0
                ? fx.idleBursts.Pop()
                : Toon.AddMat(fx.burstRoot, fx.burstMesh, fx.burstMaterial, pos, false);
            rend.GetComponent<MeshFilter>().sharedMesh = kind == K_SHARD ? ShardMesh() : kind == K_STAR ? StarMesh() : DotMesh();
            rend.transform.localPosition = pos;
            rend.transform.localRotation = Quaternion.identity;
            float s = size * (kind == K_STAR ? 2.4f : kind == K_SHARD ? 1.15f : 1f);
            rend.transform.localScale = Vector3.one * s;
            fx.burstColor.SetColor("_BaseColor", col);
            rend.SetPropertyBlock(fx.burstColor);
            rend.gameObject.SetActive(true);
            fx.parts.Add(new Part
            {
                t = rend.transform,
                v = vel,
                life = life,
                s0 = s,
                damp = damp >= 0f ? damp : Random.Range(2f, 4f),
                grav = gravity,
                burst = rend,
                kind = kind,
                spin = kind == K_STAR ? Random.Range(-520f, 520f) : 0f,
            });
        }

        void ReturnBurst(MeshRenderer burst)
        {
            burst.gameObject.SetActive(false);
            if (idleBursts.Count < MaxIdleBursts) idleBursts.Push(burst);
            else Destroy(burst.gameObject);
        }

        void OnDestroy()
        {
            if (burstMaterial) Destroy(burstMaterial);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var cam = Camera.main;
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var p = parts[i];
                if (p.t == null) { parts.RemoveAt(i); continue; }
                if (p.delay > 0f) { p.delay -= dt; if (p.delay > 0f) { parts[i] = p; continue; } p.t.gameObject.SetActive(true); }
                p.age += dt;
                if (p.age >= p.life)
                {
                    if (p.burst) ReturnBurst(p.burst);
                    else Destroy(p.t.gameObject);
                    parts.RemoveAt(i);
                    continue;
                }
                float sp = p.v.magnitude;
                if (sp > 0f) p.v = p.v / sp * Mathf.Max(sp - p.damp * dt, 0f);
                p.v.y += p.grav * dt;
                p.t.position += p.v * dt;
                if (p.burst)
                {
                    float lk = 1f - p.age / p.life;
                    if (p.kind == K_SHARD)
                    {
                        float vs = p.v.magnitude;
                        if (vs > 0.05f) p.t.rotation = Quaternion.LookRotation(p.v / vs);
                        float st = Mathf.Clamp(1f + vs * 0.22f, 1f, 3.2f);
                        p.t.localScale = new Vector3(p.s0 * lk, p.s0 * lk, p.s0 * st * Mathf.Sqrt(lk));
                    }
                    else if (p.kind == K_STAR)
                    {
                        if (cam) p.t.rotation = cam.transform.rotation * Quaternion.Euler(0, 0, p.spin * p.age);
                        float pop = p.age < 0.07f ? Mathf.Lerp(0.3f, 1.25f, p.age / 0.07f) : 1.25f * lk;
                        p.t.localScale = Vector3.one * p.s0 * pop;
                    }
                    else p.t.localScale = Vector3.one * (p.s0 * lk);
                }
                else if (p.spin != 0f) p.t.Rotate(0f, p.spin * dt, 0f, Space.World);
                parts[i] = p;
            }
        }

        public static void Ring(Vector3 pos, Color c, float size = 1.6f, bool flat = false)
        {
            if (flat) { CartoonFx.GroundRing(pos, c, size); return; }   // 바닥 고리는 다른 카툰 이펙트와 같은 그림으로(사용자 2026-12-23)
            // 만화 고리: 안팎 잉크 테두리 + 흰 줄 + 색 띠, 반은 끊긴 고리. 퍼지면서 살짝 돌고 띠가 가늘어짐.
            var m = InkMat(c);
            var r = Toon.AddMat(I.transform, RingMesh(Random.value < 0.5f), m, pos, false);
            var t = r.transform;
            var face = Camera.main
                ? Quaternion.FromToRotation(Vector3.up, (Camera.main.transform.position - pos).normalized)
                : Quaternion.identity;
            float spin = Random.Range(-90f, 90f), a0 = Random.Range(0f, 360f);
            t.rotation = face * Quaternion.Euler(0, a0, 0);
            t.localScale = Vector3.one * 0.2f;
            Tw.Run(r, 0.34f, k =>
            {
                float s = Mathf.Lerp(0.2f, size, G.EaseOutCubic(k));
                t.rotation = face * Quaternion.Euler(0, a0 + spin * k, 0);
                t.localScale = new Vector3(s, 1f, s);
                m.SetColor("_BaseColor", G.A(c, c.a * (1f - G.EaseInQuad(k))));
            }, () => { Destroy(m); Destroy(r.gameObject); });
        }

        /// 검 휘두르기 궤적. yaw = Unity 좌표의 바라보는 방향(라디안).
        public static void SlashArc(Vector3 pos, float yaw, Color c, float radius, bool big, float dir = 1f)
        {
            var m = InkMat(c);
            var r = Toon.AddMat(I.transform, ArcMesh2(), m, pos, false);
            var t = r.transform;
            float gy = -yaw;   // Godot 각도로 계산한 뒤 변환
            float tilt = big ? 0.12f : 0f;
            float dur = big ? 0.3f : 0.24f;
            // 궤적을 따라 반짝이는 별 몇 개
            var rot0 = G.R(tilt, -yaw + 0.25f * dir, -0.15f * dir);
            for (int i = 0; i < (big ? 4 : 2); i++)
            {
                float a = Random.Range(-1.2f, 1.2f);
                var lp = new Vector3(Mathf.Sin(a) * dir, 0, Mathf.Cos(a)) * radius * 0.97f;
                var wp = pos + rot0 * lp;
                Spawn(K_STAR, wp, (wp - pos).normalized * Random.Range(1f, 2.5f), Random.value < 0.5f ? C_WHITE : Accent(c), big ? 0.08f : 0.06f, 0.3f, 0f, 3f);
            }
            Tw.Run(r, dur, k =>
            {
                float ry = Mathf.Lerp(gy - 0.35f * dir, gy + 0.25f * dir, G.EaseOutQuad(k));
                t.localRotation = G.R(tilt, ry, -0.15f * dir);
                t.localScale = new Vector3(dir, 1f, 1f) * radius * Mathf.Lerp(0.85f, 1.05f, k);
                m.SetColor("_BaseColor", G.A(c, 1f - G.EaseInQuad(k)));
            }, () => Destroy(r.gameObject));
        }

        /// 공격 직전 섬광(빨강 = 패링 타이밍, 노랑 = 회피 타이밍). 벽 너머에서도 보임.
        /// dots = 강한 이펙트용: 빛 가장자리에 은은한 망점(하프톤).
        public static void Flare(Vector3 pos, Color c, float size = 3.4f, bool dots = false)
        {
            var m = new Material(Toon.FlareShader);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Dots", dots ? 1f : 0f);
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
            // 빨려 드는 마름모 조각(가운데로 갈수록 길게 늘어남)
            var m = InkMat(Random.value < 0.25f ? C_WHITE : c);
            var r = Toon.AddMat(I.transform, ShardMesh(), m, center, false);
            var t = r.transform;
            var dir = new Vector3(Random.Range(-1f, 1f), Random.Range(-0.2f, 1f), Random.Range(-1f, 1f)).normalized;
            var from = center + dir * radius;
            float s0 = Random.Range(0.05f, 0.09f);
            t.rotation = Quaternion.LookRotation(-dir);
            Tw.Run(r, 0.32f, k =>
            {
                t.position = Vector3.Lerp(from, center, G.EaseInQuad(k));
                t.localScale = new Vector3(s0, s0, s0 * Mathf.Lerp(1.5f, 4.5f, k)) * Mathf.Lerp(1f, 0.4f, k * k);
            }, () => Destroy(r.gameObject));
        }

        /// 연출을 모두 지움(방을 새로 만들 때)
        public static void Clear()
        {
            if (_i == null) return;
            foreach (var p in _i.parts)
                if (p.burst) _i.ReturnBurst(p.burst);
            foreach (Transform c in _i.transform)
                if (c != _i.burstRoot) Destroy(c.gameObject);
            _i.parts.Clear();
        }

        /// 월드에 뜨는 글자(Godot Fx3D.label). 부모는 부르는 쪽에서 정함.
        public static Label3 Label(string text, Color c, int size = 96) => Label3.Make(text, c, size);

        /// 떠오르는 글자(대미지 숫자 등)
        public static void PopText(Vector3 pos, string text, Color c, float k = 1f)
        {
            var l = Label3.Make(text, c, 96);
            l.transform.SetParent(I.transform, false);
            l.transform.position = pos;
            var t = l.transform;
            t.localScale = Vector3.one * 0.3f * k;
            Tw.Run(l, 0.12f, e => t.localScale = Vector3.one * Mathf.LerpUnclamped(0.3f * k, k, G.EaseOutBack(e)), () =>
            {
                var p0 = t.position;
                Tw.Run(l, 0.55f, e =>
                {
                    t.position = p0 + Vector3.up * 0.9f * e;
                    float s = e * 0.55f;
                    l.Alpha = 1f - Mathf.Clamp01((s - 0.2f) / 0.4f);
                }, () => Destroy(l.gameObject));
            });
        }

        static readonly Color[] CONFETTI = { G.C("ff7eb6"), G.C("ffd84a"), G.C("5ad1ff"), G.C("7be07b"), G.C("b48cff") };

        /// 색종이(유물을 얻었을 때)
        public static void Confetti(Vector3 pos, int amount = 90)
        {
            var mesh = Toon.Box(new Vector3(0.18f, 0.02f, 0.11f));
            var mats = new Material[CONFETTI.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = Toon.Unshaded(CONFETTI[i]);
            for (int i = 0; i < amount; i++)
            {
                var r = Toon.AddMat(I.transform, mesh, mats[Random.Range(0, mats.Length)], pos, false);
                r.transform.rotation = Quaternion.Euler(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
                r.gameObject.SetActive(false);
                // 위쪽 55° 원뿔 안으로
                var d = Quaternion.Euler(Random.Range(-55f, 55f), Random.Range(0f, 360f), 0f) * Vector3.up;
                d = Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up) * Quaternion.AngleAxis(Random.Range(0f, 55f), Vector3.right) * Vector3.up;
                I.parts.Add(new Part
                {
                    t = r.transform,
                    v = d * Random.Range(6f, 12f),
                    life = 2.2f,
                    damp = Random.Range(1.5f, 3f),
                    grav = -9f,
                    delay = Random.Range(0f, 0.22f),
                    spin = Random.Range(-400f, 400f),
                });
            }
        }

        /// 잔상: 고속 이동한 자리에 반투명한 실루엣이 잠깐 남음(보스 그림자 걸음, 쌍칼 고블린 뒤로 빠지기)
        public static void Afterimage(Vector3 pos, float s, Color? color = null, float life = 0.4f)
        {
            var c = color ?? new Color(0.55f, 0.3f, 1f);
            var n = new GameObject("afterimage").transform;
            n.SetParent(I.transform, false);
            n.position = pos;
            // 만화 잔상: 색 실루엣 + 그 뒤로 조금 밀린 반대 색 실루엣(판 어긋남)
            var m = InkMat(new Color(c.r, c.g, c.b, 0.5f));
            var ac = Accent(c);
            var m2 = InkMat(new Color(ac.r, ac.g, ac.b, 0.4f));
            var cyl = Tinted(Toon.Cyl(0.25f * s, 0.6f * s, 1f * s, 16));
            var sph = Tinted(Toon.Sphere(0.45f * s, 14));
            var cm = Camera.main;
            var off = cm ? cm.transform.right * 0.12f + cm.transform.forward * 0.05f : Vector3.zero;
            Toon.AddMat(n, cyl, m2, new Vector3(0, 0.5f * s, 0) + off, false);
            Toon.AddMat(n, sph, m2, new Vector3(0, 1.2f * s, 0) + off, false);
            Toon.AddMat(n, cyl, m, new Vector3(0, 0.5f * s, 0), false);
            Toon.AddMat(n, sph, m, new Vector3(0, 1.2f * s, 0), false);
            Tw.Run(n, life, k =>
            {
                m.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.5f * (1f - k)));
                m2.SetColor("_BaseColor", new Color(ac.r, ac.g, ac.b, 0.4f * (1f - k)));
                n.localScale = Vector3.Lerp(Vector3.one, new Vector3(1.15f, 1f, 1.15f), k);
            }, () => Destroy(n.gameObject));
        }
    }
}
