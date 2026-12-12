"""Food and the things it is cooked in and eaten off: the 25 ingredients as they come from the shop, the pile of
chopped food, frying pan, saucepan, oven dish, plate, bowl, chopping board with its knife, the crate shopping is
delivered in, and the kit of little shapes the game shows cooked food with (cook_kit: each shape is a piece of its
own, which the game takes the mesh of and colours).

Everything is at its real size in metres, standing or lying as it would on a worktop: x across, front towards -y,
z up, resting on z = 0. An item script is three lines:

    import cat_kit as K, foodkit
    tk = K.start('food_tomato'); foodkit.food_tomato(tk); K.finish()
"""
import bpy, bmesh, math, random
from mathutils import Vector, noise
import cat_kit as K
import tk as _tk

tk = _tk


# ---------------------------------------------------------------------------------------------- helpers

def _c():
    return tk.col('item')


def _smooth_closed(pts, k=6):
    """A smooth closed curve through 2D points (Catmull-Rom)."""
    n = len(pts)
    out = []
    for i in range(n):
        p0, p1, p2, p3 = (Vector(pts[(i + j - 1) % n]) for j in range(4))
        for s in range(k):
            t = s / k
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    return [(q.x, q.y) for q in out]


def _obj(name, bm, mats, c, angle=50):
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


def _map(ob, f):
    """Moves every point of a mesh by a function of where it is, and puts its faces the right way out again."""
    for v in ob.data.vertices:
        v.co = Vector(f(v.co.copy()))
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()
    return ob


def lump(name, size, mat, c, seed=0, bump=0.1, freq=1.3, flat=0.12, segs=28, rings=16, grain=0.0):
    """A rounded organic lump (a potato, a curd of egg): half sizes `size`, uneven, sitting flat on z = 0.
    Returns (object, surf) where surf(direction) is the point of its surface that way from its middle."""
    off = Vector((seed * 7.31, seed * 3.17, seed * 1.9))
    floor = -size[2] * (1 - flat)

    def at(n):
        n = Vector(n).normalized()
        r = 1 + bump * noise.noise(n * freq + off) + grain * noise.noise(n * freq * 9 + off)
        p = Vector((n.x * r * size[0], n.y * r * size[1], n.z * r * size[2]))
        p.z = max(p.z, floor)
        p.z -= floor
        return p

    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
    for v in bm.verts:
        v.co = at(v.co)
    return _obj(name, bm, mat, c, 80), at


def pillow(name, outline, t, mat, c, dome=0.15, inset=0.1, k=6, rough=0.0, seed=0, z0=0.0):
    """A flat piece with a soft edge and a swelling top, any outline (a steak, a fillet, a fried egg's white):
    `outline` is a list of (x, y) run through smoothly, `t` its thickness at the edge, `dome` how much thicker the
    middle is. Returns (object, top) where top(x, y) is the height of its upper surface there."""
    pts = _smooth_closed(outline, k) if k else list(outline)
    n = len(pts)
    cx = sum(p[0] for p in pts) / n
    cy = sum(p[1] for p in pts) / n
    prof = [(0.6, 0.0), (1 - inset, 0.0), (1 - inset * 0.3, t * 0.12), (1.0, t * 0.4), (1 - inset * 0.25, t * 0.8), (1 - inset, t * (1 + dome * 0.15)),
            (0.55, t * (1 + dome * 0.75))]
    polar = sorted((math.atan2(p[1] - cy, p[0] - cx), math.hypot(p[0] - cx, p[1] - cy)) for p in pts)

    def top(x, y):
        a = math.atan2(y - cy, x - cx)
        R = min(polar, key=lambda q: abs((q[0] - a + math.pi) % (2 * math.pi) - math.pi))[1]
        s = min(1.0, math.hypot(x - cx, y - cy) / max(R, 1e-6))
        if s < 0.55:
            return z0 + t * (1 + dome * (1 - 0.25 * s / 0.55))
        if s < 1 - inset:
            f = (s - 0.55) / max(1e-6, 1 - inset - 0.55)
            return z0 + t * (1 + dome * (0.75 - 0.6 * f))
        return z0 + t * 0.9

    off = Vector((seed * 5.1, seed * 2.3, 0))
    bm = bmesh.new()
    rings = []
    for (s, z) in prof:
        ring = []
        for (x, y) in pts:
            px, py = cx + (x - cx) * s, cy + (y - cy) * s
            dz = rough * noise.noise(Vector((px * 40, py * 40, z * 40)) + off) if z > 0 else 0
            ring.append(bm.verts.new((px, py, z0 + z + dz)))
        rings.append(ring)
    lo = bm.verts.new((cx, cy, z0))
    hi = bm.verts.new((cx, cy, z0 + t * (1 + dome)))
    for i in range(n):
        bm.faces.new((lo, rings[0][(i + 1) % n], rings[0][i]))
        bm.faces.new((hi, rings[-1][i], rings[-1][(i + 1) % n]))
    for r0, r1 in zip(rings[:-1], rings[1:]):
        for i in range(n):
            bm.faces.new((r0[i], r0[(i + 1) % n], r1[(i + 1) % n], r1[i]))
    return _obj(name, bm, mat, c, 70), top


def prism(name, pts, h, mat, c, bevel=0.003, z0=0.0, segs=2):
    """An upright block with any outline (a wedge of cheese), its edges eased."""
    bm = bmesh.new()
    lo = [bm.verts.new((x, y, z0)) for (x, y) in pts]
    hi = [bm.verts.new((x, y, z0 + h)) for (x, y) in pts]
    n = len(pts)
    bm.faces.new(list(reversed(lo)))
    bm.faces.new(hi)
    for i in range(n):
        bm.faces.new((lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i]))
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=segs, profile=0.5, affect='EDGES')
    return _obj(name, bm, mat, c, 40)


def ground(obs):
    """Lowers (or lifts) these so the lowest point of them rests on z = 0."""
    lo = min(v.co.z for o in obs for v in o.data.vertices)
    for o in obs:
        for v in o.data.vertices:
            v.co.z -= lo
    return obs


def turn(obs, rz=0, rx=0, ry=0, pivot=(0, 0, 0)):
    for o in obs:
        tk.rot(o, rx=rx, ry=ry, rz=rz, pivot=pivot)
    return obs


def move(obs, d):
    d = Vector(d)
    for o in obs:
        for v in o.data.vertices:
            v.co += d
    return obs


def vessel(name, profile, outside, inside, c, r_in, segs=56, pleats=None):
    """A turned pan, pot, dish or bowl in one piece, wall and all: the profile runs from the middle of the underside,
    up the outside, over the rim and down to the middle of the inside. What faces inwards gets the inside's colour."""
    ob = tk.lathe(name, profile, (0, 0, 0), outside, c, segs=segs, pleats=pleats)
    ob.data.materials.append(inside)
    for poly in ob.data.polygons:
        x, y, z = poly.center
        r = math.hypot(x, y)
        n = poly.normal
        radial = (n.x * x + n.y * y) / max(r, 1e-6)
        if radial < -0.15 or (n.z > 0.3 and r < r_in):
            poly.material_index = 1
    return ob


def _ring(name, r, z, tube, mat, c, segs=8, steps=28):
    return tk.arc(name, (0, 0, z), r, 0, 360, tube, mat, c, plane='xy', steps=steps, segs=segs)


# ---------------------------------------------------------------------------------------------- vegetables

def food_tomato(tk):
    M, c = tk.mat, _c()
    red = M('food_tomato_red', '#E8493F', rough=0.3, paint=0.05, scale=6)
    green = M('food_leaf_green', '#5E9A47', rough=0.6, paint=0.06)
    tk.lathe('tomato', [(0, 0.004), (0.018, 0.0), (0.03, 0.008), (0.037, 0.026), (0.036, 0.042), (0.028, 0.055), (0.014, 0.0605), (0.005, 0.058), (0, 0.055)],
             (0, 0, 0), red, c, segs=40, pleats=(5, 0.035))
    for i in range(5):
        leaf = tk.loft_y('sepal', [(0.003, 0, 0.0595, 0.0028, 0.0009), (0.01, 0, 0.0606, 0.0036, 0.0009), (0.019, 0, 0.0592, 0.0022, 0.0007), (0.026, 0, 0.0566, 0.0004, 0.0004)],
                         green, c, n=8, p=2.0)
        tk.rot(leaf, rz=i * 72 + 12, pivot=(0, 0, 0))
    tk.tube_path('stalk', [(0, 0, 0.056), (0.0005, 0, 0.064), (0.003, 0.001, 0.071)], [0.0026, 0.0021, 0.0024], green, c, segs=8)


def food_onion(tk):
    M, c = tk.mat, _c()
    skin = M('food_onion_skin', '#D9A25A', rough=0.4, paint=0.09, scale=9)
    dry = M('food_onion_dry', '#B98A52', rough=0.7, paint=0.08)
    tk.lathe('onion', [(0, 0.003), (0.012, 0.0), (0.03, 0.009), (0.0405, 0.03), (0.0385, 0.05), (0.027, 0.066), (0.013, 0.076), (0.0065, 0.087), (0.004, 0.096), (0, 0.098)],
             (0, 0, 0), skin, c, segs=44, pleats=(11, 0.012))
    # the dried neck, twisted over
    tk.tube_path('neck', [(0, 0, 0.094), (0.002, 0.001, 0.102), (0.007, 0.003, 0.108), (0.012, 0.002, 0.109)], [0.0038, 0.003, 0.002, 0.0008], dry, c, segs=7)
    # the roots, a little tuft showing at the side of the base
    rnd = random.Random(3)
    for i in range(9):
        a = rnd.uniform(0, 6.28)
        tk.tube_path('root', [(0, 0, 0.004), (math.cos(a) * 0.008, math.sin(a) * 0.008, 0.0015), (math.cos(a) * 0.015, math.sin(a) * 0.015, 0.0008)], [0.0009, 0.0007, 0.0003], dry, c, segs=4)


def food_carrot(tk):
    M, c = tk.mat, _c()
    orange = M('food_carrot_orange', '#F28A2E', rough=0.55, paint=0.07, scale=8)
    line = M('food_carrot_line', '#D9741F', rough=0.6)
    green = M('food_leaf_green', '#5E9A47', rough=0.6, paint=0.06)
    P = [tk.loft_y('carrot', [(-0.095, 0, 0.004, 0.002, 0.002), (-0.085, 0, 0.0055, 0.0045, 0.0045), (-0.06, 0, 0.0085, 0.008, 0.008), (-0.02, 0.0006, 0.0125, 0.012, 0.012),
                              (0.03, -0.0004, 0.0158, 0.0155, 0.0155), (0.062, 0, 0.0172, 0.017, 0.017), (0.072, 0, 0.0172, 0.0155, 0.0155), (0.076, 0, 0.0172, 0.009, 0.009)],
                   orange, c, n=20, p=2.0)]
    # growth rings, faint and uneven
    for y, r, cz in ((-0.05, 0.0092, 0.0095), (-0.022, 0.012, 0.0124), (0.005, 0.0139, 0.0142), (0.034, 0.0158, 0.016), (0.055, 0.0168, 0.017)):
        P.append(tk.arc('ring', (0, y, cz), r, 20, 200, 0.0005, line, c, plane='xz', steps=12, segs=4))
    # the tops: stalks out of the crown, feathering into leaf
    rnd = random.Random(5)
    for i in range(7):
        dx = (i - 3) * 0.012 + rnd.uniform(-0.003, 0.003)
        up = rnd.uniform(0.004, 0.02)
        pts = [(dx * 0.1, 0.074, 0.0172), (dx * 0.35, 0.095, 0.0172 + up), (dx * 0.8, 0.125, 0.012 + up * 0.6), (dx * 1.1, 0.15, 0.004)]
        P.append(tk.tube_path('stalk', pts, [0.0022, 0.0018, 0.0014, 0.001], green, c, segs=6))
        for k, (f, w) in enumerate(((0.45, 0.008), (0.62, 0.011), (0.8, 0.012), (0.97, 0.009))):
            j = min(2, int(f * 3)); g = f * 3 - j
            a, b = Vector(pts[j]), Vector(pts[j + 1])
            q = a + (b - a) * g
            for side in (-1, 1):
                P.append(tk.blob('leaf', (q.x + side * w * 0.8, q.y + 0.004, max(0.0012, q.z)), (w, 0.0045, 0.0011), green, c, rz=side * 35, segs=8, rings=5))
    turn(P, rz=90)


def food_pepper(tk):
    M, c = tk.mat, _c()
    yellow = M('food_pepper_yellow', '#F2C230', rough=0.22, paint=0.05, scale=5)
    green = M('food_stem_green', '#6FA04A', rough=0.55, paint=0.05)
    body = tk.lathe('pepper', [(0, 0.012), (0.012, 0.004), (0.026, 0.001), (0.036, 0.008), (0.042, 0.03), (0.045, 0.058), (0.042, 0.078), (0.032, 0.09), (0.018, 0.09),
                               (0.008, 0.084), (0, 0.082)], (0, 0, 0), yellow, c, segs=48, pleats=(4, 0.075))
    _map(body, lambda p: (p.x * (1 + 0.5 * p.z), p.y * (1 - 0.4 * p.z) + 0.03 * p.z * p.z, p.z + 0.03 * p.x))      # nothing grown is quite upright
    tk.lathe('stem_base', [(0, 0.083), (0.012, 0.084), (0.0135, 0.087), (0.009, 0.091), (0.006, 0.094)], (0, 0, 0), green, c, segs=20, pleats=(5, 0.08), resample=3)
    tk.tube_path('stem', [(0, 0, 0.091), (0.0005, 0, 0.1), (0.003, 0.0005, 0.108), (0.008, 0.001, 0.113)], [0.0058, 0.005, 0.0052, 0.0062], green, c, segs=10)
    ground(list(c.objects))


def _mushroom(c, cap, stem, gill, s=1.0):
    P = [tk.lathe('stem', [(0, 0), (0.008 * s, 0), (0.0105 * s, 0.003 * s), (0.0095 * s, 0.012 * s), (0.0085 * s, 0.024 * s), (0.0085 * s, 0.03 * s)], (0, 0, 0), stem, c, segs=18),
         tk.lathe('gills', [(0.0085 * s, 0.0285 * s), (0.02 * s, 0.027 * s), (0.0275 * s, 0.0295 * s)], (0, 0, 0), gill, c, segs=28, pleats=(28, 0.02), resample=0),
         tk.lathe('cap', [(0.0265 * s, 0.028 * s), (0.0295 * s, 0.031 * s), (0.03 * s, 0.037 * s), (0.0265 * s, 0.046 * s), (0.018 * s, 0.053 * s), (0.008 * s, 0.0565 * s), (0, 0.057 * s)],
                  (0, 0, 0), cap, c, segs=28)]
    return P


def food_mushroom(tk):
    M, c = tk.mat, _c()
    cap = M('food_mushroom_cap', '#C8A27C', rough=0.6, paint=0.09, scale=10)
    stem = M('food_mushroom_stem', '#F1E7D6', rough=0.7, paint=0.05)
    gill = M('food_mushroom_gill', '#A98B70', rough=0.8)
    a = move(_mushroom(c, cap, stem, gill, 1.0), (-0.02, 0.006, 0))
    b = _mushroom(c, cap, stem, gill, 0.86)
    turn(b, rx=-96, rz=0, pivot=(0, 0, 0.03))
    turn(b, rz=-35)
    ground(b)
    move(b, (0.028, -0.012, 0))
    d = _mushroom(c, cap, stem, gill, 0.7)
    move(d, (0.012, 0.034, 0))


def food_potato(tk):
    M, c = tk.mat, _c()
    skin = M('food_potato_skin', '#C9A468', rough=0.85, paint=0.12, scale=14)
    eye = M('food_potato_eye', '#8E6B3F', rough=0.9)
    ob, at = lump('potato', (0.052, 0.036, 0.031), skin, c, seed=4, bump=0.13, freq=1.25, flat=0.1, segs=36, rings=20, grain=0.012)
    rnd = random.Random(8)
    for i in range(7):
        d = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(0.1, 1)))
        p = at(d)
        tk.blob('eye', p - d.normalized() * 0.0012, (0.003, 0.0022, 0.0016), eye, c, rz=rnd.uniform(0, 180), segs=8, rings=5)


def food_broccoli(tk):
    M, c = tk.mat, _c()
    stalk = M('food_broccoli_stalk', '#9CC27A', rough=0.6, paint=0.06)
    bud = M('food_broccoli_bud', '#4E8F45', rough=0.85, paint=0.12, scale=20)
    tk.lathe('stalk', [(0, 0), (0.015, 0), (0.017, 0.003), (0.0145, 0.022), (0.015, 0.045), (0.022, 0.062), (0.034, 0.074)], (0, 0, 0), stalk, c, segs=20, pleats=(7, 0.03))
    rnd = random.Random(2)
    n = 34
    for i in range(n):
        # florets over a dome, each on its own little branch
        f = (i + 0.5) / n
        th = math.acos(1 - f * 1.05)
        ph = i * 2.39996
        d = Vector((math.sin(th) * math.cos(ph), math.sin(th) * math.sin(ph), math.cos(th)))
        centre = Vector((0, 0, 0.078)) + Vector((d.x * 0.05, d.y * 0.05, d.z * 0.04))
        r = rnd.uniform(0.0125, 0.0165)
        fl, _ = lump('floret', (r, r, r * 0.9), bud, c, seed=i, bump=0.1, freq=5.0, flat=0.0, segs=12, rings=8, grain=0.05)
        move([fl], centre - Vector((0, 0, r * 0.9)))
        if th > 0.9:
            tk.tube_path('branch', [(d.x * 0.012, d.y * 0.012, 0.058), tuple(centre - d * r * 0.6)], [0.005, 0.0038], stalk, c, segs=6)


# ---------------------------------------------------------------------------------------------- egg, meat, fish

def food_egg(tk):
    M, c = tk.mat, _c()
    shell = M('food_egg_shell', '#E9C6A2', rough=0.5, paint=0.05, scale=30)
    tk.lathe('egg', [(0, 0), (0.0085, 0.0015), (0.0165, 0.009), (0.021, 0.02), (0.0222, 0.029), (0.0205, 0.04), (0.015, 0.05), (0.008, 0.0555), (0, 0.057)],
             (-0.0285, 0, 0.0222), shell, c, segs=28, axis='x', smooth_angle=85)


def food_chicken(tk):
    M, c = tk.mat, _c()
    meat = M('food_chicken_raw', '#F0BEAC', rough=0.35, paint=0.07, scale=9)
    fat = M('food_chicken_fat', '#F8E4D4', rough=0.4)
    ob, top = pillow('breast', [(-0.075, 0.0), (-0.06, 0.03), (-0.02, 0.046), (0.03, 0.04), (0.068, 0.018), (0.08, -0.004), (0.062, -0.026), (0.02, -0.04), (-0.03, -0.042), (-0.064, -0.026)],
                     0.02, meat, c, dome=0.55, inset=0.16, rough=0.0012, seed=1)
    # the tender, a smaller muscle lying along one side
    pillow('tender', [(-0.05, -0.05), (-0.02, -0.04), (0.03, -0.037), (0.058, -0.03), (0.05, -0.05), (0.01, -0.06), (-0.03, -0.062)], 0.012, meat, c, dome=0.5, inset=0.2)
    for pts in ([(-0.064, 0.01), (-0.05, 0.027), (-0.03, 0.036)], [(0.05, 0.022), (0.066, 0.008), (0.07, -0.006)]):
        tk.tube_path('fat', [(x, y, top(x, y) - 0.0006) for x, y in pts], [0.0012, 0.0022, 0.001], fat, c, segs=5)


def _rasher(name, mats, c, length=0.2, width=0.036, seed=0):
    """One rasher of streaky bacon: a thin strip, wavy along its length, striped lean and fat."""
    nx, ny, th = 40, 8, 0.0028
    rnd = random.Random(seed)
    ph = rnd.uniform(0, 6)
    stripes = [1, 0, 0, 1, 0, 0, 1, 1] if seed % 2 == 0 else [1, 1, 0, 0, 1, 0, 0, 1]
    bm = bmesh.new()

    def P(i, j, top):
        x = -length / 2 + length * i / nx
        y = -width / 2 + width * j / ny + 0.0022 * math.sin(x * 70 + ph) + 0.0012 * math.sin(x * 190 + ph * 2)
        z = 0.0034 * (math.sin(x * 62 + ph) * 0.5 + 0.5) * (0.5 + 0.5 * j / ny) + 0.0012 * math.sin(x * 140 + j)
        return (x, y, z + (th if top else 0))

    T = [[bm.verts.new(P(i, j, True)) for j in range(ny + 1)] for i in range(nx + 1)]
    B = [[bm.verts.new(P(i, j, False)) for j in range(ny + 1)] for i in range(nx + 1)]
    for i in range(nx):
        for j in range(ny):
            f = bm.faces.new((T[i][j], T[i + 1][j], T[i + 1][j + 1], T[i][j + 1])); f.material_index = stripes[j]
            f = bm.faces.new((B[i][j], B[i][j + 1], B[i + 1][j + 1], B[i + 1][j])); f.material_index = stripes[j]
    for i in range(nx):
        bm.faces.new((T[i][0], B[i][0], B[i + 1][0], T[i + 1][0])).material_index = stripes[0]
        bm.faces.new((T[i][ny], T[i + 1][ny], B[i + 1][ny], B[i][ny])).material_index = stripes[-1]
    for j in range(ny):
        bm.faces.new((T[0][j], T[0][j + 1], B[0][j + 1], B[0][j])).material_index = stripes[j]
        bm.faces.new((T[nx][j], B[nx][j], B[nx][j + 1], T[nx][j + 1])).material_index = stripes[j]
    return _obj(name, bm, mats, c, 60)


def food_bacon(tk):
    M, c = tk.mat, _c()
    lean = M('food_bacon_lean', '#D96A66', rough=0.4, paint=0.08, scale=12)
    fat = M('food_bacon_fat', '#F7E0D6', rough=0.35, paint=0.04)
    for i in range(3):
        r = _rasher('rasher', [lean, fat], c, seed=i)
        tk.rot(r, rz=(i - 1) * 4, pivot=(0, 0, 0))
        move([r], ((i - 1) * 0.006, (i - 1) * 0.027, i * 0.0022))


def food_fish(tk):
    M, c = tk.mat, _c()
    flesh = M('food_salmon', '#F4A27C', rough=0.35, paint=0.06, scale=10)
    line = M('food_salmon_line', '#FBD9C4', rough=0.4)
    skin = M('food_fish_skin', '#8E9AA6', rough=0.3, paint=0.08)
    out = [(-0.1, 0.004), (-0.08, 0.03), (-0.03, 0.04), (0.03, 0.036), (0.08, 0.024), (0.102, 0.008), (0.098, -0.012), (0.07, -0.027), (0.02, -0.036), (-0.04, -0.038), (-0.085, -0.026)]
    pillow('skin', [(x * 1.006, y * 1.012) for x, y in out], 0.003, skin, c, dome=0.0, inset=0.05)
    ob, top = pillow('fillet', out, 0.019, flesh, c, dome=0.35, inset=0.14, z0=0.0015)
    # the pale lines between the flakes, bowed the way they run in a fillet
    for i in range(9):
        x0 = -0.078 + i * 0.02
        pts = []
        for k in range(7):
            v = -1 + 2 * k / 6
            x = x0 + 0.012 * (1 - v * v)
            y = v * (0.031 - 0.008 * abs(x0) / 0.08)
            pts.append((x, y, top(x, y) + 0.0002))
        tk.tube_path('line', pts, 0.0007, line, c, segs=4)


def food_sausage(tk):
    M, c = tk.mat, _c()
    meat = M('food_sausage_raw', '#DC8E7F', rough=0.3, paint=0.08, scale=14)
    tie = M('food_sausage_tie', '#F1D9C9', rough=0.5)
    P = []
    for i in range(3):
        x = (i - 1) * 0.031
        bend = 0.004 if i != 1 else -0.003
        P.append(tk.loft_y('sausage', [(-0.064, x + bend, 0.0145, 0.003, 0.003), (-0.059, x + bend * 0.8, 0.0145, 0.0095, 0.0095), (-0.045, x + bend * 0.4, 0.0145, 0.0138, 0.0138),
                                       (0.0, x - bend * 0.4, 0.0145, 0.0145, 0.0145), (0.045, x + bend * 0.4, 0.0145, 0.0138, 0.0138), (0.059, x + bend * 0.8, 0.0145, 0.0095, 0.0095),
                                       (0.064, x + bend, 0.0145, 0.003, 0.003)], meat, c, n=18, p=2.0))
    # the twists of skin that link them
    P.append(tk.tube_path('link', [(-0.031 + 0.004, 0.064, 0.0145), (-0.018, 0.072, 0.013), (-0.003, 0.064, 0.0145)], 0.0022, tie, c, segs=6))
    P.append(tk.tube_path('link', [(-0.003, -0.064, 0.0145), (0.015, -0.072, 0.013), (0.031 + 0.004, -0.064, 0.0145)], 0.0022, tie, c, segs=6))
    turn(P, rz=90)


def food_steak(tk):
    M, c = tk.mat, _c()
    red = M('food_steak_red', '#B63A3C', rough=0.35, paint=0.1, scale=10)
    fat = M('food_steak_fat', '#F4E4D2', rough=0.4, paint=0.04)
    out = [(-0.085, 0.0), (-0.07, 0.036), (-0.03, 0.054), (0.02, 0.05), (0.06, 0.04), (0.085, 0.012), (0.08, -0.022), (0.05, -0.046), (0.0, -0.05), (-0.05, -0.044)]
    ob, top = pillow('steak', out, 0.021, red, c, dome=0.12, inset=0.1, rough=0.0008, seed=3)
    sm = _smooth_closed(out, 6)
    n = len(sm)
    rim = [sm[(i + 6) % n] for i in range(int(n * 0.55))]          # the strip of fat down one side
    tk.tube_path('fat', [(x * 1.0, y * 1.0, 0.0105) for x, y in rim], [0.004 + 0.006 * math.sin(math.pi * i / (len(rim) - 1)) for i in range(len(rim))], fat, c, segs=10)
    rnd = random.Random(6)
    for i in range(7):                                             # marbling
        x, y = rnd.uniform(-0.05, 0.05), rnd.uniform(-0.028, 0.03)
        a = rnd.uniform(0, 3.14)
        L = rnd.uniform(0.01, 0.022)
        pts = [(x + math.cos(a) * L * s + 0.003 * math.sin(s * 5), y + math.sin(a) * L * s) for s in (-1, -0.3, 0.4, 1)]
        tk.tube_path('marble', [(px, py, top(px, py) - 0.0003) for px, py in pts], [0.0004, 0.0011, 0.0009, 0.0004], fat, c, segs=4)


# ---------------------------------------------------------------------------------------------- dairy

def food_cheese(tk):
    M, c = tk.mat, _c()
    yellow = M('food_cheese_yellow', '#F7C948', rough=0.4, paint=0.05, scale=6)
    rind = M('food_cheese_rind', '#E59A33', rough=0.5, paint=0.05)
    wedge = prism('cheese', [(0.0, -0.065), (0.047, 0.045), (0.03, 0.052), (-0.03, 0.052), (-0.047, 0.045)], 0.052, yellow, c, bevel=0.0035)
    rnd = random.Random(4)
    holes = [((0.012, -0.02, 0.052), 0.009), ((-0.012, 0.012, 0.053), 0.007), ((0.02, 0.025, 0.052), 0.005), ((0.027, -0.004, 0.03), 0.008), ((0.012, -0.038, 0.016), 0.006),
             ((-0.029, 0.0, 0.02), 0.009), ((-0.014, -0.034, 0.038), 0.006), ((0.036, 0.02, 0.012), 0.005), ((-0.038, 0.024, 0.04), 0.006)]
    for p, r in holes:
        tk.cut(wedge, tk.blob('hole', p, (r, r, r), None, c, segs=14, rings=9))
    wedge.data.materials.clear(); wedge.data.materials.append(yellow)
    tk.autosmooth(wedge, 40)
    # the rind on the round back of the wheel it was cut from
    prism('rind', [(0.0475, 0.045), (0.0305, 0.0525), (-0.0305, 0.0525), (-0.0475, 0.045), (-0.0485, 0.0475), (-0.031, 0.0555), (0.031, 0.0555), (0.0485, 0.0475)], 0.052, rind, c, bevel=0.0008, segs=1)


def food_butter(tk):
    M, c = tk.mat, _c()
    butter = M('food_butter_yellow', '#F8E08A', rough=0.3, paint=0.03)
    paper = M('paper_butter_wrap', '#F6F0E2', rough=0.6, paint=0.03)
    foil = M('metal_butter_foil', '#E9CF8A', rough=0.3, paint=0.04)
    block = tk.box('butter', -0.05, -0.03, 0.001, 0.05, 0.03, 0.036, butter, c, bevel=0.004, segs=3)
    # the end already used: cut on a slant, with the knife's drag in it
    _map(block, lambda p: (p.x - max(0, p.x - 0.03) * (0.4 + 3 * (0.036 - p.z)), p.y, p.z))
    # the wrapper, opened out: under the block and folded back in four flaps (gold outside, paper inside)
    nx, ny = 30, 22
    for mat, dz in ((paper, 0.0006), (foil, 0.0)):
        bm = bmesh.new()
        V = []
        for i in range(nx + 1):
            row = []
            for j in range(ny + 1):
                x = -0.095 + 0.19 * i / nx
                y = -0.07 + 0.14 * j / ny
                ox, oy = max(0, abs(x) - 0.052), max(0, abs(y) - 0.032)
                d = max(ox, oy)
                z = dz + 0.55 * d + 0.004 * math.sin(x * 90) * (d > 0) * math.sin(y * 70) + (0.012 * d / 0.04 if ox > 0 and oy > 0 else 0)
                row.append(bm.verts.new((x - ox * 0.25 * (1 if x > 0 else -1), y - oy * 0.25 * (1 if y > 0 else -1), z)))
            V.append(row)
        for i in range(nx):
            for j in range(ny):
                bm.faces.new((V[i][j], V[i + 1][j], V[i + 1][j + 1], V[i][j + 1]))
        ob = _obj('wrap', bm, mat, c, 60)
        up = sum(poly.normal.z for poly in ob.data.polygons) > 0
        if up != (mat is paper):                                   # paper faces up, foil faces down
            for poly in ob.data.polygons:
                poly.flip()
            ob.data.update()
    ground(list(c.objects))


def food_milk(tk):
    M, c = tk.mat, _c()
    milk = M('ceramic_milk_bottle', '#FBF8F0', rough=0.12, paint=0.02)
    glass = M('ceramic_milk_glass', '#E4EEF0', rough=0.08, paint=0.02)
    cap = M('metal_milk_cap', '#8EC5E8', rough=0.3, paint=0.03)
    label = M('paper_milk_label', '#FFD1DC', rough=0.6, paint=0.03)
    tk.lathe('milk', [(0, 0.003), (0.03, 0.0), (0.038, 0.003), (0.0405, 0.012), (0.0405, 0.125), (0.038, 0.15), (0.03, 0.172), (0.0225, 0.186)], (0, 0, 0), milk, c, segs=36)
    tk.lathe('neck', [(0.0225, 0.186), (0.02, 0.198), (0.0195, 0.212), (0.0215, 0.217), (0.0225, 0.222), (0.021, 0.2265), (0.018, 0.2265)], (0, 0, 0), glass, c, segs=36)
    tk.lathe('cap', [(0, 0.2315), (0.012, 0.2318), (0.0205, 0.2305), (0.0232, 0.227), (0.0236, 0.219), (0.0228, 0.2165)], (0, 0, 0), cap, c, segs=36, pleats=(18, 0.018), resample=3)
    tk.lathe('label', [(0.0408, 0.05), (0.0411, 0.052), (0.0411, 0.103), (0.0408, 0.105)], (0, 0, 0), label, c, segs=36, resample=0)


# ---------------------------------------------------------------------------------------------- the dry shelf

def food_pasta(tk):
    M, c = tk.mat, _c()
    pasta = M('food_pasta_dry', '#EFD58A', rough=0.45, paint=0.05)
    band = M('paper_pasta_band', '#F7A9A0', rough=0.6, paint=0.03)
    twine = M('fabric_twine', '#C9A77C', rough=0.9)
    rnd = random.Random(1)
    sp = 0.0036
    P = []
    for q in range(-3, 4):
        for r in range(-3, 4):
            if abs(q + r) > 3:
                continue
            y = sp * (q + r / 2)
            z = sp * r * 0.866
            if rnd.random() < 0.06:
                continue
            a = -0.125 + rnd.uniform(-0.004, 0.004)
            b = 0.125 + rnd.uniform(-0.004, 0.004)
            P.append(tk.rod('strand', (a, y, z), (b, y, z), 0.00165, pasta, c, segs=6))
    R = sp * 3 + 0.003
    P.append(tk.lathe('band', [(R - 0.0004, -0.02), (R + 0.0002, -0.019), (R + 0.0002, 0.019), (R - 0.0004, 0.02)], (0, 0, 0), band, c, segs=24, axis='x', resample=0))
    for x in (-0.07, 0.074):
        P.append(tk.arc('twine', (x, 0, 0), R - 0.0006, 0, 360, 0.0011, twine, c, plane='yz', steps=20, segs=5))
    ground(P)


def food_rice(tk):
    M, c = tk.mat, _c()
    sack = M('fabric_burlap', '#C9A77C', rough=0.95, paint=0.12, scale=30)
    stripe = M('fabric_sack_stripe', '#9DBAD5', rough=0.95, paint=0.08, scale=30)
    rice = M('food_rice_white', '#F3EEDF', rough=0.7, paint=0.06, scale=60)
    twine = M('fabric_twine', '#C9A77C', rough=0.9)
    prof = [(0, 0.0), (0.045, 0.0), (0.06, 0.006), (0.067, 0.03), (0.066, 0.07), (0.06, 0.1), (0.053, 0.118), (0.055, 0.128), (0.06, 0.134), (0.0605, 0.139),
            (0.056, 0.141), (0.051, 0.136), (0.048, 0.126)]
    body = tk.lathe('sack', prof, (0, 0, 0), sack, c, segs=48, pleats=(13, 0.018))
    _map(body, lambda p: (p.x * (1 + 0.08 * math.sin(p.z * 40)), p.y * (0.9 + 0.05 * math.cos(p.z * 33)), p.z + 0.004 * math.sin(p.x * 50) * (p.z > 0.1)))      # slumped, as a full sack is
    st = tk.lathe('stripe', [(0.0668, 0.046), (0.0676, 0.048), (0.0674, 0.062), (0.0666, 0.064)], (0, 0, 0), stripe, c, segs=48, pleats=(13, 0.018), resample=0, closed=True)
    _map(st, lambda p: (p.x * (1 + 0.08 * math.sin(p.z * 40)), p.y * (0.9 + 0.05 * math.cos(p.z * 33)), p.z))
    heap = tk.lathe('rice', [(0.05, 0.122), (0.046, 0.128), (0.03, 0.134), (0.012, 0.137), (0, 0.1375)], (0, 0, 0), rice, c, segs=40)
    _map(heap, lambda p: (p.x, p.y * 0.9, p.z + 0.0012 * noise.noise(Vector((p.x * 400, p.y * 400, 0)))))
    # the twine it was tied with, left hanging from the rolled top
    tk.tube_path('twine', [(0.058, -0.012, 0.136), (0.066, -0.016, 0.125), (0.07, -0.012, 0.1), (0.069, -0.016, 0.08)], 0.0012, twine, c, segs=5)


def food_bread(tk):
    M, c = tk.mat, _c()
    crust = M('food_bread_crust', '#C98F4A', rough=0.7, paint=0.14, scale=9)
    side = M('food_bread_side', '#E2B373', rough=0.75, paint=0.1, scale=9)
    cut = M('food_bread_slash', '#F1DCB0', rough=0.8, paint=0.05)
    P = [tk.loft_y('loaf', [(-0.118, 0, 0.036, 0.03, 0.028), (-0.112, 0, 0.04, 0.046, 0.039), (-0.09, 0, 0.041, 0.051, 0.041), (0.0, 0, 0.041, 0.052, 0.041),
                            (0.09, 0, 0.041, 0.051, 0.041), (0.112, 0, 0.04, 0.046, 0.039), (0.118, 0, 0.036, 0.03, 0.028)], side, c, n=28, p=4.0),
         tk.loft_y('crown', [(-0.12, 0, 0.07, 0.02, 0.012), (-0.112, 0, 0.076, 0.045, 0.026), (-0.08, 0, 0.081, 0.057, 0.033), (-0.02, 0, 0.085, 0.059, 0.037), (0.04, 0, 0.084, 0.059, 0.036),
                             (0.09, 0, 0.08, 0.056, 0.032), (0.113, 0, 0.075, 0.044, 0.025), (0.121, 0, 0.07, 0.02, 0.012)], crust, c, n=28, p=2.2)]
    _map(P[1], lambda p: (p.x, p.y, p.z + 0.0025 * noise.noise(Vector((p.x * 30, p.y * 30, 1.7)))))
    for y, zt in ((-0.07, 0.1135), (-0.025, 0.119), (0.02, 0.118), (0.065, 0.114)):      # where the baker slashed it, opened in the oven
        s = tk.loft_y('slash', [(-0.03, 0, 0, 0.0006, 0.0006), (-0.015, 0, 0, 0.005, 0.0022), (0.0, 0, 0, 0.0065, 0.0028), (0.015, 0, 0, 0.005, 0.0022), (0.03, 0, 0, 0.0006, 0.0006)],
                      cut, c, n=10, p=2.0)
        tk.rot(s, rz=62, pivot=(0, 0, 0))
        _map(s, lambda p, y=y, zt=zt: (p.x, p.y + y, p.z + zt - 5.5 * p.x * p.x))
        P.append(s)
    turn(P, rz=90)


def food_flour(tk):
    M, c = tk.mat, _c()
    bag = M('paper_flour_bag', '#F6EFE2', rough=0.8, paint=0.05, scale=12)
    band = M('paper_flour_band', '#FFCFA8', rough=0.8, paint=0.04)
    mark = M('paper_flour_mark', '#E9A46B', rough=0.8)
    body = tk.loft('bag', [((0, 0, 0), 0.044, 0.029), ((0, 0, 0.006), 0.048, 0.033), ((0, 0, 0.06), 0.0485, 0.034), ((0, 0, 0.112), 0.047, 0.032), ((0, 0, 0.132), 0.045, 0.02),
                           ((0, 0, 0.146), 0.044, 0.007), ((0, 0, 0.15), 0.044, 0.0045)], bag, c, n=36, p=4.5)
    _map(body, lambda p: (p.x + 0.0015 * math.sin(p.z * 70 + p.y * 40), p.y + 0.002 * math.sin(p.z * 55 + p.x * 60) * (1 if abs(p.y) > 0.02 else 0.3), p.z))      # paper, filled: never flat
    # the top rolled over twice and pressed down
    roll = tk.loft_y('roll', [(-0.0445, 0, 0.152, 0.0075, 0.0062), (-0.03, 0, 0.1525, 0.008, 0.0066), (0.03, 0, 0.1525, 0.008, 0.0066), (0.0445, 0, 0.152, 0.0075, 0.0062)], bag, c, n=14, p=2.6)
    tk.rot(roll, rz=90, pivot=(0, 0, 0))
    bd = tk.loft('band', [((0, 0, 0.034), 0.0489, 0.0344), ((0, 0, 0.06), 0.0491, 0.0346), ((0, 0, 0.086), 0.0486, 0.0339)], band, c, n=36, p=4.5)
    # an ear of wheat on the band
    for i in range(5):
        for s in (-1, 1):
            tk.blob('grain', (s * 0.0042, -0.0349, 0.05 + i * 0.006), (0.0034, 0.0008, 0.0046), mark, c, ry=s * 28, segs=8, rings=5)
    tk.rod('stem', (0, -0.0349, 0.04), (0, -0.0349, 0.08), 0.0007, mark, c, segs=4)
    tk.blob('grain', (0, -0.0349, 0.0815), (0.003, 0.0008, 0.0046), mark, c, segs=8, rings=5)


def food_sugar(tk):
    M, c = tk.mat, _c()
    blue = M('ceramic_sugar_blue', '#BFDDF0', rough=0.2, paint=0.03)
    white = M('ceramic_sugar_white', '#FBF8F2', rough=0.2, paint=0.02)
    wood = M('wood_sugar_lid', '#D9B38C', rough=0.6, paint=0.08, scale=3)
    cube = M('food_sugar_white', '#FDFBF5', rough=0.8, paint=0.03)
    tk.lathe('jar', [(0, 0.002), (0.034, 0.0), (0.042, 0.003), (0.046, 0.012), (0.047, 0.05), (0.0455, 0.085), (0.042, 0.096), (0.0425, 0.101), (0.04, 0.102), (0.039, 0.098)],
             (0, 0, 0), blue, c, segs=40)
    tk.lathe('band', [(0.0465, 0.033), (0.0477, 0.035), (0.0477, 0.057), (0.0468, 0.059)], (0, 0, 0), white, c, segs=40, resample=0, closed=True)
    tk.lathe('lid', [(0, 0.1), (0.041, 0.1), (0.0445, 0.102), (0.045, 0.106), (0.042, 0.11), (0.02, 0.113), (0.009, 0.115), (0.008, 0.12), (0.012, 0.125), (0.012, 0.129), (0.007, 0.133),
                     (0, 0.134)], (0, 0, 0), wood, c, segs=32)
    # two lumps left beside it
    for (x, y, rz) in ((0.062, -0.02, 20), (0.071, 0.002, -35)):
        b = tk.box('lump', -0.006, -0.006, 0, 0.006, 0.006, 0.011, cube, c, bevel=0.0012, segs=2)
        tk.rot(b, rz=rz, pivot=(0, 0, 0))
        move([b], (x, y, 0))


def food_chocolate(tk):
    M, c = tk.mat, _c()
    choc = M('food_chocolate_brown', '#6B4226', rough=0.3, paint=0.05)
    foil = M('metal_choc_foil', '#EAD9A6', rough=0.28, paint=0.05)
    sleeve = M('paper_choc_sleeve', '#F4A7B9', rough=0.6, paint=0.03)
    P = [tk.box('bar', -0.075, -0.035, 0.0005, 0.075, 0.035, 0.0045, choc, c, bevel=0.0012, segs=2)]
    for i in range(6):
        for j in range(3):
            x0 = -0.075 + i * 0.025 + 0.0012
            y0 = -0.035 + j * 0.0233 + 0.0012
            b = tk.box('square', x0, y0, 0.003, x0 + 0.0226, y0 + 0.0209, 0.0092, choc, c, bevel=0.0028, segs=2)
            P.append(b)
    # a corner already broken off
    for o in P[1:]:
        cx = sum(v.co.x for v in o.data.vertices) / len(o.data.vertices)
        cy = sum(v.co.y for v in o.data.vertices) / len(o.data.vertices)
        if cx > 0.05 and cy > 0.012:
            move([o], (0.012, 0.006, -0.0025)); tk.rot(o, rz=-14)
    _map(P[0], lambda p: (min(p.x, 0.05 + (0.025 if p.y < 0.0115 else 0) + 0.0015 * math.sin(p.y * 900)), p.y, p.z))
    # foil peeled back from the open end, and the paper sleeve over it
    nx, ny = 26, 12
    bm = bmesh.new()
    V = []
    for i in range(nx + 1):
        row = []
        for j in range(ny + 1):
            u = i / nx
            x = -0.08 + 0.09 * u
            y = -0.038 + 0.076 * j / ny
            edge = min(j, ny - j) == 0
            z = 0.0102 + 0.0008 * math.sin(x * 500 + j) * (u > 0.75) + 0.006 * max(0, u - 0.8) / 0.2 * (1 + 0.5 * math.sin(j * 1.3))
            row.append(bm.verts.new((x, y, 0.0 if edge and u < 0.82 else z)))
        V.append(row)
    for i in range(nx):
        for j in range(ny):
            bm.faces.new((V[i][j], V[i + 1][j], V[i + 1][j + 1], V[i][j + 1]))
    _obj('foil', bm, foil, c, 50)
    tk.box('foil_end', -0.0812, -0.038, 0, -0.08, 0.038, 0.0102, foil, c)
    sl = tk.loft_y('sleeve', [(-0.0725, 0, 0.0052, 0.0392, 0.0058), (-0.02, 0, 0.0052, 0.0392, 0.0058)], sleeve, c, n=28, p=7.0, resample=0)
    _map(sl, lambda p: (p.y, p.x, p.z))      # (built along y, laid along the bar)


def _strawberry(c, red, green, seed):
    rnd = random.Random(seed)
    s = rnd.uniform(0.88, 1.12)
    P = [tk.lathe('berry', [(0, 0), (0.005 * s, 0.002 * s), (0.0115 * s, 0.011 * s), (0.0152 * s, 0.021 * s), (0.0148 * s, 0.027 * s), (0.01 * s, 0.031 * s), (0, 0.0315 * s)],
                  (0, 0, 0), red, c, segs=14, pleats=(3, 0.04))]
    for i in range(6):
        leaf = tk.loft_y('sepal', [(0.001, 0, 0.0318 * s, 0.002, 0.0006), (0.006, 0, 0.0326 * s, 0.003, 0.0006), (0.013, 0, 0.0305 * s, 0.0004, 0.0004)], green, c, n=6, p=2.0, resample=0)
        tk.rot(leaf, rz=i * 60 + seed * 13, pivot=(0, 0, 0))
        P.append(leaf)
    return P


def food_strawberry(tk):
    M, c = tk.mat, _c()
    red = M('food_strawberry_red', '#E63950', rough=0.3, paint=0.08, scale=40)
    green = M('food_leaf_green', '#5E9A47', rough=0.6, paint=0.06)
    card = M('paper_punnet', '#A9D3A0', rough=0.85, paint=0.06, scale=10)
    # the punnet: pressed card, sides leaning out, a rolled lip
    outer = tk.loft('punnet', [((0, 0, 0), 0.056, 0.038), ((0, 0, 0.003), 0.058, 0.04), ((0, 0, 0.04), 0.066, 0.047), ((0, 0, 0.042), 0.0675, 0.0485)], card, c, n=40, p=5.0)
    inner = tk.loft('hollow', [((0, 0, 0.003), 0.0555, 0.0375), ((0, 0, 0.04), 0.0642, 0.0452), ((0, 0, 0.06), 0.066, 0.047)], None, c, n=40, p=5.0)
    tk.cut(outer, inner)
    outer.data.materials.clear(); outer.data.materials.append(card)
    rnd = random.Random(9)
    spots = [(-0.04, -0.02, 0.004), (-0.013, -0.022, 0.004), (0.014, -0.02, 0.004), (0.04, -0.021, 0.004), (-0.04, 0.019, 0.004), (-0.013, 0.021, 0.004), (0.015, 0.02, 0.004),
             (0.041, 0.018, 0.004), (-0.027, 0.0, 0.021), (0.0, -0.002, 0.022), (0.027, 0.001, 0.021), (-0.012, 0.014, 0.03), (0.014, -0.012, 0.031)]
    for i, (x, y, z) in enumerate(spots):
        P = _strawberry(c, red, green, i)
        turn(P, rx=rnd.uniform(-70, 70) + (180 if i % 4 == 3 else 0) * 0, ry=rnd.uniform(-60, 60), rz=rnd.uniform(0, 360), pivot=(0, 0, 0.016))
        move(P, (x, y, z))


def food_banana(tk):
    M, c = tk.mat, _c()
    yellow = M('food_banana_yellow', '#F6E27A', rough=0.45, paint=0.06, scale=7)
    brown = M('food_banana_brown', '#6B5335', rough=0.7)
    R = 0.115
    path, w = [], []
    widths = [0.0045, 0.0052, 0.011, 0.0152, 0.017, 0.0175, 0.017, 0.0155, 0.012, 0.0065, 0.004]
    for i, wd in enumerate(widths):
        a = math.radians(-52 + 104 * i / (len(widths) - 1))
        path.append((0, R * math.sin(a), R - R * math.cos(a)))
        w.append(wd)
    P = [K.sweep('banana', path, w, [x * 0.94 for x in w], yellow, c, n=20, p=3.1, resample=4)]
    a0 = math.radians(-52); a1 = math.radians(52)
    P.append(K.sweep('stem', [(0, R * math.sin(a0) - 0.012, R - R * math.cos(a0) + 0.01), (0, R * math.sin(a0) - 0.004, R - R * math.cos(a0) + 0.0035), (0, R * math.sin(a0) + 0.003, R - R * math.cos(a0) - 0.002)],
                     [0.0046, 0.0044, 0.0046], [0.0044, 0.0042, 0.0044], brown, c, n=10, p=2.6, resample=0))
    P.append(tk.blob('tip', (0, R * math.sin(a1) + 0.0015, R - R * math.cos(a1) + 0.001), (0.0036, 0.003, 0.0036), brown, c, segs=8, rings=6))
    turn(P, ry=90)
    turn(P, rz=90)
    ground(P)


def food_apple(tk):
    M, c = tk.mat, _c()
    red = M('food_apple_red', '#D94F45', rough=0.25, paint=0.1, scale=5)
    brown = M('food_apple_stalk', '#7A5A3A', rough=0.8)
    green = M('food_leaf_green', '#5E9A47', rough=0.6, paint=0.06)
    body = tk.lathe('apple', [(0, 0.009), (0.007, 0.004), (0.016, 0.0), (0.028, 0.004), (0.0375, 0.022), (0.04, 0.042), (0.035, 0.06), (0.024, 0.07), (0.012, 0.0705), (0.005, 0.066), (0, 0.062)],
                    (0, 0, 0), red, c, segs=44, pleats=(5, 0.018))
    _map(body, lambda p: (p.x * (1 + 0.4 * p.z) + 0.03 * p.z * p.z, p.y, p.z + 0.04 * p.x))
    tk.tube_path('stalk', [(0.0, 0, 0.061), (0.001, 0, 0.072), (0.004, 0.001, 0.082), (0.008, 0.002, 0.087)], [0.0014, 0.0012, 0.0013, 0.0019], brown, c, segs=7)
    leaf = tk.loft_y('leaf', [(0.0, 0, 0, 0.0005, 0.0004), (0.008, 0, 0.001, 0.007, 0.0007), (0.018, 0, 0.0012, 0.0085, 0.0007), (0.028, 0, 0.0003, 0.005, 0.0006), (0.034, 0, -0.001, 0.0005, 0.0004)],
                     green, c, n=10, p=2.0)
    _map(leaf, lambda p: (p.x, p.y, p.z + 6.0 * p.x * p.x))
    tk.rot(leaf, rx=-20, rz=-70, pivot=(0, 0, 0))
    move([leaf], (0.003, 0.0, 0.076))
    ground(list(c.objects))


# ---------------------------------------------------------------------------------------------- chopped

def food_bits(tk):
    """A little heap of something chopped: plain, so the game can give it the colour of what it was."""
    M, c = tk.mat, _c()
    plain = M('food_plain', '#FFFFFF', rough=0.5, paint=0.0)
    rnd = random.Random(12)
    for i in range(26):
        layer = 0 if i < 15 else 1 if i < 23 else 2
        rad = (0.042, 0.026, 0.01)[layer]
        a = rnd.uniform(0, 6.283)
        d = math.sqrt(rnd.random()) * rad
        x, y, z = math.cos(a) * d, math.sin(a) * d * 0.85, layer * 0.0085
        if i % 3 == 0:
            ob = tk.lathe('slice', [(0, 0), (0.0105, 0), (0.0118, 0.0016), (0.0108, 0.0036), (0, 0.004)], (0, 0, 0), plain, c, segs=12, pleats=(5, 0.05), resample=0)
            tk.rot(ob, rx=rnd.uniform(-22, 22), ry=rnd.uniform(-22, 22), rz=rnd.uniform(0, 360), pivot=(0, 0, 0))
        else:
            s = rnd.uniform(0.0095, 0.013)
            ob = tk.box('dice', -s / 2, -s * 0.45, 0, s / 2, s * 0.45, s * 0.8, plain, c, bevel=0.0016, segs=2)
            _map(ob, lambda p, k=rnd.uniform(-0.25, 0.25): (p.x + k * p.z, p.y, p.z))
            tk.rot(ob, rx=rnd.uniform(-30, 30) if layer else 0, ry=rnd.uniform(-30, 30) if layer else 0, rz=rnd.uniform(0, 360), pivot=(0, 0, 0))
        move([ob], (x, y, z))
    ground(list(c.objects))


# ---------------------------------------------------------------------------------------------- pans and plates

def _handle(c, wood, steel, z, y0, length, lift):
    """A long wooden handle on a steel tang, out towards the front."""
    P = [tk.loft_y('tang', [(-y0 - 0.05, 0, z + lift * 0.3, 0.0075, 0.0035), (-y0 - 0.02, 0, z + lift * 0.1, 0.009, 0.0038), (-y0 + 0.003, 0, z, 0.012, 0.0045)], steel, c, n=12, p=3.0, resample=0),
         tk.loft_y('handle', [(-y0 - length, 0, z + lift, 0.0085, 0.0065), (-y0 - length + 0.012, 0, z + lift, 0.0135, 0.0095), (-y0 - length * 0.6, 0, z + lift * 0.86, 0.0128, 0.009),
                              (-y0 - 0.075, 0, z + lift * 0.5, 0.0105, 0.008), (-y0 - 0.04, 0, z + lift * 0.26, 0.0098, 0.0072)], wood, c, n=16, p=2.6),
         tk.rod('rivet', (0, -y0 - 0.002, z - 0.004), (0, -y0 - 0.002, z + 0.0052), 0.0028, steel, c, segs=8)]
    # the hole it hangs by
    hole = tk.rod('hole', (0, -y0 - length + 0.016, z + lift - 0.03), (0, -y0 - length + 0.016, z + lift + 0.03), 0.0038, None, c, segs=10)
    tk.cut(P[1], hole)
    P[1].data.materials.clear(); P[1].data.materials.append(wood)
    return P


def cook_pan(tk):
    M, c = tk.mat, _c()
    enamel = M('enamel_pan_peach', '#F4A990', rough=0.3, paint=0.04)
    dark = M('metal_pan_inside', '#3B3638', rough=0.5, paint=0.05)
    steel = M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03)
    wood = M('wood_handle_honey', '#D9A066', rough=0.55, paint=0.08, scale=2)
    vessel('pan', [(0, 0.0012), (0.09, 0.0), (0.104, 0.001), (0.113, 0.006), (0.126, 0.036), (0.1305, 0.0445), (0.1335, 0.0462), (0.133, 0.0478), (0.1305, 0.0478), (0.128, 0.045),
                   (0.1235, 0.037), (0.111, 0.0095), (0.103, 0.0062), (0, 0.006)], enamel, dark, c, 0.1315)
    _handle(c, wood, steel, 0.04, 0.128, 0.2, 0.022)
    K.centre(0, 0)
    K.mark('floor', (0, 0, 0.006))
    K.mark('rim', (0.118, 0, 0.046))


def cook_pot(tk):
    M, c = tk.mat, _c()
    enamel = M('enamel_pot_mint', '#A8D8C8', rough=0.3, paint=0.04)
    cream = M('enamel_pot_cream', '#F7F1E6', rough=0.3, paint=0.03)
    steel = M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03)
    wood = M('wood_handle_honey', '#D9A066', rough=0.55, paint=0.08, scale=2)
    vessel('pot', [(0, 0.0012), (0.075, 0.0), (0.088, 0.0015), (0.094, 0.008), (0.097, 0.05), (0.098, 0.098), (0.1005, 0.1035), (0.1035, 0.105), (0.103, 0.1068), (0.1, 0.1068),
                   (0.0965, 0.1035), (0.095, 0.098), (0.094, 0.05), (0.091, 0.01), (0.085, 0.0055), (0, 0.005)], enamel, cream, c, 0.0985)
    # a pouring lip pressed into the rim on the left
    for o in list(c.objects):
        _map(o, lambda p: (p.x - 0.009 * max(0, (p.z - 0.085) / 0.022) * max(0, -p.x / 0.1) ** 6, p.y, p.z))
    _handle(c, wood, steel, 0.09, 0.097, 0.18, 0.012)
    K.centre(0, 0)
    K.mark('floor', (0, 0, 0.005))
    K.mark('rim', (0.094, 0, 0.1))


def cook_dish(tk):
    M, c = tk.mat, _c()
    pink = M('ceramic_dish_pink', '#F6B8C2', rough=0.2, paint=0.04)
    cream = M('ceramic_dish_cream', '#FBF3E8', rough=0.2, paint=0.03)
    fl = (28, 0.018)
    vessel('dish', [(0, 0.002), (0.09, 0.0), (0.104, 0.002), (0.112, 0.008), (0.126, 0.05), (0.131, 0.058), (0.1355, 0.06), (0.135, 0.0625), (0.1315, 0.0625), (0.1275, 0.058),
                    (0.1225, 0.05), (0.109, 0.011), (0.1, 0.0072), (0, 0.007)], pink, cream, c, 0.127, segs=84, pleats=fl)
    for s in (-1, 1):                                              # two ears to lift it by
        ear, _ = pillow('ear', [(s * 0.126, -0.036), (s * 0.15, -0.027), (s * 0.158, 0.0), (s * 0.15, 0.027), (s * 0.126, 0.036), (s * 0.12, 0.0)], 0.007, pink, c, dome=0.2, inset=0.12, z0=0.053)
    K.mark('floor', (0, 0, 0.007))
    K.mark('rim', (0.115, 0, 0.058))


def cook_plate(tk):
    M, c = tk.mat, _c()
    cream = M('ceramic_plate_cream', '#FBF6EC', rough=0.18, paint=0.02)
    pink = M('ceramic_plate_pink', '#F6B8C2', rough=0.18, paint=0.03)
    tk.lathe('plate', [(0, 0.0015), (0.055, 0.0015), (0.058, 0.0), (0.072, 0.0), (0.08, 0.003), (0.097, 0.009), (0.124, 0.0158), (0.1275, 0.018), (0.1262, 0.0198), (0.122, 0.0192),
                       (0.096, 0.0132), (0.083, 0.008), (0.074, 0.006), (0, 0.006)], (0, 0, 0), cream, c, segs=64)
    tk.lathe('band', [(0.112, 0.01705), (0.1215, 0.01935), (0.1215, 0.0196), (0.112, 0.0173)], (0, 0, 0), pink, c, segs=64, resample=0, closed=True)
    tk.lathe('line', [(0.1, 0.0143), (0.103, 0.01505), (0.103, 0.0153), (0.1, 0.01455)], (0, 0, 0), pink, c, segs=64, resample=0, closed=True)
    K.mark('floor', (0, 0, 0.006))
    K.mark('rim', (0.085, 0, 0.012))


def cook_bowl(tk):
    M, c = tk.mat, _c()
    cream = M('ceramic_plate_cream', '#FBF6EC', rough=0.18, paint=0.02)
    mint = M('ceramic_bowl_mint', '#B9E0D2', rough=0.18, paint=0.03)
    vessel('bowl', [(0, 0.002), (0.024, 0.002), (0.026, 0.0), (0.033, 0.0), (0.036, 0.004), (0.052, 0.02), (0.07, 0.044), (0.0765, 0.06), (0.0762, 0.0625), (0.0738, 0.0622), (0.0728, 0.059),
                    (0.0665, 0.044), (0.049, 0.021), (0.034, 0.0095), (0.02, 0.0072), (0, 0.007)], mint, cream, c, 0.073, segs=52)
    K.mark('floor', (0, 0, 0.007))
    K.mark('rim', (0.062, 0, 0.045))


def _knife(c, at=(0, 0, 0)):
    """A cook's knife in the pose it cuts in: upright on its edge, long along x, the edge on z = 0 and its middle at
    x = 0 (the handle to the right). Returns its objects."""
    M = tk.mat
    steel = M('metal_knife_blade', '#D5D9DE', rough=0.2, paint=0.03)
    wood = M('wood_knife_handle', '#7A4F36', rough=0.5, paint=0.1, scale=3)
    brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
    prof = [(-0.105, 0.021), (-0.095, 0.011), (-0.075, 0.004), (-0.045, 0.0008), (0.0, 0.0), (0.066, 0.0), (0.07, 0.004), (0.07, 0.04), (0.02, 0.0405), (-0.04, 0.038), (-0.085, 0.03)]
    blade = prism('blade', prof, 0.0022, steel, c, bevel=0.0, z0=-0.0011)
    _map(blade, lambda p: (p.x, p.z * min(1.0, 0.12 + p.y / 0.016) * min(1.0, 0.25 + (p.x + 0.105) / 0.05), p.y))      # ground thin to the edge and the point
    P = [blade,
         tk.box('bolster', 0.068, -0.0075, 0.006, 0.08, 0.0075, 0.04, steel, c, bevel=0.003, segs=2)]
    h = tk.loft_y('handle', [(0.078, 0, 0.023, 0.0072, 0.016), (0.1, 0, 0.022, 0.0082, 0.0158), (0.14, 0, 0.021, 0.0086, 0.0165), (0.175, 0, 0.0195, 0.0082, 0.018), (0.186, 0, 0.019, 0.006, 0.015)],
                  wood, c, n=18, p=2.8)
    _map(h, lambda p: (p.y, p.x, p.z))
    P.append(h)
    for x in (0.1, 0.13, 0.16):
        P.append(tk.rod('rivet', (x, -0.0088, 0.0215), (x, 0.0088, 0.0215), 0.0026, brass, c, segs=8))
    move(P, at)
    return P


def cook_board(tk):
    M, c = tk.mat, _c()
    beech = M('wood_board_beech', '#E3BE8C', rough=0.6, paint=0.09, scale=2)
    groove = M('wood_board_groove', '#C79B66', rough=0.7)
    out = [(-0.18, -0.105), (-0.172, -0.12), (0.12, -0.12), (0.14, -0.112), (0.15, -0.05), (0.205, -0.04), (0.222, 0.0), (0.205, 0.04), (0.15, 0.05), (0.14, 0.112), (0.12, 0.12),
           (-0.172, 0.12), (-0.18, 0.105)]
    board, _ = pillow('board', out, 0.017, beech, c, dome=0.0, inset=0.03, k=5)
    hole = tk.rod('hole', (0.196, 0, -0.01), (0.196, 0, 0.04), 0.0095, None, c, segs=20)
    tk.cut(board, hole)
    board.data.materials.clear(); board.data.materials.append(beech)
    # the channel that catches the juice
    loop = _smooth_closed([(-0.16, -0.095), (-0.15, -0.103), (0.115, -0.103), (0.126, -0.095), (0.126, 0.095), (0.115, 0.103), (-0.15, 0.103), (-0.16, 0.095)], 4)
    tk.tube_path('groove', [(x, y, 0.0168) for x, y in loop], 0.0016, groove, c, segs=6, closed=True)
    knife = _knife(c, (-0.02, 0, 0.05))
    K.piece('knife', knife, origin=(-0.02, 0, 0.05), rest=(-0.03, 0.058, 0.0172 + 0.009), rest_rot=(-90, 0, 0))


def delivery_crate(tk):
    M, c = tk.mat, _c()
    pine = M('wood_crate_pine', '#E2C192', rough=0.8, paint=0.12, scale=2)
    end = M('wood_crate_end', '#D4AE7C', rough=0.8, paint=0.12, scale=2)
    mint = M('paint_crate_mint', '#B9E0D2', rough=0.6, paint=0.06)
    rope = M('fabric_twine', '#C9A77C', rough=0.9)
    W, D, H, fl = 0.28, 0.19, 0.25, 0.045
    rnd = random.Random(7)

    def slat(name, x0, y0, z0, x1, y1, z1, m):
        b = tk.box(name, x0, y0, z0, x1, y1, z1, m, c, bevel=0.0025, segs=2)
        k = rnd.uniform(-0.0012, 0.0012)
        _map(b, lambda p: (p.x, p.y, p.z + k * (p.x / W)))          # sawn boards, none quite square
        return b

    for y in (-D + 0.03, D - 0.03):                                 # two runners it stands on
        slat('runner', -W, y - 0.02, 0, W, y + 0.02, fl, end)
    for i in range(5):                                              # the floor
        y0 = -D + 0.004 + i * (2 * D - 0.008) / 5
        slat('floor', -W + 0.004, y0 + 0.002, fl, W - 0.004, y0 + (2 * D - 0.008) / 5 - 0.002, fl + 0.014, pine)
    for sx in (-1, 1):
        for sy in (-1, 1):                                          # corner posts, inside
            slat('post', sx * (W - 0.012) - 0.011, sy * (D - 0.012) - 0.011, fl + 0.014, sx * (W - 0.012) + 0.011, sy * (D - 0.012) + 0.011, H - 0.004, end)
    zs = [(fl + 0.004, fl + 0.066), (fl + 0.076, fl + 0.136), (fl + 0.146, H)]
    for k, (z0, z1) in enumerate(zs):
        m = mint if k == 2 else pine
        for sy in (-1, 1):                                          # long sides
            slat('side', -W, sy * D - (0.012 if sy > 0 else 0), z0, W, sy * D + (0.012 if sy < 0 else 0), z1, m)
        for sx in (-1, 1):                                          # ends, with a hand hole in the top board
            b = slat('end', sx * W - (0.012 if sx > 0 else 0), -D + 0.012, z0, sx * W + (0.012 if sx < 0 else 0), D - 0.012, z1, m)
            if k == 2:
                hole = tk.loft_y('hole', [(-0.045, 0, 0, 0.03, 0.014), (0.045, 0, 0, 0.03, 0.014)], None, c, n=20, p=2.6, resample=0)
                _map(hole, lambda p, sx=sx: (sx * W + (p.x * 0.5), p.y * 1.0, (z0 + z1) / 2 + p.z))
                tk.cut(b, hole)
                b.data.materials.clear(); b.data.materials.append(m)
    # nail heads
    steel = M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03)
    for (z0, z1) in zs:
        for sx in (-1, 1):
            for sy in (-1, 1):
                tk.blob('nail', (sx * (W - 0.014), sy * (D + 0.0002), (z0 + z1) / 2), (0.003, 0.0012, 0.003), steel, c, segs=8, rings=4)


# ---------------------------------------------------------------------------------------------- the kit of shapes

def cook_kit(tk):
    """The shapes cooked food is shown with. Each is a piece of its own ('cook_kit__dice' ...), its pivot where the
    game puts it down: the middle of its underside, unless said."""
    M, c = tk.mat, _c()
    plain = M('food_plain', '#FFFFFF', rough=0.5, paint=0.0)
    tray = M('paper_kit_tray', '#EDE6DA', rough=0.9)
    made = []

    def put(name, obs, x, origin=None):
        obs = obs if isinstance(obs, list) else [obs]
        move(obs, (x, 0, 0))
        K.piece(name, obs, origin=(x, 0, 0) if origin is None else (x + origin[0], origin[1], origin[2]))
        made.append(x)

    x = 0.0
    b = tk.box('dice', -0.0065, -0.006, 0, 0.0065, 0.006, 0.0115, plain, c, bevel=0.0018, segs=2)
    _map(b, lambda p: (p.x + 0.12 * p.z, p.y * (1 - 6 * p.z), p.z))
    put('dice', b, x); x += 0.08
    put('slice', tk.lathe('slice', [(0, 0), (0.012, 0), (0.0135, 0.0018), (0.0125, 0.004), (0.006, 0.0046), (0, 0.0042)], (0, 0, 0), plain, c, segs=16, pleats=(6, 0.04), resample=0), x); x += 0.08
    s = tk.box('strip', -0.018, -0.006, 0, 0.018, 0.006, 0.006, plain, c, bevel=0.002, segs=2)
    bm = bmesh.new(); bm.from_mesh(s.data); bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if abs(e.verts[0].co.x - e.verts[1].co.x) > 0.01], cuts=5); bm.to_mesh(s.data); bm.free()
    _map(s, lambda p: (p.x, p.y + 4.0 * p.x * p.x, p.z + 7.0 * p.x * p.x))
    ground([s])
    put('strip', s, x); x += 0.09
    sl, _ = pillow('slab', [(-0.045, 0.0), (-0.036, 0.024), (-0.005, 0.034), (0.028, 0.028), (0.045, 0.006), (0.04, -0.02), (0.012, -0.034), (-0.022, -0.03)], 0.01, plain, c, dome=0.3, inset=0.15)
    put('slab', sl, x); x += 0.12
    put('strand', tk.tube_path('strand', [(-0.036, 0.0, 0.0021), (-0.022, 0.009, 0.0021), (-0.006, -0.004, 0.0034), (0.011, 0.007, 0.0021), (0.027, -0.006, 0.0024), (0.038, 0.002, 0.0021)],
                               0.0021, plain, c, segs=6), x); x += 0.12
    m = tk.lathe('mound', [(0.05, 0), (0.049, 0.003), (0.043, 0.01), (0.03, 0.017), (0.014, 0.0212), (0, 0.022)], (0, 0, 0), plain, c, segs=40)
    bm = bmesh.new(); bm.from_mesh(m.data); bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=1); bm.to_mesh(m.data); bm.free()
    _map(m, lambda p: (p.x, p.y, p.z + (0.0016 * noise.noise(Vector((p.x * 260, p.y * 260, 0))) + 0.001 * noise.noise(Vector((p.x * 60, p.y * 60, 3)))) * min(1, p.z / 0.004)))
    tk.autosmooth(m, 80)
    put('mound', m, x); x += 0.14
    bl, _ = lump('blob', (0.011, 0.009, 0.0065), plain, c, seed=3, bump=0.3, freq=2.2, flat=0.25, segs=14, rings=9)
    put('blob', bl, x); x += 0.1
    out = []
    for i in range(14):
        a = 2 * math.pi * i / 14
        r = 0.04 * (1 + 0.13 * math.sin(3 * a + 0.5) + 0.07 * math.sin(5 * a + 1.2))
        out.append((math.cos(a) * r * 1.06, math.sin(a) * r * 0.93))
    ew, _ = pillow('egg_white', out, 0.0032, plain, c, dome=0.35, inset=0.16, k=4)
    put('egg_white', ew, x); x += 0.1
    put('yolk', tk.lathe('yolk', [(0.0152, 0), (0.0156, 0.003), (0.0135, 0.0075), (0.008, 0.0108), (0, 0.0118)], (0, 0, 0), plain, c, segs=24), x); x += 0.15
    bm = bmesh.new()
    bmesh.ops.create_circle(bm, cap_ends=True, cap_tris=True, segments=40, radius=0.1)
    lq = _obj('liquid', bm, plain, c, 80)
    if lq.data.polygons[0].normal.z < 0:
        for poly in lq.data.polygons:
            poly.flip()
    put('liquid', lq, x); x += 0.22
    ck = tk.lathe('cake', [(0.0975, 0), (0.1, 0.004), (0.1, 0.038), (0.097, 0.0455), (0.085, 0.049), (0.05, 0.0498), (0, 0.05)], (0, 0, 0), plain, c, segs=48)
    put('cake', ck, x); x += 0.16
    wg = prism('wedge', [(0.0, -0.045), (0.029, 0.04), (0.018, 0.0445), (0.0, 0.046), (-0.018, 0.0445), (-0.029, 0.04)], 0.05, plain, c, bevel=0.003)
    put('wedge', wg, x); x += 0.08
    out = []
    for i in range(10):
        a = 2 * math.pi * i / 10
        r = 1 + 0.25 * math.sin(2 * a + 1) + 0.15 * math.sin(3 * a)
        out.append((math.cos(a) * r * 0.011, math.sin(a) * r * 0.0065))
    sm, _ = pillow('smear', out, 0.0005, plain, c, dome=0.4, inset=0.2, k=3)
    put('smear', sm, x); x += 0.08
    # a wooden spoon, standing on the tip of its bowl
    sp = [tk.loft('bowl', [((0, 0, 0.0), 0.006, 0.002), ((0, 0, 0.008), 0.017, 0.004), ((0, 0, 0.028), 0.0215, 0.0048), ((0, 0, 0.048), 0.017, 0.0045), ((0, 0, 0.062), 0.008, 0.0045),
                           ((0, 0, 0.075), 0.0058, 0.0048)], plain, c, n=20, p=2.2),
          tk.loft('handle', [((0, 0, 0.07), 0.0056, 0.0048), ((0, 0, 0.15), 0.0056, 0.005), ((0, 0, 0.24), 0.0066, 0.0055), ((0, 0, 0.262), 0.0062, 0.0052), ((0, 0, 0.268), 0.003, 0.003)],
                  plain, c, n=14, p=2.4)]
    _map(sp[0], lambda p: (p.x, p.y - 0.0035 * max(0, 1 - (p.x / 0.02) ** 2) * max(0, 1 - ((p.z - 0.03) / 0.03) ** 2) * (1 if p.y < 0 else 0.3), p.z))      # hollowed
    put('spoon', sp, x); x += 0.1
    kn = _knife(c, (0, 0, 0))
    for o in kn:
        o.data.materials.clear(); o.data.materials.append(plain)
    put('knife', kn, x + 0.1); x += 0.3
    put('flame', tk.lathe('flame', [(0, 0), (0.0045, 0.002), (0.0066, 0.008), (0.0052, 0.016), (0.0024, 0.025), (0, 0.032)], (0, 0, 0), plain, c, segs=10), x); x += 0.08
    st = tk.lathe('stream', [(0, -0.5), (0.0048, -0.5), (0.0052, -0.3), (0.0058, -0.1), (0.0064, -0.01), (0.006, 0.0), (0, 0.0)], (0, 0, 0), plain, c, segs=10, pleats=(3, 0.06), resample=0)
    _map(st, lambda p: (p.x, p.y, p.z + 0.5))       # stood on the tray to be measured with the rest; its pivot is its top
    put('stream', st, x, origin=(0, 0, 0.5))
    # more shapes (made in meatkit.py): leaf, pea, dumpling, bun, flecks, nest, carved, prawn, roastie, pudding, on a
    # second tray behind the first so the kit stays as long as it was (its size in items.json)
    import meatkit
    Y, x2 = 0.25, -0.02
    for name, make, w in meatkit.KIT:
        obs = make(c, plain)
        move(obs, (0, Y, 0))
        x2 += w / 2
        put(name, obs, x2, origin=(0, Y, 0))
        x2 += w / 2 + 0.03
    tk.box('tray2', -0.06, Y - 0.09, -0.004, x2 + 0.03, Y + 0.09, 0.0, tray, c)
    tk.box('tray', -0.06, -0.12, -0.004, x + 0.06, 0.12, 0.0, tray, c)
