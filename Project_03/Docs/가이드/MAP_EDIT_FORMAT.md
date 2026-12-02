# 맵 구조 편집 형식 (2026-11-27 5차 8번)

맵 구조 스크린샷(PPT)에서 고친 배치(파이프, 소품, 구조물 위치)를 게임에 반영하는 방법.

## 1. 맵 구조는 어디에 있나

| 무엇 | 저장 위치 | 형식 |
|---|---|---|
| 출구, 스폰, 다음 맵, 잠금 조건 | `Assets/Game/Resources/EW/world_layout.json` (`Tools/rebuild_layout.py` 가 만든다) | 데이터 |
| 벽과 바닥 칸, 파이프, 소품, 문, 상호작용, 인물 위치, 표시(Marker) | `Assets/Game/Scripts/Editor/EWRooms*.cs` 의 방 함수 (예 `EWRoomsUnderground.cs M17()`) | 코드 (씬은 이 코드로 만든 결과) |
| 쓰레기장 맵의 가로 파이프 장식 배치 | `EWPipes.cs Pipes()` 가 맵 ID 로 정한 씨앗으로 만든다 | 코드 (규칙 + 씨앗) |
| 이 문서의 편집 목록 | `Assets/Game/Data/MapEdits/<맵ID>.json` | 데이터 (코드 위에 덮어쓰는 층) |

42개 맵 모두 구조(파이프, 소품 배치)가 코드로 만들어진다. 씬 파일(`Assets/Game/Scenes/*.unity`)은 결과물이라 손으로 고쳐도 다음 씬 만들기에서 지워진다.
그래서 고친 배치는 맵별 편집 데이터(MapEdits)에 적고, 씬을 만들 때 방 코드 다음에 적용한다 (`EWSceneBuilder.BuildRoom` -> `EWMapEdits.ApplyToRoom`).

## 2. 스크린샷 받기

에디터 메뉴 `EW/Export Map Screens` (개발 다리: `call EW.EditorTools.EWMapExport.MenuExport`). 결과는 `Output/MapShots/`:

- `<맵ID>_<이름>_edit.png`: 어둠과 빛을 끈 밝은 구조 보기. 1유닛 격자, 5유닛마다 노란 굵은 선과 좌표 숫자, 빨간 맵 경계, 오브젝트 ID 라벨
- `<맵ID>_<이름>_game.png`: 같은 범위의 실제 게임 모습
- `<맵ID>.json`: 오브젝트 목록 (짧은 ID, 종류, 이름, 경로, 위치(가운데), 크기, 정렬, 색, 출처), 맵 경계, 좌표 변환
- `INDEX.md`, `MapShots.pptx` (맵 한 장씩, 슬라이드 메모에 좌표 변환)

좌표 변환 (그림 픽셀 -> 월드): `월드 x = originWorldX + 픽셀x / pixelsPerUnit`, `월드 y = originWorldY - 픽셀y / pixelsPerUnit` (픽셀y 는 그림 위에서 아래로). 격자 한 칸이 1유닛이라 그림에서 바로 읽어도 된다.

짧은 ID 앞글자: P 파이프 몸통, G 파이프 묶음, D 문/파이프 입구, X 가장자리 출구, I 상호작용, N 인물, S 스폰, M 표시, O 소품/블록, K 스파크, E 편집으로 추가한 것.
짧은 ID 는 내보낼 때마다 다시 매기므로, 편집 목록을 만들 때는 가장 최근에 내보낸 json 을 기준으로 한다 (도구가 경로로 바꿔 저장한다).

## 3. 편집 목록 (보내 주는 JSON)

```json
{
  "map": "M17",
  "edits": [
    {"op": "add", "kind": "pipe", "x": 6.5, "y": 6.2, "w": 3.0, "h": 0.5, "dir": "h", "color": "Rust", "note": "텐트 위 파이프"},
    {"op": "move", "id": "P3", "x": 10.0, "y": 6.8},
    {"op": "delete", "id": "O7"},
    {"op": "modify", "id": "P2", "color": "Moss", "w": 5.0}
  ]
}
```

여러 맵을 한 번에 보낼 때는 위 객체의 배열.

| op | 필요한 값 | 뜻 |
|---|---|---|
| add | kind, x, y (가운데 월드 좌표), w, h (유닛, 생략하면 기본), dir (파이프는 h 만), color, order | 새로 놓기 |
| move | id (또는 target 경로), x, y | 그 오브젝트의 가운데를 이 위치로 |
| delete | id (또는 target) | 지우기 |
| modify | id (또는 target), 바꿀 것: color, w, h, order, rotation | 속성 바꾸기 |

kind: `pipe` (가로 파이프: 몸통, 윤곽, 양끝 플랜지), `block` (색 블록), `blood` (핏자국 블록), `wire` (위에서 늘어진 가는 전선), `spark` (불규칙 스파크 지점), `prop` (색 블록 소품 자리).

색 (어두운 팔레트 상수, `EW.PipePalette` 와 같은 값): `Slate`, `Rust`, `Moss`, `Dark`, `Brown`, `Valve`, `Blood`, `Black`, 또는 `#RRGGBB`.
파이프는 쓰레기장 규칙을 따른다: 가로만 (세로 dir 은 거절), 밝기 0.3 넘는 색은 거절.

## 4. 적용과 확인

```
python Tools/map_edit.py check 편집목록.json      # 검사만
python Tools/map_edit.py apply 편집목록.json      # 검사 통과하면 Assets/Game/Data/MapEdits/<맵ID>.json 에 덧붙임
Tools/ew_map.sh M17                                # 씬 다시 만들기 + EditMode + 경계 검사
Tools/ew_test.sh playmode "MapBoundaryTests|CameraFramingTests"
python Tools/map_edit.py list M17                  # 저장된 편집 보기
python Tools/map_edit.py undo M17 2                # 마지막 2건 되돌리기
```

도구가 거절하는 것: 모르는 op/kind/색, 짧은 ID 가 목록에 없음, 맵 경계 밖 위치, 세로 파이프, 밝은 파이프 색. 하나라도 걸리면 아무것도 쓰지 않는다.
씬 만들 때 대상 경로를 못 찾으면 (방 코드가 바뀌어 경로가 달라진 경우) 콘솔에 경고하고 건너뛴다.

검사 테스트:
- EditMode `MapEditTests`: 편집 데이터 형식, 추가한 것이 씬에 있고 경계 안, 이동한 것이 그 자리, 지운 것이 없음, 추가한 장식에 충돌체 없음 (낙하 방지와 길 막힘에 영향 없음), 파이프는 가로와 어두운 색.
- PlayMode `MapBoundaryTests` (모든 맵: 맵 밖으로 떨어지지 않음), `CameraFramingTests` (모든 맵: 캐릭터 1/4 위치).

## 5. 한계

- 편집으로 추가하는 것은 장식(색 블록)이다. 충돌체(벽, 발판)와 상호작용, 인물은 방 코드에서 바꾼다 (요청하면 코드로 옮긴다).
- 방 코드를 고치면 같은 이름 형제의 순서(`이름#k`)가 바뀌어 예전 편집의 경로가 어긋날 수 있다. 그때는 다시 내보내고 편집 목록을 맞춘다.
