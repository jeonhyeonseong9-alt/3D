using UnityEngine;

namespace Ptc
{
    /// 회피: 힘을 모았다가 튀어 나감(사용자 2026-12-22, 예전 늘어난 몸 잔상을 대신함).
    /// 웅크림(0.07초: 몸이 납작해지며 뒤로 실리고 선이 안으로 빨려 듦) → 폭발(발밑 납작한 별 · 흙먼지) → 깔끔한 궤적 한 줄.
    /// 전체 시간(0.3초) · 거리(약 2.9m)는 예전과 같고, 무적은 누른 순간부터.
    public partial class Player
    {
        public const float DODGE_GATHER = 0.07f;
        CartoonFx.Item dashStreak;
        Vector3 dashFrom;
        bool dashOut;

        void DashGather()
        {
            dashOut = false;
            CartoonFx.Gather(transform.position + Vector3.up * 0.55f, 1.5f, DODGE_GATHER + 0.05f);
            Sfx.Play("swoosh", 1.7f, -9f);
        }

        /// 회피 한 프레임: 속도를 돌려주고 몸 기울기 · 납작함을 맞춤
        Vector3 DashStep(float dt)
        {
            dodgeT -= dt;
            float u = DODGE_TIME - dodgeT;
            if (dodgeT <= 0f) dodgeRec = 0.05f;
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
                if (!dashOut) DashLaunch(dodgeDir, 1f);
                float k = Mathf.Clamp01(dodgeT / (DODGE_TIME - DODGE_GATHER));
                squash = -0.2f * k; lean = 0.5f * k;
                v = dodgeDir * DODGE_SPEED * (0.3f + 0.7f * k);
            }
            visRotX = -lean * local.z; visRotZ = -lean * local.x;
            return v;
        }

        /// 튀어 나가는 순간(혈인 물기 돌진도 씀)
        void DashLaunch(Vector3 dir, float size)
        {
            dashOut = true;
            dashFrom = transform.position;
            CartoonFx.GroundStar(dashFrom - dir * 0.15f, 1.15f * size, 0.32f);
            dashStreak = CartoonFx.Streak(dashFrom, dashFrom + dir * 0.4f, 0.66f * size, 0.26f, true);
            Sfx.Play("dash");
            for (int i = 0; i < 5; i++)   // 뒤로 차낸 조각 몇 개
            {
                var s = Quaternion.Euler(0, Random.Range(-45f, 45f), 0) * -dir;
                Fx.Drop(dashFrom + Vector3.up * 0.1f, s * Random.Range(2.5f, 4.5f) + Vector3.up * Random.Range(1.5f, 3f), Blood.Tint(i % 2 == 0 ? Fx.C_WHITE : Fx.C_CYAN), 0.07f);
            }
        }

        /// 궤적을 몸까지 이어 당김. 돌진이 끝나면 놓아 꼬리부터 사라짐.
        void DashFollow(float size)
        {
            if (dashStreak == null) return;
            var d = G.Flat(transform.position - dashFrom);
            if (dodgeT <= 0f && !Biting) { CartoonFx.Drop(dashStreak); dashStreak = null; return; }
            if (d.magnitude > 0.05f) CartoonFx.StreakTo(dashStreak, dashFrom, transform.position + d.normalized * 0.15f, 0.66f * size);
        }
    }
}
