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

    /// 검 계열(기획서 「계열과 각인」). 지금은 시작 화면의 계열 카드에만 쓰입니다.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class SwordStyle
    {
        public class Info { public string name, glyph, role; public Color color; public string[] tags; public bool ready; }

        public static readonly string[] ORDER = { "basic", "echo", "blood", "clock", "flow" };
        public static readonly Dictionary<string, Info> LIST = new Dictionary<string, Info>
        {
            { "basic", new Info { name = "기본 검", glyph = "검", color = G.C("ffb04a"), role = "패링 · 차징 패링 · 회피의 기본기", tags = new[] { "패링하면 강화 평타", "차징 패링하면 회전베기" }, ready = true } },
            { "echo", new Info { name = "메아리", glyph = "메", color = G.C("6ad1ff"), role = "빠른 잡몹 처리, 넓은 히트박스", tags = new[] { "관통 검기", "충격파", "공명파" } } },
            { "blood", new Info { name = "혈인", glyph = "혈", color = G.C("ff5a7a"), role = "한 번에 강한 대미지, 보스에 강함", tags = new[] { "혈흔 쌓기", "회전베기로 터뜨리기", "혈폭" } } },
            { "clock", new Info { name = "태엽", glyph = "태", color = G.C("ffd84a"), role = "안전하고 신중한 플레이, 조건부 빠른 평타", tags = new[] { "E 시간 정지", "회피 뒤 빠른 3연타", "역행" } } },
            { "flow", new Info { name = "유수검", glyph = "유", color = G.C("5ee0b0"), role = "회피와 유수공격을 끊김 없이 잇는 플레이", tags = new[] { "회피패링", "[유수] 상태", "수룡" } } },
        };

        public static string NameOf(string id) => LIST.TryGetValue(id, out var i) ? i.name : "";
        public static Color ColorOf(string id) => LIST.TryGetValue(id, out var i) ? i.color : Color.white;
        public static bool IsReady(string id) => LIST.TryGetValue(id, out var i) && i.ready;
    }
}
