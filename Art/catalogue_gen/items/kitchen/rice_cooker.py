import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('rice_cooker')
M = tk.mat
c = tk.col('item')

pink = M('paint_pink', '#FFC4D6', rough=0.35, paint=0.04)
cream = M('paint_cream', '#F6E7CF', rough=0.35, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
chrome = M('metal_chrome', '#DDE2E6', rough=0.22, paint=0.03)
glass = M('glass_smoked', '#3E3A44', rough=0.08, paint=0.02)
btn = M('plastic_cream', '#FFF6EE', rough=0.4, paint=0.02)

parts = []
# turned body, slightly tapered, with a rounded foot
parts.append(tk.lathe('body', [(0.0, 0.0), (0.09, 0.0), (0.105, 0.01), (0.112, 0.06), (0.112, 0.13), (0.104, 0.15),
                               (0.0, 0.15)], (0, 0, 0), pink, c, segs=40))
# domed lid in cream with a vent ring
parts.append(tk.lathe('lid', [(0.0, 0.15), (0.1, 0.15), (0.108, 0.158), (0.1, 0.18), (0.07, 0.2), (0.03, 0.208), (0.0, 0.21)],
                      (0, 0, 0), cream, c, segs=40))
parts.append(tk.lathe('vent', [(0.0, 0.208), (0.025, 0.208), (0.03, 0.212), (0.0, 0.214)], (0, 0, 0), dark, c, segs=18, resample=0))
# steam vent button on the lid edge
parts.append(tk.blob('steam_knob', (0.0, 0.0, 0.222), (0.02, 0.02, 0.012), dark, c, segs=14, rings=8))
# carry handle over the top, in the xz plane
parts.append(tk.arc('handle', (0, 0, 0.12), 0.1, 10, 170, 0.008, dark, c, plane='xz', steps=12, segs=10))
# control panel on the front: dark window and three buttons
parts.append(tk.box('panel', -0.05, -0.118, 0.055, 0.05, -0.098, 0.12, cream, c, bevel=0.004, segs=2))
parts.append(tk.box('window', -0.03, -0.12, 0.085, 0.03, -0.11, 0.11, glass, c, bevel=0.002, segs=1))
for x in (-0.035, 0.0, 0.035):
    parts.append(tk.blob('btn', (x, -0.122, 0.064), (0.01, 0.005, 0.01), btn, c, rx=90, segs=10, rings=6))
# rubber feet
for a in (30, 150, 210, 330):
    r = math.radians(a)
    parts.append(tk.cyl('foot', 0.075 * math.cos(r), 0.075 * math.sin(r), 0.0, 0.008, 0.016, 0.014, dark, c, segs=10))

tk.join(parts, 'rice_cooker')
K.finish()
