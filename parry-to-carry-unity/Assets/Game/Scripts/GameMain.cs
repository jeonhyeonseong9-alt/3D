using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ptc
{
    /// Unity 맛보기 판의 게임 전체. 방 하나에서 고블린 무리가 끝없이 나옵니다.
    /// Godot 판 main.gd의 카메라·공격 토큰·멈칫/슬로우·패링 연출을 옮김.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class GameMain : MonoBehaviour
    {
        public static GameMain I;
        public const float INNER_R = 1.6f, OUTER_R = 3.2f;
        const float CAM_ARM = 6.8f, CAM_RETURN = 5f, MELEE_REST = 0.6f;
        const float SLOW_MIN = 0.58f, SLOW_IN = 0.07f, SLOW_HOLD = 0.1f, SLOW_TOTAL = 0.8f, CHAIN_WINDOW = 1.3f;
        static readonly float[] SLOW_CHAIN = { 1f, 0.45f, 0.2f };
        const float ROOM = 14f;   // 방 반지름(가로세로 28m)
        public const int CHAR_LAYER = 2;   // Ignore Raycast: 카메라 팔이 캐릭터에 걸리지 않게

        public Player player;
        public readonly List<Goblin> enemies = new List<Goblin>();
        public Hud hud;
        public string state = "play";
        public float camYaw, camPitch = -0.62f;   // camYaw: Unity yaw(라디안), camPitch: Godot 값(음수 = 내려다봄)
        public bool botOn;
        public string forceKind = "";   // 테스트용: "red"/"yellow"로 고정
        public float mouseSens = 1f;
        public readonly Dictionary<string, int> stats = new Dictionary<string, int>();
        public int wave;

        Transform camRig;
        Camera cam;
        float arm = CAM_ARM, shake, fovKick, t;
        Goblin melee;
        float meleeRest, waveT = -1f;
        readonly List<Light> torches = new List<Light>();
        // 시간 연출
        float hsEnd, slowStart = -1f, slowMin = SLOW_MIN, slowTotal = SLOW_TOTAL, slowFrom = 1f, lastParry = -10f;
        int parryChain;
        readonly Dictionary<Goblin, float> slotTarget = new Dictionary<Goblin, float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<GameMain>() == null) new GameObject("PtcGame").AddComponent<GameMain>();
        }

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 120;
            foreach (var k in new[] { "kills", "parry", "parry_charged", "hurt", "big_hits", "spin" }) stats[k] = 0;
            SetupEnv();
            BuildRoom();
            var pg = new GameObject("Player") { layer = CHAR_LAYER };
            player = pg.AddComponent<Player>();
            player.Build();
            SetupCamera();
            hud = new GameObject("Hud").AddComponent<Hud>();
            hud.Build(this);
            gameObject.AddComponent<Bot>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-ptcbot") >= 0) botOn = true;
            StartRun();
        }

        // ───────── 환경

        void SetupEnv()
        {
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (l.type == LightType.Directional) l.gameObject.SetActive(false);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = G.C("6a5c9e") * 0.62f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = G.C("1c1530");
            RenderSettings.fogDensity = 0.025f;
            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.transform.rotation = Quaternion.Euler(62f, 28f, 0f);
            moon.color = G.C("a9b4ff");
            moon.intensity = 0.5f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.85f;
        }

        void BuildRoom()
        {
            var root = new GameObject("Room").transform;
            // 바닥: 2m 돌 타일(살짝 다른 두 색) + 틈새
            var under = Toon.Add(root, Toon.Box(new Vector3(ROOM * 2f + 2f, 0.2f, ROOM * 2f + 2f)), G.C("1d1828"), new Vector3(0, -0.12f, 0), false);
            under.gameObject.AddComponent<BoxCollider>();
            var tileA = Toon.Mat(G.C("463c5e"), false); var tileB = Toon.Mat(G.C("3e3554"), false);
            for (int x = -7; x <= 7; x++)
                for (int z = -7; z <= 7; z++)
                {
                    var tile = Toon.AddMat(root, Toon.Box(new Vector3(1.92f, 0.1f, 1.92f)), ((x + z) & 1) == 0 ? tileA : tileB, new Vector3(x * 2f, -0.05f, z * 2f));
                    tile.shadowCastingMode = ShadowCastingMode.Off;
                }
            // 벽
            var wallMat = Toon.Mat(G.C("5a4d78"), true, 0f, 0.04f);
            var capMat = Toon.Mat(G.C("6e5f93"), true, 0f, 0.04f);
            const float H = 3.6f;
            void Wall(Vector3 c, Vector3 s)
            {
                var w = Toon.AddMat(root, Toon.Box(s), wallMat, c);
                w.gameObject.AddComponent<BoxCollider>();
                Toon.AddMat(w.transform, Toon.Box(new Vector3(s.x + 0.2f, 0.25f, s.z + 0.2f)), capMat, new Vector3(0, s.y * 0.5f, 0));
            }
            Wall(new Vector3(0, H / 2, ROOM + 0.5f), new Vector3(ROOM * 2f + 2f, H, 1f));
            Wall(new Vector3(0, H / 2, -ROOM - 0.5f), new Vector3(ROOM * 2f + 2f, H, 1f));
            Wall(new Vector3(ROOM + 0.5f, H / 2, 0), new Vector3(1f, H, ROOM * 2f));
            Wall(new Vector3(-ROOM - 0.5f, H / 2, 0), new Vector3(1f, H, ROOM * 2f));
            // 기둥 4개
            var pillarMat = Toon.Mat(G.C("62548a"), true, 0f, 0.04f);
            foreach (var p in new[] { new Vector3(8f, 0, 8f), new Vector3(-8f, 0, 8f), new Vector3(8f, 0, -8f), new Vector3(-8f, 0, -8f) })
            {
                var pl = Toon.AddMat(root, Toon.Cyl(0.6f, 0.7f, H, 12), pillarMat, p + Vector3.up * H / 2);
                var col = pl.gameObject.AddComponent<CapsuleCollider>();
                col.radius = 0.7f; col.height = H;
                Toon.AddMat(pl.transform, Toon.Box(new Vector3(1.7f, 0.3f, 1.7f)), capMat, new Vector3(0, -H / 2 + 0.15f, 0));
            }
            // 횃불(벽마다 둘)
            foreach (var (pos, nrm) in new[] {
                (new Vector3(-5.5f, 2.2f, ROOM), Vector3.back), (new Vector3(5.5f, 2.2f, ROOM), Vector3.back),
                (new Vector3(-5.5f, 2.2f, -ROOM), Vector3.forward), (new Vector3(5.5f, 2.2f, -ROOM), Vector3.forward),
                (new Vector3(ROOM, 2.2f, -5.5f), Vector3.left), (new Vector3(ROOM, 2.2f, 5.5f), Vector3.left),
                (new Vector3(-ROOM, 2.2f, -5.5f), Vector3.right), (new Vector3(-ROOM, 2.2f, 5.5f), Vector3.right) })
            {
                var tr = Toon.Node(root, "torch", pos + nrm * 0.15f).transform;
                Toon.Add(tr, Toon.Cyl(0.06f, 0.04f, 0.5f, 8), G.C("8a5a3c"), Vector3.zero);
                Toon.Add(tr, Toon.Sphere(0.13f, 10), G.C("ffb35a"), new Vector3(0, 0.33f, 0), false, 3f);
                var lg = Toon.Node(tr, "light", new Vector3(0, 0.5f, 0) + nrm * 0.5f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point; l.color = G.C("ff9a3c"); l.range = 9f; l.intensity = 1.7f; l.shadows = LightShadows.None;
                torches.Add(l);
            }
        }

        void SetupCamera()
        {
            camRig = new GameObject("CamRig").transform;
            cam = Camera.main;
            if (cam == null) cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.transform.SetParent(camRig, false);
            cam.transform.localRotation = Quaternion.identity;
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.1f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = G.C("0c0912");
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            EnsureVolume();
            camRig.position = player.transform.position + Vector3.up * 1.1f;
        }

        /// 포스트 프로세싱: 템플릿의 전역 볼륨이 있으면 그대로 두고 블룸·톤매핑·비네트만 맞춤
        void EnsureVolume()
        {
            var vol = FindAnyObjectByType<Volume>();
            if (vol == null)
            {
                vol = new GameObject("Global Volume").AddComponent<Volume>();
                vol.isGlobal = true;
            }
            var prof = vol.profile != null ? vol.profile : (vol.profile = ScriptableObject.CreateInstance<VolumeProfile>());
            if (!prof.TryGet(out Bloom bloom)) bloom = prof.Add<Bloom>(true);
            bloom.active = true;
            bloom.intensity.Override(0.8f); bloom.threshold.Override(0.95f); bloom.scatter.Override(0.6f);
            if (!prof.TryGet(out Tonemapping tm)) tm = prof.Add<Tonemapping>(true);
            tm.active = true; tm.mode.Override(TonemappingMode.Neutral);
            if (!prof.TryGet(out ColorAdjustments ca)) ca = prof.Add<ColorAdjustments>(true);
            ca.active = true; ca.postExposure.Override(0.25f); ca.saturation.Override(8f);
            if (!prof.TryGet(out Vignette vg)) vg = prof.Add<Vignette>(true);
            vg.active = true; vg.intensity.Override(0.25f);
            foreach (var c in prof.components)
                if (c is DepthOfField || c is FilmGrain || c is MotionBlur || c is LensDistortion || c is ChromaticAberration) c.active = false;
        }

        // ───────── 판 진행

        public void StartRun()
        {
            foreach (var e in enemies) if (e) Destroy(e.gameObject);
            enemies.Clear();
            melee = null;
            foreach (var k in new List<string>(stats.Keys)) stats[k] = 0;
            wave = 0;
            player.transform.position = Vector3.zero;
            player.ResetState();
            player.inputEnabled = true;
            state = "play";
            ResetTime();
            hud.HideDead();
            waveT = 0.6f;
        }

        void SpawnWave()
        {
            wave++;
            int n = Mathf.Min(2 + wave, 5);
            for (int i = 0; i < n; i++)
            {
                Vector3 pos = Vector3.zero;
                for (int tries = 0; tries < 30; tries++)
                {
                    pos = new Vector3(Random.Range(-ROOM + 1.5f, ROOM - 1.5f), 0, Random.Range(-ROOM + 1.5f, ROOM - 1.5f));
                    if ((pos - player.transform.position).magnitude > 6.5f && Mathf.Abs(Mathf.Abs(pos.x) - 8f) + Mathf.Abs(Mathf.Abs(pos.z) - 8f) > 2f && pos.magnitude < 10f) break;
                }
                var g = new GameObject("Goblin") { layer = CHAR_LAYER };
                g.transform.position = pos;
                var gb = g.AddComponent<Goblin>();
                gb.Build(Mathf.Min(wave - 1, 6));
                gb.FaceInstant(player.transform.position);
                gb.reactT = 0.55f + i * 0.15f;
                gb.atkCd = 0.8f + i * 0.5f;
                enemies.Add(gb);
                Fx.Ring(pos + Vector3.up * 0.1f, G.C("b9a6ff"), 1.4f, true);
            }
            hud.Banner(wave == 1 ? "고블린 무리" : $"무리 {wave}", "패링으로 받아치세요", G.C("ffd27a"));
            Sfx.Play("warn", 0.7f, -6f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float rd = Time.unscaledDeltaTime;
            t += rd;
            HandleInput();
            UpdateTime();
            if (state == "play")
            {
                enemies.RemoveAll(e => e == null);
                UpdateTokens(dt);
                UpdateSlots();
                if (waveT > 0f)
                {
                    waveT -= dt;
                    if (waveT <= 0f) SpawnWave();
                }
            }
            for (int i = 0; i < torches.Count; i++)
                torches[i].intensity = 1.7f + Mathf.Sin(t * 9f + i * 1.7f) * 0.15f + Mathf.Sin(t * 23f + i) * 0.1f;
        }

        void LateUpdate()
        {
            float rd = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float dt = Time.deltaTime;
            camRig.position = Vector3.Lerp(camRig.position, player.transform.position + Vector3.up * 1.1f, G.Damp(10f, dt));
            camRig.rotation = Quaternion.Euler(-camPitch * Mathf.Rad2Deg, camYaw * Mathf.Rad2Deg, 0f);
            // 카메라 팔: 벽에 막히면 바로 줄이고, 풀리면 부드럽게 다시 늘림
            float free = CAM_ARM;
            if (Physics.SphereCast(camRig.position, 0.3f, -camRig.forward, out var hit, CAM_ARM, ~(1 << CHAR_LAYER), QueryTriggerInteraction.Ignore))
                free = Mathf.Max(hit.distance, 0.4f);
            arm = free < arm ? free : Mathf.Lerp(arm, free, G.Damp(CAM_RETURN, rd));
            shake = Mathf.Max(shake - rd * 2.4f, 0f);
            float s = shake * shake;
            cam.transform.localPosition = new Vector3(Random.Range(-1f, 1f) * s * 0.3f, Random.Range(-1f, 1f) * s * 0.3f, -arm);
            // 카메라가 머리에 0.8m보다 가까우면(벽·기둥에 등을 댔을 때) 캐릭터를 감춰 화면을 가리지 않게
            player.camHide = Vector3.Distance(cam.transform.position, player.transform.position + Vector3.up * 1.1f) < 0.8f;
            fovKick = Mathf.Max(fovKick - rd * 3f, 0f);
            cam.fieldOfView = 62f - fovKick * 9f;
        }

        void HandleInput()
        {
            var kb = Keyboard.current;
            var ms = Mouse.current;
            if (botOn) return;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            if (ms != null && ms.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && state == "play")
            {
                Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            }
            if (Cursor.lockState == CursorLockMode.Locked && ms != null)
            {
                var d = ms.delta.ReadValue();
                camYaw += d.x * 0.0035f * mouseSens;
                camPitch = Mathf.Clamp(camPitch + d.y * 0.003f * mouseSens, -1.25f, -0.15f);
            }
            if (kb != null && kb.rKey.wasPressedThisFrame && state == "dead") StartRun();
        }

        // ───────── 공격 토큰(근접 공격은 한 번에 한 마리) + 포위 자리

        void UpdateTokens(float dt)
        {
            if (melee != null && (melee.dead || !melee.hasToken)) melee = null;
            meleeRest -= dt;
            if (melee != null || meleeRest > 0f || player.hp <= 0) return;
            Goblin best = null;
            float bd = 1e9f;
            foreach (var e in enemies)
            {
                if (!e.WantsToken) continue;
                float d = (e.transform.position - player.transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = e; }
            }
            if (best) { melee = best; best.GrantToken(); }
        }

        public void ReleaseToken(Goblin g)
        {
            if (melee == g) { melee = null; meleeRest = MELEE_REST; }
        }

        /// 기다리는 적들을 플레이어 둘레에 고르게 나눠 세움(지금 서 있는 순서를 지키며 가장 덜 움직이게)
        void UpdateSlots()
        {
            var list = new List<(Goblin g, float a)>();
            var pp = player.transform.position;
            foreach (var e in enemies)
            {
                if (e.dead || e.hasToken) continue;
                var d = e.transform.position - pp;
                list.Add((e, Mathf.Atan2(d.z, d.x)));
            }
            slotTarget.Clear();
            int n = list.Count;
            if (n == 0) return;
            list.Sort((a, b) => a.a.CompareTo(b.a));
            float step = Mathf.PI * 2f / n;
            // 고른 간격 각도들을 얼마나 돌리면 지금 자리와 가장 가까운지(평균 차이)
            float sx = 0f, sy = 0f;
            for (int i = 0; i < n; i++)
            {
                float diff = list[i].a - i * step;
                sx += Mathf.Cos(diff); sy += Mathf.Sin(diff);
            }
            float off = Mathf.Atan2(sy, sx);
            for (int i = 0; i < n; i++) slotTarget[list[i].g] = off + i * step;
        }

        public Vector3 SlotWorld(Goblin g)
        {
            var pp = player.transform.position;
            if (!slotTarget.TryGetValue(g, out float a))
            {
                var d = G.Flat(g.transform.position - pp);
                a = Mathf.Atan2(d.z, d.x);
            }
            var p = pp + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * OUTER_R;
            p.x = Mathf.Clamp(p.x, -ROOM + 0.8f, ROOM - 0.8f);
            p.z = Mathf.Clamp(p.z, -ROOM + 0.8f, ROOM - 0.8f);
            return p;
        }

        public Vector3 Separation(Goblin g)
        {
            var v = Vector3.zero;
            foreach (var e in enemies)
            {
                if (e == g || e.dead) continue;
                var d = G.Flat(g.transform.position - e.transform.position);
                float m = d.magnitude;
                if (m < 1.4f && m > 0.001f) v += d / m * (1.4f - m);
            }
            return v;
        }

        public Vector3? NearestThreat(Vector3 from, float maxd)
        {
            Vector3? best = null;
            float bd = maxd;
            foreach (var e in enemies)
            {
                if (e.dead) continue;
                float d = Vector3.Distance(e.AimPoint, from);
                if (e.Telegraphing) d -= 3f;   // 공격 준비 중인 적을 먼저 봄
                if (d < bd) { bd = d; best = e.transform.position; }
            }
            return best;
        }

        // ───────── 사건

        public void OnParry(Vector3 pos, bool charged)
        {
            stats["parry"]++;
            if (charged) stats["parry_charged"]++;
            Sfx.Play("clash", Random.Range(0.96f, 1.06f), 1f);
            Fx.Flare(pos, new Color(1f, 0.85f, 0.45f), 5.5f);
            Fx.Burst(pos, G.C("ffe9a0"), 70, 11f, 0.07f, 0.7f);
            Fx.Burst(pos, G.C("ff6b6b"), 30, 7f, 0.05f, 0.5f);
            Fx.Ring(pos, G.C("ffd27a"), 3.2f);
            Fx.Ring(pos, Color.white, 2f);
            Fx.Ring(player.transform.position + Vector3.up * 0.1f, G.C("ffe9a0"), 3.6f, true);
            if (charged)
            {
                Fx.Ring(pos, Player.SPIN_COL, 4.2f);
                Fx.Burst(pos, Player.SPIN_COL, 50, 10f, 0.07f, 0.6f);
            }
            float now = Time.realtimeSinceStartup;
            parryChain = now - lastParry < CHAIN_WINDOW ? parryChain + 1 : 0;
            lastParry = now;
            hud.FlashParry(parryChain > 0 ? 0.3f : 0.55f);
            AddShake(0.5f);
            FovKick(0.6f);
            Hitstop(parryChain == 0 ? 0.08f : 0.05f);
            Slowmo(SLOW_CHAIN[Mathf.Min(parryChain, SLOW_CHAIN.Length - 1)]);
        }

        public void OnPlayerHitEnemy(bool big)
        {
            if (big) { stats["big_hits"]++; AddShake(0.4f); FovKick(0.4f); Hitstop(0.14f); }
            else { AddShake(0.15f); FovKick(0.15f); Hitstop(0.1f); }
        }

        public void OnPlayerHurt(int dmg)
        {
            stats["hurt"]++;
            Sfx.Play("hit");
            Sfx.Play("hit_enemy", 0.6f);
            AddShake(0.55f);
            FovKick(0.5f);
            hud.FlashHurt();
            hud.PopText(player.Chest + Vector3.up, "-" + dmg, G.C("ff6b6b"), 0.9f);
            if (player.hp <= 0) PlayerDied();
            else Hitstop(0.1f);
        }

        void PlayerDied()
        {
            state = "dead";
            player.inputEnabled = false;
            player.PlayDeath();
            ResetTime();
            Slowmo(1.6f);
            hud.ShowDead(this);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        public void OnEnemyDown(Goblin g)
        {
            stats["kills"]++;
            AddShake(0.25f);
            if (state != "play") return;
            foreach (var e in enemies) if (e && !e.dead) return;
            waveT = 1.8f;
            hud.Banner("무리 처치", "", G.C("9fe8a8"), 1.2f);
        }

        public void AddShake(float v) => shake = Mathf.Min(shake + v, 1f);
        public void FovKick(float v) => fovKick = Mathf.Max(fovKick, v);

        // ───────── 시간 연출(멈칫 + 슬로우). 실제 시간 기준으로 매 프레임 Time.timeScale을 정함.

        public void Hitstop(float dur) => hsEnd = Mathf.Max(hsEnd, Time.realtimeSinceStartup + dur);

        public void Slowmo(float depth = 1f)
        {
            if (depth <= 0.01f) return;
            slowFrom = SlowFactor();
            slowMin = Mathf.Lerp(1f, SLOW_MIN, depth);
            slowTotal = SLOW_TOTAL * (depth <= 1f ? Mathf.Lerp(0.55f, 1f, depth) : depth);
            slowStart = Time.realtimeSinceStartup;
        }

        float SlowFactor()
        {
            if (slowStart < 0f) return 1f;
            float tt = Time.realtimeSinceStartup - slowStart;
            if (tt >= slowTotal) { slowStart = -1f; return 1f; }
            if (tt < SLOW_IN) { float k = tt / SLOW_IN; return Mathf.Lerp(slowFrom, slowMin, 1f - (1f - k) * (1f - k)); }
            if (tt < SLOW_IN + SLOW_HOLD) return slowMin;
            float k2 = (tt - SLOW_IN - SLOW_HOLD) / (slowTotal - SLOW_IN - SLOW_HOLD);
            return Mathf.Lerp(slowMin, 1f, k2 * k2);
        }

        void UpdateTime()
        {
            float sf = SlowFactor();
            float ts = sf;
            if (Time.realtimeSinceStartup < hsEnd) ts = Mathf.Min(ts, 0.02f);
            Time.timeScale = ts;
            float deep = Mathf.Clamp01((1f - sf) / (1f - SLOW_MIN));
            Sfx.speed = Mathf.Lerp(1f, 0.7f, deep);
            hud.SetSlow(deep);
        }

        void ResetTime()
        {
            hsEnd = 0f; slowStart = -1f;
            Time.timeScale = 1f; Sfx.speed = 1f;
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            if (I == this) I = null;
        }
    }
}
