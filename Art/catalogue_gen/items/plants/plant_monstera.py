import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cat_kit as K
import _plantkit as P
tk = K.start('plant_monstera')
M = tk.mat
c = tk.col('item')
pot_m = M('ceramic_terracotta', '#E9A987', rough=0.45, paint=0.03)
soil = M('plant_soil', '#5A4234', paint=0.08, scale=8)
leafm = M('plant_monstera_green', '#4E9A5A', rough=0.5, paint=0.07, scale=4)
leafd = M('plant_monstera_dark', '#3B7A48', rough=0.5, paint=0.06, scale=4)
stalk = M('plant_stalk', '#6FAE6A', rough=0.5, paint=0.04)
rnd = P.rnd(7)

parts = []
p, s, top = P.pot('pot_monstera', 0, 0, 0.16, 0.3, pot_m, soil, c)
parts += [p, s]
N = 9
for k in range(N):
    a = k * 2 * math.pi / N + rnd.uniform(-0.2, 0.2)
    h1 = rnd.uniform(0.55, 0.7)
    h2 = rnd.uniform(0.78, 1.08)
    rr = rnd.uniform(0.2, 0.34)
    cx, cy = math.cos(a), math.sin(a)
    pts = [(0.0, 0.0, top), (cx * 0.06, cy * 0.06, h1), (cx * rr * 0.6, cy * rr * 0.6, h2 - 0.04), (cx * rr, cy * rr, h2)]
    parts.append(P.stem(c, pts, 0.011, 0.006, stalk, 'petiole', segs=5))
    dirv = (cx, cy, rnd.uniform(-0.1, 0.25))
    slits = [(0.3, 1), (0.3, -1), (0.55, 1), (0.55, -1), (0.8, 1)]
    mat = leafm if k % 2 else leafd
    parts.append(P.leaf(c, pts[-1][:3], dirv, rnd.uniform(0.3, 0.36), rnd.uniform(0.27, 0.32), mat,
                        droop=0.42, fold=0.1, cols=8, rows=6, slits=slits, name='leaf_%d' % k))
    # a smaller young leaf unfurling beside it
    if k % 3 == 0:
        parts.append(P.leaf(c, (cx * rr * 0.8, cy * rr * 0.8, h2 - 0.14), (-cy, cx, 0.4), 0.16, 0.1, leafd,
                            droop=0.2, fold=0.2, cols=4, rows=4, name='young_%d' % k))

M_obj = P.gather('plant_monstera')
K.finish()
