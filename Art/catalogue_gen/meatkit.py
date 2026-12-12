"""Meat, fish, bakery and Christmas things: the supermarket's joints, birds, trays of meat and fish and its bakery
(goods.py: packs 'whole', 'tray' and 'bakery'), the new kitchen things for the roast (mk_goods.py KITCHEN), and the
extra shapes of the cook_kit (kit_*, called from foodkit.cook_kit).

Everything is at its real size in metres, front towards -y, standing on z = 0. An item script is three lines:

    import cat_kit as K, meatkit
    tk = K.start('food_turkey'); meatkit.food_turkey(tk); K.finish()

Trays of meat: a plastic tray with a flange, the meat in it, a film drawn tight over the top (laid over the meat
like real cling film: it rests on what is under it and pulls straight between), and, for goods with a label, a 2:1
sticker on the film: its own faces with material label_food_<id>, UV 0..1 across it (u left to right, v bottom to
top as read from the front), showing labels/food_<id>.png when that picture exists.
"""
import bpy, bmesh, bisect, math, os, random
from mathutils import Vector, noise
from mathutils.bvhtree import BVHTree
import cat_kit as K
import tk as _tk
from foodkit import lump, pillow, vessel, prism, ground, turn, move, _map, _smooth_closed

tk = _tk
HERE = os.path.dirname(os.path.abspath(__file__))
LABELS = os.path.join(HERE, 'labels')


# ---------------------------------------------------------------------------------------------- helpers

def _c():
    return tk.col('item')


def _s01(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def _raw(name, bm, mats, c, angle=60):
    """A mesh object from a bmesh as built (faces kept the way they were made)."""
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    c.objects.link(ob)
    for m in (mats if isinstance(mats, (list, tuple)) else [mats]):
        me.materials.append(m)
    tk.autosmooth(ob, angle)
    return ob


def _tree(obs):
    bm = bmesh.new()
    for o in obs:
        bm.from_mesh(o.data)
    bm.normal_update()
    t = BVHTree.FromBMesh(bm)
    bm.free()
    return t


def _down(tree, x, y, top=5.0):
    hit = tree.ray_cast(Vector((x, y, top)), Vector((0, 0, -1)))
    return hit[0].z if hit[0] is not None else None


def _onto(tree, pts, lift):
    """Points pulled onto the nearest surface, lifted off it by `lift`."""
    out = []
    for p in pts:
        loc, nrm, i, d = tree.find_nearest(Vector(p))
        out.append(loc + nrm * lift if loc is not None else Vector(p))
    return out


def _round_from(tree, centre, axis_u, axis_v, n, lift, R=1.0):
    """A closed loop round a body: in the plane through `centre` spanned by axis_u and axis_v, cast in from far out at
    n angles; each point is where it meets the body, lifted out by `lift` (a string tied round a joint)."""
    c0, u, v = Vector(centre), Vector(axis_u).normalized(), Vector(axis_v).normalized()
    out = []
    for k in range(n):
        a = 2 * math.pi * k / n
        d = u * math.cos(a) + v * math.sin(a)
        hit = tree.ray_cast(c0 + d * R, -d)
        if hit[0] is not None:
            out.append(hit[0] + d * lift)
    return out


def _mats(ob, *more):
    for m in more:
        ob.data.materials.append(m)
    return ob


def _paint(ob, f):
    """Gives each face the material index f(centre, normal) says (None leaves it)."""
    for poly in ob.data.polygons:
        k = f(poly.center, poly.normal)
        if k is not None:
            poly.material_index = k
    return ob


def two_sided(ob, t, inner=None):
    """Gives a sheet (a bag, a sleeve) its other side, `t` inside the first; inner = material index for the inside
    of faces that had index 0 (others keep theirs). Open edges are closed over."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.normal_update()
    faces = list(bm.faces)
    edges = [e for e in bm.edges if len(e.link_faces) == 1]
    vm = {v: bm.verts.new(v.co - v.normal * t) for v in list(bm.verts)}
    for f in faces:
        nf = bm.faces.new([vm[v] for v in reversed(f.verts)])
        nf.material_index = inner if (inner is not None and f.material_index == 0) else f.material_index
        nf.smooth = f.smooth
    for e in edges:
        f = e.link_faces[0]
        a, b = e.verts
        # keep the winding the outer face has along this edge
        loop = [l for l in f.loops if l.edge == e][0]
        if loop.vert is not a:
            a, b = b, a
        try:
            nf = bm.faces.new((b, a, vm[a], vm[b]))
            nf.material_index = f.material_index
        except ValueError:
            pass
    bm.to_mesh(me)
    bm.free()
    me.update()
    return ob


def sweep_m(name, path, widths, depths, mats, c, matf=None, n=12, p=2.4, side=None, cap=True, angle=50, hold=False):
    """Like cat_kit.sweep without the smoothing of the path (give it dense points): ring i is a rounded rectangle
    `widths[i]` across and `depths[i]` the other way. matf(i, k) gives the material of the face between ring i and
    i + 1 at the k-th of n steps round (k = 0 is the +across side). hold=True keeps 'across' as near `side` as it
    can be at every ring (a strip wound round something) instead of carrying it along."""
    pts = [Vector(q) for q in path]
    m = len(pts)
    bm = bmesh.new()
    rings = []
    prev = None
    for i in range(m):
        t = pts[min(i + 1, m - 1)] - pts[max(i - 1, 0)]
        t = t.normalized() if t.length > 1e-9 else Vector((0, 0, 1))
        if prev is None or hold:
            s = Vector(side) if side is not None else Vector((0, 0, 1)).cross(t)
            if s.length < 0.3:
                s = Vector((1, 0, 0))
        else:
            s = prev.copy()
        s = s - t * s.dot(t)
        if s.length < 1e-6:
            s = Vector((0, 1, 0)) - t * t.y
        s = s.normalized()
        prev = s
        nrm = t.cross(s).normalized()
        ring = []
        for k in range(n):
            a = 2 * math.pi * k / n
            ca, sa = math.cos(a), math.sin(a)
            u = math.copysign(abs(ca) ** (2 / p), ca) * max(widths[i], 0.0002)
            v = math.copysign(abs(sa) ** (2 / p), sa) * max(depths[i], 0.0002)
            ring.append(bm.verts.new(pts[i] + s * u + nrm * v))
        rings.append(ring)
    for i in range(m - 1):
        r0, r1 = rings[i], rings[i + 1]
        for k in range(n):
            f = bm.faces.new((r0[k], r0[(k + 1) % n], r1[(k + 1) % n], r1[k]))
            if matf:
                f.material_index = matf(i, k)
    if cap in (True, 'start'):
        f = bm.faces.new(list(reversed(rings[0])))
        if matf:
            f.material_index = matf(0, 0)
    if cap in (True, 'end'):
        f2 = bm.faces.new(rings[-1])
        if matf:
            f2.material_index = matf(m - 2, 0)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return _raw(name, bm, mats, c, angle)


def dots(name, obs, count, r, mat, c, seed=0, lift=0.0003, where=None, sides=6):
    """Little flat spots scattered over the surfaces of `obs` (the pores of a bird's skin, enamel speckles), each a
    disc of radius about r lying on the face it lands on. where(point, normal) weights where they fall."""
    rnd = random.Random(seed)
    tris = []
    for o in obs:
        me = o.data
        for poly in me.polygons:
            vs = [me.vertices[k].co for k in poly.vertices]
            for k in range(1, len(vs) - 1):
                a, b, cc = vs[0], vs[k], vs[k + 1]
                area = (b - a).cross(cc - a).length / 2
                if where:
                    area *= where((a + b + cc) / 3, poly.normal)
                if area > 1e-12:
                    tris.append((area, a.copy(), b.copy(), cc.copy(), poly.normal.copy()))
    if not tris:
        return None
    cum, acc = [], 0.0
    for t in tris:
        acc += t[0]
        cum.append(acc)
    bm = bmesh.new()
    for _ in range(count):
        k = min(bisect.bisect(cum, rnd.random() * acc), len(tris) - 1)
        _, a, b, cc, n = tris[k]
        u, v = rnd.random(), rnd.random()
        if u + v > 1:
            u, v = 1 - u, 1 - v
        q = a + (b - a) * u + (cc - a) * v + n * lift
        t1 = n.orthogonal().normalized()
        t2 = n.cross(t1)
        rr = r * rnd.uniform(0.65, 1.35)
        sq = rnd.uniform(0.7, 1.0)
        ph = rnd.uniform(0, 6.28)
        bm.faces.new([bm.verts.new(q + (t1 * math.cos(ph + 2 * math.pi * j / sides) + t2 * math.sin(ph + 2 * math.pi * j / sides) * sq) * rr) for j in range(sides)])
    return _raw(name, bm, mat, c, 80)


def mottle(ob, mat, s=1.0, freq=4.0, cut=0.2, seed=0, keep=0):
    """Paints faces of material `keep` with `mat` in soft patches (skin that is not one even colour)."""
    if mat.name not in [m.name for m in ob.data.materials]:
        ob.data.materials.append(mat)
    k = [m.name for m in ob.data.materials].index(mat.name)
    off = Vector((seed * 3.1, 1.7 + seed, 0.4))
    for poly in ob.data.polygons:
        if poly.material_index == keep and noise.noise(poly.center / s * freq + off) > cut:
            poly.material_index = k
    return ob


# ---------------------------------------------------------------------------------------------- labels

def _good(iid):
    import goods as G
    for g in G.GOODS:
        if g['id'] == iid:
            return g
    return None


def label_mat(iid):
    """The material the label picture goes on: label_food_<id>, with the picture if it is there yet."""
    name = 'label_food_' + iid
    m = bpy.data.materials.get(name)
    if m:
        return m
    g = _good(iid)
    bg = g['label']['bg'] if g and g.get('label') else '#F4EFE6'
    m = tk.mat(name, bg, rough=0.45, paint=0.0)
    path = os.path.join(LABELS, 'food_%s.png' % iid)
    if os.path.exists(path):
        try:
            nt = m.node_tree
            bsdf = nt.nodes.get('Principled BSDF')
            im = nt.nodes.new('ShaderNodeTexImage')
            im.image = bpy.data.images.load(path, check_existing=True)
            nt.links.new(im.outputs['Color'], bsdf.inputs['Base Color'])
            print('[kit] label picture', path)
        except Exception as e:
            print('[kit] label picture not used:', e)
    return m


def sticker(iid, surf, cx, cy, w, c, rz=0.0, nx=8, ny=4, lift=0.0006):
    """A 2:1 printed sticker `w` wide lying on `surf` (the film), centred at (cx, cy), turned rz degrees."""
    tree = _tree([surf])
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new('UVMap')
    ca, sa = math.cos(math.radians(rz)), math.sin(math.radians(rz))
    V = {}
    for i in range(nx + 1):
        for j in range(ny + 1):
            lx, ly = (i / nx - 0.5) * w, (j / ny - 0.5) * w / 2
            x, y = cx + lx * ca - ly * sa, cy + lx * sa + ly * ca
            z = _down(tree, x, y)
            V[i, j] = bm.verts.new((x, y, (z if z is not None else 0.0) + lift))
    for i in range(nx):
        for j in range(ny):
            f = bm.faces.new((V[i, j], V[i + 1, j], V[i + 1, j + 1], V[i, j + 1]))
            for loop, (a, b) in zip(f.loops, ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))):
                loop[uvl].uv = (a / nx, b / ny)
    return _raw('label', bm, label_mat(iid), c, 80)


# ---------------------------------------------------------------------------------------------- trays and film

def film_mat():
    m = tk.mat('glass_film', '#EEF4F6', rough=0.12, paint=0.0)
    m.diffuse_color = (m.diffuse_color[0], m.diffuse_color[1], m.diffuse_color[2], 0.3)
    return m


def tray(name, W, D, H, mat, c, fl=0.007, p=5.0, n=36, t=0.0012):
    """A pressed plastic meat tray: sloping walls, a flat flange round the top with its edge turned down. The inside
    of its floor is at z = t, the top of the flange at H + t."""
    a, b = W / 2, D / 2
    sl = H * 0.32
    m = min(a, b) - 0.003
    prof = [(m, 0.0), (fl + sl + 0.007, 0.0), (fl + sl + 0.002, 0.0008), (fl + sl, 0.004), (fl + 0.001, H - 0.0035), (fl - 0.0005, H - 0.0012),
            (0.002, H - 0.0009), (0.0, H - 0.0018), (0.0, H + 0.0002), (0.0015, H + t), (fl + 0.0005, H + t), (fl + t + 0.0006, H - 0.0016),
            (fl + sl + t, 0.004 + t * 0.5), (fl + sl + t + 0.005, t), (m, t)]
    return tk.loft(name, [((0, 0, z), a - e, b - e) for e, z in prof], mat, c, n=n, p=p)


def pad(W, D, c, z=0.0012):
    """The absorbent pad under the meat."""
    m = tk.mat('paper_soaker_pad', '#F7F7F2', rough=0.95, paint=0.04, scale=20)
    return tk.soft('pad', -W / 2, -D / 2, z, W / 2, D / 2, z + 0.004, m, c, r=0.0019, puff=0.0006, cuts=4)


def film(name, W, D, rim, contents, c, fl=0.007, p=5.0, nx=26, ny=20, gap=0.0012, sag=0.0015, iters=90, mat=None):
    """Cling film sealed on the flange (outer size W x D, flange `fl` wide at height `rim`) and drawn over what is in
    the tray: it rests on the contents and runs straight between them, never dipping more than `sag` below the rim."""
    mat = mat or film_mat()
    tree = _tree(contents) if contents else None
    a, b = W / 2, D / 2
    ai, bi = a - fl, b - fl

    def se_r(t, A, B):
        return (abs(math.cos(t) / A) ** p + abs(math.sin(t) / B) ** p) ** (-1 / p)

    hx, hy = W / nx * 0.4, D / ny * 0.4
    P, fixed, lo = [], [], []
    for i in range(nx + 1):
        for j in range(ny + 1):
            u, v = -1 + 2 * i / nx, -1 + 2 * j / ny
            s = max(abs(u), abs(v))
            if s < 1e-9:
                x = y = 0.0
            else:
                t = math.atan2(v / s * b, u / s * a)
                r = s * se_r(t, a, b)
                x, y = r * math.cos(t), r * math.sin(t)
            on = (abs(x / ai) ** p + abs(y / bi) ** p) >= 1.0
            h = -1e9
            if tree and not on:
                for dx, dy in ((0, 0), (hx, 0), (-hx, 0), (0, hy), (0, -hy), (hx, hy), (-hx, -hy), (hx, -hy), (-hx, hy)):
                    z = _down(tree, x + dx, y + dy)
                    if z is not None:
                        h = max(h, z + gap)
            P.append([x, y, rim if on else max(rim, h)])
            fixed.append(on)
            lo.append(max(h, rim - sag))
    N = ny + 1
    for _ in range(iters):
        Z = [q[2] for q in P]
        for i in range(1, nx):
            for j in range(1, ny):
                k = i * N + j
                if fixed[k]:
                    continue
                P[k][2] = max((Z[k - N] + Z[k + N] + Z[k - 1] + Z[k + 1]) / 4, lo[k])
    bm = bmesh.new()
    V = [bm.verts.new((q[0], q[1], q[2] + 0.0003)) for q in P]
    for i in range(nx):
        for j in range(ny):
            k = i * N + j
            bm.faces.new((V[k], V[k + N], V[k + N + 1], V[k + 1]))
    return _raw(name, bm, mat, c, 75)


def tray_pack(iid, W, D, H, colour, c, contents, label=None, fl=0.007, nx=26, ny=20, p=5.0, n=36, gap=0.0012):
    """The tray, the film over `contents` (already in place, resting on z = 0.0012), and the sticker
    (label = (cx, cy, width, turn) on the film) for goods that have one."""
    M = tk.mat
    tm = M('plastic_tray_black', '#2C2A30', rough=0.35, paint=0.04) if colour == 'black' else M('plastic_tray_white', '#F3F1EC', rough=0.35, paint=0.03)
    tray('tray', W, D, H, tm, c, fl=fl, p=p, n=n)
    f = film('film', W, D, H + 0.0012, contents, c, fl=fl, p=p, nx=nx, ny=ny, gap=gap)
    g = _good(iid)
    if label and g and g.get('label'):
        sticker(iid, f, label[0], label[1], label[2], c, rz=label[3] if len(label) > 3 else 0.0)
    return f


# ---------------------------------------------------------------------------------------------- trays of meat and fish

def _sausage(c, mat, L, r, n=10, x=0.0, y=0.0, along='y', bend=0.0, z0=0.0012):
    """A sausage lying down along y (or x): rounded ends, a little bent."""
    secs = [(-L / 2, 0, r, r * 0.3, r * 0.3), (-L / 2 + r * 0.35, 0, r, r * 0.8, r * 0.78), (-L / 2 + r * 1.2, bend * 0.6, r, r, r * 0.97),
            (0.0, bend, r, r * 1.02, r), (L / 2 - r * 1.2, bend * 0.6, r, r, r * 0.97), (L / 2 - r * 0.35, 0, r, r * 0.8, r * 0.78), (L / 2, 0, r, r * 0.3, r * 0.3)]
    s = tk.loft_y('sausage', secs, mat, c, n=n, p=2.0, resample=0)
    _map(s, lambda q: (q.x + bend * (1 - (2 * q.y / L) ** 2), q.y, q.z))
    if along == 'x':
        _map(s, lambda q: (q.y, -q.x, q.z))
    move([s], (x, y, z0))
    return s


def food_pigs_in_blankets(tk):
    M, c = tk.mat, _c()
    meat = M('food_sausage_raw', '#DC8E7F', rough=0.3, paint=0.08, scale=14)
    lean = M('food_bacon_lean', '#D96A66', rough=0.4, paint=0.08, scale=12)
    fat = M('food_bacon_fat', '#F7E0D6', rough=0.35, paint=0.04)
    W, D, H = 0.2, 0.15, 0.032
    rnd = random.Random(3)
    obs = []
    for row, y in enumerate((-0.0315, 0.0315)):
        for col in range(6):
            x = -0.0675 + col * 0.027 + rnd.uniform(-0.002, 0.002)
            L, r = 0.056, 0.0082
            s = _sausage(c, meat, L, r, n=8, along='y', bend=rnd.uniform(-0.002, 0.002))
            # the rasher wound round it, edges of fat, lean in the middle
            turns, n = 1.55, 16
            a0 = rnd.uniform(0, 6.28)
            path = []
            for k in range(n):
                f = k / (n - 1)
                a = a0 + 2 * math.pi * turns * f
                R = r + 0.0012
                path.append((R * math.cos(a), -L * 0.31 + L * 0.62 * f, r + R * math.sin(a)))
            b = sweep_m('bacon', path, [0.0078] * n, [0.001] * n, [lean, fat], c, matf=lambda i, k: 1 if k in (0, 2) else 0, n=6, p=3.0, side=(0, 1, 0), hold=True)
            move([b], (0, 0, 0.0012))
            for o in (s, b):
                tk.rot(o, rz=rnd.uniform(-5, 5) + (180 if row else 0), pivot=(0, 0, 0))
                move([o], (x, y, 0.0027))          # (resting on the bacon wound under it)
            obs += [s, b]
    tray_pack('pigs_in_blankets', W, D, H, 'black', c, obs, label=(0.0, -0.012, 0.095))


def food_chipolatas(tk):
    M, c = tk.mat, _c()
    meat = M('food_sausage_raw', '#DC8E7F', rough=0.3, paint=0.08, scale=14)
    tie = M('food_sausage_tie', '#F1D9C9', rough=0.5)
    W, D, H = 0.2, 0.15, 0.03
    rnd = random.Random(5)
    obs = []
    L, r = 0.08, 0.0078
    for col, x in enumerate((-0.0425, 0.0425)):
        for row in range(6):
            y = -0.05 + row * 0.02
            obs.append(_sausage(c, meat, L, r, n=10, x=x + rnd.uniform(-0.002, 0.002), y=y, along='x', bend=rnd.uniform(-0.0025, 0.0025)))
            if row < 5:
                # the twist of skin linking it to the next, at alternate ends
                ex = x + (L / 2 - 0.002) * (1 if (row + col) % 2 == 0 else -1)
                sx = 1 if ex > x else -1
                obs.append(tk.tube_path('link', [(ex, y + 0.002, 0.0012 + r), (ex + sx * 0.0045, y + 0.01, 0.0012 + r * 0.8), (ex, y + 0.018, 0.0012 + r)], 0.0016, tie, c, segs=5))
    tray_pack('chipolatas', W, D, H, 'black', c, obs, label=(0.0, -0.01, 0.095))


def _mince(iid, lean_hex, fat_hex, worm_hex, colour, seed):
    M, c = tk.mat, _c()
    lean = M('food_%s' % iid, lean_hex, rough=0.45, paint=0.12, scale=30)
    worm = M('food_%s_strand' % iid, worm_hex, rough=0.45, paint=0.1, scale=30)
    fat = M('food_%s_fat' % iid, fat_hex, rough=0.45, paint=0.05)
    W, D, H = 0.2, 0.15, 0.03
    rnd = random.Random(seed)
    bw, bd, bh = 0.068, 0.047, 0.022
    base = tk.soft('mince', -bw, -bd, 0.0012, bw, bd, 0.0012 + bh, lean, c, r=0.012, puff=0.004, cuts=7)
    _map(base, lambda q: (q.x * (1 - 0.18 * max(0, q.z - 0.004) / bh), q.y * (1 - 0.2 * max(0, q.z - 0.004) / bh),
                          q.z + 0.0025 * noise.noise(Vector((q.x * 60, q.y * 60, seed))) * min(1, q.z / 0.006)))
    obs = [base]
    tree = _tree([base])
    # the strands it came out of the mincer in, lying over the top in loose rows
    for i in range(96):
        x0, y0 = rnd.uniform(-bw * 0.92, bw * 0.92), rnd.uniform(-bd * 0.9, bd * 0.9)
        a = rnd.uniform(-0.6, 0.6) + (0 if i % 3 else math.pi / 2)
        pts = []
        for k in range(5):
            a += rnd.uniform(-0.9, 0.9)
            x0 += math.cos(a) * 0.006
            y0 += math.sin(a) * 0.006
            z = _down(tree, max(-bw, min(bw, x0)), max(-bd, min(bd, y0)))
            if z is None:
                break
            pts.append((x0, y0, z + 0.0006))
        if len(pts) < 3:
            continue
        r = rnd.uniform(0.0018, 0.0026)
        obs.append(tk.tube_path('strand', pts, [r * 0.7] + [r] * (len(pts) - 2) + [r * 0.7], fat if i % 7 == 0 else (worm if i % 2 else lean), c, segs=4))
    tray_pack(iid, W, D, H, colour, c, obs, label=(0.03, -0.022, 0.09, -4))


def food_beef_mince(tk):
    _mince('beef_mince', '#B8403E', '#F2D6CC', '#A8353A', 'black', 2)


def food_pork_mince(tk):
    _mince('pork_mince', '#EAA6A2', '#F8E2DC', '#E09894', 'black', 4)


def food_pork_belly(tk):
    M, c = tk.mat, _c()
    skin = M('food_pork_rind', '#F4DCC6', rough=0.35, paint=0.08, scale=8)
    fat = M('food_pork_fat', '#FBEFE6', rough=0.4, paint=0.04)
    lean = M('food_pork_lean', '#EC9F96', rough=0.4, paint=0.09, scale=12)
    score = M('food_pork_score', '#C9A288', rough=0.5)
    W, D, H = 0.22, 0.15, 0.03
    L, Wd, T = 0.085, 0.052, 0.038
    slab = tk.soft('belly', -L, -Wd, 0.0012, L, Wd, 0.0012 + T, lean, c, r=0.006, puff=0.0015, cuts=12)
    _map(slab, lambda q: (q.x, q.y, q.z + 0.002 * math.sin(q.x * 30 + 0.5) * (q.z - 0.0012) / T))
    _mats(slab, fat, skin)

    def layer(ctr, n):
        z = ctr.z - 0.0012 + 0.0025 * math.sin(ctr.x * 45 + ctr.y * 20)
        if n.z > 0.55:
            return 2
        if n.z < -0.55:
            return None
        f = z / T
        # the stripes of a belly seen from the side: lean, fat, lean, fat, rind on top
        return 2 if f > 0.9 else 1 if f > 0.72 else 0 if f > 0.52 else 1 if f > 0.4 else 0 if f > 0.14 else 1
    _paint(slab, layer)
    obs = [slab]
    # the scoring cut across the rind
    tree = _tree([slab])
    for i in range(9):
        x0 = -L + 0.02 + i * 0.017
        pts = []
        for k in range(5):
            y = -Wd + 0.008 + (2 * Wd - 0.016) * k / 4
            x = x0 + (y + Wd) * 0.35
            if abs(x) > L - 0.008:
                continue
            z = _down(tree, x, y)
            pts.append((x, y, z - 0.0002))
        if len(pts) >= 2:
            obs.append(tk.tube_path('score', pts, 0.0007, score, c, segs=4))
    for o in obs:
        tk.rot(o, rz=-6, pivot=(0, 0, 0))
    tray_pack('pork_belly', W, D, H, 'white', c, obs)


def food_beef_strips(tk):
    M, c = tk.mat, _c()
    red = M('food_beef_strip', '#B63A3C', rough=0.35, paint=0.1, scale=14)
    dark = M('food_beef_strip_dark', '#9E2F33', rough=0.35, paint=0.1, scale=14)
    fat = M('food_beef_strip_fat', '#F2DDD0', rough=0.4)
    W, D, H = 0.2, 0.15, 0.032
    rnd = random.Random(11)
    obs = []
    placed = []
    for i in range(22):
        layer = 0 if i < 10 else 1 if i < 18 else 2
        cx, cy = rnd.uniform(-0.045, 0.045), rnd.uniform(-0.028, 0.028)
        a = rnd.uniform(0, math.pi)
        Ls = rnd.uniform(0.06, 0.085)
        zb = 0.0012 + 0.0045 * layer
        pts, w, d = [], [], []
        for k in range(7):
            f = k / 6 - 0.5
            x, y = cx + math.cos(a) * Ls * f, cy + math.sin(a) * Ls * f
            x += -math.sin(a) * 0.004 * math.sin(f * 7 + i)
            y += math.cos(a) * 0.004 * math.sin(f * 7 + i)
            z = zb + 0.0025 + 0.003 * math.sin(f * 5 + i * 1.7) ** 2 + (0.004 if layer and abs(f) < 0.3 else 0)
            pts.append((x, y, z))
            w.append(rnd.uniform(0.0055, 0.0068) * (0.75 if abs(f) > 0.45 else 1))
            d.append(0.0022)
        m = [red, dark][i % 2]
        obs.append(sweep_m('strip', pts, w, d, [m, fat], c, matf=(lambda i_, k: 1 if k == 0 else 0) if i % 4 == 0 else None, n=8, p=3.5))
    tray_pack('beef_strips', W, D, H, 'black', c, obs, label=(-0.028, -0.024, 0.09, 3))


def _prawn(c, body, tail, line=None, cooked=False, s=1.0):
    """A peeled king prawn with its tail on, curled into a C and lying on its side: the head end blunt, six
    segments narrowing to the tail fan. Built round (0, 0), lying on z = 0. Returns its objects."""
    R = 0.0135 * s
    n = 13
    path, w, d = [], [], []
    for i in range(n):
        t = i / (n - 1)
        a = math.radians(210 - 255 * t)
        rr = R * (1 - 0.25 * t)
        seg = 1 + 0.06 * math.cos(2 * math.pi * 6 * t) if t < 0.86 else 1
        wd = (0.0078 - 0.0048 * t ** 1.3) * s * seg
        path.append((rr * math.cos(a), rr * math.sin(a), 0.0))
        w.append(wd if t > 0.03 else wd * 0.8)
        d.append(wd * (0.78 if not cooked else 0.82))
    mats = [body] + ([line] if line else [])
    ob = sweep_m('prawn', path, w, d, mats, c, matf=(lambda i, k: 1 if (line and k == 0 and i < n - 2) else 0), n=10, p=2.2)
    _map(ob, lambda q: (q.x, q.y, q.z + d[0]))
    P = [ob]
    # the tail fan: a pointed middle blade and a pair either side, flat
    end = Vector(path[-1])
    dirn = (Vector(path[-1]) - Vector(path[-3])).normalized()
    ang = math.degrees(math.atan2(dirn.y, dirn.x))
    for spread, ln, wd in ((0, 0.0105, 0.0032), (-24, 0.0098, 0.0036), (24, 0.0098, 0.0036)):
        bl = tk.blob('tail', (0, 0, 0), (ln * s / 2, wd * s / 2, 0.0009 * s), tail, c, segs=6, rings=4)
        _map(bl, lambda q, ln=ln: (q.x + ln * s * 0.42, q.y * (1.15 - 0.5 * (q.x / (ln * s / 2)) ** 2), q.z))
        tk.rot(bl, rz=ang + spread, pivot=(0, 0, 0))
        move([bl], (end.x, end.y, d[0] + 0.0004))
        P.append(bl)
    return P


def food_prawns(tk):
    M, c = tk.mat, _c()
    body = M('food_prawn_raw', '#C9BDBA', rough=0.25, paint=0.08, scale=20)
    line = M('food_prawn_raw_line', '#A59894', rough=0.3)
    tail = M('food_prawn_tail', '#8E8C9E', rough=0.3, paint=0.08)
    W, D, H = 0.16, 0.12, 0.028
    obs = []
    rnd = random.Random(2)
    for row, y in enumerate((-0.021, 0.021)):
        for col in range(5):
            x = -0.046 + col * 0.023 + rnd.uniform(-0.0015, 0.0015)
            P = _prawn(c, body, tail, line, s=rnd.uniform(0.95, 1.05))
            turn(P, rz=(90 if row else -90) + rnd.uniform(-8, 8))
            move(P, (x, y + (0.004 if row else -0.004), 0.0012 + col % 2 * 0.0015))
            obs += P
    tray_pack('prawns', W, D, H, 'black', c, obs, label=(0.0, -0.01, 0.075), nx=22, ny=18, n=32)


def _fillet(c, flesh, line, out, t, seed, skin=None):
    P = []
    if skin:
        sk, _ = pillow('skin', [(x * 1.01, y * 1.02) for x, y in out], 0.0025, skin, c, dome=0.0, inset=0.08, k=3)
        P.append(sk)
    ob, top = pillow('fillet', out, t, flesh, c, dome=0.32, inset=0.2, rough=0.0009, seed=seed, k=5, z0=0.0015 if skin else 0.0)
    P.append(ob)
    xs = [q[0] for q in out]
    x0, x1 = min(xs), max(xs)
    for i in range(8):
        xc = x0 + (x1 - x0) * (0.12 + 0.76 * i / 7)
        pts = []
        for k in range(6):
            v = -1 + 2 * k / 5
            x = xc + 0.008 * (1 - v * v)
            ys = [q[1] for q in out if abs(q[0] - xc) < (x1 - x0) * 0.2] or [0.02]
            y = v * max(abs(min(ys)), abs(max(ys))) * 0.7
            pts.append((x, y, top(x, y) - 0.0002))
        P.append(tk.tube_path('flake', pts, 0.0006, line, c, segs=4))
    return P


def food_cod(tk):
    M, c = tk.mat, _c()
    flesh = M('food_cod', '#F4F0EA', rough=0.3, paint=0.05, scale=10)
    line = M('food_cod_flake', '#DCD4CC', rough=0.4)
    skin = M('food_cod_skin', '#8E949C', rough=0.3, paint=0.08)
    W, D, H = 0.2, 0.15, 0.032
    obs = [pad(0.15, 0.1, c)]
    out = [(-0.062, 0.006), (-0.05, 0.024), (-0.02, 0.029), (0.02, 0.027), (0.052, 0.018), (0.066, 0.002), (0.058, -0.016), (0.02, -0.026), (-0.025, -0.027), (-0.055, -0.016)]
    for k, (y, rz) in enumerate(((-0.026, 4), (0.027, -3))):
        P = _fillet(c, flesh, line, [(x * (1.0 if k else 0.95), yy) for x, yy in out], 0.022, k + 2, skin=skin)
        if k:
            turn(P, rz=180)
        turn(P, rz=rz)
        move(P, (0, y, 0.0052))
        obs += P
    tray_pack('cod', W, D, H, 'black', c, obs)


def _sheet(name, nx, ny, L, Wd, th, zf, edge, mats, c, matf=None):
    """A thin sheet (a slice of smoked salmon): nx x ny over L x Wd, top at zf(x, y), `th` thick; edge(x) the
    half-width at x."""
    bm = bmesh.new()

    def P(i, j, top):
        x = -L / 2 + L * i / nx
        hw = edge(x)
        y = -hw + 2 * hw * j / ny
        return (x, y, zf(x, y) + (th if top else 0))
    T = [[bm.verts.new(P(i, j, True)) for j in range(ny + 1)] for i in range(nx + 1)]
    B = [[bm.verts.new(P(i, j, False)) for j in range(ny + 1)] for i in range(nx + 1)]
    for i in range(nx):
        for j in range(ny):
            m = matf(i, j) if matf else 0
            bm.faces.new((T[i][j], T[i + 1][j], T[i + 1][j + 1], T[i][j + 1])).material_index = m
            bm.faces.new((B[i][j], B[i][j + 1], B[i + 1][j + 1], B[i + 1][j])).material_index = m
    for i in range(nx):
        bm.faces.new((T[i][0], B[i][0], B[i + 1][0], T[i + 1][0]))
        bm.faces.new((T[i][ny], T[i + 1][ny], B[i + 1][ny], B[i][ny]))
    for j in range(ny):
        bm.faces.new((T[0][j], T[0][j + 1], B[0][j + 1], B[0][j]))
        bm.faces.new((T[nx][j], B[nx][j], B[nx][j + 1], T[nx][j + 1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return _raw(name, bm, mats, c, 60)


def food_smoked_salmon(tk):
    M, c = tk.mat, _c()
    gold = M('paper_card_gold', '#E2BC52', rough=0.3, paint=0.05)
    flesh = M('food_smoked_salmon', '#F2803A', rough=0.3, paint=0.08, scale=12)
    fatl = M('food_smoked_salmon_line', '#F8C49A', rough=0.35)
    W, D = 0.22, 0.13
    card = tk.box('card', -W / 2 + 0.006, -D / 2 + 0.006, 0, W / 2 - 0.006, D / 2 - 0.006, 0.0016, gold, c, bevel=0.0005, segs=1)
    obs = [card]
    rnd = random.Random(4)
    for k in range(5):
        L, Wd = 0.17, 0.028
        ph = rnd.uniform(0, 6)
        zb = 0.0016 + k * 0.0021

        def zf(x, y, ph=ph, zb=zb):
            return zb + 0.0028 * (0.5 + 0.5 * math.sin(x * 55 + ph)) * (0.6 + 0.4 * (y / Wd + 1) / 2) + 0.0009 * math.sin(x * 140 + y * 90)

        def edge(x, ph=ph):
            f = min(1.0, (L / 2 - abs(x)) / 0.014)
            return Wd * (0.35 + 0.65 * math.sqrt(max(0, f))) + 0.003 * math.sin(x * 70 + ph)

        sh = _sheet('slice', 26, 6, L, Wd, 0.0016, zf, edge, [flesh, fatl], c, matf=lambda i, j: 1 if (i + j // 2) % 5 == 0 else 0)
        tk.rot(sh, rz=-3 + rnd.uniform(-1.5, 1.5), pivot=(0, 0, 0))
        move([sh], (rnd.uniform(-0.004, 0.004), -0.024 + k * 0.012, 0))
        obs.append(sh)
    f = film('film', W, D, 0.0016, obs, c, fl=0.006, p=8.0, nx=28, ny=16, gap=0.0006, sag=0.0)
    sticker('smoked_salmon', f, 0.035, -0.03, 0.085, c, rz=0)


def food_chicken_thighs(tk):
    M, c = tk.mat, _c()
    meat = M('food_chicken_thigh_meat', '#EFB1A2', rough=0.35, paint=0.09, scale=12)
    skin = M('food_chicken_skin', '#F3CDB4', rough=0.35, paint=0.08, scale=9)
    pore = M('food_chicken_pore', '#E6B49A', rough=0.4)
    bone = M('food_chicken_bone', '#F4E6D4', rough=0.5)
    W, D, H = 0.2, 0.15, 0.03
    obs = [pad(0.152, 0.104, c)]
    rnd = random.Random(7)
    spots = [(-0.042, -0.026, 15), (0.041, -0.025, -12), (-0.04, 0.026, 172), (0.043, 0.027, 196)]
    for i, (x, y, rz) in enumerate(spots):
        out = [(-0.036, -0.004), (-0.03, 0.02), (-0.008, 0.029), (0.018, 0.026), (0.036, 0.012), (0.039, -0.008), (0.026, -0.026), (0.0, -0.03), (-0.024, -0.022)]
        out = [(px * rnd.uniform(0.95, 1.05), py * rnd.uniform(0.95, 1.05)) for px, py in out]
        m_, _ = pillow('meat', out, 0.012, meat, c, dome=0.3, inset=0.16, k=3, rough=0.0008, seed=i)
        sk, at = lump('skin', (0.031, 0.024, 0.0105), skin, c, seed=i + 3, bump=0.12, freq=1.6, flat=0.35, segs=16, rings=10)
        move([sk], (-0.002, 0.002, 0.0042))
        dt = dots('pores', [sk], 34, 0.0007, pore, c, seed=i, lift=0.00025, where=lambda q, n: 1.0 if n.z > 0.2 else 0.0)
        bn = tk.blob('bone', (0.038, -0.004, 0.0075), (0.005, 0.004, 0.0038), bone, c, segs=8, rings=5)
        P = [m_, sk, bn] + ([dt] if dt else [])
        turn(P, rz=rz)
        move(P, (x, y, 0.0052))
        obs += P
    tray_pack('chicken_thighs', W, D, H, 'white', c, obs, label=(0.0, -0.006, 0.09, 0), nx=24, ny=18, n=32)


# ---------------------------------------------------------------------------------------------- whole birds

def bird(c, s, kind, skin, skin2, knuckle, crease, pore, cavity, string=None, seed=1, pores=1.0):
    """A whole oven-ready bird on its back: plump breast up with the breastbone's line down it, thighs at the sides,
    drumsticks tucked up and forward over the vent and tied there (chicken, turkey; a duck's are short and lie along
    it), wings folded under at the neck end, the neck skin tucked under. s = length of the body (m); it lies along y,
    legs to the front (-y). Returns all its objects, resting on z = 0."""
    if kind == 'duck':
        secs = [(-0.55, 0.27, 0.08, 0.07), (-0.50, 0.28, 0.22, 0.18), (-0.40, 0.29, 0.31, 0.24), (-0.20, 0.30, 0.36, 0.27), (0.0, 0.30, 0.37, 0.28),
                (0.18, 0.29, 0.36, 0.27), (0.32, 0.27, 0.31, 0.235), (0.43, 0.25, 0.23, 0.18), (0.50, 0.23, 0.13, 0.11), (0.53, 0.22, 0.05, 0.05)]
        keel, lobe = 0.012, 0.01
    else:
        big = 1.07 if kind == 'turkey' else 1.0
        secs = [(-0.53, 0.30, 0.10, 0.08), (-0.48, 0.31, 0.25, 0.21), (-0.38, 0.32, 0.35, 0.28 * big), (-0.20, 0.33, 0.41, 0.33 * big), (0.0, 0.33, 0.42, 0.34 * big),
                (0.18, 0.32, 0.40, 0.33 * big), (0.32, 0.30, 0.34, 0.28 * big), (0.43, 0.27, 0.25, 0.21), (0.50, 0.24, 0.14, 0.12), (0.535, 0.23, 0.04, 0.04)]
        keel, lobe = 0.026, 0.02
    body = tk.loft_y('body', [(y * s, 0, cz * s, hw * s, hh * s) for y, cz, hw, hh in secs], skin, c, n=30, p=2.3, resample=3)

    def shape(q):
        x, y, z = q.x / s, q.y / s, q.z / s
        if z < 0.09:
            z = 0.09 - (0.09 - z) * 0.3                   # it lies on its back: flattened under
        top = _s01((z - 0.40) / 0.22)
        z += (-keel * math.exp(-(x / 0.05) ** 2) + lobe * math.exp(-((abs(x) - 0.17) / 0.11) ** 2)) * top
        return (x * s, y * s, z * s)
    _map(body, shape)
    mottle(body, skin2, s=s, freq=4.0, cut=0.18, seed=seed)
    skinned = [body]
    legs, wings = [], []
    P = [body]
    for sx in (-1, 1):
        if kind == 'duck':
            tc, ts = (0.285, -0.20, 0.22), (0.13, 0.21, 0.14)
            path = [(0.30, -0.30, 0.235), (0.29, -0.40, 0.245), (0.265, -0.49, 0.25), (0.235, -0.555, 0.255)]
            wid = [0.075, 0.068, 0.05, 0.03]
            kn, kr = (0.228, -0.58, 0.257), 0.03
            wp = [(0.33, 0.24, 0.33), (0.40, 0.15, 0.24), (0.405, 0.23, 0.15)]
            ww = [0.065, 0.06, 0.045]
        else:
            tc, ts = (0.30, -0.18, 0.26), (0.165, 0.25, 0.185)
            path = [(0.30, -0.27, 0.31), (0.29, -0.37, 0.38), (0.24, -0.48, 0.45), (0.16, -0.57, 0.50), (0.105, -0.635, 0.53)]
            wid = [0.10, 0.105, 0.085, 0.055, 0.034]
            kn, kr = (0.09, -0.665, 0.545), 0.04
            wp = [(0.34, 0.27, 0.38), (0.425, 0.15, 0.27), (0.44, 0.25, 0.15), (0.385, 0.37, 0.09), (0.29, 0.44, 0.075)]
            ww = [0.072, 0.075, 0.064, 0.048, 0.022]
        th = tk.blob('thigh', (sx * tc[0] * s, tc[1] * s, tc[2] * s), (ts[0] * s, ts[1] * s, ts[2] * s), skin, c, rz=-sx * 14, segs=18, rings=12)
        _map(th, lambda q, cy=tc[1] * s, ly=ts[1] * s: (q.x, q.y, q.z * (1 - 0.12 * max(0, (cy - q.y) / ly))))      # the hip end fuller
        mottle(th, skin2, s=s, freq=5.0, cut=0.25, seed=seed + sx)
        dr = K.sweep('drum', [(sx * x * s, y * s, z * s) for x, y, z in path], [w * s for w in wid], [w * 0.95 * s for w in wid], skin, c, n=16, p=2.0, resample=3)
        d = (Vector(path[-1]) - Vector(path[-2])).normalized()
        d.x *= sx
        perp = d.cross(Vector((0, 0, 1))).normalized()
        kc = Vector((sx * kn[0], kn[1], kn[2])) * s
        kns = [tk.blob('knuckle', kc, (kr * s, kr * 0.92 * s, kr * 0.85 * s), knuckle, c, segs=10, rings=6)]
        for side in (-1, 1):
            kns.append(tk.blob('knuckle', kc + (d * kr * 0.55 + perp * side * kr * 0.42) * s, (kr * 0.55 * s,) * 3, knuckle, c, segs=8, rings=5))
        wg = K.sweep('wing', [(sx * x * s, y * s, z * s) for x, y, z in wp], [w * 0.75 * s for w in ww], [w * s for w in ww], skin, c, n=12, p=2.2, resample=3)
        mottle(wg, skin2, s=s, freq=5.0, cut=0.3, seed=seed + 5 + sx)
        P += [th, dr, wg] + kns
        legs += [th, dr]
        wings.append(wg)
    skinned += legs + wings
    if kind == 'duck':
        tail = tk.blob('tail', (0, -0.56 * s, 0.2 * s), (0.05 * s, 0.075 * s, 0.035 * s), skin, c, rx=-20, segs=12, rings=8)
        neck = K.sweep('neck', [(0, 0.45 * s, 0.25 * s), (0, 0.58 * s, 0.22 * s), (0, 0.665 * s, 0.17 * s)], [0.075 * s, 0.06 * s, 0.05 * s], [0.06 * s, 0.05 * s, 0.045 * s], skin2, c, n=14, p=2.2, resample=2)
        stump = tk.blob('neck_end', (0, 0.668 * s, 0.168 * s), (0.04 * s, 0.006 * s, 0.035 * s), cavity, c, rx=-30, segs=10, rings=5)
        P += [tail, neck, stump]
        skinned += [neck]
    else:
        tail = tk.blob('tail', (0, -0.52 * s, 0.17 * s), (0.055 * s, 0.05 * s, 0.045 * s), skin, c, rx=-25, segs=12, rings=8)
        neck = tk.blob('neck', (0, 0.505 * s, 0.17 * s), (0.12 * s, 0.06 * s, 0.085 * s), skin2, c, segs=14, rings=8)
        P += [tail, neck]
    cav = tk.blob('cavity', (0, -0.535 * s, 0.31 * s), (0.075 * s, 0.02 * s, 0.055 * s), cavity, c, segs=12, rings=6)
    P.append(cav)
    # the lines where skin folds: round the top of each thigh, down the breastbone, at the wing joint
    tree = _tree(skinned)
    for sx in (-1, 1):
        for line, rr in (([(0.16, -0.37, 0.5), (0.19, -0.27, 0.55), (0.22, -0.13, 0.55), (0.26, -0.01, 0.5), (0.31, 0.06, 0.42)], 0.0028),
                         ([(0.33, 0.25, 0.42), (0.40, 0.2, 0.34), (0.45, 0.15, 0.26)], 0.0024),
                         ([(0.28, -0.29, 0.36), (0.33, -0.27, 0.28), (0.36, -0.26, 0.2)], 0.0024)):
            pts = _onto(tree, tk.densify([(sx * x * s, y * s, z * s) for x, y, z in line], 4), 0.0006 * s)
            P.append(tk.tube_path('crease', pts, rr * s, crease, c, segs=4))
    pts = _onto(tree, tk.densify([(0, y * s, 0.8 * s) for y in (-0.44, -0.3, -0.1, 0.1, 0.28, 0.38)], 4), 0.0004 * s)
    P.append(tk.tube_path('crease', pts, 0.002 * s, crease, c, segs=4))
    # pores: thick on the legs, fewer over the breast, none underneath
    d1 = dots('pores', legs, int(170 * pores), 0.0042 * s, pore, c, seed, lift=0.0009 * s, where=lambda q, n: 1.0 if n.z > -0.25 else 0.0)
    d2 = dots('pores', [body] + wings, int(150 * pores), 0.0038 * s, pore, c, seed + 1, lift=0.0009 * s,
              where=lambda q, n: (0.35 if abs(q.x) < 0.14 * s else 1.0) * (1.0 if n.z > -0.15 else 0.0))
    P += [o for o in (d1, d2) if o]
    if string:
        yk, zk = -0.635, 0.53
        if kind != 'duck':
            loop = []
            for k in range(28):
                a = 2 * math.pi * k / 28
                x = 0.175 * math.cos(a)
                z = 0.052 * math.sin(a) * (0.32 + 0.68 * min(1.0, abs(x) / 0.1))
                loop.append((x * s, (yk + 0.004 * math.sin(2 * a)) * s, (zk + z) * s))
            P.append(tk.tube_path('string', loop, 0.0065 * s, string, c, segs=6, closed=True))
            P.append(tk.blob('knot', (0, yk * s, (zk + 0.022) * s), (0.016 * s, 0.013 * s, 0.012 * s), string, c, segs=8, rings=5))
            for sd in (-1, 1):
                P.append(tk.tube_path('end', [(0, yk * s, (zk + 0.025) * s), (sd * 0.02 * s, (yk - 0.03) * s, (zk + 0.04) * s), (sd * 0.035 * s, (yk - 0.07) * s, (zk + 0.03) * s)],
                                      [0.0062 * s, 0.006 * s, 0.0055 * s], string, c, segs=5))
    ground(P)
    return P


def _bird_mats(name, hexs):
    M = tk.mat
    skin, warm, pore, crease, knuckle, cavity = hexs
    return dict(skin=M('food_%s_skin' % name, skin, rough=0.32, paint=0.08, scale=9),
                skin2=M('food_%s_skin_warm' % name, warm, rough=0.32, paint=0.08, scale=9),
                pore=M('food_%s_pore' % name, pore, rough=0.4),
                crease=M('food_%s_crease' % name, crease, rough=0.4),
                knuckle=M('food_%s_knuckle' % name, knuckle, rough=0.45, paint=0.04),
                cavity=M('food_%s_cavity' % name, cavity, rough=0.5))


def food_whole_chicken(tk):
    c = _c()
    m = _bird_mats('chicken', ('#F4CFB8', '#F0C2A4', '#E3B095', '#D9A287', '#F3E4D2', '#C98274'))
    string = tk.mat('fabric_butcher_string', '#F4EEE2', rough=0.9, paint=0.05)
    B = bird(c, 0.188, 'chicken', m['skin'], m['skin2'], m['knuckle'], m['crease'], m['pore'], m['cavity'], string=string, seed=2)
    move(B, (0, 0.006, 0.0052))
    obs = B + [pad(0.12, 0.17, c)]
    tray_pack('whole_chicken', 0.2, 0.26, 0.038, 'black', c, obs, nx=24, ny=30, gap=0.0015)


def food_duck(tk):
    c = _c()
    m = _bird_mats('duck', ('#EDC6B2', '#E6B49C', '#D9A48C', '#C99078', '#EEDCC8', '#B8705E'))
    B = bird(c, 0.215, 'duck', m['skin'], m['skin2'], m['knuckle'], m['crease'], m['pore'], m['cavity'], seed=5, pores=1.3)
    move(B, (0, -0.008, 0.0012))
    tray_pack('duck', 0.2, 0.3, 0.036, 'black', c, B, nx=22, ny=32, gap=0.0015)


def shrink_film(name, obs, mat, c, offset=0.004, segs=48, rings=28, iters=30):
    """A bag shrunk round a thing: a sphere drawn in from all round onto what it meets, then pulled taut so it runs
    straight over the hollows (it never goes inside)."""
    tree = _tree(obs)
    lo = Vector((min(v.co.x for o in obs for v in o.data.vertices), min(v.co.y for o in obs for v in o.data.vertices), min(v.co.z for o in obs for v in o.data.vertices)))
    hi = Vector((max(v.co.x for o in obs for v in o.data.vertices), max(v.co.y for o in obs for v in o.data.vertices), max(v.co.z for o in obs for v in o.data.vertices)))
    ctr, ext = (lo + hi) / 2, (hi - lo) / 2
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
    bm.verts.ensure_lookup_table()
    R = max(ext) * 4
    dirs, rh = [], []
    step = math.pi / rings * 0.45
    for v in bm.verts:
        d = Vector((v.co.x * ext.x, v.co.y * ext.y, v.co.z * ext.z)).normalized()
        t1 = d.orthogonal().normalized()
        t2 = d.cross(t1)
        best = 0.0
        # the furthest out the thing reaches anywhere about this direction, so nothing pokes through between points
        for du, dv in ((0, 0), (1, 0), (-1, 0), (0, 1), (0, -1), (0.7, 0.7), (-0.7, -0.7), (0.7, -0.7), (-0.7, 0.7)):
            dd = (d + (t1 * du + t2 * dv) * step).normalized()
            hit = tree.ray_cast(ctr + dd * R, -dd)
            if hit[0] is not None:
                best = max(best, (hit[0] - ctr).dot(d))
        dirs.append(d)
        rh.append(best + offset if best > 0 else 0.0)
    nb = [[e.other_vert(v).index for e in v.link_edges] for v in bm.verts]
    r = [x if x > 0 else min(ext) for x in rh]
    for _ in range(iters):
        r = [max(sum(r[k] for k in nb[i]) / len(nb[i]), rh[i]) for i in range(len(r))]
    for i, v in enumerate(bm.verts):
        v.co = ctr + dirs[i] * r[i]
        v.co.z = max(v.co.z, lo.z - offset)          # lying flat under it, not ballooning
    return _raw(name, bm, mat, c, 70)


def food_turkey(tk):
    M, c = tk.mat, _c()
    m = _bird_mats('turkey', ('#F4D2BC', '#EFC2A6', '#E2AE92', '#D49C80', '#F3E6D4', '#C47E70'))
    string = M('fabric_butcher_string', '#F4EEE2', rough=0.9, paint=0.05)
    B = bird(c, 0.335, 'turkey', m['skin'], m['skin2'], m['knuckle'], m['crease'], m['pore'], m['cavity'], string=string, seed=3, pores=1.2)
    bag = shrink_film('bag', B, film_mat(), c, offset=0.0035, segs=56, rings=32, iters=14)
    # the bag's print: a deep red band round its foot with a gold line, the bird left to show above
    red = M('plastic_bag_print_red', '#B8242E', rough=0.35, paint=0.04)
    gold = M('plastic_bag_print_gold', '#E2B84C', rough=0.3, paint=0.03)
    green = M('plastic_bag_print_green', '#2E5A3A', rough=0.35, paint=0.04)
    _mats(bag, red, gold, green)
    zs = [v.co.z for v in bag.data.vertices]
    z0, z1 = min(zs), max(zs)
    hgt = z1 - z0

    def prn(ctr, n):
        f = (ctr.z - z0) / hgt
        wav = 0.025 * math.sin(math.atan2(ctr.y, ctr.x) * 6)
        if f < 0.27 + wav:
            return 1
        if f < 0.30 + wav:
            return 2
        if f < 0.315 + wav:
            return 3
        return None
    _paint(bag, prn)
    # the carry handle: a strap of red plastic on two pads on the top
    tree = _tree([bag])
    hm = M('plastic_handle_red', '#C8202F', rough=0.3, paint=0.03)
    ends = []
    for sx in (-1, 1):
        x, y = sx * 0.055, 0.03
        z = _down(tree, x, y)
        ends.append(Vector((x, y, z)))
        tk.soft('pad', x - 0.016, y - 0.022, z - 0.0005, x + 0.016, y + 0.022, z + 0.0025, hm, c, r=0.0012, cuts=3)
    a, b = ends
    top = max(a.z, b.z) + 0.055
    path = [a + Vector((0, 0, 0.002)), a + Vector((0.004, 0, 0.02)), Vector((-0.035, 0.03, top - 0.006)), Vector((0, 0.03, top)), Vector((0.035, 0.03, top - 0.006)), b + Vector((-0.004, 0, 0.02)), b + Vector((0, 0, 0.002))]
    sweep_m('handle', tk.densify([tuple(q) for q in path], 4), [0.011] * 25, [0.0012] * 25, hm, c, n=8, p=4.0, side=(0, 1, 0), hold=True)
    ground(list(c.objects))


# ---------------------------------------------------------------------------------------------- joints

def netting(c, body_obs, mat, x0, x1, zc, strands=10, pitch=0.045, r=0.0011, lift=0.0016, steps=30, seed=0):
    """Elastic butcher's netting over a joint lying along x: two sets of strands wound opposite ways, crossing in
    diamonds, each strand laid onto the meat where it meets it."""
    tree = _tree(body_obs)
    P = []
    tw = 2 * math.pi / strands / pitch
    for sgn in (-1, 1):
        for k in range(strands):
            a0 = 2 * math.pi * (k + 0.5 * (sgn > 0)) / strands + seed
            pts = []
            for i in range(steps + 1):
                x = x0 + (x1 - x0) * i / steps
                a = a0 + sgn * tw * (x - x0)
                d = Vector((0, math.cos(a), math.sin(a)))
                hit = tree.ray_cast(Vector((x, 0, zc)) + d, -d)
                if hit[0] is not None:
                    pts.append(hit[0] + d * lift)
            if len(pts) > 2:
                P.append(tk.tube_path('net', pts, r, mat, c, segs=3))
    # the knots where they cross, tied off at the ends
    for x in (x0, x1):
        for k in range(strands):
            a = 2 * math.pi * k / strands
            d = Vector((0, math.cos(a), math.sin(a)))
            hit = tree.ray_cast(Vector((x, 0, zc)) + d, -d)
            if hit[0] is not None:
                P.append(tk.blob('knot', hit[0] + d * lift, (r * 1.8,) * 3, mat, c, segs=6, rings=4))
    return P


def _joint(secs, mat, c, n=32, p=2.3, flat=0.012):
    """A joint lying along y from loft sections, flattened where it rests."""
    ob = tk.loft_y('joint', secs, mat, c, n=n, p=p, resample=3)
    _map(ob, lambda q: (q.x, q.y, flat - (flat - q.z) * 0.25 if q.z < flat else q.z))
    return ob


def food_turkey_crown(tk):
    M, c = tk.mat, _c()
    m = _bird_mats('turkey', ('#F4D2BC', '#EFC2A6', '#E2AE92', '#D49C80', '#F3E6D4', '#C47E70'))
    meat = M('food_turkey_breast', '#F2C6B6', rough=0.35, paint=0.07, scale=10)
    net = M('fabric_net_string', '#F6F1E8', rough=0.9, paint=0.04)
    secs = [(-0.102, 0, 0.05, 0.03, 0.026), (-0.098, 0, 0.052, 0.054, 0.046), (-0.088, 0, 0.055, 0.066, 0.056), (-0.05, 0, 0.057, 0.072, 0.06),
            (0.01, 0, 0.058, 0.073, 0.061), (0.06, 0, 0.056, 0.07, 0.058), (0.088, 0, 0.053, 0.06, 0.05), (0.098, 0, 0.051, 0.052, 0.044), (0.102, 0, 0.05, 0.03, 0.026)]
    body = _joint(secs, m['skin'], c)
    _mats(body, meat)
    _paint(body, lambda q, n: 1 if (abs(n.y) > 0.55 and abs(q.y) > 0.085) else None)
    mottle(body, m['skin2'], s=0.3, freq=4.0, cut=0.22, seed=4)
    # the seam where the skin was wrapped round, underneath and up one end
    tree = _tree([body])
    seam = _onto(tree, [(0.04, y, 0.03) for y in (-0.09, -0.05, 0.0, 0.05, 0.09)], 0.0004)
    tk.tube_path('seam', tk.densify([tuple(q) for q in seam], 3), 0.0013, m['crease'], c, segs=4)
    dt = dots('pores', [body], 170, 0.0012, m['pore'], c, seed=6, lift=0.0003, where=lambda q, n: 1.0 if (n.z > 0.0 and abs(n.y) < 0.5) else 0.0)
    P = [o for o in c.objects]
    turn(P, rz=90)
    P += netting(c, [body], net, -0.092, 0.092, 0.055, strands=10, pitch=0.042, r=0.0011)
    ground(P)
    move(P, (0, 0, 0.0012))
    tm = M('plastic_tray_black', '#2C2A30', rough=0.35, paint=0.04)
    tray('tray', 0.26, 0.19, 0.03, tm, c)


def food_gammon(tk):
    M, c = tk.mat, _c()
    pink = M('food_gammon', '#E99A92', rough=0.35, paint=0.09, scale=10)
    cut = M('food_gammon_cut', '#EE8E88', rough=0.3, paint=0.1, scale=14)
    fat = M('food_gammon_fat', '#F6E2D2', rough=0.4, paint=0.05)
    rind = M('food_gammon_rind', '#EBC7A8', rough=0.4, paint=0.08, scale=8)
    net = M('fabric_net_string', '#F6F1E8', rough=0.9, paint=0.04)
    secs = [(-0.088, 0, 0.052, 0.054, 0.046), (-0.0865, 0, 0.053, 0.061, 0.052), (-0.08, 0, 0.055, 0.066, 0.056), (-0.03, 0, 0.057, 0.07, 0.059),
            (0.03, 0, 0.057, 0.069, 0.058), (0.08, 0, 0.055, 0.064, 0.054), (0.0865, 0, 0.053, 0.059, 0.05), (0.088, 0, 0.052, 0.052, 0.044)]
    body = _joint(secs, pink, c, n=36, p=2.6)
    _mats(body, cut, fat, rind)

    def part(q, n):
        if abs(n.y) > 0.8:
            r = math.hypot(q.x / 0.06, (q.z - 0.055) / 0.05)
            return 2 if (q.z - 0.055) > 0.03 and r > 0.82 else 1      # the cut face, with the fat showing at its top
        if n.z > 0.35:
            return 3                                                   # the rind over the top
        if n.z > 0.15:
            return 2
        return None
    _paint(body, part)
    # the grain and a seam of fat across each cut end
    for y in (-0.0884, 0.0884):
        for zz, w in ((0.06, 0.035), (0.04, 0.028)):
            pts = [(x, y, zz + 0.006 * math.sin(x * 60 + y * 100)) for x in (-w, -w * 0.4, w * 0.3, w)]
            tk.tube_path('seam', pts, 0.0012, fat, c, segs=4)
    P = list(c.objects)
    turn(P, rz=90)
    P += netting(c, [body], net, -0.082, 0.082, 0.055, strands=11, pitch=0.036, r=0.0012)
    ground(P)


def food_beef_joint(tk):
    M, c = tk.mat, _c()
    red = M('food_beef_joint', '#B83A3A', rough=0.35, paint=0.1, scale=10)
    cut = M('food_beef_cut', '#C8424A', rough=0.3, paint=0.12, scale=16)
    fat = M('food_beef_fat', '#F4E4D2', rough=0.4, paint=0.05)
    string = M('fabric_butcher_string', '#F4EEE2', rough=0.9, paint=0.05)
    cz = 0.047
    secs = [(-0.09, 0, cz, 0.05, 0.04), (-0.0885, 0, cz, 0.056, 0.045), (-0.08, 0, cz, 0.059, 0.047), (-0.03, 0, cz, 0.061, 0.049), (0.03, 0, cz, 0.06, 0.048),
            (0.08, 0, cz, 0.057, 0.046), (0.0885, 0, cz, 0.053, 0.043), (0.09, 0, cz, 0.047, 0.038)]
    body = tk.loft_y('joint', secs, red, c, n=36, p=2.5, resample=3)
    ys = (-0.066, -0.033, 0.0, 0.033, 0.066)

    def tie(q):
        f = 1 - 0.07 * sum(math.exp(-((q.y - yk) / 0.0055) ** 2) for yk in ys)
        z = cz + (q.z - cz) * f
        if z < 0.012:
            z = 0.012 - (0.012 - z) * 0.25
        return (q.x * f, q.y, z)
    _map(body, tie)
    _mats(body, cut, fat)
    _paint(body, lambda q, n: 1 if abs(n.y) > 0.75 else 2 if (n.z > 0.42 and abs(q.y) < 0.087) else None)
    # grain and a little fat in the cut ends
    rnd = random.Random(3)
    for y in (-0.0902, 0.0902):
        for i in range(4):
            x0, z0 = rnd.uniform(-0.03, 0.03), cz + rnd.uniform(-0.025, 0.02)
            pts = [(x0 + k * 0.008, y, z0 + 0.004 * math.sin(k * 1.7 + i)) for k in range(4)]
            tk.tube_path('fleck', pts, 0.0008, fat, c, segs=4)
    tree = _tree([body])
    for yk in ys:
        loop = _round_from(tree, (0, yk, cz), (1, 0, 0), (0, 0, 1), 30, 0.0011)
        tk.tube_path('string', loop, 0.0013, string, c, segs=5, closed=True)
        top = max(loop, key=lambda q: q.z)
        tk.blob('knot', top + Vector((0, 0, 0.001)), (0.0032, 0.0028, 0.0024), string, c, segs=8, rings=5)
        for sd in (-1, 1):
            tk.tube_path('end', [top + Vector((0, 0, 0.0015)), top + Vector((sd * 0.006, 0.004 * sd, 0.003)), top + Vector((sd * 0.012, 0.006 * sd, 0.001))], [0.0012, 0.0012, 0.001], string, c, segs=4)
    loop = _round_from(tree, (0, 0, cz), (0, 1, 0), (0, 0, 1), 48, 0.0011)
    tk.tube_path('string', loop, 0.0013, string, c, segs=5, closed=True)
    P = list(c.objects)
    turn(P, rz=90)
    ground(P)


def food_lamb_leg(tk):
    M, c = tk.mat, _c()
    fat = M('food_lamb_fat', '#F1DECE', rough=0.4, paint=0.07, scale=8)
    thin = M('food_lamb_thin', '#E4AFA2', rough=0.4, paint=0.08, scale=8)
    meat = M('food_lamb_meat', '#C8605A', rough=0.35, paint=0.1, scale=12)
    bone = M('food_lamb_bone', '#F3EADB', rough=0.5, paint=0.04)
    marrow = M('food_lamb_marrow', '#B8564E', rough=0.5)
    secs = [(-0.15, 0, 0.052, 0.054, 0.042), (-0.1475, 0, 0.054, 0.07, 0.054), (-0.12, 0, 0.057, 0.084, 0.062), (-0.07, 0, 0.057, 0.083, 0.061), (-0.01, 0, 0.053, 0.069, 0.053),
            (0.04, 0, 0.046, 0.051, 0.043), (0.075, 0, 0.039, 0.035, 0.033), (0.1, 0, 0.033, 0.025, 0.025), (0.112, 0, 0.031, 0.019, 0.019), (0.117, 0, 0.031, 0.012, 0.012)]
    leg = _joint(secs, fat, c, n=32, p=2.3, flat=0.014)
    _mats(leg, thin, meat)
    _paint(leg, lambda q, n: 2 if (n.y < -0.6 and q.y < -0.14) or n.z < -0.55 else None)
    mottle(leg, thin, s=0.3, freq=3.5, cut=0.25, seed=2)
    # the bone: cut through at the wide end, the shank bone and its knuckle at the narrow end
    tk.lathe('bone_cut', [(0, -0.1512), (0.0065, -0.1512), (0.0115, -0.1508), (0.0118, -0.1495)], (0.012, 0, 0.05), bone, c, segs=20, axis='y', resample=0)
    tk.lathe('marrow', [(0, -0.1516), (0.0058, -0.1514), (0.006, -0.1505)], (0.012, 0, 0.05), marrow, c, segs=16, axis='y', resample=0)
    tk.lathe('shank', [(0.012, 0.1), (0.0095, 0.115), (0.0085, 0.13), (0.009, 0.143), (0.012, 0.15), (0.0135, 0.156), (0.0105, 0.1615), (0.005, 0.164), (0, 0.1645)],
             (0, 0, 0.031), bone, c, segs=18, axis='y')
    for sd in (-1, 1):
        tk.blob('condyle', (sd * 0.006, 0.1605, 0.031), (0.0075, 0.006, 0.0085), bone, c, segs=10, rings=6)
    P = list(c.objects)
    turn(P, rz=-90)
    turn(P, rz=-5)
    ground(P)
    move(P, (-0.004, 0.002, 0.0012))
    tray_pack('lamb_leg', 0.34, 0.21, 0.034, 'black', c, P, nx=34, ny=22, gap=0.0015)


# ---------------------------------------------------------------------------------------------- bakery

def _tri(t):
    """A triangle wave 0..1..0 over each whole number."""
    t = t % 1.0
    return 1 - abs(2 * t - 1)


def paper_bag(name, H, hw, hd, mats, c, n=40, rows=22, p=3.2, matf=None, warp=None, top=True):
    """A paper bag standing up: rings from z = 0 to H, the one at height z a rounded rectangle of half sizes hw(z),
    hd(z); warp(x, y, z, a) -> (x, y, z) crumples it; matf(centre, normal) chooses each face's material. Closed at
    the bottom (and the top if top)."""
    bm = bmesh.new()
    rings = []
    for j in range(rows + 1):
        z = H * j / rows
        ring = []
        for k in range(n):
            a = 2 * math.pi * k / n
            ca, sa = math.cos(a), math.sin(a)
            x = math.copysign(abs(ca) ** (2 / p), ca) * hw(z)
            y = math.copysign(abs(sa) ** (2 / p), sa) * hd(z)
            ring.append(bm.verts.new(warp(x, y, z, a) if warp else (x, y, z)))
        rings.append(ring)
    for r0, r1 in zip(rings[:-1], rings[1:]):
        for k in range(n):
            bm.faces.new((r0[k], r0[(k + 1) % n], r1[(k + 1) % n], r1[k]))
    bm.faces.new(list(reversed(rings[0])))
    if top:
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    ob = _raw(name, bm, mats, c, 70)
    if matf:
        _paint(ob, matf)
    return ob


def _roll_bun(c, crust, side, r=0.038, h=0.044, seed=0):
    """A soft white roll: a low dome, golden on top, paler round its sides where it touched its neighbours."""
    ob = tk.lathe('roll', [(0, 0), (r * 0.78, 0), (r * 0.95, h * 0.12), (r, h * 0.35), (r * 0.9, h * 0.68), (r * 0.58, h * 0.92), (0, h)], (0, 0, 0), crust, c, segs=16, resample=2)
    _map(ob, lambda q: (q.x, q.y, q.z + 0.0012 * noise.noise(Vector((q.x * 60, q.y * 60, seed))) * (q.z / h)))
    _mats(ob, side)
    _paint(ob, lambda q, nn: 1 if nn.z < 0.3 and q.z > h * 0.08 else None)
    return ob


def food_bread_rolls(tk):
    M, c = tk.mat, _c()
    paper = M('paper_bakery_bag', '#F7F2E8', rough=0.8, paint=0.05, scale=10)
    blue = M('paper_bakery_print_blue', '#5B86C2', rough=0.8, paint=0.04)
    inside = M('paper_bakery_bag_inside', '#EDE4D2', rough=0.85, paint=0.04)
    crust = M('food_roll_crust', '#E4AE6C', rough=0.6, paint=0.1, scale=8)
    side = M('food_roll_side', '#F4DDB4', rough=0.7, paint=0.06)
    fm = film_mat()
    H = 0.222
    hw = lambda z: 0.079 + 0.0025 * math.sin(z * 34)
    hd = lambda z: 0.05 * (1 - 0.94 * _s01((z - 0.15) / 0.07)) + 0.002

    def warp(x, y, z, a):
        f = _s01((z - 0.14) / 0.08)
        if abs(x) > 0.5 * hw(z):
            x -= math.copysign(0.024 * f * max(0.0, 1 - abs(y) / hd(z)) * min(1.0, (abs(x) / hw(z) - 0.5) / 0.4), x)
        x += 0.0012 * noise.noise(Vector((x * 30, y * 30, z * 30)))
        y += 0.0016 * noise.noise(Vector((x * 30 + 3, y * 30, z * 30))) * (0.4 + 0.6 * f)
        return (x, y, z)

    def matf(q, nn):
        if q.y < 0 and abs(q.x) < 0.05 and 0.028 < q.z < 0.148 and nn.y < -0.5:
            return 1
        if 0.16 < q.z < 0.172 or 0.176 < q.z < 0.18:
            return 2
        return None
    bag = paper_bag('bag', H, hw, hd, [paper, fm, blue, inside], c, n=40, rows=24, p=3.2, matf=matf, warp=warp)
    two_sided(bag, 0.0006, inner=3)
    # the top, folded over and pressed down
    roll = tk.loft_y('fold', [(-0.058, 0, H + 0.001, 0.0062, 0.0056), (-0.04, 0, H + 0.0015, 0.0068, 0.006), (0.04, 0, H + 0.0015, 0.0068, 0.006), (0.058, 0, H + 0.001, 0.0062, 0.0056)],
                     paper, c, n=14, p=2.6, resample=2)
    tk.rot(roll, rz=90, pivot=(0, 0, 0))
    _map(roll, lambda q: (q.x, q.y - 0.002, q.z - 0.001))
    # six rolls in three layers of two
    rnd = random.Random(4)
    for layer in range(3):
        for sx in (-1, 1):
            r = _roll_bun(c, crust, side, seed=layer * 2 + sx)
            tk.rot(r, rx=rnd.uniform(-8, 8), ry=sx * rnd.uniform(4, 12), rz=rnd.uniform(0, 360), pivot=(0, 0, 0.02))
            move([r], (sx * 0.0385, rnd.uniform(-0.003, 0.003), 0.0055 + layer * 0.046))


def food_baguette(tk):
    M, c = tk.mat, _c()
    crust = M('food_baguette_crust', '#D8A05A', rough=0.6, paint=0.12, scale=9)
    ear = M('food_baguette_ear', '#B9783A', rough=0.6, paint=0.1)
    cut = M('food_baguette_cut', '#F0CF8E', rough=0.7, paint=0.06)
    paper = M('paper_baguette_sleeve', '#F5EFE3', rough=0.8, paint=0.05, scale=10)
    red = M('paper_baguette_red', '#C8343C', rough=0.8)
    blue = M('paper_baguette_blue', '#3C6EB4', rough=0.8)
    inside = M('paper_baguette_inside', '#EAE0CC', rough=0.85)
    L = 0.6
    secs = [(-0.3, 0, 0.016, 0.005, 0.004), (-0.292, 0, 0.02, 0.016, 0.013), (-0.27, 0, 0.025, 0.027, 0.022), (-0.22, 0, 0.027, 0.031, 0.026), (-0.1, 0, 0.0275, 0.0325, 0.027),
            (0.05, 0, 0.028, 0.033, 0.028), (0.18, 0, 0.0275, 0.032, 0.027), (0.25, 0, 0.026, 0.029, 0.024), (0.283, 0, 0.021, 0.019, 0.016), (0.3, 0, 0.016, 0.006, 0.005)]
    body = tk.loft_y('baguette', secs, crust, c, n=24, p=2.3, resample=3)
    _map(body, lambda q: (q.x, q.y, (0.006 - (0.006 - q.z) * 0.25 if q.z < 0.006 else q.z) + 0.0008 * noise.noise(Vector((q.x * 50, q.y * 50, 2)))))
    tree = _tree([body])
    # the slashes, opened in the oven: a pale cut with the crust lifted into an ear along one side
    for i in range(6):
        yc = -0.215 + i * 0.086
        pts = []
        for k in range(7):
            f = k / 6 - 0.5
            x, y = f * 0.016 + 0.002, yc + f * 0.07
            z = _down(tree, x, y)
            if z is not None:
                pts.append((x, y, z - 0.0006))
        ww = [0.0012, 0.0035, 0.0048, 0.005, 0.0048, 0.0035, 0.0012][:len(pts)]
        sweep_m('cut', pts, ww, [0.0012] * len(pts), cut, c, n=8, p=2.0)
        epts = [(x - 0.0048 * (1 - abs(k / 6 * 2 - 1)) - 0.0006, y, z + 0.0016 * (1 - abs(k / 6 * 2 - 1)) + 0.0012) for k, (x, y, z) in enumerate(pts)]
        tk.tube_path('ear', epts, [0.0008, 0.0018, 0.0024, 0.0025, 0.0024, 0.0018, 0.0008][:len(epts)], ear, c, segs=6)
    # the paper sleeve over the lower part
    path, w, d = [], [], []
    for x, hw, hh, cz in ((-0.305, 0.03, 0.0012, 0.022), (-0.302, 0.04, 0.012, 0.025), (-0.29, 0.043, 0.026, 0.028), (-0.25, 0.044, 0.031, 0.029), (-0.1, 0.045, 0.0315, 0.029),
                          (0.0, 0.045, 0.032, 0.029), (0.035, 0.046, 0.0325, 0.029), (0.05, 0.047, 0.033, 0.029)):
        path.append((x, 0, cz))
        w.append(hw)
        d.append(hh)
    dp = tk.densify([(x, cz, ww, dd) for (x, _, cz), ww, dd in zip(path, w, d)], 3)
    sl = sweep_m('sleeve', [(q[0], 0, q[1]) for q in dp], [q[2] for q in dp], [q[3] for q in dp], [paper, red, blue, inside], c, n=32, p=3.0, cap='start',
                 matf=lambda i, k: 1 if k in (7, 8) else 2 if k in (6, 9) else 0)
    _map(sl, lambda q: (q.x + 0.0012 * noise.noise(Vector((q.x * 25, q.y * 25, q.z * 25))), q.y + 0.0012 * noise.noise(Vector((q.x * 25, 4, q.z * 25))), max(q.z, 0.0003)))
    two_sided(sl, 0.0005, inner=3)
    turn([body], rz=-90)
    turn(list(c.objects), rz=0)
    for o in list(c.objects):
        if o.name.startswith(('cut', 'ear')):
            tk.rot(o, rz=-90, pivot=(0, 0, 0))
    ground(list(c.objects))


def _croissant(c, crust, layer, L=0.08, seed=0):
    """A croissant lying flat: rolled from a triangle, so it is fat in the middle and thin at the horns, in bands."""
    R = L * 0.42
    n = 17
    path, w, d = [], [], []
    for i in range(n):
        t = i / (n - 1)
        a = math.radians(205 + 130 * t)
        rr = R * (1 + 0.15 * math.sin(math.pi * t))
        bump = 1 + 0.13 * math.cos(2 * math.pi * 3.5 * (t - 0.5))
        wd = (0.019 * math.sin(math.pi * t) ** 0.75 + 0.0025) * bump * L / 0.08
        path.append((rr * math.cos(a), rr * math.sin(a) + R * 0.7, 0.0))
        w.append(wd)
        d.append(wd * 0.82)
    ob = sweep_m('croissant', path, w, d, [crust, layer], c, matf=lambda i, k: 1 if (abs(math.cos(2 * math.pi * 3.5 * ((i + 0.5) / (n - 1) - 0.5))) < 0.3 and k in (2, 3, 8, 9)) else 0, n=12, p=2.2)
    _map(ob, lambda q: (q.x, q.y, max(q.z, -d[n // 2] * 0.7) + d[n // 2] * 0.7))
    return ob


def food_croissants(tk):
    M, c = tk.mat, _c()
    paper = M('paper_croissant_bag', '#F4ECDC', rough=0.8, paint=0.05, scale=10)
    gold = M('paper_croissant_print', '#D9A84A', rough=0.7, paint=0.04)
    inside = M('paper_bakery_bag_inside', '#EDE4D2', rough=0.85, paint=0.04)
    crust = M('food_croissant_crust', '#D6973E', rough=0.45, paint=0.12, scale=8)
    layer = M('food_croissant_layer', '#EFC57A', rough=0.55, paint=0.06)
    fm = film_mat()
    bag = tk.soft('bag', -0.094, -0.066, 0.006, 0.094, 0.066, 0.044, paper, c, r=0.016, puff=0.006, cuts=11)
    _map(bag, lambda q: (q.x + 0.001 * noise.noise(Vector((q.x * 30, q.y * 30, q.z * 30))), q.y, q.z + 0.0012 * noise.noise(Vector((q.x * 25, q.y * 25, 1))) * (q.z > 0.01)))
    _mats(bag, fm, gold, inside)

    def matf(q, nn):
        if nn.z > 0.5 and abs(q.x) < 0.07 and abs(q.y) < 0.044:
            return 1
        if nn.z > 0.5 and (0.074 < abs(q.x) < 0.082):
            return 2
        return None
    _paint(bag, matf)
    two_sided(bag, 0.0006, inner=3)
    # the open end folded under
    flap = tk.soft('flap', 0.088, -0.06, 0.0005, 0.106, 0.06, 0.003, paper, c, r=0.001, cuts=3)
    rnd = random.Random(3)
    for i, (x, y, rz) in enumerate(((-0.046, -0.022, 4), (0.046, -0.024, -3), (-0.045, 0.026, 183), (0.047, 0.024, 178))):
        cr = _croissant(c, crust, layer, L=0.084, seed=i)
        tk.rot(cr, rz=rz + rnd.uniform(-3, 3), pivot=(0, -0.01, 0))
        move([cr], (x, y * 1.12 + 0.012 * (1 if rz < 90 else -1) + 0.009, 0.0012))


def food_rye_bread(tk):
    M, c = tk.mat, _c()
    top = M('food_rye_top', '#3E2216', rough=0.35, paint=0.1, scale=8)
    side = M('food_rye_side', '#56321F', rough=0.75, paint=0.1, scale=8)
    seed_m = M('food_coriander_seed', '#B8996A', rough=0.6, paint=0.08)
    fm = film_mat()
    red = M('paper_rye_band_red', '#9E1C24', rough=0.7, paint=0.04)
    gold = M('paper_rye_band_gold', '#E2B84C', rough=0.5, paint=0.03)
    tie = M('metal_twist_tie', '#D9B36A', rough=0.4, paint=0.03)
    loaf = tk.soft('loaf', -0.088, -0.046, 0.0, 0.088, 0.046, 0.074, side, c, r=0.011, puff=0.005, cuts=8)
    _map(loaf, lambda q: (q.x, q.y, q.z + 0.004 * max(0, q.z - 0.05) / 0.024 * (1 - (q.x / 0.09) ** 2)))
    _mats(loaf, top)
    _paint(loaf, lambda q, nn: 1 if nn.z > 0.6 else None)
    tree = _tree([loaf])
    rnd = random.Random(9)
    for i in range(72):
        x, y = rnd.uniform(-0.078, 0.078), rnd.uniform(-0.038, 0.038)
        z = _down(tree, x, y)
        if z is not None:
            tk.blob('seed', (x, y, z + 0.0007), (0.0017, 0.0017, 0.0014), seed_m, c, rz=rnd.uniform(0, 90), segs=6, rings=4)
    # the clear bag, gathered and twisted shut at one end
    rows = [(-0.1, 0.044, 0.018, 0.016), (-0.0975, 0.044, 0.044, 0.038), (-0.093, 0.044, 0.054, 0.0475), (0.0, 0.044, 0.0545, 0.048), (0.089, 0.044, 0.054, 0.0475),
            (0.098, 0.045, 0.046, 0.038), (0.107, 0.046, 0.022, 0.018), (0.114, 0.047, 0.0085, 0.0075), (0.119, 0.047, 0.0072, 0.0066), (0.124, 0.047, 0.011, 0.0095),
            (0.131, 0.047, 0.017, 0.014), (0.137, 0.047, 0.02, 0.016)]
    dp = tk.densify(rows, 3)
    bag = sweep_m('bag', [(q[0], 0, q[1]) for q in dp], [q[2] for q in dp], [q[3] for q in dp], fm, c, n=32, p=4.0)
    _map(bag, lambda q: (q.x, q.y * (1 + 0.28 * math.cos(10 * math.atan2(q.z - 0.047, q.y)) * _s01((q.x - 0.119) / 0.016)),
                         0.047 + (q.z - 0.047) * (1 + 0.28 * math.cos(10 * math.atan2(q.z - 0.047, q.y)) * _s01((q.x - 0.119) / 0.016)) if q.x > 0.111 else q.z))
    tk.arc('tie', (0.119, 0, 0.047), 0.0082, 0, 360, 0.0012, tie, c, plane='yz', steps=16, segs=5)
    tk.tube_path('tie_end', [(0.119, 0.0, 0.055), (0.12, 0.002, 0.063), (0.122, 0.006, 0.069)], 0.0011, tie, c, segs=5)
    tk.tube_path('tie_end', [(0.119, 0.0, 0.055), (0.118, -0.003, 0.063), (0.117, -0.007, 0.068)], 0.0011, tie, c, segs=5)
    # the printed band round its middle
    band = [(x, 0.044, 0.0553, 0.0488) for x in (-0.036, -0.03, -0.024, 0.024, 0.03, 0.036)]
    sweep_m('band', [(q[0], 0, q[1]) for q in band], [q[2] for q in band], [q[3] for q in band], [red, gold], c, matf=lambda i, k: 1 if i in (0, 4) else 0, n=32, p=4.0, cap=False)
    ground(list(c.objects))


def _pao(c, crust, ear, cut, seed=0):
    """A pao frances: a little oval crusty roll with one long split along the top, its edge lifted in an ear."""
    secs = [(-0.047, 0, 0.012, 0.008, 0.007), (-0.042, 0, 0.018, 0.019, 0.015), (-0.028, 0, 0.022, 0.026, 0.021), (0.0, 0, 0.023, 0.028, 0.023), (0.028, 0, 0.022, 0.026, 0.021),
            (0.042, 0, 0.018, 0.019, 0.015), (0.047, 0, 0.012, 0.008, 0.007)]
    ob = tk.loft_y('pao', secs, crust, c, n=14, p=2.2, resample=2)
    _map(ob, lambda q: (q.x, q.y, (0.004 - (0.004 - q.z) * 0.3 if q.z < 0.004 else q.z) + 0.0006 * noise.noise(Vector((q.x * 70, q.y * 70, seed)))))
    tree = _tree([ob])
    pts = []
    for k in range(7):
        y = -0.033 + 0.066 * k / 6
        x = 0.002 * math.sin(k)
        pts.append((x, y, _down(tree, x, y) - 0.0004))
    sweep_m('split', pts, [0.001, 0.003, 0.0042, 0.0045, 0.0042, 0.003, 0.001], [0.001] * 7, cut, c, n=8, p=2.0)
    e = tk.tube_path('ear', [(x + 0.0045 * (1 - abs(k / 3 - 1)) + 0.0008, y, z + 0.0012 + 0.002 * (1 - abs(k / 3 - 1))) for k, (x, y, z) in enumerate(pts)],
                     [0.0008, 0.0018, 0.0026, 0.0028, 0.0026, 0.0018, 0.0008], ear, c, segs=6)
    return [ob] + [o for o in c.objects if o.name.startswith(('split', 'ear')) and o.get('used') is None]


def food_pao_frances(tk):
    M, c = tk.mat, _c()
    kraft = M('paper_kraft_bag', '#C9A27A', rough=0.85, paint=0.08, scale=10)
    inside = M('paper_kraft_inside', '#D8B892', rough=0.9, paint=0.06)
    green = M('paper_padaria_green', '#2E8A4E', rough=0.8, paint=0.04)
    yellow = M('paper_padaria_yellow', '#F2C230', rough=0.8, paint=0.04)
    crust = M('food_pao_crust', '#DFA356', rough=0.55, paint=0.12, scale=9)
    ear = M('food_pao_ear', '#C2803A', rough=0.55, paint=0.1)
    cut = M('food_pao_split', '#F2D69C', rough=0.7, paint=0.06)
    H = 0.118
    hw = lambda z: 0.06 + 0.003 * math.sin(z * 50)
    hd = lambda z: 0.038 + 0.002 * math.cos(z * 40)

    def warp(x, y, z, a):
        z2 = z + (z / H) ** 10 * 0.0045 * (_tri(a * 22 / (2 * math.pi)) - 0.5)
        flare = 1 + 0.06 * _s01((z - 0.095) / 0.023)
        return (x * flare + 0.0014 * noise.noise(Vector((x * 30, y * 30, z * 30))), y * flare + 0.0018 * noise.noise(Vector((x * 30 + 5, y * 30, z * 30))), z2)

    def matf(q, nn):
        if 0.05 < q.z < 0.062:
            return 2
        if 0.062 < q.z < 0.068:
            return 3
        return None
    bag = paper_bag('bag', H, hw, hd, [kraft, inside, green, yellow], c, n=40, rows=18, p=3.0, matf=matf, warp=warp, top=False)
    two_sided(bag, 0.0006, inner=1)
    rnd = random.Random(2)
    poses = [((-0.022, -0.004, 0.11), (64, 0, 12)), ((0.024, 0.006, 0.106), (-60, 0, -8)), ((0.0, 0.012, 0.092), (78, 0, 96)), ((-0.004, -0.004, 0.028), (0, 0, 94))]
    for i, (pos, (rx, ry, rz)) in enumerate(poses):
        before = set(c.objects)
        P = _pao(c, crust, ear, cut, seed=i)
        P = [o for o in c.objects if o not in before]
        turn(P, rx=rx, ry=ry, rz=rz, pivot=(0, 0, 0.023))
        move(P, (pos[0], pos[1], pos[2] - 0.023))


# ---------------------------------------------------------------------------------------------- Christmas cakes

def bow(c, mat, at, s=0.02, w=0.011, tails=0.03):
    """A ribbon bow tied on the front of something (facing -y): two loops, the knot, two tails hanging."""
    x0, y0, z0 = at
    P = []
    loop = [(0, 0), (-0.35, 0.3), (-0.8, 0.4), (-1.0, 0.12), (-0.86, -0.2), (-0.42, -0.17), (0, 0)]
    for sd in (-1, 1):
        pts = tk.densify([(x0 + sd * -x * s, y0 - 0.002 - 0.004 * abs(x), z0 + z * s) for x, z in loop], 4)
        P.append(sweep_m('bow', pts, [w / 2] * len(pts), [0.0005] * len(pts), mat, c, n=8, p=4.0, side=(0, 1, 0), hold=True))
        tail = tk.densify([(x0, y0 - 0.003, z0), (x0 + sd * 0.15 * s, y0 - 0.0035, z0 - tails * 0.4), (x0 + sd * 0.32 * s, y0 - 0.003, z0 - tails * 0.85), (x0 + sd * 0.38 * s, y0 - 0.0025, z0 - tails)], 3)
        P.append(sweep_m('tail', tail, [w * 0.45] * len(tail), [0.0005] * len(tail), mat, c, n=8, p=4.0, side=(1, 0, 0), hold=True))
    P.append(tk.soft('knot', x0 - w * 0.5, y0 - 0.0055, z0 - w * 0.55, x0 + w * 0.5, y0 - 0.0005, z0 + w * 0.55, mat, c, r=0.002, puff=0.001, cuts=3))
    return P


def holly_leaf(c, mat, vein, L=0.045, spikes=4):
    """A holly leaf: glossy, spiked round its edge, folded up along its midrib and curled. Base at (0, 0), tip at
    (L, 0), lying on z = 0."""
    w = 0.0125 * L / 0.045
    side = []
    for i in range(1, 2 * spikes):
        t = i / (2 * spikes)
        hw = w * math.sin(math.pi * min(1.0, 0.12 + t * 0.92)) ** 0.7
        side.append((L * t, hw * (1.3 if i % 2 else 0.82)))
    out = [(0.0, 0.0)] + side + [(L * 1.02, 0.0)] + [(x, -y) for x, y in reversed(side)]
    leaf, top = pillow('holly', out, 0.0011, mat, c, dome=0.4, inset=0.12, k=0)
    _map(leaf, lambda q: (q.x, q.y, q.z + 0.28 * abs(q.y) - 3.0 * (q.x - L / 2) ** 2 + 0.002 * math.sin(q.x / L * 6) * (q.y / w)))
    v = tk.tube_path('vein', [(x, 0, 0.0011 + 0.0004 - 3.0 * (x - L / 2) ** 2) for x in (0.0, L * 0.3, L * 0.6, L * 0.95)], [0.0007, 0.0006, 0.0005, 0.0003], vein, c, segs=4)
    return [leaf, v]


def holly_sprig(c, at, s=1.0, turn_=0.0):
    M = tk.mat
    green = M('plant_holly_green', '#2F6B3A', rough=0.22, paint=0.06)
    vein = M('plant_holly_vein', '#7FA868', rough=0.4)
    berry = M('plant_holly_berry', '#D01E2A', rough=0.2, paint=0.04)
    dark = M('plant_holly_berry_end', '#3A1E1A', rough=0.5)
    P = []
    for i, (rz, L, tilt) in enumerate(((25, 0.046, 6), (150, 0.042, 8), (265, 0.038, 5))):
        lf = holly_leaf(c, green, vein, L=L * s)
        turn(lf, ry=-tilt)
        move(lf, (0.004 * s, 0, 0.004 * s))
        turn(lf, rz=rz)
        P += lf
    for (x, y) in ((0.0, 0.0), (0.0085, 0.004), (0.002, 0.0088)):
        r = 0.0055 * s
        P.append(tk.blob('berry', (x * s, y * s, 0.006 * s + r), (r, r, r * 0.95), berry, c, segs=10, rings=7))
        P.append(tk.blob('end', (x * s, y * s, 0.006 * s + r * 1.93), (r * 0.22, r * 0.22, r * 0.1), dark, c, segs=6, rings=3))
    turn(P, rz=turn_)
    move(P, at)
    return P


def food_christmas_cake(tk):
    M, c = tk.mat, _c()
    board = M('metal_cake_board_gold', '#E3BE5A', rough=0.25, paint=0.05)
    icing = M('food_icing_white', '#FBF8F2', rough=0.45, paint=0.03, scale=6)
    red = M('fabric_ribbon_red', '#C8202F', rough=0.3, paint=0.05)
    gold = M('fabric_ribbon_gold_edge', '#E2B84C', rough=0.3, paint=0.03)
    tk.lathe('board', [(0, 0), (0.096, 0), (0.0995, 0.0015), (0.1, 0.0055), (0.098, 0.0085), (0.094, 0.009), (0, 0.009)], (0, 0, 0), board, c, segs=60, resample=0, pleats=(60, 0.004))
    top = 0.085
    tk.lathe('cake', [(0, top), (0.06, top), (0.076, top - 0.0008), (0.083, top - 0.003), (0.0865, top - 0.008), (0.0872, top - 0.016), (0.0872, 0.02), (0.0876, 0.012), (0.087, 0.009), (0, 0.009)],
             (0, 0, 0), icing, c, segs=56, resample=2)
    # the piped shells round its foot
    n = 80
    ring = [(0.0885 * math.cos(2 * math.pi * k / n), 0.0885 * math.sin(2 * math.pi * k / n), 0.0122 + 0.0009 * abs(math.sin(k * math.pi / 4))) for k in range(n)]
    tk.tube_path('shells', ring, [0.0022 + 0.0016 * abs(math.sin(k * math.pi / 4)) for k in range(n)], icing, c, segs=5, closed=True)
    # the ribbon round its side, gold-edged, and a bow at the front
    tk.lathe('ribbon', [(0.0871, 0.03), (0.0885, 0.0303), (0.0886, 0.0567), (0.0871, 0.057)], (0, 0, 0), red, c, segs=56, resample=0, closed=True)
    for z in (0.031, 0.056):
        tk.arc('edge', (0, 0, z), 0.0887, 0, 360, 0.0006, gold, c, plane='xy', steps=56, segs=4)
    bow(c, red, (0, -0.0886, 0.0435), s=0.019, w=0.012, tails=0.026)
    holly_sprig(c, (0.018, 0.012, top - 0.001), s=1.0, turn_=20)


def food_panettone(tk):
    M, c = tk.mat, _c()
    paper = M('paper_panettone_case', '#7E4E2A', rough=0.6, paint=0.06, scale=8)
    pgold = M('paper_panettone_gold', '#D9B05A', rough=0.4, paint=0.04)
    crust = M('food_panettone_crust', '#7A4622', rough=0.3, paint=0.12, scale=8)
    crumb = M('food_panettone_crumb', '#EAC57A', rough=0.6, paint=0.08, scale=12)
    box = M('paper_box_red', '#B8282E', rough=0.6, paint=0.05)
    bgold = M('paper_box_gold', '#E2B84C', rough=0.35, paint=0.04)
    ribbon = M('fabric_ribbon_gold', '#E9C25A', rough=0.3, paint=0.05)
    # the cake in its tall paper case
    case = tk.lathe('case', [(0, 0.0023), (0.072, 0.0023), (0.0748, 0.004), (0.0752, 0.06), (0.0756, 0.114), (0.0784, 0.118), (0.0786, 0.1205), (0.0765, 0.1208), (0.0742, 0.117),
                             (0.0738, 0.06), (0.0734, 0.006), (0, 0.006)], (0, 0, 0), paper, c, segs=56, resample=0)
    _mats(case, pgold)

    def pat(q, n):
        a = math.atan2(q.y, q.x)
        if 0.1 < q.z < 0.106 or 0.012 < q.z < 0.016:
            return 1
        if 0.022 < q.z < 0.094 and (_tri(a * 14 / (2 * math.pi) + q.z * 36) > 0.86 or _tri(a * 14 / (2 * math.pi) - q.z * 36) > 0.86):
            return 1
        return None
    _paint(case, pat)
    dome = tk.lathe('dome', [(0, 0.172), (0.02, 0.171), (0.045, 0.165), (0.064, 0.154), (0.077, 0.142), (0.0815, 0.132), (0.0805, 0.125), (0.0758, 0.121), (0.0738, 0.118), (0.073, 0.11)],
                    (0, 0, 0), crust, c, segs=56, resample=3)
    _map(dome, lambda q: (q.x, q.y, q.z + 0.0018 * noise.noise(Vector((q.x * 40, q.y * 40, 3))) * _s01((q.z - 0.124) / 0.01)))
    tree = _tree([dome])
    # the cross cut in its top, opened in the oven
    for ax in ((1, 0), (0, 1)):
        pts = []
        for k in range(9):
            t = -0.045 + 0.09 * k / 8
            x, y = ax[0] * t, ax[1] * t
            pts.append((x, y, _down(tree, x, y) - 0.0008))
        wd = [0.002, 0.004, 0.0055, 0.006, 0.0065, 0.006, 0.0055, 0.004, 0.002]
        sweep_m('cross', pts, wd, [0.0016] * 9, crumb, c, n=8, p=2.0, side=(ax[1], ax[0], 0), hold=True)
        for sd in (-1, 1):
            lip = [(x + ax[1] * sd * (w + 0.0012), y + ax[0] * sd * (w + 0.0012), z + 0.0018 * (w / 0.0065)) for (x, y, z), w in zip(pts, wd)]
            tk.tube_path('lip', lip, [0.0008] + [0.0018] * 7 + [0.0008], crust, c, segs=5)
    # the box it came in: open, the lid stood up behind, a gold ribbon round it tied in a bow at the front
    B, h, t = 0.0815, 0.058, 0.002
    tk.box('base', -B, -B, 0, B, B, t, box, c, bevel=0.0006, segs=1)
    for x0, y0, x1, y1 in ((-B, -B, B, -B + t), (-B, B - t, B, B), (-B, -B + t, -B + t, B - t), (B - t, -B + t, B, B - t)):
        tk.box('wall', x0, y0, 0, x1, y1, h, box, c, bevel=0.0006, segs=1)
    for a, b_ in (((-B, -B), (B, -B)), ((B, -B), (B, B)), ((B, B), (-B, B)), ((-B, B), (-B, -B))):
        tk.rod('gilt', (a[0], a[1], h), (b_[0], b_[1], h), 0.0012, bgold, c, segs=6)
        tk.rod('band', (a[0] * 1.004, a[1] * 1.004, 0.03), (b_[0] * 1.004, b_[1] * 1.004, 0.03), 0.0005, ribbon, c, segs=4)
    for x0, y0, x1, y1 in ((-B - 0.0007, -B - 0.0007, B + 0.0007, -B + 0.001), (-B - 0.0007, B - 0.001, B + 0.0007, B + 0.0007),
                           (-B - 0.0007, -B, -B + 0.001, B), (B - 0.001, -B, B + 0.0007, B)):
        tk.box('ribbon', x0, y0, 0.024, x1, y1, 0.036, ribbon, c)
    bow(c, ribbon, (0, -B - 0.0007, 0.03), s=0.02, w=0.012, tails=0.024)
    lid = []
    L2, d = B + 0.003, 0.028
    lid.append(tk.box('lid', -L2, -L2, 0, L2, L2, t, box, c, bevel=0.0006, segs=1))
    for x0, y0, x1, y1 in ((-L2, -L2, L2, -L2 + t), (-L2, L2 - t, L2, L2), (-L2, -L2 + t, -L2 + t, L2 - t), (L2 - t, -L2 + t, L2, L2 - t)):
        lid.append(tk.box('lid_wall', x0, y0, t, x1, y1, d, box, c, bevel=0.0006, segs=1))
    for x0, y0, x1, y1 in ((-L2 + 0.008, -L2 + 0.008, L2 - 0.008, -L2 + 0.011), (-L2 + 0.008, L2 - 0.011, L2 - 0.008, L2 - 0.008),
                           (-L2 + 0.008, -L2 + 0.011, -L2 + 0.011, L2 - 0.011), (L2 - 0.011, -L2 + 0.011, L2 - 0.008, L2 - 0.011)):
        lid.append(tk.box('lid_print', x0, y0, -0.0004, x1, y1, 0.0002, bgold, c))
    lid.append(tk.lathe('medal', [(0, -0.0005), (0.03, -0.0005), (0.031, 0.0)], (0, 0, 0), bgold, c, segs=40, resample=0))
    star = [(math.cos(math.radians(90 + 36 * k)) * (0.022 if k % 2 == 0 else 0.009), math.sin(math.radians(90 + 36 * k)) * (0.022 if k % 2 == 0 else 0.009)) for k in range(10)]
    st = prism('star', star, 0.0004, box, c, bevel=0.0, z0=-0.0009)
    lid.append(st)
    turn(lid, rx=-90)          # stood on its edge against the back of the box
    zs = min(v.co.z for o in lid for v in o.data.vertices)
    ys = min(v.co.y for o in lid for v in o.data.vertices)
    move(lid, (0, B + 0.0004 - ys, -zs))


# ---------------------------------------------------------------------------------------------- the roast: tins, china, tools

def cook_roasting_tin(tk):
    M, c = tk.mat, _c()
    blue = M('enamel_tin_blue', '#4F6E9E', rough=0.3, paint=0.05)
    cream = M('enamel_tin_cream', '#F4EEE2', rough=0.3, paint=0.03)
    navy = M('enamel_tin_rim', '#2B3550', rough=0.3, paint=0.03)
    speck = M('enamel_tin_speckle', '#EEF0F4', rough=0.3, paint=0.0)
    steel = M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03)
    W, D, H = 0.42, 0.29, 0.085
    a, b = W / 2, D / 2
    p = 7.0

    def inset(z):                                   # how far in the outside of the wall is at height z
        return 0.04 - 0.032 * (z - 0.007) / (H - 0.013)
    prof = [(b - 0.002, 0.0), (0.05, 0.0), (0.043, 0.0018), (0.04, 0.007), (0.008, H - 0.006), (0.0045, H - 0.003), (0.0, H - 0.0008), (0.0006, H + 0.0026),
            (0.0042, H + 0.0034), (0.0078, H + 0.0012), (0.0098, H - 0.004), (0.0418, 0.0085), (0.0448, 0.0036), (0.052, 0.003), (b - 0.002, 0.003)]
    tin = tk.loft('tin', [((0, 0, z), a - e, b - e) for e, z in prof], blue, c, n=60, p=p)
    _mats(tin, cream, navy)

    def part(q, n):
        if q.z > H - 0.0045:
            return 2
        radial = n.x * q.x / a ** 2 + n.y * q.y / b ** 2
        if (radial < -1e-3 and q.z > 0.001) or (n.z > 0.6 and q.z > 0.002):
            return 1
        return None
    _paint(tin, part)
    dots('speckle', [tin], 260, 0.0011, speck, c, seed=3, lift=0.00025, where=lambda q, n: 1.0 if (n.x * q.x / a ** 2 + n.y * q.y / b ** 2 > 1e-3 and 0.004 < q.z < H - 0.006) else 0.0)
    # folding wire handles on riveted lugs at each end, hanging down against the end walls
    for sx in (-1, 1):
        zl = H - 0.016
        xw = a - inset(zl)
        for y in (-0.06, 0.06):
            tk.box('lug', sx * xw - (0.0005 if sx > 0 else 0.0065), y - 0.008, zl - 0.007, sx * xw + (0.0065 if sx > 0 else 0.0005), y + 0.008, zl + 0.007, steel, c, bevel=0.0018, segs=2)
            tk.rod('rivet', (sx * (xw + 0.0062), y, zl), (sx * (xw + 0.0072), y, zl), 0.0022, steel, c, segs=8)
        zb = 0.026
        xo = lambda z: sx * (a - inset(z) + 0.0085)
        pts = [(sx * (xw + 0.003), -0.06 + 0.009, zl), (xo(zl), -0.06 + 0.009, zl - 0.002), (xo(zl - 0.02), -0.055, zl - 0.02), (xo(zb + 0.006), -0.05, zb + 0.004),
               (xo(zb), -0.035, zb), (xo(zb), 0.035, zb), (xo(zb + 0.006), 0.05, zb + 0.004), (xo(zl - 0.02), 0.055, zl - 0.02), (xo(zl), 0.06 - 0.009, zl - 0.002),
               (sx * (xw + 0.003), 0.06 - 0.009, zl)]
        tk.tube_path('handle', tk.densify(pts, 3), 0.0024, steel, c, segs=8)
    # the rack: a wire frame on four bent feet, with cross wires and a lifting loop at each end
    rz, rx, ry = 0.027, 0.15, 0.085
    corner = []
    for k, (cx, cy) in enumerate(((rx, ry), (-rx, ry), (-rx, -ry), (rx, -ry))):
        a0 = math.pi / 2 * k
        for j in range(4):
            ang = a0 + math.pi / 2 * j / 3
            corner.append((cx - math.copysign(0.012, cx) + math.cos(ang) * 0.012, cy - math.copysign(0.012, cy) + math.sin(ang) * 0.012, rz))
    tk.tube_path('rack', corner, 0.0022, steel, c, segs=6, closed=True)
    for i in range(11):
        x = -rx + 0.012 + (2 * rx - 0.024) * i / 10
        tk.rod('wire', (x, -ry, rz + 0.0028), (x, ry, rz + 0.0028), 0.0016, steel, c, segs=6)
    for y in (-0.03, 0.03):
        tk.rod('wire', (-rx, y, rz - 0.0006), (rx, y, rz - 0.0006), 0.0016, steel, c, segs=6)
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * (rx - 0.03), sy * ry
            tk.tube_path('foot', [(x - sx * 0.012, y, rz), (x, y, rz - 0.004), (x + sx * 0.004, y, 0.0062), (x + sx * 0.012, y, 0.0045)], 0.0018, steel, c, segs=6)
        tk.tube_path('loop', [(sx * rx, -0.025, rz), (sx * (rx + 0.008), -0.02, rz + 0.012), (sx * (rx + 0.01), 0.0, rz + 0.016), (sx * (rx + 0.008), 0.02, rz + 0.012), (sx * rx, 0.025, rz)],
                     0.0017, steel, c, segs=6)
    K.centre(0, 0)
    K.mark('floor', (0, 0, 0.003))
    K.mark('rim', (a - 0.014, 0, H - 0.005))


def cook_gravy_boat(tk):
    M, c = tk.mat, _c()
    cream = M('ceramic_gravy_cream', '#F8F1E3', rough=0.18, paint=0.02)
    gold = M('ceramic_gravy_gold', '#D9B36A', rough=0.3, paint=0.03)
    sy = 0.64
    sau = tk.lathe('saucer', [(0, 0.0015), (0.06, 0.0015), (0.064, 0.0), (0.075, 0.0), (0.08, 0.002), (0.097, 0.0085), (0.107, 0.0128), (0.1095, 0.0148), (0.1088, 0.0165),
                              (0.1055, 0.016), (0.096, 0.0115), (0.082, 0.0062), (0.072, 0.0052), (0, 0.0052)], (0, 0, 0), cream, c, segs=48, resample=0)
    line = tk.lathe('gilt', [(0.1035, 0.0154), (0.1075, 0.01635), (0.1075, 0.0166), (0.1035, 0.0157)], (0, 0, 0), gold, c, segs=48, resample=0, closed=True)
    for o in (sau, line):
        _map(o, lambda q: (q.x, q.y * sy, q.z))
    z0 = 0.0052
    prof = [(0, z0 + 0.0015), (0.024, z0 + 0.0015), (0.0262, z0), (0.0292, z0), (0.0298, z0 + 0.003), (0.0268, z0 + 0.0085), (0.031, z0 + 0.014), (0.04, z0 + 0.025),
            (0.0468, z0 + 0.038), (0.0495, z0 + 0.05), (0.05, z0 + 0.0545), (0.0485, z0 + 0.0552), (0.0474, z0 + 0.051), (0.0452, z0 + 0.039), (0.0385, z0 + 0.027),
            (0.03, z0 + 0.0175), (0.016, z0 + 0.0122), (0, z0 + 0.0118)]
    boat = tk.lathe('boat', prof, (0, 0, 0), cream, c, segs=44, resample=2)
    boat.data.materials.append(gold)
    rimz = z0 + 0.0535
    for poly in boat.data.polygons:
        poly.material_index = 1 if poly.center.z > rimz else 0
    top = z0 + 0.0552

    def shape(q):
        x, y, z = q.x, q.y, q.z
        up = _s01((z - z0 - 0.022) / 0.03)
        f = max(0.0, x / 0.05)
        g = max(0.0, -x / 0.05)
        x2 = x * 1.55 + 0.026 * f ** 3 * up
        y2 = y * 0.86 * (1 - 0.55 * f ** 4 * up)
        z2 = z + 0.02 * f ** 2.5 * up - 0.004 * g ** 2 * up
        return (x2, y2, z2)
    _map(boat, shape)
    # the handle, a loop at the back end
    tk.tube_path('handle', tk.densify([(-0.074, 0, top - 0.006), (-0.088, 0, top + 0.004), (-0.104, 0, top - 0.004), (-0.103, 0, z0 + 0.03), (-0.09, 0, z0 + 0.021), (-0.066, 0, z0 + 0.019)], 3),
                 [0.0042, 0.0046, 0.0046, 0.0044, 0.0042, 0.004, 0.004, 0.0038, 0.0038, 0.0038, 0.004, 0.0042, 0.0044, 0.0045, 0.0046, 0.0046], cream, c, segs=10)
    K.centre(0, 0)
    K.mark('floor', (0, 0, z0 + 0.0118))
    K.mark('rim', (-0.064, 0, top - 0.008))


def cook_platter(tk):
    M, c = tk.mat, _c()
    cream = M('ceramic_platter_cream', '#FBF5EA', rough=0.18, paint=0.02)
    green = M('ceramic_platter_holly', '#3F7A4E', rough=0.2, paint=0.04)
    gold = M('ceramic_platter_gold', '#D9B36A', rough=0.3, paint=0.03)
    sy = 0.7
    P = [tk.lathe('platter', [(0, 0.002), (0.15, 0.002), (0.155, 0.0), (0.17, 0.0), (0.175, 0.003), (0.19, 0.008), (0.228, 0.017), (0.238, 0.0198), (0.2405, 0.0215), (0.2392, 0.0232),
                              (0.2345, 0.0226), (0.2, 0.0146), (0.185, 0.0106), (0.172, 0.0078), (0.15, 0.0072), (0, 0.007)], (0, 0, 0), cream, c, segs=60, resample=0, smooth_angle=50)]
    P.append(tk.lathe('rim', [(0.2015, 0.0151), (0.2175, 0.0189), (0.2318, 0.0223), (0.2316, 0.0227), (0.2173, 0.0193), (0.2013, 0.0155)], (0, 0, 0), green, c, segs=60, resample=0, closed=True))
    P.append(tk.lathe('line', [(0.1935, 0.0133), (0.1965, 0.0141), (0.1964, 0.0144), (0.1934, 0.0136)], (0, 0, 0), gold, c, segs=60, resample=0, closed=True))
    P.append(tk.lathe('edge', [(0.236, 0.0229), (0.2398, 0.0229), (0.2398, 0.0233), (0.236, 0.0233)], (0, 0, 0), gold, c, segs=60, resample=0, closed=True))
    for o in P:
        _map(o, lambda q: (q.x, q.y * sy, q.z))
    # little gilt holly sprigs painted round the green band
    for k in range(10):
        a = 2 * math.pi * (k + 0.5) / 10
        r = 0.209
        x, y = math.cos(a) * r, math.sin(a) * r * sy
        z = 0.0168 + 0.0002
        ang = math.degrees(math.atan2(math.sin(a) * sy, math.cos(a))) + 90
        for side in (-1, 1):
            lf = tk.blob('leaf', (0, side * 0.0035, 0), (0.0048, 0.0018, 0.0003), gold, c, rz=side * 25, segs=6, rings=3)
            tk.rot(lf, rx=13.5, pivot=(0, 0, 0))                       # lying on the slope of the rim
            tk.rot(lf, rz=ang + 180, pivot=(0, 0, 0))
            move([lf], (x, y, z + 0.0007))
        tk.blob('berry', (x, y, z + 0.0009), (0.0014, 0.0014, 0.0005), M('ceramic_platter_red', '#C8343C', rough=0.2), c, segs=6, rings=3)
    K.centre(0, 0)
    K.mark('floor', (0, 0, 0.007))
    K.mark('rim', (0.18, 0, 0.0095))


def _carving_handle(c, wood, steel, x0, L):
    """A carving handle along +x from x0: a stag-coloured grip with three rivets and a steel cap."""
    h = tk.loft_y('handle', [(x0, 0, 0, 0.0075, 0.0095), (x0 + 0.015, 0, 0, 0.0085, 0.0108), (x0 + L * 0.55, 0, 0, 0.0088, 0.0112), (x0 + L - 0.012, 0, 0, 0.0095, 0.0124),
                             (x0 + L - 0.002, 0, 0, 0.0082, 0.011), (x0 + L, 0, 0, 0.005, 0.007)], wood, c, n=18, p=2.4)
    _map(h, lambda q: (q.y, q.x, q.z))
    P = [h]
    for i in range(3):
        x = x0 + 0.02 + i * (L - 0.04) / 2
        P.append(tk.rod('rivet', (x, 0, -0.0105), (x, 0, 0.0105), 0.0026, steel, c, segs=10))
    P.append(tk.lathe('cap', [(0.0, x0 + L + 0.003), (0.0055, x0 + L + 0.0025), (0.0078, x0 + L), (0.0075, x0 + L - 0.003)], (0, 0, 0), steel, c, segs=16, axis='x', resample=0))
    P.append(tk.lathe('ferrule', [(0.0072, x0 - 0.001), (0.0086, x0 + 0.001), (0.0086, x0 + 0.006), (0.0077, x0 + 0.0075)], (0, 0, 0), steel, c, segs=16, axis='x', resample=0))
    return P


def cook_carving_set(tk):
    M, c = tk.mat, _c()
    blade = M('metal_knife_blade', '#D5D9DE', rough=0.2, paint=0.03)
    steel = M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03)
    wood = M('wood_carving_handle', '#6E4A34', rough=0.45, paint=0.12, scale=4)
    rest = M('wood_knife_rest', '#8A5A3C', rough=0.5, paint=0.1, scale=3)
    # the knife, lying on its side: a long blade curving up to the point
    out = [(0.0, 0.009), (0.06, 0.0095), (0.14, 0.0085), (0.185, 0.0055), (0.205, 0.0005), (0.2, -0.003), (0.17, -0.009), (0.1, -0.0135), (0.02, -0.0145), (0.0, -0.0135)]
    bl = prism('blade', out, 0.0018, blade, c, bevel=0.0, z0=-0.0009)
    _map(bl, lambda q: (q.x, q.y, q.z * (0.25 + 0.75 * _s01((q.y + 0.014) / 0.012))))      # ground thin to the edge
    knife = [bl, tk.box('bolster', -0.012, -0.0105, -0.006, 0.0, 0.0095, 0.006, steel, c, bevel=0.003, segs=2)] + _carving_handle(c, wood, steel, -0.132, 0.12)
    turn(knife, rz=180)
    # the fork: two long tines, a curved neck, a guard, the same handle
    fork = [tk.box('fbolster', -0.012, -0.0085, -0.006, 0.0, 0.0085, 0.006, steel, c, bevel=0.003, segs=2)] + _carving_handle(c, wood, steel, -0.128, 0.116)
    fork.append(sweep_m('shank', [(0.0, 0, 0), (0.02, 0, 0.0005), (0.045, 0, 0.0015), (0.062, 0, 0.002)], [0.0042, 0.0036, 0.0032, 0.0052], [0.0022, 0.002, 0.0019, 0.0019], steel, c, n=10, p=3.0))
    for sd in (-1, 1):
        fork.append(tk.tube_path('tine', [(0.062, sd * 0.0035, 0.002), (0.085, sd * 0.0052, 0.0024), (0.115, sd * 0.0055, 0.0032), (0.14, sd * 0.0052, 0.0046), (0.152, sd * 0.0048, 0.0058)],
                                 [0.0021, 0.0019, 0.0016, 0.0011, 0.0003], steel, c, segs=8))
    fork.append(tk.tube_path('guard', [(0.004, -0.004, 0.003), (0.007, -0.016, 0.009), (0.009, -0.006, 0.019), (0.009, 0.006, 0.019), (0.007, 0.016, 0.009), (0.004, 0.004, 0.003)],
                             0.0016, steel, c, segs=6))
    turn(fork, rz=180)
    # a walnut rest with a notch for each
    rb = tk.box('rest', -0.014, -0.05, 0, 0.014, 0.05, 0.02, rest, c, bevel=0.004, segs=3)
    for y in (-0.024, 0.024):
        tk.cut(rb, tk.rod('notch', (-0.03, y, 0.0255), (0.03, y, 0.0255), 0.0115, None, c, segs=20))
    rb.data.materials.clear()
    rb.data.materials.append(rest)
    # laid on the rest at the bolster, handles down on the board, blades lifted
    for P, y, zr in ((knife, -0.024, 0.0105), (fork, 0.024, 0.0108)):
        turn(P, ry=-math.degrees(math.asin((zr + 0.003) / 0.12)), pivot=(0, 0, 0))
        move(P, (0.006, y, zr + 0.0035 + 0.0035))
    ground(list(c.objects))


def cook_baster(tk):
    M, c = tk.mat, _c()
    glass = M('glass_clear', '#E9F4F5', rough=0.08, paint=0.0)
    rubber = M('rubber_baster_red', '#C8262E', rough=0.45, paint=0.05)
    collar = M('plastic_baster_collar', '#F2EEE6', rough=0.35, paint=0.03)
    mark = M('paint_baster_scale', '#2E3A55', rough=0.5)
    P = [tk.lathe('tube', [(0.0, 0.152), (0.0022, 0.1515), (0.0034, 0.149), (0.004, 0.14), (0.0062, 0.1), (0.0105, 0.055), (0.0138, 0.032), (0.0148, 0.015), (0.015, -0.055), (0.0147, -0.064), (0, -0.065)],
                  (0, 0, 0), glass, c, segs=24, axis='x', resample=2)]
    P.append(tk.lathe('collar', [(0.0146, -0.052), (0.0165, -0.053), (0.0168, -0.064), (0.0158, -0.066)], (0, 0, 0), collar, c, segs=24, axis='x', resample=0))
    P.append(tk.lathe('bulb', [(0.0152, -0.062), (0.0162, -0.068), (0.0182, -0.074), (0.0235, -0.086), (0.0258, -0.103), (0.0245, -0.122), (0.019, -0.137), (0.011, -0.146), (0.004, -0.149), (0, -0.1495)],
                      (0, 0, 0), rubber, c, segs=24, axis='x', resample=3))
    for i, x in enumerate((-0.04, -0.03, -0.02, -0.01, 0.0, 0.01)):
        long_ = i % 2 == 0
        P.append(tk.tube_path('scale', [(x, math.cos(math.radians(a)) * 0.0152, math.sin(math.radians(a)) * 0.0152) for a in range(-115 if long_ else -105, -64 if long_ else -74, 10)],
                              0.0005, mark, c, segs=4))
    turn(P, ry=5.2)
    ground(P)


def cook_jug(tk):
    M, c = tk.mat, _c()
    glass = M('glass_clear', '#E9F4F5', rough=0.08, paint=0.0)
    red = M('paint_jug_scale', '#D8343A', rough=0.5)
    H = 0.132
    prof = [(0, 0.0), (0.05, 0.0), (0.0535, 0.0025), (0.0552, 0.012), (0.0598, H - 0.004), (0.0612, H - 0.0012), (0.06, H), (0.0578, H - 0.0004), (0.057, H - 0.004),
            (0.0526, 0.014), (0.0505, 0.0085), (0.044, 0.0075), (0, 0.0072)]
    jug = tk.lathe('jug', prof, (0, 0, 0), glass, c, segs=48, resample=2)

    def spout(q):
        f = max(0.0, -q.x / 0.06) ** 6
        up = _s01((q.z - 0.095) / 0.035)
        return (q.x - 0.016 * f * up, q.y * (1 - 0.25 * f * up), q.z + 0.006 * f * up)
    _map(jug, spout)
    tk.tube_path('handle', tk.densify([(0.056, 0, H - 0.014), (0.074, 0, H - 0.008), (0.093, 0, H - 0.022), (0.097, 0, 0.07), (0.092, 0, 0.04), (0.078, 0, 0.03), (0.055, 0, 0.026)], 3),
                 0.0062, glass, c, segs=10)
    # the scale printed on the front
    def r_out(z):
        return 0.0552 + (0.0598 - 0.0552) * (z - 0.012) / (H - 0.016) + 0.0004
    for i in range(10):
        z = 0.025 + i * 0.0098
        major = i % 2 == 1
        a0, a1 = (-104, -76) if major else (-98, -82)
        tk.tube_path('scale', [(math.cos(math.radians(a)) * r_out(z), math.sin(math.radians(a)) * r_out(z), z) for a in range(a0, a1 + 1, 4)], 0.00055, red, c, segs=4)
        if major:
            for j in range(1 + i // 4):
                tk.blob('figure', (math.cos(math.radians(-70 + j * 2.6)) * r_out(z), math.sin(math.radians(-70 + j * 2.6)) * r_out(z), z), (0.0011, 0.0005, 0.0019), red, c, segs=6, rings=4)
    tk.tube_path('spine', [(math.cos(math.radians(-90)) * r_out(z), math.sin(math.radians(-90)) * r_out(z), z) for z in (0.02, 0.06, 0.1, 0.115)], 0.0005, red, c, segs=4)
    K.centre(0, 0)
    K.mark('floor', (0, 0, 0.0072))
    K.mark('rim', (0.052, 0, H - 0.007))


# ---------------------------------------------------------------------------------------------- crackers and the crown

def _cracker_profile(x_from, x_to):
    """Outer radius of a cracker along its length (x from -0.16 to 0.16): pinked ends, crimped necks, the body."""
    half = [(0.0, 0.024), (0.03, 0.024), (0.06, 0.024), (0.072, 0.0238), (0.078, 0.022), (0.083, 0.016), (0.087, 0.0112), (0.0915, 0.0094), (0.096, 0.0112),
            (0.1, 0.016), (0.104, 0.0205), (0.11, 0.0215), (0.13, 0.0216), (0.15, 0.0219), (0.158, 0.0223), (0.16, 0.0226)]
    pts = [(-x, r) for x, r in reversed(half[1:])] + half
    return [(x, r) for x, r in pts if x_from - 1e-9 <= x <= x_to + 1e-9]


def _cracker_shell(c, mats, x_from, x_to, segs=32, torn=None, seed=0):
    """The foil tube of a cracker from x_from to x_to as a thin closed shell (outside, rim, inside), its necks
    crimped in pleats, its ends pinked in a zigzag (or torn, for the end at x_to when torn)."""
    out = _cracker_profile(x_from, x_to)
    if torn:
        out = out + [(x_to, out[-1][1])] if abs(out[-1][0] - x_to) > 1e-6 else out
    t = 0.0004
    prof = [(r, x) for x, r in out] + [(r - t, x) for x, r in reversed(out)]
    ob = tk.lathe('cracker', prof, (0, 0, 0), mats[0], c, segs=segs, axis='x', resample=0, closed=True, smooth_angle=60)
    for m in mats[1:]:
        ob.data.materials.append(m)
    rnd = random.Random(seed)
    jag = [rnd.uniform(-1, 1) for _ in range(segs * 2)]

    def shape(q):
        a = math.atan2(q.z, q.y)
        r = math.hypot(q.y, q.z)
        ax = abs(q.x)
        g = math.exp(-((ax - 0.0915) / 0.0085) ** 2)
        g2 = math.exp(-((ax - 0.0915) / 0.022) ** 2)
        r *= 1 + 0.2 * g * math.cos(12 * a) + 0.05 * g2 * math.cos(12 * a + 0.4)
        x = q.x
        if ax > 0.155 and not (torn and q.x > x_to - 0.006):
            x += math.copysign(0.0042 * _tri(a * 18 / (2 * math.pi)), q.x)
        if torn and q.x > x_to - 0.012:
            k = (a / (2 * math.pi) % 1.0) * len(jag)
            i0 = int(k) % len(jag)
            f = k - int(k)
            j = jag[i0] * (1 - f) + jag[(i0 + 1) % len(jag)] * f
            w = (q.x - (x_to - 0.012)) / 0.012
            x += w * (0.006 * j + 0.0025 * math.sin(a * 23))
            r *= 1 - 0.08 * w * (0.5 + 0.5 * math.sin(a * 7 + seed))
        return (x, math.cos(a) * r, math.sin(a) * r)
    _map(ob, shape)

    def part(ctr, n):
        r = math.hypot(ctr.y, ctr.z)
        rad = (n.y * ctr.y + n.z * ctr.z) / max(r, 1e-6)
        if rad < -0.2:
            return 2                                    # the inside of the foil, paper-white
        if abs(ctr.x) > 0.149 or 0.134 < abs(ctr.x) < 0.14:
            return 1                                    # gold at the pinked edges and a stripe near them
        return None
    _paint(ob, part)
    return ob


def _cracker_band(c, gold, x0, x1, torn=None, segs=32):
    prof = [(0.0241, x0), (0.0247, x0 + 0.0008), (0.0247, x1 - 0.0008), (0.0241, x1)]
    ob = tk.lathe('band', prof + [(r - 0.0004, x) for r, x in reversed(prof)], (0, 0, 0), gold, c, segs=segs, axis='x', resample=0, closed=True)
    for x in (x0 + 0.0035, x1 - 0.0035):
        if not torn or x < torn - 0.004:
            tk.lathe('rib', [(0.0247, x - 0.0008), (0.0252, x), (0.0247, x + 0.0008)], (0, 0, 0), gold, c, segs=segs, axis='x', resample=0)
    return ob


def cracker(tk):
    M, c = tk.mat, _c()
    red = M('metal_foil_red', '#C8202F', rough=0.25, paint=0.06, scale=6)
    gold = M('metal_foil_gold', '#E2B84C', rough=0.25, paint=0.05, scale=6)
    inside = M('paper_cracker_inside', '#F6EEDC', rough=0.8, paint=0.03)
    _cracker_shell(c, [red, gold, inside], -0.16, 0.16, segs=32)
    _cracker_band(c, gold, -0.022, 0.022)
    # a gold star on the band
    star = [(math.cos(math.radians(90 + 36 * k)) * (0.0085 if k % 2 == 0 else 0.0036), math.sin(math.radians(90 + 36 * k)) * (0.0085 if k % 2 == 0 else 0.0036)) for k in range(10)]
    st = prism('star', star, 0.0005, red, c, bevel=0.0, z0=0.0)
    _map(st, lambda q: (q.x, -0.0249 - q.z, q.y))
    P = list(c.objects)
    move(P, (0, 0, 0.024))
    ground(P)


def cracker_half(tk):
    M, c = tk.mat, _c()
    red = M('metal_foil_red', '#C8202F', rough=0.25, paint=0.06, scale=6)
    gold = M('metal_foil_gold', '#E2B84C', rough=0.25, paint=0.05, scale=6)
    inside = M('paper_cracker_inside', '#F6EEDC', rough=0.8, paint=0.03)
    card = M('paper_cracker_card', '#D9C39C', rough=0.85, paint=0.05)
    snap = M('paper_cracker_snap', '#EADFC8', rough=0.8)
    strip = M('paper_cracker_snap_strip', '#8A7A62', rough=0.7)
    x1 = 0.018
    _cracker_shell(c, [red, gold, inside], -0.16, x1, segs=28, torn=x1, seed=4)
    _cracker_band(c, gold, -0.022, 0.012, torn=0.012, segs=24)
    # the card tube inside the body, its end showing in the torn mouth, and the snap's torn strip poking out
    tk.lathe('card', [(0.0228, -0.068), (0.0232, -0.066), (0.0232, 0.004), (0.0228, 0.005), (0.0222, 0.005), (0.0222, -0.068)], (0, 0, 0), card, c, segs=20, axis='x', resample=0, closed=True)
    sn = tk.box('snap', -0.04, -0.0045, -0.0195, x1 + 0.016, 0.0045, -0.0191, snap, c)
    _map(sn, lambda q: (q.x + (0.002 * math.sin(q.y * 900) if q.x > x1 + 0.014 else 0), q.y, q.z + 0.006 * max(0, q.x - x1) / 0.016))
    tk.box('snap_strip', x1 - 0.004, -0.0022, -0.01909, x1 + 0.012, 0.0022, -0.0189, strip, c)
    P = list(c.objects)
    move(P, (0, 0, 0.024))
    ground(P)


def paper_crown(tk):
    M, c = tk.mat, _c()
    paper = M('paper_tissue_yellow', '#F6D35A', rough=0.85, paint=0.08, scale=14)
    pts, base_h = 8, 0.034
    na, nh = 80, 4
    rx, ry = 0.0905, 0.082
    t = 0.0004
    rnd = random.Random(6)
    crink = [rnd.uniform(-1, 1) for _ in range(na)]

    def top(a):
        return base_h + 0.03 * _tri(a / (2 * math.pi) * pts + 0.5)

    def at(k, j, inner):
        a = 2 * math.pi * k / na
        h = top(a) * j / nh
        cr = 1 + 0.012 * crink[k % na] + 0.006 * math.sin(a * 37 + j)
        flare = 1 + 0.06 * (h / 0.064)
        r = 1 - (t / rx if inner else 0)
        return Vector((math.cos(a) * rx * cr * flare * r, math.sin(a) * ry * cr * flare * r, h))
    bm = bmesh.new()
    O = [[bm.verts.new(at(k, j, False)) for j in range(nh + 1)] for k in range(na)]
    I = [[bm.verts.new(at(k, j, True)) for j in range(nh + 1)] for k in range(na)]
    for k in range(na):
        k2 = (k + 1) % na
        for j in range(nh):
            bm.faces.new((O[k][j], O[k2][j], O[k2][j + 1], O[k][j + 1]))
            bm.faces.new((I[k][j], I[k][j + 1], I[k2][j + 1], I[k2][j]))
        bm.faces.new((O[k][nh], O[k2][nh], I[k2][nh], I[k][nh]))
        bm.faces.new((O[k][0], I[k][0], I[k2][0], O[k2][0]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    _raw('crown', bm, paper, c, 50)
    # the glued seam at the back: an overlapping flap, its fold showing
    a0, a1 = math.radians(84), math.radians(96)
    bm = bmesh.new()
    rows = []
    for k in range(7):
        a = a0 + (a1 - a0) * k / 6
        row = []
        for j in range(nh + 1):
            h = top(a) * j / nh * 0.98
            flare = 1 + 0.06 * (h / 0.064)
            row.append(bm.verts.new((math.cos(a) * (rx + 0.0009) * flare, math.sin(a) * (ry + 0.0009) * flare, h)))
        rows.append(row)
    for k in range(6):
        for j in range(nh):
            bm.faces.new((rows[k][j], rows[k + 1][j], rows[k + 1][j + 1], rows[k][j + 1]))
    flap = _raw('seam', bm, paper, c, 50)
    two_sided(flap, 0.0003)
    tk.tube_path('fold', [(math.cos(a0) * (rx + 0.001) * (1 + 0.06 * z / 0.064), math.sin(a0) * (ry + 0.001) * (1 + 0.06 * z / 0.064), z) for z in (0.001, 0.015, 0.03, top(a0) * 0.97)],
                 0.0005, paper, c, segs=4)


# ---------------------------------------------------------------------------------------------- shapes for the cook_kit
# Each returns its objects in the one plain material it is given, built round (0, 0) standing on z = 0 (the game
# colours a whole piece one colour, so what tells them apart is their shape).

def kit_leaf(c, m):
    """A torn leaf, cooked soft: wrinkled, cupped, a raised midrib, one edge ragged. About 4 cm."""
    nr, na = 7, 24
    rnd = random.Random(8)
    tear = [rnd.uniform(0.78, 1.0) for _ in range(na)]

    def R(k):
        a = 2 * math.pi * k / na
        r = math.hypot(0.021 * math.cos(a), 0.0145 * math.sin(a)) * (1 + 0.06 * math.sin(3 * a + 1))
        if 0.55 * math.pi < a < 1.2 * math.pi:
            r *= tear[k]                                        # where it was torn from the rest
        return a, r

    def P(i, k, top):
        a, r = R(k)
        f = i / nr
        x, y = math.cos(a) * r * f, math.sin(a) * r * f
        z = 0.0016 * noise.noise(Vector((x * 160, y * 160, 2))) + 9.0 * y * y + 3.0 * x * x + 0.0009 * math.exp(-(y / 0.0018) ** 2) * (1 - f * 0.5)
        return (x, y, z + (0.0008 if top else 0.0))
    bm = bmesh.new()
    ct, cb = bm.verts.new(P(0, 0, True)), bm.verts.new(P(0, 0, False))
    T = [[bm.verts.new(P(i, k, True)) for k in range(na)] for i in range(1, nr + 1)]
    B = [[bm.verts.new(P(i, k, False)) for k in range(na)] for i in range(1, nr + 1)]
    for k in range(na):
        k2 = (k + 1) % na
        bm.faces.new((ct, T[0][k], T[0][k2]))
        bm.faces.new((cb, B[0][k2], B[0][k]))
        for i in range(nr - 1):
            bm.faces.new((T[i][k], T[i + 1][k], T[i + 1][k2], T[i][k2]))
            bm.faces.new((B[i][k], B[i][k2], B[i + 1][k2], B[i + 1][k]))
        bm.faces.new((T[-1][k], B[-1][k], B[-1][k2], T[-1][k2]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    ob = _raw('leaf', bm, m, c, 70)
    ground([ob])
    return [ob]


def kit_pea(c, m):
    """A pea or a little sprout: round, not quite even. About 1.2 cm."""
    ob, _ = lump('pea', (0.006, 0.0058, 0.0057), m, c, seed=2, bump=0.05, freq=2.0, flat=0.06, segs=14, rings=9)
    return [ob]


def kit_dumpling(c, m):
    """A jiaozi: a half-moon of dough, its edge pinched up into a crest and pleated along one side. About 5 cm."""
    nu, nv = 24, 16
    bm = bmesh.new()
    rings = []
    for i in range(nu + 1):
        u = i / nu
        s = math.sin(math.pi * u)
        x = -0.025 + 0.05 * u
        w = 0.0125 * s ** 0.6 + 0.0004
        h = 0.0115 * s ** 0.5 + 0.0004
        crest = 0.0042 * s ** 0.6 * (1 + 0.25 * math.sin(u * math.pi * 10))
        bend = 0.0095 * (1 - (2 * u - 1) ** 2)
        ring = []
        for k in range(nv):
            a = 2 * math.pi * k / nv
            cy, sz = math.cos(a), math.sin(a)
            if sz >= 0:
                yy = w * cy * (1 - 0.88 * sz ** 1.4)
                zz = h * 0.42 + (h * 0.58 + crest) * sz
                if cy < 0:
                    yy -= 0.0011 * abs(math.sin(u * math.pi * 10)) * sz * s       # the pleats, on the front
            else:
                yy = w * cy
                zz = h * 0.42 + h * 0.42 * sz
            ring.append(bm.verts.new((x, yy + bend, max(zz, 0.0))))
        rings.append(ring)
    for r0, r1 in zip(rings[:-1], rings[1:]):
        for k in range(nv):
            bm.faces.new((r0[k], r0[(k + 1) % nv], r1[(k + 1) % nv], r1[k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    ob = _raw('dumpling', bm, m, c, 60)
    ground([ob])
    return [ob]


def kit_bun(c, m):
    """A steamed bao: a soft dome gathered at the top into twisting pleats round a little knot. About 6 cm."""
    ob = tk.lathe('bun', [(0, 0), (0.025, 0), (0.0295, 0.0035), (0.0305, 0.011), (0.028, 0.02), (0.021, 0.028), (0.012, 0.0335), (0.005, 0.0355), (0, 0.0352)],
                  (0, 0, 0), m, c, segs=40, resample=3)

    def pleat(q):
        r = math.hypot(q.x, q.y)
        a = math.atan2(q.y, q.x)
        f = _s01((q.z - 0.016) / 0.014) * (1 - _s01((0.004 - r) / 0.004))
        wave = math.sin(14 * a + 120 * r)
        r2 = r * (1 + 0.05 * wave * f)
        return (math.cos(a) * r2, math.sin(a) * r2, q.z + 0.0012 * wave * f)
    _map(ob, pleat)
    knot = tk.blob('knot', (0, 0, 0.0355), (0.0042, 0.0042, 0.0028), m, c, segs=10, rings=6)
    return [ob, knot]


def kit_flecks(c, m):
    """A pinch of something scattered: tiny flat flakes of herb or spice over about 6 cm, thickest in the middle."""
    rnd = random.Random(5)
    P = []
    for i in range(46):
        r = abs(rnd.gauss(0, 0.012))
        if r > 0.03:
            r = rnd.uniform(0, 0.03)
        a = rnd.uniform(0, 2 * math.pi)
        x, y = math.cos(a) * r, math.sin(a) * r
        s = rnd.uniform(0.0008, 0.0018)
        n = rnd.choice((4, 5))
        pts = [(x + math.cos(2 * math.pi * k / n + a) * s * rnd.uniform(0.6, 1.3), y + math.sin(2 * math.pi * k / n + a) * s * rnd.uniform(0.6, 1.3)) for k in range(n)]
        P.append(prism('fleck', pts, 0.0003, m, c, bevel=0.0, z0=rnd.uniform(0, 0.0003)))
    ground(P)
    return P


def kit_nest(c, m):
    """A loose nest of noodles, about 10 cm across and 3 cm high: strands wound round and over each other."""
    rnd = random.Random(3)
    P = []
    for i in range(11):
        r0 = rnd.uniform(0.018, 0.04)
        a0 = rnd.uniform(0, 2 * math.pi)
        turns = rnd.uniform(1.1, 1.6)
        ph, ph2 = rnd.uniform(0, 6), rnd.uniform(0, 6)
        pts = []
        n = 38
        for k in range(n):
            t = k / (n - 1)
            a = a0 + 2 * math.pi * turns * t
            r = r0 + 0.007 * math.sin(3 * a + ph) + 0.0025 * math.sin(11 * a + ph2) + (t - 0.5) * 0.012
            r = max(0.01, min(0.048, r))
            z = 0.0016 + 0.026 * (0.5 + 0.5 * math.sin(a * 1.3 + ph)) * (1 - ((r - 0.028) / 0.03) ** 2) * 0.9
            pts.append((math.cos(a) * r, math.sin(a) * r, max(0.0016, z)))
        P.append(tk.tube_path('noodle', pts, 0.0016, m, c, segs=5))
    ground(P)
    return P


def kit_carved(c, m):
    """A slice carved from a roast: an uneven oval, soft in the middle, its edge a raised, roughened rim of crust
    (the darker edge, in shape). About 9 cm."""
    out = [(-0.045, 0.004), (-0.038, 0.022), (-0.015, 0.031), (0.015, 0.03), (0.038, 0.021), (0.046, 0.002), (0.039, -0.019), (0.014, -0.029), (-0.016, -0.028), (-0.039, -0.018)]
    sl, top = pillow('slice', out, 0.0042, m, c, dome=0.15, inset=0.1, k=4, rough=0.0004, seed=2)
    loop = _smooth_closed(out, 4)
    rim = [(x * 0.985, y * 0.985, 0.0027 + 0.0004 * math.sin(i * 1.7)) for i, (x, y) in enumerate(loop)]
    cr = tk.tube_path('crust', rim, [0.0026 + 0.0006 * abs(math.sin(i * 2.3)) for i in range(len(rim))], m, c, segs=6, closed=True)
    P = [sl, cr]
    for o in P:
        _map(o, lambda q: (q.x, q.y, q.z - 7.0 * max(0.0, q.x - 0.018) ** 2 + 2.0 * q.y * q.y))      # lying a little curled, one end drooping
    ground(P)
    return P


def kit_prawn(c, m):
    """A cooked king prawn, curled tighter. About 5 cm."""
    P = _prawn(c, m, m, None, cooked=True, s=1.25)
    ob = tk.join(P, 'prawn')
    ground([ob])
    return [ob]


def kit_roastie(c, m):
    """A roast potato: a cut chunk with flat faces, its edges roughed up and crisp. About 4.5 cm."""
    rnd = random.Random(11)
    bm = bmesh.new()
    vs = []
    for i in range(18):
        d = Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1))).normalized()
        vs.append(bm.verts.new((d.x * 0.0225, d.y * 0.018, d.z * 0.0155)))
    res = bmesh.ops.convex_hull(bm, input=vs)
    for g in res.get('geom_interior', []) + res.get('geom_unused', []):
        if isinstance(g, bmesh.types.BMVert) and g.is_valid:
            bm.verts.remove(g)
    bmesh.ops.bevel(bm, geom=bm.edges[:], offset=0.0032, segments=2, profile=0.6, affect='EDGES', clamp_overlap=True)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=1, use_grid_fill=True)
    bm.normal_update()
    for v in bm.verts:
        v.co += v.normal * 0.0009 * noise.noise(v.co * 260)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    ob = _raw('roastie', bm, m, c, 40)
    _map(ob, lambda q: (q.x, q.y, max(q.z, -0.012)))
    ground([ob])
    return [ob]


def kit_pudding(c, m):
    """A Christmas pudding turned out of its basin: a dome, lumpy with fruit. About 12 cm."""
    ob = tk.lathe('pudding', [(0, 0), (0.056, 0), (0.0595, 0.0035), (0.0585, 0.018), (0.054, 0.042), (0.044, 0.065), (0.028, 0.081), (0.012, 0.087), (0, 0.088)],
                  (0, 0, 0), m, c, segs=40, resample=3)
    _map(ob, lambda q: (q.x * (1 + 0.025 * noise.noise(Vector((q.x * 90, q.y * 90, q.z * 90))) * min(1, q.z / 0.006)),
                        q.y * (1 + 0.025 * noise.noise(Vector((q.x * 90, q.y * 90, q.z * 90))) * min(1, q.z / 0.006)),
                        q.z + 0.0015 * noise.noise(Vector((q.x * 120, q.y * 120, 7))) * min(1, q.z / 0.006)))
    return [ob]


def _centred(make):
    """The shape with the middle of its footprint on (0, 0), where its pivot goes."""
    def f(c, m):
        P = make(c, m)
        xs = [v.co.x for o in P for v in o.data.vertices]
        ys = [v.co.y for o in P for v in o.data.vertices]
        move(P, (-(min(xs) + max(xs)) / 2, -(min(ys) + max(ys)) / 2, 0))
        return P
    return f


KIT = tuple((name, _centred(make), w) for name, make, w in (
    ('leaf', kit_leaf, 0.05), ('pea', kit_pea, 0.02), ('dumpling', kit_dumpling, 0.06), ('bun', kit_bun, 0.07), ('flecks', kit_flecks, 0.07),
    ('nest', kit_nest, 0.11), ('carved', kit_carved, 0.1), ('prawn', kit_prawn, 0.05), ('roastie', kit_roastie, 0.055), ('pudding', kit_pudding, 0.13)))
