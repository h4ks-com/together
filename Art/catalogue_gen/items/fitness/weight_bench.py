import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('weight_bench')
M = tk.mat
c = tk.col('item')
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
iron = M('metal_iron_black', '#34323A', rough=0.6, paint=0.04)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)
pad = M('fabric_bench_charcoal', '#4A4652', rough=0.9, paint=0.03, scale=6)
# Flat bench: a long padded top on a steel spine, a wide rear foot and a single front foot, rubber end caps.
tk.soft('Pad', -0.14, -0.6, 0.4, 0.14, 0.6, 0.47, pad, c, r=0.03, puff=0.01, cuts=7)
tk.box('Board', -0.13, -0.58, 0.385, 0.13, 0.58, 0.402, iron, c, bevel=0.004, segs=2)
tk.box('Spine', -0.025, -0.5, 0.33, 0.025, 0.5, 0.385, iron, c, bevel=0.006, segs=2)
tk.box('FrontLeg', -0.025, -0.5, 0.02, 0.025, -0.45, 0.34, iron, c, bevel=0.006, segs=2)
tk.box('FrontFoot', -0.15, -0.5, 0.0, 0.15, -0.45, 0.04, iron, c, bevel=0.008, segs=2)
tk.box('RearLeg', -0.025, 0.45, 0.02, 0.025, 0.5, 0.34, iron, c, bevel=0.006, segs=2)
tk.box('RearFoot', -0.22, 0.45, 0.0, 0.22, 0.5, 0.04, iron, c, bevel=0.008, segs=2)
for (x, y) in ((-0.15, -0.475), (0.15, -0.475), (-0.22, 0.475), (0.22, 0.475)):
    tk.box('Cap', x - 0.012, y - 0.03, -0.002, x + 0.012, y + 0.03, 0.044, rubber, c, bevel=0.005, segs=2)
for y in (-0.475, 0.475):
    tk.rod('Brace', (0.0, y + (0.06 if y < 0 else -0.06), 0.36), (0.0, y, 0.2), 0.012, iron, c, segs=10)
K.finish()
