import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('lamp_pendant_glass')
M = tk.mat
c = tk.col('item')

glass = M('glass_frosted_pink', '#F6C6D6', rough=0.15, paint=0.02)
brass = M('metal_brass', '#D9B36A', rough=0.35, paint=0.04)
cord = M('fabric_cord_cream', '#F3EBDD', paint=0.03, scale=30)
bulb = M('lamp_bulb', '#FFF4DC', paint=0.0, emit='#FFE2A8', emit_strength=6.0)

# frosted glass globe, slightly flattened at the top, sitting in a brass cup
tk.blob('Globe', (0.0, 0.0, 0.11), (0.1, 0.1, 0.1), glass, c, segs=40, rings=24)
tk.lathe('Cup', [(0.0, 0.0), (0.05, 0.0), (0.05, 0.01), (0.038, 0.02), (0.035, 0.035), (0.0, 0.035)], (0.0, 0.0, 0.195),
         brass, c, segs=32, axis='z', resample=3)
tk.lathe('Bulb', [(0.0, 0.0), (0.03, 0.0), (0.035, 0.02), (0.025, 0.045), (0.0, 0.05)], (0.0, 0.0, 0.07), bulb, c,
         segs=20, axis='z', resample=3)
tk.lathe('Rim', [(0.05, 0.0), (0.054, 0.006), (0.05, 0.012), (0.046, 0.006)], (0.0, 0.0, 0.195), brass, c, segs=32,
         axis='z', resample=0, closed=True)

# cord up to the ceiling, with a small rose at the top
tk.tube_path('Cord', [(0.0, 0.0, 0.23), (0.0, 0.0, 0.29), (0.0, 0.0, 0.35)], 0.0035, cord, c, segs=6)
tk.lathe('Rose', [(0.0, 0.0), (0.02, 0.0), (0.024, -0.008), (0.0, -0.008)], (0.0, 0.0, 0.35), brass, c, segs=20,
         axis='z', resample=0)
K.finish()
