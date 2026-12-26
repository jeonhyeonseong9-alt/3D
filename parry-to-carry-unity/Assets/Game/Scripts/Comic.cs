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

        /// 패링 성공: 맞부딪친 자리 조금 위에 기울어진 "PARRY!"가 쾅 박혔다가 옆으로 늘어나며 사라짐.
        /// small = 보스 난타처럼 연달아 막을 때(작고 짧게). 새 글자가 뜨면 앞 글자는 바로 지움.
        /// text = 다른 글(필살기를 받아 낸 「PARRY!!!」, 조금 더 오래). foe = 적이 받아쳤을 때(짙은 금색).
        public static void ParryText(Vector3 pos, bool charged, bool small = false, float scale = 1f, string text = null, bool foe = false)
        {
            if (_parryText) Destroy(_parryText.gameObject);
            var cam = Camera.main;
            string word = text ?? (charged ? "PARRY!!" : "PARRY!"); var l = Label3.Make(word, Color.white, 96);
            _parryText = l;
            l.transform.SetParent(I.transform, false);
            Vector3 up = cam ? cam.transform.up : Vector3.up, right = cam ? cam.transform.right : Vector3.right;
            float side = Random.value < 0.5f ? -1f : 1f;
            l.transform.position = pos + up * (small ? 0.6f : 0.85f) + right * 0.35f * side;

            var t = l.tmp;
            t.fontStyle = FontStyles.Italic;
            t.characterSpacing = -6f;
            t.enableVertexGradient = true;
            bool red = Blood.Awakened && !foe;   // 피로 물든 각성 뒤: 글자 전체가 빨강
            var bottom = foe ? G.C("e08a10") : red ? G.C("c4061f") : charged ? Player.SPIN_COL : PARRY_BOTTOM;
            var top = foe ? G.C("ffd65a") : red ? G.C("ff2f3a") : PARRY_TOP;
            t.colorGradient = new VertexGradient(top, top, bottom, bottom);
            t.outlineWidth = 0.28f;
            // 아래 오른쪽으로 밀린 진분홍 그림자 한 겹(만화 인쇄의 판 어긋남 느낌)
            var m = t.fontMaterial;
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor(ShaderUtilities.ID_UnderlayColor, foe ? G.C("6b3410") : red ? G.C("5c0718") : charged ? G.C("2f6bff") : PARRY_SHADOW);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 1f);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -1f);
            m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.7f);
            m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f);
            m.renderQueue = 4100;   // 패링 섬광(4000)보다 나중에 그려 하얗게 묻히지 않게

            float tilt = Random.Range(6f, 11f) * -side;
            t.transform.localRotation = Quaternion.Euler(0, 0, tilt);
            float S = scale * (small ? 1.05f : 1.6f) * (charged ? red ? 1.35f : 1.15f : 1f);
            if (red && charged && !small) RedParryBurst(l.transform.position, S, tilt, word);
            float hold = small ? 0.22f : text != null ? 0.75f : 0.42f;
            var tr = l.transform;
            var p0 = tr.position;
            // 벽에 붙어 카메라가 가까워지면 글자가 화면을 덮지 않게 그만큼 줄임
            float Fit() => cam ? Mathf.Clamp(Vector3.Dot(p0 - cam.transform.position, cam.transform.forward) / 5f, 0.2f, 1f) : 1f;
            tr.localScale = Vector3.one * S * 1.9f * Fit();
            // 시간 멈춤(히트스톱) · 슬로우 중에도 같은 빠르기로 움직이도록 실제 시간 기준
            Tw.Run(l, 0.08f, e => tr.localScale = Vector3.one * S * Fit() * Mathf.Lerp(1.9f, 1f, G.EaseOutCubic(e)), () =>
            {
                Tw.Run(l, hold, e =>
                {
                    tr.localScale = Vector3.one * S * Fit() * Mathf.Lerp(1f, 1.06f, e);
                    tr.position = p0 + up * 0.12f * e;
                }, () =>
                {
                    Tw.Run(l, 0.14f, e =>
                    {
                        tr.localScale = new Vector3(S * Mathf.Lerp(1.06f, 1.4f, e), S * Mathf.Lerp(1.06f, 0.15f, G.EaseInQuad(e)), S) * Fit();
                        l.Alpha = 1f - e;
                        m.SetColor(ShaderUtilities.ID_UnderlayColor, G.A(m.GetColor(ShaderUtilities.ID_UnderlayColor), 1f - e));
                    }, () => Destroy(l.gameObject), 0f, true);
                }, 0f, true);
            }, 0f, true);
        }

        /// 의성어가 「PARRY!」를 대신할 때: 글자를 지우고 그 자리를 돌려줌(없으면 fallback)
        public static Vector3 TakeParry(Vector3 fallback)
        {
            if (!_parryText) return fallback;
            var at = _parryText.transform.position; Destroy(_parryText.gameObject); _parryText = null; return at;
        }

        /// 떠 있는 「PARRY!」의 화면 자리(가운데 · 반 크기, 뷰포트 0~1). 없으면 false.
        public static bool ParryScreen(Camera cam, out Vector2 center, out Vector2 half)
        {
            center = half = Vector2.zero;
            if (!_parryText) return false;
            var t = _parryText.transform;
            center = cam.WorldToViewportPoint(t.position);
            float z = Mathf.Max(cam.WorldToViewportPoint(t.position).z, 1f), vh = 2f * z * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            half = new Vector2(1.35f / cam.aspect, 0.56f) * (Mathf.Min(t.localScale.x, 2f) / vh);
            return true;
        }

        /// 각성 뒤 차징 패링: 글자 뒤로 핏빛 큰 별 · 집중선 · 참격선이 터지고, 붉은 글자 잔상이 크게 번져 나감
        static void RedParryBurst(Vector3 pos, float S, float tilt, string word)
        {
            CartoonFx.Star(pos, 2.5f, 0.5f, 14, Color.white, Color.red, Color.red, 0);
            CartoonFx.Focus(pos, 4.4f, 0.42f);
            LinFx.RazorCuts(pos, 3, 3.2f, true);
            LinFx.BloodDrip(pos, 12);
            for (int i = 0; i < 2; i++)
            {
                var g = Label3.Make(word, G.C(i == 0 ? "ff2f3a" : "8a0f2c"), 96);
                g.transform.SetParent(I.transform, false);
                g.transform.position = pos;
                g.tmp.fontStyle = FontStyles.Italic; g.tmp.characterSpacing = -6f;
                g.tmp.fontMaterial.renderQueue = 4090 - i;
                g.tmp.transform.localRotation = Quaternion.Euler(0, 0, tilt);
                float to = 1.55f + 0.5f * i;
                g.Alpha = 0f;
                Tw.Run(g, 0.34f, e => { g.transform.localScale = Vector3.one * S * Mathf.Lerp(1f, to, G.EaseOutCubic(e)); g.Alpha = 0.6f * (1f - e); }, () => Destroy(g.gameObject), 0.05f + 0.05f * i, true);
            }
        }

        /// 만화 집중선: 바깥에서 가운데로 뾰족하게 모이는 선(CartoonFx). 한 가지 색.
        public static void ImpactLines(Vector3 pos, Color c, float radius = 2.6f) => CartoonFx.Lines(pos, radius * 1.15f, c);
    }
}
