import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('toilet')
M = tk.mat
c = tk.col('item')

white = M('ceramic_white', '#F7F7F2', rough=0.18, paint=0.02)
chrome = M('metal_chrome', '#DDE2E6', rough=0.22, paint=0.03)

parts = []
# pan: a soft rounded bowl with an open, hollowed top
bowl = tk.soft('bowl', -0.2, -0.36, 0.0, 0.2, 0.22, 0.4, white, c, r=0.1, cuts=9)
bowl_in = tk.soft('bowl_in', -0.14, -0.28, 0.12, 0.14, 0.14, 0.6, None, c, r=0.1, cuts=9)
tk.cut(bowl, bowl_in)
parts.append(bowl)

# seat ring, with a hole for the bowl
seat = tk.soft('seat', -0.21, -0.37, 0.4, 0.21, 0.23, 0.44, white, c, r=0.04, cuts=9)
seat_hole = tk.soft('seat_hole', -0.13, -0.29, 0.3, 0.13, 0.15, 0.5, None, c, r=0.1, cuts=9)
tk.cut(seat, seat_hole)
parts.append(seat)
# seat hinge caps
for x in (-0.15, 0.15):
    parts.append(tk.blob('hinge', (x, 0.2, 0.44), (0.03, 0.03, 0.012), chrome, c, segs=14, rings=8))

# cistern at the back, bevelled
parts.append(tk.box('tank', -0.2, 0.2, 0.36, 0.2, 0.36, 0.75, white, c, bevel=0.02, segs=3))
parts.append(tk.box('tank_lid', -0.21, 0.19, 0.74, 0.21, 0.37, 0.76, white, c, bevel=0.012, segs=2))
# flush lever on the side and a push button on top
parts.append(tk.rod('lever', (0.2, 0.28, 0.62), (0.25, 0.28, 0.66), 0.01, chrome, c, segs=8))
parts.append(tk.blob('lever_end', (0.25, 0.28, 0.67), (0.02, 0.02, 0.02), chrome, c, segs=12, rings=8))
# supply pipe at the back
parts.append(tk.cyl('inlet', 0.0, 0.36, 0.06, 0.2, 0.02, 0.02, chrome, c, segs=12))

tk.join(parts, 'toilet')
K.finish()
