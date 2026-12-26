using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 2스테이지의 큰 적 둘: 정예 세트(검은 자칼 권투가) · 보스 라메스(고양이 파라오). 앞 = +z. 크기는 부르는 쪽에서 곱함.
    public static partial class EnemyModels
    {
        public class GodParts : SandParts
        {
            public Limb FR, FL; public readonly List<Limb> limbs = new List<Limb>(); public Transform ring, gR, gL, cR, cL, sword, cape;
            public readonly List<Transform> blades = new List<Transform>(), wings = new List<Transform>();
        }


        static Limb Foot(Transform g, float s, Vector3 hip, Vector3 rest, float r, Color leg, Color shoe, bool band)
        {
            var l = MakeLimb(g, s, hip, rest, r, leg); Ball(l.t, r * 1.45f, r * 0.95f, r * 2.1f, shoe, V(0, 0, r * 0.5f)); if (band) Ring(l.t, r * 1.0f, r * 1.42f, E_GOLD, V(0, r * 1.35f, -r * 0.2f), Quaternion.identity); return l;
        }

    }
}
