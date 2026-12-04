import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cat_kit as K
import _plantkit as P
tk = K.start('bush_round')
M = tk.mat
c = tk.col('item')
soil = M('plant_grass_soil', '#7DAA6A', paint=0.08, scale=10)
bark = M('wood_bush_stem', '#6B5444', rough=0.8, paint=0.05, scale=6)
g1 = M('plant_bush_green', '#5FAE6C', rough=0.6, paint=0.08, scale=6)
g2 = M('plant_bush_deep', '#4A9460', rough=0.6, paint=0.08, scale=6)
g3 = M('plant_bush_light', '#8DCB80', rough=0.6, paint=0.08, scale=6)
flower = M('paint_bush_pink', '#FFA8C5', rough=0.6, paint=0.05, scale=6)
rnd = P.rnd(61)

parts = []
parts.append(tk.lathe('mound', [(0.0, 0.0), (0.3, 0.0), (0.33, 0.02), (0.24, 0.05), (0.0, 0.06)], (0, 0, 0), soil, c, segs=36))
for k in range(3):
    a = k * 2.1 + 0.4
    parts.append(P.stem(c, [(0, 0, 0.04), (math.cos(a) * 0.03, math.sin(a) * 0.03, 0.2), (math.cos(a) * 0.08, math.sin(a) * 0.08, 0.3)],
                        0.012, 0.006, bark, 'stem', segs=6))
# a dome of foliage built from many puffs, denser on the outside, with a few flowers
for i in range(110):
    u = rnd.uniform(0, 1)
    th = rnd.uniform(0, 2 * math.pi)
    ph = math.acos(1 - 2 * rnd.uniform(0.0, 1.0))
    R = 0.3 * (0.8 + 0.2 * rnd.random())
    x = R * math.sin(ph) * math.cos(th)
    y = R * math.sin(ph) * math.sin(th)
    z = 0.42 + R * math.cos(ph) * 0.9
    if z < 0.25:
        continue
    r = rnd.uniform(0.09, 0.15)
    m = g1 if i % 3 == 0 else (g2 if i % 3 == 1 else g3)
    parts.append(tk.blob('puff', (x, y, z), (r, r, r * 0.8), m, c, segs=8, rings=5))
for i in range(12):
    th = rnd.uniform(0, 2 * math.pi)
    R = 0.36
    parts.append(tk.blob('bloom', (math.cos(th) * R, math.sin(th) * R, rnd.uniform(0.35, 0.65)), (0.024, 0.024, 0.024), flower, c, segs=6, rings=4))
M_obj = P.gather('bush_round')
K.finish()
