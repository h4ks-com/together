import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('dumbbell_iron')
M = tk.mat
c = tk.col('item')
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
iron = M('metal_iron_black', '#34323A', rough=0.6, paint=0.04)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)
# Hex dumbbell: knurled chrome handle between two rubber-coated hexagonal heads with chamfered faces. Bar along x.
R = 0.065
Z = R * 0.866
tk.lathe('Handle', [(0.0, -0.075), (0.015, -0.075), (0.017, -0.055), (0.0165, 0.0), (0.017, 0.055), (0.015, 0.075), (0.0, 0.075)], (0, 0, Z), chrome, c, segs=18, axis='x')
for k in range(9):
    tk.lathe('Knurl', [(0.0168, 0.0), (0.0178, 0.0015), (0.0168, 0.003)], (-0.048 + k * 0.012, 0, Z), chrome, c, segs=18, axis='x', resample=0)
for sx in (-1, 1):
    x0 = sx * 0.075
    prof = [(0.0, 0.0), (0.022, 0.0), (R * 0.85, 0.008), (R, 0.02), (R, 0.075), (R * 0.85, 0.09), (0.0, 0.09)]
    tk.lathe('Head', [(r, h * sx) for (r, h) in (prof if sx > 0 else prof)], (x0, 0, Z), rubber, c, segs=6, axis='x', resample=0)
    tk.lathe('Cap', [(0.0, 0.0), (0.03, 0.0), (0.03, 0.002 * sx), (0.0, 0.002 * sx)], (x0 + sx * 0.09, 0, Z), chrome, c, segs=20, axis='x', resample=0)
K.finish()
