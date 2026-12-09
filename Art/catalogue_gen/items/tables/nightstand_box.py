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
import casework as C
C.case('body', -0.25, 0.25, -0.2, 0.2, 0.06, 0.5, mint, c, t=0.018, bev=0.006)
tk.box('rail', -0.232, -0.198, 0.28, 0.232, -0.16, 0.292, mint, c)
C.drawer('drawer_top', -0.245, 0.245, 0.295, 0.492, -0.2, 0.37, mint, honey, c, t=0.02, pull=brass, pull_kind='knob', gap=0.03)
C.drawer('drawer_low', -0.245, 0.245, 0.068, 0.285, -0.2, 0.37, mint, honey, c, t=0.02, pull=brass, pull_kind='knob', gap=0.03, sides=0.15)
# four short turned feet under the corners
for x in (-0.21, 0.21):
    for y in (-0.16, 0.16):
        F.leg('foot', x, y, 0.06, honey, c, r=0.02)

K.finish()
