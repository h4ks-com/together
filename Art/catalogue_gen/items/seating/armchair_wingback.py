import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('armchair_wingback')
M = tk.mat
c = tk.col('item')

sage = M('fabric_sage', '#A8C5A0', paint=0.06, scale=5)
sage_dk = M('fabric_sage_deep', '#93B38C', paint=0.06, scale=5)
wood = M('wood_mahogany', '#7E4B33', rough=0.55, paint=0.04, scale=3)
brass = M('metal_brass', '#D9B36A', rough=0.45, paint=0.04)
parts = []

# body under the upholstery
parts.append(tk.soft('body', -0.4, -0.34, 0.16, 0.4, 0.3, 0.5, sage, c, r=0.07, puff=0.0, cuts=7))
# loose seat cushion
parts.append(tk.soft('seat', -0.33, -0.3, 0.46, 0.33, 0.24, 0.57, sage, c, r=0.06, puff=0.03, cuts=9))
# tall back, slightly crowned
parts.append(tk.soft('back', -0.38, 0.1, 0.4, 0.38, 0.34, 1.05, sage, c, r=0.11, puff=0.04, cuts=9))
# wings: high side panels that curl forward over the arms
for s in (-1, 1):
    x0, x1 = (-0.44, -0.29) if s < 0 else (0.29, 0.44)
    parts.append(tk.soft('wing', x0, -0.26, 0.6, x1, 0.24, 1.02, sage, c, r=0.08, puff=0.03, cuts=9))
    # arm roll
    parts.append(tk.soft('arm', x0, -0.34, 0.16, x1, 0.22, 0.6, sage, c, r=0.08, puff=0.02, cuts=9))
    # nailhead trim along the arm front
    for i in range(7):
        y = -0.31 + i * 0.075
        parts.append(tk.blob('nail', ((x0 + x1) / 2, y, 0.605), (0.011, 0.011, 0.009), brass, c, segs=10, rings=6))
    # a welt of darker fabric where the wing meets the arm
    parts.append(tk.tube_path('welt', tk.densify([((x0 + x1) / 2, -0.25, 0.605), ((x0 + x1) / 2, 0.0, 0.61),
                                                  ((x0 + x1) / 2, 0.2, 0.61)], 4), 0.0055, sage_dk, c, segs=8))
# seat seam piping
parts.append(tk.tube_path('piping', [(-0.33, -0.3, 0.46), (0.33, -0.3, 0.46), (0.33, 0.24, 0.46),
                                     (-0.33, 0.24, 0.46)], 0.004, sage_dk, c, segs=8, closed=True))
# carved mahogany feet, turned
foot = [(0.0, 0.0), (0.022, 0.0), (0.024, 0.012), (0.018, 0.03), (0.016, 0.06), (0.027, 0.1), (0.012, 0.14), (0.018, 0.16), (0.0, 0.165)]
for x in (-0.36, 0.36):
    for y in (-0.28, 0.24):
        parts.append(tk.lathe('foot', foot, (x, y, 0.0), wood, c, segs=16, resample=3))

tk.join(parts, 'armchair_wingback')
K.finish()
