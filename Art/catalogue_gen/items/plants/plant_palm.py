import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cat_kit as K
import _plantkit as P
tk = K.start('plant_palm')
M = tk.mat
c = tk.col('item')
wicker = M('wood_wicker', '#D9B98A', rough=0.8, paint=0.06, scale=10)
soil = M('plant_soil', '#5A4234', paint=0.08, scale=8)
trunk_m = M('wood_palm_trunk', '#9C7A58', rough=0.8, paint=0.06, scale=6)
frond = M('plant_palm_green', '#4E9A5A', rough=0.5, paint=0.07, scale=3)
frond2 = M('plant_palm_dark', '#3A7D4A', rough=0.5, paint=0.06, scale=3)
rnd = P.rnd(12)

parts = []
# woven basket, ribbed round the side, flat top, filled with soil
parts.append(tk.lathe('basket', [(0.0, 0.0), (0.15, 0.0), (0.19, 0.03), (0.2, 0.12), (0.2, 0.2), (0.0, 0.2)],
                      (0, 0, 0), wicker, c, segs=48, pleats=(20, 0.025), resample=3))
parts.append(tk.lathe('basket_soil', [(0, 0.195), (0.185, 0.195), (0.185, 0.21), (0, 0.21)], (0, 0, 0), soil, c, segs=40, resample=0))
# slim trunk with a few ring marks where old fronds dropped
trunk = [(0.0, 0.0, 0.2), (0.01, 0.0, 0.5), (0.02, 0.01, 0.8), (0.015, 0.0, 1.0)]
parts.append(P.stem(c, trunk, 0.026, 0.018, trunk_m, 'trunk', segs=10))
for i in range(7):
    z = 0.28 + i * 0.1
    parts.append(tk.lathe('ring', [(0.0, 0.0), (0.027, 0.0), (0.03, 0.006), (0.027, 0.012), (0.0, 0.012)],
                          (0.0 + 0.012 * (i % 2), 0, z), trunk_m, c, segs=14, resample=0))
# fronds from the crown: long, split into leaflets by slits on both sides, drooping
crown = (0.015, 0.0, 1.0)
for k in range(9):
    a = k * 2 * math.pi / 9 + rnd.uniform(-0.2, 0.2)
    cx, cy = math.cos(a), math.sin(a)
    slits = [(u, s) for u in (0.12, 0.22, 0.32, 0.42, 0.52, 0.62, 0.72, 0.82) for s in (1, -1)]
    dirv = (cx, cy, rnd.uniform(0.1, 0.4))
    parts.append(P.leaf(c, crown, dirv, rnd.uniform(0.62, 0.72), 0.2, frond if k % 2 else frond2, droop=0.55,
                        fold=0.05, cols=6, rows=12, slits=slits, name='frond_%d' % k))
M_obj = P.gather('plant_palm')
K.finish()
