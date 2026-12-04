import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('lamp_lava')
M = tk.mat
c = tk.col('item')

base = M('plastic_black', '#2B2730', rough=0.35, paint=0.02)
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
glass = M('glass_clear', '#EAF6FF', rough=0.05, paint=0)
liquid = M('paint_lava_purple', '#9B6FD6', rough=0.2, paint=0.04, emit='#B68CFF', emit_strength=1.4)
wax = M('paint_lava_pink', '#F08FC8', rough=0.2, paint=0.04, emit='#FF9FD2', emit_strength=1.6)
bulb = M('lamp_bulb', '#FFF4DC', paint=0.0, emit='#FFE2A8', emit_strength=5.0)

# black turned base with a round foot and a chrome band, then the bottle
tk.lathe('Base', [(0.0, 0.0), (0.085, 0.0), (0.09, 0.012), (0.08, 0.03), (0.075, 0.045), (0.0, 0.05)], (0.0, 0.0, 0.0),
         base, c, segs=32, axis='z', resample=3)
tk.lathe('BaseBand', [(0.08, 0.04), (0.084, 0.044), (0.08, 0.048), (0.076, 0.044)], (0.0, 0.0, 0.0), chrome, c,
         segs=32, axis='z', resample=0, closed=True)
tk.lathe('Bottle', [(0.075, 0.05), (0.095, 0.1), (0.1, 0.2), (0.095, 0.3), (0.075, 0.36), (0.04, 0.38), (0.0, 0.38)],
         (0.0, 0.0, 0.0), glass, c, segs=36, axis='z', resample=3)
# the liquid: a purple column with wax blobs floating in it, lit from inside
tk.lathe('Liquid', [(0.0, 0.06), (0.07, 0.06), (0.088, 0.12), (0.09, 0.22), (0.082, 0.32), (0.06, 0.35), (0.0, 0.35)],
         (0.0, 0.0, 0.0), liquid, c, segs=32, axis='z', resample=3)
for (x, y, z, s) in ((0.02, 0.02, 0.12, 0.04), (-0.03, -0.01, 0.2, 0.05), (0.01, -0.02, 0.28, 0.035), (-0.02, 0.03, 0.16, 0.03)):
    tk.blob('Wax', (x, y, z), (s, s, s * 1.3), wax, c, segs=14, rings=8)
tk.lathe('LampBulb', [(0.0, 0.0), (0.035, 0.0), (0.04, 0.02), (0.0, 0.04)], (0.0, 0.0, 0.02), bulb, c, segs=20,
         axis='z', resample=3)

# chrome top cap
tk.lathe('TopCap', [(0.0, 0.0), (0.042, 0.0), (0.045, 0.01), (0.04, 0.02), (0.0, 0.02)], (0.0, 0.0, 0.36), chrome, c,
         segs=32, axis='z', resample=3)
K.finish()
