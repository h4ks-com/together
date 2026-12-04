import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cat_kit as K
import _plantkit as P
tk = K.start('flowers_tulips')
M = tk.mat
c = tk.col('item')
glass = M('glass_clear', '#E4F4F2', rough=0.05, paint=0.0)
leafm = M('plant_tulip_leaf', '#6BB577', rough=0.5, paint=0.06, scale=4)
stemm = M('plant_tulip_stem', '#5A9A5F', rough=0.5, paint=0.04)
cols = [M('paint_tulip_%d' % i, h, rough=0.5, paint=0.06, scale=5) for i, h in enumerate(['#F78FA7', '#FFD36E', '#FF7B7B', '#FFB3D1', '#C9A6F2'])]
rnd = P.rnd(31)

parts = []
parts.append(tk.lathe('vase', [(0.0, 0.0), (0.05, 0.0), (0.07, 0.04), (0.075, 0.12), (0.068, 0.18), (0.06, 0.2), (0.0, 0.2)],
                      (0, 0, 0), glass, c, segs=36))
parts.append(tk.lathe('water', [(0.0, 0.01), (0.068, 0.01), (0.07, 0.1), (0.0, 0.1)], (0, 0, 0), glass, c, segs=36, resample=0))
for k in range(9):
    a = k * 2 * math.pi / 9 + rnd.uniform(-0.2, 0.2)
    cx, cy = math.cos(a), math.sin(a)
    r = rnd.uniform(0.0, 0.02)
    bx, by = cx * r, cy * r
    head = (bx + cx * 0.03, by + cy * 0.03, rnd.uniform(0.33, 0.4))
    parts.append(P.stem(c, [(bx, by, 0.03), (bx + cx * 0.01, by + cy * 0.01, 0.2), head], 0.0035, 0.0028, stemm, 'tstem', segs=5))
    # tulip cup: three petals that curl open toward the top, cut as a pleated cup
    hz = head[2]
    parts.append(tk.lathe('tulip', [(0.0, 0.0), (0.022, 0.0), (0.03, 0.03), (0.034, 0.06), (0.031, 0.085), (0.02, 0.1), (0.0, 0.09)],
                          (head[0], head[1], hz - 0.04), cols[k % len(cols)], c, segs=30, pleats=(3, 0.1), resample=4))
    for j, sgn in enumerate((1, -1)):
        parts.append(P.leaf(c, (bx + cx * 0.005, by + cy * 0.005, 0.03 + 0.01 * j),
                            (cx * 0.5 - cy * 0.5 * sgn, cy * 0.5 + cx * 0.5 * sgn, 0.9), 0.17, 0.035, leafm, droop=0.05, fold=0.25, cols=4, rows=6, name='tleaf'))
M_obj = P.gather('flowers_tulips')
K.finish()
