using UnityEngine;

namespace Ptc
{
    /// 공격 궤도 예고 표시(Godot 판 telegraph.gd).
    /// - Laser: 화살이 날아갈 직선을 레이저 포인터처럼(벽에 닿는 곳까지) + 끝점
    /// - Lane : 바닥의 반투명 띠(검기가 지나갈 길). 안쪽 띠가 차오르면 발사.
    /// - Circle: 바닥 원(보스 단검비가 떨어질 자리). 안쪽 원이 차오르면 떨어짐.
    public class Telegraph : MonoBehaviour
    {
        public enum Kind { Laser, Lane, Circle }
        Kind kind;
        Color color;
        Transform bodyT;
        Material sig;
        bool gone;

        public static Telegraph Make(Kind k, Color c)
        {
            var g = new GameObject("telegraph_" + k);
            var t = g.AddComponent<Telegraph>();
            t.kind = k; t.color = c;
            t.Init();
            return t;
        }

        /// 판 하나에 잉크 테두리 · 점무늬 · 차오름을 모두 그림(Ptc/Signal)
        void Sig(Vector3 pos, Quaternion rot, float w, float l, float fill, float a)
        {
            gameObject.SetActive(true);
            bodyT.SetPositionAndRotation(pos, rot);
            bodyT.localScale = new Vector3(w * 0.5f, 1f, l * 0.5f);
            sig.SetVector("_Size", new Vector4(w, l, 0, 0)); sig.SetFloat("_Fill", fill); sig.SetFloat("_A", a);
        }

        void Init()
        {
            sig = new Material(Toon.SignalShader);
            sig.SetColor("_Col", color); sig.SetFloat("_Kind", kind == Kind.Lane ? 0f : kind == Kind.Circle ? 1f : 2f);
            bodyT = Toon.AddMat(transform, CartoonFx.Plane, sig, Vector3.zero, false).transform;
            gameObject.SetActive(false);   // 처음 위치가 정해질 때까지 숨김
        }

        /// from에서 dir로 maxd까지(벽에 막히면 거기까지). a = 밝기(0~1).
        public void Laser(Vector3 from, Vector3 dir, float maxd, float a)
        {
            if (gone) return;
            var d = dir.normalized;
            float l = GameMain.I.RayLen(from, d, maxd);
            var cam = Camera.main;
            Sig(from + d * l * 0.5f, Quaternion.LookRotation(d, cam ? cam.transform.position - (from + d * Mathf.Min(l, 4f)) : Vector3.up), 0.13f, l, 0f, a);
        }

        /// 바닥 띠: from에서 dir로 길이 l, 폭 w. fill = 발사까지 진행도(0~1), a = 밝기.
        public void Lane(Vector3 from, Vector3 dir, float l, float w, float fill, float a)
        {
            if (gone) return;
            var d = G.Flat(dir).normalized;
            Sig(new Vector3(from.x, 0.05f, from.z) + d * l * 0.5f, Quaternion.LookRotation(d, Vector3.up), w, l, fill, a);
        }

        /// 바닥 원: 반지름 r. fill = 떨어지기까지 진행도(0~1).
        public void Circle(Vector3 center, float r, float fill, float a)
        {
            if (gone) return;
            Sig(new Vector3(center.x, 0.05f, center.z), Quaternion.identity, r * 2f, r * 2f, fill, a);
        }

        /// 사라짐(흐려지지 않고 짧게 남았다 꺼짐)
        public void Vanish(float dur = 0.15f)
        {
            if (gone) return;
            gone = true;
            Destroy(gameObject, dur * 0.4f);
        }

        void OnDestroy() { if (sig) Destroy(sig); }
    }
}
