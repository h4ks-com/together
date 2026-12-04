import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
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
    tk.box('drawer_front_%d' % (k + 1), dl0, fy - 0.01, z0, dl1, fy + 0.012, z1, pale, c, bevel=0.01, segs=3)
    # rectangular wooden pulls, a bar sitting in a small recess
    hz = (z0 + z1) / 2
    tk.rod('handle_%d' % (k + 1), ((dl0 + dl1) / 2 - 0.06, fy - 0.028, hz), ((dl0 + dl1) / 2 + 0.06, fy - 0.028, hz), 0.006, metal, c, segs=8)
    tk.rod('handle_post_L_%d' % (k + 1), ((dl0 + dl1) / 2 - 0.06, fy - 0.01, hz), ((dl0 + dl1) / 2 - 0.06, fy - 0.028, hz), 0.004, metal, c, segs=6)
    tk.rod('handle_post_R_%d' % (k + 1), ((dl0 + dl1) / 2 + 0.06, fy - 0.01, hz), ((dl0 + dl1) / 2 + 0.06, fy - 0.028, hz), 0.004, metal, c, segs=6)

# cubbies: a pale tray at the front of each opening
tk.box('cubby_back', -0.01, D / 2 - 0.03, B + 0.02, W / 2 - 0.03, D / 2 - 0.01, H - 0.05, oak_d, c, bevel=0.003, segs=2)

# four turned legs, each a small bun foot
for x in (-W / 2 + 0.06, W / 2 - 0.06):
    for y in (-D / 2 + 0.05, D / 2 - 0.05):
        tk.lathe('leg', [(0.0, 0.0), (0.018, 0.0), (0.022, 0.01), (0.014, 0.024), (0.02, 0.04), (0.024, 0.06), (0.0, 0.08)],
                 (x, y, 0.0), oak_d, c, segs=18)

K.finish()
