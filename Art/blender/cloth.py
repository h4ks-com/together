"""Real fabric: garment meshes are built as sewn tubes and panels, then dropped with Blender's cloth solver so the
folds, sag and drape come from gravity and collision rather than being drawn by hand."""
import bpy, bmesh, math
from mathutils import Vector


def _new(name, bm, coll, material=None):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    if material:
        me.materials.append(material)
    return ob


def tube(name, rings, coll, n=40, gap=None, pin_rings=(), material=None):
    """Sewn tube through `rings`: each ring = (centre, rx, ry, droop) -> ellipse in the horizontal plane whose ends
    (along y) sag by `droop`, as a shoulder line does. gap = (centre_angle_deg, width_deg): leave the tube open there
    (a coat's front opening). pin_rings = indexes of rings held in place (on the hanger)."""
    bm = bmesh.new()
    grid, pins = [], []
    for ri, (c, rx, ry, droop) in enumerate(rings):
        row = []
        for k in range(n):
            a = 2 * math.pi * k / n
            deg = math.degrees(a)
            if gap and abs((deg - gap[0] + 180) % 360 - 180) < gap[1] / 2:
                row.append(None)
                continue
            y = math.sin(a) * ry
            v = bm.verts.new((c[0] + math.cos(a) * rx, c[1] + y, c[2] - droop * (y / ry) ** 2 if ry else c[2]))
            row.append(v)
            if ri in pin_rings:
                pins.append(v)
        grid.append(row)
    for r0, r1 in zip(grid[:-1], grid[1:]):
        for k in range(n):
            q = (r0[k], r0[(k + 1) % n], r1[(k + 1) % n], r1[k])
            if all(q):
                bm.faces.new(q)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    # an open-fronted tube has no inside for recalc to find, so check it: the outside must face away from the axis
    axis = Vector(rings[len(rings) // 2][0])
    facing = sum(f.normal.dot(Vector((f.calc_center_median().x - axis.x, f.calc_center_median().y - axis.y, 0))) for f in bm.faces)
    if facing < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    bm.verts.index_update()
    pin_idx = [v.index for v in pins]
    ob = _new(name, bm, coll, material)
    vg = ob.vertex_groups.new(name='pin')
    if pin_idx:
        vg.add(pin_idx, 1.0, 'REPLACE')
    return ob


def sleeve(name, start, direction, length, r0, r1, coll, material=None, n=22, rings=24, pinned=2):
    """Tube along `direction` from `start` (a sleeve held out from the shoulder before it falls). The first rings are sewn in place."""
    start, d = Vector(start), Vector(direction).normalized()
    side = d.cross(Vector((0, 0, 1)))
    if side.length < 1e-4:
        side = Vector((1, 0, 0))
    side.normalize()
    up = side.cross(d).normalized()
    bm = bmesh.new()
    grid, pins = [], []
    for ri in range(rings):
        t = ri / (rings - 1)
        c = start + d * (length * t)
        r = r0 + (r1 - r0) * t
        row = []
        for k in range(n):
            a = 2 * math.pi * k / n
            v = bm.verts.new(c + side * (math.cos(a) * r) + up * (math.sin(a) * r * 1.2))
            row.append(v)
            if ri < pinned:
                pins.append(v)
        grid.append(row)
    for a_, b_ in zip(grid[:-1], grid[1:]):
        for k in range(n):
            bm.faces.new((a_[k], a_[(k + 1) % n], b_[(k + 1) % n], b_[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.verts.index_update()
    idx = [v.index for v in pins]
    ob = _new(name, bm, coll, material)
    ob.vertex_groups.new(name='pin').add(idx, 1.0, 'REPLACE')
    return ob


def sewn_garment(name, loop_point, along, coll, material, length=0.95, shoulder=0.21, flare=0.12, sleeve=0.58,
                 sleeve_width=0.085, neck=0.075, open_front=True, cell=0.018, gap=0.05, out=(1, 0, 0), loop_width=0.075):
    """A wearable top cut and sewn the way a real one is: a front and a back panel in a T shape (body plus sleeves),
    joined by sewing springs along the shoulders, the side seams and the sleeve seams. Hem, cuffs, neck and the front
    opening are left open. Only the back of the neck is held, at `loop_point`, the way a coat hangs from its loop on a
    peg, so the cloth solver lets everything else collapse and droop.
    along = unit direction of the shoulders (along the wall); out = direction away from the wall."""
    P, U, O = Vector(loop_point), Vector(along).normalized(), Vector(out).normalized()
    Z = Vector((0, 0, 1))
    nu = int((shoulder + sleeve) / cell) + 2
    nd = int(length / cell) + 2

    def inside(u, d, front):
        au = abs(u)
        nc = 0.03 if front else -0.012                       # the front neckline is cut lower
        nr = neck * (1.12 if front else 1.0)
        if (u * u + (d - nc) ** 2) < nr * nr:
            return False
        if front and open_front and au < cell * 0.55:
            return False
        if d < 0.16 * au - 0.004:                            # shoulders slope away from the neck
            return False
        if d <= length and au <= shoulder + flare * (d / length):
            return True
        if shoulder < au <= shoulder + sleeve:               # sleeve, held out in a T before it falls
            t = (au - shoulder) / sleeve
            centre = 0.035 + shoulder * 0.16 + sleeve_width + (au - shoulder) * 0.22
            return abs(d - centre) <= sleeve_width * (1.0 - 0.22 * t)
        return False

    bm = bmesh.new()
    verts = {}          # (panel, i, j) -> vert
    pins = []
    for front in (False, True):
        off = O * (gap if front else 0.0)
        filled = {}
        for i in range(-nu, nu):
            for j in range(nd):
                filled[(i, j)] = inside((i + 0.5) * cell, (j + 0.5) * cell, front)
        for (i, j), ok in filled.items():
            if not ok:
                continue
            quad = []
            for (a, b) in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)):
                key = (front, a, b)
                if key not in verts:
                    verts[key] = bm.verts.new(P + off + U * (a * cell) - Z * (b * cell))
                quad.append(verts[key])
            f = bm.faces.new(list(reversed(quad)) if front else quad)   # outside faces away from the body on both panels
        if not front:
            for (fr, a, b), v in verts.items():
                if not fr and abs(a * cell) < loop_width and b * cell < neck + 0.04:   # the hanging loop / collar seam at the back of the neck
                    pins.append(v)

    def count(front, a, b):
        return sum(1 for (x, y) in ((a - 1, b - 1), (a, b - 1), (a - 1, b), (a, b))
                   if inside((x + 0.5) * cell, (y + 0.5) * cell, front) and -nu <= x < nu and 0 <= y < nd)

    seams = 0
    for (fr, a, b), v in list(verts.items()):
        if fr:
            continue
        w = verts.get((True, a, b))
        if w is None:
            continue
        if count(False, a, b) == 4 and count(True, a, b) == 4:
            continue                                         # interior of both panels
        u, d = a * cell, b * cell
        au = abs(u)
        if d >= length - cell * 0.5 and au <= shoulder + flare + cell:
            continue                                         # hem stays open
        if au >= shoulder + sleeve - cell * 1.5:
            continue                                         # cuffs stay open
        if (u * u + d * d) < (neck * 1.5) ** 2:
            continue                                         # neck stays open
        if au < cell * 1.5:
            continue                                         # front opening
        bm.edges.new((v, w))                                 # a sewing spring
        seams += 1
    bm.normal_update()
    bm.verts.index_update()
    pin_idx = [v.index for v in pins]
    ob = _new(name, bm, coll, material)
    ob.vertex_groups.new(name='pin').add(pin_idx, 1.0, 'REPLACE')
    ob['seams'] = seams
    return ob


def weld_seams(ob):
    """After draping, closes each sewing spring so the seam becomes one welded edge."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    loose = [e for e in bm.edges if not e.link_faces]
    if loose:
        bmesh.ops.collapse(bm, edges=loose)
    bm.to_mesh(ob.data)
    bm.free()
    return ob


def nearest(ob, point):
    """World position and normal of the vertex of `ob` closest to `point` (for sewing buttons on after draping)."""
    point = Vector(point)
    best = min(ob.data.vertices, key=lambda v: (v.co - point).length_squared)
    return best.co.copy(), best.normal.copy()


def panel(name, origin, u, v, w, h, nu, nv, coll, pin=None, material=None, stripe=None, stripe_material=None):
    """Flat rectangular cloth panel. pin(i, j) -> True for grid points held in place.
    stripe(i, j) -> True for faces woven in `stripe_material`."""
    origin, u, v = Vector(origin), Vector(u).normalized(), Vector(v).normalized()
    bm = bmesh.new()
    grid, pins = [], []
    for j in range(nv + 1):
        row = []
        for i in range(nu + 1):
            p = origin + u * (w * (i / nu - 0.5)) + v * (h * (j / nv - 0.5))
            vert = bm.verts.new(p)
            row.append(vert)
            if pin and pin(i, j):
                pins.append(vert)
        grid.append(row)
    for j in range(nv):
        for i in range(nu):
            f = bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
            if stripe and stripe(i, j):
                f.material_index = 1
    bm.verts.index_update()
    pin_idx = [x.index for x in pins]
    ob = _new(name, bm, coll, material)
    if stripe_material:
        ob.data.materials.append(stripe_material)
    vg = ob.vertex_groups.new(name='pin')
    if pin_idx:
        vg.add(pin_idx, 1.0, 'REPLACE')
    return ob


def collider(ob, thickness=0.006):
    md = ob.modifiers.new('Collision', 'COLLISION')
    ob.collision.thickness_outer = thickness
    ob.collision.cloth_friction = 12
    return ob


def simulate(cloths, frames=70, stiffness=4.0, bending=0.4, mass=0.25, self_collide=True, sewing=False):
    """Runs the cloth solver on every object in `cloths`, then freezes the result into each mesh."""
    sc = bpy.context.scene
    for ob in cloths:
        md = ob.modifiers.new('Cloth', 'CLOTH')
        s = md.settings
        s.quality = 14
        s.mass = mass
        s.tension_stiffness = stiffness * 4
        s.compression_stiffness = stiffness * 4
        s.shear_stiffness = stiffness
        s.bending_stiffness = bending
        s.tension_damping = 5
        s.bending_damping = 0.5
        s.air_damping = 2
        s.vertex_group_mass = "pin"
        if sewing:
            s.use_sewing_springs = True
            s.sewing_force_max = 2.5
        md.collision_settings.use_collision = True
        md.collision_settings.distance_min = 0.006
        md.collision_settings.collision_quality = 4
        md.collision_settings.use_self_collision = self_collide
        md.collision_settings.self_distance_min = 0.006
        md.point_cache.frame_start = 1
        md.point_cache.frame_end = frames
    sc.frame_start, sc.frame_end = 1, frames
    for f in range(1, frames + 1):
        sc.frame_set(f)
    dg = bpy.context.evaluated_depsgraph_get()
    for ob in cloths:
        new = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
        ob.modifiers.clear()
        old = ob.data
        ob.data = new
        new.name = old.name
        bpy.data.meshes.remove(old)
    sc.frame_set(1)
    return cloths


def finish(ob, thickness=0.007, lining=None, levels=1):
    """Gives the draped surface real thickness (with a lining colour on the inside) and smooths it."""
    if lining:
        ob.data.materials.append(lining)
    so = ob.modifiers.new('Solidify', 'SOLIDIFY')
    so.thickness = thickness
    so.offset = 0
    if lining:
        so.material_offset = 1
        so.material_offset_rim = 1
    sub = ob.modifiers.new('Subdivision', 'SUBSURF')
    sub.levels = levels
    dg = bpy.context.evaluated_depsgraph_get()
    dg.update()
    new = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    ob.modifiers.clear()
    old = ob.data
    ob.data = new
    new.name = old.name
    bpy.data.meshes.remove(old)
    for p in ob.data.polygons:
        p.use_smooth = True
    return ob
