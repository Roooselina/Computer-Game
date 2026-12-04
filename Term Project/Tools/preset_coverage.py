# -*- coding: utf-8 -*-
"""
2026-11-28 6차 6번: 검수 프리셋이 모든 연출 시작점을 덮게 한다.

입력 (PlayMode PlaytestRound6Tests.R6_0 스킵 스윕이 쓴다):
  Temp/EWBridge/r6_cut_records.txt : preset<TAB>프리셋id<TAB>연출id<TAB>맵<TAB>사건<TAB>초   (프리셋에서 시작해 자연 재생한 창 안의 연출)
  Temp/EWBridge/r6_cut_snap.txt    : 루트|연출id|맵|사건|베넬상태|라비엘상태|x,y|플래그,...   (세 루트를 처음부터 자연 재생할 때 각 연출이 시작된 순간의 상태)
출력:
  Tools/preset_covers.json : {"covers": {프리셋id: [연출id...]}, "snapshots": [새 프리셋...]}
  Tools/rebuild_layout.py 가 이 파일을 읽어 world_layout.json 의 events 에 covers 와 새 프리셋(cut_<연출id>)을 넣는다.

새 프리셋: 어느 기존 프리셋에서도 시작되지 않는 연출마다 하나. 그 연출이 루트에서 시작된 순간의 플래그를 그대로 쓰고 (flagsAfter, 베넬 상태 적용 뒤),
기술, 물건, 한계 방출 같은 나머지는 루트에서 바로 앞에 나온 '프리셋이 있는 연출'의 프리셋(before)에서 가져온다. run 은 그 연출을 시작한 사건 (맵 진입이면 비움).
"""
import json, os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
REC = os.path.join(ROOT, 'Temp', 'EWBridge', 'r6_cut_records.txt')
SNAP = os.path.join(ROOT, 'Temp', 'EWBridge', 'r6_cut_snap.txt')
OUT = os.path.join(ROOT, 'Tools', 'preset_covers.json')
SRC = [os.path.join(ROOT, 'Assets', 'Game', 'Scripts', 'Runtime', d) for d in ('Story', 'Rebuild')]
EXEMPT = {'k_wire_ride'}
# 연출 앞의 선택지 답 (루트 테스트 RebuildRouteTests 의 Pick 과 같은 값)
PRE_PLAY = {'m_ready'}
# 전투 뒤에 나오는 연출: 전투를 바로 끝내는 검수 사건으로 시작한다
RUN_OVERRIDE = {'c8_end': 'rv_raviel_after'}
CHOICES = {'d_choc': [1], 'n_caged_after': [1], 'c8_end': [0]}


def source_ids():
    ids = set()
    rx = re.compile(r'(?:Cutscene\.Play|[^.\w]Play)\(g, "([A-Za-z0-9_]+)"')
    for d in SRC:
        for f in os.listdir(d):
            if f.endswith('.cs'):
                ids.update(rx.findall(open(os.path.join(d, f), encoding='utf-8').read()))
    return ids


def main():
    covers = {}
    for line in open(REC, encoding='utf-8'):
        p = line.rstrip('\n').split('\t')
        if len(p) < 6 or p[0] != 'preset':
            continue
        covers.setdefault(p[1], [])
        if p[2] not in covers[p[1]]:
            covers[p[1]].append(p[2])
    covered = {c for v in covers.values() for c in v}
    # rebuild_layout.py 의 MANUAL_COVERS (손으로 만든 프리셋) 이 덮는 연출
    covered |= {'op_village', 'op_house', 'op_desktop_land', 'op_transfer', 'k_fail', 'wire_duo_first', 'wire_duo_arrive', 'o2_pant', 'o2_kill', 'o2_carry_a', 'o2_carry_b', 'o2_carry_c'}
    snaps = []
    for line in open(SNAP, encoding='utf-8'):
        p = line.rstrip('\n').split('|')
        if len(p) < 8:
            continue
        snaps.append(dict(route=p[0], id=p[1], map=p[2], event=p[3], venelle=p[4], raviel=p[5], pos=p[6], flags=[f for f in p[7].split(',') if f]))
    ids = source_ids()
    # 접두어 id (q_retch_said_ + 번호)
    def is_covered(i):
        return i in covered or any(c.startswith(i) for c in covered) if i.endswith('_') else i in covered
    new = []
    for route in ('ally', 'flee', 'kill'):
        seq = [s for s in snaps if s['route'] == route]
        for k, s in enumerate(seq):
            cid = s['id']
            base_id = next((i for i in ids if i.endswith('_') and cid.startswith(i)), cid)
            if is_covered(base_id) or base_id in EXEMPT or any(n['covers'][0] == cid for n in new):
                continue
            # 루트에서 바로 앞에 나온, 프리셋이 있는 연출의 프리셋
            before = ''
            for j in range(k - 1, -1, -1):
                pid = next((pp for pp, cs in covers.items() if seq[j]['id'] in cs), None)
                if pid:
                    before = pid
                    break
            ev = s['event']
            run = '' if ev.startswith('enter:') or not ev else ev
            # 같은 사건 안에서 앞 연출 뒤에 나오는 연출: 그 사건의 첫 연출이 시작될 때의 플래그를 쓴다 (사건 안에서 켜진 완료 플래그 때문에 사건이 바로 끝나지 않게)
            j0 = k
            while j0 > 0 and seq[j0 - 1]['event'] == ev and seq[j0 - 1]['map'] == s['map']:
                j0 -= 1
            flags = list(seq[j0]['flags'])
            # 사건이 연출 직전에 켜는 한 번 플래그 (Once(사건 id), m_ready 등) 는 뺀다
            flags = [f for f in flags if f != ev and f not in PRE_PLAY]
            run = RUN_OVERRIDE.get(cid, run)
            new.append(dict(id='cut_' + cid, label='연출 시작점: ' + cid + ' (' + s['map'] + ', ' + route + ' 루트)', map=s['map'], before=before,
                            venelle='set:' + route, raviel=s['raviel'] or 'keep', flagsAfter=flags, venelleAfter=s['venelle'], choices=CHOICES.get(cid, []), run=run, covers=[cid], route=route, event=ev))
            covered.add(cid)
    missing = sorted(i for i in ids if not is_covered(i) and i not in EXEMPT)
    json.dump(dict(covers=covers, snapshots=new, missing=missing), open(OUT, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    print('presets with covers', len(covers), 'covered ids', len(covered), 'new snapshot presets', len(new), 'still missing', missing)


if __name__ == '__main__':
    main()
