using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 2스테이지에 대응하는 봇: 충격파 고리 · 함정 · 파란 신호(버티기).
    /// human을 켜면 적의 남은 시간을 엿보지 않고, 섬광을 본 뒤 사람처럼 늦게 누름 → 패턴이 사람에게 너무 어려운지 재는 데 씀.
    public partial class Bot
    {
        public static bool human;
        struct Want { public float t, cue; public bool red; public Enemy e; public Trap x; }
        readonly List<Want> wants = new List<Want>();
        static Bot I;
        float lastCue = -9f, ringAt, spikeSee, splitSee;
        bool blueHold;

        static float Gauss(float m, float s) => m + s * Mathf.Sqrt(-2f * Mathf.Log(Mathf.Max(Random.value, 1e-5f))) * Mathf.Cos(6.2832f * Random.value);

        /// 적 · 함정이 섬광을 낼 때 부름. 사람 모드: 평균 0.24초(노랑 0.26초) 뒤에 누름. 0.15초 안에 다른 신호가 있었으면 0.1초 더 늦음
        public static void Saw(string kind, Enemy e, Trap x)
        {
            if (!human || !I || kind == "blue" || (e && e.state == "aim")) return;
            Debug.Log($"PTC_CUE gap={Mathf.Min(Time.time - I.lastCue, 9f):0.00} kind={kind} who={(e ? e.GetType().Name : "Trap")}"); float late = Time.time - I.lastCue < 0.15f ? 0.1f : 0f; I.lastCue = Time.time; bool red = kind == "red";
            I.wants.Add(new Want { cue = Time.time, t = Time.time + Mathf.Max(Gauss(red ? 0.24f : 0.26f, red ? 0.045f : 0.05f), 0.14f) + late, red = red, e = e, x = x });
        }

        /// 맞은 까닭(시험 기록): late 늦게 누름 · slow 아직 못 누름 · early 너무 일찍 눌러 판정이 끝남 · stagger 경직 중 · none 안 누름
        public static string Why(Player p) => p.parryOn ? (p.parryT < Player.PARRY_STARTUP ? "late" : "early") : p.parryCd > 0f ? "early" : I && I.wants.Count > 0 ? "slow" : p.staggerT > 0f ? "stagger" : "none";

        /// 사람 모드에서 신호에 맞춰 누르기
        void HumanPress(GameMain M, Player p)
        {
            for (int i = wants.Count - 1; i >= 0; i--)
            {
                var w = wants[i]; if (Time.time < w.t) continue;
                wants.RemoveAt(i); if (w.e ? w.e.dead || w.e.stun > 0f : !w.x) continue;
                var at = w.e ? w.e.transform.position : w.x.transform.position; var o = G.Flat(p.transform.position - at); float d = o.magnitude;
                if (w.red) { if (d < (w.e ? w.e.RedR + 0.6f : 6f)) { bool on = p.parryOn, hit = p.parryHit; float cd = p.parryCd, st = p.staggerT, dg = p.dodgeT; p.botHold = false; p.PressParry(); Debug.Log($"PTC_PRESS after={Time.time - w.cue:0.00} took={p.parryOn && p.parryT <= 0f} was on={on} hit={hit} cd={cd:0.00} stagger={st:0.00} dodge={dg:0.00} state={(w.e ? w.e.state : "")}"); } else Debug.Log($"PTC_PRESS skip d={d:0.0}"); }
                else if (w.e ? d < w.e.YellowR + 0.3f : w.x.Covers(p.transform.position)) p.PressDodge(d > 0.1f ? o / d : -p.Forward);
            }
        }

        /// 파란 신호: 꾹 눌러 모은 채로 버팀. 끝나면 뗌
        bool BlueThink(GameMain M, Player p)
        {
            if (M.blueOn)
            {
                p.botMove = Vector2.zero;
                if (!p.botHold) { p.HoldParry(); p.botHold = true; blueHold = true; Debug.Log($"PTC_BOT blue hold in={M.blueIn:0.00}"); }
                return true;
            }
            if (blueHold) { blueHold = false; p.botHold = false; }
            return false;
        }

        /// 충격파 고리: 닿기 직전에 구름. 가시 바닥: 걸어서 비키고, 못 비켰으면 구름. 바위: 패링
        bool SandThink(GameMain M, Player p, Enemy threat)
        {
            foreach (var r in M.rings)
            {
                if (!r || !r.Reaches) continue; float t = r.TimeToHit; if (t < 0f || t > 0.6f) { continue; }
                if (ringAt <= 0f) ringAt = human ? Mathf.Clamp(Gauss(0.17f, 0.06f), 0.04f, 0.4f) : 0.12f;
                if (t < ringAt && p.dodgeT <= 0f) { p.botHold = false; p.PressDodge(G.Flat(r.transform.position - p.transform.position).normalized); ringAt = 0f; }
                return threat == null;
            }
            if (M.boss is RamesBoss rb && !rb.dead && rb.splitDir is Vector3 sd)   // 땅 가르기의 노란 띠: 걸어서 비키고, 못 비켰으면 옆으로 구름
            {
                splitSee += Time.deltaTime; var o = G.Flat(p.transform.position - rb.transform.position); float along = Vector3.Dot(o, sd); var side = o - sd * along;
                if (along > -0.5f && side.magnitude < SwordWave.LANE_W * 0.5f + 0.7f && (!human || splitSee > 0.35f)) { var away = side.magnitude > 0.05f ? side.normalized : Vector3.Cross(Vector3.up, sd); p.botHold = false; p.botMove = new Vector2(away.x, away.z); if (rb.HitIn < 0.12f && p.dodgeT <= 0f) p.PressDodge(away); return true; }
            }
            else splitSee = 0f;
            foreach (var x in M.traps)
            {
                if (!x || !x.armed) continue;
                if (x.Kind == "yellow")
                {
                    if (!x.Covers(p.transform.position)) continue;
                    spikeSee += Time.deltaTime; if (human && spikeSee < 0.35f) continue;
                    var o = G.Flat(p.transform.position - x.transform.position); var away = Mathf.Abs(o.x) > Mathf.Abs(o.z) ? new Vector3(Mathf.Sign(o.x), 0, 0) : new Vector3(0, 0, o.z >= 0f ? 1f : -1f);
                    if (Vector3.Dot(M.D.WallPush(p.transform.position, 1.6f), away) < -0.3f) away = -away;
                    p.botMove = new Vector2(away.x, away.z); if (!human && x.HitIn < 0.2f && p.dodgeT <= 0f) p.PressDodge(away);
                    return threat == null || threat.kind == "yellow";
                }
                if (x is BoulderTrap && !human && x.HitIn < 0.25f && x.HitIn > 0f && (!p.parryOn || p.parryHit)) { p.botHold = false; p.PressParry(); return true; }
            }
            spikeSee = 0f; return false;
        }
    }
}
