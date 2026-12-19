using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 아주 작은 트윈 실행기(Godot create_tween 대신). 게임 시간(Time.timeScale 영향)으로 돌아갑니다.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class Tw : MonoBehaviour
    {
        class Job { public UnityEngine.Object owner; public bool hasOwner; public float delay, dur, t; public Action<float> step; public Action done; public bool unscaled; }
        static Tw _i;
        readonly List<Job> jobs = new List<Job>();
        readonly List<Job> add = new List<Job>();

        static Tw I
        {
            get
            {
                if (_i == null) _i = new GameObject("Tw").AddComponent<Tw>();
                return _i;
            }
        }

        /// step(k): k = 0~1. owner가 사라지면 조용히 멈춤.
        public static void Run(UnityEngine.Object owner, float dur, Action<float> step, Action done = null, float delay = 0f, bool unscaled = false)
        {
            I.add.Add(new Job { owner = owner, hasOwner = owner != null, dur = Mathf.Max(dur, 0.0001f), step = step, done = done, delay = delay, unscaled = unscaled });
        }

        public static void After(UnityEngine.Object owner, float t, Action done) => Run(owner, t, null, done);

        public static void Clear() { if (_i) { _i.jobs.Clear(); _i.add.Clear(); } }

        void Update()
        {
            if (add.Count > 0) { jobs.AddRange(add); add.Clear(); }
            for (int i = jobs.Count - 1; i >= 0; i--)
            {
                var j = jobs[i];
                if (j.hasOwner && j.owner == null) { jobs.RemoveAt(i); continue; }
                float dt = j.unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
                if (j.delay > 0f) { j.delay -= dt; continue; }
                j.t += dt;
                float k = Mathf.Clamp01(j.t / j.dur);
                j.step?.Invoke(k);
                if (k >= 1f)
                {
                    jobs.RemoveAt(i);
                    j.done?.Invoke();
                }
            }
        }
    }
}
