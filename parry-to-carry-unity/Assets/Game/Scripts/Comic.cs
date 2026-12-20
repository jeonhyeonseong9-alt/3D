using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Ptc
{
    /// 만화 연출: 패링 순간 공간에 박히는 "PARRY!" 글자와 집중선.
    /// 글자 뒤 별 모양 배경 같은 스티커는 쓰지 않음(사용자 취향: UI는 차분하게).
    public partial class Fx
    {
        static readonly Color PARRY_TOP = Color.white, PARRY_BOTTOM = G.C("ffd84a"), PARRY_SHADOW = G.C("ff4f6d");
        static Label3 _parryText;
        static Mesh _lines;

        /// 패링 성공: 맞부딪친 자리 조금 위에 기울어진 "PARRY!"가 쾅 박혔다가 옆으로 늘어나며 사라짐.
        /// small = 보스 난타처럼 연달아 막을 때(작고 짧게). 새 글자가 뜨면 앞 글자는 바로 지움.
        public static void ParryText(Vector3 pos, bool charged, bool small = false)
        {
            if (_parryText) Destroy(_parryText.gameObject);
            var cam = Camera.main;
            var l = Label3.Make(charged ? "PARRY!!" : "PARRY!", Color.white, 96);
            _parryText = l;
            l.transform.SetParent(I.transform, false);
            Vector3 up = cam ? cam.transform.up : Vector3.up, right = cam ? cam.transform.right : Vector3.right;
            float side = Random.value < 0.5f ? -1f : 1f;
            l.transform.position = pos + up * (small ? 0.6f : 0.85f) + right * 0.35f * side;

            var t = l.tmp;
            t.fontStyle = FontStyles.Italic;
            t.characterSpacing = -6f;
            t.enableVertexGradient = true;
            var bottom = charged ? Player.SPIN_COL : PARRY_BOTTOM;
            t.colorGradient = new VertexGradient(PARRY_TOP, PARRY_TOP, bottom, bottom);
            t.outlineWidth = 0.28f;
            // 아래 오른쪽으로 밀린 진분홍 그림자 한 겹(만화 인쇄의 판 어긋남 느낌)
            var m = t.fontMaterial;
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor(ShaderUtilities.ID_UnderlayColor, charged ? G.C("2f6bff") : PARRY_SHADOW);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 1f);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -1f);
            m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.7f);
            m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f);
            m.renderQueue = 4100;   // 패링 섬광(4000)보다 나중에 그려 하얗게 묻히지 않게

            float tilt = Random.Range(6f, 11f) * -side;
            t.transform.localRotation = Quaternion.Euler(0, 0, tilt);
            float S = (small ? 1.05f : 1.6f) * (charged ? 1.15f : 1f);
            float hold = small ? 0.22f : 0.42f;
            var tr = l.transform;
            var p0 = tr.position;
            tr.localScale = Vector3.one * S * 1.9f;
            // 시간 멈춤(히트스톱) · 슬로우 중에도 같은 빠르기로 움직이도록 실제 시간 기준
            Tw.Run(l, 0.08f, e => tr.localScale = Vector3.one * S * Mathf.Lerp(1.9f, 1f, G.EaseOutCubic(e)), () =>
            {
                Tw.Run(l, hold, e =>
                {
                    tr.localScale = Vector3.one * S * Mathf.Lerp(1f, 1.06f, e);
                    tr.position = p0 + up * 0.12f * e;
                }, () =>
                {
                    Tw.Run(l, 0.14f, e =>
                    {
                        tr.localScale = new Vector3(S * Mathf.Lerp(1.06f, 1.4f, e), S * Mathf.Lerp(1.06f, 0.15f, G.EaseInQuad(e)), S);
                        l.Alpha = 1f - e;
                        m.SetColor(ShaderUtilities.ID_UnderlayColor, G.A(m.GetColor(ShaderUtilities.ID_UnderlayColor), 1f - e));
                    }, () => Destroy(l.gameObject), 0f, true);
                }, 0f, true);
            }, 0f, true);
        }

        /// 만화 집중선: 맞부딪친 자리에서 사방으로 가는 선이 화면을 향해 뻗었다가 가늘어지며 사라짐
        public static void ImpactLines(Vector3 pos, Color c, float radius = 2.6f)
        {
            var cam = Camera.main;
            var mat = Toon.Unshaded(c, Toon.Blend.Alpha, false);
            mat.renderQueue = 3990;
            var r = Toon.AddMat(I.transform, LinesMesh(), mat, pos, false);
            var t = r.transform;
            if (cam) t.rotation = cam.transform.rotation * Quaternion.Euler(0, 0, Random.Range(0f, 360f));
            Tw.Run(r, 0.2f, k =>
            {
                float e = G.EaseOutCubic(k);
                // 선이 밖으로 뻗어 나가며 옅어짐
                t.localScale = new Vector3(radius * Mathf.Lerp(0.55f, 1.15f, e), radius * Mathf.Lerp(0.55f, 1.15f, e), 1f);
                mat.SetColor("_BaseColor", G.A(c, c.a * (1f - G.EaseInQuad(k))));
            }, () => Destroy(r.gameObject), 0f, true);
        }

        /// 반지름 1 기준 쐐기 16개(안쪽 0.42~0.6에서 시작, 굵은 쪽이 안쪽). 한 번 만들어 계속 씀.
        static Mesh LinesMesh()
        {
            if (_lines) return _lines;
            var v = new List<Vector3>(); var tri = new List<int>();
            var rnd = new System.Random(7);
            int n = 16;
            for (int i = 0; i < n; i++)
            {
                float a = (i + (float)rnd.NextDouble() * 0.6f) / n * Mathf.PI * 2f;
                float r0 = 0.42f + (float)rnd.NextDouble() * 0.18f, r1 = 0.85f + (float)rnd.NextDouble() * 0.15f;
                float w = 0.025f + (float)rnd.NextDouble() * 0.025f;
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                var s = new Vector3(-d.y, d.x, 0f);
                int b = v.Count;
                v.Add(d * r0 + s * w); v.Add(d * r0 - s * w); v.Add(d * r1);
                tri.Add(b); tri.Add(b + 2); tri.Add(b + 1);
                tri.Add(b); tri.Add(b + 1); tri.Add(b + 2);   // 양면
            }
            _lines = new Mesh { name = "impactLines" };
            _lines.SetVertices(v); _lines.SetTriangles(tri, 0);
            _lines.RecalculateNormals(); _lines.RecalculateBounds();
            return _lines;
        }
    }
}
