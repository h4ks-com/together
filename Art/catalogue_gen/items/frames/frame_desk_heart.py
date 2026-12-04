import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('frame_desk_heart')
M = tk.mat
c = tk.col('item')

rose = M('paint_pastel_rose', '#F2A7B8', paint=0.03)
rose_d = M('paint_pastel_rose_dark', '#E08FA3', paint=0.03)
photo = M('photo_slot', '#D9D9D9', paint=0.0, rough=0.8)

S = 0.2 / 34.0          # heart curve spans about 0.2 m
zc = 0.13               # centre of the heart, above the stand
pts = []
for k in range(36):
    t = 2 * math.pi * k / 36
    x = 16 * math.sin(t) ** 3
    zz = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
    pts.append((x * S, -0.006, zc + zz * S))
# the heart outline as one smooth closed tube, with a slightly larger rim
tk.tube_path('heart_rim', pts, 0.011, rose, c, segs=10, closed=True)
tk.tube_path('heart_back', [(p[0] * 0.88, -0.02, zc + (p[2] - zc) * 0.88) for p in pts], 0.006, rose_d, c, segs=8, closed=True)
# photo picture area: one flat quad inside the heart
tk.flat('photo', (0, -0.009, zc - 0.005), (1, 0, 0), (0, 0, 1), [('rect', 0, 0, 0.11, 0.09, photo)], c)
# stand: a small rounded foot and a back strut
tk.box('foot', -0.06, -0.03, 0.0, 0.06, 0.05, 0.012, rose_d, c, bevel=0.005, segs=2)
tk.rod('strut', (0, 0.03, 0.012), (0, 0.0, zc - 0.07), 0.006, rose_d, c, segs=8)

K.finish()
