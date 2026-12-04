import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('dresser_drawers')
M = tk.mat
c = tk.col('item')

cream = M('paint_cream', '#F6EFE2', paint=0.03)
cream_d = M('paint_cream_dark', '#E9DCC4', paint=0.03)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
wood_c = M('wood_caramel', '#CC9367', scale=2)

W, D, H = 1.1, 0.5, 0.95
LEG = 0.1           # height of the turned legs
B = LEG             # carcass starts above the legs
# top (overhanging) and the carcass
tk.box('top', -W / 2 - 0.02, -D / 2 - 0.02, H - 0.035, W / 2 + 0.02, D / 2 + 0.01, H, wood_c, c, bevel=0.014, segs=4)
tk.box('carcass_L', -W / 2 + 0.02, -D / 2 + 0.02, B, -W / 2 + 0.04, D / 2 - 0.02, H - 0.035, cream, c, bevel=0.01, segs=3)
tk.box('carcass_R', W / 2 - 0.04, -D / 2 + 0.02, B, W / 2 - 0.02, D / 2 - 0.02, H - 0.035, cream, c, bevel=0.01, segs=3)
tk.box('back', -W / 2 + 0.04, D / 2 - 0.035, B, W / 2 - 0.04, D / 2 - 0.02, H - 0.035, cream_d, c, bevel=0.004, segs=2)
tk.box('bottom', -W / 2 + 0.02, -D / 2 + 0.02, B, W / 2 - 0.02, D / 2 - 0.02, B + 0.02, cream, c, bevel=0.008, segs=2)

# four drawers, each its own front panel with a bevelled edge and a centre cup pull
zs = [B + 0.02]
inner_h = (H - 0.035) - (B + 0.02)
n = 4
step = inner_h / n
for k in range(n):
    z0 = B + 0.02 + step * k + 0.006
    z1 = B + 0.02 + step * (k + 1) - 0.006
    fy = -D / 2 - 0.012
    tk.box('drawer_front', -W / 2 + 0.06, fy, z0, W / 2 - 0.06, -D / 2 + 0.02, z1, cream, c, bevel=0.01, segs=3)
    # a tiny inner box so the drawer reads as a box when pulled
    tk.box('drawer_box', -W / 2 + 0.07, -D / 2 + 0.03, z0 + 0.01, W / 2 - 0.07, D / 2 - 0.05, z1 - 0.01, cream_d, c, bevel=0.004, segs=2)
    cz = (z0 + z1) / 2
    tk.lathe('pull', [(0.0, 0.0), (0.012, 0.0), (0.008, 0.01), (0.012, 0.02), (0.018, 0.026), (0.016, 0.034), (0.0, 0.036)],
             (0.0, -D / 2 - 0.012 - 0.024, cz + 0.02), brass, c, segs=20, axis='y')
    tk.rod('pull_stem', (-0.02, -D / 2 - 0.02, cz + 0.02), (-0.02, -D / 2 - 0.035, cz + 0.02), 0.005, brass, c, segs=6)

# turned legs with a ring at the top and a bun foot
for x in (-W / 2 + 0.06, W / 2 - 0.06):
    for y in (-D / 2 + 0.06, D / 2 - 0.06):
        tk.lathe('leg', [(0.0, 0.0), (0.02, 0.0), (0.024, 0.012), (0.016, 0.025), (0.022, 0.05), (0.028, 0.07), (0.02, 0.088), (0.0, 0.1)],
                 (x, y, 0.0), wood_c, c, segs=20)

K.finish()
