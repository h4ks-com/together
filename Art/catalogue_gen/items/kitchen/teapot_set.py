import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('teapot_set')
M = tk.mat
c = tk.col('item')

ceramic = M('ceramic_pink', '#FFD9DE', rough=0.35, paint=0.03)
ceramic2 = M('ceramic_cream', '#F6F0E8', rough=0.35, paint=0.03)
tray_wood = M('wood_pale', '#E8C9A8', scale=2)
gold = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
tea = M('tea', '#C97B4A', rough=0.3, paint=0.02)

H = 0.012  # tray thickness, everything sits on it

parts = []
# wooden tray
tray = tk.box('tray', -0.16, -0.14, 0.0, 0.16, 0.12, H, tray_wood, c, bevel=0.005, segs=2)

def teapot(x, y):
    q = [tk.lathe('pot', [(0.0, 0.0), (0.06, 0.0), (0.08, 0.02), (0.09, 0.06), (0.085, 0.1), (0.06, 0.12), (0.035, 0.13), (0.0, 0.13)],
                  (x, y, H), ceramic, c, segs=40),
         tk.lathe('lid', [(0.0, 0.125), (0.03, 0.13), (0.04, 0.14), (0.02, 0.15), (0.0, 0.152)], (x, y, H), ceramic, c, segs=32),
         tk.blob('lid_knob', (x, y, H + 0.158), (0.013, 0.013, 0.012), gold, c, segs=12, rings=8),
         tk.tube_path('spout', [(x + 0.08, y, H + 0.05), (x + 0.11, y, H + 0.08), (x + 0.135, y, H + 0.12), (x + 0.15, y, H + 0.15)],
                      [0.015, 0.011, 0.008, 0.006], ceramic, c, segs=10),
         tk.tube_path('handle', tk.densify([(x - 0.07, y, H + 0.03), (x - 0.105, y, H + 0.07), (x - 0.1, y, H + 0.115), (x - 0.03, y, H + 0.125)], 4),
                      0.011, ceramic, c, segs=10)]
    return tk.join(q, 'teapot_%d' % int(x * 100 + 50))

def cup(x, y):
    q = [tk.lathe('cup', [(0.0, 0.0), (0.03, 0.0), (0.036, 0.008), (0.04, 0.04), (0.042, 0.07), (0.038, 0.075), (0.034, 0.07),
                          (0.032, 0.04), (0.028, 0.012), (0.0, 0.012)], (x, y, H), ceramic2, c, segs=28),
         tk.tube_path('handle', tk.densify([(x + 0.038, y, H + 0.058), (x + 0.058, y, H + 0.056), (x + 0.062, y, H + 0.032), (x + 0.044, y, H + 0.02)], 4),
                      0.005, ceramic2, c, segs=8)]
    return tk.join(q, 'cup_%d' % int(x * 100 + 50 + y * 100))

parts.append(tray)
parts.append(teapot(0.0, 0.03))
parts.append(cup(-0.1, -0.09))
parts.append(cup(0.1, -0.09))

tk.join(parts, 'teapot_set')
K.mark('floor', (0.0, 0.03, H + 0.01))
K.mark('rim', (0.035, 0.03, H + 0.125))
K.mark('cup_1', (-0.1, -0.09, H + 0.012))
K.mark('cup_2', (0.1, -0.09, H + 0.012))
K.mark('cuprim', (-0.1 + 0.033, -0.09, H + 0.068))
K.finish()
