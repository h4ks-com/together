import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cat_kit as K
import _plantkit as P
tk = K.start('plant_fiddle')
M = tk.mat
c = tk.col('item')
pot_m = M('ceramic_cream', '#F4E6D4', rough=0.4, paint=0.03)
soil = M('plant_soil', '#5A4234', paint=0.08, scale=8)
bark = M('wood_fig_trunk', '#8A6A4E', rough=0.8, paint=0.06, scale=6)
leafg = M('plant_fiddle_green', '#3F8A4E', rough=0.45, paint=0.07, scale=3)
leafv = M('plant_fiddle_vein', '#6FAE6A', rough=0.5, paint=0.04)
rnd = P.rnd(11)
wf = lambda u: math.sin(math.pi * u ** 0.9) ** 0.6 * (0.7 + 0.3 * math.sin(math.pi * u))

p, s, top = P.pot('pot_fiddle', 0, 0, 0.2, 0.4, pot_m, soil, c)
parts = [p, s]
trunk = [(0.0, 0.0, top), (0.02, 0.01, 0.75), (-0.01, 0.0, 1.1), (0.02, -0.01, 1.45), (0.0, 0.0, 1.62)]
parts.append(P.stem(c, trunk, 0.03, 0.014, bark, 'trunk', segs=8))
# leaves hang off the trunk on short petioles, alternating sides, bigger and fuller towards the top
slots = [(0.8, 1, 0.0), (0.95, -1, 0.5), (1.08, 1, 0.3), (1.22, -1, 0.9), (1.33, 1, 0.2), (1.45, -1, 0.7),
         (1.52, 1, 0.1), (1.58, -1, 0.6), (1.62, 1, 0.4), (1.2, 1, 0.95), (1.05, -1, 0.9), (0.9, 1, 0.5), (1.38, -1, 0.1), (1.55, 1, 0.8)]
for k, (h, side, ang) in enumerate(slots):
    a = ang * 2 * math.pi
    cx, cy = math.cos(a), math.sin(a)
    base = (cx * 0.03, cy * 0.03, h)
    tip = (cx * 0.2, cy * 0.2, h - 0.04)
    parts.append(P.stem(c, [base, (cx * 0.12, cy * 0.12, h - 0.01), tip], 0.008, 0.005, leafv, 'petiole', segs=5))
    dirv = (cx, cy, -0.25 + 0.1 * side)
    parts.append(P.leaf(c, tip, dirv, 0.3 + rnd.uniform(-0.03, 0.03), 0.26, leafg if k % 3 else leafv,
                        droop=0.15, fold=0.06, curl=0.05, cols=8, rows=6, wf=wf, name='leaf_%d' % k))
M_obj = P.gather('plant_fiddle')
K.finish()
