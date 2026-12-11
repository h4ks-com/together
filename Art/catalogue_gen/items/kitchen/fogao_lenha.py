import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('fogao_lenha')
M = tk.mat
c = tk.col('item')
random.seed(31)

# A Minas-style fogão a lenha: a brick body faced with white tiles (a band of blue-patterned ones along the top
# edge), its top a polished red cement (vermelhão) ledge round a big black cast-iron hotplate (chapa) with two
# round lids (bocas) in concentric rings; the iron firebox door and the ash door below it at the front left, an
# oven door at the front right with a thermometer; a tall square chimney at the back right with a tiled cap;
# underneath, an open niche stacked with split firewood. A kettle sits on the plate.
tile = M('ceramic_tile_white', '#F1EFE9', rough=0.2, paint=0.04, scale=5)
grout = M('ceramic_grout', '#C9C4BA', rough=0.8, paint=0.04)
blue = M('ceramic_tile_blue', '#2F5C9A', rough=0.25, paint=0.03)
verm = M('paint_vermelhao', '#A0322A', rough=0.35, paint=0.06, scale=5)
iron = M('metal_cast_iron', '#2A2827', rough=0.55, paint=0.08, scale=5)
iron_hot = M('metal_iron_polished', '#4A4644', rough=0.35, paint=0.06, scale=5)
brass = M('metal_brass', '#B48C3C', rough=0.35, paint=0.05, scale=5)
logw = M('wood_firewood', '#8A6A48', rough=0.85, paint=0.08, scale=5)
logb = M('wood_bark', '#4E3626', rough=0.9, paint=0.08, scale=6)
hole = M('paint_soot', '#151312', rough=0.95, paint=0.04)
enamel = M('metal_enamel_kettle', '#D8D3C8', rough=0.25, paint=0.04, scale=5)

Wd, D, H = 1.3, 0.62, 0.82
X0, X1, Y0, Y1 = -Wd / 2, Wd / 2, -D / 2, D / 2
parts = [W.bevbox('body', X0, Y0, 0.0, X1, Y1, H - 0.04, tile, bevel=0.004, segs=1)]
# tiles: grout lines on front and sides, blue band at the top
TS = 0.15
def tiles(origin, right, w, h):
    sh = []
    nx, nz = int(w / TS) + 1, int(h / TS) + 1
    for i in range(1, nx):
        sh.append(('rect', -w / 2 + i * w / nx, h / 2, 0.003, h, grout))
    for j in range(1, nz):
        sh.append(('rect', 0, j * h / nz, w, 0.003, grout))
    for i in range(nx):
        cx = -w / 2 + (i + 0.5) * w / nx
        sh += [('rect', cx, h - 0.05, w / nx - 0.01, 0.07, blue)]
        sh += W.flower_flat(cx, h - 0.05, 0.025, tile, blue, n=4)
    return W.flat('tiles', origin, right, (0, 0, 1), sh, c)
NZ = 0.32       # top of the firewood niche
parts.append(tiles((0, Y0 - 0.0002, 0.0), (1, 0, 0), Wd, H - 0.04))
parts.append(tiles((X1 + 0.0002, 0, 0.0), (0, 1, 0), D, H - 0.04))
parts.append(tiles((X0 - 0.0002, 0, 0.0), (0, -1, 0), D, H - 0.04))
# the firewood niche (a dark hollow front, logs stacked in it)
parts.append(W.flat('niche', (0, Y0 - 0.0009, NZ / 2 + 0.03), (1, 0, 0), (0, 0, 1), [('rect', 0, 0, Wd - 0.12, NZ - 0.06, hole)], c))
for row in range(3):
    for k in range(7 - row):
        x = X0 + 0.14 + k * 0.155 + row * 0.07
        z = 0.06 + row * 0.075
        parts.append(tk.lathe('log', [(0.0, 0.0), (0.034, 0.0), (0.036, 0.5), (0.0, 0.5)], (x, Y0 - 0.002, z), logb, c, segs=7, axis='y', resample=0))
        parts.append(W.flat('log_end', (x, Y0 - 0.0025, z), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.031, 0.031, logw), ('ring', 0, 0, 0.018, 0.002, logb)], c))
# vermelhão top ledge
parts.append(W.bevbox('ledge', X0 - 0.02, Y0 - 0.02, H - 0.04, X1 + 0.02, Y1 + 0.0, H, verm, bevel=0.008, segs=2))
# the chapa (hotplate) with two bocas in rings
PX0, PX1, PY0, PY1 = X0 + 0.06, X1 - 0.3, Y0 + 0.07, Y1 - 0.08
parts.append(W.bevbox('chapa', PX0, PY0, H, PX1, PY1, H + 0.014, iron, bevel=0.004, segs=1))
bocas = [(PX0 + 0.2, (PY0 + PY1) / 2), (PX0 + 0.52, (PY0 + PY1) / 2)]
for k, (bx, by) in enumerate(bocas):
    lid = []
    for r, w in ((0.115, 0.006), (0.075, 0.005), (0.04, 0.005)):
        lid.append(tk.arc('boca_ring', (bx, by, H + 0.0145), r, 0, 360, 0.0025, hole, c, plane='xy', steps=36, segs=4))
    lid.append(tk.lathe('boca', [(0.0, 0.0), (0.112, 0.0), (0.112, 0.014), (0.0, 0.016)], (bx, by, H + 0.0005), iron_hot, c, segs=36, resample=0))
    K.part('boca_%d' % (k + 1), lid, kind='lid', hinge=(bx, by + 0.112, H + 0.015), angle=100)
    K.mark('hob_%d' % (k + 1), (bx, by, H + 0.016))
# firebox and ash doors (front left), oven door (front right)
def door(name, x0, x1, z0, z1, handle_x):
    d = [W.bevbox(name, x0, Y0 - 0.016, z0, x1, Y0 - 0.002, z1, iron, bevel=0.003, segs=1)]
    d.append(W.flat(name + '_rim', ((x0 + x1) / 2, Y0 - 0.0163, (z0 + z1) / 2), (1, 0, 0), (0, 0, 1), [('ring', 0, 0, min(x1 - x0, z1 - z0) * 0.32, 0.005, iron_hot)], c))
    d.append(tk.rod(name + '_latch', (handle_x, Y0 - 0.02, (z0 + z1) / 2 - 0.03), (handle_x, Y0 - 0.02, (z0 + z1) / 2 + 0.03), 0.006, brass, c, segs=8))
    return d
FX0, FX1 = X0 + 0.1, X0 + 0.38
K.part('firebox_door', door('firebox', FX0, FX1, H - 0.27, H - 0.06, FX1 - 0.03), kind='door', hinge=(FX0, Y0 - 0.009, 0), angle=110)
K.part('ash_door', door('ashdoor', FX0, FX1, NZ + 0.05, NZ + 0.18, FX1 - 0.03), kind='door', hinge=(FX0, Y0 - 0.009, 0), angle=100)
OX0, OX1 = X0 + 0.55, X0 + 0.98
K.part('oven_door', door('oven', OX0, OX1, NZ + 0.05, H - 0.07, OX1 - 0.04), kind='flap', hinge=(0, Y0 - 0.009, NZ + 0.05), angle=85)
parts.append(tk.lathe('thermometer', [(0.0, 0.0), (0.022, 0.0), (0.022, 0.01), (0.0, 0.012)], ((OX0 + OX1) / 2, Y0 - 0.03, H - 0.12), brass, c, segs=18, axis='y', resample=0))
K.inside('oven', (OX0 + 0.03, Y0 + 0.04, NZ + 0.07), (OX1 - 0.03, Y1 - 0.08, H - 0.1), part='oven_door')
K.inside('firebox', (FX0 + 0.02, Y0 + 0.04, H - 0.26), (FX1 - 0.02, Y1 - 0.1, H - 0.07), part='firebox_door')
K.mark('fire', ((FX0 + FX1) / 2, 0.0, H - 0.18))
# embers in the firebox (hidden until lit)
emb = []
for k in range(7):
    emb.append(tk.blob('ember', ((FX0 + FX1) / 2 + random.uniform(-0.09, 0.09), random.uniform(-0.15, 0.15), H - 0.25), (0.035, 0.02, 0.015), M('lamp_ember', '#FF5A1E', rough=0.6, emit='#FF5A1E', emit_strength=3.0), c, segs=8, rings=5))
K.piece('embers', emb)
# chimney at the back right with a tiled cap
CX0, CX1, CY0, CY1 = X1 - 0.26, X1 - 0.02, Y1 - 0.26, Y1
parts.append(W.bevbox('chimney', CX0, CY0, H, CX1, CY1, 1.55, tile, bevel=0.004, segs=1))
for z in [H + 0.12 + 0.15 * i for i in range(5)]:
    for (o, r) in (((CX0 + CX1) / 2, CY0 - 0.0002, z), (1, 0, 0)), :
        pass
sh = [('rect', 0, (i + 1) * 0.15, CX1 - CX0, 0.003, grout) for i in range(4)] + [('rect', 0, 0.37, 0.003, 0.74, grout)]
parts.append(W.flat('chimney_tiles', ((CX0 + CX1) / 2, CY0 - 0.0002, H), (1, 0, 0), (0, 0, 1), sh, c))
parts.append(W.flat('chimney_tiles', (CX0 - 0.0002, (CY0 + CY1) / 2, H), (0, -1, 0), (0, 0, 1), sh, c))
parts.append(W.bevbox('chimney_cap', CX0 - 0.03, CY0 - 0.03, 1.55, CX1 + 0.03, CY1 + 0.02, 1.58, verm, bevel=0.006, segs=1))
for sx in (0, 1):
    parts.append(W.bevbox('chimney_post', CX0 + sx * (CX1 - CX0 - 0.04), CY0, 1.58, CX0 + sx * (CX1 - CX0 - 0.04) + 0.04, CY1, 1.62, tile, bevel=0.003, segs=1))
# warming shelf: the free ledge right of the plate, and a kettle on the plate
kx, ky = bocas[1][0] + 0.0, bocas[1][1]
kt = [tk.lathe('kettle', [(0.0, 0.0), (0.08, 0.0), (0.095, 0.04), (0.09, 0.1), (0.05, 0.14), (0.03, 0.15), (0.0, 0.152)], (kx, ky, H + 0.016), enamel, c, segs=28, resample=3)]
kt.append(K.sweep('kettle_spout', [(kx + 0.08, ky, H + 0.07), (kx + 0.13, ky, H + 0.11), (kx + 0.15, ky, H + 0.14)], [0.016, 0.01, 0.007], [0.016, 0.01, 0.007], enamel, c, n=12, resample=3))
kt.append(tk.arc('kettle_handle', (kx, ky, H + 0.17), 0.07, 0, 180, 0.005, iron, c, plane='xz', steps=14, segs=6))
K.piece('kettle', kt)
tk.join(parts, 'fogao_lenha')
K.finish()
