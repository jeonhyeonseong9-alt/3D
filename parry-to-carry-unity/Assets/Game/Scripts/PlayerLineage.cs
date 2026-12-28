using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 계열마다 다른 플레이어 쪽: 검 모양(기획서 표: 메아리 = 떠 있는 노란 링 3개, 혈인 = 기본 검, 태엽 = 맞물린 톱니, 유수검 = 흐르는 물)과
    /// 태엽의 빠른 평타 · 역행.
    public partial class Player
    {
        // ───────── 검 모양

        string lookOf;
        Transform lookRoot;
        readonly List<GameObject> bladeParts = new List<GameObject>();   // 기본 검날(톱니 · 물 검일 때 숨김)
        readonly List<Material> lookMats = new List<Material>();          // 칼날처럼 빛나야 하는 재질
        readonly List<Mesh> lookMeshes = new List<Mesh>();                // 매 프레임 바뀌는 메시(물 검)
        System.Action<float> lookTick;
        Color lookGlow; float lookEnergy, lookKick;

        /// 고른 계열의 검 모양으로 바꿈(null = 기본 검)
        public void ApplyLineageLook(string lin)
        {
            if (lookOf == lin) return;
            lookOf = lin;
            if (bladeParts.Count == 0) foreach (Transform c in bladeRoot) bladeParts.Add(c.gameObject);
            if (lookRoot) { lookRoot.gameObject.SetActive(false); lookRoot.SetParent(null); Destroy(lookRoot.gameObject); }   // 바로 떼어 냄(같은 프레임에 검을 복사할 때 섞이지 않게)
            foreach (var m in lookMats) if (m) Destroy(m);
            lookMats.Clear(); lookRoot = null; lookTick = null; lookKick = 0f;
            foreach (var m in lookMeshes) if (m) Destroy(m);
            lookMeshes.Clear();
            bool own = lin == Lineage.CLOCK || lin == Lineage.FLOW;
            foreach (var g in bladeParts) if (g) g.SetActive(!own);
            if (lin == Lineage.ECHO) BuildEchoRings();
            else if (lin == Lineage.CLOCK) BuildClockBlade();
            else if (lin == Lineage.FLOW) BuildWaterBlade();
            SetBladeGlow(GlowCol, empowered ? 2.6f : 0f);
        }

        Material LookMat(Color c, float em = 0f)
        {
            var m = Toon.Mat(c, true, em, 0.01f);
            lookMats.Add(m);
            return m;
        }

        /// 태엽 한 칸 감길 때처럼 잠깐 빨라짐
        public void LookKick(float k) => lookKick = Mathf.Max(lookKick, k);

        void UpdateLook(float dt)
        {
            lookKick = Mathf.MoveTowards(lookKick, 0f, dt * 1.4f);
            lookTick?.Invoke(dt);
        }

        /// 메아리: 노란 링 3개가 반지처럼 검에 끼워진 채 둥둥 떠 있음
        void BuildEchoRings()
        {
            lookRoot = Toon.Node(bladeRoot, "echoRings", Vector3.zero).transform;
            var gold = Toon.Mat(G.C("ffd23a"), true, 0.25f, 0.012f);
            var rings = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                rings[i] = Toon.AddMat(lookRoot, Toon.Torus(0.125f, 0.165f, 28, 8), gold, new Vector3(0f, 0.26f + 0.27f * i, 0f), false).transform;
                rings[i].localScale = Vector3.one * (1.12f - 0.14f * i);
            }
            lookTick = dt =>
            {
                for (int i = 0; i < 3; i++)
                {
                    float w = time * 2.2f + i * 1.3f;
                    rings[i].localPosition = new Vector3(0f, 0.26f + 0.27f * i + Mathf.Sin(w) * 0.035f, 0f);
                    rings[i].localRotation = Quaternion.Euler(Mathf.Sin(w * 0.8f) * 9f, 0f, Mathf.Cos(w * 0.7f) * 9f);
                }
            };
        }

        /// 태엽: 크기가 다른 톱니 다섯 개가 서로 맞물려 검 모양. 모인 차징 패링 수만큼 아래쪽 톱니가 빛나고, 다 모이면 빨리 돎.
        void BuildClockBlade()
        {
            lookRoot = Toon.Node(bladeRoot, "clockBlade", Vector3.zero).transform;
            var steel = LookMat(G.C("8d6b46"));
            Toon.AddMat(lookRoot, Toon.Box(new Vector3(0.045f, 0.98f, 0.035f)), steel, new Vector3(0f, 0.49f, 0f), false);
            var tip = Toon.AddMat(lookRoot, Toon.Cyl(0f, 0.075f, 0.3f, 4), LookMat(ClockFx.PALE), new Vector3(0f, 1.09f, 0f), false).transform;
            tip.localScale = new Vector3(1f, 1f, 0.45f);
            tip.localRotation = Quaternion.Euler(0f, 45f, 0f);
            float[] rs = { 0.17f, 0.14f, 0.118f, 0.096f, 0.076f };
            int[] teeth = { 14, 12, 10, 8, 7 };
            var cols = new[] { ClockFx.BRASS, ClockFx.BRONZE, ClockFx.PALE, ClockFx.BRASS, ClockFx.BRONZE };
            var gears = new Transform[5]; var mats = new Material[5];
            float y = 0.12f;
            for (int i = 0; i < 5; i++)
            {
                if (i > 0) y += rs[i - 1] + rs[i] - 0.03f;
                mats[i] = LookMat(cols[i]);
                gears[i] = Toon.AddMat(lookRoot, ClockFx.Gear(rs[i], teeth[i], 0.05f, 0.34f), mats[i], new Vector3(i % 2 == 0 ? 0.022f : -0.022f, y, i % 2 == 0 ? 0.012f : -0.012f), false).transform;
                Toon.AddMat(gears[i], Toon.Sphere(rs[i] * 0.3f, 10), steel, Vector3.zero, false);
            }
            var ang = new float[5];
            lookTick = dt =>
            {
                float sp = (Clock.Ready ? 150f : 45f) + (empowered ? 90f : 0f) + 700f * lookKick;
                for (int i = 0; i < 5; i++)
                {
                    ang[i] += (i % 2 == 0 ? 1f : -1f) * sp * (0.17f / rs[i]) * dt;
                    gears[i].localRotation = Quaternion.Euler(0f, 0f, ang[i]);
                    float lit = i < Clock.count ? (Clock.Ready ? 0.75f + 0.25f * Mathf.Sin(time * 7f) : 0.55f) : 0f;   // 정지까지 모인 수
                    mats[i].SetColor("_EmissionColor", lookGlow * lookEnergy * 0.45f + ClockFx.BRASS * lit);
                }
            };
        }

        // ───────── 태엽

        float atkRate = 1f;    // 공격 동작 빠르기(풀린 태엽 = 2.2배)
        bool atkFast;          // 풀린 태엽의 빠른 평타
        bool atkLast;          // 맞물린 톱니: 이번이 마지막 빠른 평타(두 번 맞은 것으로 침)

        /// 역행: 그 자리 · 그 체력(half = 하트 반 칸 수)으로. move = false면 체력만(보스 연출 구간).
        public void BackTo(Vector3 to, int half, bool move)
        {
            CancelAttack();
            EndCharge();
            parryOn = false; cwinT = 0f; staggerT = 0f; parryBuffer = 0f; parryCd = 0f;
            hp = Mathf.Clamp(half, 1, MAX_HP);
            invuln = parryOnly ? 0f : 0.8f;   // 난타 중에는 무적 없음(다음 타도 패링해야 함)
            squash = 0.2f;
            Pose(REST_SWING, REST_SWORD, 0.1f);
            if (!move) return;
            dodgeT = 0f; dodgeRec = 0f; DashTrail.End();
            Teleport(new Vector3(to.x, 0f, to.z));
        }
    }
}
