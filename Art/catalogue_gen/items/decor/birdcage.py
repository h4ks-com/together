import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('birdcage')
M = tk.mat
c = tk.col('item')

brass = M('metal_birdcage_brass', '#D8A95B', rough=0.3, paint=0.03, scale=10)
wood = M('wood_birdcage_perch', '#C8956A', rough=0.5, paint=0.05, scale=6)
pastel = M('metal_birdcage_mint', '#B9E0CF', rough=0.35, paint=0.03, scale=8)
ring_m = M('metal_birdcage_ring', '#C8E9DA', rough=0.35, paint=0.03, scale=8)

H = 0.46
RB = 0.13      # base radius of the cage
# the base ring, the dome top and the finial
tk.lathe('cage_base', [(RB, 0.0), (RB + 0.008, 0.0), (RB + 0.008, 0.012), (RB, 0.012)],
         (0, 0, 0), ring_m, c, segs=48, resample=0, closed=True)
tk.lathe('cage_dome', [(RB, 0.0), (RB * 0.92, 0.2), (RB * 0.7, 0.36), (RB * 0.36, 0.43), (0.0, 0.45)],
         (0, 0, 0), pastel, c, segs=8, resample=0)
# the vertical wires, bowing out over the dome
wires = 16
for k in range(wires):
    a = 2 * math.pi * k / wires
    pts = []
    for s in range(9):
        t = s / 8
        r = RB * (1.0 - 0.7 * t ** 3) if t < 0.99 else 0.0
        if t < 0.75:
            r = RB * (1.0 - 0.45 * (t / 0.75) ** 2)
        z = 0.012 + (H - 0.012) * t
        pts.append((math.cos(a) * r, math.sin(a) * r, z))
    tk.tube_path('wire%d' % k, pts, 0.0035, pastel, c, segs=6)
# horizontal rings around the body to hold the wires
for z in (0.09, 0.2, 0.31):
    tk.arc('band', (0, 0, z), RB * 0.98, 0, 360, 0.0035, ring_m, c, plane='xy', steps=32, segs=6)
# top finial and hanging ring
tk.blob('finial', (0, 0, 0.47), (0.018, 0.018, 0.02), brass, c, segs=14, rings=10)
tk.arc('top_ring', (0, 0, 0.5), 0.03, 0, 360, 0.004, brass, c, plane='xz', steps=16, segs=6)
# the door, a little hatch on the front
tk.box('door', -0.04, -0.14, 0.02, 0.04, -RB + 0.006, 0.16, pastel, c, bevel=0.004, segs=2)
tk.blob('door_knob', (0.02, -0.15, 0.09), (0.006, 0.006, 0.006), brass, c, segs=8, rings=6)
# a perch across the middle
tk.rod('perch', (-0.1, 0.0, 0.2), (0.1, 0.0, 0.2), 0.012, wood, c, segs=10)
for x in (-0.11, 0.11):
    tk.rod('perch_post', (x, 0.0, 0.2), (x * 0.99, 0.0, 0.18), 0.006, wood, c, segs=6)
# a stand, three small feet
tk.lathe('cage_stand', [(0.0, 0.0), (0.09, 0.0), (0.1, 0.012), (0.04, 0.02), (0.0, 0.02)],
         (0, 0, 0), brass, c, segs=32, resample=3)

K.finish()
