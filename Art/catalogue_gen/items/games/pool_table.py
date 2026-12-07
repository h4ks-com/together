"""Seven-foot pool table. The playing numbers here are the game's too (PoolTable.cs): keep them in step.
Playing surface 1.98 x 0.99 m at 0.79 m; cushion noses 0.036 above the cloth; pockets at the corners and the middle of
the long sides. Long side along x, centred on the origin."""
import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import bpy, bmesh
from mathutils import Vector
tk = K.start('pool_table')
M = tk.mat
c = tk.col('item')

L, W = 1.98, 0.99           # playing surface
BED = 0.79                  # cloth height
CUSH = 0.05                 # cushion depth, nose to rail
RAIL = 0.11                 # wooden rail width
X = L / 2 + CUSH + RAIL     # outer half length (1.15)
Y = W / 2 + CUSH + RAIL     # outer half width (0.655)
TOP = BED + 0.046           # rail top
CORNER_R, SIDE_R = 0.062, 0.066
CORNERS = [(sx * (L / 2 + 0.018), sy * (W / 2 + 0.018)) for sx in (-1, 1) for sy in (-1, 1)]
SIDES = [(0.0, sy * (W / 2 + 0.034)) for sy in (-1, 1)]

felt = M('fabric_felt_green', '#3F8F6B', paint=0.05, scale=14)
cush_felt = M('fabric_felt_green', '#3F8F6B')
wood = M('wood_walnut', '#7A4A2E', paint=0.08, scale=4, rough=0.6)
wood_dark = M('wood_walnut_dark', '#5C3520', paint=0.08, scale=4, rough=0.6)
leather = M('fabric_leather_brown', '#6B3E26', paint=0.06, scale=8, rough=0.5)
pearl = M('plastic_pearl', '#F4EFE6', rough=0.3)
brass = M('metal_brass', '#D9B36A', rough=0.35)
dark = M('fabric_pocket_dark', '#20150F', paint=0.0)


def prism(name, a, b, out, profile, back_a, back_b, material):
    """A cushion: the 2D profile [(d outward from the nose, z)] swept from a to b along the nose line; the ends are
    cut back for the pocket jaws (the back of the cushion reaches back_a / back_b further than the nose)."""
    a, b, out = Vector(a), Vector(b), Vector(out)
    along = (b - a).normalized()
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    dmax = max(d for d, _ in profile)
    rings = []
    for end, sign, back in ((a, -1, back_a), (b, 1, back_b)):
        ring = []
        for d, z in profile:
            ext = back * (d / dmax)      # the jaw: further along the further out it is
            p = end + along * sign * ext + out * d
            ring.append(bm.verts.new((p.x, p.y, z)))
        rings.append(ring)
    n = len(profile)
    for k in range(n):
        bm.faces.new((rings[0][k], rings[0][(k + 1) % n], rings[1][(k + 1) % n], rings[1][k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    c.objects.link(ob)
    me.materials.append(material)
    tk.autosmooth(ob, 35)
    return ob


# ---- the bed: slate under cloth, pocket holes cut through it
bed = tk.box('bed', -L / 2 - CUSH - 0.01, -W / 2 - CUSH - 0.01, BED - 0.035, L / 2 + CUSH + 0.01, W / 2 + CUSH + 0.01, BED, felt, c)
for (px, py) in CORNERS:
    tk.cut(bed, tk.cyl('h', px, py, BED - 0.1, BED + 0.1, CORNER_R + 0.004, segs=32))
for (px, py) in SIDES:
    tk.cut(bed, tk.cyl('h', px, py, BED - 0.1, BED + 0.1, SIDE_R + 0.004, segs=32))

# ---- cushions: rubber under cloth, nose 0.036 above the cloth, jaws cut for the pockets
prof = [(0.0, BED + 0.036), (0.004, BED + 0.043), (0.014, BED + 0.0455), (CUSH, BED + 0.0455), (CUSH, BED + 0.002),
        (0.03, BED + 0.002), (0.01, BED + 0.018), (0.002, BED + 0.03)]
cj, sj = 0.075, 0.068           # how far the noses stop short of the pockets (corner, side)
for sy in (-1, 1):
    y = sy * W / 2
    prism('cush_l', (-L / 2 + cj, y, 0), (-sj, y, 0), (0, sy, 0), prof, CUSH * 0.95, CUSH * 0.25, cush_felt)
    prism('cush_r', (sj, y, 0), (L / 2 - cj, y, 0), (0, sy, 0), prof, CUSH * 0.25, CUSH * 0.95, cush_felt)
for sx in (-1, 1):
    x = sx * L / 2
    prism('cush_e', (x, -W / 2 + cj, 0), (x, W / 2 - cj, 0), (sx, 0, 0), prof, CUSH * 0.95, CUSH * 0.95, cush_felt)

# ---- the rails: one walnut frame, rounded outside edge, the playing area and the pockets cut out
rail = tk.box('rail', -X, -Y, BED - 0.004, X, Y, TOP, wood, c, bevel=0.018, segs=4)
tk.cut(rail, tk.box('in', -L / 2 - CUSH + 0.002, -W / 2 - CUSH + 0.002, BED - 0.1, L / 2 + CUSH - 0.002, W / 2 + CUSH - 0.002, TOP + 0.1))
for (px, py) in CORNERS:
    tk.cut(rail, tk.cyl('h', px, py, BED - 0.1, TOP + 0.1, CORNER_R, segs=36))
for (px, py) in SIDES:
    tk.cut(rail, tk.cyl('h', px, py, BED - 0.1, TOP + 0.1, SIDE_R, segs=36))

# leather pocket caps over the rail around each pocket, and the drop pockets hanging under them
def pocket(px, py, r, side):
    # the cap: a rounded leather lip around the hole
    lip = tk.lathe('lip', [(r + 0.022, TOP - 0.012), (r + 0.024, TOP - 0.002), (r + 0.018, TOP + 0.006), (r + 0.004, TOP + 0.005), (r - 0.002, TOP - 0.008), (r, TOP - 0.03)],
                   (px, py, 0), leather, c, segs=36, closed=False, resample=4)
    # keep only the outside half of the cap (where the rail is): cut away the half over the cloth
    away = Vector((px, py, 0)).normalized() if not side else Vector((0, math.copysign(1, py), 0))
    cx, cy = px - away.x * (r + 0.2), py - away.y * (r + 0.2)
    tk.cut(lip, tk.cyl('k', cx, cy, TOP - 0.2, TOP + 0.2, r + 0.2, segs=48))
    # the drop pocket: a leather cup with a dark inside, under the hole
    tk.lathe('cup', [(r * 0.98, BED + 0.002), (r * 1.02, BED - 0.03), (r * 1.0, BED - 0.09), (r * 0.8, BED - 0.13), (r * 0.4, BED - 0.145), (0.0, BED - 0.147)],
             (px, py, 0), leather, c, segs=28)
    tk.lathe('cup_in', [(r * 0.94, BED - 0.004), (r * 0.94, BED - 0.06), (0.0, BED - 0.063)], (px, py, 0), dark, c, segs=28)
    # brass rivets round the cup's rim
    for k in range(6):
        a = 2 * math.pi * k / 6
        tk.blob('rivet', (px + math.cos(a) * r * 1.03, py + math.sin(a) * r * 1.03, BED - 0.018), (0.004, 0.004, 0.004), brass, c, segs=8, rings=5)

for (px, py) in CORNERS:
    pocket(px, py, CORNER_R, False)
for (px, py) in SIDES:
    pocket(px, py, SIDE_R, True)

# ---- sight diamonds inlaid in the rails (three per half rail, three on each end)
def diamond(x, y, along_x):
    s = 0.011
    me = bpy.data.meshes.new('dia')
    bm = bmesh.new()
    pts = [(s, 0), (0, s * 0.55), (-s, 0), (0, -s * 0.55)] if along_x else [(s * 0.55, 0), (0, s), (-s * 0.55, 0), (0, -s)]
    top = [bm.verts.new((x + u, y + v, TOP + 0.0012)) for u, v in pts]
    bot = [bm.verts.new((x + u, y + v, TOP - 0.003)) for u, v in pts]
    bm.faces.new(top)
    bm.faces.new(list(reversed(bot)))
    for k in range(4):
        bm.faces.new((bot[k], bot[(k + 1) % 4], top[(k + 1) % 4], top[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new('dia', me)
    c.objects.link(ob)
    me.materials.append(pearl)

mid = CUSH + RAIL * 0.5
for sy in (-1, 1):
    for f in (0.25, 0.5, 0.75):
        for sx in (-1, 1):
            diamond(sx * f * L / 2, sy * (W / 2 + mid), True)
for sx in (-1, 1):
    for f in (-0.5, 0.0, 0.5):
        diamond(sx * (L / 2 + mid), f * W / 2, False)

# ---- the apron: a deep frame under the rails, raised panels, a moulding along the bottom
AP_T, AP_B = BED - 0.004, 0.6
inset = 0.025
apron = tk.box('apron', -X + inset, -Y + inset, AP_B, X - inset, Y - inset, AP_T, wood_dark, c, bevel=0.008, segs=2)
tk.cut(apron, tk.box('hollow', -X + inset + 0.04, -Y + inset + 0.04, AP_B - 0.1, X - inset - 0.04, Y - inset - 0.04, AP_T + 0.1))
for (px, py) in CORNERS + SIDES:
    tk.cut(apron, tk.cyl('h', px, py, BED - 0.25, BED + 0.1, 0.082, segs=32))
# raised panels on the long sides (two each) and the ends (one each)
for sy in (-1, 1):
    yf = sy * (Y - inset)
    for x0, x1 in ((-X + 0.2, -0.13), (0.13, X - 0.2)):
        tk.box('panel', x0, yf - (0.012 if sy < 0 else 0), AP_B + 0.035, x1, yf + (0.012 if sy > 0 else 0), AP_T - 0.06, wood, c, bevel=0.006, segs=2)
for sx in (-1, 1):
    xf = sx * (X - inset)
    tk.box('panel', xf - (0.012 if sx < 0 else 0), -Y + 0.2, AP_B + 0.035, xf + (0.012 if sx > 0 else 0), Y - 0.2, AP_T - 0.06, wood, c, bevel=0.006, segs=2)
# a rounded moulding running round the bottom of the apron
mould = tk.box('mould', -X + inset - 0.012, -Y + inset - 0.012, AP_B - 0.012, X - inset + 0.012, Y - inset + 0.012, AP_B + 0.016, wood, c, bevel=0.01, segs=3)
tk.cut(mould, tk.box('mh', -X + inset + 0.03, -Y + inset + 0.03, AP_B - 0.1, X - inset - 0.03, Y - inset - 0.03, AP_B + 0.1))

# ---- legs: square blocks at the corners of the frame, turned legs below, brass levelling feet
for sx in (-1, 1):
    for sy in (-1, 1):
        lx, ly = sx * (X - 0.16), sy * (Y - 0.14)
        tk.box('block', lx - 0.07, ly - 0.07, AP_B - 0.09, lx + 0.07, ly + 0.07, AP_B + 0.01, wood_dark, c, bevel=0.01, segs=2)
        tk.lathe('leg', [(0.0, 0.0), (0.05, 0.0), (0.056, 0.02), (0.05, 0.035), (0.042, 0.05), (0.05, 0.08), (0.068, 0.14),
                         (0.072, 0.2), (0.062, 0.26), (0.045, 0.3), (0.05, 0.33), (0.058, 0.36), (0.048, 0.4), (0.04, 0.44),
                         (0.052, 0.48), (0.058, AP_B - 0.09), (0.0, AP_B - 0.09)], (lx, ly, 0), wood_dark, c, segs=32)
        tk.lathe('foot', [(0.0, -0.0), (0.038, 0.0), (0.04, 0.008), (0.03, 0.014), (0.0, 0.014)], (lx, ly, 0), brass, c, segs=24, resample=0)

K.finish()
