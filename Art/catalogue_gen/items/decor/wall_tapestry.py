import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('wall_tapestry')
M = tk.mat
c = tk.col('item')

cloth = M('fabric_tapestry_sage', '#AFC9B8', rough=1.0, paint=0.05, scale=12)
moon = M('fabric_tapestry_cream', '#FBF0DC', rough=1.0, paint=0.03, scale=12)
navy = M('fabric_tapestry_indigo', '#4A4E7A', rough=1.0, paint=0.04, scale=12)
star = M('fabric_tapestry_gold', '#E8C77A', rough=1.0, paint=0.03, scale=12)
wood = M('wood_tapestry_rod', '#9A6B45', rough=0.5, paint=0.05, scale=6)
tassel = M('fabric_tapestry_tassel', '#F7E7C9', rough=1.0, paint=0.02, scale=30)

W, H = 0.9, 1.2
# the tapestry body, a little padded
tk.box('tapestry_body', -W / 2, -0.012, 0.0, W / 2, 0.012, H, cloth, c, bevel=0.006, segs=2)
# the design on the front: a crescent moon among stars, painted flat
tk.flat('tapestry_design', (0, -0.0135, H / 2), (1, 0, 0), (0, 0, 1), [
    ('rect', 0, 0, W - 0.08, H - 0.08, navy),
    ('disc', 0.0, 0.12, 0.2, 0.2, moon),
    ('disc', 0.07, 0.16, 0.18, 0.18, navy),
    ('disc', -0.25, -0.3, 0.025, 0.025, star),
    ('disc', 0.22, -0.2, 0.02, 0.02, star),
    ('disc', -0.18, 0.35, 0.018, 0.018, star),
    ('disc', 0.3, 0.38, 0.022, 0.022, star),
    ('disc', 0.0, -0.45, 0.3, 0.045, moon),
], c)
# a hanging rod through a sleeve at the top, with knobbed ends
tk.rod('tapestry_rod', (-W / 2 - 0.05, 0.0, H - 0.04), (W / 2 + 0.05, 0.0, H - 0.04), 0.011, wood, c, segs=10)
for x in (-W / 2 - 0.06, W / 2 + 0.06):
    tk.blob('rod_knob', (x, 0.0, H - 0.04), (0.02, 0.02, 0.02), wood, c, segs=12, rings=8)
# bottom tassels
for k in range(7):
    x = -W / 2 + 0.1 + k * (W - 0.2) / 6
    tk.rod('tassel_cord%d' % k, (x, -0.02, 0.0), (x, -0.02, -0.05), 0.003, tassel, c, segs=5)
    tk.blob('tassel%d' % k, (x, -0.02, -0.06), (0.012, 0.012, 0.03), tassel, c, segs=8, rings=6)

K.finish()
