using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 유물 5종(Godot 판 relics.gd). 스테이지의 1·3·5층 상자에서 카드 3장 중 하나를 골라 얻고,
    /// 인벤토리에 보관하다가 검의 장착 칸에 끼워야 효과가 납니다.
    /// - 발동 유물(active): 무언가를 하면 효과가 터짐. 최대 2개 장착.
    /// - 지속 유물(passive): 끼워 두는 동안 늘 효과가 있음. 최대 2개 장착.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class Relics
    {
        public class Info { public string name, type, desc, icon; public Color color; }

        public static readonly string[] ORDER = { "bell", "pocket_watch", "crit_shield", "black_heart", "crystal" };
        public static readonly Dictionary<string, int> TYPE_MAX = new Dictionary<string, int> { { "active", 2 }, { "passive", 2 } };
        public static readonly Dictionary<string, string> TYPE_NAME = new Dictionary<string, string> { { "active", "발동" }, { "passive", "지속" } };
        public static readonly Dictionary<string, Color> TYPE_COL = new Dictionary<string, Color> { { "active", G.C("ff9a4a") }, { "passive", G.C("6ad1ff") } };

        public static readonly Vector2Int BELL_DMG = new Vector2Int(8, 12);
        public const float BELL_R = 4.2f;
        public const int WATCH_NEED = 5;
        public const float WATCH_R = 10f, WATCH_STUN = 3f, SHARD_REGEN = 10f;

        public static readonly Dictionary<string, Info> LIST = new Dictionary<string, Info>
        {
            { "bell", new Info { name = "고대의 종", type = "active", color = G.C("ffc93c"), icon = "relic_bell",
                desc = "패링에 성공하면 주변에 충격파(대미지 8~12)를 일으켜 적을 밀쳐냅니다." } },
            { "pocket_watch", new Info { name = "회중시계", type = "active", color = G.C("4fd8ff"), icon = "relic_watch",
                desc = "차징 패링을 5번 성공하면 준비됩니다. E 키를 누르면 넓은 범위의 적들을 3초 동안 어질어질하게 만듭니다." } },
            { "crit_shield", new Info { name = "회심의 방패", type = "active", color = G.C("ff6a4a"), icon = "relic_shield",
                desc = "차징 패링으로 노란 빛 강공격도 패링할 수 있습니다. (고블린 회전베기 · 쌍칼 검기 튕겨내기 · 궁수 마법 화살 되받아치기)" } },
            { "black_heart", new Info { name = "검은 심장", type = "passive", color = G.C("b04dff"), icon = "relic_black_heart",
                desc = "패링 판정 시간이 절반으로 줄어드는 대신, 강화 평타와 회전베기의 대미지가 10씩 늘어납니다." } },
            { "crystal", new Info { name = "수정 파편", type = "passive", color = G.C("8affe0"), icon = "relic_crystal",
                desc = "공격(일반·강공격)을 한 번 막아 주는 방어막을 두릅니다. 방어막이 깨지고 10초가 지나면 다시 생깁니다." } },
        };

        static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();

        public static Color ColorOf(string id) => LIST[id].color;
        public static string NameOf(string id) => LIST[id].name;
        public static string TypeOf(string id) => LIST[id].type;

        public static Sprite Icon(string id) => UiKit.Icon(LIST[id].icon);

        public static int CountType(IList<string> equipped, string type)
        {
            int n = 0;
            foreach (var id in equipped) if (!string.IsNullOrEmpty(id) && TypeOf(id) == type) n++;
            return n;
        }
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
