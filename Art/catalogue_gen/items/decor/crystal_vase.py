import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('crystal_vase')
M = tk.mat
c = tk.col('item')
random.seed(107)

# A heavy Soviet cut-crystal vase: tall, waisted, deeply cut in a pattern of fans and diamond 'stars' that
# throws sparkles, a thick star-cut base; holding a bunch of garden flowers from the dacha: peonies (pink and
# white), a few chamomiles and some leaves, standing in water.
crys = M('glass_crystal', '#E3EEF0', rough=0.03, paint=0.02, scale=5)
cut = M('glass_crystal_cut', '#C6DADF', rough=0.02, paint=0.02)
water = M('glass_water', '#B9CFCB', rough=0.05, paint=0.02)
stem = M('plant_stem', '#4E7A34', rough=0.5, paint=0.05)
leaf = M('plant_leaf', '#4F8A35', rough=0.5, paint=0.06, scale=6)
pink = M('plant_peony_pink', '#E8829A', rough=0.55, paint=0.05, scale=6)
pink_dk = M('plant_peony_deep', '#C8506E', rough=0.55, paint=0.04)
white = M('plant_peony_white', '#F6EEEA', rough=0.55, paint=0.05, scale=6)
cham = M('plant_chamomile', '#FBF8F0', rough=0.6, paint=0.04)
yel = M('plant_chamomile_centre', '#F2C02A', rough=0.6, paint=0.04)

prof = [(0.0, 0.0), (0.05, 0.0), (0.052, 0.02), (0.035, 0.035), (0.04, 0.08), (0.055, 0.18), (0.07, 0.25), (0.075, 0.27)]
parts = [tk.lathe('vase', prof + [(0.068, 0.27), (0.0, 0.03)], (0, 0, 0), crys, c, segs=24, resample=2, pleats=(12, 0.04))]
r_at = W.radius_fn(prof)
for k in range(12):
    a = 2 * math.pi * k / 12
    for z in (0.1, 0.17):
        parts.append(W.on_turned('star', r_at, (0, 0, 0), a + (0.26 if z > 0.15 else 0), z, [('rect', 0, 0, 0.012, 0.012, cut), ('rect', 0, 0, 0.003, 0.02, cut), ('rect', 0, 0, 0.02, 0.003, cut)]))
    parts.append(W.on_turned('fan', r_at, (0, 0, 0), a, 0.235, [('disc', 0, 0, 0.015, 0.02, cut, 0, 180)]))
sh = [('disc', 0, 0, 0.048, 0.048, cut)] + [('rect', math.cos(a) * 0.02, math.sin(a) * 0.02, 0.04, 0.003, crys) for a in [k * math.pi / 8 for k in range(8)]]
parts.append(W.flat('star_base', (0, 0, 0.0002), (1, 0, 0), (0, -1, 0), sh, c))
parts.append(W.flat('water', (0, 0, 0.2), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, r_at(0.2) - 0.004, r_at(0.2) - 0.004, water)], c))
# the bunch
def peony(p, r, m, m2):
    out = []
    for ring in range(3):
        n = 7 + ring * 2
        for k in range(n):
            a = 2 * math.pi * (k + 0.5 * ring) / n + random.uniform(-0.1, 0.1)
            rr = r * (0.35 + 0.3 * ring)
            out.append(tk.blob('petal', (p[0] + math.cos(a) * rr, p[1] + math.sin(a) * rr, p[2] + 0.02 * (1 - ring / 2)), (r * 0.45, r * 0.3, r * 0.3), m if ring else m2, c, segs=8, rings=5))
    out.append(tk.blob('heart', (p[0], p[1], p[2] + 0.02), (r * 0.4, r * 0.4, r * 0.35), m2, c, segs=10, rings=6))
    return out
heads = []
for k in range(7):
    a = 2 * math.pi * k / 7 + random.uniform(-0.2, 0.2)
    lean = random.uniform(0.08, 0.16)
    top = (math.cos(a) * lean, math.sin(a) * lean, 0.42 + random.uniform(-0.03, 0.05))
    if k == 0:
        top = (0.0, 0.0, 0.5)
    parts.append(tk.tube_path('stem', [(math.cos(a) * 0.01, math.sin(a) * 0.01, 0.05), (top[0] * 0.3, top[1] * 0.3, 0.28), top], 0.003, stem, c, segs=5))
    if k < 4:
        parts += peony(top, 0.05, pink if k % 2 == 0 else white, pink_dk if k % 2 == 0 else pink)
    else:
        for j in range(14):
            b = 2 * math.pi * j / 14
            parts.append(K.sweep('ray', [top, (top[0] + math.cos(b) * 0.025, top[1] + math.sin(b) * 0.025, top[2] + 0.004)], [0.005, 0.003], [0.0008, 0.0008], cham, c, n=4, resample=0))
        parts.append(tk.blob('cham_centre', (top[0], top[1], top[2] + 0.004), (0.009, 0.009, 0.006), yel, c, segs=8, rings=5))
    # leaves
    for j in range(2):
        b = a + (j - 0.5) * 1.6
        p0 = (top[0] * 0.55, top[1] * 0.55, 0.32 + 0.03 * j)
        tip = (p0[0] + math.cos(b) * 0.1, p0[1] + math.sin(b) * 0.1, p0[2] - 0.02)
        parts.append(K.sweep('leaf', [p0, ((p0[0] + tip[0]) / 2, (p0[1] + tip[1]) / 2, p0[2] + 0.015), tip], [0.004, 0.022, 0.001], [0.0008] * 3, leaf, c, n=6, resample=2))
tk.join(parts, 'crystal_vase')
K.finish()
