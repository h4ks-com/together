import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('sunduk')
M = tk.mat
c = tk.col('item')
random.seed(89)

# A sunduk, the dowry chest: a big pine chest with a gently arched lid, painted in the Northern Dvina style:
# a red ground with panels framed in green and yellow, each filled with big stylised flowers and twining stems;
# strapped all over with iron bands in a lattice, studded with rivets, iron corner brackets, two drop handles at
# the ends and a big lock plate with a key at the front. The lid lifts; things are kept inside.
wood = M('paint_sunduk_red', '#A82A22', rough=0.5, paint=0.08, scale=5)
green = M('paint_sunduk_green', '#2E6E3A', rough=0.5, paint=0.05)
yellow = M('paint_sunduk_yellow', '#E6B83A', rough=0.5, paint=0.04)
white = M('paint_sunduk_white', '#F1E9D6', rough=0.5, paint=0.04)
blue = M('paint_sunduk_blue', '#2A4E8E', rough=0.5, paint=0.04)
iron = M('metal_iron_black', '#2E2C2B', rough=0.55, paint=0.08, scale=5)
inside = M('wood_pine_inside', '#C9A06A', rough=0.6, paint=0.05, scale=4)

L, D, H = 1.0, 0.55, 0.5
LH = 0.12      # lid rise
parts = [W.bevbox('chest', -L / 2, -D / 2, 0.0, L / 2, D / 2, H, wood, bevel=0.005, segs=1)]
F = ((1, 0, 0), (0, 0, 1))
def panel(w, h):
    sh = [('rect', 0, 0, w, h, green), ('rect', 0, 0, w - 0.02, h - 0.02, yellow), ('rect', 0, 0, w - 0.03, h - 0.03, wood)]
    sh += W.flower_flat(0, 0.0, min(w, h) * 0.22, white, yellow, n=7, rot=0.2)
    sh += W.flower_flat(0, 0.0, min(w, h) * 0.12, blue, yellow, n=5)
    for s in (-1, 1):
        sh += [('disc', s * w * 0.25, -h * 0.2, w * 0.12, h * 0.06, green), ('disc', s * w * 0.28, h * 0.22, w * 0.1, h * 0.05, green)]
        sh += W.flower_flat(s * w * 0.3, h * 0.28, min(w, h) * 0.08, white, wood, n=5)
    return sh
for k in range(2):
    x = (k - 0.5) * L / 2
    parts.append(W.flat('front_panel', (x, -D / 2 - 0.0003, H / 2), F[0], F[1], panel(L / 2 - 0.08, H - 0.1), c, step=0.0002))
parts.append(W.flat('end_panel', (L / 2 + 0.0003, 0, H / 2), (0, 1, 0), (0, 0, 1), panel(D - 0.1, H - 0.1), c, step=0.0002))
parts.append(W.flat('end_panel', (-L / 2 - 0.0003, 0, H / 2), (0, -1, 0), (0, 0, 1), panel(D - 0.1, H - 0.1), c, step=0.0002))
# iron bands: vertical straps on front and back, horizontal ones round the body
for x in (-L / 2 + 0.04, -0.02, 0.02, L / 2 - 0.04):
    for s in (-1, 1):
        parts.append(W.bevbox('strap', x - 0.012, s * D / 2 - 0.004, 0.0, x + 0.012, s * D / 2 + 0.004, H, iron, bevel=0.001, segs=1))
        for z in [0.04 + 0.07 * i for i in range(7)]:
            parts.append(tk.blob('rivet', (x, s * (D / 2 + 0.005), z), (0.004, 0.003, 0.004), iron, c, segs=6, rings=4))
for z in (0.03, H - 0.03):
    parts.append(W.bevbox('band', -L / 2 - 0.004, -D / 2 - 0.004, z - 0.01, L / 2 + 0.004, D / 2 + 0.004, z + 0.01, iron, bevel=0.001, segs=1))
for sx in (-1, 1):
    parts.append(tk.arc('end_handle', (sx * (L / 2 + 0.02), 0, H * 0.7), 0.05, 180, 360, 0.006, iron, c, plane='yz', steps=12, segs=6))
    for sy in (-1, 1):
        parts.append(tk.rod('handle_eye', (sx * (L / 2 + 0.002), sy * 0.05, H * 0.7), (sx * (L / 2 + 0.02), sy * 0.05, H * 0.7), 0.006, iron, c, segs=6))
parts.append(W.flat('inside', (0, 0, H - 0.0005), (1, 0, 0), (0, 1, 0), [('rect', 0, 0, L - 0.04, D - 0.04, inside)], c))
# the arched lid with its own straps, hinged at the back
import bmesh
bm = bmesh.new()
N = 14
rows = []
for i in range(N + 1):
    t = i / N
    y = -D / 2 + t * D
    z = H + LH * math.sin(math.pi * t) ** 0.7
    rows.append((bm.verts.new((-L / 2, y, z)), bm.verts.new((L / 2, y, z)), bm.verts.new((-L / 2, y, H)), bm.verts.new((L / 2, y, H))))
for a, b in zip(rows[:-1], rows[1:]):
    bm.faces.new((a[0], a[1], b[1], b[0]))
    bm.faces.new((a[2], b[2], b[0], a[0]))
    bm.faces.new((a[3], a[1], b[1], b[3]))
bm.faces.new((rows[0][0], rows[0][2], rows[0][3], rows[0][1]))
bm.faces.new((rows[-1][0], rows[-1][1], rows[-1][3], rows[-1][2]))
bm.faces.new([r[2] for r in rows] + [r[3] for r in reversed(rows)])
bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
lidob = W._ob('lid', bm, wood)
lid = [lidob]
for x in (-L / 2 + 0.04, -0.02, 0.02, L / 2 - 0.04):
    pts = [(x, -D / 2 - 0.004 + i * (D + 0.008) / N, H + LH * math.sin(math.pi * i / N) ** 0.7 + 0.004) for i in range(N + 1)]
    lid.append(K.sweep('lid_strap', pts, [0.024] * len(pts), [0.004] * len(pts), iron, c, n=4, resample=1))
lid.append(W.flat('lid_front', (0, -D / 2 - 0.0003, H + 0.012), F[0], F[1], [('rect', 0, 0, L - 0.1, 0.012, yellow)], c))
lp = [W.bevbox('lock_plate', -0.05, -D / 2 - 0.006, H - 0.12, 0.05, -D / 2 - 0.002, H + 0.03, iron, bevel=0.003, segs=1)]
lp.append(W.flat('keyhole', (0, -D / 2 - 0.0062, H - 0.06), F[0], F[1], [('disc', 0, 0.008, 0.007, 0.007, M('paint_keyhole', '#0E0C0A')), ('rect', 0, -0.004, 0.005, 0.02, M('paint_keyhole', '#0E0C0A'))], c))
lp.append(tk.arc('key_bow', (0, -D / 2 - 0.02, H - 0.06), 0.014, 0, 360, 0.003, iron, c, plane='xz', steps=12, segs=4))
lp.append(tk.rod('key_shank', (0, -D / 2 - 0.006, H - 0.06), (0, -D / 2 - 0.02, H - 0.06), 0.003, iron, c, segs=6))
parts += lp
K.part('lid', lid, kind='lid', hinge=(0, D / 2, H), angle=100)
K.inside('chest', (-L / 2 + 0.04, -D / 2 + 0.04, 0.03), (L / 2 - 0.04, D / 2 - 0.04, H - 0.01), part='lid')
tk.join(parts, 'sunduk')
K.finish()
