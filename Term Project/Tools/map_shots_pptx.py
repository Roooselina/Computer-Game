# -*- coding: utf-8 -*-
"""
2026-11-27 5차 8번: Output/MapShots 의 편집용 스크린샷으로 맵 한 장씩 슬라이드를 만든다 (MapShots.pptx).
슬라이드 메모에 맵 경계, 픽셀과 월드 좌표 변환, 게임 모습 그림 파일 이름을 적는다.
사용: python Tools/map_shots_pptx.py   (python-pptx 필요)
"""
import json, os
from pptx import Presentation
from pptx.util import Emu, Pt
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SHOTS = os.path.join(ROOT, 'Output', 'MapShots')
SLIDE_W, SLIDE_H = Emu(12192000), Emu(6858000)   # 16:9
TITLE_H = Emu(480000)


def main():
    idx = os.path.join(SHOTS, 'INDEX.md')
    order = []
    if os.path.exists(idx):
        for line in open(idx, encoding='utf-8'):
            if line.startswith('| ') and not line.startswith('| 맵') and not line.startswith('|---'):
                order.append(line.split('|')[1].strip())
    prs = Presentation()
    prs.slide_width, prs.slide_height = SLIDE_W, SLIDE_H
    blank = prs.slide_layouts[6]
    n = 0
    for mid in order:
        p = os.path.join(SHOTS, mid + '.json')
        if not os.path.exists(p):
            continue
        shot = json.load(open(p, encoding='utf-8'))
        img = os.path.join(SHOTS, shot['editImage'])
        if not os.path.exists(img):
            continue
        s = prs.slides.add_slide(blank)
        tb = s.shapes.add_textbox(Emu(150000), Emu(40000), SLIDE_W - Emu(300000), TITLE_H)
        tb.text_frame.text = '%s  %s   (%g x %g 유닛, 1칸 = 1유닛, 노란 눈금 5유닛마다, 빨간 선 = 맵 경계)' % (shot['map'], shot['title'], shot['boundsW'], shot['boundsH'])
        tb.text_frame.paragraphs[0].runs[0].font.size = Pt(16)
        w, h = Image.open(img).size
        aw, ah = SLIDE_W - Emu(200000), SLIDE_H - TITLE_H - Emu(150000)
        k = min(aw / w, ah / h)
        pw, ph = int(w * k), int(h * k)
        s.shapes.add_picture(img, int((SLIDE_W - pw) / 2), int(TITLE_H + Emu(60000)), pw, ph)
        s.notes_slide.notes_text_frame.text = (
            '맵 %s (%s)\n경계: x %g~%g, y %g~%g\n그림 %d x %d 픽셀, 유닛당 %g 픽셀, 왼쪽 위 픽셀의 월드 좌표 (%g, %g)\n'
            '월드 x = %g + 픽셀x / %g, 월드 y = %g - 픽셀y / %g\n게임 모습: %s\n오브젝트 목록: %s.json\n만드는 곳: %s'
            % (shot['map'], shot['title'], shot['boundsX'], shot['boundsX'] + shot['boundsW'], shot['boundsY'], shot['boundsY'] + shot['boundsH'],
               shot['imageW'], shot['imageH'], shot['pixelsPerUnit'], shot['originWorldX'], shot['originWorldY'],
               shot['originWorldX'], shot['pixelsPerUnit'], shot['originWorldY'], shot['pixelsPerUnit'], shot['gameImage'], shot['map'], shot.get('roomSource', '')))
        n += 1
    out = os.path.join(SHOTS, 'MapShots.pptx')
    prs.save(out)
    print('slides', n, '->', os.path.relpath(out, ROOT))


if __name__ == '__main__':
    main()
