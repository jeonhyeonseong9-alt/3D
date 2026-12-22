using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 플레이어 공격 뒤에 남는 안개 잔상(사용자 2026-12-23). 셀수록 진하고 넓고 오래 남음: 평타 < 강화 평타 < 회전베기 · 물기.
    public class Mist : MonoBehaviour
    {
        class It { public Transform t; public Material m; public float age, dur; public Vector3 vel; }
        readonly List<It> live = new List<It>();
        readonly Stack<It> free = new Stack<It>();
        static Mist _i;
        static Mist I => _i ? _i : (_i = new GameObject("Mist").AddComponent<Mist>());

        static It Take(float kind, int power, Vector3 vel)
        {
            var it = I.free.Count > 0 ? I.free.Pop() : null;
            if (it == null)
            {
                it = new It { m = new Material(Toon.MistShader) };
                it.t = Toon.AddMat(I.transform, CartoonFx.Plane, it.m, Vector3.zero, false).transform;
            }
            it.age = 0f; it.vel = vel;
            it.dur = power == 0 ? 0.4f : power == 1 ? 0.65f : 0.95f;
            it.m.SetFloat("_Kind", kind); it.m.SetFloat("_T", 0f); it.m.SetFloat("_Seed", Random.value);
            it.m.SetFloat("_A", power == 0 ? 0.42f : power == 1 ? 0.62f : 0.78f);
            bool blood = Blood.Stained;
            it.m.SetColor("_Col", blood ? Blood.PALE : power == 0 ? G.C("fff1e2") : G.C("eef6ff"));
            it.m.SetColor("_Deep", blood ? G.C("c8506a") : power == 0 ? G.C("ffb59a") : power == 1 ? G.C("c79bff") : G.C("8fb8ff"));
            it.t.gameObject.SetActive(true);
            I.live.Add(it);
            return it;
        }

        /// 칼이 지나간 호를 따라. 판(pos · rot · scale)은 베기 이펙트와 같은 것을 씀. swept = 휘두른 각도(라디안)
        public static void Arc(Vector3 pos, Quaternion rot, Vector3 scale, float head, float swept, int power)
        {
            if (swept < 0.4f) return;
            var it = Take(0f, power, Vector3.up * 0.25f);
            it.t.SetPositionAndRotation(pos, rot); it.t.localScale = scale;
            it.m.SetVector("_Arc", new Vector4(power == 0 ? 0.3f : power == 1 ? 0.42f : 0.46f, Mathf.Min(swept, 6f), head, 0f));
        }

        /// 곧은 길(찌르기 · 물기 돌진)
        public static void Line(Vector3 a, Vector3 b, float halfW, int power)
        {
            var d = b - a; float len = d.magnitude;
            if (len < 0.3f) return;
            var cam = Camera.main;
            var it = Take(1f, power, Vector3.up * 0.25f);
            it.t.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(d / len, cam ? cam.transform.position - (a + b) * 0.5f : Vector3.up));
            it.t.localScale = new Vector3(halfW, 1f, len * 0.5f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int k = live.Count - 1; k >= 0; k--)
            {
                var it = live[k];
                it.age += dt;
                if (it.age >= it.dur) { it.t.gameObject.SetActive(false); live.RemoveAt(k); free.Push(it); continue; }
                it.t.position += it.vel * dt;
                it.m.SetFloat("_T", it.age / it.dur);
            }
        }

        void OnDestroy() { foreach (var it in live) Destroy(it.m); foreach (var it in free) Destroy(it.m); }
    }
}
