using UnityEngine;

namespace Ptc
{
    /// 혈인 계열(기획서 「계열과 각인 · 혈인」).
    /// 기본 규칙: 플레이어가 주는 모든 공격 대미지(평타 · 강화 평타 · 회전베기 · 튕겨 낸 화살 · 되받아친 검기)의 32%(반올림)가
    ///   그 적에게 혈흔으로 쌓임. 강화 평타나 회전베기(각성 뒤에는 콤보 마무리 찌르기도)가 맞으면 혈흔이 터져 쌓인 대미지가 한 번에 들어가고, 그 공격의 대미지는 터진 뒤 새로 쌓임.
    ///   혈흔은 마지막으로 쌓인 때부터 5초 뒤 사라짐. 혈흔 · 잔혈 · 혈폭 대미지는 다시 쌓이지 않음.
    /// 각인: 깊은 상처(축적 +6%) · 피의 선(강화 평타 · 회전베기는 1.5배로 쌓임) · 잔혈(터지고 1.5초 뒤 그 10%가 한 번 더) · 응고(유지 5 → 8초).
    /// 공명 「혈폭」: 축적 +17%, 터질 때 반경 5m 안 다른 적도 그 절반을 받음(그 적의 혈흔은 안 터짐, 연쇄 없음).
    /// 하이퍼아머(보스 연출 등)로 막히는 순간에는 터지지 않고 혈흔을 그대로 둠.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class Blood
    {
        public static readonly Color COL = G.C("ff5a7a"), DARK = G.C("b0183c");
        public static readonly Color BAR = G.C("e8103c"), BAR_KILL = G.C("ffd3dc");   // 체력 막대의 혈흔 칸(터지면 쓰러뜨릴 만큼이면 옅은 분홍)
        public const float RATE = 0.32f, DEEP_RATE = 0.06f, RES_RATE = 0.17f, LINE_K = 1.5f;   // 다 합쳐 최대 55%(사용자 조정 2026-12-21, 예전 50 · 10 · 25)
        public const float DMG_K = 0.9f;   // 혈인의 모든 공격 대미지 배율(사용자 2026-12-27 「전체적으로 조금 줄여줘」). 혈흔은 깎은 체력으로 쌓이니 폭발도 같이 줄어듦
        public static bool NoFlinch;   // 이 공격은 적의 공격을 끊지 않음(혈인 콤보 3 · 4타)
        public static bool NoStack;    // 이 공격으로 터져도 피로 물든 스택을 안 셈
        public const float LIFE = 5f, CLOT_LIFE = 8f, REM_DELAY = 1.5f, REM_K = 0.1f, RES_R = 5f, RES_K = 0.5f;

        static GameMain M => GameMain.I;
        public static bool On => M != null && M.lineage == Lineage.BLOOD;
        public static float Rate => RATE + (M.HasEngr(Lineage.B_DEEP) ? DEEP_RATE : 0f) + (M.Resonance ? RES_RATE : 0f);
        public static float Life => M.HasEngr(Lineage.B_CLOT) ? CLOT_LIFE : LIFE;

        /// 플레이어 공격 한 번. heavy = 강화 평타 · 회전베기(피의 선 1.5배), spin = 먼저 혈흔을 터뜨리는 공격(강화 평타 · 회전베기 · 물기).
        /// 혈인이 아니면 그냥 대미지만.
        public static void Hit(Enemy e, int dmg, Vector3 dir, bool big, bool heavy = false, bool spin = false, bool flinch = true)
        {
            if (e == null || e.dead) return;
            if (Clock.Hold(e, dmg, dir, big)) return;   // 태엽 정지 중: 모았다가 풀릴 때 한 번에
            if (!On) { Echo.OnStrike(e, dir, heavy); if (!e.dead) e.TakeDamage(dmg, dir, big); return; }   // 메아리: 대형 적에게 새긴 울림이 먼저 터짐
            dmg = Mathf.Max(1, Mathf.RoundToInt(dmg * DMG_K));
            if (spin && e.blood > 0 && e.ArmorNow != "hyper") Burst(e, dir);
            if (e.dead) return;
            int hp0 = e.hp;
            NoFlinch = !flinch;
            e.TakeDamage(dmg, dir, big);
            NoFlinch = false;
            int dealt = hp0 - Mathf.Max(e.hp, 0);
            if (dealt <= 0 || e.dead) return;
            float k = Rate * (heavy && M.HasEngr(Lineage.B_LINE) ? LINE_K : 1f);
            int add = Mathf.RoundToInt(dealt * k);
            if (add <= 0) return;
            e.blood += add;
            e.bloodT = Life;
            LinFx.BloodDrip(e.AimPoint, heavy ? 4 : 2);   // 혈흔이 묻을 때 핏방울
            M.stats["blood_add"] += add;
        }

        /// 혈흔이 터짐: 쌓인 만큼 한 번에(진한 붉은 숫자). 혈폭이면 둘레 5m 다른 적에게 절반, 잔혈이면 1.5초 뒤 10%.
        static void Burst(Enemy e, Vector3 dir)
        {
            int amt = e.blood;
            e.blood = 0; e.bloodT = 0f;
            var at = e.AimPoint;
            Deal(e, amt, dir, 1.15f);
            M.stats["blood_burst"]++;
            M.stats["blood_dmg"] += amt;
            AddStack();   // 피로 물든: 혈흔이 터질 때마다 스택(한 번 휘두를 때 1개)
            LinFx.BloodSplat(at, 1.1f);   // 만화 핏방울 튀김 + 집중선 + 떨어지는 방울
            Fx.Burst(at, COL, 12, 5f, 0.07f, 0.4f, -10f);
            Sfx.Play("smash", 1.35f, -5f);
            if (M.Resonance)
            {
                int half = Mathf.Max(1, Mathf.RoundToInt(amt * RES_K));
                foreach (var o in M.enemies.ToArray())
                {
                    if (o == null || o == e || o.dead) continue;
                    if (G.Flat(o.transform.position - e.transform.position).magnitude > RES_R + o.radius) continue;
                    Deal(o, half, G.Flat(o.transform.position - e.transform.position), 0.85f);
                    M.stats["blood_res"]++;
                }
                Fx.Ring(e.transform.position + Vector3.up * 0.12f, COL, RES_R, true);   // 혈폭: 바닥 고리(바깥 = 범위)
            }
            if (M.HasEngr(Lineage.B_REM))
            {
                int rem = Mathf.Max(1, Mathf.RoundToInt(amt * REM_K));
                Tw.Run(M, 0.01f, null, () =>
                {
                    if (e == null || e.dead || !On) return;
                    Deal(e, rem, dir, 0.75f);
                    LinFx.BloodSplat(e.AimPoint, 0.6f);   // 잔혈: 작은 튀김
                    M.stats["blood_rem"]++;
                }, REM_DELAY);
            }
            if (M.botOn) Debug.Log($"PTC_BLOOD burst={amt} target={e.GetType().Name}{(e is BigFoe ? " boss" : "")}");
        }

        /// 혈흔 · 잔혈 · 혈폭 대미지: 다시 쌓이지 않음(Hit을 거치지 않음), 숫자는 진한 붉은색
        static void Deal(Enemy e, int dmg, Vector3 dir, float size)
        {
            Enemy.PopTint = COL; Enemy.PopSize = size;
            try { e.TakeDamage(dmg, dir, false); }
            finally { Enemy.PopTint = null; Enemy.PopSize = 0f; }
        }

        /// 혈흔 유지 시간(마지막으로 쌓인 때부터)
        public static void Update(float dt)
        {
            if (!On) return;
            UpdateCombo(dt);
            foreach (var e in M.enemies)
            {
                if (e == null || e.blood <= 0) continue;
                e.bloodT -= dt;
                if (Random.value < dt * (1.5f + e.blood * 0.08f)) LinFx.BloodDrip(e.AimPoint + Vector3.down * 0.2f, 1);   // 혈흔이 남은 적에게서 가끔 방울
                if (e.bloodT <= 0f) { e.blood = 0; e.bloodT = 0f; }
            }
        }
    }
}
