using UnityEngine;

namespace Ptc
{
    /// 회피: 힘을 모았다가 튀어 나감(사용자 2026-12-22, 늘어난 몸 잔상 → 홀로그램으로 바뀜).
    /// 웅크림(0.07초: 몸이 납작해지며 뒤로 실리고 선이 안으로 빨려 듦) → 튀어 나가는 동안 몸이 홀로그램이 되고, 지나온 자리에 홀로그램 몸이 남았다가 줄 단위로 꺼짐(Ghosts).
    /// 전체 시간(0.3초) · 거리(약 2.9m)는 예전과 같고, 무적은 누른 순간부터.
    public partial class Player
    {
        public const float DODGE_GATHER = 0.07f;
        Vector3 dashFrom;
        bool dashOut, dashOn;
        float dashNext;
        static Color HoloMain => Blood.Stained ? Blood.SCARLET : G.C("5fdcff");
        static Color HoloDeep => Blood.Stained ? Blood.WINE : G.C("2f5bff");

        void DashGather()
        {
            dashOut = false;
            Ghosts.Snap(vis, HoloMain, HoloDeep, 0.4f, true, false, 0.12f, DODGE_GATHER);   // 떠난 자리: 웅크리기 전 선 자세로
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
            dashOn = true; dashNext = 0.95f * size;
            if (Biting) Ghosts.Snap(vis, HoloMain, HoloDeep, 0.4f, true, false, 0.12f);
            Ghosts.Snap(vis, HoloMain, HoloDeep, 0.3f, true, true, 0.05f);     // 몸을 덮는 홀로그램
            CartoonFx.HoloPad(dashFrom, 0.95f * size);
            Sfx.Play("dash");
        }

        /// 약 1m마다 홀로그램 몸을 하나씩 남김
        void DashFollow(float size)
        {
            if (!dashOn) return;
            if (dodgeT <= 0f && !Biting) { dashOn = false; return; }
            if (G.Flat(transform.position - dashFrom).magnitude < dashNext) return;
            dashNext += 0.95f * size;
            Ghosts.Snap(vis, HoloMain, HoloDeep, 0.34f, true, false, 0.1f);
        }
    }
}
