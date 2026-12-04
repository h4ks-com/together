"""Soft furnishings made the way they are made: cushions are sewn cases stuffed with filling (a closed cloth shell under
pressure), settled by the cloth solver against whatever they sit on, with piping run along their seams afterwards.
Curtains are wide cloth gathered onto a rod; throws and towels are cloth dropped where they would be left."""
import bpy, bmesh, math
from mathutils import Vector
import tk, cloth


def cushion_shell(name, x0, y0, z0, x1, y1, z1, coll, material, cell=0.035):
    """Closed, evenly gridded box shell. Returns (object, top seam loop, bottom seam loop) as vertex index lists."""
    nx = max(2, round((x1 - x0) / cell))
    ny = max(2, round((y1 - y0) / cell))
    nz = max(2, round((z1 - z0) / cell))
    bm = bmesh.new()
    verts = {}

    def v(i, j, k):
        key = (i, j, k)
        if key not in verts:
            verts[key] = bm.verts.new((x0 + (x1 - x0) * i / nx, y0 + (y1 - y0) * j / ny, z0 + (z1 - z0) * k / nz))
        return verts[key]

    for i in range(nx):
        for j in range(ny):
            bm.faces.new((v(i, j, 0), v(i, j + 1, 0), v(i + 1, j + 1, 0), v(i + 1, j, 0)))
            bm.faces.new((v(i, j, nz), v(i + 1, j, nz), v(i + 1, j + 1, nz), v(i, j + 1, nz)))
    for i in range(nx):
        for k in range(nz):
            bm.faces.new((v(i, 0, k), v(i + 1, 0, k), v(i + 1, 0, k + 1), v(i, 0, k + 1)))
            bm.faces.new((v(i, ny, k), v(i, ny, k + 1), v(i + 1, ny, k + 1), v(i + 1, ny, k)))
    for j in range(ny):
        for k in range(nz):
            bm.faces.new((v(0, j, k), v(0, j, k + 1), v(0, j + 1, k + 1), v(0, j + 1, k)))
            bm.faces.new((v(nx, j, k), v(nx, j + 1, k), v(nx, j + 1, k + 1), v(nx, j, k + 1)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.verts.index_update()

    def loop(k):
        ring = [(i, 0) for i in range(nx)] + [(nx, j) for j in range(ny)] + [(i, ny) for i in range(nx, 0, -1)] + [(0, j) for j in range(ny, 0, -1)]
        return [verts[(i, j, k)].index for (i, j) in ring]

    top, bottom = loop(nz), loop(0)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    me.materials.append(material)
    ob.vertex_groups.new(name='pin')
    return ob, top, bottom


def stuff(objects, frames=70, pressure=3.0, mass=0.5, bending=6.0, stiffness=18.0, gravity=1.0, spring=6.0):
    """Fill the cushion cases and let them settle against their surroundings (and each other, in the order given)."""
    sc = bpy.context.scene
    for ob in objects:
        md = ob.modifiers.new('Cloth', 'CLOTH')
        s = md.settings
        s.quality = 10
        s.mass = mass
        s.tension_stiffness = stiffness * 3
        s.compression_stiffness = stiffness * 3
        s.shear_stiffness = stiffness
        s.bending_stiffness = bending
        s.tension_damping = 8
        s.bending_damping = 1.5
        s.air_damping = 3
        s.vertex_group_mass = "pin"
        s.use_pressure = True
        s.uniform_pressure_force = pressure
        s.pressure_factor = spring          # how hard the filling pushes back when squashed
        s.effector_weights.gravity = gravity
        md.collision_settings.use_collision = True
        md.collision_settings.distance_min = 0.008
        md.collision_settings.collision_quality = 4
        md.collision_settings.use_self_collision = False
        md.point_cache.frame_start = 1
        md.point_cache.frame_end = frames
    sc.frame_start, sc.frame_end = 1, frames
    for f in range(1, frames + 1):
        sc.frame_set(f)
    dg = bpy.context.evaluated_depsgraph_get()
    for ob in objects:
        new = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
        ob.modifiers.clear()
        old = ob.data
        ob.data = new
        new.name = old.name
        bpy.data.meshes.remove(old)
    sc.frame_set(1)
    return objects


def upholster(ob, loops, piping_material, coll, levels=1, piping=0.0065):
    """Smooths the settled case and runs piping cord along its seams. Returns [cushion, piping...]."""
    out = [ob]
    for i, loop in enumerate(loops):
        pts = [ob.data.vertices[idx].co.copy() for idx in loop]
        # lift the cord just proud of the seam
        cen = sum(pts, Vector()) / len(pts)
        pts = [p + (p - cen).normalized() * piping * 0.6 for p in pts]
        out.append(tk.tube_path('%s_piping_%d' % (ob.name, i), pts, piping, piping_material, coll, segs=8, closed=True))
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.4, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.to_mesh(ob.data)
    bm.free()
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
    return out


def gathered_curtain(name, rod_a, rod_b, drop, coll, material, fullness=1.9, rings=9, cell=0.03):
    """A curtain panel wider than its rod span (fullness x), pinned to the rod at its ring points so it gathers into
    real folds. rod_a/rod_b = the two ends of the span it covers; drop = how far it hangs."""
    a, b = Vector(rod_a), Vector(rod_b)
    span = (b - a).length
    width = span * fullness
    along = (b - a).normalized()
    out = along.cross(Vector((0, 0, 1))).normalized()
    nu = max(8, round(width / cell))
    nv = max(8, round(drop / cell))
    bm = bmesh.new()
    grid, pins = [], []
    ring_cols = {round(i * nu / (rings - 1)) for i in range(rings)}
    for j in range(nv + 1):
        row = []
        for i in range(nu + 1):
            t = i / nu
            # start already zig-zagged so the extra width has somewhere to go
            fold = math.sin(t * (rings - 1) * math.pi) * (width - span) / (rings - 1) * 0.5
            p = a + along * (span * t) + out * fold - Vector((0, 0, drop * j / nv))
            vert = bm.verts.new(p)
            row.append(vert)
            if j == 0 and i in ring_cols:
                pins.append(vert)
        grid.append(row)
    for j in range(nv):
        for i in range(nu):
            bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
    bm.verts.index_update()
    idx = [v.index for v in pins]
    ob = cloth._new(name, bm, coll, material)
    ob.vertex_groups.new(name='pin').add(idx, 1.0, 'REPLACE')
    ob['ring_points'] = [list(ob.data.vertices[i].co) for i in idx]
    return ob


def pin_low(ob, height):
    """Hold the part of a cushion that sits on the seat (everything below `height`), so it stays where it is placed."""
    idx = [v.index for v in ob.data.vertices if v.co.z < height]
    ob.vertex_groups['pin'].add(idx, 1.0, 'REPLACE')
    return len(idx)


def pin_if(ob, test):
    """Hold every vertex for which test(co) is true."""
    idx = [v.index for v in ob.data.vertices if test(v.co)]
    ob.vertex_groups['pin'].add(idx, 1.0, 'REPLACE')
    return len(idx)
