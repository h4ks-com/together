"""Shoes to wear:  KIT_NOSCALE=1 blender -b --factory-startup -P shoes.py -- shoes_comet|shoes_swift

A pair standing side by side. The upper is one surface S(a, k): a goes round the foot (0 at the toe, 180 at the heel), k up from
the sole to the collar and over it down to the insole. Panels, stitching, eyelets and laces all lie on that same surface."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cat_kit as K, flykit as F
from mathutils import Vector
V = Vector
want = sys.argv[sys.argv.index('--') + 1]; high = want == 'shoes_comet'
tk = K.start(want); c = tk.col('item'); M = tk.mat
sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(min(1, max(0, (x - a) / (b - a))))

# heel: y z, toe: y z, half width at the ball, half width at the heel
LOW = [(-.130, .030, .146, .026, .0455, .0320), (-.134, .046, .1475, .040, .0475, .0340), (-.134, .062, .139, .057, .0465, .0345), (-.131, .078, .116, .075, .0430, .0335), (-.127, .092, .086, .092, .0385, .0320),
       (-.124, .103, .058, .106, .0345, .0315)]
HIGH = LOW[:-1] + [(-.123, .108, .060, .110, .0345, .0315), (-.121, .130, .040, .134, .0325, .0312), (-.122, .154, .030, .158, .0325, .0320), (-.1245, .176, .0285, .178, .0335, .0332)]
TOP = HIGH if high else LOW + [(-.1265, .116, .046, .117, .0340, .0325)]
h, z, t, tz, w, u = TOP[-1]
OVER = [(h + .002, z + .0055, t - .002, tz + .0055, w - .0015, u - .0015), (h + .007, z + .0045, t - .008, tz + .0045, w - .006, u - .006), (h + .0095, z - .006, t - .0115, tz - .006, w - .0085, u - .0085),
        (h + .0095, z - .035, t - .010, tz - .035, w - .0085, u - .0085), (-.118, .045, .095, .045, .034, .025), (-.112, .041, .088, .041, .028, .020), (-.02, .041, .02, .041, .004, .004)]
RINGS = TOP + OVER; LAST = len(TOP) - 1


def ring(k):
    k = min(max(k, 0), len(RINGS) - 1); i = min(int(k), len(RINGS) - 2); f = k - i
    P = [RINGS[min(max(j, 0), len(RINGS) - 1)] for j in (i - 1, i, i + 1, i + 2)]
    return [0.5 * (2 * b + (c_ - a) * f + (2 * a - 5 * b + 4 * c_ - d) * f * f + (3 * b - a - 3 * c_ + d) * f ** 3) for a, b, c_, d in zip(*P)]


def raw(a, k):
    hy, hz, ty, tz_, wb, wh = ring(k); r = math.radians(a); s = math.cos(r)
    e = (s + 1) / 2; y = hy + (ty - hy) * e; n = 2.35
    side = math.copysign(abs(math.sin(r)) ** (2 / n), math.sin(r)); half = wh + (wb - wh) * sm(.30, .72, e)
    waist = 1 - .07 * math.exp(-((e - .46) / .13) ** 2) * (1 - sm(2, 5, k))
    return V((side * half * waist + .007 * sm(.5, 1, e) * (1 - sm(3, 6, k)), y, hz + (tz_ - hz) * e))


def nrm(a, k):
    k = min(k, LAST); d1 = raw(a + 1.5, k) - raw(a - 1.5, k); d2 = raw(a, min(k + .08, LAST)) - raw(a, k - .08); n = d1.cross(d2).normalized(); p = raw(a, k)
    return n if n.dot(V((p.x, p.y - .01, .02))) > 0 else -n


def S(a, k, off=0.0, side=1):              # on the model: the toe is towards -y
    p = raw(a, k) + (nrm(a, k) * off if off else V((0, 0, 0))); return V((p.x * side, -p.y, p.z))


def panel(a, k):
    """Which piece of the upper a spot is on, and how far that piece stands proud."""
    b = abs(((a + 180) % 360) - 180); y = raw(a, k).y
    if k > LAST + .25: return 3, 0
    if k > LAST - .12: return 2, .0012                                           # the collar's piping
    tongue = b < 15 + 5 * sm(3.2, LAST, k) and k > 3.05
    if tongue: return 4, -.0022
    if k > 2.75 and b < 33 + 7 * sm(3.2, LAST, k): return 1, .0024                # the strip the eyelets are in
    if y > .098 - .012 * math.cos(math.radians(b * 2)) and k < 2.8: return (5 if high else 1), .0020      # toe cap
    if b > 148 - 9 * k and k < (5.2 if high else 4.6): return 1, .0022             # heel piece
    if k < .55: return 1, .0017
    return 0, 0


N, PER = 144, 9
def shoe(side, dx, turn):
    obs = []; ks = []
    for i in range(len(RINGS) - 1): ks += [i + q / PER for q in range(PER)]
    ks.append(len(RINGS) - 1.0); A = [360 * j / N for j in range(N)]
    pan = [[panel(a, k) for a in A] for k in ks]
    def lift(i, j):                        # a soft step at a panel's edge instead of a cliff
        q = [pan[min(max(i + di, 0), len(ks) - 1)][(j + dj) % N][1] for di in (-1, 0, 1) for dj in (-1, 0, 1)]; return sum(q) / 9
    rows = [[S(a, k, lift(i, j), side) for j, a in enumerate(A)] for i, k in enumerate(ks)]
    obs.append(F.sheet('upper', rows, UP, c, mat_of=lambda i, j: pan[i][j][0], loop=True, flip=(side < 0), angle=50, caps=None))
    # stitching along the panels: short raised threads
    def stitch(line, off=.0031):
        for q in range(0, len(line) - 1, 2):
            (a0, k0), (a1, k1) = line[q], line[q + 1]; obs.append(tk.tube_path('st', [S(a0, k0, off, side), S((a0 + a1) / 2, (k0 + k1) / 2, off + .0005, side), S(a1, k1, off, side)], .00042, THREAD, c, segs=5))
    for sg in (1, -1):
        stitch([(sg * (30.5 + 7 * sm(3.2, LAST, k)), k) for k in [2.95 + (LAST - .25 - 2.95) * q / 43 for q in range(44)]])
        stitch([(180 - sg * (29 + 9 * k), k) for k in [.6 + ((5.0 if high else 4.4) - .6) * q / 31 for q in range(32)]])
    # eyelets and laces
    n = 8 if high else 6; kk = [3.15 + (LAST - .45 - 3.15) * q / (n - 1) for q in range(n)]; ea = lambda k: 22.5 + 5.5 * sm(3.2, LAST, k)
    for k in kk:
        for sg in (1, -1):
            p = S(sg * ea(k), k, .0034, side); m = (S(sg * ea(k), k, .02, side) - p).normalized(); q = m.cross(V((0, 0, 1))).normalized(); r = m.cross(q)
            obs.append(tk.tube_path('eye', [p + (q * math.cos(t) + r * math.sin(t)) * .0031 for t in [i * math.pi / 8 for i in range(16)]], .0009, METAL, c, segs=6, closed=True))
    def lace(a0, k0, a1, k1, over):
        pts = []
        for q in range(13):
            f = q / 12; a = a0 + (a1 - a0) * f; k = k0 + (k1 - k0) * f; pts.append(S(a, k, .0036 + .0030 * math.sin(math.pi * f) + over * math.exp(-((f - .5) / .16) ** 2), side))
        obs.append(F.sweep('lace', pts, [(.0027 * math.cos(t), .0011 * math.sin(t)) for t in [i * math.pi / 5 for i in range(10)]], LACE, c, up=nrm((a0 + a1) / 2, (k0 + k1) / 2).reflect(V((0, 1, 0)))))
    lace(-ea(kk[0]), kk[0], ea(kk[0]), kk[0], 0)
    for q in range(n - 1):
        lace(-ea(kk[q]), kk[q], ea(kk[q + 1]), kk[q + 1], 0); lace(ea(kk[q]), kk[q], -ea(kk[q + 1]), kk[q + 1], .0022)
    # the bow: a knot, two loops that droop, two ends with tips
    kb = kk[-1] + .12; o = S(0, kb, .009, side); f = (S(0, kb, .02, side) - o).normalized(); x = V((1, 0, 0)); up = x.cross(f).normalized(); up = up if up.z > 0 else -up
    obs.append(tk.blob('knot', tuple(o), (.0052, .0042, .0042), LACE, c, segs=14, rings=9))
    for sg in (1, -1):
        loop = [o + x * sg * a + up * b + f * d for a, b, d in ((0, 0, 0), (.010, .008, .004), (.022, .011, .006), (.032, .004, .005), (.034, -.007, .002), (.026, -.011, .001), (.013, -.006, .002), (0, 0, 0))]
        obs.append(tk.tube_path('loop', tk.densify([tuple(p) for p in loop], 5), .0019, LACE, c, segs=7))
        end = [o + x * sg * a + up * b + f * d for a, b, d in ((0, 0, 0), (.006, -.010, .004), (.013, -.022, .004), (.017, -.034, .001))]
        obs.append(tk.tube_path('end', tk.densify([tuple(p) for p in end], 5), .0017, LACE, c, segs=7)); obs.append(tk.rod('tip', tuple(end[-1]), tuple(end[-1] + (end[-1] - end[-2]).normalized() * .009), .0015, METAL, c, segs=8))
    # the sole: a soft foam wedge, thicker at the heel, its toe lifted, with grooves and a tread
    def out(a, grow, zb):
        p = raw(a, .15); n_ = V((p.x, p.y - .006, 0)).normalized(); p = p + n_ * grow; spring = .012 * sm(.07, .15, p.y) + .004 * sm(-.10, -.14, p.y); thick = (.036 if high else .040) - .010 * sm(-.05, .10, p.y)
        return V((p.x * side, -p.y, spring * (1 - zb * .35) + thick * zb))
    flare = .004 if high else .0065
    prof = [(-.0065, 0), (-.001, .012), (flare * .7, .10), (flare, .25), (flare * .92, .40), (flare * .45, .445), (flare * .45, .485), (flare * .95, .53), (flare * .9, .74), (flare * .55, .90), (.0005, 1.0), (-.007, 1.02)]
    wave = (lambda a: 0) if high else (lambda a: .05 * math.sin(math.radians(a * 5)))
    rows = [[out(a, g, min(1.02, zz + (wave(a) if .2 < zz < .8 else 0))) for a in A] for g, zz in prof]
    obs.append(F.sheet('sole', rows, SOLE, c, mat_of=lambda i, j: 1 if 4 <= i <= 6 else 2 if i < 2 else 0, loop=True, flip=(side < 0), angle=48, caps='both'))
    for q in range(11):                    # tread bars, seen when one lies over
        y = -.112 + .0225 * q; half = (.026 + .012 * sm(-.02, .07, y)) * (1 - .35 * sm(.09, .13, y)); sp = .012 * sm(.07, .15, y) + .004 * sm(-.10, -.14, y)
        obs.append(tk.tube_path('tread', [(side * (half * f_ + .004), -(y - .006 * abs(f_)), sp + .0006) for f_ in (-1, -.5, 0, .5, 1)], .0022, SOLE[2], c, segs=6))
    # a loop to pull them on by
    p = [S(180, LAST - .9, .003, side), S(180, LAST - .4, .010, side), S(180, LAST - .02, .0105, side), S(180, LAST + .12, .004, side)]
    obs.append(F.sweep('pull', [V(q) for q in tk.densify([tuple(q) for q in p], 5)], [(.006 * math.cos(t), .0011 * math.sin(t)) for t in [i * math.pi / 6 for i in range(12)]], UP[2], c, up=V((0, 1, 0))))
    (comet if high else stripes)(obs, side)
    ob = tk.join(obs, 'shoe'); tk.rot(ob, rz=turn)
    for v in ob.data.vertices: v.co.x += dx
    ob.data.update(); return ob


def patch(obs, name, edge, mat, side, off=.0034, deep=.0016):
    """A shape cut from soft stuff and sewn on: its edge given round a middle, as (a, k) on the upper."""
    ma = sum(a for a, _ in edge) / len(edge); mk = sum(k for _, k in edge) / len(edge)
    rows = [[S(ma + (a - ma) * g, mk + (k - mk) * g, o, side) for a, k in edge] for g, o in ((1.0, off - deep), (1.0, off), (.93, off + .0007), (.6, off + .0011), (.25, off + .0012), (.02, off + .0012))]
    obs.append(F.sheet(name, rows, mat, c, loop=True, flip=False, angle=45)); import bmesh
    me = obs[-1].data; bm = bmesh.new(); bm.from_mesh(me)
    p = S(ma, mk, 0, side); n = S(ma, mk, .02, side) - p
    if sum((f.normal.dot(n) * f.calc_area() for f in bm.faces)) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    bm.to_mesh(me); bm.free()


def comet(obs, side):
    """A gold star on the ankle with a tail of three stripes that streams back round the heel."""
    for sg in (1, -1):
        a0, k0, ra, rk = sg * 93, 4.55, 13.5, .80
        star = []
        for i in range(10):
            for q in range(3):
                t0, t1 = math.pi / 2 + i * math.pi / 5, math.pi / 2 + (i + 1) * math.pi / 5; r0, r1 = (1, .52) if i % 2 == 0 else (.52, 1); f = q / 3
                x_, y_ = (math.cos(t0) * r0 * (1 - f) + math.cos(t1) * r1 * f), (math.sin(t0) * r0 * (1 - f) + math.sin(t1) * r1 * f); star.append((a0 - sg * x_ * ra, k0 + y_ * rk))
        for j, (dk, l, m) in enumerate(((.42, 46, TAIL[0]), (0, 56, TAIL[1]), (-.42, 46, TAIL[2]))):
            up, dn = [], []
            for q in range(15):
                f = q / 14; a = a0 + sg * (9 + l * f); k = k0 + dk * (1 - .25 * f) + .55 * f * f; w_ = .19 * (1 - f) ** .7 + .012; up.append((a, k + w_)); dn.append((a, k - w_))
            rows = [[S(a, k, .0026, side) for a, k in up], [S(a, k - .02, .0042, side) for a, k in up], [S(a, k + .02, .0042, side) for a, k in dn], [S(a, k, .0026, side) for a, k in dn]]
            obs.append(F.sheet('tail', rows, m, c, flip=(sg * side > 0), angle=50))
        patch(obs, 'star', star, TAIL[1], side, off=.0048)


def stripes(obs, side):
    """Three stripes leaning back along each side, as if the air had drawn them."""
    for sg in (1, -1):
        for j, m in enumerate(TAIL):
            rows_u, rows_d = [], []
            for q in range(21):
                f = q / 20; a = sg * (62 + j * 13 + 50 * f); k = 1.0 + 3.1 * f ** 1.35; w_ = (.30 - .12 * f) * math.sin(math.pi * min(1, .12 + f * .95)) ** .5 + .01; rows_u.append((a + sg * 2.2, k + w_)); rows_d.append((a - sg * 2.2, k - w_))
            rows = [[S(a, k, .0012, side) for a, k in rows_u], [S(a, k - .02, .0030, side) for a, k in rows_u], [S(a, k + .02, .0030, side) for a, k in rows_d], [S(a, k, .0012, side) for a, k in rows_d]]
            obs.append(F.sheet('stripe', rows, m, c, flip=(sg * side > 0), angle=50))


if high:
    UP = [M('fabric_comet_canvas', '#6C5BB8', rough=.85, paint=.06, scale=9), M('leather_comet_panel', '#F6E7D4', rough=.55, paint=.04, scale=9), M('fabric_comet_piping', '#F2A23C', rough=.8, paint=.03), M('fabric_comet_lining', '#F7C6D2', rough=.95, paint=.05, scale=9), M('fabric_comet_tongue', '#7D6CC8', rough=.9, paint=.06, scale=9), M('rubber_comet_toe', '#FFF6EA', rough=.5, paint=.02)]
    SOLE = [M('rubber_comet_sole', '#FFF6EA', rough=.55, paint=.02), M('rubber_comet_line', '#F2A23C', rough=.5, paint=.02), M('rubber_comet_tread', '#E9808F', rough=.7, paint=.03)]
    TAIL = [M('fabric_comet_rose', '#F08A9B', rough=.8, paint=.04), M('fabric_comet_gold', '#FFC94D', rough=.6, paint=.04), M('fabric_comet_sky', '#8CCFE4', rough=.8, paint=.04)]; LACE = M('fabric_comet_lace', '#FFFDF6', rough=.9, paint=.02); THREAD = M('fabric_comet_thread', '#FFDE8F', rough=.9, paint=0)
else:
    UP = [M('fabric_swift_knit', '#57BFAE', rough=.9, paint=.07, scale=12), M('leather_swift_panel', '#2F8F8C', rough=.55, paint=.04, scale=9), M('fabric_swift_piping', '#FF8F6B', rough=.8, paint=.03), M('fabric_swift_lining', '#FFE3C9', rough=.95, paint=.05, scale=9), M('fabric_swift_tongue', '#7FD3C4', rough=.9, paint=.06, scale=9), M('rubber_swift_toe', '#2F8F8C', rough=.5, paint=.02)]
    SOLE = [M('rubber_swift_sole', '#FFFAF0', rough=.6, paint=.02), M('rubber_swift_line', '#FF8F6B', rough=.5, paint=.02), M('rubber_swift_tread', '#3C5560', rough=.7, paint=.03)]
    TAIL = [M('fabric_swift_coral', '#FF8F6B', rough=.7, paint=.04), M('fabric_swift_cream', '#FFF4DF', rough=.7, paint=.04), M('fabric_swift_sun', '#FFCF5C', rough=.7, paint=.04)]; LACE = M('fabric_swift_lace', '#FFF8EC', rough=.9, paint=.02); THREAD = M('fabric_swift_thread', '#D8F5EC', rough=.9, paint=0)
METAL = M('metal_shoe_eyelet', '#D9B777', rough=.3, paint=.02)
shoe(1, .064, -6); shoe(-1, -.064, 5)
K.finish()
