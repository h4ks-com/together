import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('barbell')
M = tk.mat
c = tk.col('item')
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
iron = M('metal_iron_black', '#34323A', rough=0.6, paint=0.04)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)
red = M('rubber_plate_rose', '#E0728C', rough=0.8, paint=0.03)
blue = M('rubber_plate_sky', '#7FB6E6', rough=0.8, paint=0.03)
# Olympic bar lying on its plates: 28 mm shaft with knurled grips, 50 mm sleeves, a big and a small bumper plate each side, spring collars.
PR = 0.225
Z = PR
tk.lathe('Shaft', [(0.0, -0.66), (0.014, -0.66), (0.014, 0.66), (0.0, 0.66)], (0, 0, Z), chrome, c, segs=16, axis='x', resample=0)
for sx in (-1, 1):
    for k in range(12):
        tk.lathe('Knurl', [(0.0142, 0.0), (0.0152, 0.004), (0.0142, 0.008)], (sx * (0.2 + k * 0.022), 0, Z), chrome, c, segs=14, axis='x', resample=0)
    tk.lathe('Shoulder', [(0.0, 0.0), (0.035, 0.0), (0.035, 0.03 * sx), (0.0, 0.03 * sx)], (sx * 0.66, 0, Z), chrome, c, segs=24, axis='x', resample=0)
    tk.lathe('Sleeve', [(0.0, 0.0), (0.025, 0.0), (0.025, 0.21 * sx), (0.0, 0.21 * sx)], (sx * 0.69, 0, Z), chrome, c, segs=24, axis='x', resample=0)
    for (x, r, t, m) in ((0.69, PR, 0.045, red), (0.74, 0.18, 0.035, blue)):
        prof = [(0.026, 0.0), (0.06, 0.0), (0.07, 0.008), (r - 0.03, 0.008), (r - 0.02, 0.0), (r, 0.004), (r, t - 0.004), (r - 0.02, t), (r - 0.03, t - 0.008), (0.07, t - 0.008), (0.06, t), (0.026, t)]
        tk.lathe('Plate', [(rr, h * sx) for (rr, h) in prof], (sx * x, 0, Z), m, c, segs=40, axis='x', resample=0, closed=True)
    tk.lathe('Collar', [(0.026, 0.0), (0.04, 0.0), (0.04, 0.03 * sx), (0.026, 0.03 * sx)], (sx * 0.78, 0, Z), iron, c, segs=20, axis='x', resample=0, closed=True)
K.finish()
