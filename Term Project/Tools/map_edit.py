# -*- coding: utf-8 -*-
"""
2026-11-27 5차 8번: 맵 구조 편집 목록 적용 도구.

PPT/이미지에서 읽은 변경을 편집 목록(JSON)으로 주면, 검사한 뒤 맵별 편집 데이터
Assets/Game/Data/MapEdits/<맵ID>.json 에 덧붙인다. 씬을 다시 만들면 (Tools/ew_setup.sh 또는 EW > 1. 전체 구성)
EWSceneBuilder 가 방 코드 위에 이 편집을 적용한다 (EW.EditorTools.EWMapEdits).

사용:
  python Tools/map_edit.py apply <편집목록.json>     검사 후 덧붙임 (문제가 있으면 아무것도 쓰지 않음)
  python Tools/map_edit.py check [편집목록.json]     검사만 (파일을 주지 않으면 저장된 편집 데이터 전체)
  python Tools/map_edit.py list <맵ID>               저장된 편집 보기
  python Tools/map_edit.py undo <맵ID> [개수]         마지막 편집 n 개 지우기 (기본 1)

편집 목록 형식 (자세히: Docs/가이드/MAP_EDIT_FORMAT.md):
  {"map": "M17", "edits": [
     {"op": "add", "kind": "pipe", "x": 6.5, "y": 6.2, "w": 3, "h": 0.5, "dir": "h", "color": "Rust"},
     {"op": "move", "id": "P3", "x": 10.0, "y": 6.8},
     {"op": "delete", "id": "O7"},
     {"op": "modify", "id": "P2", "color": "Moss", "w": 5}
  ]}
  id 는 Output/MapShots/<맵ID>.json 의 짧은 ID (P3, O7 ...) 또는 "target" 에 생성 루트 아래 경로를 직접 적는다.
"""
import json, os, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SHOTS = os.path.join(ROOT, 'Output', 'MapShots')
DATA = os.path.join(ROOT, 'Assets', 'Game', 'Data', 'MapEdits')
PALETTE = {  # EW.PipePalette 와 같은 값 (어두운 팔레트 상수)
    'slate': (0.16, 0.19, 0.23), 'rust': (0.26, 0.16, 0.11), 'moss': (0.14, 0.19, 0.15),
    'dark': (0.12, 0.14, 0.17), 'brown': (0.21, 0.14, 0.10), 'valve': (0.30, 0.12, 0.09),
    'blood': (0.32, 0.04, 0.05), 'black': (0.01, 0.01, 0.015),
}
MAX_LUM = 0.3
OPS = ('add', 'move', 'delete', 'modify')
KINDS = ('pipe', 'block', 'wire', 'blood', 'spark', 'prop')


def lum(rgb):
    return 0.2126 * rgb[0] + 0.7152 * rgb[1] + 0.0722 * rgb[2]


def color_of(name):
    if not name:
        return None
    n = name.strip().lower()
    if n in PALETTE:
        return PALETTE[n]
    h = n.lstrip('#')
    if len(h) in (6, 8):
        try:
            return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))
        except ValueError:
            return None
    return None


def load_shot(map_id):
    p = os.path.join(SHOTS, map_id + '.json')
    if not os.path.exists(p):
        return None
    with open(p, encoding='utf-8') as f:
        return json.load(f)


def load_edits(map_id):
    p = os.path.join(DATA, map_id + '.json')
    if not os.path.exists(p):
        return {'map': map_id, 'edits': []}
    with open(p, encoding='utf-8') as f:
        return json.load(f)


def save_edits(map_id, data):
    os.makedirs(DATA, exist_ok=True)
    p = os.path.join(DATA, map_id + '.json')
    with open(p, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(data, f, ensure_ascii=False, indent=2)
        f.write('\n')
    return p


def normalize(lst):
    """편집 목록을 검사하고 저장 형식으로 바꾼다. (문제 목록, 바꾼 편집 목록)"""
    problems, out = [], []
    map_id = lst.get('map')
    if not map_id:
        return ['map 이 없다'], []
    shot = load_shot(map_id)
    if shot is None:
        problems.append(map_id + ': MapShots/' + map_id + '.json 이 없다 (EW/Export Map Screens 를 먼저 실행). 짧은 ID 와 경계 검사를 할 수 없다')
    ids = {o['id']: o for o in shot['objects']} if shot else {}
    bx, by, bw, bh = (shot['boundsX'], shot['boundsY'], shot['boundsW'], shot['boundsH']) if shot else (None,) * 4

    def inside(x, y):
        return shot is None or (bx <= x <= bx + bw and by <= y <= by + bh)

    for i, e in enumerate(lst.get('edits', []), 1):
        tag = '%s #%d' % (map_id, i)
        op = (e.get('op') or '').lower()
        if op not in OPS:
            problems.append(tag + ': op 는 ' + '/'.join(OPS) + ' 중 하나 (받은 값 %r)' % e.get('op'))
            continue
        o = {'op': op}
        if op != 'add':
            tgt = e.get('target')
            if not tgt and e.get('id'):
                if e['id'] in ids:
                    tgt = ids[e['id']]['path']
                else:
                    problems.append(tag + ': ID %s 가 MapShots 목록에 없다' % e['id'])
                    continue
            if not tgt:
                problems.append(tag + ': 대상(id 또는 target)이 없다')
                continue
            o['target'] = tgt
            if e.get('id'):
                o['note'] = 'id ' + e['id'] + (' ' + e['note'] if e.get('note') else '')
        if op == 'add':
            kind = (e.get('kind') or 'block').lower()
            if kind not in KINDS:
                problems.append(tag + ': kind 는 ' + '/'.join(KINDS) + ' 중 하나')
                continue
            o['kind'] = kind
            if kind == 'pipe' and (e.get('dir') or 'h').lower().startswith('v'):
                problems.append(tag + ': 세로 파이프는 넣지 않는다 (쓰레기장 규칙: 파이프는 가로). dir 를 h 로')
                continue
        if op in ('add', 'move'):
            if 'x' not in e or 'y' not in e:
                problems.append(tag + ': x, y 가 필요하다')
                continue
            o['x'], o['y'] = float(e['x']), float(e['y'])
            if not inside(o['x'], o['y']):
                problems.append(tag + ': (%.2f, %.2f) 가 맵 경계 (%.1f~%.1f, %.1f~%.1f) 밖' % (o['x'], o['y'], bx, bx + bw, by, by + bh))
                continue
        for k in ('w', 'h', 'rotation'):
            if k in e:
                o[k] = float(e[k])
        if 'order' in e:
            o['order'] = int(e['order'])
        if e.get('dir'):
            o['dir'] = e['dir']
        if e.get('name'):
            o['name'] = e['name']
        if e.get('color'):
            c = color_of(e['color'])
            if c is None:
                problems.append(tag + ': 색 %r 을 모른다 (팔레트 이름 %s 또는 #RRGGBB)' % (e['color'], ', '.join(PALETTE)))
                continue
            kind = o.get('kind')
            if (kind == 'pipe' or (op == 'modify' and 'Pipe' in o.get('target', ''))) and lum(c) > MAX_LUM:
                problems.append(tag + ': 파이프 색이 너무 밝다 (밝기 %.2f > %.2f). 어두운 팔레트 상수를 쓴다' % (lum(c), MAX_LUM))
                continue
            o['color'] = e['color']
        if e.get('note') and 'note' not in o:
            o['note'] = e['note']
        out.append(o)
    return problems, out


def read_lists(path):
    with open(path, encoding='utf-8') as f:
        d = json.load(f)
    return d if isinstance(d, list) else [d]


def cmd_apply(path, write=True):
    lists = read_lists(path)
    all_problems, staged = [], []
    for lst in lists:
        p, out = normalize(lst)
        all_problems += p
        staged.append((lst.get('map'), out))
    if all_problems:
        print('문제 %d 건 (아무것도 쓰지 않음):' % len(all_problems))
        for p in all_problems:
            print('  - ' + p)
        return 1
    if not write:
        print('검사 통과: ' + ', '.join('%s %d건' % (m, len(o)) for m, o in staged))
        return 0
    for map_id, out in staged:
        data = load_edits(map_id)
        data['edits'] += out
        p = save_edits(map_id, data)
        print('%s: %d 건 덧붙임 -> %s (모두 %d 건)' % (map_id, len(out), os.path.relpath(p, ROOT), len(data['edits'])))
        for o in out:
            print('   ', json.dumps(o, ensure_ascii=False))
    ids = ' '.join(m for m, _ in staged)
    print('다음: Tools/ew_map.sh %s   (씬 다시 만들기, EditMode, 경계 검사) 그리고 PlayMode MapEditTests/MapBoundaryTests/CameraFramingTests' % ids)
    return 0


def cmd_check(path=None):
    if path:
        return cmd_apply(path, write=False)
    bad = 0
    if not os.path.isdir(DATA):
        print('편집 데이터 없음')
        return 0
    for fn in sorted(os.listdir(DATA)):
        if not fn.endswith('.json'):
            continue
        with open(os.path.join(DATA, fn), encoding='utf-8') as f:
            d = json.load(f)
        for i, e in enumerate(d.get('edits', []), 1):
            if (e.get('op') or '') not in OPS:
                print('%s #%d: op %r' % (fn, i, e.get('op')))
                bad += 1
        print('%s: %d 건' % (fn, len(d.get('edits', []))))
    return 1 if bad else 0


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    c = argv[1]
    if c == 'apply' and len(argv) > 2:
        return cmd_apply(argv[2])
    if c == 'check':
        return cmd_check(argv[2] if len(argv) > 2 else None)
    if c == 'list' and len(argv) > 2:
        d = load_edits(argv[2])
        for i, e in enumerate(d['edits'], 1):
            print(i, json.dumps(e, ensure_ascii=False))
        return 0
    if c == 'undo' and len(argv) > 2:
        n = int(argv[3]) if len(argv) > 3 else 1
        d = load_edits(argv[2])
        gone = d['edits'][-n:]
        d['edits'] = d['edits'][:-n]
        save_edits(argv[2], d)
        print('지움 %d 건, 남은 %d 건' % (len(gone), len(d['edits'])))
        return 0
    print(__doc__)
    return 2


if __name__ == '__main__':
    sys.exit(main(sys.argv))
