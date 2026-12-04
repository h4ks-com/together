import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('shower_cubicle')
M = tk.mat
c = tk.col('item')

white = M('ceramic_white', '#F7F7F2', rough=0.18, paint=0.02)
chrome = M('metal_chrome', '#DDE2E6', rough=0.22, paint=0.03)
glass = M('glass_clear', '#E9F4F5', rough=0.05, paint=0.0)

H = 2.1
parts = []
# shallow tray with a raised lip
parts.append(tk.box('tray', -0.45, -0.45, 0.0, 0.45, 0.45, 0.05, white, c, bevel=0.015, segs=3))
parts.append(tk.box('tray_rim', -0.47, -0.47, 0.04, 0.47, 0.47, 0.07, white, c, bevel=0.01, segs=2))
# back and side glass panels, in an aluminium frame
parts.append(tk.box('glass_back', -0.42, 0.43, 0.07, 0.42, 0.44, H - 0.02, glass, c, bevel=0.0, segs=1))
parts.append(tk.box('glass_side', -0.45, -0.42, 0.07, -0.44, 0.42, H - 0.02, glass, c, bevel=0.0, segs=1))
parts.append(tk.box('glass_side2', 0.44, -0.42, 0.07, 0.45, 0.42, H - 0.02, glass, c, bevel=0.0, segs=1))
# sliding front door: two leaves
parts.append(tk.box('door_a', -0.45, -0.45, 0.07, -0.02, -0.44, H - 0.02, glass, c, bevel=0.0, segs=1))
parts.append(tk.box('door_b', 0.02, -0.445, 0.07, 0.45, -0.435, H - 0.02, glass, c, bevel=0.0, segs=1))
# aluminium uprights at the corners
for x, y in ((-0.45, -0.45), (0.45, -0.45), (-0.45, 0.45), (0.45, 0.45)):
    parts.append(tk.cyl('post', x, y, 0.0, H, 0.014, 0.014, chrome, c, segs=12))
# top rails along each edge
parts.append(tk.box('rail_back', -0.46, 0.42, H - 0.03, 0.46, 0.46, H, chrome, c, bevel=0.005, segs=2))
parts.append(tk.box('rail_front', -0.46, -0.46, H - 0.03, 0.46, -0.42, H, chrome, c, bevel=0.005, segs=2))
parts.append(tk.box('rail_left', -0.46, -0.46, H - 0.03, -0.42, 0.46, H, chrome, c, bevel=0.005, segs=2))
parts.append(tk.box('rail_right', 0.42, -0.46, H - 0.03, 0.46, 0.46, H, chrome, c, bevel=0.005, segs=2))
# door handle pull on each leaf
parts.append(tk.rod('pull_a', (-0.1, -0.47, 1.0), (-0.1, -0.47, 1.4), 0.01, chrome, c, segs=8))
parts.append(tk.rod('pull_b', (0.1, -0.47, 1.0), (0.1, -0.47, 1.4), 0.01, chrome, c, segs=8))
# fixed showerhead on an arm from the back wall
parts.append(tk.rod('arm', (0.0, 0.42, 1.85), (0.0, 0.25, 1.95), 0.012, chrome, c, segs=10))
parts.append(tk.cyl('head_neck', 0.0, 0.25, 1.9, 1.96, 0.02, 0.02, chrome, c, segs=14))
parts.append(tk.lathe('head', [(0.0, 0.0), (0.05, 0.0), (0.06, 0.01), (0.07, 0.02), (0.06, 0.03), (0.0, 0.03)], (0.0, 0.25, 1.96),
                      chrome, c, segs=28, resample=0, axis='z'))
# mixer valve on the back wall
parts.append(tk.cyl('valve', 0.3, 0.43, 0.9, 1.0, 0.03, 0.03, chrome, c, segs=16))
parts.append(tk.blob('valve_knob', (0.3, 0.45, 0.96), (0.03, 0.012, 0.03), chrome, c, rx=90, segs=14, rings=8))

tk.join(parts, 'shower_cubicle')
K.finish()
