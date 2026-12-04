import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('vanity_table')
import _furn as F
M = tk.mat
c = tk.col('item')

blush = M('paint_blush', '#F7C8D0', rough=0.55, paint=0.04)
honey = M('wood_honey', '#D9A06B', scale=2)
brass = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)
mirror = M('mirror', '#E6F0F2', rough=0.05, paint=0.0)

# top, body with four drawers, short feet
F.slab('top', -0.45, -0.25, 0.72, 0.45, 0.25, 0.75, honey, c, bev=0.015)
F.slab('body', -0.42, -0.22, 0.08, 0.42, 0.22, 0.72, blush, c, bev=0.01)
for (x0, x1) in ((-0.4, -0.02), (0.02, 0.4)):
    for (z0, z1) in ((0.42, 0.68), (0.1, 0.38)):
        F.drawer('drawer', x0, z0, x1, z1, -0.22, blush, c, depth=0.02)
        F.knob('knob', (x0 + x1) / 2, -0.24, (z0 + z1) / 2, brass, c, r=0.013)
for x in (-0.4, 0.4):
    for y in (-0.2, 0.2):
        F.leg('foot', x, y, 0.08, honey, c, r=0.025)

# round mirror on a frame, standing behind the top on two arms
MY, MZ, MR = 0.31, 1.1, 0.3
tk.lathe('mirror_frame', [(0.3, 0.0), (0.33, 0.0), (0.34, 0.03), (0.33, 0.06), (0.3, 0.06)],
         (0, MY, MZ), honey, c, segs=56, axis='y', resample=4, closed=True)
tk.lathe('mirror_glass', [(0.0, 0.0), (MR, 0.0), (MR, 0.004), (0.0, 0.004)],
         (0, MY, MZ), mirror, c, segs=56, axis='y', resample=0)
for s in (-1, 1):
    F.beam('arm',(s * 0.2, 0.22, 0.75), (s * 0.226, MY + 0.02, MZ - 0.226), 0.014, honey, c)

K.finish()
