"""Disco ball on a motor, for the ceiling. A 40 cm mirror ball covered in a thousand flat mirror tiles laid in rows
(fewer per row toward the poles, as real ones are tiled), each a slightly different silver so they catch the light
one by one, over dark grout; a cap and eye at the top hanging from a short chain, under a round ceiling motor with a
vented cover. The top of the canopy is the top of the item: the game hangs it with that against the ceiling, and
spins the ball when it's switched on."""
import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import bpy, bmesh
from mathutils import Vector
import cat_kit as K
tk = K.start('disco_ball')
M = tk.mat
c = tk.col('item')

mirrors = [M('metal_mirror_%d' % i, h, rough=0.08) for i, h in enumerate(('#E9EEF4', '#C9D2DC', '#F7F9FC', '#B6C0CC'))]
grout = M('paint_grout_dark', '#2B2D33', paint=0.02, rough=0.9)
motor = M('plastic_lilac', '#B9A6E8', paint=0.04, rough=0.45)
trim = M('plastic_ivory', '#F3EEE2', rough=0.4)
steel = M('metal_steel', '#A9B0BA', rough=0.3)

RB = 0.2                      # the ball's radius
ZC = RB                       # its centre (the ball's bottom at 0)
TILE = 0.021
GAP = 0.0016
# the grout: a dark sphere just inside the tiles
tk.blob('grout', (0, 0, ZC), (RB - 0.002, RB - 0.002, RB - 0.002), grout, c, segs=40, rings=24)
# the tiles: rows of latitude, each a flat quad touching the sphere
rnd = random.Random(21)
meshes = {m.name: (bpy.data.meshes.new('tiles_%d' % i), bmesh.new()) for i, m in enumerate(mirrors)}
rows = int(math.pi * RB / TILE)
for r in range(rows):
    lat0 = -math.pi / 2 + math.pi * r / rows
    lat1 = -math.pi / 2 + math.pi * (r + 1) / rows
    latm = (lat0 + lat1) / 2
    n = max(4, int(round(2 * math.pi * RB * math.cos(latm) / TILE)))
    off = rnd.uniform(0, 2 * math.pi)
    for k in range(n):
        lo0 = off + 2 * math.pi * k / n
        lo1 = off + 2 * math.pi * (k + 1) / n
        # the four corners, pulled in a little for the gap, on a plane at the sphere's surface
        def P(la, lo):
            return Vector((math.cos(la) * math.cos(lo), math.cos(la) * math.sin(lo), math.sin(la)))
        nrm = P(latm, (lo0 + lo1) / 2)
        corners = [P(lat0, lo0), P(lat0, lo1), P(lat1, lo1), P(lat1, lo0)]
        centre = sum(corners, Vector()) / 4
        pts = []
        for q in corners:
            q = centre + (q - centre) * (1 - GAP / TILE * 2)
            q = q * RB
            q = q - nrm * (q - nrm * RB).dot(nrm)        # flatten onto the tangent plane: a flat mirror
            pts.append(q + Vector((0, 0, ZC)))
        m = mirrors[rnd.randrange(len(mirrors))]
        me, bm = meshes[m.name]
        vs = [bm.verts.new(p) for p in pts]
        if len(set(tuple(round(x, 6) for x in v.co) for v in vs)) == 4:
            bm.faces.new(vs)
for i, m in enumerate(mirrors):
    me, bm = meshes[m.name]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for f in bm.faces:       # face outward
        if f.normal.dot(f.calc_center_median() - Vector((0, 0, ZC))) < 0:
            f.normal_flip()
        f.smooth = False
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new('tiles', me)
    c.objects.link(ob)
    me.materials.append(m)
    sol = ob.modifiers.new('thick', 'SOLIDIFY')
    sol.thickness = 0.0015
    sol.offset = -1.0
# the cap and eye at the top
ZT = ZC + RB
tk.lathe('cap', [(0.0, ZT - 0.012), (0.028, ZT - 0.012), (0.03, ZT - 0.004), (0.022, ZT + 0.006), (0.01, ZT + 0.012), (0.0, ZT + 0.013)], (0, 0, 0), steel, c, segs=24)
tk.arc('eye', (0, 0, ZT + 0.024), 0.011, 0, 360, 0.0026, steel, c, plane='xz', steps=16, segs=8)
# the chain: oval links, alternating planes
ZM = ZT + 0.33                # the motor's underside
z = ZT + 0.04
k = 0
while z < ZM - 0.02:
    pts = []
    for i in range(16):
        a = 2 * math.pi * i / 16
        p = (math.cos(a) * 0.0065, 0, z + 0.012 + math.sin(a) * 0.015)
        pts.append(p if k % 2 == 0 else (0, p[0], p[2]))
    tk.tube_path('link', pts, 0.0019, steel, c, segs=6, closed=True)
    z += 0.022
    k += 1
# the motor: a round housing with vents, a cover trim, and the ceiling plate on top
tk.lathe('motor', [(0.0, ZM), (0.03, ZM), (0.045, ZM + 0.01), (0.055, ZM + 0.04), (0.058, ZM + 0.07), (0.0, ZM + 0.07)], (0, 0, 0), motor, c, segs=40)
for i in range(12):
    a = 2 * math.pi * i / 12
    b = tk.box('vent', -0.004, -0.0015, ZM + 0.03, 0.004, 0.0015, ZM + 0.058, grout, c)
    tk.rot(b, rz=math.degrees(a) + 90, pivot=(0, 0, 0))
    for v in b.data.vertices:
        v.co.x += math.cos(a) * 0.057
        v.co.y += math.sin(a) * 0.057
tk.lathe('trim', [(0.0, ZM + 0.068), (0.062, ZM + 0.068), (0.062, ZM + 0.078), (0.0, ZM + 0.078)], (0, 0, 0), trim, c, segs=40, resample=0)
tk.lathe('plate', [(0.0, ZM + 0.078), (0.085, ZM + 0.078), (0.09, ZM + 0.084), (0.09, ZM + 0.092), (0.0, ZM + 0.092)], (0, 0, 0), trim, c, segs=48)
tk.lathe('spindle', [(0.0, ZM - 0.012), (0.008, ZM - 0.012), (0.008, ZM + 0.002), (0.0, ZM + 0.002)], (0, 0, 0), steel, c, segs=16, resample=0)
for i in range(3):          # screws in the plate
    a = 2 * math.pi * i / 3
    tk.blob('screw', (math.cos(a) * 0.075, math.sin(a) * 0.075, ZM + 0.077), (0.005, 0.005, 0.0018), steel, c, segs=10, rings=4)

K.finish()
