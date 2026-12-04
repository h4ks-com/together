import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('dining_table_square')
import _furn as F
M = tk.mat
c = tk.col('item')

oak = M('wood_oak', '#C99A6B', scale=2)
caramel = M('wood_caramel', '#B9804F', scale=2)

# bevelled top on an apron frame, with turned legs at the corners
F.slab('top', -0.6, -0.6, 0.72, 0.6, 0.6, 0.76, oak, c, bev=0.02)
F.slab('apron_front', -0.55, -0.535, 0.64, 0.55, -0.505, 0.72, caramel, c, bev=0.008)
F.slab('apron_back', -0.55, 0.505, 0.64, 0.55, 0.535, 0.72, caramel, c, bev=0.008)
F.slab('apron_left', -0.535, -0.55, 0.64, -0.505, 0.55, 0.72, caramel, c, bev=0.008)
F.slab('apron_right', 0.505, -0.55, 0.64, 0.535, 0.55, 0.72, caramel, c, bev=0.008)
for x in (-0.54, 0.54):
    for y in (-0.54, 0.54):
        F.leg('leg', x, y, 0.72, caramel, c, r=0.035)

K.finish()
