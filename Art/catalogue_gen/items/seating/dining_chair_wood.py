import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('dining_chair_wood')
M = tk.mat
c = tk.col('item')

oak = M('wood_oak_light', '#D9A66B', rough=0.7, paint=0.04, scale=3)
oak_dk = M('wood_oak_dark', '#C08E55', rough=0.7, paint=0.04, scale=3)
parts = []

# seat: a bevelled slab with a soft pad on top
parts.append(tk.box('seat', -0.21, -0.2, 0.44, 0.21, 0.2, 0.47, oak, c, bevel=0.012, segs=3))
parts.append(tk.soft('pad', -0.18, -0.16, 0.47, 0.18, 0.16, 0.5, M('fabric_peach_pad', '#FFD1B3', paint=0.05, scale=6), c, r=0.05, puff=0.03, cuts=7))

# four turned legs, the rear pair carried up as the back posts
leg = [(0.0, 0.0), (0.014, 0.0), (0.018, 0.01), (0.012, 0.04), (0.012, 0.2), (0.02, 0.24), (0.012, 0.28), (0.016, 0.36), (0.012, 0.42), (0.0, 0.45)]
post = [(0.0, 0.0), (0.014, 0.0), (0.018, 0.01), (0.012, 0.04), (0.011, 0.2), (0.02, 0.26), (0.013, 0.3), (0.012, 0.44),
        (0.012, 0.8), (0.018, 0.84), (0.02, 0.88), (0.014, 0.92), (0.0, 0.95)]
for x in (-0.19, 0.19):
    parts.append(tk.lathe('leg', leg, (x, -0.18, 0.0), oak_dk, c, segs=16, resample=3))
    parts.append(tk.lathe('post', post, (x, 0.18, 0.0), oak_dk, c, segs=16, resample=3))

# stretchers low down between the legs
parts.append(tk.tube_path('stretch_front', [(-0.19, -0.18, 0.16), (0.19, -0.18, 0.16)], 0.011, oak_dk, c, segs=8))
for x in (-0.19, 0.19):
    parts.append(tk.tube_path('stretch_side', [(x, -0.18, 0.16), (x, 0.18, 0.16)], 0.011, oak_dk, c, segs=8))

# a bent top rail carried across the posts
rail = tk.densify([(-0.19, 0.18, 0.84), (0.0, 0.18, 0.9), (0.19, 0.18, 0.84)], 6)
parts.append(tk.tube_path('toprail', rail, 0.017, oak_dk, c, segs=12))

# turned spindles between the seat and the rail
spindle = [(0.0, 0.0), (0.008, 0.0), (0.012, 0.03), (0.008, 0.1), (0.006, 0.17), (0.011, 0.24), (0.008, 0.3), (0.0, 0.34)]
for x in (-0.12, -0.06, 0.0, 0.06, 0.12):
    parts.append(tk.lathe('spindle', spindle, (x, 0.18, 0.47), oak, c, segs=12, resample=3))

tk.join(parts, 'dining_chair_wood')
K.finish()
