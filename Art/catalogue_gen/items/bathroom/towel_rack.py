import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('towel_rack')
M = tk.mat
c = tk.col('item')

wood = M('wood_honey', '#DA9970', rough=0.45, paint=0.05, scale=2)
pink = M('fabric_pink', '#F5C6D6', rough=0.95, paint=0.05, scale=8)
mint = M('fabric_mint', '#BFE8D6', rough=0.95, paint=0.05, scale=8)
cream = M('fabric_cream', '#F2DCC4', rough=0.95, paint=0.05, scale=8)
brass = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)

parts = []
# two turned uprights, each with a foot
for x in (-0.36, 0.36):
    parts.append(tk.lathe('upright', [(0.0, 0.0), (0.035, 0.0), (0.036, 0.012), (0.02, 0.04), (0.016, 0.5), (0.024, 0.7),
                                      (0.02, 0.86), (0.03, 0.9), (0.0, 0.9)], (x, 0, 0), wood, c, segs=20))
# bars across the uprights, with brass ends
for z in (0.25, 0.5, 0.85):
    parts.append(tk.rod('bar', (-0.36, 0, z), (0.36, 0, z), 0.016, wood, c, segs=10))
# floor base bars, front and back
for y in (-0.14, 0.14):
    parts.append(tk.rod('base', (-0.4, y, 0.02), (0.4, y, 0.02), 0.014, wood, c, segs=8))
# fluffy towels draped over the bars
parts.append(tk.soft('towel_a', -0.3, -0.05, 0.6, -0.04, 0.05, 0.9, pink, c, r=0.02, cuts=9))
parts.append(tk.soft('towel_b', 0.0, -0.05, 0.27, 0.3, 0.05, 0.55, mint, c, r=0.02, cuts=9))
parts.append(tk.soft('towel_c', -0.15, -0.06, 0.6, 0.1, 0.06, 0.88, cream, c, r=0.02, cuts=9))
# brass hook knobs at the top
for x in (-0.36, 0.36):
    parts.append(tk.blob('knob', (x, 0, 0.91), (0.024, 0.024, 0.02), brass, c, segs=12, rings=8))

tk.join(parts, 'towel_rack')
K.finish()
