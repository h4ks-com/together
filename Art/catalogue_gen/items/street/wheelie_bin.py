"""A household wheelie bin (a 240 litre one): a tapered open tub with a lip round the top, ribs down its sides and
front, a lifting bar under the front lip for the lorry's comb, feet at the front, an axle and two rubber wheels at
the back below the handle, and a lid hinged along the back that lifts right over. The front faces -y."""
import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import casework as C
from foodkit import _map
tk = K.start('wheelie_bin')
M = tk.mat
c = tk.col('item')
rnd = random.Random(11)

green = M('plastic_bin_green', '#4F7A5E', rough=0.55, paint=0.05)
lidg = M('plastic_bin_lid', '#5E8B6C', rough=0.5, paint=0.05)
dark = M('plastic_bin_dark', '#3C5E48', rough=0.6, paint=0.04)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0.02)
grey = M('plastic_grey', '#8C9096', rough=0.45, paint=0.03)
steel = M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03)
white = M('paint_white', '#F4F1EA', rough=0.5, paint=0.04)

Z0, ZT = 0.055, 0.975           # the tub's floor and top edge
YB = 0.035                      # the tub leans back a little: its middle sits this far behind the axle line's middle


def ring(z):
    """Half sizes of the tub at height z: narrow at the foot, flaring to the top."""
    t = (z - Z0) / (ZT - Z0)
    return 0.225 + 0.06 * t, 0.255 + 0.075 * t


# the tub: an outer skin, hollowed out with a smaller one so it is open at the top with walls of real thickness
secs = []
for i in range(9):
    z = Z0 + (ZT - Z0) * i / 8
    rx, ry = ring(z)
    secs.append(((0, YB * (1 - i / 8), z), rx, ry))
outer = tk.loft('tub', secs, green, c, n=40, p=3.4)
inner_secs = [((0, YB * (1 - i / 8), Z0 + 0.022 + (ZT + 0.05 - Z0 - 0.022) * i / 8), ring(Z0 + (ZT - Z0) * i / 8)[0] - 0.011, ring(Z0 + (ZT - Z0) * i / 8)[1] - 0.011) for i in range(9)]
inner = tk.loft('tub_in', inner_secs, green, c, n=40, p=3.4)
tk.cut(outer, inner)
outer.data.materials.clear(); outer.data.materials.append(green)
# a faint wobble, as moulded plastic has
_map(outer, lambda p: (p.x * (1 + 0.004 * math.sin(p.z * 23)), p.y * (1 + 0.004 * math.cos(p.z * 19)), p.z))

# the rolled lip round the top
rx, ry = ring(ZT)
lip = tk.loft('lip', [((0, 0, ZT - 0.03), rx + 0.016, ry + 0.016), ((0, 0, ZT + 0.006), rx + 0.02, ry + 0.02)], green, c, n=40, p=3.6)
lip_in = tk.loft('lip_in', [((0, 0, ZT - 0.05), rx - 0.012, ry - 0.012), ((0, 0, ZT + 0.03), rx - 0.012, ry - 0.012)], green, c, n=40, p=3.6)
tk.cut(lip, lip_in)
lip.data.materials.clear(); lip.data.materials.append(green)

# ribs down the sides and the front, following the flare of the wall
for side in (-1, 1):
    for y in (-0.11, 0.1):
        a = (side * (ring(Z0 + 0.12)[0] + 0.004), y, Z0 + 0.12)
        b = (side * (ring(ZT - 0.08)[0] + 0.004), y * 1.2, ZT - 0.08)
        tk.rod('rib', a, b, 0.011, green, c, segs=8)
for x in (-0.12, 0.12):
    a = (x, -(ring(Z0 + 0.14)[1] + 0.004) + YB * 0.85, Z0 + 0.14)
    b = (x * 1.15, -(ring(ZT - 0.16)[1] + 0.004) + YB * 0.15, ZT - 0.16)
    tk.rod('rib_f', a, b, 0.011, green, c, segs=8)
# the lifting bar under the front lip, standing off on two webs
fy = -(ring(ZT - 0.07)[1] + 0.03)
tk.box('comb_bar', -0.2, fy - 0.018, ZT - 0.105, 0.2, fy + 0.012, ZT - 0.07, dark, c, bevel=0.006, segs=2)
for x in (-0.17, 0.17):
    tk.box('comb_web', x - 0.012, fy, ZT - 0.11, x + 0.012, fy + 0.04, ZT - 0.03, dark, c, bevel=0.003, segs=1)
# two feet at the front
for x in (-0.15, 0.15):
    tk.box('foot', x - 0.045, -0.24, 0.0, x + 0.045, -0.16, Z0 + 0.012, dark, c, bevel=0.01, segs=2)
# a painted house number on the front, as people do
plate = tk.box('number_patch', -0.075, -(ring(0.55)[1]) + YB * 0.45 - 0.006, 0.47, 0.075, -(ring(0.55)[1]) + YB * 0.45 + 0.002, 0.63, white, c, bevel=0.004, segs=2)

# the back: the axle housing, the axle, the wheels
AY, AR = 0.275, 0.105           # axle's place behind the middle, and the wheels' radius
tk.box('axle_housing', -0.23, AY - 0.05, AR - 0.03, 0.23, AY + 0.03, AR + 0.05, dark, c, bevel=0.015, segs=2)
tk.rod('axle', (-0.31, AY, AR), (0.31, AY, AR), 0.011, steel, c, segs=10)
for side in (-1, 1):
    x = side * 0.285
    tyre = tk.lathe('tyre', [(0.07, -0.026), (0.096, -0.026), (AR, -0.016), (AR, 0.016), (0.096, 0.026), (0.07, 0.026)],
                    (x, AY, AR), rubber, c, segs=36, axis='x', resample=0, closed=True)
    hub = tk.lathe('hub', [(0.0, -0.022), (0.05, -0.022), (0.07, -0.018), (0.07, 0.018), (0.05, 0.022), (0.0, 0.022)],
                   (x, AY, AR), grey, c, segs=28, axis='x', resample=0)
    tk.blob('hub_cap', (x + side * 0.024, AY, AR), (0.008, 0.026, 0.026), steel, c, segs=12, rings=6)

# the handle across the back above the lid's hinge, on two brackets moulded into the tub
HY, HZ = ring(ZT)[1] + 0.05, ZT + 0.015
tk.rod('handle', (-0.24, HY, HZ), (0.24, HY, HZ), 0.017, dark, c, segs=12)
for x in (-0.22, 0.22):
    tk.box('handle_bracket', x - 0.02, HY - 0.06, HZ - 0.07, x + 0.02, HY + 0.012, HZ + 0.012, dark, c, bevel=0.008, segs=2)

# the lid: a shallow tray shape with a deep front edge to lift it by, ribbed on top, hinged along the back
L = []
lrx, lry = ring(ZT)[0] + 0.03, ring(ZT)[1] + 0.03
L.append(tk.loft('lid', [((0, -0.008, ZT + 0.008), lrx, lry), ((0, -0.008, ZT + 0.03), lrx - 0.004, lry - 0.004),
                          ((0, -0.008, ZT + 0.04), lrx - 0.03, lry - 0.03)], lidg, c, n=40, p=4.2))
L.append(tk.box('lid_front_edge', -lrx + 0.04, -lry - 0.012, ZT - 0.02, lrx - 0.04, -lry + 0.02, ZT + 0.03, lidg, c, bevel=0.008, segs=2))
L.append(tk.box('lid_grip', -0.09, -lry - 0.02, ZT - 0.028, 0.09, -lry - 0.004, ZT - 0.006, dark, c, bevel=0.005, segs=2))
for x in (-0.15, -0.05, 0.05, 0.15):                         # stiffening ribs moulded across the top
    L.append(tk.box('lid_rib', x - 0.008, -lry + 0.06, ZT + 0.036, x + 0.008, lry - 0.09, ZT + 0.05, lidg, c, bevel=0.004, segs=1))
for x in (-0.16, 0.16):                                      # the hinge knuckles
    L.append(tk.rod('lid_hinge', (x - 0.04, lry - 0.012, ZT + 0.012), (x + 0.04, lry - 0.012, ZT + 0.012), 0.014, lidg, c, segs=10))
C.lid('lid', L, lry - 0.012, ZT + 0.012, angle=112)

K.inside('bin', (-0.19, -0.2, Z0 + 0.03), (0.19, 0.22, ZT - 0.04))
K.finish()
