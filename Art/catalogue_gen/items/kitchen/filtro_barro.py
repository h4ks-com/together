import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('filtro_barro')
M = tk.mat
c = tk.col('item')

# A filtro de barro, the clay water filter on every Brazilian kitchen counter: two stacked fired-clay pots (the
# upper holds the ceramic candles and is filled from the top, the lower keeps the filtered water cool), terracotta
# with a slightly glossy slip and a raised band at the joint, a clay lid with a knob, a chrome tap near the bottom;
# it stands on a small wooden stand with a glass beside the tap. Faint damp darkening low on the lower pot.
clay = M('ceramic_terracotta_slip', '#B5643E', rough=0.45, paint=0.07, scale=5)
clay_dk = M('ceramic_terracotta_damp', '#8C4A2C', rough=0.5, paint=0.06)
clay_lt = M('ceramic_terracotta_band', '#C9784E', rough=0.45, paint=0.06)
chrome = M('metal_chrome', '#C8CCD0', rough=0.15, paint=0.03, scale=5)
wood = M('wood_pine_stand', '#B9895A', rough=0.55, paint=0.05, scale=4)
glass = M('glass_cup', '#D9E7E4', rough=0.08, paint=0.02, scale=5)
water = M('glass_water', '#B9CFCB', rough=0.05, paint=0.02)

SZ = 0.06
parts = [W.bevbox('stand_top', -0.15, -0.15, SZ - 0.02, 0.15, 0.15, SZ, wood, bevel=0.004, segs=1)]
for sx in (-1, 1):
    for sy in (-1, 1):
        parts.append(W.bevbox('stand_leg', sx * 0.12 - 0.02, sy * 0.12 - 0.02, 0.0, sx * 0.12 + 0.02, sy * 0.12 + 0.02, SZ - 0.02, wood, bevel=0.003, segs=1))
lower = [(0.0, 0.0), (0.09, 0.0), (0.12, 0.03), (0.135, 0.1), (0.13, 0.17), (0.115, 0.2), (0.12, 0.21)]
upper = [(0.11, 0.21), (0.125, 0.22), (0.135, 0.26), (0.13, 0.34), (0.12, 0.37), (0.125, 0.38)]
parts.append(tk.lathe('lower', lower + [(0.0, 0.21)], (0, 0, SZ), clay, c, segs=40, resample=4))
parts.append(tk.lathe('upper', upper + [(0.0, 0.37)], (0, 0, SZ), clay, c, segs=40, resample=4))
parts.append(tk.arc('joint_band', (0, 0, SZ + 0.212), 0.125, 0, 360, 0.007, clay_lt, c, plane='xy', steps=40, segs=6))
lr = W.radius_fn(lower)
for k in range(24):
    a = 2 * math.pi * k / 24
    parts.append(W.on_turned('damp', lr, (0, 0, SZ), a, 0.05, [('disc', 0, 0, 0.022, 0.03 + 0.01 * (k % 3), clay_dk)]))
lid = [tk.lathe('lid', [(0.0, 0.0), (0.13, 0.0), (0.128, 0.012), (0.08, 0.03), (0.025, 0.038), (0.028, 0.06), (0.0, 0.065)], (0, 0, SZ + 0.38), clay, c, segs=40, resample=3)]
K.part('lid', lid, kind='lid', hinge=(0, 0.13, SZ + 0.38), angle=95)
# tap
TZ = SZ + 0.05
parts.append(tk.rod('tap_body', (0, -0.12, TZ), (0, -0.16, TZ), 0.009, chrome, c, segs=12))
parts.append(tk.tube_path('tap_spout', [(0, -0.16, TZ), (0, -0.175, TZ - 0.005), (0, -0.18, TZ - 0.025)], 0.006, chrome, c, segs=10))
parts.append(tk.rod('tap_lever', (0, -0.15, TZ + 0.008), (0, -0.15, TZ + 0.04), 0.004, chrome, c, segs=8))
parts.append(tk.blob('tap_knob', (0, -0.15, TZ + 0.042), (0.008, 0.008, 0.006), chrome, c, segs=8, rings=5))
K.mark('tap', (0, -0.18, TZ - 0.03))
# glass on the stand beside it
gl = [tk.lathe('glass', [(0.0, 0.0), (0.025, 0.0), (0.03, 0.1), (0.027, 0.1), (0.022, 0.003), (0.0, 0.003)], (0.1, -0.11, SZ), glass, c, segs=20, resample=0)]
gl.append(W.flat('glass_water', (0.1, -0.11, SZ + 0.06), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.027, 0.027, water)], c))
K.piece('glass', gl)
tk.join(parts, 'filtro_barro')
K.finish()
