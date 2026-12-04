import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('office_chair')
M = tk.mat
c = tk.col('item')

white = M('plastic_white', '#F7F5F2', rough=0.45, paint=0.02)
pink = M('fabric_pink_mesh', '#F5B5C8', paint=0.06, scale=6)
chrome = M('metal_chrome', '#D8DCE4', rough=0.3, paint=0.02)
black = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
parts = []

# five-star base with casters
for k in range(5):
    a = math.radians(72 * k + 18)
    tip = (0.27 * math.cos(a), 0.27 * math.sin(a), 0.05)
    parts.append(tk.tube_path('star', [(0.0, 0.0, 0.09), (0.12 * math.cos(a), 0.12 * math.sin(a), 0.07), tip], 0.013, chrome, c, segs=10))
    parts.append(tk.blob('caster', (tip[0], tip[1], 0.03), (0.03, 0.03, 0.03), black, c, segs=14, rings=8))
    parts.append(tk.tube_path('fork', [(tip[0], tip[1], 0.05), (tip[0], tip[1], 0.1)], 0.006, chrome, c, segs=6))
# gas lift
parts.append(tk.cyl('gas', 0, 0, 0.08, 0.42, 0.024, 0.02, chrome, c, segs=16))
parts.append(tk.cyl('gas_collar', 0, 0, 0.1, 0.13, 0.03, 0.03, black, c, segs=16))
# seat pan, white moulded shell
parts.append(tk.soft('pan', -0.25, -0.23, 0.4, 0.25, 0.25, 0.46, white, c, r=0.08, puff=0.02, cuts=9))
# pink cushion on the seat
parts.append(tk.soft('seat', -0.23, -0.21, 0.45, 0.23, 0.22, 0.52, pink, c, r=0.07, puff=0.04, cuts=9))
# backrest, white shell with a pink pad on the front
parts.append(tk.soft('back', -0.24, 0.2, 0.5, 0.24, 0.28, 1.04, white, c, r=0.09, puff=0.03, cuts=9))
parts.append(tk.soft('back_pad', -0.2, 0.16, 0.56, 0.2, 0.22, 0.98, pink, c, r=0.07, puff=0.04, cuts=9))
# arms: chrome post and a soft pink pad on each side
for s in (-1, 1):
    x = s * 0.28
    parts.append(tk.tube_path('arm_post', [(x, 0.0, 0.44), (x, 0.0, 0.66)], 0.016, chrome, c, segs=10))
    parts.append(tk.soft('arm_pad', x - 0.04 if s > 0 else x - 0.04, -0.12, 0.66, x + 0.04 if s > 0 else x + 0.04, 0.12, 0.7,
                         pink, c, r=0.02, puff=0.01, cuts=5))

tk.join(parts, 'office_chair')
K.finish()
