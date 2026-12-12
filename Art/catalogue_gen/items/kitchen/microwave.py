import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import casework as C
tk = K.start('microwave')
M = tk.mat
c = tk.col('item')

pink = M('paint_pink', '#FFC4D6', rough=0.4, paint=0.04)
pink2 = M('paint_pink_dark', '#F2A7BE', rough=0.4, paint=0.03)
glass = M('glass_smoked', '#3E3A44', rough=0.08, paint=0.02)
chrome = M('metal_chrome', '#DDE2E6', rough=0.22, paint=0.03)
btn = M('plastic_cream', '#FFF6EE', rough=0.4, paint=0.02)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)

parts = []
# body
body = tk.box('body', -0.25, -0.2, 0.0, 0.25, 0.2, 0.3, pink, c, bevel=0.02, segs=3)
body.data.materials.append(btn)
hole = tk.box('hole', -0.225, -0.23, 0.035, 0.075, 0.175, 0.265, btn, c)
tk.cut(body, hole)
parts.append(body)
# the glass plate on its ring
K.piece('turntable', [tk.lathe('plate', [(0.0, 0.0), (0.12, 0.0), (0.128, 0.004), (0.13, 0.009), (0.0, 0.006)], (-0.075, -0.01, 0.04), glass, c, segs=36, resample=0)],
        origin=(-0.075, -0.01, 0.04))
parts.append(tk.lathe('plate_ring', [(0.07, 0.0), (0.078, 0.0), (0.078, 0.005), (0.07, 0.005)], (-0.075, -0.01, 0.035), btn, c, segs=24, resample=0, closed=True))
D_ = []
# top vent slats
for i in range(4):
    x = -0.18 + i * 0.09
    parts.append(tk.box('vent', x, -0.12, 0.3, x + 0.04, 0.12, 0.306, dark, c, bevel=0.003, segs=1))
# door (left) with dark window inset
D_.append(tk.box('door', -0.24, -0.22, 0.025, 0.08, -0.2, 0.275, pink, c, bevel=0.01, segs=2))
D_.append(tk.box('window', -0.22, -0.225, 0.05, 0.06, -0.22, 0.25, glass, c, bevel=0.004, segs=2))
# chrome door bar handle
D_.append(tk.rod('bar', (0.06, -0.25, 0.05), (0.06, -0.25, 0.25), 0.008, chrome, c, segs=8))
for z in (0.05, 0.25):
    D_.append(tk.rod('stand', (0.06, -0.22, z), (0.06, -0.25, z), 0.006, chrome, c, segs=6))
D_.append(tk.box('door_inner', -0.22, -0.2, 0.04, 0.07, -0.196, 0.26, glass, c))
K.part('door', D_, kind='door', hinge=(-0.24, -0.21, 0.025), angle=110)
K.inside('plate', (-0.19, -0.13, 0.05), (0.04, 0.11, 0.25))
# control panel on the right with a dial and button grid
parts.append(tk.box('panel', 0.1, -0.22, 0.025, 0.23, -0.2, 0.275, pink2, c, bevel=0.006, segs=2))
parts.append(tk.blob('dial', (0.165, -0.228, 0.23), (0.03, 0.012, 0.03), dark, c, rx=90, segs=18, rings=10))
for row in range(4):
    for col in range(2):
        x = 0.135 + col * 0.06
        z = 0.2 - row * 0.04
        parts.append(tk.blob('btn', (x, -0.226, z), (0.011, 0.006, 0.011), btn, c, rx=90, segs=10, rings=6))
# display window
parts.append(tk.box('display', 0.12, -0.2, 0.2, 0.2, -0.195, 0.27, glass, c, bevel=0.003, segs=1))

tk.join(parts, 'microwave')
K.finish()
