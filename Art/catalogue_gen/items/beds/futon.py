import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, os.path.join(HERE, '..', 'tables'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('futon')
import _furn as F
import _beds as B
M = tk.mat
c = tk.col('item')

cream = M('fabric_futon_cream', '#F3E6D3', paint=0.05, scale=5)
stripe = M('fabric_futon_mint', '#CDEBDD', paint=0.05, scale=6)
blanket = M('fabric_blanket_rose', '#F2B8C4', paint=0.06, scale=6)
pillow_m = M('fabric_cream_pillow', '#FBF3E8', paint=0.04, scale=5)

W, L = 1.2, 2.0
hw, hl = W / 2, L / 2

# the futon mattress lies straight on the floor, thick and soft-edged
B.mattress(c, W, -hl + 0.02, hl - 0.02, 0.0, 0.13, cream, inset=0.0)
# its quilted cover: a stripe down the middle and stitching-like bands across
tk.soft('cover', -hw + 0.03, -hl + 0.04, 0.12, hw - 0.03, hl - 0.04, 0.155, stripe, c, r=0.04, puff=0.02)
# a folded blanket at the foot, rolled over the mattress end
tk.soft('blanket_fold', -hw + 0.02, -hl + 0.1, 0.15, hw - 0.02, -hl + 0.5, 0.23, blanket, c, r=0.05, puff=0.06)
# a pillow at the head
B.pillow(c, -0.32, 0.32, hl - 0.45, hl - 0.12, 0.13, 0.25, pillow_m)

K.finish()
