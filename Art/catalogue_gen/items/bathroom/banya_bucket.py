import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('banya_bucket')
M = tk.mat
c = tk.col('item')
random.seed(139)

# For the banya: a coopered lime-wood bucket (shaika) with two brass hoops and one tall stave for a handle,
# full of water with a birch venik (a bundle of leafy birch twigs tied at the handle) soaking in it; a long-
# handled wooden ladle (kovsh) resting across the rim for throwing water on the stones. Each can be taken.
lime = [M('wood_lime_stave_%d' % i, h, rough=0.55, paint=0.06, scale=4) for i, h in enumerate(('#D8BE90', '#CDB080', '#E0C89C'))]
brass = M('metal_brass', '#B48C3C', rough=0.3, paint=0.05)
water = M('glass_water', '#B9CFCB', rough=0.05, paint=0.02)
twig = M('wood_birch_twig', '#7A5A3A', rough=0.8, paint=0.06)
leaf = M('plant_birch_leaf', '#5E8A2E', rough=0.5, paint=0.07, scale=6)
leaf2 = M('plant_birch_leaf_light', '#86A83E', rough=0.5, paint=0.06, scale=6)
tie = M('fabric_twine', '#C9B48A', rough=0.85, paint=0.05)

R0, R1, H = 0.15, 0.17, 0.22
N = 16
import bmesh
parts = []
for k in range(N):
    a0 = 2 * math.pi * k / N
    a1 = 2 * math.pi * (k + 1) / N - 0.008
    top = H + (0.12 if k == 0 else 0.0)
    rt = R1 + (R1 - R0) * (top - H) / H
    bm = bmesh.new()
    P = lambda a, r, z: (math.cos(a) * r, math.sin(a) * r, z)
    o = [bm.verts.new(P(a0, R0, 0.0)), bm.verts.new(P(a1, R0, 0.0)), bm.verts.new(P(a1, rt, top)), bm.verts.new(P(a0, rt, top))]
    i_ = [bm.verts.new(P(a0, R0 - 0.016, 0.0)), bm.verts.new(P(a1, R0 - 0.016, 0.0)), bm.verts.new(P(a1, rt - 0.016, top)), bm.verts.new(P(a0, rt - 0.016, top))]
    bm.faces.new(o)
    bm.faces.new(list(reversed(i_)))
    for j in range(4):
        bm.faces.new((o[j], o[(j + 1) % 4], i_[(j + 1) % 4], i_[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    parts.append(W._ob('stave', bm, lime[k % 3]))
am = math.pi / N
parts.append(tk.lathe('handle_hole', [(0.0, 0.0), (0.02, 0.0), (0.02, 0.02), (0.0, 0.02)], (math.cos(am) * (R1 + 0.01), math.sin(am) * (R1 + 0.01), H + 0.07), M('paint_hole_dark', '#1E140C'), c, segs=12, axis='x', resample=0))
tk.rot(parts[-1], rz=math.degrees(am) + 180, pivot=(math.cos(am) * (R1 + 0.01), math.sin(am) * (R1 + 0.01), H + 0.07))
parts.append(tk.lathe('bottom', [(0.0, 0.02), (R0 - 0.01, 0.02), (R0 - 0.01, 0.035), (0.0, 0.035)], (0, 0, 0), lime[0], c, segs=N, resample=0))
for z in (0.04, H - 0.04):
    r = R0 + (R1 - R0) * z / H + 0.003
    parts.append(tk.lathe('hoop', [(r - 0.002, -0.012), (r + 0.002, -0.012), (r + 0.002, 0.012), (r - 0.002, 0.012)], (0, 0, z), brass, c, segs=32, resample=0, closed=True))
parts.append(W.flat('water', (0, 0, H - 0.04), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, R1 - 0.02, R1 - 0.02, water)], c))
# venik standing in the bucket, leaning out
vn = []
base = (-0.02, 0.0, 0.05)
top = (-0.18, 0.05, H + 0.4)
for k in range(24):
    off = (random.uniform(-0.03, 0.03), random.uniform(-0.03, 0.03))
    t0 = (top[0] + off[0] * 0.5, top[1] + off[1] * 0.5, top[2])
    b0 = (base[0] + off[0] * 2.5, base[1] + off[1] * 2.5, base[2] + random.uniform(0, 0.05))
    vn.append(tk.rod('twig', b0, t0, 0.0025, twig, c, segs=3))
    for j in range(5):
        u = 0.1 + j * 0.12
        p = (b0[0] + (t0[0] - b0[0]) * u, b0[1] + (t0[1] - b0[1]) * u, b0[2] + (t0[2] - b0[2]) * u)
        a = random.uniform(0, 6.28)
        q = (p[0] + math.cos(a) * 0.03, p[1] + math.sin(a) * 0.03, p[2] + 0.01)
        vn.append(K.sweep('leaf', [p, ((p[0] + q[0]) / 2, (p[1] + q[1]) / 2, (p[2] + q[2]) / 2 + 0.004), q], [0.003, 0.02, 0.002], [0.0006] * 3, leaf if (j + k) % 2 else leaf2, c, n=4, resample=2))
vn.append(tk.lathe('venik_tie', [(0.0, 0.0), (0.028, 0.0), (0.028, 0.03), (0.0, 0.03)], (top[0], top[1], top[2] - 0.08), tie, c, segs=10, resample=0))
tk.rot(vn[-1], ry=-20, pivot=(top[0], top[1], top[2] - 0.08))
K.piece('venik', vn)
# ladle across the rim
kv = [tk.lathe('ladle_cup', [(0.0, 0.0), (0.045, 0.0), (0.05, 0.05), (0.046, 0.05), (0.0, 0.008)], (0.14, -0.09, H + 0.0), lime[2], c, segs=18, resample=2)]
kv.append(tk.rod('ladle_handle', (0.1, -0.08, H + 0.04), (-0.18, -0.02, H + 0.06), 0.009, lime[1], c, segs=8))
K.piece('kovsh', kv)
tk.join(parts, 'banya_bucket')
K.finish()
