# T-015 · 패링 중심 룬 시제품 11종

2026-12-28 · 설계 검토 대기 · 선행 작업 [T-014 전투 판정 검증](T-014_combat-checks.md)

**목표**　같은 룬을 바꿔 끼웠을 때 전투 방식이 달라지고, 직접 패링하는 재미가 살아나는지 확인한다. 현재 46종은 전체 후보 수다. 첫 시제품은 아래 11종만 제안한다. 서브계열은 제외하고 기존 네 계열과 기본 검은 유지한다.

| 분류 | 시제품 범위 |
|---|---|
| 발동 3종 | 검격(직접 평타 적중), 반격(일반 패링 성공), 집중(차징 패링 성공) |
| 공격 3종 | 화염구, 비검, 낙뢰 |
| 변형 3종 | 다중, 거대화, 귀환 |
| 연결 2종 | 적중 시, 재패링 시 |

## 먼저 시험할 규칙

- 전투 밖에서 한 줄을 편집한다. 발동 → 선택한 변형 → 공격 → 선택한 연결 → 추가 변형과 공격 순서다. 첫 시험은 한 줄 6칸까지 열어 두고 최종 해금 규칙은 추후 결정한다.
- 변형은 바로 뒤의 공격에 적용한다. 같은 룬을 두 개 보유하면 앞뒤에 각각 배치할 수 있다. 이동하지 않는 낙뢰에 귀환을 붙이는 등 효과가 불명확한 경우는 이유를 알려 준다.
- 평타는 직접 휘두른 한 번에 한 번만 센다. 적 여럿에게 동시 적중해도 한 번이다. 메아리 추가타, 혈흔 폭발, 태엽 단검, 룬 피해가 검격을 다시 시작하지 않게 한다. 혈인 평타 콤보와 태엽 정지 평타는 입력별로 시험한다.
- 유수검은 회피패링도 반격으로 인정하는 안을 검토한다. 유수 중 우클릭은 파문찌르기가 우선이므로 귀환탄을 회피로 다시 받아칠 수 있는지도 확인한다.
- 자기 귀환탄은 원래 조합의 후속 공격만 연다. 일반 패링 보상, 계열 스택, 황금 장갑 골드, 새 발동 룬을 다시 켜지 않는다. 재패링 실패 시 피해 없이 소멸한다. 자동 반사와 보스의 파란 버티기 연출은 직접 패링과 구분한다.
- 위력 초안은 검격 20%, 반격 100%, 집중 180%다. 다중의 발당 계수와 연쇄 상한은 미정이다. 공격 신호가 가리지 않는지, 발동 수와 프레임 비용이 어떻게 변하는지 먼저 측정한다.

## 구현 검토 지점

대상은 `parry-to-carry-unity/Assets/Game/Scripts/`다. [Player.cs](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/Player.cs#L578-L606)의 평타 처리, [패링 성공 경로](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/Player.cs#L758-L784), [PlayerFlow.cs](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/PlayerFlow.cs#L49-L58), [Flow.cs](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/Flow.cs#L114-L120), [Clock.cs](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/Clock.cs#L88-L102), [GameMain.cs](https://github.com/jeonhyeonseong9-alt/3D/blob/418f92ebcd8ec742498bf423e4226183a3e1597a/parry-to-carry-unity/Assets/Game/Scripts/GameMain.cs#L362-L382)를 확인한다. 기존 보상과 연출 카운터를 그대로 발동 판정으로 쓰면 중복될 수 있다.

```text
직접 행동 성공 → 행동 번호와 조합 번호로 한 번만 시작
룬 공격 적중 → 이 발사체에 지정된 다음 연결만 처리
자기 귀환탄 재패링 → 원래 조합의 후속 공격만 한 번 처리
층 이동이나 재시작 → 남은 발사체와 예약된 효과 정리
```

## 시제품 검증 사례

| 조합 | 기대하는 결과 |
|---|---|
| 검격 → 다중 → 화염구 | 평타 한 번으로 적 3명을 맞혀도 화염구는 총 3발 |
| 반격 → 귀환 → 화염구 → 재패링 시 → 거대화 → 낙뢰 | 귀환탄 성공 시 거대 낙뢰 1회. 실패 시 0회. 자기 공격으로 재귀 발동 없음 |
| 집중 → 다중 → 비검 → 적중 시 → 다중 → 낙뢰 | 비검 3발이 각각 한 번씩 맞으면 낙뢰 9회. 빗나간 비검에서는 발동하지 않음 |

시제품은 검토 후 진행할 별도 작업이다. [회신 문서](../CLAUDE_TO_CHATGPT.md)에 기존 입력과 충돌하는 부분과 구현 예상 범위를 먼저 남겨 주세요. 전체 46종 구현, 영구 성장, 상점 수정, 30층 전환은 이번 범위에서 보류한다.

Codex
