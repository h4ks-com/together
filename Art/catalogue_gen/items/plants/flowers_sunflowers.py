import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cat_kit as K
import _plantkit as P
tk = K.start('flowers_sunflowers')
M = tk.mat
c = tk.col('item')
jug_m = M('ceramic_butter', '#FFF0B8', rough=0.4, paint=0.03)
petal = M('paint_sunflower_yellow', '#FFC93C', rough=0.55, paint=0.06, scale=5)
centre = M('plant_sunflower_centre', '#5B3A24', rough=0.7, paint=0.1, scale=12)
leafm = M('plant_sunflower_leaf', '#5EA86A', rough=0.5, paint=0.06, scale=4)
stemm = M('plant_sunflower_stem', '#5E9A58', rough=0.5, paint=0.04)
rnd = P.rnd(41)

parts = []
# jug with a handle
parts.append(tk.lathe('jug', [(0.0, 0.0), (0.09, 0.0), (0.11, 0.1), (0.105, 0.18), (0.09, 0.22), (0.0, 0.22)], (0, 0, 0), jug_m, c, segs=36))
parts.append(tk.arc('handle', (0.12, 0.0, 0.14), 0.045, -90, 90, 0.011, jug_m, c, plane='xz', steps=12, segs=8))
heads = [((0.0, 0.0), 0.62, 0.0), ((-0.13, 0.05), 0.5, 1.0), ((0.13, -0.04), 0.46, 2.0), ((0.05, 0.12), 0.54, 3.0)]
for (hx, hy), hz, rot in heads:
    base = (hx * 0.25, hy * 0.25, 0.2)
    head = (hx, hy, hz)
    parts.append(P.stem(c, [base, (hx * 0.6, hy * 0.6, hz * 0.7), head], 0.011, 0.008, stemm, 'sstem', segs=7))
    # disc (seed head) and petals fanned around it, lying flat and tilted slightly toward the viewer
    parts.append(tk.lathe('disc', [(0.0, 0.0), (0.045, 0.0), (0.05, 0.008), (0.045, 0.016), (0.0, 0.018)],
                          (hx, hy, hz + 0.02), centre, c, segs=28, resample=0))
    for k in range(18):
        a = k * 2 * math.pi / 18 + rot * 0.1
        rr = 0.085
        px, py = hx + math.cos(a) * rr, hy + math.sin(a) * rr
        parts.append(tk.blob('petal', (px, py, hz + 0.02), (0.02, 0.05, 0.007), petal, c, rz=math.degrees(a) - 90 + 90 * 0, segs=8, rings=5))
    for j, sgn in enumerate((1, -1)):
        lb = (hx * 0.2, hy * 0.2, 0.3 + 0.05 * j)
        parts.append(P.leaf(c, lb, (sgn * 0.8, 0.3, 0.3), 0.2, 0.14, leafm, droop=0.3, fold=0.12, cols=6, rows=5, name='sleaf'))
M_obj = P.gather('flowers_sunflowers')
K.finish()
