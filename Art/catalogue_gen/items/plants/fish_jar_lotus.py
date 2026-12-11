import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('fish_jar_lotus')
M = tk.mat
c = tk.col('item')
random.seed(5)

# A glazed fish jar (yugang) for the courtyard or a corner: a wide round jar on a low carved wooden stand, glazed
# deep celadon-blue outside with a band of painted carp and waves, a rolled lip; inside, still dark water with lotus
# pads floating, two lotus flowers on stems standing above (one open, one in bud), a seed head, and four goldfish
# just under the surface.
glaze = M('ceramic_jar_blue', '#2F5D7C', rough=0.2, paint=0.05, scale=5)
glaze_lt = M('ceramic_jar_band', '#E9E4D4', rough=0.25, paint=0.04, scale=5)
cobalt = M('paint_cobalt', '#21418F', rough=0.3, paint=0.02)
orange = M('paint_carp_orange', '#D9692A', rough=0.4, paint=0.02)
wood = M('wood_stand', '#3E1E14', rough=0.45, paint=0.05, scale=4)
water = M('glass_water_dark', '#24372F', rough=0.05, paint=0.03)
pad = M('plant_lotus_pad', '#4C7F36', rough=0.5, paint=0.06, scale=6)
pad_lt = M('plant_lotus_pad_vein', '#79A85A', rough=0.5, paint=0.04)
petal = M('plant_lotus_petal', '#F2B9C6', rough=0.5, paint=0.04, scale=6)
petal_tip = M('plant_lotus_tip', '#D9667F', rough=0.5, paint=0.04)
seed = M('plant_lotus_seedhead', '#C8C36A', rough=0.6, paint=0.04)
stem = M('plant_lotus_stem', '#5D8A3E', rough=0.5, paint=0.05)
fish = M('paint_goldfish', '#E8742A', rough=0.35, paint=0.03)
fish_w = M('paint_goldfish_white', '#F4EDE2', rough=0.35, paint=0.03)

SZ = 0.08
prof = [(0.0, 0.0), (0.16, 0.0), (0.2, 0.03), (0.25, 0.12), (0.27, 0.22), (0.265, 0.3), (0.255, 0.34), (0.27, 0.355), (0.265, 0.368)]
parts = [tk.lathe('jar', prof + [(0.245, 0.36), (0.235, 0.3), (0.0, 0.06)], (0, 0, SZ), glaze, c, segs=56, resample=4)]
r_at = W.radius_fn([(r, z + SZ) for r, z in prof])
# the band of carp and waves
for k in range(56):
    a = 2 * math.pi * k / 56
    parts.append(W.on_turned('band', r_at, (0, 0, 0), a, SZ + 0.24, [('rect', 0, 0, 0.032, 0.1, glaze_lt)]))
for k in range(6):
    a = 2 * math.pi * k / 6
    sh = [('disc', 0, 0.01, 0.04, 0.016, orange), ('disc', 0.045, 0.01, 0.012, 0.016, orange), ('disc', -0.03, 0.016, 0.004, 0.004, cobalt)]
    for j in range(5):
        sh.append(('disc', -0.06 + j * 0.03, -0.035, 0.016, 0.008, cobalt, 0, 180))
    parts.append(W.on_turned('carp', r_at, (0, 0, 0), a, SZ + 0.24, sh, step=0.0004))
for z in (SZ + 0.185, SZ + 0.295):
    parts.append(tk.arc('band_line', (0, 0, z), r_at(z) + 0.0015, 0, 360, 0.002, cobalt, c, plane='xy', steps=56, segs=4))
# stand: a low round frame on five cabriole feet
parts.append(tk.lathe('stand', [(0.15, SZ - 0.004), (0.22, SZ - 0.004), (0.225, SZ - 0.025), (0.21, SZ - 0.04), (0.15, SZ - 0.04)], (0, 0, 0), wood, c, segs=40, resample=0, closed=True))
for k in range(5):
    a = 2 * math.pi * k / 5
    ca, sa = math.cos(a), math.sin(a)
    parts.append(tk.tube_path('foot', tk.densify([(ca * 0.19, sa * 0.19, SZ - 0.03), (ca * 0.215, sa * 0.215, 0.03), (ca * 0.235, sa * 0.235, 0.008)], 3), [0.018, 0.015, 0.012, 0.012, 0.014, 0.016, 0.018], wood, c, segs=8))
# water and what's in it
WZ = SZ + 0.33
parts.append(W.flat('water', (0, 0, WZ), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.25, 0.25, water)], c))
for k, (x, y, r) in enumerate(((-0.1, 0.06, 0.075), (0.08, -0.1, 0.065), (0.1, 0.1, 0.055), (-0.06, -0.12, 0.05))):
    a0 = random.uniform(0, 360)
    sh = [('disc', 0, 0, r, r, pad, a0 + 20, a0 + 360)]
    sh += [('rect', 0, 0, 0.003, r * 1.8, pad_lt), ('rect', 0, 0, r * 1.8, 0.003, pad_lt)]
    parts.append(W.flat('pad', (x, y, WZ + 0.003), (1, 0, 0), (0, 1, 0), sh, c))
# fish, just under the surface
for k in range(4):
    a = 2 * math.pi * k / 4 + 0.5
    x, y = math.cos(a) * 0.14, math.sin(a) * 0.14
    h = a + math.pi / 2
    right, up = (math.cos(h), math.sin(h), 0), (-math.sin(h), math.cos(h), 0)
    sh = [('disc', 0, 0, 0.03, 0.012, fish if k % 2 == 0 else fish_w), ('disc', -0.034, 0, 0.014, 0.016, fish, 0, 360), ('disc', 0.012, 0, 0.012, 0.009, fish if k % 2 else fish_w)]
    parts.append(W.flat('fish', (x, y, WZ - 0.008), right, up, sh, c))
# lotus flowers on stems
def flower(base, top, n_rings, open_):
    out = [tk.tube_path('stem', [base, ((base[0] + top[0]) / 2 + 0.01, (base[1] + top[1]) / 2, (base[2] + top[2]) / 2), top], 0.004, stem, c, segs=6)]
    for ring in range(n_rings):
        n = 8
        for j in range(n):
            a = 2 * math.pi * (j + 0.5 * ring) / n
            tilt = (0.75 - 0.25 * ring) * open_ + 0.15
            L = 0.07 - 0.012 * ring
            tip = (top[0] + math.cos(a) * L * math.sin(tilt), top[1] + math.sin(a) * L * math.sin(tilt), top[2] + L * math.cos(tilt))
            mid = (top[0] + math.cos(a) * L * 0.6 * math.sin(tilt) + math.cos(a) * 0.012, top[1] + math.sin(a) * L * 0.6 * math.sin(tilt) + math.sin(a) * 0.012, top[2] + L * 0.55 * math.cos(tilt))
            out.append(K.sweep('petal', [top, mid, tip], [0.006, 0.022, 0.002], [0.0015, 0.0015, 0.001], petal, c, n=8, resample=3))
            out.append(tk.blob('petal_tip', tip, (0.004, 0.004, 0.004), petal_tip, c, segs=6, rings=4))
    if open_ > 0.5:
        out.append(tk.lathe('seedhead', [(0.0, 0.0), (0.008, 0.0), (0.016, 0.014), (0.0, 0.016)], top, seed, c, segs=14, resample=2))
    return out
parts += flower((-0.02, 0.02, WZ), (-0.04, 0.0, WZ + 0.28), 3, 1.0)
parts += flower((0.05, 0.03, WZ), (0.07, 0.04, WZ + 0.2), 2, 0.1)
tk.join(parts, 'fish_jar_lotus')
K.finish()
