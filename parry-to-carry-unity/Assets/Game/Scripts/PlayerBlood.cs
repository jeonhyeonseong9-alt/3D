using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 혈인 「피로 물든」 쪽 플레이어: 겉모습(검붉은 검 · 길어지는 검 · 가시 · 뿔 · 찢어진 망토 · 회피 궤적 색),
    /// 부가 능력 동작(돌려베기 · 찌르기 · 뱀파이어 물기 돌진).
    public partial class Player
    {
        const float BITE_START = 0.06f, BITE_DASH = 0.2f, BITE_END = 0.45f;

        Transform bladeRoot, headT;
        Renderer capeR;
        readonly List<GameObject> bloodParts = new List<GameObject>();
        int atkKind;           // 0 보통 · 2 돌려베기 · 3 찌르기(부가 능력 콤보)
        float biteT = -1f;
        bool biteHit;
        Vector3 biteDir, biteFrom;
        BloodJaws jaws;
        float bloodFlash;

        public bool Biting => biteT >= 0f;

        /// 다음 평타를 받는 시점. 부가 능력 콤보 휘두르기는 조금 빨리 이어짐(0.32 → 0.25초).
        float Chain => Blood.Awakened && !atkBig && !atkSpin ? 0.25f : ATK_CHAIN;

        /// E: 피로 물든
        public void PressFrenzy()
        {
            if (parryOnly || finisher || hp <= 0) return;
            Blood.UseFrenzy(this);
        }

        /// 피로 물든 겉모습. flash = 방금 써서 검이 확 빛남.
        public void ApplyBloodLook(bool flash)
        {
            int uses = Blood.On ? Blood.uses : 0;
            if (bladeRoot) bladeRoot.localScale = new Vector3(1f, Blood.ReachMul, 1f);   // 사거리만큼 검이 길어짐
            float red = Mathf.Clamp01(uses / 4f);
            bladeMat.SetColor("_BaseColor", Color.Lerp(bladeBase, Blood.CRIMSON, 0.75f * red));
            if (bladeEdgeMat) bladeEdgeMat.SetColor("_BaseColor", Color.Lerp(edgeBase, Blood.SCARLET, 0.7f * red));
            if (flash) bloodFlash = 1f;
            if (trailCol)
            {
                var g = new Gradient();
                if (uses > 0)
                    g.SetKeys(new[] { new GradientColorKey(Blood.PALE, 0f), new GradientColorKey(Blood.CRIMSON, 0.45f), new GradientColorKey(Blood.WINE, 1f) },
                        new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0f, 1f) });
                else
                    g.SetKeys(new[] { new GradientColorKey(Fx.C_WHITE, 0f), new GradientColorKey(Fx.C_CYAN, 0.45f), new GradientColorKey(Fx.C_PINK, 1f) },
                        new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0f, 1f) });
                trailCol.colorGradient = g;
            }
            if (Blood.On && uses >= Blood.AWAKE_USES && bloodParts.Count == 0) BuildAwakened();
            if (!flash) SetBladeGlow(Blood.SCARLET, uses > 0 ? 0.8f : 0f);
        }

        /// 판 초기화: 기본 겉모습으로
        void ClearBloodLook()
        {
            foreach (var g in bloodParts) if (g) Destroy(g);
            bloodParts.Clear();
            if (capeR) capeR.enabled = true;
            TintAsterCape(false);
            biteT = -1f; atkKind = 0; bloodFlash = 0f;
            if (jaws) Destroy(jaws.gameObject);
            if (bladeMat) ApplyBloodLook(false);
        }

        /// 4번째 피로 물든: 검의 빨간 가시 · 머리 위 빨간 뿔 2개 · 찢어진 빨간 망토
        void BuildAwakened()
        {
            var spike = Toon.Mat(Blood.CRIMSON, true, 0.4f, 0.015f);
            for (int i = 0; i < 5; i++)
                foreach (float sx in new[] { -1f, 1f })
                {
                    float y = 0.12f + i * 0.17f + (sx > 0 ? 0.08f : 0f);
                    var t = Toon.AddMat(bladeRoot, Toon.Cyl(0f, 0.035f, 0.14f, 4), spike, G.P(0.06f * sx, y, 0), false).transform;
                    t.localRotation = G.R(0, 0, -sx * 1.05f);   // 칼날 양옆으로 비스듬히 돋음
                    bloodParts.Add(t.gameObject);
                }
            var horn = Toon.Mat(G.C("c8143a"), true, 0.3f, 0.02f);
            foreach (float sx in new[] { -1f, 1f })
            {
                var root = Toon.Node(headT, "horn", HornPos(sx)).transform;
                root.localRotation = G.R(0.15f, 0, -0.4f * sx);
                var a = Toon.AddMat(root, Toon.Cyl(0.035f, 0.07f, 0.16f, 8), horn, G.P(0, 0.08f, 0), false).transform;
                var b = Toon.AddMat(root, Toon.Cyl(0f, 0.035f, 0.16f, 8), horn, G.P(0.025f * sx, 0.23f, 0), false).transform;
                b.localRotation = G.R(0, 0, -0.35f * sx);   // 끝이 바깥으로 휨
                bloodParts.Add(root.gameObject);
            }
            if (aster) { TintAsterCape(true); return; }   // 용사 모델: 원래 밑단이 찢어진 망토를 붉게
            if (capeR) capeR.enabled = false;
            var cm = Toon.Mat(G.C("b5122f"), true, 0f, 0.02f);
            var torn = Toon.AddMat(cape, TornCapeMesh(), cm, G.P(0, -0.02f, 0.1f), false).transform;
            torn.localRotation = G.R(-0.25f, 0, 0);   // 아래가 등 뒤로 벌어져야 치마에 묻히지 않음
            bloodParts.Add(torn.gameObject);
        }

        [System.NonSerialized] static Mesh _tornCape;

        /// 찢어진 망토: 아래 가장자리가 들쭉날쭉한 판(폭 0.56 · 길이 0.68, 두께 있음)
        static Mesh TornCapeMesh()
        {
            if (_tornCape) return _tornCape;
            var v = new List<Vector3>(); var t = new List<int>(); var col = new List<Color>();
            int n = 9;
            float[] cut = { 0.62f, 0.48f, 0.68f, 0.5f, 0.6f, 0.42f, 0.66f, 0.5f, 0.58f, 0.64f };
            for (int side = 0; side < 2; side++)
            {
                float z = side == 0 ? -0.018f : 0.018f;
                for (int i = 0; i <= n; i++)
                {
                    float x = Mathf.Lerp(-0.28f, 0.28f, (float)i / n) * (1f + 0.15f * 0f);
                    v.Add(new Vector3(x * 0.8f, 0f, z));
                    v.Add(new Vector3(x * 1.15f, -cut[i], -z * 0f + z));
                    col.Add(Color.white); col.Add(Color.white);
                }
            }
            int off = (n + 1) * 2;
            for (int i = 0; i < n; i++)
            {
                int a = i * 2, b = a + 2;
                t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });                                     // 뒤
                t.AddRange(new[] { off + a, off + a + 1, off + b, off + a + 1, off + b + 1, off + b });   // 앞
            }
            _tornCape = new Mesh { name = "tornCape" };
            _tornCape.SetVertices(v); _tornCape.SetColors(col); _tornCape.SetTriangles(t, 0);
            _tornCape.RecalculateNormals(); _tornCape.RecalculateBounds();
            return _tornCape;
        }

        /// 피로 물든 뒤 검 빛(강화 평타 준비는 선홍, 회전베기 준비는 형광 분홍으로 서로 구분)
        Color GlowCol => Blood.Stained ? (spinReady ? Blood.HOT : Blood.SCARLET) : (spinReady ? SPIN_COL : EMP_COL);

        void UpdateBloodLook(float dt)
        {
            if (bloodFlash <= 0f) return;
            bloodFlash = Mathf.Max(bloodFlash - dt * 1.6f, 0f);
            if (!empowered) SetBladeGlow(Blood.SCARLET, 0.8f + 4f * bloodFlash);
        }

        // ───────── 부가 능력 동작

        /// 칼날(+y)이 월드 방향 d를 가리키게 하는 sword의 로컬 회전
        Quaternion SwordToward(Vector3 d) => Quaternion.Inverse(sword.parent.rotation) * Quaternion.LookRotation(d.normalized, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);

        /// 찌르기 동작: 검을 뒤로 당겼다가 앞으로 곧게 내지름(몸도 앞으로 실림)
        void ThrustAnim()
        {
            float yaw;
            if (atkT < ATK_WIND)
            {
                float k = Mathf.Clamp01((atkT - atkT0) / Mathf.Max(ATK_WIND - atkT0, 0.001f));
                float e = Mathf.Sin(k * Mathf.PI * 0.5f);
                yaw = Mathf.Lerp(atkY0, 0.5f, e);
                sword.localRotation = Quaternion.Slerp(atkQ0, SwordToward(-Forward * 0.8f + Vector3.up * 0.35f), e);   // 칼끝을 뒤로 당김
                visRotX = 0.1f * e;
            }
            else if (atkT < ATK_SWEEP_END)
            {
                if (!atkSnd) { atkSnd = true; Sfx.Play("slash_big", Random.Range(1.05f, 1.15f)); }
                float k = (atkT - ATK_WIND) / (ATK_SWEEP_END - ATK_WIND);
                yaw = Mathf.Lerp(0.5f, -0.05f, G.EaseOutCubic(Mathf.Min(k * 2.2f, 1f)));
                sword.localRotation = Quaternion.Slerp(SwordToward(-Forward * 0.8f + Vector3.up * 0.35f), SwordToward(Forward), Mathf.Min(k * 3f, 1f));
                visRotX = Mathf.Lerp(0.1f, -0.28f, Mathf.Min(k * 3f, 1f));
            }
            else
            {
                yaw = -0.05f;
                sword.localRotation = SwordToward(Forward);
                visRotX = Mathf.Lerp(visRotX, 0f, 0.1f);
            }
            swing.localRotation = G.R(0, yaw, 0);
            visRotZ = 0f;
        }

        /// 돌려베기(콤보 3타): 몸을 한 바퀴 돌리며 둘레를 벰. 혈흔을 터뜨리지 못함.
        void DoTurn()
        {
            float r = 2.6f * Blood.ReachMul;
            bool hit = false;
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead) continue;
                var to = G.Flat(e.transform.position - transform.position);
                if (to.magnitude > r + e.radius) continue;
                Blood.Hit(e, G.Roll(Blood.DMG_TURN) + Blood.BonusDmg, to.magnitude > 0.01f ? to.normalized : Forward, true, heavy: false, spin: false, flinch: false);   // 콤보는 평타: 적의 공격을 끊지 않음
                hit = true;
            }
            var c = transform.position + Vector3.up * 0.75f;
            { LinFx.BloodArc(c, visYaw, r, true, atkDir, true); LinFx.BloodArc(c, visYaw + Mathf.PI, r, true, atkDir, true); }
            Fx.Ring(transform.position + Vector3.up * 0.12f, Blood.CRIMSON, r, true);
            M.AddShake(0.25f);
            if (hit) M.OnPlayerHitEnemy(true);
        }

        /// 찌르기(콤보 4타): 앞으로 확 내지르는 좁고 긴 찌르기
        void DoThrust()
        {
            var fwd = Forward;
            float reach = 3.4f * Blood.ReachMul;
            push += fwd * 6f;
            bool hit = false;
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead) continue;
                var to = G.Flat(e.transform.position - transform.position);
                float along = Vector3.Dot(to, fwd), lat = Mathf.Abs(Vector3.Dot(to, new Vector3(fwd.z, 0, -fwd.x)));
                if (along < -0.3f || along > reach + e.radius || lat > 0.75f + e.radius) continue;
                Blood.Hit(e, G.Roll(Blood.DMG_THRUST) + Blood.BonusDmg, fwd, true, heavy: true, flinch: false);
                LinFx.RazorCuts(e.AimPoint, 2, 1.6f, true);
                hit = true;
            }
            LinFx.Thrust(transform.position + Vector3.up * 0.8f, fwd, reach);
            if (hit) M.OnPlayerHitEnemy(true);
        }

        /// 뱀파이어 물기(부가 능력 회전베기): 턱을 벌린 채 5m 돌진 → 끝에서 콱 물기
        void StartBite()
        {
            biteT = 0f;
            biteHit = false;
            biteDir = Forward;
            biteFrom = transform.position;
            if (jaws) Destroy(jaws.gameObject);
            jaws = BloodJaws.Open(transform);
            Sfx.Play("swoosh", 0.55f, -2f);
            Pose(PARRY_SWING, WIND_SWORD, 0.08f);
            M.stats["spin"]++;
        }

        /// 물기 진행. 돌진 중이면 속도를 돌려줌(아니면 null).
        Vector3? UpdateBite(float dt)
        {
            if (biteT < 0f) return null;
            biteT += dt;
            visRotX = Mathf.Lerp(visRotX, -0.32f, G.Damp(18f, dt));   // 앞으로 몸을 던짐
            if (biteT >= BITE_START + BITE_DASH && !biteHit) DoBite();
            if (biteT >= BITE_END) { biteT = -1f; Pose(REST_SWING, REST_SWORD, 0.2f); return null; }
            if (biteT >= BITE_START && biteT < BITE_START + BITE_DASH)
            {
                if (Random.value < 0.6f) Fx.Drop(transform.position + Vector3.up * Random.Range(0.4f, 1.1f), -biteDir * 2f + Vector3.up, Blood.CRIMSON, 0.06f);
                return biteDir * (Blood.BITE_LEN * Blood.ReachMul / BITE_DASH);
            }
            return Vector3.zero;
        }

        void DoBite()
        {
            biteHit = true;
            var end = transform.position;
            bool hit = false;
            foreach (var e in M.enemies.ToArray())
            {
                if (e == null || e.dead) continue;
                var ep = G.Flat(e.transform.position);
                var a = G.Flat(biteFrom); var b = G.Flat(end) + biteDir * 1.4f;   // 지나온 길 + 턱 앞
                var ab = b - a;
                float u = Mathf.Clamp01(Vector3.Dot(ep - a, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
                if (Vector3.Distance(ep, a + ab * u) > 1.3f + e.radius) continue;   // 턱 폭 2m에 맞춤
                Blood.Hit(e, G.Roll(Blood.DMG_BITE) + Blood.BonusDmg, biteDir, true, heavy: true, spin: true);
                hit = true;
            }
            if (jaws) jaws.Snap();
            var jp = end + biteDir * 1.25f + Vector3.up * 0.95f;   // 턱 가운데(섬광 · 빛줄기는 턱이 맡음)
            Sfx.Play("smash", 1.25f, -1f);
            Sfx.Play("slash_big", 0.7f, -4f);
            Fx.Burst(jp, Blood.CRIMSON, 26, 7f, 0.08f, 0.5f);
            Fx.Burst(jp, Blood.HOT, 10, 5f, 0.06f, 0.4f);
            LinFx.BloodSplat(jp, 1.3f);
            M.AddShake(0.45f);
            if (hit)
            {
                M.OnPlayerHitEnemy(true);
                if (Random.value < Blood.BITE_HEAL_P && hp < MAX_HP)
                {
                    hp++;
                    Sfx.Play("heal", 1f, -4f);
                    M.hud.PopText(Chest + Vector3.up, "+1", Blood.HOT, 0.9f);
                    M.stats["blood_heal"]++;
                }
            }
            if (M.botOn) Debug.Log($"PTC_BLOOD bite hit={hit}");
        }
    }

    public static partial class LinFx
    {
        /// 찌르기: 피로 된 창이 앞으로 확 뻗었다가(0.06초) 가늘어지며 사라짐. 속은 흰 심, 끝에서 피가 갈라져 튐.
        public static void Thrust(Vector3 from, Vector3 dir, float reach)
        {
            var rot = Quaternion.FromToRotation(Vector3.up, dir);   // 원뿔(끝이 +y)을 앞으로 눕힘
            foreach (var (r0, c, em, ext) in new[] { (0.13f, Blood.CRIMSON, 0.6f, 1f), (0.055f, Blood.PALE, 1.2f, 1.06f) })
            {
                var m = Toon.Mat(c, c != Blood.PALE, em, 0.02f);
                var g = Toon.AddMat(Fx.I.transform, Toon.Cyl(0f, 1f, 1f, 8), m, from, false);
                var t = g.transform;
                t.rotation = rot;
                t.localScale = Vector3.zero;
                Tw.Run(g, 0.32f, k =>
                {
                    float grow = G.EaseOutCubic(Mathf.Clamp01(k / 0.2f));
                    float thin = 1f - G.EaseInQuad(Mathf.Clamp01((k - 0.25f) / 0.75f));
                    float len = (reach - 0.35f) * ext * grow;
                    t.position = from + dir * (0.35f + len * 0.5f);   // 몸 앞(칼끝 쪽)에서 시작
                    t.localScale = new Vector3(r0 * thin, len, r0 * thin);
                }, () => { Object.Destroy(m); Object.Destroy(g.gameObject); });
            }
            for (int i = 0; i < 6; i++)   // 창을 따라 떨어지는 방울
                Fx.Drop(from + dir * Random.Range(0.4f, reach), dir * Random.Range(1f, 3f) + Vector3.up * Random.Range(0.5f, 2f), Blood.CRIMSON, Random.Range(0.05f, 0.08f));
            var tip = from + dir * reach;
            Tw.Run(null, 0.06f, null, () =>
            {
                for (int i = 0; i < 12; i++)
                {
                    var d = (dir + Random.insideUnitSphere * 0.9f).normalized;
                    Fx.Drop(tip, d * Random.Range(3f, 7f) + Vector3.up, i % 3 == 0 ? Blood.PALE : Blood.CRIMSON, Random.Range(0.06f, 0.11f));
                }
                Fx.Flare(tip, Blood.SCARLET, 1.6f);
                Fx.Ring(tip, Blood.HOT, 1.1f);
                LinFx.Splat(new Vector3(tip.x, 0.03f, tip.z), 0.8f, 1.6f);
            });
        }
    }
}
