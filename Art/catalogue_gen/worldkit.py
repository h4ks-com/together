"""Shared pieces for the China / Brazil / Russia collections (import after cat_kit):

    import cat_kit as K, worldkit as W
    W.slab(name, outline, origin, right, up, thick, mat)       a board cut to a 2-D outline
    W.prism(name, outline_xz, y0, y1, mat)                    an outline in x-z run along y (arches, cutters)
    W.arch(cx, w, z0, spring, rise)                           outline of an arched opening
    W.turned(a, b, pattern, name, mat)                        a turned post between two points
    W.glyphs(name, text, origin, right, up, height, mat, depth, font)   characters (Chinese too) as raised shapes
    W.cane(name, origin, right, up, w, h, strand, ground)     open-weave cane panel
    W.ring_of(name, centre, r, n, fn)                         call fn(i, angle, point) n times round a circle
    W.flower_flat(cx, cy, r, petal, centre)                   flat shapes for a painted flower (tk.flat list)
Everything works in the same scene and collection as cat_kit / tk (the 'item' collection).
"""
import bpy, bmesh, math
from mathutils import Vector
import tk

FONTS = {'kai': 'C:/Windows/Fonts/simkai.ttf', 'hei': 'C:/Windows/Fonts/simhei.ttf', 'serif': 'C:/Windows/Fonts/georgia.ttf',
         'sans': 'C:/Windows/Fonts/arial.ttf'}
_fonts = {}


def coll():
    return bpy.data.collections.get('item') or bpy.context.scene.collection


def _ob(name, bm, mat):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    coll().objects.link(ob)
    if mat:
        me.materials.append(mat)
    return ob


def slab(name, outline, origin, right, up, thick, mat, bev=0.003):
    """A board cut to a 2-D outline (points in the plane of right/up from origin), `thick` deep (away from the viewer
    when right x up points at the viewer), edges softly rounded."""
    origin, right, up = Vector(origin), Vector(right).normalized(), Vector(up).normalized()
    nrm = right.cross(up).normalized()
    bm = bmesh.new()
    vs = [bm.verts.new(origin + right * u + up * v) for u, v in outline]
    f = bm.faces.new(vs)
    r = bmesh.ops.extrude_face_region(bm, geom=[f])
    for v in [g for g in r['geom'] if isinstance(g, bmesh.types.BMVert)]:
        v.co -= nrm * thick
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    ob = _ob(name, bm, mat)
    if bev > 0:
        m = ob.modifiers.new('bev', 'BEVEL')
        m.width = bev
        m.segments = 2
        m.limit_method = 'ANGLE'
    return ob


def prism(name, outline, y0, y1, mat=None):
    bm = bmesh.new()
    vs = [bm.verts.new((u, y0, v)) for u, v in outline]
    f = bm.faces.new(vs)
    r = bmesh.ops.extrude_face_region(bm, geom=[f])
    for v in [g for g in r['geom'] if isinstance(g, bmesh.types.BMVert)]:
        v.co.y = y1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return _ob(name, bm, mat)


def arch(cx, w, z0, spring, rise, n=16):
    pts = [(cx - w / 2, z0), (cx + w / 2, z0)]
    for i in range(n + 1):
        a = math.pi * i / n
        pts.append((cx + math.cos(a) * w / 2, spring + math.sin(a) * rise))
    return pts


def turned(a, b, pattern, name, mat, segs=14):
    a, b = Vector(a), Vector(b)
    return tk.tube_path(name, [a.lerp(b, t) for t, r in pattern], [r for t, r in pattern], mat, coll(), segs=segs)


def glyphs(name, text, origin, right, up, height, mat, depth=0.002, font='kai', align='CENTER'):
    """Characters as raised shapes lying in the plane of right/up, standing `depth` towards the viewer, `height` tall
    (one character's em). Returns a mesh object."""
    path = FONTS.get(font, font)
    if path not in _fonts:
        _fonts[path] = bpy.data.fonts.load(path)
    cu = bpy.data.curves.new(name, 'FONT')
    cu.body = text
    cu.font = _fonts[path]
    cu.size = height
    cu.align_x = align
    cu.align_y = 'CENTER'
    cu.extrude = depth / 2
    cu.resolution_u = 3
    tmp = bpy.data.objects.new(name + '_txt', cu)
    coll().objects.link(tmp)
    dg = bpy.context.evaluated_depsgraph_get()
    dg.update()
    me = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg))
    bpy.data.objects.remove(tmp, do_unlink=True)
    bpy.data.curves.remove(cu)
    origin, right, up = Vector(origin), Vector(right).normalized(), Vector(up).normalized()
    nrm = right.cross(up).normalized()
    for v in me.vertices:
        p = v.co.copy()
        v.co = origin + right * p.x + up * p.y + nrm * (p.z + depth / 2)
    ob = bpy.data.objects.new(name, me)
    coll().objects.link(ob)
    me.materials.clear()
    if mat:
        me.materials.append(mat)
    return ob


def cane(name, origin, right, up, w, h, strand, ground, S=0.016, r=0.0017):
    """Open octagon cane weave (palhinha / rattan): strands across, up and both diagonals over a dark ground."""
    origin, right, up = Vector(origin), Vector(right).normalized(), Vector(up).normalized()
    nrm = right.cross(up).normalized()
    out = []
    bm = bmesh.new()
    q = [bm.verts.new(origin + right * (sx * w / 2) + up * (sy * h / 2) - nrm * 0.004) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    bm.faces.new(q)
    out.append(_ob(name + '_ground', bm, ground))

    def P(u, v, d=0.0):
        return origin + right * u + up * v + nrm * d
    nu, nv = max(1, int(w / S)), max(1, int(h / S))
    for i in range(nv + 1):
        v = -h / 2 + i * h / nv
        out.append(tk.rod(name + '_h', P(-w / 2, v, 0.0005), P(w / 2, v, 0.0005), r, strand, coll(), segs=4))
    for i in range(nu + 1):
        u = -w / 2 + i * w / nu
        out.append(tk.rod(name + '_v', P(u, -h / 2, 0.0015), P(u, h / 2, 0.0015), r, strand, coll(), segs=4))
    step = S * math.sqrt(2)
    for sgn in (1, -1):
        k = -w - h
        while k < w + h:
            pts = []
            for v in (-h / 2, h / 2):
                u = k + sgn * v
                if -w / 2 <= u <= w / 2:
                    pts.append((u, v))
            for u in (-w / 2, w / 2):
                v = (u - k) * sgn
                if -h / 2 <= v <= h / 2:
                    pts.append((u, v))
            pts = sorted(set((round(a, 5), round(b, 5)) for a, b in pts))
            if len(pts) >= 2 and (Vector(pts[0]) - Vector(pts[-1])).length > 0.01:
                d = 0.0025 if sgn > 0 else 0.003
                out.append(tk.rod(name + '_d', P(pts[0][0], pts[0][1], d), P(pts[-1][0], pts[-1][1], d), r * 0.9, strand, coll(), segs=4))
            k += step
    return out


def flower_flat(cx, cy, r, petal, centre, n=5, rot=0.0):
    """A painted flower as tk.flat shapes: n round petals and a centre."""
    out = []
    for k in range(n):
        a = rot + 2 * math.pi * k / n
        out.append(('disc', cx + math.cos(a) * r * 0.55, cy + math.sin(a) * r * 0.55, r * 0.48, r * 0.48, petal))
    out.append(('disc', cx, cy, r * 0.3, r * 0.3, centre))
    return out


def lathe(name, profile, pos, mat, segs=32, axis='z', resample=4):
    return tk.lathe(name, profile, pos, mat, coll(), segs=segs, axis=axis, resample=resample)


def bevbox(name, x0, y0, z0, x1, y1, z1, mat, bevel=0.004, segs=2):
    return tk.box(name, x0, y0, z0, x1, y1, z1, mat, coll(), bevel=bevel, segs=segs)


def tassel(name, top, length, mat, cord=None, n=14, r=0.012):
    """A silk tassel hanging from `top`: a knot, a bound neck and a skirt of threads."""
    top = Vector(top)
    out = [tk.blob(name + '_knot', tuple(top - Vector((0, 0, 0.012))), (r * 1.1, r * 1.1, r * 1.1), cord or mat, coll(), segs=10, rings=6)]
    out.append(tk.cyl(name + '_neck', top.x, top.y, top.z - 0.04, top.z - 0.022, r * 0.7, r * 0.75, cord or mat, coll(), segs=12))
    for k in range(n):
        a = 2 * math.pi * k / n
        a0 = top + Vector((math.cos(a) * r * 0.6, math.sin(a) * r * 0.6, -0.04))
        a1 = top + Vector((math.cos(a) * r * 1.3, math.sin(a) * r * 1.3, -0.04 - length))
        out.append(tk.rod(name + '_t', tuple(a0), tuple(a1), 0.0022, mat, coll(), segs=4))
    return out


def floor_anchor(name, mat, at=(0.0, 0.0)):
    """A speck (1 mm, lying on the floor) so a thing that hangs (a hammock from its hooks) keeps its true height: the
    kit stands every model on its lowest point."""
    import bmesh as _bm
    bm = _bm.new()
    x, y = at
    vs = [bm.verts.new((x, y, 0.0)), bm.verts.new((x + 0.001, y, 0.0)), bm.verts.new((x, y + 0.001, 0.0))]
    bm.faces.new(vs)
    return _ob(name, bm, mat)


def flat(name, origin, right, up, shapes, coll_=None, step=0.0003):
    """Like tk.flat (painted shapes on a plane, later ones over earlier ones), but a shape only rises above the shapes
    it actually overlaps: a border of a hundred rosettes stays a fraction of a millimetre deep instead of building up
    0.4 mm per shape."""
    origin, right, up = Vector(origin), Vector(right).normalized(), Vector(up).normalized()
    nrm = right.cross(up).normalized()
    boxes, layers = [], []
    for s in shapes:
        if s[0] == 'rect':
            _, cx, cy, w, h, m = s
            bb = (cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2)
        elif s[0] == 'ring':
            _, cx, cy, r, w = s[:5]
            bb = (cx - r - w / 2, cy - r - w / 2, cx + r + w / 2, cy + r + w / 2)
        else:
            _, cx, cy, rx, ry = s[:5]
            bb = (cx - rx, cy - ry, cx + rx, cy + ry)
        lay = 0
        for b, l in zip(boxes, layers):
            if bb[0] < b[2] and bb[2] > b[0] and bb[1] < b[3] and bb[3] > b[1]:
                lay = max(lay, l + 1)
        boxes.append(bb)
        layers.append(lay)
    bm = bmesh.new()
    mats = []
    for s, lay in zip(shapes, layers):
        off = nrm * (step * (lay + 1))
        m = s[5]
        if m not in mats:
            mats.append(m)
        mi = mats.index(m)
        if s[0] == 'rect':
            _, cx, cy, w, h, _m = s
            vs = [bm.verts.new(origin + right * (cx + dx * w / 2) + up * (cy + dy * h / 2) + off) for dx, dy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            f = bm.faces.new(vs)
            f.material_index = mi
        elif s[0] == 'ring':
            # an annulus: ('ring', cx, cy, radius, width, mat); a thin band never needs to rise above what it
            # surrounds; it is layered like the rest
            _, cx, cy, r, w, _m = s
            n = max(24, int(r * 400))
            ins, outs = [], []
            for k in range(n):
                a = 2 * math.pi * k / n
                d = right * math.cos(a) + up * math.sin(a)
                base = origin + right * cx + up * cy + off
                ins.append(bm.verts.new(base + d * (r - w / 2)))
                outs.append(bm.verts.new(base + d * (r + w / 2)))
            for k in range(n):
                f = bm.faces.new((ins[k], outs[k], outs[(k + 1) % n], ins[(k + 1) % n]))
                f.material_index = mi
        else:
            _, cx, cy, rx, ry, _m = s[:6]
            a0, a1 = (s[6], s[7]) if len(s) > 6 else (0, 360)
            n = 24
            cv = bm.verts.new(origin + right * cx + up * cy + off)
            ring = []
            for k in range(n + 1):
                a = math.radians(a0 + (a1 - a0) * k / n)
                ring.append(bm.verts.new(origin + right * (cx + rx * math.cos(a)) + up * (cy + ry * math.sin(a)) + off))
            for k in range(n):
                f = bm.faces.new((cv, ring[k], ring[k + 1]))
                f.material_index = mi
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    (coll_ or coll()).objects.link(ob)
    for m in mats:
        me.materials.append(m)
    return ob


def on_turned(name, r_at, centre, a, z, shapes, step=0.0003):
    """Painted shapes on a turned body (a vase): centred on the surface at angle a (radians, 0 = +x) and height z,
    lying in the tangent plane. r_at(z) gives the body's radius at a height (in the body's own heights)."""
    cx, cy, cz = centre
    r = r_at(z) + 0.0006
    p = (cx + math.cos(a) * r, cy + math.sin(a) * r, cz + z)
    right = (-math.sin(a), math.cos(a), 0)
    return flat(name, p, right, (0, 0, 1), shapes, step=step)


def radius_fn(profile):
    """r(z) from a lathe profile [(r, z), ...] (linear between its points)."""
    pts = sorted([(z, r) for r, z in profile])

    def f(z):
        if z <= pts[0][0]:
            return pts[0][1]
        for (z0, r0), (z1, r1) in zip(pts[:-1], pts[1:]):
            if z0 <= z <= z1:
                return r0 + (r1 - r0) * (z - z0) / max(1e-9, z1 - z0)
        return pts[-1][1]
    return f


def lattice(name, origin, right, up, w, h, cell, bar, mat, depth=0.012, frame=0.02):
    """A wooden lattice panel (Chinese window-grille style): a frame and a grid of bars with a smaller square set in
    each crossing. Plane right/up at origin (centre), `depth` thick."""
    origin, right, up = Vector(origin), Vector(right).normalized(), Vector(up).normalized()
    nrm = right.cross(up).normalized()
    out = []

    def bx(u0, v0, u1, v1):
        a = origin + right * u0 + up * v0
        b = origin + right * u1 + up * v1
        lo = Vector((min(a.x, b.x), min(a.y, b.y), min(a.z, b.z))) - (nrm * depth / 2 if True else 0)
        hi = Vector((max(a.x, b.x), max(a.y, b.y), max(a.z, b.z))) + nrm * depth / 2
        lo2 = Vector((min(lo.x, hi.x), min(lo.y, hi.y), min(lo.z, hi.z)))
        hi2 = Vector((max(lo.x, hi.x), max(lo.y, hi.y), max(lo.z, hi.z)))
        out.append(tk.box(name, lo2.x, lo2.y, lo2.z, hi2.x, hi2.y, hi2.z, mat, coll()))
    # frame
    bx(-w / 2, -h / 2, w / 2, -h / 2 + frame)
    bx(-w / 2, h / 2 - frame, w / 2, h / 2)
    bx(-w / 2, -h / 2, -w / 2 + frame, h / 2)
    bx(w / 2 - frame, -h / 2, w / 2, h / 2)
    nu, nv = max(1, int((w - 2 * frame) / cell)), max(1, int((h - 2 * frame) / cell))
    for i in range(1, nu):
        u = -w / 2 + frame + i * (w - 2 * frame) / nu
        bx(u - bar / 2, -h / 2 + frame, u + bar / 2, h / 2 - frame)
    for j in range(1, nv):
        v = -h / 2 + frame + j * (h - 2 * frame) / nv
        bx(-w / 2 + frame, v - bar / 2, w / 2 - frame, v + bar / 2)
    return out
