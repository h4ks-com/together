import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('lamp_pendant_rattan')
M = tk.mat
c = tk.col('item')

rattan = M('wood_rattan', '#D8B98A', rough=0.6, paint=0.06, scale=8)
rattan_d = M('wood_rattan_dark', '#B8955F', rough=0.6, paint=0.06, scale=8)
shade = M('lamp_shade_rattan', '#FFE7C2', paint=0.03, emit='#FFCA79', emit_strength=1.6)
cord = M('fabric_cord_cream', '#F3EBDD', paint=0.03, scale=30)
metal = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)
bulb = M('lamp_bulb', '#FFF4DC', paint=0.0, emit='#FFE2A8', emit_strength=6.0)

# woven rattan dome: a lathed shell with ribbed pleats, wider at the rim, with two binding bands
tk.lathe('Shade', [(0.2, 0.0), (0.185, 0.05), (0.14, 0.12), (0.08, 0.16), (0.03, 0.18), (0.0, 0.182)], (0.0, 0.0, 0.0),
         rattan, c, segs=72, axis='z', pleats=(36, 0.02), smooth_angle=70, resample=3)
for z, s in ((0.01, 1.0), (0.1, 0.8)):
    tk.lathe('Band', [(0.2 * s, 0.0), (0.205 * s, 0.006), (0.2 * s, 0.012), (0.195 * s, 0.006)], (0.0, 0.0, z), rattan_d, c,
             segs=72, axis='z', resample=0, closed=True)
tk.lathe('Crown', [(0.03, 0.0), (0.035, 0.008), (0.03, 0.016), (0.0, 0.016)], (0.0, 0.0, 0.18), metal, c, segs=24,
         axis='z', resample=0)
tk.lathe('Bulb', [(0.0, 0.0), (0.035, 0.0), (0.04, 0.02), (0.03, 0.05), (0.0, 0.055)], (0.0, 0.0, 0.05), bulb, c,
         segs=24, axis='z', resample=3)

# the glowing inner shade is handled by the bulb; cord and ceiling rose above
tk.tube_path('Cord', [(0.0, 0.0, 0.2), (0.0, 0.0, 0.3), (0.0, 0.0, 0.4), (0.0, 0.0, 0.5)], 0.0045, cord, c, segs=8)
tk.lathe('Rose', [(0.0, 0.0), (0.03, 0.0), (0.035, -0.012), (0.02, -0.02), (0.0, -0.02)], (0.0, 0.0, 0.5), metal, c,
         segs=24, axis='z', resample=0)
K.finish()
