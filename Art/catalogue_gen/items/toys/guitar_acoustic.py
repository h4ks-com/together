import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('guitar_acoustic')
M = tk.mat
c = tk.col('item')

spruce = M('wood_guitar_spruce', '#E8C48F', rough=0.45, paint=0.04, scale=8)
rose = M('wood_guitar_rosewood', '#7A4A32', rough=0.4, paint=0.04, scale=8)
ebony = M('wood_guitar_ebony', '#2E2520', rough=0.35, paint=0.02, scale=8)
gold = M('metal_guitar_tuner', '#D8B46A', rough=0.3, paint=0.03, scale=10)
bone = M('plastic_guitar_bridge', '#FBF6EC', rough=0.3, paint=0.02, scale=6)
hole = M('paint_guitar_soundhole', '#1F1A17', rough=0.9, paint=0.02, scale=6)
stand = M('wood_guitar_stand', '#9C7150', rough=0.5, paint=0.05, scale=6)

B = 0.18     # the body's base height above the floor (the stand holds it)
# the body, stacked elliptical sections: lower bout, waist, upper bout
body = [
    ((0, 0, B + 0.00), 0.18, 0.045),
    ((0, 0, B + 0.07), 0.19, 0.05),
    ((0, 0, B + 0.15), 0.18, 0.052),
    ((0, 0, B + 0.2), 0.14, 0.043),
    ((0, 0, B + 0.23), 0.125, 0.04),
    ((0, 0, B + 0.27), 0.15, 0.046),
    ((0, 0, B + 0.33), 0.16, 0.05),
    ((0, 0, B + 0.36), 0.155, 0.047),
]
tk.loft('guitar_body', body, spruce, c, n=40, p=2.2)
# a sound hole on the front (the -y face), with a painted rosette ring
tk.lathe('soundhole', [(0.0, -0.003), (0.045, -0.003), (0.045, 0.0), (0.0, 0.0)], (0, -0.04, B + 0.12),
         hole, c, segs=32, resample=0, axis='y')
tk.lathe('rosette', [(0.045, -0.0035), (0.058, -0.0035), (0.058, 0.0), (0.045, 0.0)], (0, -0.04, B + 0.12),
         rose, c, segs=36, resample=0, axis='y', closed=True)
# the bridge on the body, with a bone saddle
tk.box('bridge', -0.055, -0.052, B + 0.03, 0.055, -0.04, B + 0.04, rose, c, bevel=0.003, segs=2)
tk.box('saddle', -0.035, -0.054, B + 0.04, 0.035, -0.05, B + 0.044, bone, c, bevel=0.0015, segs=2)
# the neck: an ebony fretboard on a wood neck, running up
NZ0, NZ1 = B + 0.36, B + 0.78
tk.box('neck', -0.024, -0.02, NZ0, 0.024, 0.02, NZ1, spruce, c, bevel=0.005, segs=2)
tk.box('fretboard', -0.024, -0.026, NZ0 + 0.02, 0.024, -0.02, NZ1, ebony, c, bevel=0.002, segs=2)
# frets along the board
for k in range(11):
    z = NZ0 + 0.04 + k * 0.035
    tk.box('fret%d' % k, -0.024, -0.027, z, 0.024, -0.0255, z + 0.002, gold, c)
# the nut and the headstock with a tuner each side
tk.box('nut', -0.024, -0.026, NZ1 - 0.005, 0.024, -0.02, NZ1 + 0.005, bone, c)
tk.box('headstock', -0.036, -0.018, NZ1, 0.036, 0.018, NZ1 + 0.12, ebony, c, bevel=0.008, segs=3)
for k, z in enumerate((NZ1 + 0.03, NZ1 + 0.06, NZ1 + 0.09)):
    for s in (-1, 1):
        tk.rod('tuner_post', (s * 0.034, 0.0, z), (s * 0.05, 0.0, z), 0.0025, gold, c, segs=6)
        tk.blob('tuner_knob', (s * 0.056, 0.0, z), (0.009, 0.006, 0.009), gold, c, segs=8, rings=6)
# a stand: three turned legs meeting under the body
hub = (0.0, 0.0, 0.0)
tk.lathe('stand_hub', [(0.0, 0.0), (0.03, 0.0), (0.04, 0.02), (0.02, 0.05), (0.0, 0.05)], (0, 0, 0), stand, c, segs=20, resample=3)
for k in range(3):
    a = math.radians(90 + k * 120)
    tk.tube_path('stand_leg%d' % k, [(0.0, 0.0, 0.02), (math.cos(a) * 0.09, math.sin(a) * 0.09, 0.01),
                                     (math.cos(a) * 0.15, math.sin(a) * 0.15, 0.0)], 0.009, stand, c, segs=8)
# a cradle arm holding the body on the stand
tk.tube_path('stand_cradle', [(0.0, 0.05, B - 0.02), (0.0, 0.0, B - 0.02), (0.0, -0.05, B - 0.02)], 0.01, stand, c, segs=8)
tk.rod('stand_post', (0.0, 0.0, 0.05), (0.0, 0.0, B - 0.02), 0.012, stand, c, segs=8)

K.finish()
