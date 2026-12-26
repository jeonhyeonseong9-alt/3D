using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 라메스의 떨어지고 솟고 날아오는 칼날(몸은 EnemyModelsTitan)
    public static partial class EnemyModels
    {
        /// 짧은 황금 칼날 하나(등 뒤의 칼날 · 하늘에서 떨어지는 검 · 플레이어에게 넘어온 칼날). 칼끝 = +y
        public static void ShortBlade(Transform t, Material m = null)
        {
            var c = G.C("ffcf4a"); var r = Toon.AddMat(t, Get("rm_short", () => Loft(new[] { V(0, -0.06f, 0), V(0, -0.04f, 0), V(0, 0.3f, 0), V(0, 0.5f, 0) }, new[] { R(0.03f, 0.015f), R(0.075f, 0.028f), R(0.06f, 0.025f), R(0.003f, 0.003f) }, 4)), m ? m : Toon.Mat(c, true, 0.15f), Vector3.zero);
            var h = Toon.AddMat(t, Toon.Cyl(0.02f, 0.02f, 0.16f, 8), m ? m : Toon.Mat(E_TEAL), V(0, -0.13f, 0)); var gd = Toon.AddMat(t, Toon.Box(V(0.2f, 0.035f, 0.05f)), m ? m : Toon.Mat(E_GOLD), V(0, -0.055f, 0)); foreach (var x in new[] { r, h, gd }) x.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
