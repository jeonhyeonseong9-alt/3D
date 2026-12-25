using UnityEngine;

namespace Ptc
{
    /// 땅을 타고 퍼지는 노란 충격파 고리(석상 수호자 · 라메스). 고리가 지나가는 순간 회피하면 됨. 회심의 방패 + 차징 패링 · 수룡이면 부숨.
    public class ShockRing : MonoBehaviour
    {
        public float r, speed, maxR; Enemy src; bool done; int dmg; LineRenderer[] ls; static GameMain M => GameMain.I;
        const float BAND = 0.45f; const int N = 56;

        public static ShockRing Fire(Vector3 at, float r0, float maxR, float speed, Enemy src, int dmg = 2)
        {
            var s = new GameObject("shockRing").AddComponent<ShockRing>(); s.transform.position = new Vector3(at.x, 0, at.z); s.r = r0; s.maxR = maxR; s.speed = speed; s.src = src; s.dmg = dmg; s.Init(); M.rings.Add(s); return s;
        }

        /// 플레이어에게 닿기까지 남은 시간(봇용)
        public float TimeToHit => done ? float.PositiveInfinity : (G.Flat(M.player.transform.position - transform.position).magnitude - r - BAND) / speed;
        public bool Reaches => !done && G.Flat(M.player.transform.position - transform.position).magnitude < maxR + 0.4f;

        void Init()
        {
            ls = new LineRenderer[3]; var cs = new[] { G.C("5a3410"), Enemy.YELLOW, G.C("fff6d0") }; var ws = new[] { 0.72f, 0.5f, 0.16f };
            for (int i = 0; i < 3; i++)
            {
                var g = new GameObject("line").transform; g.SetParent(transform, false); g.localPosition = new Vector3(0, 0.1f + i * 0.015f, 0); g.localRotation = Quaternion.Euler(90f, 0, 0);
                var l = ls[i] = g.gameObject.AddComponent<LineRenderer>(); l.useWorldSpace = false; l.loop = true; l.alignment = LineAlignment.TransformZ; l.positionCount = N; l.widthMultiplier = ws[i]; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; l.sharedMaterial = Toon.Unshaded(cs[i]);
            }
            Draw();
        }

        void Draw()
        {
            float k = Mathf.Clamp01((maxR - r) / 1.2f); for (int i = 0; i < 3; i++) { ls[i].widthMultiplier = (i == 0 ? 0.72f : i == 1 ? 0.5f : 0.16f) * (0.35f + 0.65f * k); for (int j = 0; j < N; j++) { float a = j * Mathf.PI * 2f / N, q = r; ls[i].SetPosition(j, new Vector3(Mathf.Cos(a) * q, Mathf.Sin(a) * q, 0)); } }
        }

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f || Clock.Frozen(src)) return;
            if (M.state != "play") { Destroy(gameObject); return; }
            r += speed * dt; Draw(); var p = M.player;
            if (!done)
            {
                float d = G.Flat(p.ParrySpot(transform.position) - transform.position).magnitude;
                if (Mathf.Abs(d - r) < BAND)
                {
                    if (p.TryParry(transform.position + Vector3.up * 0.5f, true)) { done = true; if (M.botOn) Debug.Log("PTC_RING parried"); }
                    else { if (p.parryOn) M.DodgeOnlyWarn(p.Chest); if (p.Hurt(transform.position, dmg)) { done = true; if (M.botOn) Debug.Log($"PTC_RING hurt dodge={p.dodgeT:0.00}"); } }
                }
                else if (r > d + BAND) { done = true; if (M.botOn) Debug.Log("PTC_RING passed"); }
            }
            if (r >= maxR) Destroy(gameObject);
        }

        void OnDestroy() { if (M) M.rings.Remove(this); }
    }
}
