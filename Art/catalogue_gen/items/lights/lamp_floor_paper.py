import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('lamp_floor_paper')
M = tk.mat
c = tk.col('item')

wood = M('wood_bamboo', '#D9B07E', rough=0.5, paint=0.05, scale=4)
paper = M('paper_lantern_peach', '#FFD3B6', rough=0.8, paint=0.02, emit='#FFC08A', emit_strength=2.0)
ribs = M('wood_bamboo_dark', '#B98158', rough=0.5, paint=0.05, scale=4)
bulb = M('lamp_bulb', '#FFF4DC', paint=0.0, emit='#FFE2A8', emit_strength=6.0)
metal = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)

# round wooden foot with a turned bead and a slim pole
tk.lathe('Foot', [(0.0, 0.0), (0.17, 0.0), (0.175, 0.012), (0.16, 0.03), (0.09, 0.04), (0.04, 0.05), (0.0, 0.05)],
         (0.0, 0.0, 0.0), wood, c, segs=48, axis='z', resample=3)
tk.cyl('Pole', 0.0, 0.0, 0.05, 1.05, 0.016, 0.013, wood, c, segs=16)
tk.lathe('PoleBead', [(0.02, 0.0), (0.024, 0.01), (0.02, 0.02), (0.0, 0.02)], (0.0, 0.0, 0.5), ribs, c, segs=20,
         axis='z', resample=0)

# paper lantern: a pleated paper drum, wider in the middle, on a bamboo top and bottom ring
tk.lathe('Lantern', [(0.0, 0.0), (0.1, 0.02), (0.17, 0.1), (0.2, 0.2), (0.19, 0.3), (0.16, 0.36), (0.1, 0.39), (0.0, 0.4)],
         (0.0, 0.0, 0.97), paper, c, segs=64, axis='z', pleats=(24, 0.04), smooth_angle=60, resample=3)
for z, s in ((0.98, 1.0), (1.33, 1.5)):
    tk.lathe('Ring', [(0.085 * s, 0.0), (0.09 * s, -0.008), (0.085 * s, -0.014), (0.078 * s, -0.008)], (0.0, 0.0, z), ribs, c,
             segs=40, axis='z', resample=0, closed=True)
tk.lathe('Socket', [(0.0, 0.0), (0.03, 0.0), (0.03, 0.04), (0.0, 0.04)], (0.0, 0.0, 1.05), metal, c, segs=20,
         axis='z', resample=0)
tk.lathe('Bulb', [(0.0, 0.0), (0.03, 0.0), (0.035, 0.02), (0.03, 0.045), (0.0, 0.05)], (0.0, 0.0, 1.07), bulb, c,
         segs=20, axis='z', resample=3)
K.finish()
