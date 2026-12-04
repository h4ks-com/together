import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('stove_retro')
M = tk.mat
c = tk.col('item')

cream = M('paint_cream', '#F6E7CF', rough=0.35, paint=0.03)
steel = M('metal_steel', '#C9CCD2', rough=0.3, paint=0.03)
chrome = M('metal_chrome', '#DDE2E6', rough=0.22, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
glass = M('glass_smoked', '#4A4550', rough=0.08, paint=0.02)
knobc = M('plastic_cream', '#FFF6EE', rough=0.4, paint=0.02)

parts = []
# carcass and legs
parts.append(tk.box('carcass', -0.44, -0.29, 0.12, 0.44, 0.29, 0.86, cream, c, bevel=0.02, segs=3))
for x in (-0.4, 0.4):
    for y in (-0.24, 0.24):
        parts.append(tk.cyl('foot', x, y, 0.0, 0.12, 0.024, 0.02, dark, c, segs=12))
# steel hob
parts.append(tk.box('hob', -0.45, -0.3, 0.86, 0.45, 0.3, 0.875, steel, c, bevel=0.01, segs=2))
# four burner rings, turned
for (x, y) in ((-0.2, 0.1), (0.2, 0.1), (-0.2, -0.1), (0.2, -0.1)):
    parts.append(tk.lathe('burner', [(0.05, 0.875), (0.09, 0.876), (0.1, 0.882), (0.09, 0.889), (0.05, 0.89), (0.045, 0.882)],
                          (x, y, 0), dark, c, segs=32, resample=0, closed=True))
# front control panel with four knobs (knobs turned along -y)
parts.append(tk.box('panel', -0.44, -0.33, 0.72, 0.44, -0.3, 0.84, cream, c, bevel=0.01, segs=2))
for x in (-0.3, -0.1, 0.1, 0.3):
    parts.append(tk.lathe('knob', [(0.0, 0.0), (0.045, 0.0), (0.05, -0.01), (0.04, -0.04), (0.03, -0.05), (0.0, -0.05)],
                          (x, -0.33, 0.79), knobc, c, segs=20, resample=0, axis='y'))
# oven door, glass window, chrome bar handle
parts.append(tk.box('oven_door', -0.4, -0.33, 0.1, 0.4, -0.3, 0.7, cream, c, bevel=0.012, segs=3))
parts.append(tk.box('oven_glass', -0.3, -0.345, 0.25, 0.3, -0.33, 0.6, glass, c, bevel=0.01, segs=2))
parts.append(tk.rod('handle', (-0.3, -0.37, 0.66), (0.3, -0.37, 0.66), 0.018, chrome, c, segs=10))
for x in (-0.3, 0.3):
    parts.append(tk.rod('stand', (x, -0.33, 0.66), (x, -0.37, 0.66), 0.011, chrome, c, segs=8))

tk.join(parts, 'stove_retro')
K.finish()
