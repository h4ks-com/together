"""Together: Blender toolkit. Units are metres; x = east, y = north, z = up."""
import bpy, bmesh, math
from mathutils import Vector

T = 0.08  # wall panel thickness (each room owns its own inward-facing panels)


def srgb(h):
    h = h.lstrip('#')
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c] + [1.0]


def col(name, parent=None):
    c = bpy.data.collections.get(name)
    if not c:
        c = bpy.data.collections.new(name)
        (parent or bpy.context.scene.collection).children.link(c)
    return c


def mat(name, hexcol, rough=0.9, paint=0.05, scale=3.0, emit=None, emit_strength=0.0):
    """Painterly matte material: base colour with soft hand-painted value drift."""
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes['Principled BSDF']
    b.inputs['Roughness'].default_value = rough
    base = srgb(hexcol)
    b.inputs['Base Color'].default_value = base   # exporters read this even when the noise is linked
    m['tg_hex'] = hexcol
    m['tg_paint'] = paint
    m['tg_emit'] = emit or ''
    m['tg_emit_strength'] = emit_strength
    m['tg_rough'] = rough
    if paint > 0:
        tc = nt.nodes.new('ShaderNodeTexCoord')
        n = nt.nodes.new('ShaderNodeTexNoise')
        n.inputs['Scale'].default_value = scale
        n.inputs['Detail'].default_value = 3
        n.inputs['Roughness'].default_value = 0.6
        ramp = nt.nodes.new('ShaderNodeValToRGB')
        ramp.color_ramp.elements[0].position = 0.3
        ramp.color_ramp.elements[1].position = 0.7
        lo = [max(0, c * (1 - paint * 1.2)) for c in base[:3]] + [1]
        hi = [min(1, c * (1 + paint)) for c in base[:3]] + [1]
        ramp.color_ramp.elements[0].color = lo
        ramp.color_ramp.elements[1].color = hi
        nt.links.new(tc.outputs['Object'], n.inputs['Vector'])
        nt.links.new(n.outputs['Fac'], ramp.inputs['Fac'])
        nt.links.new(ramp.outputs['Color'], b.inputs['Base Color'])
    else:
        b.inputs['Base Color'].default_value = base
    if emit:
        b.inputs['Emission Color'].default_value = srgb(emit)
        b.inputs['Emission Strength'].default_value = emit_strength
    m.diffuse_color = base
    return m


def box(name, x0, y0, z0, x1, y1, z1, material=None, coll=None, bevel=0.0, segs=3):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    sx, sy, sz = x1 - x0, y1 - y0, z1 - z0
    for v in bm.verts:
        v.co = Vector(((v.co.x + .5) * sx + x0, (v.co.y + .5) * sy + y0, (v.co.z + .5) * sz + z0))
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=segs, profile=0.5, affect='EDGES')
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    (coll or bpy.context.scene.collection).objects.link(ob)
    if material:
        me.materials.append(material)
    if bevel > 0:
        for p in me.polygons:
            p.use_smooth = True
    return ob


def join(obs, name):
    """Merge objects (all at identity transform) into the first one, without operators."""
    obs = [o for o in obs if o]
    first = obs[0]
    mats = []
    bm = bmesh.new()
    for o in obs:
        remap = {}
        for i, m in enumerate(o.data.materials):
            if m not in mats:
                mats.append(m)
            remap[i] = mats.index(m)
        start = len(bm.faces)
        bm.from_mesh(o.data)
        bm.faces.ensure_lookup_table()
        for f in bm.faces[start:]:
            f.material_index = remap.get(f.material_index, 0)
    first.data.materials.clear()   # before writing faces: clearing afterwards resets their material slots
    for m in mats:
        first.data.materials.append(m)
    bm.to_mesh(first.data)
    bm.free()
    for o in obs[1:]:
        me = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        if me.users == 0:
            bpy.data.meshes.remove(me)
    first.name = name
    first.data.name = name
    return first


def _spans(length, openings):
    """openings: list of (start, width, bottom, top) along the wall. Yields (a, b, z0, z1 or None)."""
    out, cur = [], 0.0
    for s, w, zb, zt in sorted(openings):
        if s > cur:
            out.append((cur, s, None, None))
        out.append((s, s + w, zb, zt))
        cur = s + w
    if cur < length:
        out.append((cur, length, None, None))
    return out


def room(name, x0, y0, x1, y1, h, wall, floor, ceil, openings=None, skirt=None, crown=None, parent=None):
    """Self-contained room module. openings = {'N': [(start, width, bottom, top)], ...}
    start is measured from the west end (N/S walls) or the south end (E/W walls)."""
    openings = openings or {}
    c = col(name, parent)
    parts = []
    parts.append(box(name + '_floor', x0, y0, -0.1, x1, y1, 0, floor, c))
    parts.append(box(name + '_ceiling', x0, y0, h, x1, y1, h + 0.1, ceil, c))
    sides = {
        'S': (x1 - x0, lambda a, b, z0, z1: (x0 + a, y0, z0, x0 + b, y0 + T, z1)),
        'N': (x1 - x0, lambda a, b, z0, z1: (x0 + a, y1 - T, z0, x0 + b, y1, z1)),
        'W': (y1 - y0, lambda a, b, z0, z1: (x0, y0 + a, z0, x0 + T, y0 + b, z1)),
        'E': (y1 - y0, lambda a, b, z0, z1: (x1 - T, y0 + a, z0, x1, y0 + b, z1)),
    }
    for side, (length, f) in sides.items():
        walls = []
        for a, b, zb, zt in _spans(length, openings.get(side, [])):
            if zb is None:
                walls.append(box('w', *f(a, b, 0, h), wall, c))
                if skirt:
                    k = f(a, b, 0, 0.11)
                    walls.append(_trim(side, k, 0.02, skirt, c))
                if crown:
                    k = f(a, b, h - 0.07, h)
                    walls.append(_trim(side, k, 0.03, crown, c))
            else:
                if zb > 0:
                    walls.append(box('w', *f(a, b, 0, zb), wall, c))
                    if skirt:
                        walls.append(_trim(side, f(a, b, 0, 0.11), 0.02, skirt, c))
                if zt < h:
                    walls.append(box('w', *f(a, b, zt, h), wall, c))
                    if crown:
                        walls.append(_trim(side, f(a, b, h - 0.07, h), 0.03, crown, c))
        parts.append(join(walls, f'{name}_wall_{side}'))
    return c


def _trim(side, k, depth, material, c):
    xa, ya, za, xb, yb, zb = k
    if side == 'S':
        ya, yb = yb, yb + depth
    elif side == 'N':
        ya, yb = ya - depth, ya
    elif side == 'W':
        xa, xb = xb, xb + depth
    else:
        xa, xb = xa - depth, xa
    return box('trim', xa, ya, za, xb, yb, zb, material, c, bevel=0.006, segs=2)


def soft(name, x0, y0, z0, x1, y1, z1, material=None, coll=None, r=0.06, puff=0.0, cuts=9):
    """Soft rounded form (cushion, bolster, plump furniture body). r = corner radius, puff = pillow bulge."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=2.0)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=cuts, use_grid_fill=True)
    h = Vector(((x1 - x0) / 2, (y1 - y0) / 2, (z1 - z0) / 2))
    c = Vector(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
    r = min(r, min(h) * 0.999)
    for v in bm.verts:
        n = Vector([math.copysign(abs(t) ** 0.55, t) for t in v.co])  # crowd verts toward the edges
        p = Vector((n.x * h.x, n.y * h.y, n.z * h.z))
        inner = Vector([max(-(h[i] - r), min(h[i] - r, p[i])) for i in range(3)])
        d = p - inner
        if d.length > 1e-9:
            p = inner + d.normalized() * r
        if puff:
            a = [1 - min(1, abs(n[i])) ** 2 for i in range(3)]
            p.x += puff * n.x * a[1] * a[2]
            p.y += puff * n.y * a[0] * a[2]
            p.z += puff * n.z * a[0] * a[1]
        v.co = p + c
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    (coll or bpy.context.scene.collection).objects.link(ob)
    if material:
        me.materials.append(material)
    return ob


def cyl(name, x, y, z0, z1, r0, r1=None, material=None, coll=None, segs=24, bevel=0.0):
    """Vertical cylinder / tapered leg: r0 at the bottom, r1 at the top."""
    r1 = r0 if r1 is None else r1
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r0, radius2=r1, depth=z1 - z0)
    for v in bm.verts:
        v.co += Vector((x, y, (z0 + z1) / 2))
    if bevel > 0:
        es = [e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-6]
        bmesh.ops.bevel(bm, geom=es, offset=bevel, segments=3, profile=0.5, affect='EDGES')
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    (coll or bpy.context.scene.collection).objects.link(ob)
    if material:
        me.materials.append(material)
    return ob


def blob(name, loc, scale, material=None, coll=None, rx=0, ry=0, rz=0, segs=16, rings=10):
    """Ellipsoid (leaves, plush parts, knobs, bulbs). Rotation in degrees about its own centre."""
    from mathutils import Euler
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
    m = Euler((math.radians(rx), math.radians(ry), math.radians(rz))).to_matrix()
    for v in bm.verts:
        v.co = m @ Vector((v.co.x * scale[0], v.co.y * scale[1], v.co.z * scale[2])) + Vector(loc)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    (coll or bpy.context.scene.collection).objects.link(ob)
    if material:
        me.materials.append(material)
    return ob


def drape(name, x0, y0, x1, y1, z0, z1, material=None, coll=None, folds=6, amp=0.05, n=64):
    """Hanging curtain panel between two floor points, with soft folds that deepen toward the hem."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    a, b = Vector((x0, y0, 0)), Vector((x1, y1, 0))
    d = (b - a)
    nrm = Vector((-d.y, d.x, 0)).normalized()
    rows = 6
    grid = []
    for j in range(rows + 1):
        s = j / rows
        z = z1 + (z0 - z1) * s
        row = []
        for i in range(n + 1):
            t = i / n
            wob = math.sin(t * folds * 2 * math.pi) + 0.35 * math.sin(t * folds * 4.7 * math.pi + 1.3)
            p = a + d * t + nrm * (amp * (0.45 + 0.55 * s) * wob)
            row.append(bm.verts.new((p.x, p.y, z)))
        grid.append(row)
    for j in range(rows):
        for i in range(n):
            bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    (coll or bpy.context.scene.collection).objects.link(ob)
    if material:
        me.materials.append(material)
    return ob


def window(name, side, pos, a, b, zb, zt, frame, glass, coll, mullions=1, transom=True, sill=None):
    """Window set into a wall. side N/S: wall at y=pos, spanning x a..b. side E/W: wall at x=pos, spanning y a..b.
    pos is the wall panel's centre line. Returns the joined frame; the glass is a separate '<name>_Glass' object."""
    d, f = 0.06, 0.05   # frame half-depth, frame bar width

    def bx(n, u0, u1, z0, z1, m, half=d, bev=0.008):
        if side in 'NS':
            return box(n, u0, pos - half, z0, u1, pos + half, z1, m, coll, bevel=bev, segs=2)
        return box(n, pos - half, u0, z0, pos + half, u1, z1, m, coll, bevel=bev, segs=2)

    p = [bx('l', a, a + f, zb, zt, frame), bx('r', b - f, b, zb, zt, frame),
         bx('t', a, b, zt - f, zt, frame), bx('b', a, b, zb, zb + f, frame)]
    for i in range(mullions):
        u = a + (b - a) * (i + 1) / (mullions + 1)
        p.append(bx('m', u - 0.02, u + 0.02, zb, zt, frame, half=0.035))
    if transom:
        z = zb + (zt - zb) * 0.68
        p.append(bx('tr', a, b, z - 0.018, z + 0.018, frame, half=0.035))
    if sill:
        inward = {'N': -1, 'S': 1, 'E': -1, 'W': 1}[side]
        if side in 'NS':
            y0, y1 = sorted((pos, pos + inward * 0.2))
            p.append(box('sill', a - 0.06, y0, zb - 0.035, b + 0.06, y1, zb, sill, coll, bevel=0.012))
        else:
            x0, x1 = sorted((pos, pos + inward * 0.2))
            p.append(box('sill', x0, a - 0.06, zb - 0.035, x1, b + 0.06, zb, sill, coll, bevel=0.012))
    fr = join(p, name)
    g = bx(name + '_Glass', a + f, b - f, zb + f, zt - f, glass, half=0.004, bev=0)
    return fr


def rod(name, a, b, r, material=None, coll=None, segs=8):
    """Thin cylinder between two points (wires, rails, handles)."""
    a, b = Vector(a), Vector(b)
    d = b - a
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r, radius2=r, depth=d.length)
    q = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix()
    mid = (a + b) / 2
    for v in bm.verts:
        v.co = q @ v.co + mid
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    (coll or bpy.context.scene.collection).objects.link(ob)
    if material:
        me.materials.append(material)
    return ob


def cut(ob, cutter):
    """Boolean-subtract `cutter` from `ob` (cutter is removed). No operators needed."""
    md = ob.modifiers.new('cut', 'BOOLEAN')
    md.operation = 'DIFFERENCE'
    md.object = cutter
    dg = bpy.context.evaluated_depsgraph_get()
    dg.update()
    new = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    ob.modifiers.remove(md)
    old = ob.data
    ob.data = new
    new.name = old.name
    bpy.data.meshes.remove(old)
    cm = cutter.data
    bpy.data.objects.remove(cutter, do_unlink=True)
    bpy.data.meshes.remove(cm)
    autosmooth(ob)
    return ob


def loft(name, sections, material=None, coll=None, n=24, p=2.6):
    """Smooth body through stacked cross-sections. sections = [((cx, cy, cz), rx, ry), ...] bottom to top or along any path;
    each is a rounded-rectangle ring in the horizontal plane (p = 2 ellipse, higher = squarer). Ends are capped."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    rings = []
    for (c, rx, ry) in sections:
        ring = []
        for k in range(n):
            a = 2 * math.pi * k / n
            ca, sa = math.cos(a), math.sin(a)
            x = math.copysign(abs(ca) ** (2 / p), ca) * rx
            y = math.copysign(abs(sa) ** (2 / p), sa) * ry
            ring.append(bm.verts.new((c[0] + x, c[1] + y, c[2])))
        rings.append(ring)
    for r0, r1 in zip(rings[:-1], rings[1:]):
        for k in range(n):
            bm.faces.new((r0[k], r0[(k + 1) % n], r1[(k + 1) % n], r1[k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    for f in me.polygons:
        f.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    (coll or bpy.context.scene.collection).objects.link(ob)
    if material:
        me.materials.append(material)
    autosmooth(ob, 50)
    return ob


def lathe(name, profile, pos, material=None, coll=None, segs=40, axis='z', pleats=None, smooth_angle=42, resample=5, closed=False):
    """Turned shape: `profile` is a list of (radius, height) points swept around an axis through `pos`.
    A radius of 0 at either end closes it. pleats = (count, depth) folds the surface like a closed umbrella or lampshade.
    axis 'z' stands it upright; 'x' or 'y' lay the turning axis along that direction (heights run along it)."""
    if resample and len(profile) > 3:
        # round the turning profile with a Catmull-Rom curve so it reads as turned, not faceted
        pts = [Vector((r, h, 0)) for (r, h) in profile]
        loop = closed
        out = []
        n = len(pts)
        last = n if loop else n - 1
        for i in range(last):
            p0 = pts[(i - 1) % n] if (loop or i > 0) else pts[0]
            p1, p2 = pts[i], pts[(i + 1) % n]
            p3 = pts[(i + 2) % n] if (loop or i + 2 < n) else pts[-1]
            for s in range(resample):
                t = s / resample
                q = 0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)
                out.append((max(0.0, q.x), q.y))
        if not loop:
            out.append(profile[-1])
        # keep true points on the axis exactly on it
        profile = [(0.0 if r < 1e-4 else r, h) for (r, h) in out]
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    rings = []
    for (r, h) in profile:
        if r <= 1e-6:
            rings.append([bm.verts.new((0, 0, h))])
            continue
        ring = []
        for k in range(segs):
            a = 2 * math.pi * k / segs
            rr = r * (1 + pleats[1] * math.cos(a * pleats[0])) if pleats else r
            ring.append(bm.verts.new((math.cos(a) * rr, math.sin(a) * rr, h)))
        rings.append(ring)
    for r0, r1 in zip(rings[:-1], rings[1:]):
        if len(r0) == 1 and len(r1) == 1:
            continue
        for k in range(segs):
            if len(r0) == 1:
                bm.faces.new((r0[0], r1[k], r1[(k + 1) % segs]))
            elif len(r1) == 1:
                bm.faces.new((r0[k], r0[(k + 1) % segs], r1[0]))
            else:
                bm.faces.new((r0[k], r0[(k + 1) % segs], r1[(k + 1) % segs], r1[k]))
    if closed and len(rings[0]) > 1 and len(rings[-1]) > 1:      # a ring-shaped turning (frames, rims): join the ends
        r0, r1 = rings[-1], rings[0]
        for k in range(segs):
            bm.faces.new((r0[k], r0[(k + 1) % segs], r1[(k + 1) % segs], r1[k]))
    else:
        if len(rings[0]) > 1:
            bm.faces.new(list(reversed(rings[0])))
        if len(rings[-1]) > 1:
            bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    p = Vector(pos)
    for v in bm.verts:
        co = v.co
        if axis == 'x':
            co = Vector((co.z, co.x, co.y))
        elif axis == 'y':
            co = Vector((co.y, co.z, co.x))
        v.co = co + p
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    (coll or bpy.context.scene.collection).objects.link(ob)
    if material:
        me.materials.append(material)
    autosmooth(ob, smooth_angle)
    return ob


def loft_y(name, sections, material=None, coll=None, n=24, p=2.6, resample=4):
    """Like loft, but the body runs along y: sections = [(y, cx, cz, half_width, half_height), ...] with each ring in the
    x-z plane. Ends are capped. For shoes, bolsters, loaves: anything long and lying down."""
    if resample and len(sections) > 3:      # run a smooth curve through the given sections
        src = [tuple(float(v) for v in s) for s in sections]
        out = []
        m = len(src)
        for i in range(m - 1):
            p0, p1, p2, p3 = src[max(i - 1, 0)], src[i], src[i + 1], src[min(i + 2, m - 1)]
            for s in range(resample):
                t = s / resample
                out.append(tuple(0.5 * ((2 * p1[k]) + (-p0[k] + p2[k]) * t + (2 * p0[k] - 5 * p1[k] + 4 * p2[k] - p3[k]) * t * t
                                        + (-p0[k] + 3 * p1[k] - 3 * p2[k] + p3[k]) * t ** 3) for k in range(5)))
        out.append(src[-1])
        sections = [(y, cx, cz, max(hw, 0.0005), max(hh, 0.0005)) for (y, cx, cz, hw, hh) in out]
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    rings = []
    for (y, cx, cz, hw, hh) in sections:
        ring = []
        for k in range(n):
            a = 2 * math.pi * k / n
            ca, sa = math.cos(a), math.sin(a)
            ring.append(bm.verts.new((cx + math.copysign(abs(ca) ** (2 / p), ca) * hw, y, cz + math.copysign(abs(sa) ** (2 / p), sa) * hh)))
        rings.append(ring)
    for r0, r1 in zip(rings[:-1], rings[1:]):
        for k in range(n):
            bm.faces.new((r0[k], r0[(k + 1) % n], r1[(k + 1) % n], r1[k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    (coll or bpy.context.scene.collection).objects.link(ob)
    if material:
        me.materials.append(material)
    autosmooth(ob, 50)
    return ob


def arc(name, centre, radius, a0, a1, r, material=None, coll=None, plane='xz', steps=14, segs=8):
    """Bent rod: a circular arc of smooth tube (umbrella crooks, cup handles, lace loops). Angles in degrees."""
    c = Vector(centre)
    full = abs(abs(a1 - a0) - 360) < 1e-6
    pts = []
    for i in range(steps if full else steps + 1):
        a = math.radians(a0 + (a1 - a0) * i / steps)
        u, v = math.cos(a) * radius, math.sin(a) * radius
        pts.append(c + (Vector((u, 0, v)) if plane == 'xz' else Vector((0, u, v)) if plane == 'yz' else Vector((u, v, 0))))
    return tube_path(name, pts, r, material, coll, segs=segs, closed=full)


def autosmooth(ob, angle=38):
    """Smooth shading with crisp creases: edges sharper than `angle` degrees stay hard."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    lim = math.radians(angle)
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        if len(e.link_faces) == 2:
            e.smooth = e.calc_face_angle(0.0) < lim
    bm.to_mesh(me)
    bm.free()
    return ob


def flat(name, origin, right, up, shapes, coll):
    """Flat painted artwork on a plane. origin = centre point; right/up = unit vectors of the plane.
    shapes: list of ('rect', cx, cy, w, h, material) | ('disc', cx, cy, rx, ry, material[, a0, a1]) in plane metres,
    drawn back to front; each layer sits 0.4 mm in front of the last. Returns one joined object."""
    origin, right, up = Vector(origin), Vector(right).normalized(), Vector(up).normalized()
    nrm = right.cross(up).normalized()
    obs = []
    for i, s in enumerate(shapes):
        me = bpy.data.meshes.new(name)
        bm = bmesh.new()
        off = nrm * (0.0004 * (i + 1))
        if s[0] == 'rect':
            _, cx, cy, w, h, m = s
            vs = [bm.verts.new(origin + right * (cx + dx * w / 2) + up * (cy + dy * h / 2) + off) for dx, dy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            bm.faces.new(vs)
        else:
            _, cx, cy, rx, ry, m = s[:6]
            a0, a1 = (s[6], s[7]) if len(s) > 6 else (0, 360)
            n = 28
            c = bm.verts.new(origin + right * cx + up * cy + off)
            ring = []
            for k in range(n + 1):
                a = math.radians(a0 + (a1 - a0) * k / n)
                ring.append(bm.verts.new(origin + right * (cx + rx * math.cos(a)) + up * (cy + ry * math.sin(a)) + off))
            for k in range(n):
                bm.faces.new((c, ring[k], ring[k + 1]))
        bm.to_mesh(me)
        bm.free()
        ob = bpy.data.objects.new(name, me)
        coll.objects.link(ob)
        me.materials.append(m)
        obs.append(ob)
    return join(obs, name)


def set_origin(ob, point):
    """Move the object's pivot to a world point without moving the mesh (for hinges, spinning parts)."""
    point = Vector(point)
    delta = point - ob.location
    for v in ob.data.vertices:
        v.co -= delta
    ob.location = point
    ob.data.update()
    return ob


def door(name, axis, pos, a, b, h, frame, leaf, knob, coll, hinge='a', panels=2, wall=0.16):
    """Interior door in a wall. axis 'x': wall plane at x=pos, opening spans y a..b. axis 'y': wall at y=pos, spans x a..b.
    Makes '<name>_Frame' and '<name>_Leaf' (pivot on its hinge edge so it can swing)."""
    hw, arch = wall / 2 + 0.004, 0.07

    def bx(n, u0, u1, z0, z1, m, d0, d1, bev=0.008):
        if axis == 'x':
            return box(n, pos + d0, u0, z0, pos + d1, u1, z1, m, coll, bevel=bev, segs=2)
        return box(n, u0, pos + d0, z0, u1, pos + d1, z1, m, coll, bevel=bev, segs=2)

    p = [bx('jamb', a - 0.02, a + 0.015, 0, h, frame, -hw, hw), bx('jamb', b - 0.015, b + 0.02, 0, h, frame, -hw, hw),
         bx('head', a - 0.02, b + 0.02, h - 0.015, h + 0.02, frame, -hw, hw)]
    for s in (-1, 1):   # architraves on both faces
        d0, d1 = sorted((s * hw, s * (hw + 0.018)))
        p += [bx('arch', a - arch, a + 0.005, 0, h + arch, frame, d0, d1), bx('arch', b - 0.005, b + arch, 0, h + arch, frame, d0, d1),
              bx('arch', a - arch, b + arch, h - 0.005, h + arch, frame, d0, d1)]
    join(p, name + '_Frame')
    t = 0.022
    q = [bx('leaf', a + 0.018, b - 0.018, 0.012, h - 0.018, leaf, -t, t, bev=0.006)]
    w = b - a
    for i in range(panels):
        z0 = 0.16 + (h - 0.3) * i / panels
        z1 = 0.16 + (h - 0.3) * (i + 1) / panels - 0.1
        for s in (-1, 1):
            d0, d1 = sorted((s * t, s * (t + 0.006)))
            q.append(bx('panel', a + 0.13, b - 0.13, z0, z1, leaf, d0, d1, bev=0.004))
    ku = (b - 0.09) if hinge == 'a' else (a + 0.09)
    for s in (-1, 1):
        if axis == 'x':
            q.append(blob('knob', (pos + s * (t + 0.04), ku, 1.0), (0.03, 0.028, 0.028), knob, coll, segs=12, rings=8))
            q.append(rod('stem', (pos, ku, 1.0), (pos + s * (t + 0.03), ku, 1.0), 0.01, knob, coll))
        else:
            q.append(blob('knob', (ku, pos + s * (t + 0.04), 1.0), (0.028, 0.03, 0.028), knob, coll, segs=12, rings=8))
            q.append(rod('stem', (ku, pos, 1.0), (ku, pos + s * (t + 0.03), 1.0), 0.01, knob, coll))
    lf = join(q, name + '_Leaf')
    hu = a + 0.018 if hinge == 'a' else b - 0.018
    set_origin(lf, (pos, hu, 0) if axis == 'x' else (hu, pos, 0))
    return lf


def casing(name, axis, pos, a, b, zb, zt, material, coll, wall=0.16):
    """Lined opening without a door (archway or serving hatch)."""
    hw = wall / 2 + 0.006

    def bx(n, u0, u1, z0, z1):
        if axis == 'x':
            return box(n, pos - hw, u0, z0, pos + hw, u1, z1, material, coll, bevel=0.008, segs=2)
        return box(n, u0, pos - hw, z0, u1, pos + hw, z1, material, coll, bevel=0.008, segs=2)

    p = [bx('j', a - 0.01, a + 0.025, zb, zt), bx('j', b - 0.025, b + 0.01, zb, zt), bx('h', a - 0.01, b + 0.01, zt - 0.025, zt + 0.01)]
    return join(p, name)


def group_rot(obs, rz, pivot):
    for o in obs:
        rot(o, rz=rz, pivot=pivot)
    return obs


def rot(ob, rx=0, ry=0, rz=0, pivot=None):
    """Rotate an object's mesh (degrees) about a pivot point (defaults to its centre)."""
    from mathutils import Euler
    me = ob.data
    if pivot is None:
        pivot = sum((v.co for v in me.vertices), Vector()) / len(me.vertices)
    pivot = Vector(pivot)
    m = Euler((math.radians(rx), math.radians(ry), math.radians(rz))).to_matrix()
    for v in me.vertices:
        v.co = m @ (v.co - pivot) + pivot
    return ob


def clear(coll_name):
    """Remove everything this toolkit generated inside a collection (for rebuilding a piece)."""
    c = bpy.data.collections.get(coll_name)
    if not c:
        return
    for ch in list(c.children):
        clear(ch.name)
    for o in list(c.objects):
        me = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        if isinstance(me, bpy.types.Mesh) and me.users == 0:
            bpy.data.meshes.remove(me)
    bpy.data.collections.remove(c)


def reset_materials():
    """Drop every material this toolkit made, so the next build recreates them with current settings."""
    for me in list(bpy.data.meshes):
        if me.users == 0:
            bpy.data.meshes.remove(me)
    for m in list(bpy.data.materials):
        if m.users == 0 and m.name not in ('Material', 'Dots Stroke'):
            bpy.data.materials.remove(m)


def preview(path, loc, look, lens=28, res=(1400, 900), hide_ceilings=False, engine='BLENDER_EEVEE'):
    sc = bpy.context.scene
    cam = bpy.data.objects.get('PreviewCam')
    if not cam:
        cam = bpy.data.objects.new('PreviewCam', bpy.data.cameras.new('PreviewCam'))
        sc.collection.objects.link(cam)
    cam.location = loc
    cam.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    cam.data.lens = lens
    cam.data.clip_start = 0.05
    sc.camera = cam
    for o in sc.objects:
        if o.name.endswith('_ceiling'):
            o.hide_render = hide_ceilings
    sc.render.engine = engine
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True, scene=sc.name)


def densify(points, resample=5):
    """Smooth curve through a list of equal-length tuples (Catmull-Rom); returns the denser list."""
    src = [tuple(float(v) for v in s) for s in points]
    m, w = len(src), len(src[0])
    out = []
    for i in range(m - 1):
        p0, p1, p2, p3 = src[max(i - 1, 0)], src[i], src[i + 1], src[min(i + 2, m - 1)]
        for s in range(resample):
            t = s / resample
            out.append(tuple(0.5 * ((2 * p1[k]) + (-p0[k] + p2[k]) * t + (2 * p0[k] - 5 * p1[k] + 4 * p2[k] - p3[k]) * t * t
                                    + (-p0[k] + 3 * p1[k] - 3 * p2[k] + p3[k]) * t ** 3) for k in range(w)))
    out.append(src[-1])
    return out


def tube_path(name, points, r, material=None, coll=None, segs=10, closed=False):
    """One continuous smooth tube swept along a list of points (laces, wires, cords, handles). r may be a number or a
    per-point list. closed=True joins the last point back to the first."""
    pts = [Vector(p) for p in points]
    n = len(pts)
    radii = r if isinstance(r, (list, tuple)) else [r] * n
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    rings = []
    prev_n = None
    for i, p in enumerate(pts):
        a = pts[(i - 1) % n] if (closed or i > 0) else p
        b = pts[(i + 1) % n] if (closed or i < n - 1) else p
        t = (b - a)
        if t.length < 1e-9:
            t = Vector((0, 0, 1))
        t.normalize()
        if prev_n is None:
            ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
            nrm = t.cross(ref).normalized()
        else:
            nrm = (prev_n - t * prev_n.dot(t))
            if nrm.length < 1e-6:
                nrm = t.cross(Vector((0, 0, 1)))
            nrm.normalize()
        prev_n = nrm
        bi = t.cross(nrm)
        rings.append([bm.verts.new(p + (nrm * math.cos(2 * math.pi * k / segs) + bi * math.sin(2 * math.pi * k / segs)) * radii[i]) for k in range(segs)])
    pairs = list(zip(rings[:-1], rings[1:])) + ([(rings[-1], rings[0])] if closed else [])
    for r0, r1 in pairs:
        for k in range(segs):
            bm.faces.new((r0[k], r0[(k + 1) % segs], r1[(k + 1) % segs], r1[k]))
    if not closed:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    (coll or bpy.context.scene.collection).objects.link(ob)
    if material:
        me.materials.append(material)
    autosmooth(ob, 60)
    return ob
