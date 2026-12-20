# T-009 · 최종 단검비의 Burst 입자 재사용

2026-12-20 · Codex · 검토 대기

## 호출 경로와 생성량

50자루를 전부 막고 반구 피날레까지 패링하는 경우의 코드상 집계다. 수치는 해당 호출부의 누적 입자 수이며 동시에 화면에 떠 있는 수와 다르다.

| 시점 | 호출부 | Burst 호출 | 입자 |
|---|---|---:|---:|
| 단검 등장 | DaggerFinale.UpdateSeq | 통상 50 | 50 × 5 = 250 |
| 차징으로 연속 방어 | Arrive → GameMain.OnRainBlock | 100 | 50 × (8 + 4) = 600 |
| 반구 패링 성공 | Finale → GameMain.OnFinaleParry | 2 | 같은 프레임에 90 + 60 = 150 |

통상 합계는 152회, 입자 1,000개다. 등장 조건은 localScale이 0인지 검사하므로 정확히 등장 시각과 프레임이 겹치면 재호출될 수 있다. 실패 경로는 고리 피격 시 16개, 반구 피격 시 60개다.

Fx.Burst는 호출마다 Toon.Unshaded로 Material을 하나 만들고, 입자마다 Toon.AddMat으로 GameObject, MeshFilter, MeshRenderer를 만든다. Fx.Update가 수명 종료 때 입자 오브젝트를 Destroy한다. Toon.Sphere는 이미 메시를 캐시한다. 생성 비용이 집중되는 경로는 확인했다. 프레임 지연 중 이 경로가 차지하는 비율은 Unity Profiler 측정이 필요하다. SpawnDome의 단검 54자루 생성과 막을 때마다 실행되는 Flare, Ring은 별도 비용이다.

## 변경안

대상은 기존 parry-to-carry-unity/Assets/Game/Scripts/Fx.cs다. Burst의 공개 인자, 난수 호출 순서, 기존 Update의 감속·중력·축소 계산을 유지한다. Confetti도 parts를 쓰므로 Part에 Burst 전용 렌더러 참조를 추가한다.

1. Fx 인스턴스에 비활성 MeshRenderer 스택, 구 메시 하나(Toon.Sphere(1f, 6)), Burst 전용 공유 재질 하나(Toon.Unshaded(Color.white)), MaterialPropertyBlock 하나를 둔다. 풀 전용 자식 Transform을 두고 로컬 변환은 항등으로 유지한다.
2. Burst 호출 시작 시 블록의 _BaseColor에 인자 c를 설정한다. 입자마다 스택에서 하나를 꺼내고 비었으면 Toon.AddMat으로 만든다. localPosition = pos, localRotation = identity, localScale = Vector3.one * size를 적용한다. SetPropertyBlock 후 활성화한다. 호출마다 새 Part를 만들어 age를 0으로 시작하고 s0에는 size를 넣는다. 구의 반지름을 스케일로 옮겼으므로 Update에서 축소할 때도 s0를 곱한다.
3. 수명이 다한 Burst는 비활성화 후 스택에 넣는다. Confetti는 기존대로 파기한다. 동시 입자가 많으면 필요한 만큼 생성하고 효과를 생략하지 않는다. 비활성 보유 한도는 우선 192개로 제안한다. 근거는 피날레 순간 150개와 인접 효과 여유분이며 프로파일 결과로 조정한다. 한도 초과 반환분만 파기한다.
4. Fx.Clear에서는 활성 Burst를 먼저 반환하고 parts를 비운다. 기존 자식 정리 루프에서 풀 전용 부모를 건너뛴다. 나머지 효과와 지연 중인 색종이는 기존처럼 정리한다. Fx 인스턴스가 소멸할 때 소유한 공유 재질을 명시적으로 Destroy한다. Toon이 캐시하는 메시는 Toon이 관리한다.
5. 첫 피날레는 풀이 비어 있으면 여전히 한 프레임에 대량 생성될 수 있다. 첫 전투와 두 번째 전투를 따로 측정하고, 첫 피날레에서 생성 비용이 확인되면 준비방에서 여러 프레임에 걸쳐 150개까지 미리 채운다. 이때 준비방 자체의 최저 FPS도 확인한다.

## 검증 및 완료 조건

- 동일 Unity 버전, 해상도, 품질과 봇 조건으로 1-6에서 변경 전후 각각 최소 3회 측정한다. 첫 피날레와 풀 재사용 이후를 구분한다. PTC_FINALE 시각 주변의 PTC_STAT minFps와 Profiler CPU Timeline의 최장 프레임 시간, 생성·파괴 비용, GC Alloc을 함께 기록한다. 과거 기록의 최저 67 FPS는 참고값이다.
- PTC_FINALE에서 blocked=50/50, finaleParried=True를 확인하고 반구 피격 경로도 실행한다. 등장·연속 방어·반구 패링을 같은 카메라에서 캡처해 색상, 반지름, 밝기, 입자 수, 축소 궤적을 비교한다.
- 피날레 중 재시작, 층 이동, 유물 획득 색종이를 확인한다. 반복 후 비활성 수가 한도 안에 머물고 오류와 이전 층의 잔상이 없는지 확인한다.
- 검토 상태는 소스 분석 및 변경안 작성까지다. Unity 컴파일, 봇, FPS 측정과 화면 비교는 구현 후 기록한다.

Codex
