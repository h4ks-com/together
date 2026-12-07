"""Confetti cannon (3 huge bursts). A big shoulder-held party cannon: a wide tube wrapped in a spiral of coloured stripes
with gold foil bands, a flared mouth stuffed with confetti and streamers, a padded shoulder rest at the back, a
three-shot counter dial, a big pistol grip with a lever trigger, and a front handle under the tube. Upright, mouth -y."""
import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import bpy, bmesh
from mathutils import Vector
import cat_kit as K
tk = K.start('confetti_cannon')
M = tk.mat
c = tk.col('item')

tube_a = M('paper_card_lilac', '#B9A6E8', paint=0.04, scale=8, rough=0.7)
tube_b = M('paper_card_ivory', '#F7F1E3', paint=0.04, scale=8, rough=0.7)
foil = M('metal_foil_gold', '#E8C46A', rough=0.25)
accent = M('plastic_coral', '#F59A8C', paint=0.04, rough=0.45)
pad = M('fabric_foam_teal', '#6CC7C0', paint=0.08, scale=30, rough=0.9)
dark = M('rubber_charcoal', '#3A3A44', paint=0.05, rough=0.85)
white = M('plastic_ivory', '#F3EEE2', rough=0.4)
flakes = [M('paper_confetti_%d' % i, h, paint=0.03, rough=0.8) for i, h in enumerate(('#FF6FAE', '#FFD84A', '#4CB7F5', '#9BE15D', '#9B6CF2', '#FF9A3C', '#F4F4F4', '#2EC4B6'))]

ZB = 0.17
R = 0.055
Y0, Y1 = 0.26, -0.4         # back and front of the tube
# the tube: spiral stripes, each a twisted band
bands = 10
for k in range(bands):
    me = bpy.data.meshes.new('stripe')
    bm = bmesh.new()
    rows = []
    a0, a1 = 2 * math.pi * k / bands, 2 * math.pi * (k + 1) / bands
    for i in range(41):
        t = i / 40
        y = Y0 + (Y1 + 0.04 - Y0) * t
        twist = t * math.pi * 2.2
        rows.append([bm.verts.new((math.cos(a0 + (a1 - a0) * j / 4 + twist) * R, y, ZB + math.sin(a0 + (a1 - a0) * j / 4 + twist) * R)) for j in range(5)])
    for r0, r1 in zip(rows[:-1], rows[1:]):
        for j in range(4):
            bm.faces.new((r0[j], r0[j + 1], r1[j + 1], r1[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new('stripe', me)
    c.objects.link(ob)
    me.materials.append(tube_a if k % 2 == 0 else tube_b)
    sol = ob.modifiers.new('thick', 'SOLIDIFY')
    sol.thickness = 0.003
    sol.offset = -1.0
    tk.autosmooth(ob, 40)
for y in (Y0 - 0.01, -0.05, Y1 + 0.06):
    tk.lathe('foil_band', [(R - 0.001, y - 0.012), (R + 0.004, y - 0.012), (R + 0.005, y), (R + 0.004, y + 0.012), (R - 0.001, y + 0.012)], (0, 0, ZB), foil, c, segs=48, axis='y')
# the flared mouth, and confetti and streamers bursting from it
tk.lathe('mouth', [(R - 0.003, Y1 + 0.05), (R + 0.002, Y1 + 0.045), (R + 0.012, Y1 + 0.015), (R + 0.022, Y1), (R + 0.024, Y1 - 0.006), (R + 0.016, Y1 - 0.004),
                   (R - 0.002, Y1 + 0.02)], (0, 0, ZB), accent, c, segs=48, axis='y', closed=True)
tk.lathe('plug', [(0.0, Y1 + 0.02), (R - 0.002, Y1 + 0.02), (R - 0.002, Y1 + 0.03), (0.0, Y1 + 0.03)], (0, 0, ZB), tube_b, c, segs=40, axis='y', resample=0)
rnd = random.Random(3)
for k in range(60):
    a, r = rnd.uniform(0, 2 * math.pi), rnd.uniform(0.0, R + 0.008)
    b = tk.box('flake', -0.005, -0.0004, -0.0035, 0.005, 0.0004, 0.0035, flakes[k % len(flakes)], c)
    tk.rot(b, rx=rnd.uniform(0, 180), ry=rnd.uniform(0, 180), rz=rnd.uniform(0, 180), pivot=(0, 0, 0))
    for v in b.data.vertices:
        v.co += Vector((math.cos(a) * r, Y1 + 0.012 + rnd.uniform(-0.01, 0.006), ZB + math.sin(a) * r))
for k in range(8):
    a = 2 * math.pi * k / 8 + 0.2
    pts = []
    for i in range(14):
        t = i / 13
        rr = R * 0.6 + t * 0.03
        pts.append((math.cos(a + t * 2.4) * rr, Y1 + 0.01 - t * 0.05, ZB + math.sin(a + t * 2.4) * rr - t * t * 0.04))
    tk.tube_path('streamer', pts, 0.0026, flakes[k % len(flakes)], c, segs=6)
# the back: a cap, and a padded shoulder rest
tk.lathe('back_cap', [(0.0, Y0 + 0.012), (R + 0.004, Y0 + 0.012), (R + 0.006, Y0 + 0.002), (R + 0.002, Y0 - 0.02), (0.0, Y0 - 0.02)], (0, 0, ZB), accent, c, segs=48, axis='y')
tk.loft_y('shoulder', [(Y0 + 0.012, 0, ZB - 0.01, 0.04, 0.06), (Y0 + 0.03, 0, ZB - 0.012, 0.045, 0.07), (Y0 + 0.06, 0, ZB - 0.014, 0.044, 0.068), (Y0 + 0.07, 0, ZB - 0.014, 0.038, 0.062)],
          pad, c, n=32, p=2.6, resample=3)
# the counter dial on the left: three windows, one per burst
tk.lathe('dial', [(0.0, 0.0), (0.024, 0.0), (0.025, 0.006), (0.0, 0.008)], (-R - 0.001, 0.12, ZB + 0.01), white, c, segs=32, axis='x', resample=0)
for k in range(3):
    a = math.radians(90 + k * 120)
    tk.blob('counter', (-R - 0.009, 0.12 + math.cos(a) * 0.013, ZB + 0.01 + math.sin(a) * 0.013), (0.0018, 0.0055, 0.0055), flakes[k], c, segs=12, rings=6)
# the trigger grip, with a lever, on a mount under the tube
tk.box('mount', -0.016, 0.05, ZB - R - 0.022, 0.016, 0.17, ZB - R + 0.006, accent, c, bevel=0.005, segs=2)
rake = 0.3
def gy(z):
    return 0.12 + (ZB - R - 0.022 - z) * rake
tk.loft('grip', [((0, gy(0.0), 0.0), 0.017, 0.022), ((0, gy(0.03), 0.03), 0.0175, 0.022), ((0, gy(ZB - R - 0.022), ZB - R - 0.022), 0.019, 0.027)], dark, c, n=28, p=2.8)
tk.blob('grip_end', (0, gy(0.0), 0.0), (0.019, 0.024, 0.007), accent, c, segs=20, rings=10)
tk.tube_path('lever', [(0, 0.09, ZB - R - 0.022), (0, 0.078, ZB - R - 0.045), (0, 0.08, 0.025)], [0.005, 0.0055, 0.005], white, c, segs=10)
tk.tube_path('guard', [(0, 0.06, ZB - R - 0.02), (0, 0.058, 0.02), (0, gy(0.012) - 0.018, 0.008)], 0.0045, foil, c, segs=10)
# the front handle under the tube
tk.box('front_mount', -0.013, -0.2, ZB - R - 0.016, 0.013, -0.15, ZB - R + 0.006, accent, c, bevel=0.004, segs=2)
tk.loft('front_grip', [((0, -0.175, ZB - R - 0.1), 0.015, 0.017), ((0, -0.175, ZB - R - 0.06), 0.016, 0.018), ((0, -0.175, ZB - R - 0.016), 0.015, 0.017)], dark, c, n=24, p=2.4)
tk.blob('front_end', (0, -0.175, ZB - R - 0.1), (0.016, 0.018, 0.006), accent, c, segs=20, rings=10)

K.mark('grip', (0, gy(0.04), 0.04))
K.mark('fore', (0, -0.175, ZB - R - 0.06))
K.mark('muzzle', (0, Y1 - 0.006, ZB))
K.finish()
