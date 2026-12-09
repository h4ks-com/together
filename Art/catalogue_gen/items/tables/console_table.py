import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('console_table')
import _furn as F
M = tk.mat
c = tk.col('item')

sage = M('paint_sage', '#B9D3B0', rough=0.6, paint=0.04)
brass = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)

# slim top, front and back aprons, turned legs
F.slab('top', -0.55, -0.15, 0.77, 0.55, 0.15, 0.8, sage, c, bev=0.012)
F.slab('apron_front_l', -0.52, -0.14, 0.66, -0.3, -0.12, 0.77, sage, c, bev=0.006)
F.slab('apron_front_r', 0.3, -0.14, 0.66, 0.52, -0.12, 0.77, sage, c, bev=0.006)
F.slab('drawer_shelf', -0.32, -0.13, 0.645, 0.32, 0.12, 0.66, sage, c, bev=0.004)
F.slab('apron_back', -0.52, 0.12, 0.66, 0.52, 0.14, 0.77, sage, c, bev=0.008)
for x in (-0.5, 0.5):
    for y in (-0.12, 0.12):
        F.leg('leg', x, y, 0.77, sage, c, r=0.022)
# lower shelf
F.slab('shelf', -0.48, -0.11, 0.2, 0.48, 0.11, 0.22, sage, c, bev=0.006)
# one drawer on the front, with a brass knob
import casework as C
C.drawer('drawer', -0.296, 0.296, 0.664, 0.766, -0.12, 0.23, sage, sage, c, t=0.022, pull=brass, pull_kind='knob', gap=0.01, sides=0.075)
K.inside('shelf', (-0.46, -0.1, 0.22), (0.46, 0.1, 0.6))

K.finish()
