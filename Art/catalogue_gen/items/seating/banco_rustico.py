import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('banco_rustico')
M = tk.mat
c = tk.col('item')
random.seed(41)

# A rustic long bench of madeira de demolição (wood reclaimed from old houses): a single thick plank seat, its
# edges irregular and softened, old nail holes, a filled crack, faded traces of old paint in one corner, the grain
# streaked in peroba browns; two splayed slab legs at the ends, each pinned through the top with a wedged tenon,
# and a stretcher between them.
wood = M('wood_peroba_reclaimed', '#8A5A36', rough=0.7, paint=0.1, scale=4)
wood_dk = M('wood_peroba_streak', '#6A4026', rough=0.7, paint=0.06)
wood_lt = M('wood_peroba_worn', '#A97A50', rough=0.65, paint=0.06)
paint = M('paint_old_blue', '#5E86A0', rough=0.8, paint=0.08)
hole = M('paint_nail_hole', '#2A1A10', rough=0.9, paint=0.04)

L, D, H = 1.8, 0.32, 0.45
T = 0.06
outline = [(-L / 2, -D / 2 + 0.01), (-L / 4, -D / 2), (L / 4, -D / 2 + 0.006), (L / 2, -D / 2 + 0.012), (L / 2 + 0.004, D / 2 - 0.01), (L / 4, D / 2), (-L / 4, D / 2 - 0.005), (-L / 2 - 0.004, D / 2 - 0.012)]
parts = [W.slab('seat', outline, (0, 0, H), (1, 0, 0), (0, 1, 0), T, wood, bev=0.01)]
# slab sets thickness downward when right x up points up: so the seat spans H-T .. H
sh = []
for k in range(14):
    y = random.uniform(-D / 2 + 0.02, D / 2 - 0.02)
    sh.append(('rect', random.uniform(-0.4, 0.4), y, random.uniform(0.3, 1.2), random.uniform(0.002, 0.006), wood_dk if k % 2 else wood_lt))
for k in range(8):
    sh.append(('disc', random.uniform(-0.8, 0.8), random.choice((-1, 1)) * random.uniform(0.07, 0.12), 0.004, 0.004, hole))
sh.append(('rect', 0.3, 0.02, 0.5, 0.004, hole))
sh.append(('disc', -0.78, 0.09, 0.08, 0.05, paint))
sh.append(('disc', -0.7, 0.11, 0.05, 0.03, paint))
parts.append(W.flat('grain', (0, 0, H + 0.0005), (1, 0, 0), (0, 1, 0), sh, c))
for s in (-1, 1):
    x = s * (L / 2 - 0.16)
    leg = [(-0.12, 0.0), (0.12, 0.0), (0.1, H - T), (-0.1, H - T)]
    parts.append(W.slab('leg', [(y, z) for y, z in leg], (x + 0.025, 0, 0), (0, 1, 0), (0, 0, 1), 0.05, wood, bev=0.006))
    parts.append(W.bevbox('tenon', x - 0.022, -0.03, H - 0.002, x + 0.022, 0.03, H + 0.004, wood_dk, bevel=0.002, segs=1))
    parts.append(W.bevbox('wedge', x - 0.022, -0.004, H + 0.004, x + 0.022, 0.004, H + 0.006, wood_lt, bevel=0.001, segs=1))
parts.append(W.bevbox('stretcher', -(L / 2 - 0.16), -0.025, 0.12, L / 2 - 0.16, 0.025, 0.17, wood, bevel=0.006, segs=1))
for k in range(3):
    K.mark('seat_%d' % (k + 1), ((k - 1) * 0.55, 0.0, H))
tk.join(parts, 'banco_rustico')
K.finish()
