# -*- coding: utf-8 -*-
"""
2026-11-28 7차 5번: 보스 AI v2 학습 곡선 그림.
입력: Output/BOSS_AI_TRAIN/<보스>_s<시드>.csv (EsTrainer 가 쓰는 세대별 기록)
출력: Output/BOSS_AI_TRAIN/<보스>_curve.png (검증 적합도, 숙련자 승률과 목표 구간, 유휴 비율과 연계 비율; 시드별 선)
사용: python Tools/plot_boss_train.py [폴더]
"""
import csv, glob, os, sys
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib import font_manager

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DIR = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, 'Output', 'BOSS_AI_TRAIN')
for f in (r'C:\Windows\Fonts\malgun.ttf',):
    if os.path.exists(f):
        font_manager.fontManager.addfont(f)
        plt.rcParams['font.family'] = font_manager.FontProperties(fname=f).get_name()
plt.rcParams['axes.unicode_minus'] = False
SERIES = ['#2a78d6', '#eb6834', '#1baf7a']   # 범주 색 고정 순서 (시드 1, 2, 3)
INK, MUTED, GRID = '#1f1f1e', '#6b6a63', '#e4e3dd'
NAMES = {'meilin': '메이린', 'lacrimosa': '라크리모사', 'aurelius1': '아우렐리우스 1단계', 'aurelius2': '아우렐리우스 2단계', 'aurelius3': '아우렐리우스 3단계', 'security': '보안 프로그램'}


def load(path):
    rows = list(csv.DictReader(open(path, encoding='utf-8')))
    return {k: [float(r[k]) for r in rows] for k in rows[0].keys()} if rows else None


def style(ax, title, ylab):
    ax.set_title(title, loc='left', fontsize=10, color=INK)
    ax.set_ylabel(ylab, fontsize=9, color=MUTED)
    ax.grid(True, color=GRID, linewidth=0.8)
    for s in ('top', 'right'): ax.spines[s].set_visible(False)
    for s in ('left', 'bottom'): ax.spines[s].set_color(GRID)
    ax.tick_params(colors=MUTED, labelsize=8)


def main():
    bosses = sorted({os.path.basename(p).split('_s')[0] for p in glob.glob(os.path.join(DIR, '*_s*.csv'))})
    for b in bosses:
        files = sorted(glob.glob(os.path.join(DIR, b + '_s*.csv')))
        data = [(os.path.basename(f)[len(b) + 2:-4], load(f)) for f in files]
        data = [(s, d) for s, d in data if d]
        if not data: continue
        fig, axes = plt.subplots(4, 1, figsize=(8, 10), sharex=True)
        fig.patch.set_facecolor('white')
        for i, (seed, d) in enumerate(data):
            c = SERIES[i % len(SERIES)]; g = d['generation']
            axes[0].plot(g, d['val_fitness'], color=c, linewidth=2, label='시드 ' + seed)
            axes[1].plot(g, d['skilled_win'], color=c, linewidth=2, label='시드 ' + seed)
            axes[2].plot(g, d['idle_ratio'], color=c, linewidth=2, label='시드 ' + seed)
            axes[3].plot(g, d['combo_ratio'], color=c, linewidth=2, label='시드 ' + seed)
        axes[1].axhspan(0.45, 0.75, color='#2a78d6', alpha=0.08, linewidth=0)
        axes[1].text(axes[1].get_xlim()[0], 0.755, ' 목표 구간 0.45 ~ 0.75', fontsize=8, color=MUTED, va='bottom')
        axes[2].axhline(0.25, color=MUTED, linewidth=1, linestyle='--')
        axes[2].text(axes[2].get_xlim()[0], 0.255, ' 합격 기준 0.25 이하', fontsize=8, color=MUTED, va='bottom')
        axes[3].axhline(0.30, color=MUTED, linewidth=1, linestyle='--')
        axes[3].text(axes[3].get_xlim()[0], 0.305, ' 합격 기준 0.30 이상', fontsize=8, color=MUTED, va='bottom')
        style(axes[0], '검증 적합도 (0.5 x 유형 평균 + 0.5 x 유형 최악 - 구간 벌점)', '적합도')
        style(axes[1], '숙련자 승률 (검증 판)', '승률'); axes[1].set_ylim(0, 1)
        style(axes[2], '유휴 비율 (숙련자 검증 판)', '비율'); axes[2].set_ylim(0, 1)
        style(axes[3], '연계 비율 (숙련자 검증 판)', '비율'); axes[3].set_ylim(0, 1.05)
        axes[3].set_xlabel('세대', fontsize=9, color=MUTED)
        axes[0].legend(loc='lower right', fontsize=8, frameon=False)
        fig.suptitle(NAMES.get(b, b) + ' 학습 곡선 (진화 전략, 시뮬레이션)', x=0.02, ha='left', fontsize=12, color=INK)
        fig.tight_layout(rect=(0, 0, 1, 0.97))
        out = os.path.join(DIR, b + '_curve.png')
        fig.savefig(out, dpi=110)
        plt.close(fig)
        print(out)


if __name__ == '__main__':
    main()
