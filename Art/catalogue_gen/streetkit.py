"""The street's furniture: three kinds of street lamp, the drain in the gutter, a length of hedge, a length of picket
fence with its post and its gate under a rose arch, an American postbox, three trees, two bushes, a flower bed and a
bench. Everything is at its real size in metres, standing on z = 0 with its foot at the origin: x across, front
towards -y (a "front" mark says so to the game), z up. An item script is three lines:

    import cat_kit as K, streetkit
    tk = K.start('street_postbox'); streetkit.street_postbox(tk); K.finish()
"""
import bpy, bmesh, math, random
from mathutils import Vector, noise
import cat_kit as K
import tk as _tk

tk = _tk


def _c():
    return tk.col('item')


def _mesh(name, bm, mats, c, angle=40):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    c.objects.link(ob)
    for m in (mats if isinstance(mats, (list, tuple)) else [mats]):
        me.materials.append(m)
    if angle:
        tk.autosmooth(ob, angle)
    return ob


def prism(name, poly, y0, y1, mat, c, axis='y'):
    """A flat outline (points across and up) pushed through from y0 to y1 (axis 'x': the outline is in y and z)."""
    bm = bmesh.new()
    def at(u, v, t):
        return (u, t, v) if axis == 'y' else (t, u, v)
    a = [bm.verts.new(at(u, v, y0)) for u, v in poly]
    b = [bm.verts.new(at(u, v, y1)) for u, v in poly]
    n = len(poly)
    for i in range(n):
        bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    bm.faces.new(list(reversed(a)))
    bm.faces.new(b)
    return _mesh(name, bm, mat, c, angle=0)


def lump(name, centre, size, mat, c, seed=0, bump=0.2, freq=1.2, fine=0.0, segs=20, rings=12, floor=None):
    """An uneven rounded mass (a tree's crown, a bush, a stone): half sizes `size` about `centre`."""
    off = Vector((seed * 7.31 + 1.3, seed * 3.17, seed * 1.9))
    cx = Vector(centre)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
    for v in bm.verts:
        n = v.co.normalized()
        r = 1 + bump * noise.noise(n * freq + off) + fine * noise.noise(n * freq * 7 + off)
        p = Vector((n.x * r * size[0], n.y * r * size[1], n.z * r * size[2])) + cx
        if floor is not None:
            p.z = max(p.z, floor)
        v.co = p
    return _mesh(name, bm, mat, c, angle=70)


def tufts(name, obs, n, size, mats, c, seed=0, out=0.5, up=0.25):
    """Leaves all over the outside of some shapes: n small folded leaves, each standing off the surface, so the
    outline is leafy and not a smooth ball. mats: the greens (or petals) to choose among."""
    rng = random.Random(seed)
    tris = []
    for ob in (obs if isinstance(obs, (list, tuple)) else [obs]):
        me = ob.data
        me.calc_loop_triangles()
        for t in me.loop_triangles:
            p = [me.vertices[i].co.copy() for i in t.vertices]
            tris.append((p, t.normal.copy(), t.area))
    total = sum(t[2] for t in tris)
    bm = bmesh.new()
    faces_mat = []
    acc = 0.0
    picks = sorted(rng.random() * total for _ in range(n))
    k = 0
    for p, nrm, area in tris:
        acc += area
        while k < len(picks) and picks[k] <= acc:
            k += 1
            a, b = rng.random(), rng.random()
            if a + b > 1:
                a, b = 1 - a, 1 - b
            base = p[0] + (p[1] - p[0]) * a + (p[2] - p[0]) * b
            t1 = nrm.cross(Vector((0.13, 0.31, 0.94)))
            if t1.length < 1e-4:
                t1 = nrm.cross(Vector((1, 0, 0)))
            t1.normalize()
            t2 = nrm.cross(t1)
            ang = rng.random() * math.tau
            d = (t1 * math.cos(ang) + t2 * math.sin(ang)) * (1 - out) + nrm * out + Vector((0, 0, up * rng.random()))
            d.normalize()
            s = size * (0.7 + 0.6 * rng.random())
            side = d.cross(nrm)
            if side.length < 1e-4:
                side = t1
            side.normalize()
            fold = nrm * (s * 0.12)
            v0 = bm.verts.new(base - d * (s * 0.15))
            v1 = bm.verts.new(base + d * (s * 0.45) + side * (s * 0.3) + fold)
            v2 = bm.verts.new(base + d * s)
            v3 = bm.verts.new(base + d * (s * 0.45) - side * (s * 0.3) + fold)
            mi = rng.randrange(len(mats))
            f = bm.faces.new((v0, v1, v2)); f.material_index = mi
            f = bm.faces.new((v0, v2, v3)); f.material_index = mi
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    c.objects.link(ob)
    for m in mats:
        me.materials.append(m)
    return ob


def limb(name, pts, r0, r1, mat, c, segs=8):
    n = len(pts)
    return tk.tube_path(name, pts, [r0 + (r1 - r0) * i / max(1, n - 1) for i in range(n)], mat, c, segs=segs)


def leaf(c, base, d, L, W, mat):
    """One simple cupped leaf from a point along a direction."""
    d = Vector(d).normalized()
    side = d.cross(Vector((0, 0, 1)))
    if side.length < 1e-4:
        side = Vector((1, 0, 0))
    side.normalize()
    nrm = side.cross(d)
    b = Vector(base)
    bm = bmesh.new()
    v0 = bm.verts.new(b)
    v1 = bm.verts.new(b + d * (L * 0.5) + side * (W / 2) + nrm * (W * 0.15))
    v2 = bm.verts.new(b + d * L - Vector((0, 0, L * 0.15)))
    v3 = bm.verts.new(b + d * (L * 0.5) - side * (W / 2) + nrm * (W * 0.15))
    bm.faces.new((v0, v1, v2)); bm.faces.new((v0, v2, v3))
    return _mesh('leaf', bm, mat, c, angle=0)


def _iron(tk):
    return tk.mat('metal_street_iron', '#34403C', rough=0.55, paint=0.05, scale=8)


def _brass(tk):
    return tk.mat('metal_street_brass', '#D9B36A', rough=0.35, paint=0.03)


def _base(tk, c, iron, r=1.0, top=1.0):
    """The cast foot of a lamp post: a wide stepped plinth turned into a waisted pedestal, ringed, up to `top`."""
    prof = [(0.0, 0.0), (0.19 * r, 0.0), (0.2 * r, 0.02), (0.2 * r, 0.07), (0.16 * r, 0.1), (0.14 * r, 0.13), (0.14 * r, 0.3), (0.15 * r, 0.33),
            (0.12 * r, 0.37), (0.09 * r, 0.46), (0.078 * r, 0.6), (0.075 * r, 0.82), (0.09 * r, 0.86), (0.092 * r, 0.9), (0.07 * r, 0.94), (0.06 * r, top)]
    parts = [tk.lathe('base', prof, (0, 0, 0), iron, c, segs=32)]
    # flutes on the pedestal: eight slim ribs
    for k in range(8):
        a = k * math.tau / 8
        x, y = math.cos(a) * 0.14 * r, math.sin(a) * 0.14 * r
        parts.append(tk.cyl('rib', x, y, 0.13, 0.3, 0.012 * r, 0.012 * r, iron, c, segs=8))
    return parts


# ---------------------------------------------------------------------------------------------- lamps

def street_lamp_lantern(tk):
    """An old gas-lamp lantern on a cast post: six panes of glass under a little roof with a finial, a ladder bar."""
    c = _c()
    iron, brass = _iron(tk), _brass(tk)
    glass = tk.mat('lamp_street_glass', '#FFE7B0', rough=0.3, paint=0.0, emit='#FFD27A', emit_strength=1.5)
    _base(tk, c, iron)
    tk.lathe('column', [(0.06, 1.0), (0.052, 1.6), (0.045, 2.3), (0.042, 2.52), (0.06, 2.55), (0.062, 2.58), (0.045, 2.61), (0.04, 2.68)], (0, 0, 0), iron, c, segs=24)
    # the ladder bar the lamplighter leant his ladder on, a ball at each end
    tk.rod('bar', (-0.3, 0, 2.42), (0.3, 0, 2.42), 0.014, iron, c)
    for sx in (-1, 1):
        tk.blob('bar_end', (sx * 0.3, 0, 2.42), (0.026, 0.026, 0.026), iron, c, segs=10, rings=6)
    # four curled arms cradle the lantern
    for k in range(4):
        a = k * math.tau / 4 + math.tau / 8
        ca, sa = math.cos(a), math.sin(a)
        pts = [(ca * 0.03, sa * 0.03, 2.6), (ca * 0.13, sa * 0.13, 2.62), (ca * 0.17, sa * 0.17, 2.7), (ca * 0.13, sa * 0.13, 2.76)]
        limb('arm', pts, 0.012, 0.008, iron, c, segs=6)
    z0, z1 = 2.74, 3.14
    tk.lathe('lantern_floor', [(0.0, z0 - 0.02), (0.125, z0 - 0.02), (0.135, z0), (0.125, z0 + 0.012), (0.0, z0 + 0.012)], (0, 0, 0), iron, c, segs=6, resample=0, smooth_angle=20)
    tk.lathe('lantern_glass', [(0.12, z0 + 0.012), (0.2, z1)], (0, 0, 0), glass, c, segs=6, resample=0, smooth_angle=20)
    for k in range(6):
        a = k * math.tau / 6
        tk.rod('glazing_bar', (math.cos(a) * 0.123, math.sin(a) * 0.123, z0 + 0.01), (math.cos(a) * 0.203, math.sin(a) * 0.203, z1), 0.009, iron, c, segs=6)
    tk.lathe('lantern_roof', [(0.235, z1 - 0.01), (0.24, z1 + 0.012), (0.21, z1 + 0.03), (0.12, z1 + 0.12), (0.07, z1 + 0.19), (0.05, z1 + 0.2), (0.0, z1 + 0.2)], (0, 0, 0), iron, c, segs=6, resample=0, smooth_angle=20)
    tk.lathe('vent', [(0.06, z1 + 0.19), (0.065, z1 + 0.23), (0.045, z1 + 0.26), (0.0, z1 + 0.26)], (0, 0, 0), iron, c, segs=16)
    tk.lathe('finial', [(0.0, z1 + 0.25), (0.018, z1 + 0.27), (0.03, z1 + 0.3), (0.02, z1 + 0.33), (0.008, z1 + 0.36), (0.012, z1 + 0.385), (0.0, z1 + 0.42)], (0, 0, 0), brass, c, segs=14)
    tk.blob('mantle', (0, 0, z0 + 0.14), (0.04, 0.04, 0.07), glass, c, segs=10, rings=8)
    tk.cyl('burner', 0, 0, z0, z0 + 0.08, 0.014, 0.01, brass, c, segs=10)
    K.centre(0, 0)
    K.mark('light', (0, 0, 2.95))
    K.mark('front', (0, -0.5, 0))


def street_lamp_crook(tk):
    """A shepherd's-crook lamp: a slender post that curls over the sidewalk, a bell shade and a glass drop hanging from it."""
    c = _c()
    iron, brass = _iron(tk), _brass(tk)
    glass = tk.mat('lamp_street_glass', '#FFE7B0', rough=0.3, paint=0.0, emit='#FFD27A', emit_strength=1.5)
    _base(tk, c, iron, r=0.85)
    tk.lathe('column', [(0.051, 1.0), (0.044, 1.7), (0.038, 2.4), (0.035, 2.95)], (0, 0, 0), iron, c, segs=20)
    tk.lathe('collar', [(0.036, 2.9), (0.05, 2.93), (0.05, 2.97), (0.034, 3.0)], (0, 0, 0), brass, c, segs=18)
    crook = [(0, 0, 2.95), (0, 0.0, 3.2), (0, -0.04, 3.42), (0, -0.16, 3.6), (0, -0.36, 3.68), (0, -0.56, 3.62), (0, -0.68, 3.47), (0, -0.7, 3.32)]
    limb('crook', crook, 0.034, 0.02, iron, c, segs=10)
    # a scroll tucked under the curl
    scroll = []
    for i in range(22):
        t = i / 21
        a = math.radians(200 - 430 * t)
        r = 0.17 * (1 - 0.72 * t)
        scroll.append((0, -0.2 + math.cos(a) * r, 3.36 + math.sin(a) * r))
    limb('scroll', scroll, 0.013, 0.007, iron, c, segs=6)
    tk.blob('scroll_eye', scroll[-1], (0.016, 0.016, 0.016), iron, c, segs=8, rings=6)
    hz = 3.3
    tk.arc('hook', (0, -0.7, hz - 0.03), 0.03, 0, 360, 0.006, iron, c, plane='yz', steps=14, segs=6)
    tk.lathe('shade', [(0.0, hz - 0.04), (0.03, hz - 0.045), (0.05, hz - 0.07), (0.12, hz - 0.12), (0.19, hz - 0.19), (0.215, hz - 0.215), (0.218, hz - 0.225), (0.2, hz - 0.222),
                       (0.11, hz - 0.14), (0.04, hz - 0.1), (0.0, hz - 0.1)], (0, -0.7, 0), iron, c, segs=28)
    tk.lathe('drop', [(0.045, hz - 0.14), (0.085, hz - 0.2), (0.1, hz - 0.28), (0.085, hz - 0.37), (0.045, hz - 0.43), (0.0, hz - 0.45)], (0, -0.7, 0), glass, c, segs=24)
    tk.blob('drop_tip', (0, -0.7, hz - 0.46), (0.014, 0.014, 0.02), brass, c, segs=8, rings=6)
    K.centre(0, 0)
    K.mark('light', (0, -0.7, 3.0))
    K.mark('front', (0, -0.5, 0))


def street_lamp_globe(tk):
    """A frosted globe on a cast post, held in a leafy cup, a small spike on top."""
    c = _c()
    iron, brass = _iron(tk), _brass(tk)
    globe = tk.mat('lamp_street_globe', '#FFF4DC', rough=0.5, paint=0.0, emit='#FFE2A6', emit_strength=1.3)
    _base(tk, c, iron, r=0.95)
    tk.lathe('column', [(0.057, 1.0), (0.05, 1.7), (0.044, 2.45), (0.058, 2.5), (0.06, 2.54), (0.04, 2.58), (0.038, 2.66)], (0, 0, 0), iron, c, segs=24)
    tk.lathe('cup', [(0.038, 2.64), (0.07, 2.67), (0.11, 2.72), (0.135, 2.79), (0.142, 2.83), (0.13, 2.83), (0.1, 2.76), (0.05, 2.7), (0.0, 2.69)], (0, 0, 0), iron, c, segs=28, pleats=(8, 0.008))
    tk.blob('globe', (0, 0, 3.0), (0.23, 0.23, 0.235), globe, c, segs=28, rings=18)
    tk.lathe('cap', [(0.0, 3.215), (0.06, 3.22), (0.07, 3.235), (0.035, 3.26), (0.015, 3.29), (0.02, 3.31), (0.0, 3.35)], (0, 0, 0), brass, c, segs=16)
    # two little scrolled brackets either side, as on a seaside promenade
    for sx in (-1, 1):
        pts = []
        for i in range(16):
            t = i / 15
            a = math.radians(-90 + 300 * t)
            r = 0.1 * (1 - 0.6 * t)
            pts.append((sx * (0.06 + 0.1 + math.cos(a) * r), 0, 2.4 + math.sin(a) * r))
        limb('bracket', pts, 0.011, 0.006, iron, c, segs=6)
    K.centre(0, 0)
    K.mark('light', (0, 0, 3.0))
    K.mark('front', (0, -0.5, 0))


# ---------------------------------------------------------------------------------------------- the gutter's drain

def street_drain(tk):
    """A cast-iron drain grate in its frame, lying in the gutter: its long side along the kerb (x)."""
    c = _c()
    iron = tk.mat('metal_street_grate', '#3B3F42', rough=0.6, paint=0.06, scale=14)
    dark = tk.mat('paint_street_drain_dark', '#121316', rough=0.95, paint=0.0)
    L, W, H = 0.27, 0.17, 0.012
    tk.box('pit', -L + 0.02, -W + 0.02, 0.0, L - 0.02, W - 0.02, 0.002, dark, c)
    for x0, y0, x1, y1 in ((-L, -W, L, -W + 0.03), (-L, W - 0.03, L, W), (-L, -W + 0.03, -L + 0.03, W - 0.03), (L - 0.03, -W + 0.03, L, W - 0.03)):
        tk.box('frame', x0, y0, 0, x1, y1, H, iron, c, bevel=0.003, segs=2)
    n = 9
    for i in range(n):
        x = -L + 0.03 + (i + 0.5) * (2 * L - 0.06) / n
        tk.box('bar', x - 0.011, -W + 0.03, 0.001, x + 0.011, W - 0.03, H - 0.002, iron, c, bevel=0.003, segs=2)
    tk.box('spine', -L + 0.03, -0.012, 0.001, L - 0.03, 0.012, H - 0.003, iron, c, bevel=0.002, segs=1)
    K.centre(0, 0)


# ---------------------------------------------------------------------------------------------- hedge, fence, gate

def _greens(tk):
    return [tk.mat('plant_street_leaf_a', '#5E9A56', rough=0.7, paint=0.08, scale=6), tk.mat('plant_street_leaf_b', '#4C8750', rough=0.7, paint=0.08, scale=6),
            tk.mat('plant_street_leaf_c', '#7DB567', rough=0.7, paint=0.08, scale=6)]


def street_hedge(tk):
    """Two metres of clipped hedge, a little over a metre high: runs along x, made to stand end to end with more of itself."""
    c = _c()
    g = _greens(tk)
    body = tk.soft('hedge', -1.16, -0.26, 0.0, 1.16, 0.26, 1.06, g[1], c, r=0.16, puff=0.02, cuts=11)
    off = Vector((3.1, 7.7, 1.2))
    for v in body.data.vertices:
        p = v.co
        if p.z < 0.02:
            continue
        nrm = Vector((0, p.y, p.z - 0.55)).normalized()
        k = 0.075 * noise.noise(Vector((p.x * 1.7, p.y * 2.3, p.z * 1.9)) + off) + 0.04 * noise.noise(Vector((p.x * 5.1, p.y * 5.3, p.z * 4.7)) + off)
        v.co = p + nrm * k
    tufts('hedge_leaves', body, 1150, 0.062, g, c, seed=4, out=0.6, up=0.1)
    K.centre(0, 0)


def _picket(c, x, w, h, y0, y1, mat, point=0.05, name='picket'):
    return prism(name, [(x - w / 2, 0.06), (x + w / 2, 0.06), (x + w / 2, h - point), (x + w * 0.2, h - point * 0.25), (x, h), (x - w * 0.2, h - point * 0.25), (x - w / 2, h - point)], y0, y1, mat, c)


def street_picket(tk):
    """Two metres of white picket fence: thirteen pointed pickets dipping in a gentle scallop, on two rails. Along x."""
    c = _c()
    white = tk.mat('paint_street_picket', '#FBF6EC', rough=0.6, paint=0.03, scale=5)
    for z in (0.3, 0.7):
        tk.box('rail', -1.0, 0.0, z, 1.0, 0.028, z + 0.07, white, c, bevel=0.004, segs=2)
    n = 13
    for i in range(n):
        u = (i + 0.5) / n
        x = -1.0 + u * 2.0
        h = 0.84 + 0.14 * (2 * u - 1) ** 2
        _picket(c, x, 0.088, h, -0.022, 0.0, white)
    K.centre(0, 0)


def _post(tk, c, x, y, h, mat, w=0.055):
    tk.box('post', x - w, y - w, 0.0, x + w, y + w, h, mat, c, bevel=0.006, segs=2)
    tk.box('post_collar', x - w - 0.012, y - w - 0.012, h - 0.02, x + w + 0.012, y + w + 0.012, h + 0.012, mat, c, bevel=0.005, segs=2)
    tk.loft('post_cap', [((x, y, h + 0.012), w + 0.004, w + 0.004), ((x, y, h + 0.03), w * 0.9, w * 0.9), ((x, y, h + 0.1), 0.006, 0.006)], mat, c, n=16, p=6)


def street_picket_post(tk):
    """The post between lengths of picket fence, with a pointed cap."""
    c = _c()
    white = tk.mat('paint_street_picket', '#FBF6EC', rough=0.6, paint=0.03, scale=5)
    _post(tk, c, 0, 0, 1.04, white)
    K.centre(0, 0)


def street_gate(tk):
    """A garden gate standing ajar between two posts, under a wooden arch grown over with a climbing rose."""
    c = _c()
    white = tk.mat('paint_street_picket', '#FBF6EC', rough=0.6, paint=0.03, scale=5)
    iron = _iron(tk)
    g = _greens(tk)
    vine = tk.mat('wood_street_vine', '#6E5A44', rough=0.85, paint=0.06, scale=8)
    roses = [tk.mat('paint_street_rose_a', '#F6A6BE', rough=0.6, paint=0.05, scale=8), tk.mat('paint_street_rose_b', '#FBD3DD', rough=0.6, paint=0.04, scale=8),
             tk.mat('paint_street_rose_c', '#EE7F9F', rough=0.6, paint=0.05, scale=8)]
    heart = tk.mat('paint_street_rose_heart', '#F4D06F', rough=0.6, paint=0.03)
    X = 0.71
    for sx in (-1, 1):
        _post(tk, c, sx * X, 0, 1.2, white, w=0.06)
    # the arch: two hoops, front and back, laddered together, on slim uprights
    R = X
    for y in (-0.11, 0.11):
        for sx in (-1, 1):
            tk.box('upright', sx * X - 0.022, y - 0.022, 1.2, sx * X + 0.022, y + 0.022, 1.62, white, c, bevel=0.004, segs=1)
        tk.arc('hoop', (0, y, 1.62), R, 0, 180, 0.024, white, c, plane='xz', steps=22, segs=8)
    for k in range(0, 13):
        a = math.radians(k * 15)
        tk.rod('rung', (math.cos(a) * R, -0.11, 1.62 + math.sin(a) * R), (math.cos(a) * R, 0.11, 1.62 + math.sin(a) * R), 0.012, white, c, segs=6)
    for sx in (-1, 1):
        for z in (1.3, 1.45):
            tk.rod('rung', (sx * X, -0.11, z), (sx * X, 0.11, z), 0.012, white, c, segs=6)
    # the gate leaf: pickets rising to the middle, two rails and a brace; hung on the left post and left ajar
    gate_parts = []
    w = 2 * X - 0.16
    for z in (0.28, 0.72):
        gate_parts.append(tk.box('gate_rail', 0.02, 0.0, z, w, 0.028, z + 0.07, white, c, bevel=0.004, segs=2))
    for i in range(8):
        u = (i + 0.5) / 8
        gate_parts.append(_picket(c, 0.02 + u * (w - 0.02), 0.09, 0.84 + 0.16 * (1 - (2 * u - 1) ** 2), -0.022, 0.0, white, name='gate_picket'))
    gate_parts.append(tk.rod('gate_brace', (0.05, 0.014, 0.33), (w - 0.04, 0.014, 0.74), 0.016, white, c, segs=6))
    gate_parts.append(tk.blob('latch', (w - 0.06, -0.03, 0.78), (0.02, 0.012, 0.02), iron, c, segs=8, rings=6))
    for z in (0.33, 0.76):
        gate_parts.append(tk.box('hinge', -0.02, -0.03, z, 0.14, -0.022, z + 0.03, iron, c, bevel=0.002, segs=1))
    gate = tk.join(gate_parts, 'gate_leaf')
    for v in gate.data.vertices:
        v.co.x += -X + 0.07
    tk.rot(gate, rz=58, pivot=(-X + 0.07, 0, 0))
    # the rose: two stems wind up the arch and meet on top; leaves along them and roses in bunches
    rng = random.Random(12)
    for sx in (-1, 1):
        pts = []
        for i in range(34):
            t = i / 33
            if t < 0.45:
                z = 0.05 + t / 0.45 * 1.57
                x, zz = sx * X, z
            else:
                a = (t - 0.45) / 0.55 * (math.pi * 0.56)
                x, zz = sx * math.cos(a) * R, 1.62 + math.sin(a) * R
            wob = 0.075 * math.sin(t * 19 + sx)
            pts.append((x + 0.03 * math.cos(t * 23), wob, zz))
        limb('vine', pts, 0.016, 0.006, vine, c, segs=6)
        for i in range(4, 34):
            p = Vector(pts[i])
            for _ in range(3):
                d = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-0.3, 0.8)))
                leaf_m = g[rng.randrange(3)]
                leaf(c, p + d * 0.02, d, rng.uniform(0.07, 0.11), rng.uniform(0.045, 0.06), leaf_m)
            if i % 3 == 0 or (i > 18 and i % 2 == 0):
                q = p + Vector((rng.uniform(-0.06, 0.06), rng.choice((-1, 1)) * rng.uniform(0.07, 0.13), rng.uniform(-0.04, 0.06)))
                m = roses[rng.randrange(3)]
                r = rng.uniform(0.038, 0.055)
                out = Vector((0, 1 if q.y > 0 else -1, 0.25)).normalized()
                tk.blob('rose', q, (r, r, r * 0.8), m, c, segs=9, rings=6)
                for k in range(5):
                    a = k * math.tau / 5 + rng.random()
                    side = Vector((math.cos(a), 0, math.sin(a)))
                    tk.blob('petal', q + side * (r * 0.75) - out * (r * 0.2), (r * 0.62, r * 0.5, r * 0.62), m, c, segs=7, rings=5)
                tk.blob('rose_heart', q + out * (r * 0.72), (r * 0.3, r * 0.3, r * 0.3), heart, c, segs=6, rings=4)
    K.centre(0, 0)
    K.mark('front', (0, -0.5, 0))


# ---------------------------------------------------------------------------------------------- the postbox

def street_postbox(tk):
    """An American kerbside mailbox: a tunnel-shaped box on a wooden post with an arm and a brace, its door towards
    the road, a red flag on its side, a brass number plate."""
    c = _c()
    box_m = tk.mat('paint_street_postbox', '#8FB8E8', rough=0.45, paint=0.04, scale=6)
    wood = tk.mat('wood_street_post', '#B98C5E', rough=0.75, paint=0.06, scale=6)
    flag = tk.mat('paint_street_flag', '#EE5B5B', rough=0.45, paint=0.03)
    brass = _brass(tk)
    dark = tk.mat('metal_street_grate', '#3B3F42', rough=0.6, paint=0.06, scale=14)
    tk.box('post', -0.045, -0.045, 0.0, 0.045, 0.045, 1.0, wood, c, bevel=0.008, segs=2)
    tk.loft('post_top', [((0, 0, 1.0), 0.045, 0.045), ((0, 0, 1.03), 0.03, 0.03), ((0, 0, 1.05), 0.004, 0.004)], wood, c, n=16, p=6)
    tk.box('arm', -0.04, -0.4, 0.9, 0.04, 0.12, 0.96, wood, c, bevel=0.008, segs=2)
    prism('brace', [(-0.045, 0.56), (-0.045, 0.64), (-0.33, 0.9), (-0.39, 0.9)], -0.03, 0.03, wood, c, axis='x')
    tk.box('shelf', -0.095, -0.42, 0.96, 0.095, 0.14, 0.975, wood, c, bevel=0.004, segs=1)
    # the box: straight sides and a round top, pushed through from the door (front) to the back
    r, zb = 0.085, 0.975
    tunnel = [(-r, zb), (r, zb), (r, zb + 0.1)] + [(math.cos(math.radians(a)) * r, zb + 0.1 + math.sin(math.radians(a)) * r) for a in range(15, 180, 15)] + [(-r, zb + 0.1)]
    body = prism('box', tunnel, -0.4, 0.12, box_m, c)
    tk.autosmooth(body, 40)
    rim = [(u * 1.06, zb + (v - zb) * 1.04 - 0.003) for u, v in tunnel]
    door = prism('door', rim, -0.412, -0.4, box_m, c)
    tk.autosmooth(door, 40)
    tk.lathe('latch', [(0.0, 0.0), (0.012, 0.0), (0.014, 0.012), (0.008, 0.02), (0.0, 0.022)], (0, -0.412, zb + 0.15), brass, c, segs=12, axis='y')
    tk.box('tab', -0.012, -0.425, zb + 0.185, 0.012, -0.41, zb + 0.2, brass, c, bevel=0.002, segs=1)
    tk.box('hinge', -0.07, -0.416, zb - 0.004, 0.07, -0.4, zb + 0.008, dark, c, bevel=0.002, segs=1)
    # the flag, up
    tk.rod('flag_pivot', (r, -0.22, zb + 0.07), (r + 0.016, -0.22, zb + 0.07), 0.01, dark, c, segs=8)
    tk.box('flag_arm', r + 0.006, -0.228, zb + 0.07, r + 0.012, -0.212, zb + 0.24, flag, c, bevel=0.001, segs=1)
    tk.box('flag', r + 0.006, -0.3, zb + 0.18, r + 0.012, -0.212, zb + 0.24, flag, c, bevel=0.002, segs=1)
    tk.box('plate', -(r + 0.004), -0.3, zb + 0.04, -(r - 0.002), -0.16, zb + 0.09, brass, c, bevel=0.002, segs=1)
    K.centre(0, 0)
    K.mark('front', (0, -0.6, 0))


# ---------------------------------------------------------------------------------------------- trees

def _tree(tk, bark_hex, leaf_hexes, height, spread, girth, seed, crowns, leaf_size=0.2, n_leaves=520, droop=0.0, marks=False, name='tree'):
    c = _c()
    rng = random.Random(seed)
    bark = tk.mat('wood_street_bark_' + name, bark_hex, rough=0.9, paint=0.09, scale=7)
    leaves = [tk.mat('plant_street_%s_%d' % (name, i), h, rough=0.7, paint=0.08, scale=5) for i, h in enumerate(leaf_hexes)]
    fork = height * 0.36
    # the root flare, uneven, and the trunk leaning a little as it climbs
    flare = tk.lathe('flare', [(0.0, 0.0), (girth * 2.3, 0.0), (girth * 1.9, 0.05), (girth * 1.35, 0.2), (girth * 1.1, 0.45), (girth, 0.7)], (0, 0, 0), bark, c, segs=18)
    for v in flare.data.vertices:
        a = math.atan2(v.co.y, v.co.x)
        k = 1 + 0.22 * math.sin(a * 5 + seed) * max(0.0, 1 - v.co.z / 0.5)
        v.co.x *= k; v.co.y *= k
    lean = Vector((rng.uniform(-0.12, 0.12), rng.uniform(-0.12, 0.12), 0))
    trunk = [Vector((0, 0, 0.6)) + lean * t + Vector((0.04 * math.sin(t * 5 + seed), 0.04 * math.cos(t * 4), (fork - 0.6) * t)) for t in [i / 5 for i in range(6)]]
    limb('trunk', [tuple(p) for p in trunk], girth, girth * 0.72, bark, c, segs=12)
    if marks:
        # a birch's dark scars: short bands part way round the white trunk
        dark = tk.mat('wood_street_birch_mark', '#3D3833', rough=0.9, paint=0.05, scale=10)
        for i in range(14):
            t = rng.uniform(0.02, 0.98)
            p = trunk[0].lerp(trunk[-1], t)
            r = girth * (1 - 0.28 * t) + 0.004
            a0 = rng.uniform(0, 360)
            tk.arc('scar', (p.x, p.y, p.z), r, a0, a0 + rng.uniform(40, 130), 0.012, dark, c, plane='xy', steps=8, segs=4)
    top = trunk[-1]
    lumps = []
    for k, (ang, out, up, size) in enumerate(crowns):
        a = math.radians(ang)
        end = Vector((math.cos(a) * out * spread, math.sin(a) * out * spread, fork + up * (height - fork)))
        mid = top.lerp(end, 0.5) + Vector((0, 0, 0.12 * (height - fork)))
        pts = [tuple(top), tuple(top.lerp(mid, 0.6)), tuple(mid), tuple(mid.lerp(end, 0.6)), tuple(end)]
        limb('limb', pts, girth * 0.6, girth * 0.16, bark, c, segs=8)
        for j in range(2):
            b = Vector(pts[2 + j])
            d = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(0.2, 0.9))).normalized() * (0.28 * spread)
            limb('twig', [tuple(b), tuple(b + d * 0.5 + Vector((0, 0, 0.05))), tuple(b + d)], girth * 0.2, girth * 0.06, bark, c, segs=6)
        s = size * spread
        # each bough carries a cluster of smaller masses, not one ball: a ragged, layered crown
        heart = end + Vector((0, 0, s * 0.2))
        lumps.append(lump('crown', heart, (s * 0.7, s * 0.7, s * 0.55), leaves[k % len(leaves)], c, seed=seed + k, bump=0.34, freq=2.1, fine=0.1, segs=14, rings=9))
        for j in range(6):
            a2 = j * math.tau / 6 + rng.uniform(-0.4, 0.4)
            d = Vector((math.cos(a2), math.sin(a2), rng.uniform(-0.5, 0.6) - droop * 0.5)).normalized() * (s * rng.uniform(0.5, 0.8))
            q = s * rng.uniform(0.36, 0.52)
            lumps.append(lump('crown', heart + d, (q, q, q * (0.72 + droop * 0.5)), leaves[(k + j) % len(leaves)], c, seed=seed + k * 9 + j, bump=0.36, freq=2.4, fine=0.12, segs=12, rings=8))
        if droop > 0:
            # hanging sprays under the crown
            for j in range(5):
                a2 = rng.uniform(0, math.tau)
                b = heart + Vector((math.cos(a2), math.sin(a2), 0)) * (s * rng.uniform(0.3, 0.8))
                lumps.append(lump('spray', b - Vector((0, 0, s * 0.75)), (s * 0.14, s * 0.14, s * 0.6), leaves[j % len(leaves)], c, seed=seed + 77 + j + k, bump=0.3, freq=3.0, fine=0.1, segs=8, rings=8))
    tufts('leaves', lumps, n_leaves, leaf_size, leaves, c, seed=seed, out=0.62 - droop * 0.3, up=0.2 - droop * 0.6)
    K.centre(0, 0)


def street_tree_maple(tk):
    """A round-headed maple, about seven metres: a stout trunk, six great boughs, a full crown turning amber at the edges."""
    _tree(tk, '#7A5E4C', ['#6FAE5B', '#5B9A52', '#8FC46A', '#E0A44C'], 7.0, 2.5, 0.17, 21,
          [(10, 0.75, 0.55, 0.62), (80, 0.8, 0.62, 0.6), (150, 0.72, 0.5, 0.64), (215, 0.8, 0.6, 0.58), (290, 0.74, 0.52, 0.62), (0, 0.05, 0.95, 0.72), (120, 0.35, 0.86, 0.55), (250, 0.38, 0.84, 0.55)],
          leaf_size=0.2, n_leaves=9500, name='maple')


def street_tree_cherry(tk):
    """A cherry in full blossom, about five metres: a short trunk, wide boughs, clouds of pink and white."""
    _tree(tk, '#7D5A4E', ['#FFC4D6', '#FFF0F5', '#F7A8C4', '#FFD9E4'], 5.0, 2.6, 0.13, 33,
          [(20, 0.85, 0.5, 0.5), (95, 0.8, 0.58, 0.52), (165, 0.86, 0.46, 0.5), (240, 0.8, 0.56, 0.5), (310, 0.84, 0.5, 0.5), (0, 0.08, 0.92, 0.58), (200, 0.4, 0.8, 0.46)],
          leaf_size=0.15, n_leaves=10500, name='cherry')


def street_tree_birch(tk):
    """A silver birch, about eight metres: a slim white trunk scarred with dark bands, a light crown that hangs."""
    _tree(tk, '#EEEAE2', ['#A9CF7A', '#8FBE68', '#C3DD8A'], 8.2, 1.7, 0.105, 47,
          [(30, 0.7, 0.45, 0.5), (130, 0.72, 0.56, 0.5), (220, 0.68, 0.5, 0.48), (310, 0.7, 0.62, 0.5), (0, 0.05, 0.97, 0.55), (80, 0.36, 0.8, 0.46), (260, 0.36, 0.84, 0.46)],
          leaf_size=0.13, n_leaves=9000, droop=0.9, marks=True, name='birch')


# ---------------------------------------------------------------------------------------------- bushes, a flower bed

def street_bush_hydrangea(tk):
    """A hydrangea in flower: a mound of broad leaves with a dozen great mop-heads, blue, lilac and pink."""
    c = _c()
    g = _greens(tk)
    heads = [tk.mat('paint_street_hydrangea_a', '#9DB7EE', rough=0.6, paint=0.06, scale=10), tk.mat('paint_street_hydrangea_b', '#C7A8E6', rough=0.6, paint=0.06, scale=10),
             tk.mat('paint_street_hydrangea_c', '#F2B0CF', rough=0.6, paint=0.06, scale=10)]
    rng = random.Random(5)
    body = lump('mound', (0, 0, 0.42), (0.62, 0.58, 0.46), g[1], c, seed=3, bump=0.2, freq=1.6, fine=0.05, floor=0.0)
    tufts('leaves', body, 900, 0.105, g, c, seed=6, out=0.45, up=0.1)
    for i in range(12):
        th = i * 2.4 + rng.uniform(-0.3, 0.3)
        ph = rng.uniform(0.15, 1.15)
        d = Vector((math.sin(ph) * math.cos(th), math.sin(ph) * math.sin(th), math.cos(ph)))
        p = Vector((d.x * 0.6, d.y * 0.56, 0.42 + d.z * 0.45))
        r = rng.uniform(0.11, 0.15)
        m = heads[i % 3]
        # a mop-head: a ball of many small florets
        lump('head', p, (r * 0.8, r * 0.8, r * 0.7), m, c, seed=20 + i, bump=0.1, freq=5.5, segs=10, rings=6)
        for j in range(44):
            u, w = rng.uniform(-0.35, 1), rng.uniform(0, math.tau)
            sq = math.sqrt(max(0.0, 1 - u * u))
            fd = Vector((sq * math.cos(w), sq * math.sin(w), u))
            fr = r * rng.uniform(0.2, 0.28)
            tk.blob('floret', p + Vector((fd.x * r * 0.86, fd.y * r * 0.86, fd.z * r * 0.74)), (fr, fr, fr * 0.7), heads[(i + (j % 5 == 0)) % 3], c, segs=6, rings=4)
    K.centre(0, 0)


def street_bush_box(tk):
    """A box bush clipped into a ball, close-leaved."""
    c = _c()
    g = [tk.mat('plant_street_box_a', '#4F8A4E', rough=0.7, paint=0.07, scale=8), tk.mat('plant_street_box_b', '#417A46', rough=0.7, paint=0.07, scale=8),
         tk.mat('plant_street_box_c', '#63A058', rough=0.7, paint=0.07, scale=8)]
    bark = tk.mat('wood_street_vine', '#6E5A44', rough=0.85, paint=0.06, scale=8)
    tk.cyl('stem', 0, 0, 0.0, 0.2, 0.035, 0.028, bark, c, segs=10)
    ball = lump('ball', (0, 0, 0.52), (0.46, 0.46, 0.44), g[1], c, seed=9, bump=0.05, freq=3.0, fine=0.035, segs=24, rings=14)
    tufts('leaves', ball, 1700, 0.042, g, c, seed=2, out=0.7, up=0.0)
    K.centre(0, 0)


def street_flowerbed(tk):
    """A flower bed edged with stones: tulips standing in rows of colour over low forget-me-nots."""
    c = _c()
    soil = tk.mat('plant_street_soil', '#6B4A3A', rough=0.95, paint=0.1, scale=14)
    stone = tk.mat('stone_street_edging', '#CFC6BA', rough=0.85, paint=0.08, scale=9)
    g = _greens(tk)
    cols = [tk.mat('paint_street_tulip_' + n, h, rough=0.5, paint=0.05, scale=10) for n, h in (('pink', '#F58FB0'), ('yellow', '#FFD76A'), ('white', '#FFF6EE'), ('lilac', '#C3A2E8'), ('red', '#EE6A6A'))]
    blue = tk.mat('paint_street_forgetmenot', '#9CC3F2', rough=0.6, paint=0.05, scale=12)
    A, B = 1.1, 0.52
    rng = random.Random(8)
    lump('soil', (0, 0, 0.0), (A - 0.05, B - 0.05, 0.11), soil, c, seed=2, bump=0.08, freq=3.0, fine=0.05, segs=28, rings=10, floor=0.0)
    n = 30
    for i in range(n):
        a = i * math.tau / n
        r = rng.uniform(0.055, 0.075)
        lump('edging', (math.cos(a) * A, math.sin(a) * B, 0.035), (r * 1.25, r, 0.055), stone, c, seed=40 + i, bump=0.18, freq=2.0, segs=10, rings=6, floor=0.0)
    for i in range(46):
        a = rng.uniform(0, math.tau); rr = math.sqrt(rng.uniform(0.02, 0.78))
        x, y = math.cos(a) * A * rr, math.sin(a) * B * rr
        h = rng.uniform(0.26, 0.4)
        lx, ly = rng.uniform(-0.03, 0.03), rng.uniform(-0.03, 0.03)
        limb('stalk', [(x, y, 0.06), (x + lx * 0.5, y + ly * 0.5, 0.06 + h * 0.55), (x + lx, y + ly, 0.06 + h)], 0.007, 0.005, g[0], c, segs=5)
        for s in (-1, 1):
            d = Vector((s * rng.uniform(0.5, 1), rng.uniform(-0.6, 0.6), 1.2))
            leaf(c, (x, y, 0.07), d, h * 0.75, 0.05, g[rng.randrange(3)])
        m = cols[(int((x + A) / (2 * A) * 5)) % 5] if rng.random() < 0.8 else cols[rng.randrange(5)]
        tk.lathe('tulip', [(0.0, 0.0), (0.014, 0.004), (0.026, 0.022), (0.029, 0.045), (0.024, 0.066), (0.017, 0.078), (0.012, 0.07), (0.016, 0.045), (0.0, 0.02)],
                 (x + lx, y + ly, 0.05 + h), m, c, segs=10, pleats=(3, 0.004))
    for i in range(70):
        a = rng.uniform(0, math.tau); rr = math.sqrt(rng.uniform(0.3, 0.92))
        x, y = math.cos(a) * A * rr, math.sin(a) * B * rr
        tk.blob('forgetmenot', (x, y, rng.uniform(0.1, 0.15)), (0.022, 0.022, 0.014), blue, c, segs=6, rings=4)
        if i % 2 == 0:
            leaf(c, (x, y, 0.07), (rng.uniform(-1, 1), rng.uniform(-1, 1), 0.7), 0.08, 0.04, g[rng.randrange(3)])
    K.centre(0, 0)


# ---------------------------------------------------------------------------------------------- a bench

def street_bench(tk):
    """A park bench: wooden slats on two cast-iron ends with curled arms. Its seat faces -y."""
    c = _c()
    wood = tk.mat('wood_street_bench', '#B9895B', rough=0.7, paint=0.07, scale=5)
    iron = _iron(tk)
    L = 0.8
    for i in range(5):
        y = -0.24 + i * 0.105
        z = 0.44 + 0.012 * (i - 2) ** 2 * 0.5
        tk.box('seat_slat', -L, y - 0.042, z, L, y + 0.042, z + 0.026, wood, c, bevel=0.008, segs=2)
    for i in range(4):
        z = 0.56 + i * 0.105
        y = 0.25 + i * 0.03
        s = tk.box('back_slat', -L, y - 0.013, z - 0.042, L, y + 0.013, z + 0.042, wood, c, bevel=0.008, segs=2)
        tk.rot(s, rx=-14, pivot=(0, y, z))
    for sx in (-1, 1):
        x = sx * (L - 0.1)
        # back leg sweeping up into the back; front leg; the arm curling over at the front
        limb('back_leg', [(x, 0.34, 0.0), (x, 0.26, 0.2), (x, 0.2, 0.42), (x, 0.25, 0.62), (x, 0.33, 0.96)], 0.022, 0.016, iron, c, segs=8)
        limb('front_leg', [(x, -0.3, 0.0), (x, -0.26, 0.2), (x, -0.27, 0.42)], 0.022, 0.018, iron, c, segs=8)
        limb('seat_rail', [(x, -0.28, 0.425), (x, 0.0, 0.415), (x, 0.22, 0.43)], 0.018, 0.018, iron, c, segs=8)
        arm = [(x, 0.27, 0.68), (x, 0.1, 0.7), (x, -0.12, 0.69), (x, -0.27, 0.66), (x, -0.33, 0.6), (x, -0.3, 0.54), (x, -0.25, 0.56), (x, -0.26, 0.6)]
        limb('arm', arm, 0.018, 0.011, iron, c, segs=8)
        limb('arm_stay', [(x, -0.27, 0.43), (x, -0.3, 0.5), (x, -0.31, 0.56)], 0.014, 0.012, iron, c, segs=6)
        for y in (-0.3, 0.34):
            tk.blob('foot', (x, y, 0.012), (0.035, 0.035, 0.014), iron, c, segs=10, rings=6)
    tk.rod('stretcher', (-(L - 0.1), 0.02, 0.2), (L - 0.1, 0.02, 0.2), 0.012, iron, c, segs=8)
    K.centre(0, 0)
    K.mark('front', (0, -0.6, 0))
