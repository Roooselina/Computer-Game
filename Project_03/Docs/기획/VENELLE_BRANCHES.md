# 베넬 분기 (2026-11-25 스토리 재구성)

기준: Docs/설정/스토리/NOTES_STORY.md, 결정: Docs/기획/REBUILD_PLAN.md 7장.

## 1. 갈림 (1장)

| 선택 | 위치 | 저장 | 이후 |
|---|---|---|---|
| 처치 | C02 쓰러진 베넬 앞 (v_down_ask 0) | venelleState downed, c3_killed | 상자 장면 없음. 폐기소는 루 혼자. 7장 메이린전 직전에 다시 나타난다 (시설이 회수) |
| 살림 → 도망 | M15 상자 장면 (n_d_ask 0) | venelleState apart, venelle_fled | 폐기소는 루 혼자. 7장 메이린전 직전에 다시 나타난다 |
| 살림 → 초콜릿 | M15 (n_d_ask 1, 초콜릿 1개 소모) | venelleState ally, venelle_choco | 동료로 합류. 린든 착각 (5장 관제실까지) |

## 2. 장면 차이

- 혼자 루트는 대사 id 끝이 _solo, 동행은 _v (StoryEventsRebuildA 의 VS 함수). 혼자판에서 바꾼 줄은 대사 데이터에 added 표시.
- 동행만: 텐트 회의의 간부 폭로, 008 이탈, 밤의 린든 좋아/싫어 (var linden_answer), 베넬의 방, 관제실의 "린... 린?".
- 혼자 루트는 베넬의 방에 들르지 않는다. 분쇄기 용액 대신 폐기소 약품통.
- 메이린전: 동행이면 베넬이 같이 있고, 혼자 루트면 "누, 누나?!" 와 함께 베넬이 나타나 루를 던진다. 메이린전 자체는 루가 싸운다.

## 3. 합류와 끝

- 7장 o2_down 마무리(FinMeilinDown)에서 어느 루트든 venelleState dead, venelle_dead, meilin_dead (확정 결정: 메이린 퇴각, 생존 분기 없음).
- 8장 이후는 루트와 상관없이 같다. 기록용 플래그(venelle_choco / venelle_fled / c3_killed)는 남는다.

## 4. 검수 도구

Esc 검수 도구의 사건 프리셋마다 초콜릿 / 도망 / 처치를 고를 수 있다 (`ReviewMode.ApplyVenelle`).
