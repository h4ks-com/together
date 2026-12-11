import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('fitas_bonfim')
M = tk.mat
c = tk.col('item')
random.seed(37)

# Fitas do Senhor do Bonfim: dozens of the narrow satin wish ribbons from Salvador, each tied round a turned
# wooden rail with a knot (three knots, three wishes), their tails hanging down at different lengths and gently
# twisting, in all the classic colours; the rail is fixed to the wall by two brackets. Each ribbon has the words
# printed along it in a slightly lighter tone.
wood = M('wood_rail', '#8A5A34', rough=0.5, paint=0.05, scale=4)
cols = ['#E03030', '#F2C230', '#2F6FD0', '#2E9A4A', '#F27A2A', '#8A3AB0', '#F4F2EC', '#E04A8A', '#4AB8D8', '#1E1E1E', '#7AC04A', '#D02828']
mats = [M('fabric_satin_%d' % i, h, rough=0.3, paint=0.04, scale=8) for i, h in enumerate(cols)]
print_m = M('paint_ribbon_print', '#F4ECD8', rough=0.4, paint=0.02)

L = 0.8
RZ = 0.5
parts = [tk.lathe('rail', [(0.0, 0.0), (0.012, 0.0), (0.016, 0.02), (0.012, 0.04), (0.012, L - 0.04), (0.016, L - 0.02), (0.012, L), (0.0, L)], (-L / 2, 0.035, RZ), wood, c, segs=12, axis='x', resample=2)]
for s in (-1, 1):
    parts.append(W.bevbox('bracket', s * (L / 2 - 0.05) - 0.012, 0.035, RZ - 0.03, s * (L / 2 - 0.05) + 0.012, 0.06, RZ + 0.012, wood, bevel=0.003, segs=1))
    parts.append(W.bevbox('bracket_plate', s * (L / 2 - 0.05) - 0.025, 0.056, RZ - 0.05, s * (L / 2 - 0.05) + 0.025, 0.06, RZ + 0.03, wood, bevel=0.003, segs=1))
n = 44
for k in range(n):
    x = -L / 2 + 0.06 + k * (L - 0.12) / (n - 1) + random.uniform(-0.003, 0.003)
    m = mats[k % len(mats)]
    parts.append(tk.arc('loop', (x, 0.035, RZ), 0.015, 0, 360, 0.0012, m, c, plane='yz', steps=12, segs=3))
    parts.append(tk.blob('knot', (x, 0.035 - 0.012, RZ - 0.016), (0.005, 0.004, 0.005), m, c, segs=6, rings=4))
    for t in range(2):
        drop = random.uniform(0.18, 0.46)
        tw = random.uniform(-1, 1)
        pts = [(x + 0.003 * t, 0.025, RZ - 0.02)]
        for j in range(1, 7):
            u = j / 6
            pts.append((x + 0.004 * t + 0.01 * math.sin(u * 3 + tw) * u, 0.025 - 0.004 * u + 0.006 * math.sin(u * 5 + tw), RZ - 0.02 - drop * u))
        rib = K.sweep('ribbon', pts, [0.0065] * len(pts), [0.0004] * len(pts), m, c, n=4, resample=2)
        parts.append(rib)
tk.join(parts, 'fitas_bonfim')
K.finish()
