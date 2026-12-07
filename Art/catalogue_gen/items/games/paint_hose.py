"""Paint hose (200 shots). A pressure sprayer you carry in both hands: a clear tank of paint (paint_load) lying along the
top, with end caps, a pump handle and a pressure gauge; a spray-gun handle with a squeeze lever under its front; a
coiled hose looping from the tank's foot to the handle; and a long wand with a foam grip for the other hand and a
flat fan nozzle at the end. Upright, nozzle at -y."""
import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('paint_hose')
M = tk.mat
c = tk.col('item')

body = M('plastic_coral', '#F59A8C', paint=0.04, rough=0.45)
accent = M('plastic_sky', '#A9CDEB', paint=0.04, rough=0.45)
dark = M('rubber_charcoal', '#3A3A44', paint=0.05, rough=0.85)
foam = M('fabric_foam_lilac', '#B9A6E8', paint=0.08, scale=30, rough=0.9)
metal = M('metal_steel', '#A9B0BA', rough=0.3)
glass = M('glass_clear', '#DDEEF5', rough=0.05)
load = M('paint_load', '#FF7FB3', rough=0.3)
white = M('plastic_ivory', '#F3EEE2', rough=0.4)

ZT = 0.2           # the tank's axis
YT0, YT1 = 0.05, 0.3
RT = 0.062
# the tank: a clear shell, the paint inside (two thirds full), coloured end caps with ribs
tk.lathe('tank', [(0.0, YT0 + 0.01), (RT, YT0 + 0.01), (RT, YT1 - 0.01), (0.0, YT1 - 0.01)], (0, 0, ZT), glass, c, segs=40, axis='y', resample=0)
paint = tk.lathe('paint', [(0.0, YT0 + 0.012), (RT - 0.003, YT0 + 0.012), (RT - 0.003, YT1 - 0.012), (0.0, YT1 - 0.012)], (0, 0, ZT), load, c, segs=40, axis='y', resample=0)
tk.cut(paint, tk.box('air', -0.1, YT0, ZT + 0.022, 0.1, YT1, ZT + 0.1))
for y0, y1 in ((YT0 - 0.012, YT0 + 0.016), (YT1 - 0.016, YT1 + 0.012)):
    tk.lathe('cap', [(0.0, y0), (RT - 0.01, y0), (RT + 0.004, y0 + 0.008), (RT + 0.004, y1 - 0.004), (RT, y1), (0.0, y1)], (0, 0, ZT), body, c, segs=40, axis='y')
    for k in range(16):      # grip ribs round each cap
        rib = tk.box('cap_rib', -0.002, y0 + 0.006, ZT + RT + 0.002, 0.002, y1 - 0.006, ZT + RT + 0.006, body, c, bevel=0.001, segs=1)
        tk.rot(rib, ry=k * 360 / 16, pivot=(0, 0, ZT))
for k in range(3):           # straps round the tank
    y = YT0 + 0.07 + k * 0.06
    tk.lathe('strap', [(RT - 0.001, y - 0.006), (RT + 0.003, y - 0.006), (RT + 0.003, y + 0.006), (RT - 0.001, y + 0.006)], (0, 0, ZT), accent, c, segs=40, axis='y', resample=0)
# pump handle on top: a plunger and a T bar
tk.cyl('plunger', 0, YT1 - 0.06, ZT + RT, ZT + RT + 0.05, 0.009, material=metal, coll=c, segs=16)
tk.lathe('pump_collar', [(0.0, ZT + RT - 0.004), (0.02, ZT + RT - 0.004), (0.02, ZT + RT + 0.012), (0.0, ZT + RT + 0.012)], (0, YT1 - 0.06, 0), body, c, segs=24, resample=0)
tk.lathe('t_bar', [(0.0, -0.05), (0.01, -0.05), (0.011, -0.045), (0.011, 0.045), (0.01, 0.05), (0.0, 0.05)], (0, YT1 - 0.06, ZT + RT + 0.058), dark, c, segs=20, axis='x')
# pressure gauge on the side, facing the holder's right
tk.lathe('gauge', [(0.0, 0.0), (0.019, 0.0), (0.02, 0.004), (0.02, 0.014), (0.0, 0.016)], (RT - 0.004, YT0 + 0.11, ZT + 0.02), metal, c, segs=28, axis='x', resample=0)
tk.lathe('gauge_face', [(0.0, 0.0), (0.016, 0.0), (0.0, 0.0005)], (RT + 0.0125, YT0 + 0.11, ZT + 0.02), white, c, segs=28, axis='x', resample=0)
tk.box('needle', RT + 0.013, YT0 + 0.108, ZT + 0.02, RT + 0.0138, YT0 + 0.112, ZT + 0.033, body, c)
# the handle: a spray-gun grip under the tank's front, with a squeeze lever
rake = 0.3
def gy(z):
    return 0.08 + (ZT - RT - 0.005 - z) * rake
tk.loft('grip', [((0, gy(0.0), 0.0), 0.017, 0.024), ((0, gy(0.04), 0.04), 0.017, 0.022), ((0, gy(0.09), 0.09), 0.016, 0.021),
                 ((0, gy(ZT - RT - 0.005), ZT - RT - 0.005), 0.02, 0.03)], body, c, n=28, p=2.8)
tk.tube_path('lever', [(0, 0.05, ZT - RT - 0.01), (0, 0.035, ZT - RT - 0.04), (0, 0.036, 0.06), (0, 0.045, 0.025)], [0.006, 0.0065, 0.0065, 0.005], dark, c, segs=10)
tk.tube_path('guard', [(0, 0.03, ZT - RT - 0.004), (0, 0.012, ZT - RT - 0.04), (0, 0.016, 0.03), (0, gy(0.015) - 0.02, 0.012)], 0.004, accent, c, segs=10)
# the wand: from the tank's foot out to the nozzle, a foam grip half way
YW, ZW = -0.43, ZT - 0.03
tk.tube_path('wand', [(0, YT0 - 0.005, ZW), (0, -0.1, ZW), (0, YW + 0.03, ZW)], 0.0095, metal, c, segs=16)
tk.lathe('foam', [(0.0, -0.3), (0.018, -0.3), (0.019, -0.29), (0.019, -0.18), (0.018, -0.17), (0.0, -0.17)], (0, 0, ZW), foam, c, segs=28, axis='y')
for k in range(5):
    y = -0.285 + k * 0.026
    tk.lathe('foam_ring', [(0.0, y), (0.0195, y), (0.0195, y + 0.004), (0.0, y + 0.004)], (0, 0, ZW), foam, c, segs=28, axis='y', resample=0)
tk.lathe('ferrule', [(0.0, YW + 0.05), (0.012, YW + 0.05), (0.012, YW + 0.03), (0.0, YW + 0.03)], (0, 0, ZW), body, c, segs=24, axis='y', resample=0)
nozzle = tk.loft_y('nozzle', [(YW + 0.032, 0, ZW, 0.01, 0.01), (YW + 0.015, 0, ZW, 0.016, 0.009), (YW, 0, ZW, 0.022, 0.005)], accent, c, n=24, p=3, resample=0)
tk.box('slit', -0.016, YW - 0.001, ZW - 0.0015, 0.016, YW + 0.002, ZW + 0.0015, dark, c)
tk.loft_y('wand_mount', [(YT0 + 0.004, 0, ZW, 0.014, 0.014), (YT0 - 0.014, 0, ZW, 0.012, 0.012)], body, c, n=24, p=2.4, resample=0)
# the coiled hose: from the tank's back foot, looping under, up into the handle
pts = []
for k in range(80):
    t = k / 79
    y = YT1 - 0.02 - t * 0.2
    a = t * math.pi * 2 * 5
    pts.append((math.cos(a) * 0.022, y, ZT - RT - 0.035 + math.sin(a) * 0.022 - math.sin(t * math.pi) * 0.02))
pts.insert(0, (0, YT1 - 0.01, ZT - RT + 0.004))
pts.append((0, gy(ZT - RT - 0.01) + 0.02, ZT - RT - 0.01))
tk.tube_path('hose', pts, 0.0045, dark, c, segs=10)
# feet the tank rests on when put down
for y in (YT0 + 0.04, YT1 - 0.04):
    tk.box('foot', -0.05, y - 0.008, ZT - RT - 0.012, 0.05, y + 0.008, ZT - RT + 0.004, accent, c, bevel=0.004, segs=2)

K.mark('grip', (0, gy(0.07), 0.07))
K.mark('fore', (0, -0.235, ZW))
K.mark('muzzle', (0, YW, ZW))
K.finish()
