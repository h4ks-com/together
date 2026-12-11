import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
import bpy, bmesh
from mathutils import Vector
tk = K.start('pechka')
M = tk.mat
c = tk.col('item')

# A Russian stove (russkaya pech), the heart of an izba: a great whitewashed masonry body faced with blue-and-white
# tiles (izraztsy); the oven mouth (ust'ye) behind its arch (chelo) above the hearth shelf (shestok), an iron
# door (zaslonka) leaning in it; a hood narrowing into the chimney; an arched firewood hole (podpechek) at the floor;
# little drying niches (pechurki) for mittens; the sleeping ledge (lezhanka) on top with a patchwork quilt and pillow;
# and a wooden step box (golbets) at the end to climb up by.
lime = M('paint_whitewash', '#F1EEE6', rough=0.95, paint=0.06, scale=3)
lime_dk = M('paint_whitewash_soot', '#D9D3C6', rough=0.95, paint=0.08, scale=3)
tile = M('ceramic_izrazets_white', '#F4F1E8', rough=0.35, paint=0.03, scale=6)
blue = M('ceramic_izrazets_cobalt', '#2C4F9E', rough=0.35, paint=0.04, scale=8)
blue_lt = M('ceramic_izrazets_blue', '#6F8FCB', rough=0.35, paint=0.04, scale=8)
ochre = M('ceramic_izrazets_ochre', '#D69A3A', rough=0.35, paint=0.04, scale=8)
soot = M('stone_oven_soot', '#2A2522', rough=1.0, paint=0.08, scale=4)
iron = M('metal_iron_black', '#2E2C2B', rough=0.6, paint=0.05, scale=5)
wood = M('wood_pine_old', '#A97A4C', rough=0.7, paint=0.06, scale=3)
wood_dk = M('wood_pine_edge', '#8A5F38', rough=0.7, paint=0.06, scale=3)
quilt_r = M('fabric_quilt_red', '#B8312F', rough=1.0, paint=0.05, scale=8)
quilt_o = M('fabric_quilt_ochre', '#D9A441', rough=1.0, paint=0.05, scale=8)
quilt_g = M('fabric_quilt_green', '#4E7B4A', rough=1.0, paint=0.05, scale=8)
quilt_c = M('fabric_quilt_cream', '#EFE3C8', rough=1.0, paint=0.04, scale=8)
linen = M('fabric_linen_pillow', '#F3EEE2', rough=1.0, paint=0.03, scale=8)
logs = M('wood_birch_log', '#E6DFD0', rough=0.9, paint=0.1, scale=6)
logs_end = M('wood_log_end', '#C9A272', rough=0.9, paint=0.08, scale=6)
ember = M('lamp_ember_glow', '#FF8A3A', rough=1.0, paint=0.1, scale=6, emit='#FF7A2A', emit_strength=3.0)

parts = []
X0, X1 = -1.15, 1.15      # the masonry body along x
Y0, Y1 = -0.75, 0.75      # front (-y) to back
TOP = 1.7                 # the sleeping ledge's surface
SHESTOK = 0.82            # hearth shelf
CX0, CX1 = 0.45, 1.15     # the oven end: mouth, hood and chimney stand over it
CHIM = 2.62               # chimney top (meets the ceiling)


def prism(name, outline, y0, y1, mat=None):
    """A shape cut to a 2-D outline in x-z, running from y0 to y1 (for arches and the cutters that make them)."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    vs = [bm.verts.new((u, y0, v)) for u, v in outline]
    f = bm.faces.new(vs)
    r = bmesh.ops.extrude_face_region(bm, geom=[f])
    for v in [g for g in r['geom'] if isinstance(g, bmesh.types.BMVert)]:
        v.co.y = y1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    c.objects.link(ob)
    if mat:
        me.materials.append(mat)
    return ob


def arch(cx, w, z0, spring, rise, n=16):
    """Outline of an arched opening: straight sides up to `spring`, then a round head rising `rise`."""
    pts = [(cx - w / 2, z0), (cx + w / 2, z0)]
    for i in range(n + 1):
        a = math.pi * i / n
        pts.append((cx + math.cos(a) * w / 2, spring + math.sin(a) * rise))
    return pts


# --- the masonry body, with a plinth and a moulded cornice under the ledge
body = tk.box('body', X0, Y0, 0.08, X1, Y1, TOP - 0.06, lime, c, bevel=0.02, segs=2)
# oven mouth: the chelo (outer arch, soot-blackened inside) and the deeper ust'ye behind it
chelo_cx = (CX0 + CX1) / 2 - 0.02
tk.cut(body, prism('cut_chelo', arch(chelo_cx, 0.56, SHESTOK, SHESTOK + 0.28, 0.2), Y0 - 0.1, Y0 + 0.32))
tk.cut(body, prism('cut_ustye', arch(chelo_cx, 0.44, SHESTOK, SHESTOK + 0.2, 0.16), Y0 + 0.2, Y0 + 1.05))
# podpechek: the arched hole for firewood under the hearth
tk.cut(body, prism('cut_podpechek', arch(chelo_cx, 0.5, 0.08, 0.38, 0.17), Y0 - 0.1, Y0 + 0.7))
# pechurki: three little drying niches on the long front
for nx in (-0.75, -0.35, 0.05):
    tk.cut(body, prism('cut_pechurka', arch(nx, 0.17, 1.12, 1.25, 0.085, n=10), Y0 - 0.1, Y0 + 0.16))
parts.append(body)
# soot-darkened linings inside each opening
parts.append(tk.box('chelo_floor', chelo_cx - 0.28, Y0 + 0.0, SHESTOK - 0.03, chelo_cx + 0.28, Y0 + 0.32, SHESTOK, lime_dk, c))
parts.append(prism('chelo_back', arch(chelo_cx, 0.56, SHESTOK, SHESTOK + 0.28, 0.2), Y0 + 0.31, Y0 + 0.32, lime_dk))
parts.append(prism('ustye_lining', arch(chelo_cx, 0.44, SHESTOK, SHESTOK + 0.2, 0.16), Y0 + 1.03, Y0 + 1.05, soot))
parts.append(tk.box('ustye_floor', chelo_cx - 0.22, Y0 + 0.32, SHESTOK - 0.02, chelo_cx + 0.22, Y0 + 1.04, SHESTOK, soot, c))
parts.append(prism('podpechek_back', arch(chelo_cx, 0.5, 0.08, 0.38, 0.17), Y0 + 0.68, Y0 + 0.7, soot))
for nx in (-0.75, -0.35, 0.05):
    parts.append(prism('pechurka_back', arch(nx, 0.17, 1.12, 1.25, 0.085, n=10), Y0 + 0.15, Y0 + 0.16, lime_dk))
# the shestok's lip: a whitewashed ledge standing proud of the hearth shelf
parts.append(tk.box('shestok_lip', chelo_cx - 0.36, Y0 - 0.06, SHESTOK - 0.06, chelo_cx + 0.36, Y0 + 0.02, SHESTOK, lime, c, bevel=0.012, segs=2))
# a carved chelo surround: a raised arch moulding
ring = [(chelo_cx + math.cos(math.pi * i / 18) * 0.31, Y0 - 0.006, SHESTOK + 0.28 + math.sin(math.pi * i / 18) * 0.23) for i in range(19)]
ring = [(chelo_cx + 0.31, Y0 - 0.006, SHESTOK)] + ring + [(chelo_cx - 0.31, Y0 - 0.006, SHESTOK)]
parts.append(tk.tube_path('chelo_moulding', ring, 0.02, lime, c, segs=10))

# plinth and cornice
parts.append(tk.box('plinth', X0 - 0.03, Y0 - 0.03, 0.0, X1 + 0.03, Y1 + 0.03, 0.1, lime_dk, c, bevel=0.015, segs=2))
for z, r in ((TOP - 0.06, 0.024), (TOP - 0.1, 0.014)):
    rim = [(X0 - 0.01, Y0 - 0.01, z), (X1 + 0.01, Y0 - 0.01, z), (X1 + 0.01, Y1 + 0.01, z), (X0 - 0.01, Y1 + 0.01, z)]
    parts.append(tk.tube_path('cornice', rim, r, lime, c, segs=10, closed=True))

# --- the tiles: each a slightly domed glazed square with a cobalt flower, a light-blue ring and ochre heart, laid on
# the front and the open end, leaving the openings and their surrounds clear
T = 0.17
holes = [(chelo_cx - 0.42, chelo_cx + 0.42, 0.0, SHESTOK + 0.6),
         ] + [(nx - 0.15, nx + 0.15, 1.04, 1.4) for nx in (-0.75, -0.35, 0.05)]


def clear_of(u0, u1, z0, z1):
    for a0, a1, b0, b1 in holes:
        if u0 < a1 and u1 > a0 and z0 < b1 and z1 > b0:
            return False
    return True


def tile_at(origin, right, up, motif):
    origin, right, up = Vector(origin), Vector(right), Vector(up)
    nrm = right.cross(up).normalized()
    out = []
    h = T / 2 - 0.004
    # the glazed body: a thin bevelled slab standing 8 mm off the wall
    body = tk.box('tile', -h, -0.004, -h, h, 0.004, h, tile, c, bevel=0.003, segs=2)
    for v in body.data.vertices:
        p = v.co.copy()
        v.co = origin + right * p.x + up * p.z - nrm * (p.y + 0.004 + 0.004 * (1 - (p.x / h) ** 2) * (1 - (p.z / h) ** 2) * (p.y < 0))
    out.append(body)
    front = origin - nrm * 0.0125
    if motif == 0:
        shapes = [('disc', 0, 0, 0.05, 0.05, blue_lt), ('disc', 0, 0, 0.042, 0.042, tile)]
        for k in range(8):
            a = math.pi * k / 4
            shapes.append(('disc', math.cos(a) * 0.026, math.sin(a) * 0.026, 0.014, 0.014, blue))
        shapes += [('disc', 0, 0, 0.012, 0.012, ochre)]
        for sx in (-1, 1):
            for sy in (-1, 1):
                shapes.append(('disc', sx * (h - 0.012), sy * (h - 0.012), 0.018, 0.018, blue, 0, 360))
    else:
        shapes = [('rect', 0, 0, 0.05, 0.05, blue), ('rect', 0, 0, 0.036, 0.036, tile), ('disc', 0, 0, 0.012, 0.012, ochre)]
        for k in range(4):
            a = math.pi * k / 2 + math.pi / 4
            shapes.append(('disc', math.cos(a) * 0.05, math.sin(a) * 0.05, 0.016, 0.009, blue_lt))
    out.append(W.flat('tile_art', front, right, up, shapes, c))
    return out


tiles = []
# front face (-y): rows from just above the plinth to under the cornice
nz = int((TOP - 0.14 - 0.12) / T)
nxs = int((X1 - X0 - 0.06) / T)
ux0 = (X0 + X1) / 2 - nxs * T / 2
for i in range(nxs):
    for j in range(nz):
        u0, z0 = ux0 + i * T, 0.12 + j * T
        if clear_of(u0, u0 + T, z0, z0 + T):
            tiles += tile_at((u0 + T / 2, Y0, z0 + T / 2), (1, 0, 0), (0, 0, 1), (i + j) % 2)
# the open end (-x)
nys = int((Y1 - Y0 - 0.06) / T)
uy0 = -nys * T / 2
for i in range(nys):
    for j in range(nz):
        tiles += tile_at((X0, uy0 + i * T + T / 2, 0.12 + j * T + T / 2), (0, 1, 0), (0, 0, 1), (i + j) % 2)
parts += tiles

# --- hood and chimney over the oven end: a sloping whitewashed hood, then the stack up to the ceiling
hood = tk.loft('hood', [((chelo_cx, -0.15, TOP - 0.06), 0.36, 0.6), ((chelo_cx, -0.1, TOP + 0.12), 0.34, 0.5),
                        ((chelo_cx + 0.02, -0.05, TOP + 0.35), 0.29, 0.36), ((chelo_cx + 0.02, -0.02, TOP + 0.45), 0.28, 0.33)],
               lime, c, n=24, p=5.0)
parts.append(hood)
parts.append(tk.box('chimney', chelo_cx - 0.26, -0.33, TOP + 0.4, chelo_cx + 0.3, 0.29, CHIM, lime, c, bevel=0.015, segs=2))
for z in (TOP + 0.55, CHIM - 0.08):
    parts.append(tk.box('chimney_band', chelo_cx - 0.285, -0.355, z, chelo_cx + 0.325, 0.315, z + 0.05, lime, c, bevel=0.01, segs=2))
# a frieze of tiles round the chimney under its top band
for i in range(3):
    tiles2 = tile_at((chelo_cx - 0.16 + i * 0.17 + 0.02, -0.33, TOP + 0.75), (1, 0, 0), (0, 0, 1), 1)
    parts += tiles2
# the damper knob (vyushka) on the chimney's front
parts.append(tk.lathe('vyushka', [(0.0, 0.0), (0.03, 0.0), (0.03, 0.008), (0.012, 0.014), (0.012, 0.04), (0.02, 0.045), (0.0, 0.05)],
                      (chelo_cx + 0.02, -0.33, TOP + 1.0), iron, c, segs=16, axis='y', resample=2))
tk.rot(parts[-1], rz=180, pivot=(chelo_cx + 0.02, -0.33, TOP + 1.0))

# --- the sleeping ledge on top: a raised wooden edge board, a straw mattress, patchwork quilt and a pillow
LX0, LX1 = X0, chelo_cx - 0.3
parts.append(tk.box('ledge_board', LX0 - 0.02, Y0 - 0.03, TOP - 0.06, LX1, Y0 + 0.01, TOP + 0.08, wood, c, bevel=0.008, segs=2))
parts.append(tk.box('ledge_end', LX0 - 0.02, Y0 - 0.03, TOP - 0.06, LX0 + 0.02, Y1 + 0.01, TOP + 0.08, wood, c, bevel=0.008, segs=2))
parts.append(tk.soft('mattress', LX0 + 0.04, Y0 + 0.04, TOP - 0.06, LX1 - 0.02, Y1 - 0.04, TOP + 0.04, quilt_c, c, r=0.04, puff=0.02, cuts=10))
# patchwork: squares of red, ochre, green and cream across the top of the quilt
Q = 0.19
qx = int((LX1 - LX0 - 0.1) / Q)
qy = int((Y1 - Y0 - 0.12) / Q)
qcols = [quilt_r, quilt_o, quilt_g, quilt_c, quilt_r, quilt_g, quilt_o]
for i in range(qx):
    for j in range(qy):
        x0 = LX0 + 0.06 + i * Q
        y0 = Y0 + 0.07 + j * Q
        parts.append(tk.soft('patch', x0, y0, TOP + 0.035, x0 + Q - 0.006, y0 + Q - 0.006, TOP + 0.06, qcols[(i * 3 + j * 2) % len(qcols)], c, r=0.02, puff=0.008, cuts=4))
# the quilt's fold over the front edge
parts.append(tk.soft('quilt_fold', LX0 + 0.06, Y0 - 0.02, TOP - 0.12, LX1 - 0.04, Y0 + 0.08, TOP + 0.05, quilt_r, c, r=0.04, puff=0.015, cuts=8))
parts.append(tk.soft('pillow', LX0 + 0.08, -0.32, TOP + 0.04, LX0 + 0.5, 0.32, TOP + 0.2, linen, c, r=0.06, puff=0.05, cuts=9))

# --- the golbets: a panelled wooden box with three steps at the end, up to the ledge
GX0 = X0 - 0.55
steps = [(0.0, 0.45), (0.18, 0.9), (0.36, 1.3)]
for k, (dx, z) in enumerate(steps):
    x0 = GX0 + dx
    parts.append(tk.box('step_box', x0, Y0 + 0.05, 0.0, X0, Y1 - 0.25, z - 0.04, wood_dk, c, bevel=0.006, segs=2))
    parts.append(tk.box('step_tread', x0 - 0.02, Y0 + 0.03, z - 0.04, X0, Y1 - 0.23, z, wood, c, bevel=0.008, segs=2))
# panels on the golbets' front and its little door to the cellar steps
for k, (dx, z) in enumerate(steps):
    x0 = GX0 + dx
    zb = 0.0 if k == 0 else steps[k - 1][1]
    if z - zb > 0.2:
        parts.append(tk.box('panel', x0 + 0.03, Y0 + 0.045, zb + 0.05, min(x0 + 0.17, X0 - 0.03), Y0 + 0.05, z - 0.09, wood, c, bevel=0.004, segs=1))
parts.append(tk.lathe('golbets_knob', [(0.0, 0.0), (0.012, 0.0), (0.014, 0.01), (0.008, 0.02), (0.0, 0.024)],
                      (GX0 + 0.12, Y0 + 0.045, 0.28), wood_dk, c, segs=12, axis='y', resample=2))

# --- firewood stacked in the podpechek: birch logs with their cut ends showing
for k, (lx, lz) in enumerate([(-0.15, 0.14), (-0.03, 0.14), (0.09, 0.14), (0.15, 0.14), (-0.09, 0.24), (0.03, 0.24), (0.12, 0.24), (-0.02, 0.33)]):
    x = chelo_cx + lx
    if abs(lx) > 0.2:
        continue
    log = tk.lathe('log', [(0.0, 0.0), (0.05, 0.0), (0.052, 0.2), (0.05, 0.55), (0.0, 0.55)], (x, Y0 + 0.1 + (k % 2) * 0.04, lz), logs, c, segs=12, axis='y', resample=0)
    parts.append(log)
    parts.append(W.flat('log_end', (x, Y0 + 0.1 + (k % 2) * 0.04 - 0.001, lz), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.046, 0.046, logs_end)], c))

# --- the zaslonka: the iron oven door, leaning in the mouth (the game lifts it aside to use the oven)
zas = [prism('zaslonka', arch(chelo_cx, 0.46, SHESTOK, SHESTOK + 0.2, 0.17), Y0 + 0.17, Y0 + 0.185, iron)]
zas.append(tk.arc('zaslonka_handle', (chelo_cx, Y0 + 0.15, SHESTOK + 0.24), 0.05, 0, 180, 0.007, iron, c, plane='xz', steps=12, segs=8))
for sx in (-1, 1):
    zas.append(tk.box('zaslonka_rivet', chelo_cx + sx * 0.05 - 0.008, Y0 + 0.16, SHESTOK + 0.232, chelo_cx + sx * 0.05 + 0.008, Y0 + 0.17, SHESTOK + 0.248, iron, c, bevel=0.003, segs=1))
K.piece('zaslonka', zas)

# --- embers deep in the oven (shown only while the stove is lit)
emb = []
for k in range(9):
    a = k * 2.4
    emb.append(tk.blob('ember', (chelo_cx + math.cos(a) * 0.12 * (k % 3) / 2, Y0 + 0.7 + math.sin(a) * 0.12, SHESTOK + 0.02),
                       (0.05, 0.04, 0.025), ember, c, rz=k * 37, segs=8, rings=5))
K.piece('embers', emb)

# where the game puts things: inside the oven, the ledge to lie on, the step, and the fire's glow
K.inside('oven', (chelo_cx - 0.2, Y0 + 0.4, SHESTOK), (chelo_cx + 0.2, Y0 + 0.98, SHESTOK + 0.3))
K.inside('shestok', (chelo_cx - 0.26, Y0 + 0.0, SHESTOK), (chelo_cx + 0.26, Y0 + 0.3, SHESTOK + 0.3))
K.mark('ledge_head', (LX0 + 0.3, 0.0, TOP + 0.06))
K.mark('ledge_foot', (LX1 - 0.1, 0.0, TOP + 0.06))
K.mark('step_top', (GX0 + 0.45, 0.0, 1.3))
K.mark('fire', (chelo_cx, Y0 + 0.6, SHESTOK + 0.12))
K.mark('mouth', (chelo_cx, Y0 - 0.05, SHESTOK + 0.15))

tk.join(parts, 'pechka')
K.finish()
