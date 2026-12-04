import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('bread_basket')
M = tk.mat
c = tk.col('item')

weave = M('wood_pale', '#E8C9A8', rough=0.7, paint=0.05, scale=8)
weave2 = M('wood_honey', '#DA9970', rough=0.7, paint=0.05, scale=8)
crust = M('paint_toast', '#E8B878', rough=0.6, paint=0.06)
crumb = M('paint_cream', '#F6E7CF', rough=0.7, paint=0.05)

parts = []
# woven basket body: flared, with a thick rolled rim
parts.append(tk.lathe('basket', [(0.0, 0.0), (0.11, 0.0), (0.14, 0.04), (0.15, 0.075), (0.152, 0.1), (0.142, 0.102), (0.13, 0.08),
                                 (0.1, 0.035), (0.0, 0.02)], (0, 0, 0), weave, c, segs=36))
parts.append(tk.lathe('rim', [(0.15, 0.1), (0.163, 0.105), (0.166, 0.112), (0.158, 0.12), (0.146, 0.115)], (0, 0, 0), weave2, c,
                      segs=36, resample=0, closed=True))
# weave bands: thin rings around the body
for h, r in ((0.03, 0.12), (0.06, 0.141), (0.09, 0.15)):
    parts.append(tk.lathe('band', [(r, h), (r + 0.004, h + 0.004), (r, h + 0.008), (r - 0.004, h + 0.004)], (0, 0, 0), weave2, c,
                          segs=36, resample=0, closed=True))
# loaves lying in the basket
loaves = [
    ((-0.05, 0.0, 0.11), (0.09, 0.05, 0.045), 12),
    ((0.06, -0.02, 0.11), (0.085, 0.05, 0.042), -10),
    ((0.0, 0.05, 0.11), (0.08, 0.045, 0.04), 4),
]
for loc, sc, rz in loaves:
    parts.append(tk.blob('loaf', loc, sc, crust, c, rz=rz, segs=20, rings=12))
# a baguette and the scored lines on the top loaf
parts.append(tk.tube_path('baguette', [(-0.12, -0.05, 0.1), (-0.04, -0.07, 0.13), (0.04, -0.06, 0.13), (0.1, -0.04, 0.1)],
                          0.03, crust, c, segs=12))
parts.append(tk.box('score', -0.09, -0.02, 0.145, -0.03, -0.012, 0.15, crumb, c, bevel=0.0, segs=1))

tk.join(parts, 'bread_basket')
K.finish()
