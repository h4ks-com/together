import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('frame_wall_ornate')
M = tk.mat
c = tk.col('item')

gold = M('metal_gold', '#E8C872', rough=0.3, paint=0.05)
gold_d = M('metal_gold_dark', '#C9A24E', rough=0.35, paint=0.05)
photo = M('photo_slot', '#D9D9D9', paint=0.0, rough=0.8)

W, H, z0 = 0.8, 0.6, 0.0
bw = 0.07
y0, y1 = -0.04, 0.012
# the main moulded frame: a stepped section on each side, built from bevelled bars
tk.box('top', -W / 2, y0, z0 + H - bw, W / 2, y1, z0 + H, gold, c, bevel=0.01, segs=3)
tk.box('bot', -W / 2, y0, z0, W / 2, y1, z0 + bw, gold, c, bevel=0.01, segs=3)
tk.box('L', -W / 2, y0, z0, -W / 2 + bw, y1, z0 + H, gold, c, bevel=0.01, segs=3)
tk.box('R', W / 2 - bw, y0, z0, W / 2, y1, z0 + H, gold, c, bevel=0.01, segs=3)
# outer ogee bead, proud of the frame face
for (a, b, cc, d) in ((-W / 2 - 0.012, W / 2 + 0.012, z0 + H + 0.002, z0 + H + 0.03), (-W / 2 - 0.012, W / 2 + 0.012, z0 - 0.03, z0 - 0.002)):
    tk.box('bead', a, -0.05, cc if d > cc else d, b, -0.04, d if d > cc else cc, gold_d, c, bevel=0.008, segs=3)
for s in (-1, 1):
    tk.box('bead_side', s * (W / 2) - 0.012 if s > 0 else -W / 2 - 0.012, -0.05, z0 - 0.002, s * (W / 2) + 0.012 if s > 0 else -W / 2 + 0.012, -0.04, z0 + H + 0.002, gold_d, c, bevel=0.008, segs=3)
# inner lip and a thin twisted gold cord along the opening
ix, iz0, iz1, lw = W / 2 - bw, z0 + bw, z0 + H - bw, 0.014
tk.box('lip_t', -ix, -0.05, iz1 - lw, ix, -0.036, iz1, gold_d, c, bevel=0.003, segs=2)
tk.box('lip_b', -ix, -0.05, iz0, ix, -0.036, iz0 + lw, gold_d, c, bevel=0.003, segs=2)
tk.box('lip_L', -ix, -0.05, iz0, -ix + lw, -0.036, iz1, gold_d, c, bevel=0.003, segs=2)
tk.box('lip_R', ix - lw, -0.05, iz0, ix, -0.036, iz1, gold_d, c, bevel=0.003, segs=2)
cord = [(-ix + 0.006, -0.03, iz0 + 0.006), (ix - 0.006, -0.03, iz0 + 0.006), (ix - 0.006, -0.03, iz1 - 0.006), (-ix + 0.006, -0.03, iz1 - 0.006)]
tk.tube_path('cord', cord, 0.006, gold, c, segs=10, closed=True)
# corner rosettes and scrolls, mid-edge cartouches
for (x, z) in ((-W / 2 - 0.004, z0 + H + 0.004), (W / 2 + 0.004, z0 + H + 0.004), (-W / 2 - 0.004, z0 - 0.004), (W / 2 + 0.004, z0 - 0.004)):
    tk.blob('rosette', (x, -0.05, z), (0.04, 0.02, 0.04), gold, c, segs=14, rings=8)
    tk.arc('scroll', (x + (0.03 if x < 0 else -0.03), -0.05, z + (0.03 if z > H / 2 else -0.03)), 0.022, 0, 360, 0.007, gold, c, plane='xz', steps=20, segs=8)
for (x, z) in ((0, z0 + H + 0.004), (0, z0 - 0.004)):
    tk.blob('cartouche', (x, -0.05, z), (0.05, 0.02, 0.025), gold_d, c, segs=14, rings=8)
for x in (-W / 2 - 0.004, W / 2 + 0.004):
    tk.blob('cartouche_side', (x, -0.05, z0 + H / 2), (0.02, 0.02, 0.045), gold_d, c, segs=12, rings=8)

# the picture area
tk.flat('photo', (0, -0.005, z0 + H / 2), (1, 0, 0), (0, 0, 1),
        [('rect', 0, 0, 2 * ix - 2 * lw - 0.004, H - 2 * bw - 2 * lw - 0.004, photo)], c)

K.finish()
