import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('mirror_sunburst')
M = tk.mat
c = tk.col('item')

gold = M('metal_gold', '#E8C872', rough=0.3, paint=0.05)
gold_d = M('metal_gold_dark', '#C9A24E', rough=0.35, paint=0.05)
mirror = M('mirror', '#E8EEF2', rough=0.04, paint=0)

ZC = 0.4        # centre height: the rays reach the floor-to-top 0.8 m span
R = 0.28        # glass radius
Y = -0.02
# turned ring round the glass, closed about an axis along y through the centre
tk.lathe('ring', [(0.27, -0.03), (0.3, -0.03), (0.31, -0.02), (0.3, -0.01), (0.3, 0.0), (0.27, 0.01), (0.265, 0.0)],
         (0, 0, ZC), gold, c, segs=64, axis='y', closed=True)
# the glass
tk.flat('glass', (0, -0.006, ZC), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, R, R, mirror)], c)
# sunburst rays: thin tapered spikes spaced round the ring
for k in range(16):
    ang = k * 22.5
    ray = tk.box('ray_%d' % k, -0.014, Y - 0.006, ZC + 0.33, 0.014, Y + 0.006, ZC + 0.4, gold if k % 2 == 0 else gold_d, c, bevel=0.004, segs=2)
    tk.rot(ray, rz=ang, pivot=(0, 0, ZC))
    # a small ball at the outer tip of every other ray
    if k % 2 == 0:
        tip = tk.blob('tip_%d' % k, (0, Y, ZC + 0.41), (0.012, 0.008, 0.012), gold, c, segs=8, rings=6)
        tk.rot(tip, rz=ang, pivot=(0, 0, ZC))
# a hook and a short ring at the top, so it can hang
tk.arc('hook', (0, 0, ZC + 0.46), 0.02, 0, 360, 0.005, gold, c, plane='xz', steps=12, segs=6)
# a rounded backing
tk.lathe('back', [(0.0, -0.01), (0.27, -0.01), (0.27, 0.0), (0.0, 0.0)], (0, 0, ZC), gold_d, c, segs=40, axis='y', resample=0)

K.finish()
