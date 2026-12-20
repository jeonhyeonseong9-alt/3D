using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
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
        public const float INNER_R = 1.6f, OUTER_R = 3.2f, LOITER_R = 6.5f;
        public const int ENGAGE_MAX = 3;
        const float CAM_ARM = 6.8f, CAM_RETURN = 5f, MELEE_REST = 0.6f;
        const float SLOW_MIN = 0.58f, SLOW_IN = 0.07f, SLOW_HOLD = 0.1f, SLOW_TOTAL = 0.8f, CHAIN_WINDOW = 1.3f;
        static readonly float[] SLOW_CHAIN = { 1f, 0.45f, 0.2f };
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

        Transform camRig;
        Camera cam;
        float arm = CAM_ARM, shake, fovKick, t;
        Goblin melee;
        float meleeRest;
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
            Physics.IgnoreLayerCollision(CHAR_LAYER, CHAR_LAYER);   // Godot 판처럼 사람끼리는 부딪히지 않음(밀어내기는 직접)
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

        // ───────── 판 진행: 층 → 준비방 → 적 정리 → 출구 → 다음 층 (Godot 판 main.gd 흐름, 기획서 규칙)

        public const int FLOORS_PER_STAGE = 6;
        public int floor = 1;
        public Level level;
        public Dungeon D => level ? level.D : null;
        public bool prepDone;
        float introT;
        bool moving;   // 층을 옮기는 중(화면 어두워짐)

        public static int StageOf(int f) => (f - 1) / FLOORS_PER_STAGE + 1;
        public static int SubOf(int f) => (f - 1) % FLOORS_PER_STAGE + 1;
        public static string FloorName(int f) => $"{StageOf(f)}-{SubOf(f)}";
        /// 난이도 깊이: 층마다 2씩(Godot depth_of = 2f - 1)
        public static int DepthOf(int f) => 2 * f - 1;
        public static int RoomsFor(int f) => Mathf.Clamp(2 + (DepthOf(f) - 1) / 2, 2, 6);
        public static int EnemiesFor(int f) => Mathf.Min(5 + (int)(DepthOf(f) * 1.5f), 22);
        public int Remaining { get { int n = 0; foreach (var e in enemies) if (e && !e.dead) n++; return n; } }

        public void StartRun(int startFloor = 1)
        {
            foreach (var k in new List<string>(stats.Keys)) stats[k] = 0;
            player.ResetState();
            hud.HideDead();
            floor = startFloor;
            EnterFloor();
        }

        void EnterFloor()
        {
            foreach (var e in enemies) if (e) Destroy(e.gameObject);
            enemies.Clear();
            melee = null;
            slotTarget.Clear();
            Fx.Clear();
            if (level) { level.gameObject.SetActive(false); Destroy(level.gameObject); }
            var rng = new Rng(Random.Range(1, int.MaxValue));
            var d = new Dungeon();
            d.Generate(rng, "", RoomsFor(floor));
            level = Level.Build(d, rng);
            Physics.SyncTransforms();
            player.Teleport(level.startPos);
            player.inputEnabled = true;
            camYaw = 0f; camPitch = -0.62f;
            camRig.position = player.transform.position + Vector3.up * 1.1f;
            prepDone = false;
            SpawnEnemies(rng);
            state = "play";
            ResetTime();
            introT = 1f;
            hud.Banner(FloorName(floor), floor == 1 ? "준비방에서 나가면 문이 닫혀요" : "", G.C("ffd27a"), 1.6f);
            Sfx.Play("door", 1.1f, -4f);
        }

        /// 적 배치: 시작 방 밖의 방들에 고르게(방 크기에 비례), 출구·준비방 근처는 피함
        void SpawnEnemies(Rng rng)
        {
            int n = EnemiesFor(floor);
            int depth = DepthOf(floor);
            var cells = new List<Vector2Int>();
            var spawn = D.Center(D.spawnCell);
            foreach (var c in D.FloorCells())
            {
                if (D.IsChestCell(c) || D.IsPrepCell(c) || D.IsCorridor(c)) continue;
                if (D.RoomAt(c) == D.startRoom) continue;
                if (D.Openness(c) < 9) continue;
                var p = D.Center(c);
                if ((p - spawn).magnitude < 10f || (p - level.gatePos).magnitude < 4f) continue;
                cells.Add(c);
            }
            if (cells.Count == 0)   // 방이 하나뿐인 층: 시작 방 안쪽 깊은 곳
                foreach (var c in D.FloorCells())
                    if (!D.IsPrepCell(c) && !D.IsChestCell(c) && (D.Center(c) - spawn).magnitude > 8f) cells.Add(c);
            rng.Shuffle(cells);
            var used = new List<Vector3>();
            foreach (var c in cells)
            {
                if (enemies.Count >= n) break;
                var pos = D.Center(c) + new Vector3(rng.Range(-0.5f, 0.5f), 0, rng.Range(-0.5f, 0.5f));
                bool ok = true;
                foreach (var u in used) if ((u - pos).sqrMagnitude < 2.5f * 2.5f) { ok = false; break; }
                if (!ok) continue;
                pos = OnNav(pos, pos);
                used.Add(pos);
                var g = new GameObject("Goblin") { layer = CHAR_LAYER };
                g.transform.position = pos;
                var gb = g.AddComponent<Goblin>();
                gb.Build(depth);
                gb.FaceInstant(pos + new Vector3(rng.Range(-1f, 1f), 0, rng.Range(-1f, 1f)));
                gb.SetHome(pos);
                gb.atkCd = rng.Range(0.6f, 1.6f);
                enemies.Add(gb);
            }
        }

        void ClosePrep()
        {
            if (prepDone) return;
            prepDone = true;
            D.CloseDoor();
            level.ClosePrep();
            Sfx.Play("door", 1.3f, -2f);
        }

        void RoomCleared()
        {
            state = "cleared";
            level.OpenGate();
            if (player.hp < Player.MAX_HP) { player.hp++; Sfx.Play("heal", 1f, -4f); }
            hud.Banner("방 정리!", "출구가 열렸어요", G.C("ff9a4a"), 1.6f);
        }

        void NextFloor()
        {
            if (moving) return;
            moving = true;
            player.inputEnabled = false;
            Sfx.Play("door", 0.9f);
            hud.Fade(1f, 0.35f, () =>
            {
                floor++;
                EnterFloor();
                hud.Fade(0f, 0.45f, () => moving = false);
            });
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float rd = Time.unscaledDeltaTime;
            t += rd;
            HandleInput();
            UpdateTime();
            if (level == null) return;
            if (introT > 0f) introT -= dt;
            if (state == "play" || state == "cleared")
            {
                enemies.RemoveAll(e => e == null);
                UpdateTokens(dt);
                UpdateSlots();
                var pp = player.transform.position;
                // 준비방 문을 지나 북쪽으로 1.6m 넘어가면 창살이 닫힘
                if (!prepDone && D.doorCell.x >= 0 && pp.z - level.doorPos.z > 1.6f) ClosePrep();
                if (state == "play" && prepDone && Remaining == 0) RoomCleared();
                if (state == "cleared" && !moving && G.Flat(pp - level.gatePos).magnitude < 1.4f) NextFloor();
            }
        }

        // ───────── 길찾기 · 시야 (Unity NavMesh + 물리 광선)

        NavMeshPath _navPath;
        NavMeshPath navPath => _navPath ??= new NavMeshPath();   // 생성자(필드 초기화)에서 만들면 쓸 수 없는 객체가 됨
        const int WALL_MASK = 1 << 0;

        /// from에서 to로 가려면 지금 어느 쪽으로 걸어야 하는지(벽을 돌아가는 길). 길이 1인 수평 벡터.
        public Vector3 NavDir(Vector3 from, Vector3 to, int areas = Level.ENEMY_AREAS)
        {
            var straight = G.Flat(to - from);
            if (straight.sqrMagnitude < 0.0001f) return Vector3.zero;
            if (NavMesh.SamplePosition(from, out var a, 1.5f, areas) && !NavMesh.Raycast(a.position, to, out _, areas)) return straight.normalized;
            if (NavMesh.SamplePosition(from, out a, 1.5f, areas) && NavMesh.SamplePosition(to, out var b, 3f, areas)
                && NavMesh.CalculatePath(a.position, b.position, areas, navPath) && navPath.corners.Length > 1)
            {
                var c = navPath.corners;
                for (int i = 1; i < c.Length; i++)
                {
                    var d = G.Flat(c[i] - from);
                    if (d.sqrMagnitude > 0.09f) return d.normalized;
                }
            }
            return straight.normalized;
        }

        /// p를 적이 설 수 있는 가장 가까운 자리로(없으면 fallback)
        public Vector3 OnNav(Vector3 p, Vector3 fallback)
        {
            if (NavMesh.SamplePosition(p, out var h, 3f, Level.ENEMY_AREAS)) { var q = h.position; q.y = 0f; return q; }
            return fallback;
        }

        public float PathLen(Vector3 a, Vector3 b)
        {
            if (!NavMesh.CalculatePath(OnNav(a, a), OnNav(b, b), NavMesh.AllAreas, navPath) || navPath.status != NavMeshPathStatus.PathComplete) return 1e9f;
            float s = 0f; var c = navPath.corners;
            for (int i = 1; i < c.Length; i++) s += Vector3.Distance(c[i - 1], c[i]);
            return s;
        }

        public bool HasLos(Vector3 a, Vector3 b) => !Physics.Linecast(a + Vector3.up * 1.2f, b + Vector3.up * 1.2f, WALL_MASK, QueryTriggerInteraction.Ignore);

        const float SIGHT_R = 17.5f, SIGHT_COS = 0.34f, HEAR_R = 3.5f;

        /// 적이 플레이어를 볼 수 있나: 준비방을 나온 뒤에만, 앞쪽 시야각 안 + 벽에 안 가림(가까우면 소리로 앎)
        public bool CanSeePlayer(Goblin g)
        {
            if (!prepDone || introT > 0f || player.hp <= 0) return false;
            var to = G.Flat(player.transform.position - g.transform.position);
            float d = to.magnitude;
            if (d > SIGHT_R) return false;
            if (d > HEAR_R && Vector3.Dot(g.Fwd, to / Mathf.Max(d, 0.001f)) < SIGHT_COS) return false;
            return HasLos(g.transform.position, player.transform.position);
        }

        /// 한 마리가 알아채면 길로 12m 안의 동료가 0.5~1초 뒤에 따라 깨어남
        public void OnEnemyAlert(Goblin src)
        {
            Sfx.Play("warn", 1.4f, -14f);
            foreach (var e in enemies)
            {
                if (e == src || e.dead || e.alerted || e.hearT > 0f) continue;
                if ((e.transform.position - src.transform.position).magnitude > 12f) continue;
                if (PathLen(e.transform.position, src.transform.position) <= 12f) e.hearT = Random.Range(0.5f, 1f);
            }
        }

        void LateUpdate()
        {
            float rd = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float dt = Time.deltaTime;
            camRig.position = Vector3.Lerp(camRig.position, player.transform.position + Vector3.up * 1.1f, G.Damp(10f, dt));
            camRig.rotation = Quaternion.Euler(-camPitch * Mathf.Rad2Deg, camYaw * Mathf.Rad2Deg, 0f);
            // 카메라 팔: 벽에 막히면 바로 줄이고, 풀리면 부드럽게 다시 늘림
            float free = CAM_ARM;
            if (Physics.SphereCast(camRig.position, 0.3f, -camRig.forward, out var hit, CAM_ARM, WALL_MASK, QueryTriggerInteraction.Ignore))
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
            if (ms != null && ms.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && state != "dead")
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
            var pp = player.transform.position;
            // 알아챈 적 중 가까운 3마리만 안쪽 포위(공격 순서를 받음), 나머지는 6.5m 밖에서 서성임
            var near = new List<Goblin>();
            foreach (var e in enemies) if (!e.dead && e.alerted) near.Add(e);
            near.Sort((a, b) => (a.transform.position - pp).sqrMagnitude.CompareTo((b.transform.position - pp).sqrMagnitude));
            for (int i = 0; i < near.Count; i++) near[i].engaged = i < ENGAGE_MAX || near[i].hasToken;
            var list = new List<(Goblin g, float a)>();
            foreach (var e in near)
            {
                if (e.hasToken) continue;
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
            var p = pp + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (g.engaged ? OUTER_R : LOITER_R);
            return OnNav(p, g.transform.position);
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
