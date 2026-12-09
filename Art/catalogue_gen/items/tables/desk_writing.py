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
import casework as C
wood_in = M('wood_pale', '#E8C9A8', scale=2)
C.case('pedestal', 0.2, 0.57, -0.27, 0.27, 0.03, 0.72, white, c, t=0.018, bev=0.006)
for i, (z0, z1) in enumerate(((0.05, 0.22), (0.24, 0.44), (0.46, 0.69))):
    if i:
        tk.box('rail', 0.218, -0.268, z0 - 0.016, 0.552, -0.23, z0 - 0.004, white, c)
    C.drawer('drawer_%d' % (i + 1), 0.205, 0.565, z0, z1, -0.27, 0.5, white, wood_in, c, t=0.02, pull=brass, pull_kind='knob', gap=0.024)
# open knee space on the left: two turned legs, a back stretcher and a side rail
for y in (-0.25, 0.25):
    F.leg('leg', -0.55, y, 0.72, white, c, r=0.025)
F.slab('stretch', -0.56, -0.25, 0.12, -0.54, 0.25, 0.15, white, c, bev=0.004)
F.slab('back_rail', -0.55, 0.24, 0.66, 0.2, 0.27, 0.72, white, c, bev=0.006)

K.finish()
