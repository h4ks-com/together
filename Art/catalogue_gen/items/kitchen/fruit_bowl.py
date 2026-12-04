import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('fruit_bowl')
M = tk.mat
c = tk.col('item')

ceramic = M('ceramic_cream', '#F6F0E8', rough=0.35, paint=0.03)
ceramic2 = M('ceramic_pink', '#FFD9DE', rough=0.35, paint=0.03)
red = M('fruit_red', '#F2545B', paint=0.05)
orange = M('fruit_orange', '#FFB84D', paint=0.05)
yellow = M('fruit_yellow', '#F7E26B', paint=0.05)
green = M('fruit_green', '#9BCB6B', paint=0.05)
stalk = M('wood_caramel', '#CC9367', scale=2)

parts = []
# turned bowl with a footed base and an inner curve
parts.append(tk.lathe('bowl', [(0.0, 0.0), (0.05, 0.0), (0.075, 0.008), (0.1, 0.03), (0.13, 0.075), (0.14, 0.11), (0.135, 0.12),
                               (0.12, 0.09), (0.08, 0.045), (0.05, 0.035), (0.0, 0.035)], (0, 0, 0), ceramic, c, segs=48))
# a pink rim band
parts.append(tk.lathe('rim', [(0.137, 0.112), (0.141, 0.115), (0.137, 0.12), (0.132, 0.116)], (0, 0, 0), ceramic2, c, segs=48, resample=0,
                      closed=True))
# fruit heaped in the bowl
fruit = [
    ('apple', red, (0.02, 0.0, 0.135), (0.05, 0.05, 0.045)),
    ('apple', red, (-0.05, 0.03, 0.13), (0.048, 0.048, 0.043)),
    ('orange', orange, (-0.02, -0.05, 0.13), (0.045, 0.045, 0.043)),
    ('orange', orange, (0.06, -0.03, 0.128), (0.045, 0.045, 0.042)),
    ('lemon', yellow, (0.0, 0.05, 0.128), (0.04, 0.03, 0.03)),
    ('pear', green, (-0.1, -0.01, 0.12), (0.035, 0.035, 0.055)),
    ('pear', green, (0.1, 0.04, 0.12), (0.035, 0.035, 0.055)),
]
for name, m, loc, sc in fruit:
    parts.append(tk.blob(name, loc, sc, m, c, segs=16, rings=10))
parts.append(tk.rod('stalk', (0.02, 0.0, 0.18), (0.024, 0.0, 0.195), 0.004, stalk, c, segs=6))
parts.append(tk.rod('stalk', (-0.05, 0.03, 0.172), (-0.046, 0.03, 0.186), 0.004, stalk, c, segs=6))

tk.join(parts, 'fruit_bowl')
K.finish()
