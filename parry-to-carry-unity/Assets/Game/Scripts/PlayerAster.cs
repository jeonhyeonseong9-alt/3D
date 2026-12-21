using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 용사 모델(Aster, 사용자 Blender 「용사5」)로 플레이어 몸 · 검을 만듦. 모델을 못 읽으면 예전 도형 몸으로.
    /// 걷기: 다리 두 쪽을 엉덩이(치마 속)에서 흔듦. 망토는 어깨에서 펄럭임. 오른손 · 검은 휘두르는 마디(swing)에 붙음.
    public partial class Player
    {
        public static bool UseAster = true;
        bool aster;
        Dictionary<string, List<Material>> asterMats;
        Material bladeEdgeMat;
        Color bladeBase = BLADE, edgeBase = BLADE;
        /// 몸 크기(사용자 조정 2026-12-21): 가로 · 앞뒤 +4%, 키 +10%. 판정 · 충돌 크기는 그대로.
        static Vector3 BODY_SCALE = new Vector3(1.04f, 1.1f, 1.04f);   // readonly 금지(AutoStaticsCleanup 생성기)
        const float ASTER_BLADE_LEN = 1.9f, ASTER_BLADE_W = 1.35f;   // 모델 칼날을 게임 대검 길이(약 1m)로 늘림

        float LegAmp => aster ? 0.42f : 0.7f;   // 잘라 낸 다리라 너무 크게 흔들면 이음매가 보임

        bool BuildAsterBody()
        {
            aster = UseAster && AsterModel.Load();
            if (!aster) return false;
            asterMats = new Dictionary<string, List<Material>>();
            AsterModel.Attach(vis, "body", Vector3.zero, asterMats);
            foreach (var (nm, sx) in new[] { ("legL", -1f), ("legR", 1f) })
            {
                var p = AsterModel.Get(nm);
                var leg = Toon.Node(vis, "leg", p.pivot).transform;
                AsterModel.Attach(leg, nm, Vector3.zero, asterMats);
                if (sx < 0) legL = leg; else legR = leg;
            }
            var cp = AsterModel.Get("cape");
            cape = Toon.Node(vis, "cape", cp.pivot).transform;
            capeR = AsterModel.Attach(cape, "cape", Vector3.zero, asterMats);
            headT = Toon.Node(vis, "head", AsterModel.Anchor("crown")).transform;
            tailL = Toon.Node(headT, "tail", Vector3.zero).transform;   // 모델은 머리카락이 몸과 한 덩어리 → 빈 마디
            tailR = Toon.Node(headT, "tail", Vector3.zero).transform;
            return true;
        }

        bool BuildAsterSword()
        {
            var hand = AsterModel.Get("hand");
            if (hand == null) return false;
            swing = Toon.Node(vis, "swing", G.P(0, 0.7f, 0)).transform;
            sword = Toon.Node(swing, "sword", hand.pivot - swing.localPosition).transform;   // 원점 = 오른손(손잡이)
            AsterModel.Attach(sword, "hand", Vector3.zero, asterMats);
            AsterModel.Attach(sword, "hilt", Vector3.zero, asterMats);
            bladeRoot = Toon.Node(sword, "blade", AsterModel.Get("blade").pivot).transform;   // 날밑. 혈인 피로 물든: 이 마디가 길어짐
            var shape = Toon.Node(bladeRoot, "bladeShape", Vector3.zero).transform;
            shape.localScale = new Vector3(ASTER_BLADE_W, ASTER_BLADE_LEN, ASTER_BLADE_W);
            var br = AsterModel.Attach(shape, "blade", Vector3.zero, null, 0.008f);
            bladeBase = AsterModel.ColorOf("steel");
            edgeBase = AsterModel.ColorOf("edge");
            bladeMat = Toon.Mat(bladeBase, true, 0f, 0.008f);
            bladeEdgeMat = Toon.Mat(edgeBase, true, 0f, 0.008f);
            var arr = br.sharedMaterials;
            for (int i = 0; i < arr.Length; i++) { Destroy(arr[i]); arr[i] = AsterModel.Get("blade").mats[i] == "edge" ? bladeEdgeMat : bladeMat; }
            br.sharedMaterials = arr;
            return true;
        }

        /// 4번째 피로 물든: 모델 망토를 붉게(밑단이 원래 찢어진 모양). on = false면 원래 색.
        void TintAsterCape(bool on)
        {
            if (!aster || !capeR) return;
            var names = AsterModel.Get("cape").mats;
            var arr = capeR.sharedMaterials;
            for (int i = 0; i < arr.Length && i < names.Length; i++)
                if (arr[i]) arr[i].SetColor("_BaseColor", on ? (names[i] == "trim" ? G.C("ff8fa3") : G.C("a8102c")) : AsterModel.ColorOf(names[i]));
        }

        /// 뿔 붙는 자리(머리 마디 기준)
        Vector3 HornPos(float sx) => aster ? new Vector3(0.19f * sx, -0.02f, -0.01f) : G.P(0.17f * sx, 0.33f, 0.02f);
    }
}
