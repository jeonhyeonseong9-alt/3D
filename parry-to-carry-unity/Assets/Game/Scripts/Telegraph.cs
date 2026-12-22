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
        Transform bodyT, fillT, dotT;
        Material mat, fillMat, dotMat;
        bool gone;

        public static Telegraph Make(Kind k, Color c)
        {
            var g = new GameObject("telegraph_" + k);
            var t = g.AddComponent<Telegraph>();
            t.kind = k; t.color = c;
            t.Init();
            return t;
        }

        // ───────── 시안(Signals.Cartoon): 판 하나에 테두리 · 점무늬 · 차오름을 모두 그림
        bool toon;
        Material sig;
        void Sig(Vector3 pos, Quaternion rot, float w, float l, float fill, float a)
        {
            gameObject.SetActive(true);
            bodyT.SetPositionAndRotation(pos, rot);
            bodyT.localScale = new Vector3(w * 0.5f, 1f, l * 0.5f);
            sig.SetVector("_Size", new Vector4(w, l, 0, 0)); sig.SetFloat("_Fill", fill); sig.SetFloat("_A", a);
        }

        void Init()
        {
            toon = Signals.Cartoon;
            if (toon)
            {
                sig = new Material(Toon.SignalShader);
                sig.SetColor("_Col", color); sig.SetFloat("_Kind", kind == Kind.Lane ? 0f : kind == Kind.Circle ? 1f : 2f);
                bodyT = Toon.AddMat(transform, CartoonFx.Plane, sig, Vector3.zero, false).transform;
                gameObject.SetActive(false);
                return;
            }
            if (kind == Kind.Laser)
            {
                mat = Toon.Unshaded(color, Toon.Blend.Add);
                bodyT = Toon.AddMat(transform, Toon.Box(new Vector3(0.035f, 0.035f, 1f)), mat, Vector3.zero, false).transform;
                dotMat = Toon.Unshaded(color, Toon.Blend.Add);
                dotT = Toon.AddMat(transform, Toon.Sphere(0.09f, 10), dotMat, Vector3.zero, false).transform;
            }
            else
            {
                var mesh = kind == Kind.Lane ? Toon.Box(new Vector3(1f, 0.005f, 1f)) : Toon.Cyl(1f, 1f, 0.01f, 40);
                mat = Toon.Unshaded(G.A(color, 0.2f));
                fillMat = Toon.Unshaded(G.A(color, 0.3f));
                bodyT = Toon.AddMat(transform, mesh, mat, Vector3.zero, false).transform;
                fillT = Toon.AddMat(transform, mesh, fillMat, Vector3.zero, false).transform;
            }
            gameObject.SetActive(false);   // 처음 위치가 정해질 때까지 숨김
        }

        /// from에서 dir로 maxd까지(벽에 막히면 거기까지). a = 밝기(0~1).
        public void Laser(Vector3 from, Vector3 dir, float maxd, float a)
        {
            if (gone) return;
            gameObject.SetActive(true);
            var d = dir.normalized;
            float l = GameMain.I.RayLen(from, d, maxd);
            if (toon)
            {
                var cam = Camera.main;
                Sig(from + d * l * 0.5f, Quaternion.LookRotation(d, cam ? cam.transform.position - (from + d * Mathf.Min(l, 4f)) : Vector3.up), 0.13f, l, 0f, a);
                return;
            }
            bodyT.position = from + d * l * 0.5f;
            bodyT.rotation = Quaternion.LookRotation(d, Mathf.Abs(d.y) < 0.95f ? Vector3.up : Vector3.right);
            bodyT.localScale = new Vector3(1f, 1f, l);
            dotT.position = from + d * l;
            dotT.localScale = Vector3.one * (0.8f + a * 0.6f);
            mat.SetColor("_BaseColor", G.A(color, a));
            dotMat.SetColor("_BaseColor", G.A(color, Mathf.Min(a * 1.4f, 1f)));
        }

        /// 바닥 띠: from에서 dir로 길이 l, 폭 w. fill = 발사까지 진행도(0~1), a = 밝기.
        public void Lane(Vector3 from, Vector3 dir, float l, float w, float fill, float a)
        {
            if (gone) return;
            gameObject.SetActive(true);
            var d = G.Flat(dir).normalized;
            var f0 = new Vector3(from.x, 0.05f, from.z);
            var rot = Quaternion.LookRotation(d, Vector3.up);
            if (toon) { Sig(f0 + d * l * 0.5f, rot, w, l, fill, a); return; }
            bodyT.SetPositionAndRotation(f0 + d * l * 0.5f, rot);
            bodyT.localScale = new Vector3(w, 1f, l);
            float fl = Mathf.Max(l * fill, 0.01f);
            fillT.SetPositionAndRotation(f0 + d * fl * 0.5f + Vector3.up * 0.01f, rot);
            fillT.localScale = new Vector3(w * 0.86f, 1f, fl);
            mat.SetColor("_BaseColor", G.A(color, 0.07f + 0.08f * a));
            fillMat.SetColor("_BaseColor", G.A(color, 0.12f + 0.16f * a));
        }

        /// 바닥 원: 반지름 r. fill = 떨어지기까지 진행도(0~1).
        public void Circle(Vector3 center, float r, float fill, float a)
        {
            if (gone) return;
            gameObject.SetActive(true);
            var c = new Vector3(center.x, 0.05f, center.z);
            if (toon) { Sig(c, Quaternion.identity, r * 2f, r * 2f, fill, a); return; }
            bodyT.position = c; bodyT.localScale = new Vector3(r, 1f, r);
            float fr = Mathf.Max(r * fill, 0.01f);
            fillT.position = c + Vector3.up * 0.01f; fillT.localScale = new Vector3(fr, 1f, fr);
            mat.SetColor("_BaseColor", G.A(color, 0.16f + 0.14f * a));
            fillMat.SetColor("_BaseColor", G.A(color, 0.25f + 0.3f * a));
        }

        /// 흐려지며 사라짐
        public void Vanish(float dur = 0.15f)
        {
            if (gone) return;
            gone = true;
            if (toon) { Destroy(gameObject, dur * 0.4f); return; }
            var a0 = mat.GetColor("_BaseColor").a;
            var f0 = fillMat ? fillMat.GetColor("_BaseColor").a : 0f;
            var d0 = dotMat ? dotMat.GetColor("_BaseColor").a : 0f;
            Tw.Run(this, dur, k =>
            {
                mat.SetColor("_BaseColor", G.A(color, a0 * (1f - k)));
                if (fillMat) fillMat.SetColor("_BaseColor", G.A(color, f0 * (1f - k)));
                if (dotMat) dotMat.SetColor("_BaseColor", G.A(color, d0 * (1f - k)));
            }, () => Destroy(gameObject));
        }
    }
}
