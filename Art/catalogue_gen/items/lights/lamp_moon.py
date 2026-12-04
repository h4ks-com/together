import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('lamp_moon')
M = tk.mat
c = tk.col('item')

moon = M('lamp_shade_moon', '#FFF6E0', rough=0.6, paint=0.02, emit='#FFEBC0', emit_strength=2.2)
crater = M('paint_moon_crater', '#EADBC0', rough=0.7, paint=0.02)
wood = M('wood_walnut', '#B98158', rough=0.5, paint=0.06, scale=4)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)

# the moon: a glowing sphere, with a few shallow craters as flattened dimples
R = 0.1
tk.blob('Moon', (0.0, 0.0, 0.2), (R, R, R), moon, c, segs=32, rings=20)
for (x, y, z, s) in ((0.04, -0.07, 0.24, 0.03), (-0.05, -0.06, 0.16, 0.022), (0.06, -0.04, 0.14, 0.016),
                     (-0.02, -0.08, 0.27, 0.014)):
    tk.blob('Crater', (x, y, z), (s, 0.006, s), crater, c, segs=12, rings=6)

# walnut stand: a flat foot, a turned upright, and a cradle that holds the moon
tk.lathe('Foot', [(0.0, 0.0), (0.09, 0.0), (0.095, 0.01), (0.085, 0.02), (0.05, 0.03), (0.0, 0.032)], (0.0, 0.0, 0.0),
         wood, c, segs=40, axis='z', resample=3)
tk.lathe('Upright', [(0.02, 0.0), (0.035, 0.02), (0.02, 0.05), (0.03, 0.09), (0.018, 0.13), (0.0, 0.13)],
         (0.0, 0.0, 0.03), wood, c, segs=28, axis='z', resample=3)
tk.box('Cradle', -0.075, -0.02, 0.1, 0.075, 0.02, 0.13, wood, c, bevel=0.008, segs=2)
K.finish()
