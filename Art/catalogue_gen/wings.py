"""Wings to wear:  blender -b --factory-startup -P wings.py -- wings_angel|wings_dark|wings_dragon|wings_fairy

Each wing is modelled folded, on its stand, and is a piece of its own ('wing_l', 'wing_r', pivot at the shoulder blade). Every
point carries two numbers in its only texture coordinate: which bone it goes with (0-2 the arm, 3 and up the ribs) and how far
towards the next one (feathers: 0; skin between two ribs: 0 to 1). The bones themselves are in
Game/Assets/Resources/Wings/<id>.json and Fly/WingRig.cs lays them out with the same sums as pose() here.

A wing's own space: o outwards, u up, b backwards from the body."""
import os, sys, math, json, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import cat_kit as K
from mathutils import Vector, Matrix
V = Vector
HERE = os.path.dirname(os.path.abspath(__file__))
H, X = 1.2, 0.075                        # where they sit on the stand: how high, and how far each from the middle
ROOT = V((X, 0.1, H))


class Wing:
    def __init__(self, lens, fold, open_, psi):
        self.lens, self.fold, self.open, self.psi, self.ribs = lens, [V(d).normalized() for d in fold], [V(d).normalized() for d in open_], psi, []

    def rib(self, **k):
        self.ribs.append(dict(dict(t=0, oa=0, fa=0, of=0, oo=0, rf=0, ro=0, len=0.5, row=0), **k)); return len(self.ribs) - 1

    def joints(self):
        p = [V((0, 0, 0))]
        for l, d in zip(self.lens, self.fold): p.append(p[-1] + d * l)
        return p

    def arm(self, t):
        p = self.joints(); tot = sum(self.lens); s = t * tot
        for i, l in enumerate(self.lens):
            if s <= l or i == len(self.lens) - 1: return p[i].lerp(p[i + 1], s / l)
            s -= l

    def frame(self, i):
        """The folded place of a rib: its root, its way along, its side, and what it lies on (N)."""
        r = self.ribs[i]; a, ps = math.radians(r['fa']), math.radians(self.psi)
        A = V((math.cos(ps), 0, math.sin(ps))); N = V((-math.sin(ps), 0, math.cos(ps))); D = V((0, -1, 0))
        L = A * math.cos(a) + D * math.sin(a)
        N2 = Matrix.Rotation(math.radians(r['rf']), 3, L) @ N
        return self.arm(r['t']) + N * r['of'], L, N2.cross(L), N2


W = None
def out(p, side):                         # a wing's own space -> the model
    return ROOT * 1 + V((p.x, p.z, p.y)) if side > 0 else V((-ROOT.x, ROOT.y, ROOT.z)) + V((-p.x, p.z, p.y))


class Sheet:
    """Faces gathered for one wing: points in its own space, each with its bone and share."""
    def __init__(self): self.v, self.t, self.f, self.m = [], [], [], []
    def grid(self, rows, tags, mat, flip=False, loop=False):
        b = len(self.v); n = len(rows[0])
        for r, t in zip(rows, tags): self.v += r; self.t += t
        for i in range(len(rows) - 1):
            for j in range(n if loop else n - 1):
                j2 = (j + 1) % n; q = [b + i * n + j, b + i * n + j2, b + (i + 1) * n + j2, b + (i + 1) * n + j]
                self.f.append(q[::-1] if flip else q); self.m.append(mat)
    def tube(self, pts, rad, tags, mat, segs=6, ref=None):
        rows, tg = [], []
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized(); s = d.cross(ref or V((0.3, 0.2, 1))).normalized(); q = s.cross(d)
            rows.append([p + (s * math.cos(h) + q * math.sin(h)) * rad[i] for h in [k * 2 * math.pi / segs for k in range(segs)]]); tg.append([tags[i]] * segs)
        self.grid(rows, tg, mat, loop=True); b = len(self.v)
        for end, flip in ((0, False), (-1, True)):
            c = len(self.v); self.v.append(pts[end]); self.t.append(tags[end]); r0 = c - segs * len(rows) if end == 0 else c - segs - (1 if end == -1 else 0)
            base = b - segs * len(rows) if end == 0 else b - segs
            for k in range(segs):
                q = [base + k, base + (k + 1) % segs, c]; self.f.append(q if flip else q[::-1]); self.m.append(mat)
    def build(self, name, mats, coll, side):
        me = bpy.data.meshes.new(name); me.from_pydata([out(p, side) for p in self.v], [], self.f if side > 0 else [f[::-1] for f in self.f])
        for m in mats: me.materials.append(m)
        me.polygons.foreach_set('material_index', self.m); me.polygons.foreach_set('use_smooth', [True] * len(self.f))
        uv = me.uv_layers.new(name='bone')
        for l in me.loops: uv.data[l.index].uv = self.t[l.vertex_index]
        me.update(); ob = bpy.data.objects.new(name, me); coll.objects.link(ob); return ob


def feather(s, w, i, half, mats, rng, sharp=0.0, quill=None, steps=9, across=(-1, -0.55, 0, 0.55, 1), ragged=0.0, curve=0.05):
    """One feather along rib i: a cambered vane, narrower at the quill, its tip round or pointed, the odd barb parted."""
    P, L, S, N = w.frame(i); ln = w.ribs[i]['len']; tag = (i + 3, 0.0); nick = [rng.random() < 0.35 for _ in range(steps)]
    def wide(u):
        root = min(1, 0.22 + u * 3.2); tip = max(0.0, 1 - max(0, (u - (0.62 if sharp else 0.8)) / (0.385 if sharp else 0.205)) ** (1.25 if sharp else 2.1)); return half * root * (tip ** (0.8 if sharp else 0.55))
    def at(u, x, h):
        c = half * 0.22 * x * x + curve * ln * u * u                      # its vane falls away at the edges, its tip bends in
        lop = 0.82 if x < 0 else 1.1                                       # the leading vane is the narrower one
        e = wide(u) * x * lop
        if ragged and abs(x) > 0.9: e *= 1 - ragged * rng.random()
        return P + L * (ln * (u + (0.012 if abs(x) > 0.9 and nick[int(u * (steps - 1))] else 0))) + S * (e + 0.05 * ln * u * u) + N * (h - c)
    us = [k / (steps - 1) for k in range(steps)]; us = [u ** 0.9 for u in us]
    th = 0.0011; top = [[at(u, x, th) for x in across] for u in us]; state = [[V((p.x, p.y, p.z)) - N * 2 * th for p in r] for r in top]
    tg = [[tag] * len(across) for _ in us]; m = mats[i % len(mats)] if isinstance(mats, (list, tuple)) else mats
    s.grid(top, tg, m); s.grid(state, tg, m, flip=True)
    if quill is not None:
        q = [at(u, 0, th) for u in us[:-1]]; s.tube(q, [0.0032 * (1 - 0.75 * k / len(q)) * (1 + ln) for k in range(len(q))], [tag] * len(q), quill, segs=5, ref=N)


def arms(s, w, r0, r1, mat, knob=1.15):
    p = w.joints(); n = len(w.lens)
    for i in range(n):
        a, b = p[i], p[i + 1]; ra, rb = r0 + (r1 - r0) * i / n, r0 + (r1 - r0) * (i + 1) / n
        pts = [a.lerp(b, q) for q in (0.0, 0.08, 0.3, 0.6, 0.92, 1.0)]
        s.tube(pts, [ra * 0.95, ra * knob, ra, rb, rb * knob, rb * 0.95], [(i, 0.0)] * 6, mat, segs=10)
        d = (b - a).normalized(); s1 = d.orthogonal().normalized(); s2 = d.cross(s1); rows = []      # a ball in the joint, so that it never opens a gap
        for k in range(7):
            h = math.pi * k / 6; rows.append([b - d * math.cos(h) * rb * knob * 1.02 + (s1 * math.cos(g) + s2 * math.sin(g)) * max(1e-4, math.sin(h)) * rb * knob * 1.02 for g in [j * math.pi / 5 for j in range(10)]])
        s.grid(rows, [[(i, 0.0)] * 10] * 7, mat, loop=True, flip=True)


def keys(ks, t):
    for (a, x), (b, y) in zip(ks, ks[1:]):
        if t <= b: return x + (y - x) * (t - a) / (b - a)
    return ks[-1][1]


def feathered(dark):
    """Primaries on the hand, secondaries along the forearm, then three rows of coverts over them behind, two in front."""
    tk = K.tk; rng = random.Random(7 if dark else 3); big = 1.1 if dark else 1.0
    w = Wing([0.24, 0.34, 0.25], [(0.55, 0.62, 0.50), (0.30, 0.93, 0.22), (0.20, -0.96, 0.22)], [(0.87, 0.44, 0.22), (0.95, 0.31, -0.04), (0.985, 0.04, -0.14)], 38)
    cols = (('#2B2438', '#3A2F4D'), ('#40345A', '#4A3B65'), ('#54447A', '#473862'), '#4A3B65', '#8B78AE') if dark else (('#FBF4E6', '#F1E5D2'), ('#FFFAF0', '#F5EBDB'), ('#FFFFFF', '#FBF3E6'), '#FFF7EA', '#D9C6AE')
    n = 'dark' if dark else 'white'
    mats = [tk.mat('fabric_feather_%s_%d' % (n, i), c, rough=0.8, paint=0.04, scale=9) for i, c in enumerate((*cols[0], *cols[1], *cols[2], cols[3], cols[4]))]
    s = Sheet(); arms(s, w, 0.027, 0.015, 6)
    def row(count, t0, t1, oa, fa, ln, half, of, oo, name, m, quill=None, roll=7, **kw):
        for k in range(count):
            q = k / (count - 1); t = t0 + (t1 - t0) * q; side = -1 if of < 0 else 1
            i = w.rib(t=t, oa=keys(oa, t) + (rng.uniform(-1.6, 1.6) if dark else 0), fa=keys(fa, t), len=keys(ln, t) * big * (rng.uniform(0.93, 1.05) if dark else rng.uniform(0.985, 1.015)), of=of + side * 0.0012 * k, oo=oo, rf=roll * 0.6 * side, ro=roll * side, row=name)
            feather(s, w, i, half * big, m, rng, sharp=1.0 if dark else 0.0, quill=quill, ragged=0.16 if dark else 0.0, **kw)
    OA = [(0, 106), (0.3, 98), (0.68, 70), (0.8, 46), (1, 2)]; FA = [(0, 104), (0.68, 86), (1, 91)]
    row(14, 0.06, 0.69, OA, FA, [(0, 0.42), (0.4, 0.58), (0.7, 0.8)], 0.052, 0.004, 0.0, 1, [0, 1], quill=7)
    row(10, 0.73, 1.0, OA, FA, [(0.7, 0.86), (0.93, 1.06), (1, 1.0)], 0.048, 0.022, 0.0, 0, [1, 0], quill=7, steps=11)
    row(22, 0.04, 0.99, OA, FA, [(0, 0.26), (0.6, 0.36), (1, 0.44)], 0.04, 0.040, 0.011, 2, [2, 3], steps=7)
    row(22, 0.03, 0.98, OA, FA, [(0, 0.17), (0.6, 0.23), (1, 0.26)], 0.033, 0.068, 0.019, 3, [3, 2], steps=6)
    row(22, 0.02, 0.97, OA, FA, [(0, 0.10), (0.6, 0.14), (1, 0.15)], 0.027, 0.096, 0.026, 4, [4, 5], steps=6)
    row(20, 0.04, 0.98, OA, FA, [(0, 0.24), (0.6, 0.33), (1, 0.4)], 0.04, -0.006, -0.011, 2, [3, 2], steps=7)
    row(20, 0.03, 0.97, OA, FA, [(0, 0.12), (0.6, 0.17), (1, 0.19)], 0.03, -0.032, -0.022, 4, [4, 5], steps=6)
    # small ones laid back over the arm itself, so that no bone shows
    up = [(0, 60), (0.68, 30), (1, -14)]
    for of, oo in ((0.03, 0.03), (-0.028, -0.026)): row(18, 0.02, 0.99, up, [(0, 70), (0.68, 60), (1, 110)], [(0, 0.085), (1, 0.07)], 0.022, of, oo, 5, [5, 4], roll=4, steps=5)
    return w, s, mats


def skin(s, w, a, b, mat, per=6, outs=14, scallop=0.12, start=0.0, vein=None, th=0.0012, swell=0.0, hem=None):
    """The skin between two ribs, both faces, its edge drawn in between them; and fine veins in it."""
    Pa, La, _, Na = w.frame(a); Pb, Lb, _, Nb = w.frame(b); la, lb = w.ribs[a]['len'], w.ribs[b]['len']; N = (Na + Nb).normalized()
    def at(f, r):
        k = 1 - scallop * 4 * f * (1 - f) + swell * 4 * f * (1 - f)
        return (Pa + La * la * r * k).lerp(Pb + Lb * lb * r * k, f)
    rows, tags = [], []
    for i in range(outs + 1):
        r = start + (1 - start) * i / outs; rows.append([at(j / per, r) for j in range(per + 1)]); tags.append([(a + 3, min(0.9999, j / per)) for j in range(per + 1)])
    s.grid([[p + N * th for p in r] for r in rows], tags, mat, flip=True); s.grid([[p - N * th for p in r] for r in rows], tags, mat)
    if vein is not None:
        for f0, f1 in ((0.2, 0.34), (0.8, 0.66)):
            n = 9; pts = [at(f0 + (f1 - f0) * q / (n - 1), 0.16 + 0.8 * q / (n - 1)) for q in range(n)]
            s.tube(pts, [0.0034 * (1 - 0.7 * q / n) for q in range(n)], [(a + 3, f0 + (f1 - f0) * q / (n - 1)) for q in range(n)], vein, segs=5, ref=N)
    if hem is not None: s.tube(rows[-1], [0.0042] * (per + 1), tags[-1], hem, segs=5, ref=N)


def bone(s, w, i, r0, r1, mat, knuckles=(0.36, 0.68), tip=None):
    P, L, S, N = w.frame(i); ln = w.ribs[i]['len']; n = 15; pts = [P + L * ln * q / (n - 1) for q in range(n)]
    rad = [(r0 + (r1 - r0) * q / (n - 1)) * (1 + 0.45 * max(0, 1 - min([abs(q / (n - 1) - k) for k in knuckles] or [1]) / 0.05)) for q in range(n)]
    s.tube(pts, rad, [(i + 3, 0.0)] * n, mat, segs=8, ref=N)


def dragon():
    tk = K.tk
    w = Wing([0.28, 0.42, 0.08], [(0.50, 0.60, 0.56), (0.28, 0.94, 0.20), (0.5, -0.8, 0.3)], [(0.86, 0.47, 0.22), (0.93, 0.37, -0.04), (0.95, -0.25, -0.1)], 38)
    mats = [tk.mat('leather_wing_bone', '#5B2C49', rough=0.5, paint=0.05, scale=9), tk.mat('fabric_wing_skin', '#A0485F', rough=0.75, paint=0.06, scale=5), tk.mat('fabric_wing_skin_dark', '#8B3B55', rough=0.75, paint=0.06, scale=5), tk.mat('fabric_wing_vein', '#6E2C48', rough=0.7, paint=0.03), tk.mat('ceramic_wing_claw', '#F0DFC0', rough=0.35, paint=0.03)]
    s = Sheet(); arms(s, w, 0.033, 0.02, 0, knob=1.25)
    fingers = [w.rib(t=1 - 0.012 * k, oa=o, fa=f, len=l, of=0.026 - 0.011 * k, oo=0.0, row=0) for k, (o, f, l) in enumerate(((-6, 82, 1.42), (24, 87, 1.30), (52, 92, 1.08), (76, 97, 0.86)))]
    inner = [w.rib(t=t, oa=o, fa=f, len=l, of=-0.02 - 0.006 * k, oo=0.0, row=1) for k, (t, o, f, l) in enumerate(((0.74, 84, 99, 0.80), (0.52, 89, 101, 0.70), (0.3, 94, 103, 0.62), (0.12, 99, 105, 0.56), (0.0, 104, 107, 0.50)))]
    for k, i in enumerate(fingers): bone(s, w, i, 0.0135, 0.0045, 0)
    al = fingers + inner
    for k in range(len(al) - 1): skin(s, w, al[k], al[k + 1], 1 if k % 2 else 2, per=7 if k < 4 else 5, scallop=0.15 if k < 4 else 0.07, vein=3, hem=3)
    # a claw at the bend and one at the end of the long finger
    J = w.joints()[2]; pts = [J + V((0.0, 0.0, -0.01)), J + V((0.015, 0.035, -0.022)), J + V((0.045, 0.068, -0.03)), J + V((0.085, 0.088, -0.03)), J + V((0.118, 0.085, -0.025))]
    s.tube(pts, [0.02, 0.018, 0.0135, 0.008, 0.001], [(1, 0.0)] * 5, 4, segs=9)
    P, L, S, N = w.frame(fingers[0]); ln = w.ribs[fingers[0]]['len']; s.tube([P + L * (ln + 0.055 * q / 3) - S * (0.012 * (q / 3) ** 2) for q in range(4)], [0.0062, 0.005, 0.003, 0.0006], [(fingers[0] + 3, 0.0)] * 4, 4, segs=7)
    return w, s, mats


def fairy():
    tk = K.tk
    w = Wing([0.02, 0.02, 0.02], [(1, 0.2, 0.3)] * 3, [(1, 0.1, 0.1)] * 3, 74)
    tint = ['#F7B9CF', '#EFB7DC', '#D9B8E8', '#C2BEEA', '#A9CBE6', '#9FD8DC', '#B5E3CF']
    mats = [tk.mat('glass_wing_%d' % i, c, rough=0.15, paint=0.0) for i, c in enumerate(tint)] + [tk.mat('fabric_wing_fairy_vein', '#FFF1DA', rough=0.4, paint=0.0), tk.mat('fairy_wing_spot', '#FFF0B8', rough=0.4, paint=0.0)]
    s = Sheet()
    uo = [(-64, 0.62), (-50, 0.92), (-36, 1.08), (-22, 1.10), (-8, 0.98), (7, 0.72)]; lo = [(24, 0.52), (40, 0.72), (56, 0.76), (72, 0.66), (88, 0.46)]
    for group, base, off in ((uo, 0, 0.006), (lo, 3, -0.006)):
        ids = [w.rib(t=0.5, oa=o, fa=o * 0.86 + 14, len=l, of=off, oo=off, row=base) for o, l in group]
        for k in range(len(ids) - 1): skin(s, w, ids[k], ids[k + 1], (k + base) % 7, per=7, outs=16, scallop=0.0, swell=0.035, vein=7, th=0.0007, hem=7, start=0.03)
        for i in ids: bone(s, w, i, 0.0062, 0.0022, 7, knuckles=())
        for a, r, q in ((ids[1], 0.86, 0.5), (ids[2], 0.89, 0.5), (ids[3], 0.86, 0.5)) if base == 0 else ((ids[1], 0.82, 0.5), (ids[2], 0.8, 0.5)):      # soft round spots near the edge
            Pa, La, _, Na = w.frame(a); Pb, Lb, _, Nb = w.frame(a + 1); c = (Pa + La * w.ribs[a]['len'] * r).lerp(Pb + Lb * w.ribs[a + 1]['len'] * r, q); e = La.cross(Na).normalized(); R = 0.034 if base == 0 else 0.026
            for sg in (1, -1): s.grid([[c + (La * math.cos(h) + e * math.sin(h)) * R * rr + Na * sg * (0.0022 + 0.002 * (1 - rr)) for h in [j * math.pi / 9 for j in range(18)]] for rr in (0.02, 0.5, 0.85, 1.0)], [[(a + 3, q)] * 18] * 4, 8, loop=True, flip=sg > 0)
    # where they grow from: a small soft bud
    s.tube([V((-0.012, 0.03, -0.01)), V((0.0, 0.02, 0.0)), V((0.015, -0.01, 0.008)), V((0.012, -0.05, 0.0))], [0.004, 0.016, 0.015, 0.004], [(0, 0.0)] * 4, 7, segs=10)
    return w, s, mats


def stand(tk, c, kind):
    """A turned wooden stand to hang them on: a round foot, a post with rings, and a padded bar like two shoulders."""
    wood = tk.mat('wood_wing_stand', {'angel': '#C99A63', 'dark': '#6B4A36', 'dragon': '#5E3B33', 'fairy': '#E6D3B5'}[kind], rough=0.45, paint=0.07, scale=6); pad = tk.mat('fabric_wing_stand_pad', '#E9A5A4', rough=0.95, paint=0.05, scale=8); brass = tk.mat('metal_wing_stand', '#E0AE55', rough=0.25, paint=0.02)
    tk.lathe('foot', [(0, 0), (0.17, 0), (0.185, 0.008), (0.185, 0.02), (0.17, 0.03), (0.12, 0.036), (0.06, 0.05), (0.034, 0.075), (0.026, 0.11), (0.03, 0.125), (0.034, 0.135), (0.03, 0.146), (0.02, 0.16), (0.0185, 0.45), (0.024, 0.5), (0.0285, 0.54), (0.024, 0.58), (0.0185, 0.63), (0.017, 1.0), (0.023, 1.04), (0.028, 1.06), (0.023, 1.08), (0.018, 1.1), (0.018, H + 0.07), (0.03, H + 0.085), (0.036, H + 0.112), (0.028, H + 0.14), (0.012, H + 0.153), (0, H + 0.156)], (0, 0.02, 0), wood, c, segs=32, resample=0)
    K.sweep('shoulders', [(-0.2, 0.02, H - 0.005), (-0.16, 0.02, H + 0.03), (-0.07, 0.02, H + 0.052), (0, 0.02, H + 0.055), (0.07, 0.02, H + 0.052), (0.16, 0.02, H + 0.03), (0.2, 0.02, H - 0.005)], [0.016, 0.027, 0.032, 0.033, 0.032, 0.027, 0.016], [0.015, 0.024, 0.027, 0.028, 0.027, 0.024, 0.015], pad, c, n=20, side=(0, 1, 0))
    for q in (-1, 1): tk.rod('hook', (q * X, 0.03, H + 0.02), (q * X, 0.094, H), 0.009, brass, c, segs=12)
    for z in (0.16, 1.1): tk.arc('ring', (0, 0.02, z), 0.0205, 0, 360, 0.004, brass, c, plane='xy', steps=28, segs=8)


want = sys.argv[sys.argv.index('--') + 1]; kind = want.split('_')[1]
tk = K.start(want); K.tk = tk; c = tk.col('item')
stand(tk, c, kind)
W, S, mats = feathered(False) if kind == 'angel' else feathered(True) if kind == 'dark' else dragon() if kind == 'dragon' else fairy()
for side, tag in ((1, 'l'), (-1, 'r')):
    K.piece('wing_' + tag, S.build('w' + tag, mats, c, side), origin=out(V((0, 0, 0)), side)); K.mark('root_' + tag, out(V((0, 0, 0)), side))
K.mark('up', (0, ROOT.y, H + 0.3)); K.mark('back', (0, ROOT.y + 0.3, H))
os.makedirs(os.path.join(HERE, '..', '..', 'Game', 'Assets', 'Resources', 'Wings'), exist_ok=True)
json.dump(dict(id=want, psi=W.psi, lens=W.lens, fold=[list(d) for d in W.fold], open=[list(d) for d in W.open], t=[r['t'] for r in W.ribs], oa=[r['oa'] for r in W.ribs], fa=[r['fa'] for r in W.ribs], of=[r['of'] for r in W.ribs], oo=[r['oo'] for r in W.ribs], rf=[r['rf'] for r in W.ribs], ro=[r['ro'] for r in W.ribs], len=[r['len'] for r in W.ribs], row=[r['row'] for r in W.ribs]),
          open(os.path.join(HERE, '..', '..', 'Game', 'Assets', 'Resources', 'Wings', want + '.json'), 'w'), default=lambda v: round(v, 5))
print('[wings]', want, len(W.ribs), 'ribs', len(S.v), 'points a wing', len(S.f), 'faces')
K.finish()
