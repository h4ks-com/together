import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('oratorio')
M = tk.mat
c = tk.col('item')

# A Minas Gerais oratório: a little painted wooden home altar like a tiny church front, a scalloped baroque
# pediment with a cross on top, two doors that open to show the niche; painted outside in faded blue-green with
# red and gold flowers and borders; inside, a painted sky-blue niche with gold stars, a small carved Nossa Senhora
# (blue mantle, gold crown) on a cloud-and-cherub base, two little candlesticks and paper flowers.
wood = M('paint_oratorio_green', '#4E7E78', rough=0.6, paint=0.08, scale=5)
red = M('paint_oratorio_red', '#A8302A', rough=0.6, paint=0.05)
gold = M('paint_gilt', '#D7A944', rough=0.35, paint=0.05)
cream = M('paint_oratorio_cream', '#E9DFC6', rough=0.6, paint=0.05)
sky = M('paint_niche_sky', '#7AA4C8', rough=0.6, paint=0.05)
mantle = M('paint_mantle_blue', '#2A4E8E', rough=0.5, paint=0.04)
robe = M('paint_robe_white', '#EDE6DA', rough=0.5, paint=0.04)
skin = M('paint_saint_skin', '#E3B898', rough=0.5, paint=0.04)
cloud = M('paint_cloud_white', '#F1EFEA', rough=0.6, paint=0.04)
pink = M('paint_paper_flower_pink', '#E07A9E', rough=0.7, paint=0.03)
yel = M('paint_paper_flower_yellow', '#F0C94A', rough=0.7, paint=0.03)
wax = M('paint_candle_wax', '#F4EBD6', rough=0.6, paint=0.03)

Wd, D, H = 0.34, 0.16, 0.42
F = ((1, 0, 0), (0, 0, 1))
parts = [W.bevbox('base', -Wd / 2 - 0.02, -D / 2 - 0.02, 0.0, Wd / 2 + 0.02, D / 2, 0.04, wood, bevel=0.005, segs=2)]
for s in (-1, 1):
    parts.append(W.bevbox('side', s * Wd / 2 - 0.012, -D / 2, 0.04, s * Wd / 2 + 0.012, D / 2, H, wood, bevel=0.003, segs=1))
parts.append(W.bevbox('back', -Wd / 2, D / 2 - 0.012, 0.04, Wd / 2, D / 2, H, wood, bevel=0.002, segs=1))
parts.append(W.bevbox('top', -Wd / 2 - 0.02, -D / 2 - 0.015, H, Wd / 2 + 0.02, D / 2, H + 0.025, wood, bevel=0.004, segs=1))
# pediment: a scalloped board with volutes and a cross
ped = [(-Wd / 2 - 0.01, 0.0), (Wd / 2 + 0.01, 0.0), (Wd / 2 + 0.01, 0.02), (0.13, 0.05), (0.1, 0.04), (0.07, 0.08), (0.03, 0.1), (0.0, 0.12), (-0.03, 0.1), (-0.07, 0.08), (-0.1, 0.04), (-0.13, 0.05), (-Wd / 2 - 0.01, 0.02)]
parts.append(W.slab('pediment', ped, (0, -D / 2 - 0.005, H + 0.025), F[0], F[1], 0.02, wood, bev=0.003))
parts.append(W.flat('ped_paint', (0, -D / 2 - 0.0055, H + 0.025), F[0], F[1], [('disc', 0, 0.055, 0.03, 0.03, cream), ('disc', 0, 0.055, 0.02, 0.02, red)] + W.flower_flat(-0.09, 0.025, 0.012, red, gold, n=5) + W.flower_flat(0.09, 0.025, 0.012, red, gold, n=5) + [('rect', 0, 0.006, Wd + 0.01, 0.004, gold)], c))
for s in (-1, 1):
    parts.append(tk.arc('volute', (s * 0.115, -D / 2 - 0.01, H + 0.06), 0.014, 0, 300, 0.004, gold, c, plane='xz', steps=12, segs=5))
parts.append(W.bevbox('cross_v', -0.005, -D / 2 + 0.0, H + 0.14, 0.005, -D / 2 + 0.01, H + 0.2, gold, bevel=0.001, segs=1))
parts.append(W.bevbox('cross_h', -0.02, -D / 2 + 0.0, H + 0.172, 0.02, -D / 2 + 0.01, H + 0.182, gold, bevel=0.001, segs=1))
# the niche: painted sky with stars
sh = [('rect', 0, 0, Wd - 0.024, H - 0.04, sky)]
import random
random.seed(5)
for k in range(18):
    sh.append(('disc', random.uniform(-0.14, 0.14), random.uniform(-0.17, 0.17), 0.004, 0.004, gold))
parts.append(W.flat('niche', (0, D / 2 - 0.0122, 0.04 + (H - 0.04) / 2), (1, 0, 0), (0, 0, 1), sh, c))
# Nossa Senhora on her cloud base
SX, SY = 0.0, 0.02
parts.append(tk.lathe('cloud_base', [(0.0, 0.0), (0.05, 0.0), (0.055, 0.02), (0.04, 0.04), (0.0, 0.04)], (SX, SY, 0.04), cloud, c, segs=14, resample=3, pleats=(5, 0.12)))
for k in range(3):
    a = math.radians(-90 + (k - 1) * 50)
    parts.append(tk.blob('cherub', (SX + math.cos(a) * 0.045, SY + math.sin(a) * 0.045, 0.065), (0.011, 0.011, 0.011), skin, c, segs=8, rings=6))
parts.append(tk.lathe('robe', [(0.0, 0.0), (0.04, 0.0), (0.035, 0.08), (0.025, 0.15), (0.018, 0.18), (0.0, 0.18)], (SX, SY, 0.08), robe, c, segs=18, resample=3))
parts.append(tk.lathe('mantle', [(0.0, 0.03), (0.046, 0.0), (0.04, 0.08), (0.03, 0.15), (0.022, 0.2), (0.0, 0.21)], (SX, SY + 0.006, 0.08), mantle, c, segs=18, resample=3))
parts.append(W.flat('mantle_open', (SX, SY - 0.035, 0.15), F[0], F[1], [('disc', 0, -0.02, 0.022, 0.07, robe)], c))
parts.append(tk.blob('head', (SX, SY - 0.004, 0.3), (0.017, 0.017, 0.021), skin, c, segs=12, rings=8))
parts.append(tk.lathe('crown', [(0.012, 0.0), (0.016, 0.0), (0.018, 0.018), (0.014, 0.022), (0.012, 0.0)], (SX, SY - 0.002, 0.315), gold, c, segs=12, resample=0, closed=True))
parts.append(tk.arc('halo', (SX, SY + 0.012, 0.31), 0.035, 0, 360, 0.0025, gold, c, plane='xz', steps=24, segs=4))
for s in (-1, 1):
    parts.append(tk.blob('hands', (SX + s * 0.006, SY - 0.03, 0.22), (0.008, 0.008, 0.012), skin, c, segs=8, rings=5))
# candlesticks and paper flowers
for s in (-1, 1):
    x = s * 0.12
    parts.append(tk.lathe('candlestick', [(0.0, 0.0), (0.018, 0.0), (0.008, 0.02), (0.006, 0.06), (0.012, 0.065), (0.0, 0.065)], (x, -0.02, 0.04), gold, c, segs=12, resample=2))
    parts.append(tk.lathe('candle', [(0.0, 0.0), (0.006, 0.0), (0.006, 0.05), (0.0, 0.052)], (x, -0.02, 0.105), wax, c, segs=10, resample=0))
    for k in range(3):
        parts.append(tk.rod('stem', (x, 0.04, 0.04), (x + s * 0.01 * k, 0.04, 0.12 + 0.02 * k), 0.0015, M('plant_leaf', '#4F8A35', rough=0.55), c, segs=4))
        parts.append(tk.blob('paper_flower', (x + s * 0.01 * k, 0.04, 0.125 + 0.02 * k), (0.012, 0.012, 0.008), pink if k % 2 else yel, c, segs=10, rings=5))
# doors, painted on the outside with a border and a flower, the inside with a cross; they swing out
for s in (-1, 1):
    x0, x1 = (-Wd / 2 + 0.012, 0.0) if s < 0 else (0.0, Wd / 2 - 0.012)
    d = [W.bevbox('door', x0, -D / 2 - 0.012, 0.042, x1, -D / 2, H - 0.002, wood, bevel=0.002, segs=1)]
    cx = (x0 + x1) / 2
    d.append(W.flat('door_paint', (cx, -D / 2 - 0.0123, (0.042 + H) / 2), F[0], F[1], [('rect', 0, 0, (x1 - x0) - 0.02, H - 0.07, red), ('rect', 0, 0, (x1 - x0) - 0.03, H - 0.08, wood)] + W.flower_flat(0, 0.05, 0.025, red, gold, n=6) + W.flower_flat(0, -0.08, 0.018, cream, gold, n=5), c))
    d.append(tk.blob('knob', (x1 - 0.012 if s < 0 else x0 + 0.012, -D / 2 - 0.016, 0.22), (0.005, 0.005, 0.005), gold, c, segs=8, rings=5))
    K.part('door_%s' % ('left' if s < 0 else 'right'), d, kind='door', hinge=(x0 if s < 0 else x1, -D / 2 - 0.006, 0.0), angle=150)
tk.join(parts, 'oratorio')
K.finish()
