# -*- coding: utf-8 -*-
"""캐릭터 그림 추출: 스탠딩(대화 초상) 일러스트와 픽셀 스프라이트 프레임을 원본 그대로 잘라 낸다.

원본(Assets/Game/Art/...)은 읽기만 한다. 결과는 Output/Character_Asset_Extract/.
- 프레임: 시트 PNG 의 .meta 에 적힌 스프라이트 사각형(rect)을 그대로 잘라 저장 (Unity rect 는 왼쪽 아래 기준 -> 위 기준으로 바꿈)
- 애니메이션: Art/Generated/Anim/<캐릭터>/<캐릭터>_<상태>.anim 의 스프라이트 키프레임 (시간, 프레임), 샘플레이트, 반복
- 접촉 시트: 상태마다 한 줄, 실제 크기 x3 (최근접 보간), 프레임 번호와 시간 표시
- 목록: Character_Asset_Manifest.csv

    python Tools/extract_character_assets.py
"""
import csv, glob, os, re, shutil
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GAME = os.path.join(ROOT, 'Assets', 'Game')
OUT = os.path.join(ROOT, 'Output', 'Character_Asset_Extract')
SCALE = 3


def read(p):
    return open(p, encoding='utf-8', errors='replace').read()


# ---------------------------------------------------------------- guid -> 파일, 스프라이트 표
guid_path = {}
for meta in glob.glob(os.path.join(ROOT, 'Assets', '**', '*.png.meta'), recursive=True):
    m = re.search(r'^guid: ([0-9a-f]{32})', read(meta), re.M)
    if m: guid_path[m.group(1)] = meta[:-5]


sheet_cache = {}
def sheet(guid):
    """guid 의 PNG 에 대한 {internalID: sprite} 와 PPU."""
    if guid in sheet_cache: return sheet_cache[guid]
    png = guid_path.get(guid)
    if png is None: sheet_cache[guid] = None; return None
    txt = read(png + '.meta')
    ppu = float(re.search(r'spritePixelsToUnits: ([0-9.]+)', txt).group(1)) if 'spritePixelsToUnits' in txt else 100.0
    sprites = {}
    for blk in re.split(r'\n    - serializedVersion: 2\n', txt.split('spriteSheet:', 1)[1].split('spritePackingTag', 1)[0])[1:]:
        g = lambda k: re.search(k, blk)
        name = g(r'name: (\S+)').group(1)
        x, y, w, h = (float(g(r'\n        %s: ([-0-9.]+)' % k).group(1)) for k in ('x', 'y', 'width', 'height'))
        pv = g(r'pivot: \{x: ([-0-9.e]+), y: ([-0-9.e]+)\}')
        iid = g(r'internalID: (-?\d+)').group(1)
        sprites[iid] = dict(name=name, x=x, y=y, w=w, h=h, px=float(pv.group(1)), py=float(pv.group(2)), alignment=g(r'alignment: (\d+)').group(1))
    if not sprites:
        # 한 장짜리 스프라이트 (spriteMode 1): 파일 전체, internalID 는 nameFileIdTable 이 아니라 21300000
        im = Image.open(png)
        sprites['21300000'] = dict(name=os.path.splitext(os.path.basename(png))[0], x=0, y=0, w=im.width, h=im.height, px=0.5, py=0.5, alignment='0')
    sheet_cache[guid] = dict(png=png, ppu=ppu, sprites=sprites, image=Image.open(png).convert('RGBA'))
    return sheet_cache[guid]


def crop(sh, sp):
    im = sh['image']
    top = im.height - sp['y'] - sp['h']
    return im.crop((int(sp['x']), int(top), int(sp['x'] + sp['w']), int(top + sp['h'])))


def clip(path):
    txt = read(path)
    sr = float(re.search(r'm_SampleRate: ([0-9.]+)', txt).group(1))
    loop = re.search(r'm_LoopTime: (\d)', txt)
    stop = re.search(r'm_StopTime: ([0-9.e-]+)', txt)
    keys = []
    pp = txt.split('m_PPtrCurves:', 1)[1].split('m_SampleRate', 1)[0] if 'm_PPtrCurves:' in txt else ''
    for t, fid, guid in re.findall(r'- time: ([0-9.e-]+)\n\s+value: \{fileID: (-?\d+), guid: ([0-9a-f]{32})', pp):
        keys.append((float(t), fid, guid))
    return dict(sample_rate=sr, loop=loop is not None and loop.group(1) == '1', length=float(stop.group(1)) if stop else 0.0, keys=keys)


try:
    FONT = ImageFont.truetype('C:/Windows/Fonts/malgun.ttf', 13)
except Exception:
    FONT = ImageFont.load_default()


def label(d, xy, s, fill=(230, 230, 230)):
    d.text(xy, s, font=FONT, fill=fill)


# ---------------------------------------------------------------- 캐릭터 목록 (Data/Art/Art_<id>.asset)
chars = []
for a in sorted(glob.glob(os.path.join(GAME, 'Data', 'Art', 'Art_*.asset'))):
    t = read(a)
    cid = re.search(r'\n  id: (\S+)', t).group(1)
    dn = re.search(r'displayName: "?(.*?)"?\n', t).group(1)
    try: dn = dn.encode('latin-1').decode('unicode_escape')
    except Exception: pass
    h = re.search(r'\n  height: ([0-9.]+)', t)
    chars.append(dict(id=cid, name=dn, height=float(h.group(1)) if h else 0, faces_right=re.search(r'facesRight: (\d)', t).group(1) == '1'))

if os.path.isdir(OUT):
    for d in os.listdir(OUT):
        p = os.path.join(OUT, d)
        if os.path.isdir(p): shutil.rmtree(p)
os.makedirs(OUT, exist_ok=True)

rows = []
index = []
for c in chars:
    cid = c['id']
    cdir = os.path.join(OUT, cid)
    os.makedirs(cdir, exist_ok=True)
    # 스탠딩(대화 초상) 일러스트
    portraits = sorted(glob.glob(os.path.join(GAME, 'Art', 'Portraits', cid + '_*.png')))
    if cid == 'researcher': portraits = [p for p in portraits if not os.path.basename(p).startswith('researcher2')]
    if portraits:
        os.makedirs(os.path.join(cdir, 'portraits'), exist_ok=True)
    for p in portraits:
        dst = os.path.join(cdir, 'portraits', os.path.basename(p))
        shutil.copyfile(p, dst)
        im = Image.open(p)
        g = re.search(r'^guid: (\S+)', read(p + '.meta'), re.M).group(1)
        rows.append([cid, c['name'], 'portrait', os.path.splitext(os.path.basename(p))[0].split('_', 1)[1], '', '', '', os.path.relpath(p, ROOT).replace('\\', '/'), g, '',
                     '0,0,%d,%d' % im.size, '', '', '', '', '', os.path.relpath(dst, ROOT).replace('\\', '/')])
    # 픽셀 애니메이션
    states = []
    for anim in sorted(glob.glob(os.path.join(GAME, 'Art', 'Generated', 'Anim', cid, cid + '_*.anim'))):
        st = os.path.basename(anim)[len(cid) + 1:-5]
        cl = clip(anim)
        frames = []
        for i, (t, fid, guid) in enumerate(cl['keys']):
            sh = sheet(guid)
            if sh is None or fid not in sh['sprites']:
                rows.append([cid, c['name'], 'frame', st, i, '%.4f' % t, '', '(없는 스프라이트 guid %s fileID %s)' % (guid, fid), guid, '', '', '', '', '', '', '', ''])
                continue
            sp = sh['sprites'][fid]
            img = crop(sh, sp)
            fdir = os.path.join(cdir, 'frames', st)
            os.makedirs(fdir, exist_ok=True)
            dst = os.path.join(fdir, '%s_%02d.png' % (st, i))
            img.save(dst)
            nxt = cl['keys'][i + 1][0] if i + 1 < len(cl['keys']) else max(cl['length'], t + 1.0 / max(1, cl['sample_rate']))
            frames.append((img, t, nxt - t, sp))
            rows.append([cid, c['name'], 'frame', st, i, '%.4f' % t, '%.4f' % (nxt - t), os.path.relpath(sh['png'], ROOT).replace('\\', '/'), guid, sp['name'],
                         '%d,%d,%d,%d' % (sp['x'], sp['y'], sp['w'], sp['h']), '%g,%g' % (sp['px'], sp['py']), '%g' % sh['ppu'], '%g' % cl['sample_rate'],
                         'loop' if cl['loop'] else 'once', '%.4f' % cl['length'], os.path.relpath(dst, ROOT).replace('\\', '/')])
        states.append((st, cl, frames))
    # 접촉 시트
    if states:
        cw = max((f[0].width for s in states for f in s[2]), default=16) * SCALE
        ch = max((f[0].height for s in states for f in s[2]), default=16) * SCALE
        ncol = max((len(s[2]) for s in states), default=1)
        lw = 170
        W = lw + ncol * (cw + 6) + 6
        H = 34 + len(states) * (ch + 22)
        sheet_img = Image.new('RGBA', (W, H), (34, 36, 42, 255))
        d = ImageDraw.Draw(sheet_img)
        label(d, (8, 8), '%s (%s)  상태 %d개  프레임 x%d  (칸 = 실제 스프라이트 사각형, 아래 숫자 = 시작 시간 s)' % (c['name'], cid, len(states), SCALE))
        y = 34
        for st, cl, frames in states:
            label(d, (8, y + 4), st)
            label(d, (8, y + 22), '%gfps %s' % (cl['sample_rate'], '반복' if cl['loop'] else '한 번'), fill=(160, 170, 185))
            x = lw
            for img, t, dur, sp in frames:
                big = img.resize((img.width * SCALE, img.height * SCALE), Image.NEAREST)
                d.rectangle([x - 1, y - 1, x + cw, y + ch], outline=(70, 74, 84))
                sheet_img.alpha_composite(big, (x + (cw - big.width) // 2, y + ch - big.height))
                # 피벗 표시
                pxp = x + (cw - big.width) // 2 + int(sp['px'] * big.width); pyp = y + ch - int(sp['py'] * big.height)
                d.line([pxp - 3, pyp, pxp + 3, pyp], fill=(255, 90, 90)); d.line([pxp, pyp - 3, pxp, pyp + 3], fill=(255, 90, 90))
                label(d, (x + 2, y + ch + 3), '%.2f' % t, fill=(150, 160, 175))
                x += cw + 6
            y += ch + 22
        sheet_img.convert('RGB').save(os.path.join(cdir, '%s_contact_sheet.png' % cid))
    # 초상 접촉 시트
    if portraits:
        ims = [Image.open(p).convert('RGBA') for p in portraits]
        th = 220
        tiles = [im.resize((max(1, int(im.width * th / im.height)), th), Image.LANCZOS) for im in ims]
        W = sum(t.width + 10 for t in tiles) + 10
        ps = Image.new('RGBA', (W, th + 46), (34, 36, 42, 255))
        d = ImageDraw.Draw(ps)
        x = 10
        for t, p, im in zip(tiles, portraits, ims):
            ps.alpha_composite(t, (x, 10))
            label(d, (x, th + 14), '%s %dx%d' % (os.path.splitext(os.path.basename(p))[0].split('_', 1)[1], im.width, im.height))
            x += t.width + 10
        ps.convert('RGB').save(os.path.join(cdir, '%s_portraits.png' % cid))
    index.append(dict(c, states=[(s[0], len(s[2]), s[1]['sample_rate'], s[1]['loop']) for s in states], portraits=[os.path.basename(p) for p in portraits],
                      sheets=sorted(set(os.path.relpath(sheet(k[2])['png'], ROOT).replace('\\', '/') for s in states for k in s[1]['keys'] if sheet(k[2])))))

with open(os.path.join(OUT, 'Character_Asset_Manifest.csv'), 'w', encoding='utf-8-sig', newline='') as f:
    w = csv.writer(f)
    w.writerow(['character_id', 'name', 'kind', 'state_or_emotion', 'frame', 'time_s', 'duration_s', 'source_file', 'source_guid', 'sprite_name',
                'rect_xywh_px (Unity 왼쪽 아래 기준)', 'pivot_xy (0~1)', 'pixels_per_unit', 'clip_fps', 'clip_wrap', 'clip_length_s', 'extracted_file'])
    w.writerows(rows)

import json
json.dump(index, open(os.path.join(OUT, '_index.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print(len(chars), 'characters,', sum(1 for r in rows if r[2] == 'frame' and not r[7].startswith('(')), 'frames,', sum(1 for r in rows if r[2] == 'portrait'), 'portraits,',
      sum(1 for r in rows if r[7].startswith('(')), 'missing')
