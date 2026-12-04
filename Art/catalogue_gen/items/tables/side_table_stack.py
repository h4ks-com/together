import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('side_table_stack')
import _furn as F
M = tk.mat
c = tk.col('item')

mint = M('paint_mint', '#BFE8D6', rough=0.6, paint=0.04)
honey = M('wood_honey', '#D9A06B', scale=2)
brass = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)

# top, body and a drawer front on the body
F.slab('top', -0.23, -0.18, 0.55, 0.23, 0.18, 0.58, honey, c, bev=0.012)
F.slab('body', -0.2, -0.15, 0.08, 0.2, 0.15, 0.55, mint, c, bev=0.012)
F.drawer('drawer', -0.17, 0.33, 0.17, 0.5, -0.15, mint, c, depth=0.02)
F.knob('knob', 0.0, -0.17, 0.415, brass, c, r=0.014)
# four short turned feet
for x in (-0.17, 0.17):
    for y in (-0.12, 0.12):
        F.leg('foot', x, y, 0.08, honey, c, r=0.02)

K.finish()
