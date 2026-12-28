using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 판이 끝나도 남는 기록(기획서 「메타 진행」, 사용자 2026-12-28): 계열을 여는 퀘스트 · 계열 숙련도 · 고른 각인 · 들고 나갈 검.
    /// 시험용 출발과 봇이 뛴 판은 기록하지 않음(봇이 한 번이라도 켜진 실행에서는 저장도 안 함).
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class Progress
    {
        [System.Serializable] public class Count { public string id; public int n; }
        [System.Serializable] public class Mastery { public string id; public int xp; public List<string> engr = new List<string>(); }
        [System.Serializable]
        public class Data
        {
            public string sword = Lineage.BASIC;                    // 들고 있는 검
            public List<string> open = new List<string>();          // 퀘스트를 끝낸 계열
            public List<string> shown = new List<string>();         // 로비에서 열리는 장면을 본 계열
            public List<Count> counts = new List<Count>();
            public List<Mastery> mastery = new List<Mastery>();
        }

        public class Goal { public string id, name; public int need; }
        public class Quest { public string title, rarity; public Goal[] goals; }

        // 세는 것
        public const string PARRY = "parry", CHARGED = "charged", CLEAN = "clean", NOKTA = "nokta", SET = "set", RAMES = "rames";

        /// 흔한 순서: 메아리 → 태엽 → 유수검(사용자 2026-12-28)
        public static readonly Dictionary<string, Quest> QUESTS = new Dictionary<string, Quest>
        {
            { Lineage.ECHO, new Quest { title = "울리는 칼끝", rarity = "흔함", goals = new[] { new Goal { id = PARRY, name = "패링 성공", need = 80 } } } },
            { Lineage.CLOCK, new Quest { title = "기다릴 줄 아는 손", rarity = "희귀", goals = new[] { new Goal { id = CHARGED, name = "차징 패링 성공", need = 40 }, new Goal { id = NOKTA, name = "녹타 격파", need = 1 } } } },
            { Lineage.FLOW, new Quest { title = "젖지 않는 옷자락", rarity = "매우 희귀", goals = new[] { new Goal { id = CLEAN, name = "한 번도 맞지 않고 층 정리", need = 6 }, new Goal { id = SET, name = "세트 격파", need = 1 } } } },
        };

        /// 숙련도 레벨 1~4가 되는 데 필요한 누적 숙련도. 레벨마다 각인 하나를 고름(3개째에 공명)
        public static readonly int[] LEVELS = { 80, 220, 440, 760 };
        public const int XP_KILL = 1, XP_FLOOR = 10, XP_BOSS = 30, XP_LAST = 60;

        const string KEY = "ptc.progress";
        static Data _d;
        static bool noSave;
        public static int runXp;   // 이번 판에 얻은 숙련도(쓰러짐 창)
        static GameMain M => GameMain.I;

        public static Data D
        {
            get
            {
                if (_d != null) return _d;
                try { _d = JsonUtility.FromJson<Data>(PlayerPrefs.GetString(KEY, "")); } catch (System.Exception) { _d = null; }
                _d ??= new Data();
                if (!IsOpen(_d.sword)) _d.sword = Lineage.BASIC;
                return _d;
            }
        }

        /// 시험: 실제 저장을 건드리지 않고 빈 기록(또는 정한 기록)으로 바꿔 끼움
        public static void Sandbox(Data d = null) { noSave = true; _d = d ?? new Data(); }

        public static void Save()
        {
            if (M && M.botOn) noSave = true;
            if (noSave) return;
            PlayerPrefs.SetString(KEY, JsonUtility.ToJson(D));
            PlayerPrefs.Save();
        }

        public static bool IsOpen(string id) => id == Lineage.BASIC || System.Array.IndexOf(Lineage.ORDER, id) >= 0 && D.open.Contains(id);
        public static int OpenCount { get { int n = 1; foreach (var id in Lineage.ORDER) if (IsOpen(id)) n++; return n; } }

        // ───────── 퀘스트

        static Count Find(string id) { foreach (var c in D.counts) if (c.id == id) return c; var n = new Count { id = id }; D.counts.Add(n); return n; }
        public static int Of(string id) => Find(id).n;

        static bool Recording { get { if (M.botOn) noSave = true; return !M.testRun && M.state != "lobby"; } }

        /// 판에서 일어난 일을 하나 셈. 퀘스트가 끝나면 그 자리에서 알림
        public static void Add(string id, int n = 1)
        {
            if (!Recording) return;
            Find(id).n += n;
            foreach (var lin in Lineage.ORDER)
            {
                if (IsOpen(lin) || !QUESTS.TryGetValue(lin, out var q)) continue;
                bool ok = true;
                foreach (var g in q.goals) if (Of(g.id) < g.need) ok = false;
                if (!ok) continue;
                D.open.Add(lin); Save();
                var li = Lineage.LIST[lin];
                Note($"퀘스트 완료 · {li.name}", "마을에서 새 검을 들 수 있습니다", li.color);
                if (M.botOn) Debug.Log("PTC_PROGRESS open " + lin);
            }
        }

        // ───────── 숙련도

        public static Mastery Of(string lin, bool make) { foreach (var m in D.mastery) if (m.id == lin) return m; var n = new Mastery { id = lin }; if (make) D.mastery.Add(n); return n; }
        public static int Level(string lin) { int xp = Of(lin, false).xp, l = 0; foreach (var need in LEVELS) if (xp >= need) l++; return l; }
        public static List<string> Engr(string lin) => Of(lin, false).engr;
        /// 아직 고르지 않은 각인 수
        public static int Pending(string lin) => Lineage.Of(lin) == null ? 0 : Mathf.Max(Mathf.Min(Level(lin), Lineage.LIST[lin].engr.Length) - Engr(lin).Count, 0);

        /// 지금 든 계열로 싸운 만큼. 져도 남음
        public static void AddXp(int n)
        {
            if (M.lineage == null || !Recording) return;
            int was = Level(M.lineage);
            Of(M.lineage, true).xp += n; runXp += n;
            int now = Level(M.lineage);
            if (now == was) return;
            var li = Lineage.LIST[M.lineage];
            Note($"{li.name} 숙련도 {now}", "마을에서 각인 하나를 고를 수 있습니다", li.color);
            if (M.botOn) Debug.Log($"PTC_PROGRESS mastery {M.lineage} {now}");
        }

        public static void Learn(string lin, string engr)
        {
            var m = Of(lin, true);
            if (!m.engr.Contains(engr)) m.engr.Add(engr);
            Save();
        }

        /// 「방 정리!」 같은 알림과 겹치지 않게 조금 뒤에
        static void Note(string head, string sub, Color c) => Tw.Run(M, 0.01f, null, () => { M.hud.Banner(head, sub, c, 2.2f); Sfx.Play("bell", 1.2f, -3f); }, 1.9f, true);
    }
}
