import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('balaio')
M = tk.mat
c = tk.col('item')
random.seed(17)

# A balaio: a big round basket woven of split taquara cane (over-under bands, a wrapped rim, a reinforced
# square-woven base), piled with fruit from the feira: oranges, limes, mangoes, maracujás, a cluster of bananas
# and cajus with their nuts. Each fruit can be taken.
cane = M('wood_taquara', '#C9A266', rough=0.6, paint=0.06, scale=8)
cane_dk = M('wood_taquara_dark', '#9A7444', rough=0.6, paint=0.05, scale=8)
orange = M('plant_fruit_orange', '#E8862A', rough=0.5, paint=0.06, scale=8)
lime = M('plant_fruit_lime', '#6EA537', rough=0.45, paint=0.05, scale=8)
mango = M('plant_fruit_mango', '#E3A232', rough=0.35, paint=0.05, scale=6)
mango_r = M('plant_fruit_mango_blush', '#C8452E', rough=0.35, paint=0.04)
maracuja = M('plant_fruit_maracuja', '#D9C24A', rough=0.4, paint=0.07, scale=8)
banana = M('plant_fruit_banana', '#E9C944', rough=0.4, paint=0.05, scale=6)
stalk = M('plant_banana_stalk', '#5E6E2E', rough=0.6, paint=0.05)
caju = M('plant_fruit_caju', '#D8352A', rough=0.3, paint=0.05, scale=6)
nut = M('plant_caju_nut', '#8A6A48', rough=0.6, paint=0.05)

R0, R1, H = 0.17, 0.25, 0.16
prof = [(0.0, 0.0), (R0, 0.0), (R0 + 0.03, 0.04), (R1 - 0.01, H - 0.01), (R1, H)]
parts = [tk.lathe('basket', prof + [(R1 - 0.012, H), (R1 - 0.022, H - 0.01), (R0 + 0.02, 0.05), (R0 - 0.01, 0.012), (0.0, 0.012)], (0, 0, 0), cane, c, segs=64, resample=3)]
r_at = W.radius_fn(prof[1:])
for row in range(7):
    z = 0.02 + row * 0.019
    for k in range(32):
        a = 2 * math.pi * (k + 0.5 * (row % 2)) / 32
        parts.append(W.on_turned('weave', r_at, (0, 0, 0), a, z, [('rect', 0, 0, 0.02, 0.012, cane_dk)]))
parts.append(tk.arc('rim', (0, 0, H), R1 - 0.006, 0, 360, 0.01, cane_dk, c, plane='xy', steps=64, segs=6))
for k in range(48):
    a = 2 * math.pi * k / 48
    parts.append(tk.arc('rim_wrap', (math.cos(a) * (R1 - 0.006), math.sin(a) * (R1 - 0.006), H), 0.011, 0, 360, 0.0018, cane, c, plane='xz', steps=8, segs=3))
# fruit, heaped
def place(r, base):
    a = random.uniform(0, 6.28)
    d = random.uniform(0, base)
    return (math.cos(a) * d, math.sin(a) * d)
fruit = []
heap = lambda d: H - 0.04 + 0.06 * (1 - d / R1)
n = 0
for kind, cnt in (('orange', 7), ('lime', 6), ('mango', 4), ('maracuja', 4), ('caju', 4)):
    for k in range(cnt):
        x, y = place(None, R1 - 0.06)
        z = heap(math.hypot(x, y)) + random.uniform(-0.01, 0.02)
        n += 1
        if kind == 'orange':
            f = [tk.blob('orange', (x, y, z), (0.038, 0.038, 0.035), orange, c, segs=14, rings=10)]
        elif kind == 'lime':
            f = [tk.blob('lime', (x, y, z), (0.027, 0.024, 0.024), lime, c, segs=12, rings=8)]
        elif kind == 'mango':
            f = [tk.blob('mango', (x, y, z), (0.05, 0.035, 0.032), mango, c, segs=14, rings=10)]
            f.append(tk.blob('mango_blush', (x + 0.02, y, z + 0.01), (0.03, 0.027, 0.025), mango_r, c, segs=12, rings=8))
        elif kind == 'maracuja':
            f = [tk.blob('maracuja', (x, y, z), (0.04, 0.036, 0.036), maracuja, c, segs=14, rings=10)]
        else:
            f = [tk.blob('caju', (x, y, z), (0.022, 0.022, 0.032), caju, c, segs=12, rings=8)]
            f.append(K.sweep('caju_nut', [(x, y, z + 0.03), (x + 0.012, y, z + 0.046), (x + 0.004, y, z + 0.056)], [0.012, 0.011, 0.004], [0.01, 0.009, 0.004], nut, c, n=8, resample=2))
        K.piece('%s_%d' % (kind, k + 1), f)
# a hand of bananas draped over the top
b = []
for k in range(5):
    a = (k - 2) * 0.18
    pts = []
    for j in range(7):
        t = j / 6
        pts.append((0.03 + math.cos(a) * (0.0 + 0.17 * t), 0.06 + math.sin(a) * 0.17 * t, H + 0.07 + 0.05 * math.sin(math.pi * t) - 0.02 * t))
    b.append(tk.tube_path('banana', pts, [0.008, 0.015, 0.018, 0.018, 0.016, 0.012, 0.005], banana, c, segs=6))
b.append(tk.rod('banana_crown', (0.03, 0.06, H + 0.07), (0.0, 0.06, H + 0.08), 0.014, stalk, c, segs=8))
K.piece('bananas', b)
K.inside('basket', (-R0, -R0, 0.015), (R0, R0, H + 0.05))
tk.join(parts, 'balaio')
K.finish()
