import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import bpy
from mathutils import Vector
tk = K.start('deck_chair')
M = tk.mat
c = tk.col('item')
wood = M('wood_deck_chair', '#D9B38C', rough=0.7, paint=0.05, scale=5)
sa = M('fabric_stripe_pink', '#F5A3B5', rough=0.9, paint=0.05, scale=8)
sb = M('fabric_stripe_cream', '#FFF4E6', rough=0.9, paint=0.05, scale=8)


def move(ob, dy, dz):
    for v in ob.data.vertices:
        v.co += Vector((0, dy, dz))
    ob.data.update()
    return ob


parts = []
for sx in (-0.34, 0.34):
    parts.append(tk.rod('front_leg', (sx, -0.5, 0.0), (sx, -0.05, 0.42), 0.018, wood, c, segs=8))
    parts.append(tk.rod('rear_leg', (sx, 0.5, 0.0), (sx, 0.15, 0.42), 0.018, wood, c, segs=8))
    parts.append(tk.rod('seat_rail', (sx, -0.05, 0.42), (sx, 0.2, 0.42), 0.016, wood, c, segs=8))
    parts.append(tk.rod('back_frame', (sx, 0.2, 0.42), (sx, 0.52, 0.82), 0.016, wood, c, segs=8))
    parts.append(tk.rod('arm', (sx, -0.2, 0.62), (sx, 0.15, 0.6), 0.016, wood, c, segs=8))
    parts.append(tk.rod('arm_post', (sx, -0.2, 0.62), (sx, -0.05, 0.42), 0.014, wood, c, segs=8))
parts.append(tk.rod('cross_top', (-0.34, 0.52, 0.82), (0.34, 0.52, 0.82), 0.016, wood, c, segs=8))
parts.append(tk.rod('cross_foot', (-0.34, -0.5, 0.0), (0.34, -0.5, 0.0), 0.014, wood, c, segs=8))
# striped canvas: seat and back made of alternating pink and cream strips
for i in range(6):
    x0 = -0.3 + i * 0.1
    parts.append(tk.soft('seat_strip', x0 + 0.004, -0.05, 0.4, x0 + 0.096, 0.2, 0.44, sa if i % 2 else sb, c, r=0.015, puff=0.0))
for i in range(6):
    x0 = -0.3 + i * 0.1
    s = tk.soft('back_strip', x0 + 0.004, -0.02, 0.0, x0 + 0.096, 0.02, 0.5, sa if i % 2 else sb, c, r=0.012, puff=0.0)
    tk.rot(s, rx=-38, pivot=(0, 0, 0))
    move(s, 0.2, 0.42)
    parts.append(s)
K.finish()
