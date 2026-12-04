import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('fridge_retro')
M = tk.mat
c = tk.col('item')

mint = M('paint_mint', '#BFE8D6', rough=0.4, paint=0.04)
chrome = M('metal_chrome', '#DDE2E6', rough=0.25, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)

parts = []
# carcass, rounded
parts.append(tk.box('body', -0.3, -0.3, 0.04, 0.3, 0.3, 1.58, mint, c, bevel=0.025, segs=3))
# chrome top rim
parts.append(tk.box('top', -0.31, -0.31, 1.56, 0.31, 0.31, 1.6, chrome, c, bevel=0.012, segs=2))
# freezer door (top) and fridge door (bottom), proud of the carcass, gap between them
parts.append(tk.box('door_top', -0.29, -0.33, 1.2, 0.29, -0.3, 1.55, mint, c, bevel=0.02, segs=3))
parts.append(tk.box('door_bot', -0.29, -0.33, 0.07, 0.29, -0.3, 1.17, mint, c, bevel=0.02, segs=3))
# chrome pull handles on standoffs
for z0, z1 in ((1.28, 1.46), (0.86, 1.08)):
    parts.append(tk.rod('handle', (0.22, -0.36, z0), (0.22, -0.36, z1), 0.013, chrome, c, segs=10))
    for z in (z0, z1):
        parts.append(tk.rod('stand', (0.22, -0.3, z), (0.22, -0.36, z), 0.008, chrome, c, segs=8))
# small retro badge strip on the freezer door
parts.append(tk.box('badge', -0.12, -0.345, 1.42, 0.12, -0.33, 1.44, chrome, c, bevel=0.004, segs=2))
# rounded feet
for x in (-0.22, 0.22):
    for y in (-0.22, 0.22):
        parts.append(tk.cyl('foot', x, y, 0.0, 0.05, 0.025, 0.02, dark, c, segs=12))

tk.join(parts, 'fridge_retro')
K.finish()
