import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('sewing_machine')
M = tk.mat
c = tk.col('item')

body = M('paint_sewing_cream', '#F4E9D8', rough=0.35, paint=0.03, scale=6)
pink = M('paint_sewing_pink', '#F2AFC0', rough=0.35, paint=0.03, scale=6)
metal = M('metal_sewing_chrome', '#D4D8E0', rough=0.25, paint=0.02, scale=10)
gold = M('metal_sewing_gold', '#D8B46A', rough=0.3, paint=0.03, scale=10)
dark = M('plastic_sewing_black', '#2E2A33', rough=0.4, paint=0.02, scale=6)
stripe = M('paint_sewing_stripe', '#8CC9E6', rough=0.35, paint=0.03, scale=6)

# the base, a rounded cabinet of pink and cream
tk.box('sew_base', -0.2, -0.085, 0.0, 0.2, 0.085, 0.1, pink, c, bevel=0.02, segs=4)
# the free arm rising from the back of the base, on the right
tk.box('sew_arm', 0.0, -0.075, 0.1, 0.2, 0.075, 0.2, body, c, bevel=0.018, segs=4)
# the head, the part that holds the needle, with a chrome band
tk.box('sew_head', 0.01, -0.08, 0.19, 0.2, 0.08, 0.28, body, c, bevel=0.02, segs=4)
tk.box('sew_head_band', 0.01, -0.081, 0.19, 0.2, 0.081, 0.2, metal, c, bevel=0.003, segs=2)
# the needle bar, dropping from the head to the throat plate
tk.cyl('needle_bar', 0.12, 0.0, 0.11, 0.19, 0.008, 0.008, metal, c, segs=12)
tk.cyl('presser_foot', 0.12, 0.0, 0.07, 0.11, 0.012, 0.012, metal, c, segs=12)
tk.cyl('needle', 0.12, 0.0, 0.035, 0.07, 0.0025, 0.0025, metal, c, segs=6)
# the throat plate on the bed
tk.box('throat_plate', -0.08, -0.05, 0.1, 0.1, 0.05, 0.11, metal, c, bevel=0.004, segs=2)
# a hand wheel on the right side with spokes
tk.lathe('hand_wheel', [(0.0, 0.0), (0.058, 0.0), (0.06, 0.008), (0.058, 0.02), (0.0, 0.02)], (0.2, 0.0, 0.155),
         gold, c, segs=36, resample=3, axis='x')
tk.blob('wheel_hub', (0.2, 0.0, 0.155), (0.016, 0.016, 0.016), gold, c, segs=14, rings=10)
for k in range(4):
    a = math.radians(k * 45)
    tk.rod('spoke%d' % k, (0.2, math.cos(a) * 0.012, 0.155 + math.sin(a) * 0.012),
           (0.2, math.cos(a) * 0.05, 0.155 + math.sin(a) * 0.05), 0.0025, gold, c, segs=5)
# a stripe along the base front and a panel of dials on the arm
tk.box('sew_stripe', -0.195, -0.087, 0.045, 0.195, -0.083, 0.055, stripe, c, bevel=0.002, segs=2)
tk.box('stitch_dial', 0.05, -0.084, 0.13, 0.15, -0.075, 0.165, dark, c, bevel=0.003, segs=2)
# the foot pedal under the base
tk.box('pedal', -0.05, -0.05, -0.015, 0.1, 0.05, 0.0, dark, c, bevel=0.005, segs=2)
# feet
for x in (-0.16, 0.16):
    for y in (-0.06, 0.06):
        tk.cyl('foot', x, y, -0.02, 0.0, 0.012, 0.012, dark, c, segs=12)

K.finish()
