"""Shared helpers for the plant scripts: real leaf meshes (curved, folded, optionally slit), pots, soil, stems.
Every builder returns a Blender object in world space (identity transform), so tk.join can merge them."""
import bpy, bmesh, math, random
from mathutils import Vector
import tk


def leaf(coll, base, dirv, L, W, mat, droop=0.3, fold=0.12, up=(0, 0, 1), cols=6, rows=5, wf=None, slits=(), name='leaf', curl=0.0):
    """One leaf blade. base = where it joins the stem, dirv = which way it points, L/W = length/width in metres.
    droop = how far the tip drops (fraction of L), fold = V-fold along the midrib, wf(u) = width shape (u 0..1 base->tip),
    slits = [(u_centre, side)] cuts from the edge toward the midrib (side = +1 or -1), like split palm or monstera leaves."""
    d = Vector(dirv).normalized()
    upv = Vector(up)
    side = d.cross(upv)
    if side.length < 1e-6:
        side = Vector((1, 0, 0))
    side.normalize()
    nrm = side.cross(d).normalized()
    if wf is None:
        wf = lambda u: math.sin(math.pi * u ** 0.75) ** 0.8
    bm = bmesh.new()
    grid = []
    for i in range(rows + 1):
        u = i / rows
        w = (W / 2) * wf(u)
        row = []
        for j in range(cols + 1):
            v = -1 + 2 * j / cols
            p = Vector(base) + d * (L * u) + side * (v * w) + nrm * (fold * abs(v) * w + curl * v * v * w) \
                + Vector((0, 0, -droop * L * u * u))
            row.append(bm.verts.new(p))
        grid.append(row)
    for i in range(rows):
        for j in range(cols):
            um = (i + 0.5) / rows
            vm = -1 + 2 * (j + 0.5) / cols
            cut = False
            for su, sg in slits:
                if abs(um - su) < 0.55 / rows and vm * sg > 0.42:
                    cut = True
            if not cut:
                bm.faces.new((grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j]))
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context='VERTS')
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    return ob


def stem(coll, pts, r0, r1, mat, name='stem', segs=5):
    """Tapering tube through points (a stalk, trunk or vine). Radius goes r0 -> r1 along the points."""
    n = len(pts)
    radii = [r0 + (r1 - r0) * i / max(1, n - 1) for i in range(n)]
    return tk.tube_path(name, pts, radii, mat, coll, segs=segs)


def pot(name, x, y, R, H, mat, soil_mat, coll, z0=0.0):
    """Turned pot (wall and base), with its soil level just under the rim. Radius R at the rim, height H."""
    pts = [(0, 0), (R * 0.72, 0), (R * 0.9, 0.012), (R, H * 0.35), (R * 1.0, H * 0.7), (R * 1.05, H * 0.95),
           (R * 1.04, H), (R - 0.025, H), (R - 0.025, H - 0.03), (0, H - 0.03)]
    p = tk.lathe(name, [(r, h) for r, h in pts], (x, y, z0), mat, coll, segs=36)
    s = tk.lathe(name + '_soil', [(0, H - 0.045), (R - 0.03, H - 0.045), (R - 0.028, H - 0.026), (0, H - 0.026)],
                 (x, y, z0), soil_mat, coll, segs=32, resample=0)
    return p, s, H - 0.026 + z0


def gather(name):
    """Join every mesh in the scene into one object called `name` (materials kept)."""
    obs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    return tk.join(obs, name)


def rnd(seed):
    random.seed(seed)
    return random
