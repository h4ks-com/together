import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('ottoman_tufted')
M = tk.mat
c = tk.col('item')

rose = M('fabric_rose_dusty', '#C98D9A', paint=0.06, scale=5)
rose_dk = M('fabric_rose_shadow', '#B77B88', paint=0.06, scale=5)
wood = M('wood_walnut', '#9A6A4A', rough=0.6, paint=0.04, scale=3)
brass = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)
parts = []

# upholstered box with soft corners
parts.append(tk.soft('body', -0.33, -0.33, 0.1, 0.33, 0.33, 0.42, rose, c, r=0.1, puff=0.06, cuts=9))
# tufts: a 3 by 3 grid of buttons pressed into the top, each with a dimple
for ix in (-0.2, 0.0, 0.2):
    for iy in (-0.2, 0.0, 0.2):
        parts.append(tk.blob('tuft', (ix, iy, 0.415), (0.018, 0.018, 0.012), rose_dk, c, segs=10, rings=6))
# piping around the top edge
pts = [(-0.31, -0.31, 0.415), (0.31, -0.31, 0.415), (0.31, 0.31, 0.415), (-0.31, 0.31, 0.415)]
parts.append(tk.tube_path('piping', pts, 0.0045, rose_dk, c, segs=8, closed=True))
# turned walnut feet with brass caps
foot = [(0.0, 0.0), (0.02, 0.0), (0.022, 0.01), (0.016, 0.03), (0.024, 0.055), (0.012, 0.08), (0.0, 0.085)]
for x in (-0.27, 0.27):
    for y in (-0.27, 0.27):
        parts.append(tk.lathe('foot', foot, (x, y, 0.0), wood, c, segs=14, resample=3))
        parts.append(tk.cyl('cap', x, y, 0.0, 0.006, 0.024, 0.024, brass, c, segs=14))

tk.join(parts, 'ottoman_tufted')
K.finish()
