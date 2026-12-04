import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cat_kit as K
import _plantkit as P
tk = K.start('planter_box')
M = tk.mat
c = tk.col('item')
wood = M('wood_planter_pine', '#E3B98A', rough=0.75, paint=0.05, scale=5)
soil = M('plant_soil', '#5A4234', paint=0.08, scale=8)
leafg = M('plant_planter_green', '#5FAE6C', rough=0.55, paint=0.07, scale=4)
leafd = M('plant_planter_deep', '#4A9460', rough=0.55, paint=0.07, scale=4)
flw = [M('paint_planter_%d' % i, h, rough=0.6, paint=0.05, scale=6) for i, h in enumerate(['#FF8FB1', '#FFD36E', '#FFFFFF', '#C9A6F2'])]
rnd = P.rnd(71)

parts = []
# a slatted wooden trough: outer box with rounded edges, inner soil bed, and two feet
parts.append(tk.box('trough', -0.5, -0.15, 0.06, 0.5, 0.15, 0.32, wood, c, bevel=0.012, segs=3))
parts.append(tk.box('trough_soil', -0.46, -0.11, 0.26, 0.46, 0.11, 0.3, soil, c, bevel=0.0, segs=1))
for fx in (-0.44, 0.44):
    parts.append(tk.box('foot', fx - 0.04, -0.12, 0.0, fx + 0.04, 0.12, 0.06, wood, c, bevel=0.01, segs=2))
# grass tufts and flowers spilling over the trough
for i in range(40):
    x = rnd.uniform(-0.44, 0.44)
    y = rnd.uniform(-0.1, 0.1)
    a = rnd.uniform(0, 2 * math.pi)
    cx, cy = math.cos(a), math.sin(a)
    L = rnd.uniform(0.14, 0.22)
    parts.append(P.leaf(c, (x, y, 0.3), (cx * 0.5, cy * 0.5, 0.9), L, 0.05, leafg if i % 2 else leafd,
                        droop=0.5, fold=0.2, cols=4, rows=5, name='grass'))
for i in range(22):
    x = rnd.uniform(-0.42, 0.42)
    y = rnd.uniform(-0.09, 0.09)
    z = rnd.uniform(0.34, 0.46)
    r = rnd.uniform(0.02, 0.032)
    parts.append(P.stem(c, [(x, y, 0.3), (x + rnd.uniform(-0.01, 0.01), y, z - 0.07), (x, y, z)], 0.0028, 0.0022,
                        leafd, 'fstem', segs=4))
    parts.append(tk.blob('flower', (x, y, z + 0.01), (r, r, r * 0.9), flw[i % len(flw)], c, segs=8, rings=5))
M_obj = P.gather('planter_box')
K.finish()
