using UnityEngine;

namespace Ptc
{
    /// 운반체 「오리진」: 플레이어 오른쪽 옆을 떠다니는 기계 구체. 룬은 여기서 나감(사용자 2026-12-28 「기계처럼, 구체형으로」).
    /// 평소에는 살짝 늦게 따라오며 둥실거리고, 룬이 시작되면 껍데기가 벌어지며 공격 색으로 달아올랐다가 쏘면서 뒤로 튕김. 능력 · 강화는 아직 없음.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class Carrier : MonoBehaviour
    {
        public static Carrier I;
        public static int look;   // 모습 시안 0~2(고르기 전)
        static GameMain M => GameMain.I;
        static readonly Color ARMOR = G.C("eef2ff"), DARK = G.C("4a4478"), SKY = G.C("6fd8ff"), GOLD = G.C("ffd45c");

        Transform body, top, bot, ring; Material light;
        Vector3 vel; float t, chargeT = -1f, chargeDur, kick, open, spin; Color tint = SKY, now = SKY;

        public static void Clear() { if (I) Destroy(I.gameObject); I = null; }
        public static void Ensure() { if (I) return; I = new GameObject("carrier").AddComponent<Carrier>(); I.Build(look); I.transform.position = Spot(M.player); }

        /// 떠 있을 자리
        public static Vector3 Spot(Player p) => p.transform.position + Vector3.up * 1.55f + Vector3.Cross(Vector3.up, p.Forward) * 1.05f - p.Forward * 0.15f;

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
                if (k >= 1f) { chargeT = -1f; kick = 1f; spin = 900f; }
            }
            else now = Color.Lerp(now, SKY, G.Damp(3f, dt));
            kick = Mathf.MoveTowards(kick, 0f, dt * 4.5f); spin = Mathf.Lerp(spin, 40f, G.Damp(3f, dt));
            open = Mathf.Lerp(open, Mathf.Max(wide, kick * 0.6f), G.Damp(26f, dt));
            top.localPosition = Vector3.up * 0.07f * open; bot.localPosition = Vector3.down * 0.07f * open;
            ring.localRotation *= Quaternion.Euler(0f, spin * dt, 0f);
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

        void Build(int v)
        {
            light = Toon.Mat(SKY, false, 1.2f);
            body = Toon.Node(transform, "body", Vector3.zero).transform; top = Toon.Node(body, "top", Vector3.zero).transform; bot = Toon.Node(body, "bot", Vector3.zero).transform; ring = Toon.Node(body, "ring", Vector3.zero).transform;
            Lit(body, Toon.Sphere(0.175f, 18), Vector3.zero);   // 속의 빛: 벌어진 틈으로 보임
            Dome(top, 1f, ARMOR); Dome(bot, -1f, v == 1 ? DARK : ARMOR);
            // 앞 렌즈와 뒤 배기구(뒤에서 보는 카메라에도 빛이 보임)
            Part(body, Toon.Cyl(0.085f, 0.1f, 0.08f, 12), DARK, new Vector3(0, 0, 0.19f), 90f); Lit(body, Toon.Sphere(0.07f, 14), new Vector3(0, 0, 0.215f));
            Part(body, Toon.Cyl(0.075f, 0.09f, 0.06f, 12), DARK, new Vector3(0, 0, -0.19f), -90f); Lit(body, Toon.Cyl(0.052f, 0.052f, 0.02f, 12), new Vector3(0, 0, -0.225f), -90f);
            if (v == 0)   // 가: 매끈한 정찰기 — 양옆 관절 + 작은 꼬리날개
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    Part(body, Toon.Cyl(0.06f, 0.075f, 0.06f, 10), GOLD, new Vector3(0.21f * s, 0, 0), 0f, -90f * s);
                    Part(body, Toon.Box(new Vector3(0.025f, 0.15f, 0.09f)), ARMOR, new Vector3(0.265f * s, 0.03f, -0.04f), -28f, -14f * s);
                }
                Part(top, Toon.Cyl(0.012f, 0.018f, 0.12f, 6), DARK, new Vector3(0.05f, 0.24f, -0.05f), -14f); Lit(top, Toon.Sphere(0.026f, 8), new Vector3(0.05f, 0.31f, -0.066f));
            }
            else if (v == 1)   // 나: 톱니 고리가 둘레를 돎
            {
                Part(ring, Toon.Torus(0.235f, 0.285f, 32, 6), GOLD, Vector3.zero);
                for (int i = 0; i < 10; i++) { var q = Quaternion.Euler(0, 36f * i, 0); Part(ring, Toon.Box(new Vector3(0.055f, 0.04f, 0.05f)), GOLD, q * new Vector3(0, 0, 0.3f)).transform.localRotation = q; }
                Part(top, Toon.Cyl(0.03f, 0.045f, 0.04f, 8), GOLD, new Vector3(0, 0.215f, 0));
            }
            else   // 다: 떠 있는 추진기 셋이 둘레를 돎
            {
                Part(body, Toon.Torus(0.195f, 0.222f, 32, 6), DARK, new Vector3(0, 0.0f, 0));
                for (int i = 0; i < 3; i++)
                {
                    var n = Toon.Node(ring, "pod", Vector3.zero).transform; n.localRotation = Quaternion.Euler(0, 120f * i + 30f, 0);
                    Part(n, Toon.Cyl(0.035f, 0.05f, 0.11f, 8), ARMOR, new Vector3(0, 0.02f, 0.34f)); Part(n, Toon.Cyl(0.0f, 0.036f, 0.05f, 8), GOLD, new Vector3(0, 0.1f, 0.34f)); Lit(n, Toon.Cyl(0.036f, 0.0f, 0.07f, 8), new Vector3(0, -0.075f, 0.34f));
                }
            }
        }

        void OnDestroy() { if (I == this) I = null; if (light) Destroy(light); }
    }
}
