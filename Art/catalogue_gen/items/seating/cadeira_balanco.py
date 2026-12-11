import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import bpy, bmesh
from mathutils import Vector
tk = K.start('cadeira_balanco')
M = tk.mat
c = tk.col('item')

# A Brazilian cadeira de balanço de palhinha: dark imbuia wood, turned posts, a seat and back of hand-woven cane
# (palhinha, the open octagon weave) set into the frames, scrolled arms, long rockers on a wide arc.
wood = M('wood_imbuia', '#4A2C1C', rough=0.45, paint=0.05, scale=4)
wood_lt = M('wood_imbuia_turned', '#5C3824', rough=0.4, paint=0.05, scale=5)
cane = M('wood_cane_palhinha', '#D8B97E', rough=0.6, paint=0.04, scale=12)
cane_bg = M('wood_cane_shadow', '#6B4F2E', rough=0.9, paint=0.03, scale=8)

parts = []
R = 1.1                      # rocker radius: the chair rocks about (0, 0, R)
RT = 0.026                   # half depth of a rocker
SEAT = 0.43
XO = 0.235                   # the side frames' x
FY, BY = -0.24, 0.2          # front legs' and back posts' y


def rocker_z(y):
    return R - math.sqrt(R * R - y * y) + RT


def turned(a, b, pattern, name, mat=wood_lt, segs=14):
    """A turned post from a to b: pattern = [(t 0..1, radius)], swept as one smooth tube."""
    a, b = Vector(a), Vector(b)
    pts, rs = [], []
    for t, r in pattern:
        pts.append(a.lerp(b, t))
        rs.append(r)
    return tk.tube_path(name, pts, rs, mat, c, segs=segs)


def slab(name, outline, origin, right, up, thick, mat, bev=0.003):
    """A board cut to a 2-D outline (points in the plane given by right/up from origin), `thick` deep, edges rounded."""
    origin, right, up = Vector(origin), Vector(right).normalized(), Vector(up).normalized()
    nrm = right.cross(up).normalized()
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    vs = [bm.verts.new(origin + right * u + up * v) for u, v in outline]
    f = bm.faces.new(vs)
    r = bmesh.ops.extrude_face_region(bm, geom=[f])
    for v in [g for g in r['geom'] if isinstance(g, bmesh.types.BMVert)]:
        v.co += nrm * thick
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    c.objects.link(ob)
    me.materials.append(mat)
    m = ob.modifiers.new('bev', 'BEVEL')
    m.width = bev
    m.segments = 2
    m.limit_method = 'ANGLE'
    return ob


def palhinha(name, origin, right, up, w, h):
    """Hand-woven cane, the classic open octagon weave: strands across, up, and both diagonals over a shadow ground."""
    origin, right, up = Vector(origin), Vector(right).normalized(), Vector(up).normalized()
    nrm = right.cross(up).normalized()
    out = [tk.box(name + '_ground', 0, 0, 0, 0.001, 0.001, 0.001, cane_bg, c)]
    # replace the stand-in with a real ground quad in the plane, a little behind the strands
    me = out[0].data
    bm = bmesh.new()
    q = [bm.verts.new(origin + right * (sx * w / 2) + up * (sy * h / 2) + nrm * 0.004) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    bm.faces.new(q)
    bm.to_mesh(me)
    bm.free()
    S = 0.016
    r = 0.0017

    def P(u, v, d=0.0):
        return origin + right * u + up * v - nrm * d

    nu, nv = int(w / S), int(h / S)
    for i in range(nv + 1):
        v = -h / 2 + i * h / nv
        out.append(tk.rod(name + '_h', P(-w / 2, v, 0.0005), P(w / 2, v, 0.0005), r, cane, c, segs=4))
    for i in range(nu + 1):
        u = -w / 2 + i * w / nu
        out.append(tk.rod(name + '_v', P(u, -h / 2, 0.0015), P(u, h / 2, 0.0015), r, cane, c, segs=4))
    # diagonals, clipped to the panel
    step = S * math.sqrt(2)
    for sgn in (1, -1):
        k = -w - h
        while k < w + h:
            # line u - sgn*v = k  within |u|<=w/2, |v|<=h/2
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
                out.append(tk.rod(name + '_d', P(pts[0][0], pts[0][1], 0.0025 if sgn > 0 else 0.003),
                                  P(pts[-1][0], pts[-1][1], 0.0025 if sgn > 0 else 0.003), r * 0.9, cane, c, segs=4))
            k += step
    return out


# --- rockers: long, flat-sided, on a wide arc, the tips easing up
for x in (-XO, XO):
    ys = [-0.5 + i * 0.05 for i in range(21)]
    path = [(x, y, rocker_z(y)) for y in ys]
    widths = [0.012] * len(ys)
    depths = [RT * (0.55 + 0.45 * min(1.0, (0.5 - abs(y)) / 0.12)) for y in ys]
    parts.append(K.sweep('rocker', path, widths, depths, wood, c, n=16, p=3.2, resample=2))

# --- front legs (rising to carry the arms) and back posts (raked back), all turned
FRONT_PAT = [(0.0, 0.019), (0.03, 0.021), (0.06, 0.016), (0.16, 0.015), (0.3, 0.019), (0.42, 0.016), (0.55, 0.02),
             (0.6, 0.022), (0.64, 0.016), (0.8, 0.014), (0.9, 0.017), (0.96, 0.015), (1.0, 0.013)]
BACK_PAT = [(0.0, 0.02), (0.02, 0.022), (0.05, 0.017), (0.18, 0.016), (0.3, 0.019), (0.36, 0.02), (0.42, 0.016),
            (0.6, 0.015), (0.85, 0.016), (0.93, 0.018), (0.96, 0.02), (0.985, 0.016), (1.0, 0.0)]
BACK_TOP = (0.37, 1.1)
for x in (-XO, XO):
    parts.append(turned((x, FY, rocker_z(FY) + RT * 0.5), (x, FY - 0.01, 0.66), FRONT_PAT, 'front_leg'))
    parts.append(turned((x, BY, rocker_z(BY) + RT * 0.5), (x * 0.95, BACK_TOP[0], BACK_TOP[1]), BACK_PAT, 'back_post'))
    # finial on top of each back post: a small turned acorn
    parts.append(tk.lathe('finial', [(0.0, 0.0), (0.012, 0.0), (0.017, 0.012), (0.015, 0.028), (0.008, 0.04), (0.0, 0.046)],
                          (x * 0.95, BACK_TOP[0], BACK_TOP[1] - 0.01), wood_lt, c, segs=14, resample=3))


def back_at(z, x):
    """Where a back post is at height z."""
    z0 = rocker_z(BY) + RT * 0.5
    t = (z - z0) / (BACK_TOP[1] - z0)
    return Vector((x + (x * 0.95 - x) * t, BY + (BACK_TOP[0] - BY) * t, z))


# --- the seat: a frame of four rails with a cane panel let into it
parts.append(tk.box('seat_front', -XO, FY - 0.02, SEAT - 0.045, XO, FY + 0.02, SEAT, wood, c, bevel=0.006, segs=2))
parts.append(tk.box('seat_back', -XO, BY - 0.02, SEAT - 0.045, XO, BY + 0.02, SEAT, wood, c, bevel=0.006, segs=2))
for x in (-XO, XO):
    parts.append(tk.box('seat_side', x - 0.02, FY, SEAT - 0.045, x + 0.02, BY, SEAT, wood, c, bevel=0.006, segs=2))
parts += palhinha('seat_cane', (0, (FY + BY) / 2, SEAT - 0.004), (1, 0, 0), (0, 1, 0), 2 * XO - 0.05, BY - FY - 0.05)
# a beaded rim where the cane is pegged into the frame
rim = [(-XO + 0.025, FY + 0.025, SEAT + 0.002), (XO - 0.025, FY + 0.025, SEAT + 0.002),
       (XO - 0.025, BY - 0.025, SEAT + 0.002), (-XO + 0.025, BY - 0.025, SEAT + 0.002)]
parts.append(tk.tube_path('seat_bead', rim, 0.004, wood_lt, c, segs=6, closed=True))

# --- stretchers: two turned ones each side, one across the front
for x in (-XO, XO):
    parts.append(turned((x, FY, 0.2), (x, BY, 0.2), [(0, 0.01), (0.15, 0.012), (0.5, 0.009), (0.85, 0.012), (1, 0.01)], 'side_stretch', segs=10))
parts.append(turned((-XO, FY, 0.24), (XO, FY, 0.24), [(0, 0.01), (0.15, 0.012), (0.5, 0.009), (0.85, 0.012), (1, 0.01)], 'front_stretch', segs=10))

# --- arms: flat-topped, sweeping from the back post forward and rolling under into a scroll over the front leg
for x in (-XO, XO):
    a = back_at(0.67, x)
    path = [(x, a.y, 0.67), (x, 0.12, 0.665), (x, -0.05, 0.66), (x, -0.2, 0.655), (x, -0.27, 0.652), (x, -0.305, 0.64),
            (x, -0.315, 0.618), (x, -0.3, 0.6), (x, -0.282, 0.608)]
    widths = [0.02, 0.024, 0.026, 0.027, 0.027, 0.026, 0.024, 0.02, 0.017]
    depths = [0.013, 0.013, 0.013, 0.013, 0.013, 0.012, 0.011, 0.01, 0.009]
    parts.append(K.sweep('arm', path, widths, depths, wood, c, n=16, p=3.0, resample=4))

# --- the back: a lower rail, a shaped crest rail, and a cane panel between, all leaning with the posts
lo_l, lo_r = back_at(0.5, -XO), back_at(0.5, XO)
hi_l, hi_r = back_at(1.0, -XO), back_at(1.0, XO)
up = (hi_l - lo_l).normalized()
right = Vector((1, 0, 0))
nrm = right.cross(up)
parts.append(turned(lo_l, lo_r, [(0, 0.014), (0.1, 0.016), (0.5, 0.013), (0.9, 0.016), (1, 0.014)], 'back_low', mat=wood, segs=12))
# crest rail: a board with an arched top and little ears, bowed slightly round the sitter's back
mid = (back_at(0.96, -XO) + back_at(0.96, XO)) / 2
W = 2 * XO * 0.96
outline = []
for i in range(31):
    t = -1 + 2 * i / 30
    u = t * W / 2
    outline.append((u, -0.04))
for i in range(31):
    t = 1 - 2 * i / 30
    u = t * W / 2
    v = 0.035 + 0.03 * (1 - t * t) + 0.012 * math.exp(-((abs(t) - 0.88) / 0.07) ** 2)
    outline.append((u, v))
crest = slab('crest', outline, mid - nrm * 0.012, right, up, 0.024, wood, bev=0.004)
# bow it: push the middle back
for v in crest.data.vertices:
    v.co += nrm * (-0.025 * (1 - (v.co.x / (W / 2)) ** 2))
parts.append(crest)
# carved rosette in the middle of the crest
rose_at = mid + up * 0.03 - nrm * 0.016
parts.append(tk.lathe('rosette', [(0.0, 0.0), (0.022, 0.0), (0.024, 0.004), (0.016, 0.008), (0.008, 0.007), (0.0, 0.011)],
                      tuple(rose_at), wood_lt, c, segs=16, axis='y', resample=3))
tk.rot(parts[-1], rx=180 + math.degrees(math.atan2(up.y, up.z)), pivot=tuple(rose_at))
# cane panel
pm = (back_at(0.75, -XO) + back_at(0.75, XO)) / 2
parts += palhinha('back_cane', pm + nrm * 0.004, right, up, 2 * XO - 0.06, (hi_l - lo_l).length * 0.74)
# narrow frame stiles round the back cane
for x in (-XO + 0.03, XO - 0.03):
    a, b = back_at(0.52, 0) + Vector((x, 0, 0)), back_at(0.93, 0) + Vector((x, 0, 0))
    parts.append(tk.rod('back_stile', a, b, 0.008, wood, c, segs=8))

# the chair rocks about the middle of its rockers' arc
K.mark('rock', (0, 0, R))
K.mark('seat', (0, -0.02, SEAT))

tk.join(parts, 'cadeira_balanco')
K.finish()
