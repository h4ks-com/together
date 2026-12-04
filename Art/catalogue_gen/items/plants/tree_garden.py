import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cat_kit as K
import _plantkit as P
tk = K.start('tree_garden')
M = tk.mat
c = tk.col('item')
bark = M('wood_cherry_bark', '#7D5A4E', rough=0.85, paint=0.07, scale=6)
blossom = M('paint_blossom_pink', '#FFC4D6', rough=0.7, paint=0.05, scale=6)
blossom2 = M('paint_blossom_white', '#FFF0F5', rough=0.7, paint=0.04, scale=6)
blossom3 = M('paint_blossom_rose', '#F7A8C4', rough=0.7, paint=0.05, scale=6)
soil = M('plant_grass_soil', '#7DAA6A', paint=0.08, scale=10)
rnd = P.rnd(51)

parts = []
parts.append(tk.lathe('mound', [(0.0, 0.0), (0.45, 0.0), (0.5, 0.02), (0.36, 0.06), (0.0, 0.07)], (0, 0, 0), soil, c, segs=40))
# trunk: tapers from a flared root to a fork, then the main limbs
trunk = [(0.0, 0.0, 0.0), (0.01, 0.0, 0.4), (0.03, 0.02, 0.9), (0.06, 0.0, 1.25), (0.05, -0.02, 1.6)]
parts.append(P.stem(c, trunk, 0.11, 0.06, bark, 'trunk', segs=10))
limbs = [
    ([(0.05, -0.02, 1.2), (0.25, -0.2, 1.5), (0.5, -0.42, 1.95)], 0.05, 0.02),
    ([(0.05, -0.02, 1.2), (-0.2, 0.15, 1.6), (-0.45, 0.35, 2.05)], 0.05, 0.02),
    ([(0.05, -0.02, 1.4), (0.2, 0.3, 1.8), (0.25, 0.55, 2.3)], 0.045, 0.018),
    ([(0.05, -0.02, 1.4), (-0.25, -0.25, 1.85), (-0.55, -0.1, 2.35)], 0.045, 0.018),
    ([(0.05, -0.02, 1.6), (0.0, -0.1, 2.1), (0.1, 0.0, 2.7)], 0.035, 0.015),
    ([(0.05, -0.02, 1.6), (-0.1, 0.1, 2.2), (-0.2, 0.25, 2.8)], 0.035, 0.015),
]
for pts, r0, r1 in limbs:
    parts.append(P.stem(c, pts, r0, r1, bark, 'limb', segs=7))
    # twigs off each limb
    for t in range(2):
        q = pts[1 + t]
        dx, dy = rnd.uniform(-0.2, 0.2), rnd.uniform(-0.2, 0.2)
        parts.append(P.stem(c, [q, (q[0] + dx * 0.5, q[1] + dy * 0.5, q[2] + 0.12), (q[0] + dx, q[1] + dy, q[2] + 0.25)],
                            0.02, 0.008, bark, 'twig', segs=5))
# the blossom canopy: clusters of soft pink and white puffs in a loose crown
centres = [(0.1, 0.0, 2.3), (-0.4, 0.1, 2.2), (0.45, -0.1, 2.3), (0.0, 0.4, 2.4), (-0.2, -0.45, 2.1), (0.2, 0.0, 2.9)]
for i in range(150):
    cx, cy, cz = centres[i % len(centres)]
    ox, oy, oz = rnd.uniform(-0.3, 0.3), rnd.uniform(-0.3, 0.3), rnd.uniform(-0.2, 0.25)
    r = rnd.uniform(0.11, 0.2)
    m = [blossom, blossom2, blossom3][i % 3]
    parts.append(tk.blob('blossom', (cx + ox, cy + oy, cz + oz), (r, r, r * 0.75), m, c, segs=8, rings=5))
M_obj = P.gather('tree_garden')
K.finish()
