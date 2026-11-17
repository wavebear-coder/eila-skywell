# Project J

오리지널 클래식 모바일 RPG (육성 · 파밍 · 강화 · 레이드). Unity 6 (6000.6.9f1) + URP, 2.5D 쿼터뷰.

- 기획: [docs/GDD.md](docs/GDD.md)
- 코드: `Assets/_Project/Scripts/{Core,Gameplay,UI,Editor}` (의존 방향 UI → Gameplay → Core)
- 테스트: `Assets/Tests/{EditMode,PlayMode}` — Unity Test Runner

## 셋업
1. `git lfs install` (바이너리 에셋은 LFS)
2. Unity Hub에서 6000.6.9f1 + Android/iOS Build Support 설치 후 프로젝트 열기

## Phase 1 프로토타입 실행
- 씬: `Assets/_Project/Scenes/Phase1_Prototype.unity` (재생성: 메뉴 **ProjectJ ▸ Phase 1 ▸ Build Prototype Scene**)
- 이동: WASD / 방향키 / 화면 좌하단 조이스틱 — 입력이 없으면 근처 몬스터를 자동 추적·공격
- 스킬: `1`/`J` 질풍베기(돌진), `2`/`K` 회오리춤(광역), `3`/`L` 낙화일섬(마무리 — 콤보 단계만큼 강화) / 화면 우하단 버튼
- 줌: 마우스 휠 / 화면 중앙 두 손가락 핀치
- 수치 조정: `Assets/_Project/Data/` 의 CharacterData / SkillData 에셋

## 테스트 (CLI)
```bash
/Applications/Unity/Hub/Editor/6000.6.9f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -projectPath . -runTests -testPlatform EditMode -testResults ./Logs/editmode.xml
```
