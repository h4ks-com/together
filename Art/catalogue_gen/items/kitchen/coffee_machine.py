import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('coffee_machine')
M = tk.mat
c = tk.col('item')

mint = M('paint_mint', '#BFE8D6', rough=0.4, paint=0.04)
steel = M('metal_steel', '#C9CCD2', rough=0.3, paint=0.03)
chrome = M('metal_chrome', '#DDE2E6', rough=0.22, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
glass = M('glass_smoked', '#3E3A44', rough=0.08, paint=0.02)
btn = M('plastic_cream', '#FFF6EE', rough=0.4, paint=0.02)

parts = []
# main body and top shelf
parts.append(tk.box('body', -0.15, -0.13, 0.03, 0.15, 0.13, 0.30, mint, c, bevel=0.02, segs=3))
parts.append(tk.box('top', -0.16, -0.14, 0.28, 0.16, 0.14, 0.32, mint, c, bevel=0.02, segs=3))
# water tank bulging out at the back
parts.append(tk.box('tank', -0.12, 0.08, 0.06, 0.12, 0.15, 0.24, mint, c, bevel=0.02, segs=3))
parts.append(tk.box('tank_lid', -0.1, 0.09, 0.24, 0.1, 0.14, 0.255, dark, c, bevel=0.004, segs=2))
# drip tray and grille
parts.append(tk.box('drip', -0.12, -0.11, 0.0, 0.12, 0.09, 0.02, steel, c, bevel=0.004, segs=2))
parts.append(tk.box('grille', -0.1, -0.09, 0.02, 0.1, 0.07, 0.024, dark, c, bevel=0.0, segs=1))
# group head with a chrome bezel and the portafilter
parts.append(tk.box('head', -0.07, -0.17, 0.14, 0.07, -0.12, 0.2, chrome, c, bevel=0.01, segs=2))
parts.append(tk.lathe('cup', [(0.0, 0.0), (0.03, 0.0), (0.034, -0.02), (0.03, -0.035), (0.02, -0.035), (0.0, -0.035)],
                      (0.0, -0.17, 0.15), steel, c, segs=24, resample=0, axis='y'))
parts.append(tk.rod('handle', (0.0, -0.2, 0.15), (0.0, -0.265, 0.15), 0.011, dark, c, segs=10))
# front control panel with display and three buttons
parts.append(tk.box('panel', -0.1, -0.135, 0.205, 0.1, -0.12, 0.275, dark, c, bevel=0.004, segs=2))
parts.append(tk.box('display', -0.07, -0.14, 0.22, 0.07, -0.13, 0.26, glass, c, bevel=0.003, segs=2))
for x in (-0.06, 0.0, 0.06):
    parts.append(tk.blob('btn', (x, -0.138, 0.19), (0.013, 0.006, 0.013), btn, c, rx=90, segs=10, rings=6))
# steam wand on the right
parts.append(tk.tube_path('wand', [(0.15, -0.03, 0.1), (0.19, -0.03, 0.1), (0.2, -0.03, 0.06), (0.2, -0.03, 0.03)],
                          0.007, chrome, c, segs=8))
# rubber feet
for x in (-0.12, 0.12):
    for y in (-0.1, 0.1):
        parts.append(tk.cyl('foot', x, y, 0.0, 0.006, 0.012, 0.012, dark, c, segs=10))

tk.join(parts, 'coffee_machine')
K.finish()
