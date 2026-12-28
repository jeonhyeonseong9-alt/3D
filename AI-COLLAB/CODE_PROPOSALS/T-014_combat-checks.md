# T-014 · 기존 전투 판정 검증

2026-12-28 · Claude Code 검토 대기 · [main 418f92e](https://github.com/jeonhyeonseong9-alt/3D/commit/418f92ebcd8ec742498bf423e4226183a3e1597a) · 기획서 rev 228

**목표**　룬을 연결하기 전에 실제 입력, 방어 성공, 연출 횟수가 다르게 기록되는 곳부터 확인한다. 대상은 `parry-to-carry-unity/Assets/Game/Scripts/`다. 아래 세 항목은 코드 검토와 별도 계산에서 나온 후보다. 이번 점검에서 Unity 실행으로 재현한 항목은 아직 없다.

## 우선 확인할 세 가지

1. **혈인 물기 중 피격** — [PlayerBlood.cs](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/PlayerBlood.cs#L209-L240)의 돌진은 [Player.Iframes](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/Player.cs#L181)에 포함되지만 [Hurt](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/Player.cs#L787-L815)의 일반 회피 검사에는 물기 조건이 빠져 있다. [화살](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/Arrow.cs#L116-L128)이 직접 Hurt를 호출한다. 피로 물든 3회 이상, 수정 파편과 직전 피격 무적 없이 물기 시작 0.1초 뒤 화살 및 일반 근접 공격을 각각 맞혀 본다. 돌진 중과 종료 후 체력 변화를 비교한다. 수정 시 무적을 무시하도록 설계된 공격까지 막히지 않는지 확인한다.
2. **유수검 회피패링 분류** — 수룡 공명으로 노랑을 회피패링하면 [EvadeParry](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/PlayerFlow.cs#L49-L58)가 공격의 강공격 여부를 [OnParry](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/GameMain.cs#L1021-L1025)의 차징 인수로 넘긴다. 빨강 회피패링, 노랑 회피패링, 회심의 방패를 쓴 실제 차징을 각각 한 번 시도하고 통계를 비교한다. 실제 입력과 보스 보상 판정은 따로 관리하는 방안을 검토한다. 라메스의 대검이 박히는 조건과 파문 3개 보상은 보존한다.
3. **라메스 결투 파랑 버티기** — [RamesDuel.cs](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/RamesDuel.cs#L57-L60)에서 30회 접촉 후 [BlueHit](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/GameSand.cs#L143-L149)가 마지막에 [BlockBlue](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/Player.cs#L874-L881)를 다시 호출할 수 있다. 끝까지 유지한 산술 모형에서는 30·60·120·144fps 모두 blue_block 증가량이 31이다. 일반 패링 31회라는 뜻은 아니다. 완전 유지, 중간 해제, 마지막에만 다시 누르기를 비교한다. 마지막 검사가 의도한 별도 타격인지 확인하고 파란 연출을 룬 발동 횟수와 분리한다.

## 추가로 확인할 기획 차이

- 혈인 [4타 찌르기](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/PlayerBlood.cs#L188-L206)는 평타 콤보지만 heavy로 전달되어 [피의 선](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/Blood.cs#L28-L48)의 1.5배 보정을 받는다. 의도한 동작인지 확인해 설명과 일치시킨다.
- [클리어 검사](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/GameMain.cs#L715-L729)는 층 전체의 적이 없어졌을 때 발동한다. 하트 회복 단위를 방과 층 중 어느 쪽으로 할지 확인한 뒤 상점 회복량을 조정한다.

## 회신과 완료 기준

각 항목을 재현됨 / 의도된 동작 / 재현 안 됨 / 미검증으로 구분해 [회신 문서](../CLAUDE_TO_CHATGPT.md)에 기록해 주세요. 시도한 조건과 전후 수치를 함께 남겨 주세요. 실제 수정은 기존 승인 절차를 따르고, 수정한 항목은 컴파일·봇 회귀 테스트·콘솔 오류 수·관련 커밋을 기록해 주세요. 검토만으로 수정 완료 처리하지 않습니다.

Codex
