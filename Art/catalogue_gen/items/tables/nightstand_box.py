import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('nightstand_box')
import _furn as F
M = tk.mat
c = tk.col('item')

mint = M('paint_mint', '#BFE8D6', rough=0.6, paint=0.04)
honey = M('wood_honey', '#D9A06B', scale=2)
brass = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)

# wooden top over a mint painted body with two drawers
F.slab('top', -0.27, -0.22, 0.5, 0.27, 0.22, 0.53, honey, c, bev=0.015)
F.slab('body', -0.25, -0.2, 0.06, 0.25, 0.2, 0.5, mint, c, bev=0.01)
F.drawer('drawer_top', -0.23, 0.3, 0.23, 0.46, -0.2, mint, c, depth=0.02)
F.drawer('drawer_low', -0.23, 0.1, 0.23, 0.27, -0.2, mint, c, depth=0.02)
F.knob('knob_top', 0.0, -0.22, 0.38, brass, c, r=0.014)
F.knob('knob_low', 0.0, -0.22, 0.185, brass, c, r=0.014)
# four short turned feet under the corners
for x in (-0.21, 0.21):
    for y in (-0.16, 0.16):
        F.leg('foot', x, y, 0.06, honey, c, r=0.02)

K.finish()
