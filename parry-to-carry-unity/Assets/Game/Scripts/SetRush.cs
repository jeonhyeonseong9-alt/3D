using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 세트의 러쉬 「무한권」: 두 주먹을 크게 당겨 모은 뒤, 건틀릿 낀 팔 열네 개가 한꺼번에 쏟아짐. 그 속에서 몸집만 한 붉은 주먹 일곱 번만 진짜(넷 · 한 박 · 셋).
    /// 헛주먹은 보이기만 함. 하나하나가 어깨에서 뻗어 나와 플레이어 둘레의 고리에 꽂히고 곧바로 다른 자리에서 다시 나옴. 가운데는 비워 플레이어와 신호가 보이게 함.
    public partial class SetBoss
    {
        const int ARMS = 13; const float RUSH_R = 2.75f, RUSH_LEAD = 0.56f;   // 신호 → 타격. 다른 공격(0.5초)보다 조금 빠르고, 러쉬가 터지는 순간 신호도 같이 뜸(사용자 2026-12-27)
        class RushFist { public Transform t; public MeshRenderer[] rs; public float at, life; public Vector3 a, b; public float k; public int s; }
        EnemyModels.Baked arm, kingArm; bool armBare; readonly List<RushFist> rush = new List<RushFist>(); RushFist king; bool rushing, rushHold; float hitFx, sndT, lineT; int lost, thrown;

        void RushOff() { foreach (var f in rush) if (f.t) Destroy(f.t.gameObject); rush.Clear(); if (king != null && king.t) Destroy(king.t.gameObject); king = null; rushing = rushHold = false; }
        void RushOn()
        {
            if (arm == null || armBare != bare) { arm = EnemyModels.RushArm(bare); kingArm = EnemyModels.RushArm(bare, true); armBare = bare; } lost = 0; for (int i = 0; i < ARMS; i++) { var f = new RushFist { s = i % 2 == 0 ? 1 : -1, at = Time.time + i * 0.013f }; f.t = EnemyModels.Spawn(arm, out f.rs); f.t.localScale = Vector3.zero; rush.Add(f); }
            king = new RushFist(); king.t = EnemyModels.Spawn(kingArm, out king.rs); king.t.localScale = Vector3.zero; foreach (var r in king.rs) { var m = new Material(r.sharedMaterial); if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(0.55f, 0.07f, 0.05f)); r.sharedMaterial = m; } rushing = true;
        }

        /// 주먹 하나를 새 자리에서 다시 뻗음. 고리의 바깥쪽일수록 카메라에 가깝고 큼
        void Throw(RushFist f)
        {
            thrown++; float a = (thrown * 137.5f % 236f - 28f + Random.Range(-7f, 7f)) * Mathf.Deg2Rad, r = 1.35f + 0.62f * (thrown % 4); f.at = Time.time; f.life = Random.Range(0.14f, 0.21f); f.s = Mathf.Cos(a) > 0f ? 1 : -1; f.k = 0.62f + r * 0.27f;   // 각도를 황금각으로 골라 주먹끼리 겹치지 않게
            f.a = new Vector3(0.62f * f.s, 2.3f, 0.2f); f.b = new Vector3(Mathf.Cos(a) * r * 1.3f, 1.55f + Mathf.Sin(a) * r * 0.86f, RUSH_R - 1.5f + r * 0.62f);
        }
        /// 매 프레임(LateUpdate): 주먹을 옮기고, 속도선 · 바람 소리 · 자잘한 타격을 냄
        void RushStep(float dt)
        {
            if (!rushing || dead) return; var q = Quaternion.LookRotation(Fwd); var o = transform.position; int live = ARMS - lost;
            if (rushHold) { foreach (var f in rush) f.t.localScale *= Mathf.Exp(-dt * 22f); return; }   // 쉬는 박자: 헛주먹도 거둠
            for (int i = 0; i < rush.Count; i++)
            {
                var f = rush[i]; if (i >= live) { f.t.localScale = Vector3.zero; continue; } if (Time.time < f.at) continue; float u = f.life > 0f ? (Time.time - f.at) / f.life : 1f; if (u >= 1f) { Throw(f); u = 0f; }
                float g = 1f - Mathf.Pow(1f - Mathf.Clamp01(u / 0.5f), 3f); f.t.position = o + q * (Vector3.Lerp(f.a, f.b, g) + Vector3.back * 0.3f * Mathf.Clamp01((u - 0.6f) / 0.4f)); f.t.rotation = q * Quaternion.LookRotation(f.b - f.a + Vector3.forward * 0.9f) * Quaternion.Euler(0, 0, -14f * f.s); f.t.localScale = new Vector3(1f, 1f, 1f + 0.6f * (1f - g)) * (size * f.k * Mathf.Min(1f, 0.45f + u * 3f) * (u < 0.78f ? 1f : Mathf.Lerp(1f, 0.35f, (u - 0.78f) / 0.22f)));
            }
            if ((sndT -= dt) <= 0f) { sndT = 0.06f; Sfx.Play(Random.value < 0.5f ? "swoosh" : "slash", Random.Range(1.25f, 1.7f), -11f); }
            if ((hitFx -= dt) <= 0f && rush.Count > 0) { hitFx = 0.055f; var f = rush[Random.Range(0, Mathf.Max(live, 1))]; CartoonFx.Star(o + q * f.b + Fwd * 0.45f, Random.Range(0.45f, 0.8f), 0.13f, 7, Fx.C_WHITE, G.C("ffe9c0"), G.C("d9853a"), -1); }
            if ((lineT -= dt) <= 0f) { lineT = 0.1f; CartoonFx.Lines(o + Vector3.up * 2.4f - Fwd * 2.2f, Random.Range(10.5f, 13f), G.C("ffe2ae")); } M.AddShake(dt * 0.9f);
        }

        IEnumerator Flurry()
        {
            // 크게 모으기: 두 팔을 활짝 벌려 뒤로 당기고 가슴을 내밈
            yield return Approach(4.2f, 0.7f); state = "act"; Sfx.Play("charge", 0.9f, -3f); mo.R.poleTo = new Vector3(1f, 0.2f, -0.6f); mo.L.poleTo = new Vector3(-1f, 0.2f, -0.6f); leanRate = 9f;
            for (float tt = 0f; tt < 0.62f; tt += dtA) { float x = 0.02f * Mathf.Sin(tt * 80f); mo.R.To(0.8f + x, 1.14f, -0.36f, Quaternion.Euler(-10f, 22f, 0), 9f); mo.L.To(-0.8f - x, 1.14f, -0.36f, Quaternion.Euler(-10f, -22f, 0), 9f); leanTo = new Vector3(-20f, 0, 0); if (tt % 0.08f < dtA) Fx.Converge(AimPoint, GOLD, 3f); FaceTo(M.player.transform.position, dtA, 12f); Move(Vector3.zero); yield return null; }
            RushOn(); leanRate = 22f; Sfx.Play("roar", 1.2f, -2f); M.FovKick(0.6f); CartoonFx.Roar(transform.position + Vector3.up * 2.4f, GOLD, GOLD_D); int got = 0;
            for (int i = 0; i < 7; i++) { yield return RushHit("flurry" + (i + 1), i % 2 == 0 ? 1 : -1, i == 0 ? RUSH_LEAD : i == 4 ? 1f : phase2 ? 0.62f : 0.66f); if (hitOk) { got++; lost = Mathf.Min(got, 5); for (int j = 0; j < 3 && rush.Count > 0; j++) Fx.Burst(rush[Random.Range(0, rush.Count)].t.position, GOLD, 6, 6f, 0.08f, 0.4f); } }   // 넷 · 한 박 쉬고 · 셋(한 번 늦어도 다시 박자를 잡게)
            bool ok = hitOk; Clean(); mo.R.Home(); mo.L.Home(); if (ok) { Dizzy(2.4f, 10f); yield break; }
            yield return Breath(1.1f);
        }

        /// 러쉬 속의 진짜 주먹 한 번. 헛주먹은 쉬지 않고, 큰 붉은 주먹이 어깨 뒤로 당겨졌다가 똑바로 꽂힘
        IEnumerator RushHit(string mv, int s, float w)
        {
            kind = "red"; state = "wind"; hitOk = false; bool cued = false; var p = M.player; const float PULL = RUSH_LEAD, GO = 0.13f; if (king == null || !king.t) yield break;
            for (float tt = 0f; tt < w; tt += dtA)
            {
                hitLeft = w - tt; bool hold = w > RUSH_LEAD + 0.2f && hitLeft > RUSH_LEAD; if (rushHold && !hold) { for (int i = 0; i < rush.Count; i++) { rush[i].life = 0f; rush[i].at = Time.time + i * 0.013f; } Sfx.Play("roar", 1.4f, -6f); } rushHold = hold;
                FaceTo(p.transform.position, dtA, 14f); var at = M.OnNav(p.transform.position + Around(0f) * RUSH_R, transform.position); Move(Vector3.ClampMagnitude(G.Flat(at - transform.position) * 8f, hitLeft < 0.25f ? 16f : 7f));
                // 진짜 두 팔도 번갈아 치고 어깨가 좌우로 흔들림
                float b = Mathf.Sin(Time.time * 44f); mo.R.poleTo = new Vector3(0.7f, -0.4f, 0f); mo.L.poleTo = new Vector3(-0.7f, -0.4f, 0f); mo.R.To(0.2f, 0.98f + 0.1f * b, b > 0f ? 1.2f : 0.3f, Quaternion.Euler(8f, 0, 0), 60f); mo.L.To(-0.2f, 0.98f - 0.1f * b, b > 0f ? 0.3f : 1.2f, Quaternion.Euler(8f, 0, 0), 60f); leanTo = new Vector3(20f, -13f * b, 0);
                if (hold) { mo.R.To(0.8f, 1.14f, -0.36f, Quaternion.Euler(-10f, 22f, 0), 16f); mo.L.To(-0.8f, 1.14f, -0.36f, Quaternion.Euler(-10f, -22f, 0), 16f); leanTo = new Vector3(-12f, 0, 0); }   // 다시 당겨 모음
                var q = Quaternion.LookRotation(Fwd); var back = transform.position + q * new Vector3(1.45f * s, 2.75f, 0.35f); var tip = p.Chest - Fwd * 0.85f; float pull = Mathf.InverseLerp(PULL, PULL * 0.45f, hitLeft), go = 1f - Mathf.Clamp01(hitLeft / GO); var pos = Vector3.Lerp(back - Fwd * 0.5f * pull, tip, go * go); king.t.position = pos; king.t.rotation = Quaternion.LookRotation(tip - (back - Fwd * 1.2f)) * Quaternion.Euler(0, 0, -20f * s); king.t.localScale = Vector3.one * size * 1.75f * G.EaseOutBack(pull);
                if (!cued && hitLeft <= RUSH_LEAD) { cued = true; FlashCue(back + Vector3.up * 0.5f + Fwd * 0.8f, "red"); }
                yield return null;
            }
            hitLeft = NONE; state = "act"; ThrustFx(transform.position + Vector3.up * 1.5f + Fwd * 1f, Fwd, 2.4f, 0.8f, false); Sfx.Play("slash_big", 1.1f, -2f); M.AddShake(0.35f); hitOk = StrikeRed(mv, HIT + 0.4f, PAR + 0.3f, -0.3f, 1); if (hitOk) { knock = -Fwd * 2f; CartoonFx.Star(p.Chest + Vector3.up * 0.2f - Fwd * 0.6f, 1.5f, 0.24f, 9, Fx.C_WHITE, GOLD, GOLD_D); } if (king != null && king.t) king.t.localScale = Vector3.zero;
        }
    }
}
