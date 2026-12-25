using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 고양이 사제(원거리): 🔴🔴🔴 마법탄 셋을 차례로 · 🔴 마법탄을 공중에 띄워 두었다가 제각각의 박자로 · 🟡 발밑의 마법진 폭발.
    /// 마법탄은 궁수의 화살과 같은 규칙(패링하면 쏜 사제에게 되돌아감).
    public class CatPriest : SandMob
    {
        static Pat[] P => new[] { new Pat("trio", 3f, 14f), new Pat("hang", 2.6f, 14f), new Pat("circle", 1.8f, 14f, true) };
        protected override Pat[] Pats => P;
        const float SPEED = 11f;
        readonly List<Transform> orbs = new List<Transform>();

        public override void Build(int depth) { Setup(34 + depth * 2, 2.6f, 1.85f, 0.42f, 1.2f); Melee = false; nearR = 5.5f; farR = 9.5f; atkCd = Random.Range(1f, 2.2f); Finish(EnemyModels.Priest(body)); }
        public override float YellowR => 99f;
        protected override IEnumerator Run(string id) => id == "hang" ? Hang() : id == "circle" ? Circle() : Trio();
        protected override void RestPose() { base.RestPose(); Drop(); }
        protected override void Die() { Drop(); base.Die(); }
        protected override void OnDestroy() { Drop(); base.OnDestroy(); }
        void Drop() { foreach (var o in orbs) if (o) Destroy(o.gameObject); orbs.Clear(); }

        Transform Orb(Vector3 at)
        {
            var g = new GameObject("priestOrb").transform; g.position = at; Arrow.OrbMesh(g, false); g.localScale = Vector3.zero; orbs.Add(g); Sfx.Play("shing", 1.2f, -10f);
            Tw.Run(this, 0.18f, k => { if (g) g.localScale = Vector3.one * G.EaseOutBack(k); }); return g;
        }

        /// orb 하나를 dur초 뒤에 쏨: 0.42초 전 섬광 + 날아갈 길을 가는 선으로. 선은 쏘기 0.15초 전에 고정
        IEnumerator Shot(Transform orb, float dur, System.Func<Vector3> at)
        {
            state = "aim"; kind = "red"; bool cued = false; var dir = Fwd; Telegraph line = null; var p = M.player;
            for (float tt = 0f; tt < dur; tt += dtA)
            {
                float left = dur - tt; hitLeft = left; FaceTo(p.transform.position, dtA, 8f); var pos = at(); if (orb) orb.position = pos;
                if (left > 0.15f) dir = (p.Chest - pos).normalized;
                if (!cued && left <= FLARE_LEAD) { cued = true; FlashCue(pos + Vector3.up * 0.3f, "red"); line = Sign(Telegraph.Kind.Laser, RED); }
                if (line) line.Laser(pos, dir, 30f, left < 0.15f ? 1f : 0.6f); SetGlow("red", cued ? 1f : 0.4f); Move(Vector3.zero); yield return null;
            }
            hitLeft = NONE; ClearSigns(); if (orb) { orbs.Remove(orb); Destroy(orb.gameObject); }
            Arrow.Fire(at(), dir, SPEED, false, this, 2); Sfx.Play("arrow", 1.25f, -2f); mo.R.To(0.35f, 0.62f, 0.55f, Q(24f), 30f);
        }

        IEnumerator Trio()
        {
            Sfx.Play("warn", 1.2f, -9f);
            for (int i = 0; i < 3; i++) { mo.R.To(0.4f, 0.72f, 0.2f, Q(-8f), 12f); System.Func<Vector3> at = () => mo.tip.position + Vector3.up * 0.28f; yield return Shot(Orb(at()), i == 0 ? 0.95f : 0.62f, at); }
            yield return Rest(0.8f);
        }

        IEnumerator Hang()
        {
            Sfx.Play("warn", 0.95f, -9f); mo.R.To(0.42f, 0.85f, 0.15f, Q(0), 8f); var os = new Transform[3]; var off = new[] { new Vector3(-0.95f, 1.75f, 0), new Vector3(0, 2.15f, 0), new Vector3(0.95f, 1.75f, 0) };
            Vector3 At(int i) => transform.position + Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0) * off[i] + Vector3.up * Mathf.Sin(Time.time * 4f + i) * 0.06f;
            state = "aim"; for (int i = 0; i < 3; i++) { os[i] = Orb(At(i)); for (float tt = 0f; tt < 0.2f; tt += dtA) { for (int j = 0; j <= i; j++) if (os[j]) os[j].position = At(j); FaceTo(M.player.transform.position, dtA, 8f); Move(Vector3.zero); yield return null; } }
            var order = new List<int> { 0, 1, 2 }; for (int i = 2; i > 0; i--) { int j = Random.Range(0, i + 1); (order[i], order[j]) = (order[j], order[i]); }
            for (int n = 0; n < 3; n++)
            {
                int i = order[n]; float w = Random.Range(0.75f, 1.35f);
                yield return Shot(os[i], w, () => { for (int m = n + 1; m < 3; m++) if (os[order[m]]) os[order[m]].position = At(order[m]); return At(i); });
            }
            yield return Rest(0.9f);
        }

        IEnumerator Circle()
        {
            const float W = 1.55f, R0 = 1.9f; Sfx.Play("warn_spike", 1.2f, -4f); Sfx.Play("charge", 1.3f, -4f); var mark = Sign(Telegraph.Kind.Circle, YELLOW); var c = M.player.transform.position; float tt = 0f; mo.R.To(0.42f, 0.95f, 0.1f, Q(0), 8f);
            yield return Windup(W, "yellow", () => c + Vector3.up * 1.1f, q => { tt = q * W; if (tt < W - 0.6f) c = Vector3.Lerp(c, M.player.transform.position, G.Damp(9f, dtA)); mark.Circle(c, R0, q, 0.5f + 0.5f * q); });
            ClearSigns(); mo.R.To(0.42f, 0.45f, 0.35f, Q(10f), 30f); SlamFx(c, R0, true, 0.4f); CartoonFx.EnemyPop(c + Vector3.up * 0.9f, 1.8f, true);
            if (StrikeYellow("circle", c, R0)) { Parried(); yield break; }
            yield return Rest(1f);
        }
    }
}
