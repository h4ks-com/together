import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import casework as C
tk = K.start('tv_stand')
M = tk.mat
c = tk.col('item')

oak = M('wood_oak', '#D6A77A', scale=2)
oak_d = M('wood_oak_dark', '#BE8D60', scale=2)
pale = M('paint_cream', '#F6EFE2', paint=0.03)
metal = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)

W, D, H = 1.6, 0.42, 0.5
LEG = 0.08
B = LEG
# top, sides, base
tk.box('top', -W / 2 - 0.01, -D / 2 - 0.01, H - 0.03, W / 2 + 0.01, D / 2 + 0.01, H, oak, c, bevel=0.012, segs=4)
tk.box('side_L', -W / 2 + 0.01, -D / 2 + 0.01, B, -W / 2 + 0.03, D / 2 - 0.01, H - 0.03, oak, c, bevel=0.008, segs=3)
tk.box('side_R', W / 2 - 0.03, -D / 2 + 0.01, B, W / 2 - 0.01, D / 2 - 0.01, H - 0.03, oak, c, bevel=0.008, segs=3)
tk.box('base', -W / 2 + 0.03, -D / 2 + 0.01, B, W / 2 - 0.03, D / 2 - 0.01, B + 0.025, oak, c, bevel=0.008, segs=3)
tk.box('back', -W / 2 + 0.03, D / 2 - 0.025, B, W / 2 - 0.03, D / 2 - 0.01, H - 0.03, oak_d, c, bevel=0.004, segs=2)

# two drawers on the left, two open cubbies on the right with a shelf
tk.box('shelf', -0.03, -D / 2 + 0.01, B + 0.2, W / 2 - 0.03, D / 2 - 0.01, B + 0.225, oak, c, bevel=0.006, segs=2)
tk.box('cubby_div', -0.03, -D / 2 + 0.01, B, -0.01, D / 2 - 0.01, H - 0.03, oak, c, bevel=0.006, segs=2)
fy = -D / 2 - 0.005
dl0, dl1 = -W / 2 + 0.035, -0.04
for k, (z0, z1) in enumerate(((B + 0.03, B + 0.2 - 0.01), (B + 0.225 + 0.01, H - 0.04))):
    C.drawer('drawer_%d' % (k + 1), dl0, dl1, z0, z1, fy + 0.012, D - 0.07, pale, oak_d, c, t=0.022, pull=metal, pull_kind='bar', bev=0.01)
K.inside('cubby_low', (0.0, -D / 2 + 0.02, B + 0.025), (W / 2 - 0.04, D / 2 - 0.035, B + 0.195))
K.inside('cubby_high', (0.0, -D / 2 + 0.02, B + 0.225), (W / 2 - 0.04, D / 2 - 0.035, H - 0.035))

# cubbies: a pale tray at the front of each opening
tk.box('cubby_back', -0.01, D / 2 - 0.03, B + 0.02, W / 2 - 0.03, D / 2 - 0.01, H - 0.05, oak_d, c, bevel=0.003, segs=2)

# four turned legs, each a small bun foot
for x in (-W / 2 + 0.06, W / 2 - 0.06):
    for y in (-D / 2 + 0.05, D / 2 - 0.05):
        tk.lathe('leg', [(0.0, 0.0), (0.018, 0.0), (0.022, 0.01), (0.014, 0.024), (0.02, 0.04), (0.024, 0.06), (0.0, 0.08)],
                 (x, y, 0.0), oak_d, c, segs=18)

K.finish()
