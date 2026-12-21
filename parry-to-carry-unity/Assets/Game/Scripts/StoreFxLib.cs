using UnityEngine;

namespace Ptc
{
    /// 에셋 스토어 이펙트 프리팹 목록(Resources/StoreFxLib.asset). 빌드에서도 StoreFx가 프리팹을 찾게 함.
    /// 에셋 자체는 저장소에 없으므로(표준 EULA) 에셋을 안 받은 PC에서는 칸이 비고 → StoreFx가 원래 이펙트로 대신함.
    public class StoreFxLib : ScriptableObject
    {
        public string[] keys;
        public GameObject[] prefabs;
    }
}
