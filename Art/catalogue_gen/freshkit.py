"""Fresh fruit and vegetables for the supermarket (and the gold net of chocolate coins): 47 things as they are sold,
loose, in a bunch, in a net or in a clear punnet. Each is at its real size in metres, lying or standing as it would on a
shelf or a worktop: x across, front towards -y, z up, resting on z = 0. An item script is three lines:

    import cat_kit as K, freshkit
    tk = K.start('food_parsnip'); freshkit.food_parsnip(tk); K.finish()

Shared pieces:
  leaf()        a leaf as a thin closed shell (lens-edged, both faces real): any outline, midrib, veins, cup, fold,
                ruffled edge, crinkle, its underside its own colour if wanted
  wrap_sphere() / wrap_cyl()   lay a leaf round a head (cabbage, sprout, lettuce) or a stalk (Chinese leaf, aubergine cap)
  sweep2()      a body along a path with any cross-section (roots, pods, stalks, cucumbers); returns where along it is what
  root()        a root or long fruit lying on the worktop, tapering as Rf(f) says
  Bits          many small pieces in one mesh (dill threads, needles, net strands, berries)
  net_bag()     a diamond-mesh net drawn tight over what is in it, clipped at both ends, the tail tufts out; tag_card()
  punnet()      a clear ribbed plastic punnet with a rolled rim and a printed sticker; heap() says where round things lie in it
  sticker()     a little oval fruit sticker pressed onto a curved skin; rubber_band(), paper_band() for bunches
"""
import bpy, bmesh, math, random
from mathutils import Vector, Matrix, noise
import cat_kit as K
import tk as _tk
from foodkit import lump, pillow, ground, turn, move, _map, _smooth_closed

tk = _tk
TAU = 2 * math.pi


# ============================================================================================== helpers

def C():
    return tk.col('item')


def _mk(name, bm, mats, c, angle=50, recalc=True):
    if recalc:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    c.objects.link(ob)
    for m in (mats if isinstance(mats, (list, tuple)) else [mats]):
        me.materials.append(m)
    tk.autosmooth(ob, angle)
    return ob


def fix(ob):
    """Faces the right way out again after a mesh was bent about."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()
    return ob


def _list(obs):
    return (obs, False) if isinstance(obs, (list, tuple)) else ([obs], True)


def place(obs, loc=(0, 0, 0), yaw=0.0, pitch=0.0, roll=0.0, s=1.0, pivot=(0, 0, 0)):
    """Turns (roll about y, then pitch about x, then yaw about z, degrees) and scales meshes about `pivot`, and puts
    the pivot at `loc`."""
    L_, single = _list(obs)
    m = Matrix.Rotation(math.radians(yaw), 3, 'Z') @ Matrix.Rotation(math.radians(pitch), 3, 'X') @ Matrix.Rotation(math.radians(roll), 3, 'Y')
    t = Vector(loc)
    pv = Vector(pivot)
    for o in L_:
        for v in o.data.vertices:
            v.co = m @ ((v.co - pv) * s) + t
        o.data.update()
    return L_[0] if single else L_


def orient(obs, at, d, spin=0.0):
    """Stands what was modelled pointing up +z so that it points along d instead, at the point `at`."""
    L_, single = _list(obs)
    q = Vector((0, 0, 1)).rotation_difference(Vector(d).normalized()).to_matrix() @ Matrix.Rotation(math.radians(spin), 3, 'Z')
    t = Vector(at)
    for o in L_:
        for v in o.data.vertices:
            v.co = q @ v.co + t
        o.data.update()
    return L_[0] if single else L_


def rmap(ob, f):
    """Reshapes a body turned about the z axis: f(angle, z, r) gives the new distance from the axis."""
    for v in ob.data.vertices:
        x, y, z = v.co
        r = math.hypot(x, y)
        if r < 1e-9:
            continue
        a = math.atan2(y, x)
        r2 = f(a, z, r)
        v.co.x, v.co.y = math.cos(a) * r2, math.sin(a) * r2
    ob.data.update()
    return ob


def bumpy(ob, amp, freq, seed=0, ridged=False, w=None, scale=(1, 1, 1)):
    """Moves each point in or out along its normal by noise: lumps, pores, wrinkles (ridged: narrow sunken creases)."""
    me = ob.data
    me.update()
    off = Vector((seed * 3.71, seed * 1.37, seed * 5.93))
    sc = Vector(scale)
    data = [(v.co.copy(), v.normal.copy()) for v in me.vertices]
    for v, (co, n) in zip(me.vertices, data):
        k = noise.noise(Vector((co.x * sc.x, co.y * sc.y, co.z * sc.z)) * freq + off)
        if ridged:
            k = 2 * abs(k) - 0.45
        v.co = co + n * (amp * k * (w(co) if w else 1.0))
    me.update()
    return ob


def paint(ob, mats, fn):
    """Gives faces other colours: fn(centre, normal) -> index into mats (or None to leave it)."""
    me = ob.data
    names = [m.name for m in me.materials]
    idx = []
    for m in mats:
        if m.name not in names:
            me.materials.append(m)
            names.append(m.name)
        idx.append(names.index(m.name))
    for p in me.polygons:
        k = fn(p.center.copy(), p.normal.copy())
        if k is not None and k >= 0:
            p.material_index = idx[k]
    return ob


def nz(p, f=1.0, seed=0):
    return noise.noise(Vector(p) * f + Vector((seed * 2.3, seed * 0.7, seed * 1.9)))


def clear():
    """The see-through plastic of punnets (the house's own clear material in the game)."""
    m = tk.mat('glass_clear', '#E6F4F7', rough=0.05, paint=0.0)
    try:
        m.diffuse_color = (m.diffuse_color[0], m.diffuse_color[1], m.diffuse_color[2], 0.3)
        m.surface_render_method = 'BLENDED'
    except Exception:
        pass
    return m


# ---------------------------------------------------------------------------------------------- sweeps

def sweep2(name, path, sec, mat, c, side=None, resample=4, cap=True, smooth=55):
    """A body along a path with any cross-section: sec(f) gives the ring of (across, up) points at f (0..1 along the
    path), counter-clockwise. 'Up' starts as +z for a level path. Returns (object, at) where at(f) gives the centre,
    across, up and along directions there."""
    pts = tk.densify(path, resample) if resample and len(path) > 2 else [tuple(p) for p in path]
    Ls = [0.0]
    for a, b in zip(pts[:-1], pts[1:]):
        Ls.append(Ls[-1] + (Vector(b) - Vector(a)).length)
    tot = Ls[-1] or 1.0
    bm = bmesh.new()
    rings, frames = [], []
    prev = None
    m = len(pts)
    for i, p in enumerate(pts):
        a = Vector(pts[max(i - 1, 0)])
        b = Vector(pts[min(i + 1, m - 1)])
        t = (b - a)
        t = t.normalized() if t.length > 1e-9 else Vector((0, 0, 1))
        if prev is None:
            s = Vector(side) if side is not None else Vector((0, 0, 1)).cross(t)
            if s.length < 0.3:
                s = Vector((1, 0, 0))
        else:
            s = prev.copy()
        s = s - t * s.dot(t)
        if s.length < 1e-6:
            s = Vector((0, 1, 0)) - t * t.y
        s.normalize()
        prev = s
        nrm = t.cross(s).normalized()
        f = Ls[i] / tot
        P = Vector(p)
        frames.append((f, P, s.copy(), nrm.copy(), t.copy()))
        rings.append([bm.verts.new(P + s * u + nrm * v) for (u, v) in sec(f)])
    k = len(rings[0])
    for r0, r1 in zip(rings[:-1], rings[1:]):
        for j in range(k):
            bm.faces.new((r0[j], r0[(j + 1) % k], r1[(j + 1) % k], r1[j]))
    if cap:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    ob = _mk(name, bm, mat, c, smooth)

    def at(f):
        f = min(1.0, max(0.0, f))
        for (f0, p0, s0, n0, t0), (f1, p1, s1, n1, t1) in zip(frames[:-1], frames[1:]):
            if f <= f1 or f1 >= 1.0:
                g = 0.0 if f1 - f0 < 1e-9 else (f - f0) / (f1 - f0)
                return p0.lerp(p1, g), s0.lerp(s1, g).normalized(), n0.lerp(n1, g).normalized(), t0.lerp(t1, g).normalized()
        f0, p0, s0, n0, t0 = frames[-1]
        return p0, s0, n0, t0
    return ob, at


def rsec(n, rf, start=0.0):
    """A cross-section of n points round the path: rf(f, a) is the radius at angle a (0 = across, pi/2 = up)."""
    def sec(f):
        out = []
        for k in range(n):
            a = start + TAU * k / n
            r = max(rf(f, a), 0.0002)
            out.append((math.cos(a) * r, math.sin(a) * r))
        return out
    return sec


def root(name, L, Rf, mat, c, n=20, k=8, rings=48, seed=0, bend=(0.0, 0.0), lumpy=0.03, lfreq=6.0, lie=True, rf=None):
    """A root or a long fruit lying along +x from x = 0 (its top) to x = L, its radius Rf(f); its middle line drops
    as it thins so it rests along its length. Returns (object, at)."""
    def env(f):          # the most the body is round about here, so the smoothed middle line never dips it under the floor
        return max(Rf(min(1.0, max(0.0, f + (q / 4 - 1) / k))) for q in range(9))
    path = []
    for i in range(k + 1):
        f = i / k
        y = bend[0] * math.sin(f * math.pi * 1.3 + seed) + bend[1] * f * f
        path.append((f * L, y, env(f) if lie else 0.0))
    off = Vector((seed * 1.3, seed * 2.1, 0.5))

    def r0(f, a):
        return Rf(f) * (1 + lumpy * noise.noise(Vector((f * lfreq, math.cos(a) * 1.2, math.sin(a) * 1.2)) + off))
    return sweep2(name, path, rsec(n, rf or r0), mat, c, resample=max(1, rings // k))


def frame_at(at, f, a, R, lift=0.0):
    """A point on the skin of a swept body at f, angle a (radius R), and the matrix (round, along, out) there."""
    p, s, n, t = at(f)
    out = s * math.cos(a) + n * math.sin(a)
    rnd = -s * math.sin(a) + n * math.cos(a)
    return p + out * (R + lift), Matrix((rnd, t, out)).transposed()


# ---------------------------------------------------------------------------------------------- many small pieces

class Bits:
    """Many small pieces built into one mesh (threads of dill, needles of rosemary, strands of a net, berries)."""

    def __init__(self, name):
        self.name, self.bm = name, bmesh.new()

    def tube(self, pts, r, segs=3, mi=0, cap=True):
        pts = [Vector(p) for p in pts]
        n = len(pts)
        rs = r if isinstance(r, (list, tuple)) else [r] * n
        rings, prev = [], None
        for i, p in enumerate(pts):
            t = pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]
            t = t.normalized() if t.length > 1e-9 else Vector((0, 0, 1))
            if prev is None:
                ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
                nr = t.cross(ref).normalized()
            else:
                nr = prev - t * prev.dot(t)
                nr = nr.normalized() if nr.length > 1e-6 else t.cross(Vector((0, 0, 1))).normalized()
            prev = nr
            bi = t.cross(nr)
            rings.append([self.bm.verts.new(p + (nr * math.cos(TAU * k / segs) + bi * math.sin(TAU * k / segs)) * max(rs[i], 1e-5)) for k in range(segs)])
        fs = []
        for r0, r1 in zip(rings[:-1], rings[1:]):
            for k in range(segs):
                fs.append(self.bm.faces.new((r0[k], r0[(k + 1) % segs], r1[(k + 1) % segs], r1[k])))
        if cap:
            fs.append(self.bm.faces.new(list(reversed(rings[0]))))
            fs.append(self.bm.faces.new(rings[-1]))
        for f in fs:
            f.material_index = mi
        return fs

    def prism(self, a, b, nrm, w, mi=0, ext=0.0):
        """A three-sided strand from a to b, one edge outwards along nrm (net strands: no ends, oriented here)."""
        a, b = Vector(a), Vector(b)
        d = b - a
        if d.length < 1e-7:
            return
        d.normalize()
        a, b = a - d * ext, b + d * ext
        n = nrm - d * nrm.dot(d)
        n = n.normalized() if n.length > 1e-6 else d.orthogonal().normalized()
        s = d.cross(n)
        cs = [n * w, -n * (w * 0.5) + s * (w * 0.87), -n * (w * 0.5) - s * (w * 0.87)]
        A = [self.bm.verts.new(a + q) for q in cs]
        B = [self.bm.verts.new(b + q) for q in cs]
        mid = (a + b) / 2
        for k in range(3):
            f = self.bm.faces.new((A[k], A[(k + 1) % 3], B[(k + 1) % 3], B[k]))
            f.normal_update()
            if f.normal.dot(f.calc_center_median() - mid) < 0:
                f.normal_flip()
            f.material_index = mi

    def blob(self, loc, size, rot=None, segs=6, rings=4, mi=0, pole_mi=None):
        m = Matrix.Diagonal((size[0], size[1], size[2], 1.0))
        if rot is not None:
            m = rot.to_4x4() @ m
        m = Matrix.Translation(Vector(loc)) @ m
        res = bmesh.ops.create_uvsphere(self.bm, u_segments=segs, v_segments=rings, radius=1.0, matrix=m)
        fs = set()
        for v in res['verts']:
            fs.update(v.link_faces)
        top = m @ Vector((0, 0, 1))
        for f in fs:
            f.material_index = mi
            if pole_mi is not None and any((v.co - top).length < 1e-7 for v in f.verts):
                f.material_index = pole_mi

    def add(self, ob, mi_map=None):
        """Takes another object's mesh in (and removes the object)."""
        start = len(self.bm.faces)
        self.bm.from_mesh(ob.data)
        self.bm.faces.ensure_lookup_table()
        if mi_map is not None:
            for f in self.bm.faces[start:]:
                f.material_index = mi_map.get(f.material_index, f.material_index) if isinstance(mi_map, dict) else mi_map
        me = ob.data
        bpy.data.objects.remove(ob, do_unlink=True)
        bpy.data.meshes.remove(me)

    def done(self, mats, c, angle=60, recalc=True):
        return _mk(self.name, self.bm, mats, c, angle, recalc)


# ---------------------------------------------------------------------------------------------- leaves

def leaf(name, mat, c, L, W, shape=None, nu=10, nv=6, t=0.0006, arch=(0.0, 0.0), tipcurl=0.0, cup=0.0, fold=0.0,
         ruffle=0.0, rfreq=4.0, rstart=0.0, crinkle=0.0, cfreq=90.0, cstart=0.0, rib=0.0, rib_w=0.2, rib_len=1.0, rib_mat=None,
         veins=None, vein_t=0.0, under=None, mats=None, mfun=None, seed=0):
    """One leaf as a thin closed shell (both faces real, the edge lens-thin), its stalk end at the origin, running along
    +y, its upper face up. shape(u) = half width as a part of W at u (0 at the stalk end, 1 at the tip).
    arch = (pitch at the stalk end, at the tip) in degrees bends the midrib up (+) or down (-), tipcurl adds a curl at the
    very tip. cup lifts the edges (m), fold creases it along the midrib (m at the edge), ruffle waves the edge (m, rfreq
    waves along it, from u = rstart), crinkle puckers the blade (m). rib thickens the midrib (m) over rib_len of it and
    draws it in rib_mat; veins(u, v) -> 0..1 draws veins in rib_mat too (raised by vein_t). under = the underside's
    colour. mats + mfun(u, v, top) -> index override all the colouring."""
    rnd = random.Random(seed)
    shape = shape or (lambda u: math.sin(math.pi * min(1.0, u)) ** 0.75)
    ph = rnd.uniform(0, 6.28)
    off = Vector((seed * 1.7, seed * 2.9, seed * 0.7))
    a0, a1 = math.radians(arch[0]), math.radians(arch[1])
    sub = 6
    mid = []
    y = z = 0.0
    steps = nu * sub
    for s in range(steps + 1):
        u = s / steps
        a = a0 + (a1 - a0) * u + math.radians(tipcurl) * u ** 4
        if s % sub == 0:
            mid.append((y, z, a))
        y += math.cos(a) * L / steps
        z += math.sin(a) * L / steps
    if mats is None:
        mats = [mat]
        if rib_mat is not None:
            mats.append(rib_mat)
        if under is not None:
            mats.append(under)
    ri = 1 if rib_mat is not None else 0
    ui = len(mats) - 1 if under is not None else 0
    bm = bmesh.new()
    T = [[None] * (nv + 1) for _ in range(nu + 1)]
    B = [[None] * (nv + 1) for _ in range(nu + 1)]
    for i in range(nu + 1):
        u = i / nu
        my, mz, a = mid[i]
        w = max(shape(u), 0.02) * W
        N = Vector((0, -math.sin(a), math.cos(a)))
        for j in range(nv + 1):
            v = -1 + 2 * j / nv
            x = v * w
            e = abs(v)
            o = cup * v * v * (w / W) + fold * e * (w / W)
            if ruffle and u >= rstart:
                o += ruffle * e * e * math.sin(TAU * rfreq * u + ph + 2.3 * v) * min(1.0, 4 * (u - rstart) + 0.2)
            if crinkle and u > cstart - 0.12:
                o += crinkle * noise.noise(Vector((x * cfreq, my * cfreq, 0.3)) + off) * min(1.0, e * 2.5) * min(1.0, (u - cstart + 0.12) / 0.12)
            th = t * (1 - v * v)
            if rib:
                th += rib * max(0.0, 1 - u / rib_len) ** 0.6 * math.exp(-(v / rib_w) ** 2) * (1 - v * v)
            if veins is not None and vein_t:
                th += vein_t * veins(u, v) * (1 - v * v)
            base = Vector((x, my, mz))
            edge = i == 0 or i == nu or j == 0 or j == nv
            T[i][j] = bm.verts.new(base + N * (o + th / 2))
            B[i][j] = T[i][j] if edge else bm.verts.new(base + N * (o - th / 2))
    for i in range(nu):
        for j in range(nv):
            uc, vc = (i + 0.5) / nu, -1 + 2 * (j + 0.5) / nv
            if mfun is not None:
                kt, kb = mfun(uc, vc, True), mfun(uc, vc, False)
            else:
                kt = 0
                if rib_mat is not None and ((abs(vc) < max(rib_w, 1.01 / nv) and uc < rib_len) or (veins is not None and veins(uc, vc) > 0.5)):
                    kt = ri
                kb = ui if under is not None else kt
            bm.faces.new((T[i][j], T[i + 1][j], T[i + 1][j + 1], T[i][j + 1])).material_index = kt
            bm.faces.new((B[i][j], B[i][j + 1], B[i + 1][j + 1], B[i + 1][j])).material_index = kb
    return _mk(name, bm, mats, c, 60)


def pinnate(n=6, slope=0.4, width=0.045, start=0.06, reach=0.92, inner=0.1):
    """Side veins leaving the midrib in pairs and running out towards the tip (for leaf(veins=))."""
    def f(u, v):
        e = abs(v)
        if e > reach or e < inner:
            return 0.0
        best = min(abs(u - (start + (1 - start) * k / n + slope * e)) for k in range(n))
        return 1.0 if best < width else 0.0
    return f


def wrap_sphere(ob, R, centre=(0, 0, 0), phi=0.0, theta0=175.0, squash=1.0):
    """Lays a leaf (modelled flat along +y) over a ball: its stalk end at polar angle theta0 (degrees from the top),
    its midrib running up over the ball along the meridian at azimuth phi; its own up becomes outwards."""
    Cn = Vector(centre)
    ph0, th0 = math.radians(phi), math.radians(theta0)
    for v in ob.data.vertices:
        x, y, z = v.co
        th = th0 - y / R
        rho = R + z
        st = math.sin(th)
        sst = st if abs(st) > 0.22 else math.copysign(0.22, st if st != 0 else 1.0)
        p = ph0 + x / (R * sst)
        v.co = Cn + Vector((rho * st * math.cos(p), rho * st * math.sin(p), rho * math.cos(th) * squash))
    return fix(ob)


def wrap_cyl(ob, Rf, phi=0.0, x0=0.0, dirn=1, axis=lambda X: (0.0, 0.0)):
    """Lays a leaf (modelled flat along +y) along a body lying on the x axis: its stalk end at x0, running along
    dirn * x, round the body at angle phi (degrees, 0 = top, 90 = towards -y); its own up becomes outwards. Rf(X) is
    the body's radius at X, axis(X) its middle line (y, z) there."""
    p0 = math.radians(phi)
    for v in ob.data.vertices:
        x, y, z = v.co
        X = x0 + dirn * y
        R = Rf(X)
        rho = R + z
        p = p0 + dirn * x / max(R, 1e-4)
        ay, az = axis(X)
        v.co = Vector((X, ay - rho * math.sin(p), az + rho * math.cos(p)))
    return fix(ob)


# ---------------------------------------------------------------------------------------------- packs

def sticker(c, at, normal, mats, r=0.0085, ell=1.35, curve=0.04, spin=0.0):
    """A little oval fruit sticker pressed onto a skin of radius `curve`: paper with a printed middle."""
    obs = [tk.lathe('sticker', [(0, 0.00034), (r * 0.8, 0.00031), (r, 0.00012), (r * 0.98, 0.0), (0, 0.0)], (0, 0, 0), mats[0], c, segs=20, resample=0),
           tk.lathe('sticker_print', [(0, 0.00042), (r * 0.6, 0.0004), (r * 0.64, 0.00028), (r * 0.58, 0.0002), (0, 0.0002)], (0, 0, 0), mats[1], c, segs=20, resample=0)]
    if len(mats) > 2:
        obs.append(tk.lathe('sticker_ring', [(r * 0.72, 0.00034), (r * 0.8, 0.00036), (r * 0.86, 0.00033), (r * 0.8, 0.0002)], (0, 0, 0), mats[2], c, segs=20, resample=0, closed=True))
    a = math.radians(spin)
    for o in obs:
        for v in o.data.vertices:
            x, y = v.co.x * ell, v.co.y
            x, y = x * math.cos(a) - y * math.sin(a), x * math.sin(a) + y * math.cos(a)
            v.co = Vector((x, y, v.co.z + 0.0001 - (x * x + y * y) / (2 * curve)))
        o.data.update()
    return orient(obs, at, normal)


def rubber_band(c, mat, x, yc, zc, ry, rz, tube=0.0011, steps=28, twist=0.0008):
    pts = [(x + twist * math.sin(2 * TAU * k / steps), yc + ry * math.cos(TAU * k / steps), zc + rz * math.sin(TAU * k / steps)) for k in range(steps)]
    return tk.tube_path('band', pts, tube, mat, c, segs=6, closed=True)


def paper_band(c, mats, x, yc, zc, ry, rz, w=0.02, t=0.0005, steps=36):
    """A paper band round a bunch lying along x: mats = (paper, printed stripe)."""
    bm = bmesh.new()
    xs = (-w / 2, -w * 0.18, w * 0.18, w / 2)
    rows = []
    for k in range(steps):
        a = TAU * k / steps
        n = Vector((0, math.cos(a) / ry, math.sin(a) / rz)).normalized()
        p = Vector((x, yc + ry * math.cos(a), zc + rz * math.sin(a)))
        rows.append(([bm.verts.new(p + Vector((dx, 0, 0)) + n * t) for dx in xs], [bm.verts.new(p + Vector((dx, 0, 0))) for dx in (xs[0], xs[3])]))
    for k in range(steps):
        (o0, i0), (o1, i1) = rows[k], rows[(k + 1) % steps]
        for j in range(3):
            bm.faces.new((o0[j], o0[j + 1], o1[j + 1], o1[j])).material_index = 1 if j == 1 else 0
        bm.faces.new((i0[0], i1[0], i1[1], i0[1]))
        bm.faces.new((o0[0], o1[0], i1[0], i0[0]))
        bm.faces.new((o0[3], i0[1], i1[1], o1[3]))
    return _mk('paper_band', bm, list(mats), c, 40)


def tag_card(c, mats, w=0.034, h=0.046, logo=None):
    """A little printed card tag, modelled flat from its clipped end (y = 0) out to y = h: mats = (card, band, ink)."""
    card, band, ink = mats
    P = [tk.box('tag', -w / 2, 0, 0, w / 2, h, 0.0005, card, c, bevel=0.0002, segs=1),
         tk.box('tag_band', -w / 2 + 0.0015, h * 0.5, 0.0005, w / 2 - 0.0015, h - 0.0022, 0.00058, band, c)]
    for (y0, ln) in ((0.30, 0.62), (0.21, 0.44), (0.13, 0.5)):
        P.append(tk.box('tag_print', -w / 2 + 0.0035, h * y0, 0.0005, -w / 2 + 0.0035 + w * ln, h * y0 + 0.0013, 0.00057, ink, c))
    P.append(tk.lathe('tag_logo', [(0, 0.00064), (0.0045, 0.00062), (0.0048, 0.0005), (0, 0.0005)], (w * 0.22, h * 0.24, 0), logo or band, c, segs=16, resample=0))
    hole = tk.lathe('tag_hole', [(0, 0.00061), (0.0018, 0.00061), (0.0021, 0.0005), (0, 0.0005)], (0, 0.004, 0), ink, c, segs=10, resample=0)
    P.append(hole)
    return P


def net_bag(c, contents, x0, x1, zc, net_m, clip_m, N=12, M=16, off=0.0016, wire=0.0008, neck=0.0035, iters=160, tail=0.014):
    """A diamond-mesh net bag lying along x from x0 to x1, gathered at both ends round the line (y = 0, z = zc) and
    clipped there: the net is drawn tight over the meshes in `contents` like a membrane, sags only where nothing holds
    it, and rests flat on the worktop. Returns the net, the two clips and the tufts beyond them."""
    NX, NA = 2 * M, 2 * N
    Hh = [[0.0] * NA for _ in range(NX + 1)]
    for o in contents:
        for v in o.data.vertices:
            x, y, z = v.co
            fx = (x - x0) / (x1 - x0) * NX
            if fx < -0.5 or fx > NX + 0.5:
                continue
            ix = min(NX, max(0, int(fx + 0.5)))
            r = math.hypot(y, z - zc)
            ia = int((math.atan2(z - zc, y) % TAU) / TAU * NA + 0.5) % NA
            if r > Hh[ix][ia]:
                Hh[ix][ia] = r
    F = [row[:] for row in Hh]
    for k in range(NA):
        F[0][k] = F[NX][k] = neck
    for _ in range(iters):
        for i in range(1, NX):
            Fi, Fm, Fp, Hi = F[i], F[i - 1], F[i + 1], Hh[i]
            for k in range(NA):
                avg = 0.25 * (Fm[k] + Fp[k] + Fi[k - 1] + Fi[(k + 1) % NA])
                Fi[k] = avg if avg > Hi[k] else Hi[k]

    def Fat(fx, fa):
        i0 = max(0, min(NX - 1, int(fx)))
        tx = fx - i0
        k0 = int(math.floor(fa)) % NA
        ta = fa - math.floor(fa)
        k1 = (k0 + 1) % NA
        a = F[i0][k0] * (1 - ta) + F[i0][k1] * ta
        b = F[i0 + 1][k0] * (1 - ta) + F[i0 + 1][k1] * ta
        return a * (1 - tx) + b * tx
    V = []
    for j in range(M + 1):
        x = x0 + (x1 - x0) * j / M
        row = []
        for i in range(N):
            a = TAU * (i + 0.5 * (j % 2)) / N
            r = Fat(j / M * NX, a / TAU * NA) + (off if 0 < j < M else 0.0)
            row.append(Vector((x, r * math.cos(a), max(zc + r * math.sin(a), wire * 0.9))))
        V.append(row)
    B = Bits('net')
    for j in range(M):
        for i in range(N):
            p = V[j][i]
            for k in (((i - 1) % N, i) if j % 2 == 0 else (i, (i + 1) % N)):
                q = V[j + 1][k]
                m = (p + q) / 2
                B.prism(p, q, Vector((0, m.y, m.z - zc)), wire, ext=wire * 0.7)
    # the tufts of net beyond the clips
    for xe, sg in ((x0, -1), (x1, 1)):
        for k in range(9):
            a = TAU * k / 9 + 0.4 * sg
            pts = [(xe + sg * 0.002, 0.0015 * math.cos(a), zc + 0.0015 * math.sin(a)),
                   (xe + sg * tail * 0.5, 0.0042 * math.cos(a + 0.2), zc + 0.0038 * math.sin(a + 0.2)),
                   (xe + sg * tail, 0.0068 * math.cos(a + 0.45), zc + 0.0055 * math.sin(a + 0.45))]
            pts = [(px, py, max(pz, wire)) for px, py, pz in pts]
            for p, q in zip(pts[:-1], pts[1:]):
                d = Vector(q) - Vector(p)
                B.prism(p, q, Vector((0, math.cos(a), math.sin(a))), wire, ext=wire * 0.5)
    net = B.done([net_m], c, angle=80, recalc=False)
    obs = [net]
    for xe in (x0, x1):
        obs.append(tk.lathe('clip', [(neck + 0.0003, -0.0034), (neck + 0.0021, -0.0031), (neck + 0.0026, 0.0), (neck + 0.0021, 0.0031), (neck + 0.0003, 0.0034)],
                            (xe, 0, zc), clip_m, c, segs=16, axis='x', resample=0, closed=True, pleats=(4, 0.14)))
    return obs


def tag_on_clip(c, mats, xe, zc, neck, yaw=12.0, w=0.034, h=0.046, logo=None):
    """A card tag hanging from a net's clip at x = xe and resting its far end on the worktop."""
    P = tag_card(c, mats, w, h, logo)
    drop = max(0.0, zc - neck - 0.002)
    ang = math.degrees(math.asin(min(0.95, drop / h)))
    place(P, (0, 0, 0), pitch=-ang)
    place(P, (xe + 0.006, -neck - 0.001, drop + 0.0006), yaw=180 + yaw)      # hanging off the clip towards the front
    return P


def _rr(hx, hy, rc, n):
    """n points evenly round a rounded rectangle (half sizes hx, hy, corner radius rc): (point, outward normal, distance)."""
    sx, sy = hx - rc, hy - rc
    q = math.pi * rc / 2
    parts = [('l', (hx, -sy), (hx, sy), (1, 0), 2 * sy), ('a', (sx, sy), 0, None, q), ('l', (sx, hy), (-sx, hy), (0, 1), 2 * sx), ('a', (-sx, sy), 90, None, q),
             ('l', (-hx, sy), (-hx, -sy), (-1, 0), 2 * sy), ('a', (-sx, -sy), 180, None, q), ('l', (-sx, -hy), (sx, -hy), (0, -1), 2 * sx), ('a', (sx, -sy), 270, None, q)]
    P = sum(p[4] for p in parts)
    out = []
    for k in range(n):
        s = P * k / n
        acc = 0.0
        for kind, a, b, nr, ln in parts:
            if s <= acc + ln:
                break
            acc += ln
        else:
            acc -= ln
        g = min(1.0, (s - acc) / ln) if ln > 0 else 0.0
        if kind == 'l':
            out.append(((a[0] + (b[0] - a[0]) * g, a[1] + (b[1] - a[1]) * g), nr, s))
        else:
            ang = math.radians(b + 90 * g)
            out.append(((a[0] + rc * math.cos(ang), a[1] + rc * math.sin(ang)), (math.cos(ang), math.sin(ang)), s))
    return out, P


def tray(name, hx, hy, rc, profile, mat, c, n=80, ribs=None, smooth=35):
    """A pressed tray of rounded-rectangle plan: profile = [(d, z, ribbed), ...] from the middle of the underside, up the
    outside, over the rim and down to the middle of the floor inside; d = how far out from the outline (hx, hy, rc).
    ribs = (spacing, depth) presses upright ribs into the rings marked ribbed."""
    ring, P = _rr(hx, hy, rc, n)
    bm = bmesh.new()
    rings = []
    cnt = max(4, round(P / ribs[0])) if ribs else 0
    for (d, z, rb) in profile:
        rr = []
        for (p, nr, s) in ring:
            dd = d
            if ribs and rb:
                dd += ribs[1] * (0.5 - 0.5 * math.cos(TAU * cnt * s / P))
            rr.append(bm.verts.new((p[0] + nr[0] * dd, p[1] + nr[1] * dd, z)))
        rings.append(rr)
    for r0, r1 in zip(rings[:-1], rings[1:]):
        for j in range(n):
            bm.faces.new((r0[j], r0[(j + 1) % n], r1[(j + 1) % n], r1[j]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    return _mk(name, bm, mat, c, smooth)


def punnet(c, hx, hy, H, k=0.14, rib=(0.021, 0.0013), n=60, label=None, lw=0.05, lh=0.02):
    """A clear plastic punnet: floor outline half sizes hx, hy; walls H high leaning out k per unit height, pressed with
    upright ribs; a flat rim with a rolled edge. label = (paper, band, ink) puts a printed sticker on its front.
    Returns (objects, floor height)."""
    glass = clear()
    w = 0.0006
    top = k * H
    prof = [(-0.0045, 0.0, False), (-0.0004, 0.0, False), (0.0004, 0.0012, False),
            (k * 0.005, 0.005, True), (k * H * 0.5, H * 0.5, True), (k * (H - 0.005), H - 0.005, True),
            (top, H - 0.0012, False), (top + 0.0045, H - 0.0007, False), (top + 0.0049, H + 0.0003, False), (top + 0.004, H + 0.0007, False),
            (top - w, H + 0.0004, False), (-w, 0.0016 + w, False), (-0.0045, w, False)]
    P = [tray('punnet', hx, hy, 0.013, prof, glass, c, n=n, ribs=rib)]
    if label:
        zm = H * 0.48
        tilt = math.degrees(math.atan(k))
        y = -(hy + k * zm + rib[1] + 0.0004)
        L_ = tag_card(c, label, lw, lh)
        place(L_, (0, 0, 0), pitch=90 + tilt)                        # stand it up, its face to -y, leaning with the wall
        place(L_, (0, y, zm - lh / 2))
        P += L_
    return P, w


def heap(hx, hy, k, z0, r, layers=2, mound=0.75, seed=0, gap=1.04, jit=0.18, lift=1.62):
    """Where round things of radius r lie heaped in a punnet: close rows on the floor, the next layer in the hollows,
    the top layer a mound thinning towards the edges."""
    rnd = random.Random(seed)
    out = []
    for l in range(layers):
        z = z0 + r + l * r * lift
        ex, ey = hx + k * z - r * 1.08, hy + k * z - r * 1.08
        dx = 2 * r * gap
        dy = dx * 0.866
        rows = int(2 * ey / dy) + 1
        for a in range(rows):
            y = -ey + a * dy + (dy * 0.33 if l % 2 else 0.0)
            if abs(y) > ey + 1e-6:
                continue
            sh = dx / 2 if (a + l) % 2 else 0.0
            for b in range(int(2 * ex / dx) + 2):
                x = -ex + b * dx + sh
                if abs(x) > ex + 1e-6:
                    continue
                if l == layers - 1 and l > 0:
                    q = (x / ex) ** 2 + (y / ey) ** 2
                    if q > mound + rnd.uniform(-0.12, 0.12):
                        continue
                out.append((x + rnd.uniform(-jit, jit) * r, y + rnd.uniform(-jit, jit) * r, z + rnd.uniform(-0.08, 0.12) * r))
    return out


# ============================================================================================== citrus

def _citrus(name, mat, c, R, H, segs=56, n=12, res=3, pores=0.00035, pfreq=220.0, lumps=0.0009, seed=0, top_dip=0.0012, bot_dip=0.0012):
    """A round citrus fruit standing on its blossom end: oblate R wide and H high, its skin pitted."""
    prof = [(0.0, bot_dip), (0.0035, 0.0003)]
    for k in range(1, n):
        th = -math.pi / 2 + math.pi * k / n
        prof.append((R * math.cos(th), H / 2 * (1 + math.sin(th))))
    prof += [(0.0035, H - 0.0003), (0.0, H - top_dip)]
    ob = tk.lathe(name, prof, (0, 0, 0), mat, c, segs=segs, resample=res)
    if lumps:
        bumpy(ob, lumps, 22.0, seed)
    if pores:
        bumpy(ob, pores, pfreq, seed + 7)
    return ob


def _button(c, green, brown, at=(0, 0, 0), d=(0, 0, 1), s=1.0, segs=15):
    """The stalk end of a citrus: a little five-pointed calyx and the snapped stub of stalk."""
    P = [tk.lathe('calyx', [(0, 0.0009 * s), (0.0042 * s, 0.0003 * s), (0.0046 * s, -0.0004 * s), (0.0038 * s, -0.0009 * s), (0, -0.0009 * s)], (0, 0, 0), green, c, segs=segs, resample=0, pleats=(5, 0.3)),
         tk.lathe('stub', [(0, 0.0034 * s), (0.0013 * s, 0.0033 * s), (0.0017 * s, 0.0026 * s), (0.0016 * s, 0.0), (0, 0.0)], (0, 0, 0), brown, c, segs=8, resample=0)]
    return orient(P, at, d)


def food_orange(tk):
    M, c = tk.mat, C()
    peel = M('food_orange_peel', '#F39A36', rough=0.42, paint=0.07, scale=14)
    green = M('food_orange_calyx', '#8E9C4C', rough=0.6, paint=0.05)
    brown = M('food_orange_stub', '#7C7448', rough=0.7)
    paper = M('paper_sticker_white', '#FBF8EE', rough=0.5, paint=0.02)
    ink = M('paper_sticker_green', '#4E9A62', rough=0.5)
    H = 0.077
    ob = _citrus('orange', peel, c, 0.0425, H, segs=56, n=12, res=3, seed=3)
    # a navel orange: the little navel at its foot
    tk.lathe('navel', [(0, 0.0016), (0.0028, 0.0011), (0.0036, 0.0004), (0, 0.0004)], (0, 0, 0), brown, c, segs=10, resample=0)
    _button(c, green, brown, (0, 0, H - 0.0009))
    sticker(c, (0.0, -0.0422, 0.046), (0.0, -0.97, 0.24), (paper, ink), r=0.0085, curve=0.042, spin=12)


def food_lemon(tk):
    M, c = tk.mat, C()
    peel = M('food_lemon_peel', '#F4D84E', rough=0.4, paint=0.07, scale=14)
    green = M('food_lemon_calyx', '#9AA052', rough=0.6, paint=0.05)
    brown = M('food_lemon_stub', '#857A4C', rough=0.7)
    paper = M('paper_sticker_white', '#FBF8EE', rough=0.5, paint=0.02)
    ink = M('paper_sticker_blue', '#4A78B8', rough=0.5)
    prof = [(0, 0.0), (0.0022, 0.0007), (0.0042, 0.0028), (0.0062, 0.0052), (0.012, 0.0088), (0.0195, 0.0145), (0.0262, 0.0225), (0.0298, 0.0325), (0.0308, 0.0425),
            (0.0296, 0.0525), (0.0258, 0.0625), (0.019, 0.0705), (0.0118, 0.0762), (0.0068, 0.0792), (0.0042, 0.0812), (0.0022, 0.0832), (0, 0.0845)]
    ob = tk.lathe('lemon', prof, (-0.0423, 0, 0.0308), peel, c, segs=56, resample=3, axis='x')
    bumpy(ob, 0.0008, 24.0, 5)
    bumpy(ob, 0.00042, 200.0, 11)
    _button(c, green, brown, (-0.0423 + 0.0004, 0, 0.0308), (-1, 0, 0), s=0.85)
    sticker(c, (0.004, -0.0302, 0.038), (0.1, -0.96, 0.25), (paper, ink), r=0.008, curve=0.03, spin=80)
    ground(list(c.objects))


def food_lime(tk):
    M, c = tk.mat, C()
    peel = M('food_lime_peel', '#7FBC4C', rough=0.38, paint=0.08, scale=14)
    pale = M('food_lime_pale', '#A6CC62', rough=0.4, paint=0.05)
    brown = M('food_lime_stub', '#7E7A4A', rough=0.7)
    prof = [(0, 0.0), (0.0018, 0.0005), (0.0038, 0.0022), (0.009, 0.0055), (0.016, 0.0105), (0.0222, 0.018), (0.0256, 0.027), (0.0266, 0.0315),
            (0.0256, 0.0405), (0.0222, 0.049), (0.016, 0.0555), (0.0095, 0.0595), (0.0048, 0.0614), (0.0022, 0.0624), (0, 0.0628)]
    ob = tk.lathe('lime', prof, (-0.0314, 0, 0.0266), peel, c, segs=52, resample=3, axis='x')
    bumpy(ob, 0.0006, 24.0, 2)
    bumpy(ob, 0.00034, 210.0, 9)
    # the paler blush where it lay against the branch
    paint(ob, [pale], lambda p, n: 0 if nz(p, 40, 3) + 0.6 * (p.y + 0.02) / 0.03 > 0.75 else None)
    _button(c, pale, brown, (-0.0314 + 0.0003, 0, 0.0266), (-1, 0, 0), s=0.75)
    ground(list(c.objects))


def _clementine(c, peel, green, brown, s=1.0, seed=0):
    ob = _citrus('clementine', peel, c, 0.0295 * s, 0.045 * s, segs=18, n=6, res=2, pores=0.0, lumps=0.0007, seed=seed, top_dip=0.002, bot_dip=0.0015)
    P = [ob, tk.lathe('stub', [(0, 0.045 * s + 0.0022), (0.0016, 0.045 * s + 0.002), (0.0022, 0.045 * s - 0.0016), (0, 0.045 * s - 0.0016)], (0, 0, 0), brown, c, segs=6, resample=0),
         tk.lathe('calyx', [(0, 0.045 * s - 0.0008), (0.0042, 0.045 * s - 0.0014), (0.0044, 0.045 * s - 0.0024), (0, 0.045 * s - 0.0024)], (0, 0, 0), green, c, segs=10, resample=0, pleats=(5, 0.3))]
    return P


def food_clementine(tk):
    M, c = tk.mat, C()
    peel = M('food_clementine_peel', '#F48C2E', rough=0.42, paint=0.08, scale=16)
    green = M('food_clementine_calyx', '#7E9246', rough=0.6, paint=0.05)
    brown = M('food_clementine_stub', '#7A6E44', rough=0.7)
    net = M('plastic_net_red', '#E2553E', rough=0.6, paint=0.05)
    clip = M('metal_net_clip', '#C9CDD4', rough=0.35, paint=0.03)
    card = M('paper_tag_white', '#FBF7EC', rough=0.7, paint=0.03)
    band = M('paper_tag_orange', '#F2963C', rough=0.7, paint=0.03)
    ink = M('paper_tag_ink', '#4A4038', rough=0.7)
    leafm = M('paper_tag_leaf', '#5E9E4E', rough=0.7)
    rnd = random.Random(4)
    spots = [(-0.062, -0.029, 0.0), (0.0, -0.031, 0.0), (0.062, -0.028, 0.0), (-0.061, 0.03, 0.0), (0.001, 0.031, 0.0), (0.063, 0.029, 0.0),
             (-0.031, 0.001, 0.036), (0.032, -0.002, 0.037)]
    fruit = []
    for i, (x, y, z) in enumerate(spots):
        s = rnd.uniform(0.93, 1.05)
        P = _clementine(c, peel, green, brown, s, seed=i)
        tilt = rnd.choice((0, 0, 90, 70, 180))
        place(P, (x, y, z + 0.0225 * s), pitch=tilt, roll=rnd.uniform(-20, 20), pivot=(0, 0, 0.0225 * s))
        place(P, (x, y, z + 0.0225 * s), yaw=rnd.uniform(0, 360), pivot=(x, y, z + 0.0225 * s))
        fruit += P
    ground(fruit)
    zc = 0.034
    net_bag(c, fruit, -0.097, 0.097, zc, net, clip, N=12, M=16, off=0.0014, wire=0.00085)
    tag_on_clip(c, (card, band, ink), 0.097, zc, 0.0035, yaw=14, logo=leafm)


def _sprout(c, leafm, core, stem, r=0.015, seed=0):
    rnd = random.Random(seed)
    P = []
    hd, _ = lump('sprout', (r * 0.96, r * 0.96, r * 0.94), core, c, seed=seed, bump=0.05, freq=3.0, flat=0.0, segs=10, rings=7)
    move([hd], (0, 0, -r * 0.94))
    P.append(hd)
    for k in range(3):
        lf = leaf('sprout_leaf', leafm, c, r * 2.35, r * 0.95, shape=lambda u: 0.35 + 0.65 * math.sin(math.pi * min(1, u * 0.9 + 0.1)) ** 0.6,
                  nu=4, nv=4, t=0.0008, cup=-0.0006, arch=(0, 8 + rnd.uniform(0, 14)), seed=seed * 5 + k)
        wrap_sphere(lf, r * 0.98, (0, 0, 0), phi=k * 120 + rnd.uniform(-20, 20), theta0=172)
        P.append(lf)
    P.append(tk.lathe('sprout_stem', [(0, -r * 1.12), (r * 0.3, -r * 1.1), (r * 0.36, -r * 0.92), (r * 0.3, -r * 0.8)], (0, 0, 0), stem, c, segs=8, resample=0))
    return P


def food_sprouts(tk):
    M, c = tk.mat, C()
    leafm = M('food_sprout_leaf', '#76AA4C', rough=0.55, paint=0.08, scale=30)
    core = M('food_sprout_heart', '#A6C866', rough=0.55, paint=0.06, scale=30)
    stem = M('food_sprout_cut', '#E3E8BE', rough=0.7, paint=0.04)
    net = M('plastic_net_green', '#4E9A52', rough=0.6, paint=0.05)
    clip = M('metal_net_clip', '#C9CDD4', rough=0.35, paint=0.03)
    card = M('paper_tag_white', '#FBF7EC', rough=0.7, paint=0.03)
    band = M('paper_tag_green', '#6AAE5A', rough=0.7, paint=0.03)
    ink = M('paper_tag_ink', '#4A4038', rough=0.7)
    rnd = random.Random(7)
    sp = []
    for x in (-0.046, -0.015, 0.016, 0.047):
        for y in (-0.03, 0.0, 0.03):
            if (x, y) in ((-0.046, 0.0), (0.047, 0.0)):
                continue
            sp.append((x + rnd.uniform(-0.004, 0.004), y + rnd.uniform(-0.004, 0.004), 0.0))
    sp += [(-0.03, -0.012, 0.026), (0.0, 0.014, 0.027), (0.031, -0.01, 0.026)]
    fruit = []
    for i, (x, y, z) in enumerate(sp):
        r = rnd.uniform(0.0135, 0.0165)
        P = _sprout(c, leafm, core, stem, r, seed=i + 1)
        place(P, (0, 0, 0), pitch=rnd.uniform(60, 120), yaw=rnd.uniform(0, 360))
        place(P, (x, y, z + r))
        fruit += P
    ground(fruit)
    zc = 0.024
    net_bag(c, fruit, -0.077, 0.077, zc, net, clip, N=12, M=16, off=0.0012, wire=0.0007)
    tag_on_clip(c, (card, band, ink), 0.077, zc, 0.0035, yaw=-10)


def _coin(c, gold, R=0.019, seed=0):
    rnd = random.Random(seed)
    ob = tk.lathe('coin', [(0, 0.0), (R * 0.95, 0.0), (R, 0.0008), (R, 0.0027), (R * 0.96, 0.0036), (R * 0.83, 0.0035), (R * 0.8, 0.0027),
                           (R * 0.44, 0.0027), (R * 0.41, 0.0033), (0, 0.0033)], (0, 0, 0), gold, c, segs=20, resample=0, pleats=(10, 0.012))
    # the embossed star in the middle, and the foil's crumples
    rmap(ob, lambda a, z, r: r * (1 + 0.16 * math.cos(5 * a + seed)) if 0.4 * R < r < 0.46 * R and z > 0.0026 else r)
    bumpy(ob, 0.00018, 300, seed)
    return ob


def food_chocolate_coins(tk):
    M, c = tk.mat, C()
    gold = M('metal_coin_gold', '#E6C058', rough=0.25, paint=0.06, scale=40)
    gold2 = M('metal_coin_goldred', '#D9A444', rough=0.25, paint=0.06, scale=40)
    net = M('plastic_net_gold', '#DDB24A', rough=0.45, paint=0.05)
    clip = M('plastic_clip_red', '#D24E48', rough=0.4, paint=0.03)
    card = M('paper_tag_white', '#FBF7EC', rough=0.7, paint=0.03)
    band = M('paper_tag_red', '#D24E48', rough=0.7, paint=0.03)
    ink = M('paper_tag_ink', '#4A4038', rough=0.7)
    holly = M('paper_tag_holly', '#3E8A4E', rough=0.7)
    rnd = random.Random(12)
    lay = [(-0.04, -0.012, 0.0, 0, 0), (-0.012, 0.016, 0.0, 0, 0), (0.018, -0.014, 0.0, 0, 0), (0.043, 0.01, 0.0, 0, 0), (-0.036, 0.022, 0.0, 0, 0),
           (-0.024, 0.0, 0.004, 14, 30), (0.006, 0.002, 0.004, -12, 110), (0.032, -0.002, 0.004, 16, 200), (0.05, -0.018, 0.0, 0, 0),
           (-0.008, -0.016, 0.008, 22, 300), (0.02, 0.014, 0.0085, -18, 60), (-0.045, 0.004, 0.006, 25, 150), (0.002, 0.024, 0.006, 20, 250)]
    coins = []
    for i, (x, y, z, tilt, yaw) in enumerate(lay):
        R = 0.019 if i % 3 else 0.015
        ob = _coin(c, gold if i % 4 else gold2, R, seed=i)
        if rnd.random() < 0.5:
            place(ob, (0, 0, 0.0018), roll=180, pivot=(0, 0, 0.0018))
        place(ob, (x * 0.74, y, z), pitch=tilt, yaw=yaw)
        coins.append(ob)
    ground(coins)
    zc = 0.011
    net_bag(c, coins, -0.061, 0.061, zc, net, clip, N=12, M=14, off=0.0012, wire=0.0008, neck=0.0032)
    tag_on_clip(c, (card, band, ink), 0.061, zc, 0.0032, yaw=10, logo=holly)


# ============================================================================================== punnets

def _label_mats(M, colour, name):
    return (M('paper_label_white', '#FBF8F0', rough=0.6, paint=0.02), M('paper_label_' + name, colour, rough=0.6, paint=0.03), M('paper_tag_ink', '#4A4038', rough=0.7))


def food_blueberries(tk):
    M, c = tk.mat, C()
    blue = M('food_blueberry', '#4E5E96', rough=0.55, paint=0.08, scale=60)
    blue2 = M('food_blueberry_deep', '#3F4C82', rough=0.55, paint=0.08, scale=60)
    crown = M('food_blueberry_crown', '#2E2C48', rough=0.7)
    hx, hy, H, k = 0.051, 0.036, 0.032, 0.14
    P, fl = punnet(c, hx, hy, H, k, label=_label_mats(M, '#5A6EB0', 'blue'), lh=0.017)
    rnd = random.Random(5)
    B = Bits('berries')
    spots = heap(hx, hy, k, fl, 0.0068, layers=3, mound=0.8, seed=3, gap=1.02, lift=1.5)
    ztop = sorted(set(round(s[2], 3) for s in spots))
    for (x, y, z) in spots:
        r = 0.0068 * rnd.uniform(0.85, 1.1)
        if z < fl + 0.0068 * 3.4:          # the layers underneath, seen only through the plastic: plainer
            rot = Matrix.Rotation(rnd.uniform(0, 6.3), 3, 'Z') @ Matrix.Rotation(rnd.uniform(-1, 1), 3, 'X')
            B.blob((x, y, z), (r, r, r * 0.86), rot, segs=6, rings=5, mi=1 if rnd.random() < 0.4 else 0, pole_mi=2)
            continue
        ob = tk.lathe('berry', [(0, 0), (r * 0.74, r * 0.18), (r, r * 0.78), (r * 0.78, r * 1.42), (r * 0.38, r * 1.6), (r * 0.25, r * 1.47), (0, r * 1.44)],
                      (0, 0, 0), blue, c, segs=8, resample=0)
        paint(ob, [blue, blue2, crown], lambda p, n, r=r, d=rnd.random() < 0.4: 2 if p.z > r * 1.45 else (1 if d else 0))
        place(ob, (x, y, z), pitch=rnd.uniform(-70, 70), roll=rnd.uniform(-70, 70), yaw=rnd.uniform(0, 360), pivot=(0, 0, r * 0.8))
        B.add(ob)
    B.done([blue, blue2, crown], c, angle=70)


def food_cranberries(tk):
    M, c = tk.mat, C()
    reds = [M('food_cranberry', '#B9303E', rough=0.22, paint=0.07, scale=50), M('food_cranberry_bright', '#CC4250', rough=0.22, paint=0.07, scale=50),
            M('food_cranberry_dark', '#962634', rough=0.25, paint=0.07, scale=50)]
    end = M('food_cranberry_end', '#5C2228', rough=0.6)
    hx, hy, H, k = 0.049, 0.034, 0.03, 0.14
    P, fl = punnet(c, hx, hy, H, k, label=_label_mats(M, '#C84A56', 'red'), lh=0.016)
    rnd = random.Random(8)
    B = Bits('berries')
    for (x, y, z) in heap(hx, hy, k, fl, 0.0066, layers=3, mound=0.85, seed=4, gap=1.03, lift=1.5):
        r = 0.0066 * rnd.uniform(0.85, 1.12)
        rot = Matrix.Rotation(rnd.uniform(0, 6.3), 3, 'Z') @ Matrix.Rotation(rnd.uniform(0, 3.1), 3, 'X')
        low = z < fl + 0.0066 * 3.4             # the layers underneath, seen only through the plastic: plainer
        B.blob((x, y, z), (r, r, r * rnd.uniform(1.08, 1.22)), rot, segs=6 if low else 8, rings=5 if low else 6, mi=rnd.randrange(3), pole_mi=3)
    B.done(reds + [end], c, angle=75)


def food_lychee(tk):
    M, c = tk.mat, C()
    shells = [M('food_lychee_shell', '#D85A6C', rough=0.6, paint=0.1, scale=60), M('food_lychee_shell_deep', '#C24A5A', rough=0.6, paint=0.1, scale=60),
              M('food_lychee_shell_ripe', '#DE7A68', rough=0.6, paint=0.1, scale=60)]
    twig = M('food_lychee_twig', '#7A5C3E', rough=0.8)
    hx, hy, H, k = 0.051, 0.036, 0.038, 0.14
    P, fl = punnet(c, hx, hy, H, k, label=_label_mats(M, '#D86A7A', 'pink'))
    rnd = random.Random(2)
    for i, (x, y, z) in enumerate(heap(hx, hy, k, fl, 0.0152, layers=2, mound=0.9, seed=6, gap=1.0, lift=1.45)):
        r = 0.0152 * rnd.uniform(0.92, 1.06)
        ob, _ = lump('lychee', (r, r, r * 1.08), shells[i % 3], c, seed=i, bump=0.05, freq=2.0, flat=0.0, segs=18, rings=12)
        _map(ob, lambda p, r=r: (p.x * (1 + 0.08 * p.z / r), p.y * (1 + 0.08 * p.z / r), p.z))      # broader at the shoulder
        bumpy(ob, 0.0009, 150, i, ridged=True)
        P2 = [ob]
        if i % 3 == 0:
            P2.append(tk.tube_path('twig', [(0, 0, r * 2.12), (0.001, 0, r * 2.16 + 0.004), (0.003, 0.001, r * 2.16 + 0.009)], [0.0012, 0.001, 0.0009], twig, c, segs=5))
        place(P2, (x, y, z + r * 0.05), pitch=rnd.uniform(-60, 60), yaw=rnd.uniform(0, 360), pivot=(0, 0, r * 1.08))


def _shiitake(c, cap, fleck, gill, stem, s=1.0, seed=0):
    rnd = random.Random(seed)
    P = [tk.lathe('stem', [(0, 0), (0.0062 * s, 0), (0.0068 * s, 0.003 * s), (0.0058 * s, 0.014 * s), (0.0062 * s, 0.0215 * s), (0.0045 * s, 0.022 * s)], (0, 0, 0), stem, c, segs=8, resample=0),
         tk.lathe('gills', [(0.005 * s, 0.0205 * s), (0.016 * s, 0.0185 * s), (0.0255 * s, 0.0198 * s)], (0, 0, 0), gill, c, segs=24, pleats=(12, 0.06), resample=0),
         tk.lathe('cap', [(0.0245 * s, 0.0195 * s), (0.0266 * s, 0.0204 * s), (0.0283 * s, 0.0225 * s), (0.0284 * s, 0.0256 * s), (0.0262 * s, 0.0292 * s), (0.0228 * s, 0.031 * s),
                          (0.019 * s, 0.0325 * s), (0.014 * s, 0.0336 * s), (0.008 * s, 0.0342 * s), (0, 0.0344 * s)], (0, 0, 0), cap, c, segs=18, resample=0)]
    bumpy(P[2], 0.0007 * s, 70, seed)
    paint(P[2], [fleck], lambda p, n: 0 if math.hypot(p.x, p.y) > 0.024 * s and p.z < 0.0226 * s else None)     # the paler rolled-under rim
    for k in range(5):
        a = rnd.uniform(0, TAU)
        d = rnd.uniform(0.007, 0.021) * s
        zt = (0.0344 - 0.0019 * (d / s / 0.019) ** 3) * s
        P.append(tk.blob('fleck', (math.cos(a) * d, math.sin(a) * d, zt - 0.00005), (0.0024 * s, 0.001 * s, 0.00065 * s), fleck, c, rz=math.degrees(a) + 90 + rnd.uniform(-30, 30), segs=6, rings=4))
    return P


def food_shiitake(tk):
    M, c = tk.mat, C()
    cap = M('food_shiitake_cap', '#9A6644', rough=0.7, paint=0.12, scale=24)
    fleck = M('food_shiitake_fleck', '#E8D8BE', rough=0.8, paint=0.04)
    gill = M('food_shiitake_gill', '#F0E4CE', rough=0.8, paint=0.04)
    stem = M('food_shiitake_stem', '#D8C4A2', rough=0.8, paint=0.06)
    hx, hy, H, k = 0.056, 0.042, 0.034, 0.12
    P, fl = punnet(c, hx, hy, H, k, label=_label_mats(M, '#8E6A4A', 'brown'))
    rnd = random.Random(3)
    lay = [(-0.03, -0.019, 0.0, 0, 1.0), (0.028, -0.02, 0.0, 180, 0.95), (-0.029, 0.021, 0.0, 0, 1.0), (0.03, 0.02, 0.0, 0, 1.05),
           (0.0, 0.0, 0.004, 160, 0.9), (-0.008, -0.02, 0.016, 20, 0.92), (0.02, 0.006, 0.02, -25, 1.0), (-0.024, 0.012, 0.018, 30, 0.95)]
    for i, (x, y, z, tilt, s) in enumerate(lay):
        P2 = _shiitake(c, cap, fleck, gill, stem, s, seed=i)
        place(P2, (x, y, z + fl + 0.0175 * s), pitch=tilt, yaw=rnd.uniform(0, 360), pivot=(0, 0, 0.0172 * s))


def _okra(c, pod, capm, cut, L=0.085, R=0.0088, seed=0):
    rnd = random.Random(seed)
    def rf(f, a):
        neck = 0.72 + 0.28 * min(1.0, f / 0.1) ** 0.5
        body = (1 - f) ** 0.75 if f > 0.25 else 1.0 - 0.06 * (0.25 - f) / 0.25
        return R * neck * body * (1 + 0.13 * math.cos(5 * a)) + 0.0004
    bend = rnd.uniform(0.004, 0.01)
    ob, at = sweep2('okra', [(0, 0, 0), (L * 0.35, 0.0, 0.0), (L * 0.7, bend * 0.5, 0), (L, bend * 1.6, 0.0)], rsec(10, rf), pod, c, resample=4)
    P = [ob, tk.lathe('okra_cap', [(0, -0.0002), (R * 0.75, -0.0004), (R * 0.84, 0.0026), (R * 0.72, 0.0058), (0, 0.0058)], (0, 0, 0), capm, c, segs=10, resample=0, axis='x', pleats=(5, 0.1))]
    P.append(tk.lathe('okra_stem', [(0, -0.009), (0.0028, -0.009), (0.0032, -0.0055), (0.0026, 0.0), (0, 0.0)], (0, 0, 0), capm, c, segs=8, resample=0, axis='x'))
    P.append(tk.lathe('okra_cut', [(0, -0.00905), (0.0024, -0.00905), (0.0024, -0.0089), (0, -0.0089)], (0, 0, 0), cut, c, segs=8, resample=0, axis='x'))
    return P


def food_okra(tk):
    M, c = tk.mat, C()
    pod = M('food_okra_pod', '#6CA447', rough=0.55, paint=0.08, scale=30)
    capm = M('food_okra_cap', '#8FA05A', rough=0.6, paint=0.06)
    cut = M('food_okra_cut', '#D8E2B0', rough=0.7)
    hx, hy, H, k = 0.055, 0.04, 0.034, 0.12
    P, fl = punnet(c, hx, hy, H, k, label=_label_mats(M, '#6AAE5A', 'green'))
    rnd = random.Random(9)
    lay = []
    for row in range(5):
        y = -0.0316 + row * 0.0158
        flip = row % 2
        lay.append((-0.046 if not flip else 0.046, y, 0.0, 180 * flip + rnd.uniform(-5, 5)))
    for row in range(4):
        y = -0.0237 + row * 0.0158
        flip = (row + 1) % 2
        lay.append((-0.041 if not flip else 0.041, y, 0.0128, 180 * flip + rnd.uniform(-12, 12)))
    for row in range(3):
        y = -0.015 + row * 0.015
        lay.append((-0.036 if row % 2 else 0.036, y, 0.024, (180 if not row % 2 else 0) + rnd.uniform(-20, 20)))
    for i, (x, y, z, yaw) in enumerate(lay):
        P2 = _okra(c, pod, capm, cut, rnd.uniform(0.078, 0.088), rnd.uniform(0.0074, 0.0082), seed=i)
        place(P2, (0, 0, 0), pitch=rnd.uniform(0, 72))
        place(P2, (x, y, z + fl + 0.0084), yaw=yaw)


def food_grapes(tk):
    M, c = tk.mat, C()
    greens = [M('food_grape_green', '#B8CE68', rough=0.3, paint=0.07, scale=40), M('food_grape_pale', '#C8D880', rough=0.3, paint=0.07, scale=40),
              M('food_grape_deep', '#A6C058', rough=0.3, paint=0.07, scale=40)]
    stalk = M('food_grape_stalk', '#8E8A52', rough=0.7, paint=0.05)
    hx, hy, H, k = 0.073, 0.05, 0.044, 0.12
    P, fl = punnet(c, hx, hy, H, k, label=_label_mats(M, '#8EB85A', 'lime'))
    rnd = random.Random(21)
    # the bunch lies along x: a cone of grapes on a branching stalk
    x0, x1 = -0.07, 0.072
    pts = []
    tries = 0
    while len(pts) < 44 and tries < 6000:
        tries += 1
        f = rnd.random() ** 0.8
        x = x0 + 0.008 + (x1 - x0 - 0.012) * f
        rad = 0.034 * (1 - f) ** 0.55 + 0.008
        a = rnd.uniform(0, TAU)
        d = rad * math.sqrt(rnd.random())
        y = d * math.cos(a)
        z = fl + 0.009 + abs(d * math.sin(a)) * 0.9
        if abs(y) > hy + k * z - 0.009 or abs(x) > hx + k * z - 0.009:
            continue
        g = 0.0095
        if all((Vector((x, y, z)) - Vector(q)).length > 2 * g * 0.94 for q in pts):
            pts.append((x, y, z))
    zs = fl + 0.022
    B = Bits('grapes')
    S = Bits('stalk')
    S.tube([(x0 - 0.008, 0.003, zs + 0.006), (x0, 0.0, zs + 0.004), (x0 + 0.03, 0.0, zs + 0.004), (x0 + 0.08, 0.0, zs), (x1 - 0.01, 0.0, zs - 0.006)],
           [0.0024, 0.0021, 0.0017, 0.0012, 0.0008], segs=6)
    for i, (x, y, z) in enumerate(pts):
        g = 0.0095 * rnd.uniform(0.92, 1.06)
        ax = Vector((x, 0, zs)) - Vector((x, y, z))
        ax = ax.normalized() if ax.length > 1e-4 else Vector((0, 0, 1))
        rot = Vector((0, 0, 1)).rotation_difference(-ax).to_matrix()
        B.blob((x, y, z), (g * 0.92, g * 0.92, g * 1.12), rot, segs=10, rings=7, mi=rnd.randrange(3))
        tip = Vector((x, y, z)) + ax * g * 1.1
        S.tube([(x - 0.004, 0, zs), tuple(tip)], [0.0007, 0.0006], segs=3)
    B.done(greens, c, angle=70)
    S.done([stalk], c, angle=60)


# ============================================================================================== leafy heads

def _wrapped(c, mats, R, centre, phi, th0, th1, W, seed, squash=1.0, **kw):
    """A leaf laid round a ball of radius R from polar angle th0 (by the stalk) up to th1 (degrees)."""
    L = math.radians(th0 - th1) * R
    lf = leaf('leaf', mats[0], c, L, W, rib_mat=mats[1] if len(mats) > 1 else None, seed=seed, **kw)
    return wrap_sphere(lf, R, centre, phi, th0, squash)


def _cabbage(c, inner, outer, rib, heart, cut, R=0.07, squash=0.9, seed=1, open_=1.0):
    """A round cabbage: a firm heart wrapped in layers of veined leaves, each reaching further over the top the
    further in it is, and three looser outer leaves opening at the top, on a cut stalk."""
    rnd = random.Random(seed)
    zc = R * squash + 0.013
    Cn = (0, 0, zc)
    core, _ = lump('heart', (R, R, R * squash), heart, c, seed=seed, bump=0.02, freq=2.0, flat=0.0, segs=22, rings=13)
    move([core], (0, 0, zc - R * squash))
    veins = pinnate(5, slope=0.5, width=0.05, start=0.12)
    broad = lambda u: 0.16 + 0.84 * math.sin(math.pi * min(1.0, u * 0.82 + 0.1)) ** 0.55
    for li, (Rl, n, ph0, th1) in enumerate([(R + 0.0018, 4, 0, 18), (R + 0.0042, 4, 45, 40), (R + 0.0066, 5, 15, 62)]):
        for k in range(n):
            _wrapped(c, (inner, rib), Rl, Cn, ph0 + 360 * k / n + rnd.uniform(-10, 10), 176, th1 + rnd.uniform(-6, 6), R * (1.0 if n == 4 else 0.85),
                     seed * 31 + li * 7 + k, squash, nu=10, nv=6, t=0.0014, arch=(0, 4 + li * 3), shape=broad, rib=0.004, rib_w=0.14, rib_len=0.9,
                     veins=veins, vein_t=0.0012)
    for k in range(3):
        _wrapped(c, (outer, rib), R + 0.0095, Cn, 60 + 120 * k + rnd.uniform(-15, 15), 178, 84 + rnd.uniform(-8, 8), R * 1.12,
                 seed * 13 + k, squash, nu=12, nv=8, t=0.0014, arch=(0, (14 + rnd.uniform(0, 10)) * open_), cup=0.004, ruffle=0.003, rfreq=3, rstart=0.4,
                 shape=broad, rib=0.0045, rib_w=0.12, rib_len=0.92, veins=veins, vein_t=0.0012)
    tk.lathe('stalk', [(0, 0.0), (0.013, 0.0), (0.0145, 0.004), (0.014, 0.018), (0, 0.018)], (0, 0, 0), cut, c, segs=14, resample=0)
    ground(list(c.objects))


def food_cabbage(tk):
    M, c = tk.mat, C()
    _cabbage(c, M('food_cabbage_leaf', '#D6E5AA', rough=0.45, paint=0.07, scale=8), M('food_cabbage_outer', '#A6C67C', rough=0.5, paint=0.08, scale=8),
             M('food_cabbage_vein', '#F1F4DA', rough=0.45, paint=0.04), M('food_cabbage_heart', '#E2ECB8', rough=0.5, paint=0.05),
             M('food_cabbage_cut', '#EEF0D0', rough=0.6, paint=0.04), R=0.072, squash=0.9, seed=2)


def food_red_cabbage(tk):
    M, c = tk.mat, C()
    _cabbage(c, M('food_redcab_leaf', '#7E4678', rough=0.5, paint=0.08, scale=8), M('food_redcab_outer', '#6C5288', rough=0.55, paint=0.09, scale=8),
             M('food_redcab_vein', '#DABCD8', rough=0.45, paint=0.04), M('food_redcab_heart', '#8C5286', rough=0.5, paint=0.05),
             M('food_redcab_cut', '#EADDE6', rough=0.6, paint=0.04), R=0.064, squash=0.92, seed=5, open_=0.8)


def food_lettuce(tk):
    M, c = tk.mat, C()
    heart = M('food_lettuce_heart', '#D4E79A', rough=0.5, paint=0.06, scale=8)
    mid = M('food_lettuce_leaf', '#A4D068', rough=0.5, paint=0.08, scale=8)
    outer = M('food_lettuce_outer', '#88BD56', rough=0.5, paint=0.09, scale=8)
    rib = M('food_lettuce_rib', '#E6F1C0', rough=0.45, paint=0.04)
    cut = M('food_lettuce_cut', '#EDEFCC', rough=0.6, paint=0.04)
    rnd = random.Random(3)
    zc = 0.047
    Cn = (0, 0, zc)
    core, _ = lump('heart', (0.03, 0.03, 0.028), heart, c, seed=2, bump=0.04, freq=2.5, flat=0.0, segs=16, rings=10)
    move([core], (0, 0, zc - 0.028))
    soft = lambda u: 0.2 + 0.8 * math.sin(math.pi * min(1.0, u * 0.8 + 0.12)) ** 0.5
    veins = pinnate(4, slope=0.6, width=0.05, start=0.15)
    for k in range(5):
        _wrapped(c, (heart, rib), 0.032, Cn, 72 * k + rnd.uniform(-12, 12), 170, 32 + rnd.uniform(-8, 8), 0.03, k, nu=8, nv=6, t=0.0012,
                 arch=(0, 12), ruffle=0.002, rfreq=3, rstart=0.4, shape=soft, rib=0.002, rib_w=0.12, rib_len=0.8)
    for k in range(6):
        _wrapped(c, (mid, rib), 0.039, Cn, 60 * k + 30 + rnd.uniform(-12, 12), 174, 72 + rnd.uniform(-10, 10), 0.046, 10 + k, nu=10, nv=6, t=0.0012,
                 arch=(0, 38 + rnd.uniform(0, 12)), tipcurl=18, cup=0.004, ruffle=0.004, rfreq=4, rstart=0.3, crinkle=0.0015, cfreq=110, cstart=0.3,
                 shape=soft, rib=0.0025, rib_w=0.1, rib_len=0.85, veins=veins, vein_t=0.0006)
    for k in range(7):
        _wrapped(c, (outer, rib), 0.047, Cn, 360 * k / 7 + rnd.uniform(-10, 10), 176, 66 + rnd.uniform(-8, 8), 0.056, 20 + k, nu=12, nv=7, t=0.0012,
                 arch=(4, 58 + rnd.uniform(0, 16)), tipcurl=26, cup=0.006, ruffle=0.006, rfreq=5, rstart=0.25, crinkle=0.002, cfreq=110, cstart=0.25,
                 shape=soft, rib=0.003, rib_w=0.1, rib_len=0.88, veins=veins, vein_t=0.0007)
    tk.lathe('stalk', [(0, 0.0), (0.011, 0.0), (0.012, 0.004), (0.011, 0.014), (0, 0.014)], (0, 0, 0), cut, c, segs=12, resample=0)
    ground(list(c.objects))


def food_cauliflower(tk):
    M, c = tk.mat, C()
    curd = M('food_cauli_curd', '#F3EDD8', rough=0.85, paint=0.08, scale=40)
    leafm = M('food_cauli_leaf', '#6E9C60', rough=0.5, paint=0.08, scale=8)
    rib = M('food_cauli_rib', '#E0E9C6', rough=0.45, paint=0.04)
    under = M('food_cauli_under', '#9CBC88', rough=0.5, paint=0.05)
    cut = M('food_cauli_cut', '#E8ECCC', rough=0.6, paint=0.04)
    rnd = random.Random(4)
    R, sq, zc = 0.064, 0.74, 0.05
    th_lo = math.radians(118)
    prof = [(0.0, zc + R * math.cos(th_lo) * sq)]
    for k in range(17):
        th = th_lo * (1 - k / 16)
        prof.append((R * math.sin(th), zc + R * math.cos(th) * sq))
    prof[-1] = (0.0, zc + R * sq)
    ob = tk.lathe('curd', prof, (0, 0, 0), curd, c, segs=52, resample=2)
    # the curd's florets: rounded lobes meeting in creases, each lumpy with smaller ones
    n = 52
    cents = []
    for i in range(n):
        f = (i + 0.5) / n
        th = math.acos(1 - f * (1 - math.cos(math.radians(122))))
        ph = i * 2.39996
        cents.append(Vector((math.sin(th) * math.cos(ph), math.sin(th) * math.sin(ph), math.cos(th))))
    for v in ob.data.vertices:
        q = Vector((v.co.x, v.co.y, (v.co.z - zc) / sq))
        if q.length < 1e-6:
            continue
        d = q.normalized()
        best = max(cents, key=lambda cc: d.dot(cc))
        ang = math.acos(max(-1.0, min(1.0, d.dot(best))))
        h = 0.0075 * math.sqrt(max(0.0, 1 - (ang / 0.25) ** 2)) * min(1.0, max(0.0, (math.radians(118) - math.acos(max(-1, min(1, d.z)))) / 0.3))
        q2 = q + d * h
        v.co = Vector((q2.x, q2.y, zc + q2.z * sq))
    ob.data.update()
    bumpy(ob, 0.0014, 95, 3)
    bumpy(ob, 0.0007, 260, 8)
    veins = pinnate(6, slope=0.45, width=0.05, start=0.1)
    shape = lambda u: 0.14 + 0.86 * math.sin(math.pi * min(1.0, u * 0.85 + 0.08)) ** 0.6
    for k in range(7):
        _wrapped(c, (leafm, rib), R + 0.004 + 0.0015 * (k % 2), (0, 0, zc), 360 * k / 7 + rnd.uniform(-10, 10), 178, 52 + rnd.uniform(-8, 10), 0.052,
                 30 + k, sq * 1.06, nu=10, nv=6, t=0.0016, arch=(0, 16 + rnd.uniform(0, 12)), cup=0.007, ruffle=0.003, rfreq=3, rstart=0.4,
                 shape=shape, rib=0.006, rib_w=0.14, rib_len=0.95, veins=veins, vein_t=0.0012, under=under)
    tk.lathe('stalk', [(0, 0.0), (0.016, 0.0), (0.018, 0.004), (0.016, 0.014), (0, 0.014)], (0, 0, 0), cut, c, segs=12, resample=0)
    ground(list(c.objects))


def food_chinese_cabbage(tk):
    M, c = tk.mat, C()
    blade = M('food_napa_leaf', '#DDE9A8', rough=0.5, paint=0.07, scale=10)
    top = M('food_napa_top', '#B4D27A', rough=0.5, paint=0.08, scale=10)
    rib = M('food_napa_rib', '#F5F3DF', rough=0.45, paint=0.05, scale=8)
    heart = M('food_napa_heart', '#EFF0C4', rough=0.5, paint=0.05)
    cut = M('food_napa_cut', '#E4DCB4', rough=0.6, paint=0.06)
    rnd = random.Random(6)
    L = 0.29
    x0 = -L / 2
    zc = 0.06

    def Rf(X):
        f = min(1.0, max(0.0, (X - x0) / L))
        return 0.033 + 0.019 * math.sin(math.pi * (0.12 + 0.76 * f)) ** 0.7
    sweep2('heart', [(x0, 0, zc), (x0 + L * 0.5, 0, zc), (x0 + L * 0.95, 0, zc)], rsec(16, lambda f, a: Rf(x0 + f * L * 0.95) - 0.004), heart, c, resample=8)
    shape = lambda u: (0.5 + 0.5 * math.sin(math.pi / 2 * min(1.0, u / 0.55))) if u < 0.86 else (1.0 - 0.6 * ((u - 0.86) / 0.14) ** 2)

    def mf(u, v, top_):
        if abs(v) < 0.34 * (1 - 0.55 * u) and u < 0.8:
            return 2
        return 1 if u > 0.7 + 0.05 * math.sin(v * 7) else 0
    for li, (off, n, ph0, lf_) in enumerate([(0.0006, 3, 0, 1.0), (0.0036, 3, 60, 0.97), (0.0066, 2, 25, 0.93)]):
        for k in range(n):
            W = 0.07 if n == 3 else 0.1
            lf = leaf('leaf', blade, c, L * lf_, W, shape=shape, nu=14, nv=8, t=0.0016, arch=(0, 2 + li * 2), ruffle=0.005, rfreq=4.5, rstart=0.62,
                      crinkle=0.003, cfreq=140, cstart=0.68, rib=0.006, rib_w=0.32, rib_len=0.85, mats=[blade, top, rib], mfun=mf, seed=li * 10 + k)
            wrap_cyl(lf, lambda X, off=off: Rf(X) + off, phi=ph0 + 360 * k / n + rnd.uniform(-8, 8), x0=x0 + 0.003 * li, dirn=1, axis=lambda X: (0.0, zc))
    tk.lathe('base', [(0, -0.003), (0.028, -0.003), (0.035, 0.0), (0.036, 0.008), (0, 0.008)], (x0, 0, zc), cut, c, segs=18, resample=0, axis='x')
    ground(list(c.objects))


def food_pak_choi(tk):
    M, c = tk.mat, C()
    green = M('food_pakchoi_leaf', '#4F8C3F', rough=0.35, paint=0.08, scale=10)
    under = M('food_pakchoi_under', '#70A45A', rough=0.45, paint=0.06)
    stem = M('food_pakchoi_stem', '#EEF3DC', rough=0.35, paint=0.05, scale=8)
    rib = M('food_pakchoi_rib', '#D4E7B4', rough=0.4, paint=0.04)
    base = M('food_pakchoi_base', '#D7E1B6', rough=0.6, paint=0.05)
    rnd = random.Random(8)

    def shape(u):
        if u < 0.5:
            return 0.24 + 0.2 * u / 0.5
        if u < 0.75:
            return 0.44 + 0.56 * math.sin(math.pi / 2 * (u - 0.5) / 0.25)
        return 1.0 - 0.62 * ((u - 0.75) / 0.25) ** 1.6

    def mf(u, v, top):
        if u < 0.5:
            return 2
        if abs(v) < 0.14 and u < 0.92:
            return 3
        return 0 if top else 1
    P = []
    for k, (L, W, lean, r0, n_, ph0) in enumerate([(0.2, 0.043, 11, 0.009, 5, 0), (0.18, 0.035, 4, 0.004, 3, 36)]):
        for j in range(n_):
            phi = ph0 + 360 * j / n_ + rnd.uniform(-10, 10)
            lf = leaf('leaf', green, c, L * rnd.uniform(0.94, 1.04), W, shape=shape, nu=14, nv=10, t=0.0014, cup=0.007, arch=(0, -8 - 10 * (1 - k) - rnd.uniform(0, 6)),
                      rib=0.0065, rib_w=0.6, rib_len=0.52, crinkle=0.002, cfreq=120, cstart=0.56, mats=[green, under, stem, rib], mfun=mf, seed=k * 10 + j)
            place(lf, (r0 * math.cos(math.radians(phi)), r0 * math.sin(math.radians(phi)), 0.002), pitch=90 - lean, yaw=phi - 90)
            P.append(lf)
    P.append(tk.lathe('base', [(0, -0.006), (0.015, -0.006), (0.018, -0.001), (0.017, 0.012), (0, 0.016)], (0, 0, 0), base, c, segs=16, resample=0))
    place(P, (0, 0, 0), roll=90)                       # lying on its side, as it is on a shelf
    for o in P:
        for v in o.data.vertices:
            if v.co.z < 0:
                v.co.z *= 0.72
        o.data.update()
    ground(P)


# ============================================================================================== bunches

def _along(pts, f):
    """The point and direction at f (0..1) of the way along a polyline."""
    Ls = [0.0]
    for a, b in zip(pts[:-1], pts[1:]):
        Ls.append(Ls[-1] + (Vector(b) - Vector(a)).length)
    s = f * Ls[-1]
    for i in range(len(pts) - 1):
        if s <= Ls[i + 1] or i == len(pts) - 2:
            g = (s - Ls[i]) / max(1e-9, Ls[i + 1] - Ls[i])
            a, b = Vector(pts[i]), Vector(pts[i + 1])
            return a.lerp(b, min(1.0, g)), (b - a).normalized()


def _leaf_to(lf, at, d, roll=0.0):
    """Turns a leaf modelled along +y so it points along d from the point `at` (spun about itself by roll)."""
    d = Vector(d).normalized()
    yaw = math.degrees(math.atan2(-d.x, d.y))
    pitch = math.degrees(math.asin(max(-1.0, min(1.0, d.z))))
    return place(lf, at, yaw=yaw, pitch=pitch, roll=roll)


def _herb_stems(rnd, n, xc, xb, xe, rb, spread, zs=(0.003, 0.02)):
    """Stems of a bunch lying along x: cut at xc, gathered in a band at xb, fanning out to about xe."""
    zb = rb * 1.3 + 0.0016
    paths = []
    for i in range(n):
        a = TAU * (i + rnd.uniform(-0.25, 0.25)) / n
        cy, cz = math.cos(a), math.sin(a)
        ye = spread * cy * rnd.uniform(0.55, 1.1) + rnd.uniform(-0.006, 0.006)
        ze = zs[0] + (zs[1] - zs[0]) * (0.5 + 0.5 * cz) * rnd.uniform(0.6, 1.0)
        x_end = xb + (xe - xb) * rnd.uniform(0.82, 1.0)
        z1 = zb + rb * cz
        paths.append([(xc + rnd.uniform(-0.003, 0.003), rb * 1.3 * cy, zb + rb * 1.3 * cz), (xb, rb * cy, z1),
                      (xb + (x_end - xb) * 0.35, ye * 0.3 + rb * cy, z1 + (ze - z1) * 0.4), (xb + (x_end - xb) * 0.7, ye * 0.72, z1 + (ze - z1) * 0.8), (x_end, ye, ze)])
    return paths, zb


def food_collard_greens(tk):
    M, c = tk.mat, C()
    leafm = M('food_collard_leaf', '#4E8454', rough=0.45, paint=0.08, scale=8)
    under = M('food_collard_under', '#80A87E', rough=0.5, paint=0.05)
    rib = M('food_collard_rib', '#D9E7C9', rough=0.45, paint=0.04)
    stem_m = M('food_collard_stem', '#BDD5A9', rough=0.5, paint=0.05)
    band = M('rubber_band_red', '#D2524A', rough=0.5, paint=0.03)
    rnd = random.Random(11)
    xb, xc, xl = -0.152, -0.19, -0.092

    def shape(u):
        if u < 0.1:
            return 0.12 + 0.12 * u / 0.1
        w = 0.24 + 0.76 * math.sin(math.pi / 2 * min(1.0, (u - 0.1) / 0.45)) ** 0.8
        return w * (1 - 0.64 * max(0.0, (u - 0.6) / 0.4) ** 1.8)
    veins = pinnate(8, slope=0.45, width=0.03, start=0.08)
    S = Bits('stems')
    for i in range(7):
        y = (i - 3) * 0.0055 + rnd.uniform(-0.008, 0.008)
        z = 0.004 + i * 0.0052
        yaw = rnd.uniform(-9, 9) + (i - 3) * 1.5
        lf = leaf('leaf', leafm, c, 0.27 * rnd.uniform(0.94, 1.04), 0.086 * rnd.uniform(0.92, 1.05), shape=shape, nu=16, nv=12, t=0.0012,
                  arch=(2 + rnd.uniform(0, 3), -3), ruffle=0.0032, rfreq=3, rstart=0.15, rib=0.0045, rib_w=0.1, rib_len=0.92, rib_mat=rib,
                  veins=veins, vein_t=0.001, under=under, seed=i)
        place(lf, (xl, y, z), yaw=-90 + yaw)
        a = TAU * i / 7
        S.tube([(xc + rnd.uniform(-0.004, 0.002), 0.008 * math.cos(a), 0.0085 + 0.007 * math.sin(a)), (xb, 0.006 * math.cos(a), 0.0085 + 0.005 * math.sin(a)),
                (xb + 0.03, y * 0.6, (z + 0.0085) / 2 + 0.002), (xl + 0.004, y, z)], [0.0036, 0.0034, 0.003, 0.0026], segs=7)
    S.done([stem_m], c)
    rubber_band(c, band, xb, 0.0, 0.0085, 0.0074, 0.0062, tube=0.0013)
    ground(list(c.objects))


def food_beetroot(tk):
    M, c = tk.mat, C()
    skin = M('food_beet_skin', '#88294C', rough=0.5, paint=0.1, scale=14)
    tail = M('food_beet_tail', '#9C4A5C', rough=0.6, paint=0.06)
    stem = M('food_beet_stem', '#C8405A', rough=0.4, paint=0.06, scale=10)
    leafm = M('food_beet_leaf', '#4F7E44', rough=0.45, paint=0.09, scale=8)
    under = M('food_beet_under', '#6F9A5C', rough=0.5, paint=0.06)
    vein = M('food_beet_vein', '#B23A54', rough=0.45, paint=0.04)
    band = M('rubber_band_blue', '#4E7FC8', rough=0.5, paint=0.03)
    rnd = random.Random(13)
    xb, zb = -0.04, 0.017
    S = Bits('stems')
    veins = pinnate(6, slope=0.5, width=0.05, start=0.1)
    lshape = lambda u: 0.12 + 0.88 * math.sin(math.pi * min(1.0, u * 0.9 + 0.06)) ** 0.7
    li = 0
    for r_i, (yr, s) in enumerate(((-0.034, 1.0), (0.0, 1.08), (0.035, 0.94))):
        prof = [(0, -0.031), (0.004, -0.029), (0.014, -0.023), (0.025, -0.012), (0.03, 0.002), (0.028, 0.015), (0.021, 0.025), (0.012, 0.03), (0.006, 0.032), (0, 0.0325)]
        body = tk.lathe('beet', [(r * s, h * s) for r, h in prof], (0, 0, 0), skin, c, segs=20, resample=2)
        bumpy(body, 0.0007, 40, r_i)
        tl = tk.tube_path('tail', [(0, 0, -0.03 * s), (0.002, 0.001, -0.045 * s), (0.006, 0.0, -0.062 * s), (0.01, -0.002, -0.072 * s)], [0.0028, 0.0017, 0.0008, 0.0003], tail, c, segs=6)
        xr = -0.1 + rnd.uniform(-0.004, 0.004)
        place([body, tl], (xr, yr, 0.03 * s), roll=90, yaw=rnd.uniform(-8, 8))
        crown = Vector((xr + 0.032 * s, yr, 0.03 * s))
        for j in range(4):
            a = TAU * j / 4 + r_i
            p0 = crown + Vector((-0.002, 0.005 * math.cos(a), 0.005 * math.sin(a)))
            ang = math.radians(-50 + 100 * (li + 0.5) / 12 + rnd.uniform(-4, 4))
            Ls = rnd.uniform(0.045, 0.06)
            pb = Vector((xb, 0.0045 * math.cos(a + r_i), zb + 0.004 * math.sin(a + r_i)))
            pe = pb + Vector((math.cos(ang) * Ls, math.sin(ang) * Ls * 0.9, 0))
            pe.z = 0.004 + 0.022 * rnd.random()
            S.tube([tuple(p0), tuple(p0.lerp(pb, 0.5) + Vector((0, 0, 0.004))), tuple(pb), tuple(pb.lerp(pe, 0.5) + Vector((0, 0, 0.003))), tuple(pe)],
                   [0.0026, 0.0024, 0.0022, 0.002, 0.0016], segs=6)
            lf = leaf('leaf', leafm, c, rnd.uniform(0.1, 0.125), rnd.uniform(0.03, 0.037), shape=lshape, nu=9, nv=6, t=0.001, arch=(6, -8), ruffle=0.003,
                      rfreq=3.5, rstart=0.2, crinkle=0.0022, cfreq=120, cstart=0.15, rib=0.003, rib_w=0.1, rib_len=0.9, rib_mat=vein, veins=veins,
                      vein_t=0.0008, under=under, seed=li)
            _leaf_to(lf, pe, (math.cos(ang), math.sin(ang), -0.05), roll=rnd.uniform(-12, 12))
            li += 1
    S.done([stem], c)
    rubber_band(c, band, xb, 0.0, zb, 0.0072, 0.0068, tube=0.0012)
    ground(list(c.objects))


def food_spring_onion(tk):
    M, c = tk.mat, C()
    white = M('food_sonion_white', '#F4F2E4', rough=0.4, paint=0.05)
    pale = M('food_sonion_pale', '#D5E8AE', rough=0.4, paint=0.05)
    green = M('food_sonion_green', '#78B04A', rough=0.45, paint=0.08, scale=10)
    rootm = M('food_sonion_root', '#E9E1C9', rough=0.7)
    band = M('rubber_band_blue', '#4E7FC8', rough=0.5, paint=0.03)
    rnd = random.Random(14)
    xb, zb = -0.03, 0.0172
    ring = [(0.0, 0.0)] + [(0.0108 * math.cos(TAU * k / 6 + 0.5), 0.0108 * math.sin(TAU * k / 6 + 0.5)) for k in range(6)]
    R_ = Bits('roots')
    for i, (oy, oz) in enumerate(ring):
        y0, z0 = oy * 1.5 + rnd.uniform(-0.003, 0.003), zb + oz * 1.25
        z0 = max(z0, 0.0062)
        ys, zs = oy * 1.2, zb + oz * 1.1

        def rf(f, a):
            bulb = 0.0022 * math.exp(-((f - 0.06) / 0.05) ** 2)
            return (0.0054 - 0.0008 * f + bulb) * (1 + 0.04 * math.cos(2 * a))
        x0 = -0.155 + rnd.uniform(-0.004, 0.004)
        ob, at = sweep2('onion', [(x0, y0, z0), (-0.1, (y0 + oy) / 2, (z0 + zb + oz) / 2), (xb, oy, zb + oz), (0.004, ys, zs)], rsec(12, rf), white, c, resample=4)
        paint(ob, [white, pale, green], lambda p, n: 0 if p.x < -0.075 else (1 if p.x < -0.022 else 2))
        # the leaves: two or three hollow tubes from where it splits, tapering and lying over
        for j in range(2 if i % 3 else 3):
            ang = math.radians(rnd.uniform(-28, 28) + oy * 900)
            Lg = rnd.uniform(0.13, 0.155)
            p0 = Vector((0.0, ys + (j - 0.5) * 0.002, zs))
            p1 = p0 + Vector((Lg * 0.4, math.sin(ang) * Lg * 0.15, -0.003))
            p2 = Vector((Lg, math.sin(ang) * Lg * 0.42, 0.0))
            p2.z = 0.004 + rnd.uniform(0, 0.01)
            p1.z = max(p1.z, p2.z + 0.003)
            sweep2('leaf', [tuple(p0), tuple(p1), tuple(p2)], rsec(6, lambda f, a: (0.0042 - 0.0036 * f ** 1.4) * (1 - 0.18 * math.sin(a) ** 2)), green, c, resample=6)
        # roots
        for k in range(8):
            a = TAU * k / 8 + rnd.uniform(-0.3, 0.3)
            d = Vector((-1, 0.8 * math.cos(a), 0.8 * math.sin(a))).normalized()
            p = Vector((x0 - 0.002, y0, z0))
            q = p + d * rnd.uniform(0.008, 0.014)
            q.z = max(q.z, 0.0006)
            m = (p + q) / 2 + Vector((0, rnd.uniform(-0.002, 0.002), rnd.uniform(-0.002, 0.002)))
            m.z = max(m.z, 0.0006)
            R_.prism(p, m, Vector((0, 0, 1)), 0.00045, ext=0.0002)
            R_.prism(m, q, Vector((0, 0, 1)), 0.00035, ext=0.0002)
    R_.done([rootm], c, recalc=False)
    rubber_band(c, band, xb, 0.0, zb, 0.0172, 0.0168, tube=0.0013)
    ground(list(c.objects))


def food_leek(tk):
    M, c = tk.mat, C()
    white = M('food_leek_white', '#F3F2E2', rough=0.45, paint=0.05, scale=8)
    pale = M('food_leek_pale', '#D3E4A8', rough=0.45, paint=0.05)
    green = M('food_leek_green', '#5C8A57', rough=0.45, paint=0.08, scale=8)
    inner = M('food_leek_inner', '#8DB672', rough=0.45, paint=0.06)
    rootm = M('food_leek_root', '#E5DBC1', rough=0.7)
    plate = M('food_leek_plate', '#D7CDAA', rough=0.7, paint=0.06)
    rnd = random.Random(15)
    R0 = 0.0188
    xs0, xs1 = -0.188, 0.02

    def rf(f, a):
        return R0 * (1 + 0.1 * math.exp(-(f / 0.04) ** 2) - 0.02 * f) * (1 + 0.012 * math.cos(3 * a + f * 9))
    ob, at = sweep2('shaft', [(xs0, 0, R0), (xs0 + 0.1, 0.0, R0), (xs1, 0.0, R0)], rsec(28, rf), white, c, resample=14)
    paint(ob, [white, pale, green], lambda p, n: 0 if p.x < -0.045 + 0.01 * math.sin(p.y * 300) else (1 if p.x < 0.012 else 2))
    tk.lathe('plate', [(0, -0.004), (R0 * 0.95, -0.004), (R0 * 1.1, 0.0), (R0 * 1.08, 0.002), (0, 0.002)], (xs0, 0, R0), plate, c, segs=20, resample=0, axis='x')
    # the leaves opening out of the shaft in a flat fan, folded along their midribs, trimmed square
    sq = lambda u: 0.8 + 0.2 * min(1.0, u / 0.2)
    for k in range(5):
        spread = (k - 2) * 7 + rnd.uniform(-3, 3)
        z = R0 + (k - 2) * 0.0035 + 0.002
        lf = leaf('leaf', green, c, rnd.uniform(0.165, 0.19), 0.025 - 0.0015 * abs(k - 2), shape=sq, nu=12, nv=6, t=0.0016, fold=0.011, arch=(10 - k * 2, -10),
                  under=inner, seed=k)
        place(lf, (-0.01 - k * 0.004, (k - 2) * 0.002, z), yaw=-90 + spread, roll=(k - 2) * 6)
    B = Bits('roots')
    for k in range(30):
        a = TAU * k / 30 + rnd.uniform(-0.1, 0.1)
        rr = R0 * rnd.uniform(0.15, 0.85)
        p = Vector((xs0 - 0.004, rr * math.cos(a), R0 + rr * math.sin(a)))
        d = Vector((-1, 0.5 * math.cos(a), 0.5 * math.sin(a))).normalized()
        q = p + d * rnd.uniform(0.006, 0.013)
        m = (p + q) / 2 + Vector((0, rnd.uniform(-0.0015, 0.0015), rnd.uniform(-0.0015, 0.0015)))
        for u_, v_ in ((p, m), (m, q)):
            B.prism(Vector((u_.x, u_.y, max(u_.z, 0.0006))), Vector((v_.x, v_.y, max(v_.z, 0.0006))), Vector((0, math.cos(a), math.sin(a))), 0.0006, ext=0.0003)
    B.done([rootm], c, recalc=False)
    ground(list(c.objects))


def _crescent(W, D, din=0.45, ridges=7, rd=0.035):
    """The cross-section of a celery stalk: a ribbed outer curve and the groove inside it (v towards the heart)."""
    pts = []
    for k in range(11):
        th = math.pi + math.pi * k / 10
        rr = 1 + rd * abs(math.cos(ridges * (th - math.pi) * 0.5)) if 0 < k < 10 else 1.0
        pts.append((W * math.cos(th) * rr, D * math.sin(th) * rr))
    for k in range(1, 8):
        th = math.pi * k / 8
        pts.append((W * 0.94 * math.cos(th), -D * din * math.sin(th)))
    return pts


def food_celery(tk):
    M, c = tk.mat, C()
    stalk = M('food_celery_stalk', '#B2D386', rough=0.4, paint=0.07, scale=8)
    inner = M('food_celery_inner', '#D8EAB0', rough=0.4, paint=0.05)
    leafm = M('food_celery_leaf', '#8DC05C', rough=0.45, paint=0.08)
    basem = M('food_celery_base', '#E0E3BE', rough=0.6, paint=0.05)
    cut = M('food_celery_cut', '#EAF0D2', rough=0.5, paint=0.04)
    rnd = random.Random(16)
    P = []
    spec = [(72 * k + rnd.uniform(-8, 8), 0.017, 0.0145, 0.0092, 0.29 + rnd.uniform(-0.01, 0.01), 6, stalk) for k in range(5)] + \
           [(120 * k + 36 + rnd.uniform(-10, 10), 0.0072, 0.0095, 0.0062, 0.31, 3, inner) for k in range(3)]
    for (phi, r0, W, D, Ln, lean, mat) in spec:
        p = math.radians(phi)
        out = Vector((math.cos(p), math.sin(p), 0))
        tang = Vector((-math.sin(p), math.cos(p), 0))
        rt = r0 + Ln * math.tan(math.radians(lean))
        path = [tuple(out * r0 + Vector((0, 0, 0.004))), tuple(out * (r0 + (rt - r0) * 0.3) + Vector((0, 0, Ln * 0.3))),
                tuple(out * (r0 + (rt - r0) * 0.7) + tang * 0.002 + Vector((0, 0, Ln * 0.7))), tuple(out * rt + Vector((0, 0, Ln)))]

        def sec(f, W=W, D=D):
            s = (0.72 + 0.28 * min(1.0, f / 0.12)) * (1 - 0.14 * f)
            return _crescent(W * s, D * s)
        ob, at = sweep2('stalk', path, sec, mat, c, side=tuple(tang), resample=4)
        paint(ob, [cut], lambda q, n, Ln=Ln: 0 if q.z > Ln - 0.004 and n.z > 0.85 else None)
        P.append(ob)
        if mat is inner:
            tip = Vector(path[-1])
            for j in range(3):
                lf = leaf('leaf', leafm, c, rnd.uniform(0.028, 0.036), 0.013, shape=lambda u: (0.25 + 0.75 * min(1, u / 0.5) ** 0.7) * (1 - 0.4 * max(0.0, 1 - abs(u - 0.62) / 0.1)) * (1 - 0.85 * max(0, u - 0.72) / 0.28) * (1 - 0.1 * (0.5 + 0.5 * math.cos(8 * math.pi * u))),
                          nu=8, nv=4, t=0.0006, fold=0.002, arch=(0, -18), seed=int(phi) + j)
                d = out * 0.5 + tang * (j - 1) * 0.6 + Vector((0, 0, 0.7))
                _leaf_to(lf, tip + Vector((0, 0, -0.004)), d)
                P.append(lf)
                P.append(tk.tube_path('petiole', [tuple(tip + Vector((0, 0, -0.012))), tuple(tip + Vector((0, 0, -0.004)))], 0.0012, leafm, c, segs=5))
    base = tk.lathe('base', [(0, -0.004), (0.025, -0.004), (0.029, 0.0), (0.028, 0.016), (0.019, 0.026), (0, 0.026)], (0, 0, 0), basem, c, segs=18, resample=0)
    paint(base, [cut], lambda q, n: 0 if n.z < -0.8 else None)
    P.append(base)
    place(P, (0, 0, 0), roll=90)                       # lying on its side
    for o in P:
        for v in o.data.vertices:
            if v.co.z < 0:
                v.co.z *= 0.62
        o.data.update()
    ground(P)


def food_dill(tk):
    M, c = tk.mat, C()
    stem_m = M('food_dill_stem', '#7DAE5A', rough=0.5, paint=0.06)
    frond = M('food_dill_frond', '#68A44F', rough=0.6, paint=0.1, scale=30)
    frond2 = M('food_dill_frond_light', '#86B868', rough=0.6, paint=0.08, scale=30)
    band = M('rubber_band_blue', '#4E7FC8', rough=0.5, paint=0.03)
    rnd = random.Random(5)
    paths, zb = _herb_stems(rnd, 8, -0.125, -0.088, 0.12, 0.0056, 0.05, zs=(0.005, 0.026))
    S = Bits('stems')
    F = Bits('fronds')
    Z = Vector((0, 0, 1))
    for i, pts in enumerate(paths):
        dense = tk.densify(pts, 4)
        n = len(dense)
        S.tube(dense, [0.0017 - 0.0011 * k / (n - 1) for k in range(n)], segs=5)
        for j in range(8):
            f = 0.4 + 0.6 * j / 8
            p, t = _along(dense, f)
            side = t.cross(Z)
            side = side.normalized() * (1 if j % 2 else -1) if side.length > 1e-6 else Vector((0, 1, 0))
            Lb = 0.032 * (1 - 0.5 * (f - 0.4) / 0.6) * rnd.uniform(0.8, 1.1)
            d = (t * 0.55 + side * 0.85 + Z * rnd.uniform(-0.05, 0.3)).normalized()
            q = p + d * Lb
            q.z = max(q.z, 0.002)
            F.prism(p, q, Z, 0.001, mi=0)
            for kk in range(3):
                g = 0.35 + 0.3 * kk
                b0 = p.lerp(q, g)
                sd = (d * 0.6 + side * rnd.uniform(-0.6, 0.6) + Z * rnd.uniform(-0.2, 0.4)).normalized()
                b1 = b0 + sd * 0.006
                F.prism(b0, b1, Z, 0.0008, mi=kk % 2)
                for m in range(3):
                    td = (sd + Vector((rnd.uniform(-0.7, 0.7), rnd.uniform(-0.7, 0.7), rnd.uniform(-0.4, 0.5)))).normalized()
                    e = b1 + td * rnd.uniform(0.007, 0.011)
                    e.z = max(e.z, 0.0008)
                    F.prism(b1, e, Z, 0.0006, mi=(m + kk) % 2)
        tip, t = _along(dense, 1.0)
        for m in range(5):
            td = (t + Vector((rnd.uniform(-0.8, 0.8), rnd.uniform(-0.8, 0.8), rnd.uniform(-0.3, 0.5)))).normalized()
            F.prism(tip, tip + td * 0.01, Z, 0.0006, mi=m % 2)
    S.done([stem_m], c)
    F.done([frond, frond2], c, angle=80, recalc=False)
    rubber_band(c, band, -0.088, 0.0, zb, 0.0056 + 0.0012, 0.0056 + 0.0012, tube=0.0011)
    ground(list(c.objects))


def _leaflets(c, mat, under, rnd, tip, dirn, shape, n, L, W, spread=55, seed=0, **kw):
    """A fan of n leaflets from a stem's tip, the middle one straight on, the others splayed out to the sides."""
    obs = []
    Z = Vector((0, 0, 1))
    side = dirn.cross(Z)
    side = side.normalized() if side.length > 1e-6 else Vector((0, 1, 0))
    for j in range(n):
        g = (j - (n - 1) / 2) / max(1, (n - 1) / 2)
        d = (dirn * math.cos(math.radians(spread * g)) + side * math.sin(math.radians(spread * g)) + Z * rnd.uniform(-0.05, 0.25)).normalized()
        lf = leaf('leaflet', mat, c, L * (1 - 0.18 * abs(g)) * rnd.uniform(0.9, 1.08), W * rnd.uniform(0.9, 1.1), shape=shape, under=under, seed=seed * 7 + j, **kw)
        _leaf_to(lf, tip + d * 0.002, d, roll=rnd.uniform(-20, 20))
        obs.append(lf)
    return obs


def _flat_herb(c, stem_m, leafm, under, band, rnd, shape, n_st=10, L=0.03, W=0.012, nper=3, pair=True, xb=-0.085, xc=-0.12, xe=0.105, spread=0.046, nu=8, roots=None, **kw):
    paths, zb = _herb_stems(rnd, n_st, xc, xb, xe, 0.0058, spread, zs=(0.006, 0.024))
    S = Bits('stems')
    for i, pts in enumerate(paths):
        dense = tk.densify(pts, 3)
        n = len(dense)
        S.tube(dense, [0.0016 - 0.0007 * k / (n - 1) for k in range(n)], segs=5)
        tip, t = _along(dense, 1.0)
        _leaflets(c, leafm, under, rnd, tip, t, shape, nper, L, W, seed=i, nu=nu, nv=4, t=0.0005, fold=0.0016, arch=(8, -14), crinkle=0.0005, cfreq=300, **kw)
        if (pair(i) if callable(pair) else pair):
            p, t2 = _along(dense, 0.8)
            Zv = Vector((0, 0, 1))
            side = t2.cross(Zv).normalized()
            for sg in (-1, 1):
                q = p + side * sg * 0.008 + t2 * 0.004
                S.tube([tuple(p), tuple(q)], [0.0008, 0.0007], segs=4)
                _leaflets(c, leafm, under, rnd, q, (t2 * 0.5 + side * sg).normalized(), shape, 1, L * 0.85, W * 0.9, seed=i * 3 + sg + 50, nu=nu, nv=4, t=0.0005,
                          fold=0.0016, arch=(8, -14), crinkle=0.0005, cfreq=300, **kw)
        if roots is not None:
            p0 = Vector(pts[0])
            for k in range(4):
                d = Vector((-1, rnd.uniform(-0.6, 0.6), rnd.uniform(-0.5, 0.3))).normalized()
                q = p0 + d * rnd.uniform(0.012, 0.022)
                q.z = max(q.z, 0.0008)
                m = p0.lerp(q, 0.5) + Vector((0, rnd.uniform(-0.002, 0.002), 0))
                S.tube([tuple(p0), tuple(m), tuple(q)], [0.0008, 0.0005, 0.0002], segs=3, mi=1)
    S.done([stem_m] + ([roots] if roots is not None else []), c)
    rubber_band(c, band, xb, 0.0, zb, 0.0058 + 0.0013, 0.0058 + 0.0013, tube=0.0011)
    ground(list(c.objects))


def _parsley_shape(u):
    w = 0.18 + 0.82 * min(1.0, u / 0.5) ** 0.7
    w *= 1 - 0.42 * max(0.0, 1 - abs(u - 0.625) / 0.09)          # the cut between the side lobes and the end lobe
    w *= 1 - 0.88 * max(0.0, u - 0.72) / 0.28
    return w * (1 - 0.12 * (0.5 + 0.5 * math.cos(8 * math.pi * u)))     # teeth


def food_parsley(tk):
    M, c = tk.mat, C()
    _flat_herb(c, M('food_parsley_stem', '#8CBA62', rough=0.5, paint=0.06), M('food_parsley_leaf', '#3F8B3B', rough=0.35, paint=0.08, scale=20),
               M('food_parsley_under', '#6AA85A', rough=0.45, paint=0.05), M('rubber_band_red', '#D2524A', rough=0.5, paint=0.03), random.Random(17),
               _parsley_shape, n_st=10, L=0.03, W=0.012, nper=3, nu=7)


def _coriander_shape(u):
    w = 0.3 + 0.7 * math.sin(math.pi * (0.1 + 0.85 * u)) ** 0.45
    w *= 1 - 0.25 * max(0.0, 1 - abs(u - 0.55) / 0.08)
    return w * (1 - 0.14 * (0.5 + 0.5 * math.cos(8 * math.pi * u)))    # scalloped


def food_coriander(tk):
    M, c = tk.mat, C()
    _flat_herb(c, M('food_coriander_stem', '#94C06A', rough=0.5, paint=0.06), M('food_coriander_leaf', '#5CA844', rough=0.4, paint=0.08, scale=20),
               M('food_coriander_under', '#7EBA62', rough=0.45, paint=0.05), M('rubber_band_red', '#D2524A', rough=0.5, paint=0.03), random.Random(18),
               _coriander_shape, n_st=10, L=0.025, W=0.0135, nper=3, nu=7, pair=lambda i: i % 3 != 0, xc=-0.11, roots=M('food_coriander_root', '#E6DCC0', rough=0.7))


def food_sage(tk):
    M, c = tk.mat, C()
    stem_m = M('food_sage_stem', '#9AA886', rough=0.6, paint=0.06)
    leafm = M('food_sage_leaf', '#8FA47F', rough=0.75, paint=0.08, scale=24)
    under = M('food_sage_under', '#BAC6AB', rough=0.8, paint=0.05)
    paper = M('paper_herb_band', '#CDA678', rough=0.8, paint=0.05)
    stripe = M('paper_herb_stripe', '#5E8A4E', rough=0.8, paint=0.03)
    rnd = random.Random(19)
    paths, zb = _herb_stems(rnd, 6, -0.075, -0.052, 0.07, 0.0052, 0.038, zs=(0.007, 0.022))
    S = Bits('stems')
    shape = lambda u: 0.14 + 0.86 * math.sin(math.pi * min(1.0, u * 0.94 + 0.03)) ** 0.55
    Z = Vector((0, 0, 1))
    for i, pts in enumerate(paths):
        dense = tk.densify(pts, 3)
        n = len(dense)
        S.tube(dense, [0.0017 - 0.0007 * k / (n - 1) for k in range(n)], segs=5)
        for j, (f, s) in enumerate(((0.42, 1.0), (0.6, 0.92), (0.77, 0.78), (0.92, 0.6))):
            p, t = _along(dense, f)
            side = t.cross(Z).normalized()
            rot = (j % 2) * 0.6
            for sg in (-1, 1):
                d = (t * 0.75 + side * sg * math.cos(rot) + Z * (0.15 + sg * 0.3 * math.sin(rot))).normalized()
                lf = leaf('leaf', leafm, c, 0.048 * s * rnd.uniform(0.9, 1.08), 0.0115 * s, shape=shape, nu=8, nv=4, t=0.0009, cup=0.0012, arch=(6, -10),
                          crinkle=0.0007, cfreq=260, under=under, seed=i * 20 + j * 2 + sg)
                _leaf_to(lf, p + d * 0.003, d, roll=rnd.uniform(-25, 25) + (160 if rnd.random() < 0.12 else 0))
                S.tube([tuple(p), tuple(p + d * 0.004)], [0.0009, 0.0007], segs=4)
    S.done([stem_m], c)
    paper_band(c, (paper, stripe), -0.052, 0.0, zb, 0.0052 + 0.0018, 0.0052 + 0.0018, w=0.016)
    ground(list(c.objects))


def food_rosemary(tk):
    M, c = tk.mat, C()
    stem_m = M('food_rosemary_stem', '#7E6E4C', rough=0.7, paint=0.08)
    needle = M('food_rosemary_needle', '#567A50', rough=0.5, paint=0.08, scale=30)
    under = M('food_rosemary_under', '#A9B9A0', rough=0.6, paint=0.04)
    paper = M('paper_herb_band', '#CDA678', rough=0.8, paint=0.05)
    stripe = M('paper_herb_stripe', '#5E8A4E', rough=0.8, paint=0.03)
    rnd = random.Random(20)
    paths, zb = _herb_stems(rnd, 7, -0.085, -0.06, 0.095, 0.005, 0.034, zs=(0.009, 0.022))
    S = Bits('stems')
    nshape = lambda u: 0.55 + 0.45 * math.sin(math.pi * min(1.0, u * 0.9 + 0.1)) ** 0.4
    for i, pts in enumerate(paths):
        dense = tk.densify(pts, 3)
        n = len(dense)
        S.tube(dense, [0.0015 - 0.0007 * k / (n - 1) for k in range(n)], segs=5)
        total = sum((Vector(b) - Vector(a)).length for a, b in zip(dense[:-1], dense[1:]))
        f, node = 0.3, 0
        while f < 0.985:
            p, t = _along(dense, f)
            u1 = t.orthogonal().normalized()
            u2 = t.cross(u1)
            for sg in (0, 1):
                psi = node * 1.5708 + sg * math.pi + rnd.uniform(-0.3, 0.3)
                rad = u1 * math.cos(psi) + u2 * math.sin(psi)
                if rad.z < -0.55:
                    rad = (rad + Vector((0, 0, 1.2))).normalized()
                el = math.radians(rnd.uniform(32, 52))
                d = (t * math.cos(el) + rad * math.sin(el)).normalized()
                Ln = 0.019 * (1 - 0.45 * max(0.0, f - 0.75) / 0.25) * rnd.uniform(0.85, 1.08)
                lf = leaf('needle', needle, c, Ln, 0.0012, shape=nshape, nu=2, nv=2, t=0.0008, cup=-0.0003, arch=(0, -8), under=under, seed=node * 2 + sg)
                _leaf_to(lf, p, d, roll=math.degrees(psi) * 0.3)
            node += 1
            f += 0.0047 / total * rnd.uniform(0.85, 1.15)
    S.done([stem_m], c)
    paper_band(c, (paper, stripe), -0.06, 0.0, zb, 0.005 + 0.0018, 0.005 + 0.0018, w=0.016)
    ground(list(c.objects))


def food_thyme(tk):
    M, c = tk.mat, C()
    stem_m = M('food_thyme_stem', '#8A7558', rough=0.7, paint=0.08)
    leafm = M('food_thyme_leaf', '#738654', rough=0.6, paint=0.1, scale=40)
    leaf2 = M('food_thyme_leaf_pale', '#8C9C68', rough=0.6, paint=0.08, scale=40)
    paper = M('paper_herb_band', '#CDA678', rough=0.8, paint=0.05)
    stripe = M('paper_herb_stripe', '#5E8A4E', rough=0.8, paint=0.03)
    rnd = random.Random(22)
    paths, zb = _herb_stems(rnd, 8, -0.07, -0.05, 0.075, 0.0042, 0.03, zs=(0.006, 0.016))
    S = Bits('stems')
    Lv = Bits('leaves')
    Z = Vector((0, 0, 1))

    def leaves_on(line, f0, mi):
        total = sum((Vector(b) - Vector(a)).length for a, b in zip(line[:-1], line[1:]))
        f, node = f0, 0
        while f < 0.99:
            p, t = _along(line, f)
            side = t.cross(Z)
            side = side.normalized() if side.length > 1e-6 else Vector((0, 1, 0))
            for sg in (-1, 1):
                rot = node * 1.5708
                rad = (side * math.cos(rot) + Z * math.sin(rot)) * sg
                d = (t * 0.55 + rad).normalized()
                ctr = p + d * 0.0022
                Lv.blob(tuple(ctr), (0.0026, 0.0012, 0.0005), Vector((1, 0, 0)).rotation_difference(d).to_matrix(), segs=4, rings=3, mi=(mi + node) % 2)
            node += 1
            f += 0.0068 / total * rnd.uniform(0.85, 1.2)
    for i, pts in enumerate(paths):
        dense = tk.densify(pts, 3)
        n = len(dense)
        S.tube(dense, [0.0011 - 0.0005 * k / (n - 1) for k in range(n)], segs=4)
        leaves_on(dense, 0.36, i)
        for b, sg in ((0.45, 1), (0.62, -1)):
            p, t = _along(dense, b)
            side = t.cross(Z).normalized()
            q1 = p + (t * 0.8 + side * sg * 0.6).normalized() * 0.018
            q2 = q1 + (t * 0.9 + side * sg * 0.25).normalized() * 0.018
            q1.z, q2.z = max(q1.z, 0.003), max(q2.z, 0.003)
            br = [tuple(p), tuple(q1), tuple(q2)]
            S.tube(br, [0.0007, 0.0005, 0.0004], segs=4)
            leaves_on(br, 0.2, i + 1)
    S.done([stem_m], c)
    Lv.done([leafm, leaf2], c, angle=70)
    paper_band(c, (paper, stripe), -0.05, 0.0, zb, 0.0042 + 0.0018, 0.0042 + 0.0018, w=0.015)
    ground(list(c.objects))


# ============================================================================================== roots

def _ring_marks(B, at, Rf, fs, rnd, tube=0.00045, span=(2.0, 3.6), lift=0.0002):
    """Faint rings round a root, over its upper side, at each f."""
    for f in fs:
        p, s, n, t = at(f)
        R = Rf(f) + lift
        a0 = rnd.uniform(-0.6, 0.4)
        a1 = a0 + rnd.uniform(*span)
        B.tube([p + (s * math.cos(a) + n * math.sin(a)) * R for a in [a0 + (a1 - a0) * q / 9 for q in range(10)]], tube, segs=3)


def _dashes(B, at, Rf, n, rnd, f=(0.05, 0.6), size=(0.0022, 0.0006, 0.0004), mi=0, arange=(-0.3, 3.4)):
    for _ in range(n):
        ff = rnd.uniform(*f)
        pt, m = frame_at(at, ff, rnd.uniform(*arange), Rf(ff))
        B.blob(pt, size, m, segs=6, rings=4, mi=mi)


def food_parsnip(tk):
    M, c = tk.mat, C()
    skin = M('food_parsnip_skin', '#EEDDB5', rough=0.6, paint=0.08, scale=14)
    line = M('food_parsnip_line', '#CDB07E', rough=0.7, paint=0.04)
    crown = M('food_parsnip_crown', '#DDC590', rough=0.7, paint=0.06)
    stub = M('food_parsnip_stub', '#ADAE72', rough=0.6, paint=0.06)
    rnd = random.Random(23)
    L = 0.228

    def Rf(f):
        sh = min(1.0, f / 0.06)
        return (0.019 + 0.0095 * math.sin(sh * math.pi / 2)) * (1 - f) ** 1.5 + 0.0007
    ob, at = root('parsnip', L, Rf, skin, c, n=22, k=9, rings=63, seed=4, bend=(0.004, 0.014), lumpy=0.035)
    B = Bits('marks')
    _ring_marks(B, at, Rf, [0.05 + 0.65 * (i + rnd.random() * 0.6) / 14 for i in range(14)], rnd)
    _dashes(B, at, Rf, 16, rnd)
    p, s, n, t = at(1.0)
    B.tube([p, p + t * 0.008 + s * 0.002, p + t * 0.016 + s * 0.001 + n * 0.001], [0.0007, 0.0004, 0.0002], segs=4)
    for f in (0.62, 0.74, 0.83):
        q, s2, n2, t2 = at(f)
        B.tube([q, q + s2 * 0.006 + t2 * 0.004 - n2 * 0.002, q + s2 * 0.011 + t2 * 0.009 - n2 * 0.003], [0.0005, 0.0003, 0.00015], segs=3)
    B.done([line], c)
    # the crown: shoulders round a sunken middle where the leaves were cut off
    p, s, n, t = at(0.0)
    cr = tk.lathe('crown', [(0, -0.0025), (0.006, -0.0012), (0.012, 0.0016), (0.017, 0.0012), (0.0198, -0.0016), (0.0195, -0.004), (0, -0.004)], (0, 0, 0), crown, c, segs=22, resample=0)
    stubs = [tk.lathe('stub', [(0, 0.0045), (0.0019, 0.0044), (0.0022, 0.0), (0.0022, -0.002), (0, -0.002)], (0.0047 * math.cos(TAU * k / 6) * (k > 0), 0.0047 * math.sin(TAU * k / 6) * (k > 0), -0.002),
                       stub, c, segs=7, resample=0) for k in range(6)]
    orient([cr] + stubs, p, -t)
    ground(list(c.objects))


def food_mooli(tk):
    M, c = tk.mat, C()
    white = M('food_mooli_white', '#F6F4EC', rough=0.45, paint=0.05, scale=10)
    green = M('food_mooli_green', '#D7E6B4', rough=0.45, paint=0.05, scale=10)
    green2 = M('food_mooli_green_deep', '#C2D898', rough=0.45, paint=0.05)
    line = M('food_mooli_line', '#DEDACA', rough=0.6)
    stub = M('food_mooli_stub', '#A9C47E', rough=0.5, paint=0.06)
    rnd = random.Random(24)
    L = 0.31

    def Rf(f):
        sh = min(1.0, f / 0.05)
        tip = 1.0 if f < 0.8 else max(0.0, 1 - ((f - 0.8) / 0.2) ** 1.7) ** 0.6
        return (0.018 + 0.0095 * math.sin(sh * math.pi / 2)) * (1 - 0.16 * f) * tip + 0.0006
    ob, at = root('mooli', L, Rf, white, c, n=26, k=8, rings=56, seed=6, bend=(0.003, 0.01), lumpy=0.02)
    paint(ob, [green, green2], lambda q, nn: 1 if q.x < 0.018 + 0.006 * nz(q, 80, 2) else (0 if q.x < 0.06 + 0.012 * nz(q, 60, 1) else None))
    B = Bits('marks')
    _dashes(B, at, Rf, 30, rnd, f=(0.12, 0.85), size=(0.0024, 0.00045, 0.00035), arange=(-0.6, 3.7))
    p, s, n, t = at(1.0)
    B.tube([p - t * 0.002, p + t * 0.012 + s * 0.002, p + t * 0.026 + s * 0.001 + n * 0.0015], [0.0011, 0.0005, 0.0002], segs=4)
    B.done([line], c)
    # the cut leaf stalks at the top
    p, s, n, t = at(0.0)
    P = [tk.lathe('top', [(0, 0.0018), (0.008, 0.0016), (0.014, 0.0005), (0.0185, -0.002), (0, -0.002)], (0, 0, 0), green2, c, segs=20, resample=0)]
    for k in range(7):
        a = TAU * k / 7 + rnd.uniform(-0.2, 0.2)
        rr = 0.0035 + 0.003 * (k % 2)
        bx, by = rr * math.cos(a), rr * math.sin(a)
        P.append(tk.tube_path('stalk', [(bx, by, 0.0), (bx * 1.2, by * 1.2, 0.006), (bx * 1.6 + 0.0005, by * 1.6, 0.012 + 0.003 * (k % 3))], [0.0019, 0.0017, 0.0016], stub, c, segs=6))
    orient(P, p, -t)
    ground(list(c.objects))


def food_cassava(tk):
    M, c = tk.mat, C()
    bark = M('food_cassava_bark', '#7A5236', rough=0.4, paint=0.12, scale=20)
    scuff = M('food_cassava_scuff', '#A27458', rough=0.5, paint=0.08)
    pink = M('food_cassava_inner', '#C8988A', rough=0.6, paint=0.05)
    flesh = M('food_cassava_flesh', '#F4EDD8', rough=0.5, paint=0.04)
    cortex = M('food_cassava_cortex', '#E3C6B2', rough=0.5, paint=0.04)
    wax = M('food_cassava_wax', '#EFE2BE', rough=0.15, paint=0.03)
    rnd = random.Random(25)
    L = 0.29

    def Rf(f):
        body = (0.031 + 0.004 * math.sin(math.pi * min(1.0, f / 0.3))) * (1 - 0.62 * f ** 1.5)
        if f > 0.9:
            body *= max(0.08, (1 - ((f - 0.9) / 0.1) ** 2)) ** 0.5
        return body + 0.0012
    ob, at = root('cassava', L, Rf, bark, c, n=24, k=8, rings=56, seed=8, bend=(0.005, 0.016), lumpy=0.05, lfreq=5)
    bumpy(ob, 0.0011, 1.0, 3, ridged=True, scale=(14, 120, 120))       # the bark's lengthways fissures
    paint(ob, [scuff, pink], lambda q, nn: 1 if nz(q, 70, 5) > 0.42 else (0 if nz(q, 35, 9) > 0.3 else None))
    B = Bits('scars')
    _ring_marks(B, at, Rf, [0.18, 0.37, 0.55, 0.71, 0.84], rnd, tube=0.0008, span=(3.0, 5.6), lift=0.0)
    p, s, n, t = at(1.0)
    B.tube([p - t * 0.003, p + t * 0.01 + n * 0.001, p + t * 0.02 + s * 0.003], [0.002, 0.0011, 0.0005], segs=5)
    B.done([bark], c)
    # the cut end, sealed in wax: white flesh, the pinkish rind round it, a glossy rim and drips
    p, s, n, t = at(0.0)
    R0 = Rf(0.0)
    P = [tk.lathe('flesh', [(0, 0.0008), (R0 * 0.74, 0.0008), (R0 * 0.78, 0.0004), (R0 * 0.78, -0.002), (0, -0.002)], (0, 0, 0), flesh, c, segs=24, resample=0),
         tk.lathe('cortex', [(R0 * 0.76, 0.0007), (R0 * 0.97, 0.0005), (R0 * 0.99, -0.002), (R0 * 0.76, -0.002)], (0, 0, 0), cortex, c, segs=24, resample=0, closed=True),
         tk.lathe('wax_rim', [(R0 * 0.93, 0.0009), (R0 * 1.02, 0.0012), (R0 * 1.06, -0.0006), (R0 * 1.04, -0.004), (R0 * 0.98, -0.0035), (R0 * 0.96, 0.0)], (0, 0, 0), wax, c, segs=24,
                  resample=0, closed=True, pleats=(7, 0.02))]
    for k in range(5):
        a = TAU * k / 5 + rnd.uniform(-0.3, 0.3)
        dl = rnd.uniform(0.006, 0.014)
        P.append(tk.blob('drip', (R0 * 1.02 * math.cos(a), R0 * 1.02 * math.sin(a), -0.003 - dl / 2), (0.0028, 0.0028, dl / 2 + 0.002), wax, c, rz=math.degrees(a), segs=8, rings=6))
    orient(P, p - t * 0.0005, -t)
    ground(list(c.objects))


def food_sweet_potato(tk):
    M, c = tk.mat, C()
    skin = M('food_sweetpotato_skin', '#B65E46', rough=0.55, paint=0.1, scale=12)
    dark = M('food_sweetpotato_eye', '#7E3E32', rough=0.7, paint=0.05)
    rnd = random.Random(26)
    L = 0.172

    def Rf(f):
        return 0.031 * math.sin(math.pi * (0.03 + 0.94 * f)) ** 0.75 * (1 + 0.08 * math.sin(f * 7 + 1)) + 0.0012
    ob, at = root('sweet_potato', L, Rf, skin, c, n=24, k=8, rings=48, seed=11, bend=(0.007, 0.012), lumpy=0.09, lfreq=4)
    bumpy(ob, 0.0007, 1.0, 4, ridged=True, scale=(9, 60, 60))
    B = Bits('marks')
    _dashes(B, at, Rf, 10, rnd, f=(0.12, 0.88), size=(0.0016, 0.0012, 0.0005), arange=(-0.4, 3.5))
    for f, ln in ((0.0, 0.01), (1.0, 0.017)):
        p, s, n, t = at(f)
        sg = -1 if f == 0 else 1
        B.tube([p - t * sg * 0.002, p + t * sg * ln * 0.5 + s * 0.002, p + t * sg * ln - s * 0.001 + n * 0.001], [0.0018, 0.0009, 0.0003], segs=5)
    for _ in range(5):
        f = rnd.uniform(0.2, 0.8)
        a = rnd.uniform(0.2, 2.9)
        pt, m = frame_at(at, f, a, Rf(f))
        out = m.col[2]
        B.tube([pt - out * 0.001, pt + out * 0.004 + m.col[1] * 0.003, pt + out * 0.006 + m.col[1] * 0.008], [0.0005, 0.0003, 0.00012], segs=3)
    B.done([dark], c)
    ground(list(c.objects))


def food_swede(tk):
    M, c = tk.mat, C()
    purple = M('food_swede_purple', '#8E5C88', rough=0.5, paint=0.1, scale=10)
    blend = M('food_swede_blend', '#C49A92', rough=0.5, paint=0.08)
    yellow = M('food_swede_yellow', '#EED58E', rough=0.5, paint=0.08, scale=10)
    scar = M('food_swede_scar', '#7A4E72', rough=0.6, paint=0.05)
    cut = M('food_swede_cut', '#EADCA4', rough=0.6, paint=0.04)
    root_m = M('food_swede_root', '#D8C08A', rough=0.7)
    rnd = random.Random(27)
    prof = [(0, 0.0), (0.006, 0.002), (0.018, 0.009), (0.036, 0.024), (0.052, 0.044), (0.059, 0.064), (0.057, 0.083), (0.049, 0.099), (0.037, 0.11), (0.025, 0.116),
            (0.018, 0.12), (0.0155, 0.127), (0.0145, 0.134), (0.01, 0.137), (0, 0.136)]
    ob = tk.lathe('swede', prof, (0, 0, 0), yellow, c, segs=40, resample=3)
    bumpy(ob, 0.0012, 18, 2)
    paint(ob, [purple, blend, yellow], lambda q, nn: 0 if q.z > 0.072 + 0.009 * nz(q, 40, 1) else (1 if q.z > 0.058 + 0.008 * nz(q, 40, 1) else 2))
    P = [ob]
    for z, r in ((0.112, 0.033), (0.117, 0.024), (0.122, 0.0178), (0.128, 0.0154)):
        P.append(tk.arc('scar', (0, 0, z), r, 0, 360, 0.0009, scar, c, plane='xy', steps=18, segs=4))
    P.append(tk.lathe('cut', [(0, 0.1375), (0.009, 0.1372), (0.0105, 0.1362), (0, 0.1355)], (0, 0, 0), cut, c, segs=14, resample=0))
    P.append(tk.tube_path('taproot', [(0, 0, 0.004), (0.001, 0.0005, -0.006), (0.004, 0.0, -0.012), (0.008, -0.001, -0.016)], [0.0042, 0.0026, 0.0012, 0.0004], yellow, c, segs=7))
    B = Bits('roots')
    for _ in range(6):
        a = rnd.uniform(0, TAU)
        z = rnd.uniform(0.008, 0.03)
        r = 0.02 + (z - 0.008) * 1.2
        p = Vector((r * math.cos(a), r * math.sin(a), z))
        d = Vector((math.cos(a), math.sin(a), -0.6)).normalized()
        B.tube([p, p + d * 0.006, p + d * 0.012 + Vector((0, 0, -0.003))], [0.0006, 0.0004, 0.00015], segs=3)
    P.append(B.done([root_m], c))
    place(P, (0, 0, 0.06), pitch=78, yaw=25, pivot=(0, 0, 0.064), s=0.9)        # lying on its side
    ground(P)


def food_garlic(tk):
    M, c = tk.mat, C()
    skin = M('food_garlic_skin', '#F3ECDE', rough=0.6, paint=0.06, scale=12)
    streak = M('food_garlic_streak', '#DCC2CE', rough=0.6, paint=0.04)
    neck = M('food_garlic_neck', '#E6DAC0', rough=0.7, paint=0.06)
    plate = M('food_garlic_plate', '#CDB994', rough=0.8, paint=0.06)
    rootm = M('food_garlic_root', '#DCCCA8', rough=0.8)
    rnd = random.Random(28)
    prof = [(0, 0.002), (0.009, 0.0008), (0.019, 0.004), (0.027, 0.012), (0.0305, 0.022), (0.029, 0.032), (0.023, 0.041), (0.014, 0.048), (0.0078, 0.053),
            (0.0052, 0.058), (0.0045, 0.062), (0, 0.0625)]
    ob = tk.lathe('bulb', prof, (0, 0, 0), skin, c, segs=60, resample=3)

    def lobe(a):
        return abs(math.cos(5 * a + 0.35 * math.sin(3 * a) + 0.2)) ** 0.6

    def env(z):
        return math.sin(math.pi * min(1.0, max(0.0, (z - 0.003) / 0.05))) ** 0.7
    rmap(ob, lambda a, z, r: r * (1 + 0.075 * env(z) * (lobe(a) - 0.62)))       # the cloves showing through the skin
    bumpy(ob, 0.0003, 160, 3)
    paint(ob, [streak], lambda q, nn: 0 if lobe(math.atan2(q.y, q.x)) < 0.3 and 0.007 < q.z < 0.046 and nz(q, 90, 4) > -0.25 else None)
    P = [ob, tk.lathe('neck', [(0, 0.0705), (0.0033, 0.0703), (0.0037, 0.0685), (0.0046, 0.062), (0.0052, 0.056), (0, 0.056)], (0, 0, 0), neck, c, segs=12, resample=0, pleats=(6, 0.08)),
         tk.lathe('plate', [(0, 0.0003), (0.008, 0.0003), (0.0095, 0.0018), (0, 0.003)], (0, 0, 0), plate, c, segs=14, resample=0)]
    B = Bits('roots')
    for k in range(26):
        a = rnd.uniform(0, TAU)
        rr = rnd.uniform(0.002, 0.0075)
        p = Vector((rr * math.cos(a), rr * math.sin(a), 0.0008))
        d = Vector((math.cos(a) * rnd.uniform(0.5, 1.2), math.sin(a) * rnd.uniform(0.5, 1.2), -0.25))
        q1 = p + d * 0.004
        q2 = q1 + Vector((-math.sin(a), math.cos(a), 0)) * rnd.uniform(-0.003, 0.003) + d * 0.004
        B.tube([p, q1, q2], [0.0005, 0.00035, 0.0002], segs=3)
    P.append(B.done([rootm], c))
    # a flake of the papery skin coming away near the foot
    al = math.radians(-55)
    fl = leaf('flake', skin, c, 0.024, 0.01, nu=5, nv=4, t=0.0004, cup=0.002, arch=(38, 75), seed=3)
    place(fl, (0.0202 * math.cos(al), 0.0202 * math.sin(al), 0.004), yaw=math.degrees(al) - 90)
    ground(list(c.objects))


def food_ginger(tk):
    M, c = tk.mat, C()
    skin = M('food_ginger_skin', '#D7B27A', rough=0.6, paint=0.12, scale=18)
    ring = M('food_ginger_ring', '#AB8650', rough=0.7, paint=0.05)
    cut = M('food_ginger_cut', '#EFDA9A', rough=0.5, paint=0.05)
    bud = M('food_ginger_bud', '#E6AC96', rough=0.5, paint=0.05)
    rnd = random.Random(29)
    parts = [((-0.062, 0.0), 0, 0.09, 0.0145, None), ((-0.036, 0.009), 52, 0.042, 0.012, 'bud'), ((-0.006, -0.007), -48, 0.04, 0.0115, 'bud'),
             ((0.016, 0.006), 38, 0.042, 0.011, 'cut'), ((-0.05, -0.006), -128, 0.03, 0.0118, None), ((0.022, -0.004), -14, 0.04, 0.0112, None)]
    B = Bits('rings')
    for i, ((x, y), ang, Ln, r, end) in enumerate(parts):
        a = math.radians(ang)
        d = Vector((math.cos(a), math.sin(a), 0))
        side = Vector((-math.sin(a), math.cos(a), 0))
        p0 = Vector((x, y, r))
        bend = rnd.uniform(-0.004, 0.004)
        path = [tuple(p0), tuple(p0 + d * Ln * 0.5 + side * bend + Vector((0, 0, 0.001))), tuple(p0 + d * Ln + side * bend * 0.5)]
        off = Vector((i * 3.1, i * 1.7, 0))

        def prof(f, end=end):
            g = min(0.0, 2 * f - 1) if end == 'cut' else 2 * f - 1
            return (1 - abs(g) ** 4) ** 0.35 + 0.05

        def rf(f, a_, r=r, prof=prof, off=off):
            return r * prof(f) * (1 - 0.08 * math.sin(a_) ** 2) * (1 + 0.07 * noise.noise(Vector((f * 5, math.cos(a_), math.sin(a_))) + off))
        ob, at = sweep2('ginger', path, rsec(18, rf), skin, c, resample=8)
        _ring_marks(B, at, lambda f, r=r, prof=prof: r * prof(f) * 0.93, [0.3, 0.62], rnd, tube=0.0006, span=(2.6, 4.2), lift=0.0)
        if end == 'bud':
            q, s, n, t = at(0.98)
            tk.blob('bud', tuple(q + t * 0.002 + n * 0.001), (0.004, 0.0035, 0.0035), bud, c, rz=ang, segs=10, rings=7)
        elif end == 'cut':
            q, s, n, t = at(1.0)
            orient(tk.lathe('cut', [(0, 0.0003), (r * 0.86, 0.0003), (r * 0.9, 0.0), (r * 0.9, -0.002), (0, -0.002)], (0, 0, 0), cut, c, segs=18, resample=0), q, t)
    B.done([ring], c)
    ground(list(c.objects))


# ============================================================================================== long fruit and pods

def food_chilli(tk):
    M, c = tk.mat, C()
    red = M('food_chilli_red', '#D73E30', rough=0.22, paint=0.07, scale=10)
    green = M('food_chilli_calyx', '#5F8E3F', rough=0.5, paint=0.06)
    stem = M('food_chilli_stem', '#6E8E44', rough=0.55, paint=0.05)
    L = 0.083

    def Rf(f):
        sh = 0.0056 + 0.0021 * math.sin(math.pi / 2 * min(1.0, f / 0.08))
        return sh * (1 - f) ** 0.85 * (1 + 0.08 * math.exp(-((f - 0.2) / 0.1) ** 2)) + 0.0003
    path = [(0, 0, Rf(0)), (0.025, 0.003, Rf(0.3)), (0.05, 0.002, Rf(0.6)), (0.07, -0.006, Rf(0.84)), (L, -0.015, Rf(1.0) + 0.0012)]
    ob, at = sweep2('chilli', path, rsec(16, lambda f, a: Rf(f) * (1 + 0.05 * math.cos(3 * a + 0.4)) * (1 - 0.08 * math.sin(a) ** 2)), red, c, resample=8)
    p, s, n, t = at(0.0)
    cal = tk.lathe('calyx', [(0, 0.0018), (0.0034, 0.0015), (0.0062, 0.0002), (0.0074, -0.0024), (0.0071, -0.0036), (0.0064, -0.0026), (0.0054, -0.0004), (0.003, 0.0007), (0, 0.0009)],
                   (0, 0, 0), green, c, segs=15, resample=0, pleats=(5, 0.14))
    orient(cal, p + t * 0.0018, -t)
    tk.tube_path('stem', [tuple(p - t * 0.0005), tuple(p - t * 0.007 + n * 0.001), tuple(p - t * 0.013 + n * 0.0035 + s * 0.002), tuple(p - t * 0.017 + n * 0.0065 + s * 0.005)],
                 [0.0017, 0.0015, 0.0014, 0.0015], stem, c, segs=8)
    ground(list(c.objects))


def food_cucumber(tk):
    M, c = tk.mat, C()
    dark = M('food_cucumber_skin', '#477E3F', rough=0.35, paint=0.08, scale=10)
    stripe = M('food_cucumber_stripe', '#6E9E58', rough=0.35, paint=0.06)
    dot = M('food_cucumber_dot', '#9DC27C', rough=0.4)
    stalk = M('food_cucumber_stalk', '#8C9C5A', rough=0.6, paint=0.05)
    scar = M('food_cucumber_scar', '#A89A5E', rough=0.7)
    rnd = random.Random(30)
    L = 0.29

    def Rf(f):
        e = min(f, 1 - f)
        cap = math.sqrt(max(0.0, 1 - (1 - min(1.0, e / 0.08)) ** 2))
        return (0.0212 + 0.0036 * f) * cap + 0.0009
    ob, at = root('cucumber', L, Rf, dark, c, n=28, k=8, rings=48, seed=13, bend=(0.002, 0.006), lumpy=0.015,
                  rf=lambda f, a: Rf(f) * (1 + 0.022 * math.cos(8 * a)) * (1 + 0.012 * noise.noise(Vector((f * 8, math.cos(a), math.sin(a))))))

    def fn(q, nn):
        f = q.x / L
        p, s, n, t = at(f)
        a = math.atan2((q - p).dot(n), (q - p).dot(s))
        return 0 if math.cos(8 * a) > 0.86 - 0.5 * max(0.0, f - 0.45) + 0.15 * nz(q, 60, 3) else None
    paint(ob, [stripe], fn)
    B = Bits('dots')
    _dashes(B, at, Rf, 46, rnd, f=(0.06, 0.94), size=(0.0011, 0.0011, 0.0006), arange=(-0.4, 3.5))
    B.done([dot], c)
    p, s, n, t = at(0.0)
    tk.tube_path('stalk', [tuple(p + t * 0.002), tuple(p - t * 0.004), tuple(p - t * 0.009 + n * 0.001)], [0.0034, 0.0029, 0.0027], stalk, c, segs=8)
    p, s, n, t = at(1.0)
    orient(tk.lathe('scar', [(0, 0.0008), (0.0026, 0.0007), (0.0032, 0.0), (0, -0.001)], (0, 0, 0), scar, c, segs=10, resample=0), p - t * 0.0004, t)
    ground(list(c.objects))


def food_courgette(tk):
    M, c = tk.mat, C()
    dark = M('food_courgette_skin', '#4A7A3E', rough=0.35, paint=0.08, scale=10)
    speck = M('food_courgette_speck', '#88AA68', rough=0.4, paint=0.05)
    stalk = M('food_courgette_stalk', '#8BA162', rough=0.6, paint=0.06)
    scar = M('food_courgette_scar', '#BFB070', rough=0.7)
    L = 0.185

    def Rf(f):
        tip = math.sqrt(max(0.0, 1 - (1 - min(1.0, (1 - f) / 0.09)) ** 2))
        return (0.0135 + 0.0055 * min(1.0, f / 0.35) ** 0.7) * tip + 0.0008
    ob, at = root('courgette', L, Rf, dark, c, n=25, k=8, rings=48, seed=14, bend=(0.002, 0.008), lumpy=0.015,
                  rf=lambda f, a: Rf(f) * (1 + 0.035 * math.cos(5 * a)) * (1 + 0.01 * noise.noise(Vector((f * 8, math.cos(a), math.sin(a))))))
    paint(ob, [speck], lambda q, nn: 0 if nz(q, 180, 4) > 0.33 or (nz(q, 40, 7) > 0.38 and nz(q, 240, 2) > 0.1) else None)
    p, s, n, t = at(0.0)
    st = tk.lathe('stalk', [(0, -0.002), (0.0092, -0.002), (0.0078, 0.002), (0.0056, 0.006), (0.005, 0.016), (0.0056, 0.0185), (0, 0.0185)], (0, 0, 0), stalk, c, segs=15, resample=0, pleats=(5, 0.15))
    orient(st, p, -t)
    p, s, n, t = at(1.0)
    orient(tk.lathe('scar', [(0, 0.0008), (0.003, 0.0007), (0.0038, 0.0), (0, -0.001)], (0, 0, 0), scar, c, segs=10, resample=0), p - t * 0.0004, t)
    ground(list(c.objects))


def food_aubergine(tk):
    M, c = tk.mat, C()
    purple = M('food_aubergine_skin', '#56325F', rough=0.15, paint=0.07, scale=8)
    calyx = M('food_aubergine_calyx', '#6A8C4C', rough=0.55, paint=0.08, scale=14)
    stem = M('food_aubergine_stem', '#7A8C52', rough=0.6, paint=0.06)
    cut = M('food_aubergine_cut', '#CACA9C', rough=0.6)
    rnd = random.Random(31)
    L = 0.168

    def Rf(f):
        if f < 0.7:
            return 0.016 + 0.024 * math.sin(math.pi / 2 * f / 0.7) ** 1.3
        return 0.04 * math.sqrt(max(0.0, 1 - ((f - 0.7) / 0.3) ** 2)) + 0.0006
    ob, at = root('aubergine', L, Rf, purple, c, n=30, k=9, rings=54, seed=15, bend=(0.003, 0.012), lumpy=0.02)
    # the calyx: a green cap with five pointed sepals clinging to the shoulder, and a thick stem
    for k in range(5):
        lf = leaf('sepal', calyx, c, rnd.uniform(0.034, 0.042), 0.0125, shape=lambda u: 0.1 + 0.9 * (1 - u) ** 0.85, nu=6, nv=4, t=0.0014, arch=(0, 8), cup=-0.001, seed=k)
        wrap_cyl(lf, lambda X: Rf(min(1.0, X / L)) * 1.02 + 0.0006, phi=72 * k + rnd.uniform(-8, 8), x0=0.0, dirn=1, axis=lambda X: tuple(at(min(1.0, X / L))[0])[1:3])
    p, s, n, t = at(0.0)
    orient(tk.lathe('cap', [(0, 0.0045), (0.007, 0.0038), (0.012, 0.0018), (0.0166, -0.0015), (0.0164, -0.004), (0, -0.004)], (0, 0, 0), calyx, c, segs=20, resample=0, pleats=(5, 0.06)), p, -t)
    st = tk.tube_path('stem', [tuple(p - t * 0.002), tuple(p - t * 0.013 + n * 0.001), tuple(p - t * 0.024 + n * 0.004), tuple(p - t * 0.031 + n * 0.008)], [0.0048, 0.0043, 0.0041, 0.0042], stem, c, segs=10)
    q = p - t * 0.031 + n * 0.008
    d = (-t * 0.007 + n * 0.004).normalized()
    orient(tk.lathe('stem_cut', [(0, 0.0004), (0.0037, 0.0004), (0.0037, -0.0004), (0, -0.0004)], (0, 0, 0), cut, c, segs=10, resample=0), q + d * 0.0002, d)
    ground(list(c.objects))


def food_plantain(tk):
    M, c = tk.mat, C()
    yellow = M('food_plantain_yellow', '#E3C25A', rough=0.45, paint=0.08, scale=10)
    black = M('food_plantain_patch', '#4C3C2E', rough=0.55, paint=0.06)
    brown = M('food_plantain_brown', '#8E6C40', rough=0.5, paint=0.06)
    stalk = M('food_plantain_stalk', '#6B5A3A', rough=0.7, paint=0.06)
    end = M('food_plantain_tip', '#3E3228', rough=0.7)
    cutm = M('food_plantain_cut', '#C4AE7A', rough=0.6)
    Ra, span = 0.2, math.radians(70)

    def Rf(f):
        if f < 0.12:
            r = 0.009 + 0.0115 * math.sin(math.pi / 2 * f / 0.12)
        else:
            r = 0.0205 + 0.001 * math.sin(math.pi * f)
        if f > 0.86:
            r = r * math.sqrt(max(0.0, 1 - ((f - 0.86) / 0.14) ** 2)) * 0.8 + 0.2 * r
        return r
    path = []
    for i in range(9):
        f = i / 8
        a = -span / 2 + span * f
        path.append((Ra * math.sin(a), Ra * (1 - math.cos(a)), Rf(f) * 0.92))
    seg = TAU / 5
    a0 = -math.pi / 2 - seg / 2

    def rf(f, a):
        u = ((a - a0) % seg) - seg / 2
        return Rf(f) * (math.cos(seg / 2) / math.cos(u)) ** 0.45
    ob, at = sweep2('plantain', path, rsec(30, rf), yellow, c, resample=7)

    def fn(q, nn):
        k = nz(q, 45, 2) + 0.25 * nz(q, 150, 5)
        if k > 0.3:
            return 0
        return 1 if k > 0.2 else None
    paint(ob, [black, brown], fn)
    p, s, n, t = at(0.0)
    tk.tube_path('stalk', [tuple(p + t * 0.004), tuple(p - t * 0.012), tuple(p - t * 0.026 + n * 0.003), tuple(p - t * 0.034 + n * 0.008 - s * 0.002)], [0.0072, 0.0064, 0.006, 0.0062], stalk, c, segs=5)
    q = p - t * 0.034 + n * 0.008 - s * 0.002
    d = (-t * 0.008 + n * 0.005 - s * 0.002).normalized()
    orient(tk.lathe('stalk_cut', [(0, 0.0004), (0.0048, 0.0004), (0.0048, -0.0006), (0, -0.0006)], (0, 0, 0), cutm, c, segs=10, resample=0), q, d)
    p, s, n, t = at(1.0)
    tk.blob('tip', tuple(p + t * 0.001), (0.0052, 0.0052, 0.0052), end, c, segs=10, rings=7)
    ground(list(c.objects))


# ============================================================================================== round fruit

def _on_skin(ob, centre, d, lift=0.0002):
    """The point of a body's skin furthest out in direction d from `centre`, and the skin's normal there."""
    me = ob.data
    me.update()
    Cn, D = Vector(centre), Vector(d).normalized()
    best = max(me.vertices, key=lambda v: (v.co - Cn).normalized().dot(D) if (v.co - Cn).length > 1e-9 else -2)
    nrm = best.normal.copy()
    if nrm.dot(best.co - Cn) < 0:
        nrm = -nrm
    return best.co + nrm * lift, nrm


def food_mango(tk):
    M, c = tk.mat, C()
    mats = [M('food_mango_red', '#D95C44', rough=0.35, paint=0.08, scale=8), M('food_mango_orange', '#ECA243', rough=0.35, paint=0.08, scale=8),
            M('food_mango_yellow', '#E6C65A', rough=0.35, paint=0.08, scale=8), M('food_mango_green', '#88AE50', rough=0.35, paint=0.08, scale=8)]
    stem = M('food_mango_stem', '#6E5A3A', rough=0.7)
    paper = M('paper_sticker_white', '#FBF8EE', rough=0.5, paint=0.02)
    ink = M('paper_sticker_red', '#D2524A', rough=0.5)
    ob, at = lump('mango', (0.064, 0.044, 0.035), mats[1], c, seed=3, bump=0.03, freq=1.5, flat=0.06, segs=44, rings=28)
    zc = 0.035 * 0.94
    _map(ob, lambda p: (p.x * (1 + 0.06 * (p.y / 0.044)), p.y - 0.011 * (1 - (p.x / 0.064) ** 2) + 0.004 * max(0.0, p.x / 0.064) ** 3,
                        zc + (p.z - zc) * (1 - 0.18 * max(0.0, p.x / 0.064) ** 2)))

    def fn(q, nn):
        t = (q.x + 0.064) / 0.128
        sc = 0.95 * (1 - t) + 0.55 * q.z / 0.07 + 0.35 * nz(q, 22, 4)
        return 0 if sc > 1.0 else (1 if sc > 0.72 else (2 if sc > 0.48 else 3))
    paint(ob, mats, fn)
    p, nrm = _on_skin(ob, (0, -0.004, zc), (-1, 0, 0.12), lift=-0.0015)
    tk.tube_path('stem', [tuple(p), tuple(p + Vector((-0.004, 0, 0.0015))), tuple(p + Vector((-0.007, 0.0005, 0.004)))], [0.0024, 0.0021, 0.002], stem, c, segs=7)
    p, nrm = _on_skin(ob, (0.004, -0.012, zc), (0.05, -0.35, 1.0))
    sticker(c, p, nrm, (paper, ink), r=0.009, curve=0.06, spin=-20)
    ground(list(c.objects))


def food_papaya(tk):
    M, c = tk.mat, C()
    green = M('food_papaya_green', '#88AC4E', rough=0.35, paint=0.08, scale=8)
    yellow = M('food_papaya_yellow', '#E6C452', rough=0.35, paint=0.08, scale=8)
    orange = M('food_papaya_orange', '#EEAA4A', rough=0.35, paint=0.08, scale=8)
    stem = M('food_papaya_stem', '#7A8A4A', rough=0.6, paint=0.05)
    scar = M('food_papaya_scar', '#6A5A3A', rough=0.7)
    paper = M('paper_sticker_white', '#FBF8EE', rough=0.5, paint=0.02)
    ink = M('paper_sticker_green', '#4E9A62', rough=0.5)
    L = 0.19

    def Rf(f):
        base = 0.021 + 0.023 * math.sin(math.pi / 2 * min(1.0, f / 0.7)) ** 0.9
        if f > 0.8:
            base = base * math.sqrt(max(0.0, 1 - ((f - 0.8) / 0.2) ** 2)) + 0.0012
        if f < 0.04:
            base *= 0.75 + 0.25 * math.sin(math.pi / 2 * f / 0.04)
        return base
    ob, at = root('papaya', L, Rf, green, c, n=30, k=8, rings=48, seed=17, bend=(0.002, 0.008), lumpy=0.02,
                  rf=lambda f, a: Rf(f) * (1 + 0.05 * math.cos(5 * a) * max(0.0, 1 - f / 0.55)))

    def fn(q, nn):
        f = q.x / L
        sc = f * 0.95 + 0.45 * nz(q, 16, 3) + 0.2 * nz(Vector((q.x * 0.3, q.y * 3, q.z * 3)), 30, 6)
        return 2 if sc > 0.95 else (1 if sc > 0.55 else None)
    paint(ob, [green, yellow, orange], fn)
    p, s, n, t = at(0.0)
    tk.tube_path('stem', [tuple(p + t * 0.002), tuple(p - t * 0.006), tuple(p - t * 0.011 + n * 0.001)], [0.0045, 0.004, 0.0038], stem, c, segs=8)
    p, s, n, t = at(1.0)
    orient(tk.lathe('scar', [(0, 0.0008), (0.0028, 0.0007), (0.0034, 0.0), (0, -0.001)], (0, 0, 0), scar, c, segs=10, resample=0), p - t * 0.0004, t)
    pt, m = frame_at(at, 0.62, 1.75, Rf(0.62), lift=0.0006)
    sticker(c, pt, m.col[2], (paper, ink), r=0.009, curve=0.04, spin=10)
    ground(list(c.objects))


def food_passion_fruit(tk):
    M, c = tk.mat, C()
    purple = M('food_passion_skin', '#5E3058', rough=0.45, paint=0.1, scale=12)
    speck = M('food_passion_speck', '#B89AB2', rough=0.5)
    stem = M('food_passion_stem', '#7E8C4A', rough=0.6, paint=0.06)
    bract = M('food_passion_bract', '#8E9A56', rough=0.6, paint=0.06)
    rnd = random.Random(32)
    ob, at = lump('passion', (0.031, 0.028, 0.028), purple, c, seed=5, bump=0.04, freq=1.6, flat=0.05, segs=52, rings=34)
    bumpy(ob, 0.0012, 60, 4, ridged=True)
    bumpy(ob, 0.0004, 150, 9, ridged=True)
    paint(ob, [speck], lambda q, nn: 0 if rnd.random() < 0.05 else None)
    zc = 0.028 * 0.95
    p0, nrm = _on_skin(ob, (0, 0, zc), (1, 0, 0), lift=-0.001)
    P = [tk.tube_path('stem', [tuple(p0), tuple(p0 + Vector((0.004, 0.0, 0.0008))), tuple(p0 + Vector((0.007, 0.001, 0.003))), tuple(p0 + Vector((0.009, 0.0015, 0.006)))],
                      [0.0018, 0.0016, 0.0015, 0.0015], stem, c, segs=7)]
    for k in range(3):
        lf = leaf('bract', bract, c, 0.008, 0.0036, nu=4, nv=2, t=0.0005, arch=(30, -10), seed=k)
        _leaf_to(lf, p0 + Vector((0.0025, 0, 0)), (0.6, math.cos(TAU * k / 3 + 0.5), math.sin(TAU * k / 3 + 0.5)))
    ground(list(c.objects))


def food_pineapple(tk):
    M, c = tk.mat, C()
    gold = M('food_pineapple_eye', '#E8B852', rough=0.5, paint=0.1, scale=20)
    groove = M('food_pineapple_groove', '#9E8A48', rough=0.6, paint=0.08)
    tip = M('food_pineapple_bract', '#6E5A34', rough=0.7)
    leafm = M('food_pineapple_leaf', '#5E8E5E', rough=0.45, paint=0.08, scale=8)
    under = M('food_pineapple_leaf_under', '#86A87A', rough=0.5, paint=0.05)
    base = M('food_pineapple_base', '#8A7440', rough=0.7)
    rnd = random.Random(33)
    H = 0.2
    prof = [(0, 0.0), (0.03, 0.0), (0.048, 0.01), (0.058, 0.035), (0.062, 0.07), (0.061, 0.11), (0.056, 0.145), (0.046, 0.175), (0.032, 0.193), (0.018, 0.2), (0, 0.2)]
    ob = tk.lathe('pineapple', prof, (0, 0, 0), gold, c, segs=60, resample=3)

    def rad(z):
        for (r0, z0), (r1, z1) in zip(prof[:-1], prof[1:]):
            if z0 <= z <= z1 and z1 > z0:
                return r0 + (r1 - r0) * (z - z0) / (z1 - z0)
        return 0.03
    n = 112
    eyes = []
    for k in range(n):
        z = 0.012 + (0.188 - 0.012) * (k + 0.5) / n
        eyes.append((math.radians(k * 137.508) % TAU, z))
    re = 0.0135

    def nearest(x, y, z):
        a = math.atan2(y, x) % TAU
        r = max(rad(z), 0.01)
        best, bd = None, 9.0
        for (ea, ez) in eyes:
            if abs(ez - z) > 0.03:
                continue
            da = (a - ea + math.pi) % TAU - math.pi
            d = math.hypot(da * r, (z - ez) * 1.15)
            if d < bd:
                bd, best = d, (da * r, z - ez)
        return bd, best
    for v in ob.data.vertices:
        x, y, z = v.co
        r = math.hypot(x, y)
        if r < 1e-6 or z < 0.006 or z > 0.196:
            continue
        d, _ = nearest(x, y, z)
        h = 0.0042 * max(0.0, 1 - (d / re) ** 2) ** 0.7
        k = (r + h) / r
        v.co.x, v.co.y = x * k, y * k
    ob.data.update()

    def fn(q, nn):
        if q.z < 0.006 or q.z > 0.196:
            return 1
        d, off = nearest(q.x, q.y, q.z)
        if off and -0.75 * re < off[1] < -0.35 * re and abs(off[0]) < 0.2 * re:
            return 2
        return 0 if d < 0.55 * re else 1
    paint(ob, [gold, groove, tip], fn)
    tk.lathe('base', [(0, -0.0002), (0.012, -0.0002), (0.014, 0.0015), (0, 0.002)], (0, 0, 0), base, c, segs=14, resample=0)
    # the crown: stiff channelled leaves in a spiral, upright in the middle and spreading outside
    lshape = lambda u: 0.12 + 0.88 * (1 - u) ** 0.75 * min(1.0, 0.6 + u * 4)
    for k in range(34):
        g = k / 33
        phi = k * 137.508
        Ln = 0.055 + 0.075 * math.sin(math.pi * (0.15 + 0.7 * g)) * rnd.uniform(0.85, 1.05)
        elev = 82 - 52 * g
        lf = leaf('crown', leafm, c, Ln, 0.0085 + 0.004 * g, shape=lshape, nu=6, nv=2, t=0.0013, fold=0.0028, arch=(0, -18 - 22 * g), under=under, seed=k)
        place(lf, (0.004 * (1 + 2 * g) * math.cos(math.radians(phi)), 0.004 * (1 + 2 * g) * math.sin(math.radians(phi)), H - 0.006), yaw=phi - 90, pitch=elev)
    ground(list(c.objects))


def food_pear(tk):
    M, c = tk.mat, C()
    skin = M('food_pear_skin', '#C9C462', rough=0.45, paint=0.09, scale=10)
    russet = M('food_pear_russet', '#B4965A', rough=0.65, paint=0.08)
    speck = M('food_pear_speck', '#9E8E52', rough=0.6)
    stalk = M('food_pear_stalk', '#6E5236', rough=0.7, paint=0.05)
    calyx = M('food_pear_calyx', '#5E4C32', rough=0.8)
    paper = M('paper_sticker_white', '#FBF8EE', rough=0.5, paint=0.02)
    ink = M('paper_sticker_blue', '#4A78B8', rough=0.5)
    rnd = random.Random(34)
    prof = [(0, 0.004), (0.01, 0.001), (0.022, 0.003), (0.032, 0.012), (0.0365, 0.026), (0.034, 0.042), (0.027, 0.056), (0.021, 0.068), (0.0175, 0.08), (0.0135, 0.091),
            (0.0085, 0.098), (0.004, 0.1), (0, 0.099)]
    ob = tk.lathe('pear', prof, (0, 0, 0), skin, c, segs=44, resample=3)
    lean = lambda z: 0.012 * max(0.0, (z - 0.04) / 0.06) ** 1.6
    _map(ob, lambda p: (p.x + lean(p.z), p.y, p.z))
    bumpy(ob, 0.0007, 20, 3)
    paint(ob, [russet, speck], lambda q, nn: 0 if q.z > 0.088 + 0.004 * nz(q, 50, 2) or nz(q, 26, 5) > 0.42 else (1 if rnd.random() < 0.035 else None))
    top = Vector((lean(0.099), 0, 0.099))
    tk.tube_path('stalk', [tuple(top - Vector((0, 0, 0.003))), tuple(top + Vector((0.0015, 0, 0.006))), tuple(top + Vector((0.004, 0.001, 0.011))), tuple(top + Vector((0.008, 0.002, 0.015)))],
                 [0.0019, 0.0016, 0.0014, 0.0014], stalk, c, segs=7)
    tk.lathe('calyx', [(0, 0.0045), (0.003, 0.0042), (0.0036, 0.0032), (0, 0.003)], (0, 0, 0), calyx, c, segs=10, resample=0, pleats=(5, 0.3))
    p, nrm = _on_skin(ob, (0, 0, 0.03), (0, -1, 0.05))
    sticker(c, p, nrm, (paper, ink), r=0.0085, curve=0.036, spin=0)
    ground(list(c.objects))


def food_persimmon(tk):
    M, c = tk.mat, C()
    skin = M('food_persimmon_skin', '#EE8A36', rough=0.25, paint=0.07, scale=10)
    sepal = M('food_persimmon_calyx', '#7A8A4A', rough=0.6, paint=0.08, scale=20)
    dry = M('food_persimmon_calyx_dry', '#9E8E5C', rough=0.7, paint=0.06)
    stalk = M('food_persimmon_stalk', '#6A5A3A', rough=0.7)
    paper = M('paper_sticker_white', '#FBF8EE', rough=0.5, paint=0.02)
    ink = M('paper_sticker_red', '#D2524A', rough=0.5)
    prof = [(0, 0.002), (0.012, 0.0), (0.026, 0.004), (0.035, 0.014), (0.0385, 0.027), (0.0365, 0.038), (0.029, 0.0462), (0.018, 0.049), (0.009, 0.0478), (0, 0.0468)]
    ob = tk.lathe('persimmon', prof, (0, 0, 0), skin, c, segs=48, resample=3, pleats=(4, 0.03))
    bumpy(ob, 0.0004, 30, 2)
    rnd = random.Random(35)
    for k in range(4):
        lf = leaf('sepal', sepal, c, 0.019, 0.0095, shape=lambda u: (0.55 + 0.45 * math.sin(math.pi * u)) * (1 - u ** 3) ** 0.5 + 0.08, nu=6, nv=5, t=0.0009,
                  cup=0.0016, arch=(6, -6), ruffle=0.0008, rfreq=2, crinkle=0.0004, cfreq=200, mats=[sepal, dry], mfun=lambda u, v, top: 1 if u > 0.82 or abs(v) > 0.7 else 0, seed=k)
        place(lf, (0, 0, 0.0497), yaw=90 * k + 45 + rnd.uniform(-8, 8))
    P = [tk.lathe('disc', [(0, 0.0516), (0.0062, 0.0511), (0.0072, 0.0499), (0, 0.0486)], (0, 0, 0), sepal, c, segs=14, resample=0),
         tk.lathe('stalk', [(0, 0.0558), (0.0021, 0.0557), (0.0024, 0.0538), (0.0026, 0.05), (0, 0.05)], (0, 0, 0), stalk, c, segs=8, resample=0)]
    p, nrm = _on_skin(ob, (0, 0, 0.026), (0, -1, 0.05))
    sticker(c, p, nrm, (paper, ink), r=0.0085, curve=0.038, spin=0)
    ground(list(c.objects))


def _moonring(c, cap, ring, gill, stem, s=1.0, seed=0, lean=0.0):
    """One moonring: a tall bell of a cap, darker at the crown, with raised rings round it, over a slim waisted stem."""
    rnd = random.Random(seed)
    H = 0.1 * s
    P = [tk_.lathe('stem', [(0, 0), (0.0125 * s, 0), (0.0155 * s, 0.004 * s), (0.0125 * s, 0.014 * s), (0.0088 * s, 0.032 * s), (0.0078 * s, 0.052 * s), (0.009 * s, 0.066 * s), (0, 0.068 * s)],
                   (0, 0, 0), stem, c, segs=28, pleats=(9, 0.05), resample=2),
         tk_.lathe('frill', [(0.0082 * s, 0.047 * s), (0.0145 * s, 0.0435 * s), (0.0185 * s, 0.0385 * s), (0.0178 * s, 0.0378 * s), (0.013 * s, 0.0425 * s), (0.0082 * s, 0.0455 * s)],
                   (0, 0, 0), stem, c, segs=40, pleats=(13, 0.09), resample=2),
         tk_.lathe('gills', [(0.0085 * s, 0.067 * s), (0.02 * s, 0.0615 * s), (0.033 * s, 0.0525 * s), (0.0368 * s, 0.0478 * s)], (0, 0, 0), gill, c, segs=96, pleats=(32, 0.035), resample=2)]
    prof = [(0.0368 * s, 0.0476 * s), (0.0392 * s, 0.0462 * s), (0.0402 * s, 0.0482 * s), (0.0388 * s, 0.056 * s), (0.0352 * s, 0.0665 * s), (0.0305 * s, 0.0775 * s),
            (0.0245 * s, 0.0885 * s), (0.0165 * s, 0.0985 * s), (0.0075 * s, 0.1052 * s), (0, 0.1068 * s)]
    dome = tk_.lathe('cap', prof, (0, 0, 0), cap, c, segs=64, resample=4)
    P.append(dome)
    def r_at(z):
        for (r0, z0), (r1, z1) in zip(prof[2:], prof[3:]):
            if z0 <= z <= z1:
                return r0 + (r1 - r0) * (z - z0) / (z1 - z0)
        return 0
    for z, w in ((0.0545, 0.0013), (0.0685, 0.0011), (0.081, 0.00095), (0.0925, 0.0008)):
        z *= s
        r = r_at(z)
        wob = [rnd.uniform(0, TAU) for _ in range(2)]
        path = [(math.cos(a) * r * 1.004, math.sin(a) * r * 1.004, z + 0.0011 * s * math.sin(3 * a + wob[0]) + 0.0006 * s * math.sin(7 * a + wob[1])) for a in [TAU * i / 56 for i in range(57)]]
        P.append(tk_.tube_path('ring', path, [w * s] * len(path), ring, c, segs=8))
    return P


def food_moonring(tk):
    global tk_
    tk_ = tk
    M, c = tk.mat, C()
    cap = M('food_moonring_cap', '#3FA79B', rough=0.32, paint=0.16, scale=9)
    capb = M('food_moonring_cap_small', '#8E79C6', rough=0.34, paint=0.14, scale=12)
    ring = M('food_moonring_ring', '#F3DE9B', rough=0.45, paint=0.04)
    gill = M('food_moonring_gill', '#FFD56A', rough=0.5, paint=0.05)
    stem = M('food_moonring_stem', '#EDE6F2', rough=0.6, paint=0.07, scale=16)
    _moonring(c, cap, ring, gill, stem, 1.0, 1)
    b = _moonring(c, capb, ring, gill, stem, 0.56, 2)
    place(b, (0.034, 0.013, 0), pitch=13, yaw=24, pivot=(0, 0, 0))
    d = _moonring(c, capb, ring, gill, stem, 0.38, 3)
    place(d, (-0.024, -0.026, 0), pitch=-15, yaw=70, pivot=(0, 0, 0))
    ground(list(c.objects))
