import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('perfume_set')
M = tk.mat
c = tk.col('item')

tray = M('wood_perfume_tray', '#E8C9A8', rough=0.45, paint=0.04, scale=6)
glass = M('glass_perfume', '#F1E4F5', rough=0.05, paint=0.0, scale=4)
juice1 = M('glass_perfume_rose', '#F4B6CB', rough=0.1, paint=0.02, scale=4)
juice2 = M('glass_perfume_mint', '#B8E6D2', rough=0.1, paint=0.02, scale=4)
juice3 = M('glass_perfume_gold', '#F5D98E', rough=0.1, paint=0.02, scale=4)
gold = M('metal_perfume_gold', '#D9B06A', rough=0.25, paint=0.03, scale=10)

# a shallow tray with a raised rim
tk.box('perfume_tray', -0.15, -0.09, 0.0, 0.15, 0.09, 0.016, tray, c, bevel=0.008, segs=3)

# three bottles of different shapes
bottles = [
    (-0.1, 0.0, juice1, 'round', 0.065),
    (0.0, 0.02, juice2, 'square', 0.085),
    (0.09, -0.01, juice3, 'tall', 0.1),
]
for i, (x, y, juice, shape, h) in enumerate(bottles):
    base = 0.016
    if shape == 'round':
        prof = [(0.0, base), (0.036, base), (0.04, base + 0.008), (0.042, base + 0.03), (0.036, base + h * 0.7),
                (0.02, base + h * 0.8), (0.014, base + h * 0.86), (0.014, base + h), (0.0, base + h)]
        tk.lathe('bottle%d' % i, prof, (x, y, 0), glass, c, segs=32, resample=3)
    else:
        tk.box('bottle%d' % i, x - 0.03, y - 0.03, base, x + 0.03, y + 0.03, base + h * 0.8, glass, c, bevel=0.006, segs=3)
        tk.cyl('bottle_neck%d' % i, x, y, base + h * 0.8, base + h, 0.012, 0.012, glass, c, segs=16)
    # the liquid inside
    tk.cyl('juice%d' % i, x, y, base + 0.004, base + h * 0.7, 0.03 if shape == 'round' else 0.026,
           0.03 if shape == 'round' else 0.026, juice, c, segs=24)
    # gold cap
    tk.cyl('cap%d' % i, x, y, base + h * (0.86 if shape == 'round' else 0.8) + 0.0, base + h + 0.012,
           0.017, 0.017, gold, c, segs=18, bevel=0.002)

K.finish()
