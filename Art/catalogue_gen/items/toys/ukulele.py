import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('ukulele')
M = tk.mat
c = tk.col('item')

body_m = M('paint_ukulele_pastel', '#B9E5DA', rough=0.4, paint=0.04, scale=8)
neck_m = M('wood_ukulele_neck', '#E6C79A', rough=0.4, paint=0.04, scale=8)
ebony = M('wood_ukulele_board', '#4A3A30', rough=0.35, paint=0.02, scale=8)
bridge_m = M('wood_ukulele_bridge', '#C9A27A', rough=0.4, paint=0.03, scale=8)
gold = M('metal_ukulele_tuner', '#D8B46A', rough=0.3, paint=0.03, scale=10)
hole = M('paint_ukulele_hole', '#24302C', rough=0.9, paint=0.02, scale=6)
rose = M('paint_ukulele_decal', '#F4A7B9', rough=0.5, paint=0.03, scale=6)

B = 0.0
# the body, stacked elliptical sections
body = [
    ((0, 0, 0.0), 0.085, 0.022),
    ((0, 0, 0.04), 0.095, 0.026),
    ((0, 0, 0.09), 0.08, 0.024),
    ((0, 0, 0.12), 0.065, 0.02),
    ((0, 0, 0.14), 0.075, 0.023),
    ((0, 0, 0.18), 0.085, 0.024),
    ((0, 0, 0.2), 0.08, 0.022),
]
tk.loft('uke_body', body, body_m, c, n=36, p=2.2)
# a painted flower on the front, and the sound hole
tk.lathe('uke_hole', [(0.02, -0.002), (0.03, -0.002), (0.03, 0.0), (0.02, 0.0)], (0, -0.024, 0.09),
         hole, c, segs=24, resample=0, axis='y', closed=True)
for k in range(5):
    a = 2 * math.pi * k / 5
    tk.blob('uke_petal%d' % k, (math.cos(a) * 0.038, -0.024, 0.165 + math.sin(a) * 0.02), (0.016, 0.003, 0.009),
            rose, c, segs=10, rings=6)
# bridge
tk.box('uke_bridge', -0.03, -0.024, 0.03, 0.03, -0.018, 0.04, bridge_m, c, bevel=0.002, segs=2)
# neck and fingerboard, rising from the body
NZ0, NZ1 = 0.2, 0.5
tk.box('uke_neck', -0.017, -0.012, NZ0, 0.017, 0.012, NZ1, neck_m, c, bevel=0.003, segs=2)
tk.box('uke_board', -0.017, -0.015, NZ0 + 0.01, 0.017, -0.012, NZ1, ebony, c, bevel=0.0015, segs=2)
for k in range(12):
    z = NZ0 + 0.02 + k * 0.022
    tk.box('uke_fret%d' % k, -0.017, -0.0155, z, 0.017, -0.0148, z + 0.0015, gold, c)
# headstock with four tuners
tk.box('uke_head', -0.02, -0.009, NZ1, 0.02, 0.009, NZ1 + 0.05, neck_m, c, bevel=0.003, segs=2)
for k, z in enumerate((NZ1 + 0.015, NZ1 + 0.035)):
    for s in (-1, 1):
        tk.rod('uke_post', (s * 0.02, 0.0, z), (s * 0.03, 0.0, z), 0.0018, gold, c, segs=6)
        tk.blob('uke_knob', (s * 0.034, 0.0, z), (0.006, 0.004, 0.006), gold, c, segs=8, rings=6)

K.finish()
