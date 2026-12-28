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
        // 메아리 「끌림」을 쥐고 있는 동안(몹몰이): 포위 원을 플레이어 바로 둘레로 좁힘. 끌려온 적이 제자리로 돌아가지 않고 붙어 있고, 안쪽 3마리는 그 자리에서 공격함.
        public const float HUDDLE_OUTER = 2.3f, HUDDLE_LOITER = 3.0f;
        public bool huddle;
        public float OuterR => huddle ? HUDDLE_OUTER : OUTER_R;
        public float LoiterR => huddle ? HUDDLE_LOITER : LOITER_R;
        const float CAM_ARM = 6.8f, BOSS_ARM = 8.4f, CAM_RETURN = 5f, MELEE_REST = 0.6f;
        float CamArm => (Level.Hall == 2 ? 9.6f : IsDuelFloor ? BOSS_ARM : CAM_ARM) + 0.5f * G.Smooth(moodK);   // 보스 층: 녹타가 커서 카메라를 조금 뒤로
        const float AIR_PITCH = -0.22f, BARRAGE_CAM_RATE = 5f;   // 공중의 녹타를 볼 때 기울기(덜 내려다봄) · 난타 중 카메라가 녹타 쪽으로 도는 빠르기
        float camAir;
        Vector3 camAirOff;
        const float SLOW_MIN = 0.58f, SLOW_IN = 0.07f, SLOW_HOLD = 0.1f, SLOW_TOTAL = 0.8f, CHAIN_WINDOW = 1.3f;
        static readonly float[] SLOW_CHAIN = { 1f, 0.45f, 0.2f };
        public const int CHAR_LAYER = 2;   // Ignore Raycast: 카메라 팔이 캐릭터에 걸리지 않게

        public Player player;
        public readonly List<Enemy> enemies = new List<Enemy>();
        public Hud hud;
        public string state = "play";
        float domePan; bool hallPan; const float DOME_PAN = 2.7f;
        public float camYaw, camPitch = -0.34f;   // camYaw: Unity yaw(라디안), camPitch: Godot 값(음수 = 내려다봄)
        public bool botOn;
        public string forceKind = "";   // 테스트용: "red"/"yellow"로 고정
        public string forcePat = "";    // 테스트용: 2스테이지 적 · 보스가 쓸 패턴 이름
        public SettingsMenu menu;
        public bool Paused => (menu != null && menu.IsOpen) || Picking;
        public bool Picking => pick != null && pick.IsOpen || runeEdit != null && runeEdit.Busy;
        public RuneEditor runeEdit;
        public RelicPick pick;
        public BigFoe boss;
        bool bossReward;   // 보스를 쓰러뜨리고 유물을 고르는 중(고를 때까지 문이 안 열림)
        public readonly Dictionary<string, int> stats = new Dictionary<string, int>();

        Transform camRig;
        public Camera cam;
        float arm = CAM_ARM, shake, fovKick, t;
        float meleeRest;
        // 시간 연출
        float hsEnd, slowStart = -1f, slowMin = SLOW_MIN, slowTotal = SLOW_TOTAL, slowFrom = 1f, lastParry = -10f;
        int parryChain;
        readonly Dictionary<Enemy, float> slotTarget = new Dictionary<Enemy, float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<GameMain>() == null) new GameObject("PtcGame").AddComponent<GameMain>();
        }

        void Awake()
        {
            I = this;
            // 화면 주사율에 맞춤: 120 고정이면 170Hz 화면에서 어떤 장면은 한 번, 어떤 장면은 두 번 보여 덜컥거림
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = Mathf.Max(60, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value));   // 에디터 Game 창은 수직 동기를 안 따르므로 여기서도 맞춤
            foreach (var k in new[] { "kills", "parry", "parry_charged", "hurt", "big_hits", "spin", "blocked", "heavy_parry", "chests", "bosses", "blue_block", "barrage_parry", "barrage_hit", "engr", "echo_wave", "echo_shock", "echo_parry", "echo_twin", "echo_res", "echo_mark", "echo_pop", "echo_pop_dmg", "echo_cut", "echo_quake", "blood_add", "blood_burst", "blood_dmg", "blood_rem", "blood_res", "blood_frenzy", "blood_cleave", "blood_heal", "clock_stop", "clock_held", "clock_fast", "clock_wound", "clock_guard", "clock_back",
                "clock_dagger", "clock_cut", "clock_knife_dmg", "clock_dial", "clock_dial_dmg", "flow_evade", "flow_evade_y", "flow_in", "flow_slash", "flow_stab", "flow_wet", "flow_slow", "flow_chain", "rune_cast", "rune_shot", "rune_hit", "rune_dmg", "rune_re", "rune_burn" }) stats[k] = 0;
            SetupEnv();
            Physics.IgnoreLayerCollision(CHAR_LAYER, CHAR_LAYER);   // Godot 판처럼 사람끼리는 부딪히지 않음(밀어내기는 직접)
            var pg = new GameObject("Player") { layer = CHAR_LAYER };
            player = pg.AddComponent<Player>();
            player.Build();
            SetupCamera();
            Settings.Load();
            hud = new GameObject("Hud").AddComponent<Hud>();
            hud.Build(this);
            menu = SettingsMenu.Create(this);
            pick = RelicPick.Create(this);
            runeEdit = RuneEditor.Create(this);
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
            RenderSettings.ambientLight = Level.AMB;
            RenderSettings.fog = true;
            RenderSettings.fogColor = Level.FOG;   // 시작 거리와 색의 변화는 Level이 정함
            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.transform.rotation = Quaternion.Euler(62f, 28f, 0f);
            moon.color = G.C("d4dcff");
            moon.intensity = 0.75f;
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
            focus = gameObject.AddComponent<FocusFx>(); focus.Setup(this, focusProf);
            camRig.position = player.transform.position + Vector3.up * CamUp;
        }

        const float SATURATION = 8f, STOP_SATURATION = -58f;   // 태엽 정지 중에는 색이 빠짐
        ColorAdjustments grade; VolumeProfile focusProf; FocusFx focus;   // focus = 유수검 슬로우의 집중 연출
        float stopK;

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
            ca.active = true; ca.postExposure.Override(0.25f); ca.saturation.Override(SATURATION);
            grade = ca; focusProf = prof;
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

        // 출발 층(출발 화면에서 고름, 다시 시작해도 기억). StartRun(n)으로 직접 정해도 바뀜.
        public int pickFloor = 1;
        public string botLineage;   // 봇이 고를 계열(null = 고를 수 있는 첫 계열)
        // 시험용 출발 설정(다시 시작해도 기억): 각인 개수 · 혈인의 피로 물든 사용 횟수 · 모인 스택. 봇 시험에서는 0
        public int pickEngr, pickUses, pickStacks;
        public bool pickAllRunes;   // 기본 검: 룬 11종을 두 개씩 들고 출발(시험용)
        public const int PICK_STAGES = 2;   // 고를 수 있는 스테이지(1-1 ~ 2-6)

        public void StartRun(int startFloor = -1)
        { templeAt = Random.Range(0, 4);
            if (startFloor > 0) pickFloor = startFloor;
            startFloor = pickFloor;
            foreach (var k in new List<string>(stats.Keys)) stats[k] = 0;
            equipped.Clear();   // 쓰러지면 유물을 모두 잃음
            lineage = null; engr.Clear(); resCount = 0; engrFloor = -1; huddle = false;   // 계열 · 각인도 모두 잃음
            Blood.ResetRun();   // 피로 물든 스택 · 사용 횟수 · 콤보
            Clock.ResetRun();
            Flow.ResetRun();
            Rune.ResetRun();
            player.ApplyLineageLook(null);
            CartoonFx.Prewarm();   // 이펙트를 미리 만들어 둠(첫 타격 때 프레임 튐 방지)
            slotsOpen = 0;
            player.ResetState();
            hud.HideDead();
            floor = startFloor;
            EnterFloor();
            OpenLineagePick();   // 출발: 계열 고르기(고르는 동안 멈춤)
        }

        // ───────── 계열 · 각인 · 공명(기획서 「계열과 각인」, T-008)

        public string lineage;                              // 이번 판의 계열(Lineage.ECHO 등)
        public readonly List<string> engr = new List<string>();   // 얻은 각인
        public int resCount;                                // 공명파: 지난 공명파 뒤 패링 수
        int engrFloor = -1;                                 // 각인 카드가 나온 층(한 층에 한 번)
        public const float ENGR_CHANCE = 0.35f;
        public bool HasEngr(string id) => engr.Contains(id);
        public bool Resonance => lineage != null && engr.Count >= Lineage.RES_NEED;

        /// 출발: 계열 4개 중 하나, 또는 계열 없이 기본 검(사용자 2026-12-28)
        void OpenLineagePick()
        {
            var cs = new List<RelicPick.CardInfo>();
            foreach (var id in Lineage.ORDER)
            {
                var li = Lineage.LIST[id];
                cs.Add(new RelicPick.CardInfo { kind = li.role, name = li.name, emblem = id, color = li.color, locked = !li.ready,
                    desc = li.rule, lockText = "준비 중" });
            }
            var plain = G.C("cfc6ff");
            cs.Add(new RelicPick.CardInfo { kind = "룬을 엮어 싸우는 플레이", name = "기본 검", emblem = Lineage.BASIC, color = plain,
                desc = "룬을 한 줄로 늘어놓아 나만의 공격을 짭니다. 패링이나 평타가 줄을 터뜨립니다. 룬은 상자에서 얻고 전투 밖에서 Tab으로 바꿉니다." });
            // 출발 층: 스테이지 1~2, 층 1~6(6 = 보스)
            var steps = new List<RelicPick.Stepper>
            {
                new RelicPick.Stepper { label = "스테이지", value = () => StageOf(pickFloor).ToString(),
                    step = d => { int s = Mathf.Clamp(StageOf(pickFloor) + d, 1, PICK_STAGES); pickFloor = (s - 1) * FLOORS_PER_STAGE + SubOf(pickFloor); } },
                new RelicPick.Stepper { label = "층", value = () => SubOf(pickFloor) == FLOORS_PER_STAGE ? "6 보스" : SubOf(pickFloor).ToString(),
                    step = d => { int f = Mathf.Clamp(SubOf(pickFloor) + d, 1, FLOORS_PER_STAGE); pickFloor = (StageOf(pickFloor) - 1) * FLOORS_PER_STAGE + f; } },
                new RelicPick.Stepper { row = 1, label = "각인", value = () => pickEngr >= Lineage.RES_NEED ? $"{pickEngr} 공명" : pickEngr.ToString(),
                    step = d => pickEngr = Mathf.Clamp(pickEngr + d, 0, Lineage.ENGR_PER) },
                new RelicPick.Stepper { row = 1, label = "룬", value = () => pickAllRunes ? "전부" : "3개", step = d => pickAllRunes = d > 0 },
            };
            if (System.Array.IndexOf(Lineage.ORDER, Lineage.BLOOD) >= 0) steps.AddRange(new[]   // 혈인을 고를 수 있을 때만
            {
                new RelicPick.Stepper { row = 1, label = "피로 물든", value = () => pickUses >= Blood.AWAKE_USES ? $"{pickUses} 각성" : $"{pickUses}번",
                    step = d => pickUses = Mathf.Clamp(pickUses + d, 0, Blood.USES_MAX) },
                new RelicPick.Stepper { row = 1, label = "혈인 스택", value = () => $"{pickStacks}/{Blood.STACK_MAX}",
                    step = d => pickStacks = Mathf.Clamp(pickStacks + d, 0, Blood.STACK_MAX - 1) },
            });
            pick.OpenCards("계열을 고르세요", "고른 계열의 기본 규칙이 바로 켜집니다. 쓰러지면 처음부터 다시 고릅니다", cs, i =>
            {
                if (pickFloor != floor) { floor = pickFloor; EnterFloor(); }   // 출발 층을 바꿨으면 그 층에서 시작
                if (i >= Lineage.ORDER.Length)   // 기본 검: 계열 없음(각인 · 혈인 시험 설정은 무시)
                {
                    lineage = null;
                    player.ApplyLineageLook(null);
                    Rune.Begin(pickAllRunes);
                    hud.Banner("기본 검", Rune.Tell(Rune.now), plain, 1.6f);
                    if (!botOn) Tw.Run(this, 0.01f, null, () => runeEdit.Open(), 0f, true);   // 처음 한 번은 줄을 보여 줌
                    if (botOn) Debug.Log("PTC_ENGR lineage=basic");
                    return;
                }
                lineage = Lineage.ORDER[i];
                var li = Lineage.LIST[lineage];
                for (int n = 0; n < Mathf.Min(pickEngr, li.engr.Length); n++) if (!engr.Contains(li.engr[n])) engr.Add(li.engr[n]);   // 목록 앞에서부터
                if (lineage == Lineage.BLOOD) { Blood.uses = pickUses; Blood.stacks = Blood.uses >= Blood.USES_MAX ? 0 : pickStacks; }
                player.ApplyLineageLook(lineage);
                if (lineage == Lineage.BLOOD) player.ApplyBloodLook(false);
                hud.Banner(li.name, li.role, li.color, 1.2f);
                if (botOn) Debug.Log($"PTC_ENGR lineage={lineage}");
            }, steps);
            pick.botPrefer = botLineage == Lineage.BASIC ? Lineage.ORDER.Length : botLineage != null ? System.Array.IndexOf(Lineage.ORDER, botLineage) : -1;   // 봇 테스트: 고를 계열을 정할 수 있음
        }

        static bool EngrFloorOk(int f) => StageOf(f) <= 2 && SubOf(f) < FLOORS_PER_STAGE;   // 1-1~2-5(보스 층 제외)

        /// 이번 층 상자에서 각인 카드를 보여 줄지: 35%. 확정: 스테이지 1층(1-1 · 2-1)이거나, 남은 층 수(지금 층 포함) ≤ 남은 각인 수
        bool EngrOffer(out bool forced)
        {
            forced = false;
            var li = Lineage.Of(lineage);
            if (li == null || li.engr.Length == 0 || !EngrFloorOk(floor) || engrFloor == floor) return false;
            int left = li.engr.Length - engr.Count;
            if (left <= 0) return false;
            int floorsLeft = 0;
            for (int f = floor; f < FLOORS_PER_STAGE * 2; f++) if (EngrFloorOk(f)) floorsLeft++;
            forced = floorsLeft <= left || SubOf(floor) == 1;
            return forced || Random.value < ENGR_CHANCE;
        }

        /// 각인 카드 3장(남은 각인이 3개보다 적으면 빈칸은 회복 카드, 확정 층에서는 남은 각인만)
        void OpenEngrPick(bool forced)
        {
            engrFloor = floor;
            var li = Lineage.LIST[lineage];
            var pool = new List<string>();
            foreach (var e in li.engr) if (!engr.Contains(e)) pool.Add(e);
            for (int i = pool.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (pool[i], pool[j]) = (pool[j], pool[i]); }
            var offer = pool.GetRange(0, Mathf.Min(3, pool.Count));
            if (!forced) while (offer.Count < 3) offer.Add(Lineage.HEAL_CARD);
            var cs = new List<RelicPick.CardInfo>();
            foreach (var id in offer)
            {
                if (id == Lineage.HEAL_CARD) cs.Add(new RelicPick.CardInfo { kind = "회복", name = "하트 +1", emblem = "heal", color = G.C("ff7a9a"), desc = "잃은 하트를 한 칸 채웁니다." });
                else cs.Add(new RelicPick.CardInfo { kind = $"{li.name} 각인", name = Lineage.ENGR[id].name, emblem = lineage, color = li.color, desc = Lineage.ENGR[id].desc });
            }
            int have = engr.Count;
            string sub = $"각인 {have}/{li.engr.Length}  ·  {Lineage.RES_NEED}개를 모으면 「{li.resName}」 공명이 열립니다";
            pick.OpenCards("각인 하나를 고르세요", sub, cs, i =>
            {
                var id = offer[i];
                if (id == Lineage.HEAL_CARD)
                {
                    player.Heal(Player.HEART);
                    Sfx.Play("heal");
                    hud.Banner("회복", "하트 +1", G.C("ff7a9a"), 0.9f);
                }
                else
                {
                    engr.Add(id);
                    stats["engr"]++;
                    Sfx.Play("glint", 1.2f);
                    if (engr.Count == Lineage.RES_NEED) { resCount = 0; hud.Banner($"공명 「{li.resName}」", li.resonance, li.color, 2.2f); Sfx.Play("bell", 1.1f, -3f); }
                    else hud.Banner(Lineage.ENGR[id].name, $"{li.name} 각인 {engr.Count}/{li.engr.Length}", li.color, 1.2f);
                }
                if (botOn) Debug.Log($"PTC_ENGR floor={FloorName(floor)} forced={forced} offer={string.Join(",", offer)} pick={id} have={string.Join(",", engr)}");
            });
        }

        /// 기본 검: 룬 3장 중 1장 + 하트 1칸. 고르고 나면(전투 밖이면) 편집창이 열림
        void OpenRunePick()
        {
            var offer = Rune.Offer();
            if (player.Heal(Player.HEART)) Sfx.Play("heal", 1f, -4f);
            if (offer.Count == 0) { hud.Banner("회복", "하트 +1", G.C("ff7a9a"), 0.9f); return; }
            var cs = new List<RelicPick.CardInfo>();
            foreach (var id in offer) { var r = Rune.LIST[id]; cs.Add(new RelicPick.CardInfo { kind = $"{Rune.KIND_NAME[(int)r.kind]} 룬", name = r.name, icon = UiArt.RuneIcon(id), color = r.color, desc = r.desc }); }
            pick.OpenCards("룬 하나를 고르세요", "하트도 한 칸 찹니다  ·  고른 룬은 바로 줄에 끼울 수 있습니다", cs, i =>
            {
                string id = offer[i]; Rune.owned.Add(id); Sfx.Play("glint", 1.2f);
                if (botOn) { Rune.AutoArrange(); Debug.Log($"PTC_RUNE got {id} line={Rune.Tell(Rune.now)}"); return; }
                if (Rune.CanEdit) Tw.Run(this, 0.01f, null, () => runeEdit.Open(id), 0f, true);
                else hud.Banner(Rune.LIST[id].name, "전투가 끝나면 Tab으로 끼울 수 있습니다", Rune.LIST[id].color, 1.6f);
            });
        }

        // ───────── 상자: 회복 물약(하트 +2). 1-1~2-5(보스 층 제외)는 35% 확률로 대신 각인 카드 3장 중 1장(확정 규칙 포함).

        void OpenChest()
        {
            level.OpenChest();
            var top = level.chestPos + Vector3.up;
            Sfx.Play("glint", 0.9f, -2f);
            Fx.Flare(top, G.C("ffe9a0"), 2.6f);
            if (Rune.On && !IsDuelFloor)
            {
                stats["chests"]++;
                Fx.Burst(top, G.C("cfc6ff"), 24, 4f, 0.08f);
                OpenRunePick();
                return;
            }
            if (EngrOffer(out bool forced))
            {
                stats["chests"]++;
                Fx.Burst(top, Lineage.ColorOf(lineage), 24, 4f, 0.08f);
                OpenEngrPick(forced);
                return;
            }
            player.Heal(2 * Player.HEART);
            stats["chests"]++;
            Sfx.Play("heal");
            Fx.Burst(top, Fx.C_PINK, 24, 4f, 0.08f);
            hud.Banner("회복 물약", "하트 +2", G.C("ff7a9a"), 0.9f);
        }

        // ───────── 유물(장착 칸은 보스를 쓰러뜨릴 때마다 1칸씩 열림)

        public readonly List<string> equipped = new List<string>();
        public int slotsOpen;

        public bool HasRelic(string id) => equipped.Contains(id);

        /// 유물을 얻음(보스 보상. 테스트할 때는 eval로 직접 부름): 칸을 1칸 열고 바로 끼움.
        public void GiveRelic(string id, Vector3? from = null)
        {
            if (!Relics.LIST.ContainsKey(id) || HasRelic(id)) return;
            slotsOpen = Mathf.Min(Mathf.Max(slotsOpen, equipped.Count + 1), Relics.MAX_SLOTS);
            equipped.Add(id);
            var col = Relics.ColorOf(id);
            var top = from ?? player.Chest + Vector3.up * 1.2f;
            Sfx.Play("goal");
            Fx.Burst(top, col, 40, 6f, 0.09f);
            player.OnRelicsChanged();
            hud.Banner($"{Relics.TYPE_NAME[Relics.TypeOf(id)]} 유물 · {Relics.NameOf(id)}", Relics.LIST[id].desc, col, 2.4f);
        }

        void EnterFloor()
        {
            foreach (var e in enemies) if (e) Destroy(e.gameObject);
            enemies.Clear();
            slotTarget.Clear();
            tokens.Clear();
            foreach (var a in arrows.ToArray()) if (a) Destroy(a.gameObject);
            foreach (var w in waves.ToArray()) if (w) Destroy(w.gameObject);
            ClearSand();
            foreach (var r in rains.ToArray()) if (r) Destroy(r.gameObject);
            rains.Clear();
            if (finale) Destroy(finale.gameObject);
            finale = null;
            finisherOn = false; hud.ShowFinisher(false);
            Clock.EnterFloor();
            Flow.EnterFloor();
            Rune.Clear();   // 날아가던 룬 공격 · 예약된 효과
            player.parryOnly = false; player.finisher = false;
            SetBossMood(false, true);
            arrows.Clear(); waves.Clear();
            foreach (var tg in FindObjectsByType<Telegraph>(FindObjectsInactive.Include)) Destroy(tg.gameObject);
            Fx.Clear();
            if (level)
            {
                level.gameObject.SetActive(false); Destroy(level.gameObject);
                Tw.Run(null, 0.05f, null, () => Resources.UnloadUnusedAssets(), 0f, true);   // 앞 층의 메시 · 재질을 비움(안 비우면 층마다 약 30MB씩 쌓임). 화면이 어두울 때라 멈칫이 안 보임
            }
            var rng = new Rng(Random.Range(1, int.MaxValue));
            var d = new Dungeon();
            boss = null;
            bossReward = false;
            d.Generate(rng, !IsDuelFloor ? StageOf(floor) == 2 ? Dungeon.TEMPLES[(templeAt + SubOf(floor) - (SubOf(floor) > 3 ? 2 : 1)) % 4] : "" : StageOf(floor) == 2 ? (IsEliteFloor ? "hall" : "god") : "arena", RoomsFor(floor));
            Level.Sand = StageOf(floor) >= 2;   // 2스테이지부터 모래빛 피라미드
            Level.Hall = StageOf(floor) == 2 && IsDuelFloor ? (IsEliteFloor ? 1 : 2) : 0;   // 세트 · 라메스의 신전 광장
            level = Level.Build(d, rng);
            Physics.SyncTransforms();
            player.Teleport(level.startPos);
            player.inputEnabled = true;
            camYaw = 0f; camPitch = Level.Hall == 2 ? Level.GOD_PITCH : Level.Hall > 0 ? Level.HALL_PITCH : -0.34f; domePan = DOME_PAN; hallPan = false;   // 기둥과 돔까지 보이는 높이
            camRig.position = player.transform.position + Vector3.up * 1.1f;
            prepDone = false;
            if (IsDuelFloor) SpawnBoss(); else if (Level.Sand) SpawnSand(rng); else SpawnEnemies(rng);
            state = "play";
            ResetTime();
            introT = 1f;
            if (IsDuelFloor) hud.Banner($"{FloorName(floor)} · {(IsEliteFloor ? "정예" : "보스")}", boss.Title, boss.TitleCol, 2.4f);
            else hud.Banner($"{(StageOf(floor) == 1 ? "지하 궁전" : "태양신의 피라미드")} {FloorName(floor)}", floor == 1 ? "준비방에서 나가면 문이 닫힙니다" : "", G.C("ffd27a"), 1.6f);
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
            // 구성(Godot 판과 같음): 궁수 = 적 수의 25%(1~5), 쌍칼 고블린 = 1-3부터 (깊이 − 3) ÷ 2 (1~4), 나머지는 고블린
            int archers = Mathf.Clamp(Mathf.FloorToInt(n * 0.25f + 0.5f), 1, 5);   // Godot round()처럼 .5는 올림
            int twins = floor < TWIN_FLOOR ? 0 : Mathf.Clamp((depth - 3) / 2, 1, 4);
            var kinds = new List<int>();
            for (int i = 0; i < n; i++) kinds.Add(i < archers ? 1 : i < archers + twins ? 2 : 0);
            rng.Shuffle(kinds);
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
                int kind = kinds[enemies.Count];
                var g = new GameObject(kind == 1 ? "Archer" : kind == 2 ? "TwinGoblin" : "Goblin") { layer = CHAR_LAYER };
                g.transform.position = pos;
                Enemy e = kind == 1 ? g.AddComponent<Archer>() : kind == 2 ? g.AddComponent<TwinGoblin>() : (Enemy)g.AddComponent<Goblin>();
                e.Build(depth);
                e.FaceInstant(pos + new Vector3(rng.Range(-1f, 1f), 0, rng.Range(-1f, 1f)));
                e.SetHome(pos);
                if (e is Goblin gb) gb.atkCd = rng.Range(0.6f, 1.6f);
                enemies.Add(e);
            }
        }

        public const int TWIN_FLOOR = 3;

        // ───────── 보스(스테이지 마지막 층: 1-6 · 2-6 …, 투기장에서 1대1)

        public bool IsBossFloor => SubOf(floor) == FLOORS_PER_STAGE;
        public bool IsEliteFloor => StageOf(floor) == 2 && SubOf(floor) == 3;   // 2-3: 정예 세트
        public bool IsDuelFloor => IsBossFloor || IsEliteFloor;                 // 투기장에서 1대1

        /// 녹타는 투기장 가운데 줄, 입구(남쪽)와 먼 쪽에 혼자 섬
        void SpawnBoss()
        {
            var entry = D.Center(D.spawnCell);
            var pos = entry;
            float best = -1f;
            foreach (var c in D.FloorCells())
            {
                if (D.IsPrepCell(c) || D.Openness(c, 2) < 25) continue;
                var p = D.Center(c);
                float d = (p - entry).magnitude;
                float score = d - Mathf.Abs(p.x - entry.x) * 0.8f;
                if (d < 15f && score > best) { best = score; pos = p; }
            }
            pos = OnNav(pos, pos);
            var g = new GameObject("Boss") { layer = CHAR_LAYER };
            g.transform.position = pos;
            boss = IsEliteFloor ? g.AddComponent<SetBoss>() : StageOf(floor) == 2 ? g.AddComponent<RamesBoss>() : (BigFoe)g.AddComponent<Boss>();
            boss.Build(floor);
            boss.FaceInstant(entry);
            boss.SetHome(pos);
            enemies.Add(boss);
        }

        // ───────── 녹타 연출: 단검비 · 최후의 발악 · 최종 공격

        public readonly List<DaggerRain> rains = new List<DaggerRain>();
        public DaggerFinale finale;
        float moodK, moodTo;   // 0 = 평소, 1 = 보스 연출(방이 어두워지고 카메라가 조금 멀어짐)

        public Vector3 ArenaCenter
        {
            get
            {
                var rc = D.rooms[0].rect;
                return D.Center(new Vector2Int(rc.x + rc.width / 2, rc.y + rc.height / 2));
            }
        }

        /// 단검비 · 난타 분위기: 방이 어두워지고 카메라가 조금 멀어져 사방이 보이게
        public void SetBossMood(bool on, bool instant = false)
        {
            moodTo = on ? 1f : 0f;
            if (instant) moodK = moodTo;
        }

        void UpdateMood(float rd)
        {
            moodK = Mathf.MoveTowards(moodK, moodTo, rd / 0.6f);
            float e = G.Smooth(moodK);
            RenderSettings.ambientLight = Color.Lerp(Level.AMB, Level.AMB_MOOD, e);
            RenderSettings.fogColor = Color.Lerp(Level.FOG, Level.FOG_MOOD, e);
            if (level != null) level.MoodTo(e, rd);   // 돔 · 안개 · 햇빛도 함께
            stopK = Mathf.MoveTowards(stopK, Clock.Stopped ? 1f : 0f, rd / 0.16f);
            if (grade) grade.saturation.value = Time.realtimeSinceStartup < monoEnd ? -100f : Mathf.Lerp(SATURATION, STOP_SATURATION, stopK);
        }

        /// 최종 단검비의 파란 단검을 막을 때마다: 작은 불꽃 · 묵직한 '챙' · 은은한 흔들림(박자 유지를 위해 멈칫 · 슬로우 없음)
        public void OnRainBlock(Vector3 pos, int n, int total)
        {
            float k = Mathf.Clamp01((float)n / Mathf.Max(total, 1));
            Sfx.Play("block", 0.95f + 0.4f * k + Random.Range(-0.03f, 0.03f), -2f);
            if (n % 2 == 0) Sfx.Play("clash", Random.Range(1.15f, 1.3f) + 0.3f * k, -10f);
            Fx.Flare(pos, Color.Lerp(new Color(1f, 0.9f, 0.6f), Player.SPIN_COL, 0.35f), 1.8f);
            Fx.Burst(pos, Fx.C_YELLOW, 8, 8f, 0.06f, 0.35f);   // 50번 연달아 나오므로 적게(파티클이 하나씩 오브젝트라 많으면 끊김)
            Fx.Burst(pos, Player.SPIN_COL, 4, 6f, 0.06f, 0.3f);
            Fx.Ring(pos, Fx.C_YELLOW, 1.3f);
            hud.FlashParry(0.13f);
            shake = Mathf.Max(shake, 0.4f + 0.15f * k);
            FovKick(0.15f);
        }

        /// 피날레(반구 단검)를 막아 냄: 한꺼번에 튕겨 나가는 가장 큰 패링
        public void OnFinaleParry(Vector3 pos)
        {
            Sfx.Play("bell", 1.25f, -2f);
            Sfx.Play("clash", 0.75f);
            Sfx.Play("break", 0.9f, -4f);
            Fx.Flare(pos, Color.white, 11f, true);
            Fx.Flare(pos + Vector3.up * 0.3f, Player.SPIN_COL, 8f, true);
            Fx.Ring(pos, Fx.C_YELLOW, 7.5f);
            Fx.Ring(pos, Player.SPIN_COL, 5.5f);
            var g = player.transform.position + Vector3.up * 0.12f;
            Fx.Ring(g, Fx.C_YELLOW, 10f, true);
            Fx.Burst(pos, Fx.C_YELLOW, 90, 16f, 0.09f, 1f);
            Fx.Burst(pos, Player.SPIN_COL, 60, 12f, 0.08f, 0.9f);
            hud.FlashParry(0.9f);
            AddShake(0.9f);
            FovKick(1.2f);
            Hitstop(0.16f);
            Slowmo(1.8f);
            stats["finale_parry"] = stats.TryGetValue("finale_parry", out var c) ? c + 1 : 1;
        }

        public void OnFinaleHit(Vector3 pos)
        {
            Sfx.Play("smash", 0.6f, 2f);
            Fx.Burst(pos, G.C("ff5a7a"), 60, 9f, 0.07f, 0.6f);
            Fx.Ring(pos, Enemy.RED, 3f);
            AddShake(0.7f);
        }

        // 최종 공격: 쓰러진 녹타에게 좌클릭을 빠르게 연타하면 게이지가 차고, 가득 차면 마무리 일격(4초, 초당 약 5.5번)
        public const float FIN_TIME = 4f, FIN_PER_CLICK = 0.1f, FIN_DECAY = 0.3f;
        public bool finisherOn;
        public float finGauge, finLeft;

        public void FinisherStart()
        {
            finisherOn = true;
            finGauge = 0f;
            finLeft = FIN_TIME;
            player.finisher = true;
            player.parryOnly = false;
            hud.ShowFinisher(true);
            hud.Banner("최후의 일격!", "좌클릭을 빠르게 연타하세요!", Player.EMP_COL, 1.2f);
        }

        public void FinisherClick()
        {
            if (!finisherOn || boss == null) return;
            finGauge = Mathf.Min(finGauge + FIN_PER_CLICK, 1f);
            player.FinisherSwing(boss.AimPoint);
            boss.FinisherHit(finGauge);
            if (finGauge >= 1f) FinisherEnd(true);
        }

        void UpdateFinisher(float rd)
        {
            if (!finisherOn) return;
            if (state != "play" || boss == null) { FinisherEnd(false); return; }
            finLeft -= rd;
            finGauge = Mathf.Max(finGauge - FIN_DECAY * rd, 0f);
            hud.SetFinisher(finGauge, finLeft / FIN_TIME);
            if (finLeft <= 0f) FinisherEnd(false);
        }

        void FinisherEnd(bool ok)
        {
            finisherOn = false;
            player.finisher = false;
            hud.ShowFinisher(false);
            if (botOn) Debug.Log($"PTC_BOSS finisher ok={ok} gauge={finGauge:0.00}");
            if (boss == null || state != "play") return;
            if (ok) boss.FinalBlow(); else boss.GetUp();
        }

        /// 보스 격파: 잠깐 뒤 유물 카드(아직 없는 유물 중). 고르면 출구 앞에 상자가 나오고 문이 열림.
        public void OnBossDefeated(BigFoe b)
        {
            stats["bosses"]++;
            bossReward = true; blueOn = false;
            hud.Banner($"{b.Title} 격파!", "", b.TitleCol, 1.6f);
            if (botOn) Debug.Log($"PTC_BOSS defeated patterns={string.Join(",", b.patternLog)} heavy={b.heavyParried}");
            if (IsEliteFloor) { EliteReward(); return; }
            var offer = new List<string>();
            foreach (var id in Relics.ORDER) if (!HasRelic(id)) offer.Add(id);
            Tw.Run(this, 0.01f, null, () =>
            {
                if (state == "dead") return;
                if (offer.Count == 0) { bossReward = false; return; }
                pick.Open(offer, id =>
                {
                    GiveRelic(id);
                    if (botOn) Debug.Log($"PTC_BOSS relic={id} slots={slotsOpen}");
                    bossReward = false;
                });
            }, 1.8f, true);
        }

        /// from에서 dir로 벽에 닿기까지 거리(최대 maxd)
        public float RayLen(Vector3 from, Vector3 dir, float maxd) =>
            Physics.Raycast(from, dir, out var h, maxd, WALL_MASK, QueryTriggerInteraction.Ignore) ? h.distance : maxd;

        float lastNope = -10f;

        /// 패링 불가 공격에 패링을 눌렀을 때: "패링 불가! 회피!"(너무 자주 뜨지 않게)
        public void DodgeOnlyWarn(Vector3 pos)
        {
            if (Time.realtimeSinceStartup - lastNope < 0.6f) return;
            lastNope = Time.realtimeSinceStartup;
            Sfx.Play("nope", 1f, -2f);
            hud.PopText(player.Chest + Vector3.up * 0.6f, "패링 불가! 회피!", Enemy.YELLOW, 0.7f);
        }

        public Enemy NearestEnemy(Vector3 from, float maxd, Enemy except)
        {
            Enemy best = null;
            float bd = maxd;
            foreach (var e in enemies)
            {
                if (e == null || e.dead || e == except) continue;
                float d = Vector3.Distance(e.AimPoint, from);
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        void ClosePrep()
        {
            if (prepDone) return;
            prepDone = true;
            D.CloseDoor();
            level.ClosePrep();
            if (Level.Hall > 0) { level.IgniteHall(); domePan = 2.3f; hallPan = true; }   // 문을 나서면 거상을 올려다보고, 불이 차례로 붙음
            Sfx.Play("door", 1.3f, -2f);
        }

        void RoomCleared()
        {
            state = "cleared";
            level.OpenGate();
            if (player.Heal(Player.HEART)) Sfx.Play("heal", 1f, -4f);
            if (IsDuelFloor)
            {
                level.SpawnChest();   // 보스 층: 출구 앞에 회복 물약 상자
                if (botOn) Debug.Log($"PTC_BOSS chest off={level.chestPos - level.gatePos}");
                hud.Banner("출구가 열렸습니다", "상자를 열고 북쪽 문으로 더 깊이 내려가세요", G.C("ff9a4a"), 2f);
                return;
            }
            hud.Banner("방 정리!", "출구가 열렸습니다", G.C("ff9a4a"), 1.6f);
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
            UpdateMood(Mathf.Min(rd, 0.05f));
            if (!Paused) UpdateFinisher(Mathf.Min(rd, 0.1f));
            if (level == null) return;
            if (introT > 0f) introT -= dt;
            if (state == "play" || state == "cleared")
            {
                enemies.RemoveAll(e => e == null);
                UpdateTokens(dt);
                UpdateSlots();
                if (state == "play" && !Paused) { Echo.UpdatePull(player, dt); Blood.Update(dt); }   // 메아리 「끌림」 · 혈인 혈흔 시간
                if (!Paused) Blood.AutoFrenzy(player);   // 혈인: 스택 3개면 저절로 피로 물든
                if (!Paused) { Clock.Update(dt); Flow.Update(dt); }   // 태엽 정지 · 풀린 태엽 · 역행 기억, 유수검 유수 상태
                var pp = player.transform.position;
                // 준비방 문을 지나 북쪽으로 1.6m 넘어가면 창살이 닫힘
                if (!prepDone && D.doorCell.x >= 0 && pp.z - level.doorPos.z > 1.6f) ClosePrep();
                if (state == "play" && prepDone && Remaining == 0 && !bossReward) RoomCleared();
                if (state == "cleared" && !moving && G.Flat(pp - level.gatePos).magnitude < 1.4f) NextFloor();
                if (level.HasChest && !level.chestOpened && G.Flat(pp - level.chestPos).magnitude < 1.7f) OpenChest();
            }
        }

        // ───────── 길찾기 · 시야 (Unity NavMesh + 물리 광선)

        NavMeshPath _navPath;
        NavMeshPath navPath => _navPath ??= new NavMeshPath();   // 생성자(필드 초기화)에서 만들면 쓸 수 없는 객체가 됨
        public const int WALL_MASK = 1 << 0;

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

        public bool HasLos(Vector3 a, Vector3 b) => !Physics.Linecast(a + Vector3.up * 1.2f, b + Vector3.up * 1.2f, Level.LosMask, QueryTriggerInteraction.Ignore);

        const float SIGHT_R = 17.5f, SIGHT_COS = 0.34f, HEAR_R = 3.5f;

        /// 적이 플레이어를 볼 수 있나: 준비방을 나온 뒤에만, 앞쪽 시야각 안 + 벽에 안 가림(가까우면 소리로 앎)
        public bool CanSeePlayer(Enemy g)
        {
            if (!prepDone || introT > 0f || player.hp <= 0) return false;
            var to = G.Flat(player.transform.position - g.transform.position);
            float d = to.magnitude;
            if (d > SIGHT_R) return false;
            if (d > HEAR_R && Vector3.Dot(g.Fwd, to / Mathf.Max(d, 0.001f)) < SIGHT_COS) return false;
            return HasLos(g.transform.position, player.transform.position);
        }

        /// 한 마리가 알아채면 길로 12m 안의 동료가 0.5~1초 뒤에 따라 깨어남
        public void OnEnemyAlert(Enemy src)
        {
            Sfx.Play("warn", 1.4f, -14f);
            foreach (var e in enemies)
            {
                if (e == src || e.dead || e.alerted || e.hearT > 0f) continue;
                if ((e.transform.position - src.transform.position).magnitude > 12f) continue;
                if (PathLen(e.transform.position, src.transform.position) <= 12f) e.hearT = Random.Range(0.5f, 1f);
            }
        }

        float CamUp => Level.Hall == 2 && prepDone ? 2.3f : 1.1f;   // 거신의 방: 카메라가 조금 높고 멀리서, 덜 내려다봄
        /// 잠깐 위를 올려다봄(거신의 등장 · 강림). 마우스를 움직이면 바로 풀림
        public void LookUp(float s, Vector3? at = null) { domePan = s; hallPan = true; lookAt = at; }
        Vector3? lookAt; int templeAt;   // 2스테이지 네 층의 구조가 판마다 다른 순서로 나오게 하는 시작 번호

        /// 짓눌림(라메스 결투의 「버텨라!」): press 0~1 = 눌리는 세기. 주인공이 주저앉고 주변이 어두워지고 쇳소리가 커짐. 부르는 동안만 유지되고 멈추면 저절로 풀림
        public float press; float pressTo, pressCam, pressCamTo, pressYaw, pressPitch; int pressAge = 9;
        /// cam = 카메라를 낮춰 옆으로 도는 정도, yaw = 그때 바라볼 방향(라디안)
        public void Press(float cam, float k, float yaw, float pitch = 0.02f) { pressPitch = Mathf.Lerp(pressPitch, pitch, pressCam <= 0f ? 1f : 0.1f); pressCamTo = cam; pressTo = k; pressYaw = yaw; pressAge = 0; }
        void PressStep(float rd)
        {
            if (Paused) return;
            if (Time.deltaTime > 0f && ++pressAge > 3 || state != "play") pressTo = pressCamTo = 0f;
            press = Mathf.MoveTowards(press, pressTo, rd / 0.3f); pressCam = Mathf.MoveTowards(pressCam, pressCamTo, rd / 0.6f);
            if (press > 0f) shake = Mathf.Max(shake, Mathf.Lerp(0.3f, 0.82f, press));
        }

        void LateUpdate()
        {
            float rd = Mathf.Min(Time.unscaledDeltaTime, 0.05f); PressStep(rd); float pc = G.Smooth(pressCam);
            float dt = Time.deltaTime / Flow.WorldK;   // 유수 슬로우 중에도 카메라는 플레이어를 원래 빠르기로 따라감
            // 녹타가 공중에 뜨면 카메라가 올려다보며(조금 위 · 앞으로) 녹타와 플레이어를 함께 담음
            float air = boss != null && state == "play" ? boss.AirK : 0f;
            if (air > 0f) { var hb = boss.transform.position - player.transform.position; camAirOff = new Vector3(hb.x * 0.25f, boss.transform.position.y * 0.85f, hb.z * 0.25f); }
            camAir = Mathf.Lerp(camAir, air, G.Damp(7f, rd));
            // 난타 중에는 카메라가 녹타(공격이 오는 쪽)를 향해 자동으로 돌아감
            if (boss != null && boss.InBarrage && state == "play") camYaw = G.LerpAngle(camYaw, boss.camYawTarget, G.Damp(BARRAGE_CAM_RATE, rd));
            camRig.position = Vector3.Lerp(camRig.position, player.transform.position + Vector3.up * (CamUp - 0.6f * pc) + camAirOff * camAir, G.Damp(10f, dt));
            float pitch = camPitch; if (Level.Hall == 2 && prepDone && level) pitch += 0.15f * Mathf.InverseLerp(22f, 5f, Level.HallCenter.z + 14f - player.transform.position.z);   // 거신에게 다가갈수록 올려다봄
            if (lookAt is Vector3 la) { if (domePan > 0f) camYaw = G.LerpAngle(camYaw, G.YawTo(la - player.transform.position), G.Damp(3.5f, dt)); else lookAt = null; }
            if (domePan > 0f)   // 층에 들어서면 돔을 올려다보다가 천천히 내려옴. 움직이면 더 빨리
            {
                pitch = Mathf.Lerp(camPitch, 0.23f, Mathf.SmoothStep(0f, 1f, domePan / 1.9f)); domePan -= dt * (!hallPan && level != null && G.Flat(player.transform.position - level.startPos).magnitude > 1.2f ? 2.2f : 1f);
            }
            if (pc > 0f) pitch = Mathf.Lerp(pitch, pressPitch, pc);
            camRig.rotation = Quaternion.Euler(-Mathf.Lerp(pitch, AIR_PITCH, camAir) * Mathf.Rad2Deg, (pc > 0f ? G.LerpAngle(camYaw, pressYaw, pc) : camYaw) * Mathf.Rad2Deg, 0f);
            // 카메라 팔: 평소에는 길이를 지키고 가리는 벽을 걷음(Level.MapTick)
            float free = CamArm;
            if (camAir < 0.01f)
            {
                // 낮게 · 위로 볼 때만: 벽과 바닥에 닿지 않게 팔을 줄임
                float w = Mathf.InverseLerp(-0.24f, -0.08f, pitch); if (w > 0f && Physics.SphereCast(camRig.position, 0.3f, -camRig.forward, out var h2, CamArm, WALL_MASK, QueryTriggerInteraction.Ignore)) free = Mathf.Lerp(CamArm, Mathf.Max(h2.distance, 0.4f), w);
                if (pitch > 0.03f) free = Mathf.Min(free, (CamUp - 0.38f) / Mathf.Sin(pitch));
            }
            arm = free < arm ? free : Mathf.Lerp(arm, free, G.Damp(CAM_RETURN, rd));
            shake = Mathf.Max(shake - rd * 2.4f, 0f);
            float s = shake * shake * Settings.shake;
            cam.transform.localPosition = new Vector3(Random.Range(-1f, 1f) * s * 0.3f, Random.Range(-1f, 1f) * s * 0.3f, -arm);
            // 카메라가 머리에 0.8m보다 가까우면(벽·기둥에 등을 댔을 때) 캐릭터를 감춰 화면을 가리지 않게
            player.camHide = Vector3.Distance(cam.transform.position, player.transform.position + Vector3.up * 1.1f) < 0.8f;
            fovKick = Mathf.Max(fovKick - rd * 3f, 0f);
            cam.fieldOfView = Settings.fov - fovKick * 9f * Mathf.Max(Settings.shake, 0.3f) - (focus ? focus.K * 5f : 0f);
        }

        void HandleInput()
        {
            var kb = Keyboard.current;
            var ms = Mouse.current;
            if (botOn) return;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && (menu.IsOpen || !Picking)) menu.Toggle();   // 카드 창과 겹쳐도 설정창은 닫을 수 있음
            if (Paused) return;
            if (ms != null && ms.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && state != "dead")
            {
                Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            }
            if (Cursor.lockState == CursorLockMode.Locked && ms != null)
            {
                var d = ms.delta.ReadValue();
                if (domePan > 0f && d.sqrMagnitude > 9f) { camPitch = Mathf.Lerp(camPitch, 0.23f, Mathf.SmoothStep(0f, 1f, domePan / 1.9f)); domePan = 0f; }
                camYaw += d.x * 0.0035f * Settings.sens;
                camPitch = Mathf.Clamp(camPitch + d.y * 0.003f * Settings.sens * (Settings.invertY ? -1f : 1f), -1.25f, 0.5f);
            }
            if (kb != null && kb.rKey.wasPressedThisFrame && state == "dead") StartRun();
            if (kb != null && kb.tabKey.wasPressedThisFrame && Rune.On && state != "dead")
            {
                if (Rune.CanEdit) runeEdit.Open();
                else { Sfx.Play("nope", 1f, -6f); hud.PopText(player.Chest + Vector3.up * 0.6f, "전투 중에는 바꿀 수 없음", Color.white, 0.6f); }
            }
        }

        // ───────── 공격 토큰: 한 번에 공격하는 적은 최대 2마리, 그중 근접은 1마리(Godot 판 ATTACK_TOKENS · MELEE_TOKENS)

        public const int ATTACK_TOKENS = 2, MELEE_TOKENS = 1;
        const float TOKEN_GAP = 0.55f;   // 두 공격이 겹치지 않게 간격(엇박자로 들어옴)
        float tokenGap;
        readonly List<Enemy> tokens = new List<Enemy>();
        public readonly List<Arrow> arrows = new List<Arrow>();
        public readonly List<SwordWave> waves = new List<SwordWave>();

        int MeleeHolders() { int n = 0; foreach (var e in tokens) if (e.Melee) n++; return n; }

        void UpdateTokens(float dt)
        {
            if (Clock.Stopped) return;   // 태엽 정지 중에는 공격 차례도 멈춤
            tokens.RemoveAll(e => e == null || e.dead || !e.hasToken);
            meleeRest -= dt;
            tokenGap -= dt;
            if (player.hp <= 0 || tokens.Count >= ATTACK_TOKENS || tokenGap > 0f) return;
            Enemy best = null;
            float bs = float.PositiveInfinity;
            bool meleeFree = MeleeHolders() < MELEE_TOKENS && meleeRest <= 0f;
            foreach (var e in enemies)
            {
                if (e == null || e.dead || e.hasToken || !e.WantsToken || e.noAtkT > 0f) continue;   // 끌림 당하는 중엔 공격 순서를 안 줌
                if (e.Melee && !meleeFree) continue;   // 근접 적은 한 번에 한 마리씩
                float s = TokenScore(e);
                if (s < bs) { bs = s; best = e; }
            }
            if (best) { tokens.Add(best); best.waitT = 0f; best.GrantToken(); tokenGap = TOKEN_GAP; }
        }

        /// 누구에게 먼저 공격 차례를 줄지(낮을수록 먼저, Godot 판과 같은 식):
        /// 가까울수록 · 오래 기다렸을수록 먼저, 벽 너머는 거의 안 줌, 이미 공격 중인 적과 같은 방향이면 뒤로,
        /// 화면 밖(뒤쪽)은 나중에, 화면 가운데에 가까울수록 먼저.
        float TokenScore(Enemy e)
        {
            var pp = player.transform.position;
            float s = Vector3.Distance(e.transform.position, pp) * 0.3f - e.waitT * 0.5f;
            if (!HasLos(e.transform.position, pp)) s += 40f;
            var my = G.Flat(e.transform.position - pp);
            foreach (var h in tokens)
            {
                if (h == null) continue;
                var hd = G.Flat(h.transform.position - pp);
                if (my.magnitude > 0.01f && hd.magnitude > 0.01f)
                {
                    float ang = Vector3.Angle(my, hd) * Mathf.Deg2Rad;
                    if (ang < 1.3f) s += (1.3f - ang) * 8f;
                }
            }
            var vp = cam.WorldToViewportPoint(e.AimPoint);
            if (vp.z <= 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) return s + 8f;
            var aspect = (float)cam.pixelHeight / Mathf.Max(cam.pixelWidth, 1);
            return s + new Vector2(vp.x - 0.5f, (vp.y - 0.5f) * aspect).magnitude * 4f;
        }

        /// 바깥 원의 쌍칼 고블린이 그 자리에서 검기를 쏘려 할 때: 원거리 토큰(근접 칸은 쓰지 않음)
        public bool TryRangedToken(Enemy e)
        {
            tokens.RemoveAll(x => x == null || x.dead || !x.hasToken);
            if (tokens.Count >= ATTACK_TOKENS || tokenGap > 0f || e.hasToken || e.noAtkT > 0f) return false;
            e.hasToken = true;
            e.waitT = 0f;
            tokens.Add(e);
            tokenGap = TOKEN_GAP;
            return true;
        }

        public void ReleaseToken(Enemy g)
        {
            if (tokens.Remove(g) && g.Melee) meleeRest = MELEE_REST;
        }

        /// 기다리는 적들을 플레이어 둘레에 고르게 나눠 세움(지금 서 있는 순서를 지키며 가장 덜 움직이게)
        void UpdateSlots()
        {
            var pp = player.transform.position;
            // 알아챈 근접 적 중 가까운 3마리만 안쪽 포위(공격 순서를 받음), 나머지는 6.5m 밖. 방금 공격한 적은 잠깐 뒤로.
            var near = new List<Enemy>();
            foreach (var e in enemies) if (!e.dead && e.alerted && e.Melee) near.Add(e);
            float Key(Enemy e) => (e.transform.position - pp).magnitude + (e.benchT > 0f ? 4f : 0f);
            near.Sort((a, b) => Key(a).CompareTo(Key(b)));
            for (int i = 0; i < near.Count; i++) near[i].engaged = i < ENGAGE_MAX || near[i].hasToken;
            var list = new List<(Enemy g, float a)>();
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

        public Vector3 SlotWorld(Enemy g)
        {
            var pp = player.transform.position;
            if (!slotTarget.TryGetValue(g, out float a))
            {
                var d = G.Flat(g.transform.position - pp);
                a = Mathf.Atan2(d.z, d.x);
            }
            var p = pp + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (g.engaged ? OuterR : LoiterR);
            return OnNav(p, g.transform.position);
        }

        public Vector3 Separation(Enemy g)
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

        /// charged = 차징 패링 손맛(연출). evade = 유수검 회피패링이라 실제로 차징한 것은 아님(차징 패링 횟수에 안 셈)
        public void OnParry(Vector3 pos, bool charged, bool evade = false)
        {
            stats["parry"]++;
            if (charged && !evade) stats["parry_charged"]++;
            Sfx.Play("clash", Random.Range(0.96f, 1.06f), 1f);
            // 혈인 피로 물든 뒤에는 플레이어 이펙트가 검붉은색(Blood.Tint). 적 신호 색은 그대로.
            CartoonFx.Parry(pos, charged);   // 패링 = 노랑 별 · 분홍 고리, 차징 = 회전베기와 같은 하늘 · 보라 · 분홍
            Fx.Ring(player.transform.position + Vector3.up * 0.1f, CartoonFx.wet ? FlowFx.WATER : Blood.Tint(charged ? Player.SPIN_COL : Fx.C_YELLOW), charged ? 4.2f : 3.6f, true);
            if (Blood.Stained) LinFx.BloodDrip(pos, 6);
            bool barrage = boss != null && boss.InBarrage;
            Fx.ParryText(pos, charged, barrage);
            Fx.ImpactLines(pos, Blood.Tint(new Color(1f, 0.97f, 0.88f, 0.9f)), barrage ? 1.8f : 2.6f);
            float now = Time.realtimeSinceStartup;
            parryChain = now - lastParry < CHAIN_WINDOW ? parryChain + 1 : 0;
            lastParry = now;
            hud.FlashParry(parryChain > 0 ? 0.3f : 0.55f);
            AddShake(0.5f);
            FovKick(0.6f);
            if (boss != null && boss.InBarrage) { stats["barrage_parry"]++; Hitstop(0.04f); return; }   // 난타: 박자 유지(슬로우 없음)
            Hitstop(parryChain == 0 ? 0.08f : 0.05f);
            Slowmo(SLOW_CHAIN[Mathf.Min(parryChain, SLOW_CHAIN.Length - 1)]);
        }

        public void OnPlayerHitEnemy(bool big)
        {
            if (big) { stats["big_hits"]++; AddShake(0.4f); FovKick(0.4f); Hitstop(0.14f); }
            else { AddShake(0.15f); FovKick(0.15f); Hitstop(0.1f); }
        }

        /// 빠르게 이어 치는 공격(태엽 풀린 태엽 · 유수검 흘려베기): 박자가 끊기지 않게 멈칫을 짧게
        public void HitFeel(float shake, float stop) { AddShake(shake); FovKick(shake); Hitstop(stop); }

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
            Clock.EndStop();
            Flow.EnterFloor();
            player.inputEnabled = false;
            player.PlayDeath();
            ResetTime();
            Slowmo(1.6f);
            hud.ShowDead(this);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        public void OnEnemyDown(Enemy g)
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
            if (Paused) { Time.timeScale = 0f; return; }
            float sf = SlowFactor();
            float fk = Flow.SlowStep(Time.unscaledDeltaTime);   // 유수검: 유수 중 회피 성공
            float ts = sf * fk;
            if (Time.realtimeSinceStartup < hsEnd) ts = Mathf.Min(ts, 0.02f);
            Time.timeScale = ts;
            float deep = Mathf.Clamp01((1f - sf) / (1f - SLOW_MIN));
            Sfx.speed = Mathf.Lerp(1f, 0.7f, Mathf.Max(deep, (1f - fk) / (1f - Flow.SLOW_K) * 0.6f));
            hud.SetSlow(deep);
        }

        void ResetTime()
        {
            hsEnd = 0f; slowStart = -1f; Flow.SlowOff();
            Time.timeScale = 1f; Sfx.speed = 1f;
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            if (I == this) I = null;
        }
    }
}
