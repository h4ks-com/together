import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, os.path.join(HERE, '..', 'tables'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('daybed')
import _furn as F
import _beds as B
M = tk.mat
c = tk.col('item')

white = M('paint_white', '#F7F3EE', rough=0.5, paint=0.03)
cream = M('fabric_cream', '#F2DCC4', paint=0.06, scale=5)
peach = M('fabric_cushion_peach', '#FFC9A8', paint=0.06, scale=6)
mint = M('fabric_cushion_mint', '#BFE8D6', paint=0.06, scale=6)
lilac = M('fabric_cushion_lilac', '#D9C7F2', paint=0.06, scale=6)

W, L = 0.9, 2.0
hw, hl = W / 2, L / 2

# white frame on four turned feet, with a back rail down the left long side
for xs in (-1, 1):
    for ys in (-1, 1):
        F.leg('foot', xs * (hw - 0.06), ys * (hl - 0.08), 0.18, white, c, r=0.03)
F.slab('frame', -hw, -hl + 0.04, 0.18, hw, hl - 0.04, 0.28, white, c, bev=0.01)
F.slab('back', -hw, -hl + 0.04, 0.28, -hw + 0.09, hl - 0.04, 0.85, white, c, bev=0.02)
# mattress on the frame
B.mattress(c, W, -hl + 0.05, hl - 0.05, 0.28, 0.4, cream, inset=0.02)
# three cushions propped against the back, one behind the other along the length
for (y0, y1, mat) in ((-0.95, -0.32, peach), (-0.3, 0.3, mint), (0.32, 0.95, lilac)):
    tk.soft('cushion', -hw + 0.1, y0, 0.4, -0.05, y1, 0.7, mat, c, r=0.08, puff=0.05)
# a round bolster at the foot end
tk.soft('bolster', -0.2, -hl + 0.2, 0.4, 0.3, -hl + 0.36, 0.5, cream, c, r=0.06, puff=0.02)

K.finish()
