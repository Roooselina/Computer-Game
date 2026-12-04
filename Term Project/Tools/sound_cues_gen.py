# -*- coding: utf-8 -*-
"""Docs/설정/사운드 설정.md 의 지시를 SoundBank 신호 목록(Tools/sound_cues.json)으로 만든다.

이 파일은 처음 한 번 신호 목록을 만드는 용도다. 이후의 음량, 타이밍 조정은 Unity Inspector
(Assets/Game/Resources/EW/Audio/SoundBank.asset) 에서 한다. 이 스크립트를 다시 돌리고
"EW/Sound/Rebuild Sound Bank (overwrite from Tools json)" 를 누르면 Inspector 에서 고친 값이 덮어써진다.

    python Tools/sound_cues_gen.py
"""
import json, os, re

ONCE, LOOP, CH, STOP, VOL, ALL = 0, 1, 2, 3, 4, 5


def A(op, sound='', channel='', delay=0.0, offset=0.0, fadeIn=0.0, fadeOut=0.0, volume=1.0, pitch=1.0, cutAfter=0.0):
    return dict(op=op, sound=sound, channel=channel, delay=delay, offset=offset, fadeIn=fadeIn,
                fadeOut=fadeOut, volume=volume, pitch=pitch, cutAfter=cutAfter)


def once(s, **k): return A(ONCE, s, **k)
def loop(ch, s, **k): return A(LOOP, s, ch, **k)
def play(ch, s, **k): return A(CH, s, ch, **k)
def stop(ch, fade=0.5, delay=0.0): return A(STOP, '', ch, delay=delay, fadeOut=fade)
def vol(ch, v, t=0.5, delay=0.0): return A(VOL, '', ch, delay=delay, fadeIn=t, volume=v)
def stopall(fade=1.0, delay=0.0): return A(ALL, delay=delay, fadeOut=fade)


cues = []


def cue(cid, trigger, actions, spec, ifFlags='', unlessFlags='', once_=False):
    cues.append(dict(id=cid, enabled=True, trigger=trigger, once=once_, ifFlags=ifFlags, unlessFlags=unlessFlags,
                     actions=actions, spec=spec))


def both(cid, triggers, actions, spec, **k):
    """같은 장면의 베넬 동행 / 혼자 대사 두 갈래에 같은 신호."""
    for i, t in enumerate(triggers):
        cue(cid + ('' if i == 0 else '_solo'), t, actions, spec, **k)


# ------------------------------------------------------------------ 0. 공통 (루, 경비봇)
cue('lu_walk', 'code:lu_walk', [loop('lu_walk', 'lu_walk', fadeIn=0.05)], '걸을 때엔 루 걷는소리_default. 숨으면 30% (코드에서 채널 배율 0.3)')
cue('lu_dash', 'code:lu_dash', [once('lu_dash')], '대쉬할 때에는 루 대쉬 소리')
cue('lu_jump', 'code:lu_jump', [once('lu_jump')], '점프하면 루 점프 소리')
cue('skill_f', 'code:skill_f', [once('lu_f')], '루 f키 눌러서 스킬 실행했을 때에만 루 f키 소리')
cue('skill_q', 'code:skill_q', [once('lu_q')], 'q 누르면 루 q키')
cue('bot_patrol', 'code:bot_patrol', [loop('bot_patrol', 'bot_patrol', fadeIn=0.05)], '경비봇 돌아다니는 소리를 0.5초~1초 구간 무한반복, 멈추면 반복 멈춤 (반복 구간은 음원 설정)')
cue('bot_suspicion', 'code:bot_suspicion', [loop('bot_suspicion', 'bot_suspicion', fadeIn=0.1)], '의심 게이지 차오르는 소리, 게이지 퍼센트에 맞춰 음량 (코드에서 채널 배율 = 게이지). 오르는 봇이 3대 넘으면 안 냄')
cue('bot_attack', 'code:bot_attack', [once('bot_attack')], '경비봇 공격 소리')
cue('ui_move', 'code:ui_move', [once('ui_select', volume=0.8, cutAfter=0.35)], '(2026-11-30 추가 지시) A/D 로 선택지를 옮길 때 UI 선택 사운드 (ui.mp3). 실제로 바뀔 때만, 누르고 있으면 0.15초에 한 번까지 (코드)')
cue('ui_confirm', 'code:ui_confirm', [once('ui_select')], '(2026-11-30 추가 지시) 선택지 확정 시 UI 확정 사운드. 확정 전용 음원이 없어 ui.mp3 를 끝까지 재생 (이동음은 0.35초에서 끊음)')
cue('pause_toggle', 'code:pause_toggle', [play('pause_toggle', 'ui_select', volume=0.7, offset=0.02, cutAfter=0.18)], 'ESC 메뉴 열기와 닫기')
cue('dialogue_open', 'code:dialogue_open', [once('dialogue_open', volume=0.8)], '(2026-11-30 추가 지시) 대화창이 열릴 때 대화창 사운드. 빠르게 넘겨도 0.3초에 한 번까지 (코드). 글자 소리는 기존 타이핑 소리 그대로')
cue('lu_hurt', 'code:lu_hurt', [once('lu_hurt')], '(2026-11-30 추가 지시) 루가 공격받아 실제로 다쳤을 때 루 다쳤을 때. 연속 피격은 0.35초에 한 번까지 (코드)')
cue('ui_icon', 'code:desktop_icon', [once('ui_icon_touch')], '루가 아이콘 만질 때마다 2. 루가 아이콘(인터넷, 안내서) 건드릴 때 소리')

# ------------------------------------------------------------------ 1. 타이틀 ~ 컴퓨터 안
cue('title', 'code:new_game_intro', [loop('bgm', 'bgm_intro', fadeIn=1.0)], 'intro때 1번 intro 음악 재생')
cue('pc_connect', 'line:op_d_1#0', [stop('bgm', 1.5), once('pc_connect')], '컴퓨터 접속 시 intro 페이드아웃. 아코! 하면서 2. 컴퓨터 접속시 소리')
cue('pc_send', 'code:pc_send', [once('pc_send_lab', offset=2.0, fadeIn=0.65)], '컴퓨터에서 객체 감지해 통으로 보내려 하면 2. 컴퓨터에서 연구실로 보낼 때 소리')

# ------------------------------------------------------------------ 2. 실험실 C01
cue('c01_door', 'code:c01_door', [once('door_open')], '두 연구원이 오른쪽에서 등장하기 전에 3. 문 열리는 소리, 소리가 난 뒤 등장 (코드가 소리 길이만큼 최대 1.5초 기다린다)')
cue('c01_suspicion', 'line:n_b_talk#4', [loop('suspicion', 'suspicion', fadeIn=1.0)], '개조된 실험체 루 맞지? 대화 나온 후부터 3. 낌새를 눈치챈 소리')
cue('c01_discharge', 'code:c01_discharge', [], '전기 응축 연출 시작과 동시에 3. 전기 대폭발 소리 -> 음원 없음 (SourceAssets/Sound 에 파일이 없다). 음원을 넣으면 이 신호에 PlayOnce 를 추가')
cue('c01_alarm', 'code:c01_alarm', [stop('suspicion', 1.0), loop('alarm', 'alarm_light', fadeIn=0.3)], '경고등 빨간불 들어오면 3. 경고등 소리')
cue('m58_alarm_half', 'map:M58', [vol('alarm', 0.5, 1.0)], '다음 맵 이동하면 경고등 소리 절반으로', unlessFlags='c3_boss_done')

# ------------------------------------------------------------------ 3. 격리 복도 C02 (베넬)
cue('c02_shake', 'code:c02_shake', [once('door_open')], '루가 뭐, 뭐야! 하기 전에 맵 흔들릴 때에 문 열리는 소리')
cue('c02_heels', 'code:c02_heels', [play('heels', 'heels', offset=0.14, cutAfter=0.13)], '쥐잡이를 위한 최고의 어쩌고부터 멈춰설 때까지 구두소리')
cue('c02_snap', 'code:c02_snap', [stop('heels', 0.0), loop('alarm', 'alarm_light', volume=0.8, fadeIn=0.3)], '(멈춰 서서 손가락을 튕기면 구두소리 끝) 베넬이랑 만나고서는 다시 경고등 소리 약 80%')
cue('c02_v_jump', 'code:c02_venelle_jump', [once('lu_jump')], '베넬 점프할 때에 루 점프소리')
cue('c02_v_land', 'code:c02_venelle_land', [once('explosion')], '바닥에 착지하면 폭발소리')
cue('venelle_fight', 'code:venelle_fight_start', [stop('alarm', 0.8), loop('bgm', 'bgm_venelle_battle', fadeIn=0.8)], '베넬과 전투 시작시 베넬 전투 ost. 베넬이랑 전투할 때에는 경고등 소리 꺼줘')
cue('venelle_dash', 'code:venelle_dash', [once('boss_dash')], '베넬 대쉬 시 보스 대쉬 소리')
cue('venelle_attack', 'code:venelle_attack', [once('venelle_attack')], '베넬 일반 공격 시 베넬 일반 공격')
cue('venelle_pressure_mark', 'code:venelle_pressure_mark', [], '압력 공격 땅에 영역 표시할 때 -> 문서에 소리 이름이 비어 있음 (기록만, 소리 없음)')
cue('venelle_pressure', 'code:venelle_pressure', [once('venelle_pressure')], '실제 공격이 들어갈 때에는 베넬 압력 공격')
cue('venelle_grab_dash', 'code:venelle_grab_dash', [once('boss_dash')], '이리와 하면서 짧은 대쉬 할 때에는 보스 대쉬 소리')
cue('venelle_throw_land', 'code:venelle_throw_land', [once('lu_thrown')], '목 잡혀서 바둥거리다 던져지면 루 바닥에 던져지는 소리')
cue('venelle_defeated', 'code:venelle_defeated', [once('elec1'), stop('bgm', 2.0)], '베넬 체력 다하고 루 몸에서 전기 신호 돌 때 전기소리 1 (문서: 전기신호1). 베넬 전투 ost 페이드 아웃')

# ------------------------------------------------------------------ 4. 상자 방 M15 -> 승강장 M48
cue('m15_choice', 'map:M15', [loop('bgm', 'bgm_venelle_choice', fadeIn=1.5)], '맵 바뀌어서는 다시 3. 연구실 소리 (기본 환경음), 동시에 베넬 선택', unlessFlags='e_rush_done')
cue('m15_flee', 'choice:n_d_ask#0', [loop('suspicion', 'suspicion', fadeIn=1.0)], '선택지로 도망치기 선택하면 3. 낌새를 눈치챈 소리 동시 재생 시작')
cue('m48_run', 'map:M48', [stop('bgm', 2.0), loop('alarm', 'alarm_light', fadeIn=0.5), loop('suspicion', 'suspicion', fadeIn=1.0)],
    '다음 맵으로 넘어가면 베넬 선택 ost 페이드 아웃, 3. 경고등 소리 + 3. 낌새를 눈치챈 소리', unlessFlags='e_rush_done')
cue('rush_beam', 'code:chase_shot:RushMonsters', [once('bot_beam', volume=0.8)], '경비봇들이 공격 도트 날릴 때 경비 봇 빔 소리 (속도, 발사 수 증가는 코드)')
cue('m16_quiet', 'map:M16', [stop('alarm', 1.5), stop('suspicion', 1.5)], '(해석) 승강기에 올라타면 경보가 꺼진다 (게임 상태도 경보 끔) -> 경고등, 낌새 소리 끔', unlessFlags='e2_crash_done')

# ------------------------------------------------------------------ 5. 화물 승강기 M16 -> 지하 처리소 M20
both('lift1', ['line:n_e2_lift_v#2', 'line:n_e2_lift_solo#1'], [once('lift_collapse1')], '승강기 흔들리는 연출과 동시에 승강기 1차 붕괴')
both('lift2', ['line:n_e2_lift_v#4', 'line:n_e2_lift_solo#3'], [once('lift_collapse2')], '또 흔들림과 동시에 승강기 2차 붕괴')
both('lift3', ['line:n_e2_lift_v#6', 'line:n_e2_lift_solo#4'], [once('lift_collapse3')], '누나 꽉잡아 하면서 승강기 붕괴할 때 승강기 3차 붕괴 (혼자 루트는 마지막 "뭐,,,뭐야!?")')
cue('lift_impact', 'code:lift_impact', [once('lift_impact')], '검은 색으로 화면 페이드 아웃 될 때 승강기 부딪힌 소리')
cue('gate_hack', 'code:gate_hack', [once('door_hack')], '음산한 입구 상호작용하면 문 해킹')
cue('m20_bgm', 'map:M20', [loop('bgm', 'bgm_junkyard', fadeIn=2.0)], '쓰레기장 기본 OST. 맵 전환 시 이미 재생 중인 동일 음원은 이어서 재생.')

cue('m20_light', 'code:light_flicker_m20', [once('light_on')], '루가 불 키려고 깜빡거리기 시작함과 동시에 전등 불 키기')

# ------------------------------------------------------------------ 6. 포식자 추격 M22
both('pred_bass_in', ['line:n_f2_v#1', 'line:n_f2_solo#0'], [stop('bgm', 2.0), loop('pred_bass', 'predator_bass', volume=0.35, fadeIn=2.0)],
     '베넬이 나가는 법? 하고 말 시작할 때부터 포식자_bass 페이드 인 (혼자 루트는 루의 "나가는 길은"). 쓰레기장 ost 는 여기서 페이드아웃 (해석)')
both('pred_q', ['line:n_f2_v#3', 'line:n_f2_solo#2'], [vol('pred_bass', 1.0, 0.3)],
     'Raise the existing chase bass without an engine startup loop.')
cue('pred_chase', 'code:chase_start:CorpsePredatorChase', [loop('bgm', 'emergency_bass', fadeIn=0.5)], '본격적인 추격 장면에서는 긴급 상황_bass')
cue('pred_step', 'code:predator_chase_step', [once('predator_slam', volume=0.8, cutAfter=1.4)], '포식자 쾅을 1초마다 (코드가 1초마다 신호)')
cue('pred_pipe', 'code:chase_stall:CorpsePredatorChase', [once('explosion')], '루가 w로 파이프 떨어뜨릴 때마다 폭발소리')
cue('m49_after_chase', 'map:M49', [stop('pred_bass', 1.5), stop('pred_warm', 1.5), stop('pred_run', 1.5), stop('bgm', 1.5)],
    '다음 맵으로 넘어가면 포식자 관련된 소리는 1.5초에 걸쳐 페이드 아웃', unlessFlags='g_meet_done')
cue('m22_predator_exit', 'leave:M22', [stop('pred_bass', 1.5)], 'Fade the predator bass when leaving the chase map.')
cue('kid_steps', 'act:reveal:kid008_meet', [loop('kid_steps', 'lu_walk', volume=0.4, fadeIn=0.05)], '008이 걸어오는 실루엣이 나타날 때 루 걷는소리_default 를 40% 로')
cue('kid_steps_end', 'act:reveal_end:kid008_meet', [stop('kid_steps', 0.1)], '(실루엣이 다 걸어오면 발소리 끝)')

# ------------------------------------------------------------------ 7. 생존자 거처 M17, 텐트 M18
cue('m17_punch', 'map:M17', [once('punch')], '008 따라 파이프 안으로 들어가 맵 바뀌자마자 펀치 소리', unlessFlags='g2_net_done')
both('net_susp', ['line:n_g2_net_v#2', 'line:n_g2_net_solo#2'], [loop('suspicion', 'suspicion', fadeIn=1.0)], '생존자가 이 쥐새끼들! 다음부터 3. 낌새를 눈치챈 소리')
cue('net_stop', 'line:n_g2_stop#1', [stop('suspicion', 1.5)], 'f가 멈추게 할 때 낌새 소리 페이드 아웃')
both('tent_susp', ['line:n_i_tent_v#11', 'line:n_i_tent_solo#8'], [loop('suspicion', 'suspicion', fadeIn=1.0)],
     '텐트 회의에서 누가 일어서서 베넬 폭로할 때부터 낌새 소리 (혼자 루트는 폭로가 없어 F 가 거절하기 직전 "...." 에서)')
cue('m17_out', 'map:M17', [stop('suspicion', 1.5)], '그 맵 벗어나서 008이 어떻게 됐어요? 묻는 맵에서는 낌새 소리 페이드아웃', ifFlags='i_tent_done', unlessFlags='i_out_done')

# ------------------------------------------------------------------ 8. 분쇄기 홀 M50 (포식자 순찰) 과 파이프 틈 M60
PRED_ON = [loop('pred_bass', 'predator_bass', volume=0.8, fadeIn=0.3)]
PRED_OFF = [stop('pred_bass', 0.8), stop('pred_warm', 0.8), stop('pred_run', 0.8)]
cue('patrol_move', 'code:predator_patrol_move', PRED_ON, 'Fade in the patrol bass while the predator moves.')
cue('patrol_stop', 'code:predator_patrol_stop', PRED_OFF, '포식자가 멈추면 반복재생 멈추고 그대로 페이드아웃')
cue('m50_susp', 'map:M50', [loop('suspicion', 'suspicion', fadeIn=1.5)], '배경음으로는 3. 낌새를 눈치챈 소리 (펌프 찾기, 밤 뒤 용액 뿌리기 때)', unlessFlags='k_ready')
cue('m50_brother_off', 'map:M50', [stop('bgm', 2.0)], '008과의 대화를 마치고 다시 포식자 있는 맵에 들어가면 노래 페이드아웃', ifFlags='j_night_done', unlessFlags='k_ready')
cue('m50_leave', 'leave:M50', [stop('suspicion', 1.5)], '맵 벗어나면 다시 음악 페이드아웃', unlessFlags='k_ready')
cue('m50_predator_exit', 'leave:M50', PRED_OFF, 'End the predator channels on every grinder hall exit.')
cue('m60_light', 'code:light_flicker_dark', [once('elec1')], '베넬이 구석에 쭈그려 있고, 루가 불 켜려고 시동 거는 순간부터 전기소리 1')
cue('brother', 'line:n_j_ask#0', [loop('bgm', 'bgm_real_brother', fadeIn=1.5)], '루가 다가가서 누나... 대화창 출력과 동시에 넌 내 진짜 동생이야')
cue('spray_on', 'code:hold_start', [loop('spray', 'venelle_spray', fadeIn=0.05)], '베넬이 바닥에 용액 뿌릴 때엔 스페이스바 누르는 동안 베넬 용액 분사')
cue('spray_off', 'code:hold_end', [stop('spray', 0.15)], '끝나면(떼면) 멈추기')
both('f_joins', ['line:n_k_report#0', 'line:n_k_report_solo#0'], [loop('bgm', 'bgm_f_joins', fadeIn=1.5)], '008이랑 대화 나누기 시작하면 F의 탈출 참여')
cue('m50_f_70', 'map:M50', [vol('bgm', 0.7, 2.0)], '다시 포식자 있는 맵으로 들어가면 서서히 음량 70%로', ifFlags='k_ready', unlessFlags='l_in_done')
both('lure_shout', ['line:n_k_lure_v#2', 'line:n_k_lure_solo#2'], [once('survivor_here')], '008이 생존자가 여기 있다 외치면 생존자가 여기 있다')
both('lure_alarm', ['line:n_k_lure_v#3', 'line:n_k_lure_solo#3'], [loop('alarm', 'alarm_light', fadeIn=0.3)] + PRED_ON,
     '다음 대화창에서 경고등 들어오면 3. 경고등 소리 반복. (해석) 포식자가 몸을 일으키므로 포식자 소리도 켠다 (3번째 방전에서 끈다는 지시가 있으므로)')
cue('charge', 'code:grinder_charge', [loop('lu_charge', 'lu_charge', fadeIn=0.1)], '스페이스바 눌러 에너지 채우기 시작하면 루 에너지 충전. 채워지는 만큼 크고 높게 (코드)')
cue('charge_hit', 'code:grinder_hit', [once('explosion', offset=0.45)], '초록색 게이지까지 맞추면 폭발소리, 앞 0.45초 이후부터')
cue('charge_end', 'code:grinder_end', [stop('lu_charge', 0.3)], '(충전 미니게임이 끝나면 충전 소리 끔)')
for i in (1, 2):
    cue('shot%d' % i, 'code:predator_shot_%d' % i, [once('venelle_gas'), once('elec1', delay=0.1)], '베넬이 포식자한테 용액 분사할 때 베넬 가스 분출, 0.1초 뒤 전기소리 1')
cue('shot3', 'code:predator_shot_3', [once('venelle_gas'), once('elec1', delay=0.1), once('predator_break', delay=0.3)] + [stop(c, 1.0, delay=0.3) for c in ('pred_bass', 'pred_warm', 'pred_run')],
    '3번째: 전기소리 1 기준 0.2초 후 포식자 망가지는 소리 + 예열음, 작동음, _bass 전부 페이드아웃')
cue('pred_collapse', 'code:predator_collapse', [once('predator_fall')], '포식자 쓰러지는 소리 (문서 "3초 후" -> 실제 쓰러지기 시작하는 순간에 맞춤)')
cue('pred_collapse_end', 'code:predator_collapse_end', [once('explosion')], '포식자 땅에 쓰러지는 타이밍에 폭발소리')
both('glass', ['line:n_k_glass_v#1', 'line:n_k_glass_solo#0'], [once('predator_slam')], '부숴버릴게 하고 관제실 유리랑 상호작용하면 포식자 쾅')

# ------------------------------------------------------------------ 9. 관제실 M51 -> 비상 계단 M23 -> 숙소, 베넬 방
cue('m51_alarm_off', 'map:M51', [stop('alarm', 0.5), stop('bgm', 2.0)], '관제실 맵전환과 동시에 3. 경고등 소리 꺼', unlessFlags='l_out_done')
both('m51_alarm', ['line:n_l_in_v#10', 'line:n_l_in_solo#10'], [loop('alarm', 'alarm_light', volume=0.8, fadeIn=0.3)], '대화 중간에 다시 경고등 울리면 경고등 다시, 약 80%')
cue('m23_alarm', 'map:M23', [vol('alarm', 0.6, 1.0)], '그 다음 맵으로 넘어가서는 60%, 위로 올라갈수록 0%에 가깝게 (heightFades)', unlessFlags='m_room_seen')
cue('m24_alarm_off', 'map:M24', [stop('alarm', 1.0)], '(해석) 계단 꼭대기에서 0% 가 된 경고등은 다음 맵에서 끈다', unlessFlags='m_room_seen')
cue('venelle_door_hack', 'line:n_m_hack#0', [once('door_hack')], '베넬 문 상호작용할 때에 문 해킹')
cue('venelle_door', 'code:venelle_door', [once('door_open')], '(2026-11-30 추가 지시) venelle_door -> 3. 문 열리는 소리: 해킹 대사 뒤 문이 열리는 순간')

# ------------------------------------------------------------------ 10. 임시 수용소 M27
cue('laser_near', 'code:laser_near', [loop('laser_warm', 'predator_warm', fadeIn=0.2)], '임시 수용소 맵에서는 경비봇들 레이저에 다가가면 포식자 예열음 소리 크게 (가까울수록 크게, 코드)')
cue('laser_far', 'code:laser_far', [stop('laser_warm', 0.5)], '(레이저에서 멀어지면 끔)')
cue('caged', 'line:n_n_caged2#0', [loop('moans', 'holding_moans', fadeIn=1.0)], '수용자가 살려달라고 말 걸면 최초 대화창 출력과 동시에 수용소 신음소리')
cue('n2_alarm', 'line:n_n2_alarm#0', [loop('alarm', 'alarm_light', fadeIn=0.3)], '구조 선택 뒤 경고등 반복. 철창 개방 신호는 생존 구간 종료 뒤 실행.')
cue('n2_open', 'cut:n2_open', [once('holding_gate')], '60초 버티기 끝나면 철창 문 열리는 소리, 그리고 수용자 대화. (2026-11-30 추가 지시) n2_open -> 수용소 철문 개방 (같은 음원, n2_alarm 과 60초 떨어져 겹치지 않음)')
cue('m27_leave', 'leave:M27', [stop('moans', 1.5), stop('laser_warm', 0.5)], '(수용소를 나가면 신음소리 끔)')

# ------------------------------------------------------------------ 11. 실험동 복도 M52 (추격) -> 메이린 M28
cue('m52_run', 'map:M52', [loop('alarm', 'alarm_light', fadeIn=0.5), loop('suspicion', 'suspicion', fadeIn=1.0)], '다음 맵으로 넘어가면 여전히 경고등 + 낌새 소리', unlessFlags='o2_meilin_met')
cue('wing_beam', 'code:chase_shot:LabWingGuards', [once('bot_beam', volume=0.8)], '경비봇 공격 도트 날릴 때 경비 봇 빔 소리 (속도, 발사 수 증가는 코드)')
cue('m28_in', 'map:M28', [stop('suspicion', 1.5)], '메이린 방까지 들어왔다면 낌새 소리 페이드 아웃', unlessFlags='o2_meilin_met')
cue('meilin_drop', 'act:meilindrop:throw', [once('lu_dash'), loop('bgm', 'bgm_meilin_entrance', fadeIn=0.2)], '베넬이 루 던질 때 루 대쉬 소리, 동시에 메이린 등장 씬')
cue('meilin_drop_land', 'act:meilindrop:land', [once('lu_thrown')], '루 바닥에 떨어짐과 동시에 루 바닥에 던져지는 소리')
both('meilin_bgm', ['line:n_o2_meilin#2', 'line:n_o2_meilin_solo#0'], [loop('bgm', 'bgm_meilin_battle', fadeIn=0.3)], '메이린이랑 대화창 출력하는 즉시 메이린 전투 OST (메이린의 첫 대사)')
cue('meilin_dash', 'code:bosshit:meilin.roller', [once('boss_dash')], '메이린 대쉬 하면 보스 대쉬 소리 (구르기 돌진)')
cue('meilin_stab_dash', 'code:boss:meilin.stab', [once('boss_dash')], '메이린 대쉬 (찌르기 전 붙는 돌진)')
cue('meilin_plunge', 'code:bosshit:meilin.ceilingNeedles', [once('meilin_plunge')], '메이린 위에서 아래로 꽂는 공격은 메이린 꽂히는 공격')
cue('meilin_dots', 'code:bosshit:meilin.needles', [once('aur_energy_beam', volume=0.8, cutAfter=0.8)], '메이린 도트 공격은 아우렐리우스 에너지 빔')
cue('meilin_alarm', 'line:n_o2_down#1', [loop('alarm', 'alarm_light', fadeIn=0.3), play('pb_short', 'predator_bass', fadeIn=0.1), stop('pb_short', 0.5, delay=3.0)],
    '메이린 1차 전투 후 경고음 울리면 경고등. 이렇게 나온다 이거지? 다음에 포식자_bass 약 3초 재생 후 페이드아웃 0.5초')
cue('venelle_run_in', 'act:grabthrow:run', [once('venelle_run')], '베넬 루한테 뛰어 올 때까지는 베넬 뛰는 소리')
cue('venelle_throw', 'act:grabthrow:throw', [once('lu_dash')], '들어서 던질 때 던져지는 과정에서는 루 대쉬 소리')
cue('venelle_throw_hit', 'act:grabthrow:hit', [once('lu_thrown')], '바닥(벽)에 부딪힐 때 루 바닥에 던져지는 소리')

# ------------------------------------------------------------------ 12. 관찰실 계단 M61, 관찰실 M31
cue('m61_alarm', 'map:M61', [vol('alarm', 0.4, 1.0)], '맵 바뀐 이후로 경고등 소리는 40%', unlessFlags='o2_outside_done')
cue('meilin_observe_fade', 'code:meilin_observe_fade', [stop('bgm', 12.0)], '관찰실에서 메이린 전투 OST 페이드아웃')
cue('meilin_observe_exit', 'code:meilin_observe_exit', [stop('bgm', 0.65)], '관찰실을 나갈 때 남은 메이린 전투 OST 정리')
cue('knock', 'code:lu_knock', [play('lu_knock', 'lu_knock', volume=0.55, offset=0.14, cutAfter=0.15)], '루가 문 두드리는 모션 때 루 문 두드리는 소리')
cue('stairs_gun', 'line:n_p_climb#0', [once('gunfire', volume=0.5)], '루가 계단 중간에 다다랐을 때 따발총 소리 50%')
cue('cctv_off', 'line:n_p_off#0', [stop('alarm', 0.8)], 'CCTV를 껐다 누르면 경고등 소리 꺼')
cue('monitor_blood', 'line:n_p_monitor#10', [once('gunfire', volume=0.3), once('blood_splat')], '모니터 피가 화면에 묻음과 동시에 따발총 30%. (2026-11-30 추가 지시) monitor_blood -> 핏자국 소리')

# ------------------------------------------------------------------ 13. 라비엘 (상층 회랑)
cue('ravi_ready', 'line:n_q_meet#8', [loop('suspicion', 'suspicion', fadeIn=1.0)], '됐어. 루 준비됐니? 대사부터 낌새 소리')
cue('ravi_land', 'code:raviel_land', [once('predator_slam', cutAfter=1.6)], '라비엘이 뛸 때마다 바닥에 닿을 때에 포식자 쾅')
cue('ravi_wall', 'act:wallthrow:wall', [once('predator_slam', volume=0.6)], '라비엘이 루를 벽에 던지면 벽에 닿았을 때 포식자 쾅 60%')
cue('ravi_floor', 'act:wallthrow:floor', [once('lu_thrown')], '바닥에 떨어지는 즉시 루 바닥에 던져지는 소리')
cue('ravi_name', 'line:n_q_end#17', [stop('suspicion', 1.5)], '루가 너 라비엘이야? 할 때 낌새 소리 페이드아웃')
cue('ravi_reunion', 'line:n_q_end#18', [loop('bgm', 'bgm_raviel_reunion', fadeIn=1.5)], '그 다음 대화창부터 루 라비엘의 재회')
cue('tree', 'code:tree_interact', [once('leaves')], '루가 나무랑 상호작용하면 나뭇잎')

# ------------------------------------------------------------------ 14. 봉쇄, 비상구, 승강기 통로
cue('lockdown', 'cut:s_lockdown', [stop('bgm', 1.0), loop('alarm', 'alarm_light', fadeIn=0.3), once('floor1_door_shut')], '라비엘의 모니터링 실을 나오면 재회 끄고, 경고등 + 1층 문 폐쇄')
cue('lockdown_shake2', 'line:n_s_alarm#6', [once('lift_impact')], '두번째 흔들림 때에는 승강기 부딪힌 소리')
cue('exit_error', 'line:n_s_exit#2', [once('error')], '라비엘이 비상구 문 열게 라고 말한 다음에 에러 ("삐-")')
cue('shaft_jump', 'line:n_s_ride#1', [once('predator_slam')], '라비엘이 승강장 입구로 뛰어들어 검은 곳에 도착하고 나선 포식자 쾅')
cue('shaft_land', 'code:shaft_land', [once('predator_slam', volume=0.8, cutAfter=1.2)], '다음 맵에서 한번 뛰어오르고 착지할 때마다 포식자 쾅')

# ------------------------------------------------------------------ 15. 5층 복도 M37 (라크리모사)
cue('lac_enter', 'line:n_t_arrive#1', [loop('suspicion', 'suspicion', fadeIn=1.0)], '라크리모사 등장하는 순간부터 낌새 소리, 라크리모사 등장')
LAC_MUSIC = [stop('suspicion', 0.65), loop('bgm', 'bgm_lacrimosa_ost', fadeIn=0.65)]
cue('lac_departure_line', 'display:n_t_arrive#18', LAC_MUSIC, '하.. 당신을 이대로 보낼 순 없지요. 낌새 음원에서 라크리모사 OST로 전환')
cue('lac_fight', 'code:boss_start:lacrimosa', LAC_MUSIC, '전투 진입 및 스킵 복구. 같은 음악이면 재생 위치 유지')
cue('lac_leap', 'act:hurl:leap', [once('lu_dash')], '라비엘이 뛰어오르는 순간 루 대쉬 소리')
cue('lac_wall', 'act:hurl:wall', [once('predator_slam')], '라크리모사 벽으로 던져서 벽에 맞는 순간 포식자 쾅')
cue('lac_bots', 'line:n_t_arrive#15', [once('predator_run', pitch=1.3)], '라비엘이 자 얼른 나가자 할 때 경비봇 달려드는 소리 = 포식자 작동음 1.3배속')
cue('lac_pin', 'act:pinraviel', [once('lu_thrown')], '라비엘이 바닥으로 쓰러질 때 루 바닥에 던져지는 소리')
cue('lac_purple', 'code:bosshit:lacrimosa.resonance', [once('predator_slam')], '라크리모사가 보라색 특정 영역 공격, 공격 들어가는 순간 포식자 쾅')
cue('lac_spread', 'code:bosshit:lacrimosa.shockwave', [once('lac_spread_attack')], '옆으로 퍼지는 공격은 라크리모사 퍼지는 공격')
cue('lac_full', 'code:boss:lacrimosa.scream', [once('lac_full_attack', delay=0.8)], '전 영역 분홍색 공격은 라크리모사 전 영역 공격 (예고 0.8초 뒤)')
cue('lac_wide', 'code:boss:lacrimosa.collapse', [once('lift_collapse3', cutAfter=3.0)], '라크리모사 광역 공격 할 때에는 승강기 3차 붕괴')
cue('aur_hand', 'line:n_u_after#10', [play('aur_hand', 'aur_hand', fadeIn=0.05)], '라크리모사 전투 후 아우렐리우스 손 등장해서 루 눌러버리는 씬에서는 아우렐리우스 손')
cue('to_analyzer', 'line:n_u_detect#6', [once('predator_slam')], '루가 바이너리 분석기로 이동할 때엔 포식자 쾅')
cue('to_analyzer_fade', 'line:n_u_detect#8', [stopall(1.5, delay=0.3)], '그리고 전부 페이드 아웃')

# ------------------------------------------------------------------ 16. 바이너리 분석기 M40
cue('analyzer_arrive', 'map:M40', [], '바이너리 분석기에 도착하면 바이너리 분석기 ost -> 음원 없음 (SourceAssets/Sound 에 파일이 없다). 음원을 넣으면 Loop bgm 을 추가', unlessFlags='v_fall_done')
cue('scan', 'act:scan', [play('scan', 'lu_scan', fadeIn=0.02)], '루가 스캔 당하는 연출에서는 루 스캔 딱 그 시간동안만')
cue('scan_end', 'act:scan_end', [stop('scan', 0.1)], '(스캔 끝)')
cue('analyzer_elec', 'code:limit:n_v_limit1', [once('analyzer_elec')], '루가 이후에 전기로 공격하는 애니메이션에서는 바이너리 분석기 전기 공격')
cue('security_spawn', 'code:security_spawn', [once('bot_spawn')], '경비봇이 생성되는 애니메이션중에는 경비봇 생성')
cue('analyzer_battle', 'code:boss_start:security', [loop('bgm', 'bgm_analyzer_battle', fadeIn=0.5)], '바이너리 분석기 전투 시작하면 바이너리 분석기 전투_bass')
cue('analyzer_ring', 'code:bosshit:security.ring', [once('analyzer_laser')], '레이저 1번 원형으로 발사 할 때마다 바이너리 분석기 레이저')
cue('analyzer_band', 'code:boss:security.scan', [once('lac_full_attack')], '가로로 된 기다란 위험 지역 선포 시작때부터 라크리모사 전 영역 공격')
cue('analyzer_error', 'line:n_v_after#2', [stop('bgm', 1.0), loop('pred_bass', 'predator_bass', fadeIn=0.5)], '전투 끝나고 분석대상 오류 발생 대화창 출력하면서 동시에 포식자_bass')
cue('circuit_timer', 'code:circuit_timer_start', [play('timer', 'analyzer_timer')], '회로 선택할 때에 바이너리 분석기 타이머')
cue('circuit_wrong', 'code:circuit_wrong', [once('lu_q')], '루가 잘못된 회로 고를 때마다 루 q키')
cue('circuit_fail', 'code:circuit_fail', [stop('timer', 0.05), once('predator_slam')], '타이머 끝날 때까지 회로 못 고르면, 타이머 끝날 때에 포식자 쾅')
cue('circuit_ok', 'code:circuit_ok', [stop('timer', 0.1), once('analyzer_circuit_ok')], '올바른 회로를 찾았다면 바이너리 분석기 회로 확인')
cue('analyzer_escape', 'code:limit:n_v_limit2', [stop('pred_bass', 1.0), once('analyzer_escape')], '루가 전기 차징해서 탈출하기까지 애니메이션에서 차징 하는 순간부터 바이너리 분석기 탈출')

# ------------------------------------------------------------------ 17. 최종 홀 M44 (아우렐리우스)
cue('m44_start', 'map:M44', [stopall(0.5), once('predator_slam'), loop('alarm', 'alarm_light', volume=0.6, fadeIn=0.2), once('lu_dash', delay=0.5)],
    '아우렐리우스가 있는 맵 시작하자마자 포식자 쾅, 경고등 60%. 0.5초 후에 루 대쉬 소리', unlessFlags='w_confront_done')
cue('m44_thrown', 'line:n_w_in#1', [once('lu_thrown')], '루가 바닥에 던져져서 바닥에 닿은 순간 루 바닥에 던져지는 소리 ("콰당탕")')
cue('aur1_bgm', 'line:n_w_in#0', [loop('bgm', 'bgm_aurelius1', fadeIn=0.3)], '루 첫 대화창 출력부터 아우렐리우스 1차 전투')
for ph, wind in (('aurelius1', 1.0), ('aurelius3', 0.8)):
    cue(ph + '_blue', 'code:boss:%s.floorElectric' % ph, [once('aur_energy_charge', cutAfter=wind)], '바닥에 푸른 빛 공격 범위 지정해줄 때 아우렐리우스 에너지 충전 딱 그 시간만큼 (예고 %.1f초)' % wind)
    cue(ph + '_blue_hit', 'code:bosshit:%s.floorElectric' % ph, [once('aur_hit')], '실제 공격 들어갈 때엔 아우렐리우스 공격 판정')
    cue(ph + '_red', 'code:bosshit:%s.barrage' % ph, [once('aur_energy_beam', volume=0.8, cutAfter=0.8)], '붉은색 에너지 파동 도트 공격 할 때 한 원 당 아우렐리우스 에너지 빔')
    cue(ph + '_gray', 'code:boss:%s.blackHand' % ph, [once('predator_break')], '회색 지역 공격 때엔 범위 지정때부터 포식자 망가지는 소리')
cue('aur_limit3', 'code:limit:n_w_limit3', [once('elec1')], '루 1차 전투 마치고 전기 공격 애니메이션 할때에 전기소리 1')
# 2차: 기존 보스가 쓰던 스킬별 소리 그대로
cue('aur2_acid', 'code:bosshit:aurelius2.acid', [once('venelle_pressure')], '2차 전투 = 기존 보스 스킬별 소리: 베넬 압력(독액 바닥)')
cue('aur2_spray', 'code:bosshit:aurelius2.spray', [once('venelle_attack')], '2차: 베넬 용액 발사 = 베넬 일반 공격')
cue('aur2_needles', 'code:bosshit:aurelius2.needles', [once('aur_energy_beam', volume=0.8, cutAfter=0.8)], '2차: 메이린 도트 공격 = 아우렐리우스 에너지 빔')
cue('aur2_ceiling', 'code:bosshit:aurelius2.ceiling', [once('meilin_plunge')], '2차: 메이린 꽂히는 공격')
cue('aur2_wave', 'code:bosshit:aurelius2.shockwave', [once('lac_spread_attack')], '2차: 라크리모사 퍼지는 공격')
cue('aur2_laser', 'code:boss:aurelius2.laser', [once('lac_full_attack')], '2차: 라크리모사 전 영역 공격')
cue('aur2_end', 'code:boss_end:aurelius2', [stop('bgm', 2.0)], '2차 전투 끝나면 아우렐리우스 1차 전투 페이드아웃')
cue('aur3_bgm', 'line:n_w_ui#3', [loop('bgm', 'bgm_aurelius3', fadeIn=0.3)], '루가 앞이 안보여! 대화창 출력할 때부터 아우렐리우스 3차 공격')
cue('aur3_end', 'code:boss_end:aurelius3', [stopall(2.0), once('explosion')], '3차 전투 끝나면 모든 음악 페이드아웃 시작과 동시에 폭발소리')
cue('aur_end_bgm', 'line:n_w_end#1', [loop('bgm', 'bgm_aurelius_end', fadeIn=1.0)], '아우렐리우스가 아무래도... 출력함과 동시에 아우렐리우스 최후')
cue('aur_happy', 'line:n_w_end#11', [loop('alarm', 'alarm_light', fadeIn=0.3)], '우린 행복해질겁니다. 하면서 3. 경고음(경고등) 소리')
cue('countdown', 'line:n_w_end#15', [once('explosion_countdown')], '루가 폭발이야 젠장 끝난 때부터 폭발 카운트다운')
cue('final_boom', 'code:final_boom', [once('aur_building_collapse', volume=1.15)], '폭발하는 순간("펑!!") 아우렐리우스 건물 붕괴. 그리고 전부 페이드아웃')


# ------------------------------------------------------------------ 18. 콘크리트 아래 M46
cue('m46_light', 'code:m46_light', [once('lu_weak_elec'), loop('burning', 'burning_building', volume=0.7, fadeIn=3.0)] +
    [once('elec1', volume=0.7, delay=d) for d in (5.0, 12.0, 19.5, 28.0, 37.0, 47.0, 58.0)],
    '루가 불빛 내려고 시도할 때 약한 전기. 동시에 불타는 건물 페이드 인 70%. 이따금 전기소리 1 도 70%')
cue('m46_boom', 'code:m46_boom', [play('m46_collapse', 'aur_building_collapse')], '마지막에 루가 폭발하는 장면에서는 아우렐리우스 건물 붕괴')
cue('crash', 'code:crash', [stopall(0.05), once('no_signal')], '중간에 신호연결 끊어졌다는 화면으로 전환되면 소리 끊고 신호 없음')

# ------------------------------------------------------------------ 예전 합성음 바꾸기
replace = [
    dict(legacy='sfx_pickup', sound='item_pickup', volume=1.0, note='루가 아이템 주울 때 아이템 픽업 (모든 줍기)'),
]

# ------------------------------------------------------------------ 음원 기본 음량 (전체 맞춤. Inspector 에서 고친다)
volumes = []
import csv as _csv
_lc = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'loudness_check.csv')
_keep = {'lu_walk'}   # 발소리는 일부러 작게 둔다
if os.path.exists(_lc):
    for _r in _csv.DictReader(open(_lc, encoding='utf-8-sig')):
        _m = re.match(r'([+-][0-9.]+) dB', _r.get('버스 안 비교', ''))
        if not _m or _r['id'] in _keep: continue
        _diff = float(_m.group(1))
        if abs(_diff) <= 6: continue
        _v = max(0.3, min(2.0, 10 ** (-(_diff / 2) / 20)))
        volumes.append(dict(id=_r['id'], volume=round(_v, 2), loopStart=-1, loopEnd=-1))

doc = dict(
    defaultAmbience='lab_room', defaultAmbienceVolume=0.6,
    noDefaultAmbienceMaps=['P01', 'P02', 'M54', 'M62', 'M55', 'M46'],
    cues=cues, replace=replace, volumes=volumes,
    heightFades=[dict(map='M23', channel='alarm', topScale=0.0, bottomPad=1.0, topPad=2.0)],
)
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
out = os.path.join(root, 'Tools', 'sound_cues.json')
with open(out, 'w', encoding='utf-8', newline='\n') as f:
    json.dump(doc, f, ensure_ascii=False, indent=1)
print(len(cues), 'cues ->', out)
