import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import casework as C
tk = K.start('washing_machine')
M = tk.mat
c = tk.col('item')

white = M('paint_white', '#F7F7F2', rough=0.35, paint=0.02)
pastel = M('paint_lilac', '#D9C7F0', rough=0.35, paint=0.03)
glass = M('glass_smoked', '#4A4E5A', rough=0.08, paint=0.02)
chrome = M('metal_chrome', '#DDE2E6', rough=0.22, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
btn = M('plastic_cream', '#FFF6EE', rough=0.4, paint=0.02)

parts = []
# cabinet
body = tk.box('cabinet', -0.3, -0.28, 0.04, 0.3, 0.28, 0.8, white, c, bevel=0.03, segs=3)
hole = tk.lathe('hole', [(0.0, 0.0), (0.195, 0.0), (0.195, 0.5), (0.0, 0.5)], (0.0, -0.31, 0.4), white, c, segs=40, resample=0, axis='y')
tk.cut(body, hole)
parts.append(body)
# the steel drum, with its three paddles
parts.append(tk.lathe('drum', [(0.178, 0.02), (0.19, 0.02), (0.19, 0.49), (0.0, 0.49), (0.0, 0.48), (0.178, 0.48)], (0.0, -0.3, 0.4), chrome, c,
                      segs=40, resample=0, axis='y', closed=True))
for a in (90, 210, 330):
    r = math.radians(a)
    parts.append(tk.box('paddle', math.cos(r) * 0.165 - 0.012, -0.24, 0.4 + math.sin(r) * 0.165 - 0.012, math.cos(r) * 0.165 + 0.012, 0.14, 0.4 + math.sin(r) * 0.165 + 0.012, chrome, c, bevel=0.005, segs=2))
D_ = []
# top control panel, slightly pastel
parts.append(tk.box('top', -0.31, -0.3, 0.8, 0.31, 0.3, 0.85, pastel, c, bevel=0.012, segs=2))
# detergent drawer and its seam
parts.append(tk.box('drawer', -0.22, -0.3, 0.68, 0.0, -0.285, 0.76, pastel, c, bevel=0.006, segs=2))
parts.append(tk.box('drawer_hole', -0.2, -0.302, 0.7, -0.02, -0.298, 0.74, dark, c, bevel=0.0, segs=1))
# round porthole door: chrome ring, dark glass
D_.append(tk.lathe('door_ring', [(0.2, 0.0), (0.225, 0.0), (0.228, -0.02), (0.225, -0.03), (0.2, -0.03)],
                      (0.0, -0.3, 0.4), chrome, c, segs=48, resample=0, axis='y', closed=True))
D_.append(tk.lathe('door_glass', [(0.0, 0.0), (0.2, 0.0), (0.2, -0.008), (0.0, -0.008)], (0.0, -0.302, 0.4), glass, c,
                      segs=48, resample=0, axis='y'))
D_.append(tk.box('door_catch', 0.205, -0.335, 0.37, 0.235, -0.3, 0.43, chrome, c, bevel=0.006, segs=2))
K.part('door', D_, kind='door', hinge=(-0.226, -0.305, 0.4), angle=115)
K.inside('drum', (-0.12, -0.25, 0.225), (0.12, 0.15, 0.5))
# control knob on the top panel, and a dial display
parts.append(tk.lathe('knob', [(0.0, 0.0), (0.04, 0.0), (0.045, -0.01), (0.04, -0.03), (0.0, -0.03)], (0.2, -0.3, 0.84), dark, c,
                      segs=24, resample=0, axis='y'))
parts.append(tk.box('display', -0.2, -0.302, 0.8, -0.08, -0.295, 0.84, glass, c, bevel=0.004, segs=2))
for x in (-0.13, -0.06):
    parts.append(tk.blob('btn', (x, -0.3, 0.82), (0.012, 0.006, 0.012), btn, c, rx=90, segs=10, rings=6))
# rubber feet
for x in (-0.24, 0.24):
    for y in (-0.22, 0.22):
        parts.append(tk.cyl('foot', x, y, 0.0, 0.04, 0.025, 0.02, dark, c, segs=12))

tk.join(parts, 'washing_machine')
K.finish()
