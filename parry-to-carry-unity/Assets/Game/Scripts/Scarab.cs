using System.Collections;
using UnityEngine;

namespace Ptc
{
    /// 스카라베: 🔴 몸을 말아 굴러 옴(띠) · 🔴 벽에 튕겨 다시 굴러 옴 · 🟡 뛰어올라 찍기. 구르는 도중 패링하면 뒤집혀 한참 버둥거림.
    public class Scarab : SandMob
    {
        static Pat[] P => new[] { new Pat("roll", 3f, 7f), new Pat("bounce", 2.4f, 7f), new Pat("jump", 1.6f, 5.5f, true) };
        protected override Pat[] Pats => P;
        const float V0 = 10.5f, HIT = 1.15f, PAR = 2.5f;
        bool curl, flipped; float rollA, curlK, flipK;

        public override void Build(int depth) { Setup(42 + depth * 2, 3.2f, 1.5f, 0.55f, 1.1f); Finish(EnemyModels.Scarab(body)); redR = 9f; parryStun = 3.2f; }
        public override Vector3 AimPoint => transform.position + Vector3.up * 0.55f;
        public override string ArmorNow => curl && kind == "red" ? "super" : base.ArmorNow;   // 구르는 동안은 맞아도 안 멈춤
        protected override IEnumerator Run(string id) => id == "bounce" ? Bounce() : id == "jump" ? Jump() : Once();
        protected override void RestPose() { base.RestPose(); curl = false; }

        protected override void Pose(float dt)
        {
            if (stun <= 0f) flipped = false;
            curlK = Mathf.MoveTowards(curlK, curl ? 1f : 0f, dt * 7f); flipK = Mathf.MoveTowards(flipK, flipped ? 1f : 0f, dt * 5f);
            if (curlK <= 0f) rollA = 0f;
            mo.spin.localRotation = Quaternion.Euler(rollA, 0, 180f * G.Smooth(flipK)); mo.spin.localScale = new Vector3(1f, 1f + 0.18f * curlK, 1f - 0.1f * curlK); mo.head.localScale = Vector3.one * (1f - 0.55f * curlK);
            float w = Time.time * (flipped ? 16f : 9f); for (int i = 0; i < mo.parts.Count; i++) { mo.parts[i].localScale = Vector3.one * Mathf.Max(1f - curlK, 0.01f); mo.parts[i].localRotation = Quaternion.Euler(0, (flipped || bodyUp > 0.01f ? 22f : 3f) * Mathf.Sin(w + i * 2.1f), 0); }
        }

        void Flip() { curl = false; Parried(); parryPush = 7f; flipped = true; Sfx.Play("stun", 1.2f, -4f); Fx.Burst(AimPoint, G.C("ffd76a"), 14, 6f, 0.07f, 0.5f); }

        // 결과: 0 = 지나감, 1 = 패링당함, 2 = 맞힘
        int rolled;

        /// 겨눔(띠) → 구르기. 섬광은 언제나 닿기 0.42초 전(구르는 도중일 수도 있음)
        IEnumerator Roll(float w, float past)
        {
            kind = "red"; state = "wind"; curl = true; rolled = 0; var p = M.player; var lane = Sign(Telegraph.Kind.Lane, RED); var dir = Fwd; float len = 6f; bool cued = false; Vector3 pp = p.transform.position; float near0 = 0f;   // near0 = 플레이어가 다가오는 속도(마주 걸어오면 일찍 부딪히므로 섬광 시점에 넣음)
            void Track() { if (dtA > 0.0001f) near0 = Mathf.Lerp(near0, Mathf.Clamp(-Vector3.Dot(G.Flat(p.transform.position - pp) / dtA, dir), 0f, 6f), G.Damp(20f, dtA)); pp = p.transform.position; }
            void Cue(float left) { hitLeft = left; if (!cued && left <= FLARE_LEAD + 0.02f) { cued = true; FlashCue(AimPoint + Vector3.up * 0.8f, "red"); } SetGlow("red", 0.4f + (cued && Time.time % 0.08f < 0.04f ? 0.6f : 0f)); }
            for (float tt = 0f; tt < w; tt += dtA)
            {
                float q = tt / w; if (tt < w - 0.16f) { FaceTo(p.transform.position, dtA, 14f); dir = Fwd; len = Mathf.Min(PlayerDist + past, M.RayLen(transform.position + Vector3.up * 0.5f, dir, 14f) - radius); }
                rollA += dtA * Mathf.Lerp(200f, 1400f, q); lane.Lane(transform.position, dir, len, 1.5f, q, 0.45f + 0.5f * q); Track(); Cue(w - tt + Mathf.Max(PlayerDist - HIT - near0 * (w - tt), 0f) / (V0 + near0)); Move(Vector3.zero); yield return null;
            }
            ClearSigns(); Sfx.Play("dash", 0.8f, -3f); int hurt0 = M.stats["hurt"], par0 = M.stats["parry"]; bool done = false;
            for (float gone = 0f; gone < len;)
            {
                // 섬광 뒤에 플레이어가 마주 대시해 와도 0.42초를 채운 뒤에 닿게: 남은 시간에 맞춰 느려짐
                float wait = cued ? FLARE_LEAD - (Time.time - cueT) : 0f, ahead = Vector3.Dot(ToPlayer, dir); bool hold = !done && ahead > -0.2f && (!cued || wait > 0.02f);
                var from = transform.position; Move(dir * (hold && cued ? Mathf.Min(V0, Mathf.Max(ahead - HIT, 0f) / wait) : V0)); gone += Mathf.Max(G.Flat(transform.position - from).magnitude, V0 * dtA * 0.35f); rollA += dtA * 1500f; if (Time.time % 0.05f < dtA) CartoonFx.Smoke(transform.position + Vector3.up * 0.1f, 0.5f, G.C("f0dcb0"), G.C("c39a5c"));
                if (!done)
                {
                    var to = ToPlayer; float along = Vector3.Dot(to, dir), side = (to - dir * along).magnitude, pd = G.Flat(p.ParrySpot(transform.position) - transform.position).magnitude; bool near = along > -0.2f && side < 1.4f;
                    Track(); if (near) Cue(Mathf.Max(along - HIT, 0f) / (V0 + near0)); else { hitLeft = NONE; SetGlow("", 0f); }
                    if (hold) { }
                    else if (pd < PAR && p.TryParry(AimPoint)) { rolled = 1; done = true; }
                    else if (to.magnitude < HIT && p.Hurt(transform.position, 1)) { rolled = 2; done = true; }
                    if (done) { hitLeft = NONE; SetGlow("", 0f); if (M.botOn) Debug.Log($"PTC_STRIKE who=Scarab move={pat} kind=red d={to.magnitude:0.00} parryOn={p.parryOn} charged={p.charged} dodge={p.dodgeT:0.00} cue={Time.time - cueT:0.00} -> parried={M.stats["parry"] > par0} hurt={M.stats["hurt"] > hurt0}"); }
                    if (rolled == 1) yield break;
                }
                if (HitWall) { Sfx.Play("smash", 1.4f, -6f); M.AddShake(0.12f); break; }
                yield return null;
            }
            if (!done && M.botOn) Debug.Log($"PTC_STRIKE who=Scarab move={pat} kind=red d=9 parryOn=False charged=False dodge=0 -> parried=False hurt=False");
            hitLeft = NONE; SetGlow("", 0f); state = "act";
        }

        IEnumerator Once()
        {
            Sfx.Play("warn", 0.95f, -7f); yield return Roll(0.95f, 4f);
            if (rolled == 1) { Flip(); yield break; }
            curl = false; yield return Rest(0.9f, 5f);
        }

        /// 첫 구르기를 패링하면 뒤로 튕겨 벽(또는 6m)까지 굴러간 뒤 다시 옴. 두 번째를 패링하면 뒤집힘
        IEnumerator Bounce()
        {
            Sfx.Play("warn", 0.8f, -7f); yield return Roll(0.95f, 5f);
            if (rolled == 1)
            {
                var back = -ToPlayer.normalized; state = "act";
                for (float g0 = 0f; g0 < 5.5f; g0 += 13f * dtA) { Move(back * 13f); rollA -= dtA * 1600f; if (HitWall) { Sfx.Play("smash", 1.4f, -5f); break; } yield return null; }
            }
            yield return Roll(0.62f, 4f);
            if (rolled == 1) { Flip(); yield break; }
            curl = false; yield return Rest(1f, 5f);
        }

        IEnumerator Jump()
        {
            kind = "yellow"; yellowR = 2.7f; const float R0 = 2.2f, UP = 0.95f, PRE = 0.55f; Sfx.Play("warn_spike", 1.1f, -4f); var mark = Sign(Telegraph.Kind.Circle, YELLOW); var p = M.player;
            state = "wind"; for (float tt = 0f; tt < PRE; tt += dtA) { float q = tt / PRE; FaceTo(p.transform.position, dtA, 10f); body.localScale = new Vector3(1f + 0.12f * q, 1f - 0.22f * q, 1f + 0.12f * q); hitLeft = PRE + UP - tt; mark.Circle(p.transform.position, R0, 0f, q * 0.6f); Move(Vector3.zero); yield return null; }
            body.localScale = Vector3.one; var a = transform.position; var b = M.OnNav(p.transform.position, a); bool cued = false; Sfx.Play("swoosh", 0.8f);
            for (float tt = 0f; tt < UP; tt += dtA)
            {
                float q = tt / UP; hitLeft = UP - tt; bodyUp = Mathf.Sin(q * Mathf.PI) * 2.6f + 0.02f; if (!cued && hitLeft <= FLARE_LEAD) { cued = true; FlashCue(AimPoint + Vector3.up * bodyUp, "yellow"); }
                SetGlow("yellow", q); mark.Circle(b, R0, q, 0.6f + 0.4f * q); Move((b - a) / UP); yield return null;
            }
            bodyUp = 0f; hitLeft = NONE; state = "act"; SetGlow("", 0f); ClearSigns(); SlamFx(transform.position, R0, true);
            if (StrikeYellow("jump", transform.position, R0)) { Flip(); yield break; }
            yield return Rest(0.9f, 5f);
        }
    }
}
