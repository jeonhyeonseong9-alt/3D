using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 칼 든 고블린(근접). Godot 판 enemy.gd + goblin.gd를 합쳐 옮김.
    /// 공격 토큰이 없으면 플레이어 둘레 바깥에서 서성이고, 토큰을 받으면 들어와 한 번 휘두른 뒤 물러납니다.
    /// - 빨간 빛 베기: 패링 가능(패링당하면 크게 휘청)  - 노란 빛 회전베기: 패링 불가, 주변 전체. 회피로 피하기.
    public class Goblin : MonoBehaviour
    {
        public static readonly Color RED = new Color(1f, 0.18f, 0.22f), YELLOW = new Color(1f, 0.82f, 0.15f);
        const float FLARE_LEAD = 0.42f, REACT_T = 0.55f;
        const float WIND_RED = 0.65f, WIND_YELLOW = 1.9f, PARRY_KNOCK = 7f, SPIN_R = 2.9f, HEAVY_CHANCE = 0.2f;

        public int hp = 39, maxHp = 39;
        public bool dead;
        public float radius = 0.5f;
        public float stun;
        public Vector3 knock;
        public bool hasToken;
        public float slotAng;
        public string state = "wait";   // wait, approach, wind, recover
        public string kind = "red";
        public float t, atkCd = 0.6f, reactT = REACT_T;
        public bool stunVisible;
        public float hpShown = 1f, hpTrail = 1f, trailHold;
        public float flash;
        public bool alerted, engaged;   // alerted: 플레이어를 알아챔. engaged: 포위 안쪽 3마리(공격 순서를 받을 수 있음)
        public float hearT = -1f;
        Vector3 home, idleTo; float idleT;
        float hop, sway, speed = 3f, sparkT, waitT;
        bool flared;
        float yaw;   // Unity 좌표 바라보는 방향
        CharacterController cc;
        Transform vis, body, weapon, ring, aura, disc;
        Material ringMat, auraMat, discMat;
        readonly List<Material> flashMats = new List<Material>(), glowMats = new List<Material>();
        readonly List<Color> flashBase = new List<Color>();
        Light glow;
        Quaternion weaponRot = Quaternion.identity;

        static GameMain M => GameMain.I;
        public Vector3 AimPoint => transform.position + Vector3.up * 0.9f;
        public Vector3 Fwd => G.Fwd(yaw);
        public float WindDur => kind == "red" ? WIND_RED : WIND_YELLOW;
        public bool Telegraphing => state == "wind";
        public bool SuperArmor => state == "wind" && kind == "yellow";

        public void Build(int depth)
        {
            maxHp = 35 + depth * 4; hp = maxHp;
            speed = Mathf.Min(2.8f + depth * 0.12f, 4f);
            cc = gameObject.AddComponent<CharacterController>();
            cc.radius = radius; cc.height = 1.2f; cc.center = new Vector3(0, 0.6f, 0);
            cc.skinWidth = 0.03f; cc.minMoveDistance = 0f;
            vis = Toon.Node(transform, "vis", Vector3.zero).transform;
            body = Toon.Node(vis, "body", Vector3.zero).transform;
            var skin = G.C("7fcf6a");
            var b = Toon.Add(body, Toon.Sphere(0.52f, 24), skin, G.P(0, 0.62f, 0));
            b.transform.localScale = new Vector3(1f, 0.95f, 0.95f);
            var belly = Toon.Add(body, Toon.Sphere(0.36f, 18), G.C("c8eeb0"), G.P(0, 0.5f, -0.24f), false);
            belly.transform.localScale = new Vector3(1f, 0.9f, 0.5f);
            foreach (float sx in new[] { -1f, 1f })
            {
                var ear = Toon.Add(body, Toon.Cyl(0f, 0.13f, 0.45f, 12), skin, G.P(0.5f * sx, 0.85f, 0));
                ear.transform.localRotation = G.R(0, 0, -1.2f * sx);
                var e = Toon.Add(body, Toon.Sphere(0.11f, 14), G.C("fff3a0"), G.P(0.17f * sx, 0.78f, -0.43f), false);
                e.transform.localScale = new Vector3(1f, 1.1f, 0.5f);
                Toon.Add(body, Toon.Sphere(0.05f, 10), G.C("2b2236"), G.P(0.17f * sx, 0.77f, -0.48f), false);
                var brow = Toon.Add(body, Toon.Box(new Vector3(0.18f, 0.045f, 0.04f)), G.C("2f5a2a"), G.P(0.17f * sx, 0.92f, -0.45f), false);
                brow.transform.localRotation = G.R(0, 0, -0.35f * sx);
                var foot = Toon.Add(body, Toon.Sphere(0.13f, 12), G.C("5a8a3a"), G.P(0.22f * sx, 0.08f, -0.05f));
                foot.transform.localScale = new Vector3(1f, 0.6f, 1.3f);
                var tooth = Toon.Add(body, Toon.Cyl(0f, 0.035f, 0.08f, 6), Color.white, G.P(0.08f * sx, 0.6f, -0.49f), false);
                tooth.transform.localRotation = G.R(Mathf.PI, 0, 0);
            }
            weapon = Toon.Node(body, "weapon", G.P(0.55f, 0.6f, -0.05f)).transform;
            Toon.Add(weapon, Toon.Sphere(0.11f, 12), skin, Vector3.zero);
            Toon.Add(weapon, Toon.Cyl(0.035f, 0.035f, 0.22f, 8), G.C("8a5a3c"), G.P(0, 0.1f, 0));
            Toon.Add(weapon, Toon.Box(new Vector3(0.24f, 0.04f, 0.06f)), G.C("8a8aa0"), G.P(0, 0.22f, 0));
            var bm = Toon.Mat(G.C("c9cfe0"), true, 0f, 0.02f);
            Toon.AddMat(weapon, Toon.Box(new Vector3(0.14f, 0.62f, 0.035f)), bm, G.P(0, 0.54f, 0));
            glowMats.Add(bm);
            foreach (var r in body.GetComponentsInChildren<MeshRenderer>())
            {
                if (glowMats.Contains(r.sharedMaterial)) continue;
                flashMats.Add(r.sharedMaterial);
                flashBase.Add(r.sharedMaterial.GetColor("_EmissionColor"));
            }
            ringMat = Toon.Unshaded(new Color(1f, 0.82f, 0.15f, 0f));
            ring = Toon.AddMat(transform, Toon.Torus(SPIN_R - 0.12f, SPIN_R), ringMat, new Vector3(0, 0.05f, 0), false).transform;
            hop = Random.value * Mathf.PI * 2f;
            auraMat = Toon.Unshaded(new Color(1f, 0.85f, 0.2f, 0f), Toon.Blend.Add);
            aura = Toon.AddMat(transform, Toon.Sphere(0.95f, 24), auraMat, new Vector3(0, 0.65f, 0), false).transform;
            aura.gameObject.SetActive(false);
            discMat = Toon.Unshaded(new Color(1f, 0.8f, 0.15f, 0f));
            disc = Toon.AddMat(transform, Toon.Cyl(SPIN_R, SPIN_R, 0.02f, 40), discMat, new Vector3(0, 0.04f, 0), false).transform;
            disc.gameObject.SetActive(false);
            var lg = Toon.Node(transform, "glow", G.P(0, 1.3f, -0.4f));
            glow = lg.AddComponent<Light>();
            glow.type = LightType.Point; glow.range = 4.5f; glow.intensity = 0f; glow.shadows = LightShadows.None;
        }

        public void FaceInstant(Vector3 p) { yaw = G.YawTo(p - transform.position); }

        // ───────── 공통(enemy.gd)

        public void SetGlow(string k, float amt)
        {
            if (k == "")
            {
                glow.intensity = 0f;
                foreach (var m in glowMats) m.SetColor("_EmissionColor", Color.black);
                return;
            }
            var c = k == "red" ? RED : YELLOW;
            glow.color = c;
            glow.intensity = 1f + amt * 5f;
            foreach (var m in glowMats) m.SetColor("_EmissionColor", c * (0.6f + amt * 3f) * 0.45f);
        }

        public void TakeDamage(int dmg, Vector3 dir, bool big)
        {
            if (dead) return;
            hp -= dmg;
            if (!alerted) Alert();
            trailHold = 0.35f;
            knock = G.Flat(dir).normalized * (big ? 5.5f : 3.5f);
            flash = 1f;
            Sfx.Play("hit_enemy", Random.Range(0.9f, 1.1f));
            Fx.Burst(AimPoint, big ? G.C("ffcf4a") : Color.white, big ? 30 : 14, 5f, 0.06f);
            M.hud.PopText(AimPoint + Vector3.up * 0.7f, dmg.ToString(), big ? G.C("ffcf4a") : Color.white, big ? 0.9f : 0.6f);
            if (SuperArmor) knock = Vector3.zero;
            else if (big) Interrupt(0.6f);
            if (hp <= 0) Die();
        }

        public void Interrupt(float tt)
        {
            stun = Mathf.Max(stun, tt);
            SetGlow("", 0f);
            GiveBackToken();
            state = "wait";
            atkCd = Mathf.Max(atkCd, 0.8f);
            weaponRot = Quaternion.identity;
            body.localRotation = Quaternion.identity;
            ringMat.SetColor("_BaseColor", new Color(1f, 0.82f, 0.15f, 0f));
            ChargeOff();
        }

        public bool WantsToken => !dead && alerted && engaged && reactT <= 0f && stun <= 0f && state == "wait" && atkCd <= 0f;

        public void GrantToken() { hasToken = true; waitT = 0f; state = "approach"; t = 0f; }

        void GiveBackToken()
        {
            if (hasToken) { hasToken = false; M.ReleaseToken(this); }
        }

        void FlashCue(Vector3 pos, string k)
        {
            var c = k == "red" ? RED : YELLOW;
            Fx.Flare(pos, Color.Lerp(c, Color.white, 0.1f), k == "red" ? 3.6f : 4.2f);
            Sfx.Play(k == "red" ? "glint" : "glint_y");
        }

        void Die()
        {
            dead = true;
            GiveBackToken();
            SetGlow("", 0f);
            stunVisible = false;
            cc.enabled = false;
            ChargeOff();
            ring.gameObject.SetActive(false);
            M.OnEnemyDown(this);
            Sfx.Play("pop", Random.Range(0.9f, 1.1f));
            Fx.Burst(AimPoint, G.C("b9a6ff"), 30, 6f, 0.1f, 0.8f);
            Tw.Run(this, 0.25f, k =>
            {
                vis.localScale = k < 0.4f ? Vector3.Lerp(Vector3.one, new Vector3(1.4f, 0.3f, 1.4f), k / 0.4f)
                                          : Vector3.Lerp(new Vector3(1.4f, 0.3f, 1.4f), Vector3.zero, (k - 0.4f) / 0.6f);
            }, () => Destroy(gameObject));
        }

        void Move(Vector3 v)
        {
            if (!cc.enabled) return;
            cc.Move((v + knock) * Time.deltaTime);
            var p = transform.position; p.y = 0f; transform.position = p;
        }

        void FaceTo(Vector3 target, float dt, float rate = 10f)
        {
            var d = target - transform.position;
            if (new Vector2(d.x, d.z).magnitude > 0.01f) yaw = G.LerpAngle(yaw, G.YawTo(d), G.Damp(rate, dt));
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dead || dt <= 0f) return;
            transform.rotation = Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0);
            weapon.localRotation = weaponRot;
            // 체력 막대의 흰 줄(방금 잃은 체력)이 잠깐 멈췄다가 따라옴
            hpShown = Mathf.Max(hp, 0) / (float)maxHp;
            trailHold -= dt;
            if (trailHold <= 0f) hpTrail = Mathf.MoveTowards(hpTrail, hpShown, dt * 1.2f);
            if (hpTrail < hpShown) hpTrail = hpShown;
            if (flash > 0f)
            {
                flash = Mathf.Max(flash - dt * 6f, 0f);
                for (int i = 0; i < flashMats.Count; i++) flashMats[i].SetColor("_EmissionColor", flashBase[i] + Color.white * flash * 0.7f);
            }
            knock = Vector3.MoveTowards(knock, Vector3.zero, 30f * dt);
            if (stun > 0f)
            {
                stun -= dt;
                vis.localRotation = G.R(0, 0, Mathf.Sin(stun * 18f) * 0.12f);
                if (stun <= 0f) { vis.localRotation = Quaternion.identity; stunVisible = false; }
                Move(Vector3.zero);
                return;
            }
            if (M.state != "play" && M.state != "cleared") { Move(Vector3.zero); return; }
            if (!alerted) { Sentry(dt); return; }
            if (reactT > 0f) { reactT -= dt; FaceTo(M.player.transform.position, dt); Move(Vector3.zero); return; }
            var p = M.player;
            var to = G.Flat(p.transform.position - transform.position);
            float d = to.magnitude;
            switch (state)
            {
                case "wait":
                {
                    FaceTo(p.transform.position, dt);
                    atkCd -= dt; waitT += dt; sway += dt;
                    // 포위 자리를 따라 플레이어 주위를 빙빙 돌고, 가끔 한 발 들어왔다 빠지는 견제 동작
                    var target = M.SlotWorld(this);
                    var outv = G.Flat(target - p.transform.position);
                    if (outv.magnitude > 0.01f)
                    {
                        float feint = Mathf.Sin(sway * 1.7f + hop) * 0.45f;
                        target = p.transform.position + outv.normalized * Mathf.Max(outv.magnitude + feint, GameMain.INNER_R + 0.7f);
                    }
                    var off = G.Flat(target - transform.position);
                    var v = Vector3.zero;
                    if (off.magnitude > 0.15f)
                    {
                        float sp = off.magnitude > 1.5f ? speed : 2.3f;
                        v = M.NavDir(transform.position, target) * Mathf.Min(sp, off.magnitude * 5f);
                    }
                    if (d < GameMain.INNER_R + 0.5f) v += -to.normalized * 2f;
                    v += M.Separation(this) * 1.5f;
                    WalkAnim(v, dt);
                    Move(v);
                    break;
                }
                case "approach":
                {
                    FaceTo(p.transform.position, dt, 14f);
                    t += dt;
                    var target = p.transform.position - to.normalized * GameMain.INNER_R;
                    var off = G.Flat(target - transform.position);
                    var v = off.magnitude > 0.2f ? M.NavDir(transform.position, target) * speed * 1.3f : Vector3.zero;
                    WalkAnim(v, dt);
                    Move(v);
                    if (d < 2.3f) StartWind();
                    else if (t > 3.5f) { GiveBackToken(); state = "wait"; atkCd = 0.5f; }
                    break;
                }
                case "wind":
                {
                    t += dt;
                    float dur = WindDur;
                    float k = Mathf.Min(t / dur, 1f);
                    if (kind == "red")
                    {
                        FaceTo(p.transform.position, dt, 6f);
                        weaponRot = G.R(Mathf.Lerp(0f, 1.7f, 1f - Mathf.Pow(1f - k, 3f)), 0, 0);
                    }
                    else Charge(k, dt);
                    if (!flared && t >= dur - FLARE_LEAD)
                    {
                        flared = true;
                        FlashCue(weapon.position + Vector3.up * 0.45f, kind);
                    }
                    float flick = flared && (t % 0.08f) < 0.04f ? 1f : 0f;
                    SetGlow(kind, k * 0.8f + flick * 0.5f);
                    body.localPosition = new Vector3(Mathf.Sin(t * 60f) * 0.03f * k, body.localPosition.y, 0);
                    Move(Vector3.zero);
                    if (t >= dur) Strike();
                    break;
                }
                case "recover":
                {
                    t += dt;
                    if (t > 0.3f)
                    {
                        weaponRot = Quaternion.Slerp(weaponRot, Quaternion.identity, G.Damp(6f, dt));
                        body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.identity, G.Damp(8f, dt));
                    }
                    Move(Vector3.zero);
                    if (t > 0.75f) { state = "wait"; atkCd = Random.Range(1.4f, 2.6f); }
                    break;
                }
            }
        }

        // ───────── 보초: 플레이어를 보기 전까지 제자리 근처를 어슬렁거림(Godot enemy.gd sentry)

        public void SetHome(Vector3 p) { home = p; idleTo = p; idleT = Random.Range(0.5f, 2.5f); }

        void Sentry(float dt)
        {
            if (hearT > 0f) { hearT -= dt; if (hearT <= 0f) { Alert(); return; } }
            if (M.CanSeePlayer(this)) { Alert(); return; }
            idleT -= dt;
            if (idleT <= 0f)
            {
                idleT = Random.Range(1.5f, 3.5f);
                var c = home + new Vector3(Random.Range(-2f, 2f), 0, Random.Range(-2f, 2f));
                idleTo = M.OnNav(c, home);
            }
            var off = G.Flat(idleTo - transform.position);
            var v = off.magnitude > 0.3f ? M.NavDir(transform.position, idleTo) * 1.1f : Vector3.zero;
            if (v != Vector3.zero) FaceTo(transform.position + v, dt, 4f);
            WalkAnim(v, dt);
            Move(v);
        }

        /// 플레이어를 알아챔: 머리 위에 "!" + 잠깐 멈칫한 뒤 움직임. 가까운 동료도 소리를 듣고 깨어남.
        public void Alert()
        {
            if (alerted || dead) return;
            alerted = true;
            hearT = -1f;
            reactT = REACT_T;
            var l = Label3.Make("!", G.C("ff5a5a"), 150);
            l.transform.SetParent(transform, false);
            l.transform.localPosition = Vector3.up * 2.5f;
            var lt = l.transform;
            Tw.Run(l, 0.18f, k => lt.localScale = Vector3.one * Mathf.LerpUnclamped(0.3f, 1f, G.EaseOutBack(k)), () =>
                Tw.Run(l, 0.35f, k => l.Alpha = 1f - k, () => Destroy(l.gameObject), 0.5f));
            M.OnEnemyAlert(this);
        }

        void WalkAnim(Vector3 v, float dt)
        {
            var lp = body.localPosition;
            if (v.magnitude > 0.3f)
            {
                hop += dt * (6f + v.magnitude * 1.5f);
                lp.y = Mathf.Abs(Mathf.Sin(hop)) * 0.13f;
            }
            else lp.y = Mathf.Lerp(lp.y, 0f, G.Damp(10f, dt));
            body.localPosition = lp;
        }

        void StartWind()
        {
            state = "wind";
            t = 0f;
            flared = false;
            kind = kind != "yellow" && Random.value < HEAVY_CHANCE ? "yellow" : "red";
            if (M.forceKind != "") kind = M.forceKind;
            if (kind == "red") Sfx.Play("warn", 1f, -9f);
            else { Sfx.Play("warn_spike", 0.8f, -4f); Sfx.Play("charge"); }
        }

        void Strike()
        {
            var p = M.player;
            state = "recover";
            GiveBackToken();
            t = 0f;
            SetGlow("", 0f);
            body.localPosition = new Vector3(0, body.localPosition.y, 0);
            float d = G.Flat(p.transform.position - transform.position).magnitude;
            int hurt0 = M.stats["hurt"], par0 = M.stats["parry"];
            if (kind == "red")
            {
                if (RedHit()) Parried();
            }
            else
            {
                var q0 = body.localRotation;
                Tw.Run(this, 0.25f, k => body.localRotation = q0 * G.R(0, -Mathf.PI * 2f * k, 0));
                ringMat.SetColor("_BaseColor", new Color(1f, 0.82f, 0.15f, 0f));
                ChargeOff();
                Fx.Ring(transform.position + Vector3.up * 0.15f, new Color(1f, 0.85f, 0.3f), SPIN_R, true);
                Sfx.Play("smash", 0.8f);
                Sfx.Play("hit", 0.7f);
                Fx.Burst(transform.position + Vector3.up * 0.6f, new Color(1f, 0.86f, 0.3f), 50, 9f, 0.08f, 0.6f);
                M.AddShake(0.5f);
                M.FovKick(0.4f);
                if (d < SPIN_R + 0.3f)
                {
                    if (p.parryOn) M.hud.PopText(p.Chest + Vector3.up * 0.6f, "패링 불가! 회피!", YELLOW, 0.7f);
                    p.Hurt(transform.position, 2);
                }
            }
            if (M.botOn) Debug.Log($"PTC_STRIKE kind={kind} d={d:0.00} parryOn={p.parryOn} parryT={p.parryT:0.00} cd={p.parryCd:0.00} chargeT={p.chargeT:0.00} charged={p.charged} cwin={p.cwinT:0.00} dodge={p.dodgeT:0.00} inv={p.invuln:0.00} -> parried={M.stats["parry"] > par0} hurt={M.stats["hurt"] > hurt0}");
        }

        /// 빨간 베기 한 번. 패링당했으면 true.
        bool RedHit()
        {
            var p = M.player;
            var to = G.Flat(p.transform.position - transform.position);
            float d = to.magnitude;
            var q0 = weaponRot; var q1 = G.R(-1.6f, 0, 0);
            Tw.Run(this, 0.07f, k => weaponRot = Quaternion.Slerp(q0, q1, k));
            Fx.SlashArc(transform.position + Vector3.up * 0.7f, yaw, new Color(1f, 0.4f, 0.4f), 2.4f, false, 1f);
            Sfx.Play("slash", 0.8f);
            // 패링 판정은 넉넉하게(3.6m, 방향 무관), 맞는 판정은 3.0m 앞쪽
            if (d < 3.6f && p.TryParry(transform.position + Vector3.up * 0.8f)) return true;
            if (d < 3f && (d < 0.6f || Vector3.Dot(Fwd, to / d) > 0.1f)) p.Hurt(transform.position, 1);
            return false;
        }

        void Parried()
        {
            weaponRot = G.R(-0.6f, 0, 0.8f);
            var away = G.Flat(transform.position - M.player.transform.position);
            knock = (away.magnitude > 0.01f ? away.normalized : -Fwd) * PARRY_KNOCK;
            Interrupt(1.5f);
            stunVisible = true;
        }

        /// 노란 강공격 준비: 몸을 웅크리며 부풀고, 빛이 빨려 들어오며, 바닥 원판이 범위까지 차오름
        void Charge(float k, float dt)
        {
            float e = 1f - Mathf.Pow(1f - k, 2f);
            weaponRot = G.R(0, 0, Mathf.Lerp(0f, -1.7f, e));
            body.localRotation = G.R(0, Mathf.Lerp(0f, 1.1f, e), 0);
            float shake = Mathf.Sin(t * (30f + 40f * k)) * 0.05f * k;
            body.localScale = new Vector3(1f + 0.18f * e + shake, 1f - 0.16f * e, 1f + 0.18f * e - shake);
            body.localPosition = new Vector3(body.localPosition.x, 0f, 0f);
            ringMat.SetColor("_BaseColor", new Color(1f, 0.82f, 0.15f, 0.3f + 0.55f * k));
            ring.localScale = Vector3.one * Mathf.Lerp(0.75f, 1f, e);
            disc.gameObject.SetActive(true);
            discMat.SetColor("_BaseColor", new Color(1f, 0.8f, 0.15f, 0.08f + 0.2f * k));
            disc.localScale = new Vector3(Mathf.Max(e, 0.02f), 1f, Mathf.Max(e, 0.02f));
            aura.gameObject.SetActive(true);
            auraMat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.2f, 0.06f + 0.32f * k));
            aura.localScale = Vector3.one * (0.8f + 0.5f * e + Mathf.Sin(t * 22f) * 0.06f * k);
            sparkT -= dt;
            if (sparkT <= 0f)
            {
                sparkT = Mathf.Lerp(0.09f, 0.03f, k);
                Fx.Converge(transform.position + Vector3.up * 0.7f, new Color(1f, 0.86f, 0.3f), 2.4f - k * 0.6f);
            }
        }

        void ChargeOff()
        {
            if (aura == null) return;
            aura.gameObject.SetActive(false);
            disc.gameObject.SetActive(false);
            body.localScale = Vector3.one;
        }
    }
}
