import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('spice_rack')
M = tk.mat
c = tk.col('item')

wood = M('wood_honey', '#DA9970', rough=0.45, paint=0.05, scale=2)
wood2 = M('wood_pale', '#E8C9A8', rough=0.45, paint=0.05, scale=2)
glass = M('glass_clear', '#E9F4F5', rough=0.05, paint=0.0)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
saffron = M('paint_saffron', '#F2B233', rough=0.7, paint=0.05)
paprika = M('paint_paprika', '#E0603A', rough=0.7, paint=0.05)
cinnamon = M('paint_cinnamon', '#B5713E', rough=0.7, paint=0.05)
herb = M('plant_herb', '#7FB77E', rough=0.7, paint=0.05)

parts = []
# back board with a moulded top, hung on the wall
parts.append(tk.box('board', -0.2, -0.02, 0.0, 0.2, 0.0, 0.36, wood, c, bevel=0.01, segs=2))
parts.append(tk.box('cap', -0.21, -0.06, 0.34, 0.21, 0.0, 0.37, wood, c, bevel=0.012, segs=3))
# two shelves, bevelled, standing proud of the board
for z in (0.1, 0.24):
    parts.append(tk.box('shelf', -0.2, -0.08, z, 0.2, 0.0, z + 0.02, wood2, c, bevel=0.008, segs=2))
    parts.append(tk.box('shelf_lip', -0.2, -0.085, z - 0.01, 0.2, -0.078, z + 0.02, wood2, c, bevel=0.004, segs=2))

def jar(x, z, content):
    # glass jar, turned
    parts.append(tk.lathe('jar', [(0.0, 0.0), (0.03, 0.0), (0.036, 0.008), (0.038, 0.06), (0.036, 0.1), (0.03, 0.105),
                                  (0.0, 0.105)], (x, -0.04, z), glass, c, segs=28))
    # spice inside
    parts.append(tk.lathe('spice', [(0.0, 0.006), (0.027, 0.006), (0.029, 0.02), (0.028, 0.07), (0.0, 0.07)],
                          (x, -0.04, z), content, c, segs=24, resample=0))
    # brass lid
    parts.append(tk.lathe('lid', [(0.0, 0.1), (0.033, 0.1), (0.035, 0.108), (0.028, 0.115), (0.0, 0.116)],
                          (x, -0.04, z), brass, c, segs=28))

for x, content in ((-0.14, saffron), (-0.05, paprika), (0.05, cinnamon), (0.14, herb)):
    jar(x, 0.12, content)
for x, content in ((-0.14, herb), (-0.05, saffron), (0.05, paprika), (0.14, cinnamon)):
    jar(x, 0.26, content)

tk.join(parts, 'spice_rack')
K.finish()
