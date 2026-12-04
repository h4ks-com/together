import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('dollhouse')
M = tk.mat
c = tk.col('item')

wall = M('paint_dollhouse_wall', '#F7E3C9', rough=0.8, paint=0.03, scale=6)
trim = M('paint_dollhouse_trim', '#C9A6DE', rough=0.6, paint=0.03, scale=6)
roof = M('paint_dollhouse_roof', '#E58C86', rough=0.7, paint=0.04, scale=8)
floor = M('wood_dollhouse_floor', '#D9AE7E', rough=0.55, paint=0.05, scale=6)
glass = M('glass_dollhouse_window', '#CFEAF2', rough=0.05, paint=0.0, scale=4)
door = M('paint_dollhouse_door', '#8FC9B0', rough=0.5, paint=0.03, scale=6)
inside = M('paint_dollhouse_inside', '#FBEFD9', rough=0.9, paint=0.02, scale=6)
brass = M('metal_dollhouse_brass', '#D8A95B', rough=0.3, paint=0.03, scale=10)

W, D, H1, H2, T = 0.6, 0.42, 0.3, 0.6, 0.02   # width, depth, storey height, total wall height, wall thickness
# ground floor slab and upper floor slab
tk.box('dh_base', -W / 2 - 0.02, -D / 2 - 0.02, -0.02, W / 2 + 0.02, D / 2 + 0.02, 0.0, floor, c, bevel=0.005, segs=2)
tk.box('dh_floor1', -W / 2, -D / 2, H1 - 0.01, W / 2, D / 2, H1, floor, c, bevel=0.004, segs=2)
# outer walls, with a front door and windows cut out of the front
tk.box('dh_back', -W / 2, D / 2 - T, 0, W / 2, D / 2, H2, wall, c, bevel=0.005, segs=2)
tk.box('dh_left', -W / 2, -D / 2, 0, -W / 2 + T, D / 2, H2, wall, c, bevel=0.005, segs=2)
tk.box('dh_right', W / 2 - T, -D / 2, 0, W / 2, D / 2, H2, wall, c, bevel=0.005, segs=2)
# front wall pieces around the door and windows
fy0, fy1 = -D / 2, -D / 2 + T
tk.box('dh_front_l', -W / 2, fy0, 0, -0.1, fy1, H2, wall, c, bevel=0.005, segs=2)
tk.box('dh_front_r', 0.1, fy0, 0, W / 2, fy1, H2, wall, c, bevel=0.005, segs=2)
tk.box('dh_front_mid', -0.1, fy0, 0, 0.1, fy1, 0.42, wall, c, bevel=0.005, segs=2)
tk.box('dh_front_top', -0.1, fy0, 0.42, 0.1, fy1, H2, wall, c, bevel=0.005, segs=2)
tk.box('dh_front_upper', -0.1, fy0, H1 + 0.1, 0.1, fy1, H2, wall, c, bevel=0.005, segs=2)
# a middle wall between the two rooms on the ground floor
tk.box('dh_partition', -0.01, -D / 2 + T, 0.0, 0.01, D / 2 - T, H1, wall, c, bevel=0.003, segs=2)
# door: frame, leaf, and a brass knob
tk.box('dh_door', -0.09, fy0 - 0.004, 0.0, 0.09, fy1 + 0.004, 0.25, door, c, bevel=0.005, segs=2)
tk.blob('dh_knob', (0.07, fy0 - 0.012, 0.13), (0.008, 0.006, 0.008), brass, c, segs=10, rings=6)
# windows with frames and glass
for (wx, wz) in ((-0.2, 0.36), (0.2, 0.36), (-0.2, 0.06), (0.2, 0.06)):
    if wz > 0.3:
        z0, z1 = 0.33, 0.52
    else:
        z0, z1 = 0.1, 0.25
    tk.box('dh_win_frame', wx - 0.07, fy0 - 0.004, z0 - 0.01, wx + 0.07, fy1 + 0.004, z1 + 0.01, trim, c, bevel=0.003, segs=2)
    tk.box('dh_win_glass', wx - 0.055, fy0 - 0.008, z0, wx + 0.055, fy0 - 0.006, z1, glass, c)
# roof: two sloping planes meeting at a ridge, overhanging the walls
RH = 0.25
half = W / 2 + 0.04
th = math.atan2(RH, half)
L = half / math.cos(th)
ZR = H2 + RH       # ridge height
# two roof planes, each built flat along the ridge then tipped down about it
for s in (-1, 1):
    x0, x1 = (0.0, L) if s > 0 else (-L, 0.0)
    r = tk.box('dh_roof%d' % s, x0, -D / 2 - 0.04, ZR - 0.03, x1, D / 2 + 0.04, ZR, roof, c, bevel=0.005, segs=2)
    tk.rot(r, ry=s * math.degrees(th), pivot=(0, 0, ZR))
# the ridge cap
tk.box('dh_ridge', -0.02, -D / 2 - 0.045, ZR - 0.005, 0.02, D / 2 + 0.045, ZR + 0.012, trim, c, bevel=0.004, segs=2)
# chimney
tk.box('dh_chimney', 0.14, -0.1, H2 + 0.12, 0.2, 0.0, H2 + 0.3, roof, c, bevel=0.004, segs=2)
# a little window in the gable
tk.cyl('dh_round_win', 0.0, fy0 - 0.004, H2 + 0.02, H2 + 0.07, 0.035, 0.035, glass, c, segs=20)

K.finish()
