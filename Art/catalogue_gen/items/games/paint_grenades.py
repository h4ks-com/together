"""Paint grenades, pack of 3. Three round paint grenades in a webbing carrier: each a soft rubbery ball with a band of
paint showing round its middle through a clear window (paint_load), a screw-top fuse with a spoon lever and a pull
ring. The carrier is a strip of webbing with three elastic loops, a stitched edge, a carry handle along the top and a
snap clip. Held by the handle; the grenades sit in a row front to back (front at -y)."""
import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('paint_grenades')
M = tk.mat
c = tk.col('item')

shell = M('plastic_lime', '#B8E07A', paint=0.05, rough=0.6)
load = M('paint_load', '#FF7FB3', rough=0.3)
glass = M('glass_clear', '#DDEEF5', rough=0.05)
metal = M('metal_steel', '#A9B0BA', rough=0.3)
cap_m = M('plastic_lilac', '#B9A6E8', paint=0.04, rough=0.45)
web = M('fabric_webbing_charcoal', '#3E3E4A', paint=0.06, scale=40, rough=0.9)
stitch = M('fabric_thread_mint', '#A7E3CF', paint=0.02, rough=0.9)

RG = 0.032            # a grenade's radius
ZG = 0.045            # their centres
for k, y in enumerate((-0.068, 0.0, 0.068)):
    # the ball: two halves with the paint band between, little grip dimples
    tk.blob('shell', (0, y, ZG), (RG, RG, RG * 0.98), shell, c, segs=36, rings=20)
    tk.lathe('band', [(RG + 0.0012, ZG - 0.008), (RG + 0.0016, ZG - 0.004), (RG + 0.0016, ZG + 0.004), (RG + 0.0012, ZG + 0.008)], (0, y, 0), load, c, segs=40, resample=0)
    tk.lathe('window', [(RG + 0.0022, ZG - 0.0085), (RG + 0.0028, ZG), (RG + 0.0022, ZG + 0.0085)], (0, y, 0), glass, c, segs=40, resample=0)
    for i in range(10):
        a = 2 * math.pi * (i + 0.5 * (k % 2)) / 10
        for zz in (-0.019, 0.019):
            r = math.sqrt(max(RG * RG - zz * zz, 0)) + 0.0004
            tk.blob('dimple', (math.cos(a) * r, y + math.sin(a) * r, ZG + zz), (0.0028, 0.0028, 0.0028), cap_m, c, segs=8, rings=5)
    # the fuse on top: a threaded collar and cap
    tk.lathe('collar', [(0.0, ZG + RG - 0.004), (0.011, ZG + RG - 0.004), (0.011, ZG + RG + 0.006), (0.0, ZG + RG + 0.006)], (0, y, 0), metal, c, segs=24, resample=0)
    tk.lathe('cap', [(0.0, ZG + RG + 0.006), (0.0095, ZG + RG + 0.006), (0.009, ZG + RG + 0.016), (0.006, ZG + RG + 0.02), (0.0, ZG + RG + 0.021)], (0, y, 0), cap_m, c, segs=24)
    for i in range(12):
        a = 2 * math.pi * i / 12
        tk.box('thread', math.cos(a) * 0.011 - 0.0007, y + math.sin(a) * 0.011 - 0.0007, ZG + RG - 0.003, math.cos(a) * 0.011 + 0.0007, y + math.sin(a) * 0.011 + 0.0007, ZG + RG + 0.005, metal, c)
    # the spoon lever curving down the side, and the pull ring through the cap
    tk.tube_path('spoon', [(0.009, y, ZG + RG + 0.012), (0.018, y, ZG + RG + 0.01), (0.03, y, ZG + 0.018), (0.035, y, ZG + 0.0)],
                 [0.0024, 0.0024, 0.0024, 0.002], metal, c, segs=6)
    tk.arc('ring', (-0.018, y, ZG + RG + 0.014), 0.009, 0, 360, 0.0013, metal, c, plane='xz', steps=16, segs=6)
    tk.rod('pin', (-0.009, y, ZG + RG + 0.014), (0.01, y, ZG + RG + 0.014), 0.0012, metal, c, segs=6)
# the carrier: a strip of webbing under them, an elastic loop round each, stitched edges, a handle and a snap clip
tk.box('base_strip', -0.026, -0.11, 0.0, 0.026, 0.11, 0.006, web, c, bevel=0.002, segs=2)
for y in (-0.068, 0.0, 0.068):
    tk.lathe('loop', [(RG + 0.0005, ZG - 0.004), (RG + 0.004, ZG - 0.004), (RG + 0.004, ZG + 0.008), (RG + 0.0005, ZG + 0.008)], (0, y, 0), web, c, segs=40, resample=0)
for sx in (-1, 1):
    for k in range(22):
        y = -0.105 + k * 0.01
        tk.box('stitch', sx * 0.022 - 0.0006, y, 0.0058, sx * 0.022 + 0.0006, y + 0.005, 0.0068, stitch, c)
    # the webbing sides rising to the handle
    tk.box('side', sx * 0.026 - 0.002, -0.11, 0.0, sx * 0.026 + 0.001, -0.1, 0.12, web, c, bevel=0.001, segs=1)
    tk.box('side', sx * 0.026 - 0.002, 0.1, 0.0, sx * 0.026 + 0.001, 0.11, 0.12, web, c, bevel=0.001, segs=1)
tk.loft_y('handle', [(-0.11, 0, 0.12, 0.028, 0.004), (0.11, 0, 0.12, 0.028, 0.004)], web, c, n=16, p=4, resample=0)
tk.loft_y('handle_grip', [(-0.05, 0, 0.122, 0.016, 0.011), (-0.04, 0, 0.122, 0.018, 0.013), (0.04, 0, 0.122, 0.018, 0.013), (0.05, 0, 0.122, 0.016, 0.011)],
          cap_m, c, n=24, p=2.4)
tk.box('clip', -0.016, 0.11, 0.0, 0.016, 0.125, 0.04, cap_m, c, bevel=0.004, segs=2)
tk.box('clip_tongue', -0.01, 0.123, 0.01, 0.01, 0.13, 0.034, metal, c, bevel=0.002, segs=2)

K.mark('grip', (0, 0.0, 0.122))
K.mark('muzzle', (0, -0.11, 0.08))
K.finish()
