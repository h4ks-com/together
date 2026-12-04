import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('gaming_chair')
M = tk.mat
c = tk.col('item')

purple = M('fabric_purple_pastel', '#B9A3E3', paint=0.06, scale=6)
purple_dk = M('fabric_purple_deep', '#9F86D2', paint=0.06, scale=6)
black = M('fabric_black_soft', '#2B2730', paint=0.05, scale=6)
chrome = M('metal_chrome', '#D8DCE4', rough=0.3, paint=0.02)
parts = []

# five-star base with casters
for k in range(5):
    a = math.radians(72 * k + 18)
    tip = (0.3 * math.cos(a), 0.3 * math.sin(a), 0.05)
    parts.append(tk.tube_path('star', [(0.0, 0.0, 0.1), (0.14 * math.cos(a), 0.14 * math.sin(a), 0.07), tip], 0.016, black, c, segs=10))
    parts.append(tk.blob('caster', (tip[0], tip[1], 0.03), (0.034, 0.034, 0.034), black, c, segs=14, rings=8))
parts.append(tk.cyl('gas', 0, 0, 0.09, 0.44, 0.026, 0.022, chrome, c, segs=16))
parts.append(tk.cyl('gas_collar', 0, 0, 0.1, 0.14, 0.034, 0.034, black, c, segs=16))

# seat pan and seat cushion
parts.append(tk.soft('pan', -0.3, -0.26, 0.4, 0.3, 0.24, 0.48, black, c, r=0.08, puff=0.02, cuts=9))
parts.append(tk.soft('seat', -0.27, -0.25, 0.46, 0.27, 0.2, 0.56, purple, c, r=0.07, puff=0.04, cuts=9))
# side bolsters on the seat, black
for s in (-1, 1):
    x0, x1 = (-0.38, -0.27) if s < 0 else (0.27, 0.38)
    parts.append(tk.soft('seat_bolster', x0, -0.28, 0.44, x1, 0.12, 0.64, black, c, r=0.09, puff=0.03, cuts=9))
# tall back, purple, with black side wings and a headrest
parts.append(tk.soft('back', -0.3, 0.12, 0.42, 0.3, 0.28, 1.14, purple, c, r=0.12, puff=0.04, cuts=9))
for s in (-1, 1):
    x0, x1 = (-0.4, -0.3) if s < 0 else (0.3, 0.4)
    parts.append(tk.soft('back_bolster', x0, 0.08, 0.52, x1, 0.26, 1.1, black, c, r=0.09, puff=0.03, cuts=9))
parts.append(tk.soft('headrest', -0.2, 0.12, 1.1, 0.2, 0.26, 1.28, black, c, r=0.09, puff=0.02, cuts=9))
# the lumbar stripe in a darker purple
parts.append(tk.tube_path('stripe', [(-0.25, 0.27, 0.72), (0.25, 0.27, 0.72)], 0.008, purple_dk, c, segs=8))
# armrests on chrome posts, black pads
for s in (-1, 1):
    x = s * 0.36
    parts.append(tk.tube_path('arm_post', [(x, -0.04, 0.44), (x, -0.04, 0.7)], 0.017, chrome, c, segs=10))
    parts.append(tk.soft('arm_pad', x - 0.05, -0.22, 0.7, x + 0.05, 0.14, 0.76, black, c, r=0.03, puff=0.01, cuts=5))

tk.join(parts, 'gaming_chair')
K.finish()
