# -*- coding: utf-8 -*-
"""
2026-11-30 최종 정리: 사용자 음원(SourceAssets/Sound)을 게임 에셋으로 가져온다.
- 원본은 건드리지 않는다. 게임용 사본을 Assets/Game/Audio/Story/<id>.ogg (WAV 는 OGG Vorbis 로 줄여서) 또는 .mp3 (그대로) 로 만든다.
- 이름표: Tools/sound_ids.json (원래 파일 이름 -> 영문 id, 버스, 기본 음량, 반복 구간). 이 표에 없는 파일은 보고만 한다.
- 결과 목록(길이, 채널, 표본율): Output/Audio/sound_files.csv
사용: python Tools/sound_import.py
"""
import csv, json, os, shutil, sys
import soundfile as sf

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, 'SourceAssets', 'Sound')
DST = os.path.join(ROOT, 'Assets', 'Game', 'Audio', 'Story')
IDS = os.path.join(ROOT, 'Tools', 'sound_ids.json')
OUT = os.path.join(ROOT, 'Output', 'Audio', 'sound_files.csv')


def main():
    ids = json.load(open(IDS, encoding='utf-8'))
    by_name = {e['file']: e for e in ids}
    os.makedirs(DST, exist_ok=True); os.makedirs(os.path.dirname(OUT), exist_ok=True)
    rows = []; unknown = []
    for f in sorted(os.listdir(SRC)):
        p = os.path.join(SRC, f)
        if not os.path.isfile(p): continue
        e = by_name.get(f)
        if e is None: unknown.append(f); continue
        ext = os.path.splitext(f)[1].lower()
        try:
            info = sf.info(p); dur, ch, sr = info.duration, info.channels, info.samplerate
        except Exception:
            dur, ch, sr = -1, -1, -1
        if ext == '.wav':
            out = os.path.join(DST, e['id'] + '.ogg')
            if not os.path.exists(out) or os.path.getmtime(out) < os.path.getmtime(p):
                # 긴 파일을 한 번에 쓰면 libsndfile 의 Vorbis 인코더가 죽는다: 따로 프로세스에서 작은 조각(4096)으로 쓴다 (32768 조각은 긴 곡에서 헤더만 남았다). 실패하면 WAV 그대로 복사
                import subprocess
                code = chr(10).join([
                    "import soundfile as sf,sys",
                    "i=sf.info(sys.argv[1])",
                    "with sf.SoundFile(sys.argv[2],'w',i.samplerate,i.channels,format='OGG',subtype='VORBIS') as f:",
                    "    for b in sf.blocks(sys.argv[1],blocksize=4096,always_2d=True,dtype='float32'): f.write(b)",
                ])
                r = subprocess.run([sys.executable, '-c', code, p, out])
                if r.returncode != 0 or not os.path.exists(out) or os.path.getsize(out) < max(1000, dur * 4000):   # 헤더만 쓰고 끝난 파일(약 4KB)도 실패로 본다
                    if os.path.exists(out): os.remove(out)
                    out = os.path.join(DST, e['id'] + '.wav'); shutil.copyfile(p, out); print('  OGG 실패, WAV 복사:', f)
        else:
            out = os.path.join(DST, e['id'] + ext)
            if not os.path.exists(out) or os.path.getmtime(out) < os.path.getmtime(p):
                shutil.copyfile(p, out)
        rows.append([e['id'], f, os.path.basename(out), e.get('bus', 'Sfx'), '%.3f' % dur, ch, sr, os.path.getsize(p), os.path.getsize(out)])
        print(e['id'], '%.2fs' % dur, os.path.getsize(out) // 1024, 'KB')
    with open(OUT, 'w', encoding='utf-8-sig', newline='') as fo:
        w = csv.writer(fo); w.writerow(['id', 'source_file', 'asset_file', 'bus', 'seconds', 'channels', 'sample_rate', 'source_bytes', 'asset_bytes']); w.writerows(rows)
    missing = [e for e in ids if not os.path.exists(os.path.join(SRC, e['file']))]
    print('imported', len(rows), 'unknown files', unknown, 'ids without file', [m['file'] for m in missing])


if __name__ == '__main__':
    main()
