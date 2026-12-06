import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('dumbbell_rack')
M = tk.mat
c = tk.col('item')
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
iron = M('metal_iron_black', '#34323A', rough=0.6, paint=0.04)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)
cols = [M('rubber_neoprene_pink', '#F08FB0', rough=0.9, paint=0.04), M('rubber_neoprene_mint', '#8FD9C0', rough=0.9, paint=0.04), M('rubber_neoprene_lilac', '#C9B7EA', rough=0.9, paint=0.04)]
# A two-tier A-frame rack: angled steel shelves with a lip, on splayed legs, holding three pairs of neoprene dumbbells.
for sx in (-1, 1):
    x = sx * 0.4
    tk.rod('LegFront', (x, -0.2, 0.0), (x, -0.04, 0.62), 0.014, iron, c, segs=12)
    tk.rod('LegBack', (x, 0.2, 0.0), (x, 0.04, 0.62), 0.014, iron, c, segs=12)
    tk.rod('Tie', (x, -0.13, 0.27), (x, 0.13, 0.27), 0.01, iron, c, segs=10)
    for y in (-0.2, 0.2):
        tk.blob('Foot', (x, y, 0.008), (0.022, 0.022, 0.01), rubber, c, segs=12, rings=8)
tk.rod('TopBar', (-0.4, 0.0, 0.62), (0.4, 0.0, 0.62), 0.014, iron, c, segs=12)
for (z, y0) in ((0.27, -0.14), (0.47, -0.09)):
    tk.box('Shelf', -0.41, y0, z, 0.41, y0 + 0.19, z + 0.012, iron, c, bevel=0.004, segs=2)
    tk.box('Lip', -0.41, y0, z, 0.41, y0 + 0.012, z + 0.035, iron, c, bevel=0.003, segs=2)
def dumbbell(x, y, z, m, r):
    prof = [(0.0, -0.095), (r * 0.82, -0.095), (r, -0.086), (r, -0.045), (r * 0.8, -0.036), (0.016, -0.03), (0.015, 0.0), (0.016, 0.03), (r * 0.8, 0.036), (r, 0.045), (r, 0.086), (r * 0.82, 0.095), (0.0, 0.095)]
    tk.lathe('Dumbbell', prof, (x, y, z + r * 0.866), m, c, segs=6, axis='y', resample=0)
for k in range(3):
    r = 0.034 + k * 0.006
    for j in range(2):
        x = -0.3 + k * 0.24 + j * 0.105
        dumbbell(x, -0.045, 0.282 if k < 2 else 0.482, cols[k], r) if k < 2 else dumbbell(x - 0.3, 0.005, 0.482, cols[k], r)
K.finish()
