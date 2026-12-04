import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cat_kit as K
import _plantkit as P
tk = K.start('plant_succulent')
M = tk.mat
c = tk.col('item')
pot_m = M('ceramic_yellow', '#FBE3A0', rough=0.4, paint=0.03)
soil = M('plant_soil', '#6B5444', paint=0.08, scale=8)
lf = M('plant_succulent_green', '#8CC79A', rough=0.5, paint=0.06, scale=4)
lfi = M('plant_succulent_pink', '#E9A9B8', rough=0.5, paint=0.05, scale=4)
rnd = P.rnd(2)

p, s, top = P.pot('pot_succ', 0, 0, 0.05, 0.06, pot_m, soil, c)
parts = [p, s]
# three rosettes of fleshy leaves, outer rings lower and wider, centre tight and pinkish
rings = [(8, 0.045, 0.1, 0.45), (8, 0.03, 0.04, 0.8), (6, 0.014, 0.02, 1.1)]
for ri, (n, L, W, lift) in enumerate(rings):
    for k in range(n):
        a = k * 2 * math.pi / n + ri * 0.3
        dirv = (math.cos(a), math.sin(a), lift)
        parts.append(P.leaf(c, (0, 0, top - 0.005), dirv, L, W, lfi if ri == 2 else lf, droop=0.0, fold=0.3,
                            cols=4, rows=3, name='leaf_%d_%d' % (ri, k)))
M_obj = P.gather('plant_succulent')
K.finish()
