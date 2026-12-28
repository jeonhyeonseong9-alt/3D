using System.Collections;
using UnityEngine;

namespace Ptc
{
    /// 태양신의 결투(체력 15% 이하에서 한 번): 장벽 안에서 대검 5타 → 하늘에 늘어선 대검 7자루 → 하늘 높이 치켜든 대검이 내려와 점점 짓누름, 버티기(파랑) 3초 → 마지막 빨강 한 번.
    /// 도중에 놓쳐도 이어지고, 마지막만 성공하면 됨. 마지막을 놓치면 하트 2칸을 잃은 뒤 평소 싸움으로 돌아감(다시 나오지 않음).
    public partial class RamesBoss
    {
        const float RING_R = 7.5f, HOLD = 3f, READY = 3f, DROP = 0.36f;   // 버티는 시간 · 「버텨라!」부터 대검이 닿을 때까지 · 그중 내려찍는 시간(사용자 2026-12-27: 너무 빨라서 1초 → 3초)
        Vector3 duelC;

        protected override IEnumerator Final()
        {
            var p = M.player; far = true; Dark(0.75f); M.hud.Banner("태양신의 결투", "", GOLD, 1.8f); if (M.botOn) Debug.Log("PTC_DUEL start");
            // 1. 두 손으로 대검을 꽂고 장벽
            Park(); god.Grab(); god.bladesTo = 1f; god.wingTo = 1f; god.Wake(); Body(-10f, 0f, 0f, 0f); god.Aim(new RamesGod.Hold(0f, 21f, -5f, 0f, -84f, 180f), 5f); yield return Hold(0.6f); god.Aim(new RamesGod.Hold(0f, 9f, -1f, 0f, -88f, 180f), 16f); Body(18f, 0f, 0f, 3f); yield return Hold(0.16f); Sfx.Play("smash", 0.4f); M.AddShake(1f); Dust(8);
            duelC = M.OnNav(p.transform.position, p.transform.position); var wall = Barrier(duelC); for (float tt = 0f; tt < 1f; tt += dtA) { float u = Mathf.Clamp01(tt / 0.6f); wall.localScale = new Vector3(1f, u, 1f); if (tt % 0.09f < dtA) { Fx.Converge(god.Heart, GOLD, 8f); Sfx.Play("shing", 0.9f + tt, -12f); } Keep(); yield return null; }
            // 2. 대검 다섯 번
            var a = new[] { "right", "left", "right", "left", "down" }; var gap = new[] { 1.35f, 1f, 0.92f, 0.86f, 1.15f };
            for (int i = 0; i < 5; i++) yield return Ringed(Cut("duelA" + (i + 1), a[i], gap[i], i == 0 ? 0.34f : 0.28f));
            god.Aim(new RamesGod.Hold(-10f, 17f, -10f, 10f, 86f, 180f), 5f); Body(-6f, 0f, 0f, 0f); yield return Ringed(Hold(0.5f));
            // 3. 하늘에 부채꼴로 펼쳐진 대검 일곱 자루가 바깥쪽부터 번갈아, 가장 큰 가운데 칼이 마지막(사용자 2026-12-27: 작고 안 보여서 바꿈). 패링하면 되돌아가 꽂힘
            yield return Ringed(Fan(wall)); var turn = new[] { 0, 6, 1, 5, 2, 4, 3 };
            for (int i = 0; i < 7; i++) yield return Ringed(Spear("duelB" + (i + 1), i, turn[i], i == 0 ? 1.1f : i == 6 ? 1.3f : 0.85f));
            yield return Ringed(Hold(1f));
            // 4. 파랑: 대검을 머리 뒤로 치켜들었다가(3초, 그동안 기를 모음) 내려찍고, 3초 동안 서서히 짓누름(사용자 2026-12-27). 칼날이 계속 내려오고 흔들림 · 소리 · 어둠이 점점 커짐
            M.blueOn = true; M.blueIn = READY + HOLD; kind = "blue"; FlashCue(Eye, "blue"); M.hud.Banner("버텨라!", "파란 빛 = 우클릭(차징 패링)을 계속 누르고 있기", Color.Lerp(BLUE, Color.white, 0.2f), 2.2f); M.LookUp(3.4f, god.Face); var mark = Sign(Telegraph.Kind.Circle, BLUE); int n = 0; bool lost = false; var c0 = god.cur; var up = new RamesGod.Hold(8f, 16f, -3f, -52f, 58f, 180f); var top = up; bool drop = false, down = false; float crackT = 0f; Body(-15f, 0f, -6f, -3f); Sfx.Play("charge", 0.36f);
            while (M.blueIn > 0f)
            {
                M.blueIn -= dtA; float left = M.blueIn, tt = READY + HOLD - left, k = Mathf.Clamp01(1f - left / HOLD); SetGlow("blue", 0.8f); mark.Circle(p.transform.position, 2.2f, Mathf.Clamp01(tt / (READY + HOLD)), 0.9f); Keep();
                // 칼날이 머리 위에 닿는 자세. 누를수록 날이 내려옴(2.35m → 1.3m). 얼굴이 칼에 가리지 않게 손은 거신의 왼쪽으로
                var pp = p.transform.position; float dz = edge.z - pp.z; var h = new RamesGod.Hold(Mathf.Clamp(pp.x - edge.x + Mathf.Clamp(dz * 0.33f, 6f, 10f), -8f, 14f), 9f, 1.5f, 0f, 0f, 180f); h.psi = god.PsiTo(pp, h.g); float d = G.Flat(pp - god.World(h.g)).magnitude;
                h.eps = -Mathf.Atan2(h.g.y - Mathf.Lerp(2.35f, 1.3f, k) - EnemyModels.BladeEdge(d) + (0.05f + 0.12f * k) * Mathf.Sin(Time.time * 60f), d) * Mathf.Rad2Deg;
                float yaw = G.YawTo(G.Flat(god.World(h.g) - pp)) + 0.46f; if (tt > READY - 0.75f) M.Press(1f, left < HOLD ? Mathf.Lerp(0.2f, 1f, k) : 0f, yaw);
                if (tt < READY - DROP)
                {
                    float u = Mathf.Clamp01(tt / 1.9f), x = G.Smooth(Mathf.InverseLerp(1.9f, READY - DROP, tt)); top = RamesGod.Hold.Arc(c0, up, G.Smooth(u), G.Smooth(u), 0f); top.eps += 9f * x + 0.5f * x * Mathf.Sin(Time.time * 50f); god.Drive(top);   // 천천히 치켜든 뒤 뒤로 더 젖혀 힘을 모음
                    if (tt % 0.07f < dtA) Fx.Converge(god.Heart, GOLD, 9f); if (tt > 1.9f) M.AddShake(dtA * (2.4f + x));
                }
                else if (left > HOLD)
                {
                    if (!drop) { drop = true; Sfx.Play("slash_big", 0.32f); Sfx.Play("swoosh", 0.4f, 2f); god.Slash(DROP + 0.2f, G.C("ffe6a0")); Body(26f, 0f, 10f, 6f); }
                    float u = Mathf.InverseLerp(READY - DROP, READY, tt); god.Drive(RamesGod.Hold.Arc(top, h, 1f - Mathf.Pow(1f - u, 1.7f), Mathf.Pow(u, 2.3f), 0f));
                }
                else
                {
                    god.Drive(h); Body(26f + 10f * k, 0f, 10f, 6f + 4f * k);
                    if (!down)
                    {
                        down = true; Sfx.Play("smash", 0.3f, 2f); Sfx.Play("break", 0.4f, -2f); Sfx.Play("clash", 0.4f); M.AddShake(1f); M.FovKick(1.2f); M.Hitstop(0.12f); Fx.Ring(pp + Vector3.up * 0.15f, GOLD, 6.5f, true); CartoonFx.FoeCrack(pp, 5f, HOLD + 0.4f);
                        for (int i = 0; i < 10; i++) CartoonFx.Smoke(pp + Quaternion.Euler(0, i * 36f, 0) * Vector3.forward * 4.6f + Vector3.up * 0.2f, 1.3f, DUST, DUST_D);
                    }
                    if ((crackT += dtA) > 0.55f) { crackT = 0f; CartoonFx.FoeCrack(pp, 5f + 5f * k, left + 0.4f); Sfx.Play("break", 0.6f - 0.2f * k, -9f + 5f * k); }   // 바닥이 점점 넓게 갈라짐
                    if (Time.time % 0.12f < dtA) { Fx.Burst(p.Chest + Vector3.up * 0.6f, GOLD, 4 + (int)(5 * k), 9f + 5f * k, 0.09f, 0.4f); CartoonFx.Smoke(pp + Quaternion.Euler(0, Random.value * 360f, 0) * Vector3.forward * (2.4f + 1.8f * k) + Vector3.up * 0.1f, 0.55f + 0.4f * k, DUST, DUST_D); }
                }
                while (n < 30 && left < HOLD - n * 0.1f) { n++; var at = p.Chest + Vector3.up * 0.75f + Random.insideUnitSphere * 0.3f; if (p.ChargeHeld || p.ChargedActive) { p.BlockBlue(edge); M.OnRainBlock(at, n, 30); } else if (p.Hurt(edge, 1, true)) lost = true; }
                yield return null;
            }
            bool held = M.BlueHit(edge, true, false); ClearSigns(); SetGlow("", 0f); if (M.botOn) Debug.Log($"PTC_BLUE {(held && !lost ? "ok" : "fail")}"); Clang(1f); if (held) { M.Hitstop(0.14f); M.AddShake(1f); Fx.Ring(p.transform.position + Vector3.up * 0.2f, Player.SPIN_COL, 7f, true); }   // 밀어내며 튕겨 냄
            if (wall) wall.localScale = Vector3.one; god.Aim(new RamesGod.Hold(5f, 18f, -8f, -4f, 88f, 180f), 9f); Body(-15f, 0f, -6f, -3f); hurtMark = M.stats["hurt"]; yield return Ringed(Hold(0.8f));
            // 5. 마지막 한 번
            god.swordTo = 1.25f; Sfx.Play("charge", 0.4f); yield return Ringed(Cut("duelEnd", "down", 1.9f, 0.32f)); bool win = hitOk; Rift(); Dark(0f); Fall(wall); if (M.botOn) Debug.Log($"PTC_DUEL {(win ? "win" : "lose")}"); Debug.Assert(finalDone);
            if (win)
            {
                M.Mono(0.4f); M.OnFinaleParry(p.Chest + Vector3.up * 0.4f); M.Hitstop(0.3f); CartoonFx.Focus(p.Chest, 8f, 0.6f); Fx.ParryText(p.Chest + Vector3.up * 0.4f, p.lastParryCharged, false, 1.5f, "PARRY!!!"); Shatter(p.Chest + Vector3.up * 1.6f); p.spinReady = true; p.SetEmpowered(true); Wound(god.Heart, 1.8f); god.jolt = 1f; Hit(Random.Range(125, 141)); yield return Hold(0.4f); Faint(11f); yield break;
            }
            // 이미 맞았으면(하트 1) 하나 더, 피했으면 두 칸
            p.invuln = 0f; p.Hurt(edge, M.stats["hurt"] > hurtMark ? 1 : 2, true); Tw.Run(this, 0.3f, k => p.Nudge(Vector3.back * 16f * (1f - k) * Time.deltaTime)); god.swordTo = 1f; yield return Breath(1f);
        }
        int hurtMark;

        /// 대본을 하는 동안 장벽 안에 머물게 함
        IEnumerator Ringed(IEnumerator it) { while (true) { Keep(); if (!it.MoveNext()) yield break; yield return it.Current; } }

        // ───────── 하늘에 늘어선 대검: 라메스가 쥔 대검과 같은 모양(길이 약 19m, 가운데 칼은 25m)

        readonly Transform[] fan = new Transform[7]; readonly Vector3[] fanAt = new Vector3[7]; MaterialPropertyBlock fanTint;
        static float FanK(int id) => id == 3 ? 0.36f : 0.27f;
        void FanView() => M.Press(1f, 0f, G.YawTo(G.Flat(edge - duelC)), 0.2f);   // 일곱 자루가 모두 보이게 올려다봄
        void Tint(Transform s, Color c) { fanTint ??= new MaterialPropertyBlock(); fanTint.SetColor("_EmissionColor", c); foreach (var r in s.GetComponentsInChildren<MeshRenderer>()) r.SetPropertyBlock(fanTint); }
        /// 넓은 면이 화면을 보게 세움. d = 칼끝 방향
        Quaternion Broad(Vector3 d) => Quaternion.LookRotation(d, Vector3.Cross(Vector3.up, G.Flat(edge - duelC)).normalized);
        static readonly Color FAN_REST = new Color(0.46f, 0.32f, 0.1f), FAN_HOT = new Color(0.85f, 0.08f, 0f);

        IEnumerator Fan(Transform wall)
        {
            float y0 = G.YawTo(G.Flat(edge - duelC)); Sfx.Play("bell", 0.45f); Sfx.Play("charge", 0.5f, -3f); Body(-12f, 0f, 0f, -2f); int n = 0; const float GAP = 0.13f;
            for (float tt = 0f; tt < 1.7f; tt += dtA)
            {
                FanView(); if (wall) wall.localScale = new Vector3(1f, Mathf.Lerp(1f, 0.16f, G.Smooth(Mathf.Clamp01(tt / 0.5f))), 1f);
                while (n < 7 && tt >= 0.3f + n * GAP)
                {
                    int id = n < 6 ? (n % 2 == 0 ? 2 - n / 2 : 4 + n / 2) : 3; n++;   // 가운데 옆부터 바깥으로, 마지막에 가운데
                    var s = Instantiate(god.sword.gameObject, transform.parent).transform; s.name = "spear"; props.Add(s); fan[id] = s; float az = y0 + (id - 3) * 14f * Mathf.Deg2Rad; var dir = G.Fwd(az); float tipY = id == 3 ? 12f : 10f - Mathf.Abs(id - 3) * 1.5f;
                    var d = (Vector3.down - dir * 0.22f).normalized; fanAt[id] = duelC + dir * 25f + Vector3.up * tipY - d * EnemyModels.BLADE_L * FanK(id); s.position = fanAt[id]; s.rotation = Broad(d); s.localScale = Vector3.zero; Tint(s, FAN_REST);
                    float k0 = FanK(id); Tw.Run(this, 0.34f, u => { if (s) s.localScale = Vector3.one * k0 * G.EaseOutBack(u); }); var c = fanAt[id] + d * EnemyModels.BLADE_L * k0 * 0.5f; CartoonFx.Star(c, id == 3 ? 9f : 6f, 0.3f, 11, Fx.C_WHITE, GOLD, FIRE); Fx.Burst(c, GOLD, 10, 12f, 0.25f, 0.6f); Sfx.Play("shing", 0.5f + 0.05f * n, -1f); if (id == 3) { Sfx.Play("smash", 0.4f); M.AddShake(0.8f); M.FovKick(0.7f); } else M.AddShake(0.25f);
                }
                yield return null;
            }
        }

        /// 대검 한 자루가 붉게 달아오르며 옆으로 내려와 비스듬히 겨누고(정면으로 겨누면 칼끝만 보여 작아 보임), 마지막 0.4초에 날아옴. w초 뒤에 닿음
        IEnumerator Spear(string mv, int i, int id, float w)
        {
            const float FLY = 0.4f; kind = "red"; state = "wind"; hitOk = false; var p = M.player; var s = fan[id]; if (!s) yield break; bool cued = false, gone = false, end = i == 6; float len = EnemyModels.BLADE_L * FanK(id); var q0 = s.rotation; var a = fanAt[id]; float side = Mathf.Sign(id - 3) * (30f + 8f * Mathf.Abs(id - 3)); var aim = duelC + (id == 3 ? G.Fwd(G.YawTo(G.Flat(edge - duelC))) * 17f + Vector3.up * 26f : G.Fwd(G.YawTo(G.Flat(edge - duelC)) + side * Mathf.Deg2Rad) * 26f + Vector3.up * 13f); Sfx.Play("charge", 0.7f + 0.04f * i, -4f); Sfx.Play("shing", 0.6f, -5f); Body(-9f, 0f, id < 3 ? -7f : 7f, -1f);
            for (float tt = 0f; tt < w; tt += dtA)
            {
                FanView(); hitLeft = w - tt; float r = Mathf.Clamp01(tt / 0.4f), u = Mathf.Clamp01(1f - hitLeft / FLY); var to = p.Chest; var dir = (to - aim).normalized; var from = Vector3.Lerp(a, aim, G.Smooth(r));
                Tint(s, Color.Lerp(FAN_REST, FAN_HOT, r)); s.rotation = Quaternion.Slerp(q0, Broad(dir), G.Smooth(r)); if (u <= 0f) from += Random.insideUnitSphere * 0.16f * r; s.position = Vector3.Lerp(from - dir * 2.5f * Mathf.Clamp01(tt / (w - FLY)), to - dir * (len + 0.6f), u * u);
                if (u > 0f) { if (!gone) { gone = true; Sfx.Play("slash_big", end ? 0.4f : 0.6f, -2f); Body(12f, 0f, id < 3 ? 8f : -8f, 3f); } if (Time.time % 0.04f < dtA) Fx.Burst(s.position + dir * len * Random.Range(0.3f, 0.9f), FIRE, 3, 5f, 0.2f, 0.35f); }
                if (!cued && hitLeft <= FLARE_LEAD) { cued = true; FlashCue(Eye, "red"); } yield return null;
            }
            hitLeft = NONE; state = "act"; hitOk = StrikeAt(mv, Front, 99f, 99f); var g = p.transform.position; CartoonFx.EnemyPop(p.Chest + Vector3.forward * 0.8f, end ? 3f : 2f, false); CartoonFx.FoeCrack(g, end ? 7f : 4.2f, 1.2f); Sfx.Play("smash", end ? 0.35f : 0.55f, end ? 0f : -4f); M.AddShake(end ? 1f : 0.5f); M.FovKick(end ? 1f : 0.4f); Fx.Ring(g + Vector3.up * 0.15f, GOLD, end ? 6f : 3.5f, true);
            props.Remove(s); fan[id] = null; var b = s.position; var qb = s.rotation; float sk = FanK(id); var own = s.gameObject.AddComponent<Dummy>();
            if (hitOk) { god.given = Mathf.Min(god.given + 1, 12); Clang(end ? 0.8f : 0.3f); Tint(s, new Color(0.5f, 0.8f, 1f)); Tw.Run(own, 0.42f, k => { if (!s || !god) return; s.position = Vector3.Lerp(b, god.Heart - s.forward * len * 0.6f, k * k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 5f; s.rotation = Quaternion.Slerp(qb, Broad((god.Heart - b).normalized), G.Smooth(Mathf.Clamp01(k * 1.6f))); }, () => { if (god && !dead) Wound(god.Heart, end ? 1.4f : 0.9f); if (s) Tw.Run(own, 0.4f, k => { if (s) s.localScale = Vector3.one * sk * (1f - k * k); }, () => { if (s) Destroy(s.gameObject); }); }); }   // 튕겨 돌아가 가슴에 꽂힘
            else Tw.Run(own, 0.35f, k => { if (s) s.localScale = Vector3.one * sk * (1f - k); }, () => { if (s) Destroy(s.gameObject); });
        }

        /// 둥근 황금 장벽. 밖으로 못 나가게 살짝 안으로 밀어 줌
        Transform Barrier(Vector3 c)
        {
            var g = new GameObject("barrier").transform; props.Add(g); g.position = c; var pane = Toon.Unshaded(G.A(FIRE, 0.2f)); var line = Toon.Unshaded(G.C("ffb45c")); const int N = 24;   // 시야를 막지 않게 낮게, 노란 신호와 헷갈리지 않게 호박색
            for (int i = 0; i < N; i++) { var q = Quaternion.Euler(0, i * 360f / N, 0); var w = Toon.AddMat(g, Toon.Box(new Vector3(RING_R * 2f * Mathf.PI / N, 0.7f, 0.03f)), pane, q * new Vector3(0, 0.35f, RING_R), false); w.transform.localRotation = q; if (i % 2 == 0) { var b = Toon.Add(g, Toon.Cyl(0.02f, 0.1f, 1.1f, 4), G.C("f6bf3c"), q * new Vector3(0, 0.55f, RING_R)); b.transform.localRotation = q; } }
            for (int i = 0; i < 2; i++) Toon.AddMat(g, Toon.Torus(RING_R - 0.05f, RING_R + 0.05f, 72, 6), line, Vector3.up * (0.05f + i * 0.66f), false); g.localScale = new Vector3(1f, 0f, 1f); return g;
        }
        void Keep() { var p = M.player; var o = G.Flat(p.transform.position - duelC); if (o.magnitude > RING_R - 0.6f) p.Nudge(-o.normalized * (o.magnitude - RING_R + 0.6f)); }
        void Fall(Transform w) { props.Remove(w); if (w) Tw.Run(this, 0.4f, k => { if (w) w.localScale = new Vector3(1f, 1f - k, 1f); }, () => { if (w) Destroy(w.gameObject); }); }
    }
}
