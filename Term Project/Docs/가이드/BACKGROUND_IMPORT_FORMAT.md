# 배경 PNG 가져오기 설계 (2026-11-28 6차 9번)

`EW/Export Backgrounds` 로 내보낸 PNG(`Output/BackgroundExport/`)를 개발자가 고쳐서 돌려줄 때 게임에 다시 넣는 규칙이다.
이번 작업에서는 가져오기 도구를 만들지 않았다 (설계만). 내보내기는 읽기 전용이었고 원본 그림, GUID, 임포트 설정(.meta)은 바꾸지 않았다.

## 1. 돌려주는 파일과 이름 규칙

내보낸 이름을 그대로 쓴다. 폴더 구조도 같다.

| 돌려주는 파일 | 뜻 | 가져올 때 하는 일 |
|---|---|---|
| `<맵ID>_<이름>/composite.png` | 맵 배경 한 장 전체를 다시 그린 것 | 그 맵의 새 배경 레이어 한 장으로 넣는다 (아래 3) |
| `<맵ID>_<이름>/layers/<레이어>.png` | 레이어 하나만 고친 것 | 그 레이어 이름의 새 그림 한 장으로 넣는다 |
| `assets/<에셋>.png` | 배경에 쓰인 스프라이트 하나를 고친 것 | 같은 이름의 원본을 덮어쓰지 않고 새 파일로 넣는다 (아래 4) |
| `assets/new_<이름>.png` | 새 에셋 | 새 에셋 위치에 넣는다 (아래 4) |
| `<맵ID>.json` | (고치지 않아도 됨) | 위치, 크기, 레이어 순서를 바꾸고 싶으면 sprites 의 x, y, w, h, order 를 고친다 |

composite 가 타일로 나뉘었던 맵(`composite_r{행}c{열}.png`)은 같은 타일 이름으로 돌려주거나, 이어붙인 한 장을 `composite.png` 로 돌려준다.

## 2. 크기와 좌표

- 내보낸 그림은 유닛당 32 픽셀 (`pixelsPerUnit`), 그림 왼쪽 위 픽셀이 월드 (`originWorldX`, `originWorldY`) 이다.
  월드 x = originWorldX + 픽셀x / 32, 월드 y = originWorldY - 픽셀y / 32.
- 그림 크기가 그대로면 (가로, 세로 픽셀이 json 의 imageW, imageH 와 같으면) 위치와 축척을 그대로 쓴다.
- 그림 크기가 달라졌을 때:
  - 같은 비율로 커지거나 작아졌으면 (예: 2배로 그림) 유닛당 픽셀 수를 그 비율로 바꿔 같은 맵 범위에 맞춘다 (2배면 64). 게임 화면 픽셀 크기와 달라지므로 보고에 적는다.
  - 비율이 다르면 맵 범위(경계)가 바뀐 것으로 본다. 가져오기 도구는 멈추고 묻는다: (a) 그림을 맵 경계에 늘려 맞춘다, (b) 왼쪽 아래를 맞추고 남는 부분을 자른다, (c) 맵 경계를 그림에 맞춰 넓힌다 (방 코드의 격자, 출구, 스폰, 낙하 방지 벽을 함께 고쳐야 한다).
  - 맵 경계(boundsW, boundsH)를 바꾸려면 그림이 아니라 방 코드(`EWRooms*.cs`)의 격자 크기를 먼저 바꾼다. 출구 좌표는 `Tools/rebuild_layout.py` 를 다시 돌려 맞춘다.

## 3. 가져온 그림을 게임에 넣는 방법 (도구를 만들 때)

1. 가져온 PNG 는 `Assets/Game/Art/Imported/Backgrounds/<맵ID>/` 에 새 파일로 복사한다 (원본 그림 폴더에 덮어쓰지 않는다. 원본과 GUID 는 그대로).
2. 임포트 설정: Sprite, Point 필터, 압축 없음, 유닛당 픽셀 32 (또는 2 에서 정한 값), 피벗 왼쪽 위. 이 설정은 새 파일의 .meta 에만 쓴다.
3. 맵 편집 데이터 층(`Assets/Game/Data/MapEdits/<맵ID>.json`, `MAP_EDIT_FORMAT.md`)에 `{"op": "add", "kind": "image", "file": "...", "layer": "decor_back", "x": ..., "y": ..., "order": ...}` 로 적는다.
   씬을 만들 때(`EWSceneBuilder.BuildRoom` -> `EWMapEdits.ApplyToRoom`) 그 그림을 그 레이어 자리에 놓는다. composite 를 넣으면 그 맵의 원래 배경 레이어(시차 원경, 뒤 장식)는 끄고(삭제가 아니라 비활성화) 새 한 장을 쓴다.
4. 시차 레이어(parallax_far, parallax_mid)는 json 의 parallax 값(카메라를 따라가는 비율)을 그대로 Parallax 컴포넌트에 넣는다. 가져온 그림은 기준 카메라 위치에서 내보낸 모습과 같아야 한다.
5. 지형(terrain) 레이어를 고친 그림은 보이는 모습만 바꾼다. 충돌(벽, 바닥, 발판)은 방 코드의 격자에서 만든다. 그림과 충돌이 어긋나면 격자를 고친다.

## 4. 에셋을 고치거나 새로 넣을 때

- 고친 에셋 `assets/<에셋>.png`: `Assets/Game/Art/Imported/Assets/<에셋>.png` 로 새로 넣고, 그 에셋을 쓰던 곳(json 의 sprites 에서 sprite 이름으로 찾는다)을 편집 데이터로 새 그림으로 바꾼다. 원본 그림은 그대로 둔다.
- 새 에셋 `assets/new_<이름>.png`: 같은 폴더에 넣고 편집 데이터의 add 로 놓는다.
- 아틀라스(여러 그림이 한 장에 있는 텍스처)에서 잘라 낸 에셋은 잘린 한 장으로 돌아온다. 원래 아틀라스를 고치지 않고 낱장으로 쓴다.

## 5. 가져온 뒤 확인할 테스트

| 확인 | 방법 |
|---|---|
| 컴파일 오류 0 | `Tools/ew_setup.sh` |
| 맵 경계 안에 그림이 있고 맵 밖으로 떨어지지 않는다 | PlayMode `MapBoundaryTests` (모든 맵) |
| 낙하 방지 벽과 바닥이 그대로다 (그림이 충돌을 바꾸지 않음) | `MapBoundaryTests`, EditMode `MapEditTests` (추가 그림에 충돌체 없음) |
| 카메라 규칙 (캐릭터 1/4 위치, 맵 밖을 비추지 않음) | PlayMode `CameraFramingTests` |
| 가로 파이프 규칙 (쓰레기장 맵) | PlayMode `PipeDecorTests` |
| 색이 바뀌지 않았다 | 내보내기 INDEX 의 색 검사처럼 원본 PNG 와 몇 픽셀 비교 |
| 사람이 보기 | 맵마다 스크린샷 (`Tools/shot.sh` 또는 `EW/Export Map Screens` 의 _game.png) |
