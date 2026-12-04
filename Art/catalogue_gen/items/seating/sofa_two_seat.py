import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('sofa_two_seat')
M = tk.mat
c = tk.col('item')

lilac = M('fabric_lilac', '#C7B3E5', paint=0.06, scale=5)
lilac_dk = M('fabric_lilac_deep', '#B49FD6', paint=0.06, scale=5)
wood = M('wood_walnut', '#9A6A4A', rough=0.6, paint=0.04, scale=3)
parts = []

# body under the cushions
parts.append(tk.soft('body', -0.8, -0.38, 0.14, 0.8, 0.36, 0.4, lilac, c, r=0.07, puff=0.0, cuts=7))
# back frame, a long soft roll behind the cushions
parts.append(tk.soft('back', -0.8, 0.12, 0.3, 0.8, 0.36, 0.84, lilac, c, r=0.1, puff=0.035, cuts=9))
# two arms
for s in (-1, 1):
    x0, x1 = (-0.8, -0.66) if s < 0 else (0.66, 0.8)
    parts.append(tk.soft('arm', x0, -0.38, 0.14, x1, 0.36, 0.64, lilac, c, r=0.08, puff=0.02, cuts=9))
# two seat cushions and two back cushions with a gap between them
for x0, x1 in ((-0.65, -0.02), (0.02, 0.65)):
    parts.append(tk.soft('seat', x0, -0.36, 0.4, x1, 0.2, 0.52, lilac, c, r=0.06, puff=0.04, cuts=9))
    parts.append(tk.soft('back_cushion', x0, 0.16, 0.5, x1, 0.3, 0.8, lilac, c, r=0.08, puff=0.05, cuts=9))
# piping where the seat cushion meets the body
for x0, x1 in ((-0.65, -0.02), (0.02, 0.65)):
    parts.append(tk.tube_path('piping', [(x0, -0.36, 0.41), (x1, -0.36, 0.41), (x1, 0.2, 0.41)], 0.0045, lilac_dk, c, segs=8))
# small walnut feet
foot = [(0.0, 0.0), (0.02, 0.0), (0.022, 0.01), (0.015, 0.03), (0.02, 0.06), (0.0, 0.07)]
for x in (-0.72, 0.72):
    for y in (-0.3, 0.28):
        parts.append(tk.lathe('foot', foot, (x, y, 0.0), wood, c, segs=14, resample=3))

tk.join(parts, 'sofa_two_seat')
K.finish()
