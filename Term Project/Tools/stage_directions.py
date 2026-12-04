# -*- coding: utf-8 -*-
"""
2026-11-26 플레이 메모 1-B: 대화창에는 말하는 줄만 남긴다.
Notes 의 괄호 지문(소리, 동작, 상황 설명)은 narr 줄로 들어 있었다. 여기서 그 줄을 대화창에 쓰지 않는 '연출 박자'로 바꾼다.

줄 종류 (dialogue_ko.json 의 줄 필드)
- beat: true   대화창을 닫고 효과음(sfx), 연출(act), 화면 흔들림(shake)을 실행한 뒤 잠깐(beatTime) 쉰다. 글은 화면에 나오지 않는다 (t 는 기록용).
- goal: true   목표 문구. 대화창 대신 화면 위 가운데 목표 표시로 보낸다.
- toast: true  시스템 알림 (짧은 알림 창).
- 아무 표시 없음: 대화창에 나온다. 말하는 줄(화자 있음), 방송(sys), 조사 결과와 문서(INFO 항목) 만 여기에 해당한다.

act 문법 ('|' 로 여러 개):
  anim:누구:상태     그 인물의 애니메이션 (루는 이 박자 동안만)
  move:누구:dx       걸어서 dx 만큼 옮긴다. dx 앞에 '>이름' 이면 그 인물 쪽, '<이름' 이면 반대쪽 (예: move:lu:>raviel:0.6)
  hop:누구           제자리에서 깜짝 놀라 뛰어오름
  face:누구:>이름    그 인물 쪽을 본다
  fx:이름:누구       효과 (Spark, Smoke 등)를 그 인물 위치에
  reveal:누구:>이름:dx  검은 실루엣으로 dx 만큼 걸어오며 빛을 받아 드러난다
  moveto:누구:표시    씬 표시(Marker) 위치까지 걷는다
  throwto:누구:표시   던져진 자세로 포물선을 그리며 표시 위치까지 날아간다
  lower:이름:거리     씬 안의 그 이름 물체들을 아래로 내린다 (천장에서 총이 내려옴 등)
  accuse:누구:대상    검은 실루엣으로 앉아 있던 사람이 일어서 대상을 손가락질한다
  murmur             텐트 사람들이 두리번거리며 속삭이고 오른쪽으로 물러선다
  shyin:누구:표시     보이지 않던 인물이 나타나 걷다 멈추다 하며 표시까지 쭈뼛쭈뼛 걸어온다
  meilindrop         베넬이 루를 멀리 던지고 (포물선, 발로 착지) 메이린이 루가 있던 자리로 빠르게 떨어져 앉았다 일어선다
  struggle:누구       루가 그 인물의 손아귀에 들려 바둥댄다
  lacenter           라크리모사가 경비봇 무리를 달고 오른쪽에서 걸어 들어와 멈춘다
  pinraviel          경비봇들이 달려오고 날아와 라비엘을 바닥에 짓누른다
  hurl:누구:대상      누구가 대상에게 뛰어들어 벽으로 집어던진다
  camto:누구          카메라가 그 인물 쪽으로 옮겨 간다
  drop:누구           들려 있던 인물이 바닥으로 떨어져 쓰러진다
  wallthrow:누구      그 인물이 루를 바라보는 쪽 벽으로 던진다 (벽에 부딪혀 미끄러져 쓰러짐)
  scan:누구          그 인물 위로 스캔 광선(빛 막대)이 위아래로 훑는다
  grab:누구:대상      누구가 대상에게 달려가 낚아채 품에 안는다 (대상이 붙어 다닌다)
  flash / alarm / fade   흰 번쩍임 / 붉은 경고 화면 잠깐 / 잠깐 어두워졌다 밝아짐
누구: lu, venelle, f, kid008, raviel, meilin, lacrimosa, aurelius, researcher1, researcher2, survivor ... (씬 안 Actor id, 접두어로도 찾는다)
motion 이 None 인 줄은 아직 맞는 모션이 없어 쉬기만 한다 (보고 목록에 나온다).
"""

# 대화창에 그대로 두는 항목: 조사 결과, 줍기, 문서, 시스템 안내 (지문이 아니라 정보)
INFO = set('''
sys_locked lab_clue_tank pc_status pc_log n_back_sealed n_f_capsule n_f_bodies n_g_pipe n_h_pump n_h_pipe n_h_filter n_h_caught
n_i_shop n_k_spray n_k_wire n_k_pipes_v n_k_pipes_solo n_l_need_card n_m_look n_m_cabinet n_m_letter n_m_photo n_m_bars n_p_off n_p_door
n_r_monitor n_r_files n_r_files_no n_r_desk n_r_berry n_s_timeout c3_puddle_inspect c1_terminal_inspect c7_mt_screen sys_line_broken sys_line_fixed
n_r_fb2_seasons
'''.split())

GOAL = set('n_e_rush_hint n_f2_hint n_h_hint n_n_hint n_q_flee_hint n_r_fb1_hint n_s_hint n_k_prep n_k_climb'.split())
TOAST = {'n_d_joined'}


def B(sfx=None, act=None, shake=None, t=None, motion=True, goal=False):
    o = {}
    if sfx: o['sfx'] = sfx
    if act: o['act'] = act
    if shake: o['shake'] = shake
    if t: o['beatTime'] = t
    if goal: o['goal'] = True
    if not motion: o['_nomotion'] = True
    return o


P = lambda t=1.0: B(t=t, motion=False)      # 상황 설명: 맞는 모션이 아직 없음, 잠깐 쉰다

# 항목 id -> narr 줄 순서대로의 박자. 목록보다 줄이 많으면 남은 줄은 P().
STAGE = {
    'v_down_1': [B('sfx_acid', 'anim:venelle:Downed')],
    'v_down_ask': [B('sfx_spark_small', 'anim:lu:Charge|fx:Spark:lu')],
    'v_kill': [B('sfx_discharge_big', 'anim:lu:Discharge|flash', .2)],
    'v_kill_after': [P(1.2)],
    'n_b_arrive': [B('sfx_door_slide')],
    'n_b_talk': [B('sfx_baton_on', 'anim:researcher2:BatonOut')],
    'n_d_ask': [B(None, 'anim:venelle:Share')],
    'n_d_flee': [B('sfx_step x3', 'move:lu:6')],
    'n_d_choc': [B(None, 'anim:lu:Fear|hop:lu')],
    'n_e2_lift_v': [B('sfx_debris', None, .15), B('sfx_debris x4', None, .35, 1.3)],
    'n_e2_lift_solo': [B('sfx_debris', None, .15), B('sfx_debris x4', None, .35, 1.3)],
    'n_e2_gate': [P(), B('sfx_pc_beep,sfx_door_slide', 'anim:lu:ReachPC')],
    'n_f_light': [B('sfx_charge_up', 'anim:lu:Charge')],
    'n_f2_v': [B('sfx_flick'), B('sfx_light_on x3'), B('sfx_enemy_attack', None, .25)],
    'n_f2_solo': [B('sfx_flick'), B('sfx_light_on x3'), B('sfx_enemy_attack', None, .25)],
    'n_f2_end': [B('sfx_debris x2', None, .4)],
    'n_g_meet_v': [B(None, 'hop:lu|move:lu:-0.8:back|move:venelle:-0.8:back'), B('sfx_step x3', 'reveal:kid008:>lu:4', None, 2.0), P()],
    'n_g_meet_solo': [B(None, 'hop:lu|move:lu:-0.8:back'), B('sfx_step x3', 'reveal:kid008:>lu:4', None, 2.0), P()],
    'n_g2_net_v': [B('sfx_clatter', 'anim:lu:Hurt', .2), B(None, 'anim:kid008:Hurt')],
    'n_g2_net_solo': [B('sfx_clatter', 'anim:lu:Hurt', .2), B(None, 'anim:kid008:Hurt')],
    'n_g2_stop': [P()],
    'n_g2_quiet': [P(0.3)],
    'n_h2_v': [B(None, 'anim:f:Toss'), B('sfx_step_drag x2', 'leave:f:5', None, 3.0)],
    'n_h2_solo': [B(None, 'anim:f:Toss'), B('sfx_step_drag x2', 'leave:f:5', None, 3.0)],
    'n_i_tent_v': [B('sfx_step x2', 'move:lu:1.5|move:venelle:1.5'), P(), B('sfx_step', 'accuse:sv2:venelle', None, 1.4), B(None, 'anim:survivor:Scared'),
                   B('sfx_step x3', 'murmur', None, 3.3), B('sfx_clatter', 'sticks', None, 1.0), B('sfx_baton_on', 'anim:venelle:Mix'), P(1.2)],
    'n_i_tent_solo': [B('sfx_step x2', 'move:lu:1.5'), P()],
    'n_i_out_v': [B(None, 'move:kid008:-1'), B(None, 'anim:kid008:Hurt|hop:kid008'), B('sfx_step x3', 'pipe:venelle:pipe_left', None, 4.5)],
    'n_j_night': [B(None, 'fade'), B(None, 'anim:venelle:SitQuiet|anim:lu:Sit')],
    'n_j_008_v': [B(None, 'anim:lu:Sit|anim:venelle:SitQuiet'), B(None, 'anim:lu:GetUp'), B('sfx_step x3', 'shyin:kid008:kid008_stop|face:lu:kid008|face:venelle:kid008', None, 3.0), B(None, 'anim:venelle:Idle')],
    'n_j_008_solo': [B(None, 'anim:lu:Sit|fade'), P(1.2), B(None, 'anim:lu:GetUp'), B('sfx_step x3', 'shyin:kid008:kid008_stop|face:lu:kid008', None, 3.0)],
    'n_k_report2': [P(0.2)],
    'n_k_lure_v': [B(None, 'anim:lu:Crouch'), B('sfx_clatter', 'anim:kid008:Hold', motion=False), B('sfx_alarm', 'alarm'), B(None, 'leave:kid008:-6')],
    'n_k_lure_solo': [B(None, 'anim:lu:Crouch'), B('sfx_clatter', 'anim:kid008:Hold', motion=False), B('sfx_alarm', 'alarm'), B(None, 'leave:kid008:-6|move:lu:4')],
    'n_k_grind_v': [B('sfx_pc_beep x2', 'anim:lu:Electrify|anim:venelle:Wind', .05)],
    'n_k_grind_solo': [B('sfx_pc_beep x2', 'anim:lu:Electrify', .05)],
    'n_k_gate': [B('sfx_door_slide', None, .1)],
    'n_k_crush': [B('sfx_debris', None, .3), B('sfx_robot_hit x3,sfx_power_down', None, .4, 1.3)],
    'n_k_crush_solo': [B('sfx_debris', None, .3), B('sfx_robot_hit x3,sfx_power_down', None, .4, 1.3)],
    'n_k_glass_v': [B('sfx_acid,sfx_glass_break', 'hop:venelle|anim:venelle:Spray', 0.2, 1.2)],
    'n_k_glass_solo': [B('sfx_zap,sfx_glass_break', 'anim:lu:Discharge', 0.2, 1.2)],
    'n_l_in_v': [B(None, 'move:survivor:-1.5', motion=False), B('sfx_ui_ok', 'anim:f:Toss'), B('sfx_alarm', 'alarm')],
    'n_l_in_solo': [B(None, 'move:survivor:-1.5', motion=False), B('sfx_ui_ok', 'anim:f:Toss'), B('sfx_alarm', 'alarm')],
    'n_l_008': [P()],
    'n_l_008_why': [P()],
    'n_l_out_v': [B('sfx_step x4', 'leave:f:8|leave:sv_control:8|leave:sv_control_b:8|leave:sv_control_c:8|leave:sv_control_d:8', None, 1.6)],
    'n_l_out_solo': [B('sfx_step x4', 'leave:f:8|leave:sv_control:8|leave:sv_control_b:8|leave:sv_control_c:8|leave:sv_control_d:8', None, 1.6)],
    'n_m_hack': [B('sfx_spark_small,sfx_door_slide', 'anim:lu:ReachPC')],
    'n_m_coat': [B(None, 'fade', motion=False)],
    'n_n2_spray_v': [B('sfx_acid,sfx_suspect', 'anim:venelle:Spray')],
    'n_n2_spray_solo': [B('sfx_suspect')],
    'n_n2_alarm': [B('sfx_alarm', 'alarm', .1), B(goal=True)],
    'n_n2_open_v': [B('sfx_door_slide x3', 'anim:lu:ReachPC'), P(), P()],
    'n_n2_open_solo': [B('sfx_door_slide x3', 'anim:lu:ReachPC'), P(), P()],
    'n_n2_broadcast': [B('sfx_alert', None, .1)],
    'n_n2_door': [B('sfx_zap,sfx_door_bang', 'anim:lu:Discharge')],
    'n_o_run': [B('sfx_alarm', None, .15), B(goal=True)],
    'n_o2_in_v': [B('sfx_whip x3', 'meilindrop', .2, 2.2)],
    'n_o2_meilin_solo': [B(None, 'face:meilin:>lu', motion=False)],
    'n_o2_meilin': [B('sfx_land', 'fx:Smoke:meilin'), B(None, 'face:meilin:>lu', motion=False)],
    'n_o2_down': [B('sfx_alarm', 'alarm'), B('sfx_door_slide', 'lower:GunMount:1.6', .1, 1.2), B('sfx_step x2', 'face:venelle:>lu', None, 0.6),
                  B('sfx_gen_grab', 'grabthrow:venelle', None, 2.2), B('sfx_acid,sfx_door_bang', 'anim:venelle:Laugh')],
    'n_p_climb': [B('sfx_shot_enemy x5')],
    'n_p_enter': [P(), P()],
    'n_p_monitor': [B('sfx_acid', None, None, None, motion=False), B('sfx_shot_enemy x6', None, .1)],
    'n_q_stop': [B(None, 'anim:lu:Disgust')],
    'n_q_meet': [P(1.2), B(None, 'face:raviel:>lu'), B(None, 'anim:raviel:Hurt', .2, motion=False)],
    'n_q_end': [B(None, 'struggle:ravielBeast', None, 1.8), B('sfx_hit_phys', 'wallthrow:ravielBeast', .3, 1.1), B(None, 'anim:lu:Down'), P(), P(),
                B(None, None, .1), P(), B(None, 'anim:lu:GetUp|move:lu:>raviel:0.6|move:raviel:<lu:0.6'), P(), B(None, 'anim:lu:Down', motion=False)],
    'n_r_room': [P(1.2), B(None, 'anim:lu:Sit')],
    'n_r_fb1': [B(None, 'move:kid1:-5|move:kid2:-5', motion=False)],
    'n_r_back1': [B(None, 'anim:raviel:Sad')],
    'n_r_fb2': [B(None, 'anim:raviel:Sit', motion=False)],
    'n_r_truth': [B('sfx_spark_small', 'fx:Spark:lu'), B('sfx_step x2', 'moveto:raviel:monitor_rig', None, 1.6), B(None, 'face:raviel:>lu'), B('sfx_pc_beep,sfx_light_off', 'anim:raviel:Type')],
    'n_s_alarm': [B('sfx_door_slide,sfx_door_bang', None, .5)],
    'n_s_exit': [B('sfx_ui_no'), B('sfx_ui_no x3', None, None, None, motion=False)],
    'n_s_lift': [B(None, 'flash', .2, motion=False)],
    'n_s_ride': [B('sfx_debris', None, .3, motion=False)],
    'n_t_arrive': [B('sfx_step x4', 'face:lu:lacrimosa|face:raviel:lacrimosa|hop:lu|anim:lu:Fear|lacenter', None, 3.0), B('sfx_charge_up', None, None, None, motion=False),
                   B('sfx_debris x2', 'hurl:raviel:lacrimosa', .5, 1.3), B('sfx_whip,sfx_robot_hit x2', 'pinraviel', .2, 1.4)],
    'n_u_after': [B(None, 'anim:lacrimosa:Down'), B('sfx_heartbeat,sfx_debris', None, .6, 1.6), B(None, 'anim:lu:Fear')],
    'n_u_detect': [P()],
    'n_v_fall': [B('sfx_pc_on'), B(None, 'anim:lu:Hurt', motion=False), B('sfx_target_on x3', 'scan:lu', None, 1.6),
                 B('sfx_spark_small', 'fx:Spark:lu'), B(None, 'anim:lu:Charge'), B('sfx_charge_up', 'anim:lu:ChargeEyes')],
    'n_v_limit1': [B('sfx_discharge_big', 'anim:lu:Discharge|flash', .2), B('sfx_alarm', 'alarm'), B('sfx_door_slide', None, None, None, motion=False)],
    'n_v_after': [B('sfx_power_down'), B('sfx_pc_on'), B('sfx_charge_up', None, .1)],
    'n_v_exit': [B('sfx_door_slide')],
    'n_w_in': [B('sfx_hit_phys', None, .2), B('sfx_fire_burst', 'anim:lu:Down', .3), B(None, 'anim:lacrimosa:Down|camto:aurelius|anim:lu:GetUp', None, 1.6),
               B('sfx_land', 'drop:raviel|face:aurelius:>lu', None, 0.9), B('sfx_spark_small', 'fx:Spark:lu|anim:lu:Electrify')],
    'n_w_limit3': [B('sfx_zap', 'anim:aurelius:Hurt|flash'), B('sfx_flick x3', None, None, None, motion=False)],
    'n_w_kids': [B(None, None, .3), B(None, 'fx:Smoke:aurelius', motion=False), P(), P()],
    'n_w_ui': [P(), P()],
    'n_w_end': [B(None, 'anim:aurelius:Ruined'), P(), P(), B('sfx_charge_up', 'alarm', .2), B('sfx_step x2', 'grab:raviel:lu', None, 1.2),
                B('sfx_discharge_big', 'flash', .6), B('sfx_debris x3', None, .6, 1.3)],
    'n_x_wake': [P(1.2), P(1.2), B(None, 'anim:lu:EyesClosed', motion=False), P(), B('sfx_spark_small', 'anim:lu:EyesClosed|fx:Spark:lu')],
}

# 지문 안에 섞여 있던 말: 지문 박자 뒤에 화자 줄로 따로 낸다 (added).
SPLIT_SPEECH = {
    ('n_w_end', '아우렐리우스의 몸이 붕괴함과 동시에 몸체가 붉은 빛을 내뿜었다. 폭발.. 폭발이야..!'):
        ('아우렐리우스의 몸이 붕괴함과 동시에 몸체가 붉은 빛을 내뿜었다.', 'lu', 'scared', '폭발.. 폭발이야..!'),
}


def apply(dialogues):
    """dialogue 항목 목록에 박자 표시를 붙인다. 보고용 목록 (모션 없음, 목표, 남긴 정보)을 돌려준다."""
    nomotion, goals, kept = [], [], []
    for e in dialogues:
        i = e['id']
        out = []
        k = 0
        for l in e['lines']:
            l = dict(l)
            for key in ('beat', 'goal', 'toast', 'sfx', 'act', 'shake', 'beatTime'):
                l.pop(key, None)
            if l['s'] != 'narr':
                out.append(l)
                continue
            if i in INFO:
                kept.append((i, l['t']))
                out.append(l)
                continue
            if i in GOAL:
                l['goal'] = True
                goals.append((i, l['t']))
                out.append(l)
                continue
            if i in TOAST:
                l['toast'] = True
                out.append(l)
                continue
            specs = STAGE.get(i, [])
            spec = dict(specs[k]) if k < len(specs) else {'_nomotion': True}
            k += 1
            if spec.pop('goal', False):
                l['goal'] = True
                goals.append((i, l['t']))
                out.append(l)
                continue
            split = SPLIT_SPEECH.get((i, l['t']))
            if split:
                l['t'] = split[0]
            if spec.pop('_nomotion', False):
                nomotion.append((i, l['t']))
            l['beat'] = True
            l.update(spec)
            out.append(l)
            if split:
                out.append({'s': split[1], 't': split[3], 'e': split[2], 'added': True})
        e['lines'] = out
    return nomotion, goals, kept
