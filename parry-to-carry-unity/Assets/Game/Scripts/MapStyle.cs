using UnityEngine;

namespace Ptc
{
    /// 돔 궁전의 방 색과 무늬: 보라 · 파랑 계열로만. 바닥은 늘 중간 밝기(빨강 · 노랑 적 신호와 하얀 바람이 잘 보이게).
    public class MapStyle
    {
        public string id, name;
        public Color fA, fB, fC, fLine, moss; public float mossK, turn, row = 1.5f, wide = 1.95f;   // 바닥 판석
        public Color wA, wB, wC, wLine, cap, trim, accent, accent2;                                  // 벽 · 갓돌 · 기둥 · 포인트
        public int edge;   // 난간: 0 돌난간, 1 밧줄, 2 쇠사슬, 3 무너진 돌, 4 말뚝
        public Material floorMat, wallMat;

        static Color C(string h) => G.C(h);

        MapStyle Floor(string a, string b, string c, string line, float turnDeg = 0f, float rowH = 1.5f, float w = 1.95f)
        {
            fA = C(a); fB = C(b); fC = C(c); fLine = C(line); turn = turnDeg; row = rowH; wide = w; return this;
        }
        MapStyle Wall(string a, string b, string c, string line, string capC, string trimC)
        {
            wA = C(a); wB = C(b); wC = C(c); wLine = C(line); cap = C(capC); trim = C(trimC); return this;
        }
        MapStyle Point(string a, string b, int rail, string mossC = "7a8af2", float k = 0f)
        {
            accent = C(a); accent2 = C(b); edge = rail; moss = C(mossC); mossK = k; return this;
        }

        public static readonly string[] ROOMS = { "crypt", "crystal", "mushroom", "prison", "moon", "library", "throne" };

        /// 색은 파랑(225도) ~ 보라(285도) 사이에서만. 방마다 그 안에서 색조와 밝기만 달라짐
        public static MapStyle Get(string id)
        {
            var s = new MapStyle { id = id };
            switch (id)
            {
                case "crypt":
                    s.name = "왕실 묘실";
                    return s.Floor("8b8bd0", "8080c5", "7575ba", "4c4c94", 0f, 1.6f, 1.6f).Wall("a288df", "957bd3", "886fc6", "483987", "d9cdfb", "b9a9ef").Point("c79bff", "8fc4ff", 0);
                case "crystal":
                    s.name = "수정의 방";
                    return s.Floor("7a8acf", "6f7fc4", "6474b9", "44509a", 18f, 1.7f, 2.2f).Wall("7967e6", "6c5dda", "6152cd", "32298a", "c2beff", "9e95f6").Point("86d4ff", "b07dff", 3);
                case "mushroom":
                    s.name = "달빛 버섯 정원";
                    return s.Floor("8082cd", "7577c2", "6a6cb7", "484c98", 12f, 1.5f, 2f).Wall("a473de", "9767d2", "8a5cc6", "4d308b", "e3c7fb", "c39df1").Point("b86bff", "7fb8ff", 3, "9478ea", 0.5f);
                case "prison":
                    s.name = "푸른 감옥";
                    return s.Floor("7c89cc", "717ec1", "6673b6", "454f98", 0f, 1.35f, 1.6f).Wall("7c8ce2", "7181d6", "6676ca", "343e8e", "bfccfb", "a0b0f0").Point("6fa8ff", "b78bff", 2);
                case "moon":
                    s.name = "달의 회랑";
                    return s.Floor("7a82d0", "6f77c5", "646cba", "434a98", 0f, 1.3f, 2f).Wall("7c86e4", "717bd8", "666fcc", "33388e", "c4ccfe", "a0abf5").Point("9fc0ff", "b39bff", 0);
                case "library":
                    s.name = "별의 서재";
                    return s.Floor("8480cf", "7975c4", "6e6ab9", "484898", 45f, 1.4f, 1.4f).Wall("6e68df", "635ed3", "5954c7", "2e2a83", "c2c1fc", "9d9af0").Point("a9c4ff", "c48bff", 0);
                case "throne":
                    s.name = "알현실";
                    return s.Floor("8f87d3", "847cc8", "7971bd", "4e4898", 45f, 1.6f, 1.6f).Wall("b382eb", "a676df", "996bd3", "523390", "e9d5ff", "cbaff7").Point("d59bff", "86b8ff", 0);
                case "vault":
                    s.name = "보물방";
                    return s.Floor("827ed2", "7773c7", "6c68bc", "474494", 45f, 1.2f, 1.2f).Wall("ab79e7", "9e6edc", "9162d0", "4b318b", "e9dbff", "c8aef5").Point("b0c8ff", "8fd0ff", 0);
                case "prep":
                    s.name = "준비방";
                    return s.Floor("8088d2", "757dc7", "6a72bc", "464c98", 0f, 1.3f, 1.7f).Wall("9284e8", "8678dc", "7a6dd0", "3d378e", "dad5ff", "b6aff8").Point("8fb4ff", "c79bff", 0);
                case "arena":
                    s.name = "보스 투기장";
                    return s.Floor("7f80d1", "7475c6", "696abb", "444696", 0f, 1.7f, 2.2f).Wall("9c6de2", "9062d7", "8457cb", "432a88", "dac7ff", "b89bf3").Point("c98bff", "7fb4ff", 0);
                default:   // 다리 · 통로
                    s.name = "다리";
                    return s.Floor("8792d3", "7c87c8", "717cbd", "485298", 0f, 1.1f, 2.1f).Wall("8c92e6", "8186da", "767ace", "3b418d", "cacdfd", "a5aaf4").Point("8fb4ff", "c79bff", 0);
            }
        }

        public static Material Mat(int kind, Color a, Color b, Color c, Color line, Color moss, float mossK, float turnDeg, float row, float wide, Texture ctl, Vector4 rect)
        {
            var m = new Material(Toon.MapShader);
            m.SetFloat("_Kind", kind);
            m.SetColor("_A", a); m.SetColor("_B", b); m.SetColor("_C", c); m.SetColor("_Line", line);
            moss.a = mossK; m.SetColor("_Moss", moss);
            float t = turnDeg * Mathf.Deg2Rad;
            m.SetVector("_Turn", new Vector4(Mathf.Cos(t), Mathf.Sin(t), row, wide));
            if (ctl) { m.SetTexture("_Ctl", ctl); m.SetVector("_CtlRect", rect); }
            m.SetColor("_OutlineColor", Toon.OUTLINE);
            return m;
        }
    }
}
