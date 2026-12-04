import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('coat_stand')
M = tk.mat
c = tk.col('item')

wood = M('wood_honey', '#DA9970', scale=2)
wood_c = M('wood_caramel', '#CC9367', scale=2)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)

# weighted round base, turned
tk.lathe('base', [(0.0, 0.0), (0.2, 0.0), (0.215, 0.006), (0.21, 0.02), (0.17, 0.04), (0.09, 0.05), (0.04, 0.06), (0.0, 0.06)],
         (0, 0, 0), wood_c, c, segs=48)
# pole: turned from a profile with beads and a tapered neck
pole = [(0.0, 0.05), (0.03, 0.05), (0.03, 0.07), (0.022, 0.09), (0.02, 0.2), (0.024, 0.5), (0.02, 0.8),
        (0.022, 1.0), (0.02, 1.2), (0.024, 1.4), (0.02, 1.6), (0.016, 1.68), (0.0, 1.68)]
tk.lathe('pole', pole, (0, 0, 0), wood, c, segs=28)
tk.blob('finial', (0, 0, 1.73), (0.035, 0.035, 0.04), wood_c, c, segs=16, rings=10)

# hooks: each arm is built on the +x side then turned about the pole into place
for k, (z, ang) in enumerate(((1.5, 0), (1.5, 120), (1.5, 240), (1.36, 60), (1.36, 180), (1.36, 300))):
    parts = [tk.rod('arm_%d' % k, (0.02, 0, z), (0.1, 0, z), 0.008, brass, c, segs=8),
             tk.arc('curl_%d' % k, (0.1, 0, z - 0.035), 0.035, 90, -90, 0.008, brass, c, plane='xz', steps=14, segs=8),
             tk.blob('tip_%d' % k, (0.1, 0, z), (0.01, 0.01, 0.01), brass, c, segs=8, rings=6)]
    for o in parts:
        tk.rot(o, rz=ang, pivot=(0, 0, 0))

K.finish()
