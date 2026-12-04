import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('lamp_desk')
M = tk.mat
c = tk.col('item')

mint = M('paint_lamp_mint', '#A6E0CF', rough=0.4, paint=0.04)
mint_d = M('paint_lamp_mint_dark', '#7FC4B0', rough=0.4, paint=0.04)
steel = M('metal_steel', '#C9CCD2', rough=0.3, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.4, paint=0.02)
shade = M('lamp_shade_mint', '#D9F5EC', paint=0.03, emit='#E8FFF8', emit_strength=1.5)
bulb = M('lamp_bulb', '#FFF4DC', paint=0.0, emit='#FFE2A8', emit_strength=6.0)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)

# clamp base: a rounded block with a pad under it and the clamp screw
tk.box('Clamp', -0.07, -0.05, 0.0, 0.07, 0.05, 0.03, mint_d, c, bevel=0.008, segs=3)
tk.box('ClampPad', -0.07, -0.05, -0.004, 0.07, 0.05, 0.0, rubber, c, bevel=0.002, segs=2)
tk.box('Upright', -0.05, -0.02, 0.03, 0.05, 0.02, 0.06, mint_d, c, bevel=0.004, segs=2)
tk.lathe('ClampScrew', [(0.0, 0.0), (0.012, 0.0), (0.012, 0.03), (0.0, 0.03)], (0.0, 0.05, 0.015), steel, c,
         segs=16, axis='y', resample=0)

# jointed arms: a tall arm, an elbow joint, and a shorter arm to the head
tk.tube_path('ArmLow', [(0.0, 0.0, 0.05), (0.0, 0.0, 0.18), (0.02, 0.0, 0.3), (0.1, 0.0, 0.38)], 0.011, mint, c, segs=8)
tk.tube_path('ArmHigh', [(0.1, 0.0, 0.38), (0.18, 0.0, 0.34), (0.22, 0.0, 0.3)], 0.009, mint, c, segs=8)
for (x, z) in ((0.0, 0.05), (0.1, 0.38), (0.22, 0.3)):
    tk.lathe('Joint', [(0.0, 0.0), (0.016, 0.0), (0.016, 0.01), (0.0, 0.01)], (x, -0.012, z), steel, c, segs=16,
             axis='y', resample=0)
    tk.blob('JointCap', (x, -0.02, z), (0.012, 0.005, 0.012), dark, c, segs=10, rings=5)

# the head: a conical shade with a bright lens underneath, tilted down
HX, HZ = 0.22, 0.3
head = [tk.lathe('Head', [(0.0, 0.0), (0.035, 0.0), (0.1, 0.085), (0.095, 0.087)], (HX, 0.0, HZ), mint, c, segs=48,
                 axis='z', resample=3),
        tk.lathe('HeadBulb', [(0.0, 0.0), (0.05, 0.0), (0.06, 0.005), (0.0, 0.005)], (HX, 0.0, HZ + 0.085), shade, c,
                 segs=40, axis='z', resample=0),
        tk.lathe('HeadRing', [(0.1, 0.0), (0.104, 0.002), (0.1, 0.004), (0.096, 0.002)], (HX, 0.0, HZ + 0.087), dark, c,
                 segs=48, axis='z', resample=0, closed=True)]
for ob in head:      # the whole head tilts so the lens faces down
    tk.rot(ob, rx=180, pivot=(HX, 0.0, HZ))

# switch on the base
tk.cyl('Switch', 0.07, 0.03, 0.0, 0.01, 0.006, 0.006, dark, c, segs=10)
K.finish()
