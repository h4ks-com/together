import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('rug_rect')
M = tk.mat
c = tk.col('item')

W, D = 2.4, 1.6
pile = M('fabric_rug_sage', '#B9D8C0', rough=1.0, paint=0.05, scale=10)
cream = M('fabric_rug_cream', '#F7EBDD', rough=1.0, paint=0.03, scale=20)
rose = M('fabric_rug_rose', '#E9A6B5', rough=1.0, paint=0.05, scale=10)
lilac = M('fabric_rug_lilac', '#C9B6E8', rough=1.0, paint=0.04, scale=8)
fringe = M('fabric_rug_fringe', '#FBF4EA', rough=1.0, paint=0.02, scale=40)

# woven body with softened edges
tk.box('rug_body', -W / 2, -D / 2, 0.0, W / 2, D / 2, 0.022, pile, c, bevel=0.01, segs=3)

# cream border band, inset from the edge
bw = 0.12
for n, (x0, y0, x1, y1) in {
    'n': (-W / 2 + 0.02, D / 2 - bw - 0.02, W / 2 - 0.02, D / 2 - 0.02),
    's': (-W / 2 + 0.02, -D / 2 + 0.02, W / 2 - 0.02, -D / 2 + bw + 0.02),
    'w': (-W / 2 + 0.02, -D / 2 + 0.02, -W / 2 + bw + 0.02, D / 2 - 0.02),
    'e': (W / 2 - bw - 0.02, -D / 2 + 0.02, W / 2 - 0.02, D / 2 - 0.02)}.items():
    tk.box('rug_border_' + n, x0, y0, 0.022, x1, y1, 0.026, cream, c, bevel=0.004, segs=2)

# inner lilac outline and a rose medallion, painted flat on the pile
tk.flat('rug_pattern', (0, 0, 0.0265), (1, 0, 0), (0, 1, 0), [
    ('rect', 0, 0, W - 0.5, D - 0.5, lilac),
    ('rect', 0, 0, W - 0.56, D - 0.56, pile),
    ('disc', 0, 0, 0.36, 0.26, rose),
    ('disc', 0, 0, 0.2, 0.14, cream),
    ('disc', -0.8, 0.0, 0.12, 0.09, rose),
    ('disc', 0.8, 0.0, 0.12, 0.09, rose),
], c)

# fringe on both short ends
for xe, sgn in ((-W / 2, -1), (W / 2, 1)):
    for k in range(18):
        y = -D / 2 + 0.06 + k * (D - 0.12) / 17
        tk.rod('fringe_%d_%d' % (sgn + 1, k), (xe + sgn * 0.01, y, 0.012), (xe + sgn * 0.05, y, 0.0), 0.004, fringe, c, segs=6)

K.finish()
