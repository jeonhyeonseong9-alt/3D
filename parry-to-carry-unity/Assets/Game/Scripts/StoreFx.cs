using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 에셋 스토어 이펙트(Cartoon FX Remaster Free · Hit Impact Effects FREE)를 띄움. 사용자 결정 2026-12-22:
    ///   평타 · 강화 평타 = Hit 1(주황 · 분홍 별빛, 안개 겹 뺌) · 패링 = 원래 노랑 빛 + Hit 3(분홍 고리 · 붉은 칼선) ·
    ///   차징 패링 = Hit 4(빨강 · 파랑 고리, 흰 번쩍임 없음) · 회전베기 = CFXR 파랑 빛 + 노랑 · 분홍 · 보라 겹.
    /// 에셋은 저장소에 넣지 않으므로(표준 EULA) Resources/StoreFxLib.asset의 참조로 찾고(에디터는 경로로도 찾음),
    /// 없거나 Enabled = false면 false → 부르는 쪽이 원래 이펙트를 씀.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class StoreFx
    {
        public static bool Enabled = true;
        public static bool UseBlood;   // 혈흔 터짐 CFXR 피(아직 시안: 기본 꺼짐)

        const string CFXR = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/";
        const string HIE = "Assets/Travis Game Assets/Hit Impact Effects/Prefabs/";
        public const string HIT = HIE + "Hits/Hit_01";                                   // 평타: 주황 · 분홍 별빛
        public const string PARRY = HIE + "Hits/Hit_03";                                 // 패링: 분홍 고리 + 붉은 칼선
        public const string CPARRY = HIE + "Hits/Hit_04";                                // 차징 패링: 빨강 · 파랑 고리
        public const string BIG = CFXR + "Impacts/CFXR Hit D 3D (Yellow)";               // 강화 평타: 노랑 원 + 가시
        public const string SPIN = CFXR + "Impacts/CFXR Impact Glowing HDR (Blue)";      // 회전베기: 파랑 빛
        public const string GLINT = HIE + "Hits/Hit_02";                                 // 흰 빛 구슬 + 빛줄기(겹용)
        public const string BLOOD = CFXR + "Liquids/CFXR2 Blood Shape Splash";           // 혈흔 터짐
        public static string[] ALL = new[] { HIT, PARRY, CPARRY, BIG, SPIN, GLINT, BLOOD };   // readonly · 짧은 배열 초기화 금지(AutoStaticsCleanup 생성기가 그대로 옮겨 깨짐)

        public const float PARRY_SCALE = 5.4f, CPARRY_SCALE = 7f, HIT_SCALE = 4.5f, BIG_SCALE = 5.2f, SPIN_SCALE = 2f;   // 강화 평타도 평타 히트(조금 크게, 사용자 2026-12-22)

        static Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
        static StoreFxLib lib;

        static GameObject Find(string key)
        {
            if (cache.TryGetValue(key, out var pf) && pf) return pf;
            if (!lib) lib = Resources.Load<StoreFxLib>("StoreFxLib");
            if (lib != null && lib.keys != null)
                for (int i = 0; i < lib.keys.Length && i < lib.prefabs.Length; i++)
                    if (lib.keys[i] == key) { pf = lib.prefabs[i]; break; }
#if UNITY_EDITOR
            if (!pf) pf = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(key + ".prefab");
#endif
            cache[key] = pf;
            return pf;
        }

        /// 이펙트 하나를 pos에 띄움(카메라 쪽을 봄). scale = 크기 배율, tint가 있으면 입자 시작 색을 그 색으로(알파는 그대로). 띄웠으면 true.
        public static bool Spawn(string key, Vector3 pos, float scale = 1f, Color? tint = null, Quaternion? rotation = null)
        {
            if (!Enabled) return false;
            var pf = Find(key);
            if (!pf) return false;
            var cam = Camera.main;
            var rot = rotation ?? (cam ? Quaternion.LookRotation(cam.transform.position - pos) : Quaternion.identity);
            var g = Object.Instantiate(pf, pos, rot);
            foreach (var tr in g.GetComponentsInChildren<Transform>(true))   // 안개(연기 · 아지랑이) 겹은 뺌(사용자 2026-12-22)
                if (tr != g.transform && (tr.name.Contains("Smoke") || tr.name.Contains("Haze"))) tr.gameObject.SetActive(false);
            g.transform.localScale = Vector3.one * scale;
            foreach (var ps in g.GetComponentsInChildren<ParticleSystem>())
            {
                var m = ps.main;
                m.scalingMode = ParticleSystemScalingMode.Hierarchy;
                m.useUnscaledTime = true;   // 히트스톱 · 슬로우 중에도 터지는 모양이 보이게(멈춘 시간이면 첫 프레임 점으로만 남음)
                if (tint.HasValue)
                {
                    var c = tint.Value;
                    var sc = m.startColor;
                    float a = sc.mode == ParticleSystemGradientMode.Color ? sc.color.a : 1f;
                    m.startColor = new Color(c.r, c.g, c.b, a);
                }
            }
            Object.Destroy(g, 3f);
            return true;
        }

        /// 회전베기: 파랑 빛 가운데 + 노랑 가시 + 분홍 · 보라 고리 + 흰 빛줄기(Hi-Fi Rush처럼 한 이펙트에 여러 색).
        public static bool Spin(Vector3 c)
        {
            if (!Spawn(SPIN, c, SPIN_SCALE)) return false;
            Spawn(BIG, c, 1.5f);
            Spawn(PARRY, c, 9f, Fx.C_PINK);
            Spawn(CPARRY, c + Vector3.up * 0.1f, 8f, PURPLE);
            Spawn(GLINT, c, 4f);
            return true;
        }

        public static Color PURPLE = G.C("9b5cff");   // readonly 금지(AutoStaticsCleanup 생성기)

#if UNITY_EDITOR
        /// 에디터에서 한 번: Resources/StoreFxLib.asset을 만들거나 고침(빌드에서도 프리팹을 찾게).
        public static string BuildLib()
        {
            const string path = "Assets/Game/Resources/StoreFxLib.asset";
            var l = UnityEditor.AssetDatabase.LoadAssetAtPath<StoreFxLib>(path);
            bool create = l == null;
            if (create) l = ScriptableObject.CreateInstance<StoreFxLib>();
            l.keys = ALL;
            l.prefabs = new GameObject[ALL.Length];
            int found = 0;
            for (int i = 0; i < ALL.Length; i++)
            {
                l.prefabs[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ALL[i] + ".prefab");
                if (l.prefabs[i]) found++;
            }
            if (create) UnityEditor.AssetDatabase.CreateAsset(l, path);
            else UnityEditor.EditorUtility.SetDirty(l);
            UnityEditor.AssetDatabase.SaveAssets();
            lib = null; cache.Clear();
            return "lib " + found + "/" + ALL.Length;
        }
#endif
    }
}
