#if PTC_BUILDTEST
using UnityEngine;

namespace Ptc
{
    /// 빌드 시험판 전용(PTC_BUILDTEST로 빌드할 때만 들어감): 봇이 보스방에서 혈인 → 태엽 → 유수검을 15초씩 돌림.
    static class BuildSelfTest
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            var lin = new[] { Lineage.BLOOD, Lineage.CLOCK, Lineage.FLOW };
            for (int i = 0; i < lin.Length; i++)
            {
                string id = lin[i];
                Tw.Run(null, 1.5f + 15f * i, null, () =>
                {
                    var m = GameMain.I;
                    m.pickEngr = 4; m.pickUses = 4; m.pickStacks = 3;
                    m.botLineage = id; m.botOn = true;
                    m.StartRun(6);
                }, 0f, true);
            }
        }
    }
}
#endif
