using UnityEngine;

namespace Ptc
{
    /// 회피: 힘을 모았다가 튀어 나감. 웅크림(0.07초: 몸이 납작해지며 뒤로 실림) → 튀어 나가는 동안 DashTrail
    /// (쫓아오는 삼원색 잔상 + 머리 · 손 · 발의 색 줄 + 주황 · 하늘 빛, 사용자 2026-12-23).
    /// 전체 시간(0.3초) · 거리(약 2.9m)는 예전과 같고, 무적은 누른 순간부터.
    public partial class Player
    {
        public const float DODGE_GATHER = 0.07f;
        bool dashOut;

        void DashGather()
        {
            dashOut = false;
            Sfx.Play("swoosh", 1.7f, -9f);
        }

        /// 회피 한 프레임: 속도를 돌려주고 몸 기울기 · 납작함을 맞춤
        Vector3 DashStep(float dt)
        {
            dodgeT -= dt;
            float u = DODGE_TIME - dodgeT;
            if (dodgeT <= 0f) { dodgeRec = 0.05f; DashTrail.End(); }
            var local = Quaternion.Euler(0f, -visYaw * Mathf.Rad2Deg, 0f) * dodgeDir;
            float lean;
            Vector3 v;
            if (u < DODGE_GATHER)
            {
                float k = G.EaseOutCubic(u / DODGE_GATHER);
                squash = 0.34f * k; lean = -0.26f * k;
                v = -dodgeDir * 0.6f;
            }
            else
            {
                if (!dashOut) DashLaunch(dodgeDir);
                float k = Mathf.Clamp01(dodgeT / (DODGE_TIME - DODGE_GATHER));
                squash = -0.2f * k; lean = 0.5f * k;
                v = dodgeDir * DODGE_SPEED * Flow.DodgeMul * (0.3f + 0.7f * k);   // 유수검 긴 물길 +20%
            }
            visRotX = -lean * local.z; visRotZ = -lean * local.x;
            return v;
        }

        /// 튀어 나가는 순간(혈인 물기 돌진도 씀)
        void DashLaunch(Vector3 dir)
        {
            dashOut = true;
            DashTrail.Begin(vis, dir, DashAnchor);
            CartoonFx.SonicRing(transform, G.Flat(dir).normalized);
            Sfx.Play("dash");
        }

        /// 색 줄이 붙는 자리: 0 머리 · 1 오른손(칼자루) · 2 왼손 · 3, 4 발
        Vector3 DashAnchor(int k) => k switch
        {
            0 => vis.TransformPoint(new Vector3(0f, 1.2f, 0f)),
            1 => sword.position,
            2 => vis.TransformPoint(new Vector3(-0.3f, 0.6f, 0f)),
            3 => legL.TransformPoint(new Vector3(0f, 0.1f - legL.localPosition.y, 0f)),
            _ => legR.TransformPoint(new Vector3(0f, 0.1f - legR.localPosition.y, 0f)),
        };
    }
}
