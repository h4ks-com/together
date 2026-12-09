import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import casework as C
tk = K.start('wardrobe_double')
M = tk.mat
c = tk.col('item')

paint = M('paint_pastel_blue', '#A9CBE6', paint=0.03)
paint_d = M('paint_pastel_blue_dark', '#8FB3D4', paint=0.03)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
wood_c = M('wood_caramel', '#CC9367', scale=2)
mirror = M('mirror', '#E8EEF2', rough=0.04, paint=0)

W, D, H = 1.2, 0.58, 2.0
G = 0.004  # gap between door and carcass
# plinth, carcass, top
tk.box('plinth', -W / 2 + 0.03, -D / 2 + 0.04, 0.0, W / 2 - 0.03, D / 2 - 0.03, 0.09, paint_d, c, bevel=0.01, segs=3)
tk.box('side_L', -W / 2, -D / 2, 0.09, -W / 2 + 0.024, D / 2, H - 0.03, paint, c, bevel=0.01, segs=3)
tk.box('side_R', W / 2 - 0.024, -D / 2, 0.09, W / 2, D / 2, H - 0.03, paint, c, bevel=0.01, segs=3)
tk.box('back', -W / 2 + 0.024, D / 2 - 0.012, 0.09, W / 2 - 0.024, D / 2, H - 0.03, paint_d, c, bevel=0.004, segs=2)
tk.box('top', -W / 2 - 0.01, -D / 2 - 0.02, H - 0.03, W / 2 + 0.01, D / 2 + 0.01, H, paint, c, bevel=0.012, segs=4)
tk.box('cornice', -W / 2 - 0.02, -D / 2 - 0.03, H, W / 2 + 0.02, D / 2 + 0.02, H + 0.035, paint_d, c, bevel=0.012, segs=4)
tk.box('shelf', -W / 2 + 0.024, -D / 2 + 0.024, H - 0.3, W / 2 - 0.024, D / 2 - 0.012, H - 0.3 + 0.024, paint, c, bevel=0.005, segs=2)
tk.rod('rail_bar', (-W / 2 + 0.024, 0.02, H - 0.37), (W / 2 - 0.024, 0.02, H - 0.37), 0.012, brass, c, segs=12)
tk.box('floor', -W / 2 + 0.024, -D / 2 + 0.024, 0.09, W / 2 - 0.024, D / 2 - 0.012, 0.115, paint, c, bevel=0.004, segs=2)
# a few hangers on the rail, and a low shoe board
for hx in (-0.36, -0.2, 0.12, 0.31):
    tk.arc('hanger', (hx, 0.02, H - 0.44), 0.19, 20, 160, 0.006, wood_c, c, plane='yz', steps=14, segs=6)
    tk.rod('hanger_bar', (hx, 0.02 - 0.178, H - 0.375), (hx, 0.02 + 0.178, H - 0.375), 0.005, wood_c, c, segs=6)
    tk.arc('hanger_hook', (hx, 0.02, H - 0.345), 0.022, -40, 200, 0.003, brass, c, plane='yz', steps=10, segs=6)
C.bay('floor', -W / 2 + 0.03, W / 2 - 0.03, -D / 2 + 0.03, D / 2 - 0.02, 0.115, 1.0)
C.bay('top_shelf', -W / 2 + 0.03, W / 2 - 0.03, -D / 2 + 0.03, D / 2 - 0.02, H - 0.3 + 0.024, H - 0.035)

# two doors, each a framed panel with a centre raised panel and a mirror-free finish
half = W / 2
for side, (x0, x1) in (('L', (-half + 0.024 + G, -G)), ('R', (G, half - 0.024 - G))):
    q = []
    st = 0.075       # stile and rail width
    z0, z1 = 0.09 + G, H - 0.03 - G
    fy0, fy1 = -D / 2 - 0.02, -D / 2 + 0.0
    fy1 = -D / 2 + 0.022
    q.append(tk.box('stile_a', x0, fy0, z0, x0 + st, fy1, z1, paint, c, bevel=0.008, segs=3))
    q.append(tk.box('stile_b', x1 - st, fy0, z0, x1, fy1, z1, paint, c, bevel=0.008, segs=3))
    q.append(tk.box('rail_top', x0, fy0, z1 - st, x1, fy1, z1, paint, c, bevel=0.008, segs=3))
    q.append(tk.box('rail_bot', x0, fy0, z0, x1, fy1, z0 + 0.1, paint, c, bevel=0.008, segs=3))
    q.append(tk.box('rail_mid', x0 + st, fy0, 0.9, x1 - st, fy1, 0.9 + 0.06, paint, c, bevel=0.008, segs=3))
    # raised panels (proud of the frame), two per door
    for (pz0, pz1) in ((0.9 + 0.06 + 0.04, z1 - st - 0.06), (z0 + 0.1 + 0.04, 0.9 - 0.04)):
        q.append(tk.box('panel', x0 + st + 0.03, fy0 - 0.006, pz0, x1 - st - 0.03, fy0 + 0.012, pz1, paint_d, c, bevel=0.012, segs=4))
    # a turned knob on the inner stile
    kx = x1 - st / 2 if side == 'L' else x0 + st / 2
    q.append(tk.blob('knob', (kx, fy0 - 0.02, 1.0), (0.018, 0.02, 0.018), brass, c, segs=14, rings=8))
    q.append(tk.rod('stem', (kx, fy0, 1.0), (kx, fy0 - 0.012, 1.0), 0.005, brass, c, segs=8))
    K.part('door_' + ('left' if side == 'L' else 'right'), q, kind='door', hinge=(x0 if side == 'L' else x1, fy0 + 0.02, z0), angle=110)

# plinth feet at each corner
for x in (-W / 2 + 0.07, W / 2 - 0.07):
    for y in (-D / 2 + 0.07, D / 2 - 0.07):
        tk.lathe('foot', [(0.0, 0.0), (0.025, 0.0), (0.03, 0.01), (0.02, 0.03), (0.0, 0.03)], (x, y, 0.0), wood_c, c, segs=16)

K.finish()
