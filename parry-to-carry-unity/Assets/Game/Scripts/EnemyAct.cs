using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 2스테이지 적들이 쓰는 「공격 대본」: 공격 하나를 IEnumerator로 차례대로 적음.
    /// Tick에서만 한 걸음씩 나아가므로 경직 · 태엽 정지 중에는 저절로 멈추고, 끊기면(StopAct) 바로 사라짐.
    /// 규칙: 모든 타격은 0.42초 전에 섬광(FLARE_LEAD). hitLeft = 다음 타격까지 남은 시간(봇 · 경고 · 함정이 봄).
    public abstract partial class Enemy
    {
        protected const float NONE = float.PositiveInfinity;
        readonly Stack<IEnumerator> act = new Stack<IEnumerator>();
        int actV;
        protected float dtA, hitLeft = NONE;
        protected readonly List<Telegraph> signs = new List<Telegraph>();

        /// 봇 · 측정용: 빨강은 이 거리 안이면 패링을, 노랑은 이 거리 안이면 회피를 눌러야 함
        public virtual float RedR => 3.6f;
        public virtual float YellowR => 3.4f;

        protected bool Acting => act.Count > 0;
        protected void Play(IEnumerator it) { act.Clear(); actV++; act.Push(it); }
        protected void StopAct() { act.Clear(); actV++; hitLeft = NONE; ClearSigns(); }

        /// 대본을 한 걸음 나아감. 안에서 돌려준 IEnumerator는 그 자리에서 이어서 하고, 끝나면 같은 프레임에 다음 줄로 넘어감.
        protected bool StepAct(float dt)
        {
            dtA = dt;
            for (int guard = 0; act.Count > 0 && guard < 60; guard++)
            {
                var top = act.Peek(); int v = actV;
                bool more = top.MoveNext();
                if (v != actV) return act.Count > 0;   // 하는 도중에 끊기거나 다른 대본으로 바뀜
                if (!more) { act.Pop(); continue; }
                if (top.Current is IEnumerator sub) { act.Push(sub); continue; }
                return true;
            }
            return act.Count > 0;
        }

        protected Telegraph Sign(Telegraph.Kind k, Color c) { var s = Telegraph.Make(k, c); signs.Add(s); return s; }
        protected void ClearSigns() { foreach (var s in signs) if (s) s.Vanish(); signs.Clear(); }

        protected Vector3 ToPlayer => G.Flat(M.player.transform.position - transform.position);
        protected float PlayerDist => ToPlayer.magnitude;

        // ───────── 대본에서 부르는 토막

        /// 타격 준비: dur초 뒤에 맞음. 빛이 차오르고 0.42초 전에 섬광. pose(0~1) = 자세, move = 이동 속도
        protected IEnumerator Windup(float dur, string k, System.Func<Vector3> cueAt, System.Action<float> pose = null, System.Func<Vector3> move = null, float turn = 8f)
        {
            kind = k; state = "wind";
            float tt = 0f; bool cued = false;
            while (true)
            {
                tt += dtA;
                hitLeft = Mathf.Max(dur - tt, 0f);
                float q = Mathf.Min(tt / dur, 1f);
                if (turn > 0f) FaceTo(M.player.transform.position, dtA, turn);
                pose?.Invoke(q);
                if (!cued && tt >= dur - FLARE_LEAD) { cued = true; FlashCue(cueAt(), k); }
                SetGlow(k, q * 0.8f + (cued && tt % 0.08f < 0.04f ? 0.5f : 0f));
                if (k == "yellow" && tt % 0.08f < dtA) Fx.Converge(AimPoint, YELLOW, 1.6f + radius * 1.2f);
                Move(move != null ? move() : Vector3.zero);
                if (tt >= dur) break;
                yield return null;
            }
            hitLeft = NONE; state = "act";
            SetGlow("", 0f);
        }

        /// 숨 고르기(맞은 뒤 · 빗나간 뒤). 반격할 틈
        protected IEnumerator Rest(float dur, float turn = 3f, System.Action<float> pose = null, string st = "recover")
        {
            state = st; hitLeft = NONE;
            for (float tt = 0f; tt < dur; tt += dtA)
            {
                if (turn > 0f) FaceTo(M.player.transform.position, dtA, turn);
                pose?.Invoke(tt / dur);
                Move(Vector3.zero);
                yield return null;
            }
        }

        // ───────── 타격 판정

        void Log(string mv, float d, int hurt0, int par0)
        {
            var p = M.player;
            if (M.botOn) Debug.Log($"PTC_STRIKE who={GetType().Name} move={mv} kind={kind} d={d:0.00} parryOn={p.parryOn} charged={p.charged} dodge={p.dodgeT:0.00} cue={Time.time - cueT:0.00} -> parried={M.stats["parry"] > par0} hurt={M.stats["hurt"] > hurt0}");
        }

        /// 빨간 타격: 패링 거리 안이면 패링됨(true), 아니면 닿는 거리 · 앞쪽일 때 맞음
        protected bool StrikeRed(string mv, float hitR, float parryR, float minDot = 0.1f, int dmg = 1)
        {
            var p = M.player; var to = ToPlayer; float d = to.magnitude;
            int hurt0 = M.stats["hurt"], par0 = M.stats["parry"]; bool ok = false;
            if (G.Flat(p.ParrySpot(transform.position) - transform.position).magnitude < parryR && p.TryParry(AimPoint)) ok = true;
            else if (d < hitR && (d < radius + 0.4f || Vector3.Dot(Fwd, to / d) > minDot)) p.Hurt(transform.position, dmg);
            Log(mv, d, hurt0, par0);
            return ok;
        }

        /// 빨간 띠 타격(길게 뻗는 공격)
        protected bool StrikeLane(string mv, Vector3 from, Vector3 dir, float len, float half, int dmg = 1)
        {
            var p = M.player; int hurt0 = M.stats["hurt"], par0 = M.stats["parry"]; bool ok = false;
            if (InLane(p.ParrySpot(from), from, dir, len + 0.9f, half + 0.8f) && p.TryParry(from + Vector3.up)) ok = true;
            else if (InLane(p.transform.position, from, dir, len, half + 0.25f)) p.Hurt(from, dmg);
            Log(mv, PlayerDist, hurt0, par0);
            return ok;
        }

        /// 노란 타격(둥근 자리). 회심의 방패 + 차징 패링 · 수룡이면 받아 냄(true)
        protected bool StrikeYellow(string mv, Vector3 c, float r, int dmg = 2)
        {
            var p = M.player; int hurt0 = M.stats["hurt"], par0 = M.stats["parry"]; bool ok = false;
            if (G.Flat(p.ParrySpot(c) - c).magnitude < r + 0.3f)
            {
                if (p.TryParry(c + Vector3.up, true)) { ok = true; if (this is BigFoe b) b.heavyParried++; }
                else { if (p.parryOn) M.DodgeOnlyWarn(p.Chest); p.Hurt(c, dmg); }
            }
            Log(mv, G.Flat(p.transform.position - c).magnitude, hurt0, par0);
            return ok;
        }

        public static bool InLane(Vector3 p, Vector3 from, Vector3 dir, float len, float half)
        {
            var o = G.Flat(p - from); float along = Vector3.Dot(o, dir);
            return along > -0.4f && along < len && (o - dir * along).magnitude < half;
        }

        // ───────── 이펙트

        static readonly Color R_DEEP = new Color(0.60f, 0.06f, 0.25f), Y_DEEP = new Color(0.88f, 0.47f, 0.04f);

        /// 곧게 내지르는 공격의 짧은 궤적
        protected void ThrustFx(Vector3 from, Vector3 dir, float len, float half = 0.32f, bool yellow = false)
        {
            CartoonFx.Item it = null; var c = yellow ? YELLOW : RED; var d = yellow ? Y_DEEP : R_DEEP;
            CartoonFx.FlyTrail(ref it, from + dir * len, dir, len, half, c, d);
            Tw.Run(this, 0.1f, k => CartoonFx.FlyTrail(ref it, from + dir * len, dir, len * (1f - 0.35f * k), half * (1f - 0.5f * k), c, d), () => CartoonFx.Drop(it));
            CartoonFx.EnemyPop(from + dir * len, half * 3f, yellow);
        }

        /// 바닥을 내려침
        protected void SlamFx(Vector3 at, float r, bool yellow, float shake = 0.45f)
        {
            Fx.Ring(at + Vector3.up * 0.12f, yellow ? YELLOW : RED, r, true);
            CartoonFx.EnemyPop(at + Vector3.up * 0.4f, r * 0.8f, yellow);
            CartoonFx.Smoke(at + Vector3.up * 0.2f, Mathf.Min(r * 0.5f, 1.4f), G.C("f0dcb0"), G.C("c39a5c"));
            Sfx.Play("smash", 0.8f); M.AddShake(shake); M.FovKick(shake * 0.7f);
        }
    }
}
