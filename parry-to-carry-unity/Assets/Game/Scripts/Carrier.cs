using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 운반체 「오리진」: 플레이어 오른쪽 옆을 떠다니는 기계 구체. 룬은 여기서 나감(사용자 2026-12-28 「기계처럼, 구체형으로」).
    /// 평소에는 살짝 늦게 따라오며 둥실거리고, 룬이 시작되면 껍데기가 벌어지며 공격 색으로 달아올랐다가 쏘면서 뒤로 튕김. 돌아온 공격을 담아 두면 그 공격 색의 작은 구슬이 둘레를 돎(많이 담길수록 큼). 능력 · 강화는 아직 없음.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class Carrier : MonoBehaviour
    {
        public static Carrier I;
        static GameMain M => GameMain.I;
        static readonly Color ARMOR = G.C("eef2ff"), DARK = G.C("4a4478"), SKY = G.C("6fd8ff"), GOLD = G.C("ffd45c");

        Transform body, top, bot; Material light;
        Vector3 vel; float t, chargeT = -1f, chargeDur, kick, open; Color tint = SKY, now = SKY;

        public static void Clear() { if (I) Destroy(I.gameObject); I = null; }
        public static void Ensure() { if (I) return; I = new GameObject("carrier").AddComponent<Carrier>(); I.Build(); I.transform.position = Spot(M.player); }

        /// 떠 있을 자리
        public static Vector3 Spot(Player p) => p.transform.position + Vector3.up * 1.55f + Vector3.Cross(Vector3.up, p.Forward) * 1.05f - p.Forward * 0.15f;

        // ───────── 담기(귀환 + 「다음 패링 시」, 사용자 2026-12-28)

        static List<Rune.Step> held; static int heldAt; public static float Held { get; private set; }
        Transform orb; float orbS, orbA;

        /// 돌아온 공격 steps[at]을 담음. 여러 번 담으면 위력이 쌓임(HOLD_MAX까지. 한 번에 더 센 것은 그대로)
        public static void Store(List<Rune.Step> steps, int at, float power, bool sound)
        {
            if (!I) return;
            Held = steps == held && at == heldAt ? Mathf.Max(power, Mathf.Max(Held, Mathf.Min(Held + power, RuneShot.HOLD_MAX))) : power; held = steps; heldAt = at;
            var c = Rune.LIST[steps[at].atk].color;
            if (I.orb) Destroy(I.orb.gameObject);
            I.orb = Toon.Add(I.transform, Toon.Sphere(0.1f, 12), c, Vector3.zero, true, 1.4f).transform; I.kick = Mathf.Max(I.kick, 0.35f); I.orbS *= 0.6f;
            if (sound) Sfx.Play("rune_gather", 1.5f + 0.4f * Held, -9f);
        }

        public static void Drop() { held = null; Held = 0f; if (I && I.orb) Destroy(I.orb.gameObject); }

        /// 적의 공격을 패링함: 담긴 공격이 뒤 룬과 함께 터짐
        public static void Release(Player p)
        {
            if (!I || held == null) return;
            var s = held; int i = heldAt, ep = Rune.epoch; float k = Held; var from = I.transform.position; var c = Rune.LIST[s[i + 1].atk].color; Drop();
            M.stats["rune_re"]++; Rune.firedAt = Time.unscaledTime; if (M.botOn) Debug.Log("PTC_RUNE release " + k.ToString("0.00"));
            RuneShot.CastFx(from, c); Fire(c, 0.13f); Sfx.Play("rune_burst", 1.15f, -5f + 4f * Mathf.Min(k, 1f));
            RuneShot.Launch(s, i + 1, from, null, k * RuneShot.RE_K, true);
            Tw.Run(M, 0.01f, null, () => { if (Rune.epoch == ep && I) RuneShot.Again(s, i, I.transform.position, k * RuneShot.BALL_K); }, 0.24f);
        }

        /// 룬이 시작됨: wait초 달아올랐다가 쏨
        public static void Fire(Color c, float wait) { if (!I) return; I.tint = c; I.chargeT = 0f; I.chargeDur = Mathf.Max(wait, 0.01f); }

        void LateUpdate()
        {
            float dt = Time.deltaTime; if (dt <= 0f || M == null) return;
            var p = M.player; bool on = Rune.On && M.state != "dead";
            if (body.gameObject.activeSelf != on) body.gameObject.SetActive(on);
            t += dt;
            var to = Spot(p) + Vector3.up * Mathf.Sin(t * 2.3f) * 0.06f;
            if ((to - transform.position).sqrMagnitude > 25f) { transform.position = to; vel = Vector3.zero; }
            else transform.position = Vector3.SmoothDamp(transform.position, to, ref vel, 0.09f, 99f, dt);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(p.Forward), G.Damp(9f, dt));
            float glow = 1.1f + 0.2f * Mathf.Sin(t * 3f), wide = 0f;
            if (chargeT >= 0f)
            {
                chargeT += dt; float k = Mathf.Clamp01(chargeT / chargeDur); wide = k; glow = 1.4f + 2.6f * k; now = Color.Lerp(now, tint, G.Damp(30f, dt));
                if (k >= 1f) { chargeT = -1f; kick = 1f; }
            }
            else now = Color.Lerp(now, SKY, G.Damp(3f, dt));
            if (orb)
            {
                orbA += dt * 3.4f; orbS = Mathf.Lerp(orbS, 0.55f + 0.75f * Mathf.Clamp01(Held / RuneShot.HOLD_MAX), G.Damp(12f, dt));
                orb.localPosition = new Vector3(Mathf.Cos(orbA) * 0.44f, 0.08f * Mathf.Sin(orbA * 2f), Mathf.Sin(orbA) * 0.44f); orb.localScale = Vector3.one * orbS;
                if (orb.gameObject.activeSelf != on) orb.gameObject.SetActive(on);
            }
            kick = Mathf.MoveTowards(kick, 0f, dt * 4.5f);
            open = Mathf.Lerp(open, Mathf.Max(wide, kick * 0.6f), G.Damp(26f, dt));
            top.localPosition = Vector3.up * 0.07f * open; bot.localPosition = Vector3.down * 0.07f * open;
            body.localPosition = Vector3.back * 0.3f * kick * kick; body.localScale = Vector3.one * (1.25f + 0.18f * kick);
            body.localRotation = Quaternion.Euler(-24f * kick + Mathf.Clamp(-vel.magnitude, -4f, 0f) * -3f, 0f, Mathf.Sin(t * 1.7f) * 5f);
            light.SetColor("_BaseColor", now); light.SetColor("_EmissionColor", now * (glow + 1.5f * kick));
        }

        MeshRenderer Part(Transform p, Mesh m, Color c, Vector3 at, float rx = 0f, float rz = 0f) { var r = Toon.Add(p, m, c, at, true, 0.12f); r.transform.localRotation = Quaternion.Euler(rx, 0f, rz); return r; }
        MeshRenderer Lit(Transform p, Mesh m, Vector3 at, float rx = 0f, float rz = 0f) { var r = Toon.AddMat(p, m, light, at); r.transform.localRotation = Quaternion.Euler(rx, 0f, rz); return r; }

        void Dome(Transform p, float s, Color c)   // 위(s=1) · 아래(s=-1) 껍데기: 깎인 판 세 단
        {
            float rx = s > 0f ? 0f : 180f;
            Part(p, Toon.Cyl(0.182f, 0.2f, 0.06f, 14), c, new Vector3(0, 0.055f * s, 0), rx);
            Part(p, Toon.Cyl(0.125f, 0.182f, 0.075f, 14), c, new Vector3(0, 0.122f * s, 0), rx);
            Part(p, Toon.Cyl(0.05f, 0.125f, 0.045f, 14), c, new Vector3(0, 0.182f * s, 0), rx);
        }

        void Build()
        {
            light = Toon.Mat(SKY, false, 1.2f);
            body = Toon.Node(transform, "body", Vector3.zero).transform; top = Toon.Node(body, "top", Vector3.zero).transform; bot = Toon.Node(body, "bot", Vector3.zero).transform;
            Lit(body, Toon.Sphere(0.175f, 18), Vector3.zero);   // 속의 빛: 벌어진 틈으로 보임
            Dome(top, 1f, ARMOR); Dome(bot, -1f, ARMOR);
            // 정찰기: 양옆 관절 + 작은 날개 + 안테나. 렌즈 없이 가운데 빛 띠만(사용자 2026-12-28)
                foreach (float s in new[] { -1f, 1f })
                {
                    Part(body, Toon.Cyl(0.06f, 0.075f, 0.06f, 10), GOLD, new Vector3(0.21f * s, 0, 0), 0f, -90f * s);
                    Part(body, Toon.Box(new Vector3(0.025f, 0.15f, 0.09f)), ARMOR, new Vector3(0.265f * s, 0.03f, -0.04f), -28f, -14f * s);
                }
                Part(top, Toon.Cyl(0.012f, 0.018f, 0.12f, 6), DARK, new Vector3(0.05f, 0.24f, -0.05f), -14f); Lit(top, Toon.Sphere(0.026f, 8), new Vector3(0.05f, 0.31f, -0.066f));
        }

        void OnDestroy() { if (I == this) I = null; if (light) Destroy(light); }
    }
}
