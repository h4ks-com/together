import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('throw_blanket_folded')
M = tk.mat
c = tk.col('item')

knit = M('fabric_knit_peach', '#F6C9B3', rough=1.0, paint=0.05, scale=25)
knit2 = M('fabric_knit_cream', '#FBEFE2', rough=1.0, paint=0.04, scale=25)
stripe = M('fabric_knit_mint', '#A9DCC6', rough=1.0, paint=0.05, scale=25)
tassel = M('fabric_knit_fringe', '#FBEFE2', rough=1.0, paint=0.02, scale=40)

# folded blanket: three soft, slightly offset layers, each with puffed knit
layers = [
    (0.0, 0.0, 0.0, 0.48, 0.34, 0.06, knit),
    (0.012, -0.01, 0.06, 0.44, 0.30, 0.055, knit2),
    (-0.01, 0.01, 0.115, 0.46, 0.32, 0.05, stripe),
]
for i, (dx, dy, z0, w, d, h, m) in enumerate(layers):
    tk.soft('blanket_fold%d' % i, dx - w / 2, dy - d / 2, z0, dx + w / 2, dy + d / 2, z0 + h, m, c,
            r=0.03, puff=0.012, cuts=8)

# a rolled edge along the front, to read as a folded hem
tk.soft('blanket_hem', -0.24, -0.2, 0.0, 0.24, -0.15, 0.1, knit2, c, r=0.04, puff=0.02, cuts=6)

# fringe along the short ends
for xe, sgn in ((-0.23, -1), (0.23, 1)):
    for k in range(10):
        y = -0.15 + k * (0.3 / 9)
        tk.rod('fringe_%d_%d' % (sgn + 1, k), (xe, y, 0.12), (xe + sgn * 0.02, y, 0.03), 0.003, tassel, c, segs=5)

K.finish()
