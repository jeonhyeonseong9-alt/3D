using System.Collections;
using UnityEngine;

namespace Ptc
{
    /// 태양신의 결투(체력 15% 이하에서 한 번, T-010): 장벽 안에서 빨강 5타 → 빨강 7타(패링하면 저절로 반격이 오감) → 파랑 버티기 3초 → 마지막 빨강 한 번.
    /// 도중에 놓쳐도 이어지고, 마지막만 성공하면 됨. 마지막을 놓치면 하트 2칸을 잃고 멀리 밀려난 뒤 평소 싸움으로 돌아감(다시 나오지 않음).
    public partial class RamesBoss
    {
        const float RING_R = 7.5f, HOLD = 3f, READY = 1f;
        Vector3 duelC;

        protected override IEnumerator Final()
        {
            var p = M.player; Dark(0.75f); M.hud.Banner("태양신의 결투", "", GOLD, 1.8f); if (M.botOn) Debug.Log("PTC_DUEL start");
            // 1. 대검을 꽂고 장벽. 칼날 열둘이 대검으로 모임
            yield return Approach(4.5f, 0.8f, 8f); leanRate = 9f; leanTo = Wind("plant"); yield return Rest(0.4f, 8f, null, "scene"); leanRate = 26f; leanTo = Swing("plant"); duelC = (transform.position + p.transform.position) * 0.5f; Sfx.Play("smash", 0.5f); M.AddShake(0.8f); CartoonFx.FoeCrack(transform.position + Fwd, 4f, 2f); var wall = Barrier(duelC); bladeTo = 0f;
            for (float tt = 0f; tt < 1f; tt += dtA) { float u = Mathf.Clamp01(tt / 0.6f); wall.localScale = new Vector3(1f, u, 1f); if (tt % 0.09f < dtA) { Fx.Converge(mo.tip.position + Vector3.up * 1.5f, GOLD, 2.4f); Sfx.Play("shing", 0.9f + tt, -12f); } FaceTo(p.transform.position, dtA, 6f); Keep(); Move(Vector3.zero); yield return null; }
            swordTo = 1.25f;
            // 2. 첫 연타 5
            var a = new[] { "right", "left", "up", "diag", "down" }; var gap = new[] { 1.15f, 0.82f, 0.74f, 0.66f, 0.64f };
            for (int i = 0; i < 5; i++) { yield return Cut("duelA" + (i + 1), a[i], gap[i], i == 0 ? 0.36f : 0.2f); Keep(); }
            Part(9f); yield return Rest(0.35f, 8f, null, "scene");
            // 3. 둘째 연타 7(넷 · 한 박 쉬고 · 셋)
            var b = new[] { "left", "right", "diag", "left", "up", "right", "down" };
            for (int i = 0; i < 7; i++) { yield return Cut("duelB" + (i + 1), b[i], i == 0 ? 1.05f : i == 4 ? 0.95f : 0.64f, i == 0 ? 0.36f : 0.2f); if (hitOk && i < 6) Riposte(0.13f); Keep(); }
            Part(9f); yield return Rest(0.3f, 8f, null, "scene");
            // 4. 파랑: 기를 모을 1초 + 검을 맞대는 3초
            M.blueOn = true; M.blueIn = READY + HOLD; kind = "blue"; far = true; FlashCue(AimPoint + Vector3.up * 1.6f, "blue"); M.hud.Banner("버텨라!", "파란 빛 = 우클릭(차징 패링)을 계속 누르고 있기", Color.Lerp(BLUE, Color.white, 0.2f), 1.8f); var mark = Sign(Telegraph.Kind.Circle, BLUE); leanRate = 9f; leanTo = Wind("diag"); int n = 0; bool lost = false;
            while (M.blueIn > 0f)
            {
                M.blueIn -= dtA; float left = M.blueIn; SetGlow("blue", 0.8f); mark.Circle(p.transform.position, 2.2f, Mathf.Clamp01(1f - left / (READY + HOLD)), 0.9f); FaceTo(p.transform.position, dtA, 14f); Move(left < HOLD + 0.3f ? RushV(Around(0f), 2.7f, 0.18f) : Vector3.zero); Keep();
                while (n < 30 && left < HOLD - n * 0.1f)
                {
                    n++; leanRate = 34f; leanTo = n % 2 == 0 ? Swing("right") : Swing("left"); var at = p.Chest - ToPlayer.normalized * 0.8f + Random.insideUnitSphere * 0.35f;
                    if (p.ChargeHeld || p.ChargedActive) { p.BlockBlue(transform.position); M.OnRainBlock(at, n, 30); } else if (p.Hurt(transform.position, 1, true)) lost = true;
                }
                yield return null;
            }
            bool held = M.BlueHit(transform.position, true); ClearSigns(); SetGlow("", 0f); far = false; if (M.botOn) Debug.Log($"PTC_BLUE {(held && !lost ? "ok" : "fail")}");
            Part(10f); RestPose(); yield return Rest(0.55f, 9f, null, "scene");
            // 5. 마지막 한 번
            swordTo = 2f; Sfx.Play("charge", 0.5f); yield return Cut("duelEnd", "down", 1.7f, 0.34f); bool win = hitOk; swordTo = 1f; Dark(0f); Fall(wall); if (M.botOn) Debug.Log($"PTC_DUEL {(win ? "win" : "lose")}"); Debug.Assert(finalDone);
            if (win)
            {
                M.Mono(0.4f); M.OnFinaleParry(p.Chest - ToPlayer.normalized * 0.8f); M.Hitstop(0.3f); CartoonFx.Focus(p.Chest, 7f, 0.6f); Fx.ParryText(p.Chest + Vector3.up * 0.4f, p.lastParryCharged, false, 1.5f, "PARRY!!!"); Shatter(p.Chest + Vector3.up * 1.2f - ToPlayer.normalized * 1.4f); p.spinReady = true; p.SetEmpowered(true); Direct(Random.Range(125, 141)); Dizzy(5f, 14f); yield break;
            }
            // 이미 맞았으면(하트 1) 하나 더, 피했으면 두 칸
            p.invuln = 0f; p.Hurt(transform.position, M.stats["hurt"] > hurtMark ? 1 : 2, true); var d = ToPlayer.normalized; Tw.Run(this, 0.3f, k => p.Nudge(d * 16f * (1f - k) * Time.deltaTime)); bladeTo = 1f; yield return Breath(1.6f);
        }
        int hurtMark;

        /// 서로 밀려나 떨어짐
        void Part(float v)
        {
            var d = ToPlayer.normalized; var p = M.player; knock = -d * v; Tw.Run(this, 0.22f, k => p.Nudge(d * v * (1f - k) * Time.deltaTime)); Fx.Ring(transform.position + d * 1.6f + Vector3.up * 1.2f, GOLD, 3.4f); Sfx.Play("clash", 0.7f, -3f); hurtMark = M.stats["hurt"];
        }

        /// 패링 뒤 저절로 나가는 반격을 라메스가 받아 냄(보이기만 함)
        void Riposte(float delay)
        {
            var at = (transform.position + M.player.transform.position) * 0.5f + Vector3.up * 1.3f; Tw.Run(this, 0.01f, null, () => { CartoonFx.Star(at, 1.3f, 0.22f, 8, Fx.C_WHITE, GOLD, GOLD_D, 0, 0f); Fx.Burst(at, GOLD, 8, 8f, 0.06f, 0.3f); Sfx.Play("clash", Random.Range(1.2f, 1.4f), -5f); }, delay);
        }

        /// 둥근 황금 장벽. 밖으로 못 나가게 살짝 안으로 밀어 줌
        Transform Barrier(Vector3 c)
        {
            var g = new GameObject("barrier").transform; props.Add(g); g.position = c; var pane = Toon.Unshaded(G.A(FIRE, 0.2f)); var line = Toon.Unshaded(G.C("ffb45c")); const int N = 24;   // 시야를 막지 않게 낮게, 노란 신호와 헷갈리지 않게 호박색
            for (int i = 0; i < N; i++) { var q = Quaternion.Euler(0, i * 360f / N, 0); var w = Toon.AddMat(g, Toon.Box(new Vector3(RING_R * 2f * Mathf.PI / N, 0.7f, 0.03f)), pane, q * new Vector3(0, 0.35f, RING_R), false); w.transform.localRotation = q; if (i % 2 == 0) { var b = Toon.Add(g, Toon.Cyl(0.02f, 0.1f, 1.1f, 4), G.C("f6bf3c"), q * new Vector3(0, 0.55f, RING_R)); b.transform.localRotation = q; } }
            for (int i = 0; i < 2; i++) Toon.AddMat(g, Toon.Torus(RING_R - 0.05f, RING_R + 0.05f, 72, 6), line, Vector3.up * (0.05f + i * 0.66f), false); g.localScale = new Vector3(1f, 0f, 1f); return g;
        }
        void Keep()
        {
            var p = M.player; var o = G.Flat(p.transform.position - duelC); if (o.magnitude > RING_R - 0.6f) p.Nudge(-o.normalized * (o.magnitude - RING_R + 0.6f)); var q = G.Flat(transform.position - duelC); if (q.magnitude > RING_R - 0.8f) knock -= q.normalized * 2f;
        }
        void Fall(Transform w) { props.Remove(w); if (w) Tw.Run(this, 0.4f, k => { if (w) w.localScale = new Vector3(1f, 1f - k, 1f); }, () => { if (w) Destroy(w.gameObject); }); }
    }
}
