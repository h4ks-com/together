import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('sofa_chesterfield')
M = tk.mat
c = tk.col('item')

leather = M('fabric_leather_caramel', '#B9743F', rough=0.45, paint=0.08, scale=6)
leather_dk = M('fabric_leather_dark', '#9A5E33', rough=0.45, paint=0.06, scale=6)
wood = M('wood_mahogany', '#7E4B33', rough=0.55, paint=0.04, scale=3)
brass = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)
parts = []

# plinth of mahogany with a moulded top edge
parts.append(tk.box('plinth', -0.98, -0.4, 0.05, 0.98, 0.38, 0.2, wood, c, bevel=0.014, segs=3))
# base cushion body, leather
parts.append(tk.soft('body', -1.0, -0.42, 0.18, 1.0, 0.4, 0.42, leather, c, r=0.06, puff=0.0, cuts=7))
# rolled arms, very rounded, both ends
for s in (-1, 1):
    x0, x1 = (-1.02, -0.88) if s < 0 else (0.88, 1.02)
    parts.append(tk.soft('arm', x0, -0.42, 0.18, x1, 0.4, 0.68, leather, c, r=0.14, puff=0.04, cuts=9))
    # a row of brass nailheads down the front of each arm
    for i in range(7):
        z = 0.3 + i * 0.05
        parts.append(tk.blob('nail', ((x0 + x1) / 2, -0.43, z), (0.009, 0.009, 0.009), brass, c, segs=8, rings=6))
# tall rolled back, buttoned into a diamond pattern
parts.append(tk.soft('back', -1.0, 0.1, 0.3, 1.0, 0.4, 0.9, leather, c, r=0.15, puff=0.06, cuts=9))
# buttons: staggered rows on the back face
for row in range(4):
    z = 0.52 + row * 0.1
    for i in range(9):
        x = -0.8 + i * 0.2 + (0.1 if row % 2 else 0.0)
        if abs(x) > 0.92:
            continue
        parts.append(tk.blob('button', (x, 0.09, z), (0.017, 0.01, 0.017), leather_dk, c, segs=10, rings=6))
# three loose seat cushions with piped seams
for x0, x1 in ((-0.93, -0.31), (-0.29, 0.29), (0.31, 0.93)):
    parts.append(tk.soft('seat', x0, -0.36, 0.42, x1, 0.16, 0.54, leather, c, r=0.05, puff=0.04, cuts=9))
    parts.append(tk.tube_path('piping', [(x0, -0.36, 0.42), (x1, -0.36, 0.42), (x1, 0.16, 0.42)], 0.0045, leather_dk, c, segs=8))
# fat turned mahogany feet under the plinth
foot = [(0.0, 0.0), (0.026, 0.0), (0.03, 0.012), (0.02, 0.03), (0.018, 0.05), (0.0, 0.055)]
for x in (-0.9, 0.9):
    for y in (-0.32, 0.3):
        parts.append(tk.lathe('foot', foot, (x, y, 0.0), wood, c, segs=18, resample=3))

tk.join(parts, 'sofa_chesterfield')
K.finish()
