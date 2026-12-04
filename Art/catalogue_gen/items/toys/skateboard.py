import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('skateboard')
M = tk.mat
c = tk.col('item')
from mathutils import Vector

maple = M('wood_skate_deck', '#E9C896', rough=0.45, paint=0.04, scale=8)
grip = M('rubber_skate_grip', '#3E3A44', rough=0.9, paint=0.02, scale=20)
metal = M('metal_skate_truck', '#C8CCD6', rough=0.35, paint=0.03, scale=10)
wheel = M('rubber_skate_wheel', '#F7A3C0', rough=0.6, paint=0.03, scale=8)
bearing = M('metal_skate_bearing', '#E8E8EE', rough=0.2, paint=0.02, scale=10)
sticker1 = M('paint_skate_star', '#FFE27A', rough=0.5, paint=0.03, scale=6)
sticker2 = M('paint_skate_mint', '#9FE3CF', rough=0.5, paint=0.03, scale=6)
sticker3 = M('paint_skate_blue', '#8EC7F2', rough=0.5, paint=0.03, scale=6)

L, Wd = 0.8, 0.2
DZ0, DZ1 = 0.075, 0.09    # deck bottom and top heights (the wheels sit below the trucks)
# the deck, a long board with rounded ends
tk.box('deck', -L / 2, -Wd / 2, DZ0, L / 2, Wd / 2, DZ1, maple, c, bevel=0.012, segs=4)
# a grip tape layer on top, slightly inset
tk.box('grip', -L / 2 + 0.03, -Wd / 2 + 0.02, DZ1, L / 2 - 0.03, Wd / 2 - 0.02, DZ1 + 0.002, grip, c, bevel=0.002, segs=2)
# kicked-up nose and tail, a little curl at each end
for s in (-1, 1):
    tk.box('kick%d' % s, s * (L / 2 - 0.05) - 0.03, -Wd / 2 + 0.02, DZ1 - 0.02,
           s * (L / 2 - 0.05) + 0.03, Wd / 2 - 0.02, DZ1 + 0.015, maple, c, bevel=0.006, segs=2)
# stickers on the top
tk.flat('deck_stickers', (0, 0, DZ1 + 0.0025), (1, 0, 0), (0, 1, 0), [
    ('disc', -0.22, 0.02, 0.035, 0.035, sticker1),
    ('disc', 0.05, -0.03, 0.03, 0.03, sticker2),
    ('rect', 0.22, 0.02, 0.07, 0.04, sticker3),
], c)
# two trucks, each a metal baseplate and a hanger
for x in (-0.28, 0.28):
    tk.box('truck_base%d' % x, x - 0.05, -0.04, DZ0 - 0.02, x + 0.05, 0.04, DZ0, metal, c, bevel=0.004, segs=2)
    tk.box('truck_hanger%d' % x, x - 0.012, -0.07, DZ0 - 0.07, x + 0.012, 0.07, DZ0 - 0.02, metal, c, bevel=0.005, segs=3)
    # the axle
    tk.rod('axle%d' % x, (x, -0.085, 0.025), (x, 0.085, 0.025), 0.004, metal, c, segs=8)
    # two wheels at each truck end: upright cylinders centred on the axle, then tipped so their axis runs along y
    for s in (-1, 1):
        wy = s * 0.085
        cyl = tk.cyl('wheel%d_%d' % (x * 100, s), x, wy, 0.01, 0.04, 0.025, 0.025, wheel, c, segs=20)
        tk.rot(cyl, rx=90, pivot=(x, wy, 0.025))

K.finish()
