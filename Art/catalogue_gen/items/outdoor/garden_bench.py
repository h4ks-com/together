import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('garden_bench')
M = tk.mat
c = tk.col('item')
iron = M('metal_iron_white', '#F2F2EE', rough=0.45, paint=0.02)
parts = []
# seat slats running across the bench, rounded edges
for i in range(6):
    y0 = -0.24 + i * 0.085
    parts.append(tk.box('slat', -0.7, y0, 0.4, 0.7, y0 + 0.06, 0.44, iron, c, bevel=0.008, segs=2))
# back: spindles under a curved top rail
for i in range(7):
    x = -0.6 + i * 0.2
    parts.append(tk.rod('spindle', (x, 0.2, 0.44), (x, 0.2, 0.8), 0.011, iron, c, segs=6))
parts.append(tk.tube_path('top_rail', [(-0.7, 0.2, 0.84), (-0.35, 0.2, 0.9), (0.0, 0.2, 0.92), (0.35, 0.2, 0.9), (0.7, 0.2, 0.84)],
                          0.018, iron, c, segs=8))
parts.append(tk.box('back_rail', -0.7, 0.19, 0.42, 0.7, 0.22, 0.46, iron, c, bevel=0.006, segs=2))
# cast-iron style ends: scrolled front arm, leg, seat rail and foot rail on each side
for sx in (-0.66, 0.66):
    parts.append(tk.tube_path('leg_front', [(sx, -0.22, 0.4), (sx, -0.25, 0.2), (sx, -0.22, 0.02)], 0.017, iron, c, segs=8))
    parts.append(tk.tube_path('leg_back', [(sx, 0.2, 0.44), (sx, 0.23, 0.2), (sx, 0.22, 0.02)], 0.017, iron, c, segs=8))
    parts.append(tk.rod('seat_rail', (sx, -0.22, 0.4), (sx, 0.2, 0.4), 0.015, iron, c, segs=8))
    parts.append(tk.rod('foot_rail', (sx, -0.3, 0.02), (sx, 0.26, 0.02), 0.014, iron, c, segs=8))
    parts.append(tk.arc('scroll', (sx, -0.1, 0.3), 0.11, 0, 270, 0.009, iron, c, plane='yz', steps=18, segs=6))
    parts.append(tk.arc('scroll_foot', (sx, -0.28, 0.07), 0.05, 0, 300, 0.008, iron, c, plane='yz', steps=14, segs=6))
parts.append(tk.rod('stretcher', (-0.66, -0.25, 0.1), (0.66, -0.25, 0.1), 0.012, iron, c, segs=8))
K.finish()
