using TMPro;
using UnityEngine;

namespace Ptc
{
    /// 테두리 글자: 이 글자는 잉크만 맡고, 같은 글을 테두리 없이 한 번 더 위에 얹음.
    /// 한 겹으로 그리면 다음 글자의 테두리가 앞 글자의 오른쪽 획을 덮어 「아」가 「이」로 보임.
    public class InkText : MonoBehaviour
    {
        TextMeshProUGUI ink, face;

        public static void Add(TextMeshProUGUI ink)
        {
            var g = new GameObject("face", typeof(RectTransform));
            g.transform.SetParent(ink.transform, false);
            var k = ink.gameObject.AddComponent<InkText>();
            k.ink = ink;
            k.face = g.AddComponent<TextMeshProUGUI>();
            k.face.font = ink.font; k.face.raycastTarget = false;
            UiArt.Fill(k.face);
            k.Sync();
        }

        void OnEnable() { if (face) Sync(); }
        void LateUpdate() => Sync();

        void Sync()
        {
            if (face.fontSize != ink.fontSize) face.fontSize = ink.fontSize;
            if (face.alignment != ink.alignment) face.alignment = ink.alignment;
            if (face.textWrappingMode != ink.textWrappingMode) face.textWrappingMode = ink.textWrappingMode;
            if (face.color != ink.color) face.color = ink.color;
            if (!ReferenceEquals(face.text, ink.text) && face.text != ink.text) face.text = ink.text;
        }
    }
}
