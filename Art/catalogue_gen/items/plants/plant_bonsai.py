import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cat_kit as K
import _plantkit as P
tk = K.start('plant_bonsai')
M = tk.mat
c = tk.col('item')
pot_m = M('ceramic_blue', '#9CC3DE', rough=0.4, paint=0.03)
soil = M('plant_moss', '#6E8A5A', paint=0.08, scale=10)
bark = M('wood_bonsai_bark', '#7A5A44', rough=0.8, paint=0.06, scale=6)
foliage = M('plant_bonsai_green', '#4F9A5C', rough=0.6, paint=0.08, scale=6)
foliage2 = M('plant_bonsai_light', '#7BBE72', rough=0.6, paint=0.08, scale=6)
rnd = P.rnd(4)

p, s, top = P.pot('pot_bonsai', 0, 0, 0.13, 0.1, pot_m, soil, c)
parts = [p, s]
# leaning trunk, tapering, with branches reaching out and up
trunk = [(0.0, 0.0, top - 0.01), (0.02, 0.0, 0.12), (0.06, 0.0, 0.2), (0.1, 0.01, 0.27), (0.12, 0.02, 0.33)]
parts.append(P.stem(c, trunk, 0.03, 0.01, bark, 'trunk', segs=8))
branches = [
    ([(0.03, 0.0, 0.14), (-0.06, 0.02, 0.2), (-0.12, 0.04, 0.26)], 0.012, 0.005),
    ([(0.07, 0.0, 0.2), (0.14, -0.05, 0.24), (0.2, -0.09, 0.29)], 0.011, 0.005),
    ([(0.1, 0.01, 0.27), (0.04, 0.07, 0.34), (-0.01, 0.12, 0.4)], 0.01, 0.004),
    ([(0.12, 0.02, 0.33), (0.2, 0.06, 0.38), (0.25, 0.08, 0.36)], 0.008, 0.0035),
]
for pts, r0, r1 in branches:
    parts.append(P.stem(c, pts, r0, r1, bark, 'branch', segs=6))
# clumps of pads at the branch tips and along the top
tips = [(-0.12, 0.04, 0.26), (0.2, -0.09, 0.29), (-0.01, 0.12, 0.4), (0.25, 0.08, 0.36), (0.12, 0.02, 0.36), (0.0, 0.0, 0.33)]
for i, (x, y, z) in enumerate(tips):
    for j in range(7):
        ox, oy, oz = rnd.uniform(-0.045, 0.045), rnd.uniform(-0.045, 0.045), rnd.uniform(-0.02, 0.03)
        r = rnd.uniform(0.028, 0.04)
        parts.append(tk.blob('pad', (x + ox, y + oy, z + oz + 0.02), (r, r, r * 0.7), foliage if (i + j) % 3 else foliage2, c,
                             segs=10, rings=6))
M_obj = P.gather('plant_bonsai')
K.finish()
