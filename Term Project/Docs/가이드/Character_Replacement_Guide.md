# 캐릭터 그림 교체 안내

새 그림으로 바꿀 때 **장면, 애니메이션, 코드 연결이 끊기지 않게** 지켜야 할 규칙이다. 지금 그림은 회색 박스 단계의 임시 픽셀 그림(`Assets/Game/Art/Placeholder`)과 대화 초상(`Assets/Game/Art/Portraits`)이다.
현재 값은 `python Tools/extract_character_assets.py` 를 실행하면 생기는 `Output/Character_Asset_Extract/` 의 `Character_Asset_Manifest.csv` 와 각 캐릭터 폴더의 접촉 시트에서 확인할 수 있다.

## 1. 가장 안전한 방법: 같은 파일을 덮어쓰기

Unity 는 그림을 **파일 이름이 아니라 .meta 의 GUID** 로 연결한다. 애니메이션(.anim)은 "시트 GUID + 스프라이트 internalID" 로 프레임을 가리킨다.

1. Unity 를 닫거나, 열린 상태라면 Project 창 밖(탐색기)에서 작업한다.
2. 바꿀 시트 PNG (예: `Assets/Game/Art/Placeholder/Lu_Walk.png`) 를 **같은 이름, 같은 크기, 같은 칸 배치**의 새 그림으로 덮어쓴다.
3. **`.meta` 파일은 지우거나 바꾸지 않는다.** (지우면 GUID 가 새로 생겨 모든 애니메이션 연결이 끊긴다)
4. Unity 로 돌아오면 자동으로 다시 가져온다. 접촉 시트와 같은 위치에 그림이 오면 끝.

이 방법이면 애니메이션, 장면, 코드 어느 것도 고칠 필요가 없다.

### 지켜야 할 값 (현재 기준)

| 항목 | 현재 값 | 바꾸면 생기는 일 |
|---|---|---|
| 프레임 크기 | 보통 48x64 px (라비엘 변신 80x96, 아우렐리우스 64x96. 캐릭터별 값은 Character_Index.md) | 칸이 어긋나 옆 프레임이 섞여 보인다 |
| 칸 배치 | 시트 안 가로 한 줄, 왼쪽부터 0, 1, 2 ... (사각형 좌표는 manifest 의 rect 칸) | 프레임 순서가 바뀐다 |
| 피벗 | 아래 가운데 (0.5, 0) = 발 위치 | 캐릭터가 바닥에 뜨거나 묻힌다 |
| Pixels Per Unit | 32 | 캐릭터 크기가 바뀐다 (높이 1.45 유닛 기준 루) |
| Filter Mode | Point (no filter) | 픽셀이 뭉개진다 |
| 바라보는 방향 | 오른쪽 (Art_<id>.asset 의 facesRight, 왼쪽은 좌우 반전) | 반대로 걷는다 |

## 2. 프레임 수나 크기를 바꾸고 싶을 때

프레임이 늘거나 크기가 달라지면 덮어쓰기만으로는 안 된다.

1. 새 시트를 덮어쓴 뒤 Unity 에서 그 PNG 를 선택 → Inspector → **Sprite Editor** 에서 칸을 다시 나눈다. 기존 칸의 이름(`Lu_Walk_0` ...)은 그대로 두고 칸 크기만 바꾸면 internalID 가 유지되어 연결이 남는다.
2. 늘어난 프레임은 그 상태의 .anim (`Assets/Game/Art/Generated/Anim/<id>/<id>_<상태>.anim`) 을 Animation 창에서 열어 키프레임을 추가한다. 프레임 간격은 manifest 의 clip_fps 와 duration_s 참고.
3. 피벗은 Sprite Editor 에서 Bottom Center (또는 Custom 0.5, 0).
4. 크기가 달라지면 `Assets/Game/Data/Art/Art_<id>.asset` 의 **height** (머리 높이, 유닛) 를 맞춘다. 머리 위 말풍선, 표시 위치(Actor.HeadPos)가 이 값을 쓴다.

## 3. 대화 초상(스탠딩) 교체

- 파일: `Assets/Game/Art/Portraits/<id>_<감정>.png` (예: `lu_smile.png`). 대화 데이터는 감정 이름으로 고른다 (`dialogue_ko.json` 의 줄 `e` 값).
- 같은 이름으로 덮어쓰고 .meta 는 그대로 둔다. 크기는 지금 그림과 같은 비율을 권장한다 (각 캐릭터 `<id>_portraits.png` 에 크기 표시).
- 새 감정을 추가하려면 `<id>_<새감정>.png` 를 넣고 대사 줄의 `e` 에 그 감정 이름을 쓴다.

## 4. 하면 안 되는 것

- `.meta` 지우기, 다른 파일의 .meta 복사해 붙이기 (GUID 충돌)
- 시트 파일 이름 바꾸기 (Unity 안에서 이름을 바꾸면 GUID 는 유지되지만, 문서와 manifest 의 경로가 안 맞게 된다)
- 상태 이름(.anim 파일 이름의 `<상태>`) 바꾸기: 코드가 `"Walk"`, `"Down"`, `"GetUp"` 같은 이름으로 상태를 찾는다. 없는 상태는 대체 상태로 넘어가 연출이 달라진다
- 외부 에셋(`Assets/ThirdParty`, 경비 드론)을 라이선스 확인 없이 바꾸거나 배포

## 5. 바꾼 뒤 확인

1. `python Tools/extract_character_assets.py` 를 다시 돌려 접촉 시트를 새로 만든다 (Docs 폴더만 다시 쓴다). 칸, 피벗, 시간이 예상대로인지 본다.
2. Unity 에서 그 캐릭터가 나오는 장면을 Play 로 확인 (걷기, 앉기, 쓰러짐처럼 발이 바닥에 닿는 상태를 특히).
3. Test Runner 의 PlayMode 시험 중 연출 시험(`PlaytestRound*`)은 상태 이름이 있는지에 기대는 것이 있으니 함께 돌린다.


## 5차 도트 규격

루의 Crouch·CrouchWalk·TankCrouch·TankCower·TankStruggle 시트는 개별 타일 48×64, 32 PPU, 불투명 높이 24px, 하단 피벗을 유지한다. 루 및 베넬 기본 배율은 해당 `CharacterArt`에서 조절한다. M31 모니터 메이린도 일반 `Art_meilin.visualScale`을 사용한다. [프레임 측정표](../Round5/Character_Frame_Measurements.csv)를 참고한다.
