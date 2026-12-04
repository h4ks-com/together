import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('bathtub_clawfoot')
M = tk.mat
c = tk.col('item')

white = M('ceramic_white', '#F7F7F2', rough=0.18, paint=0.02)
brass = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)

parts = []
# outer shell, lifted on four feet
tub = tk.soft('tub', -0.85, -0.38, 0.18, 0.85, 0.38, 0.75, white, c, r=0.14, cuts=9)
# hollow the tub out of it (cutter rises above the rim)
hollow = tk.soft('hollow', -0.79, -0.32, 0.27, 0.79, 0.32, 0.95, None, c, r=0.12, cuts=9)
tk.cut(tub, hollow)
parts.append(tub)

# clawfoot legs: turned post with a ball and claw
for x, y in ((-0.68, -0.27), (0.68, -0.27), (-0.68, 0.27), (0.68, 0.27)):
    parts.append(tk.lathe('leg', [(0.0, 0.0), (0.03, 0.0), (0.032, 0.012), (0.015, 0.04), (0.02, 0.09), (0.03, 0.14),
                                  (0.022, 0.2), (0.0, 0.205)], (x, y, 0), brass, c, segs=18))
    parts.append(tk.blob('claw', (x, y, 0.03), (0.035, 0.035, 0.03), brass, c, segs=14, rings=8))

# wall-end brass taps on the back rim with a spout over the side
parts.append(tk.cyl('tap_base', -0.6, 0.33, 0.7, 0.8, 0.025, 0.02, brass, c, segs=16))
parts.append(tk.tube_path('spout', [(-0.6, 0.33, 0.8), (-0.6, 0.33, 0.86), (-0.6, 0.27, 0.865), (-0.6, 0.22, 0.79)],
                          0.012, brass, c, segs=10))
for x in (-0.72, -0.48):
    parts.append(tk.rod('tap_arm', (x, 0.33, 0.78), (x, 0.33, 0.82), 0.008, brass, c, segs=8))
    parts.append(tk.blob('tap_knob', (x, 0.33, 0.83), (0.025, 0.025, 0.012), brass, c, segs=14, rings=8))

tk.join(parts, 'bathtub_clawfoot')
K.finish()
