using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 계열 · 각인 · 공명(기획서 「계열과 각인」).
    /// 판을 시작할 때 계열 4개 중 하나를 고르면 그 계열의 기본 규칙이 켜짐. 1-1~2-5(보스 층 제외) 상자는 35% 확률로
    /// 회복 물약 대신 그 계열의 각인 카드 3장 중 1장. 각인 3개를 모으면 공명이 열림. 쓰러지면 계열 · 각인 모두 잃음.
    /// 지금 들어간 계열: 메아리(T-008 1차). 나머지 셋은 카드만 보이고 고를 수 없음(준비 중).
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class Lineage
    {
        public class Info { public string name, glyph, role, rule, resonance, resName; public Color color; public string[] engr; public bool ready; }
        public class Engr { public string name, desc; }

        public const string ECHO = "echo", BLOOD = "blood", CLOCK = "clock", FLOW = "flow";
        public static readonly string[] ORDER = { ECHO, BLOOD, CLOCK, FLOW };

        // 메아리 각인
        public const string E_FAN = "echo_fan", E_QUAKE = "echo_quake", E_PULL = "echo_pull", E_WIDE = "echo_wide";
        public const int ENGR_PER = 4, RES_NEED = 3;

        public static readonly Dictionary<string, Info> LIST = new Dictionary<string, Info>
        {
            { ECHO, new Info { name = "메아리", glyph = "메", color = G.C("6ad1ff"), ready = true, role = "빠른 잡몹 처리, 넓은 히트박스",
                rule = "강화 평타가 앞으로 관통 검기를 날리고, 회전베기가 끝나면 둘레에 충격파가 퍼져 적을 밀쳐냅니다.",
                resName = "공명파", resonance = "패링 3번마다 큰 충격파가 터져 적의 공격 준비를 끊습니다. 3번째가 차징 패링이면 사방 8갈래 검기가 더해집니다.",
                engr = new[] { E_FAN, E_QUAKE, E_PULL, E_WIDE } } },
            { BLOOD, new Info { name = "혈인", glyph = "혈", color = G.C("ff5a7a"), role = "한 번에 강한 대미지, 보스에 강함",
                rule = "주는 대미지의 일부가 혈흔으로 쌓이고, 회전베기로 한 번에 터뜨립니다.", resName = "혈폭", resonance = "", engr = new string[0] } },
            { CLOCK, new Info { name = "태엽", glyph = "태", color = G.C("ffd84a"), role = "안전하고 신중한 플레이, 조건부 빠른 평타",
                rule = "차징 패링을 모아 E로 시간을 멈추고, 회피 직후 빠른 3연타를 씁니다.", resName = "역행", resonance = "", engr = new string[0] } },
            { FLOW, new Info { name = "유수검", glyph = "유", color = G.C("5ee0b0"), role = "회피와 유수공격을 끊김 없이 잇는 플레이",
                rule = "회피로 패링하고, 유수공격과 회피를 번갈아 이어 갑니다.", resName = "수룡", resonance = "", engr = new string[0] } },
        };

        public static readonly Dictionary<string, Engr> ENGR = new Dictionary<string, Engr>
        {
            { E_FAN, new Engr { name = "울림 검기", desc = "강화 평타의 관통 검기가 부채꼴로 3개 날아갑니다. 한 적은 한 번에 검기 1개만 맞습니다." } },
            { E_QUAKE, new Engr { name = "진동", desc = "회전베기 충격파가 더 세지고(7~9 → 12~15), 맞은 적이 0.5초 휘청입니다." } },
            { E_PULL, new Engr { name = "끌림", desc = "차징 패링을 쥐고 있는 동안 8m 안의 적을 계속 끌어옵니다. 보스는 끌려오지 않습니다." } },
            { E_WIDE, new Engr { name = "넓은 파문", desc = "메아리의 충격파 · 검기 범위가 25% 넓어집니다(공명파 10m → 12.5m)." } },
        };

        public const string HEAL_CARD = "heal";

        public static Info Of(string id) => id != null && LIST.TryGetValue(id, out var i) ? i : null;
        public static string NameOf(string id) => Of(id)?.name ?? "";
        public static Color ColorOf(string id) => Of(id)?.color ?? Color.white;
    }
}
