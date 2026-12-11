import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('fan_wall')
M = tk.mat
c = tk.col('item')
random.seed(3)

# A big folding fan opened on its display stand: about 160 degrees of painted silk on twenty bamboo ribs, pleated
# (each panel tilts a little alternately), painted with a plum branch in blossom and a pair of swallows over a pale
# gold ground, with a column of calligraphy and a seal; the two thicker guard sticks in dark lacquer, the rivet
# and a red tassel at the pivot; the stand is a rosewood base with a forked cradle holding it upright.
silk = M('fabric_fan_silk', '#EFE1BC', rough=0.75, paint=0.04, scale=8)
rib = M('wood_bamboo_rib', '#C29A5E', rough=0.5, paint=0.04, scale=5)
guard = M('paint_lacquer_black', '#1E1514', rough=0.3, paint=0.04, scale=4)
branch = M('paint_ink_brown', '#3C2A20', rough=0.6, paint=0.02)
plum = M('paint_plum_pink', '#E07A8E', rough=0.6, paint=0.02)
plum_c = M('paint_plum_centre', '#F6E07A', rough=0.6, paint=0.02)
bird = M('paint_ink_black', '#1B1A19', rough=0.6, paint=0.02)
red = M('paint_seal_red', '#B8282A', rough=0.6, paint=0.03)
rose = M('wood_rosewood', '#4E2518', rough=0.45, paint=0.05, scale=4)
tas = M('fabric_tassel_red', '#C21F27', rough=0.8, paint=0.05, scale=8)
gold = M('paint_gilt', '#D7A944', rough=0.35, paint=0.05)

PZ = 0.1        # pivot height
R0, R1 = 0.17, 0.48
A0, A1 = 10, 170
N = 20
parts = []
import bmesh
bm = bmesh.new()
rows = []
for i in range(N * 2 + 1):
    a = math.radians(A0 + (A1 - A0) * i / (N * 2))
    y = -0.006 if i % 2 else 0.006
    rows.append([bm.verts.new((math.cos(a) * r, y * r / R1, PZ + math.sin(a) * r)) for r in (R0, (R0 + R1) / 2, R1)])
for a, b in zip(rows[:-1], rows[1:]):
    for j in range(2):
        bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
parts.append(W._ob('leaf', bm, silk))
# painting, laid on just in front of the pleats (radial coordinates mapped flat; the pleat depth is small)
def P(a_deg, r):
    a = math.radians(a_deg)
    return (math.cos(a) * r, PZ + math.sin(a) * r)
sh = []
# the plum branch: a chain of short strokes from lower left up across
pts = [(150, 0.2), (138, 0.26), (125, 0.3), (112, 0.34), (98, 0.38), (86, 0.41), (74, 0.43)]
for (a0, r0), (a1, r1) in zip(pts[:-1], pts[1:]):
    (x0, z0), (x1, z1) = P(a0, r0), P(a1, r1)
    for t in range(6):
        x, z = x0 + (x1 - x0) * t / 6, z0 + (z1 - z0) * t / 6
        sh.append(('disc', x, z, 0.007, 0.007, branch))
for k in range(12):
    a, r = pts[k % len(pts)]
    x, z = P(a + random.uniform(-6, 6), r + random.uniform(-0.03, 0.04))
    sh += W.flower_flat(x, z, 0.012, plum, plum_c, n=5, rot=random.random())
for (a, r) in ((60, 0.36), (48, 0.32)):
    x, z = P(a, r)
    sh += [('disc', x, z, 0.014, 0.006, bird), ('disc', x - 0.018, z + 0.006, 0.012, 0.003, bird), ('disc', x + 0.018, z + 0.006, 0.012, 0.003, bird)]
sx, sz = P(35, 0.3)
sh.append(('rect', sx, sz - 0.07, 0.016, 0.016, red))
parts.append(W.flat('painting', (0, -0.0075, 0), (1, 0, 0), (0, 0, 1), sh, c, step=0.0002))
for i, ch in enumerate('暗香'):
    x, z = P(30, 0.42 - i * 0.04)
    parts.append(W.glyphs('poem', ch, (x, -0.0078, z), (1, 0, 0), (0, 0, 1), 0.03, bird, depth=0.0))
# ribs (visible below the silk, fanning from the pivot) and the two guards
for i in range(N + 1):
    a = math.radians(A0 + (A1 - A0) * i / N)
    parts.append(tk.rod('rib', (0, 0, PZ), (math.cos(a) * R0, 0.0, PZ + math.sin(a) * R0), 0.0025, rib, c, segs=4))
for a in (A0 - 1.5, A1 + 1.5):
    a = math.radians(a)
    parts.append(W.slab('guard', [(0.0, -0.007), (R1 + 0.01, -0.012), (R1 + 0.01, 0.012), (0.0, 0.007)], (0, -0.009, PZ), (math.cos(a), 0, math.sin(a)), (-math.sin(a), 0, math.cos(a)), 0.018, guard, bev=0.001))
parts.append(tk.lathe('rivet', [(0.0, 0.0), (0.008, 0.0), (0.008, 0.026), (0.0, 0.026)], (0, -0.013, PZ), gold, c, segs=12, axis='y', resample=0))
parts += W.tassel('tassel', (0, -0.016, PZ - 0.01), 0.12, tas, gold, n=10, r=0.009)
# stand
parts.append(W.bevbox('base', -0.12, -0.06, 0.0, 0.12, 0.06, 0.028, rose, bevel=0.006, segs=2))
for x in (-0.06, 0.06):
    parts.append(tk.rod('fork', (x, 0.0, 0.028), (x * 1.4, 0.0, PZ + 0.04), 0.007, rose, c, segs=8))
    parts.append(tk.blob('fork_cup', (x * 1.4, -0.0, PZ + 0.04), (0.01, 0.016, 0.008), rose, c, segs=8, rings=5))
tk.join(parts, 'fan_wall')
K.finish()
