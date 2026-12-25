using UnityEngine;

namespace Ptc
{
    /// 혈인 「피로 물든」(E키, 기획서 rev 129).
    /// - 혈흔이 터질 때마다 스택 1개(최대 3). 한 번 휘두를 때 여러 적이 터져도 1개, 잔혈 · 혈폭은 안 셈.
    /// - 스택 3개면 E로 사용, 스택을 모두 씀. 그 판 동안 영구 강화:
    ///   쓸 때마다 평타류 사거리 +6%(8번째 +48%까지, 검도 그만큼 길어짐), 9번째부터는 쓸 때마다 모든 대미지 +1.
    /// - 한 번이라도 쓰면 플레이어 이펙트가 검붉은색(혈액으로 휘두르는 모양)으로 바뀜. 적의 빨간 신호는 그대로.
    /// - 쓸 때마다 하나씩 열림(사용자 2026-12-25, 예전에는 4번째에 한꺼번에):
    ///   1번째 평타 4타 콤보(휘두르기 · 휘두르기 · 돌려베기 · 찌르기), 2번째 강화 평타 = 폭 6m 가로 참격,
    ///   3번째 회전베기 = 5m 돌진 뱀파이어 물기(한 번에 2마리 이상 쓰러뜨리면 하트 반 칸 회복),
    ///   4번째 각성: 가시 돋은 검 · 뿔 · 찢어진 망토 + 콤보 마무리 찌르기도 혈흔을 터뜨림.
    public static partial class Blood
    {
        public const int STACK_MAX = 3, REACH_USES = 8, COMBO_USES = 1, CLEAVE_USES = 2, BITE_USES = 3, AWAKE_USES = 4;
        public const float REACH_STEP = 0.06f, COMBO_RESET = 2f;
        public const int BITE_HEAL_KILLS = 2;   // 물기 한 번에 이만큼 쓰러뜨리면 하트 반 칸(사용자 2026-12-23, 예전 5% 확률 1칸)
        public const float CLEAVE_W = 6f, CLEAVE_LEN = 9f, BITE_LEN = 5f;
        public static readonly Vector2Int DMG_SWING = new Vector2Int(8, 12), DMG_TURN = new Vector2Int(17, 23), DMG_THRUST = new Vector2Int(14, 44);
        public static readonly Vector2Int DMG_CLEAVE = new Vector2Int(19, 26), DMG_BITE = new Vector2Int(28, 36);
        // 검붉은 팔레트: 진한 와인 · 선홍 · 밝은 핏빛 · 옅은 핏빛 흰색 · 형광 분홍(화려한 강조)
        public static readonly Color WINE = G.C("5c0718"), CRIMSON = G.C("d4173f"), SCARLET = G.C("ff3b5c"), PALE = G.C("ffd9de"), HOT = G.C("ff5fa8");

        public static int stacks, uses, combo;
        static float comboT;
        static int stackFrame = -1;

        /// 한 번이라도 피로 물든을 씀(검붉은 이펙트)
        public static bool Stained => On && uses > 0;
        public static bool HasCombo => On && uses >= COMBO_USES;
        public static bool HasCleave => On && uses >= CLEAVE_USES;
        public static bool HasBite => On && uses >= BITE_USES;
        /// 4번째: 각성(겉모습 + 찌르기도 혈흔을 터뜨림)
        public static bool Awakened => On && uses >= AWAKE_USES;
        public static bool CanFrenzy => On && stacks >= STACK_MAX;
        public static float ReachMul => On ? 1f + REACH_STEP * Mathf.Min(uses, REACH_USES) : 1f;
        public static int BonusDmg => On ? Mathf.Max(0, uses - REACH_USES) : 0;

        /// 판을 새로 시작할 때
        public static void ResetRun() { stacks = 0; uses = 0; combo = 0; comboT = 0f; stackFrame = -1; }

        static void AddStack()
        {
            if (NoStack || Time.frameCount == stackFrame) return;   // 한 번 휘두를 때(같은 순간) 여러 적이 터져도 1개
            stackFrame = Time.frameCount;
            if (stacks >= STACK_MAX) return;
            stacks++;
            var p = M.player;
            LinFx.BloodDrip(p.transform.position + Vector3.up * 1.4f, 3);
            if (stacks == STACK_MAX) { Sfx.Play("pickup", 0.7f, -6f); Fx.Ring(p.transform.position + Vector3.up * 0.08f, CRIMSON, 1.6f, true); }
            if (M.botOn) Debug.Log($"PTC_BLOOD stack={stacks}");
        }

        /// E: 스택 3개를 써서 피로 물든
        public static bool UseFrenzy(Player p)
        {
            if (!CanFrenzy || p.hp <= 0) return false;
            stacks = 0;
            uses++;
            M.stats["blood_frenzy"]++;
            p.ApplyBloodLook(true);
            LinFx.Frenzy(p, uses == AWAKE_USES);
            // 쓸 때마다 GULP → SIGH → GRRR 차례로. 각성하는 4번째는 크게 으르렁.
            bool awake = uses == AWAKE_USES;
            var word = awake ? ComicWord.W.Grrr : ((uses - 1) % 3) switch { 0 => ComicWord.W.Gulp, 1 => ComicWord.W.Sigh, _ => ComicWord.W.Grrr };
            ComicWord.Say(word, p.transform.position + Vector3.up * (awake ? 2.5f : 2.2f), awake ? 1.45f : 1f);
            if (M.botOn) Debug.Log($"PTC_BLOOD frenzy uses={uses} reach={ReachMul:0.00} bonus={BonusDmg} awake={Awakened}");
            return true;
        }

        /// 평타 한 번(부가 능력 콤보): 이번 동작 번호(0 휘두르기 · 1 휘두르기 · 2 돌려베기 · 3 찌르기)를 주고 다음으로 넘김
        public static int NextCombo()
        {
            int step = comboT > 0f ? combo : 0;
            combo = (step + 1) % 4;
            comboT = COMBO_RESET;
            return step;
        }

        static void UpdateCombo(float dt)
        {
            if (comboT > 0f) { comboT -= dt; if (comboT <= 0f) combo = 0; }
        }

        /// 플레이어 이펙트 색: 피로 물든을 쓴 뒤면 검붉은색 계열로(밝은 색은 옅은 핏빛, 나머지는 밝기에 따라 와인 → 선홍)
        public static Color Tint(Color c)
        {
            if (!Stained) return c;
            float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            Color o = mx > 0.85f && mx - mn < 0.25f ? PALE : Color.Lerp(CRIMSON, SCARLET, Mathf.Clamp01((mx - 0.6f) * 2.5f));
            o.a = c.a;
            return o;
        }
    }
}
