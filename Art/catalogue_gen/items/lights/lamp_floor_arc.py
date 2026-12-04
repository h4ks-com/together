import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('lamp_floor_arc')
M = tk.mat
c = tk.col('item')

brass = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)
marble = M('stone_marble_cream', '#EFE6D8', rough=0.35, paint=0.03, scale=4)
shade = M('lamp_shade', '#FFE9C7', paint=0.03, emit='#FFCA79', emit_strength=2.0)
bulb = M('lamp_bulb', '#FFF4DC', paint=0.0, emit='#FFE2A8', emit_strength=6.0)

# marble base: a turned disc with a bevelled top and a brass collar
tk.lathe('Base', [(0.0, 0.0), (0.19, 0.0), (0.19, 0.012), (0.16, 0.03), (0.1, 0.045), (0.05, 0.05), (0.0, 0.05)],
         (0.0, 0.0, 0.0), marble, c, segs=56, axis='z', resample=3)
tk.lathe('BaseCollar', [(0.04, 0.0), (0.045, 0.01), (0.04, 0.02), (0.0, 0.02)], (0.0, 0.0, 0.05), brass, c,
         segs=24, axis='z', resample=0)

# upright stem, then a smooth arc that bows over the sofa and drops to the shade
tk.cyl('Stem', 0.0, 0.0, 0.05, 1.5, 0.011, 0.011, brass, c, segs=14)
tk.arc('Arc', (0.4, 0.0, 1.5), 0.4, 180, 0, 0.011, brass, c, plane='xz', steps=24, segs=10)
tk.cyl('Drop', 0.8, 0.0, 1.42, 1.5, 0.011, 0.011, brass, c, segs=14)
tk.lathe('SocketCollar', [(0.02, 0.0), (0.022, 0.012), (0.02, 0.03), (0.0, 0.03)], (0.8, 0.0, 1.38), brass, c,
         segs=24, axis='z', resample=0)
tk.lathe('Bulb', [(0.0, 0.0), (0.04, 0.0), (0.05, 0.03), (0.04, 0.065), (0.0, 0.07)], (0.8, 0.0, 1.22), bulb, c,
         segs=24, axis='z', resample=3)

# pleated fabric shade, wider at the bottom, hanging from the drop
tk.lathe('Shade', [(0.12, 0.0), (0.17, 0.1), (0.2, 0.2), (0.0, 0.215)], (0.8, 0.0, 1.22), shade, c, segs=64,
         axis='z', pleats=(16, 0.035), smooth_angle=70, resample=0)
K.finish()
