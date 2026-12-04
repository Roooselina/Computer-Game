# Electric World: Last Light

루가 전기 능력으로 연구시설을 탐색하고 동료와 협력하는 2D 픽셀아트 사이드뷰 게임입니다. Windows x64를 대상으로 하며, Unity 6000.6.0f1과 C#으로 개발했습니다.

## 실행과 빌드

Unity Hub에서 프로젝트를 열고 [Title 씬](Assets/Game/Scenes/Title.unity)에서 Play를 누릅니다. Windows 배포본을 받은 경우 ZIP 전체를 풀고, 데이터 폴더 및 DLL과 같은 위치에 있는 `ElectricWorld_LastLight.exe`를 실행합니다.

Windows Build Support가 설치된 같은 버전의 Unity에서 Build Profiles의 Windows x86-64를 선택합니다. Development Build를 끄고 `Builds/Release/ElectricWorld_LastLight.exe`에 출력합니다. 배포 시 Unity가 생성한 실행 파일, 데이터 폴더, 런타임 DLL을 함께 묶습니다.

## 기본 조작

| 키 | 동작 |
|---|---|
| A / D | 좌우 이동 |
| W / S | 위·아래 입력. S로 웅크리기 |
| Space | 상황에 따라 점프 또는 상호작용 |
| A 두 번 / D 두 번 | 같은 방향으로 대시 |
| Q / E / R / F | 개방한 기술. R은 전원 코드 기능에도 사용 |
| Esc | 메뉴 열기 또는 닫기 |
| Enter | 지원되는 연출 건너뛰기 |

## 프로젝트 구조

| 경로 | 용도 |
|---|---|
| `Assets/Game` | 씬, 에셋 및 게임 코드 (`Tests`에 EditMode·PlayMode 테스트) |
| `Packages`, `ProjectSettings` | 패키지 및 프로젝트 설정 |
| `Tools` | 맵·대사·사운드 데이터 생성과 보스 AI 학습 도구 |
| `Docs` | 기획서와 설정 자료 |

## 문서

| 문서 | 내용 |
|---|---|
| [텀프로젝트 보고서](Docs/텀프로젝트_보고서_최종.pptx) | 최종 개발 보고서 (PPT) |
| [GDD](Docs/GDD.md) | 게임 기획서 |
| [설정/스토리](Docs/설정/스토리) | 스토리 원문([NOTES_STORY](Docs/설정/스토리/NOTES_STORY.md)), 스토리 기획서, 연출 참고, 스케치 |
| [설정/캐릭터](Docs/설정/캐릭터) | 인물별 디자인·색상 레퍼런스 |
| [설정/사운드 설정](Docs/설정/사운드%20설정.md) | 장면별 음악·효과음 지시 |
| [기획](Docs/기획) | 맵·사건 구성([REBUILD_PLAN](Docs/기획/REBUILD_PLAN.md)), 잠입·전투 규칙, 컷신 흐름, 베넬 분기, 보스 AI, R 키 기믹 |
| [가이드](Docs/가이드) | [건물 배치](Docs/가이드/BUILDING_LAYOUT_GUIDE.md), [맵 편집](Docs/가이드/MAP_EDIT_FORMAT.md), [배경 가져오기](Docs/가이드/BACKGROUND_IMPORT_FORMAT.md), [캐릭터 그림 교체](Docs/가이드/Character_Replacement_Guide.md), [사운드 조정](Docs/가이드/Audio_Tuning_Guide.md) |

- 대사는 [dialogue_ko.json](Assets/Game/Data/Dialogue/dialogue_ko.json)에서 관리합니다. 자동 회귀 테스트는 Unity Test Runner의 EditMode와 PlayMode에서 실행합니다.
- 에디터 도구와 테스트가 만드는 결과물(맵 스크린샷, 보스 AI 학습 로그, 검사 보고서)은 저장소에 올리지 않는 `Output/` 폴더에 쌓입니다.
- 외부 리소스의 라이선스 원문은 [ThirdParty](Assets/ThirdParty)와 [Pretendard](Assets/Game/Fonts/Pretendard/LICENSE.txt)에 있습니다.
