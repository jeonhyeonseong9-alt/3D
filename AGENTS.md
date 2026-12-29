# AGENTS.md — Parry To Carry(패투캐) 작업 지침

이 저장소에서 작업하는 코딩 에이전트(Codex 등)를 위한 지침입니다. 지금까지 Claude Code가 지켜 온 방식이며, 사용자의 지시가 이 문서보다 우선합니다.

## 프로젝트

- 귀엽고 코믹한 3인칭 3D 패링 던전 로그라이크. 사용자는 한국어로 말합니다 → **답과 보고는 한국어로, 짧게**.
- `parry-to-carry-unity/` = **실제 작업 대상**(Unity 6000.7.0f1, URP, 새 Input System, uGUI). 씬 편집 없이 모든 것을 코드(`GameMain`)가 만듭니다.
- `parry-to-carry/` = Godot 4.8 판. **참고만** 합니다(규칙 · 숫자 · 느낌). 한 줄씩 옮기지 말고 Unity 방식으로 다시 만듭니다.
- **기획서가 기준**: `parry-to-carry/기획서.md`(원본은 사용자의 Claude 문서, 이 파일은 백업). Godot 코드가 기획서보다 오래되었을 수 있으니, 둘이 다르면 기획서를 따릅니다. 시스템이 바뀌면 기획서 백업도 함께 고치고 사용자에게 알립니다.
- 코드 구조와 수치는 `parry-to-carry-unity/README.md`에 있습니다. 먼저 읽으세요.

## 꼭 지킬 것

- **UI는 차분하게.** 사용자는 폭발 · 스티커 · 콤보 숫자 같은 UI를 유치하다고 싫어합니다. UI 방향은 2026-12-27에 정해짐(전체 「궁전 현판」, 왼쪽 위 · 오른쪽 위 「스테인드글라스」, `UiArt.cs`) → 새 화면도 이 모양으로. 방향을 바꾸는 큰 변경은 먼저 물어보기.
- **기존 캐릭터 색 · 외형을 마음대로 바꾸지 않기**(제안하고 물어보기). 외형 방향(T-007)도 결정 대기 중.
- 2스테이지 이집트 테마는 허용(2026-12-21 사용자). 구현은 사용자 지시가 있을 때.
- `parry-to-carry/art/`는 커밋하지 않기.
- 토큰 · 비밀번호를 파일이나 URL에 넣지 않기. 유료 작업 · 로그인 · 다운로드는 사용자에게 맡기거나 먼저 묻기.
- 사용자가 켜 둔 Unity / Godot 에디터를 끄지 않기. Unity 콘솔을 지우지 않기(`--since` 커서로 읽기).
- 테스트하지 않은 것을 완료라고 쓰지 않기.

## C# 규칙

- 네임스페이스 `Ptc`. static 클래스에는 `[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]` + `partial`(분석기 규칙).
- 좌표: Unity 북쪽 = +z. 도우미 `G.P / G.R / G.Flat / G.YawTo / G.LerpAngle / G.Damp`, 메시 `Toon.*`, 이펙트 `Fx.*`, 트윈 `Tw.Run`, 예고 `Telegraph.Make`.
- 주석은 한국어. 스크립트 파일은 CRLF라 편집기 도구로 고치는 게 안전합니다.
- 이 PC에는 진짜 Python이 없습니다(Windows Store 바로가기뿐). 스크립트가 필요하면 bash / perl.

## 실행 · 테스트 (이 PC의 Unity 에디터가 열려 있어야 함)

- **Unity 열기**: 저장소 루트의 `open-unity.bat` 실행(이미 열려 있으면 다시 열지 않음). 이 PC에는 Unity Hub가 없어서 `Unity.exe`를 그냥 실행하면 프로젝트 없이 바로 꺼집니다. 처음 열면 컴파일까지 1~2분 → `console status`의 `compiling:false`를 확인한 뒤 테스트.
- `EDITOR_NOT_READY`가 나오면: 에디터가 꺼졌거나 아직 여는 중, 또는 에이전트 샌드박스가 로컬 연결을 막는 경우(샌드박스 밖 실행 승인 필요).

Unity CLI: `export PATH="$HOME/AppData/Local/Unity/bin:$PATH"` 뒤 `parry-to-carry-unity/`에서

- 컴파일: `unity command script recompile` → `unity command script recompile_status`
- 플레이: `unity command editor.playmode start|stop`
- C# 실행: `unity command script eval --caller plugin --skill unity-pipeline "return Ptc.GameMain.I.state;"`
- 콘솔: `unity command console status`, `unity command console get --level log|error --format json --tail N --since 커서`
- 캡처: `unity command capture game_view --output-path C:/.../a.png`

도구(저장소 루트에서):

- `bash tools/urun.sh <초> <줄> <시작층>` — 다시 컴파일 → 봇 켜고 플레이 → 로그(`PTC_STAT` 3초마다, `PTC_STRIKE/ARROW/WAVE/BOSS/RAIN/FINALE/BARRAGE`) · 오류 수. 시작층 6 = 1-6 보스.
- `bash tools/shot.sh <이름>` — 일시정지 → `tools/shots/<이름>.png` 캡처 → 재개(이 폴더는 커밋 안 함).
- 특정 상황 만들기: eval에서 리플렉션으로 비공개 메서드 호출(예: `typeof(Ptc.Boss).GetMethod("StartRain", NonPublic|Instance).Invoke(boss,null)`).

**봇 테스트는 기능을 바꿀 때마다 필수**입니다. 새 기능이면 봇(`Bot.cs`)도 그 기능에 대응하게 만들고, 스크린샷으로 화면이 가려지거나 겹치는 게 없는지 직접 봅니다. 시뮬레이션에서 문제를 찾으면 바로 고치고 「원인 → 결과」로 보고합니다.

## 작업 순서(한 라운드)

1. `git fetch` 후 `ai-shared` 브랜치의 `AI-COLLAB/`(요청 · 제안 · 상태)를 읽기.
2. 구현 → 컴파일 오류 0 → 봇 테스트 → 스크린샷 확인.
3. `parry-to-carry-unity/README.md` 갱신(시스템이 바뀌었으면 기획서 백업도).
4. `main`에 커밋 · 푸시(게임 코드는 main).
5. `ai-shared` 브랜치에는 `AI-COLLAB/` 문서만: `TASK_STATUS.md` 상태, 결과 기록(아래). 메시지 끝에 사용한 에이전트 이름 표시.
6. 사용자에게 한국어로 보고: 해석 · 테스트 결과 · 고친 문제(원인 → 결과) · 다음 할 일.

### Codex가 남길 기록

Claude Code가 나중에 이어받을 수 있도록, `ai-shared` 브랜치에 `AI-COLLAB/CODEX_LOG.md`를 만들어 라운드마다 추가합니다:
작업명 · 날짜 · 바꾼 파일 · 주요 내용 · **실제로 실행한 테스트와 결과** · 남은 문제 · 커밋 해시.

## 현재 상태(2026-12-24)

- 완료: 던전 · 적 3종(고블린 · 궁수 · 쌍칼 고블린) · 패링/차징/회피(차징 패링은 노란 강공격도 언제나 받아침, 유물은 2026-12-29에 뺌) · 상자 · 설정 창 · 보스 녹타 전체(T-006) · Burst 입자 풀링(T-009, Codex) · 계열 고르기 · 상자 각인 카드 · 공명 뼈대 + 메아리(T-008 1차) + 혈인(2차) + 태엽 · 유수검(3차, 규칙을 모두 넣은 첫 판) · 출발 층 고르기.
- T-008 다음: 태엽 · 유수검의 이펙트와 손맛을 한 번 더 다듬기(사용자가 플레이해 본 뒤). 카드 화면은 RelicPick 임시 모양.
- 커밋하지 말 것: 사용자가 보존을 원한 `Packages/manifest.json` · `packages-lock.json` · `ProjectSettings/*` 변경(사용자가 따로 정함).
- 결정 대기(사용자에게 먼저 물어볼 것): T-007 외형 방향.
