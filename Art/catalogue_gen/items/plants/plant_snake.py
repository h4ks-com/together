import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cat_kit as K
import _plantkit as P
tk = K.start('plant_snake')
M = tk.mat
c = tk.col('item')
pot_m = M('ceramic_sage', '#B9D3B0', rough=0.4, paint=0.03)
soil = M('plant_soil', '#5A4234', paint=0.08, scale=8)
lf = M('plant_snake_green', '#3E7F4B', rough=0.5, paint=0.06, scale=3)
lfb = M('plant_snake_banded', '#8DB26A', rough=0.5, paint=0.05, scale=3)
rnd = P.rnd(3)

p, s, top = P.pot('pot_snake', 0, 0, 0.13, 0.25, pot_m, soil, c)
parts = [p, s]
# tall upright sword leaves, fanned out a little and bowed, a few banded
for k in range(15):
    a = k * 2 * math.pi / 15 + rnd.uniform(-0.15, 0.15)
    r = rnd.uniform(0.01, 0.05)
    cx, cy = math.cos(a), math.sin(a)
    base = (cx * r, cy * r, top - 0.01)
    tilt = rnd.uniform(0.05, 0.3)
    dirv = (cx * tilt, cy * tilt, 1.0)
    L = rnd.uniform(0.42, 0.62)
    mat = lfb if k % 4 == 0 else lf
    parts.append(P.leaf(c, base, dirv, L, rnd.uniform(0.085, 0.1), mat, droop=0.12, fold=0.22, curl=0.05,
                        cols=4, rows=10, name='leaf_%d' % k))
M_obj = P.gather('plant_snake')
K.finish()
