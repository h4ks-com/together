import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('rocking_chair')
M = tk.mat
c = tk.col('item')

wood = M('wood_maple', '#D0A070', rough=0.6, paint=0.04, scale=3)
wood_dk = M('wood_maple_dark', '#B98756', rough=0.6, paint=0.04, scale=3)
cream = M('fabric_cream_pad', '#FBE7D0', paint=0.06, scale=6)
parts = []

# curved rockers: arcs in the side plane, each one bowed to the floor
R = 0.85
for x in (-0.22, 0.22):
    parts.append(tk.arc('rocker', (x, 0, R), R, 238, 302, 0.018, wood_dk, c, plane='yz', steps=24, segs=10))

# turned legs and back posts, each rising from the rocker
leg = [(0.0, 0.0), (0.02, 0.0), (0.022, 0.012), (0.016, 0.04), (0.014, 0.12), (0.02, 0.2), (0.014, 0.3), (0.018, 0.36), (0.0, 0.4)]
post = [(0.0, 0.0), (0.02, 0.0), (0.022, 0.012), (0.016, 0.04), (0.014, 0.12), (0.02, 0.2), (0.014, 0.3), (0.016, 0.42),
        (0.013, 0.6), (0.016, 0.76), (0.02, 0.9), (0.014, 0.96), (0.0, 1.0)]
for x in (-0.22, 0.22):
    parts.append(tk.lathe('leg', leg, (x, -0.2, 0.03), wood, c, segs=16, resample=3))
    parts.append(tk.lathe('post', post, (x, 0.2, 0.03), wood, c, segs=16, resample=3))

# seat frame and the seat, a bevelled wooden slab
parts.append(tk.box('seat', -0.27, -0.24, 0.4, 0.27, 0.22, 0.44, wood, c, bevel=0.01, segs=3))
parts.append(tk.soft('pad', -0.25, -0.22, 0.44, 0.25, 0.2, 0.54, cream, c, r=0.06, puff=0.04, cuts=9))

# side stretchers, a bent top rail across the back posts
parts.append(tk.tube_path('stretch', [(-0.22, -0.2, 0.2), (0.22, -0.2, 0.2)], 0.011, wood_dk, c, segs=8))
parts.append(tk.tube_path('stretch', [(-0.22, 0.2, 0.2), (0.22, 0.2, 0.2)], 0.011, wood_dk, c, segs=8))
rail = tk.densify([(-0.24, 0.2, 0.92), (0.0, 0.2, 0.98), (0.24, 0.2, 0.92)], 6)
parts.append(tk.tube_path('toprail', rail, 0.017, wood_dk, c, segs=12))

# spindles between the seat and the top rail
spindle = [(0.0, 0.0), (0.008, 0.0), (0.011, 0.03), (0.008, 0.1), (0.006, 0.16), (0.011, 0.22), (0.008, 0.28), (0.0, 0.3)]
for x in (-0.14, -0.07, 0.0, 0.07, 0.14):
    parts.append(tk.lathe('spindle', spindle, (x, 0.2, 0.54), wood, c, segs=12, resample=3))

# a cushion leaning on the back
parts.append(tk.soft('back_pad', -0.2, 0.19, 0.56, 0.2, 0.25, 0.9, cream, c, r=0.06, puff=0.04, cuts=9))

tk.join(parts, 'rocking_chair')
K.finish()
