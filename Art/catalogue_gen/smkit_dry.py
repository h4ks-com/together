"""The supermarket's dry-goods fittings: gondola shelving, the aisle end, wall bays, the produce stand of crates, the
bread rack, the trolley and its shelter, the hanging aisle sign, the roll cage and stock box, the shop-front fascia,
the linear ceiling light, the basket stand and the paper carrier bag. A modern, friendly neighbourhood supermarket:
cream bent-steel shelves, sage uprights and kick plates, warm oak back panels, cappings and crates.

Real sizes in metres, standing on z = 0, x across, front towards -y, z up.

    import cat_kit as K, smkit_dry
    tk = K.start('sm_gondola'); smkit_dry.sm_gondola(tk); K.finish()
"""
import bpy, bmesh, math, os, random
from mathutils import Vector
import cat_kit as K
import tk as _tk
import streetkit as S

tk = _tk


def _c():
    return tk.col('item')


# ------------------------------------------------------------------------------------------------ materials

_SPEC = {
    'cream': ('paint_sm_cream', '#FBF3E4', 0.55, 0.03, 5),
    'sage': ('paint_sm_sage', '#9FC7AF', 0.5, 0.04, 5),
    'green': ('paint_sm_green', '#5E9E78', 0.5, 0.03, 5),
    'oak': ('wood_sm_oak', '#C99A66', 0.6, 0.06, 5),
    'oak_dark': ('wood_sm_oak_dark', '#A97A4C', 0.6, 0.06, 5),
    'pine': ('wood_sm_pine', '#E2BC86', 0.65, 0.07, 6),
    'pine_end': ('wood_sm_pine_end', '#D3A872', 0.65, 0.07, 6),
    'strip': ('plastic_sm_price_strip', '#E4F1EF', 0.2, 0.0, 3),
    'steel': ('metal_sm_steel', '#C9CED2', 0.35, 0.03, 8),
    'chrome': ('metal_sm_chrome', '#DDE3E7', 0.2, 0.02, 8),
    'zinc': ('metal_sm_zinc', '#B7BFC2', 0.45, 0.05, 8),
    'alu': ('metal_sm_alu', '#D5D9DB', 0.3, 0.02, 8),
    'dark': ('metal_sm_dark', '#4A4F55', 0.5, 0.03, 3),
    'slot': ('metal_sm_slot', '#2F3438', 0.6, 0.0, 3),
    'wheel': ('rubber_sm_wheel', '#8E9499', 0.8, 0.03, 3),
    'black': ('rubber_sm_black', '#3A3D40', 0.85, 0.02, 3),
    'hub': ('plastic_sm_hub', '#5C6166', 0.45, 0.02, 3),
    'sign': ('paint_sign_face', '#FBF7EE', 0.6, 0.0, 3),
    'fascia_face': ('paint_fascia_face', '#FBF5E8', 0.6, 0.0, 3),
    'card': ('paper_sm_card', '#C9A06C', 0.9, 0.06, 9),
    'card_in': ('paper_sm_card_inside', '#B88E5C', 0.9, 0.05, 9),
    'signcard': ('paper_sm_sign_card', '#FBF7EE', 0.8, 0.0, 3),
    'tape': ('plastic_sm_tape', '#D8B27A', 0.4, 0.02, 3),
    'ink': ('paint_sm_print', '#6E5236', 0.9, 0.0, 3),
    'handle': ('plastic_sm_handle', '#5FAF7E', 0.4, 0.02, 3),
    'lock': ('plastic_sm_lock', '#F2C14E', 0.4, 0.02, 3),
    'red': ('plastic_sm_red', '#E27166', 0.4, 0.02, 3),
    'white': ('plastic_sm_white', '#F4F4F0', 0.4, 0.0, 3),
    'roof': ('glass_sm_roof', '#D6ECEC', 0.15, 0.0, 3),
    'wicker': ('wood_sm_wicker', '#C9A26B', 0.75, 0.08, 14),
    'wicker2': ('wood_sm_wicker_dark', '#A9814F', 0.75, 0.08, 14),
    'linen': ('fabric_sm_linen', '#F3E9D8', 0.9, 0.05, 6),
    'kraft': ('paper_sm_kraft', '#C49A6C', 0.9, 0.07, 10),
    'kraft_in': ('paper_sm_kraft_inside', '#B48A5E', 0.9, 0.06, 10),
    'leaf': ('paint_sm_leaf', '#5E9E5A', 0.7, 0.0, 3),
    'leaf2': ('paint_sm_leaf_light', '#9CCB86', 0.7, 0.0, 3),
}


def m(key):
    if key == 'bulb':
        return tk.mat('lamp_bulb', '#FFF4DC', paint=0.0, emit='#FFE2A8', emit_strength=6.0)
    name, hexc, rough, paint, scale = _SPEC[key]
    return tk.mat(name, hexc, rough=rough, paint=paint, scale=scale)


# ------------------------------------------------------------------------------------------------ helpers

def polys(name, faces, mat, c, smooth=None):
    """Flat faces from point lists (each wound counter-clockwise seen from the side it faces)."""
    bm = bmesh.new()
    for f in faces:
        bm.faces.new([bm.verts.new(Vector(p)) for p in f])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    c.objects.link(ob)
    me.materials.append(mat)
    if smooth:
        tk.autosmooth(ob, smooth)
    return ob


def rect(cen, right, up, w, h):
    """A w x h rectangle's corners about cen, facing right x up."""
    cen, r, u = Vector(cen), Vector(right) * (w / 2), Vector(up) * (h / 2)
    return [cen - r - u, cen + r - u, cen + r + u, cen - r + u]


def dup(ob):
    o = ob.copy()
    o.data = ob.data.copy()
    for col in ob.users_collection:
        col.objects.link(o)
    return o


def mirror_y(ob):
    """Mirror a mesh front to back (y -> -y), keeping its faces the right way out."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    for v in bm.verts:
        v.co.y = -v.co.y
    bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()
    return ob


def fillet(pts, r, n=5):
    """Round the inner corners of an open polyline (quadratic bends of about r)."""
    pts = [Vector(p) for p in pts]
    out = [pts[0]]
    for i in range(1, len(pts) - 1):
        a, b, d = pts[i - 1], pts[i], pts[i + 1]
        rr = min(r, (a - b).length * 0.45, (d - b).length * 0.45)
        p0 = b + (a - b).normalized() * rr
        p1 = b + (d - b).normalized() * rr
        for k in range(n + 1):
            t = k / n
            out.append(p0 * ((1 - t) ** 2) + b * (2 * (1 - t) * t) + p1 * (t * t))
    out.append(pts[-1])
    return out


def resample(pts, n):
    """n points evenly spaced along a polyline."""
    pts = [Vector(p) for p in pts]
    L = [0.0]
    for a, b in zip(pts[:-1], pts[1:]):
        L.append(L[-1] + (b - a).length)
    tot = L[-1]
    out = []
    j = 0
    for i in range(n):
        s = tot * i / (n - 1)
        while j < len(L) - 2 and L[j + 1] < s:
            j += 1
        seg = L[j + 1] - L[j]
        t = 0.0 if seg < 1e-9 else (s - L[j]) / seg
        out.append(pts[j].lerp(pts[j + 1], min(max(t, 0.0), 1.0)))
    return out


def rrect2(cx, cy, hw, hh, r, n=4):
    """Rounded rectangle outline in a plane (u, v), counter-clockwise."""
    pts = []
    for qx, qy, a0 in ((hw - r, hh - r, 0), (-hw + r, hh - r, 90), (-hw + r, -hh + r, 180), (hw - r, -hh + r, 270)):
        for k in range(n + 1):
            a = math.radians(a0 + 90 * k / n)
            pts.append((cx + qx + r * math.cos(a), cy + qy + r * math.sin(a)))
    return pts


def tilted_space(x0, x1, y0, y1, z0, z1, py, pz, deg):
    """The level box that fits inside a tray tipped back by `deg` about the line (y = py, z = pz): the tray is given
    level, from (y0, z0) front-bottom to (y1, z1) back-top. Returns (lo, hi)."""
    a = math.radians(deg)
    ca, sa = math.cos(a), math.sin(a)

    def W(y, z):
        return (py + (y - py) * ca - (z - pz) * sa, pz + (y - py) * sa + (z - pz) * ca)

    fb, bb, ft, bt = W(y0, z0), W(y1, z0), W(y0, z1), W(y1, z1)
    lo_z, hi_z = bb[1], ft[1]

    def y_at(p, q, z):
        t = (z - p[1]) / (q[1] - p[1])
        return p[0] + (q[0] - p[0]) * t

    return (x0, y_at(fb, ft, lo_z), lo_z), (x1, y_at(bb, bt, hi_z), hi_z)


def shell(name, rows, t, mo, mi, c, angle=40):
    """Thin walls with a floor (a carton, a paper bag): `rows` are closed outlines (x, y, z), counter-clockwise from
    above, bottom row first, all with the same number of points. The inside is t in from the outside; the floor is t
    thick. Outside faces get `mo`, inside faces `mi`."""
    n = len(rows[0])

    def inset(row, dz):
        P = [Vector(p) for p in row]
        out = []
        for i in range(n):
            a, b, d = P[i - 1], P[i], P[(i + 1) % n]
            e0 = Vector((b.x - a.x, b.y - a.y, 0))
            e1 = Vector((d.x - b.x, d.y - b.y, 0))
            e0 = e0.normalized() if e0.length > 1e-9 else e1.normalized()
            e1 = e1.normalized() if e1.length > 1e-9 else e0
            n0, n1 = Vector((-e0.y, e0.x, 0)), Vector((-e1.y, e1.x, 0))
            nm = n0 + n1
            nm = nm.normalized() if nm.length > 1e-6 else n0
            k = 1.0 / max(0.35, nm.dot(n0))
            out.append(b + nm * t * k + Vector((0, 0, dz)))
        return out

    bm = bmesh.new()
    outer = [[bm.verts.new(Vector(p)) for p in row] for row in rows]
    inner = [[bm.verts.new(p) for p in inset(row, t if r == 0 else 0.0)] for r, row in enumerate(rows)]
    for r in range(len(rows) - 1):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((outer[r][i], outer[r][j], outer[r + 1][j], outer[r + 1][i]))
            f = bm.faces.new((inner[r][i], inner[r + 1][i], inner[r + 1][j], inner[r][j]))
            f.material_index = 1
    top_o, top_i = outer[-1], inner[-1]
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((top_o[i], top_o[j], top_i[j], top_i[i]))
    bm.faces.new(list(reversed(outer[0])))
    f = bm.faces.new(inner[0])
    f.material_index = 1
    return S._mesh(name, bm, [mo, mi], c, angle=angle)


def leaf_poly(cx, cy, length, width, tilt, n=7):
    """A pointed leaf outline in a plane (u, v), base at (cx, cy), pointing `tilt` degrees from straight up;
    counter-clockwise."""
    a = math.radians(tilt)
    ax, ay = math.sin(a), math.cos(a)
    px, py = math.cos(a), -math.sin(a)
    right, left = [], []
    for k in range(n + 1):
        t = k / n
        w = width * 0.5 * (math.sin(math.pi * t) ** 0.85)
        right.append((cx + ax * length * t + px * w, cy + ay * length * t + py * w))
        left.append((cx + ax * length * t - px * w, cy + ay * length * t - py * w))
    return right + list(reversed(left[1:-1]))


# ------------------------------------------------------------------------------------------------ shelving parts

def price_strip(c, x0, x1, yf, zb, zt):
    """The clear data-strip channel clipped on a shelf's front edge: a C section open to the front, lips top and
    bottom, where the price tickets slide in."""
    t, d, l = 0.0015, 0.008, 0.006
    pts = [(0, zb), (0, zt), (d, zt), (d, zt - l), (d - t, zt - l), (d - t, zt - t), (t, zt - t), (t, zb + t),
           (d - t, zb + t), (d - t, zb + l), (d, zb + l), (d, zb)]
    return S.prism('price_strip', [(yf - u, z) for u, z in pts], x0, x1, m('strip'), c, axis='x')


def shelf(c, x0, x1, yb, yf, z, lip=0.04, bx=None):
    """A bent sheet-steel shelf, top at z, from the back edge yb out to the front yf (< yb): the plate, its front
    edge turned down and hemmed back, back and end flanges, a stiffening channel underneath, the price strip on the
    front, and a cantilever bracket under each end (at the x's in bx) hooked into the uprights."""
    cream = m('cream')
    obs = [tk.box('shelf_plate', x0, yf + 0.004, z - 0.005, x1, yb, z, cream, c, bevel=0.0015, segs=1),
           tk.box('shelf_front', x0, yf, z - lip, x1, yf + 0.014, z, cream, c, bevel=0.003, segs=2),
           tk.box('shelf_hem', x0 + 0.002, yf + 0.012, z - lip, x1 - 0.002, yf + 0.026, z - lip + 0.006, cream, c),
           tk.box('shelf_back', x0, yb - 0.012, z - 0.03, x1, yb, z - 0.004, cream, c, bevel=0.001, segs=1)]
    for xa, xb in ((x0, x0 + 0.006), (x1 - 0.006, x1)):
        obs.append(tk.box('shelf_end', xa, yf + 0.014, z - 0.026, xb, yb - 0.012, z - 0.004, cream, c))
    ym = (yf + yb) / 2
    obs.append(tk.box('shelf_rib', x0 + 0.006, ym - 0.016, z - 0.022, x1 - 0.006, ym + 0.016, z - 0.005, cream, c, bevel=0.002, segs=1))
    obs.append(price_strip(c, x0 + 0.001, x1 - 0.001, yf, z - lip + 0.001, z - 0.001))
    for x in (bx or ()):
        poly = [(yb + 0.002, z - 0.005), (yf + 0.02, z - 0.005), (yf + 0.02, z - 0.03), (yf + 0.06, z - 0.042), (yb + 0.002, z - 0.13)]
        obs.append(S.prism('bracket', poly, x - 0.0015, x + 0.0015, m('sage'), c, axis='x'))
    return obs


def upright(c, xa, xb, ya, yb, z0, z1, faces=(-1, 1), pitch=0.05, sz0=0.2):
    """A slotted upright: folded steel column with a line of bracket slots up each face in `faces` (-1 front, +1 back)."""
    obs = [tk.box('upright', xa, ya, z0, xb, yb, z1, m('sage'), c, bevel=0.003, segs=2)]
    xm = (xa + xb) / 2
    n = int((z1 - 0.04 - sz0) / pitch) + 1
    q = []
    for f in faces:
        y = (ya - 0.0006) if f < 0 else (yb + 0.0006)
        right = (1, 0, 0) if f < 0 else (-1, 0, 0)
        for i in range(n):
            q.append(rect((xm, y, sz0 + i * pitch), right, (0, 0, 1), 0.005, 0.017))
    obs.append(polys('slots', q, m('slot'), c))
    return obs


def foot(c, x, y, h=0.024):
    """A levelling foot (fits under a 25 mm base foot): rubber pad, threaded stem, lock nut."""
    return [tk.lathe('foot_pad', [(0.0, 0.0), (0.011, 0.0), (0.0118, 0.003), (0.0095, 0.007), (0.0, 0.008)], (x, y, 0), m('black'), c, segs=12, resample=0),
            tk.cyl('foot_stem', x, y, 0.007, h, 0.0045, 0.0045, m('steel'), c, segs=8),
            tk.cyl('foot_nut', x, y, h - 0.01, h - 0.004, 0.0085, 0.0085, m('dark'), c, segs=6)]


def _face(c, X, yb, deck_front, shelves, top, bx, panel, prefix):
    """One face of shelving looking towards -y: a base deck over a kick plate, shelves [(top z, depth)], oak back
    panels between the uprights (panel = (half width, y0, y1, z0, z1)). Returns its objects and its spaces."""
    sage, oak = m('sage'), m('oak')
    obs, spaces = [], []
    zd = 0.165
    obs += shelf(c, -X, X, yb, deck_front, zd)
    obs.append(tk.box('kick_plate', -X, deck_front + 0.006, 0.012, X, deck_front + 0.016, zd - 0.042, sage, c, bevel=0.003, segs=2))
    for sx in (-1, 1):
        for zz in (0.04, zd - 0.07):
            obs.append(tk.rod('kick_screw', (sx * (X - 0.03), deck_front + 0.007, zz), (sx * (X - 0.03), deck_front + 0.0035, zz), 0.0045, m('dark'), c, segs=8))
    for z, d in shelves:
        obs += shelf(c, -X, X, yb, yb - d, z, bx=bx)
    levels = [(zd, deck_front)] + [(z, yb - d) for z, d in shelves]
    for k, (z, yf) in enumerate(levels):
        hi = levels[k + 1][0] - 0.047 if k + 1 < len(levels) else top
        spaces.append(('%s%d' % (prefix, k), (-X + 0.02, yf + 0.016, z + 0.001), (X - 0.02, yb - 0.004, hi)))
    px, py0, py1, pz0, pz1 = panel
    cuts = [pz0] + [z - 0.016 for z, d in shelves] + [pz1]
    for za, zb in zip(cuts[:-1], cuts[1:]):
        obs.append(tk.box('back_panel', -px, py0, za + 0.001, px, py1, zb - 0.001, oak, c, bevel=0.003, segs=2))
    return obs, spaces


# ------------------------------------------------------------------------------------------------ castor

def castor(c, x, y, r=0.0625, w=0.032, segs=16):
    """A swivel castor: grey tyre on a hub, axle bolt and nuts, a pressed fork trailing behind the swivel, the ball
    race and a top plate bolted on. Returns the height of the plate's top."""
    k = r / 0.0625
    steel, dark = m('steel'), m('dark')
    trail = 0.03 * k
    ya = y + trail
    hw = w / 2
    yk0 = 2 * r + 0.004 * k
    yk1 = yk0 + 0.006 * k
    b1 = yk1 + 0.012 * k
    top = b1 + 0.006 * k
    prof = [(0.0, -hw + 0.004 * k), (r * 0.36, -hw + 0.004 * k), (r * 0.4, -hw), (r - 0.008 * k, -hw), (r - 0.002 * k, -hw * 0.6),
            (r, 0.0), (r - 0.002 * k, hw * 0.6), (r - 0.008 * k, hw), (r * 0.4, hw), (r * 0.36, hw - 0.004 * k), (0.0, hw - 0.004 * k)]
    tk.lathe('wheel', prof, (x, ya, r), m('wheel'), c, segs=segs, axis='x', resample=0, smooth_angle=50)
    tk.lathe('wheel_hub', [(0.0, -hw - 0.002), (r * 0.3, -hw - 0.002), (r * 0.3, hw + 0.002), (0.0, hw + 0.002)], (x, ya, r), m('hub'), c, segs=12, axis='x', resample=0)
    for s in (-1, 1):
        xa, xb = sorted((x + s * (hw + 0.004 * k), x + s * (hw + 0.008 * k)))
        poly = [(y - 0.022 * k, yk1), (ya + 0.02 * k, yk1), (ya + 0.02 * k, r + 0.008 * k), (ya + 0.012 * k, r - 0.014 * k),
                (ya - 0.012 * k, r - 0.014 * k), (ya - 0.018 * k, r + 0.006 * k), (y - 0.022 * k, yk0 - 0.02 * k)]
        S.prism('fork', poly, xa, xb, steel, c, axis='x')
        tk.rod('axle_nut', (x + s * (hw + 0.008 * k), ya, r), (x + s * (hw + 0.013 * k), ya, r), 0.007 * k, dark, c, segs=6)
    tk.box('fork_yoke', x - hw - 0.008 * k, y - 0.022 * k, yk0, x + hw + 0.008 * k, ya + 0.02 * k, yk1, steel, c, bevel=0.0015, segs=1)
    tk.rod('axle', (x - hw - 0.012 * k, ya, r), (x + hw + 0.012 * k, ya, r), 0.004 * k, steel, c, segs=8)
    tk.lathe('swivel', [(0.0, yk1), (0.026 * k, yk1), (0.029 * k, yk1 + 0.004 * k), (0.026 * k, b1 - 0.003 * k), (0.02 * k, b1), (0.0, b1)],
             (x, y, 0), steel, c, segs=14, resample=0)
    tk.box('castor_plate', x - 0.04 * k, y - 0.035 * k, b1, x + 0.04 * k, y + 0.035 * k, top, steel, c, bevel=0.002 * k, segs=1)
    for bx_, by_ in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        tk.cyl('plate_bolt', x + bx_ * 0.03 * k, y + by_ * 0.025 * k, top, top + 0.004 * k, 0.0045 * k, 0.0045 * k, dark, c, segs=6)
    return top


# ================================================================================================ the fittings

def sm_gondola(tk):
    """Double-sided gondola bay, 1.25 x 1.2 x 1.65: slotted uprights at each end with oak back panels between, on each
    face a base deck over a kick plate and four bent-steel shelves with price strips on cantilever brackets, an oak
    capping along the top, base feet on levelling feet. Nothing stands proud of x = +-0.625, so bays butt in a run."""
    c = _c()
    sage, oak = m('sage'), m('oak')
    X = 0.623
    shelves = [(0.5, 0.47), (0.8, 0.47), (1.1, 0.44), (1.4, 0.42)]
    obs, spaces = _face(c, X, -0.046, -0.59, shelves, 1.70, (-0.6125, 0.6125), (0.6, -0.041, -0.033, 0.03, 1.62), 'shelf_f')
    for o in obs:
        mirror_y(dup(o))
    for name, lo, hi in spaces:
        K.inside(name, lo, hi)
        K.inside(name.replace('shelf_f', 'shelf_b'), (lo[0], -lo[1], lo[2]), (hi[0], -hi[1], hi[2]))
    for s in (-1, 1):
        xa, xb = sorted((s * 0.6, s * 0.625))
        upright(c, xa, xb, -0.045, 0.045, 0.02, 1.62, faces=(-1, 1))
        tk.box('base_foot', xa, -0.566, 0.02, xb, 0.566, 0.16, sage, c, bevel=0.004, segs=2)
        for y in (-0.53, -0.09, 0.09, 0.53):
            foot(c, s * 0.6125, y)
    tk.box('capping', -0.625, -0.052, 1.62, 0.625, 0.052, 1.65, oak, c, bevel=0.009, segs=3)
    K.centre(0, 0)


def sm_gondola_end(tk):
    """End-of-aisle unit, 1.2 x 0.55 x 1.65, against the end of a gondola run: deeper shelves on slotted uprights,
    oak back panels and capping, and a header board 1.2 x 0.3 above (green edge band, blank face for the game)."""
    c = _c()
    sage, oak = m('sage'), m('oak')
    X = 0.598
    shelves = [(0.55, 0.5), (0.92, 0.5), (1.29, 0.5)]
    obs, spaces = _face(c, X, 0.234, -0.268, shelves, 1.615, (-0.585, 0.585), (0.57, 0.24, 0.248, 0.03, 1.62), 'shelf_')
    for name, lo, hi in spaces:
        K.inside(name, lo, hi)
    for s in (-1, 1):
        xa, xb = sorted((s * 0.57, s * 0.6))
        upright(c, xa, xb, 0.235, 0.275, 0.02, 1.955, faces=(-1,))
        tk.box('base_foot', xa, -0.255, 0.02, xb, 0.272, 0.16, sage, c, bevel=0.004, segs=2)
        for y in (-0.22, 0.24):
            foot(c, s * 0.585, y)
    tk.box('capping', -0.6, 0.218, 1.62, 0.6, 0.28, 1.652, oak, c, bevel=0.009, segs=3)
    # the header board
    tk.box('header_band', -0.6, 0.221, 1.655, 0.6, 0.235, 1.955, m('green'), c, bevel=0.006, segs=2)
    tk.box('header_face', -0.585, 0.218, 1.67, 0.585, 0.222, 1.94, m('sign'), c, bevel=0.001, segs=1)
    for x in (-0.5925, 0.5925):
        for z in (1.6625, 1.9475):
            tk.blob('header_bolt', (x, 0.2205, z), (0.0045, 0.003, 0.0045), m('chrome'), c, segs=8, rings=4)
    K.mark('sign', (0, 0.218, 1.805))
    K.centre(0, 0)


def sm_wall_bay(tk):
    """Single-sided wall bay, 1.25 x 0.55 x 2.1: slotted uprights flush with its ends (so bays butt along a wall), oak
    back panels, a base deck over a kick plate and five shelves with price strips, oak capping, base feet."""
    c = _c()
    sage, oak = m('sage'), m('oak')
    X = 0.623
    shelves = [(0.52, 0.44), (0.86, 0.44), (1.2, 0.4), (1.53, 0.4), (1.84, 0.36)]
    obs, spaces = _face(c, X, 0.199, -0.268, shelves, 2.1, (-0.6125, 0.6125), (0.6, 0.205, 0.213, 0.03, 2.07), 'shelf_')
    for name, lo, hi in spaces:
        K.inside(name, lo, hi)
    for s in (-1, 1):
        xa, xb = sorted((s * 0.6, s * 0.625))
        upright(c, xa, xb, 0.2, 0.275, 0.02, 2.07, faces=(-1,))
        tk.box('base_foot', xa, -0.255, 0.02, xb, 0.272, 0.16, sage, c, bevel=0.004, segs=2)
        for y in (-0.22, 0.24):
            foot(c, s * 0.6125, y)
    tk.box('capping', -0.625, 0.19, 2.07, 0.625, 0.278, 2.1, oak, c, bevel=0.009, segs=3)
    K.centre(0, 0)


# ------------------------------------------------------------------------------------------------ produce stand

def _crate(c, cx, yf, zb, W, D, H):
    """A slatted wooden produce crate, level, front-bottom edge at (yf, zb): three slats a side, a slatted floor,
    solid end boards with rounded hand holes, corner battens inside, a stamp on the front."""
    pine, pend, ink = m('pine'), m('pine_end'), m('ink')
    obs = []
    x0, x1 = cx - W / 2, cx + W / 2
    te, ts = 0.018, 0.012
    nb, gap = 4, 0.014
    bw = (D - gap * (nb - 1)) / nb
    for i in range(nb):
        y0 = yf + i * (bw + gap)
        obs.append(tk.box('crate_floor', x0, y0, zb, x1, y0 + bw, zb + ts, pine, c, bevel=0.002, segs=1))
    for ya, yb in ((yf, yf + ts), (yf + D - ts, yf + D)):
        for za, zb2 in ((0.0, 0.058), (0.072, 0.13), (0.144, H)):
            obs.append(tk.box('crate_slat', x0, ya, zb + za, x1, yb, zb + zb2, pine, c, bevel=0.002, segs=1))
    yc, zh = yf + D / 2, zb + H - 0.05
    for xa, xb in ((x0, x0 + te), (x1 - te, x1)):
        e = tk.box('crate_end', xa, yf + ts, zb + ts, xb, yf + D - ts, zb + H, pend, c, bevel=0.002, segs=1)
        hole = []
        for k in range(7):
            a = -math.pi / 2 + math.pi * k / 6
            hole.append((yc + 0.045 + 0.017 * math.cos(a), zh + 0.017 * math.sin(a)))
        for k in range(7):
            a = math.pi / 2 + math.pi * k / 6
            hole.append((yc - 0.045 + 0.017 * math.cos(a), zh + 0.017 * math.sin(a)))
        cutter = S.prism('hand_hole', hole, xa - 0.01, xb + 0.01, pend, c, axis='x')
        tk.cut(e, cutter)
        obs.append(e)
    for xa, xb in ((x0 + te, x0 + te + 0.018), (x1 - te - 0.018, x1 - te)):
        for ya, yb in ((yf + ts, yf + ts + 0.018), (yf + D - ts - 0.018, yf + D - ts)):
            obs.append(tk.box('crate_batten', xa, ya, zb + ts, xb, yb, zb + H - 0.006, pine, c))
    obs.append(tk.flat('crate_stamp', (cx, yf - 0.0002, zb + 0.101), (1, 0, 0), (0, 0, 1),
                       [('disc', 0, 0, 0.034, 0.022, ink), ('disc', 0, 0, 0.029, 0.017, pine), ('disc', -0.006, 0.0, 0.013, 0.006, ink),
                        ('disc', 0.008, 0.003, 0.009, 0.004, ink)], c))
    return obs


def sm_produce_stand(tk):
    """A stepped oak stand of nine pine crates for fruit and veg, three tiers of three, each crate tipped back 10
    degrees towards the shopper; stepped cheeks, bearers under each tier, a boarded front skirt and back."""
    c = _c()
    oak, dk = m('oak'), m('oak_dark')
    th = 10.0
    W, D, H = 0.58, 0.36, 0.2
    tiers = [(-0.55, 0.26), (-0.18, 0.5), (0.19, 0.74)]
    a = math.radians(th)

    def Wp(yf, zb, ly, lz):
        return (yf + ly * math.cos(a) - lz * math.sin(a), zb + ly * math.sin(a) + lz * math.cos(a))

    for t, (yf, zb) in enumerate(tiers):
        for n, cx in enumerate((-0.6, 0.0, 0.6)):
            for o in _crate(c, cx, yf, zb, W, D, H):
                tk.rot(o, rx=th, pivot=(0, yf, zb))
            lo, hi = tilted_space(cx - W / 2 + 0.02, cx + W / 2 - 0.02, yf + 0.012, yf + D - 0.012, zb + 0.012, zb + H, yf, zb, th)
            K.inside('crate_%d_%d' % (t, n), lo, hi)
        for ly in (0.035, D - 0.035):
            b = tk.box('bearer', -0.9, yf + ly - 0.022, zb - 0.04, 0.9, yf + ly + 0.022, zb, dk, c, bevel=0.004, segs=1)
            tk.rot(b, rx=th, pivot=(0, yf, zb))
    f = [Wp(yf, zb, 0.0, -0.04) for yf, zb in tiers]
    b = [Wp(yf, zb, D, -0.04) for yf, zb in tiers]
    cheek = [(f[0][0], 0.0), (b[2][0], 0.0), b[2], f[2], (f[2][0], b[1][1]), b[1], f[1], (f[1][0], b[0][1]), b[0], f[0]]
    for xa, xb in ((-0.9, -0.875), (-0.31, -0.29), (0.29, 0.31), (0.875, 0.9)):
        ob = S.prism('cheek', cheek, xa, xb, oak, c, axis='x')
    # risers between the tiers, the boarded front skirt and the back
    tk.box('riser', -0.875, f[1][0] - 0.018, b[0][1], 0.875, f[1][0], f[1][1], dk, c, bevel=0.003, segs=1)
    tk.box('riser', -0.875, f[2][0] - 0.018, b[1][1], 0.875, f[2][0], f[2][1], dk, c, bevel=0.003, segs=1)
    nbd = 12
    for i in range(nbd):
        x0 = -0.9 + i * 1.8 / nbd
        tk.box('skirt_board', x0 + 0.0015, f[0][0] - 0.02, 0.012, x0 + 1.8 / nbd - 0.0015, f[0][0] - 0.002, f[0][1] - 0.008, dk, c, bevel=0.003, segs=1)
    tk.box('skirt_rail', -0.905, f[0][0] - 0.028, f[0][1] - 0.04, 0.905, f[0][0] - 0.016, f[0][1] - 0.004, oak, c, bevel=0.004, segs=2)
    tk.box('plinth', -0.9, f[0][0] - 0.024, 0.0, 0.9, b[2][0], 0.014, dk, c, bevel=0.002, segs=1)
    tk.box('back_board', -0.9, b[2][0] - 0.02, 0.014, 0.9, b[2][0], b[2][1] - 0.01, oak, c, bevel=0.003, segs=1)
    K.centre(0, 0)


# ------------------------------------------------------------------------------------------------ bread rack

def _wicker_tray(c, cx, cy, z0, A, B, H, rows=6):
    """A low rectangular wicker bread basket with a linen liner: woven rounds on upright stakes, a heavier rim."""
    w1, w2 = m('wicker'), m('wicker2')
    obs = []

    def ring(z, grow, r, mat, wob):
        pts = []
        n = 32
        for i in range(n):
            q = i * math.tau / n
            ca, sa = math.cos(q), math.sin(q)
            k = 1 + grow + wob * math.sin(q * 11)
            pts.append((cx + A * k * (abs(ca) ** 0.35) * (1 if ca >= 0 else -1), cy + B * k * (abs(sa) ** 0.35) * (1 if sa >= 0 else -1), z))
        obs.append(tk.tube_path('weave', pts, r, mat, c, segs=5, closed=True))

    obs.append(tk.box('basket_floor', cx - A + 0.012, cy - B + 0.012, z0, cx + A - 0.012, cy + B - 0.012, z0 + 0.012, w2, c, bevel=0.004, segs=1))
    obs.append(tk.box('basket_liner', cx - A + 0.02, cy - B + 0.02, z0 + 0.012, cx + A - 0.02, cy + B - 0.02, z0 + 0.016, m('linen'), c, bevel=0.0015, segs=1))
    for i in range(rows):
        t = i / (rows - 1)
        ring(z0 + 0.018 + t * (H - 0.036), 0.06 * t, 0.0085, w1 if i % 2 else w2, 0.006 * (1 if i % 2 else -1))
    ring(z0 + H - 0.008, 0.066, 0.011, w2, 0.0)
    for i in range(18):
        q = i * math.tau / 18
        ca, sa = math.cos(q), math.sin(q)
        px = A * (abs(ca) ** 0.35) * (1 if ca >= 0 else -1)
        py = B * (abs(sa) ** 0.35) * (1 if sa >= 0 else -1)
        obs.append(tk.rod('stake', (cx + px, cy + py, z0 + 0.006), (cx + px * 1.062, cy + py * 1.062, z0 + H - 0.004), 0.0045, w2, c, segs=5))
    return obs


def sm_bread_rack(tk):
    """A bakery rack in oak, 1.25 x 0.6 x 1.9: four posts, a tongue-and-groove back, four slatted shelves tipped
    towards the shopper with a lip along the front, wicker baskets on the lower two, an arched crest on top."""
    c = _c()
    oak, dk = m('oak'), m('oak_dark')
    TOP = 1.8
    for sx in (-1, 1):
        xa, xb = sorted((sx * 0.575, sx * 0.625))
        for ya, yb in ((-0.3, -0.25), (0.25, 0.3)):
            tk.box('post', xa, ya, 0.0, xb, yb, TOP, oak, c, bevel=0.006, segs=2)
        xa, xb = sorted((sx * 0.578, sx * 0.598))
        tk.box('side_rail', xa, -0.25, 1.7, xb, 0.25, 1.78, oak, c, bevel=0.004, segs=2)
        tk.box('side_stretcher', xa, -0.25, 0.05, xb, 0.25, 0.12, oak, c, bevel=0.004, segs=2)
    nb = 10
    for i in range(nb):
        x0 = -0.575 + i * 1.15 / nb
        tk.box('back_board', x0 + 0.0015, 0.256, 0.05, x0 + 1.15 / nb - 0.0015, 0.272, 1.78, dk if i % 2 else oak, c, bevel=0.003, segs=1)
    tk.box('back_rail', -0.575, 0.244, 0.05, 0.575, 0.256, 0.12, oak, c, bevel=0.003, segs=1)
    tk.box('top_board', -0.64, -0.315, TOP, 0.64, 0.31, TOP + 0.03, oak, c, bevel=0.008, segs=2)
    crest = [(-0.6, TOP + 0.03), (0.6, TOP + 0.03)]
    for i in range(17):
        x = 0.6 - 1.2 * i / 16
        crest.append((x, TOP + 0.055 + 0.065 * (1 - (x / 0.6) ** 2)))
    ob = S.prism('crest', crest, -0.312, -0.292, oak, c)
    tk.autosmooth(ob, 30)
    for sx in (-1, 1):
        tk.lathe('finial', [(0.0, 0.0), (0.02, 0.0), (0.021, 0.008), (0.013, 0.018), (0.017, 0.032), (0.009, 0.048), (0.0, 0.054)],
                 (sx * 0.6, -0.25, TOP + 0.03), oak, c, segs=12, resample=2)
    py = -0.27
    Ds = 0.52
    specs = [(0.22, 6.0, True), (0.6, 6.0, True), (1.0, 10.0, False), (1.38, 10.0, False)]
    for k, (zf, th, baskets) in enumerate(specs):
        sh = []
        for sx in (-1, 1):
            xa, xb = sorted((sx * 0.555, sx * 0.575))
            sh.append(tk.box('bearer', xa, py - 0.03, zf - 0.045, xb, py + Ds + 0.004, zf, dk, c, bevel=0.003, segs=1))
        n, gap = 6, 0.022
        sw = (Ds - gap * (n - 1)) / n
        for i in range(n):
            y0 = py + i * (sw + gap)
            sh.append(tk.box('slat', -0.575, y0, zf, 0.575, y0 + sw, zf + 0.018, oak, c, bevel=0.003, segs=1))
        lip = 0.035 if baskets else 0.07
        sh.append(tk.box('lip', -0.575, py - 0.02, zf - 0.03, 0.575, py, zf + 0.018 + lip, dk, c, bevel=0.005, segs=2))
        if baskets:
            A, B, Hb = 0.26, 0.22, 0.14
            for bxc in (-0.285, 0.285):
                sh += _wicker_tray(c, bxc, py + 0.265, zf + 0.018, A, B, Hb)
        for o in sh:
            tk.rot(o, rx=th, pivot=(0, py, zf))
        if baskets:
            lo, hi = tilted_space(-0.285 - A + 0.012, 0.285 + A - 0.012, py + 0.265 - B + 0.012, py + 0.265 + B - 0.012,
                                  zf + 0.034, zf + 0.018 + Hb, py, zf, th)
        else:
            a = math.radians(th)
            y1 = py + 0.3
            lo_z = zf + (y1 - py) * math.sin(a) + 0.018 * math.cos(a)
            yfr = py - (lo_z - zf) * math.tan(a) + 0.003
            ybk = py + (y1 - py) * math.cos(a) - 0.018 * math.sin(a)
            hi_z = specs[k + 1][0] - 0.035 if k + 1 < len(specs) else TOP - 0.025
            lo, hi = (-0.555, yfr, lo_z + 0.001), (0.555, ybk, hi_z)
        K.inside('shelf_%d' % k, lo, hi)
    K.centre(0, 0)


# ------------------------------------------------------------------------------------------------ trolley

def sm_trolley(tk):
    """A push trolley, nose to -y: a tapered basket of welded chrome wire (rods round the sides and nose, uprights,
    a bottom grid), a swinging rear gate with leg holes and a fold-down child seat flap (a part), one bent tube
    running from the handle down each side, round the front and back up, a green plastic handle with a yellow coin
    lock, an under-tray of wire, and four swivel castors."""
    c = _c()
    ch, hd = m('chrome'), m('handle')
    YR = 0.36

    def U(hr, hf, yf, zr, zf):
        return [(-hr, YR, zr), (-hf, yf, zf), (hf, yf, zf), (hr, YR, zr)]

    N = 63
    Bo = resample(fillet(U(0.24, 0.17, -0.36, 0.56, 0.6), 0.06, 8), N)
    To = resample(fillet(U(0.27, 0.21, -0.47, 0.93, 0.9), 0.075, 8), N)

    def P(i, h):
        return Bo[i].lerp(To[i], h)

    for h in (0.0, 0.17, 0.34, 0.51, 0.68, 0.84):
        tk.tube_path('wire_round', [P(i, h) for i in range(N)], 0.0042 if h == 0 else 0.003, ch, c, segs=6)
    tk.tube_path('rim', [P(i, 1.0) for i in range(N)], 0.0058, ch, c, segs=8)
    for i in range(1, N - 1):
        tk.rod('wire_up', P(i, 0.0), P(i, 1.0), 0.0026, ch, c, segs=5)
    for i in (0, N - 1):
        tk.rod('basket_corner', P(i, 0.0), P(i, 1.0), 0.005, ch, c, segs=8)

    # bottom grid
    def bz(y):
        return 0.6 - 0.04 * (y + 0.36) / (YR + 0.36)

    def bhw(y):
        return 0.17 + 0.07 * (y + 0.36) / (YR + 0.36)

    y = YR - 0.03
    while y > -0.29:
        hw = bhw(y) - 0.003
        tk.rod('wire_floor', (-hw, y, bz(y)), (hw, y, bz(y)), 0.0026, ch, c, segs=5)
        y -= 0.04
    for k in range(-4, 5):
        x = k * 0.038
        ax = abs(x)
        yend = -0.36 + 0.004 + (0.06 * (1 - math.sqrt(max(0.0, 1 - ((ax - 0.11) / 0.06) ** 2))) if ax > 0.11 else 0.0)
        tk.rod('wire_floor', (x, YR, bz(YR) - 0.005), (x, yend, bz(yend) - 0.005), 0.0026, ch, c, segs=5)

    # the rear gate (it swings up for nesting): frame, leg holes, wires, hung from the hinge bar
    yg = YR - 0.004
    tk.tube_path('gate_frame', [(u, yg, v) for u, v in rrect2(0, 0.745, 0.235, 0.17, 0.03, 3)], 0.0045, ch, c, segs=6, closed=True)
    holes = [(-0.1, 0.785), (0.1, 0.785)]
    hhw, hhh, hr = 0.06, 0.055, 0.03
    for hx_, hz in holes:
        tk.tube_path('leg_hole', [(u, yg, v) for u, v in rrect2(hx_, hz, hhw, hhh, hr, 3)], 0.004, ch, c, segs=6, closed=True)
    for i in range(15):
        x = -0.21 + i * 0.03
        cut = [h for h in holes if abs(x - h[0]) < hhw]
        if cut:
            dx = abs(x - cut[0][0])
            dz = (hr - math.sqrt(max(0.0, hr * hr - (dx - (hhw - hr)) ** 2))) if dx > hhw - hr else 0.0
            tk.rod('gate_wire', (x, yg, 0.575), (x, yg, cut[0][1] - hhh + dz), 0.0026, ch, c, segs=5)
            tk.rod('gate_wire', (x, yg, cut[0][1] + hhh - dz), (x, yg, 0.915), 0.0026, ch, c, segs=5)
        else:
            tk.rod('gate_wire', (x, yg, 0.575), (x, yg, 0.915), 0.0026, ch, c, segs=5)
    for z in (0.62, 0.68, 0.88):
        tk.rod('gate_wire', (-0.235, yg, z), (0.235, yg, z), 0.0026, ch, c, segs=5)
    tk.rod('gate_hinge_bar', (-0.27, YR, 0.93), (0.27, YR, 0.93), 0.006, ch, c, segs=10)
    for x in (-0.18, 0.0, 0.18):
        tk.arc('gate_hinge', (x, YR - 0.002, 0.922), 0.011, 0, 360, 0.0028, ch, c, plane='yz', steps=8, segs=4)

    # the child seat flap, folded up against the gate; it drops forward into the basket to make a seat
    flap = [tk.box('seat', -0.215, 0.334, 0.705, 0.215, 0.349, 0.905, hd, c, bevel=0.008, segs=2),
            tk.box('seat_panel', -0.195, 0.3305, 0.725, 0.195, 0.334, 0.885, hd, c, bevel=0.004, segs=1),
            tk.rod('seat_hinge', (-0.2, 0.343, 0.705), (0.2, 0.343, 0.705), 0.0065, m('hub'), c, segs=10),
            tk.flat('seat_sign', (0, 0.3303, 0.805), (1, 0, 0), (0, 0, 1),
                    [('disc', 0, 0, 0.05, 0.05, m('white')), ('disc', 0, 0.022, 0.011, 0.011, hd), ('disc', 0, -0.004, 0.017, 0.014, hd),
                     ('rect', 0, -0.024, 0.044, 0.008, hd)], c)]
    K.part('seat', flap, kind='flap', hinge=(0, 0.343, 0.705), angle=88)

    # the frame: one bent tube from the handle down the left, round the front and back up the right
    side = [(-0.262, 0.476, 0.986), (-0.282, 0.47, 0.975), (-0.289, 0.452, 0.94), (-0.286, 0.43, 0.84), (-0.279, 0.405, 0.66),
            (-0.271, 0.383, 0.47), (-0.263, 0.362, 0.3), (-0.256, 0.343, 0.205), (-0.25, 0.315, 0.172), (-0.243, 0.27, 0.165),
            (-0.225, 0.05, 0.165), (-0.205, -0.22, 0.165), (-0.195, -0.33, 0.165), (-0.17, -0.383, 0.165), (-0.1, -0.392, 0.165)]
    loop = side + [(-x, y, z) for x, y, z in reversed(side)]
    tk.tube_path('frame', tk.densify(loop, 3), 0.0125, ch, c, segs=10)
    for s in (-1, 1):
        tk.blob('bumper', (s * 0.185, -0.377, 0.165), (0.03, 0.026, 0.024), m('hub'), c, segs=12, rings=8)
        tk.tube_path('basket_arm', tk.densify([(s * 0.272, 0.392, 0.5), (s * 0.22, 0.35, 0.545), (s * 0.17, 0.1, 0.559), (s * 0.15, -0.25, 0.578)], 3), 0.008, ch, c, segs=8)
        tk.rod('basket_bracket', (s * 0.27, YR, 0.9), (s * 0.287, 0.441, 0.89), 0.006, ch, c)
        tk.rod('basket_bracket', (s * 0.24, YR, 0.565), (s * 0.272, 0.388, 0.5), 0.006, ch, c)
    # handle and coin lock
    tk.rod('handle', (-0.262, 0.476, 0.986), (0.262, 0.476, 0.986), 0.017, hd, c, segs=16)
    for x in (-0.275, 0.261):
        tk.lathe('handle_collar', [(0.0, 0.0), (0.0205, 0.0), (0.0215, 0.007), (0.0205, 0.014), (0.0, 0.014)], (x, 0.476, 0.986), hd, c, segs=16, axis='x', resample=0)
    lx = -0.12
    tk.box('coin_lock', lx - 0.05, 0.446, 0.958, lx + 0.05, 0.506, 1.02, m('lock'), c, bevel=0.008, segs=2)
    polys('coin_slot', [rect((lx, 0.482, 1.0203), (1, 0, 0), (0, 1, 0), 0.028, 0.0045)], m('slot'), c)
    tk.flat('coin_mark', (lx, 0.5062, 0.988), (-1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.014, 0.014, m('white')), ('disc', 0, 0, 0.0095, 0.0095, m('lock'))], c)
    tk.box('lock_key', lx - 0.068, 0.462, 0.972, lx - 0.05, 0.49, 0.994, m('red'), c, bevel=0.003, segs=1)
    for k in range(4):
        tk.arc('key_chain', (lx - 0.074, 0.476, 0.966 - k * 0.0105), 0.0065, 0, 360, 0.0014, ch, c, plane='xz' if k % 2 else 'yz', steps=8, segs=4)
    # the under-tray
    tz = 0.215
    tk.tube_path('tray_frame', [(u, v, tz) for u, v in rrect2(0, -0.03, 0.17, 0.25, 0.03, 3)], 0.005, ch, c, segs=6, closed=True)
    y = -0.25
    while y < 0.2:
        tk.rod('tray_wire', (-0.17, y, tz - 0.004), (0.17, y, tz - 0.004), 0.0028, ch, c, segs=5)
        y += 0.035
    for x in (-0.11, -0.055, 0.0, 0.055, 0.11):
        tk.rod('tray_wire', (x, -0.28, tz - 0.009), (x, 0.22, tz - 0.009), 0.0028, ch, c, segs=5)
    for s in (-1, 1):
        tk.rod('tray_lip', (s * 0.12, -0.28, tz), (s * 0.12, -0.292, tz + 0.05), 0.004, ch, c, segs=6)
        for yy, xx in ((-0.22, 0.206), (0.15, 0.234)):
            tk.rod('tray_hanger', (s * 0.17, yy, tz), (s * xx, yy, 0.165), 0.004, ch, c, segs=6)
    tk.rod('tray_lip', (-0.13, -0.292, tz + 0.05), (0.13, -0.292, tz + 0.05), 0.004, ch, c, segs=6)
    for x, y in ((-0.198, -0.3), (0.198, -0.3), (-0.241, 0.25), (0.241, 0.25)):
        castor(c, x, y)
    K.inside('basket', (-0.16, -0.31, 0.605), (0.16, 0.32, 0.89))
    K.mark('handle', (0, 0.476, 0.986))
    K.centre(0, 0)


# ------------------------------------------------------------------------------------------------ trolley bay

def sm_trolley_bay(tk):
    """A trolley shelter 3.2 m long (along y, open at the front), 1.3 wide: six sage posts on bolted plates, arched
    rafters, purlins and a curved clear roof with glazing bars; two guide rails at hip height that flare at the
    entrance and close round the back as a stop; a blank sign panel hung on the front of the roof."""
    c = _c()
    sage, steel, dark, alu = m('sage'), m('steel'), m('dark'), m('alu')
    R, zc, px = 0.97, 1.18, 0.58
    Ro, Ri = R + 0.053, R + 0.046
    YS = 1.63
    phm = math.asin(0.62 / Ro)
    phr = math.asin(0.62 / R)

    def arc(rad, y, ph, n=18):
        return [(rad * math.sin(-ph + 2 * ph * i / n), y, zc + rad * math.cos(-ph + 2 * ph * i / n)) for i in range(n + 1)]

    zp = zc + math.sqrt(R * R - px * px)
    for y in (-1.55, 0.0, 1.55):
        for s in (-1, 1):
            x = s * px
            tk.box('post', x - 0.035, y - 0.035, 0.012, x + 0.035, y + 0.035, zp, sage, c, bevel=0.005, segs=2)
            tk.box('post_collar', x - 0.042, y - 0.042, 0.012, x + 0.042, y + 0.042, 0.05, sage, c, bevel=0.004, segs=1)
            tk.box('post_plate', x - 0.08, y - 0.08, 0.0, x + 0.08, y + 0.08, 0.012, dark, c, bevel=0.003, segs=1)
            for bx_, by_ in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                tk.cyl('anchor_nut', x + bx_ * 0.058, y + by_ * 0.058, 0.012, 0.022, 0.009, 0.009, steel, c, segs=6)
                tk.cyl('anchor_stud', x + bx_ * 0.058, y + by_ * 0.058, 0.022, 0.03, 0.005, 0.005, steel, c, segs=6)
        tk.tube_path('rafter', arc(R, y, phr), 0.026, sage, c, segs=10)
    for f in (-0.78, -0.4, 0.0, 0.4, 0.78):
        q = f * phr
        rp = R + 0.03
        tk.rod('purlin', (rp * math.sin(q), -YS + 0.02, zc + rp * math.cos(q)), (rp * math.sin(q), YS - 0.02, zc + rp * math.cos(q)), 0.015, sage, c, segs=8)
    # the clear curved roof sheet
    bm = bmesh.new()
    n = 20
    rows = []
    for rad in (Ro, Ri):
        for y in (-YS, YS):
            rows.append([bm.verts.new(p) for p in arc(rad, y, phm, n)])
    oA, oB, iA, iB = rows
    for i in range(n):
        bm.faces.new((oA[i], oA[i + 1], oB[i + 1], oB[i]))
        bm.faces.new((iA[i], iB[i], iB[i + 1], iA[i + 1]))
        bm.faces.new((oA[i], iA[i], iA[i + 1], oA[i + 1]))
        bm.faces.new((oB[i], oB[i + 1], iB[i + 1], iB[i]))
    for i in (0, n):
        bm.faces.new((oA[i], oB[i], iB[i], iA[i]))
    S._mesh('roof', bm, m('roof'), c, angle=30)
    for k in range(5):
        q = -phm + 2 * phm * k / 4
        rg = Ro + 0.007
        tk.rod('glazing_bar', (rg * math.sin(q), -YS, zc + rg * math.cos(q)), (rg * math.sin(q), YS, zc + rg * math.cos(q)), 0.009, alu, c, segs=8)
    for y in (-YS, YS):
        tk.tube_path('roof_trim', arc((Ro + Ri) / 2, y, phm, 18), 0.008, alu, c, segs=6)
    # guide rails, one tube: left foot, along, round the back stop, along, right foot
    side = [(-0.48, -1.62, 0.0), (-0.48, -1.62, 0.6), (-0.47, -1.6, 0.78), (-0.43, -1.52, 0.85), (-0.36, -1.3, 0.85), (-0.34, -1.1, 0.85),
            (-0.34, 1.3, 0.85), (-0.34, 1.48, 0.82), (-0.33, 1.55, 0.7), (-0.3, 1.56, 0.58), (-0.2, 1.56, 0.55)]
    loop = side + [(-x, y, z) for x, y, z in reversed(side)]
    tk.tube_path('guide_rail', tk.densify(loop, 3), 0.022, steel, c, segs=12)
    for s in (-1, 1):
        tk.box('rail_foot', s * 0.48 - 0.06, -1.68, 0.0, s * 0.48 + 0.06, -1.56, 0.01, dark, c, bevel=0.003, segs=1)
        for by_ in (-1.65, -1.59):
            tk.cyl('rail_bolt', s * 0.48 + 0.04, by_, 0.01, 0.018, 0.008, 0.008, steel, c, segs=6)
            tk.cyl('rail_bolt', s * 0.48 - 0.04, by_, 0.01, 0.018, 0.008, 0.008, steel, c, segs=6)
        for (y, z, xr) in ((0.0, 0.85, 0.355), (1.55, 0.7, 0.345), (-1.55, 0.83, 0.455)):
            tk.rod('rail_arm', (s * (px - 0.035), y, z), (s * xr, y, z), 0.013, steel, c, segs=10)
            cx_ = s * (px - 0.035) - (0.012 if s > 0 else 0.0)
            tk.lathe('rail_clamp', [(0.0, 0.0), (0.022, 0.0), (0.022, 0.012), (0.0, 0.012)], (cx_, y, z), steel, c, segs=12, axis='x', resample=0)
    # the sign panel on the roof's front end
    yb0, yb1 = -1.672, -1.652
    tk.box('sign_band', -0.5, yb0, 1.82, 0.5, yb1, 2.12, m('green'), c, bevel=0.008, segs=2)
    tk.box('sign_face', -0.485, yb0 - 0.003, 1.835, 0.485, yb0 + 0.002, 2.105, m('sign'), c, bevel=0.001, segs=1)
    for sx in (-0.4, 0.4):
        zr = zc + math.sqrt(R * R - sx * sx)
        tk.rod('sign_hanger', (sx, -1.55, zr), (sx, yb1 + 0.004, 1.98), 0.009, steel, c, segs=8)
        tk.blob('sign_clamp', (sx, -1.55, zr), (0.03, 0.03, 0.03), steel, c, segs=10, rings=6)
        tk.box('sign_cleat', sx - 0.02, yb1, 1.95, sx + 0.02, yb1 + 0.01, 2.01, steel, c, bevel=0.002, segs=1)
    K.mark('sign', (0, yb0 - 0.003, 1.97))
    K.mark('rail_start', (0, -1.45, 0))
    K.mark('rail_end', (0, 1.45, 0))
    K.centre(0, 0)


# ------------------------------------------------------------------------------------------------ aisle sign

def sm_aisle_sign(tk):
    """A hanging aisle sign: a board 1.2 x 0.35 x 0.03 with rounded corners and a green edge band, blank faces both
    sides, eye bolts in its top edge, two chains up to ceiling hooks on little plates 0.8 m above."""
    os.environ['KIT_NOSCALE'] = '1'     # items.json says 1.6; the board and its chains are really 1.2 x 1.15
    c = _c()
    band, face, ch = m('green'), m('sign'), m('chrome')
    W, Hb, T, r = 1.2, 0.35, 0.03, 0.045
    b = S.prism('board', rrect2(0, Hb / 2, W / 2, Hb / 2, r, 5), -T / 2, T / 2, band, c)
    tk.autosmooth(b, 35)
    inner = rrect2(0, Hb / 2, W / 2 - 0.016, Hb / 2 - 0.016, r - 0.016, 5)
    S.prism('face_front', inner, -T / 2 - 0.0012, -T / 2 + 0.002, face, c)
    S.prism('face_back', inner, T / 2 - 0.002, T / 2 + 0.0012, face, c)
    K.mark('text_front', (0, -T / 2 - 0.0012, Hb / 2))
    K.mark('text_back', (0, T / 2 + 0.0012, Hb / 2))
    for sx in (-0.45, 0.45):
        tk.rod('eye_stem', (sx, 0, Hb - 0.02), (sx, 0, Hb + 0.012), 0.003, ch, c, segs=6)
        tk.arc('eye', (sx, 0, Hb + 0.022), 0.01, 0, 360, 0.0026, ch, c, plane='xz', steps=8, segs=4)
        tk.lathe('ceiling_plate', [(0.0, 1.15), (0.028, 1.15), (0.028, 1.144), (0.021, 1.138), (0.0, 1.138)], (sx, 0, 0), ch, c, segs=14, resample=0)
        tk.rod('hook_stem', (sx, 0, 1.138), (sx, 0, 1.118), 0.0028, ch, c, segs=6)
        tk.arc('hook', (sx, 0, 1.106), 0.012, 90, 390, 0.0028, ch, c, plane='yz', steps=8, segs=4)
        z0, z1 = Hb + 0.027, 1.1
        n = int(round((z1 - z0) / 0.03))
        pitch = (z1 - z0) / n
        for k in range(n):
            zz = z0 + pitch * (k + 0.5)
            pts = []
            for j in range(8):
                q = j * math.tau / 8
                u, v = 0.0075 * math.cos(q), 0.0195 * math.sin(q)
                pts.append((sx + u, 0, zz + v) if k % 2 == 0 else (sx, u, zz + v))
            tk.tube_path('link', pts, 0.0024, ch, c, segs=4, closed=True)
    K.centre(0, 0)


# ------------------------------------------------------------------------------------------------ roll cage & cases

def _case(c, cx, cy, z0, a, b, h, arrows=False):
    """A taped cardboard outer case, closed, a tape strip over the top seam and down the ends, printed arrows."""
    card, tape, ink = m('card'), m('tape'), m('ink')
    obs = [tk.box('case', cx - a, cy - b, z0, cx + a, cy + b, z0 + h, card, c, bevel=0.004, segs=1),
           polys('case_seam', [rect((cx, cy, z0 + h + 0.0003), (1, 0, 0), (0, 1, 0), 2 * a - 0.012, 0.003)], ink, c),
           tk.box('case_tape', cx - a - 0.0007, cy - 0.024, z0 + h - 0.06, cx + a + 0.0007, cy + 0.024, z0 + h + 0.0008, tape, c)]
    if arrows:
        q = []
        yfc = cy - b - 0.0005
        for ax in (cx - a + 0.05, cx - a + 0.085):
            zb = z0 + h - 0.12
            q.append(rect((ax, yfc, zb + 0.025), (1, 0, 0), (0, 0, 1), 0.011, 0.05))
            q.append([Vector((ax - 0.014, yfc, zb + 0.05)), Vector((ax + 0.014, yfc, zb + 0.05)), Vector((ax, yfc, zb + 0.072))])
        q.append(rect((cx - a + 0.0675, yfc, z0 + h - 0.128), (1, 0, 0), (0, 0, 1), 0.06, 0.004))
        q.append(rect((cx + a - 0.08, yfc, z0 + 0.06), (1, 0, 0), (0, 0, 1), 0.1, 0.004))
        q.append(rect((cx + a - 0.08, yfc, z0 + 0.075), (1, 0, 0), (0, 0, 1), 0.1, 0.004))
        q.append(rect((cx + a - 0.08, yfc, z0 + 0.09), (1, 0, 0), (0, 0, 1), 0.07, 0.004))
        obs.append(polys('case_print', q, ink, c))
    return obs


def sm_roll_cage(tk):
    """A galvanised roll cage, 0.8 x 0.7 x 1.8, on four swivel castors: a sage pressed-steel deck, square corner posts,
    welded mesh on the sides and back, a mesh gate on the front hinged on the left (a part) with a drop latch,
    four taped cases on the deck."""
    c = _c()
    zn, sage, blk = m('zinc'), m('sage'), m('black')
    X, Y, TOPZ = 0.4, 0.35, 1.8
    top = 0.0
    for x, y in ((-0.32, -0.27), (0.32, -0.27), (-0.32, 0.27), (0.32, 0.27)):
        top = castor(c, x, y, r=0.05, w=0.03, segs=14)
    zb = top
    zd = zb + 0.045
    tk.box('deck', -X, -Y, zb, X, Y, zd, sage, c, bevel=0.006, segs=2)
    for k in range(-3, 4):
        tk.box('deck_rib', -X + 0.04, k * 0.09 - 0.012, zd - 0.001, X - 0.04, k * 0.09 + 0.012, zd + 0.003, sage, c, bevel=0.0015, segs=1)
    for sx in (-1, 1):
        for sy in (-1, 1):
            xa, xb = sorted((sx * X, sx * (X - 0.025)))
            ya, yb = sorted((sy * Y, sy * (Y - 0.025)))
            tk.box('corner_post', xa, ya, zd, xb, yb, TOPZ - 0.01, zn, c, bevel=0.003, segs=1)
            tk.box('post_cap', xa - 0.002, ya - 0.002, TOPZ - 0.012, xb + 0.002, yb + 0.002, TOPZ, blk, c, bevel=0.003, segs=1)
            tk.box('corner_socket', xa - 0.004, ya - 0.004, zd, xb + 0.004, yb + 0.004, zd + 0.06, zn, c, bevel=0.002, segs=1)
    wr = 0.0028
    zlo, zhi = zd + 0.05, TOPZ - 0.04
    # side meshes (x = +-) and the back (y = +)
    for sx in (-1, 1):
        x = sx * (X - 0.0125)
        for z in (zlo, (zlo + zhi) / 2, zhi):
            tk.box('side_rail', x - 0.01, -Y + 0.025, z - 0.01, x + 0.01, Y - 0.025, z + 0.01, zn, c, bevel=0.002, segs=1)
        y = -Y + 0.07
        while y < Y - 0.05:
            tk.rod('mesh', (x, y, zlo), (x, y, zhi), wr, zn, c, segs=5)
            y += 0.075
        z = zlo + 0.1
        while z < zhi - 0.02:
            tk.rod('mesh', (x, -Y + 0.025, z), (x, Y - 0.025, z), wr, zn, c, segs=5)
            z += 0.1
    yb_ = Y - 0.0125
    for z in (zlo, (zlo + zhi) / 2, zhi):
        tk.box('back_rail', -X + 0.025, yb_ - 0.01, z - 0.01, X - 0.025, yb_ + 0.01, z + 0.01, zn, c, bevel=0.002, segs=1)
    x = -X + 0.07
    while x < X - 0.05:
        tk.rod('mesh', (x, yb_, zlo), (x, yb_, zhi), wr, zn, c, segs=5)
        x += 0.075
    z = zlo + 0.1
    while z < zhi - 0.02:
        tk.rod('mesh', (-X + 0.025, yb_, z), (X - 0.025, yb_, z), wr, zn, c, segs=5)
        z += 0.1
    # the front gate
    yg = -Y + 0.0125
    gx0, gx1 = -X + 0.04, X - 0.04
    g = [tk.rod('gate_stile', (gx0, yg, zlo - 0.01), (gx0, yg, zhi + 0.01), 0.011, zn, c, segs=10),
         tk.rod('gate_stile', (gx1, yg, zlo - 0.01), (gx1, yg, zhi + 0.01), 0.011, zn, c, segs=10)]
    for z in (zlo, (zlo + zhi) / 2, zhi):
        g.append(tk.rod('gate_rail', (gx0, yg, z), (gx1, yg, z), 0.009, zn, c, segs=8))
    x = gx0 + 0.07
    while x < gx1 - 0.03:
        g.append(tk.rod('gate_mesh', (x, yg, zlo), (x, yg, zhi), wr, zn, c, segs=5))
        x += 0.075
    z = zlo + 0.1
    while z < zhi - 0.02:
        g.append(tk.rod('gate_mesh', (gx0, yg, z), (gx1, yg, z), wr, zn, c, segs=5))
        z += 0.1
    for z in (zlo + 0.15, (zlo + zhi) / 2, zhi - 0.15):
        g.append(tk.rod('gate_hinge_arm', (gx0, yg, z), (-X + 0.0125, yg, z), 0.006, zn, c, segs=6))
    g.append(tk.box('latch_keep', gx1 - 0.015, yg - 0.025, 1.0, gx1 + 0.015, yg - 0.01, 1.06, zn, c, bevel=0.002, segs=1))
    g.append(tk.rod('latch_bolt', (gx1, yg - 0.018, 0.98), (gx1, yg - 0.018, 1.1), 0.005, zn, c, segs=8))
    g.append(tk.blob('latch_knob', (gx1, yg - 0.018, 1.105), (0.012, 0.012, 0.01), blk, c, segs=10, rings=6))
    K.part('gate', g, kind='door', hinge=(-X + 0.0125, yg, zb), angle=100)
    for z in (zlo + 0.15, (zlo + zhi) / 2, zhi - 0.15):
        tk.arc('gate_hinge', (-X + 0.0125, yg, z), 0.02, 0, 360, 0.004, zn, c, plane='xy', steps=10, segs=5)
    # four cases on the deck
    rnd = random.Random(3)
    zc0, hc = zd + 0.003, 0.3
    for cx, cy in ((-0.185, -0.155), (0.185, -0.155), (-0.185, 0.155), (0.185, 0.155)):
        for o in _case(c, cx, cy, zc0, 0.176, 0.146, hc, arrows=(cy < 0)):
            tk.rot(o, rz=rnd.uniform(-2.0, 2.0), pivot=(cx, cy, 0))
    K.inside('cage', (-0.37, -0.315, zc0 + hc + 0.01), (0.37, 0.32, TOPZ - 0.045))
    K.centre(0, 0)


def _flap(c, a, b, out, d, phi0, phi1, t, mat, n=4):
    """A cardboard flap folded back from the wall's top edge a-b and hanging down outside it, leaning out phi0
    degrees at the fold and curling out to phi1 at its free edge (cardboard springs back)."""
    a, b, out = Vector(a), Vector(b), Vector(out)
    down = Vector((0, 0, -1))
    prof = [Vector((0, 0, 0))]
    for k in range(n):
        s = (k + 0.5) / n
        phi = math.radians(phi0 + (phi1 - phi0) * s ** 1.5)
        prof.append(prof[-1] + (down * math.cos(phi) + out * math.sin(phi)) * (d / n))
    bm = bmesh.new()
    L0 = [[bm.verts.new(e + p) for p in prof] for e in (a, b)]
    L1 = [[bm.verts.new(e + p + out * t) for p in prof] for e in (a, b)]
    for k in range(n):
        bm.faces.new((L0[0][k], L0[1][k], L0[1][k + 1], L0[0][k + 1]))
        bm.faces.new((L1[0][k], L1[0][k + 1], L1[1][k + 1], L1[1][k]))
        bm.faces.new((L0[0][k], L0[0][k + 1], L1[0][k + 1], L1[0][k]))
        bm.faces.new((L0[1][k], L1[1][k], L1[1][k + 1], L0[1][k + 1]))
    bm.faces.new((L0[0][0], L1[0][0], L1[1][0], L0[1][0]))
    bm.faces.new((L0[0][n], L0[1][n], L1[1][n], L1[0][n]))
    return S._mesh('flap', bm, mat, c, angle=30)


def sm_stock_box(tk):
    """A corrugated outer case 0.45 x 0.3 x 0.28 standing open: its four top flaps folded back and hanging down
    outside, printed this-way-up arrows and a block of print, tape left from the bottom seam up both ends."""
    c = _c()
    card, cin, tape, ink = m('card'), m('card_in'), m('tape'), m('ink')
    hx, hy, H, t = 0.225, 0.15, 0.28, 0.004
    out = rrect2(0, 0, hx, hy, 0.005, 2)
    shell('case', [[(x, y, 0.0) for x, y in out], [(x, y, H) for x, y in out]], t, card, cin, c, angle=50)
    d = 0.147
    for a_, b_, o_, p0, p1 in (((-hx + 0.003, -hy, H), (hx - 0.003, -hy, H), (0, -1, 0), 3, 12),
                               ((-hx + 0.003, hy, H), (hx - 0.003, hy, H), (0, 1, 0), 5, 10),
                               ((hx, -hy + 0.004, H), (hx, hy - 0.004, H), (1, 0, 0), 4, 9),
                               ((-hx, -hy + 0.004, H), (-hx, hy - 0.004, H), (-1, 0, 0), 2, 13)):
        _flap(c, a_, b_, o_, d, p0, p1, t, card)
    for sx in (-1, 1):
        xa, xb = sorted((sx * (hx - 0.0004), sx * (hx + 0.0008)))
        tk.box('tape_end', xa, -0.024, 0.0, xb, 0.024, 0.065, tape, c)
    tk.box('tape_bottom', -hx - 0.0008, -0.024, -0.0006, hx + 0.0008, 0.024, 0.0, tape, c)
    q = []
    yfc = -hy - 0.0005
    for ax in (-0.17, -0.13):
        q.append(rect((ax, yfc, 0.06), (1, 0, 0), (0, 0, 1), 0.012, 0.05))
        q.append([Vector((ax - 0.015, yfc, 0.085)), Vector((ax + 0.015, yfc, 0.085)), Vector((ax, yfc, 0.108))])
    q.append(rect((-0.15, yfc, 0.028), (1, 0, 0), (0, 0, 1), 0.065, 0.004))
    for i, (w, z) in enumerate(((0.13, 0.095), (0.13, 0.08), (0.09, 0.065), (0.11, 0.05))):
        q.append(rect((0.13 - (0.13 - w) / 2, yfc, z), (1, 0, 0), (0, 0, 1), w, 0.005 if i == 0 else 0.003))
    for (a0, b0, w, h) in ((0.13, 0.115, 0.15, 0.003), (0.13, 0.03, 0.15, 0.003), (0.0565, 0.0725, 0.003, 0.088), (0.2035, 0.0725, 0.003, 0.088)):
        q.append(rect((a0, yfc, b0), (1, 0, 0), (0, 0, 1), w, h))
    p = polys('print', q, ink, c)
    mirror_y(dup(p))
    K.inside('box', (-hx + 0.006, -hy + 0.006, t), (hx - 0.006, hy - 0.006, H))
    K.centre(0, 0)


# ------------------------------------------------------------------------------------------------ fascia & light

def sm_fascia(tk):
    """The shop-front name board, 9 m long and 1 m high: a green painted sign tray with a drip at the foot, an oak
    cornice and bed moulding on top, a blank cream face set in an oak bead, and a lit trough lamp on goose-neck
    brackets over it, shining down onto the face."""
    c = _c()
    g, oak, face, dk, bulb = m('green'), m('oak'), m('fascia_face'), m('dark'), m('bulb')
    X, yf, yb = 4.5, -0.03, 0.125
    tk.box('tray', -X, yf, 0.03, X, yb, 0.95, g, c, bevel=0.012, segs=2)
    tk.box('drip', -X - 0.012, yf - 0.018, 0.0, X + 0.012, yb, 0.045, g, c, bevel=0.01, segs=2)
    tk.box('bed_mould', -X - 0.012, yf - 0.014, 0.925, X + 0.012, yb, 0.965, oak, c, bevel=0.01, segs=2)
    tk.box('cornice', -X - 0.035, yf - 0.04, 0.965, X + 0.035, yb, 1.01, oak, c, bevel=0.014, segs=3)
    fx0, fx1, fz0, fz1 = -X + 0.12, X - 0.12, 0.13, 0.84
    tk.box('face', fx0, yf - 0.004, fz0, fx1, yf + 0.002, fz1, face, c, bevel=0.003, segs=1)
    for (a0, b0, a1, b1) in ((fx0 - 0.03, fz0 - 0.03, fx1 + 0.03, fz0), (fx0 - 0.03, fz1, fx1 + 0.03, fz1 + 0.03),
                             (fx0 - 0.03, fz0, fx0, fz1), (fx1, fz0, fx1 + 0.03, fz1)):
        tk.box('bead', a0, yf - 0.012, b0, a1, yf + 0.002, b1, oak, c, bevel=0.006, segs=2)
    for x in (fx0 - 0.015, fx1 + 0.015):
        for z in (fz0 - 0.015, fz1 + 0.015):
            tk.blob('fixing_cap', (x, yf - 0.013, z), (0.008, 0.004, 0.008), m('chrome'), c, segs=10, rings=5)
    K.mark('text', (0, yf - 0.004, (fz0 + fz1) / 2))
    # the trough lamp
    yc, zc, a = -0.11, 1.14, math.radians(30)

    def R2(u, v):
        return (yc + u * math.cos(a) - v * math.sin(a), zc + u * math.sin(a) + v * math.cos(a))

    body = [R2(u, v) for u, v in ((-0.05, -0.028), (0.05, -0.028), (0.055, -0.02), (0.055, 0.022), (0.045, 0.03), (-0.045, 0.03), (-0.055, 0.022), (-0.055, -0.02))]
    S.prism('trough', body, -4.3, 4.3, g, c, axis='x')
    S.prism('trough_light', [R2(u, v) for u, v in ((-0.044, -0.034), (0.044, -0.034), (0.044, -0.026), (-0.044, -0.026))], -4.285, 4.285, bulb, c, axis='x')
    big = [R2(u * 1.08, v * 1.15) for u, v in ((-0.05, -0.028), (0.05, -0.028), (0.055, -0.02), (0.055, 0.022), (0.045, 0.03), (-0.045, 0.03), (-0.055, 0.022), (-0.055, -0.02))]
    for x0, x1 in ((-4.31, -4.296), (4.296, 4.31)):
        S.prism('trough_end', big, x0, x1, dk, c, axis='x')
    for x in (-3.6, -2.16, -0.72, 0.72, 2.16, 3.6):
        tk.tube_path('lamp_arm', tk.densify([(x, 0.075, 1.012), (x, 0.07, 1.07), (x, 0.035, 1.15), (x, -0.035, 1.182), (x, -0.08, 1.172)], 3), 0.011, dk, c, segs=8)
        tk.box('arm_plate', x - 0.03, 0.045, 1.008, x + 0.03, 0.105, 1.016, dk, c, bevel=0.002, segs=1)
    K.centre(0, 0)


def sm_light_linear(tk):
    """A 2.4 m linear ceiling light: an aluminium extrusion with shadow grooves down its sides, an opal diffuser
    curving under it, end caps, hung on two fine wires from ceiling canopies, its white cable beside one."""
    c = _c()
    alu, bulb, dark = m('alu'), m('bulb'), m('dark')
    L = 1.2
    body = [(-0.034, 0.016), (-0.034, 0.064), (-0.028, 0.072), (0.028, 0.072), (0.034, 0.064), (0.034, 0.016), (0.03, 0.012), (-0.03, 0.012)]
    S.prism('body', body, -L + 0.008, L - 0.008, alu, c, axis='x')
    diff = [(-0.029 + 0.058 * k / 10, 0.013 - 0.013 * math.sin(math.pi * k / 10)) for k in range(11)] + [(0.029, 0.016), (-0.029, 0.016)]
    ob = S.prism('diffuser', diff, -L + 0.008, L - 0.008, bulb, c, axis='x')
    tk.autosmooth(ob, 30)
    polys('grooves', [rect((0, -0.0346, 0.045), (1, 0, 0), (0, 0, 1), 2 * L - 0.03, 0.004), rect((0, 0.0346, 0.045), (-1, 0, 0), (0, 0, 1), 2 * L - 0.03, 0.004)],
          m('slot'), c)
    for x0, x1 in ((-L, -L + 0.009), (L - 0.009, L)):
        tk.box('end_cap', x0, -0.036, 0.0, x1, 0.036, 0.075, alu, c, bevel=0.003, segs=2)
    for x in (-0.9, 0.9):
        tk.cyl('gripper', x, 0, 0.072, 0.09, 0.0065, 0.0045, alu, c, segs=10)
        tk.rod('wire', (x, 0, 0.09), (x, 0, 0.655), 0.0009, m('steel'), c, segs=4)
        tk.cyl('gripper_top', x, 0, 0.655, 0.668, 0.0045, 0.0055, alu, c, segs=10)
        tk.lathe('canopy', [(0.0, 0.668), (0.026, 0.668), (0.032, 0.674), (0.032, 0.68), (0.0, 0.68)], (x, 0, 0), alu, c, segs=18, resample=0)
    tk.cyl('cable_gland', 0.86, 0, 0.072, 0.082, 0.006, 0.005, alu, c, segs=10)
    tk.tube_path('cable', tk.densify([(0.86, 0, 0.08), (0.861, 0.004, 0.12), (0.87, 0.012, 0.3), (0.881, 0.011, 0.5), (0.888, 0.006, 0.668)], 3),
                 0.0016, m('white'), c, segs=5)
    K.centre(0, 0)


# ------------------------------------------------------------------------------------------------ basket stand

def sm_basket_stand(tk):
    """A stand for a stack of shop baskets: a moulded green tray with a raised rim on four little castors, a chrome
    hoop behind the stack, and a little sign holder clipped to the top of the hoop with a basket picture on its card."""
    c = _c()
    hd, ch = m('handle'), m('chrome')
    top = 0.0
    for x, y in ((-0.2, -0.13), (0.2, -0.13), (-0.2, 0.13), (0.2, 0.13)):
        top = castor(c, x, y, r=0.022, w=0.016, segs=12)
    zt = top + 0.038
    tk.soft('tray', -0.25, -0.18, top, 0.25, 0.18, zt, hd, c, r=0.014, cuts=4)
    tk.tube_path('tray_rim', [(u, v, zt + 0.003) for u, v in rrect2(0, 0, 0.238, 0.168, 0.035, 3)], 0.009, hd, c, segs=6, closed=True)
    for s in (-1, 1):
        tk.cyl('socket', s * 0.215, 0.17, zt - 0.01, zt + 0.035, 0.017, 0.015, hd, c, segs=12)
    hoop = [(-0.215, 0.17, zt - 0.005), (-0.215, 0.178, 0.3), (-0.215, 0.19, 0.5), (-0.212, 0.194, 0.55), (-0.19, 0.196, 0.578),
            (0.19, 0.196, 0.578), (0.212, 0.194, 0.55), (0.215, 0.19, 0.5), (0.215, 0.178, 0.3), (0.215, 0.17, zt - 0.005)]
    tk.tube_path('hoop', tk.densify(hoop, 3), 0.0105, ch, c, segs=10)
    h = [tk.box('holder', -0.125, 0.19, 0.515, 0.125, 0.204, 0.69, hd, c, bevel=0.006, segs=2),
         tk.box('card', -0.11, 0.1865, 0.53, 0.11, 0.19, 0.675, m('signcard'), c),
         tk.flat('card_picture', (0, 0.1863, 0.6), (1, 0, 0), (0, 0, 1),
                 [('disc', 0, 0.02, 0.04, 0.04, hd), ('disc', 0, 0.02, 0.032, 0.032, m('signcard')), ('rect', 0, 0.0, 0.11, 0.05, hd),
                  ('rect', -0.03, 0.0, 0.008, 0.035, m('signcard')), ('rect', 0.0, 0.0, 0.008, 0.035, m('signcard')),
                  ('rect', 0.03, 0.0, 0.008, 0.035, m('signcard'))], c)]
    for o in h:
        tk.rot(o, rx=-8, pivot=(0, 0.196, 0.578))
    for sx in (-0.08, 0.08):
        tk.box('clip', sx - 0.012, 0.198, 0.565, sx + 0.012, 0.214, 0.592, hd, c, bevel=0.003, segs=1)
    K.mark('top', (0, 0, zt))
    K.centre(0, 0)


# ------------------------------------------------------------------------------------------------ paper bag

def paper_bag(tk):
    """A kraft paper carrier bag standing open: a square gusseted base, the gussets creased in down the middle,
    the fold line across front and back where the base was folded flat, twisted paper-cord handles glued under
    patches inside the top, and a green leaf printed front and back."""
    c = _c()
    kr, kin = m('kraft'), m('kraft_in')
    hx, hy, H, t = 0.16, 0.085, 0.29, 0.0012
    rnd = random.Random(7)
    zs = [0.0, 0.006, 0.04, 0.083, 0.09, 0.15, 0.21, 0.255, H]
    rows = []
    for z in zs:
        g = 0.0 if z < 0.005 else 0.016 * min(1.0, z / 0.09) ** 0.7
        dent = 0.0022 if abs(z - 0.083) < 1e-4 else 0.0
        pts = []
        nf = 8

        def j(x):
            return rnd.uniform(-0.0007, 0.0007) if (0.0 < z < H and abs(x) > 0.085 and abs(x) < hx - 0.01) else 0.0

        for i in range(nf + 1):
            x = -hx + 2 * hx * i / nf
            pts.append((x, -hy + dent + j(x), z))
        pts += [(hx - g * 0.5, -hy * 0.5, z), (hx - g, 0.0, z), (hx - g * 0.5, hy * 0.5, z)]
        for i in range(nf + 1):
            x = hx - 2 * hx * i / nf
            pts.append((x, hy - dent + j(x), z))
        pts += [(-hx + g * 0.5, hy * 0.5, z), (-hx + g, 0.0, z), (-hx + g * 0.5, -hy * 0.5, z)]
        rows.append(pts)
    shell('bag', rows, t, kr, kin, c, angle=25)
    # the glued patches inside the top, front and back
    yi = -hy + t + 0.0006
    pf = polys('patch', [rect((0, yi, H - 0.03), (-1, 0, 0), (0, 0, 1), 0.17, 0.048)], kr, c)
    mirror_y(dup(pf))
    # twisted cord handles
    y0 = -hy + t + 0.0055
    base = [(-0.055, y0, H - 0.045), (-0.058, y0, H - 0.005), (-0.061, y0 + 0.004, H + 0.04), (-0.046, y0 + 0.012, H + 0.1),
            (0.0, y0 + 0.018, H + 0.124), (0.046, y0 + 0.012, H + 0.1), (0.061, y0 + 0.004, H + 0.04), (0.058, y0, H - 0.005), (0.055, y0, H - 0.045)]
    path = resample(tk.densify(base, 6), 62)
    n = len(path)
    for sy in (1, -1):
        for strand in (0, 1):
            pts = []
            for i, p in enumerate(path):
                tng = (path[min(i + 1, n - 1)] - path[max(i - 1, 0)]).normalized()
                nrm = tng.cross(Vector((0, 1, 0))).normalized()
                bi = tng.cross(nrm)
                ang = i * (math.tau / 5) + strand * math.pi
                q = p + (nrm * math.cos(ang) + bi * math.sin(ang)) * 0.0021
                pts.append((q.x, q.y * sy, q.z))
            tk.tube_path('cord', pts, 0.0024, kr, c, segs=4)
    # the printed leaf, front and back
    yl = -hy - 0.0012
    logo = [tk.flat('logo_ring', (0, yl, 0.17), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.056, 0.056, m('leaf')), ('disc', 0, 0, 0.05, 0.05, kr)], c)]
    yl2 = yl - 0.0012
    lp = [(0.0 + u, v) for u, v in leaf_poly(-0.012, -0.03, 0.07, 0.042, 28, 8)]
    lp2 = leaf_poly(-0.014, -0.022, 0.04, 0.024, -38, 6)
    faces = [[Vector((u, yl2, 0.17 + v)) for u, v in lp], [Vector((u, yl2, 0.17 + v)) for u, v in lp2]]
    logo.append(polys('logo_leaf', faces, m('leaf'), c))
    a = math.radians(28)
    vc = (-0.012 + math.sin(a) * 0.032, yl2 - 0.0004, 0.17 - 0.03 + math.cos(a) * 0.032)
    logo.append(polys('logo_vein', [rect(vc, (math.cos(a), 0, -math.sin(a)), (math.sin(a), 0, math.cos(a)), 0.0022, 0.05)], m('leaf2'), c))
    logo.append(polys('logo_stem', [rect((-0.016, yl2, 0.17 - 0.04), (1, 0, 0), (0, 0, 1), 0.003, 0.022)], m('leaf'), c))
    for o in logo:
        mirror_y(dup(o))
    K.inside('bag', (-hx + 0.012, -hy + 0.006, 0.004), (hx - 0.02, hy - 0.006, H))
    K.mark('handle', (0, 0, H + 0.126))
    K.centre(0, 0)
