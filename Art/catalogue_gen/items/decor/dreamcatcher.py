import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('dreamcatcher')
M = tk.mat
c = tk.col('item')
from mathutils import Vector

wood = M('wood_dreamcatcher_hoop', '#C99A6A', rough=0.5, paint=0.05, scale=6)
cord = M('fabric_dreamcatcher_cord', '#F4E7D2', rough=1.0, paint=0.03, scale=30)
bead = M('ceramic_dreamcatcher_bead', '#F4B6C6', rough=0.3, paint=0.03, scale=6)
feather = M('paint_dreamcatcher_feather', '#E9E2F5', rough=0.9, paint=0.03, scale=8)
feather2 = M('paint_dreamcatcher_feather2', '#B8D9EA', rough=0.9, paint=0.03, scale=8)

R = 0.2
HZ = 0.42           # hoop centre height
# the hoop, a wooden ring lying in the x-z plane
tk.arc('hoop', (0, 0, HZ), R, 0, 360, 0.011, wood, c, plane='xz', steps=48, segs=10)
# the web: spokes from the rim to a centre ring, then a spiral of cord
centre = Vector((0, 0, HZ))
spokes = 8
for k in range(spokes):
    a = 2 * math.pi * k / spokes
    p = centre + Vector((math.cos(a) * R, 0, math.sin(a) * R))
    tk.rod('spoke%d' % k, centre, p, 0.0022, cord, c, segs=5)
tk.arc('web_ring', (0, 0, HZ), 0.06, 0, 360, 0.0022, cord, c, plane='xz', steps=20, segs=5)
tk.arc('web_ring2', (0, 0, HZ), 0.11, 0, 360, 0.0022, cord, c, plane='xz', steps=32, segs=5)
# bead on the web centre
tk.blob('web_bead', (0, 0, HZ), (0.012, 0.012, 0.012), bead, c, segs=12, rings=8)
# loose spokes making a basic spiral link, plus a bead on each
for k in range(spokes):
    a = 2 * math.pi * k / spokes + math.pi / spokes
    tk.blob('bead%d' % k, (math.cos(a) * 0.1, 0, HZ + math.sin(a) * 0.1), (0.008, 0.008, 0.008), bead, c, segs=10, rings=6)
# the hanging loop at the top
tk.arc('top_loop', (0, 0, HZ + R + 0.03), 0.022, 0, 360, 0.0025, cord, c, plane='xz', steps=12, segs=5)
# feathers hanging from the bottom of the hoop, from a single cord
root = Vector((0, 0, HZ - R))
for k, (dx, leng, mat) in enumerate([(-0.06, 0.26, feather), (0.0, 0.3, feather2), (0.06, 0.24, feather)]):
    top = root + Vector((dx * 0.2, 0, 0))
    tip = top + Vector((dx, 0, -leng))
    pts = [top, top.lerp(tip, 0.33), top.lerp(tip, 0.66), tip]
    tk.tube_path('cord%d' % k, [tuple(p) for p in pts], 0.0018, cord, c, segs=4)
    feather_pts = [tuple(top.lerp(tip, s) + Vector((0.012 * math.sin(s * math.pi), 0, 0))) for s in [i / 8 for i in range(9)]]
    tk.tube_path('feather%d' % k, feather_pts, [0.006 * (1 - abs(2 * (i / 8) - 1)) + 0.0015 for i in range(9)],
                 mat, c, segs=5)
    tk.blob('feather_bead%d' % k, tuple(top.lerp(tip, 0.3)), (0.008, 0.008, 0.008), bead, c, segs=10, rings=6)

K.finish()
