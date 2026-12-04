import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('desk_writing')
import _furn as F
M = tk.mat
c = tk.col('item')

white = M('paint_white', '#F7F3EE', rough=0.5, paint=0.03)
brass = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)

# writing top with a rolled edge
F.slab('top', -0.6, -0.3, 0.72, 0.6, 0.3, 0.75, white, c, bev=0.015)
# drawer pedestal on the right, three drawers stacked
F.slab('pedestal', 0.2, -0.27, 0.03, 0.57, 0.27, 0.72, white, c, bev=0.01)
for i, (z0, z1) in enumerate(((0.05, 0.22), (0.24, 0.44), (0.46, 0.69))):
    F.drawer('drawer', 0.21, z0, 0.56, z1, -0.27, white, c, depth=0.02)
    F.knob('knob', 0.385, -0.29, (z0 + z1) / 2, brass, c, r=0.012)
# open knee space on the left: two turned legs, a back stretcher and a side rail
for y in (-0.25, 0.25):
    F.leg('leg', -0.55, y, 0.72, white, c, r=0.025)
F.slab('stretch', -0.56, -0.25, 0.12, -0.54, 0.25, 0.15, white, c, bev=0.004)
F.slab('back_rail', -0.55, 0.24, 0.66, 0.2, 0.27, 0.72, white, c, bev=0.006)

K.finish()
