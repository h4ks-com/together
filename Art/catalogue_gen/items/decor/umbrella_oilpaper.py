import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('umbrella_oilpaper')
M = tk.mat
c = tk.col('item')
random.seed(8)

# An oil-paper umbrella, open and standing tilted in its stand as a display: a shallow cone of red oiled paper on
# thirty-two fine bamboo ribs (the paper sags a touch between them), painted with a plum branch in blossom; the
# underside shows the ribs, the coloured threading in rings round the runner and the stretchers; a black-lacquered
# bamboo shaft with a wrapped handle and a red tassel. The stand is a low rosewood block with a hole.
paper = M('fabric_oilpaper_red', '#C2242B', rough=0.45, paint=0.05, scale=6)
under = M('fabric_oilpaper_under', '#A51E24', rough=0.6, paint=0.05, scale=6)
rib = M('wood_bamboo_rib', '#C29A5E', rough=0.5, paint=0.04, scale=5)
thread = M('fabric_thread_mixed', '#2E7D6A', rough=0.7, paint=0.03)
thread2 = M('fabric_thread_yellow', '#E1B53B', rough=0.7, paint=0.03)
shaft = M('paint_lacquer_black', '#1E1514', rough=0.3, paint=0.04, scale=4)
branch = M('paint_ink_brown', '#3C2A20', rough=0.6, paint=0.02)
plum = M('paint_plum_white', '#F6E6E6', rough=0.6, paint=0.02)
plum_c = M('paint_plum_centre', '#F6E07A', rough=0.6, paint=0.02)
rose = M('wood_rosewood', '#4E2518', rough=0.45, paint=0.05, scale=4)
tas = M('fabric_tassel_red', '#C21F27', rough=0.8, paint=0.05, scale=8)
gold = M('paint_gilt', '#D7A944', rough=0.35, paint=0.05)

R = 0.42
NR = 32
L = 0.78
tilt = math.radians(22)
# build upright, centred on the shaft, then tilt the whole umbrella about its foot
up = []
import bmesh
bm = bmesh.new()
rings = []
TOPZ = L
for i in range(9):
    t = i / 8
    r = R * t
    z = TOPZ - 0.11 * t ** 1.3
    ring = []
    for k in range(NR * 2):
        a = 2 * math.pi * k / (NR * 2)
        sag = 0.0 if k % 2 == 0 else 0.008 * t
        ring.append(bm.verts.new((math.cos(a) * (r - sag * 0.3), math.sin(a) * (r - sag * 0.3), z - sag)))
    rings.append(ring)
n = NR * 2
for a, b in zip(rings[:-1], rings[1:]):
    for k in range(n):
        bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
canopy = W._ob('canopy', bm, paper)
so = canopy.modifiers.new('solid', 'SOLIDIFY')
so.thickness = 0.0015
up.append(canopy)
# painting on top: the plum branch, laid in the cone's surface by projecting a flat painting up onto it
def on_top(x, y):
    r = math.hypot(x, y) / R
    return (x, y, TOPZ - 0.11 * min(1, r) ** 1.3 + 0.002)
pts = [(-0.3, -0.2), (-0.18, -0.12), (-0.05, -0.1), (0.07, -0.02), (0.16, 0.07), (0.24, 0.12)]
for (x0, y0), (x1, y1) in zip(pts[:-1], pts[1:]):
    for t in range(5):
        x, y = x0 + (x1 - x0) * t / 5, y0 + (y1 - y0) * t / 5
        up.append(W.flat('branch', on_top(x, y), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.009, 0.009, branch)], c))
for k in range(14):
    x0, y0 = pts[k % len(pts)]
    x, y = x0 + random.uniform(-0.05, 0.05), y0 + random.uniform(-0.05, 0.05)
    p = on_top(x, y)
    up.append(W.flat('blossom', (p[0], p[1], p[2] + 0.001), (1, 0, 0), (0, 1, 0), W.flower_flat(0, 0, 0.018, plum, plum_c, n=5, rot=random.random()), c))
up.append(tk.lathe('top_cap', [(0.0, 0.0), (0.03, 0.0), (0.025, 0.012), (0.01, 0.02), (0.0, 0.035)], (0, 0, TOPZ - 0.004), shaft, c, segs=16, resample=2))
# ribs under the paper, stretchers to the runner, thread rings
RZ = TOPZ - 0.25
for k in range(NR):
    a = 2 * math.pi * k / NR
    tip = (math.cos(a) * R, math.sin(a) * R, TOPZ - 0.11 - 0.004)
    up.append(tk.rod('rib', (0, 0, TOPZ - 0.006), tip, 0.0018, rib, c, segs=4))
    mid = (math.cos(a) * R * 0.45, math.sin(a) * R * 0.45, TOPZ - 0.11 * 0.45 ** 1.3 - 0.005)
    up.append(tk.rod('stretcher', (math.cos(a) * 0.02, math.sin(a) * 0.02, RZ), mid, 0.0015, rib, c, segs=4))
for k, (r, m) in enumerate(((0.06, thread), (0.09, thread2), (0.12, thread))):
    up.append(tk.arc('threading', (0, 0, TOPZ - 0.11 * (r / R) ** 1.3 - 0.007), r, 0, 360, 0.002, m, c, plane='xy', steps=NR, segs=4))
up.append(tk.lathe('runner', [(0.0, 0.0), (0.018, 0.0), (0.02, 0.04), (0.0, 0.04)], (0, 0, RZ - 0.02), rib, c, segs=14, resample=0))
for z in (RZ - 0.01, RZ + 0.01):
    up.append(tk.arc('runner_thread', (0, 0, z), 0.021, 0, 360, 0.0025, thread2, c, plane='xy', steps=14, segs=4))
up.append(tk.rod('shaft', (0, 0, 0.0), (0, 0, TOPZ), 0.008, shaft, c, segs=10))
up.append(tk.lathe('handle', [(0.0, 0.0), (0.012, 0.0), (0.013, 0.02), (0.012, 0.13), (0.0, 0.13)], (0, 0, 0.03), M('fabric_cane_wrap', '#6B4A2A', rough=0.7, paint=0.05), c, segs=12, resample=2))
up += W.tassel('tassel', (0.0, 0.0, 0.03), 0.09, tas, gold, n=10, r=0.008)
for o in up:
    tk.rot(o, rx=-math.degrees(tilt), pivot=(0, 0, 0.04))
parts = up
# stand
parts.append(W.bevbox('stand', -0.08, -0.08, 0.0, 0.08, 0.08, 0.06, rose, bevel=0.008, segs=2))
parts.append(W.flat('stand_hole', (0, 0, 0.0601), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.016, 0.016, M('wood_hole', '#1A0E0A', rough=0.9))], c))
tk.join(parts, 'umbrella_oilpaper')
K.finish()
