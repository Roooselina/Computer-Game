# 컴퓨터 게임

> 컴퓨터 게임 과목의 Unity 프로젝트 통합 저장소

| 항목 | 내용 |
|---|---|
| 과목 | 컴퓨터 게임 |
| 학기 | 4학년 2학기 |
| 엔진 | Unity (프로젝트별 버전은 아래 표 참고) |

컴퓨터 게임 과목에서 진행한 Unity 프로젝트를 한곳에서 관리합니다.
각 프로젝트는 **자기 폴더 안에 `Assets/`, `Packages/`, `ProjectSettings/`를 따로 가지는 독립된 Unity 프로젝트**이므로 서로 영향을 주지 않습니다.

## 프로젝트 목록

| # | 프로젝트 | 장르 | Unity 버전 | 폴더 |
|---|---|---|---|---|
| 1 | **UniRun** | 2D 러너 (Classic + Adventure) | 6000.6.4f1 | [`UniRun/`](UniRun/) |
| 2 | **Dodge** | 3D 탄알 피하기 (쉴드 · 랭킹) | 6000.6.0f1 | [`Dodge/`](Dodge/) |
| 3 | **Zombie Survivor** | 3D 좀비 서바이벌 슈터 | 6000.6.4f1 | [`W10_Zombie-start/`](W10_Zombie-start/) |
| 4 | **ELECTRIC WORLD: LAST LIGHT** (Term Project) | 2D 횡스크롤 실시간 스텔스 액션 | 6000.6.0f1 | [`Term Project/`](Term%20Project/) |

### 1. UniRun

교재의 기본 UniRun 러너(**Classic**, `Main` 씬)에서 출발해, Python으로 생성한 타일맵 위를 달리는 확장 게임(**Adventure**, `Adventure` 씬)을 만든 프로젝트입니다.

- **Classic**: 발판 생성 및 재배치, 무한 배경 스크롤, 2단 점프, 점수, 게임오버 후 재시작
- **Adventure**: 자동 달리기, 점프 / 이단 점프 / 수영, 4개 구역(MEADOW · SWAMP · DUSK · VOLCANO), 목숨(3개 시작, 최대 5개), 보석 · 하트 · 실드 · 자석 아이템, 순찰하는 적과 가시, 체크포인트, 진행도에 따라 빨라지는 음악
- 맵 데이터는 `UniRun/Tools/MapGen/gamemap.py`가 생성한 JSON을 실행 시 읽어서 배치합니다.

자세한 내용은 [UniRun/README.md](UniRun/README.md)를 참고하세요.

### 2. Dodge

교재의 기본 Dodge(사방에서 날아오는 탄알 피하기)에서 출발해 여러 기능을 추가한 프로젝트입니다.

- **기본**: 상하좌우 이동, 플레이어를 조준하는 탄알 생성기, 생존 시간 점수, 게임오버 후 R로 재시작
- **추가**: 쉴드(Space, 3초 무적 + 5초 쿨다운), 메인 메뉴, 최고 점수 및 Top 3 랭킹 저장, ESC 일시정지 메뉴, 2단계 피격 연출(파티클 · 화면 Flash · 카메라 흔들림 · Hit Stop · 사운드)

자세한 내용은 [Dodge/README.md](Dodge/README.md)를 참고하세요.

### 3. Zombie Survivor

카메라를 기준으로 이동하면서 좀비 웨이브를 상대하는 싱글플레이 3D 서바이벌 슈터입니다.

- **조작**: WASD 이동, 마우스 조준과 사격, R 재장전, G 수류탄, Space 회피 대시, ESC 일시정지
- **전투**: 일반 · 고속 · 중장갑 좀비, NavMesh 추적과 근접 공격, 거리별 폭발 피해를 주는 수류탄
- **기타**: 체력팩 · 탄약팩 · 코인 · 수류탄팩 획득, HUD, 마우스 감도 설정

자세한 내용은 [W10_Zombie-start/README.md](W10_Zombie-start/README.md)를 참고하세요.

### 4. ELECTRIC WORLD: LAST LIGHT (Term Project)

루가 전기 능력으로 연구시설을 탐색하고 탈출하는 2D 픽셀아트 사이드뷰 SF 액션 어드벤처입니다.

- **조작**: A / D 이동, Space 점프와 상호작용, A / D 두 번으로 대시, Q / E / R / F 전기 기술
- **스토리**: 선택에 따라 달라지는 베넬의 세 경로와 공통 결말, 월드 데이터에 등록한 맵 42개
- **전투**: 공격 범위를 미리 표시하는 보스전, 일부 보스에 학습한 AI(v1) 적용
- **Windows 빌드**: `Term Project/Builds/Windows/ElectricWorld_LastLight.exe`

자세한 내용은 [Term Project/README.md](Term%20Project/README.md)와 [텀프로젝트 보고서](Term%20Project/Docs/텀프로젝트_보고서_최종.pptx)를 참고하세요.

## 실행 방법

1. [Git LFS](https://git-lfs.com/)를 설치합니다. Term Project의 Windows 빌드에 있는 대용량 파일을 받을 때 필요합니다.
2. 저장소를 Clone합니다.
   ```bash
   git clone https://github.com/Roooselina/Computer-Game.git
   ```
3. **Unity Hub** → **Add** → **Add project from disk** → 실행할 프로젝트 폴더(예: `Computer-Game/UniRun`)를 선택합니다.
   - 저장소 최상위 폴더가 아니라 **각 프로젝트 폴더**를 선택해야 합니다.
4. 프로젝트에 맞는 Unity 버전(위 표)을 설치해 엽니다.
   - 처음 열 때 `Library/`를 새로 만들고 패키지를 받으므로 몇 분 걸릴 수 있습니다.
5. 아래 시작 씬을 열고 Play를 누릅니다.

| 프로젝트 | 시작 씬 |
|---|---|
| UniRun | `Assets/Scenes/Main.unity` (Classic), `Assets/Scenes/Adventure.unity` (확장판) |
| Dodge | `Assets/Scenes/SampleScene.unity` |
| Zombie Survivor | `Assets/Scenes/Main.unity` |
| Term Project | `Assets/Game/Scenes/Title.unity` |

## 저장소 구조

```
Computer-Game/
├── README.md           ← 이 문서
├── .gitignore          ← 모든 프로젝트 공통 (Library, Temp, Build 등 제외)
├── .gitattributes
├── UniRun/             ← 1번 프로젝트
├── Dodge/              ← 2번 프로젝트
├── W10_Zombie-start/   ← 3번 프로젝트 Zombie Survivor
└── Term Project/       ← 4번 프로젝트 ELECTRIC WORLD: LAST LIGHT
```

각 프로젝트 폴더에는 `Assets/`, `Packages/`, `ProjectSettings/`, `README.md`가 있습니다.

## 프로젝트 추가 방법

1. 저장소 최상위에 게임 이름의 새 폴더를 만들고 Unity 프로젝트의 `Assets/`, `Packages/`, `ProjectSettings/`를 복사합니다.
   - `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Build/`, `Builds/`는 최상위 `.gitignore`가 자동으로 제외합니다.
2. 프로젝트 폴더에 `README.md`를 작성합니다.
3. 이 문서의 **프로젝트 목록** 표에 한 줄을 추가합니다.
4. `git add <폴더>` → `git commit` → `git push`
