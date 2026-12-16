"""Building kit for the island city: facade parts in five styles (old, deco, canal, port, tall), assembled in the game.

Wall parts are exactly 3.00 m wide (x -1.5..1.5), wall face at y = 0, things stand out to -y (balconies to -1.3 at most),
openings recessed into +y with real reveals; no back. Ground parts 4.00 m high, upper ones 3.20 m. Corners stand at the
origin and cover where two walls meet (faces towards -y and -x, at most 0.35 m along each wall). Tops: 3 m of cornice /
parapet / eaves, foot at z = 0. Roofs: things standing on a roof. Every wall, corner and top also has '<id>_far' (<= 60 tris).
Materials: city_wall, city_trim (near white: the game tints them per building), city_glass, city_accent, and a few shared.
build(id) models one id into the current scene (cat_kit.start has emptied it); cat_kit.finish() exports it.
"""
import bpy, bmesh, math
from mathutils import Vector
import cat_kit as K

tk = K.tk
W = 1.5
HG, HU = 4.0, 3.2

MATS = {'city_wall': '#F3EEE7', 'city_trim': '#FCFAF6', 'city_glass': '#8DB4CC', 'city_accent': '#E8897C',
        'wood_city': '#9C6E52', 'paint_city_shutter': '#7DB39A', 'paint_city_door': '#4F8C93', 'metal_city': '#454B57',
        'ceramic_city_roof': '#D0806A', 'stone_city': '#DDD2C0', 'plant_city_leaf': '#6BA862',
        'plant_city_flower': '#F193B3', 'plant_city_flower2': '#F7D56E'}


def M(name):
    return tk.mat(name, MATS[name], rough=0.25 if name == 'city_glass' else 0.9, paint=0.0 if name == 'city_glass' else 0.05)


# ---------------------------------------------------------------- mesh helpers (each makes one object, one material)

def _ob(bm, mat, name='p'):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(M(mat))
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def poly(pts, mat, face=(0, -1, 0)):
    """One flat face through 3D points, turned to face `face`."""
    bm = bmesh.new()
    f = bm.faces.new([bm.verts.new(p) for p in pts])
    bm.normal_update()
    if f.normal.dot(Vector(face)) < 0:
        f.normal_flip()
    return _ob(bm, mat)


def panel(x0, x1, z0, z1, mat, y=-0.02):
    return poly([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], mat)


def prism(outline, a0, a1, mat, axis='y'):
    """A closed outline extruded: axis 'y' outline in (x, z); 'z' outline in (x, y); 'x' outline in (y, z)."""
    bm = bmesh.new()
    P = {'y': lambda u, v, a: (u, a, v), 'z': lambda u, v, a: (u, v, a), 'x': lambda u, v, a: (a, u, v)}[axis]
    lo = [bm.verts.new(P(u, v, a0)) for u, v in outline]
    hi = [bm.verts.new(P(u, v, a1)) for u, v in outline]
    n = len(outline)
    bm.faces.new(lo)
    bm.faces.new(hi[::-1])
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return _ob(bm, mat)


def box(x0, y0, z0, x1, y1, z1, mat, bev=0.0):
    if bev > 0:
        return tk.box('b', x0, y0, z0, x1, y1, z1, material=M(mat), bevel=bev, segs=1)
    return prism([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], z0, z1, mat, 'z')


def rod(a, b, r, mat, segs=6):
    return tk.rod('r', a, b, r, material=M(mat), segs=segs)


def cyl(x, y, z0, z1, r0, r1, mat, segs=10):
    return tk.cyl('c', x, y, z0, z1, r0, r1, material=M(mat), segs=segs)


def lump(c, r, mat, sub=0):
    """A low ball (leaves, flowers): an icosahedron squashed a little."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    rx, ry, rz = (r, r, r * 0.8) if isinstance(r, (int, float)) else r
    for v in bm.verts:
        v.co = Vector((c[0] + v.co.x * rx, c[1] + v.co.y * ry, c[2] + v.co.z * rz))
    return _ob(bm, mat)


def sweep(path, prof, mat, closed=False, y0=0.0, caps=True):
    """A moulding: closed profile [(u, d)] swept along a path of (x, z) points on the wall plane y = y0.
    u = across, to the right of the direction of travel (outwards for a path round an opening, anticlockwise as seen
    from the front); d = out from the wall (towards -y). Mitred at the corners."""
    pts = [Vector(p) for p in path]
    n = len(pts)
    rings = []
    bm = bmesh.new()
    for i in range(n):
        p = pts[i]
        if closed or 0 < i < n - 1:
            t1 = (p - pts[i - 1]).normalized()
            t2 = (pts[(i + 1) % n] - p).normalized()
            n1, n2 = Vector((t1.y, -t1.x)), Vector((t2.y, -t2.x))
            m = (n1 + n2)
            m = m.normalized() if m.length > 1e-6 else n1
            s = 1.0 / max(0.25, m.dot(n1))
        else:
            t = (pts[1] - p).normalized() if i == 0 else (p - pts[i - 1]).normalized()
            m, s = Vector((t.y, -t.x)), 1.0
        rings.append([bm.verts.new((p.x + m.x * u * s, y0 - d, p.y + m.y * u * s)) for u, d in prof])
    k = len(prof)
    for i in range(n if closed else n - 1):
        a, b = rings[i], rings[(i + 1) % n]
        for j in range(k):
            jj = (j + 1) % k
            bm.faces.new((a[j], a[jj], b[jj], b[j]))
    if caps and not closed:
        bm.faces.new(rings[0])
        bm.faces.new(rings[-1][::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return _ob(bm, mat)


def hrun(x0, x1, z, prof, mat, caps=False, y0=0.0):
    """A horizontal moulding along x at height z; profile (up, out)."""
    return sweep([(x1, z), (x0, z)], prof, mat, y0=y0, caps=caps)


def rings_sweep(rings, mat, caps=True):
    """Faces between given rings of 3D points (same count each)."""
    bm = bmesh.new()
    rs = [[bm.verts.new(p) for p in r] for r in rings]
    k = len(rings[0])
    for a, b in zip(rs, rs[1:]):
        for j in range(k):
            jj = (j + 1) % k
            bm.faces.new((a[j], a[jj], b[jj], b[j]))
    if caps:
        bm.faces.new(rs[0])
        bm.faces.new(rs[-1][::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return _ob(bm, mat)


def corner_run(prof, z, mat, caps=True):
    """A horizontal moulding turned round the outside corner at the origin: profile (up, out) runs along the front
    (y = 0 face) from x = 0 to the mitre, and along the side (x = 0 face) back to y = 0."""
    r1 = [(0.0, -d, z + u) for u, d in prof]
    r2 = [(-d, -d, z + u) for u, d in prof]
    r3 = [(-d, 0.0, z + u) for u, d in prof]
    return rings_sweep([r1, r2, r3], mat, caps)


def mirror_x(ob):
    """A copy mirrored about x = 0 (normals kept outward)."""
    me = ob.data.copy()
    for v in me.vertices:
        v.co.x = -v.co.x
    me.flip_normals()
    o2 = bpy.data.objects.new('m', me)
    bpy.context.scene.collection.objects.link(o2)
    return o2


def turn_corner(ob):
    """A copy of something on the front face (y <= 0) turned onto the side face (x <= 0) at the corner: (x, y) -> (y, x)."""
    me = ob.data.copy()
    for v in me.vertices:
        v.co.x, v.co.y = v.co.y, v.co.x
    me.flip_normals()
    o2 = bpy.data.objects.new('t', me)
    bpy.context.scene.collection.objects.link(o2)
    return o2


# ---------------------------------------------------------------- openings in the wall

def op(x0, x1, z0, z1, rise=0.0, d=0.2):
    """An opening: x0..x1, sill z0 to the top (apex) z1; rise = height of the arched head (0 square); d = recess."""
    return dict(x0=x0, x1=x1, z0=z0, z1=z1, rise=rise, d=d)


def arcpts(o, n=None):
    x0, x1, z1, r = o['x0'], o['x1'], o['z1'], o['rise']
    hw, xc, zs = (x1 - x0) / 2, (x0 + x1) / 2, z1 - r
    R = (hw * hw + r * r) / (2 * r)
    cz = z1 - R
    a = math.atan2(zs - cz, hw)
    if n is None:
        n = max(3, int(round(9 * (math.pi - 2 * a) / math.pi)))
    return [(xc + R * math.cos(a + (math.pi - 2 * a) * i / n), cz + R * math.sin(a + (math.pi - 2 * a) * i / n)) for i in range(n + 1)]


def outline(o, n=None):
    """Anticlockwise (seen from the front) outline of the opening, (x, z)."""
    if o['rise'] <= 1e-6:
        return [(o['x0'], o['z0']), (o['x1'], o['z0']), (o['x1'], o['z1']), (o['x0'], o['z1'])]
    return [(o['x0'], o['z0'])] + [(o['x1'], o['z0'])] + arcpts(o, n)


def head_path(o, n=None):
    """Open path up the right side, over the head and down the left (for surrounds of doors)."""
    ol = outline(o, n)
    return ol[1:] + [ol[0]]


def top_at(o, x):
    """Height of the opening's head at x."""
    if o['rise'] <= 1e-6:
        return o['z1']
    hw, xc, r = (o['x1'] - o['x0']) / 2, (o['x0'] + o['x1']) / 2, o['rise']
    R = (hw * hw + r * r) / (2 * r)
    return o['z1'] - R + math.sqrt(max(0.0, R * R - (x - xc) ** 2))


def objs():
    return set(bpy.context.scene.objects)


def shift_new(before, dx=0.0, dy=0.0, dz=0.0):
    """Move everything made since `before` (a set from objs())."""
    for o in objs() - before:
        if o.type == 'MESH':
            for v in o.data.vertices:
                v.co.x += dx
                v.co.y += dy
                v.co.z += dz


def shell(h, ops, reveal=True, hw=W):
    """The wall face (city_wall) 2 hw wide and h high with the openings cut, and their reveals going back to each
    opening's depth. Faces -y; no back."""
    bm = bmesh.new()
    cache = {}

    def V(x, z, y=0.0):
        k = (round(x, 4), round(y, 4), round(z, 4))
        if k not in cache:
            cache[k] = bm.verts.new((x, y, z))
        return cache[k]

    def face(vs, want):
        vs2 = []
        for v in vs:
            if not vs2 or vs2[-1] is not v:
                vs2.append(v)
        if vs2[0] is vs2[-1]:
            vs2.pop()
        if len(vs2) < 3:
            return
        f = bm.faces.new(vs2)
        f.normal_update()
        if f.normal.dot(want) < 0:
            f.normal_flip()

    xs = sorted({-hw, hw} | {o['x0'] for o in ops} | {o['x1'] for o in ops})
    zs = sorted({0.0, h} | {o['z0'] for o in ops} | {o['z1'] for o in ops} | {o['z1'] - o['rise'] for o in ops})
    front = Vector((0, -1, 0))
    for i in range(len(xs) - 1):
        for j in range(len(zs) - 1):
            cx, cz = (xs[i] + xs[i + 1]) / 2, (zs[j] + zs[j + 1]) / 2
            if any(o['x0'] < cx < o['x1'] and o['z0'] < cz < o['z1'] for o in ops):
                continue
            face([V(xs[i], zs[j]), V(xs[i + 1], zs[j]), V(xs[i + 1], zs[j + 1]), V(xs[i], zs[j + 1])], front)
    for o in ops:
        if o['rise'] > 1e-6:
            ap = arcpts(o)
            for (ax, az), (bx, bz) in zip(ap, ap[1:]):
                face([V(ax, az), V(bx, bz), V(bx, o['z1']), V(ax, o['z1'])], front)
        if reveal:
            ol = outline(o)
            c = Vector((sum(p[0] for p in ol) / len(ol), 0, sum(p[1] for p in ol) / len(ol)))
            for (ax, az), (bx, bz) in zip(ol, ol[1:] + ol[:1]):
                mid = Vector(((ax + bx) / 2, 0, (az + bz) / 2))
                face([V(ax, az), V(bx, bz), V(bx, bz, o['d']), V(ax, az, o['d'])], c - mid)
    return _ob(bm, 'city_wall', 'shell')


def glass(o, y=None, mat='city_glass'):
    y = o['d'] if y is None else y
    return poly([(x, y, z) for x, z in outline(o)], mat)


def frame(o, w=0.06, dep=0.05, mat='city_trim'):
    """Window frame round the back of the reveal."""
    return sweep(outline(o), [(0, 0), (0, dep), (-w, dep), (-w, 0)], mat, closed=True, y0=o['d'])


def bars(o, xs=(), zs=(), w=0.035, dep=0.035, mat='city_trim', y=None):
    """Glazing bars (or mullions) inside the opening at the frame: vertical at xs, horizontal at zs."""
    y = o['d'] - 0.002 if y is None else y
    out = []
    for x in xs:
        out.append(box(x - w / 2, y - dep, o['z0'], x + w / 2, y, top_at(o, x), mat))
    for z in zs:
        out.append(box(o['x0'], y - dep, z - w / 2, o['x1'], y, z + w / 2, mat))
    return out


def surround(o, w, dep, mat='city_trim', closed=True, prof=None, n=None):
    """A band round the opening on the wall face (architrave)."""
    prof = prof or [(0, 0), (0, dep), (w * 0.85, dep), (w, dep * 0.5), (w, 0)]
    if closed:
        return sweep(outline(o, n), prof, mat, closed=True)
    return sweep(head_path(o, n), prof, mat, caps=True)


def louvres(x0, x1, z0, z1, y0, mat, n=None, frame_w=0.05):
    """A louvred shutter leaf lying on the wall (front at y0 - 0.045): stiles, rails and sloping slats."""
    out = [box(x0, y0 - 0.045, z0, x0 + frame_w, y0, z1, mat), box(x1 - frame_w, y0 - 0.045, z0, x1, y0, z1, mat),
           box(x0 + frame_w, y0 - 0.045, z0, x1 - frame_w, y0, z0 + frame_w * 1.6, mat),
           box(x0 + frame_w, y0 - 0.045, z1 - frame_w * 1.6, x1 - frame_w, y0, z1, mat)]
    a, b = z0 + frame_w * 1.6, z1 - frame_w * 1.6
    n = n or max(4, int((b - a) / 0.085))
    step = (b - a) / n
    ol = [(y0 - 0.005, a)]
    for i in range(n):
        z = a + i * step
        ol += [(y0 - 0.04, z + step * 0.15), (y0 - 0.04, z + step * 0.55), (y0 - 0.005, z + step)]
    ol += [(y0, b), (y0, a)]
    out.append(prism([(y, z) for y, z in ol], x0 + frame_w, x1 - frame_w, mat, 'x'))
    return out


def flowers(x0, x1, z, y, n=4):
    """Leaves and blooms spilling from a box top at height z, centre line y."""
    out = []
    step = (x1 - x0) / n
    for i in range(n):
        cx = x0 + step * (i + 0.5)
        out.append(lump((cx, y, z + 0.06), (step * 0.62, 0.13, 0.12), 'plant_city_leaf'))
        out.append(lump((cx + step * 0.2, y - 0.07, z + 0.15), 0.05, 'plant_city_flower' if i % 2 == 0 else 'plant_city_flower2'))
        out.append(lump((cx - step * 0.22, y - 0.03, z + 0.17), 0.045, 'plant_city_flower2' if i % 2 == 0 else 'plant_city_flower'))
    return out


def awning(x0, x1, ztop, out, drop, n=8, scallop=True):
    """A striped shop awning: from the wall at ztop sloping out to y = -out, `drop` lower; stripes city_accent and
    city_trim; a scalloped valance hangs from the front edge; two iron arms."""
    res = []
    zf = ztop - drop
    sw = (x1 - x0) / n
    for i in range(n):
        a, b = x0 + i * sw, x0 + (i + 1) * sw
        m = 'city_accent' if i % 2 == 0 else 'city_trim'
        res.append(prism([(0.0, ztop), (-out, zf), (-out, zf - 0.025), (0.0, ztop - 0.025)], a, b, m, 'x'))
        # valance: a flap with a rounded lower edge
        ol = [(a, zf), (b, zf), (b, zf - 0.16)]
        if scallop:
            for k in range(1, 4):
                t = k / 4
                ol.append((b - sw * t, zf - 0.16 - 0.06 * math.sin(math.pi * t)))
        ol.append((a, zf - 0.16))
        res.append(prism(ol, -out - 0.012, -out + 0.004, m, 'y'))
    for x in (x0 + 0.12, x1 - 0.12):
        res.append(rod((x, -0.02, zf - 0.55), (x, -out + 0.06, zf + 0.02), 0.014, 'metal_city'))
        res.append(cyl(x, -0.02, zf - 0.6, zf - 0.5, 0.03, 0.03, 'metal_city', 6))
    return res


def railing(pts, z0, z1, mat='metal_city', gap=0.13, r=0.011, top=0.025):
    """Iron railing along a polyline of (x, y) points at floor z0: balusters, bottom bar, flat top rail."""
    out = []
    for (ax, ay), (bx, by) in zip(pts, pts[1:]):
        L = math.hypot(bx - ax, by - ay)
        k = max(1, int(round(L / gap)))
        for i in range(k + 1) if (ax, ay) == pts[0] else range(1, k + 1):
            t = i / k
            x, y = ax + (bx - ax) * t, ay + (by - ay) * t
            out.append(rod((x, y, z0), (x, y, z1), r, mat, 5))
        out.append(rod((ax, ay, z0 + 0.1), (bx, by, z0 + 0.1), r * 1.2, mat, 5))
        out.append(rod((ax, ay, z1), (bx, by, z1), top, mat, 6))
    return out


def plant_pot(x, y, z=0.0, h=0.35, r=0.16):
    return [tk.lathe('pot', [(0.0, 0.0), (r * 0.7, 0.0), (r * 0.8, h * 0.1), (r, h * 0.85), (r * 1.1, h * 0.9), (r * 1.1, h), (r * 0.9, h)],
                     (x, y, z), material=M('ceramic_city_roof'), segs=8, resample=0),
            lump((x, y, z + h + 0.05), (r * 1.2, r * 1.2, r), 'plant_city_leaf'),
            lump((x + r * 0.4, y - r * 0.5, z + h + 0.14), 0.05, 'plant_city_flower')]


def lantern(x, y, z):
    """A wall lantern on a bracket, its back on the wall at (x, 0), lamp centre at y, z."""
    return [rod((x, 0.0, z + 0.25), (x, y, z + 0.25), 0.015, 'metal_city', 5),
            rod((x, 0.0, z), (x, y * 0.6, z + 0.25), 0.01, 'metal_city', 4),
            tk.lathe('lamp', [(0.0, -0.18), (0.05, -0.18), (0.09, -0.12), (0.1, 0.06), (0.12, 0.08), (0.03, 0.18), (0.0, 0.22)],
                     (x, y, z + 0.0), material=M('metal_city'), segs=6, resample=0)]


# ---------------------------------------------------------------- far versions (<= 60 triangles)

def far_wall(h, items):
    """Plain wall quad and flat panels: items = [(x0, x1, z0, z1, mat, y)] or boxes (x0, y0, z0, x1, y1, z1, mat)."""
    panel(-W, W, 0, h, 'city_wall', 0.0)
    for it in items:
        if len(it) == 6:
            panel(*it)
        else:
            far_box(*it)


def far_box(x0, y0, z0, x1, y1, z1, mat):
    """Box with no back (y1 is the wall side): 10 triangles."""
    bm = bmesh.new()
    v = [bm.verts.new(p) for p in [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1),
                                    (x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)]]
    for q in ((0, 1, 2, 3), (3, 2, 6, 7), (0, 4, 5, 1), (0, 3, 7, 4), (1, 5, 6, 2)):
        bm.faces.new([v[i] for i in q])
    c = Vector(((x0 + x1) / 2, y1 + 1.0, (z0 + z1) / 2))
    for f in bm.faces:
        f.normal_update()
        if f.normal.dot(f.calc_center_median() - c) < 0:
            f.normal_flip()
    return _ob(bm, mat)


def far_run(prof, mat, z=0.0):
    """A moulding 3 m long, open ends (neighbours close them)."""
    return hrun(-W, W, z, prof, mat)


def far_corner(h, t, a, mat='city_trim'):
    prism([(-t, -t), (a, -t), (a, 0), (0, 0), (0, a), (-t, a)], 0, h, mat, 'z')


# ---------------------------------------------------------------- the style registry

STYLES = {}


def style(name):
    def deco(cls):
        STYLES[name] = cls()
        return cls
    return deco


def build(iid):
    """Models city_<style>_<part>[_far]."""
    _, st, part = iid.split('_', 2)
    far = part.endswith('_far')
    if far:
        part = part[:-4]
    K.centre(0, 0)                 # keep the origin where the part says (wall centre, corner point)
    getattr(STYLES[st], part)(far)


# ================================================================ OLD TOWN: plaster, shutters, timber, flower boxes, arched doors

PLINTH = [(0, 0), (0, 0.045), (0.4, 0.045), (0.45, 0.02), (0.45, 0)]


@style('old')
class Old:
    def bands(self, h, ground, gaps=()):
        """Ground floors stand on a stone plinth; every floor has a plaster band at its top."""
        if ground:
            xs = [-W] + [g for ab in gaps for g in ab] + [W]
            for a, b in zip(xs[::2], xs[1::2]):
                if b - a > 0.01:
                    hrun(a, b, 0.0, PLINTH, 'stone_city', caps=bool(gaps))
        hrun(-W, W, h - 0.2, [(0, 0), (0, 0.03), (0.06, 0.05), (0.14, 0.05), (0.2, 0.035), (0.2, 0)], 'city_trim')

    def window(self, o, shutters=True, box_=True, hood=True, sw=None):
        frame(o)
        glass(o)
        xc = (o['x0'] + o['x1']) / 2
        bars(o, xs=[xc], zs=[o['z0'] + (o['z1'] - o['rise'] - o['z0']) * 0.62])
        bars(o, zs=[o['z0'] + (o['z1'] - o['rise'] - o['z0']) * 0.31], w=0.025, dep=0.025)
        surround(o, 0.14, 0.03)
        box(o['x0'] - 0.16, -0.1, o['z0'] - 0.08, o['x1'] + 0.16, 0.0, o['z0'] + 0.0, 'city_trim', bev=0.015)
        if hood:
            hrun(o['x0'] - 0.2, o['x1'] + 0.2, o['z1'] + 0.17, [(0, 0), (0, 0.05), (0.06, 0.09), (0.1, 0.09), (0.12, 0.0)], 'city_trim', caps=True)
        if shutters:
            sw = sw or (o['x1'] - o['x0']) / 2
            louvres(o['x0'] - 0.16 - sw, o['x0'] - 0.16, o['z0'], o['z1'] - o['rise'], -0.012, 'paint_city_shutter')
            louvres(o['x1'] + 0.16, o['x1'] + 0.16 + sw, o['z0'], o['z1'] - o['rise'], -0.012, 'paint_city_shutter')
        if box_:
            box(o['x0'] - 0.05, -0.32, o['z0'] - 0.3, o['x1'] + 0.05, -0.1, o['z0'] - 0.08, 'wood_city', bev=0.015)
            flowers(o['x0'] - 0.02, o['x1'] + 0.02, o['z0'] - 0.1, -0.21)

    def far_window(self, o, shutters=True, sw=None, box_=True):
        r = [(o['x0'] - 0.1, o['x1'] + 0.1, o['z0'] - 0.05, o['z1'] + 0.1, 'city_trim', -0.015),
             (o['x0'], o['x1'], o['z0'], o['z1'], 'city_glass', -0.025)]
        if shutters:
            sw = sw or (o['x1'] - o['x0']) / 2
            r += [(o['x0'] - 0.16 - sw, o['x0'] - 0.16, o['z0'], o['z1'], 'paint_city_shutter', -0.03),
                  (o['x1'] + 0.16, o['x1'] + 0.16 + sw, o['z0'], o['z1'], 'paint_city_shutter', -0.03)]
        if box_:
            r.append((o['x0'] - 0.05, -0.32, o['z0'] - 0.3, o['x1'] + 0.05, 0.0, o['z0'] + 0.08, 'plant_city_leaf'))
        else:
            r.append((o['x0'] - 0.16, -0.1, o['z0'] - 0.08, o['x1'] + 0.16, 0.0, o['z0'], 'city_trim'))
        return r

    # -- walls
    def u_window(self, far):
        o = op(-0.48, 0.48, 0.9, 2.5, 0.0, 0.18)
        if far:
            return far_wall(HU, self.far_window(o) + [(-W, -0.05, HU - 0.2, W, 0.0, HU, 'city_trim')])
        shell(HU, [o])
        self.bands(HU, False)
        self.window(o)

    def u_window2(self, far):
        a = op(-1.12, -0.36, 0.9, 2.45, 0.12, 0.18)
        b = op(0.36, 1.12, 0.9, 2.45, 0.12, 0.18)
        if far:
            return far_wall(HU, [(a['x0'] - 0.1, a['x1'] + 0.1, 0.85, 2.55, 'city_trim', -0.015),
                                 (a['x0'], a['x1'], 0.9, 2.45, 'paint_city_shutter', -0.025),
                                 (b['x0'] - 0.1, b['x1'] + 0.1, 0.85, 2.55, 'city_trim', -0.015),
                                 (b['x0'], b['x1'], 0.9, 2.45, 'city_glass', -0.025),
                                 (b['x0'], -0.2, 0.85, b['x1'], 0.0, 1.8, 'metal_city'),
                                 (-W, -0.05, HU - 0.2, W, 0.0, HU, 'city_trim')])
        shell(HU, [a, b])
        self.bands(HU, False)
        for o in (a, b):
            surround(o, 0.13, 0.03)
            box(o['x0'] - 0.14, -0.09, o['z0'] - 0.07, o['x1'] + 0.14, 0.0, o['z0'], 'city_trim', bev=0.012)
            box((o['x0'] + o['x1']) / 2 - 0.07, -0.06, o['z1'] - 0.06, (o['x0'] + o['x1']) / 2 + 0.07, 0.0, o['z1'] + 0.16, 'city_trim', bev=0.01)
        # the left one is shut: its louvred shutters closed inside the reveal
        xc = (a['x0'] + a['x1']) / 2
        louvres(a['x0'], xc, a['z0'], a['z1'] - a['rise'], a['d'] - 0.01, 'paint_city_shutter', n=10)
        louvres(xc, a['x1'], a['z0'], a['z1'] - a['rise'], a['d'] - 0.01, 'paint_city_shutter', n=10)
        sweep([(x, z) for x, z in arcpts(a)], [(0, 0), (0, 0.045), (-0.06, 0.045), (-0.06, 0)], 'paint_city_shutter', y0=a['d'] - 0.01)
        poly([(x, a['d'], z) for x, z in arcpts(a)], 'paint_city_shutter')
        # the right one open, glazed, with a little iron balconette
        frame(b)
        glass(b)
        bars(b, xs=[(b['x0'] + b['x1']) / 2], zs=[1.55, 2.0])
        railing([(b['x0'] - 0.05, -0.02), (b['x0'] - 0.05, -0.2), (b['x1'] + 0.05, -0.2), (b['x1'] + 0.05, -0.02)], 0.86, 1.8, gap=0.12)
        box(b['x0'] - 0.1, -0.24, 0.82, b['x1'] + 0.1, 0.0, 0.86, 'metal_city')

    def u_balcony(self, far):
        o = op(-0.6, 0.6, 0.16, 2.6, 0.0, 0.2)
        if far:
            return far_wall(HU, [(-0.74, 0.74, 0.16, 2.74, 'city_trim', -0.015), (-0.6, 0.6, 0.16, 2.6, 'city_glass', -0.025),
                                 (-1.36, -0.76, 0.16, 2.6, 'paint_city_shutter', -0.03), (0.76, 1.36, 0.16, 2.6, 'paint_city_shutter', -0.03),
                                 (-1.1, -0.95, 0.0, 1.1, 0.0, 0.16, 'stone_city'),
                                 (-1.1, -0.95, 0.16, 1.1, -0.9, 1.1, 'metal_city'),
                                 (-W, -0.05, HU - 0.2, W, 0.0, HU, 'city_trim')])
        shell(HU, [o])
        self.bands(HU, False)
        frame(o)
        glass(o)
        bars(o, xs=[0.0], w=0.07)
        bars(o, xs=[-0.3, 0.3], zs=[0.95, 1.55, 2.15], w=0.028, dep=0.028)
        bars(o, zs=[0.5], w=0.3, dep=0.04, mat='paint_city_shutter')
        surround(o, 0.14, 0.03, closed=False)
        hrun(-0.8, 0.8, o['z1'] + 0.16, [(0, 0), (0, 0.05), (0.06, 0.09), (0.1, 0.09), (0.12, 0.0)], 'city_trim', caps=True)
        louvres(-1.36, -0.76, 0.16, 2.6, -0.012, 'paint_city_shutter')
        louvres(0.76, 1.36, 0.16, 2.6, -0.012, 'paint_city_shutter')
        # the slab with a rounded nosing, iron railing, pots
        box(-1.1, -0.95, 0.0, 1.1, 0.0, 0.16, 'stone_city', bev=0.03)
        railing([(-1.05, 0.0), (-1.05, -0.9), (1.05, -0.9), (1.05, 0.0)], 0.16, 1.1, gap=0.14)
        plant_pot(-0.82, -0.62, 0.16)
        plant_pot(0.82, -0.62, 0.16, 0.3, 0.14)

    def g_window(self, far):
        o = op(-0.55, 0.55, 1.05, 2.85, 0.0, 0.2)
        if far:
            return far_wall(HG, self.far_window(o, sw=0.52, box_=False) + [(-W, -0.045, 0, W, 0, 0.45, 'stone_city'),
                                                                            (-W, -0.05, HG - 0.2, W, 0.0, HG, 'city_trim')])
        shell(HG, [o])
        self.bands(HG, True)
        self.window(o, box_=False, sw=0.52)
        # an iron grille in the reveal
        for i in range(5):
            x = o['x0'] + (o['x1'] - o['x0']) * (i + 0.5) / 5
            rod((x, 0.06, o['z0']), (x, 0.06, o['z1']), 0.012, 'metal_city', 5)
        for z in (1.6, 2.3):
            rod((o['x0'], 0.06, z), (o['x1'], 0.06, z), 0.012, 'metal_city', 5)

    def g_door(self, far):
        o = op(-0.68, 0.68, 0.0, 3.0, 0.68, 0.25)
        if far:
            return far_wall(HG, [(-0.92, 0.92, 0.0, 3.2, 'stone_city', -0.02), (-0.68, 0.68, 0.0, 2.85, 'paint_city_door', -0.03),
                                 (-0.9, -0.35, 0.0, 0.9, 0.0, 0.15, 'stone_city'),
                                 (-W, -0.045, 0, -0.92, 0, 0.45, 'stone_city'), (0.92, -0.045, 0, W, 0, 0.45, 'stone_city'),
                                 (-W, -0.05, HG - 0.2, W, 0.0, HG, 'city_trim')])
        shell(HG, [o])
        self.bands(HG, True, gaps=[(-0.92, 0.92)])
        surround(o, 0.24, 0.05, 'stone_city', closed=False, prof=[(0, 0), (0, 0.05), (0.2, 0.05), (0.24, 0.02), (0.24, 0)])
        box(-0.1, -0.08, 2.86, 0.1, 0.0, 3.3, 'stone_city', bev=0.015)      # keystone
        # the door: two planked leaves under the arch, studded straps, ring knocker, a step
        d = o['d']
        prism(outline(o, 10), d - 0.06, d, 'paint_city_door', 'y')
        for x in (-0.45, -0.22, 0.22, 0.45):
            box(x - 0.012, d - 0.075, 0.05, x + 0.012, d - 0.06, top_at(o, x) - 0.06, 'paint_city_door')
        box(-0.02, d - 0.085, 0.0, 0.02, d - 0.06, 3.0, 'paint_city_door')
        sweep(outline(o, 10), [(0, 0), (0, 0.03), (-0.08, 0.03), (-0.08, 0)], 'paint_city_door', closed=True, y0=d - 0.06)
        for z in (0.45, 1.6):
            box(-0.66, d - 0.08, z, -0.1, d - 0.06, z + 0.06, 'metal_city')
            box(0.1, d - 0.08, z, 0.66, d - 0.06, z + 0.06, 'metal_city')
        tk.arc('ring', (-0.12, d - 0.1, 1.15), 0.06, 0, 360, 0.008, material=M('metal_city'), steps=8, segs=4)
        tk.arc('ring', (0.12, d - 0.1, 1.15), 0.06, 0, 360, 0.008, material=M('metal_city'), steps=8, segs=4)
        box(-0.9, -0.35, 0.0, 0.9, 0.0, 0.15, 'stone_city', bev=0.02)
        poly([(-0.68, 0.0, 0.15), (0.68, 0.0, 0.15), (0.68, d - 0.06, 0.15), (-0.68, d - 0.06, 0.15)], 'stone_city', (0, 0, 1))
        lantern(1.15, -0.28, 2.3)

    def g_shop(self, far):
        o = op(-1.25, 1.25, 0.0, 2.85, 0.0, 0.22)
        if far:
            return far_wall(HG, [(-1.25, 1.25, 0.0, 2.85, 'city_glass', -0.025), (-1.25, -0.04, 0.0, 0.25, 0.0, 0.6, 'wood_city'),
                                 (-1.32, -0.08, 3.0, 1.32, 0.0, 3.55, 'city_accent'),
                                 (-1.3, -1.0, 2.25, 1.3, 0.0, 2.95, 'city_accent'),
                                 (-W, -0.05, HG - 0.2, W, 0.0, HG, 'city_trim')])
        shell(HG, [o])
        self.bands(HG, True, gaps=[(-1.25, 1.25)])
        d = o['d']
        # shopfront: timber stallriser and frames, the door at the right, a transom light over all
        sweep(outline(o), [(0, 0), (0, 0.06), (-0.09, 0.06), (-0.09, 0)], 'wood_city', closed=True, y0=d)
        box(-1.25, d - 0.08, 0.0, 0.3, d, 0.6, 'wood_city', bev=0.015)
        box(-1.18, d - 0.1, 0.08, -0.5, d - 0.08, 0.52, 'wood_city', bev=0.01)
        box(-0.42, d - 0.1, 0.08, 0.24, d - 0.08, 0.52, 'wood_city', bev=0.01)
        box(-1.25, d - 0.08, 0.6, 0.3, d - 0.02, 0.66, 'wood_city')
        box(0.3, d - 0.08, 0.0, 0.4, d, 2.85, 'wood_city')
        box(-1.25, d - 0.08, 2.3, 1.25, d, 2.38, 'wood_city')
        bars(o, xs=[-0.48], w=0.05, dep=0.06, mat='wood_city')
        glass(o)
        # the door: lower panel, glazed upper
        box(0.4, d - 0.1, 0.0, 1.16, d - 0.03, 0.9, 'paint_city_door', bev=0.012)
        sweep([(0.4, 0.9), (1.16, 0.9), (1.16, 2.3), (0.4, 2.3)], [(0, 0), (0, 0.05), (-0.07, 0.05), (-0.07, 0)], 'paint_city_door', closed=True, y0=d - 0.04)
        rod((1.06, d - 0.11, 1.0), (1.06, d - 0.11, 1.3), 0.012, 'metal_city', 5)
        # fascia: a sign board with a moulded frame (no words), and the striped awning under it
        box(-1.32, -0.06, 2.98, 1.32, 0.0, 3.58, 'city_accent', bev=0.012)
        sweep([(-1.32, 2.98), (1.32, 2.98), (1.32, 3.58), (-1.32, 3.58)], [(0, 0), (0, 0.035), (0.04, 0.035), (0.05, 0)], 'city_trim', closed=True, y0=-0.06)
        hrun(-1.42, 1.42, 3.58, [(0, 0), (0, 0.1), (0.05, 0.12), (0.08, 0.06), (0.08, 0.0)], 'city_trim', caps=True)
        awning(-1.3, 1.3, 2.95, 1.0, 0.7)

    # -- corners: stone quoins, alternately long and short
    def _quoins(self, h, far):
        t = 0.07
        if far:
            return far_corner(h, t, 0.3, 'stone_city')
        prism([(-t + 0.012, -t + 0.012), (0.2, -t + 0.012), (0.2, 0), (0, 0), (0, 0.2), (-t + 0.012, 0.2)], 0, h, 'city_wall', 'z')
        n = int(round(h / 0.333))
        ch = h / n
        for i in range(n):
            a, b = (0.33, 0.2) if i % 2 == 0 else (0.2, 0.33)
            z0, z1 = i * ch + 0.012, (i + 1) * ch - 0.012
            prism([(-t, -t), (a, -t), (a, 0), (0, 0), (0, b), (-t, b)], z0, z1, 'stone_city', 'z')

    def g_corner(self, far):
        self._quoins(HG, far)

    def u_corner(self, far):
        self._quoins(HU, far)

    # -- eaves: plaster cornice, rafter tails, deck and barrel tiles
    CORN = [(0, 0), (0, 0.04), (0.08, 0.06), (0.16, 0.14), (0.24, 0.14), (0.24, 0.0)]

    def _tile(self, x, y0, z0, y1, z1, r=0.085, n=5):
        """One barrel tile lying on the slope from (y0, z0) up to (y1, z1)."""
        ol = [(x - r * math.cos(math.pi * i / n), r * 0.8 * math.sin(math.pi * i / n)) for i in range(n + 1)]
        ob = prism(ol[::-1], 0.0, math.hypot(y1 - y0, z1 - z0), 'ceramic_city_roof', 'y')
        ang = math.degrees(math.atan2(z1 - z0, y1 - y0))
        tk.rot(ob, rx=ang, pivot=(0, 0, 0))
        for v in ob.data.vertices:
            v.co.y += y0
            v.co.z += z0
        return ob

    def top(self, far):
        if far:
            far_run([(0, 0), (0, 0.06), (0.24, 0.14), (0.36, 0.42), (0.62, -0.2)], 'city_trim')
            return poly([(-W, -0.42, 0.36), (W, -0.42, 0.36), (W, 0.25, 0.66), (-W, 0.25, 0.66)], 'ceramic_city_roof', (0, -0.4, 1))
        hrun(-W, W, 0.0, self.CORN, 'city_trim')
        for i in range(6):
            x = -1.25 + i * 0.5
            prism([(0.0, 0.24), (-0.38, 0.24), (-0.42, 0.29), (-0.42, 0.33), (0.0, 0.33)], x - 0.045, x + 0.045, 'wood_city', 'x')
        prism([(-0.46, 0.33), (0.25, 0.63), (0.25, 0.67), (-0.46, 0.37)], -W, W, 'wood_city', 'x')
        box(-W, -0.5, 0.27, W, -0.45, 0.38, 'wood_city')
        for i in range(15):
            self._tile(-W + 0.1 + i * 0.2, -0.5, 0.37, 0.25, 0.685)

    def top_corner(self, far):
        if far:
            prism([(-0.3, -0.3), (0, -0.3), (0, 0), (-0.3, 0)], 0, 0.3, 'city_trim', 'z')
            poly([(-0.42, -0.42, 0.36), (0, -0.42, 0.36), (0, 0, 0.52)], 'ceramic_city_roof', (0, -0.4, 1))
            poly([(-0.42, -0.42, 0.36), (-0.42, 0, 0.36), (0, 0, 0.52)], 'ceramic_city_roof', (-0.4, 0, 1))
            return
        corner_run(self.CORN, 0.0, 'city_trim')
        # hip rafter on the diagonal, fascia boards both ways, deck as a hip
        rod((0, 0, 0.3), (-0.42, -0.42, 0.3), 0.045, 'wood_city', 4)
        box(-0.5, -0.5, 0.27, 0.0, -0.45, 0.38, 'wood_city')
        box(-0.5, -0.45, 0.27, -0.45, 0.0, 0.38, 'wood_city')
        k = (0.67 - 0.37) / 0.75
        e = 0.37
        poly([(-0.5, -0.5, e), (0, -0.5, e), (0, 0, e + 0.5 * k)], 'wood_city', (0, -0.4, 1))
        poly([(-0.5, -0.5, e), (-0.5, 0, e), (0, 0, e + 0.5 * k)], 'wood_city', (-0.4, 0, 1))
        for x in (-0.1, -0.3):          # each tile runs up from the eave to the hip line (y = x), and the same on the side
            turn_corner(self._tile(x, -0.5, e, x, e + (x + 0.5) * k, n=4))
            self._tile(x, -0.5, e, x, e + (x + 0.5) * k, n=4)
        # ridge tile up the hip
        rod((-0.5, -0.5, e + 0.03), (0.0, 0.0, e + 0.5 * k + 0.03), 0.07, 'ceramic_city_roof', 6)

    # -- on the roof
    def roof_a(self, far):
        """A plastered chimney stack with a stone cap and three clay pots, and a smaller one beside it."""
        for (x, w, d, h, pots) in ((0.0, 1.1, 0.6, 1.5, 3), (1.05, 0.55, 0.5, 1.15, 1)):
            box(x - w / 2, -d / 2, 0, x + w / 2, d / 2, h, 'city_wall', bev=0.02)
            box(x - w / 2 - 0.03, -d / 2 - 0.03, h - 0.28, x + w / 2 + 0.03, d / 2 + 0.03, h - 0.2, 'city_trim', bev=0.015)
            box(x - w / 2 - 0.06, -d / 2 - 0.06, h, x + w / 2 + 0.06, d / 2 + 0.06, h + 0.08, 'stone_city', bev=0.02)
            box(x - w / 2 - 0.02, -d / 2 - 0.02, 0, x + w / 2 + 0.02, d / 2 + 0.02, 0.12, 'stone_city')
            for i in range(pots):
                px = x + (i - (pots - 1) / 2) * (w / pots)
                tk.lathe('pot', [(0.0, 0.0), (0.1, 0.0), (0.11, 0.05), (0.085, 0.2), (0.07, 0.34), (0.09, 0.36), (0.09, 0.4), (0.06, 0.4), (0.05, 0.1), (0.0, 0.1)],
                         (px, 0, h + 0.08), material=M('ceramic_city_roof'), segs=10, resample=0)

    def roof_b(self, far):
        """A dormer: plastered cheeks, a small shuttered casement, a tiled little hipped roof."""
        w, d, h = 1.3, 1.2, 1.3
        o = op(-0.3, 0.3, 0.3, 1.1, 0.0, 0.14)
        # front wall with its window, its face at y = -d/2; the body behind the window's depth; cheeks close the sides
        before = objs()
        shell(h, [o], hw=w / 2)
        frame(o)
        glass(o)
        bars(o, xs=[0.0], zs=[0.75])
        surround(o, 0.08, 0.025)
        box(-0.4, -0.09, 0.22, 0.4, 0.0, 0.3, 'city_trim', bev=0.012)
        louvres(-0.66, -0.4, 0.3, 1.1, -0.01, 'paint_city_shutter', n=8)
        louvres(0.4, 0.66, 0.3, 1.1, -0.01, 'paint_city_shutter', n=8)
        shift_new(before, dy=-d / 2)
        prism([(-w / 2, -d / 2 + 0.15), (w / 2, -d / 2 + 0.15), (w / 2, d / 2), (-w / 2, d / 2)], 0, h, 'city_wall', 'z')
        for x in (-w / 2, w / 2 - 0.02):
            box(x, -d / 2, 0, x + 0.02, -d / 2 + 0.16, h, 'city_wall')
        box(-w / 2, -d / 2, h - 0.02, w / 2, -d / 2 + 0.16, h, 'city_wall')
        # hipped roof: four slopes from the eaves to a short ridge
        e, ov, rh = h, 0.18, 0.55
        a = [(-w / 2 - ov, -d / 2 - ov, e), (w / 2 + ov, -d / 2 - ov, e), (w / 2 + ov, d / 2 + ov, e), (-w / 2 - ov, d / 2 + ov, e)]
        r0, r1 = (-0.15, 0, e + rh), (0.15, 0, e + rh)
        bm = bmesh.new()
        vs = [bm.verts.new(p) for p in a]
        q0, q1 = bm.verts.new(r0), bm.verts.new(r1)
        lo = [bm.verts.new((x, y, z - 0.06)) for x, y, z in a]
        bm.faces.new((vs[0], vs[1], q1, q0))
        bm.faces.new((vs[1], vs[2], q1))
        bm.faces.new((vs[2], vs[3], q0, q1))
        bm.faces.new((vs[3], vs[0], q0))
        for i in range(4):
            j = (i + 1) % 4
            bm.faces.new((lo[i], lo[j], vs[j], vs[i]))
        bm.faces.new(lo[::-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        _ob(bm, 'ceramic_city_roof')
        for p, q in ((a[0], r0), (a[1], r1), (a[2], r1), (a[3], r0)):
            rod((p[0], p[1], p[2] + 0.02), (q[0], q[1], q[2] + 0.02), 0.05, 'ceramic_city_roof', 6)
        rod((r0[0] - 0.05, 0, r0[2] + 0.02), (r1[0] + 0.05, 0, r1[2] + 0.02), 0.06, 'ceramic_city_roof', 6)
        box(-w / 2 - ov, -d / 2 - ov, e - 0.12, w / 2 + ov, -d / 2 - ov + 0.04, e - 0.04, 'wood_city')


# ================================================================ helpers for the later styles

def ring(cx, cz, ri, ro, dep, mat, n=16, y0=0.0):
    """A round frame standing on the wall (porthole surround): inner radius ri, outer ro, stands out dep."""
    prof = [(ri, 0.0), (ri, dep * 0.8), (ri + (ro - ri) * 0.35, dep), (ro, dep * 0.35), (ro, 0.0)]
    bm = bmesh.new()
    rs = []
    for i in range(n):
        a = 2 * math.pi * i / n
        rs.append([bm.verts.new((cx + r * math.cos(a), y0 - d, cz + r * math.sin(a))) for r, d in prof])
    k = len(prof)
    for i in range(n):
        A, B = rs[i], rs[(i + 1) % n]
        for j in range(k):
            jj = (j + 1) % k
            bm.faces.new((A[j], A[jj], B[jj], B[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return _ob(bm, mat)


def disc(cx, cz, r, y, mat, n=16):
    return poly([(cx + r * math.cos(2 * math.pi * i / n), y, cz + r * math.sin(2 * math.pi * i / n)) for i in range(n)], mat)


def stadium(xh, dep, r, n=5, xc=0.0):
    """Plan outline (x, y) of something standing out from the wall with rounded front corners: from (-xh, 0) out and
    round to (xh, 0)."""
    pts = [(xc - xh, 0.0)]
    for i in range(n + 1):
        a = math.pi + (math.pi / 2) * i / n
        pts.append((xc - xh + r + r * math.cos(a), -(dep - r) + r * math.sin(a)))
    for i in range(n + 1):
        a = 1.5 * math.pi + (math.pi / 2) * i / n
        pts.append((xc + xh - r + r * math.cos(a), -(dep - r) + r * math.sin(a)))
    pts.append((xc + xh, 0.0))
    return pts


def slab(xh, dep, r, z0, z1, mat, n=5, xc=0.0, back=0.0):
    pts = stadium(xh, dep, r, n, xc)
    pts = [(pts[0][0], back)] + pts[1:-1] + [(pts[-1][0], back)]
    return prism(pts, z0, z1, mat, 'z')


def flutes(x0, x1, z0, z1, dep, k, mat, back=0.0):
    """A fluted pilaster on the wall: k concave flutes across its face."""
    fw = (x1 - x0) / k
    pts = [(x0, back)]
    for i in range(k):
        a = x0 + i * fw
        pts += [(a, -dep), (a + fw * 0.2, -dep + 0.018), (a + fw * 0.8, -dep + 0.018)]
    pts += [(x1, -dep), (x1, back)]
    return prism(pts, z0, z1, mat, 'z')


def rounded_l(t, a, r, n=4):
    """Plan of a corner pier: along the front from x = a to the corner, rounded round it (radius r <= t), back along the
    side to y = a."""
    pts = [(a, 0.0), (a, -t)]
    for i in range(n + 1):
        ang = 1.5 * math.pi - (math.pi / 2) * i / n
        pts.append((-t + r + r * math.cos(ang), -t + r + r * math.sin(ang)))
    pts += [(-t, a), (0.0, a), (0.0, 0.0)]
    return pts


def tube(pts, r, mat, segs=6):
    return tk.tube_path('t', pts, r, material=M(mat), segs=segs)


# ================================================================ ART DECO beach hotels: eyebrows, fluting, portholes, ziggurats

DRIB = [(0, 0), (0, 0.025), (0.035, 0.025), (0.035, 0)]


@style('deco')
class Deco:
    def ribs(self, zs, x0=-W, x1=W):
        for z in zs:
            hrun(x0, x1, z, DRIB, 'city_trim')

    def floor_band(self, h):
        hrun(-W, W, 0.0, [(0, 0), (0, 0.04), (0.14, 0.04), (0.16, 0.02), (0.16, 0)], 'city_trim')

    def eyebrow(self, x0, x1, z, proj=0.32, th=0.07):
        xc, xh = (x0 + x1) / 2, (x1 - x0) / 2
        slab(xh, proj, min(proj * 0.8, xh), z, z + th, 'city_trim', n=4, xc=xc)
        hrun(x0 + 0.05, x1 - 0.05, z + th, [(0, 0), (0, 0.03), (0.03, 0.03), (0.03, 0)], 'city_trim', caps=True)

    def win(self, o, vx=(), hz=()):
        frame(o, 0.05, 0.04)
        glass(o)
        bars(o, xs=vx, zs=hz, w=0.03, dep=0.03)
        box(o['x0'] - 0.06, -0.06, o['z0'] - 0.06, o['x1'] + 0.06, 0.0, o['z0'], 'city_trim', bev=0.01)

    def porthole(self, cx, cz, r, d=0.15):
        s = r * 1.42
        o = op(cx - s / 2, cx + s / 2, cz - s / 2, cz + s / 2, 0.0, d)
        return o

    def porthole_parts(self, cx, cz, r, d=0.15):
        ring(cx, cz, r, r * 1.05 + 0.08, 0.07, 'city_trim', n=16)
        disc(cx, cz, r * 1.02 + 0.06, d, 'city_glass', 12)
        ring(cx, cz, r * 0.92, r * 1.02 + 0.06, 0.04, 'city_trim', n=12, y0=d)
        rod((cx - r, d - 0.03, cz), (cx + r, d - 0.03, cz), 0.015, 'city_trim', 4)

    # -- walls
    def u_window(self, far):
        o = op(-0.8, 0.8, 0.9, 2.3, 0.0, 0.15)
        if far:
            return far_wall(HU, [(-0.8, 0.8, 0.9, 2.3, 'city_glass', -0.02), (-0.95, -0.32, 2.42, 0.95, 0.0, 2.49, 'city_trim'),
                                 (-W, W, 2.75, 2.98, 'city_trim', -0.015), (-W, W, 0.0, 0.16, 'city_trim', -0.02)])
        shell(HU, [o])
        self.floor_band(HU)
        self.win(o, vx=[-0.4, 0.4], hz=[1.35, 1.85])
        flutes(-0.6, 0.6, 0.3, 0.78, 0.03, 6, 'city_trim')
        self.eyebrow(-0.95, 0.95, 2.42)
        self.ribs([2.75, 2.86, 2.97])

    def u_window2(self, far):
        L = op(-1.2, -0.8, 0.85, 2.45, 0.0, 0.15)
        R = op(0.8, 1.2, 0.85, 2.45, 0.0, 0.15)
        P = self.porthole(0.0, 1.65, 0.36)
        if far:
            n = 6
            disc_ = [(0.36 * math.cos(2 * math.pi * i / n), -0.03, 1.65 + 0.36 * math.sin(2 * math.pi * i / n)) for i in range(n)]
            far_wall(HU, [(-1.2, -0.8, 0.85, 2.45, 'city_glass', -0.02), (0.8, 1.2, 0.85, 2.45, 'city_glass', -0.02),
                          (-0.55, 0.55, 1.1, 2.2, 'city_trim', -0.015), (-W, W, 2.75, 2.98, 'city_trim', -0.015),
                          (-W, W, 0.0, 0.16, 'city_trim', -0.02)])
            return poly(disc_, 'city_glass')
        shell(HU, [L, R, P])
        self.floor_band(HU)
        for o in (L, R):
            self.win(o, hz=[1.25, 1.65, 2.05])
            self.eyebrow(o['x0'] - 0.1, o['x1'] + 0.1, 2.55, 0.24, 0.06)
        self.porthole_parts(0.0, 1.65, 0.36)
        # a fluted panel either side of the porthole
        flutes(-0.62, -0.5, 0.9, 2.4, 0.04, 2, 'city_trim')
        flutes(0.5, 0.62, 0.9, 2.4, 0.04, 2, 'city_trim')
        self.ribs([2.75, 2.86, 2.97])

    def u_balcony(self, far):
        o = op(-0.55, 0.55, 0.15, 2.4, 0.0, 0.18)
        if far:
            return far_wall(HU, [(-0.55, 0.55, 0.15, 2.4, 'city_glass', -0.02), (-0.7, -0.3, 2.52, 0.7, 0.0, 2.58, 'city_trim'),
                                 (-1.25, -1.0, 0.0, 1.25, 0.0, 0.65, 'city_trim'), (-W, W, 2.75, 2.98, 'city_trim', -0.015)])
        shell(HU, [o])
        self.win(o, vx=[0.0], hz=[0.9, 1.6])
        self.eyebrow(-0.7, 0.7, 2.52, 0.3, 0.06)
        self.ribs([2.75, 2.86, 2.97])
        # rounded balcony: slab with a nosing, a solid curved parapet, three tubular rails above
        slab(1.25, 1.0, 0.5, 0.0, 0.15, 'city_trim', n=6)
        out = stadium(1.25, 1.0, 0.5, 6)
        inn = stadium(1.17, 0.92, 0.42, 6)
        prism(out + inn[::-1], 0.15, 0.62, 'city_wall', 'z')
        prism(stadium(1.27, 1.02, 0.52, 6) + stadium(1.15, 0.9, 0.4, 6)[::-1], 0.62, 0.67, 'city_trim', 'z')
        rail = stadium(1.21, 0.96, 0.46, 6)
        for z in (0.82, 0.94, 1.06):
            tube([(x, y, z) for x, y in rail], 0.018, 'city_trim', 6)
        for x, y in rail[2:-2:3]:
            rod((x, y, 0.67), (x, y, 1.06), 0.014, 'city_trim', 5)
        plant_pot(-0.8, -0.45, 0.15, 0.4, 0.16)

    def g_window(self, far):
        o = op(-1.0, 1.0, 0.9, 2.9, 0.0, 0.18)
        if far:
            return far_wall(HG, [(-1.0, 1.0, 0.9, 2.9, 'city_glass', -0.02), (-1.15, -0.34, 3.05, 1.15, 0.0, 3.13, 'city_trim'),
                                 (-W, W, 0.0, 0.5, 'city_trim', -0.02), (-W, W, 3.4, 3.62, 'city_trim', -0.015),
                                 (-1.42, -1.2, 0.5, 3.3, 'city_trim', -0.03), (1.2, 1.42, 0.5, 3.3, 'city_trim', -0.03)])
        shell(HG, [o])
        hrun(-W, W, 0.0, [(0, 0), (0, 0.05), (0.42, 0.05), (0.5, 0.025), (0.5, 0)], 'city_trim')
        self.win(o, vx=[-0.5, 0.0, 0.5], hz=[2.1, 2.5])
        self.eyebrow(-1.15, 1.15, 3.05, 0.34, 0.08)
        self.ribs([3.4, 3.51, 3.62])
        for x in (-1.31, 1.31):
            flutes(x - 0.11, x + 0.11, 0.5, 3.3, 0.05, 3, 'city_trim')

    def g_door(self, far):
        o = op(-0.7, 0.7, 0.0, 2.6, 0.0, 0.25)
        L = op(-1.3, -1.0, 0.5, 2.3, 0.0, 0.12)
        R = op(1.0, 1.3, 0.5, 2.3, 0.0, 0.12)
        if far:
            return far_wall(HG, [(-0.7, 0.7, 0.0, 2.6, 'city_glass', -0.02), (-0.95, 0.95, 2.6, 3.75, 'city_trim', -0.03),
                                 (-1.3, -1.0, 0.5, 2.3, 'city_glass', -0.02), (1.0, 1.3, 0.5, 2.3, 'city_glass', -0.02),
                                 (-1.05, -0.95, 2.7, 1.05, 0.0, 2.82, 'city_trim'), (-W, W, 0.0, 0.5, 'city_trim', -0.02)])
        shell(HG, [o, L, R])
        hrun(-W, -0.94, 0.0, [(0, 0), (0, 0.05), (0.42, 0.05), (0.5, 0.025), (0.5, 0)], 'city_trim', caps=True)
        hrun(0.94, W, 0.0, [(0, 0), (0, 0.05), (0.42, 0.05), (0.5, 0.025), (0.5, 0)], 'city_trim', caps=True)
        # stepped surround, a ziggurat panel with fluting above, a rounded canopy
        surround(o, 0.24, 0.12, closed=False, prof=[(0, 0), (0, 0.12), (0.08, 0.12), (0.08, 0.08), (0.16, 0.08), (0.16, 0.04), (0.24, 0.04), (0.24, 0)])
        zig = [(-0.94, 2.84), (0.94, 2.84), (0.94, 3.2), (0.7, 3.2), (0.7, 3.45), (0.45, 3.45), (0.45, 3.7), (-0.45, 3.7), (-0.45, 3.45), (-0.7, 3.45), (-0.7, 3.2), (-0.94, 3.2)]
        prism(zig, -0.05, 0.0, 'city_trim', 'y')
        for x in (-0.3, -0.15, 0.0, 0.15, 0.3):
            box(x - 0.035, -0.09, 2.95, x + 0.035, -0.05, 3.6, 'city_trim', bev=0.012)
        slab(1.05, 0.95, 0.45, 2.7, 2.82, 'city_trim', n=6)
        hrun(-0.6, 0.6, 2.82, [(0, 0), (0, 0.03), (0.04, 0.03), (0.04, 0)], 'city_accent', caps=True, y0=-0.9)
        # double glass doors with chrome bars, glass-block side lights
        d = o['d']
        frame(o, 0.07, 0.06)
        glass(o)
        bars(o, xs=[0.0], w=0.08, dep=0.05)
        for x in (-0.35, 0.35):
            for z in (0.9, 1.0, 1.1):
                box(x - 0.22, d - 0.08, z, x + 0.22, d - 0.05, z + 0.025, 'city_trim')
            box(x - 0.3, d - 0.07, 0.0, x + 0.3, d - 0.04, 0.3, 'city_trim')
        for s in (L, R):
            frame(s, 0.03, 0.03)
            glass(s)
            bars(s, xs=[s['x0'] + 0.1, s['x0'] + 0.2], zs=[0.5 + 0.2 * i for i in range(1, 9)], w=0.02, dep=0.02)
        box(-0.95, -0.45, 0.0, 0.95, 0.0, 0.12, 'city_trim', bev=0.02)

    def g_shop(self, far):
        o = op(-1.3, 1.3, 0.0, 2.65, 0.0, 0.22)
        if far:
            return far_wall(HG, [(-1.3, 1.3, 0.0, 2.65, 'city_glass', -0.02), (-W, -0.08, 2.85, W, 0.0, 3.45, 'city_accent'),
                                 (-W, -0.85, 2.7, W, 0.0, 2.82, 'city_trim'), (-1.3, -0.04, 0.0, 1.3, 0.0, 0.45, 'city_trim')])
        shell(HG, [o])
        d = o['d']
        frame(o, 0.06, 0.06)
        glass(o)
        box(-1.3, d - 0.08, 0.0, -0.45, d, 0.45, 'city_trim', bev=0.012)
        box(0.45, d - 0.08, 0.0, 1.3, d, 0.45, 'city_trim', bev=0.012)
        bars(o, xs=[-0.45, 0.45], zs=[2.15], w=0.05, dep=0.06)
        for x in (-0.22, 0.22):
            box(x - 0.2, d - 0.09, 1.0, x + 0.2, d - 0.06, 1.04, 'city_trim')
        rod((-0.05, d - 0.1, 0.95), (-0.05, d - 0.1, 1.35), 0.012, 'city_trim', 5)
        rod((0.05, d - 0.1, 0.95), (0.05, d - 0.1, 1.35), 0.012, 'city_trim', 5)
        # a straight canopy that runs on from shop to shop, the sign band above it with chrome speed lines
        hrun(-W, W, 2.7, [(0, 0), (0, 0.85), (0.07, 0.85), (0.12, 0.8), (0.12, 0)], 'city_trim')
        box(-W, -0.07, 2.85, W, 0.0, 3.45, 'city_accent')
        for z in (2.95, 3.35):
            hrun(-W, W, z, [(0, 0), (0, 0.09), (0.03, 0.09), (0.03, 0)], 'city_trim')
        self.ribs([3.6, 3.71, 3.82])
        for x in (-1.41, 1.41):
            flutes(x - 0.07, x + 0.07, 0.0, 2.7, 0.04, 2, 'city_trim')
        ring(0.0, 2.42, 0.13, 0.19, 0.05, 'city_trim', n=12, y0=o['d'] - 0.06)

    # -- corners: a rounded pier with speed-line grooves
    def _corner(self, h, far):
        if far:
            return prism(rounded_l(0.12, 0.3, 0.1, 2), 0, h, 'city_trim', 'z')
        prism(rounded_l(0.1, 0.28, 0.09, 3), 0, h, 'city_wall', 'z')
        cuts = [h - 0.45, h - 0.34, h - 0.23]
        zs = [0.0] + [c for z in cuts for c in (z, z + 0.035)] + [h]
        for a, b in zip(zs[::2], zs[1::2]):
            prism(rounded_l(0.12, 0.3, 0.1, 4), a, b, 'city_trim', 'z')

    def g_corner(self, far):
        self._corner(HG, far)

    def u_corner(self, far):
        self._corner(HU, far)

    # -- the parapet: stepped like a ziggurat in the middle of each 3 m
    ZIG = [(-W, 0.2), (W, 0.2), (W, 0.8), (0.62, 0.8), (0.62, 0.98), (0.42, 0.98), (0.42, 1.16), (0.22, 1.16), (0.22, 1.34),
           (-0.22, 1.34), (-0.22, 1.16), (-0.42, 1.16), (-0.42, 0.98), (-0.62, 0.98), (-0.62, 0.8), (-W, 0.8)]

    def top(self, far):
        if far:
            prism([(-W, 0.2), (W, 0.2), (W, 0.8), (0.5, 0.8), (0.5, 1.1), (0.22, 1.1), (0.22, 1.34), (-0.22, 1.34), (-0.22, 1.1),
                   (-0.5, 1.1), (-0.5, 0.8), (-W, 0.8)], -0.04, 0.2, 'city_wall', 'y')
            return far_run([(0, 0), (0, 0.1), (0.2, 0.1), (0.2, 0)], 'city_trim')
        hrun(-W, W, 0.0, [(0, 0), (0, 0.05), (0.08, 0.1), (0.2, 0.1), (0.2, 0)], 'city_trim')
        prism(self.ZIG, -0.04, 0.2, 'city_wall', 'y')
        sweep(self.ZIG[2:] + [self.ZIG[0]][:0], [(0, 0), (0, 0.025), (0.05, 0.025), (0.05, -0.27), (0, -0.27)], 'city_trim', y0=-0.04)
        for x in (-0.1, 0.0, 0.1):
            box(x - 0.025, -0.08, 0.45, x + 0.025, -0.04, 1.22, 'city_trim', bev=0.01)
        for z in (0.36, 0.48, 0.6):
            hrun(-W, W, z, DRIB, 'city_trim', y0=-0.04)

    def top_corner(self, far):
        if far:
            return prism(rounded_l(0.16, 0.3, 0.12, 2), 0, 1.0, 'city_trim', 'z')
        corner_run([(0, 0), (0, 0.05), (0.08, 0.1), (0.2, 0.1), (0.2, 0)], 0.0, 'city_trim')
        prism(rounded_l(0.14, 0.3, 0.12, 4), 0.2, 0.95, 'city_wall', 'z')
        prism(rounded_l(0.18, 0.33, 0.15, 4), 0.95, 1.03, 'city_trim', 'z')
        prism(rounded_l(0.1, 0.22, 0.08, 4), 1.03, 1.2, 'city_trim', 'z')
        for z in (0.36, 0.48, 0.6):
            corner_run([(0, 0.0), (0, 0.17), (0.035, 0.17), (0.035, 0.0)], z, 'city_trim')

    # -- on the roof
    def roof_a(self, far):
        """A rooftop sign frame in the neon manner (no words): a stepped steel frame on raking struts, lined with tubes."""
        w, h0, h1 = 2.6, 0.6, 2.6
        for x in (-1.1, 1.1):
            box(x - 0.05, -0.05, 0.0, x + 0.05, 0.05, h1, 'metal_city')
            rod((x, 0.05, h1 * 0.6), (x, 1.0, 0.06), 0.03, 'metal_city', 5)
            box(x - 0.15, -0.15, 0.0, x + 0.15, 1.1, 0.06, 'metal_city')
        outline_ = [(-1.3, h0), (1.3, h0), (1.3, 2.0), (0.9, 2.0), (0.9, 2.3), (0.45, 2.3), (0.45, 2.6), (-0.45, 2.6), (-0.45, 2.3),
                    (-0.9, 2.3), (-0.9, 2.0), (-1.3, 2.0)]
        sweep(outline_, [(0, 0), (0, 0.06), (-0.12, 0.06), (-0.12, 0)], 'metal_city', closed=True, y0=0.03)
        poly([(x, 0.02, z) for x, z in outline_], 'city_wall')
        poly([(x, 0.025, z) for x, z in outline_], 'city_wall', (0, 1, 0))
        # the tube: an inset loop, and three speed lines and a star burst
        inner = [(x * 0.9, h0 + (z - h0) * 0.88 + 0.08) for x, z in outline_]
        tube([(x, -0.06, z) for x, z in inner + inner[:1]], 0.03, 'city_accent', 6)
        for z in (1.0, 1.2, 1.4):
            tube([(-0.95, -0.06, z), (0.95, -0.06, z)], 0.025, 'city_accent', 6)
        for i in range(7):
            a = math.pi * (0.1 + 0.8 * i / 6)
            tube([(0.0, -0.06, 1.75), (0.38 * math.cos(a), -0.06, 1.75 + 0.38 * math.sin(a))], 0.018, 'city_accent', 5)
        for x, z in inner:
            cyl(x, -0.03, z - 0.02, z + 0.02, 0.025, 0.025, 'metal_city', 5)
            
    def roof_b(self, far):
        """A round stair tower: rendered drum with portholes, a band, an overhanging round roof and a flagpole."""
        R, H = 1.05, 2.5
        tk.lathe('drum', [(0.0, 0.0), (R + 0.05, 0.0), (R + 0.05, 0.25), (R, 0.27), (R, H - 0.3), (R + 0.06, H - 0.28), (R + 0.06, H - 0.12),
                          (R + 0.3, H - 0.1), (R + 0.3, H), (R * 0.5, H + 0.08), (0.0, H + 0.08)], (0, 0, 0), material=M('city_wall'), segs=24, resample=0)
        for z in (H - 0.5, H - 0.6, H - 0.7):
            tk.lathe('rib', [(R - 0.01, z), (R + 0.025, z), (R + 0.025, z + 0.03), (R - 0.01, z + 0.03)], (0, 0, 0),
                     material=M('city_trim'), segs=24, resample=0, closed=True)
        for a in (-90, -30, -150):
            t = math.radians(a)
            phi = t + math.pi / 2
            c = Vector(((R - 0.02) * math.cos(t), (R - 0.02) * math.sin(t), 1.35))
            for o in (ring(0, 0, 0.2, 0.3, 0.07, 'city_trim', n=12), disc(0, 0, 0.21, -0.03, 'city_glass', 10)):
                for v in o.data.vertices:
                    x, y, z = v.co
                    v.co = Vector((c.x + x * math.cos(phi) - y * math.sin(phi), c.y + x * math.sin(phi) + y * math.cos(phi), c.z + z))
        # a door at the back would face the roof; a flagpole with a pennant on top
        rod((0, 0, H + 0.08), (0, 0, H + 2.2), 0.03, 'metal_city', 6)
        lump((0, 0, H + 2.22), 0.05, 'metal_city')
        prism([(0.03, H + 2.1), (0.75, H + 1.92), (0.03, H + 1.72)], -0.006, 0.006, 'city_accent', 'y')


# ================================================================ CANAL HOUSES: tall sashes, stoops, stepped and bell gables

def sash(o, cols=3, rows=2):
    """A sliding sash window: painted box frame, upper sash in front, lower sash behind, glazing bars (cols x rows panes
    in each sash), meeting rails."""
    d, x0, x1, z0, z1 = o['d'], o['x0'], o['x1'], o['z0'], o['z1']
    frame(o, 0.07, 0.05)
    glass(o)
    zm = (z0 + z1) / 2
    rect = lambda a, b: [(x0 + 0.07, a), (x1 - 0.07, a), (x1 - 0.07, b), (x0 + 0.07, b)]
    pr = [(0, 0), (0, 0.04), (-0.05, 0.04), (-0.05, 0)]
    sweep(rect(zm - 0.02, z1 - 0.07), pr, 'city_trim', closed=True, y0=d - 0.035)
    sweep(rect(z0 + 0.07, zm + 0.02), pr, 'city_trim', closed=True, y0=d - 0.002)
    iw = (x1 - x0 - 0.24)
    for k in range(1, cols):
        x = x0 + 0.12 + iw * k / cols
        box(x - 0.012, d - 0.065, zm, x + 0.012, d - 0.04, z1 - 0.12, 'city_trim')
        box(x - 0.012, d - 0.032, z0 + 0.12, x + 0.012, d - 0.006, zm, 'city_trim')
    for k in range(1, rows):
        za = zm + (z1 - 0.12 - zm) * k / rows
        zb = z0 + 0.12 + (zm - z0 - 0.12) * k / rows
        box(x0 + 0.12, d - 0.065, za - 0.012, x1 - 0.12, d - 0.04, za + 0.012, 'city_trim')
        box(x0 + 0.12, d - 0.032, zb - 0.012, x1 - 0.12, d - 0.006, zb + 0.012, 'city_trim')


def wall_anchor(x, z):
    """A wrought-iron wall anchor: an S on a little plate."""
    box(x - 0.04, -0.015, z - 0.04, x + 0.04, 0.0, z + 0.04, 'metal_city')
    tk.arc('s', (x, -0.025, z + 0.1), 0.1, -90, 180, 0.014, material=M('metal_city'), steps=8, segs=5)
    tk.arc('s', (x, -0.025, z - 0.1), 0.1, 90, 360, 0.014, material=M('metal_city'), steps=8, segs=5)


@style('canal')
class Canal:
    BAND = [(0, 0), (0, 0.03), (0.1, 0.03), (0.1, 0)]

    def lintel(self, o, arch=True):
        """White stone lintel with a keystone; a shallow brick relieving arch over it."""
        x0, x1, z1 = o['x0'], o['x1'], o['z1']
        box(x0 - 0.1, -0.035, z1, x1 + 0.1, 0.0, z1 + 0.16, 'city_trim', bev=0.01)
        box((x0 + x1) / 2 - 0.08, -0.05, z1 - 0.02, (x0 + x1) / 2 + 0.08, 0.0, z1 + 0.22, 'city_trim', bev=0.01)
        if arch:
            a = op(x0 - 0.1, x1 + 0.1, 0, z1 + 0.3, 0.14)
            sweep(arcpts(a, 6), [(0, 0), (0, 0.018), (0.12, 0.018), (0.12, 0)], 'city_wall')
        box(x0 - 0.08, -0.07, o['z0'] - 0.07, x1 + 0.08, 0.0, o['z0'], 'city_trim', bev=0.012)

    def far(self, h, wins, extra=()):
        it = []
        for o in wins:
            it += [(o['x0'] - 0.06, o['x1'] + 0.06, o['z0'] - 0.04, o['z1'] + 0.16, 'city_trim', -0.015),
                   (o['x0'] + 0.05, o['x1'] - 0.05, o['z0'] + 0.05, o['z1'] - 0.05, 'city_glass', -0.025)]
        return far_wall(h, it + list(extra))

    # -- walls
    def u_window(self, far):
        o = op(-0.5, 0.5, 0.7, 2.75, 0.0, 0.14)
        if far:
            return self.far(HU, [o], [(-W, W, 0.0, 0.1, 'city_trim', -0.02)])
        shell(HU, [o])
        hrun(-W, W, 0.0, self.BAND, 'city_trim')
        sash(o)
        self.lintel(o)
        wall_anchor(-1.15, 1.9)
        wall_anchor(1.15, 1.9)

    def u_window2(self, far):
        a = op(-1.15, -0.35, 0.75, 2.7, 0.0, 0.14)
        b = op(0.35, 1.15, 0.75, 2.7, 0.0, 0.14)
        if far:
            return self.far(HU, [a, b], [(-W, W, 0.0, 0.1, 'city_trim', -0.02)])
        shell(HU, [a, b])
        hrun(-W, W, 0.0, self.BAND, 'city_trim')
        for o in (a, b):
            sash(o, 2, 2)
            self.lintel(o)

    def u_balcony(self, far):
        o = op(-0.62, 0.62, 0.1, 2.68, 0.0, 0.16)
        if far:
            return self.far(HU, [o], [(-0.85, -0.6, 0.0, 0.85, 0.0, 1.05, 'metal_city'), (-W, W, 0.0, 0.1, 'city_trim', -0.02)])
        shell(HU, [o])
        hrun(-W, W, 0.0, self.BAND, 'city_trim')
        d = o['d']
        frame(o, 0.07, 0.05)
        glass(o)
        bars(o, xs=[0.0], zs=[2.2], w=0.07, dep=0.05)
        bars(o, xs=[-0.31, 0.31], zs=[0.9, 1.55, 2.5], w=0.022, dep=0.025)
        bars(o, zs=[0.4], w=0.5, dep=0.04, mat='paint_city_door')
        self.lintel(o)
        # a shallow cast-iron balconette on a stone slab
        box(-0.85, -0.6, 0.0, 0.85, 0.0, 0.08, 'city_trim', bev=0.015)
        railing([(-0.8, 0.0), (-0.8, -0.55), (0.8, -0.55), (0.8, 0.0)], 0.08, 1.05, gap=0.11)
        for x in (-0.4, 0.0, 0.4):
            tk.arc('c', (x, -0.55, 0.62), 0.14, 0, 360, 0.01, material=M('metal_city'), steps=10, segs=4)
        plant_pot(-0.55, -0.32, 0.08, 0.3, 0.13)

    def g_window(self, far):
        o = op(-0.6, 0.6, 1.1, 3.35, 0.0, 0.14)
        bw = op(-0.45, 0.45, 0.2, 0.7, 0.0, 0.1)
        if far:
            return self.far(HG, [o, bw], [(-W, W, 0.0, 0.18, 'city_trim', -0.02)])
        shell(HG, [o, bw])
        hrun(-W, W, 0.0, [(0, 0), (0, 0.04), (0.16, 0.04), (0.18, 0.02), (0.18, 0)], 'city_trim')
        sash(o, 3, 3)
        self.lintel(o)
        # basement window with a grille
        frame(bw, 0.05, 0.04)
        glass(bw)
        for i in range(6):
            x = -0.45 + 0.9 * (i + 0.5) / 6
            rod((x, -0.02, 0.2), (x, -0.02, 0.7), 0.01, 'metal_city', 4)
        box(-0.52, -0.05, 0.7, 0.52, 0.0, 0.8, 'city_trim', bev=0.01)

    def g_door(self, far):
        o = op(-0.55, 0.55, 0.9, 3.3, 0.0, 0.2)
        bw = op(0.85, 1.3, 0.25, 0.7, 0.0, 0.1)
        if far:
            return self.far(HG, [bw], [(-0.55, 0.55, 0.9, 3.3, 'paint_city_door', -0.025), (-0.8, 0.8, 3.3, 3.55, 'city_trim', -0.03),
                                       (-0.75, -1.3, 0.0, 0.75, 0.0, 0.9, 'city_trim'), (-W, W, 0.0, 0.18, 'city_trim', -0.02)])
        shell(HG, [o, bw])
        hrun(-W, W, 0.0, [(0, 0), (0, 0.04), (0.16, 0.04), (0.18, 0.02), (0.18, 0)], 'city_trim')
        d = o['d']
        # panelled door, a fanlight over it with radiating bars, a doorcase: pilasters and a cornice
        prism([(-0.55, 0.9), (0.55, 0.9), (0.55, 2.95), (-0.55, 2.95)], d - 0.06, d, 'paint_city_door', 'y')
        for x0, x1 in ((-0.45, -0.04), (0.04, 0.45)):
            for z0, z1 in ((1.0, 1.75), (1.85, 2.85)):
                box(x0, d - 0.085, z0, x1, d - 0.06, z1, 'paint_city_door', bev=0.012)
        lump((0.0, d - 0.1, 1.9), 0.035, 'metal_city')
        box(-0.55, d - 0.06, 2.95, 0.55, d, 3.0, 'city_trim')
        poly([(-0.55, d, 3.0), (0.55, d, 3.0), (0.55, d, 3.3), (-0.55, d, 3.3)], 'city_glass')
        for i in range(5):
            a = math.pi * (i + 1) / 6
            rod((0.0, d - 0.02, 3.0), (0.5 * math.cos(a), d - 0.02, 3.0 + 0.28 * math.sin(a)), 0.01, 'city_trim', 4)
        for x in (-0.72, 0.72):
            box(x - 0.1, -0.06, 0.9, x + 0.1, 0.0, 3.3, 'city_trim', bev=0.012)
            box(x - 0.12, -0.08, 0.9, x + 0.12, 0.0, 1.05, 'city_trim', bev=0.01)
        hrun(-0.9, 0.9, 3.3, [(0, 0), (0, 0.06), (0.08, 0.08), (0.14, 0.14), (0.2, 0.14), (0.2, 0)], 'city_trim', caps=True)
        # the stoop: landing and four steps out from the wall, iron railings with a curl at the foot
        box(-0.75, -0.55, 0.0, 0.75, 0.0, 0.9, 'city_trim', bev=0.015)
        for i in range(4):
            box(-0.65, -0.55 - 0.185 * (i + 1), 0.0, 0.65, -0.55 - 0.185 * i, 0.9 - 0.18 * (i + 1), 'city_trim', bev=0.012)
        for x in (-0.7, 0.7):
            pts = [(x, -0.03, 1.85), (x, -0.55, 1.85), (x, -1.22, 1.05), (x, -1.26, 0.85)]
            tube(pts, 0.022, 'metal_city', 6)
            for t in range(6):
                y = -0.1 - t * 0.2
                ztop = 1.85 if y > -0.55 else 1.85 - (-0.55 - y) * (0.8 / 0.7)
                zf = 0.9 if y > -0.55 else 0.9 - 0.18 * math.ceil((-0.55 - y) / 0.185)
                rod((x, y, zf), (x, y, ztop), 0.012, 'metal_city', 4)
            tk.arc('c', (x, -1.15, 0.72), 0.1, 0, 300, 0.015, material=M('metal_city'), plane='yz', steps=8, segs=4)
        frame(bw, 0.04, 0.03)
        glass(bw)
        for i in range(4):
            x = 0.85 + 0.45 * (i + 0.5) / 4
            rod((x, -0.02, 0.25), (x, -0.02, 0.7), 0.01, 'metal_city', 4)

    def g_shop(self, far):
        o = op(-1.25, 1.25, 0.0, 3.0, 0.0, 0.2)
        if far:
            return far_wall(HG, [(-1.25, 1.25, 0.0, 3.0, 'city_glass', -0.02), (-1.25, -0.04, 0.0, 0.3, 0.0, 0.55, 'city_trim'),
                                 (-1.38, -0.08, 3.05, 1.38, 0.0, 3.6, 'city_accent'), (-W, W, 0.0, 0.18, 'city_trim', -0.02)])
        shell(HG, [o])
        d = o['d']
        sweep(outline(o), [(0, 0), (0, 0.06), (-0.08, 0.06), (-0.08, 0)], 'city_trim', closed=True, y0=d)
        box(-1.25, d - 0.08, 0.0, 0.3, d, 0.55, 'city_trim', bev=0.015)
        for x0, x1 in ((-1.15, -0.5), (-0.4, 0.2)):
            box(x0, d - 0.1, 0.08, x1, d - 0.08, 0.47, 'city_trim', bev=0.01)
        box(0.3, d - 0.08, 0.0, 0.4, d, 3.0, 'city_trim')
        glass(o)
        # small-paned upper lights over the window and door
        box(-1.25, d - 0.08, 2.35, 1.25, d, 2.42, 'city_trim')
        bars(o, xs=[-0.45], w=0.05, dep=0.06)
        for k in range(1, 6):
            x = -1.25 + 2.5 * k / 6
            box(x - 0.012, d - 0.05, 2.42, x + 0.012, d - 0.01, 2.95, 'city_trim')
        box(-1.25, d - 0.05, 2.67, 1.25, d - 0.01, 2.69, 'city_trim')
        box(0.4, d - 0.1, 0.0, 1.17, d - 0.03, 0.95, 'paint_city_door', bev=0.012)
        sweep([(0.4, 0.95), (1.17, 0.95), (1.17, 2.35), (0.4, 2.35)], [(0, 0), (0, 0.05), (-0.07, 0.05), (-0.07, 0)], 'paint_city_door', closed=True, y0=d - 0.04)
        # fascia with a sign board (no words) and pilasters with consoles
        box(-1.38, -0.07, 3.05, 1.38, 0.0, 3.6, 'city_accent', bev=0.012)
        hrun(-1.45, 1.45, 3.6, [(0, 0), (0, 0.1), (0.06, 0.12), (0.12, 0.06), (0.12, 0)], 'city_trim', caps=True)
        for x in (-1.38, 1.38):
            box(x - 0.1, -0.06, 0.0, x + 0.1, 0.0, 3.05, 'city_trim', bev=0.012)
            prism([(-0.1, 3.0), (-0.1, 3.4), (-0.02, 3.6), (0.0, 3.6), (0.0, 3.0)], x - 0.08, x + 0.08, 'city_trim', 'x')
        lantern(0.0, -0.3, 3.65)

    # -- corners: plain brick pier with white bands
    def _corner(self, h, far, ground):
        if far:
            return far_corner(h, 0.06, 0.25, 'city_wall')
        prism(rounded_l(0.06, 0.25, 0.015, 1), 0, h, 'city_wall', 'z')
        corner_run([(0, 0), (0, 0.1), (0.18 if ground else 0.1, 0.1), (0.18 if ground else 0.1, 0)], 0.0, 'city_trim')
        for z in ((0.8, 1.6, 2.4, 3.2) if ground else (0.8, 1.6, 2.4)):
            corner_run([(0, 0), (0, 0.08), (0.24, 0.08), (0.24, 0)], z - 0.12, 'stone_city')

    def g_corner(self, far):
        self._corner(HG, far, True)

    def u_corner(self, far):
        self._corner(HU, far, False)

    # -- cornice with dentils
    CORN = [(0, 0), (0, 0.03), (0.1, 0.03), (0.12, 0.08), (0.3, 0.08), (0.34, 0.22), (0.42, 0.24), (0.42, 0)]

    def top(self, far):
        if far:
            return far_run([(0, 0), (0, 0.06), (0.3, 0.1), (0.42, 0.24), (0.42, 0)], 'city_trim')
        hrun(-W, W, 0.0, self.CORN, 'city_trim')
        for i in range(20):
            x = -W + 0.075 + i * 0.15
            box(x - 0.035, -0.14, 0.22, x + 0.035, -0.08, 0.3, 'city_trim')
        hrun(-W, W, 0.42, [(0, 0), (0, 0.24), (0.04, 0.24), (0.04, 0)], 'city_trim')

    def top_corner(self, far):
        if far:
            return corner_run([(0, 0), (0, 0.06), (0.3, 0.1), (0.42, 0.24), (0.42, 0)], 0.0, 'city_trim')
        corner_run(self.CORN, 0.0, 'city_trim')
        corner_run([(0, 0), (0, 0.24), (0.04, 0.24), (0.04, 0)], 0.42, 'city_trim')
        for x in (-0.075, -0.075 - 0.15 * 0):
            box(-0.14, -0.14, 0.22, -0.08, -0.08, 0.3, 'city_trim')

    # -- gables
    def _gable(self, outline_, coping_path, window_z):
        """A gable end: brick wall 0.3 thick on its foot at z = 0, white stone coping along its edge, an attic window."""
        prism(outline_, -0.0, 0.3, 'city_wall', 'y')
        sweep(coping_path, [(0, 0.03), (0.07, 0.04), (0.07, -0.33), (0, -0.33)], 'city_trim', y0=0.0)
        o = op(-0.35, 0.35, window_z, window_z + 1.1, 0.0, 0.1)
        before = objs()
        sash(o, 2, 1)
        shift_new(before, dy=-0.12)
        box(-0.43, -0.07, window_z - 0.07, 0.43, 0.0, window_z, 'city_trim', bev=0.01)
        box(-0.43, -0.04, window_z + 1.1, 0.43, 0.0, window_z + 1.22, 'city_trim', bev=0.01)
        hrun(-W, W, 0.0, [(0, 0), (0, 0.03), (0.08, 0.03), (0.08, 0)], 'city_trim', caps=True)

    def roof_a(self, far):
        """Stepped gable: five steps a side, each with its coping and a ball finial at the top."""
        pts = [(-W, 0.0), (W, 0.0)]
        steps = [(1.5, 0.75), (1.15, 1.35), (0.8, 1.95), (0.45, 2.55)]
        right = []
        for x, z in steps:
            right += [(x, z), (x - 0.35, z)] if x > 0.45 else [(x, z)]
        right = [(1.5, 0.75), (1.15, 0.75), (1.15, 1.35), (0.8, 1.35), (0.8, 1.95), (0.45, 1.95), (0.45, 2.55)]
        outl = pts + right + [(-x, z) for x, z in right[::-1]]
        self._gable(outl, outl[2:], 1.0)
        for x in (-0.0,):
            lump((0, -0.03, 2.72), 0.12, 'city_trim', 1)
            cyl(0, 0.0, 2.6, 2.66, 0.08, 0.06, 'city_trim', 8)
        for x, z in right[0:-1:2]:
            lump((x - 0.1, 0.12, z + 0.14), 0.07, 'city_trim')
            lump((-x + 0.1, 0.12, z + 0.14), 0.07, 'city_trim')

    def roof_b(self, far):
        """Bell gable: S-curved sides with scrolls at the foot, a small pediment on top, and a hoist beam with its hook."""
        right = [(1.42, 0.35), (1.25, 0.45), (1.0, 0.6)]
        for i in range(1, 9):
            t = i / 8
            right.append((1.0 - 0.45 * t, 0.6 + 2.0 * t - 0.18 * math.sin(2 * math.pi * t)))
        right += [(0.55, 2.7), (0.45, 2.85)]
        top = [(0.45, 3.0), (0.0, 3.3)]
        outl = [(-W, 0.0), (W, 0.0)] + right + top + [(-x, z) for x, z in top[:-1][::-1]] + [(-x, z) for x, z in right[::-1]]
        self._gable(outl, outl[2:], 0.9)
        for s in (1, -1):
            tk.arc('scroll', (s * 1.28, -0.06, 0.38), 0.12, 0, 330, 0.035, material=M('city_trim'), steps=10, segs=6)
        # hoist beam with a pulley hook, above the window
        box(-0.07, -0.95, 2.2, 0.07, 0.3, 2.36, 'wood_city', bev=0.015)
        cyl(0.0, -0.88, 2.0, 2.2, 0.012, 0.012, 'metal_city', 5)
        tk.arc('hook', (0.0, -0.88, 1.95), 0.05, 180, 450, 0.012, material=M('metal_city'), plane='yz', steps=8, segs=4)


# ================================================================ PORT: brick warehouses, loading doors, hoists, arched windows

def planks(x0, x1, z0, z1, y, mat, n, brace=True):
    """A planked timber leaf on the plane y (front at y - 0.06): boards with grooves, ledges and a Z brace."""
    out = [box(x0, y - 0.05, z0, x1, y, z1, mat)]
    for i in range(1, n):
        x = x0 + (x1 - x0) * i / n
        out.append(box(x - 0.008, y - 0.055, z0 + 0.02, x + 0.008, y - 0.05, z1 - 0.02, 'wood_city'))
    for z in (z0 + 0.25, z1 - 0.25):
        out.append(box(x0 + 0.04, y - 0.085, z - 0.06, x1 - 0.04, y - 0.05, z + 0.06, mat))
    if brace:
        out.append(rod((x0 + 0.12, y - 0.068, z0 + 0.3), (x1 - 0.12, y - 0.068, z1 - 0.3), 0.035, mat, 4))
    return out


@style('port')
class Port:
    def piers(self, h, ground):
        """Half brick piers at both edges (neighbours make them whole), on stone bases."""
        for s in (-1, 1):
            a, b = (-W, -W + 0.2) if s < 0 else (W - 0.2, W)
            box(a, -0.08, 0.0, b, 0.0, h, 'city_wall')
            if ground:
                box(a, -0.12, 0.0, b, 0.0, 0.5, 'stone_city', bev=0.0)
        if ground:
            hrun(-W + 0.2, W - 0.2, 0.0, [(0, 0), (0, 0.05), (0.45, 0.05), (0.5, 0.02), (0.5, 0)], 'stone_city', caps=True)

    def arch_window(self, o, cols, rows):
        """Iron window of many small panes under a segmental brick arch with a stone keystone and sill."""
        frame(o, 0.06, 0.05, 'metal_city')
        glass(o)
        zs = o['z1'] - o['rise']
        xs = [o['x0'] + (o['x1'] - o['x0']) * k / cols for k in range(1, cols)]
        hz = [o['z0'] + (zs - o['z0']) * k / rows for k in range(1, rows)]
        bars(o, xs=xs, zs=hz, w=0.025, dep=0.03, mat='metal_city')
        sweep(arcpts(o, 7), [(0, 0), (0, 0.035), (0.2, 0.035), (0.2, 0)], 'city_trim')
        xc = (o['x0'] + o['x1']) / 2
        prism([(xc - 0.07, o['z1'] - 0.02), (xc + 0.07, o['z1'] - 0.02), (xc + 0.1, o['z1'] + 0.24), (xc - 0.1, o['z1'] + 0.24)], -0.06, 0.0, 'stone_city', 'y')
        box(o['x0'] - 0.1, -0.09, o['z0'] - 0.1, o['x1'] + 0.1, 0.0, o['z0'], 'stone_city', bev=0.015)

    def far(self, h, ops_, extra=(), ground=False):
        it = [(-W, -0.08, 0.0, -W + 0.2, 0.0, h, 'city_wall'), (W - 0.2, -0.08, 0.0, W, 0.0, h, 'city_wall')]
        for o in ops_:
            it.append((o['x0'] - 0.12, o['x1'] + 0.12, o['z0'], o['z1'] + 0.15, 'city_trim', -0.012))
            it.append((o['x0'], o['x1'], o['z0'], o['z1'] - o['rise'] * 0.4, o.get('m', 'city_glass'), -0.022))
        if ground:
            it.append((-W + 0.2, W - 0.2, 0.0, 0.5, 'stone_city', -0.02))
        return far_wall(h, it + list(extra))

    # -- walls
    def u_window(self, far):
        o = op(-0.75, 0.75, 0.8, 2.75, 0.25, 0.2)
        if far:
            return self.far(HU, [o])
        shell(HU, [o])
        self.piers(HU, False)
        self.arch_window(o, 5, 5)

    def u_window2(self, far):
        """A loading door: planked double doors, a chain across, the hoist beam with its pulley above."""
        o = op(-0.7, 0.7, 0.1, 2.55, 0.2, 0.18)
        if far:
            return self.far(HU, [dict(o, m='wood_city')], [(-0.07, -0.85, 2.85, 0.07, 0.0, 3.05, 'wood_city')])
        shell(HU, [o])
        self.piers(HU, False)
        d = o['d']
        zs = o['z1'] - o['rise']
        planks(-0.7, -0.01, 0.1, zs, d, 'paint_city_door', 4)
        planks(0.01, 0.7, 0.1, zs, d, 'paint_city_door', 4, brace=True)
        poly([(x, d, z) for x, z in arcpts(o, 7)], 'wood_city')
        for x in (-0.66, 0.66):
            for z in (0.5, 2.0):
                box(min(x, x * 0.55), d - 0.095, z, max(x, x * 0.55), d - 0.075, z + 0.05, 'metal_city')
        sweep(arcpts(o, 7), [(0, 0), (0, 0.035), (0.2, 0.035), (0.2, 0)], 'city_trim')
        box(-0.82, -0.1, 0.0, 0.82, 0.0, 0.1, 'stone_city', bev=0.015)
        for x in (-0.76, 0.76):
            cyl(x, -0.04, 0.95, 1.05, 0.025, 0.025, 'metal_city', 6)
        tube([(-0.76, -0.06, 1.0)] + [(-0.76 + 1.52 * t / 8, -0.08, 1.0 - 0.18 * math.sin(math.pi * t / 8)) for t in range(1, 8)] + [(0.76, -0.06, 1.0)], 0.014, 'metal_city', 4)
        # hoist beam and pulley
        box(-0.08, -0.9, 2.85, 0.08, 0.0, 3.05, 'wood_city', bev=0.015)
        box(-0.12, -0.04, 2.75, 0.12, 0.0, 3.12, 'metal_city')
        tk.lathe('pulley', [(0.0, -0.03), (0.1, -0.03), (0.08, 0.0), (0.1, 0.03), (0.0, 0.03)], (0, -0.75, 2.72), material=M('metal_city'), segs=12, axis='x', resample=0)
        rod((-0.05, -0.75, 2.85), (-0.05, -0.75, 2.72), 0.012, 'metal_city', 4)
        rod((0.05, -0.75, 2.85), (0.05, -0.75, 2.72), 0.012, 'metal_city', 4)
        tube([(0.0, -0.65, 2.72), (0.0, -0.65, 1.6)], 0.012, 'wood_city', 5)
        tk.arc('hook', (0.0, -0.65, 1.52), 0.06, 180, 440, 0.014, material=M('metal_city'), plane='yz', steps=8, segs=4)

    def u_balcony(self, far):
        """A loading gallery: open loading doors, a steel platform hung on tie rods, pipe railings."""
        o = op(-0.65, 0.65, 0.12, 2.5, 0.2, 0.2)
        if far:
            return self.far(HU, [dict(o, m='metal_city')], [(-1.25, -1.1, 0.0, 1.25, 0.0, 0.12, 'metal_city'),
                                                             (-1.25, -1.1, 0.12, 1.25, -1.08, 1.05, 'metal_city')])
        shell(HU, [o])
        self.piers(HU, False)
        d = o['d']
        poly([(x, d, z) for x, z in outline(o)], 'metal_city')            # the dark warehouse inside
        planks(-1.27, -0.73, 0.15, 2.3, -0.005, 'paint_city_door', 3, brace=False)    # the leaves swung open flat on the wall
        planks(0.73, 1.27, 0.15, 2.3, -0.005, 'paint_city_door', 3, brace=False)
        sweep(arcpts(o, 7), [(0, 0), (0, 0.035), (0.2, 0.035), (0.2, 0)], 'city_trim')
        # platform: chequer plate on an angle frame, tie rods up to the wall
        box(-1.25, -1.1, 0.0, 1.25, 0.0, 0.12, 'metal_city')
        box(-1.25, -1.1, 0.12, 1.25, 0.0, 0.135, 'metal_city')
        for x in (-1.2, 1.2):
            rod((x, -1.08, 0.13), (x * 0.9, 0.0, 2.75), 0.016, 'metal_city', 5)
            box(x * 0.9 - 0.06, -0.02, 2.7, x * 0.9 + 0.06, 0.0, 2.82, 'metal_city')
        for x in (-1.22, 1.22):
            for y in (-0.05, -1.07):
                rod((x, y, 0.13), (x, y, 1.05), 0.022, 'metal_city', 6)
        rod((-1.22, -1.07, 1.05), (1.22, -1.07, 1.05), 0.024, 'metal_city', 6)
        rod((-1.22, -1.07, 0.6), (1.22, -1.07, 0.6), 0.018, 'metal_city', 6)
        for x in (-1.22, 1.22):
            rod((x, -0.05, 1.05), (x, -1.07, 1.05), 0.024, 'metal_city', 6)
            rod((x, -0.05, 0.6), (x, -1.07, 0.6), 0.018, 'metal_city', 6)
        for x in (-0.4, 0.4):
            rod((x, -1.07, 0.13), (x, -1.07, 1.05), 0.018, 'metal_city', 6)
        box(-1.0, -0.6, 0.135, -0.5, -0.1, 0.5, 'wood_city', bev=0.02)        # a crate waiting
        box(-0.95, -0.65, 0.5, -0.55, -0.15, 0.8, 'wood_city', bev=0.02)

    def g_window(self, far):
        o = op(-0.75, 0.75, 1.0, 3.25, 0.28, 0.22)
        if far:
            return self.far(HG, [o], ground=True)
        shell(HG, [o])
        self.piers(HG, True)
        self.arch_window(o, 5, 6)
        for i in range(6):
            x = -0.75 + 1.5 * (i + 0.5) / 6
            rod((x, 0.04, 1.0), (x, 0.04, 2.1), 0.013, 'metal_city', 4)
        rod((-0.75, 0.04, 1.9), (0.75, 0.04, 1.9), 0.013, 'metal_city', 4)

    def g_door(self, far):
        """Cart entrance: a big segmental arch, planked doors with iron straps and a wicket door, guard stones."""
        o = op(-1.05, 1.05, 0.0, 3.35, 0.4, 0.25)
        if far:
            return self.far(HG, [dict(o, m='paint_city_door')], ground=True)
        shell(HG, [o])
        self.piers(HG, True)
        d = o['d']
        zs = o['z1'] - o['rise']
        prism(outline(o, 9), d - 0.05, d, 'paint_city_door', 'y')
        for i in range(1, 8):
            x = -1.05 + 2.1 * i / 8
            box(x - 0.008, d - 0.06, 0.02, x + 0.008, d - 0.05, top_at(o, x) - 0.02, 'wood_city')
        box(-0.012, d - 0.09, 0.0, 0.012, d - 0.05, 3.35, 'metal_city')
        for z in (0.35, 1.5, 2.65):
            box(-1.0, d - 0.075, z, -0.06, d - 0.05, z + 0.07, 'metal_city')
            box(0.06, d - 0.075, z, 1.0, d - 0.05, z + 0.07, 'metal_city')
        sweep([(0.2, 0.05), (0.8, 0.05), (0.8, 1.95), (0.2, 1.95)], [(0, 0), (0, 0.025), (-0.04, 0.025), (-0.04, 0)], 'paint_city_door', closed=True, y0=d - 0.05)
        lump((0.28, d - 0.1, 1.0), 0.03, 'metal_city')
        sweep(arcpts(o, 9), [(0, 0), (0, 0.04), (0.26, 0.04), (0.26, 0)], 'city_trim')
        for s in (-1, 1):
            box(min(s * 1.05, s * 1.27), -0.05, zs - 0.25, max(s * 1.05, s * 1.27), 0.0, zs, 'stone_city', bev=0.01)
            tk.lathe('guard', [(0.0, 0.0), (0.16, 0.0), (0.15, 0.4), (0.1, 0.6), (0.0, 0.65)], (s * 1.12, -0.12, 0.0), material=M('stone_city'), segs=10, resample=0)
        prism([(-0.1, o['z1'] - 0.02), (0.1, o['z1'] - 0.02), (0.13, o['z1'] + 0.3), (-0.13, o['z1'] + 0.3)], -0.07, 0.0, 'stone_city', 'y')
        lantern(0.0, -0.3, 3.55)

    def g_shop(self, far):
        """A ship chandler's: arched timber shopfront with small panes, a door to one side, a hanging sign."""
        o = op(-1.1, 1.1, 0.0, 3.3, 0.4, 0.22)
        if far:
            return self.far(HG, [o], [(-1.1, -0.05, 0.0, 1.1, 0.0, 0.6, 'wood_city'), (1.2, -0.9, 2.4, 1.24, -0.2, 2.9, 'city_accent')], ground=True)
        shell(HG, [o])
        self.piers(HG, True)
        d = o['d']
        sweep(outline(o, 9), [(0, 0), (0, 0.06), (-0.08, 0.06), (-0.08, 0)], 'wood_city', closed=True, y0=d)
        glass(o)
        box(-1.1, d - 0.08, 0.0, 0.25, d, 0.6, 'wood_city', bev=0.015)
        box(0.25, d - 0.08, 0.0, 0.35, d, 2.9, 'wood_city')
        box(-1.1, d - 0.08, 2.4, 1.1, d, 2.48, 'wood_city')
        for k in range(1, 4):
            x = -1.1 + 1.35 * k / 4
            box(x - 0.015, d - 0.05, 0.6, x + 0.015, d - 0.01, 2.4, 'wood_city')
        box(-1.1, d - 0.05, 1.5, 0.25, d - 0.01, 1.53, 'wood_city')
        for k in range(1, 6):
            x = -1.1 + 2.2 * k / 6
            box(x - 0.012, d - 0.05, 2.48, x + 0.012, d - 0.01, top_at(o, x), 'wood_city')
        box(0.35, d - 0.1, 0.0, 1.1, d - 0.03, 1.0, 'paint_city_door', bev=0.012)
        sweep([(0.35, 1.0), (1.1, 1.0), (1.1, 2.4), (0.35, 2.4)], [(0, 0), (0, 0.05), (-0.07, 0.05), (-0.07, 0)], 'paint_city_door', closed=True, y0=d - 0.04)
        sweep(arcpts(o, 9), [(0, 0), (0, 0.04), (0.22, 0.04), (0.22, 0)], 'city_trim')
        # hanging sign on a scrolled iron bracket from the pier
        rod((1.3, -0.08, 3.0), (1.3, -0.95, 3.0), 0.018, 'metal_city', 5)
        tk.arc('br', (1.3, -0.3, 2.78), 0.22, 90, 200, 0.012, material=M('metal_city'), plane='yz', steps=6, segs=4)
        for y in (-0.3, -0.85):
            rod((1.3, y, 3.0), (1.3, y, 2.9), 0.006, 'metal_city', 4)
        box(1.27, -0.9, 2.35, 1.33, -0.25, 2.9, 'city_accent', bev=0.015)

    # -- corners: a heavier brick pier on a stone base, a corbel near the top
    def _corner(self, h, far, ground):
        if far:
            return far_corner(h, 0.14, 0.3, 'city_wall')
        prism(rounded_l(0.14, 0.3, 0.02, 1), 0.5 if ground else 0.0, h, 'city_wall', 'z')
        if ground:
            prism(rounded_l(0.18, 0.33, 0.03, 1), 0.0, 0.5, 'stone_city', 'z')
            corner_run([(0, 0), (0, 0.22), (0.06, 0.2), (0.06, 0)], 0.5, 'stone_city')
        else:
            prism(rounded_l(0.17, 0.33, 0.02, 1), h - 0.3, h - 0.18, 'city_wall', 'z')
            prism(rounded_l(0.2, 0.34, 0.02, 1), h - 0.18, h, 'city_wall', 'z')

    def g_corner(self, far):
        self._corner(HG, far, True)

    def u_corner(self, far):
        self._corner(HU, far, False)

    # -- corbelled brick cornice and a parapet with stone coping
    def top(self, far):
        if far:
            return far_run([(0, 0), (0, 0.1), (0.4, 0.22), (1.1, 0.2), (1.1, -0.25), (0, -0.25)], 'city_wall')
        for i in range(10):
            x = -1.35 + i * 0.3
            for k, (a, b) in enumerate(((0.0, 0.08), (0.08, 0.16), (0.16, 0.24))):
                box(x - 0.06 - 0.01 * k, -0.06 - 0.05 * k, a, x + 0.06 + 0.01 * k, 0.0, b, 'city_wall')
        hrun(-W, W, 0.24, [(0, 0), (0, 0.2), (0.12, 0.2), (0.12, 0)], 'city_wall')
        hrun(-W, W, 0.36, [(0, 0), (0, 0.14), (0.66, 0.14), (0.66, -0.25), (0, -0.25)], 'city_wall')
        hrun(-W, W, 1.02, [(0, -0.28), (0, 0.18), (0.05, 0.18), (0.1, 0.12), (0.1, -0.28)], 'stone_city')

    def top_corner(self, far):
        if far:
            return corner_run([(0, 0), (0, 0.1), (0.4, 0.22), (1.1, 0.2), (1.1, 0)], 0.0, 'city_wall')
        prism(rounded_l(0.24, 0.3, 0.02, 1), 0.0, 1.12, 'city_wall', 'z')
        prism(rounded_l(0.28, 0.33, 0.03, 1), 1.12, 1.22, 'stone_city', 'z')
        prism(rounded_l(0.2, 0.2, 0.06, 3), 1.22, 1.38, 'stone_city', 'z')

    # -- on the roof
    def roof_a(self, far):
        """A lucam: a timber hoist housing with a pitched roof standing out over the street, its beam and pulley."""
        w, d0, d1, h = 1.6, -1.0, 0.8, 1.8
        box(-w / 2, d0, 0.0, w / 2, d1, h, 'wood_city', bev=0.02)
        for i in range(1, 8):
            x = -w / 2 + w * i / 8
            box(x - 0.01, d0 - 0.012, 0.05, x + 0.01, d0, h - 0.05, 'wood_city')
        planks(-0.5, 0.5, 0.15, 1.5, d0, 'paint_city_door', 4)
        # pitched roof: two slopes and a ridge, gable to the front
        rh = 0.7
        for s in (-1, 1):
            prism([(0.0, h + rh), (s * (w / 2 + 0.12), h - 0.06), (s * (w / 2 + 0.12), h - 0.12), (0.0, h + rh - 0.06)], d0 - 0.15, d1 + 0.1, 'ceramic_city_roof', 'y')
        rod((0, d0 - 0.15, h + rh), (0, d1 + 0.1, h + rh), 0.05, 'ceramic_city_roof', 6)
        prism([(-w / 2, h), (w / 2, h), (0.0, h + rh - 0.05)], d0 - 0.01, d0 + 0.03, 'wood_city', 'y')
        box(-0.08, d0 - 0.75, h - 0.05, 0.08, d1, h + 0.12, 'wood_city', bev=0.015)
        tk.lathe('pulley', [(0.0, -0.03), (0.12, -0.03), (0.09, 0.0), (0.12, 0.03), (0.0, 0.03)], (0, d0 - 0.6, h - 0.2), material=M('metal_city'), segs=12, axis='x', resample=0)
        rod((0, d0 - 0.6, h - 0.05), (0, d0 - 0.6, h - 0.2), 0.012, 'metal_city', 4)
        tube([(0.0, d0 - 0.48, h - 0.2), (0.0, d0 - 0.48, 0.45)], 0.012, 'wood_city', 5)
        tk.arc('hook', (0.0, d0 - 0.48, 0.38), 0.06, 180, 440, 0.014, material=M('metal_city'), plane='yz', steps=8, segs=4)

    def roof_b(self, far):
        """A riveted iron water tank on a braced steel stand."""
        R, z0, H = 0.9, 1.3, 1.4
        for x in (-0.7, 0.7):
            for y in (-0.7, 0.7):
                box(x - 0.05, y - 0.05, 0.0, x + 0.05, y + 0.05, z0, 'metal_city')
                box(x - 0.12, y - 0.12, 0.0, x + 0.12, y + 0.12, 0.06, 'metal_city')
        for a, b in (((-0.7, -0.7), (0.7, -0.7)), ((0.7, -0.7), (0.7, 0.7)), ((0.7, 0.7), (-0.7, 0.7)), ((-0.7, 0.7), (-0.7, -0.7))):
            rod((a[0], a[1], 0.1), (b[0], b[1], z0 - 0.1), 0.015, 'metal_city', 4)
            rod((b[0], b[1], 0.1), (a[0], a[1], z0 - 0.1), 0.015, 'metal_city', 4)
            rod((a[0], a[1], z0), (b[0], b[1], z0), 0.04, 'metal_city', 4)
        tk.lathe('tank', [(0.0, z0), (R, z0), (R, z0 + H), (R + 0.04, z0 + H + 0.02), (R * 0.2, z0 + H + 0.25), (0.0, z0 + H + 0.25)], (0, 0, 0),
                 material=M('paint_city_shutter'), segs=20, resample=0)
        for z in (z0 + 0.35, z0 + 0.7, z0 + 1.05):
            tk.lathe('band', [(R - 0.01, z), (R + 0.02, z), (R + 0.02, z + 0.04), (R - 0.01, z + 0.04)], (0, 0, 0), material=M('metal_city'), segs=20, resample=0, closed=True)
        for i in range(9):
            z = z0 + 0.12 + i * 0.15
            rod((-0.18, -R - 0.08, z), (0.18, -R - 0.08, z), 0.012, 'metal_city', 4)
        for x in (-0.18, 0.18):
            rod((x, -R - 0.08, 0.2), (x, -R - 0.08, z0 + H + 0.1), 0.018, 'metal_city', 5)


# ================================================================ TALL: slender towers of the centre: fins, tall windows, setbacks

RUST = [(0, 0), (0.03, 0.025), (0.45, 0.025), (0.48, 0)]


def chevrons(x0, x1, z0, z1, n, mat='city_trim', y=0.0):
    """A relief of zig-zags on a spandrel panel."""
    w = (x1 - x0) / n
    top = [(x0 + w * i / 2, z1 if i % 2 == 0 else z1 - (z1 - z0) * 0.55) for i in range(2 * n + 1)]
    bot = [(x, z - (z1 - z0) * 0.45) for x, z in top]
    return prism(bot + top[::-1], y - 0.025, y, mat, 'y')


@style('tall')
class Tall:
    def fins(self, h, mid=(0.0,), dep=0.22, w=0.24):
        """Piers rising the full height: half ones at both edges (neighbours complete them), whole ones at mid."""
        for x in mid:
            prism([(x - w / 2, 0.0), (x - w / 2, -dep + 0.04), (x - w / 2 + 0.04, -dep), (x + w / 2 - 0.04, -dep), (x + w / 2, -dep + 0.04), (x + w / 2, 0.0)], 0, h, 'city_trim', 'z')
        for s in (-1, 1):
            a = s * W
            b = s * (W - w / 2)
            prism([(min(a, b), 0.0), (min(a, b), -dep), (max(a, b), -dep), (max(a, b), 0.0)], 0, h, 'city_trim', 'z')

    def win(self, o, transom=True, cols=1):
        frame(o, 0.05, 0.04, 'metal_city')
        glass(o)
        zs = [o['z1'] - 0.45] if transom else []
        xs = [o['x0'] + (o['x1'] - o['x0']) * k / (cols + 1) for k in range(1, cols + 1)]
        bars(o, xs=xs, zs=zs, w=0.035, dep=0.035, mat='metal_city')

    def far(self, h, wins, mid=(0.0,), extra=()):
        it = [(-W, -0.22, 0.0, -W + 0.12, 0.0, h, 'city_trim'), (W - 0.12, -0.22, 0.0, W, 0.0, h, 'city_trim')]
        for x in mid:
            it.append((x - 0.12, -0.22, 0.0, x + 0.12, 0.0, h, 'city_trim'))
        for o in wins:
            it.append((o['x0'], o['x1'], o['z0'], o['z1'], 'city_glass', -0.02))
        return far_wall(h, it + list(extra))

    def rust(self, ranges, top=3.5):
        for x0, x1 in ranges:
            z = 0.0
            while z < top - 0.01:
                hrun(x0, x1, z, RUST, 'city_wall', caps=True)
                z += 0.5
        hrun(-W, W, 3.55, [(0, 0), (0, 0.04), (0.2, 0.06), (0.3, 0.14), (0.45, 0.14), (0.45, 0)], 'city_trim')

    # -- walls
    def u_window(self, far):
        a = op(-1.22, -0.26, 0.55, 2.95, 0.0, 0.12)
        b = op(0.26, 1.22, 0.55, 2.95, 0.0, 0.12)
        if far:
            return self.far(HU, [a, b])
        shell(HU, [a, b])
        self.fins(HU)
        for o in (a, b):
            self.win(o)
            chevrons(o['x0'] + 0.08, o['x1'] - 0.08, 0.12, 0.42, 4)
            box(o['x0'], -0.05, 0.45, o['x1'], 0.0, 0.55, 'city_trim', bev=0.01)

    def u_window2(self, far):
        ws = [op(-1.28, -0.58, 0.5, 2.95, 0.0, 0.12), op(-0.35, 0.35, 0.5, 2.95, 0.0, 0.12), op(0.58, 1.28, 0.5, 2.95, 0.0, 0.12)]
        if far:
            return self.far(HU, ws, mid=(-0.465, 0.465))
        shell(HU, ws)
        self.fins(HU, mid=())
        for x in (-0.465, 0.465):
            flutes(x - 0.11, x + 0.11, 0.0, HU, 0.16, 3, 'city_trim')
        for o in ws:
            self.win(o, cols=0)
            box(o['x0'], -0.04, 0.4, o['x1'], 0.0, 0.5, 'city_trim', bev=0.01)
            box(o['x0'] + 0.06, -0.02, 0.1, o['x1'] - 0.06, 0.0, 0.34, 'city_trim', bev=0.008)

    def u_balcony(self, far):
        o = op(-0.55, 0.55, 0.18, 2.9, 0.0, 0.14)
        if far:
            return self.far(HU, [o], mid=(), extra=[(-1.05, -0.65, 0.0, 1.05, 0.0, 1.05, 'city_trim')])
        shell(HU, [o])
        self.fins(HU, mid=())
        self.win(o, cols=1)
        surround(o, 0.16, 0.05, closed=False)
        hrun(-0.8, 0.8, 3.0, [(0, 0), (0, 0.06), (0.06, 0.1), (0.12, 0.1), (0.12, 0)], 'city_trim', caps=True)
        # a stone balcony with turned balusters
        box(-1.05, -0.65, 0.0, 1.05, 0.0, 0.18, 'city_trim', bev=0.03)
        box(-1.05, -0.65, 0.95, 1.05, -0.47, 1.05, 'city_trim', bev=0.015)
        for s in (-1, 1):
            box(s * 1.05 - (0.18 if s > 0 else 0), -0.65, 0.95, s * 1.05 + (0.18 if s < 0 else 0), 0.0, 1.05, 'city_trim', bev=0.015)
            box(s * 0.97 - 0.08, -0.65, 0.18, s * 0.97 + 0.08, -0.47, 0.95, 'city_trim')
        prof = [(0.0, 0.0), (0.055, 0.0), (0.055, 0.06), (0.035, 0.1), (0.07, 0.35), (0.03, 0.6), (0.045, 0.66), (0.045, 0.77), (0.0, 0.77)]
        for i in range(11):
            x = -0.78 + 1.56 * i / 10
            tk.lathe('bal', prof, (x, -0.56, 0.18), material=M('city_trim'), segs=8, resample=0)
        for y in (-0.33, -0.12):
            for s in (-1, 1):
                tk.lathe('bal', prof, (s * 0.97, y, 0.18), material=M('city_trim'), segs=8, resample=0)

    def g_window(self, far):
        o = op(-0.72, 0.72, 0.65, 3.25, 0.0, 0.18)
        if far:
            return self.far(HG, [o], mid=(), extra=[(-W, W, 3.55, 3.8, 'city_trim', -0.03)])
        shell(HG, [o])
        self.fins(HG, mid=())
        self.rust([(-W + 0.12, -0.9), (0.9, W - 0.12)])
        self.win(o, cols=1)
        surround(o, 0.18, 0.06)
        prism([(-0.12, 3.2), (0.12, 3.2), (0.17, 3.55), (-0.17, 3.55)], -0.09, 0.0, 'city_trim', 'y')
        for i in range(7):
            x = -0.72 + 1.44 * (i + 0.5) / 7
            rod((x, 0.04, 0.65), (x, 0.04, 1.5), 0.012, 'metal_city', 4)
        rod((-0.72, 0.04, 1.45), (0.72, 0.04, 1.45), 0.02, 'metal_city', 4)
        for i in range(6):
            x = -0.72 + 1.44 * (i + 0.5) / 6
            tk.arc('g', (x, 0.04, 1.45), 0.11, 0, 180, 0.009, material=M('metal_city'), steps=6, segs=4)

    def g_door(self, far):
        o = op(-0.8, 0.8, 0.0, 3.3, 0.0, 0.25)
        if far:
            return self.far(HG, [o], mid=(), extra=[(-1.2, -1.0, 3.38, 1.2, 0.0, 3.55, 'city_accent')])
        shell(HG, [o])
        self.fins(HG, mid=())
        self.rust([(-W + 0.12, -1.12), (1.12, W - 0.12)])
        d = o['d']
        # fluted stone jambs, a stepped lintel
        for s in (-1, 1):
            flutes(min(s * 0.8, s * 1.1), max(s * 0.8, s * 1.1), 0.0, 3.3, 0.08, 3, 'city_trim')
        prism([(-1.12, 3.3), (1.12, 3.3), (1.12, 3.5), (0.6, 3.5), (0.6, 3.6), (0.3, 3.6), (0.3, 3.7), (-0.3, 3.7), (-0.3, 3.6), (-0.6, 3.6), (-0.6, 3.5), (-1.12, 3.5)], -0.1, 0.0, 'city_trim', 'y')
        # bronze doors with glass, a sunburst grille in the transom
        frame(o, 0.06, 0.05, 'metal_city')
        glass(o)
        bars(o, xs=[0.0], zs=[2.5], w=0.07, dep=0.05, mat='metal_city')
        for x0, x1 in ((-0.74, -0.04), (0.04, 0.74)):
            box(x0, d - 0.07, 0.0, x1, d - 0.03, 0.35, 'metal_city', bev=0.01)
            box(x0 + 0.05, d - 0.08, 1.1, x1 - 0.05, d - 0.06, 1.16, 'metal_city')
        for i in range(9):
            a = math.pi * (i + 0.5) / 9
            rod((0.0, d - 0.03, 2.55), (0.74 * math.cos(a), d - 0.03, 2.55 + 0.7 * math.sin(a)), 0.011, 'metal_city', 4)
        tk.arc('sun', (0.0, d - 0.03, 2.55), 0.22, 0, 180, 0.018, material=M('metal_city'), steps=8, segs=4)
        # the marquee: a thin canopy on chains, with an accent edge
        box(-1.2, -1.0, 3.38, 1.2, 0.0, 3.5, 'city_trim', bev=0.02)
        hrun(-1.2, 1.2, 3.39, [(0, 0), (0, 0.04), (0.1, 0.04), (0.1, 0)], 'city_accent', caps=True, y0=-1.0)
        for x in (-1.0, 1.0):
            rod((x, -0.9, 3.5), (x * 0.9, 0.0, 3.85), 0.012, 'metal_city', 4)
        box(-1.0, -0.4, 0.0, 1.0, 0.0, 0.1, 'stone_city', bev=0.015)

    def g_shop(self, far):
        o = op(-1.1, 1.1, 0.0, 2.9, 0.0, 0.2)
        if far:
            return self.far(HG, [o], mid=(), extra=[(-1.3, -0.06, 3.0, 1.3, 0.0, 3.45, 'city_accent'), (-1.28, 1.28, 0.0, 3.0, 'stone_city', -0.01)])
        shell(HG, [o])
        self.fins(HG, mid=())
        d = o['d']
        sweep(head_path(o), [(0, 0), (0, 0.06), (0.16, 0.06), (0.18, 0.03), (0.18, 0)], 'stone_city')
        frame(o, 0.05, 0.05, 'metal_city')
        glass(o)
        bars(o, xs=[-0.35, 0.35], zs=[2.35], w=0.05, dep=0.05, mat='metal_city')
        box(-1.1, d - 0.07, 0.0, -0.35, d, 0.5, 'stone_city', bev=0.012)
        box(0.35, d - 0.07, 0.0, 1.1, d, 0.5, 'stone_city', bev=0.012)
        box(-0.33, d - 0.08, 1.05, 0.33, d - 0.05, 1.1, 'metal_city')
        box(-1.3, -0.07, 3.02, 1.3, 0.0, 3.45, 'city_accent', bev=0.012)
        for x in (-1.0, -0.5, 0.0, 0.5, 1.0):
            box(x - 0.05, -0.1, 3.1, x + 0.05, -0.07, 3.37, 'metal_city')
        self.rust([], 0.0)

    # -- corners: a chamfered pier with a slim fin on its nose
    def _corner(self, h, far, ground):
        if far:
            return prism(rounded_l(0.24, 0.3, 0.12, 1), 0, h, 'city_trim', 'z')
        prism(rounded_l(0.22, 0.3, 0.12, 1), 0, h, 'city_trim', 'z')
        f = [(-0.12, -0.1), (-0.21, -0.19), (-0.19, -0.21), (-0.1, -0.12)]
        prism(f, 0, h, 'city_trim', 'z')
        if ground:
            z = 0.0
            while z < 3.49:
                corner_run(RUST, z, 'city_wall')
                z += 0.5

    def g_corner(self, far):
        self._corner(HG, far, True)

    def u_corner(self, far):
        self._corner(HU, far, False)

    # -- setback crown: fins rise above the parapet with stepped heads
    def top(self, far):
        if far:
            prism([(-W, 0.0), (W, 0.0), (W, 1.3), (W - 0.12, 1.3), (W - 0.12, 0.85), (0.12, 0.85), (0.12, 1.3), (-0.12, 1.3), (-0.12, 0.85),
                   (-W + 0.12, 0.85), (-W + 0.12, 1.3), (-W, 1.3)], -0.12, 0.2, 'city_trim', 'y')
            return
        hrun(-W, W, 0.0, [(0, 0), (0, 0.05), (0.1, 0.12), (0.2, 0.12), (0.2, 0)], 'city_trim')
        prism([(-W, 0.2), (W, 0.2), (W, 0.85), (-W, 0.85)], -0.02, 0.2, 'city_wall', 'y')
        hrun(-W, W, 0.85, [(0, -0.22), (0, 0.06), (0.06, 0.06), (0.06, -0.22)], 'city_trim')
        for x in (-0.75, 0.75):
            chevrons(x - 0.5, x + 0.5, 0.35, 0.7, 4, y=-0.02)
        for x, w in ((0.0, 0.24), (-W + 0.06, 0.12), (W - 0.06, 0.12)):
            a, b = x - w / 2, x + w / 2
            prism([(a, 0.0), (b, 0.0), (b, 1.15), (b - w * 0.2, 1.15), (b - w * 0.2, 1.28), (a + w * 0.2, 1.28), (a + w * 0.2, 1.15), (a, 1.15)], -0.22, 0.0, 'city_trim', 'y')
            if w > 0.2:
                box(a + 0.07, -0.26, 1.28, b - 0.07, -0.08, 1.38, 'city_trim', bev=0.01)

    def top_corner(self, far):
        if far:
            return prism(rounded_l(0.24, 0.3, 0.12, 1), 0, 1.3, 'city_trim', 'z')
        corner_run([(0, 0), (0, 0.05), (0.1, 0.12), (0.2, 0.12), (0.2, 0)], 0.0, 'city_trim')
        prism(rounded_l(0.22, 0.3, 0.12, 1), 0, 1.15, 'city_trim', 'z')
        prism(rounded_l(0.16, 0.22, 0.09, 1), 1.15, 1.28, 'city_trim', 'z')
        prism(rounded_l(0.1, 0.14, 0.05, 1), 1.28, 1.4, 'city_trim', 'z')

    # -- on the roof
    def roof_a(self, far):
        """A timber water tank: staves, iron hoops, a conical cap, on a steel stand with a ladder."""
        R, z0, H = 1.0, 1.5, 1.7
        for x in (-0.75, 0.0, 0.75):
            box(x - 0.06, -0.9, z0 - 0.2, x + 0.06, 0.9, z0, 'metal_city')
        for x in (-0.75, 0.75):
            for y in (-0.75, 0.75):
                box(x - 0.06, y - 0.06, 0.0, x + 0.06, y + 0.06, z0 - 0.2, 'metal_city')
                box(x - 0.14, y - 0.14, 0.0, x + 0.14, y + 0.14, 0.08, 'metal_city')
            rod((x, -0.75, 0.15), (x, 0.75, z0 - 0.3), 0.015, 'metal_city', 4)
            rod((x, 0.75, 0.15), (x, -0.75, z0 - 0.3), 0.015, 'metal_city', 4)
        tk.lathe('tank', [(0.0, z0), (R * 0.97, z0), (R, z0 + 0.1), (R * 1.0, z0 + H), (R + 0.06, z0 + H + 0.05), (0.08, z0 + H + 0.75), (0.0, z0 + H + 0.75)],
                 (0, 0, 0), material=M('wood_city'), segs=20, resample=0, pleats=(20, 0.012))
        for z in (z0 + 0.2, z0 + 0.6, z0 + 1.0, z0 + 1.4):
            tk.lathe('hoop', [(R - 0.01, z), (R + 0.02, z), (R + 0.02, z + 0.035), (R - 0.01, z + 0.035)], (0, 0, 0), material=M('metal_city'), segs=20, resample=0, closed=True)
        lump((0, 0, z0 + H + 0.8), 0.07, 'metal_city')
        for i in range(12):
            z = 0.3 + i * 0.25
            rod((-0.2, -R - 0.1, z), (0.2, -R - 0.1, z), 0.012, 'metal_city', 4)
        for x in (-0.2, 0.2):
            rod((x, -R - 0.1, 0.1), (x, -R - 0.1, z0 + H + 0.2), 0.018, 'metal_city', 5)

    def roof_b(self, far):
        """A crown: three stepped octagonal tiers with tall windows and corner fins, a spire and a ball."""
        tiers = [(1.25, 0.0, 1.3), (0.9, 1.45, 1.05), (0.58, 2.65, 0.8)]
        for R, z, h in tiers:
            tk.lathe('tier', [(0.0, z), (R, z), (R, z + h), (R + 0.1, z + h), (R + 0.1, z + h + 0.15), (0.0, z + h + 0.15)], (0, 0, 0),
                     material=M('city_trim'), segs=8, resample=0)
            ap = R * math.cos(math.pi / 8)
            for i in range(8):
                a = 2 * math.pi * (i + 0.5) / 8
                c, s = math.cos(a), math.sin(a)
                tx, ty = -s, c
                hw = R * math.sin(math.pi / 8) * 0.55
                p = [(c * (ap + 0.004) + tx * u, s * (ap + 0.004) + ty * u, zz) for u, zz in ((-hw, z + 0.2), (hw, z + 0.2), (hw, z + h - 0.15), (-hw, z + h - 0.15))]
                poly(p, 'city_glass', (c, s, 0))
                a2 = 2 * math.pi * i / 8
                c2, s2 = math.cos(a2), math.sin(a2)
                rod((c2 * R, s2 * R, z), (c2 * R, s2 * R, z + h + 0.3), 0.05, 'city_trim', 4)
        tk.lathe('spire', [(0.0, 3.6), (0.3, 3.6), (0.22, 3.9), (0.04, 5.4), (0.0, 5.45)], (0, 0, 0), material=M('city_trim'), segs=8, resample=0)
        lump((0, 0, 5.5), 0.1, 'city_accent', 1)
