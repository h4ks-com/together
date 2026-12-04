import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('plush_big_shark')
M = tk.mat
c = tk.col('item')

grey = M('fabric_plush_shark', '#9DB4C8', rough=1.0, paint=0.05, scale=12)
belly = M('fabric_plush_shark_belly', '#F5F1EA', rough=1.0, paint=0.03, scale=12)
inner = M('fabric_plush_shark_mouth', '#F48FA0', rough=1.0, paint=0.04, scale=12)
eye = M('plastic_shark_eye', '#2B2230', rough=0.3, paint=0.02, scale=4)
tooth = M('fabric_shark_tooth', '#FFFDF7', rough=0.6, paint=0.02, scale=10)

ZC = 0.14       # body centre height
# the body runs along y (nose at -y, tail at +y), tapering at both ends
secs = [
    (-0.5, 0.0, ZC, 0.02, 0.03),
    (-0.42, 0.0, ZC, 0.065, 0.08),
    (-0.22, 0.0, ZC, 0.1, 0.11),
    (0.0, 0.0, ZC, 0.105, 0.12),
    (0.2, 0.0, ZC, 0.09, 0.1),
    (0.36, 0.0, ZC, 0.05, 0.055),
    (0.46, 0.0, ZC, 0.03, 0.03),
    (0.5, 0.0, ZC, 0.02, 0.02),
]
tk.loft_y('shark_body', secs, grey, c, n=32, resample=4)
# pale belly, a flatter loft underneath
belly_secs = [(y, cx, cz - 0.04, hw * 0.78, hh * 0.45) for (y, cx, cz, hw, hh) in secs if y > -0.45 and y < 0.44]
tk.loft_y('shark_belly', belly_secs, belly, c, n=28, resample=3)
# the dorsal fin on top
tk.soft('shark_fin', -0.02, -0.06, 0.2, 0.02, 0.16, 0.3, grey, c, r=0.02, puff=0.008, cuts=6)
# side fins
for s in (-1, 1):
    tk.soft('shark_pec', s * 0.09 - 0.04, -0.2, 0.06, s * 0.09 + 0.04, -0.12, 0.09, grey, c, r=0.02, cuts=5)
# the tail, with an upper and lower lobe
tk.soft('shark_tail_up', -0.02, 0.44, 0.2, 0.02, 0.56, 0.32, grey, c, r=0.02, cuts=5)
tk.soft('shark_tail_lo', -0.02, 0.44, 0.05, 0.02, 0.52, 0.1, grey, c, r=0.02, cuts=5)
# the open mouth: a pink inner, a row of white teeth
tk.blob('shark_mouth', (0, -0.505, ZC - 0.02), (0.07, 0.025, 0.04), inner, c, segs=16, rings=10)
for k in range(7):
    x = -0.06 + k * 0.02
    tk.cyl('tooth_u%d' % k, x, -0.52, ZC - 0.005, ZC + 0.01, 0.006, 0.0005, tooth, c, segs=6)
    tk.cyl('tooth_l%d' % k, x, -0.52, ZC - 0.07, ZC - 0.04, 0.0005, 0.006, tooth, c, segs=6)
# googly eyes, one on each side
for s in (-1, 1):
    tk.blob('shark_eye', (s * 0.075, -0.3, ZC + 0.065), (0.03, 0.02, 0.03), eye, c, segs=12, rings=8)
    tk.blob('shark_eye_shine', (s * 0.075, -0.318, ZC + 0.07), (0.009, 0.005, 0.009), belly, c, segs=8, rings=5)
# gill slits, a stitched line
for s in (-1, 1):
    for k in range(3):
        y = -0.16 + k * 0.03
        tk.rod('gill', (s * 0.105, y, ZC + 0.02), (s * 0.115, y, ZC + 0.02), 0.0025, eye, c, segs=4)

K.finish()
