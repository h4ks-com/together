import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('storage_basket')
M = tk.mat
c = tk.col('item')

straw = M('wood_straw', '#E6C48E', scale=6)
straw_d = M('wood_straw_dark', '#C9A36B', scale=6)
stripe = M('fabric_stripe_rose', '#F2B5C4', paint=0.04, scale=8)

# body: turned like a woven bowl with a flared rim
prof = [(0.0, 0.0), (0.09, 0.0), (0.13, 0.03), (0.155, 0.1), (0.165, 0.16), (0.168, 0.2), (0.16, 0.205), (0.15, 0.2), (0.14, 0.16), (0.13, 0.1), (0.0, 0.1)]
body = tk.lathe('body', prof, (0, 0, 0), straw, c, segs=40, resample=3)
# weave bands: a row of rods around the body at three heights
for z in (0.04, 0.09, 0.14):
    r = 0.1 + 0.035 * (z / 0.2)
    tk.arc('band_%d' % int(z * 1000), (0, 0, z), r + 0.004, 0, 360, 0.005, straw_d, c, plane='xy', steps=36, segs=6)
# rim bead
tk.arc('rim', (0, 0, 0.2), 0.152, 0, 360, 0.007, straw_d, c, plane='xy', steps=40, segs=8)
# a striped fabric liner tucked inside, visible from above
tk.lathe('liner', [(0.0, 0.035), (0.11, 0.035), (0.14, 0.11), (0.152, 0.19), (0.15, 0.19), (0.13, 0.1), (0.0, 0.1)], (0, 0, 0), stripe, c, segs=40, resample=0)
# handle: a woven arc across the top, fixed at both sides of the rim
tk.arc('handle', (0, 0, 0.2), 0.2, 0, 180, 0.012, straw_d, c, plane='xz', steps=24, segs=8)
tk.cyl('handle_L', -0.16, 0, 0.19, 0.215, 0.012, 0.012, straw_d, c, segs=10)
tk.cyl('handle_R', 0.16, 0, 0.19, 0.215, 0.012, 0.012, straw_d, c, segs=10)

K.finish()
