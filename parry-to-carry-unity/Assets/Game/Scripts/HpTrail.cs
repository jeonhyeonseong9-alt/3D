using UnityEngine;

namespace Ptc
{
    /// 다크소울식 '방금 잃은 체력' 흰 줄(Godot 판 hp_trail.gd). 시간은 실제 시간 기준.
    public class HpTrail
    {
        public const float HOLD = 0.4f, SPEED = 0.5f, CATCH = 3.5f;
        public float value = -1f, hold, full = 1f;
        float last = -1f;

        public HpTrail(float fullSize = 1f) { full = fullSize; }

        /// 매 프레임 현재 값을 넣으면 흰 줄 끝 위치를 돌려줌. dt = 실제 시간.
        public float Step(float cur, float realDt)
        {
            float dt = Mathf.Min(realDt, 0.1f);
            if (value < 0f || cur >= value) { value = cur; last = cur; hold = 0f; return value; }
            if (cur < last - 0.0001f) hold = HOLD;
            last = cur;
            if (hold > 0f) hold -= dt;
            else value = Mathf.MoveTowards(value, cur, (SPEED * full + CATCH * (value - cur)) * dt);
            return value;
        }

        public float TimeLeft(float cur)
        {
            float g = Mathf.Max(value - cur, 0f);
            if (g <= 0.0005f) return 0f;
            float a = SPEED * full;
            return Mathf.Max(hold, 0f) + Mathf.Log((CATCH * g + a) / a) / CATCH;
        }

        public void Reset(float cur) { value = cur; last = cur; hold = 0f; }
    }

}
