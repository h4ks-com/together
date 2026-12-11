import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('mesa_demolicao')
M = tk.mat
c = tk.col('item')
random.seed(43)

# A big farmhouse dining table of madeira de demolição for eight: a thick top of four wide reclaimed planks of
# different tones (peroba, ipê, cumaru), butted with visible gaps, old nail holes and the odd butterfly key across
# a crack; a deep plain apron; four massive square legs.
woods = [M('wood_peroba_reclaimed', '#8A5A36', rough=0.7, paint=0.1, scale=4), M('wood_ipe', '#6E4428', rough=0.65, paint=0.08, scale=4),
         M('wood_cumaru', '#9A6A42', rough=0.65, paint=0.08, scale=4), M('wood_peroba_light', '#A47650', rough=0.7, paint=0.08, scale=4)]
dark = M('wood_peroba_streak', '#5A3420', rough=0.7, paint=0.06)
hole = M('paint_nail_hole', '#2A1A10', rough=0.9, paint=0.04)
key = M('wood_butterfly_key', '#3E2414', rough=0.6, paint=0.05)

L, D, H = 2.0, 0.95, 0.78
T = 0.06
parts = []
PW = D / 4
for k in range(4):
    y0 = -D / 2 + k * PW
    dz = random.uniform(-0.002, 0.002)
    parts.append(W.bevbox('plank', -L / 2 + random.uniform(-0.01, 0.01), y0 + 0.002, H - T + dz, L / 2 + random.uniform(-0.01, 0.01), y0 + PW - 0.002, H + dz, woods[k], bevel=0.006, segs=2))
    sh = [('rect', random.uniform(-0.5, 0.5), random.uniform(-PW / 2 + 0.02, PW / 2 - 0.02), random.uniform(0.4, 1.4), random.uniform(0.002, 0.005), dark) for _ in range(6)]
    sh += [('disc', x, y, 0.004, 0.004, hole) for x in (-0.85, -0.3, 0.3, 0.85) for y in (-PW / 2 + 0.03, PW / 2 - 0.03)]
    parts.append(W.flat('grain', (0, y0 + PW / 2, H + dz + 0.0005), (1, 0, 0), (0, 1, 0), sh, c))
# butterfly keys across a crack in the second plank
for x in (0.2, 0.45):
    parts.append(W.slab('butterfly', [(-0.03, -0.02), (0.0, -0.008), (0.03, -0.02), (0.03, 0.02), (0.0, 0.008), (-0.03, 0.02)], (x, -D / 2 + PW * 1.5, H + 0.0012), (1, 0, 0), (0, 1, 0), 0.0012, key, bev=0.0))
    parts.append(W.flat('crack', (x + 0.12, -D / 2 + PW * 1.5, H + 0.0006), (1, 0, 0), (0, 1, 0), [('rect', 0, 0, 0.3, 0.003, hole)], c))
for s in (-1, 1):
    parts.append(W.bevbox('apron', -L / 2 + 0.12, s * (D / 2 - 0.08) - 0.015, H - T - 0.12, L / 2 - 0.12, s * (D / 2 - 0.08) + 0.015, H - T, woods[0], bevel=0.004, segs=1))
    parts.append(W.bevbox('apron', s * (L / 2 - 0.12) - 0.015, -D / 2 + 0.08, H - T - 0.12, s * (L / 2 - 0.12) + 0.015, D / 2 - 0.08, H - T, woods[0], bevel=0.004, segs=1))
    for sy in (-1, 1):
        parts.append(W.bevbox('leg', s * (L / 2 - 0.12) - 0.05, sy * (D / 2 - 0.08) - 0.05, 0.0, s * (L / 2 - 0.12) + 0.05, sy * (D / 2 - 0.08) + 0.05, H - T, woods[1], bevel=0.008, segs=2))
K.inside('top', (-L / 2 + 0.05, -D / 2 + 0.05, H + 0.003), (L / 2 - 0.05, D / 2 - 0.05, H + 0.4))
tk.join(parts, 'mesa_demolicao')
K.finish()
