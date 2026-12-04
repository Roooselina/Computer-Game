# -*- coding: utf-8 -*-
"""
2026-11-25 스토리 재구성 (단계 2): Assets/Game/Resources/EW/world_layout.json 을 새 스토리(Docs/설정/스토리/NOTES_STORY.md) 기준으로 다시 만든다.
맵 45 -> 35 (Docs/기획/REBUILD_PLAN.md 2장). 출구는 방 정의(EWRooms*.cs)의 LExit / LDoor 가 이 파일에서 읽는다.
events 는 Esc 검수 도구의 사건 프리셋이다 (before 로 선행 사건을 이어 붙인다).
주의: 다시 실행하면 JSON 을 통째로 덮어쓴다. 이후 도면 반영은 이 파일을 고쳐 다시 만든다.
실행: python Tools/rebuild_layout.py
"""
import io, json, os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'Assets', 'Game', 'Resources', 'EW', 'world_layout.json')
M = []


def m(id, scene, name, ch, zone, floor, goal, exits=(), nxt=(), spawns=('start',), req=(), space=(), safe='start'):
    M.append(dict(id=id, scene=scene, name=name, chapter=ch, zone=zone, floor=floor, goal=goal, optional=False, safeSpawn=safe,
                  exits=[dict(id=e[0], to=e[1], spawn=e[2], kind=e[3] if len(e) > 3 else 'edge', require=e[4] if len(e) > 4 else '',
                              block=e[5] if len(e) > 5 else '', blocked=e[6] if len(e) > 6 else '', note='') for e in exits],
                  next=[dict(map=n[0], label=n[1], cond=n[2] if len(n) > 2 else '') for n in nxt], spawns=list(spawns), requires=list(req),
                  spaceLines=list(space), anchors=[]))


# ---------------------------------------------------------------- 프롤로그, 1장
m('P01', 'P01_BurningVillage', '불타는 마을', 'prologue', '0 집과 마을', '지상', '연출 장면', nxt=[('P02', '무너진 집', '연출')])
m('P02', 'P02_RuinedHouse', '무너진 집', 'prologue', '0 집과 마을', '지상', '연출 장면', nxt=[('P03', '컴퓨터 안', '연출')])
m('P03', 'P03_FriendDesktop', '컴퓨터 안', 'ch1', '1 실험동', '단말', '안내서와 접속 기록을 살펴본다', nxt=[('C01', '실험실', '접속 기록 조사 후 연출')])
m('C01', 'C01_TankLab', '실험실', 'ch1', '1 실험동', 'B3', '문으로 나간다', nxt=[('M58', '격리 실험동 복도', '문 조사 (c01_door)')], spawns=('start', 'tank'))
m('M58', 'M58_IsolationHall', '격리 실험동 복도', 'ch1', '1 실험동', 'B3', '복도 끝으로',
  exits=[('M58.east', 'M63', 'start', 'edge')], nxt=[('M63', '실험동 배선실')], spawns=('start', 'from_m63'), req=('c1_left_lab',))
m('M63', 'M63_WiringRoom', '실험동 배선실', 'ch1', '1 실험동', 'B3', '전선을 타고 위쪽 출구로',
  exits=[('M63.west', 'M58', 'from_m63', 'edge'), ('M63.east', 'C02', 'start', 'edge')], nxt=[('C02', '격리 복도')], req=('c1_left_lab',))
m('C02', 'C02_EscapeWing', '격리 복도', 'ch1', '1 실험동', 'B3', '베넬',
  exits=[('C02.east', 'M15', 'start', 'edge', 'c3_boss_done', '', 'sys_locked')], nxt=[('M15', '상자가 있는 방', '베넬 전투 뒤')],
  spawns=('start', 'from_box'), space=('n_c_door',))
m('M15', 'M15_ObservationLounge', '상자가 있는 방', 'ch1', '1 실험동', 'B3', '오른쪽 문으로',
  exits=[('M15.west', 'C02', 'from_box', 'edge', '', 'e_alarm', 'sys_locked'), ('M15.east', 'M48', 'start', 'edge', 'c1_done', '', 'n_wait')],
  nxt=[('M48', '승강장 복도')], req=('c3_boss_done',), spawns=('start', 'box', 'from_rush'))
# ---------------------------------------------------------------- 2장
m('M48', 'M48_PlatformRush', '승강장 복도', 'ch2', '2 승강장', 'B3', '뒤에서 오는 공격을 피해 승강기까지',
  exits=[('M48.west', 'M15', 'from_rush', 'edge', '', 'e_alarm', 'n_back_sealed')], nxt=[('M59', '화물 승강기 승강장', '승강기 탑승 연출')], req=('c1_done',))
m('M59', 'M59_LiftLanding', '화물 승강기 승강장', 'ch2', '2 승강장', 'B3', '승강기에 뛰어 탄다', nxt=[('M16', '화물 승강기', '추락 연출')], spawns=('start',), req=('e_rush_done',))
m('M16', 'M16_CargoLift', '화물 승강기', 'ch2', '2 승강장', 'B3->B?', '추락한 승강기에서 나와 입구를 해킹한다',
  nxt=[('M20', '지하 처리소 1', '입구 해킹 연출')], spawns=('start', 'crash'), req=('e_rush_done',))
# ---------------------------------------------------------------- 3장
m('M20', 'M20_MaintTunnel', '지하 처리소 1', 'ch3', '3 폐기소', '지하', '어둠 속을 지나 안쪽으로',
  exits=[('M20.east', 'M21', 'start')], nxt=[('M21', '지하 처리소 2')], spawns=('start', 'from_m21'), req=('e2_gate_open',))
m('M21', 'M21_Workshop', '지하 처리소 2', 'ch3', '3 폐기소', '지하', '파이프와 전선을 타고 건너간다',
  exits=[('M21.west', 'M20', 'from_m21'), ('M21.east', 'M22', 'start')], nxt=[('M22', '포식자 추격 수로')], spawns=('start', 'from_m22'))
m('M22', 'M22_ConveyorHall', '포식자 추격 수로', 'ch3', '3 폐기소', '지하', '시체 포식자에게서 복도 끝까지 도망친다',
  exits=[('M22.west', 'M21', 'from_m22', 'edge', '', 'f2_started', 'n_back_sealed')], nxt=[('M49', '거대 쓰레기 홀', '추격 끝 연출')], spawns=('start',))
m('M49', 'M49_TrashHall', '거대 쓰레기 홀', 'ch3', '3 폐기소', '지하', '008 을 따라 벽면 파이프로',
  exits=[('M49.pipe', 'M17', 'start', 'door', 'g_meet_done', '', 'n_wait'), ('M49.east', 'M50', 'start', 'edge', 'g2_net_done', '', 'n_wait')],
  nxt=[('M17', '생존자 거처', '008 을 만난 뒤'), ('M50', '분쇄기 홀', 'F 의 시험을 받은 뒤')], spawns=('start', 'from_pipe', 'from_grinder'),
  space=('n_g_meet_v', 'n_g_meet_solo'))
m('M17', 'M17_WasteShelter', '생존자 거처', 'ch3', '3 폐기소', '지하', 'F 를 만난다',
  exits=[('M17.gap', 'M60', 'start', 'pipe', 'i_out_done', 'j_night_done'), ('M17.pipe', 'M49', 'from_pipe', 'pipe'), ('M17.house', 'M18', 'start', 'edge', 'h2_done', '', 'n_wait')],
  nxt=[('M49', '거대 쓰레기 홀'), ('M18', '텐트', '펌프 부품을 전한 뒤'), ('M60', '파이프 틈 통로', '쫓겨난 뒤 베넬을 따라')], spawns=('start', 'from_pipe', 'from_house', 'from_gap'), req=('g_meet_done',))
# ---------------------------------------------------------------- 4장
m('M50', 'M50_GrinderHall', '분쇄기 홀', 'ch4', '3 폐기소', '지하', '포식자를 피해 펌프 부품 셋을 찾는다 / 분쇄기 작전',
  exits=[('M50.west', 'M49', 'from_grinder', 'edge', '', 'k_grind_started', 'n_back_sealed')],
  nxt=[('M49', '거대 쓰레기 홀'), ('M51', '쓰레기장 관제실', '분쇄기 작전 뒤 연출')], spawns=('start', 'grinder', 'pipe_hide'), req=('g2_net_done',))
m('M18', 'M18_PumpRoom', '텐트', 'ch4', '3 폐기소', '지하', '생존자 회의',
  exits=[('M18.west', 'M17', 'from_house', 'edge')], nxt=[('M17', '생존자 거처', '회의 뒤 쫓겨남')], spawns=('start',), req=('h2_done',))
m('M60', 'M60_ConcretePipe', '파이프 틈 통로', 'ch4', '3 폐기소', '지하', '밤 / 거처로',
  exits=[('M60.out', 'M17', 'from_gap', 'edge', 'j_night_done', '', 'n_wait')], nxt=[('M17', '생존자 거처', '밤 뒤')], spawns=('start', 'from_tent', 'night'), req=('i_tent_done',))
# ---------------------------------------------------------------- 5장
m('M51', 'M51_ControlRoom', '쓰레기장 관제실', 'ch5', '3 폐기소', '지하 위', '비상구 카드키를 찾아 위로',
  exits=[('M51.east', 'M23', 'start', 'edge', 'has_exit_card', '', 'n_l_need_card')], nxt=[('M23', '비상 계단')], spawns=('start',), req=('k_grind_done',))
# ---------------------------------------------------------------- 6장
m('M23', 'M23_VerticalShaft', '비상 계단', 'ch6', '4 숙소동', 'B2->2F', '계단을 오른다',
  exits=[('M23.top', 'M24', 'start', 'edge')], nxt=[('M24', '숙소 복도')], spawns=('start', 'from_dorm'), req=('has_exit_card',))
m('M24', 'M24_Laundry', '숙소 복도', 'ch6', '4 숙소동', '2F', '임시 수용소 쪽으로',
  exits=[('M24.west', 'M23', 'from_dorm', 'edge'), ('M24.east', 'M27', 'start', 'edge', 'm_ready', '', 'n_wait')],
  nxt=[('M25', '베넬의 방', '베넬 동행'), ('M27', '임시 수용소')], spawns=('start', 'from_room', 'from_holding'), space=('n_m_stop', 'n_m_holding_v'))
m('M25', 'M25_VenelleRoom', '베넬의 방', 'ch6', '4 숙소동', '2F', '방을 살펴본다',
  exits=[('M25.door', 'M24', 'from_room', 'door', 'm_room_seen', '', 'n_wait')], nxt=[('M24', '숙소 복도')], spawns=('start',), req=('m_room_open',))
# ---------------------------------------------------------------- 7장
m('M27', 'M27_HoldingBlock', '임시 수용소', 'ch7', '5 실험동', '2F', '레이저와 순찰을 피해 지나간다',
  exits=[('M27.west', 'M24', 'from_holding', 'edge', '', 'n_entered', 'n_back_sealed')],
  nxt=[('M53', '대기소', '도와줌'), ('M52', '실험동 복도', '지나감')], spawns=('start',), req=('m_ready',))
m('M53', 'M53_WaitStation', '대기소', 'ch7', '5 실험동', '2F', '1분 버티고 철창을 연다',
  exits=[('M53.east', 'M52', 'start', 'edge', 'n2_done', '', 'n_wait')], nxt=[('M52', '실험동 복도')], spawns=('start',))
m('M52', 'M52_LabWing', '실험동 복도', 'ch7', '5 실험동', '2F', '방화벽을 떨어뜨리며 달린다',
  exits=[('M52.east', 'M28', 'start', 'edge')], nxt=[('M28', '2F-C03')], spawns=('start',))
m('M28', 'M28_ReceptionHall', '2F-C03 인체 개조실', 'ch7', '5 실험동', '2F', '메이린',
  nxt=[('M61', '관찰실 계단', '봉인 연출')], spawns=('start',), req=('o_run_done',))
m('M61', 'M61_ObservationStairs', '관찰실 계단', 'ch7', '5 실험동', '2F->3F', '계단으로 관찰실에 올라간다',
  exits=[('M61.top', 'M31', 'start', 'edge')], nxt=[('M31', '관찰실')], spawns=('outside', 'from_obs'),
  req=('o2_sealed',), space=('n_o2_outside',), safe='outside')
m('M31', 'M31_ControlTower', '관찰실', 'ch7', '5 실험동', '3F', '경보와 CCTV 를 끈다',
  exits=[('M31.west', 'M61', 'from_obs', 'edge'), ('M31.east', 'M64', 'start', 'edge', 'p_alarm_off', '', 'n_wait')], nxt=[('M64', '상층 회랑 입구')], spawns=('start', 'from_corridor'),
  req=('o2_sealed',))
# ---------------------------------------------------------------- 8장
m('M64', 'M64_UpperCorridorEntry', '상층 회랑 입구', 'ch8', '6 연구 구역', '3F', '복도를 따라 회랑으로',
  exits=[('M64.west', 'M31', 'from_corridor', 'edge', '', 'q_stop_done', 'n_back_sealed'), ('M64.east', 'M32', 'start', 'edge')],
  nxt=[('M32', '상층 회랑')], spawns=('start', 'from_m32'), req=('p_alarm_off',))
m('M32', 'M32_UpperCorridor', '상층 회랑', 'ch8', '6 연구 구역', '3F', '라비엘 / 폐쇄 때는 회랑 중간 문으로',
  exits=[('M32.west', 'M64', 'from_m32', 'edge', '', 'q_stop_done', 'n_back_sealed'),
         ('M32.east', 'M33', 'start', 'edge', 'c8_duel_done', '', 'n_wait'),
         ('M32.mid', 'M56', 'start', 'door', 's_lockdown', '', 'sys_locked')],
  nxt=[('M33', '라비엘 연구실'), ('M56', '비상구 복도', '폐쇄 경보 뒤')], spawns=('start', 'from_room', 'from_exit'), space=('n_s_alarm',))
m('M33', 'M33_RavielRoom', '라비엘 연구실', 'ch8', '6 연구 구역', '3F', '라비엘의 이야기',
  exits=[('M33.west', 'M32', 'from_room', 'edge', 'r_truth_done', '', 'n_wait')], nxt=[('M32', '상층 회랑', '진실을 들은 뒤')],
  spawns=('start', 'table'), req=('c8_duel_done',))
m('M54', 'M54_ForestClearing', '숲 공터 (회상)', 'ch8', '회상', '-', '숲 안쪽으로', exits=[('M54.east', 'M62', 'start', 'edge', 'r_fb1_talk', '', 'n_wait')],
  nxt=[('M62', '숲 열매터')], spawns=('start', 'from_berry'))
m('M62', 'M62_ForestBerries', '숲 열매터 (회상)', 'ch8', '회상', '-', '열매를 따고 전단지를 본다', exits=[('M62.west', 'M54', 'from_berry', 'edge')],
  nxt=[('M33', '라비엘 연구실', '회상 끝')], spawns=('start',))
m('M55', 'M55_RavielHouse', '라비엘의 집 (회상)', 'ch8', '회상', '-', '문 밖으로 / 계절이 지나간다', nxt=[('M33', '라비엘 연구실', '회상 끝')], spawns=('start',))
# ---------------------------------------------------------------- 9장
m('M56', 'M56_ExitHall', '비상구 복도', 'ch9', '6 연구 구역', '3F', '기계를 부수며 비상구로',
  exits=[('M56.west', 'M32', 'from_exit', 'door'), ('M56.east', 'M57', 'start', 'edge', 's_exit_denied', '', 'n_wait')],
  nxt=[('M57', '상층 승강장', '비상구가 막힌 뒤')], spawns=('start', 'from_lift'), req=('s_lockdown',))
m('M57', 'M57_LiftShaft', '상층 승강장과 승강기 통로', 'ch9', '6 연구 구역', '3F->5F', '라비엘 등에 올라탄다',
  exits=[('M57.west', 'M56', 'from_lift', 'edge')], nxt=[('M65', '승강기 통로 안', '라비엘 등에 올라 점프')], spawns=('start',), req=('s_exit_denied',))
m('M65', 'M65_LiftShaftInside', '승강기 통로 안', 'ch9', '6 연구 구역', '3F->5F', '라비엘이 쇠창살을 붙잡고 오른다', nxt=[('M37', '5층 복도', '오르기 연출')], spawns=('start',), req=('s_ride_done',))
m('M37', 'M37_ResonanceHall', '5층 복도', 'ch9', '7 상층', '5F', '라크리모사 (스피커를 부순다)',
  nxt=[('M40', '바이너리 분석기', '강림 연출')], spawns=('start',), req=('s_ride_done',))
# ---------------------------------------------------------------- 10장
m('M40', 'M40_CaptureTerminal', '바이너리 분석기', 'ch10', '단말', '-', '구속을 풀고 출구로', nxt=[('M44', '최종 홀', '출구 방전 연출')], spawns=('start',), req=('u_capture_done',))
m('M44', 'M44_TransferChamber', '최종 홀', 'ch10', '7 상층', '5F', '아우렐리우스', nxt=[('M46', '콘크리트 아래', '폭발, 크레딧')], spawns=('start',), req=('v_security_done',))
# ---------------------------------------------------------------- 11장
m('M46', 'M46_CollapsedCourt', '콘크리트 아래', 'ch11', '잔해', '-', '마지막', spawns=('start',), req=('w_end_done',))

LINKS = [
    ('P01', 'P02', 'start', 'op_village 연출'), ('P02', 'P03', 'start', 'op_house 연출'), ('P03', 'C01', 'tank', 'pc_exit 포획 연출'),
    ('C01', 'M58', 'start', '실험실 문 (c01_door)'),
    ('C02', 'M15', 'box', '베넬 살림 뒤 상자 장면'), ('M48', 'M59', 'start', '승강기 탑승 (n_e_lift)'), ('M59', 'M16', 'crash', '승강기 추락'), ('M16', 'M20', 'start', '입구 해킹 (e2_gate)'),
    ('M22', 'M49', 'start', '추격 끝 (f2_end)'), ('M49', 'M50', 'grinder', '008 에게 준비 됐다고 답함 (k_ready)'), ('M50', 'M51', 'start', '분쇄기 작전 뒤 유리창'),
    ('M18', 'M17', 'from_house', '텐트 회의 뒤 쫓겨남 (i_tent_done)'), ('M17', 'M60', 'start', '베넬을 따라 파이프 옆 틈으로 (i_out)'), ('M24', 'M25', 'start', '카드키 해킹 (m_hack)'), ('M27', 'M53', 'start', '도와줌 (n_holding_exit)'), ('M27', 'M52', 'start', '지나감 (n_holding_exit)'),
    ('M28', 'M61', 'outside', '문 밖으로 던져짐 (o2_end)'), ('M33', 'M54', 'start', '회상 1'), ('M62', 'M33', 'table', '회상 1 끝'),
    ('M33', 'M55', 'start', '회상 2'), ('M55', 'M33', 'table', '회상 2 끝'), ('M57', 'M65', 'start', '라비엘 등에 올라 통로로 점프 (s_ride)'), ('M65', 'M37', 'start', '쇠창살을 붙잡고 오름 (s_climb)'),
    ('M37', 'M40', 'start', '아우렐리우스 강림, 소멸'), ('M40', 'M44', 'start', '출구 방전'), ('M44', 'M46', 'start', '폭발, 크레딧'),
]

REMAP = [
    ('M00', 'P01'), ('M01', 'P01'), ('M02', 'P01'), ('M03', 'P01'), ('M04', 'C01', 'tank'), ('M05', 'C02'), ('M06', 'C02'), ('M07', 'C01', 'tank'),
    ('M08', 'C01', 'tank'), ('M10', 'C01', 'tank'), ('M12', 'C01', 'tank'),
    ('C03', 'M15'), ('M09', 'M15'), ('C04', 'M15'), ('C05', 'M15'), ('M14', 'M15'), ('C06', 'C02'), ('M13', 'M15'),
    ('M19', 'M60', 'from_tent'), ('M26', 'M24'), ('M29', 'M61', 'outside'), ('M30', 'M61', 'outside'), ('M34', 'M33'), ('M35', 'M33'),
    ('M36', 'M37'), ('M38', 'M37'), ('M39', 'M37'), ('M41', 'M40'), ('M42', 'M44'), ('M43', 'M44'), ('M45', 'M44'), ('M47', 'M46'),
]

SAFE = [('prologue', 'P01', 'start'), ('ch1', 'C01', 'tank'), ('ch2', 'M48', 'start'), ('ch3', 'M20', 'start'), ('ch4', 'M50', 'start'),
        ('ch5', 'M50', 'start'), ('ch6', 'M23', 'start'), ('ch7', 'M27', 'start'), ('ch8', 'M32', 'start'), ('ch9', 'M33', 'start'),
        ('ch10', 'M40', 'start'), ('ch11', 'M46', 'start'), ('end', 'M46', 'start')]

E = []
VCHOOSE = 'choose:ally,flee,kill'


def ev(id, label, ch, map, spawn='start', on=(), off=(), before='', venelle=VCHOOSE, raviel='keep', skills=(), items=(), sets=(), note='', run=''):
    E.append(dict(id=id, label=label, chapter=ch, map=map, spawn=spawn, flagsOn=list(on), flagsOff=list(off), before=before, chapterId=ch,
                  venelle=venelle, raviel=raviel, skills=list(skills), items=list(items), sets=list(sets), note=note, run=run))


def after(id, label, base, run='rv_win', on=(), off=()):
    # 2026-11-26 플레이 메모 C1: 전투 직후 검수 항목. base 사건의 프리셋으로 들어가 전투를 바로 끝낸다
    b = next(x for x in E if x['id'] == base)
    E.append(dict(b, id=id, label=label, before=base, flagsOn=list(b['flagsOn']) + list(on), flagsOff=list(b['flagsOff']) + list(off), run=run,
                  note='전투 직후 대사와 연출부터 (전투를 건너뛴다)'))


PRO = ['op_village_done', 'op_house_done', 'op_desktop_land', 'op_desktop_done', 'pc_guide_read']
ev('ch1_lab', '실험실 (연구원, 방전, 경보)', 'ch1', 'C01', 'tank', on=PRO, off=['op_tank_done', 'c1_left_lab'], venelle='set:pending')
ev('ch1_venelle', '베넬 등장과 전투', 'ch1', 'C02', 'start', on=['op_tank_done', 'c1_left_lab'], off=['c3_boss_intro', 'c3_boss_done', 'c3_killed', 'venelle_spared'],
   before='ch1_lab', venelle='set:pending', skills=['pull'], items=['chocolate:2'])
ev('ch1_kill_choice', '쓰러진 베넬: 처치 / 살림 (전투 직후)', 'ch1', 'C02', 'start', on=['c3_boss_intro', 'v_downed_ready'], before='ch1_venelle', venelle='set:pending',
   note='전투를 건너뛰고 쓰러진 베넬 앞에서 시작')
ev('ch1_choice', '상자 장면: 도망 / 초콜릿', 'ch1', 'M15', 'box', on=['c3_boss_done', 'venelle_spared'], off=['d_box_done', 'c1_done'], before='ch1_venelle', venelle='set:pending')
ev('ch2_rush', '승강장 복도 타임러시', 'ch2', 'M48', 'start', on=['d_box_done', 'c1_done', 'c3_boss_done'], before='ch1_venelle')
ev('ch2_lift', '승강기 추락', 'ch2', 'M16', 'start', on=['e_alarm', 'e_rush_done'], before='ch2_rush')
ev('ch3_dark', '지하 처리소 (빛 켜기)', 'ch3', 'M20', 'start', on=['e2_crash_done', 'e2_gate_open'], before='ch2_lift')
ev('ch3_chase', '시체 포식자 추격 1', 'ch3', 'M22', 'start', on=['f_light_on'], off=['f2_started', 'f2_chase_done'], before='ch3_dark')
ev('ch3_meet_008', '거대 쓰레기 홀: 008', 'ch3', 'M49', 'start', on=['f2_started', 'f2_chase_done'], off=['g_meet_done'], before='ch3_chase')
ev('ch3_net', '쇠그물과 F', 'ch3', 'M17', 'start', on=['g_meet_done'], off=['g2_net_done'], before='ch3_meet_008')
ev('ch4_parts', '분쇄기 홀 잠입: 펌프 부품', 'ch4', 'M50', 'start', on=['g2_net_done'], off=['part_pump', 'part_pipe', 'part_filter', 'h_parts_done'], before='ch3_net')
ev('ch4_deliver', 'F 에게 부품 전달', 'ch4', 'M17', 'from_pipe', on=['part_pump', 'part_pipe', 'part_filter', 'h_parts_done', 'h_return_done'], off=['h2_done'], before='ch4_parts')
ev('ch4_tent', '텐트 회의 (간부 폭로)', 'ch4', 'M18', 'start', on=['h2_done'], off=['i_tent_done'], before='ch4_deliver')
ev('ch4_night', '텐트 밖, 파이프 틈, 밤: 린든 좋아 / 싫어, 008 재합류', 'ch4', 'M17', 'from_house', on=['i_tent_done'], off=['i_out_done', 'j_night_done'], before='ch4_tent')
ev('ch5_prep', '분쇄기 작전 준비 (용액, 전선, 파이프)', 'ch5', 'M50', 'start', on=['i_out_done', 'j_night_done'], off=['k_spray_done', 'k_wire_found', 'k_pipes_found'], before='ch4_night')
ev('ch5_report', 'F 의 거래', 'ch5', 'M49', 'from_grinder', on=['k_spray_done', 'k_wire_found', 'k_pipes_found'], off=['k_report_done'], before='ch5_prep')
ev('ch5_grinder', '분쇄기 작전 (008 에게 준비 됐다고 답함)', 'ch5', 'M49', 'from_grinder', on=['k_report_done'], off=['k_ready', 'k_grind_done'], before='ch5_report')
ev('ch5_grinder_op', '분쇄기 작전 바로 시작 (배선관 앞: 전기 공급, 발사와 방전, 쓰러짐)', 'ch5', 'M50', 'grinder', on=['k_spray_done', 'k_wire_found', 'k_pipes_found', 'k_report_done', 'k_ready'], off=['k_grind_started', 'k_lure_done', 'k_grind_done'], before='ch5_grinder', run='rv_grinder_op')
ev('ch5_control', '쓰레기장 관제실 (008 선택 3종)', 'ch5', 'M51', 'start', on=['k_ready', 'k_grind_started', 'k_grind_done'], off=['l_in_done', 'l_008_done'], before='ch5_grinder',
   items=['chocolate:1'])
ev('ch6_stairs', '비상 계단', 'ch6', 'M23', 'start', on=['l_in_done', 'l_008_done', 'l_out_done', 'has_exit_card', 'venelle_knows_lu'], before='ch5_control', items=['battery_once:1'])
ev('ch6_room', '숙소 복도와 베넬의 방', 'ch6', 'M24', 'start', on=[], off=['m_stop_done', 'm_room_open', 'm_room_done', 'm_ready'], before='ch6_stairs')
ev('ch7_holding', '임시 수용소: 지나감 / 도와줌', 'ch7', 'M27', 'start', on=['m_stop_done', 'm_room_open', 'm_room_done', 'm_ready'], off=['n_entered', 'n_choice_done'], before='ch6_room')
ev('ch7_survive', '대기소: 1분 생존 (도와줌)', 'ch7', 'M53', 'start', on=['n_entered', 'n_choice_done'], off=['n2_done'], before='ch7_holding', sets=['var:caged=2'])
ev('ch7_labwing', '실험동 복도 질주', 'ch7', 'M52', 'start', on=['n_entered', 'n_choice_done', 'n2_done'], off=['o_run_done'], before='ch7_holding', sets=['var:caged=2'])
ev('ch7_meilin', '2F-C03 메이린', 'ch7', 'M28', 'start', on=['o_run_done'], off=['o2_meilin_met', 'o2_meilin_done', 'o2_sealed', 'show_meilin', 'meilinSpared', 'meilinKilled'], before='ch7_labwing')
ev('ch7_observation', '봉인과 관찰실', 'ch7', 'M61', 'outside', on=['o2_meilin_met', 'o2_meilin_done', 'o2_sealed'], off=['o2_outside_done', 'p_alarm_off', 'p_monitor_seen'], before='ch7_meilin')
ev('ch8_raviel', '라비엘 조우: 도망 / 전투', 'ch8', 'M32', 'start', on=['o2_outside_done', 'p_alarm_off', 'venelle_dead', 'meilin_dead'],
   off=['q_stop_done', 'c8_met', 'c8_route_chosen', 'c8_duel_done'], before='ch7_observation')
ev('ch8_lab', '라비엘 연구실 (서류철, 초코바)', 'ch8', 'M33', 'start', on=['q_stop_done', 'c8_met', 'c8_route_chosen', 'c8_duel_done'], off=['r_room_done', 'r_truth_done'],
   before='ch8_raviel', raviel='ally', sets=['friendRoute=fight'])
ev('ch8_flash1', '회상 1: 숲 공터', 'ch8', 'M54', 'start', on=['r_room_done'], off=['r_flash1_done'], before='ch8_lab', raviel='ally')
ev('ch8_flash2', '회상 2: 라비엘의 집', 'ch8', 'M55', 'start', on=['r_room_done', 'r_flash1_done', 'r_back1_done'], off=['r_flash2_done'], before='ch8_lab', raviel='ally')
ev('ch9_lockdown', '건물 폐쇄 (3분)', 'ch9', 'M32', 'from_room', on=['r_flash1_done', 'r_back1_done', 'r_flash2_done', 'r_truth_done'], off=['s_lockdown'], before='ch8_lab', raviel='ally')
ev('ch9_exit', '비상구 복도 (카드 거절)', 'ch9', 'M56', 'start', on=['s_lockdown'], off=['s_exit_denied'], before='ch9_lockdown', raviel='ally')
ev('ch9_lift', '승강기 통로 (라비엘 등에 타기)', 'ch9', 'M57', 'start', on=['s_exit_denied'], off=['s_ride_done'], before='ch9_exit', raviel='ally')
ev('ch9_lacrimosa', '5층 복도: 라크리모사', 'ch9', 'M37', 'start', on=['s_ride_done'], off=['t_lac_met', 't_lac_done', 'u_capture_done'], before='ch9_lift', raviel='ally')
ev('ch10_analyzer', '바이너리 분석기 (한계 방출 1, 2)', 'ch10', 'M40', 'start', on=['t_lac_met', 't_lac_done', 'u_capture_done'], off=['v_fall_done', 'v_security_done'],
   before='ch9_lacrimosa', raviel='ally', sets=['limitReleases=0'])
ev('ch10_final', '최종전 1단계', 'ch10', 'M44', 'start', on=['v_fall_done', 'v_security_done'], off=['w_confront_done', 'aur_phase_1_done', 'w_end_done'],
   before='ch10_analyzer', raviel='ally', sets=['limitReleases=2'])
ev('ch10_final_ui', '최종전 2단계 세 아이들 (감전, 세 아이들 연출 뒤)', 'ch10', 'M44', 'start', on=['w_confront_done', 'aur_phase_1_done', 'w_kids_done'], off=['w_end_done'],
   before='ch10_final', raviel='ally', sets=['limitReleases=3'])
# 2026-11-28 6차 6번: 최종전 2단계가 끝난 직후 3단계에서 UI 를 바꾸는 연출(w_ui)부터, 3단계(UI 간섭) 전투 시작부터
ev('ch10_final_p3', '최종전 3단계 UI 간섭 전투 시작', 'ch10', 'M44', 'start', on=['w_confront_done', 'aur_phase_1_done', 'w_kids_done', 'aur_phase_2_done'], off=['w_end_done'],
   before='ch10_final_ui', raviel='ally', sets=['limitReleases=3'])
ev('ch11_ending', '콘크리트 아래 (엔딩)', 'ch11', 'M46', 'start', on=['w_end_done', 'aurelius_dead'], off=['x_done'], before='ch10_final_ui', raviel='ally', sets=['limitReleases=3'])

# 2026-11-26 플레이 메모 C1: 각 전투가 끝난 직후부터 보는 검수 항목
after('ch7_survive_after', '대기소: 1분 버티기 직후 (철창 열기)', 'ch7_survive', run='', on=['n2_alarm', 'n2_survived'])
after('ch7_meilin_after', '메이린 전투 직후', 'ch7_meilin')
# 2026-11-27 4차 6: 베넬 없는 루트의 메이린 (도망 루트로 시작). 대시 회피 등장 / 1차 전투 직후 죽인다 / 데려간다
E.append(dict(next(x for x in E if x['id'] == 'ch7_meilin'), id='ch7_meilin_solo', label='2F-C03 메이린 (베넬 없음: 대시 회피 등장)', venelle='set:flee', before='ch7_meilin'))
E.append(dict(next(x for x in E if x['id'] == 'ch7_meilin_solo'), id='ch7_meilin_kill', label='메이린 전투 직후 (베넬 없음): 죽인다', run='rv_meilin_kill', flagsOn=['o_run_done', 'o2_meilin_met', 'show_meilin'], flagsOff=['o2_meilin_done', 'o2_sealed', 'meilinSpared', 'meilinKilled'],
              note='전투를 건너뛰고 선택을 죽인다로 미리 정한다'))
E.append(dict(next(x for x in E if x['id'] == 'ch7_meilin_solo'), id='ch7_meilin_spare', label='메이린 전투 직후 (베넬 없음): 데려간다', run='rv_meilin_spare', flagsOn=['o_run_done', 'o2_meilin_met', 'show_meilin'], flagsOff=['o2_meilin_done', 'o2_sealed', 'meilinSpared', 'meilinKilled'],
              note='전투를 건너뛰고 선택을 데려간다로 미리 정한다'))
after('ch8_raviel_after', '라비엘 조우 직후 (붙잡힘 / 쓰러뜨림 뒤)', 'ch8_raviel', run='rv_raviel_after')
after('ch9_lacrimosa_after', '라크리모사 전투 직후', 'ch9_lacrimosa')
after('ch10_security_after', '보안 프로그램 전투 직후', 'ch10_analyzer', run='rv_security_after')
after('ch10_final_after1', '최종전 1단계 직후 (한계 방출 3, 세 아이들)', 'ch10_final')
after('ch10_final_uichange', '최종전 2단계 직후: UI 간섭 연출 (전투 방식을 바꾸겠습니다) -> 3단계', 'ch10_final_ui')
after('ch10_final_after3', '최종전 마지막 단계 직후 (폭발)', 'ch10_final_ui', on=['aur_phase_2_done'])
# 2026-11-27 4차 7번: 크레딧부터 (크레딧 -> 콘크리트 아래 엔딩 -> 타이틀)
after('ch10_credits', '크레딧 (최종전 뒤)', 'ch10_final_ui', run='rv_credits', on=['aur_phase_2_done', 'w_end_done', 'aurelius_dead'])



# 2026-11-28 6차 6번: 스윕 창으로 잡히지 않는 연출 시작점 (프롤로그, 실패 분기, 동행 전선 첫 이동) 은 손으로 만든 프리셋
ev('ch0_village', '프롤로그: 마을 (새 게임 첫 장면)', 'ch0', 'P01', 'start', venelle='keep')
ev('ch0_house', '프롤로그: 집', 'ch0', 'P02', 'start', on=['op_village_done'], venelle='keep')
ev('ch0_desktop', '프롤로그: 컴퓨터 화면 도착', 'ch0', 'P03', 'start', on=['op_village_done', 'op_house_done'], venelle='keep')
ev('ch0_transfer', '프롤로그: 접속 기록 -> 전송 (실험실로)', 'ch0', 'P03', 'start', on=['op_village_done', 'op_house_done', 'op_desktop_land', 'op_desktop_done', 'pc_guide_read'], venelle='keep', run='pc_log')
E.append(dict(next(x for x in E if x['id'] == 'ch5_grinder_op'), id='cut_k_fail', label='분쇄기 작전 실패 연출 (전기 공급 실패 -> 쓰러짐)', before='ch5_grinder_op', run='rv_k_fail', note='실패 분기 연출을 바로 재생한다'))
E.append(dict(next(x for x in E if x['id'] == 'ch3_dark'), id='cut_wire_duo', label='동행 중 첫 전원선 이동 (베넬 손잡기)', map='M21', before='ch3_dark', run='rv_wire_duo', flagsOff=list(next(x for x in E if x['id'] == 'ch3_dark')['flagsOff']) + ['wire_duo_done'], note='맵의 전원선으로 베넬과 함께 첫 이동'))
MANUAL_COVERS = {'ch0_village': ['op_village'], 'ch0_house': ['op_house'], 'ch0_desktop': ['op_desktop_land'], 'ch0_transfer': ['op_transfer'],
                 'cut_k_fail': ['k_fail'], 'cut_wire_duo': ['wire_duo_first', 'wire_duo_arrive'],
                 'ch7_meilin_kill': ['o2_pant', 'o2_kill'], 'ch7_meilin_spare': ['o2_pant', 'o2_carry_a', 'o2_carry_b', 'o2_carry_c']}


def add_covers():
    """2026-11-28 6차 6번: Tools/preset_covers.json (Tools/preset_coverage.py 가 스킵 스윕 기록에서 만든다) 의 covers 와 연출 시작점 프리셋을 넣는다."""
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'preset_covers.json')
    for e in E:
        e.setdefault('covers', []); e.setdefault('flagsAfter', []); e.setdefault('venelleAfter', ''); e.setdefault('choices', [])
        e['covers'] = list(MANUAL_COVERS.get(e['id'], []))
    if not os.path.exists(path):
        return
    data = json.load(io.open(path, encoding='utf-8'))
    for e in E:
        e['covers'] = list(data.get('covers', {}).get(e['id'], []))
        for c in MANUAL_COVERS.get(e['id'], []):
            if c not in e['covers']: e['covers'].append(c)
    for s in data.get('snapshots', []):
        b = next((x for x in E if x['id'] == s['before']), None)
        ch = b['chapter'] if b else 'ch1'
        E.append(dict(id=s['id'], label=s['label'], chapter=ch, map=s['map'], spawn='start', flagsOn=[], flagsOff=[], before=s['before'], chapterId=ch,
                      venelle=s['venelle'], raviel=s['raviel'] if s['raviel'] in ('ally', 'injured', 'dead', 'none') else 'keep', skills=[], items=[], sets=[],
                      note='연출 시작점 (' + s['route'] + ' 루트에서 이 연출이 시작될 때의 플래그, 사건 ' + (s['event'] or '-') + ')', run=s['run'], covers=s['covers'], flagsAfter=s['flagsAfter'], venelleAfter=s.get('venelleAfter', ''), choices=s.get('choices', [])))


def main():
    add_covers()
    out = dict(version=2, note='건물 배치 데이터. 2026-11-25 스토리 재구성 (Docs/기획/REBUILD_PLAN.md). Tools/rebuild_layout.py 로 생성.',
               maps=M, storyLinks=[dict(**{'from': a, 'to': b, 'spawn': s, 'by': by}) for a, b, s, by in LINKS],
               remap=[dict(map=r[0], to=r[1], spawn=r[2] if len(r) > 2 else 'start') for r in REMAP],
               chapterSafe=[dict(chapter=a, map=b, spawn=c) for a, b, c in SAFE], events=E)
    ids = [x['id'] for x in M]
    assert len(ids) == len(set(ids)), len(ids)   # 2026-11-26: 맵 수가 바뀌므로 개수 고정 검사는 뺐다
    for x in M:
        for e in x['exits']:
            assert e['to'] in ids, e
    for e in E:
        assert e['map'] in ids, e
        assert not e['before'] or any(y['id'] == e['before'] for y in E), e
    with io.open(OUT, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    print('maps', len(M), 'links', len(LINKS), 'remap', len(REMAP), 'events', len(E))


if __name__ == '__main__':
    main()
