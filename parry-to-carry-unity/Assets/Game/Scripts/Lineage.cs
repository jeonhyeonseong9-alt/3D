using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 계열 · 각인 · 공명(기획서 「계열과 각인」).
    /// 판을 시작할 때 계열 하나를(지금은 메아리 · 태엽 · 유수검, 혈인은 뺌) 고르면 그 계열의 기본 규칙이 켜짐. 1-1~2-5(보스 층 제외) 상자는 35% 확률로
    /// 회복 물약 대신 그 계열의 각인 카드 3장 중 1장. 각인 3개를 모으면 공명이 열림. 쓰러지면 계열 · 각인 모두 잃음.
    /// 계열마다 규칙은 따로: 메아리 Echo.cs · 혈인 Blood.cs / BloodFrenzy.cs · 태엽 Clock.cs · 유수검 Flow.cs.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class Lineage
    {
        public class Info { public string name, glyph, role, rule, resonance, resName; public Color color; public string[] engr; public bool ready; }
        public class Engr { public string name, desc; }

        public const string ECHO = "echo", BLOOD = "blood", CLOCK = "clock", FLOW = "flow";
        /// 출발 카드에 나오는 계열. 혈인은 밸런스가 애매해 뺌(사용자 2026-12-28). 다시 넣으려면 여기에 BLOOD만 더하면 카드 · 시험 설정이 함께 돌아옴.
        public static readonly string[] ORDER = { ECHO, CLOCK, FLOW };
        /// 출발 카드의 마지막 「기본 검」: 계열 없이 시작(GameMain.lineage = null). 카드 문양 · 봇 설정(botLineage)에만 쓰는 이름.
        public const string BASIC = "basic";

        // 메아리 각인
        public const string E_FAN = "echo_fan", E_QUAKE = "echo_quake", E_PULL = "echo_pull", E_WIDE = "echo_wide";
        // 혈인 각인
        public const string B_DEEP = "blood_deep", B_LINE = "blood_line", B_REM = "blood_rem", B_CLOT = "blood_clot";
        // 태엽 각인
        public const string C_REWIND = "clock_rewind", C_WOUND = "clock_wound", C_GUARD = "clock_guard", C_GEAR = "clock_gear";
        // 유수검 각인
        public const string F_LONG = "flow_long", F_SWELL = "flow_swell", F_WET = "flow_ripple", F_RAPID = "flow_rapid";
        public const int ENGR_PER = 4, RES_NEED = 3;

        public static readonly Dictionary<string, Info> LIST = new Dictionary<string, Info>
        {
            { ECHO, new Info { name = "메아리", glyph = "메", color = G.C("6ad1ff"), ready = true, role = "빠른 잡몹 처리, 넓은 히트박스",
                rule = "평타는 궤적이 한 번 더 터져 두 번 맞고, 강화 평타는 관통 검기를 날립니다. 회전베기가 끝날 때와 패링에 성공할 때마다 둘레에 충격파가 퍼집니다.",
                resName = "공명파", resonance = "패링 3번마다 큰 충격파가 터져 적의 공격 준비를 끊습니다. 3번째가 차징 패링이면 사방 8갈래 검기가 더해집니다.",
                engr = new[] { E_FAN, E_QUAKE, E_PULL, E_WIDE } } },
            { BLOOD, new Info { name = "혈인", glyph = "혈", color = G.C("ff5a7a"), role = "한 번에 강한 대미지, 보스에 강함",
                ready = true,
                rule = "주는 대미지의 32%가 혈흔으로 쌓이고, 강화 평타나 회전베기가 맞으면 한 번에 터집니다. 세 번 터뜨릴 때마다 피로 물들어 새 능력이 열립니다.",
                resName = "혈폭", resonance = "혈흔이 17% 더 쌓이고, 터질 때 둘레 5m 안 다른 적도 그 절반을 받습니다.",
                engr = new[] { B_DEEP, B_LINE, B_REM, B_CLOT } } },
            { CLOCK, new Info { name = "태엽", glyph = "태", color = G.C("ffd84a"), role = "안전하고 신중한 플레이", ready = true,
                rule = "패링하면 초침 단검이 모여 강화 평타 · 회전베기에 날아갑니다. 회전베기 1번에 2초씩 E로 시간을 멈추고, 그동안 벤 만큼 단검이 꽂힙니다.",
                resName = "역행", resonance = "정지가 2초 늘고, 쓰러질 피해를 받으면 3초 전 자리와 체력으로 되돌아가 2초 동안 시간이 멈춥니다. 스테이지마다 한 번.",
                engr = new[] { C_REWIND, C_WOUND, C_GUARD, C_GEAR } } },
            { FLOW, new Info { name = "유수검", glyph = "유", color = G.C("5ee0b0"), role = "회피와 공격을 잇는 플레이", ready = true,
                rule = "빨간 공격이 닿기 직전에 회피하면 받아 냅니다(회피는 1칸). 좌클릭 흘려베기와 회피를 번갈아 잇고, 파문 3개면 우클릭으로 파문찌르기.",
                resName = "수룡", resonance = "노란 강공격도 회피로 받아 냅니다. 성공하면 파문이 바로 3개가 되어 파문찌르기를 쓸 수 있습니다.",
                engr = new[] { F_LONG, F_SWELL, F_WET, F_RAPID } } },
        };

        public static readonly Dictionary<string, Engr> ENGR = new Dictionary<string, Engr>
        {
            { E_FAN, new Engr { name = "울림 검기", desc = "강화 평타의 관통 검기가 부채꼴로 3개 날아갑니다. 한 적은 한 번에 검기 1개만 맞습니다." } },
            { E_QUAKE, new Engr { name = "진동", desc = "회전베기 충격파 뒤 6초 동안 그 자리에 반경 8m 지진이 생겨 0.3초마다 5씩 입힙니다." } },
            { E_PULL, new Engr { name = "끌림", desc = "차징 패링을 다 모은 채 쥐고 있으면 8m 안 적을 내 둘레로 끌어 모읍니다. 끌려오는 적은 공격 준비가 취소됩니다. 보스는 끌려오지 않습니다." } },
            { E_WIDE, new Engr { name = "넓은 파문", desc = "메아리의 충격파 · 검기 범위가 25% 넓어집니다(공명파 10m → 12.5m)." } },
            { B_DEEP, new Engr { name = "깊은 상처", desc = "혈흔이 주는 대미지의 32% → 38%로 쌓입니다." } },
            { B_LINE, new Engr { name = "피의 선", desc = "강화 평타와 회전베기는 혈흔이 1.5배로 쌓입니다." } },
            { B_REM, new Engr { name = "잔혈", desc = "혈흔이 터지고 1.5초 뒤, 터진 대미지의 10%가 한 번 더 터집니다." } },
            { B_CLOT, new Engr { name = "응고", desc = "혈흔이 사라지기까지의 시간이 5초 → 8초로 늘어납니다." } },
            { C_REWIND, new Engr { name = "되감기", desc = "패링에 성공하면 강화 평타가, 차징 패링에 성공하면 회전베기가 2번 충전됩니다. 대미지는 그대로입니다." } },
            { C_WOUND, new Engr { name = "감긴 태엽", desc = "차징 패링을 다 모은 채 쥐고 있으면 1초마다 다음 회전베기 대미지가 4씩 오릅니다(최대 +12)." } },
            { C_GUARD, new Engr { name = "태엽 방어", desc = "차징을 다 모은 상태에서 맞으면 받는 피해가 1칸 줄고 차징이 풀립니다. 20초에 한 번." } },
            { C_GEAR, new Engr { name = "맞물린 톱니", desc = "정지 중 회피 뒤의 빠른 평타가 3번에서 4번으로 늘고, 마지막 타는 두 번 맞은 것으로 칩니다." } },
            { F_LONG, new Engr { name = "긴 물길", desc = "회피 거리가 20% 늘어납니다." } },
            { F_SWELL, new Engr { name = "불어나는 물", desc = "유수 상태에서 흘려베기를 맞힐 때마다 다음 흘려베기 대미지가 2씩 오릅니다(최대 +10). 유수가 끝나면 처음으로." } },
            { F_WET, new Engr { name = "잔물결", desc = "유수 상태에서 회피할 때 스친 적에게 7~9의 대미지를 줍니다." } },
            { F_RAPID, new Engr { name = "급류", desc = "이동 속도가 언제나 40% 빨라집니다." } },
        };

        public const string HEAL_CARD = "heal";

        public static Info Of(string id) => id != null && LIST.TryGetValue(id, out var i) ? i : null;
        public static string NameOf(string id) => Of(id)?.name ?? "";
        public static Color ColorOf(string id) => Of(id)?.color ?? Color.white;
    }
}
