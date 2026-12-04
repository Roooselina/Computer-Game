# -*- coding: utf-8 -*-
"""Output/Audio/Audio_Mapping.csv 만들기.

신호 목록(Tools/sound_cues.json), 음원 목록(Tools/sound_ids.json), 자동 시험 추적(Temp/EWBridge/sound_trace.txt)을 합친다.
자동 검증 칸은 시험에서 그 신호가 실제로 실행됐는지(PASS) / 실행되지 않았는지(미실행)만 뜻한다. 사람 청감 확인은 따로 (TODO).

    python Tools/sound_mapping_csv.py
"""
import csv, json, os, re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
cues = json.load(open(os.path.join(ROOT, 'Tools', 'sound_cues.json'), encoding='utf-8'))
ids = json.load(open(os.path.join(ROOT, 'Tools', 'sound_ids.json'), encoding='utf-8'))
ids = ids['items'] if isinstance(ids, dict) else ids
snd = {e['id']: e for e in ids}
OPS = ['PlayOnce', 'Loop', 'PlayChannel', 'Stop', 'SetVolume', 'StopAll']

ran, routes = set(), {}
trace = os.path.join(ROOT, 'Temp', 'EWBridge', 'sound_trace.txt')
extra = os.path.join(ROOT, 'Tools', 'sound_verified_by_tests.txt')   # 다른 시험에서 확인한 신호 (한 줄에 id 하나)
if os.path.exists(trace):
    for line in open(trace, encoding='utf-8'):
        m = re.match(r'(ally|flee|kill): .*실행된 신호 \d+: (.*)', line)
        if m:
            s = set(m.group(2).split()); routes[m.group(1)] = s; ran |= s
        m = re.match(r'보스 .*실행된 신호 (.*)', line)
        if m: ran |= set(x for x in m.group(1).strip().split(',') if x)
if os.path.exists(extra):
    ran |= set(l.strip() for l in open(extra, encoding='utf-8') if l.strip() and not l.startswith('#'))


def scene(c):
    t = c['trigger']
    m = re.match(r'map:(\w+)|leave:(\w+)', t)
    if m: return (m.group(1) or m.group(2))
    return ''


rows = []
for n, c in enumerate(cues['cues'], 1):
    acts = c['actions']
    desc = []
    sounds = []
    for a in acts:
        op = OPS[a['op']]
        bits = [op]
        if a['sound']: bits.append(a['sound']); sounds.append(a['sound'])
        if a['channel']: bits.append('ch=' + a['channel'])
        if a['volume'] != 1: bits.append('vol=%g' % a['volume'])
        if a['delay']: bits.append('delay=%gs' % a['delay'])
        if a['offset']: bits.append('offset=%gs' % a['offset'])
        if a['fadeIn']: bits.append(('time=' if op == 'SetVolume' else 'fadeIn=') + '%gs' % a['fadeIn'])
        if a['fadeOut']: bits.append('fadeOut=%gs' % a['fadeOut'])
        if a['pitch'] != 1: bits.append('pitch=%g' % a['pitch'])
        if a['cutAfter']: bits.append('cut=%gs' % a['cutAfter'])
        desc.append(' '.join(bits))
    plays = [a for a in acts if a['op'] in (0, 1, 2)]
    files = sorted(set(snd[s]['file'] for s in sounds if s in snd))
    buses = sorted(set(snd[s]['bus'] for s in sounds if s in snd))
    cond = ' '.join(x for x in [('if ' + c['ifFlags']) if c['ifFlags'] else '', ('unless ' + c['unlessFlags']) if c['unlessFlags'] else ''] if x)
    if '음원 없음' in c['spec']:
        auto, status = '해당 없음', 'BLOCKED'
        note = '음원 파일이 SourceAssets/Sound 에 없음 (임의 대체 안 함)'
    elif not acts:
        auto, status = '해당 없음', 'BLOCKED' if '비어 있음' in c['spec'] else 'NOT APPLICABLE'
        note = '문서에 소리가 지정되지 않음' if '비어 있음' in c['spec'] else '예전 합성음만 끄는 신호'
    else:
        auto = 'PASS' if c['id'] in ran else '미실행'
        status = 'PARTIAL' if auto == 'PASS' else 'IN PROGRESS'
        note = '자동 시험에서 실행 확인, 사람 청감 확인 필요' if auto == 'PASS' else '자동 시험 경로에서 실행되지 않음 (조작이 필요한 장면이거나 시험이 지나가지 않음)'
    rr = ','.join(r for r in ('ally', 'flee', 'kill') if c['id'] in routes.get(r, ()))
    rows.append([n, scene(c), c['spec'], c['id'], c['trigger'], cond, ' / '.join(desc), ' '.join(sounds), ' | '.join(files), ' '.join(buses),
                 auto, rr, 'TODO', status, note])

out = os.path.join(ROOT, 'Output', 'Audio', 'Audio_Mapping.csv')
with open(out, 'w', encoding='utf-8-sig', newline='') as f:
    w = csv.writer(f)
    w.writerow(['번호', '맵', '문서 지시 (Docs/설정/사운드 설정.md)', '신호 id', '트리거', '진행 조건', '동작', '음원 id', '원본 파일', '버스',
                '자동 검증', '실행된 갈래', '사람 청감 확인', '상태', '비고'])
    w.writerows(rows)
    # 음원 중 신호에 쓰이지 않은 것
    used = set(s for r in rows for s in r[7].split()) | {x['sound'] for x in cues['replace']} | {cues['defaultAmbience']}
    for e in ids:
        if e['id'] not in used:
            w.writerow(['', '', '(문서에 지시 없음)', '', '', '', '', e['id'], e['file'], e['bus'], '해당 없음', '', '', 'NOT APPLICABLE', '사운드 설정 문서에 쓰임이 적혀 있지 않은 음원 (넣지 않음)'])
    for r in cues['replace']:
        w.writerow(['', '', r['note'], 'replace:' + r['legacy'], '예전 합성음 ' + r['legacy'], '', '바꾸기', r['sound'], snd[r['sound']]['file'], snd[r['sound']]['bus'],
                    'PASS' if 'replace:' + r['legacy'] in ran else '미실행', '', 'TODO', 'PARTIAL' if 'replace:' + r['legacy'] in ran else 'IN PROGRESS', ''])
    w.writerow(['', '모든 맵', '모든 맵은 디폴트로 3. 연구실 소리', 'defaultAmbience', '맵 들어올 때 (Game.ApplyMapAudio)', 'noDefault: ' + ' '.join(cues['noDefaultAmbienceMaps']),
                'Loop ch=lab vol=%g' % cues['defaultAmbienceVolume'], cues['defaultAmbience'], snd[cues['defaultAmbience']]['file'], 'Ambience',
                'PASS' if 'defaultAmbience' in ran else '미실행', '', 'TODO', 'PARTIAL' if 'defaultAmbience' in ran else 'IN PROGRESS', '연구소 밖 장면 6곳은 뺐음 (안내서 5-4)'])
    for h in cues['heightFades']:
        w.writerow(['', h['map'], '위로 올라갈수록 0%에 가깝게 높이에 따라 서서히 페이드아웃', 'heightFade:' + h['map'], '그 맵에 있는 동안 매 프레임', '', 'scale %s 1 -> %g' % (h['channel'], h['topScale']),
                    '', '', '', 'PASS' if 'heightFade:' + h['map'] in ran else '미실행', '', 'TODO', 'PARTIAL' if 'heightFade:' + h['map'] in ran else 'IN PROGRESS', ''])
print(len(rows), 'cue rows,', sum(1 for r in rows if r[10] == 'PASS'), 'auto PASS ->', out)
