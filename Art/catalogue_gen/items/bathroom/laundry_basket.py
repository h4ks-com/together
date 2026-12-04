import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('laundry_basket')
M = tk.mat
c = tk.col('item')

weave = M('wood_pale', '#E8C9A8', rough=0.7, paint=0.05, scale=8)
weave2 = M('wood_honey', '#DA9970', rough=0.7, paint=0.05, scale=8)
shirt1 = M('fabric_pink', '#F5C6D6', rough=0.95, paint=0.05, scale=8)
shirt2 = M('fabric_mint', '#BFE8D6', rough=0.95, paint=0.05, scale=8)
shirt3 = M('fabric_lilac', '#D9C7F0', rough=0.95, paint=0.05, scale=8)

parts = []
# hollow woven hamper: outer wall, rolled rim, inner wall down to a floor
parts.append(tk.lathe('hamper', [(0.0, 0.0), (0.16, 0.0), (0.2, 0.08), (0.21, 0.3), (0.22, 0.42), (0.2, 0.44), (0.19, 0.4),
                                 (0.18, 0.2), (0.15, 0.07), (0.0, 0.04)], (0, 0, 0), weave, c, segs=40))
parts.append(tk.lathe('rim', [(0.2, 0.43), (0.215, 0.45), (0.218, 0.462), (0.21, 0.47), (0.198, 0.455)], (0, 0, 0), weave2, c,
                      segs=40, resample=0, closed=True))
# weave bands around the wall
for h, r in ((0.12, 0.19), (0.24, 0.205), (0.36, 0.215)):
    parts.append(tk.lathe('band', [(r, h), (r + 0.005, h + 0.006), (r, h + 0.012), (r - 0.005, h + 0.006)], (0, 0, 0), weave2, c,
                          segs=40, resample=0, closed=True))
# clothes heaped inside
parts.append(tk.soft('shirt_a', -0.13, -0.1, 0.28, 0.1, 0.1, 0.4, shirt1, c, r=0.05, puff=0.02, cuts=9))
parts.append(tk.soft('shirt_b', -0.04, -0.12, 0.3, 0.14, 0.02, 0.42, shirt2, c, r=0.05, puff=0.02, cuts=9))
parts.append(tk.soft('sock', -0.16, 0.0, 0.2, -0.05, 0.12, 0.28, shirt3, c, r=0.04, puff=0.02, cuts=9))

tk.join(parts, 'laundry_basket')
K.finish()
