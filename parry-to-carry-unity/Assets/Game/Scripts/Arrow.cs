using UnityEngine;

namespace Ptc
{
    /// 해골 궁수의 화살(Godot 판 arrow.gd; 보스 단검도 같은 규칙: dagger = true).
    /// 빨간 화살은 패링하면 쏜 궁수에게 되돌아가 피해를 줌. 노란 마법 화살은 패링 불가(회심의 방패 + 차징 패링이면 되받아침).
    public class Arrow : MonoBehaviour
    {
        public const float HIT_R = 0.55f, PARRY_R = 2.6f;
        public static readonly Vector2Int DEFLECT_DMG = new Vector2Int(13, 17), HEAVY_DEFLECT_DMG = new Vector2Int(26, 34);

        public Vector3 vel;
        public float spd = 12f;
        public bool yellow, deflected, dagger, heavyBack;
        public int look;   // 0 화살, 1 단검, 2 마법탄(고양이 사제 · 태양신 석상)
        public Enemy shooter, target;
        float life = 4f;
        bool warned;
        Light lt;
        CartoonFx.Item trail;
        static readonly Color RED_DEEP = G.C("9a1040"), YEL_DEEP = G.C("e0780a");

        static GameMain M => GameMain.I;

        public static Arrow Fire(Vector3 from, Vector3 dir, float speed, bool isYellow, Enemy src, bool dagger = false) => Fire(from, dir, speed, isYellow, src, dagger ? 1 : 0);

        public static Arrow Fire(Vector3 from, Vector3 dir, float speed, bool isYellow, Enemy src, int look)
        {
            bool dagger = look == 1;
            var g = new GameObject(dagger ? "dagger" : "arrow");
            g.transform.position = from;
            var a = g.AddComponent<Arrow>();
            a.yellow = isYellow; a.spd = speed; a.shooter = src; a.dagger = dagger; a.look = look;
            a.vel = dir.normalized * speed;
            a.BuildMesh();
            M.arrows.Add(a);
            return a;
        }

        void BuildMesh()
        {
            var col = yellow ? Enemy.YELLOW : Enemy.RED;
            var t = transform;
            if (look == 2) OrbMesh(t, yellow);
            else if (dagger)
            {
                var blade = Toon.Add(t, Toon.Box(new Vector3(0.09f, 0.03f, 0.5f)), G.C("d9dcef"), G.P(0, 0, -0.12f), true, 0.6f);
                blade.transform.localRotation = G.R(0, 0.08f, 0);
                var tip = Toon.Add(t, Toon.Cyl(0f, 0.05f, 0.16f, 4), col, G.P(0, 0, -0.44f), true, 3f);
                tip.transform.localRotation = G.R(-Mathf.PI / 2, 0, 0);
                Toon.Add(t, Toon.Box(new Vector3(0.22f, 0.04f, 0.05f)), G.C("3d2b5c"), G.P(0, 0, 0.15f));
                Toon.Add(t, Toon.Cyl(0.03f, 0.03f, 0.2f, 6), G.C("5a3a2c"), G.P(0, 0, 0.27f), false).transform.localRotation = G.R(Mathf.PI / 2, 0, 0);
            }
            else if (yellow)
            {
                var orb = Toon.Add(t, Toon.Sphere(0.16f, 12), col, Vector3.zero, true, 3f);
                orb.transform.localScale = new Vector3(0.8f, 0.8f, 1.8f);
                Toon.Add(t, Toon.Sphere(0.07f, 8), Color.white, G.P(0, 0, -0.12f), false, 2f);
            }
            else
            {
                var shaft = Toon.Add(t, Toon.Cyl(0.02f, 0.02f, 0.7f, 6), G.C("d8c8a8"), Vector3.zero, false);
                shaft.transform.localRotation = G.R(Mathf.PI / 2, 0, 0);
                var head = Toon.Add(t, Toon.Cyl(0f, 0.06f, 0.16f, 4), col, G.P(0, 0, -0.42f), true, 3f);
                head.transform.localRotation = G.R(-Mathf.PI / 2, 0, 0);
                foreach (float sx in new[] { -1f, 1f })
                    Toon.Add(t, Toon.Box(new Vector3(0.12f, 0.01f, 0.14f)), col, G.P(0.04f * sx, 0, 0.3f), false, 1.5f);
            }
            foreach (var r in GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lt = gameObject.AddComponent<Light>();
            lt.type = LightType.Point; lt.color = col; lt.intensity = 2f; lt.range = 2.8f; lt.shadows = LightShadows.None;
            Orient();
        }

        /// 동그란 마법탄: 빨간 알 + 금 고리
        public static void OrbMesh(Transform t, bool yellow)
        {
            var col = yellow ? Enemy.YELLOW : Enemy.RED;
            Toon.Add(t, Toon.Sphere(0.2f, 18), col, Vector3.zero, true, 1.6f); Toon.Add(t, Toon.Sphere(0.09f, 10), Color.white, new Vector3(0, 0.04f, 0.13f), false, 1.5f);
            Toon.Add(t, Toon.Torus(0.24f, 0.29f), G.C("ffcf4a"), Vector3.zero, true, 0.4f).transform.localRotation = Quaternion.Euler(70f, 0, 20f);
        }

        // 모델은 Godot 방향(-z가 앞) 그대로 만들어 G.P로 뒤집었으므로 +z가 앞
        void Orient()
        {
            if (vel.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(vel, Mathf.Abs(vel.normalized.y) < 0.95f ? Vector3.up : Vector3.right);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || (!deflected && Clock.Frozen(shooter))) return;   // 태엽 정지: 날아오던 자리에 멈춤
            life -= dt;
            if (life <= 0f || (M.state != "play" && M.state != "cleared")) { Kill(false); return; }
            var prev = transform.position;
            if (deflected)
            {
                if ((target == null || target.dead) && !heavyBack) target = M.NearestEnemy(transform.position, 30f, null);
                if (target != null && !target.dead)
                    vel = Vector3.Lerp(vel, (target.AimPoint - transform.position).normalized * spd, G.Damp(12f, dt));
                transform.position += vel * dt;
                Orient();
                if (target != null && !target.dead && Vector3.Distance(transform.position, target.AimPoint) < 0.8f)
                {
                    Blood.Hit(target, G.Roll(heavyBack ? HEAVY_DEFLECT_DMG : DEFLECT_DMG), vel, true);   // 튕겨 낸 화살도 플레이어 공격(혈흔)
                    if (target.dead && target is Archer) ComicWord.Say(ComicWord.W.Bonk, target.AimPoint + Vector3.up * 1f);
                    Kill(false);
                    return;
                }
            }
            else
            {
                transform.position += vel * dt;
                var p = M.player;
                float d = Vector3.Distance(transform.position, p.Chest);
                float pd = Vector3.Distance(transform.position, p.Chest + p.ParrySpot(transform.position) - p.transform.position);   // 유수검 회피패링은 회피를 시작한 자리로도 봄
                if (pd < PARRY_R)
                {
                    if (!yellow)
                    {
                        if (p.TryParry(transform.position)) { Deflect(false); return; }
                    }
                    else if (p.TryParry(transform.position, true)) { Deflect(true); return; }
                    else if (p.parryOn && !warned) { warned = true; M.DodgeOnlyWarn(transform.position); }
                }
                if (d < HIT_R && p.Hurt(transform.position, 1)) { if (M.botOn) Debug.Log($"PTC_ARROW hurt yellow={yellow} dodge={p.dodgeT:0.00}"); Kill(true); return; }
            }
            // 벽 · 바닥에 닿으면 사라짐
            if (transform.position.y < 0.02f || Physics.Linecast(prev, transform.position, GameMain.WALL_MASK, QueryTriggerInteraction.Ignore)) Kill(true);
        }

        void LateUpdate()
        {
            // 날아온 자리에 납작한 궤적 한 줄
            if (dagger && !deflected) return;
            var main = deflected ? (heavyBack ? Player.SPIN_COL : Player.EMP_COL) : yellow ? Enemy.YELLOW : Enemy.RED;
            var deep = deflected ? G.C(heavyBack ? "2f6bff" : "ff7416") : yellow ? YEL_DEEP : RED_DEEP;
            CartoonFx.FlyTrail(ref trail, transform.position, vel.normalized, yellow || heavyBack ? 1.7f : 1.3f, yellow ? 0.26f : 0.2f, main, deep);
        }

        void Deflect(bool heavy)
        {
            if (M.botOn) Debug.Log($"PTC_ARROW parried yellow={yellow} heavy={heavy}");
            deflected = true;
            heavyBack = heavy;
            life = 3f;
            if (heavy)
            {
                target = shooter != null && !shooter.dead ? shooter : null;   // 쏜 궁수에게만, 훨씬 빠르게
                spd = Mathf.Max(spd * 3.2f, 38f);
            }
            else
            {
                target = shooter != null && !shooter.dead ? shooter : M.NearestEnemy(transform.position, 30f, null);
                spd = Mathf.Max(spd * 1.8f, 18f);
            }
            var aim = target != null ? target.AimPoint : transform.position - vel;
            vel = (aim - transform.position).normalized * spd;
            var bc = heavy ? Player.SPIN_COL : Player.EMP_COL;
            lt.color = bc;
            var m = Toon.Mat(bc, false, 2.5f);
            foreach (var r in GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = m;
            Orient();
        }

        void Kill(bool burst)
        {
            if (burst) CartoonFx.EnemyPop(transform.position, 0.7f, yellow);
            Destroy(gameObject);
        }

        void OnDestroy() { if (trail != null) CartoonFx.Drop(trail); if (M) M.arrows.Remove(this); }
    }
}
