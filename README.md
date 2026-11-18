# Project J

오리지널 클래식 모바일 RPG (육성 · 파밍 · 강화 · 레이드). Unity 6 (6000.6.9f1) + URP, 2.5D 쿼터뷰.

- 기획: [docs/GDD.md](docs/GDD.md)
- 코드: `Assets/_Project/Scripts/{Core,Gameplay,UI,Editor}` (의존 방향 UI → Gameplay → Core)
- 테스트: `Assets/Tests/{EditMode,PlayMode}` — Unity Test Runner

## 셋업
1. `git lfs install` (바이너리 에셋은 LFS)
2. Unity Hub에서 6000.6.9f1 + Android/iOS Build Support 설치 후 프로젝트 열기

## 프로토타입 실행 (Phase 2)
- 씬: `Assets/_Project/Scenes/Prototype.unity` (재생성: 메뉴 **ProjectJ ▸ Build Prototype Scene** — 데이터 에셋은 없을 때만 생성, 인스펙터 수정값 유지)
- 이동: WASD / 방향키 / 화면 좌하단 조이스틱
- 기본공격: `Space` / 화면 우하단 **공격** 버튼 — 누르고 있는 동안 가장 가까운 적을 추적·공격 (원거리 직업은 사거리에서 사격)
- 자동 전투: 스킬 버튼 위 **자동 ON/OFF** 토글 (기본 ON, 기기에 저장). ON이면 입력이 없을 때 근처 몬스터를 자동 추적·기본공격, OFF면 공격 버튼을 누를 때만 공격
- 스킬: `1`/`J`, `2`/`K`, `3`/`L` 또는 우하단 버튼. Lv.1 / 3 / 5에 해금
- 직업: 좌상단 **직업** 버튼으로 5직업 전환 (직업별 레벨·스탯 유지 — 실행 중에만, 디스크 저장은 Phase 6). 마지막 직업은 다음 실행에 유지
- 성장: 몬스터 처치 → EXP → 레벨업(스탯 자동 성장 + 포인트 3). 좌상단 **스탯** 버튼에서 포인트 분배/초기화
- 사냥터: 안쪽 이끼방울(Lv.1), 바깥쪽 가시껍질(Lv.5)
- 줌: 마우스 휠 / 화면 중앙 두 손가락 핀치
- 수치 조정: `Assets/_Project/Data/Classes/<직업>/` (ClassData·Body·Skills), `Assets/_Project/Data/Monsters/`

| 직업 | 핵심 메커니즘 | 스킬 (Lv.1 / 3 / 5) |
|---|---|---|
| 방벽수 | 받은 피해로 **수호 게이지** 충전 → 소모해 강화 | 방패강타(광역+기절) / 수호의 벽(보호막, 게이지 비례 증가) / 응징(게이지 비례 광역) |
| 칼날무희 | **연계 콤보**: 서로 다른 스킬 적중으로 단계 상승 | 질풍베기(돌진) / 회오리춤(광역) / 낙화일섬(콤보 소모 마무리) |
| 별자리술사 | **별 배치**(최대 4) → 선/면 안 광역 | 별 새기기 / 유성 낙하(둘 다 별 생성) / 성좌 잇기(선 피해 + 3별 이상 내부 추가 피해) |
| 추적자 | **약점 표식**(치명 +30%) & **덫**(최대 2) | 약점 표식 / 올가미 덫(속박) / 관통 사격(직선 관통) |
| 샘지기 | **치유의 샘** 안에 있어야 회복 | 정화의 빛(둔화) / 치유의 샘 / 샘의 축복(회복 + 공격력 25%↑) |

## 테스트 (CLI)
```bash
/Applications/Unity/Hub/Editor/6000.6.9f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -projectPath . -runTests -testPlatform EditMode -testResults ./Logs/editmode.xml
```
