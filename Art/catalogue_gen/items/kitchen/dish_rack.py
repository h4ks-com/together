import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('dish_rack')
M = tk.mat
c = tk.col('item')

plastic = M('plastic_cream', '#FFF6EE', rough=0.4, paint=0.02)
steel = M('metal_steel', '#C9CCD2', rough=0.3, paint=0.03)
plate_a = M('ceramic_cream', '#F6F0E8', rough=0.3, paint=0.02)
plate_b = M('ceramic_pink', '#FFD9DE', rough=0.3, paint=0.02)
mug_c = M('ceramic_mint', '#BFE0D0', rough=0.35, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)

parts = []
# plastic drip tray with a raised lip
parts.append(tk.box('tray', -0.2, -0.13, 0.0, 0.2, 0.13, 0.025, plastic, c, bevel=0.008, segs=2))
parts.append(tk.box('lip', -0.21, -0.14, 0.025, 0.21, 0.14, 0.035, plastic, c, bevel=0.004, segs=2))
# steel frame: four uprights, two rails each side, slatted along the length
for x in (-0.19, 0.19):
    for y in (-0.12, 0.12):
        parts.append(tk.rod('upright', (x, y, 0.03), (x, y, 0.2), 0.007, steel, c, segs=8))
for z in (0.12, 0.2):
    for y in (-0.12, 0.12):
        parts.append(tk.rod('rail', (-0.2, y, z), (0.2, y, z), 0.006, steel, c, segs=8))
# two plates stood on edge along x
for i, x in enumerate((-0.12, -0.05, 0.02)):
    m = plate_a if i % 2 == 0 else plate_b
    parts.append(tk.lathe('plate', [(0.0, 0.0), (0.085, 0.0), (0.092, 0.004), (0.085, 0.008), (0.0, 0.008)],
                          (x, 0.0, 0.12), m, c, segs=40, resample=0, axis='x'))
# mug hanging on a wire over the back rail, and a cutlery pot at one end
parts.append(tk.lathe('mug', [(0.0, 0.0), (0.03, 0.0), (0.034, 0.005), (0.036, 0.03), (0.036, 0.075), (0.032, 0.078), (0.0, 0.078)],
                      (0.11, -0.04, 0.03), mug_c, c, segs=24))
parts.append(tk.lathe('cutlery_pot', [(0.0, 0.0), (0.04, 0.0), (0.045, 0.01), (0.044, 0.09), (0.04, 0.095), (0.0, 0.095)],
                      (0.11, 0.06, 0.03), plastic, c, segs=24))
parts.append(tk.rod('fork', (0.11, 0.06, 0.09), (0.11, 0.06, 0.2), 0.003, steel, c, segs=6))
parts.append(tk.rod('spoon', (0.13, 0.065, 0.09), (0.13, 0.065, 0.17), 0.003, steel, c, segs=6))

tk.join(parts, 'dish_rack')
K.finish()
