# Project J

오리지널 클래식 모바일 RPG (육성 · 파밍 · 강화 · 레이드). Unity 6 (6000.6.9f1) + URP, 2.5D 쿼터뷰.

- 기획: [docs/GDD.md](docs/GDD.md)
- 코드: `Assets/_Project/Scripts/{Core,Gameplay,UI,Editor}` (의존 방향 UI → Gameplay → Core)
- 테스트: `Assets/Tests/{EditMode,PlayMode}` — Unity Test Runner

## 셋업
1. `git lfs install` (바이너리 에셋은 LFS)
2. Unity Hub에서 6000.6.9f1 + Android/iOS Build Support 설치 후 프로젝트 열기

## 테스트 (CLI)
```bash
/Applications/Unity/Hub/Editor/6000.6.9f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -projectPath . -runTests -testPlatform EditMode -testResults ./Logs/editmode.xml
```
