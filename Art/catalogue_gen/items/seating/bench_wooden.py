import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('bench_wooden')
M = tk.mat
c = tk.col('item')

wood = M('wood_oak_light', '#D9A66B', rough=0.7, paint=0.04, scale=3)
wood_dk = M('wood_oak_dark', '#C08E55', rough=0.7, paint=0.04, scale=3)
pink = M('fabric_pink_pad', '#F4B6C2', paint=0.06, scale=6)
parts = []

# four planks across the seat, running front to back-to-front along x
for i in range(4):
    y0 = -0.2 + i * 0.1
    parts.append(tk.box('plank', -0.7, y0, 0.42, 0.7, y0 + 0.095, 0.46, wood, c, bevel=0.008, segs=2))

# two trestle ends, each a pair of turned legs with a stretcher
leg = [(0.0, 0.0), (0.022, 0.0), (0.024, 0.012), (0.017, 0.04), (0.015, 0.2), (0.022, 0.26), (0.015, 0.32), (0.018, 0.38), (0.0, 0.42)]
for x in (-0.6, 0.6):
    for y in (-0.2, 0.2):
        parts.append(tk.lathe('leg', leg, (x, y, 0.0), wood_dk, c, segs=16, resample=3))
    parts.append(tk.tube_path('stretch', [(x, -0.2, 0.16), (x, 0.2, 0.16)], 0.014, wood_dk, c, segs=10))
    # a bevelled cross piece under the planks
    parts.append(tk.box('cross', x - 0.05, -0.23, 0.38, x + 0.05, 0.23, 0.42, wood_dk, c, bevel=0.008, segs=2))

# long stretcher under the seat, between the two ends
parts.append(tk.box('stretch_long', -0.62, -0.02, 0.2, 0.62, 0.02, 0.23, wood_dk, c, bevel=0.006, segs=2))

# padded cushion on top of the planks
parts.append(tk.soft('cushion', -0.66, -0.21, 0.46, 0.66, 0.21, 0.53, pink, c, r=0.04, puff=0.03, cuts=9))
# two tie straps holding the cushion
for x in (-0.3, 0.3):
    parts.append(tk.tube_path('tie', [(x, -0.21, 0.5), (x, 0.21, 0.5)], 0.008, wood_dk, c, segs=6))

tk.join(parts, 'bench_wooden')
K.finish()
