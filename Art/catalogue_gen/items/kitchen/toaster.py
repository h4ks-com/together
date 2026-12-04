import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('toaster')
M = tk.mat
c = tk.col('item')

red = M('paint_red', '#F4A09A', rough=0.35, paint=0.04)
chrome = M('metal_chrome', '#DDE2E6', rough=0.22, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
inner = M('metal_dark', '#6E6A74', rough=0.5, paint=0.03)

parts = []
# body with rounded edges
parts.append(tk.box('body', -0.14, -0.1, 0.012, 0.14, 0.1, 0.17, red, c, bevel=0.03, segs=3))
# chrome band top and bottom
parts.append(tk.box('band_top', -0.142, -0.102, 0.16, 0.142, 0.102, 0.17, chrome, c, bevel=0.005, segs=2))
parts.append(tk.box('tray', -0.13, -0.09, 0.0, 0.13, 0.09, 0.014, chrome, c, bevel=0.004, segs=2))
# two slots, dark interior with chrome lips
for x0 in (-0.1, 0.02):
    parts.append(tk.box('slot', x0, -0.05, 0.168, x0 + 0.08, 0.05, 0.172, inner, c, bevel=0.0, segs=1))
    parts.append(tk.box('lip', x0 - 0.006, -0.058, 0.166, x0 + 0.086, -0.05, 0.176, chrome, c, bevel=0.002, segs=1))
    parts.append(tk.box('lip', x0 - 0.006, 0.05, 0.166, x0 + 0.086, 0.058, 0.176, chrome, c, bevel=0.002, segs=1))
# side lever
parts.append(tk.box('lever', 0.14, -0.02, 0.06, 0.158, 0.02, 0.1, dark, c, bevel=0.006, segs=2))
# front browning dial and two crumb-dial knobs
parts.append(tk.lathe('dial', [(0.0, 0.0), (0.02, 0.0), (0.022, -0.006), (0.016, -0.012), (0.0, -0.012)],
                      (0.0, -0.1, 0.11), dark, c, segs=20, resample=0, axis='y'))
parts.append(tk.box('dial_ring', -0.05, -0.103, 0.1, 0.05, -0.1, 0.12, chrome, c, bevel=0.003, segs=2))
# rubber feet
for x in (-0.11, 0.11):
    for y in (-0.07, 0.07):
        parts.append(tk.cyl('foot', x, y, 0.0, 0.006, 0.012, 0.012, dark, c, segs=10))

tk.join(parts, 'toaster')
K.finish()
