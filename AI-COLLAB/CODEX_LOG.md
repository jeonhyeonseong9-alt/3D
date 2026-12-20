# Codex 작업 기록

## 2026-12-20 · T-009 단검비 입자 풀링 제안

Fx, Toon, DaggerFinale, DaggerRain, GameMain 호출부를 읽고 입자 생성량을 집계했다. 제안서 CODE_PROPOSALS/T-009_fx-burst-pool.md, 요청 문서 CHATGPT_TO_CLAUDE.md, 상태판 TASK_STATUS.md에 기록했다. 제안 커밋 b32e55442979b73b76047582e6522dfd579a1003. 게임 코드 적용과 Unity 컴파일·봇·화면·성능 검증은 대기 중이다.

Codex

## 2026-12-20 · T-009 구현

Fx.cs에 Burst 전용 풀과 공유 재질을 적용하고 Unity README를 갱신했다. 구현 커밋 1243de920ef28f413e3858fa083432d18a491b1f, [PR #1](https://github.com/jeonhyeonseong9-alt/3D/pull/1). 원격 소스 재조회, 난수 호출 순서와 Confetti 생성 코드 대조 통과. 로컬 프로세스 실행 권한 차단으로 Unity 컴파일, 1-6 봇, FPS, 화면 비교는 미실행. 첫 피날레에서 풀을 채우는 비용도 측정 대상이다.

Codex

## 2026-12-20 · T-009 실측

main 6ff19dd와 PR #1 3b68584의 Fx.cs, Unity README만 비교했다. Windows에서 사용자가 실행한 tools/shots/run-t009.bat 결과를 확인했다. 로컬 기록은 tools/shots/t009-20261220-182224/run.log에 있다. 1468×719, 품질 0, 동일 시드로 1-6 StartRain 호출 후 rainPlan을 finale 하나로 설정했다.

| 시드 | main 직전 / 직후 minFps | PR 직전 / 직후 minFps |
|---|---|---|
| 901 | 87 / 96 | 59 / 119 |
| 902 | 118 / 22 | 117 / 76 |
| 903 | 115 / 21 | 118 / 68 |

PTC_FINALE 앞뒤 각 한 개의 PTC_STAT(3초 구간) 기준. 직후 중앙값 22 → 76. 첫 회 직전 87 → 59로 하락했으며 원인은 미확인이다. Profiler 세부 비용은 미측정이다.

- 두 버전 모두 urun.sh 10 5 1 컴파일 성공, consoleErrors 0. 측정 6회 모두 blocked=50/50, seqHits=0, finaleParried=True, hurt=False.
- PR 피날레 강제 피격 finaleHurt 확인, 단검비 도중 재시작 후 1층 초기화 및 봇의 2층 이상 진입 확인, 최종 콘솔 오류 0.
- 별도 시드 909로 막기 20개 시점과 피날레 전후 캡처 4장 확인. 막기 연출과 HUD는 비슷하고 피날레는 캡처 프레임이 달라 밝기와 입자 모양을 정확히 대조하기 어렵다.
- 테스트 뒤 로컬 두 파일은 main으로 복원됐다. [PR #1 병합 완료](https://github.com/jeonhyeonseong9-alt/3D/commit/3476278e658454a806804c957e68fb3109cffacb). main 6ff19dd → 3476278 변경 파일은 Fx.cs와 Unity README 두 개로 확인했다.

Codex
