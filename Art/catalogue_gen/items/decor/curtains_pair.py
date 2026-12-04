import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('curtains_pair')
M = tk.mat
c = tk.col('item')

fab = M('fabric_curtain_lilac', '#D7C6F0', rough=1.0, paint=0.05, scale=5)
trim = M('fabric_curtain_cream', '#FBF4EA', rough=1.0, paint=0.03, scale=20)
brass = M('metal_curtain_brass', '#D8A95B', rough=0.3, paint=0.03, scale=10)

TOP = 2.1
# two drapes, hung from the rod, pulled back to the sides
tk.drape('curtain_left', -1.12, 0.0, -0.22, 0.0, 0.0, TOP, fab, c, folds=5, amp=0.07, n=72)
tk.drape('curtain_right', 0.22, 0.0, 1.12, 0.0, 0.0, TOP, fab, c, folds=5, amp=0.07, n=72)
# cream hem bands at the bottom edge of each drape
tk.box('hem_left', -1.13, -0.012, 0.0, -0.21, 0.012, 0.05, trim, c, bevel=0.004, segs=2)
tk.box('hem_right', 0.21, -0.012, 0.0, 1.13, 0.012, 0.05, trim, c, bevel=0.004, segs=2)
# tie-backs
tk.arc('tieback_l', (-0.2, -0.05, 1.1), 0.12, 0, 180, 0.012, trim, c, plane='xz', steps=10, segs=6)
tk.arc('tieback_r', (0.2, -0.05, 1.1), 0.12, 0, 180, 0.012, trim, c, plane='xz', steps=10, segs=6)

# the rod and its finials
RZ = TOP + 0.04
tk.rod('curtain_rod', (-1.25, 0.04, RZ), (1.25, 0.04, RZ), 0.014, brass, c, segs=12)
for x in (-1.27, 1.27):
    tk.blob('finial', (x, 0.04, RZ), (0.03, 0.03, 0.03), brass, c, segs=14, rings=10)
# rings along the rod
for k in range(12):
    x = -1.1 + k * 0.2
    tk.lathe('ring%d' % k, [(0.02, 0.0), (0.026, 0.0), (0.026, 0.008), (0.02, 0.008)],
             (x, 0.04, RZ), brass, c, segs=16, resample=0, closed=True)
# wall brackets
for x in (-1.25, 1.25):
    tk.rod('bracket', (x, 0.04, RZ), (x, 0.09, RZ - 0.02), 0.01, brass, c, segs=8)

K.finish()
