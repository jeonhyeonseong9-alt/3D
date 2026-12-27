using UnityEngine;

namespace Ptc
{
    /// Godot 판의 숫자를 그대로 옮겨 쓰기 위한 도우미.
    /// Godot(오른손, 앞 = -Z) → Unity(왼손, 앞 = +Z): 위치는 z 부호만 바꾸고,
    /// 회전(라디안, YXZ 순서)은 x·y 부호를 바꾸고 z는 그대로 둡니다. 두 엔진 모두 Y·X·Z 순서라 그대로 대응됩니다.
    public static class G
    {
        public static Vector3 P(float x, float y, float z) => new Vector3(x, y, -z);
        public static Vector3 E(float x, float y, float z) => new Vector3(-x * Mathf.Rad2Deg, -y * Mathf.Rad2Deg, z * Mathf.Rad2Deg);
        public static Quaternion R(float x, float y, float z) => Quaternion.Euler(E(x, y, z));
        public static Quaternion R(Vector3 godotRad) => R(godotRad.x, godotRad.y, godotRad.z);

        public static Color C(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            return c;
        }

        public static Color A(Color c, float a) { c.a = a; return c; }

        /// 프레임 길이와 상관없이 일정하게 따라가는 보간 계수(Godot의 1 - exp(-rate * delta))
        public static float Damp(float rate, float dt) => 1f - Mathf.Exp(-rate * dt);

        public static float LerpAngle(float a, float b, float t)
        {
            float d = Mathf.Repeat(b - a + Mathf.PI, Mathf.PI * 2f) - Mathf.PI;
            return a + d * t;
        }

        public static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        /// Unity 좌표의 앞 방향(yaw 라디안, +Z 기준)
        public static Vector3 Fwd(float yaw) => new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
        public static float YawTo(Vector3 d) => Mathf.Atan2(d.x, d.z);

        public static Vector3 MoveToward(Vector3 a, Vector3 b, float step) => Vector3.MoveTowards(a, b, step);

        public static float EaseOutBack(float k)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f);
        }

        public static float EaseOutCubic(float k) => 1f - Mathf.Pow(1f - k, 3f);
        public static float EaseOutQuad(float k) => 1f - (1f - k) * (1f - k);
        public static float EaseInQuad(float k) => k * k;
        public static float Smooth(float k) => k * k * (3f - 2f * k);
        public static int Roll(Vector2Int r) => Random.Range(r.x, r.y + 1);
    }
}
