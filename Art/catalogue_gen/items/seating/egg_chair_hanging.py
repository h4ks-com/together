import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('egg_chair_hanging')
M = tk.mat
c = tk.col('item')

rattan = M('wood_rattan', '#D9B27C', rough=0.6, paint=0.04, scale=3)
rattan_dk = M('wood_rattan_dark', '#B98E5C', rough=0.6, paint=0.04, scale=3)
cream = M('fabric_cream', '#F2DCC4', paint=0.06, scale=6)
chrome = M('metal_chrome', '#D8DCE4', rough=0.3, paint=0.02)
parts = []

# the egg: a turned profile, pole at the bottom, open at the top
def egg_r(t):
    return 0.5 * math.sin(t) * (0.85 + 0.15 * math.cos(t))


def egg_h(t):
    return 0.3 + 1.05 * (1 - math.cos(t)) / 2


T_MAX = 2.3
prof = []
N = 22
for i in range(N + 1):
    t = T_MAX * i / N
    prof.append((egg_r(t), egg_h(t)))
prof[0] = (0.0, prof[0][1])
parts.append(tk.lathe('egg', prof, (0, 0, 0), rattan, c, segs=48, resample=2))

# rattan bands wrapped round the egg
for t in (0.8, 1.2, 1.6, 1.95):
    r = egg_r(t) + 0.006
    parts.append(tk.arc('band', (0, 0, egg_h(t)), r, 0, 360, 0.0085, rattan_dk, c, plane='xy', steps=36, segs=6))

# cushion inside
parts.append(tk.blob('cushion', (0, 0, 0.9), (0.36, 0.36, 0.26), cream, c, segs=24, rings=14))

# stand: a round base, a chrome column and a top hanger
parts.append(tk.lathe('base', [(0.0, 0.0), (0.4, 0.0), (0.42, 0.012), (0.4, 0.03), (0.0, 0.035)], (0, 0, 0), chrome, c, segs=48, resample=3))
parts.append(tk.cyl('column', 0, 0, 0.03, 1.8, 0.024, 0.016, chrome, c, segs=16))
parts.append(tk.arc('hanger', (0, 0, 1.78), 0.3, 0, 360, 0.012, chrome, c, plane='xz', steps=24, segs=8))
parts.append(tk.tube_path('top', [(0, 0, 1.78), (0, 0, 1.92)], 0.014, chrome, c, segs=8))
# chains from the hanger to the rim of the egg
for a in (0, 90, 180, 270):
    ar = math.radians(a)
    parts.append(tk.tube_path('chain', [(0.3 * math.cos(ar), 0.3 * math.sin(ar), 1.78), (0.28 * math.cos(ar), 0.28 * math.sin(ar), 1.4)],
                              0.0055, chrome, c, segs=6))
# cushioned opening rim
parts.append(tk.arc('rim', (0, 0, egg_h(T_MAX)), egg_r(T_MAX) + 0.004, 0, 360, 0.01, rattan_dk, c, plane='xy', steps=36, segs=8))

tk.join(parts, 'egg_chair_hanging')
K.finish()
