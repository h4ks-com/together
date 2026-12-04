import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('armchair_velvet')
M = tk.mat
c = tk.col('item')

velvet = M('fabric_velvet_pink', '#F2A7B8', paint=0.06, scale=5)
velvet_deep = M('fabric_velvet_rose', '#E68FA5', paint=0.06, scale=5)
wood = M('wood_walnut', '#9A6A4A', rough=0.6, paint=0.04, scale=3)
parts = []

# seat base, a rounded box of upholstery sitting on the frame
parts.append(tk.soft('base', -0.4, -0.34, 0.14, 0.4, 0.34, 0.32, velvet, c, r=0.07, puff=0.0, cuts=7))
# seat cushion, plump with a puffy top
parts.append(tk.soft('seat', -0.31, -0.29, 0.3, 0.31, 0.2, 0.41, velvet, c, r=0.07, puff=0.035, cuts=9))
# rolled arms, one each side
for s in (-1, 1):
    x0, x1 = (-0.43, -0.3) if s < 0 else (0.3, 0.43)
    parts.append(tk.soft('arm', x0, -0.34, 0.14, x1, 0.34, 0.6, velvet, c, r=0.09, puff=0.025, cuts=9))
    # arm top roll seam
    parts.append(tk.tube_path('seam', [(x0 + 0.065 if s < 0 else x1 - 0.065, -0.3, 0.61),
                                       (x0 + 0.065 if s < 0 else x1 - 0.065, 0.3, 0.61)],
                              0.0045, velvet_deep, c, segs=8))
# tall back with a soft crown
parts.append(tk.soft('back', -0.36, 0.14, 0.3, 0.36, 0.36, 0.86, velvet, c, r=0.12, puff=0.045, cuts=9))
# buttons on the back, tufted
for ix in (-0.18, 0.0, 0.18):
    for iz in (0.5, 0.7):
        parts.append(tk.blob('button', (ix, 0.36, iz), (0.016, 0.014, 0.016), velvet_deep, c, segs=10, rings=6))
# turned walnut feet
foot = [(0.0, 0.0), (0.018, 0.0), (0.02, 0.01), (0.015, 0.035), (0.026, 0.075), (0.013, 0.115), (0.016, 0.135), (0.0, 0.142)]
for x in (-0.34, 0.34):
    for y in (-0.26, 0.26):
        parts.append(tk.lathe('foot', foot, (x, y, 0.0), wood, c, segs=16, resample=3))

tk.join(parts, 'armchair_velvet')
K.finish()
