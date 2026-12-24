using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 쌍칼 고블린의 X자 검기(Godot 판 sword_wave.gd): 노란 빛 = 패링 불가, 회피로 피하기.
    /// 바닥에 미리 깔린 노란 띠를 따라 곧게 날아가고 벽에 닿으면 사라짐. 띠 안에 서 있으면 맞음.
    /// 회심의 방패 + 차징 패링으로 튕기면 왔던 길로 더 빠르게 되돌아가며 길 위의 적을 모두 벰.
    public class SwordWave : MonoBehaviour
    {
        public const float SPEED = 15f, LANE_W = 1.8f, REFLECT_SPEED = 20f;
        public const int DMG = 2;
        public static readonly Vector2Int REFLECT_DMG = new Vector2Int(26, 34);

        public Vector3 dir = Vector3.forward;
        public float maxLen = 10f;
        public Enemy shooter;
        public bool reflected;
        float gone;
        bool hitDone, warned, ending;
        Transform x;
        Light lt;
        CartoonFx.Item armA, armB;
        float spin, ghostT;
        readonly HashSet<Enemy> hitSet = new HashSet<Enemy>();

        static GameMain M => GameMain.I;

        public static SwordWave Fire(Vector3 from, Vector3 d, float length, Enemy src)
        {
            var g = new GameObject("swordWave");
            var w = g.AddComponent<SwordWave>();
            w.dir = G.Flat(d).normalized;
            w.maxLen = length;
            w.shooter = src;
            g.transform.position = new Vector3(from.x, 0.95f, from.z);
            w.BuildMesh();
            M.waves.Add(w);
            return w;
        }

        void BuildMesh()
        {
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            x = new GameObject("x").transform;
            x.SetParent(transform, false);
            var col = Enemy.YELLOW;
            lt = gameObject.AddComponent<Light>();
            lt.type = LightType.Point; lt.color = col; lt.intensity = 3f; lt.range = 4f; lt.shadows = LightShadows.None;
            x.localScale = Vector3.one * 0.4f;
            Tw.Run(this, 0.12f, k => { if (!ending) x.localScale = Vector3.one * Mathf.LerpUnclamped(0.4f, 1f, G.EaseOutBack(k)); });
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (ending || dt <= 0f) return;
            if (M.state != "play" && M.state != "cleared") { Destroy(gameObject); return; }
            if (!reflected && Clock.Frozen(shooter)) { CartoonFx.CrossWave(ref armA, ref armB, transform.position, dir, spin, LANE_W * 0.56f * x.localScale.x, false); return; }   // 태엽 정지
            float step = (reflected ? REFLECT_SPEED : SPEED) * dt;
            var prev = transform.position;
            transform.position += dir * step;
            gone += step;
            spin += dt * 4f;
            CartoonFx.CrossWave(ref armA, ref armB, transform.position, dir, spin, LANE_W * 0.56f * x.localScale.x, reflected);
            ghostT -= dt;
            if (ghostT <= 0f) { ghostT = 0.07f; CartoonFx.CrossGhost(transform.position - dir * 0.5f, dir, spin, LANE_W * 0.5f, reflected); }
            var p = M.player;
            if (reflected) HitEnemies(prev, step);
            else if (!hitDone)
            {
                // 이번 프레임에 지나간 선분과 플레이어 사이의 옆 거리
                var pp = G.Flat(p.ParrySpot(transform.position));   // 유수검 회피패링은 회피를 시작한 자리로도 봄(회피 중에는 무적이라 맞지는 않음)
                var a = G.Flat(prev);
                float along = Mathf.Clamp(Vector3.Dot(pp - a, dir), 0f, step);
                float side = Vector3.Distance(pp, a + dir * along);
                if (side < LANE_W * 0.5f + 0.35f)
                {
                    if (p.TryParry(transform.position, true)) { Reflect(); return; }
                    if (p.parryOn && !warned) { warned = true; M.DodgeOnlyWarn(p.Chest); }
                    if (p.Hurt(transform.position, DMG))
                    {
                        if (M.botOn) Debug.Log($"PTC_WAVE hurt dodge={p.dodgeT:0.00}");
                        hitDone = true;
                        Fx.Burst(p.Chest, Enemy.YELLOW, 24, 6f, 0.07f);
                        M.AddShake(0.4f);
                    }
                }
            }
            if (gone >= maxLen) End();
        }

        void End()
        {
            if (M.botOn && !reflected) Debug.Log($"PTC_WAVE end hit={hitDone}");
            ending = true;
            CartoonFx.Drop(armA); CartoonFx.Drop(armB); armA = armB = null;
            if (!reflected) CartoonFx.EnemyPop(transform.position, 1.2f, true);
            Sfx.Play("smash", 1.3f, -6f);
            Tw.Run(this, 0.12f, k => { x.localScale = Vector3.one * Mathf.Lerp(1f, 1.4f, k); lt.intensity = 3f * (1f - k); }, () => Destroy(gameObject));
        }

        void Reflect()
        {
            reflected = true;
            dir = -dir;
            gone = 0f;
            maxLen = Mathf.Max(M.RayLen(transform.position + Vector3.down * 0.85f + dir * 0.3f, dir, 40f), 2f);
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            var col = Player.SPIN_COL;
            lt.color = col;
            CartoonFx.Drop(armA); CartoonFx.Drop(armB); armA = armB = null;   // 색을 바꿔 다시 그림
            Sfx.Play("clash", 0.8f, 2f);
            Fx.Burst(transform.position, col, 40, 8f, 0.08f, 0.5f);
        }

        void HitEnemies(Vector3 prev, float step)
        {
            var a = G.Flat(prev);
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead || hitSet.Contains(e)) continue;
                var ep = G.Flat(e.transform.position);
                float along = Mathf.Clamp(Vector3.Dot(ep - a, dir), 0f, step);
                if (Vector3.Distance(ep, a + dir * along) < LANE_W * 0.5f + e.radius)
                {
                    hitSet.Add(e);
                    Blood.Hit(e, G.Roll(REFLECT_DMG), dir, true);   // 되받아친 검기도 플레이어 공격(혈흔)
                }
            }
        }

        void OnDestroy() { if (armA != null) CartoonFx.Drop(armA); if (armB != null) CartoonFx.Drop(armB); if (M) M.waves.Remove(this); }
    }
}
