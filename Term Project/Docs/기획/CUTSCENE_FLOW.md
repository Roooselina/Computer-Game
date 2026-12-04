# 컷신 흐름 (2026-11-25 스토리 재구성)

기준: Docs/설정/스토리/NOTES_STORY.md.
모든 컷신은 `Cutscene.Play` 로 실행한다. Enter 한 번으로 건너뛰고, 건너뛰면 마무리 함수(완료 플래그, 인물 위치)만 적용된다.
선택지와 조작 부분(미니게임, 전투)은 컷신 밖에서 실행해 건너뛰기로 지나가지 않는다. 장 제목 카드는 띄우지 않는다.
연출은 회색 박스 수준이다. 카메라, 인물 위치, 그림은 사람이 확인해야 한다.

| 장 | 컷신 id (완료 플래그) | 내용 | 코드 |
|---|---|---|---|
| 프롤로그 | op_village, op_house, op_desktop_land, op_transfer | 불타는 마을, 무너진 집, 컴퓨터 안, 강제 전송 | StoryEventsQwer.cs |
| 1 | op_tank (op_tank_done) | 연구원 접근, 제압 장치, 방전, 쓰러짐, 깨어나 둘러봄, 경보와 생포 메시지 | LabScene |
| 1 | c3_boss_intro | 숨 고르기, 뒤 문 쾅, 실루엣, 오른쪽 문, 핑거스냅, 경고등, 낙하, 베넬 | VenelleIntro |
| 1 | (선택) v_down_ask | 쓰러진 베넬: 처치 / 살림 | VenelleDownedChoice |
| 1 | d_box, d_choc / d_flee | 상자 장면, 도망 / 초콜릿 선택 | StoryEventsRebuildA BoxScene |
| 2 | e_alarm | 경보, 괴물들 (이후 타임러시 조작) | RushAlarm |
| 2 | e2_crash_done, e2_gate | 승강기 추락, 음산한 입구 해킹 | LiftFall, GateBody |
| 3 | f_light_on, f2_started, f2_end | 머리장식 빛, 포식자 깨어남, 큰 파이프 낙하 | |
| 3 | g_meet_done, g2_net_done | 008 만남, 쇠그물과 F | MeetBody, NetScene |
| 4 | h2_done, i_tent_done, i_out, j_night | 부품 전달, 텐트 회의, 008 이탈, (동행) 린든 좋아/싫어와 밤, 008 재합류 | |
| 5 | k_report, k_lure, k_gate, k_grinder | F 의 거래, 008 유인, 차단 문, 분쇄 (사이에 연타 게이지, 슬로모션 3회) | GrinderOperation |
| 5 | l_in_done, l_out | 관제실, 배터리, 긴급 방송, 008 선택 3종, F 떠남 | |
| 6 | m_stop_done, m_hack, m_room_seen, m_coat | 베넬 멈춤, 카드키 해킹, 베넬의 방, 코트 | |
| 7 | n_caged, n2_spray, n2_open | 철창 실험체 선택, 경비원 제압과 경보 (사이에 1분 생존), 철창 해제와 방송 | |
| 7 | o2_meet, o2_down, o2_outside_done, p_monitor | 메이린 등장, 기관총과 봉인, 문 밖의 루, 모니터 녹화와 피 튀김 | |
| 8 | q_stop_done, c8_meet, c8_end | 베넬...?, 라비 변신, 붙잡힘과 정체 인지 | |
| 8 | r_room, r_fb1_talk, r_flyer, r_back1, r_flash2, r_truth | 연구실, 회상 1, 전단지, 회상 2 (계절 색), 진실 | |
| 9 | s_lockdown, s_exit, s_lift_said, s_ride | 폐쇄 경보, 카드 거절, 라비엘 변신, 승강기 통로 | |
| 9 | t_lac_meet, u_capture | 라크리모사, 강림 (객체 감지 상자, 검은 손), 소멸 | |
| 10 | v_fall, v_security, v_exit | 분석기 추락과 한계 방출 1, 보안 프로그램 뒤, 출구와 한계 방출 2 | StoryEventsRebuildC |
| 10 | w_confront, w_limit3, w_end | 최종 홀, 한계 방출 3과 세 아이들, 붕괴와 자폭 | |
| 11 | x_end | 콘크리트 아래, 깜빡임, 마지막 말, 화이트아웃 → 튕긴 효과 (실제 종료 없음) → 타이틀 | Ending, Vfx.CrashWindow |
