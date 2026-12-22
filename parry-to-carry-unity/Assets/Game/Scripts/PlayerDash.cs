using UnityEngine;

namespace Ptc
{
    /// 회피: 힘을 모았다가 튀어 나감. 이펙트는 스미어 프레임 하나뿐(사용자 2026-12-23: 홀로그램은 분위기와 안 맞음).
    /// 웅크림(0.07초: 몸이 납작해지며 뒤로 실림) → 튀어 나가는 동안 몸 뒤쪽이 주황 → 하늘로 쭉 늘어남(Smear) → 멈추면 꼬리가 몸에 따라붙음.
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
            if (dodgeT <= 0f) { dodgeRec = 0.05f; Smear.End(); }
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
                if (!dashOut) DashLaunch(dodgeDir, 1.7f);
                float k = Mathf.Clamp01(dodgeT / (DODGE_TIME - DODGE_GATHER));
                squash = -0.2f * k; lean = 0.5f * k;
                v = dodgeDir * DODGE_SPEED * (0.3f + 0.7f * k);
            }
            visRotX = -lean * local.z; visRotZ = -lean * local.x;
            return v;
        }

        /// 튀어 나가는 순간(혈인 물기 돌진도 씀). len = 가장 길게 늘어났을 때(m)
        void DashLaunch(Vector3 dir, float len)
        {
            dashOut = true;
            bool blood = Blood.Stained;   // 피로 물든 뒤에는 다른 플레이어 이펙트처럼 핏빛
            Smear.Begin(vis, dir, len, blood ? Blood.SCARLET : G.C("ff8a1f"), blood ? Blood.WINE : G.C("5fcfff"), sword);
            Sfx.Play("dash");
        }
    }
}
