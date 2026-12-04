import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('coffee_table_glass')
import _furn as F
M = tk.mat
c = tk.col('item')

brass = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)
glass = M('glass_clear', '#D8F0F5', rough=0.05, paint=0.0)

# glass top on a brass frame
tk.box('glass_top', -0.55, -0.3, 0.40, 0.55, 0.3, 0.41, glass, c, bevel=0.005, segs=2)
F.slab('frame_front', -0.56, -0.31, 0.37, 0.56, -0.29, 0.40, brass, c, bev=0.006)
F.slab('frame_back', -0.56, 0.29, 0.37, 0.56, 0.31, 0.40, brass, c, bev=0.006)
F.slab('frame_left', -0.56, -0.31, 0.37, -0.54, 0.31, 0.40, brass, c, bev=0.006)
F.slab('frame_right', 0.54, -0.31, 0.37, 0.56, 0.31, 0.40, brass, c, bev=0.006)
# four brass legs, each turned
for x in (-0.48, 0.48):
    for y in (-0.22, 0.22):
        F.leg('leg', x, y, 0.37, brass, c, r=0.02)
# lower glass shelf, held on the legs by brass collars
F.slab('shelf', -0.5, -0.27, 0.12, 0.5, 0.27, 0.13, glass, c, bev=0.004)
for x in (-0.48, 0.48):
    for y in (-0.22, 0.22):
        tk.lathe('collar', [(0.0, 0.115), (0.03, 0.115), (0.032, 0.125), (0.03, 0.135), (0.0, 0.135)], (x, y, 0), brass, c,
                 segs=20, resample=0)

K.finish()
