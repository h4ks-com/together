import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('watering_can')
M = tk.mat
c = tk.col('item')
metal = M('metal_can_mint', '#A9DCCB', rough=0.35, paint=0.03)
rim = M('metal_can_rim', '#7FC2AE', rough=0.35, paint=0.03)
rose = M('metal_can_rose', '#8FCFBD', rough=0.4, paint=0.03)
parts = []
# body: a tapering drum, swelling a little and sitting on a ring foot, with a rolled rim
parts.append(tk.lathe('body', [(0.0, 0.0), (0.09, 0.0), (0.1, 0.01), (0.115, 0.04), (0.125, 0.16), (0.122, 0.24), (0.118, 0.26), (0.0, 0.26)],
                      (0, 0, 0), metal, c, segs=40))
parts.append(tk.lathe('rolled_rim', [(0.0, 0.0), (0.122, 0.0), (0.13, 0.01), (0.122, 0.02), (0.0, 0.02)], (0, 0, 0.255), rim, c, segs=40, resample=0))
parts.append(tk.lathe('foot_ring', [(0.0, 0.0), (0.08, 0.0), (0.085, 0.01), (0.0, 0.01)], (0, 0, 0), rim, c, segs=32, resample=0))
# spout: a long tapering tube rising from the lower side to a rose at the end
parts.append(tk.tube_path('spout', [(0.11, 0.0, 0.05), (0.2, 0.0, 0.09), (0.3, 0.0, 0.17), (0.37, 0.0, 0.25)],
                          [0.03, 0.025, 0.018, 0.013], metal, c, segs=10))
parts.append(tk.lathe('rose', [(0.0, 0.0), (0.035, 0.0), (0.045, 0.02), (0.042, 0.05), (0.0, 0.05)], (0.375, 0, 0.26), rose, c,
                      segs=20, pleats=(6, 0.12), resample=3))
# top handle: a flat loop arched over the body, with a brace to the back
parts.append(tk.arc('handle', (-0.02, 0.0, 0.22), 0.13, 0, 180, 0.013, metal, c, plane='xz', steps=18, segs=8))
parts.append(tk.rod('handle_brace', (-0.1, 0.0, 0.22), (-0.12, 0.0, 0.25), 0.011, metal, c, segs=6))
K.finish()
