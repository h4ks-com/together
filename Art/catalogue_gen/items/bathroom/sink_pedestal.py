import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('sink_pedestal')
M = tk.mat
c = tk.col('item')

white = M('ceramic_white', '#F7F7F2', rough=0.18, paint=0.02)
chrome = M('metal_chrome', '#DDE2E6', rough=0.22, paint=0.03)
frame = M('wood_pale', '#E8C9A8', rough=0.5, paint=0.04, scale=2)
mirror = M('mirror', '#D8E4EA', rough=0.02, paint=0.0)

parts = []
# turned pedestal, wide foot, slender waist, flared top under the basin
parts.append(tk.lathe('pedestal', [(0.0, 0.0), (0.15, 0.0), (0.16, 0.02), (0.13, 0.05), (0.09, 0.12), (0.075, 0.35), (0.07, 0.6),
                                   (0.085, 0.75), (0.1, 0.8), (0.0, 0.8)], (0, 0, 0), white, c, segs=40))
# basin: soft, hollowed, sitting on the pedestal top
basin = tk.soft('basin', -0.28, -0.2, 0.78, 0.28, 0.2, 0.9, white, c, r=0.08, cuts=9)
basin_in = tk.soft('basin_in', -0.21, -0.14, 0.86, 0.21, 0.14, 1.1, None, c, r=0.07, cuts=9)
tk.cut(basin, basin_in)
parts.append(basin)
# drain plug
parts.append(tk.cyl('drain', 0.0, 0.0, 0.86, 0.865, 0.02, 0.02, chrome, c, segs=14))
# mixer tap on the back of the basin, with a curved spout
parts.append(tk.cyl('tap_base', 0.0, 0.14, 0.9, 0.93, 0.022, 0.02, chrome, c, segs=16))
parts.append(tk.tube_path('spout', [(0.0, 0.14, 0.93), (0.0, 0.14, 1.0), (0.0, 0.1, 1.02), (0.0, 0.05, 0.99)],
                          0.011, chrome, c, segs=10))
parts.append(tk.rod('tap_arm', (0.0, 0.14, 0.97), (0.0, 0.14, 1.0), 0.008, chrome, c, segs=8))
parts.append(tk.blob('tap_knob', (0.0, 0.14, 1.01), (0.02, 0.02, 0.012), chrome, c, segs=14, rings=8))
# wooden-framed mirror on the back wall, glass a little proud of the frame
parts.append(tk.box('mirror_frame', -0.3, 0.2, 1.07, 0.3, 0.24, 1.58, frame, c, bevel=0.02, segs=3))
parts.append(tk.box('mirror_glass', -0.26, 0.235, 1.11, 0.26, 0.245, 1.54, mirror, c, bevel=0.0, segs=1))

tk.join(parts, 'sink_pedestal')
K.finish()
