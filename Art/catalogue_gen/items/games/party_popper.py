"""Party popper pistol (10 shots of confetti). A toy pistol whose barrel is a giant party popper: a striped card cone
flaring to a wide mouth with a foil rim, curls of paper streamer and confetti peeking out of it; a chunky rounded body
with a revolving drum of ten little poppers, a big friendly trigger, a pull-ring at the back and a rounded grip.
Upright, mouth at -y."""
import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('party_popper')
M = tk.mat
c = tk.col('item')

body = M('plastic_bubblegum', '#F7A8CF', paint=0.04, rough=0.45)
accent = M('plastic_butter', '#F6DE8D', paint=0.04, rough=0.45)
card_a = M('paper_card_sky', '#8EC9F0', paint=0.04, scale=10, rough=0.8)
card_b = M('paper_card_ivory', '#F7F1E3', paint=0.04, scale=10, rough=0.8)
foil = M('metal_foil_gold', '#E8C46A', rough=0.25)
grip_m = M('rubber_lilac', '#9F8BD6', paint=0.05, rough=0.85)
streams = [M('paper_streamer_%d' % i, h, paint=0.03, rough=0.8) for i, h in enumerate(('#FF6FAE', '#FFD84A', '#4CB7F5', '#9BE15D', '#9B6CF2', '#FF9A3C'))]
string_m = M('fabric_string_white', '#F4F0E8', paint=0.02, rough=0.9)

ZB = 0.13
# the cone: stripes spiralling round it, widening to the mouth
segs = 12
for k in range(segs):          # each stripe a twisted wedge of the cone
    a0, a1 = 2 * math.pi * k / segs, 2 * math.pi * (k + 1) / segs
    import bpy, bmesh
    me = bpy.data.meshes.new('stripe')
    bm = bmesh.new()
    rows = []
    for i in range(13):
        t = i / 12
        y = -0.06 - t * 0.15
        r = 0.018 + t * t * 0.03 + t * 0.012
        twist = t * 1.4
        row = []
        for j in range(5):
            a = a0 + (a1 - a0) * j / 4 + twist
            row.append(bm.verts.new((math.cos(a) * r, y, ZB + math.sin(a) * r)))
        rows.append(row)
    for r0, r1 in zip(rows[:-1], rows[1:]):
        for j in range(4):
            bm.faces.new((r0[j], r0[j + 1], r1[j + 1], r1[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new('stripe', me)
    c.objects.link(ob)
    me.materials.append(card_a if k % 2 == 0 else card_b)
    sol = ob.modifiers.new('thick', 'SOLIDIFY')
    sol.thickness = 0.0015
    sol.offset = 1.0
    tk.autosmooth(ob, 40)
R_MOUTH = 0.018 + 0.03 + 0.012
tk.lathe('rim', [(R_MOUTH - 0.001, -0.208), (R_MOUTH + 0.004, -0.209), (R_MOUTH + 0.004, -0.214), (R_MOUTH - 0.001, -0.215)], (0, 0, ZB), foil, c, segs=48, axis='y', resample=0)
tk.lathe('inner', [(0.0, -0.08), (0.016, -0.08), (R_MOUTH - 0.004, -0.2), (0.0, -0.18)], (0, 0, ZB), card_b, c, segs=40, axis='y', resample=0)
# streamers curling out of the mouth, and a few flakes caught on the rim
rnd = random.Random(7)
for k in range(9):
    m = streams[k % len(streams)]
    a = 2 * math.pi * k / 9 + rnd.uniform(-0.2, 0.2)
    pts = []
    for i in range(16):
        t = i / 15
        r = R_MOUTH * (0.5 + 0.5 * t) + t * 0.02
        pts.append((math.cos(a + t * 2.2) * r * (0.6 + 0.4 * t), -0.19 - t * 0.06 - 0.02 * math.sin(t * 6), ZB + math.sin(a + t * 2.2) * r * (0.6 + 0.4 * t) - t * t * 0.03))
    tk.tube_path('streamer', pts, 0.0022, m, c, segs=6)
for k in range(14):
    a = rnd.uniform(0, 2 * math.pi)
    b = tk.box('flake', -0.004, -0.0004, -0.003, 0.004, 0.0004, 0.003, streams[k % len(streams)], c)
    tk.rot(b, rx=rnd.uniform(0, 180), ry=rnd.uniform(0, 180), rz=rnd.uniform(0, 180), pivot=(0, 0, 0))
    for v in b.data.vertices:
        v.co.x += math.cos(a) * R_MOUTH * 0.75
        v.co.y += -0.2
        v.co.z += ZB + math.sin(a) * R_MOUTH * 0.75
# the body: a rounded, chunky shell, with the drum of ten little poppers on the side
tk.loft_y('body', [(0.09, 0, ZB + 0.004, 0.022, 0.03), (0.06, 0, ZB + 0.006, 0.026, 0.036), (-0.03, 0, ZB + 0.004, 0.026, 0.036), (-0.065, 0, ZB, 0.02, 0.024)],
          body, c, n=32, p=2.6)
tk.lathe('drum', [(0.0, -0.0), (0.03, 0.0), (0.032, 0.006), (0.032, 0.026), (0.03, 0.032), (0.0, 0.032)], (0.014, 0.0, ZB - 0.004), accent, c, segs=40, axis='x')
for k in range(10):
    a = 2 * math.pi * k / 10
    y, z = math.cos(a) * 0.022, ZB - 0.004 + math.sin(a) * 0.022
    tk.lathe('mini', [(0.0, 0.0), (0.0035, 0.0), (0.006, 0.012), (0.0, 0.0125)], (0.046, y, z), [card_a, card_b, body][k % 3], c, segs=12, axis='x', resample=0)
tk.lathe('hub', [(0.0, 0.0), (0.008, 0.0), (0.007, 0.005), (0.0, 0.006)], (0.046, 0, ZB - 0.004), foil, c, segs=20, axis='x', resample=0)
# the pull-ring at the back, on a short string
tk.tube_path('string', [(0, 0.09, ZB + 0.01), (0, 0.105, ZB + 0.008), (0, 0.115, ZB + 0.0)], 0.0013, string_m, c, segs=6)
tk.arc('pull_ring', (0, 0.127, ZB - 0.004), 0.012, 0, 360, 0.0028, foil, c, plane='yz', steps=20, segs=8)
# grip, trigger and guard
rake = 0.35
def gy(z):
    return 0.05 + (ZB - 0.03 - z) * rake
tk.loft('grip', [((0, gy(ZB - 0.13), ZB - 0.13), 0.016, 0.02), ((0, gy(ZB - 0.12), ZB - 0.12), 0.019, 0.024), ((0, gy(ZB - 0.08), ZB - 0.08), 0.0185, 0.023),
                 ((0, gy(ZB - 0.03), ZB - 0.03), 0.019, 0.026)], grip_m, c, n=28, p=2.4)
tk.blob('grip_end', (0, gy(ZB - 0.13), ZB - 0.13), (0.017, 0.022, 0.008), accent, c, segs=20, rings=10)
tk.tube_path('guard', [(0, 0.03, ZB - 0.032), (0, 0.0, ZB - 0.036), (0, -0.018, ZB - 0.055), (0, -0.01, ZB - 0.074), (0, 0.015, ZB - 0.076),
                       (0, gy(ZB - 0.072) - 0.018, ZB - 0.072)], 0.0045, accent, c, segs=10)
tk.tube_path('trigger', [(0, 0.008, ZB - 0.032), (0, -0.002, ZB - 0.044), (0, -0.003, ZB - 0.056), (0, 0.003, ZB - 0.064)], [0.004, 0.0048, 0.0046, 0.004], body, c, segs=10)

K.mark('grip', (0, gy(ZB - 0.075), ZB - 0.075))
K.mark('muzzle', (0, -0.215, ZB))
K.finish()
