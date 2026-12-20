using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 유물(기획서 기준 2종). 검에 끼우는 장비로, 보스를 쓰러뜨릴 때마다 1개를 얻고 장착 칸도 1칸씩 열림
    /// (시작 0칸 → 1스테이지 보스 후 1칸 → 2스테이지 보스 후 2칸). 1스테이지 보스에서 2개 중 1개를 고르고, 남은 1개는 2스테이지 보스에서.
    /// 유물이 2개, 칸도 최대 2칸이라 얻은 유물은 언제나 바로 빈 칸에 끼워짐(보관함 · 바꿔 끼우기가 필요 없음).
    /// 쓰러지면 모두 잃음.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class Relics
    {
        public class Info { public string name, type, desc, icon; public Color color; }

        public const string CRIT_SHIELD = "crit_shield", CRYSTAL = "crystal";
        public static readonly string[] ORDER = { CRIT_SHIELD, CRYSTAL };
        public const int MAX_SLOTS = 2;
        public const float SHARD_REGEN = 10f;
        public static readonly Dictionary<string, string> TYPE_NAME = new Dictionary<string, string> { { "active", "발동" }, { "passive", "지속" } };

        public static readonly Dictionary<string, Info> LIST = new Dictionary<string, Info>
        {
            { CRIT_SHIELD, new Info { name = "회심의 방패", type = "active", color = G.C("ff6a4a"), icon = "relic_shield",
                desc = "차징 패링으로 노란 강공격도 받아칩니다. (고블린 회전베기 · 쌍칼 검기 · 궁수 마법 화살 · 녹타 회전 베기)" } },
            { CRYSTAL, new Info { name = "수정 파편", type = "passive", color = G.C("8affe0"), icon = "relic_crystal",
                desc = "공격 한 번을 막는 방어막. 깨지면 10초 뒤 다시 생깁니다." } },
        };

        public static Color ColorOf(string id) => LIST[id].color;
        public static string NameOf(string id) => LIST[id].name;
        public static string TypeOf(string id) => LIST[id].type;
        public static Sprite Icon(string id) => UiKit.Icon(LIST[id].icon);
    }


    /// 다크소울식 '방금 잃은 체력' 흰 줄(Godot 판 hp_trail.gd). 시간은 실제 시간 기준.
    public class HpTrail
    {
        public const float HOLD = 0.4f, SPEED = 0.5f, CATCH = 3.5f;
        public float value = -1f, hold, full = 1f;
        float last = -1f;

        public HpTrail(float fullSize = 1f) { full = fullSize; }

        /// 매 프레임 현재 값을 넣으면 흰 줄 끝 위치를 돌려줌. dt = 실제 시간.
        public float Step(float cur, float realDt)
        {
            float dt = Mathf.Min(realDt, 0.1f);
            if (value < 0f || cur >= value) { value = cur; last = cur; hold = 0f; return value; }
            if (cur < last - 0.0001f) hold = HOLD;
            last = cur;
            if (hold > 0f) hold -= dt;
            else value = Mathf.MoveTowards(value, cur, (SPEED * full + CATCH * (value - cur)) * dt);
            return value;
        }

        public float TimeLeft(float cur)
        {
            float g = Mathf.Max(value - cur, 0f);
            if (g <= 0.0005f) return 0f;
            float a = SPEED * full;
            return Mathf.Max(hold, 0f) + Mathf.Log((CATCH * g + a) / a) / CATCH;
        }

        public void Reset(float cur) { value = cur; last = cur; hold = 0f; }
    }

}
