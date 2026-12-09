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
import casework as C
C.case('body', -0.42, 0.42, -0.22, 0.22, 0.08, 0.72, blush, c, t=0.018, bev=0.006)
C.upright('body_mid', 0.0, -0.22, 0.21, 0.098, 0.702, blush, c, t=0.03)
n = 0
for side, (x0, x1) in (('left', (-0.41, -0.008)), ('right', (0.008, 0.41))):
    tk.box('rail', x0 + 0.01, -0.218, 0.394, x1 - 0.01, -0.18, 0.406, blush, c)
    for row, (z0, z1) in (('top', (0.412, 0.71)), ('low', (0.09, 0.388))):
        C.drawer('drawer_%s_%s' % (side, row), x0, x1, z0, z1, -0.22, 0.4, blush, honey, c, t=0.02, pull=brass, pull_kind='knob', gap=0.022, sides=0.2)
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
