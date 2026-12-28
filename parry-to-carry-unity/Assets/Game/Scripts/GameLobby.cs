using System.Collections.Generic;
using UnityEngine;

namespace Ptc
{
    /// 로비 ↔ 던전(사용자 2026-12-28): 게임을 켜거나 쓰러지면 로비. 받침대에서 검을 고르고 북쪽 문으로 나가면 1-1에서 출발.
    public partial class GameMain
    {
        public Lobby lobby;
        public bool testRun;   // 시험용 출발: 퀘스트 · 숙련도를 기록하지 않음
        int floorHurt;         // 이 층에 들어올 때까지 맞은 횟수(무피해 층 퀘스트)

        public bool InLobby => state == "lobby";

        /// 판마다 새로 시작하는 것들
        void ResetRun()
        {
            foreach (var k in new List<string>(stats.Keys)) stats[k] = 0;
            equipped.Clear();   // 쓰러지면 유물을 모두 잃음
            lineage = null; engr.Clear(); resCount = 0; huddle = false;
            Blood.ResetRun();   // 피로 물든 스택 · 사용 횟수 · 콤보
            Clock.ResetRun();
            Flow.ResetRun();
            Rune.ResetRun();
            Progress.runXp = 0; floorHurt = 0; templeAt = Random.Range(0, 4);
            player.ApplyLineageLook(null);
            CartoonFx.Prewarm();   // 이펙트를 미리 만들어 둠(첫 타격 때 프레임 튐 방지)
            slotsOpen = 0;
            player.ResetState();
            hud.HideDead();
        }

        public void EnterLobby()
        {
            Progress.Save();
            ResetRun();
            testRun = false;
            floor = 1;
            ClearFloor();
            var rng = new Rng(20261228);   // 로비는 늘 같은 방
            var d = new Dungeon();
            d.GenerateLobby();
            Level.Sand = false; Level.Hall = 0; Level.Town = true;
            level = Level.Build(d, rng);
            Physics.SyncTransforms();
            player.Teleport(level.startPos);
            player.inputEnabled = true; moving = false;
            camYaw = 0f; camPitch = -0.2f; domePan = 0f; hallPan = false;
            camRig.position = player.transform.position + Vector3.up * 1.1f;
            prepDone = true;
            state = "lobby";
            ResetTime();
            introT = 0f;
            lobby = Lobby.Build(this, level);
            TakeSword(Progress.D.sword, true);
            level.OpenGate();
            if (!botOn) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        /// 로비에서 검을 듦
        public void TakeSword(string id, bool quiet = false)
        {
            if (!Progress.IsOpen(id)) return;
            Progress.D.sword = id;
            if (!quiet) Progress.Save();
            lineage = id == Lineage.BASIC ? null : id;
            engr.Clear();
            if (lineage != null) engr.AddRange(Progress.Engr(lineage));
            player.ApplyLineageLook(lineage);
            if (lobby) lobby.Refresh();
            if (quiet) return;
            Sfx.Play("shing", 1.05f, -2f);
            CartoonFx.Glint(player.Chest + Vector3.up * 0.5f, 1.1f, Lineage.ColorOf(lineage));
        }

        /// 로비 문을 나섬: 들고 있는 검으로 1-1부터
        public void Depart()
        {
            if (moving) return;
            moving = true;
            player.inputEnabled = false;
            Sfx.Play("door", 0.9f);
            hud.Fade(1f, 0.35f, () =>
            {
                string id = Progress.D.sword;
                ResetRun();
                testRun = false;
                floor = 1;
                EnterFloor();
                Equip(id == Lineage.BASIC ? null : id, id == Lineage.BASIC ? null : Progress.Engr(id), false);
                hud.Fade(0f, 0.45f, () => moving = false);
            });
        }

        /// 계열 · 각인 · 룬을 갖추고 판을 시작
        void Equip(string lin, List<string> learned, bool allRunes)
        {
            lineage = lin;
            engr.Clear();
            if (learned != null) engr.AddRange(learned);
            if (lin == Lineage.BLOOD) { Blood.uses = pickUses; Blood.stacks = Blood.uses >= Blood.USES_MAX ? 0 : pickStacks; }
            player.ApplyLineageLook(lin);
            if (lin == Lineage.BLOOD) player.ApplyBloodLook(false);
            Rune.Begin(allRunes);
            var li = Lineage.Of(lin);
            hud.Banner(li != null ? li.name : "기본 검", Rune.Tell(Rune.now), li != null ? li.color : G.C("cfc6ff"), 1.6f);
            if (!botOn) Tw.Run(this, 0.01f, null, () => runeEdit.Open(), 0f, true);   // 처음 한 번은 줄을 보여 줌
            else Debug.Log($"PTC_ENGR lineage={lin ?? Lineage.BASIC} engr={string.Join(",", engr)} test={testRun}");
        }

        void UpdateLobby()
        {
            if (!moving && !Paused && G.Flat(player.transform.position - level.gatePos).magnitude < 1.4f) Depart();
        }

        /// 숙련도 각인: 남은 각인을 모두 펼쳐 하나를 고름. 영구히 남음
        public void OpenMasteryPick(string lin)
        {
            var li = Lineage.LIST[lin];
            var offer = new List<string>();
            foreach (var e in li.engr) if (!Progress.Engr(lin).Contains(e)) offer.Add(e);
            if (offer.Count == 0 || Progress.Pending(lin) == 0) return;
            var cs = new List<RelicPick.CardInfo>();
            foreach (var id in offer) cs.Add(new RelicPick.CardInfo { kind = $"{li.name} 각인", name = Lineage.ENGR[id].name, emblem = lin, color = li.color, desc = Lineage.ENGR[id].desc });
            int have = Progress.Engr(lin).Count;
            string sub = have < Lineage.RES_NEED ? $"고른 각인은 사라지지 않습니다  ·  {Lineage.RES_NEED - have}개 더 고르면 「{li.resName}」 공명이 열립니다" : "고른 각인은 사라지지 않습니다";
            pick.OpenCards($"숙련도 {have + 1} · 각인 하나를 고르세요", sub, cs, i =>
            {
                Progress.Learn(lin, offer[i]);
                TakeSword(lin, true);
                Sfx.Play("glint", 1.2f);
                Fx.Burst(player.Chest, li.color, 30, 5f, 0.08f);
                if (engr.Count == Lineage.RES_NEED) { hud.Banner($"공명 「{li.resName}」", li.resonance, li.color, 2.6f); Sfx.Play("bell", 1.1f, -3f); }
                else hud.Banner(Lineage.ENGR[offer[i]].name, $"{li.name} 각인 {engr.Count}/{li.engr.Length}", li.color, 1.4f);
                if (botOn) Debug.Log($"PTC_PROGRESS learn {lin} {offer[i]} have={engr.Count}");
            });
        }

        /// 층을 다 정리했을 때의 기록
        void CountFloor()
        {
            Progress.AddXp(XpFor());
            if (stats["hurt"] == floorHurt) Progress.Add(Progress.CLEAN);
            Progress.Save();
        }
        int XpFor() => Progress.XP_FLOOR + (IsDuelFloor ? StageOf(floor) == 2 && IsBossFloor ? Progress.XP_LAST : Progress.XP_BOSS : 0);
    }
}
