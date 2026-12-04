import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('bar_stool_round')
M = tk.mat
c = tk.col('item')

wood = M('wood_teak', '#B9804F', rough=0.6, paint=0.04, scale=3)
brass = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)
parts = []

# round seat top, a little domed with a rolled edge
parts.append(tk.lathe('seat', [(0.0, 0.7), (0.18, 0.7), (0.2, 0.71), (0.205, 0.73), (0.195, 0.745), (0.15, 0.752), (0.0, 0.754)],
                      (0, 0, 0), wood, c, segs=48, resample=3))
# turned brass column with collars
parts.append(tk.lathe('column', [(0.0, 0.0), (0.03, 0.0), (0.04, 0.012), (0.03, 0.03), (0.02, 0.07), (0.02, 0.3), (0.032, 0.34),
                                 (0.02, 0.37), (0.02, 0.56), (0.035, 0.6), (0.022, 0.64), (0.0, 0.68)], (0, 0, 0.04), brass, c,
                      segs=20, resample=3))
# heavy base disc
parts.append(tk.lathe('base', [(0.0, 0.0), (0.2, 0.0), (0.21, 0.01), (0.2, 0.03), (0.05, 0.04), (0.0, 0.04)], (0, 0, 0),
                      brass, c, segs=48, resample=3))
# footrest ring on three struts
parts.append(tk.arc('footring', (0, 0, 0.25), 0.19, 0, 360, 0.0105, brass, c, plane='xy', steps=24, segs=10))
for a in (90, 210, 330):
    ar = math.radians(a)
    parts.append(tk.tube_path('strut', [(0.04 * math.cos(ar), 0.04 * math.sin(ar), 0.25),
                                        (0.19 * math.cos(ar), 0.19 * math.sin(ar), 0.25)], 0.0095, brass, c, segs=8))

tk.join(parts, 'bar_stool_round')
K.finish()
