# -*- coding: utf-8 -*-
"""Packaged goods for the supermarket, built from their goods.py row by pack kind.

An item script is three lines (plus the path line):

    import os, sys
    sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
    import cat_kit as K; import packkit
    tk = K.start('food_jasmine_rice'); packkit.make(tk, 'food_jasmine_rice'); K.finish()

make(tk, item_id, **options) reads the row (goods.py), sizes the pack from labels.pack_dims (the good's size is its
longest side), builds it standing on z = 0 with its front to -y, and prints the triangle count. The printed faces
use the material 'label_food_<id>' (nothing else does), UV-mapped exactly as labels.py lays the picture out (see
labels.py's docstring: wrap, net, strip4, twoface, gable, drum, sticker), with the picture loaded as an image texture
when labels/food_<id>.png exists. Unprinted film, card or plastic is 'plastic_<id>_plain' (the label's background
colour); clear film and clear glass are 'glass_clear' (the game's see-through glass); metal 'metal_*', caps 'plastic_*',
card edges 'paper_*', what is inside 'food_<id>' (its raw colour) and 'food_<id>_*'.

To change a good's proportions, window or label band, change labels.SHAPE[id] (and re-run labels.py for it) so the
picture and the model agree; the options below change only the model.

PACK KINDS (goods.py 'pack') and what each builds
  bag_block   block-bottom bag: flat rectangular base, side gussets, filled and bulging; the top flattens, the gussets
              fold in, and the sealed fin folds over to the back (top='fold'), stands up (top='fin', with a hang hole)
              or is rolled down twice like a paper flour bag (top='roll').
  bag_crimp   pillow bag: crimped seals with serrated edges at both ends, fin seal down the back; stands with its
              rounded bottom on the shelf and the bottom seal folded under (lie=True: lies on its back, front up).
  pouch       stand-up pouch: oval gusset base, flat side seals with tear notches, a zip ridge, crimped top seal
              (spout=True: a screw spout and cap at the top instead, like a mayonnaise doypack).
  packet      pillow packet lying front-up (instant noodles); sachets=n: a strip of n small four-side-sealed sachets
              joined by perforated seals (yeast); sachets=1: one sachet.
  box         carton with bevelled card edges, the lid's tuck flap and thumb notch, glue flap; a box lying flat
              (labels.main_face 'top') has its tucks at the ends. window: a die-cut window with film over a pocket
              where the contents sit.
  brick       a card brick (no tuck flap); foil=True: a foil-wrapped block with folded ends (tvorog).
  wrapper     paper-wrapped block with folded end flaps (marzipan, halva; soba with a window and banded bundles);
              a roll (labels.is_roll: 'roll' in the row's p) is a cylinder lying along x with pleated ends.
  tin         food tin: double seams, beads, recessed ends with expansion rings; lid='plain' | 'ring' (ring pull) |
              'lever' (lever lid, golden syrup) | 'caddy' (tea caddy with a slip-on lid).
  tin_flat    shallow round tin: printed lid with a ring pull, side band, sticker underneath.
  jar         glass jar with a ridged screw lid and popper button; the contents fill it in the raw colour; lid_style
              'cloth' or 'gingham' puts a pinked cloth over the lid with a band.
  bottle      glass sauce bottle: body, shoulder, neck, ridged screw cap, neck collar label, liquid inside.
  bottle_oil  plastic oil bottle with a waisted grip and ribs, flip-top cap, oil inside (glass=hex: a glass bottle).
  bottle_pet  PET drinks bottle: five-footed petaloid base, ribs, shoulder rings, neck ring, ridged cap, drink inside.
  can         drinks can: domed base, stand ring, neck taper, rolled lip, lid with ring pull and rivet.
  carton      gable-top carton: the roof's two slopes, the folded-in gable ends, the sealed fin, a screw cap
              (cap=False: none).
  tub         round tub tapering down, rolled rim, snap lid with a rim; printed side, lid and base.
  tray        a tray of fresh food under a stretched film with a sticker (fresh noodles, tofu, green beans).
  vacuum      a vacuum-sealed pack: film shrunk over what is inside, a sealed flange round it, a sticker.
  tube        squeezy tube lying on its side: round at the shoulder and screw cap, flattening to a crimped end.
  shaker      glass spice jar: contents inside, ridged cap with a sifter top half covered by a flip lid
              (grinder=True: a grinder top instead).
  sleeve      a stack of round (or square: square=True) wrappers in a clear film wrap with a sticker on top.
  pudding     plastic pudding basin with a snap lid and a printed card sleeve, the pudding inside.

OPTIONS (keyword arguments to make(); all optional)
  w, d, h      metres: override the pack's width, depth, height (the picture then stretches a little)
  window       (fu0, fv0, fu1, fv1): a window in the main face (fractions, v up); default labels.SHAPE[id]['window']
  contents     what is inside and shows (through windows, clear film, glass, trays): 'rice', 'grains', 'nests',
               'skeins', 'penne', 'stars', 'peppercorns', 'chillies', 'shiitake', 'sprouts', 'dumplings', 'bao',
               'crackers', 'candy', 'beans', 'bundles' (soba), 'pies' (six in foil cases, a lid window), 'pieces' (generic lumps), 'powder' (just a fill);
               trays: 'noodles', 'ramen', 'hofun', 'shanghai', 'tofu', 'green_beans', 'pieces';
               vacuum: 'udon', 'brick', 'sticks', 'ring', 'chunks', 'cylinder', 'balls'.
               Defaults from the row (see _default_contents).
  colour       hex of the contents (default the row's raw colour); colour2: a second colour (bits, dust, oil)
  cap          hex of a cap or lid (bottle, jar, shaker, carton, tub, tube, bottle_pet, bottle_oil); cap=False on a
               carton: no screw cap
  cap_style    bottle: 'screw' (default), 'flip', 'cork'
  glass        bottles: 'clear' (default) or a hex for tinted glass; bottle_oil: a hex makes it a glass bottle
  fill         0..1 how full a jar, bottle or shaker is (default about 0.9 of the body)
  shoulder, neck   bottle: where the shoulder starts (fraction of h, default 0.56) and the neck radius (fraction
               of the body's radius, default 0.36)
  lid          tin: 'plain' | 'ring' | 'lever' | 'caddy'
  lid_style    jar: 'metal' (default) | 'cloth' | 'gingham' (with colour2 for the cloth)
  bits         jar: 'flakes', 'beans', 'chilli', 'fruit', 'seeds' (bits of the contents against the glass)
  top          bag_block: 'fold' | 'fin' | 'roll'
  lie          bag_crimp/packet: lie on its back, front up (packet default True)
  sachets      packet: n sachets in a strip
  spout        pouch: a screw spout on top
  tray         tray colour: 'clear' (default) or a hex ('#2A2A2E' black); depth: the tray's depth in metres
  square       sleeve: square wrappers
  foil         brick: foil-wrapped block
  grinder      shaker: a grinder top
  clear        vacuum: False prints the whole film (a coffee brick); default clear film with a sticker
  bulge, pinch bag_block: how far the faces bulge (m); bags: how much a full bag narrows (fraction)
  notch, bevel box: False for no thumb notch; the card edge's bevel (m)
  taper        tub: bottom radius as a fraction of the top
  budget       triangles the visible contents may take (default: what is left of the item's budget, at most 1100)
  seed         number: varies the random placing of the contents

The item's triangle budget (items.json 'faces') is respected: contents shrink to fit, and make() warns if over.
"""
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix, Euler, noise
import cat_kit as K
import tk as _tk
import labels as LB

tk = _tk
HERE = os.path.dirname(os.path.abspath(__file__))
TAU = 2 * math.pi


# ================================================================================================ small helpers

def _c():
    return tk.col('item')


def M(name, hexcol, **kw):
    return tk.mat(name, hexcol, **kw)


def _rgb(h):
    h = h.lstrip('#')
    return [int(h[i:i + 2], 16) for i in (0, 2, 4)]


def hexmix(a, b, t):
    A, B = _rgb(a), _rgb(b)
    return '#%02X%02X%02X' % tuple(int(round(A[i] + (B[i] - A[i]) * t)) for i in range(3))


def darker(h, t):
    return hexmix(h, '#000000', t)


def lighter(h, t):
    return hexmix(h, '#FFFFFF', t)


def clamp(x, a=0.0, b=1.0):
    return a if x < a else b if x > b else x


def sstep(t):
    t = clamp(t)
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def xf(obs, rot=None, loc=None, scale=None, pivot=(0, 0, 0)):
    """Turn (degrees about x, y, z), scale and move objects' meshes about a pivot."""
    obs = obs if isinstance(obs, (list, tuple)) else [obs]
    P = Vector(pivot)
    R = Euler(tuple(math.radians(a) for a in rot)).to_matrix() if rot else None
    for o in obs:
        for v in o.data.vertices:
            p = v.co - P
            if scale is not None:
                p = Vector((p.x * (scale[0] if isinstance(scale, (list, tuple)) else scale),
                            p.y * (scale[1] if isinstance(scale, (list, tuple)) else scale),
                            p.z * (scale[2] if isinstance(scale, (list, tuple)) else scale)))
            if R is not None:
                p = R @ p
            v.co = p + P + (Vector(loc) if loc is not None else Vector())
        o.data.update()
    return obs


def tris(obs=None):
    obs = obs or [o for o in bpy.context.scene.objects if o.type == 'MESH']
    return sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in obs)


def _room(most, spare=150):
    """How many more triangles the contents may take: at most `most`, leaving the item's budget a little spare."""
    try:
        faces = K.item()['faces']
    except Exception:
        faces = 3000
    return max(200, min(most, faces - spare - tris()))


def label_mat(g):
    name = 'label_food_' + g['id']
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = tk.mat(name, g['label']['bg'] if g['label'] else '#EEEEEE', rough=0.45, paint=0.0)
    path = os.path.join(HERE, 'labels', 'food_%s.png' % g['id'])
    if os.path.exists(path):
        nt = m.node_tree
        b = nt.nodes['Principled BSDF']
        tx = nt.nodes.new('ShaderNodeTexImage')
        tx.image = bpy.data.images.load(path, check_existing=True)
        nt.links.new(tx.outputs['Color'], b.inputs['Base Color'])
    return m


def glass_mat():
    m = bpy.data.materials.get('glass_clear')
    if m:
        return m
    m = tk.mat('glass_clear', '#E4F4F2', rough=0.05, paint=0.0)
    try:
        m.node_tree.nodes['Principled BSDF'].inputs['Alpha'].default_value = 0.22
        m.surface_render_method = 'BLENDED'
    except Exception:
        pass
    m.diffuse_color = (0.86, 0.94, 0.93, 0.3)
    return m


class MB:
    """A mesh being built with a UV map and several materials."""

    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new('UVMap')
        self.mats = []

    def mi(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def v(self, p):
        return self.bm.verts.new(p)

    def f(self, vs, m, uvs=None):
        if len(set(vs)) < 3:
            return None
        if len(set(vs)) < len(vs):
            keep = []
            for i, x in enumerate(vs):
                if x not in [k[0] for k in keep]:
                    keep.append((x, uvs[i] if uvs else None))
            vs = [k[0] for k in keep]
            uvs = [k[1] for k in keep] if uvs else None
        try:
            fc = self.bm.faces.new(vs)
        except ValueError:
            return None
        fc.material_index = self.mi(m)
        if uvs:
            for l, t in zip(fc.loops, uvs):
                l[self.uv].uv = t
        return fc

    def obj(self, smooth=45, recalc=False):
        if recalc:
            bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces[:])
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(m)
        ob = bpy.data.objects.new(self.name, me)
        _c().objects.link(ob)
        tk.autosmooth(ob, smooth)
        return ob


def lathe(name, prof, mats, segs=32, uvv=None, rmod=None, smooth=40):
    """A turned shape with UVs: prof = [(r, z), ...] from the bottom middle, up the outside and in over the top
    (the faces then face out). mats: one material or one per profile segment. uvv: v at each profile point (u runs
    round, 0 at the back, 0.5 at the front, as labels.py's 'wrap'). rmod(a, z, j) scales the radius (ridges, feet)."""
    mb = MB(name)
    n = len(prof)
    mats = list(mats) if isinstance(mats, (list, tuple)) else [mats] * (n - 1)
    R = []
    for j, (r, z) in enumerate(prof):
        if r <= 1e-7:
            R.append([mb.v((0, 0, z))])
            continue
        ring = []
        for i in range(segs):
            a = TAU * (i / segs - 0.5)
            rr = r * (rmod(a, z, j) if rmod else 1.0)
            ring.append(mb.v((rr * math.sin(a), -rr * math.cos(a), z)))
        R.append(ring)
    for j in range(n - 1):
        r0, r1 = R[j], R[j + 1]
        if len(r0) == 1 and len(r1) == 1:
            continue
        for i in range(segs):
            i1 = (i + 1) % segs
            q = (r0[i % len(r0)], r0[i1 % len(r0)], r1[i1 % len(r1)], r1[i % len(r1)])
            uvs = None
            if uvv:
                u0, u1 = i / segs, (i + 1) / segs
                uvs = [(u0, uvv[j]), (u1, uvv[j]), (u1, uvv[j + 1]), (u0, uvv[j + 1])]
            mb.f(q, mats[j], uvs)
    return mb.obj(smooth)


def band(name, mat, r_of_z, z0, z1, segs=32, rows=4, off=0.0003, uv=(0.0, 1.0)):
    """A printed wrap-around label (or a sleeve) round a turned body, a hair proud of it."""
    zs = [z0 + (z1 - z0) * k / rows for k in range(rows + 1)]
    prof = [(r_of_z(z) + off, z) for z in zs]
    return lathe(name, prof, mat, segs, uvv=[uv[0] + (uv[1] - uv[0]) * k / rows for k in range(rows + 1)], smooth=60)


def disc(name, R, z, mat, region, segs=32, rings=3, down=False, dome=0.0):
    """A flat round printed disc (a lid's top, a tin's underside), UV-mapped into the circle inscribed in region
    (u0, v0, u1, v1). down=True faces it downwards (seen from below: v runs along -y)."""
    mb = MB(name)
    u0, v0, u1, v1 = region

    def uv(x, y):
        return (u0 + (u1 - u0) * (0.5 + x / (2 * R)), v0 + (v1 - v0) * (0.5 + (-y if down else y) / (2 * R)))
    ctr = mb.v((0, 0, z + dome))
    rings_v = []
    for k in range(1, rings + 1):
        rr = R * k / rings
        rings_v.append([mb.v((rr * math.sin(TAU * (i / segs - 0.5)), -rr * math.cos(TAU * (i / segs - 0.5)), z + dome * (1 - (k / rings) ** 2))) for i in range(segs)])
    for i in range(segs):
        i1 = (i + 1) % segs
        vs = (ctr, rings_v[0][i], rings_v[0][i1]) if not down else (ctr, rings_v[0][i1], rings_v[0][i])
        mb.f(vs, mat, [uv(*v.co.xy) for v in vs])
        for k in range(rings - 1):
            a, b = rings_v[k], rings_v[k + 1]
            vs = (a[i], b[i], b[i1], a[i1]) if not down else (a[i], a[i1], b[i1], b[i])
            mb.f(vs, mat, [uv(*v.co.xy) for v in vs])
    return mb.obj(60)


def paint(ob, rule):
    """Set each face's material and UVs: rule(centre, normal) -> (material, uvfn or None); uvfn(co) -> (u, v)."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    uvl = bm.loops.layers.uv.verify()
    mats = list(me.materials)
    for f in bm.faces:
        m, fn = rule(f.calc_center_median(), f.normal)
        if m is None:
            continue
        if m not in mats:
            mats.append(m)
        f.material_index = mats.index(m)
        if fn:
            for l in f.loops:
                l[uvl].uv = fn(l.vert.co)
    me.materials.clear()
    for m in mats:
        me.materials.append(m)
    bm.to_mesh(me)
    bm.free()
    me.update()
    return ob


def outward(ob, centre):
    """Turn every face of ob to face away from centre."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    C = Vector(centre)
    flip = [f for f in bm.faces if f.normal.dot(f.calc_center_median() - C) < 0]
    if flip:
        bmesh.ops.reverse_faces(bm, faces=flip, flip_multires=False)
    bm.to_mesh(me)
    bm.free()
    me.update()
    return ob


def in_rect(u, v, r):
    return r is not None and r[0] <= u <= r[2] and r[1] <= v <= r[3]


def to_region(reg, u, v):
    u0, v0, u1, v1 = reg
    return (u0 + (u1 - u0) * clamp(u), v0 + (v1 - v0) * clamp(v))


# ================================================================================================ bags (rows of cross-sections)

def _zig(x, p=0.0042):
    q = (x / p) % 1.0
    return 2 * abs(q - 0.5) - 0.5


def _lens(rw, s):
    """A point of a bag's cross-section: s 0..0.5 the front (x from -A to A), 0.5..1 the back (A to -A)."""
    a, t, z = rw['a'], rw['t'], rw['z']
    tb = rw.get('tb', t)
    fin = rw.get('fin', 0.0)
    A = a + fin
    if s < 0.5:
        q = s / 0.5
        x, sg, tt = -A + 2 * A * q, -1, t
    else:
        q = (s - 0.5) / 0.5
        x, sg, tt = A - 2 * A * q, 1, tb
    e = 0.00018 + rw.get('crimp', 0.0)
    if abs(x) < a and tt > 0:
        yy = tt * max(0.0, 1 - (abs(x) / a) ** rw.get('pw', 2.4)) ** 0.5 + e
    else:
        yy = e
    z = z + rw.get('zz', 0.0) * _zig(x)
    y = rw.get('yc', 0.0) + sg * yy
    if 'fold' in rw:                 # turned about x round (0, 0, z_root): a fin folded over
        al, zr = rw['fold'], rw['zr']
        l = z - zr
        y, z = y * math.cos(al) + l * math.sin(al), zr - y * math.sin(al) + l * math.cos(al)
    return (x, y, z)


def _cos_spacing(n, lo, hi):
    return [lo + (hi - lo) * (0.5 - 0.5 * math.cos(math.pi * k / n)) for k in range(n + 1)]


def _set_v(rows, sect, s_mid):
    """v of each row: the distance along the face's middle line, 0..1."""
    pts = [Vector(sect(rw, s_mid)) for rw in rows]
    L = [0.0]
    for a, b in zip(pts[:-1], pts[1:]):
        L.append(L[-1] + (b - a).length)
    for rw, l in zip(rows, L):
        rw['v'] = l / max(L[-1], 1e-9)
    return rows


def _interp_row(a, b, t):
    r = {}
    for k in set(a) | set(b):
        va, vb = a.get(k, b.get(k)), b.get(k, a.get(k))
        r[k] = va + (vb - va) * t if isinstance(va, (int, float)) and isinstance(vb, (int, float)) else va
    return r


def _row_at(rows, v):
    for a, b in zip(rows[:-1], rows[1:]):
        if a['v'] <= v <= b['v']:
            return _interp_row(a, b, (v - a['v']) / max(b['v'] - a['v'], 1e-9))
    return dict(rows[-1] if v > 0.5 else rows[0])


def _insert_rows(rows, vs):
    for v in vs:
        if any(abs(r['v'] - v) < 1e-4 for r in rows):
            continue
        r = _row_at(rows, v)
        r['v'] = v
        rows.append(r)
    rows.sort(key=lambda r: r['v'])
    return rows


def _rows_mesh(name, rows, ss, sect, matf, cap0=None, cap1=None, smooth=55):
    """A closed tube of cross-sections: V[s][row]. Faces get material matf(s, v) and UV (s, v)."""
    mb = MB(name)
    V = [[mb.v(sect(rw, s)) for rw in rows] for s in ss]
    ns = len(ss)
    for i in range(ns):
        i1 = (i + 1) % ns
        s0, s1 = ss[i], (ss[i1] if i1 else 1.0)
        for j in range(len(rows) - 1):
            v0, v1 = rows[j]['v'], rows[j + 1]['v']
            m = matf((s0 + s1) / 2, (v0 + v1) / 2)
            mb.f((V[i][j], V[i1][j], V[i1][j + 1], V[i][j + 1]), m, [(s0, v0), (s1, v0), (s1, v1), (s0, v1)])
    for cap, j, rev in ((cap0, 0, True), (cap1, len(rows) - 1, False)):
        if cap is None:
            continue
        ctr = mb.v(sum((V[i][j].co for i in range(ns)), Vector()) / ns)
        for i in range(ns):
            i1 = (i + 1) % ns
            mb.f((ctr, V[i1][j], V[i][j]) if rev else (ctr, V[i][j], V[i1][j]), cap, [(0.5, 0.0)] * 3)
    return mb.obj(smooth)


def _seal_rows(z0, z1, a, n, end=None, fin=0.0, top=True):
    """Crimped seal rows from z0 to z1 (ridges across), the last (or first) row cut zigzag."""
    rows = []
    for k in range(n + 1):
        z = z0 + (z1 - z0) * k / n
        rw = dict(z=z, a=a, t=0.0, fin=fin, crimp=0.0003 * (k % 2))
        if (top and k == n) or (not top and k == 0):
            rw['zz'] = 0.0011
            rw['crimp'] = 0.0
        rows.append(rw)
    return rows


class Bag:
    """What a bag's builder hands on: its rows, cross-section, front surface and where its window is."""

    def __init__(self, rows, sect, front_u, window):
        self.rows, self.sect, self.front_u, self.window = rows, sect, front_u, window

    def front_point(self, fu, fv, depth=0.0):
        rw = _row_at(self.rows, fv)
        p = Vector(self.sect(rw, self.front_u(fu)))
        return p + Vector((0, depth, 0))

    def front_y(self, x, z):
        """Where the front film is (its y) at x, z."""
        rw = None
        for a, b in zip(self.rows[:-1], self.rows[1:]):
            if 'fold' in b:
                break
            if a['z'] <= z <= b['z']:
                rw = _interp_row(a, b, (z - a['z']) / max(b['z'] - a['z'], 1e-9))
                break
        if rw is None:
            return None
        lo, hi = 0.0, 1.0
        for _ in range(14):
            mid = (lo + hi) / 2
            if self.sect(rw, self.front_u(mid))[0] < x:
                lo = mid
            else:
                hi = mid
        return self.sect(rw, self.front_u((lo + hi) / 2))[1]

    def keep_in(self, obs, win_lo, win_hi, gap=0.0006):
        """Move a piece of the contents so it stays within the window's sides and behind the film."""
        vs = [v for ob in obs for v in ob.data.vertices]
        x0, x1 = min(v.co.x for v in vs), max(v.co.x for v in vs)
        z0, z1 = min(v.co.z for v in vs), max(v.co.z for v in vs)
        dx = dz = 0.0
        if x1 - x0 < win_hi.x - win_lo.x:
            dx = max(0.0, win_lo.x - x0) - max(0.0, x1 - win_hi.x)
        if z1 - z0 < win_hi.z - win_lo.z:
            dz = max(0.0, win_lo.z - z0) - max(0.0, z1 - win_hi.z)
        dy = 0.0
        for v in vs[::max(1, len(vs) // 60)]:
            fy = self.front_y(v.co.x + dx, v.co.z + dz)
            if fy is not None:
                dy = max(dy, fy + gap - v.co.y)
        xf(obs, loc=(dx, dy, dz))


def _bag_mesh(g, o, rows, sect, ss, front_rng, mt, window, cap0=None, name='bag'):
    """front_rng = (s0, s1): the front face's span of s (for the window test)."""
    s0, s1 = front_rng

    def matf(s, v):
        if window and s0 <= s <= s1 and in_rect((s - s0) / (s1 - s0), v, window):
            return mt.glass
        return mt.label
    return _rows_mesh(name, rows, ss, sect, matf, cap0=cap0)


def _s_list(n, window, lo, hi, extra=()):
    ss = _cos_spacing(n, lo, hi)[:-1]
    for e in extra:
        ss.append(e)
    if window:
        for f in (window[0], window[2]):
            ss.append(lo + (hi - lo) * f)
    return sorted(set(round(s, 6) for s in ss))


def build_bag_crimp(g, o, mt, dims, lay):
    W, T, H = dims
    lie = o.get('lie', g['pack'] == 'packet')
    win = o.get('window', lay['window'])
    seal = min(0.022, H * 0.085)
    a0 = W / 2
    pinch = o.get('pinch', 0.07)
    rows = []
    if not lie:
        lift = 0.0016
        Rb = T / 2
        for k in range(6):
            ph = (math.pi / 2) * k / 5
            f = math.sin(ph)
            rows.append(dict(z=lift + Rb * (1 - math.cos(ph)), t=Rb * f, a=a0 * (1 - pinch * f ** 1.5)))
        zb = lift + Rb
    else:
        rows += _seal_rows(0.0, seal, a0, 4, top=False)
        zb = seal
        for k in range(1, 5):
            f = math.sin(math.pi / 2 * k / 4) ** 0.8
            rows.append(dict(z=zb + H * 0.1 * k / 4, t=T / 2 * f, a=a0 * (1 - pinch * f ** 1.5)))
        zb = zb + H * 0.1
    ztop_seal = H - seal
    ztaper = ztop_seal - H * 0.14
    nb = 7
    for k in range(1, nb + 1):
        q = k / nb
        z = zb + (ztaper - zb) * q
        f = 1.0 - (0.1 * q if not lie else 0.06 * math.sin(math.pi * q))
        rows.append(dict(z=z, t=T / 2 * f, a=a0 * (1 - pinch * f ** 1.5)))
    f0 = rows[-1]['t'] / (T / 2)
    for k in range(1, 6):
        q = k / 5
        f = f0 * math.cos(math.pi / 2 * q) ** 0.75
        rows.append(dict(z=ztaper + (ztop_seal - ztaper) * q, t=T / 2 * f, a=a0 * (1 - pinch * f ** 1.5)))
    rows += _seal_rows(ztop_seal, H, a0, 4)[1:]
    if lie:
        for rw in rows:
            rw['tb'] = rw['t'] * 0.45
    _set_v(rows, _lens, 0.25)
    if win:
        _insert_rows(rows, [win[1], win[3]])
    ss = _s_list(14, win, 0.0, 0.5) + _s_list(12, None, 0.5, 1.0)
    ob = _bag_mesh(g, o, rows, _lens, ss, (0.0, 0.5), mt, win)
    obs = [ob]
    # the fin seal down the middle of the back, pressed flat to one side
    zl, zh = rows[0]['z'] + 0.004, ztop_seal + 0.002
    fin = tk.box('fin', -0.004, 0, zl, 0.006, 0.0012, zh, mt.plain, _c(), bevel=0.0004, segs=1)
    for v in fin.data.vertices:
        rw = _row_at(rows, 0.5)
        zz = v.co.z
        r2 = min(rows, key=lambda r: abs(r['z'] - zz))
        yb = _lens(r2, 0.75)[1]
        v.co.y = yb + (0.0001 if v.co.y < 0.0005 else 0.0011)
    obs.append(fin)
    if not lie:
        # the bottom seal, folded under the bag
        sl = tk.box('bottom_seal', -a0 + 0.001, -0.002, 0.0, a0 - 0.001, seal * 0.9, 0.0011, mt.plain, _c(), bevel=0.0003, segs=1)
        obs.append(sl)
    bag = Bag(rows, _lens, lambda fu: 0.5 * fu, win)
    _bag_contents(g, o, mt, bag, T, obs)
    if lie:
        xf(obs + bag.extra, rot=(-90, 0, 0))
        lo = min(v.co.z for ob2 in obs + bag.extra for v in ob2.data.vertices)
        xf(obs + bag.extra, loc=(0, 0, -lo))
        # the side resting on the shelf flattens
        for ob2 in obs + bag.extra:
            for v in ob2.data.vertices:
                if v.co.z < 0.0035:
                    v.co.z = 0.0035 - (0.0035 - v.co.z) * 0.25
    return obs + bag.extra


def build_pouch(g, o, mt, dims, lay):
    W, D, H = dims
    win = o.get('window', lay['window'])
    fin = 0.0048
    a0 = W / 2 - fin
    spout = o.get('spout', False)
    if spout:
        H = H - 0.028                 # the spout and its cap stand on top: the whole pack keeps its size
    zzip = H * 0.8
    rows = []
    n = 10
    for k in range(n + 1):
        q = k / n * (zzip - 0.004) / H
        z = q * H
        bul = (1.0 + 0.16 * math.sin(math.pi * min(1, q / 0.55))) * (1 - sstep((q - 0.42) / 0.38))
        t = D / 2 * max(0.0, bul)
        rows.append(dict(z=z, t=t, a=a0 * (1 - 0.06 * (t / (D / 2)) ** 1.5), fin=fin))
    if not spout:
        for dz, t in ((-0.0018, 0.0002), (-0.0008, 0.0016), (0.0, 0.0019), (0.0008, 0.0016), (0.0018, 0.0002)):
            rows.append(dict(z=zzip + dz, t=t, a=a0, fin=fin, pw=6.0))
    rows.append(dict(z=H * 0.86, t=0.0, a=a0, fin=fin))
    rows.append(dict(z=H * 0.865, t=0.0, a=a0, fin=0.0006))        # the tear notches
    rows.append(dict(z=H * 0.87, t=0.0, a=a0, fin=fin))
    rows += _seal_rows(H * 0.885, H, a0, 4, fin=fin)
    _set_v(rows, _lens, 0.25)
    for rw in rows:                     # a pouch's picture runs straight up its height
        rw['v'] = rw['z'] / H
    if win:
        _insert_rows(rows, [win[1], win[3]])
    ss = _s_list(14, win, 0.0, 0.5, extra=(0.5 * fin / (a0 + fin) * 0.5, 0.5 - 0.5 * fin / (a0 + fin) * 0.5)) + \
        _s_list(10, None, 0.5, 1.0, extra=(0.5 + 0.5 * fin / (a0 + fin) * 0.5, 1 - 0.5 * fin / (a0 + fin) * 0.5))
    ob = _bag_mesh(g, o, rows, _lens, ss, (0.0, 0.5), mt, win, cap0=mt.plain)
    obs = [ob]
    if spout:
        cap = M('plastic_cap_%s' % o.get('cap', '#F2F2F0').lstrip('#'), o.get('cap', '#F2F2F0'), rough=0.35, paint=0.02)
        obs.append(lathe('spout', [(0, H - 0.004), (0.009, H - 0.004), (0.009, H + 0.006), (0.0075, H + 0.007), (0.0075, H + 0.012), (0, H + 0.012)], cap, 20))
        obs.append(lathe('spout_cap', [(0, H + 0.008), (0.0115, H + 0.008), (0.0115, H + 0.026), (0.0105, H + 0.028), (0, H + 0.028)], cap, 36,
                         rmod=lambda a, z, j: 1 + 0.03 * math.cos(a * 18) if j < 2 else 1.0))
    bag = Bag(rows, _lens, lambda fu: 0.5 * fu, win)
    _bag_contents(g, o, mt, bag, D, obs)
    return obs + bag.extra


def _rr(face, f, a, b, rc):
    """A point on a rounded rectangle's perimeter: face 0 left (back to front), 1 front (left to right),
    2 right (front to back), 3 back (right to left); f 0..1 along it."""
    rc = max(1e-5, min(rc, a * 0.95, b * 0.95))
    thn = [math.pi, -math.pi / 2, 0.0, math.pi / 2][face]
    L = 2 * b if face in (0, 2) else 2 * a
    s = f * L
    cs = {0: ((-a + rc, b - rc), (-a + rc, -b + rc)), 1: ((-a + rc, -b + rc), (a - rc, -b + rc)),
          2: ((a - rc, -b + rc), (a - rc, b - rc)), 3: ((a - rc, b - rc), (-a + rc, b - rc))}[face]
    c0, c1 = cs
    if s < rc:
        th, c = thn - math.pi / 4 * (1 - s / rc), c0
    elif s > L - rc:
        th, c = thn + math.pi / 4 * ((s - (L - rc)) / rc), c1
    else:
        t = (s - rc) / max(1e-9, L - 2 * rc)
        return (c0[0] + (c1[0] - c0[0]) * t + rc * math.cos(thn), c0[1] + (c1[1] - c0[1]) * t + rc * math.sin(thn))
    return (c[0] + rc * math.cos(th), c[1] + rc * math.sin(th))


def _strip4_face(s, w, d):
    TW = 2 * w + 2 * d
    edges = [0, d / TW, (d + w) / TW, (2 * d + w) / TW, 1.0]
    for k in range(4):
        if s < edges[k + 1] or k == 3:
            return k, (s - edges[k]) / (edges[k + 1] - edges[k]), edges
    return 3, 1.0, edges


def build_bag_block(g, o, mt, dims, lay):
    w, d, h = dims
    win = o.get('window', lay['window'])
    top = o.get('top', 'fold')
    a0, b0 = w / 2, d / 2
    zsh = h * 0.74
    ztop = h * 0.9 if top == 'fold' else h * 0.88 if top == 'fin' else h - 0.013
    bulge = o.get('bulge', min(0.006, d * 0.08))

    def sect(rw, s):
        face, f, _ = _strip4_face(s, w, d)
        a, b, rc, z = rw['a'], rw['b'], rw['rc'], rw['z']
        x, y = _rr(face, f, a, b, rc)
        fill = rw.get('fill', 1.0)
        mid = 1 - (2 * f - 1) ** 2
        if face == 1:
            y -= bulge * mid * fill
        elif face == 3:
            y += bulge * mid * fill
        else:
            x += (-1 if face == 0 else 1) * bulge * 0.4 * mid * fill
            x -= (-1 if face == 0 else 1) * rw.get('gus', 0.0) * mid
        if 'fold' in rw:
            al, zr = rw['fold'], rw['zr']
            l = z - zr
            y, z = y * math.cos(al) + l * math.sin(al), zr - y * math.sin(al) + l * math.cos(al)
        z += rw.get('zz', 0.0) * _zig(x)
        return (x, y, z)

    rows = [dict(z=0.0, a=a0 - 0.0025, b=b0 - 0.0025, rc=0.004, fill=0.0), dict(z=0.0012, a=a0 - 0.0006, b=b0 - 0.0006, rc=0.005, fill=0.3),
            dict(z=0.004, a=a0, b=b0, rc=0.006, fill=0.7)]
    for k in range(1, 7):
        z = 0.004 + (zsh - 0.004) * k / 6
        rows.append(dict(z=z, a=a0, b=b0, rc=0.006, fill=math.sin(math.pi * (0.3 + 0.6 * k / 6))))
    for k in range(1, 6):
        q = k / 5
        bb = b0 * (1 - 0.9 * sstep(q)) + 0.0004
        rows.append(dict(z=zsh + (ztop - zsh) * q, a=a0 * (1 - 0.015 * q), b=bb, rc=min(0.006, bb * 0.9), fill=0.5 * (1 - q), gus=b0 * 0.45 * sstep(q)))
    if top != 'roll':
        finh = h - ztop
        aa = a0 * 0.985
        for k in range(1, 6):
            q = k / 5
            rw = dict(z=ztop + finh * q, a=aa, b=0.0005 + 0.0003 * (k % 2), rc=0.0003, fill=0.0)
            if top == 'fold':
                rw['fold'] = math.radians(118) * sstep(min(1, q * 1.6))
                rw['zr'] = ztop
            if k == 5:
                rw['zz'] = 0.001
            rows.append(rw)
    face_mid = (d / (2 * w + 2 * d)) + 0.5 * w / (2 * w + 2 * d)
    _set_v(rows, sect, face_mid)
    for rw in rows:
        rw['v'] = rw['z'] / h if 'fold' not in rw else rw['v']
    if top == 'fold':                    # v straight up to the fold, then along the fin
        vz = max(r['z'] for r in rows if 'fold' not in r) / h
        fins = [r for r in rows if 'fold' in r]
        for k, rw in enumerate(fins):
            rw['v'] = vz + (1 - vz) * (k + 1) / len(fins)
    sL, sF = d / (2 * w + 2 * d), w / (2 * w + 2 * d)
    if win:
        _insert_rows(rows, [win[1], win[3]])
    ss = []
    _, _, edges = _strip4_face(0.0, w, d)
    for k in range(4):
        n = 12 if k in (1, 3) else 6
        ss += _cos_spacing(n, edges[k], edges[k + 1])[:-1]
    if win:
        ss += [sL + sF * win[0], sL + sF * win[2]]
    ss = sorted(set(round(s, 6) for s in ss))

    def matf(s, v):
        if win and sL <= s <= sL + sF and in_rect((s - sL) / sF, v, win):
            return mt.glass
        return mt.label
    ob = _rows_mesh('bag', rows, ss, sect, matf, cap0=mt.plain, smooth=50)
    obs = [ob]
    if top == 'roll':                     # the top rolled down twice and pressed flat
        zr = ztop + 0.0058
        roll = tk.loft_y('roll', [(-a0 * 0.985, 0, zr, 0.005, 0.0062), (-a0 * 0.6, 0, zr + 0.0003, 0.0056, 0.0066), (a0 * 0.6, 0, zr + 0.0003, 0.0056, 0.0066),
                                  (a0 * 0.985, 0, zr, 0.005, 0.0062)], mt.label, _c(), n=12, p=2.4, resample=2)
        xf(roll, rot=(0, 0, 90))
        paint(roll, lambda c, n: (mt.label, lambda co: to_region((sL, 0.97, sL + sF, 1.0), (co.x + a0) / (2 * a0), 0.5)))
        obs.append(roll)
    elif top == 'fin':                     # a hang hole punched in the fin
        hz = ztop + (h - ztop) * 0.55
        hole = tk.cyl('hole', 0, 0, 0, 0.001, 0.0062, material=mt.label, segs=20)
        xf(hole, rot=(90, 0, 0), loc=(0, 0.0012, hz))
        hole.data.materials.clear()
        hole.data.materials.append(M('paper_shelf_shadow', '#3A3632', rough=0.9, paint=0.0))
        hole2 = tk.cyl('hole', 0, 0, 0, 0.001, 0.0062, material=hole.data.materials[0], segs=20)
        xf(hole2, rot=(90, 0, 0), loc=(0, -0.0002, hz))
        obs += [hole, hole2]
    sect_mid = lambda fu: sL + sF * fu
    bag = Bag(rows, sect, sect_mid, win)
    _bag_contents(g, o, mt, bag, d, obs)
    return obs + bag.extra


def build_packet(g, o, mt, dims, lay):
    n = o.get('sachets', 0)
    if not n:
        o = dict(o)
        o.setdefault('lie', True)
        o.setdefault('pinch', 0.03)
        return build_bag_crimp(g, o, mt, dims, lay)
    W, T, H = dims            # upright frame: a strip of n sachets side by side along x
    obs = []
    sw = W / n
    for k in range(n):
        x0 = -W / 2 + k * sw
        obs.append(_sachet('sachet', x0, x0 + sw, H, T, mt, (k * sw / W, (k + 1) * sw / W)))
    # lie the strip down, front up
    xf(obs, rot=(-90, 0, 0))
    lo = min(v.co.z for ob in obs for v in ob.data.vertices)
    xf(obs, loc=(0, 0, -lo))
    return obs


def _sachet(name, x0, x1, H, T, mt, ufr):
    """One four-side-sealed sachet (upright frame: front faces -y): two sheets meeting at a 5 mm crimped border."""
    mb = MB(name)
    nx, nz = 10, 14
    bd = 0.005
    W = x1 - x0
    V = {}
    for side in (-1, 1):
        for i in range(nx + 1):
            for j in range(nz + 1):
                fx, fz = i / nx, j / nz
                x, z = x0 + W * fx, H * fz
                ix = clamp(min(x - x0, x1 - x) / bd)
                iz = clamp(min(z, H - z) / bd)
                puff = (T / 2) * math.sin(math.pi * clamp((x - x0 - bd) / max(1e-6, W - 2 * bd))) ** 0.6 * math.sin(math.pi * clamp((z - bd) / max(1e-6, H - 2 * bd))) ** 0.6
                ridge = 0.0002 * (i % 2) if (ix < 1 or iz < 1) else 0.0
                y = side * (0.0002 + ridge + (puff if (ix >= 1 and iz >= 1) else 0.0))
                if i in (0, nx) or j in (0, nz):
                    if side > 0:
                        continue
                    y = 0.0
                V[(side, i, j)] = mb.v((x, y, z))
    for side in (-1, 1):
        for i in range(nx):
            for j in range(nz):
                q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
                if side > 0:
                    q = q[::-1]
                vs = [V[(-1, a, b) if (a in (0, nx) or b in (0, nz)) else (side, a, b)] for a, b in q]
                uvs = []
                for a, b in q:
                    fu = ufr[0] + (ufr[1] - ufr[0]) * a / nx
                    uvs.append((0.5 * fu, b / nz) if side < 0 else (1 - 0.5 * fu, b / nz))
                mb.f(vs, mt.label, uvs)
    return mb.obj(50)


# ================================================================================================ contents (what shows)

def _default_contents(g):
    gid, pk = g['id'], g['pack']
    table = {'sticky_rice': 'rice', 'egg_noodles': 'nests', 'rice_vermicelli': 'skeins', 'glass_noodles': 'skeins',
             'spaghetti_wholewheat': 'penne', 'star_anise': 'stars', 'sichuan_pepper': 'peppercorns', 'dried_chillies': 'chillies',
             'dried_shiitake': 'shiitake', 'beansprouts': 'sprouts', 'dumplings_frozen': 'dumplings', 'bao_buns': 'bao',
             'prawn_crackers': 'crackers', 'milk_candy': 'candy', 'soba': 'bundles', 'fresh_egg_noodles': 'noodles', 'ramen': 'ramen',
             'ho_fun': 'hofun', 'shanghai_noodles': 'shanghai', 'tofu': 'tofu', 'green_beans': 'green_beans', 'udon': 'udon',
             'black_beans': 'beans', 'carioca_beans': 'beans', 'buckwheat': 'grains', 'sushki': 'pieces', 'pryaniki': 'pieces',
             'coffee': 'brick', 'queijo_coalho': 'sticks', 'calabresa': 'ring', 'carne_seca': 'chunks', 'kolbasa': 'cylinder',
             'chestnuts': 'balls', 'pelmeni': 'dumplings', 'pao_de_queijo': 'pieces'}
    if gid in table:
        return table[gid]
    if pk == 'tray':
        return 'pieces'
    if pk == 'vacuum':
        return 'chunks'
    if g['form'] in ('grain',):
        return 'grains'
    if g['form'] in ('powder', 'liquid', 'sauce', 'melt'):
        return 'powder'
    return 'pieces'


def _fill_sheet(name, P, fu0, fu1, fv0, fv1, mat, nu=10, nv=12, bump=0.0):
    """A sheet facing the front (-y) through points P(fu, fv): the packed mass behind a window."""
    mb = MB(name)
    V = []
    for i in range(nu + 1):
        row = []
        for j in range(nv + 1):
            p = P(lerp(fu0, fu1, i / nu), lerp(fv0, fv1, j / nv))
            if bump:
                p = p + Vector((0, bump * noise.noise(p * 300), 0))
            row.append(mb.v(p))
        V.append(row)
    for i in range(nu):
        for j in range(nv):
            mb.f((V[i][j], V[i + 1][j], V[i + 1][j + 1], V[i][j + 1]), mat)
    return mb.obj(60)


def _item(kind, c, p, rng, mats, s=1.0, face=(0, -1, 0)):
    """One piece of what is inside, at p, turned at random. Returns objects."""
    m, m2 = mats
    rx, ry, rz = rng.uniform(0, 360), rng.uniform(0, 360), rng.uniform(0, 360)
    if kind in ('rice', 'grains'):
        L = 0.003 if kind == 'rice' else 0.0022
        return [tk.blob('grain', p, (L * s, L * 0.4 * s, L * 0.36 * s), m, c, rx=rx, ry=ry, rz=rz, segs=5, rings=3)]
    if kind == 'peppercorns':
        r = 0.0023 * s
        b = tk.blob('pc', p, (r, r * 0.95, r * 0.9), m if rng.random() < 0.8 else m2, c, rx=rx, ry=ry, rz=rz, segs=6, rings=4)
        return [b]
    if kind == 'beans':
        return [tk.blob('bean', p, (0.0058 * s, 0.0038 * s, 0.0032 * s), m, c, rx=rx, ry=ry, rz=rz, segs=6, rings=4)]
    if kind == 'pieces':
        return [tk.blob('piece', p, (0.008 * s, 0.006 * s, 0.005 * s), m, c, rx=rx, ry=ry, rz=rz, segs=7, rings=4)]
    if kind == 'penne':
        L, r = 0.022 * s, 0.0042 * s
        ob = lathe('penne', [(r * 0.72, -L / 2), (r, -L / 2), (r, L / 2), (r * 0.72, L / 2), (r * 0.72, -L / 2)], m, 8,
                   rmod=lambda a, z, j: 1 + 0.06 * math.cos(a * 4))
        for v in ob.data.vertices:            # the ends cut on a slant
            v.co.z += v.co.y * 0.9
        xf(ob, rot=(rx, ry, rz), loc=p)
        return [ob]
    if kind == 'stars':
        return _star(c, p, 0.0145 * s, rng, m, m2)
    if kind == 'chillies':
        L = 0.055 * s
        pts = [Vector((0, 0, 0)), Vector((0.2 * L, 0.03 * L, 0.02 * L)), Vector((0.45 * L, 0.04 * L, 0.0)), Vector((0.7 * L, 0.0, -0.04 * L)), Vector((0.92 * L, -0.08 * L, -0.06 * L)),
               Vector((1.0 * L, -0.14 * L, -0.06 * L))]
        rr = [0.0042 * s, 0.0048 * s, 0.0042 * s, 0.0032 * s, 0.0018 * s, 0.0005]
        ob = tk.tube_path('chilli', pts, rr, m, c, segs=6)
        for v in ob.data.vertices:            # dried: wrinkled and flattened
            v.co.y *= 0.72
            v.co += Vector((0, 0, 0.0004 * noise.noise(v.co * 900)))
        cap = tk.blob('calyx', (-0.0015, 0, 0), (0.0035 * s, 0.0042 * s, 0.0042 * s), m2, c, segs=7, rings=4)
        stalk = tk.tube_path('stalk', [(-0.002, 0, 0), (-0.008 * s, 0.001, 0.002), (-0.013 * s, 0.002, 0.005)], 0.0009 * s, m2, c, segs=4)
        obs = [ob, cap, stalk]
        xf(obs, loc=(-L / 2, 0, 0))
        xf(obs, rot=(rng.uniform(-15, 15), rng.uniform(0, 360), rng.uniform(-15, 15)), loc=p)     # lying in the plane of the film
        return obs
    if kind == 'shiitake':
        R = 0.018 * s
        cap = lathe('cap', [(0, R * 0.18), (R * 0.55, R * 0.2), (R * 0.98, R * 0.3), (R, R * 0.42), (R * 0.85, R * 0.62), (R * 0.5, R * 0.76), (0, R * 0.8)],
                    [m2, m2, m2, m, m, m], 12, rmod=lambda a, z, j: 1 + 0.06 * math.sin(a * 3 + rng.random()))
        stem = tk.cyl('stem', 0, 0, -R * 0.25, R * 0.22, R * 0.2, R * 0.24, m2, c, segs=8)
        obs = [cap, stem]
        for k in range(3):                    # the pale cracks of a flower mushroom
            a = rng.uniform(0, TAU)
            rr = rng.uniform(0.2, 0.7) * R
            obs.append(tk.blob('crack', (math.cos(a) * rr, math.sin(a) * rr, R * (0.8 - 0.35 * (rr / R) ** 2) + 0.0003), (R * 0.16, R * 0.03, 0.0008), m2, c, rz=math.degrees(a) + 90, segs=5, rings=3))
        xf(obs, loc=(0, 0, -R * 0.45))
        tilt = rng.uniform(55, 95) if rng.random() < 0.7 else -rng.uniform(55, 95)     # most show their caps, some their gills
        xf(obs, rot=(tilt, 0, rng.uniform(-30, 30)), loc=p)
        return obs
    if kind == 'sprouts':
        L = 0.05 * s
        bend = rng.uniform(-0.3, 0.3)
        pts = [Vector((0, 0, 0)), Vector((0.006, 0.0, L * 0.3)), Vector((0.004 + bend * 0.01, 0.0, L * 0.65)), Vector((-0.002 + bend * 0.02, 0, L))]
        stem = tk.tube_path('sprout', pts, [0.0014 * s, 0.0013 * s, 0.0011 * s, 0.0005], m, c, segs=4)
        head = tk.blob('bean', (-0.0005, 0, -0.002), (0.0042 * s, 0.0032 * s, 0.003 * s), m2, c, segs=6, rings=4)
        obs = [stem, head]
        xf(obs, loc=(0, 0, -L / 2))
        xf(obs, rot=(rng.uniform(-10, 10), rng.uniform(-80, 80), rng.uniform(-20, 20)), loc=p)
        return obs
    if kind == 'dumplings':
        return _dumpling(c, p, 0.042 * s, rng, m)
    if kind == 'bao':
        R = 0.03 * s
        ob = lathe('bao', [(0, 0), (R * 0.8, 0), (R, R * 0.25), (R * 0.92, R * 0.6), (R * 0.6, R * 0.85), (R * 0.25, R * 0.95), (0, R * 0.98)], m, 14,
                   rmod=lambda a, z, j: 1 + (0.05 * math.cos(a * 10) if j >= 4 else 0.0))
        xf(ob, loc=(0, 0, -R * 0.45))
        xf(ob, rot=(rng.uniform(55, 85), 0, rng.uniform(-25, 25)), loc=p)
        return [ob]
    if kind == 'crackers':
        R = 0.016 * s
        ob = lathe('cracker', [(0, 0), (R, 0), (R * 1.02, 0.0012), (R, 0.0024), (0, 0.0024)], m if rng.random() < 0.6 else m2, 12,
                   rmod=lambda a, z, j: 1 + 0.06 * math.sin(a * 7))
        xf(ob, rot=(rx, ry, rz), loc=p)
        return [ob]
    if kind == 'candy':
        L = 0.02 * s
        body = tk.blob('sweet', (0, 0, 0), (L * 0.5, L * 0.32, L * 0.32), m, c, segs=8, rings=5)
        obs = [body]
        for sd in (-1, 1):
            obs.append(lathe('twist', [(0, 0), (L * 0.06, 0), (L * 0.2, L * 0.28), (L * 0.22, L * 0.34), (0, L * 0.34)], m, 8,
                             rmod=lambda a, z, j: 1 + 0.25 * math.cos(a * 4)))
            xf(obs[-1], rot=(0, 90 * sd, 0), loc=(sd * L * 0.42, 0, 0))
        obs.append(tk.cyl('stripe', 0, 0, -L * 0.33, L * 0.33, L * 0.33, material=m2, segs=10))
        xf(obs[-1], rot=(0, 90, 0), scale=(0.25, 1, 1))
        xf(obs, rot=(rng.uniform(-30, 30), rng.uniform(0, 360), rng.uniform(-35, 35)), loc=p)
        return obs
    return [tk.blob('piece', p, (0.006 * s, 0.005 * s, 0.004 * s), m, c, rx=rx, ry=ry, rz=rz, segs=7, rings=4)]


def _star(c, p, R, rng, m, m2):
    """A whole star anise: eight boat-shaped pods round a middle, each split along its top with a seed showing."""
    mb = MB('star')
    n = 8
    top = mb.v((0, 0, R * 0.22))
    bot = mb.v((0, 0, -R * 0.12))
    rings = []
    for k in range(n * 2):
        a = TAU * k / (n * 2)
        tip = k % 2 == 0
        r = R if tip else R * 0.3
        rings.append((a, r, tip))
    up, lo, mid = [], [], []
    for a, r, tip in rings:
        ca, sa = math.cos(a), math.sin(a)
        if tip:
            up.append(mb.v((ca * r * 0.55, sa * r * 0.55, R * 0.2)))
            mid.append(mb.v((ca * r, sa * r, R * 0.02)))
            lo.append(mb.v((ca * r * 0.55, sa * r * 0.55, -R * 0.1)))
        else:
            up.append(mb.v((ca * r, sa * r, R * 0.12)))
            mid.append(mb.v((ca * r * 1.05, sa * r * 1.05, R * 0.02)))
            lo.append(mb.v((ca * r, sa * r, -R * 0.06)))
    N = len(rings)
    for k in range(N):
        k1 = (k + 1) % N
        mb.f((top, up[k], up[k1]), m)
        mb.f((up[k], mid[k], mid[k1], up[k1]), m)
        mb.f((mid[k], lo[k], lo[k1], mid[k1]), m)
        mb.f((lo[k], bot, lo[k1]), m)
    ob = mb.obj(35, recalc=True)
    obs = [ob]
    for k in range(0, N, 2):
        if rng.random() < 0.4:            # a shiny seed showing in a split pod
            a = TAU * k / N
            obs.append(tk.blob('seed', (math.cos(a) * R * 0.5, math.sin(a) * R * 0.5, R * 0.19), (R * 0.16, R * 0.09, R * 0.07), m2, c, rz=math.degrees(a), segs=5, rings=3))
    xf(obs, rot=(rng.uniform(-25, 25) + 90, rng.uniform(-20, 20), rng.uniform(0, 360)), loc=p)
    return obs


def _dumpling(c, p, L, rng, m):
    """A jiaozi: a plump half-moon with a pleated crest."""
    secs = []
    for k in range(9):
        t = k / 8
        y = (t - 0.5) * L
        f = math.sin(math.pi * (0.06 + 0.88 * t))
        secs.append((y, 0, L * 0.16 * f, L * 0.22 * f + 0.001, L * 0.17 * f + 0.001))
    body = tk.loft_y('dumpling', secs, m, _c(), n=10, p=2.2, resample=0)
    crest = []
    for k in range(13):
        t = k / 12
        y = (-0.43 + 0.86 * t) * L
        f = math.sin(math.pi * (0.06 + 0.88 * (y / L + 0.5)))
        crest.append((y, 0.0012 * math.sin(k * 2.4), L * 0.16 * f + L * 0.17 * f + 0.0006, 0.0011, L * 0.035 * f + 0.0005))
    crest = tk.loft_y('crest', crest, m, _c(), n=6, p=2.0, resample=0)
    obs = [body, crest]
    for o2 in obs:                         # curved into a crescent
        for v in o2.data.vertices:
            yy = v.co.y / L
            v.co.x += -0.22 * L * (1 - (2 * yy) ** 2)
    xf(obs, rot=(rng.uniform(-15, 15), rng.uniform(-20, 20), 90 + rng.uniform(-25, 25)), loc=p)
    return obs


def _nest(c, p, R, H, rng, m, face_down=False, strands=2, npts=26):
    """A dried noodle nest: a round tangle, its top swirled with loose strands."""
    base = lathe('nest', [(0, 0), (R * 0.55, 0), (R * 0.92, H * 0.22), (R, H * 0.5), (R * 0.85, H * 0.86), (R * 0.45, H), (R * 0.15, H * 0.8), (0, H * 0.78)], m, 14,
                 rmod=lambda a, z, j: 1 + 0.05 * math.sin(a * 5 + j))
    obs = [base]
    for k in range(strands):
        pts = []
        ph = rng.uniform(0, TAU)
        for i in range(npts):
            a = ph + i * 0.62
            rr = R * (0.3 + 0.62 * abs(math.sin(i * 0.37 + k)))
            zz = H * (0.82 + 0.16 * math.cos(math.pi * rr / R * 0.9)) + 0.0012
            pts.append((math.cos(a) * rr, math.sin(a) * rr, zz))
        obs.append(tk.tube_path('strand', pts, 0.0011, m, c, segs=4))
    xf(obs, rot=(-90 if face_down else 0, 0, rng.uniform(0, 360)) if not face_down else (90, rng.uniform(0, 360), 0), loc=p)
    return obs


def _bag_contents(g, o, mt, bag, depth, obs):
    """Fill what shows through a bag's window: the packed mass behind, and pieces against the film."""
    bag.extra = []
    win = bag.window
    if not win:
        return
    kind = o.get('contents') or _default_contents(g)
    c = _c()
    rng = random.Random(o.get('seed', 7))
    m, m2 = mt.raw, mt.raw2
    fu0, fv0, fu1, fv1 = win
    mg = 0.03
    back = min(depth * 0.5, 0.03)
    small = kind in ('rice', 'grains', 'peppercorns', 'beans', 'powder')
    fill = _fill_sheet('fill', lambda fu, fv: bag.front_point(fu, fv, back if not small else 0.0045), max(0, fu0 - mg), min(1, fu1 + mg),
                       max(0, fv0 - mg), min(1, fv1 + mg), mt.fill, nu=12 if small else 8, nv=12 if small else 8, bump=0.0016 if small else 0.002)
    bag.extra.append(fill)
    if kind == 'skeins':
        _skeins(g, bag, win, back, mt, rng, bag.extra)
        return
    if kind == 'powder':
        return
    # (radius, triangles each, area each): as many as fill the window, within o['budget'] triangles (default 1100)
    sizes = {'rice': (0.0022, 20, 1.2e-5), 'grains': (0.0018, 20, 8e-6), 'peppercorns': (0.0024, 36, 2.4e-5), 'beans': (0.004, 36, 4.5e-5),
             'penne': (0.0046, 64, 1.6e-4), 'stars': (0.008, 180, 1.1e-3), 'chillies': (0.0055, 130, 5e-4), 'shiitake': (0.012, 210, 9e-4),
             'sprouts': (0.004, 64, 1.6e-4), 'dumplings': (0.012, 190, 1.4e-3), 'bao': (0.018, 140, 2.2e-3), 'crackers': (0.0035, 72, 1.6e-4),
             'candy': (0.007, 200, 4.5e-4), 'pieces': (0.006, 42, 2.5e-4)}
    r, cost, per = sizes.get(kind, (0.006, 42, 2.5e-4))
    p00, p11 = bag.front_point(fu0, fv0), bag.front_point(fu1, fv1)
    area = abs(p11.x - p00.x) * abs(p11.z - p00.z)
    wlo = Vector((min(p00.x, p11.x) - 0.004, 0, max(min(p00.z, p11.z) - 0.004, bag.rows[0]['z'] + 0.004)))
    whi = Vector((max(p00.x, p11.x) + 0.004, 0, max(p00.z, p11.z) + 0.004))
    n = int(min(o.get('budget', _room(1100)) / cost, max(2, area / per)))
    placed = []
    tries = 0
    while len(placed) < n and tries < n * 40:
        tries += 1
        fu, fv = rng.uniform(fu0 + 0.015, fu1 - 0.015), rng.uniform(fv0 + 0.015, fv1 - 0.015)
        q = bag.front_point(fu, fv, r + 0.0012)
        if any((q - p).length < r * 1.6 for p in placed):
            continue
        placed.append(q)
        got = _item(kind, c, q, rng, (m, m2))
        bag.keep_in(got, wlo, whi)
        bag.extra += got


def _skeins(g, bag, win, back, mt, rng, out):
    """Bundles of thin rice or glass noodles folded into skeins, each a soft block with strands over it."""
    fu0, fv0, fu1, fv1 = win
    cols, rws = 2, 2
    for i in range(cols):
        for j in range(rws):
            fa, fb = lerp(fu0, fu1, (i + 0.03) / cols), lerp(fu0, fu1, (i + 0.97) / cols)
            va, vb = lerp(fv0, fv1, (j + 0.03) / rws), lerp(fv0, fv1, (j + 0.97) / rws)
            mb = MB('skein')
            nu, nv = 16, 8
            V = []
            ph = rng.uniform(0, 6)
            for a in range(nu + 1):
                row = []
                for b in range(nv + 1):
                    fu, fv = lerp(fa, fb, a / nu), lerp(va, vb, b / nv)
                    p = bag.front_point(fu, fv, 0.0016)
                    e = (math.sin(math.pi * a / nu) * math.sin(math.pi * b / nv)) ** 0.45
                    # loops of noodle: ridges down the skein, waving from side to side, rounding away at the edges
                    p.x += 0.0016 * math.sin(fv * 40 + a * 0.9 + ph)
                    p.y += (1 - e) * 0.009 + 0.0007 * (a % 2) + 0.0005 * noise.noise(p * 400)
                    row.append(mb.v(p))
                V.append(row)
            for a in range(nu):
                for b in range(nv):
                    mb.f((V[a][b], V[a + 1][b], V[a + 1][b + 1], V[a][b + 1]), mt.raw if (a + b) % 5 else mt.raw2)
            out.append(mb.obj(70))


# ================================================================================================ boxes, bricks, wrappers

def _net_uv(lay, W, D, H, zb=0.0, kind='net'):
    """The UV rule of a box net: (centre, normal) -> uvfn for that face."""
    R = lay['regions']

    def pick(cn, n):
        ax = max(range(3), key=lambda i: abs(n[i]))
        if ax == 2 and kind == 'net':
            if n.z > 0:
                return lambda co: to_region(R['top'], (co.x + W / 2) / W, (co.y + D / 2) / D)
            return lambda co: to_region(R['bottom'], (co.x + W / 2) / W, (D / 2 - co.y) / D)
        if ax == 2:
            ax = 1 if abs(n.y) >= abs(n.x) else 0
        if ax == 1:
            if (n.y if abs(n.y) > 1e-3 else cn.y) < 0:
                return lambda co: to_region(R['front'], (co.x + W / 2) / W, (co.z - zb) / H)
            return lambda co: to_region(R['back'], (W / 2 - co.x) / W, (co.z - zb) / H)
        if (n.x if abs(n.x) > 1e-3 else cn.x) > 0:
            return lambda co: to_region(R['right'], (co.y + D / 2) / D, (co.z - zb) / H)
        return lambda co: to_region(R['left'], (D / 2 - co.y) / D, (co.z - zb) / H)
    return pick


def _main_rect(lay, W, D, H):
    """The main face's frame: (origin, u-axis, v-axis, size u, size v) in model space."""
    if lay['main'] == 'top':
        return Vector((-W / 2, -D / 2, H)), Vector((1, 0, 0)), Vector((0, 1, 0)), W, D, Vector((0, 0, 1))
    return Vector((-W / 2, -D / 2, 0)), Vector((1, 0, 0)), Vector((0, 0, 1)), W, H, Vector((0, -1, 0))


def build_box(g, o, mt, dims, lay, card=True):
    W, D, H = dims
    c = _c()
    win = o.get('window', lay['window'])
    bev = o.get('bevel', 0.0012 if card else 0.004)
    body = tk.box('box', -W / 2, -D / 2, 0, W / 2, D / 2, H, mt.label, c, bevel=bev, segs=2 if card else 3)
    O, U, V, su, sv, N = _main_rect(lay, W, D, H)
    obs = [body]
    pocket = None
    if win:
        fu0, fv0, fu1, fv1 = win
        depth = min((H if lay['main'] == 'top' else D) * 0.7, 0.04)
        a = O + U * (su * fu0) + V * (sv * fv0)
        b = O + U * (su * fu1) + V * (sv * fv1)
        lo = Vector([min(a[i], b[i]) for i in range(3)]) + N * 0.01      # from in front of the face (N points out)
        hi = Vector([max(a[i], b[i]) for i in range(3)]) - N * depth
        lo2 = Vector([min(lo[i], hi[i]) for i in range(3)])
        hi2 = Vector([max(lo[i], hi[i]) for i in range(3)])
        cutter = tk.box('cut', lo2.x, lo2.y, lo2.z, hi2.x, hi2.y, hi2.z, None, c)
        tk.cut(body, cutter)
        pocket = (a, b, depth)
    if card and lay['main'] == 'front' and not win and o.get('notch', True):
        notch = tk.cyl('notch', 0, 0, -0.0022, 0.002, min(0.009, W * 0.12), segs=20)     # the thumb notch in the front's top edge
        xf(notch, rot=(90, 0, 0), loc=(0, -D / 2, H))
        tk.cut(body, notch)
    pick = _net_uv(lay, W, D, H)
    card_m = mt.card
    nr = min(0.009, W * 0.12) if (card and lay['main'] == 'front' and not win and o.get('notch', True)) else 0.0

    def rule(cn, n):
        if nr and abs(cn.x) < nr + 1e-4 and cn.z > H - nr - 1e-4 and -D / 2 + 0.0002 < cn.y < -D / 2 + 0.0026:
            return (card_m, None)
        # faces inside the window's pocket: card edges, and the back of the pocket
        if pocket:
            a, b, depth = pocket
            inside = all(min(a[i], b[i]) - 1e-4 <= cn[i] <= max(a[i], b[i]) + 1e-4 for i in range(3) if abs(N[i]) < 0.5)
            behind = (cn - O).dot(N) < -0.0004 if lay['main'] == 'front' else (cn.z < H - 0.0004)
            if inside and behind:
                return (card_m, None)
        return (mt.label, pick(cn, n))
    paint(body, rule)
    if win:
        a, b, depth = pocket
        # the film over the window, glued on the inside of the card
        mb = MB('film')
        fu0, fv0, fu1, fv1 = win
        corners = [O + U * (su * u) + V * (sv * v) - N * 0.0005 for u, v in ((fu0, fv0), (fu1, fv0), (fu1, fv1), (fu0, fv1))]
        mb.f([mb.v(p) for p in corners], mt.glass)
        obs.append(mb.obj(30))
        _box_contents(g, o, mt, lay, pocket, N, obs)
    if card:
        # the lid's edge and the dust flaps' slits at the top (or the ends, lying down), the glue flap at the back
        if lay['main'] == 'front':
            lip = tk.box('lid_edge', -W / 2 + 0.0008, -D / 2 + 0.0004, H - 0.0001, W / 2 - 0.0008, D / 2 - 0.0008, H + 0.0007, mt.label, c, bevel=0.0003, segs=1)
            paint(lip, lambda cn, n: (mt.label, _net_uv(lay, W, D, H)(cn, n)))
            obs.append(lip)
        else:                             # lying down: the tucked end flaps close each end
            for sx in (-1, 1):
                xa, xb = sorted((sx * (W / 2 - 0.0001), sx * (W / 2 + 0.0007)))
                lip = tk.box('end_flap', xa, -D / 2 + 0.0008, 0.0008, xb, D / 2 - 0.0008, H - 0.0004, mt.label, c, bevel=0.0003, segs=1)
                paint(lip, lambda cn, n: (mt.label, _net_uv(lay, W, D, H)(cn, n)))
                obs.append(lip)
        glue = tk.box('glue_flap', W / 2 - 0.012, D / 2 - 0.0001, 0.002, W / 2 - 0.0015, D / 2 + 0.0005, H - 0.002, mt.label, c)
        paint(glue, lambda cn, n: (mt.label, _net_uv(lay, W, D, H)(cn, n)))
        obs.append(glue)
    return obs


def _box_contents(g, o, mt, lay, pocket, N, obs):
    kind = o.get('contents') or _default_contents(g)
    a, b, depth = pocket
    c = _c()
    rng = random.Random(o.get('seed', 3))
    lo = Vector([min(a[i], b[i]) for i in range(3)])
    hi = Vector([max(a[i], b[i]) for i in range(3)])
    if kind == 'nests':
        # nests stacked face-on behind the window, the front ones touching the film
        R = min(hi.x - lo.x, hi.z - lo.z) * 0.34 if lay['main'] == 'front' else min(hi.x - lo.x, hi.y - lo.y) * 0.34
        Hn = min(depth * 0.75, R * 0.6)
        n = max(1, int((hi.x - lo.x) / (R * 1.85)))
        for k in range(n):
            x = lerp(lo.x + R, hi.x - R, (k + 0.5) / n if n > 1 else 0.5) if n > 1 else (lo.x + hi.x) / 2
            for row in range(2):
                z = lerp(lo.z + R * 0.95, hi.z - R * 0.95, row) if (hi.z - lo.z) > R * 3.2 else (lo.z + hi.z) / 2
                if row == 1 and (hi.z - lo.z) <= R * 3.2:
                    continue
                p = Vector((x + rng.uniform(-0.002, 0.002), lo.y + 0.0008 + Hn, z))
                obs += _nest(c, p, R * rng.uniform(0.94, 1.02), Hn, rng, mt.raw, face_down=True)
        back = tk.box('pocket_fill', lo.x, lo.y + depth - 0.002, lo.z, hi.x, lo.y + depth - 0.0005, hi.z, mt.fill, c)
        obs.append(back)
    elif kind == 'bundles':
        # soba: bundles lying side by side under a window on top, each with a paper band
        n = 3
        band_m = M('paper_soba_band', '#F4EEDC', rough=0.8, paint=0.03)
        red = M('paper_soba_band_red', '#B8282E', rough=0.8, paint=0.03)
        y0, y1 = lo.y + 0.001, hi.y - 0.001
        bw = (y1 - y0) / n
        zt = hi.z - 0.0008
        zb = zt - min(depth, 0.016)
        X0, X1 = lo.x - 0.01, hi.x + 0.01
        for k in range(n):
            ya, yb = y0 + bw * k + 0.0008, y0 + bw * (k + 1) - 0.0008
            bun = tk.box('bundle', X0, ya, zb, X1, yb, zt, mt.raw, c, bevel=min(0.004, (zt - zb) * 0.45), segs=2)
            obs.append(bun)
            for j in range(6):           # the noodles' lines along the top
                yy = lerp(ya + 0.002, yb - 0.002, j / 5)
                obs.append(tk.rod('noodle', (X0 + 0.004, yy, zt + 0.0002), (X1 - 0.004, yy, zt + 0.0002), 0.00055, mt.raw2, c, segs=4))
            bx = rng.uniform(-0.01, 0.01)
            obs.append(tk.box('band', bx - 0.012, ya - 0.0006, zb - 0.0006, bx + 0.012, yb + 0.0006, zt + 0.0009, band_m, c, bevel=0.0005, segs=1))
            obs.append(tk.box('band_stripe', bx - 0.003, ya - 0.0008, zt + 0.0006, bx + 0.003, yb + 0.0008, zt + 0.0011, red, c))
    elif lay['main'] == 'top':
        # a window in the lid: the pocket goes down from the top; its floor filled, what is inside lying on it
        zf = hi.z - depth
        if kind == 'pies':
            W, D, H = lay['dims']
            obs.append(tk.box('pocket_fill', -W / 2 + 0.003, -D / 2 + 0.003, zf - 0.0015, W / 2 - 0.003, D / 2 - 0.003, zf, mt.fill, c))
            obs += _pies(c, W, D, zf, min(depth - 0.002, 0.026), rng, mt)
        else:
            obs.append(tk.box('pocket_fill', lo.x, lo.y, zf, hi.x, hi.y, zf + 0.0015, mt.fill, c))
            for k in range(40):
                p = Vector((rng.uniform(lo.x + 0.006, hi.x - 0.006), rng.uniform(lo.y + 0.006, hi.y - 0.006),
                            rng.uniform(zf + 0.006, min(hi.z - 0.006, zf + 0.02))))
                obs += _item(kind, c, p, rng, (mt.raw, mt.raw2))
    elif kind == 'pies':
        # a window in the front: the pies stand on edge in rows, their lids to the film, the tray's back behind
        W, D, H = lay['dims']
        yb = -D / 2 + depth - 0.0015
        obs.append(tk.box('pocket_fill', lo.x, yb, lo.z, hi.x, yb + 0.001, hi.z, mt.fill, c))
        pies = _pies(c, W, H, 0.0, min(depth - 0.004, 0.026), rng, mt)
        xf(pies, rot=(90, 0, 0), loc=(0, yb, H / 2))
        obs += pies
    else:
        # pieces packed in the pocket, the back filled
        back = tk.box('pocket_fill', lo.x, lo.y + depth - 0.002, lo.z, hi.x, lo.y + depth - 0.0005, hi.z, mt.fill, c)
        obs.append(back)
        for k in range(40):
            p = Vector((rng.uniform(lo.x, hi.x), rng.uniform(lo.y + 0.006, lo.y + depth - 0.006), rng.uniform(lo.z, hi.z)))
            obs += _item(kind, c, p, rng, (mt.raw, mt.raw2))


def _pies(c, W, D, zf, hmax, rng, mt):
    """Six little pies (3 x 2) in fluted foil cases, sitting on zf: a pastry lid crimped at the edge, a pastry star
    on top and a dusting of icing sugar."""
    obs = []
    foil = M('metal_foil_case', '#C9CDD2', rough=0.28, paint=0.02)
    sugar = M('pastry_sugar_dust', '#F3EEE4', rough=0.9, paint=0.03)
    n, m = 3, 2
    cw, cd = (W - 0.008) / n, (D - 0.008) / m
    R = min(cw, cd) * 0.47
    hc = min(hmax * 0.62, R * 0.5)
    for i in range(n):
        for j in range(m):
            x = -W / 2 + 0.004 + cw * (i + 0.5) + rng.uniform(-0.0012, 0.0012)
            y = -D / 2 + 0.004 + cd * (j + 0.5) + rng.uniform(-0.0012, 0.0012)
            case = lathe('foil_case', [(0, 0), (R * 0.76, 0), (R * 0.79, 0.0008), (R, hc), (R * 1.03, hc + 0.0006),
                                       (R * 0.97, hc + 0.0007), (R * 0.78, 0.0016), (0, 0.0016)],
                         foil, 48, rmod=lambda a, z, k: 1 + 0.035 * math.cos(a * 24) * (z / max(hc, 1e-6)))
            xf(case, loc=(x, y, zf))
            obs.append(case)
            dome = R * 0.22
            lid = lathe('pie_lid', [(R * 0.97, hc - 0.001), (R * 1.0, hc + 0.0012), (R * 0.88, hc + dome * 0.6),
                                    (R * 0.55, hc + dome * 0.92), (0, hc + dome)],
                        mt.raw, 40, rmod=lambda a, z, k: 1 + (0.045 * max(0.0, math.cos(a * 14)) if k <= 1 else 0.0))
            xf(lid, rot=(0, 0, rng.uniform(0, 360)), loc=(x, y, zf))
            obs.append(lid)
            st = _star5(c, (x, y, zf + hc + dome + 0.0004), R * 0.38, 0.0016, mt.raw2, rng.uniform(0, 72))
            obs.append(st)
            for k in range(14):                  # the icing sugar, a light dusting over the top
                a, r = rng.uniform(0, TAU), R * 0.75 * math.sqrt(rng.random())
                zz = hc + dome * (1 - (r / R) ** 2) + 0.0002
                obs.append(tk.blob('sugar', (x + r * math.cos(a), y + r * math.sin(a), zf + zz),
                                   (0.0016, 0.0016, 0.0003), sugar, c, segs=6, rings=2))
    return obs


def _star5(c, p, R, t, m, rot=0.0):
    """A flat five-pointed star of pastry, lying at p."""
    mb = MB('pastry_star')
    pts = []
    for k in range(10):
        a = math.radians(rot + 90 + k * 36)
        r = R if k % 2 == 0 else R * 0.45
        pts.append((p[0] + r * math.cos(a), p[1] + r * math.sin(a)))
    top = [mb.v((x, y, p[2] + t)) for x, y in pts]
    bot = [mb.v((x, y, p[2])) for x, y in pts]
    mb.f(top, m)
    mb.f(bot[::-1], m)
    for k in range(10):
        q = (k + 1) % 10
        mb.f((bot[k], bot[q], top[q], top[k]), m)
    return mb.obj(30)


def build_wrapper(g, o, mt, dims, lay):
    W, D, H = dims
    c = _c()
    if lay['kind'] == 'wrap':
        return build_roll(g, o, mt, dims, lay)
    obs = build_box(g, dict(o, notch=False), mt, dims, lay, card=False)
    # the folded ends: a flap folded down from the top and one up from the bottom on each end
    pick = _net_uv(lay, W, D, H)
    for sx in (-1, 1):
        for (za, zb, sgn) in ((H, H * 0.38, 1), (0.0, H * 0.55, -1)):
            x = sx * (W / 2 + 0.0002 + (0.0007 if sgn > 0 else 0.0))     # the top flap folds down over the bottom one
            mb = MB('flap')
            t = 0.0006 * sx
            pts = [(x, -D / 2 + 0.0015, za), (x, D / 2 - 0.0015, za), (x, D * 0.08, zb), (x, -D * 0.08, zb)]
            vs = [mb.v(p) for p in pts]
            vs2 = [mb.v((p[0] + t, p[1], p[2])) for p in pts]
            order = [0, 1, 2, 3] if sx > 0 else [3, 2, 1, 0]
            if sgn < 0:
                order = order[::-1]
            mb.f([vs2[i] for i in order], mt.label)
            for i in range(4):
                j = (i + 1) % 4
                mb.f((vs[i], vs[j], vs2[j], vs2[i]), mt.label)
            ob = outward(mb.obj(30), (0, 0, H / 2))
            paint(ob, lambda cn, n: (mt.label, pick(cn, n)))
            obs.append(ob)
    return obs


def build_roll(g, o, mt, dims, lay):
    """A paper-wrapped roll lying along x, its ends pleated in."""
    L, D, _ = dims
    R = D / 2
    band_ = LB.wrap_band(g, dims)
    body = lathe('roll', [(R * 0.97, 0.0), (R, 0.004), (R, L - 0.004), (R * 0.97, L)], mt.label, 36,
                 uvv=[0.0, 0.004 / L, 1 - 0.004 / L, 1.0])
    obs = [body]
    for z, sg in ((0.0, -1), (L, 1)):
        prof = [(R * 0.97, z), (R * 0.7, z + sg * 0.003), (R * 0.3, z + sg * 0.005), (0, z + sg * 0.0055)]
        if sg < 0:
            prof = prof[::-1]
        obs.append(lathe('end', prof, mt.plain, 36, rmod=lambda a, zz, j: 1 + 0.12 * abs(math.sin(a * 6)) * (1 if 0 < j < 3 else 0)))
    # lay it along x, the label's front up
    xf(obs, rot=(0, 90, 0))
    xf(obs, rot=(-90, 0, 0))
    xf(obs, loc=(-L / 2, 0, R))
    for ob in obs:
        for v in ob.data.vertices:
            if v.co.z < R * 0.15:
                v.co.z = R * 0.15 - (R * 0.15 - v.co.z) * 0.4
    lo = min(v.co.z for ob in obs for v in ob.data.vertices)
    xf(obs, loc=(0, 0, -lo))
    return obs


def build_brick(g, o, mt, dims, lay):
    if o.get('foil'):
        mt.label_foil = True
        return build_wrapper(g, o, mt, dims, lay)
    return build_box(g, dict(o, notch=False), mt, dims, lay, card=True)


# ================================================================================================ cartons

def build_carton(g, o, mt, dims, lay):
    W, D, h = dims
    c = _c()
    hb = lay['hb']
    R = lay['regions']
    S = D / 2 * math.sqrt(2)
    body = tk.box('carton', -W / 2, -D / 2, 0, W / 2, D / 2, hb, mt.label, c, bevel=0.0015, segs=2)
    pick = _net_uv(lay, W, D, hb, kind='strip4')

    def rule(cn, n):
        if abs(n.z) > 0.7:
            return (mt.plain, None)
        return (mt.label, pick(cn, n))
    paint(body, rule)
    obs = [body]
    rise = D / 2
    # the roof: two slopes up to the ridge, the gable ends folded in, the sealed fin
    mb = MB('roof')
    inset = min(0.006, D * 0.12)
    for sg, reg in ((-1, R['front_slope']), (1, R['back_slope'])):
        p = [(-W / 2, sg * D / 2, hb), (W / 2, sg * D / 2, hb), (W / 2, 0, hb + rise), (-W / 2, 0, hb + rise)]
        vs = [mb.v(q) for q in p]
        if sg < 0:
            uvs = [to_region(reg, 0, 0), to_region(reg, 1, 0), to_region(reg, 1, 1), to_region(reg, 0, 1)]
            mb.f(vs, mt.label, uvs)
        else:
            uvs = [to_region(reg, 1, 0), to_region(reg, 0, 0), to_region(reg, 0, 1), to_region(reg, 1, 1)]
            mb.f(vs[::-1], mt.label, uvs[::-1])
    for sx, reg in ((-1, R['left_gable']), (1, R['right_gable'])):
        x = sx * W / 2
        xi = sx * (W / 2 - inset)
        A, B, C2, Dm = (x, -D / 2, hb), (x, D / 2, hb), (x, 0, hb + rise), (xi, 0, hb + rise * 0.35)
        va, vb, vc, vd = mb.v(A), mb.v(B), mb.v(C2), mb.v(Dm)

        def guv(p, reg=reg, sx=sx):
            return to_region(reg, ((p[1] + D / 2) / D) if sx > 0 else ((D / 2 - p[1]) / D), (p[2] - hb) / rise)
        for tri in ((va, vd, vc), (vd, vb, vc), (va, vb, vd)):
            t2 = tri if sx > 0 else tri[::-1]
            mb.f(t2, mt.label, [guv(tuple(v.co)) for v in t2])
    roof = outward(mb.obj(20), (0, 0, hb))
    obs.append(roof)
    fin = tk.box('fin', -W / 2, -0.0016, hb + rise - 0.002, W / 2, 0.0016, h, mt.plain, c, bevel=0.0006, segs=1)
    for v in fin.data.vertices:
        if v.co.z > hb + rise + 0.001:
            v.co.y *= 0.6 + 0.4 * (abs(math.sin(v.co.x * 900)))
    obs.append(fin)
    if o.get('cap', True) is not False:
        capc = o.get('cap') if isinstance(o.get('cap'), str) else '#F2F2EE'
        capm = M('plastic_cap_%s' % capc.lstrip('#'), capc, rough=0.35, paint=0.02)
        cp = lathe('spout', [(0, 0), (0.016, 0), (0.016, 0.0015), (0.0115, 0.002), (0.0115, 0.006), (0, 0.006)], capm, 28)
        cap = lathe('cap', [(0, 0.004), (0.0135, 0.004), (0.0135, 0.016), (0.0125, 0.0175), (0, 0.0175)], capm, 40,
                    rmod=lambda a, z, j: 1 + 0.025 * math.cos(a * 20) if j < 2 else 1.0)
        xf([cp, cap], rot=(45, 0, 0))
        xf([cp, cap], loc=(0, -D / 2 + rise * 0.5, hb + rise * 0.5))
        obs += [cp, cap]
    return obs


# ================================================================================================ tins and cans

def _metal(o, key='metal', default='#C6CBD0'):
    hx = o.get(key, default)
    return M('metal_tin_%s' % hx.lstrip('#'), hx, rough=0.3, paint=0.03)


def build_tin(g, o, mt, dims, lay):
    w, _, h = dims
    R = w / 2
    metal = _metal(o)
    gold = M('metal_tin_gold', '#D8BC78', rough=0.3, paint=0.03)
    lid = o.get('lid', 'caddy' if 'caddy' in g['p'] else 'lever' if 'lever' in g['p'] else 'ring' if 'ring pull' in g['p'] else 'plain')
    bd = LB.wrap_band(g, dims)
    obs = []
    seam = 0.0013
    if lid == 'caddy':
        hl = h * 0.24                         # the slip lid's skirt
        ink = M('metal_tin_%s' % g['label']['ink'].lstrip('#'), g['label']['ink'], rough=0.3, paint=0.03)
        prof = [(0, 0.003), (R - 0.004, 0.003), (R - 0.002, 0.001), (R, 0.0), (R + 0.0006, 0.0025), (R, 0.004), (R, h - hl + 0.004), (R - 0.0012, h - hl + 0.006),
                (R - 0.0012, h - 0.004), (R - 0.003, h - 0.004), (0, h - 0.004)]
        obs.append(lathe('caddy', prof, metal, 48))
        lp = [(R + 0.0007, h - hl), (R + 0.0016, h - hl + 0.0008), (R + 0.0016, h - 0.002), (R + 0.0008, h), (R - 0.003, h + 0.0003), (R * 0.4, h + 0.0012), (0, h + 0.0014)]
        obs.append(lathe('lid', lp, [ink, ink, ink, ink, gold, gold], 48))
        obs.append(band('band', mt.label, lambda z: R, bd['z0'], min(bd['z1'], h - hl - 0.001), 48, rows=1))
        obs.append(lathe('knob', [(0, h + 0.001), (0.006, h + 0.001), (0.0065, h + 0.004), (0.004, h + 0.006), (0, h + 0.0065)], gold, 20))
        return obs
    zl = h - 0.0045
    prof = [(0, 0.0045), (R * 0.4, 0.0045), (R * 0.43, 0.0036), (R * 0.47, 0.0045), (R * 0.72, 0.0045), (R * 0.75, 0.0035), (R * 0.79, 0.0045), (R - 0.0025, 0.0045),
            (R - 0.0016, 0.0006), (R + seam * 0.4, 0.0), (R + seam, 0.0015), (R + seam, 0.0045), (R + 0.0004, 0.0058), (R, 0.0065),
            (R, bd['z0'] - 0.003), (R - 0.0009, bd['z0'] - 0.0015), (R, bd['z0'] - 0.0002),
            (R, bd['z1'] + 0.0002), (R - 0.0009, bd['z1'] + 0.0015), (R, bd['z1'] + 0.003),
            (R, h - 0.0065), (R + 0.0004, h - 0.0058), (R + seam, h - 0.0045), (R + seam, h - 0.0012), (R + seam * 0.4, h), (R - 0.0006, h - 0.0002),
            (R - 0.0016, h - 0.0035), (R - 0.0025, zl)]
    if lid == 'lever':
        prof += [(R - 0.0032, zl), (R - 0.0032, h - 0.0005), (R - 0.0042, h - 0.0005), (R - 0.0045, h - 0.003), (R * 0.4, h - 0.003), (0, h - 0.003)]
    else:
        prof += [(R * 0.79, zl), (R * 0.75, zl + 0.001), (R * 0.72, zl), (R * 0.47, zl), (R * 0.43, zl + 0.0009), (R * 0.4, zl), (0, zl)]
    mats = []
    for (r0, z0), (r1, z1) in zip(prof[:-1], prof[1:]):
        mats.append(metal)
    body = lathe('tin', prof, mats, 32)
    obs.append(body)
    obs.append(band('label', mt.label, lambda z: R, bd['z0'], bd['z1'], 32, rows=1))
    if lid == 'ring':
        obs += _ring_pull(R, zl, metal)
    return obs


def _ring_pull(R, z, metal, scale=1.0):
    """A ring-pull: the score line round the edge, the rivet, the tab and its ring lying flat."""
    c = _c()
    s = scale
    out = [tk.arc('score', (0, 0, z + 0.0001), R * 0.86, 0, 360, 0.00045, M('metal_score', '#8E9398', rough=0.4, paint=0.0), c, plane='xy', steps=32, segs=3)]
    out.append(lathe('rivet', [(0, z), (0.0032 * s, z), (0.0028 * s, z + 0.0012), (0, z + 0.0014)], metal, 16))
    y0 = -R * 0.55
    tab = tk.box('tab', -0.0055 * s, y0 - 0.004 * s, z + 0.0006, 0.0055 * s, 0.006 * s, z + 0.0014, metal, c, bevel=0.0004, segs=1)
    ring = tk.arc('ring', (0, y0 - 0.002 * s, z + 0.0012), 0.0085 * s, 0, 360, 0.0011 * s, metal, c, plane='xy', steps=16, segs=5)
    xf(ring, scale=(1.0, 0.8, 0.5), pivot=(0, y0 - 0.002 * s, z + 0.0012))
    out += [tab, ring]
    return out


def build_tin_flat(g, o, mt, dims, lay):
    w, _, h = dims
    R = w / 2
    metal = _metal(o, default='#D2C08A')
    lo, hi = lay['band']
    reg = lay['regions']
    seam = 0.0012
    zl = h - 0.0035
    prof = [(R - 0.002, 0.003), (R - 0.0013, 0.0005), (R + seam * 0.4, 0.0), (R + seam, 0.0013), (R + seam, 0.0035), (R, 0.0048), (R, h - 0.0048), (R + seam, h - 0.0035),
            (R + seam, h - 0.0012), (R + seam * 0.4, h), (R - 0.0006, h - 0.0002), (R - 0.0014, zl + 0.0004), (R - 0.0022, zl)]
    body = lathe('tin', prof, metal, 48)
    obs = [body]
    obs.append(band('side', mt.label, lambda z: R, max(lo, 0.0052), min(hi, h - 0.0052), 48, rows=2, uv=(0.0, 1.0)))
    for ob in obs[-1:]:
        paint(ob, lambda cn, n: (mt.label, None))
    # side band UVs into the 'side' region
    me = obs[-1].data
    for l in me.uv_layers.active.data:
        u, v = l.uv
        l.uv = to_region(reg['side'], u, v)
    obs.append(disc('lid', R - 0.0022, zl, mt.label, reg['lid'], 48, rings=4))
    obs.append(disc('base', R - 0.002, 0.003, mt.label, reg['base'], 48, rings=3, down=True))
    obs += _ring_pull(R - 0.002, zl, M('metal_tin_C6CBD0', '#C6CBD0', rough=0.3, paint=0.03), scale=min(1.0, R / 0.04))
    return obs


def build_can(g, o, mt, dims, lay):
    w, _, h = dims
    R = w / 2
    alu = M('metal_can', '#CDD2D6', rough=0.25, paint=0.02)
    bd = LB.wrap_band(g, dims)
    prof = [(0, 0.011), (R * 0.55, 0.008), (R * 0.68, 0.0035), (R * 0.74, 0.0), (R * 0.8, 0.0), (R * 0.9, 0.003), (R * 0.98, 0.009), (R, 0.014),
            (R, h * 0.9), (R * 0.93, h * 0.95), (R * 0.84, h - 0.004), (R * 0.85, h - 0.0012), (R * 0.84, h), (R * 0.81, h - 0.0008), (R * 0.8, h - 0.005), (0, h - 0.005)]
    obs = [lathe('can', prof, alu, 48)]
    obs.append(band('print', mt.label, lambda z: R, bd['z0'], bd['z1'], 40, rows=1, off=0.0002))
    obs += _ring_pull(R * 0.78, h - 0.005, alu, scale=0.9)
    return obs


# ================================================================================================ glass: jars, bottles, shakers

def _contents_lathe(name, prof_glass, inset, ztop, mat, segs, bump=0.0):
    """The contents inside a glass body: the glass's inside, inset, up to ztop, with a top surface."""
    pts = [(max(0.0, r - inset), z + inset * 0.6) for (r, z) in prof_glass if z + inset * 0.6 < ztop and r > 0]
    if not pts:
        return None
    r_at = max(0.0005, _r_at(prof_glass, ztop) - inset * 1.4)
    prof = [(0, pts[0][1])] + pts + [(r_at, ztop), (r_at * 0.6, ztop + 0.0015), (0, ztop + 0.002)]
    ob = lathe(name, prof, mat, segs)
    if bump:
        for v in ob.data.vertices:
            if v.co.z > ztop - 0.0005:
                v.co.z += bump * noise.noise(v.co * 260)
    return ob


def _r_at(prof, z):
    for (r0, z0), (r1, z1) in zip(prof[:-1], prof[1:]):
        if min(z0, z1) <= z <= max(z0, z1) and abs(z1 - z0) > 1e-9:
            return lerp(r0, r1, (z - z0) / (z1 - z0))
    return max(r for r, _ in prof)


def build_jar(g, o, mt, dims, lay):
    w, _, h = dims
    R = w / 2
    c = _c()
    bd = LB.wrap_band(g, dims)
    hl = min(0.018, h * 0.16)               # the lid
    zn = h - hl
    Rn = R * 0.84
    glass = [(0, 0.004), (R * 0.82, 0.0005), (R * 0.95, 0.0015), (R, 0.007), (R, h * 0.74), (R * 0.97, h * 0.775), (R * 0.9, zn - 0.006), (Rn, zn - 0.003), (Rn, zn + 0.004),
             (Rn - 0.0015, zn + 0.006)]
    obs = [lathe('jar', glass, mt.glass, 40)]
    fill = o.get('fill', 0.92)
    ztop = 0.006 + (h * 0.76 - 0.006) * fill
    cont = _contents_lathe('contents', glass, 0.0016, ztop, mt.raw, 32, bump=0.0012)
    if cont:
        obs.append(cont)
    _jar_bits(o.get('bits') or {'chilli_oil': 'flakes', 'black_bean_sauce': 'beans', 'chilli_bean_paste': 'chilli', 'plum_sauce': 'fruit'}.get(g['id']),
              mt, glass, ztop, obs, o)
    obs.append(band('label', mt.label, lambda z: _r_at(glass, z), bd['z0'], bd['z1'], 36, rows=3))
    capc = o.get('cap', '#D8BC78')
    capm = M('metal_lid_%s' % capc.lstrip('#'), capc, rough=0.3, paint=0.03)
    Rl = Rn + 0.0022
    lid = lathe('lid', [(Rl - 0.0008, zn), (Rl, zn + 0.0008), (Rl, h - 0.0022), (Rl - 0.0008, h - 0.0004), (Rl - 0.0022, h), (Rl * 0.62, h - 0.0006),
                        (Rl * 0.45, h + 0.0004), (0, h + 0.0006)], capm, 48,
                rmod=lambda a, z, j: 1 + 0.012 * math.cos(a * 24) if 0 < j < 3 else 1.0)
    obs.append(lid)
    style = o.get('lid_style', 'metal')
    if style in ('cloth', 'gingham'):
        obs += _cloth_cover(Rl, zn, h, o.get('colour2', '#C8202F' if style == 'gingham' else '#F2E8C8'), style)
    return obs


def _cloth_cover(Rl, zn, h, hexc, style):
    """A round of cloth over the lid, pinked at the edge, held by a band."""
    cm = M('fabric_lid_%s' % hexc.lstrip('#'), hexc, rough=0.9, paint=0.08, scale=40)
    prof = [(0, h + 0.0012), (Rl * 0.8, h + 0.001), (Rl + 0.0012, h - 0.001), (Rl + 0.0016, zn + 0.004), (Rl + 0.007, zn - 0.004), (Rl + 0.009, zn - 0.007)]
    ob = lathe('cloth', prof, cm, 48, rmod=lambda a, z, j: 1 + (0.06 * math.sin(a * 9) if j >= 4 else 0.0) + (0.03 * abs(math.sin(a * 36)) if j == 5 else 0.0))
    bandm = M('fabric_lid_band', '#E8D8B0', rough=0.8, paint=0.04)
    tie = tk.arc('band', (0, 0, zn + 0.004), Rl + 0.0022, 0, 360, 0.0009, bandm, _c(), plane='xy', steps=40, segs=5)
    return [ob, tie]


def _jar_bits(kind, mt, glass, ztop, obs, o):
    if not kind:
        return
    c = _c()
    rng = random.Random(o.get('seed', 5))
    n = {'flakes': 30, 'beans': 24, 'chilli': 26, 'fruit': 12, 'seeds': 40}.get(kind, 20)
    for k in range(n):
        z = rng.uniform(0.012, ztop - 0.004)
        a = rng.uniform(0, TAU)
        r = _r_at(glass, z) - 0.0024
        p = (r * math.sin(a), -r * math.cos(a), z)
        if kind == 'flakes':
            obs.append(tk.blob('flake', p, (0.0026, 0.0007, 0.0018), mt.raw2, c, rz=math.degrees(a), rx=rng.uniform(0, 60), segs=5, rings=3))
        elif kind == 'beans':
            obs.append(tk.blob('bean', p, (0.0042, 0.0018, 0.0028), mt.raw2, c, rz=math.degrees(a) + rng.uniform(-40, 40), segs=6, rings=4))
        elif kind == 'chilli':
            obs.append(tk.blob('bit', p, (0.003, 0.001, 0.002), mt.raw2, c, rz=math.degrees(a), ry=rng.uniform(0, 90), segs=5, rings=3))
        elif kind == 'fruit':
            obs.append(tk.blob('bit', p, (0.005, 0.002, 0.004), mt.raw2, c, rz=math.degrees(a), segs=6, rings=4))
        else:
            obs.append(tk.blob('seed', p, (0.0015, 0.0006, 0.001), mt.raw2, c, rz=math.degrees(a), segs=4, rings=3))


def _screw_cap(name, R, z0, z1, mat, ridges=30, segs=60):
    return lathe(name, [(R - 0.0006, z0), (R, z0 + 0.0006), (R, z1 - 0.0012), (R - 0.0008, z1 - 0.0002), (R - 0.002, z1), (R * 0.5, z1 + 0.0002), (0, z1 + 0.0002)], mat, segs,
                 rmod=lambda a, z, j: 1 + 0.035 * max(0.0, math.cos(a * ridges)) if 0 < j < 3 else 1.0)


def build_bottle(g, o, mt, dims, lay):
    w, _, h = dims
    R = w / 2
    bd = LB.wrap_band(g, dims)
    zs = h * o.get('shoulder', 0.56)
    Rn = R * o.get('neck', 0.36)
    style = o.get('cap_style', 'screw')
    zcap = h - min(0.026, h * 0.11)           # where the cap starts
    zne = lerp(zs, zcap, 0.45)                # the shoulder meets the neck
    tint = o.get('glass', 'clear')
    gm = mt.glass if tint == 'clear' else M('glass_bottle_%s' % tint.lstrip('#'), tint, rough=0.08, paint=0.02)
    glass = [(0, 0.004), (R * 0.85, 0.0004), (R * 0.97, 0.002), (R, 0.007), (R, zs), (R * 0.97, lerp(zs, zne, 0.25)), (R * 0.82, lerp(zs, zne, 0.55)),
             (Rn * 1.15, lerp(zs, zne, 0.88)), (Rn, zne), (Rn * 0.97, zcap - 0.002), (Rn * 1.08, zcap + 0.001), (Rn * 1.08, zcap + 0.004),
             (Rn * 0.95, zcap + 0.006), (Rn * 0.95, h - 0.004), (Rn * 0.8, h - 0.004)]
    obs = [lathe('bottle', glass, gm, 36)]
    fill = o.get('fill', 0.86)
    ztop = lerp(zs, zcap, fill * 0.6 + 0.1)
    liq = M('food_%s_liquid' % g['id'], o.get('colour', g['raw']), rough=0.15, paint=0.03)
    cont = _contents_lathe('liquid', glass, 0.0014, ztop, liq, 28)
    if cont:
        obs.append(cont)
    obs.append(band('label', mt.label, lambda z: _r_at(glass, z), bd['z0'], bd['z1'], 32, rows=2))
    # the neck collar: the picture's top band again
    obs.append(band('collar', mt.label, lambda z: _r_at(glass, z), lerp(zne, zcap, 0.35), zcap - 0.004, 28, rows=2, off=0.0004, uv=(0.86, 1.0)))
    capc = o.get('cap', '#C8202F' if g['origin'] == 'china' else '#F2F2EE')
    capm = M('plastic_cap_%s' % capc.lstrip('#'), capc, rough=0.35, paint=0.02)
    Rc = Rn * 1.08 + 0.0018
    if style == 'cork':
        cork = M('wood_cork', '#C9A06A', rough=0.9, paint=0.12, scale=30)
        obs.append(lathe('cork', [(0, h - 0.008), (Rn * 0.95, h - 0.008), (Rn * 0.98, h + 0.004), (Rn * 1.2, h + 0.004), (Rn * 1.25, h + 0.012), (0, h + 0.013)], cork, 28))
    elif style == 'flip':
        obs.append(lathe('cap', [(Rc - 0.0005, zcap - 0.001), (Rc, zcap), (Rc, h + 0.004), (Rc * 0.9, h + 0.006), (Rc * 0.45, h + 0.0062), (Rc * 0.4, h + 0.009),
                                 (Rc * 0.28, h + 0.0092), (0, h + 0.0092)], capm, 36))
        obs.append(tk.box('hinge', -0.004, Rc - 0.0005, h + 0.001, 0.004, Rc + 0.0012, h + 0.005, capm, _c(), bevel=0.0005, segs=1))
    else:
        obs.append(_screw_cap('cap', Rc, zcap - 0.0015, h + 0.002, capm, ridges=max(12, min(20, int(20 * Rc / 0.012))), segs=40))
    return obs


def build_bottle_oil(g, o, mt, dims, lay):
    w, _, h = dims
    R = w / 2
    bd = LB.wrap_band(g, dims)
    tint = o.get('glass')
    gm = mt.glass if not tint else M('glass_bottle_%s' % tint.lstrip('#'), tint, rough=0.08, paint=0.02)
    zg0, zg1 = h * 0.5, h * 0.68
    Rn = R * 0.32
    zcap = h - min(0.03, h * 0.1)
    shell = [(0, 0.005), (R * 0.85, 0.0004), (R * 0.97, 0.003), (R, 0.01), (R, zg0), (R * 0.84, lerp(zg0, zg1, 0.25)), (R * 0.82, lerp(zg0, zg1, 0.75)), (R, zg1),
             (R, h * 0.74), (R * 0.9, h * 0.81), (R * 0.6, h * 0.86), (Rn * 1.1, zcap - 0.008), (Rn, zcap - 0.004), (Rn * 1.25, zcap - 0.003), (Rn * 1.25, zcap - 0.0015),
             (Rn, zcap - 0.001), (Rn, h - 0.004), (Rn * 0.8, h - 0.004)]
    ribbed = lambda a, z, j: 1 - (0.035 * (0.5 + 0.5 * math.cos((z - zg0) / (zg1 - zg0) * TAU * 3.5)) if zg0 < z < zg1 else 0.0)
    obs = [lathe('bottle', shell, gm, 36, rmod=ribbed if not tint else None)]
    oil = M('food_%s_oil' % g['id'], o.get('colour', g['raw']), rough=0.12, paint=0.03)
    cont = _contents_lathe('oil', shell, 0.0014, h * 0.8, oil, 28)
    if cont:
        if not tint:
            for v in cont.data.vertices:
                if zg0 < v.co.z < zg1:
                    f = ribbed(0, v.co.z, 0)
                    v.co.x *= f
                    v.co.y *= f
        obs.append(cont)
    obs.append(band('label', mt.label, lambda z: _r_at(shell, z), bd['z0'], bd['z1'], 36, rows=3))
    capc = o.get('cap', g['label']['ink'] if g['label'] else '#2E7D4F')
    capm = M('plastic_cap_%s' % capc.lstrip('#'), capc, rough=0.35, paint=0.02)
    Rc = Rn + 0.003
    obs.append(lathe('cap', [(Rc - 0.0006, zcap - 0.0012), (Rc, zcap), (Rc, h + 0.002), (Rc * 0.92, h + 0.0035), (Rc * 0.42, h + 0.004), (Rc * 0.4, h + 0.008),
                             (Rc * 0.3, h + 0.0085), (0, h + 0.0085)], capm, 40, rmod=lambda a, z, j: 1 + 0.02 * max(0, math.cos(a * 24)) if j == 1 else 1.0))
    obs.append(tk.box('hinge', -0.0045, Rc - 0.0006, h, 0.0045, Rc + 0.0014, h + 0.0035, capm, _c(), bevel=0.0005, segs=1))
    return obs


def build_bottle_pet(g, o, mt, dims, lay):
    w, _, h = dims
    R = w / 2
    bd = LB.wrap_band(g, dims)
    Rn = min(0.0135, R * 0.42)
    zcap = h - 0.02
    zb = h * 0.075

    def feet(a, z, j):
        if z < zb:
            q = 1 - z / zb
            return 1 - 0.2 * q * (0.5 - 0.5 * math.cos(a * 5))
        return 1.0
    ribs = []
    for zz in (h * 0.2, bd['z1'] + 0.014):
        ribs += [(R, zz - 0.003), (R * 0.95, zz), (R, zz + 0.003)]
    shell = [(0, 0.006), (R * 0.4, 0.0015), (R * 0.75, 0.0), (R * 0.95, zb * 0.5), (R, zb)] + ribs[:3] + [(R, bd['z0'] - 0.002), (R, bd['z1'] + 0.002)] + ribs[3:] + \
        [(R, h * 0.7), (R * 0.93, h * 0.76), (R * 0.75, h * 0.82), (R * 0.6, h * 0.86), (Rn * 1.15, zcap - 0.008), (Rn, zcap - 0.006),
         (Rn * 1.4, zcap - 0.005), (Rn * 1.4, zcap - 0.0035), (Rn, zcap - 0.003), (Rn, h - 0.003), (Rn * 0.85, h - 0.003)]
    obs = [lathe('bottle', shell, mt.glass, 30, rmod=feet)]
    drink = M('food_%s_drink' % g['id'], o.get('colour', g['raw']), rough=0.12, paint=0.03)
    simple = [(0, 0.006), (R * 0.75, 0.0), (R * 0.95, zb * 0.5), (R, zb), (R, h * 0.7), (R * 0.93, h * 0.76), (R * 0.75, h * 0.82)]
    cont = _contents_lathe('drink', simple, 0.0013, h * o.get('fill', 0.8), drink, 30)
    if cont:
        for v in cont.data.vertices:
            if v.co.z < zb:
                a = math.atan2(v.co.x, -v.co.y)
                f = feet(a, v.co.z, 0)
                v.co.x *= f
                v.co.y *= f
        obs.append(cont)
    obs.append(band('label', mt.label, lambda z: R, bd['z0'], bd['z1'], 40, rows=1))
    capc = o.get('cap', g['label']['ink'] if g['label'] else '#1E5AA8')
    capm = M('plastic_cap_%s' % capc.lstrip('#'), capc, rough=0.35, paint=0.02)
    obs.append(_screw_cap('cap', Rn + 0.0022, zcap - 0.002, h + 0.001, capm, ridges=24, segs=48))
    return obs


def build_shaker(g, o, mt, dims, lay):
    w, _, h = dims
    R = w / 2
    if o.get('grinder'):
        h = h - 0.017                 # the grinder stands on top: the whole jar keeps its size
    bd = LB.wrap_band(g, (w, dims[1], h))
    zc = h * 0.8
    Rn = R * 0.86
    glass = [(0, 0.006), (R * 0.85, 0.0005), (R * 0.97, 0.002), (R, 0.008), (R, h * 0.73), (R * 0.95, h * 0.77), (Rn, zc - 0.002), (Rn, zc + 0.006), (Rn * 0.9, zc + 0.006)]
    obs = [lathe('jar', glass, mt.glass, 36)]
    fill = o.get('fill', 0.88)
    cont = _contents_lathe('spice', glass, 0.0018, 0.008 + (h * 0.72 - 0.008) * fill, mt.raw, 28, bump=0.0008)
    if cont:
        obs.append(cont)
    obs.append(band('label', mt.label, lambda z: _r_at(glass, z), bd['z0'], bd['z1'], 36, rows=2))
    capc = o.get('cap', '#F2F2EE' if g['origin'] else '#2A2A2E')
    capm = M('plastic_cap_%s' % capc.lstrip('#'), capc, rough=0.35, paint=0.02)
    Rc = Rn + 0.0018
    obs.append(lathe('cap', [(Rc - 0.0006, zc - 0.003), (Rc, zc - 0.0024), (Rc, h - 0.002), (Rc - 0.001, h - 0.0005), (Rc - 0.0026, h), (0, h)], capm, 40,
                     rmod=lambda a, z, j: 1 + 0.03 * max(0.0, math.cos(a * 20)) if j in (1, 2) else 1.0))
    c = _c()
    if o.get('grinder'):
        obs.append(lathe('grinder', [(0, h), (Rc * 0.9, h), (Rc * 0.92, h + 0.012), (Rc * 0.7, h + 0.016), (0, h + 0.017)], capm, 36,
                         rmod=lambda a, z, j: 1 + 0.04 * math.cos(a * 16) if j == 1 else 1.0))
        return obs
    # the sifter: holes in one half, a flip lid over the other
    hole = M('plastic_sifter_hole', '#3A3632', rough=0.8, paint=0.0)
    for k, (x, y) in enumerate([(-0.004, -0.004), (0.0, -0.004), (0.004, -0.004), (-0.006, -0.0085), (-0.002, -0.0085), (0.002, -0.0085), (0.006, -0.0085), (-0.002, -0.0125), (0.002, -0.0125)]):
        if math.hypot(x, y) < Rc * 0.8:
            obs.append(tk.cyl('hole', x, y, h - 0.0002, h + 0.0002, 0.0011, material=hole, coll=c, segs=8))
    flip = lathe('flip', [(0, h + 0.0002), (Rc * 0.92, h + 0.0002), (Rc * 0.92, h + 0.0022), (0, h + 0.0024)], capm, 40)
    for v in flip.data.vertices:          # only the back half
        if v.co.y < 0.0005:
            v.co.y = 0.0005
    obs.append(flip)
    obs.append(tk.box('thumb', -0.004, Rc * 0.92 - 0.001, h + 0.0005, 0.004, Rc * 0.92 + 0.0025, h + 0.0022, capm, c, bevel=0.0004, segs=1))
    return obs


# ================================================================================================ tubs, puddings, tubes, sleeves

def build_tub(g, o, mt, dims, lay):
    w, _, h = dims
    Rt = w / 2 - 0.003
    Rb = Rt * o.get('taper', 0.86)
    reg = lay['regions']
    lo, hi = lay['band']
    body = [(0, 0.0025), (Rb - 0.003, 0.0025), (Rb - 0.0015, 0.0), (Rb, 0.0), (Rb, 0.004), (Rt - 0.0006, h - 0.007), (Rt + 0.002, h - 0.006), (Rt + 0.0025, h - 0.003)]
    plain = mt.plain
    obs = [lathe('tub', body, plain, 48)]
    r_of = lambda z: lerp(Rb, Rt - 0.0006, (z - 0.004) / (h - 0.011))
    side = band('side', mt.label, r_of, max(lo, 0.005), min(hi, h - 0.008), 48, rows=5)
    for l in side.data.uv_layers.active.data:
        l.uv = to_region(reg['side'], l.uv[0], l.uv[1])
    obs.append(side)
    capc = o.get('cap', g['label']['bg'] if g['label'] else '#F2F2EE')
    capm = M('plastic_cap_%s' % capc.lstrip('#'), capc, rough=0.35, paint=0.02)
    Rl = Rt + 0.0035
    lid = lathe('lid', [(Rl - 0.0006, h - 0.0075), (Rl, h - 0.007), (Rl + 0.0004, h + 0.0025), (Rl - 0.001, h + 0.0045), (Rl - 0.004, h + 0.0045),
                        (Rl - 0.0055, h + 0.0028), (0, h + 0.0028)], capm, 48)
    obs.append(lid)
    obs.append(disc('lid_print', Rl - 0.0058, h + 0.0029, mt.label, reg['lid'], 48, rings=4))
    obs.append(disc('base_print', Rb - 0.0032, 0.0024, mt.label, reg['base'], 40, rings=3, down=True))
    tab = tk.box('tab', -0.006, -Rl - 0.006, h - 0.0005, 0.006, -Rl + 0.001, h + 0.0012, capm, _c(), bevel=0.0007, segs=1)
    obs.append(tab)
    return obs


def build_pudding(g, o, mt, dims, lay):
    w, _, h = dims
    Rt = w / 2 - 0.004
    Rb = Rt * 0.62
    white = M('plastic_basin_white', '#F4F2EC', rough=0.35, paint=0.02)
    body = [(0, 0.003), (Rb - 0.002, 0.003), (Rb, 0.0), (Rb + 0.001, 0.002), (Rt - 0.0008, h - 0.008), (Rt + 0.004, h - 0.007), (Rt + 0.0045, h - 0.004)]
    obs = [lathe('basin', body, white, 48)]
    bd = LB.wrap_band(g, dims)
    r_of = lambda z: lerp(Rb + 0.001, Rt - 0.0008, (z - 0.002) / (h - 0.01))
    obs.append(band('sleeve', mt.label, r_of, bd['z0'], min(bd['z1'], h - 0.009), 48, rows=5, off=0.0008))
    Rl = Rt + 0.005
    obs.append(lathe('lid', [(Rl - 0.0006, h - 0.0085), (Rl, h - 0.008), (Rl, h + 0.002), (Rl - 0.002, h + 0.004), (Rl * 0.7, h + 0.0045), (0, h + 0.0046)], white, 48))
    return obs


def build_tube(g, o, mt, dims, lay):
    """A squeezy tube lying along x: screw cap at -x, the crimped end at +x."""
    Lt, D, _ = dims
    R = D / 2
    bd = LB.wrap_band(g, dims)
    c = _c()
    capL = min(0.024, Lt * 0.14)
    off = capL + 0.002                  # the body starts this far from the pack's -x end
    L = Lt - off
    xs = L * 0.08                       # where the shoulder meets the body
    xc = L * 0.93                       # where the crimp starts
    nx, nr = 16, 24
    mb = MB('tube')
    rings = []
    params = []
    for i in range(nx + 1):
        t = i / nx
        x = lerp(xs, L, t)
        flat = sstep((x - xs) / (xc - xs)) ** 0.8 if x < xc else 1.0
        params.append((x, flat))
    for i, (x, flat) in enumerate(params):
        ring = []
        for k in range(nr):
            a = TAU * (k / nr - 0.5)
            # circle -> a flat strip of the same perimeter (built along z, the front at -y; laid down later)
            cx, cy = R * math.sin(a), -R * math.cos(a)
            if abs(a) <= math.pi / 2:
                fx, fy = R * a, -0.0005
            else:
                fx, fy = R * (math.copysign(math.pi, a) - a), 0.0005
            if x > xc:
                fy *= 1 + 0.8 * (i % 2)
            ring.append(mb.v((lerp(cx, fx, flat), lerp(cy, fy, flat), x)))
        rings.append(ring)
    for i in range(nx):
        x0, x1 = params[i][0] + off, params[i + 1][0] + off
        v0 = clamp((x0 - bd['x0']) / (bd['x1'] - bd['x0']))
        v1 = clamp((x1 - bd['x0']) / (bd['x1'] - bd['x0']))
        for k in range(nr):
            k1 = (k + 1) % nr
            u0, u1 = k / nr, (k + 1) / nr
            mb.f((rings[i][k], rings[i][k1], rings[i + 1][k1], rings[i + 1][k]), mt.label, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)])
    body = mb.obj(50)
    capc = o.get('cap', '#F2F2EE')
    capm = M('plastic_cap_%s' % capc.lstrip('#'), capc, rough=0.35, paint=0.02)
    shoulder = lathe('shoulder', [(R * 0.32, -0.002), (R * 0.4, 0.0), (R * 0.8, xs * 0.6), (R, xs)], mt.plain, nr)
    cap = lathe('cap', [(0, -0.002 - capL), (R * 0.78, -0.002 - capL), (R * 0.82, -0.0035 - capL * 0.85), (R * 0.82, -0.002), (R * 0.4, -0.0015), (0, -0.0015)], capm, 32,
                rmod=lambda a, z, j: 1 + 0.04 * max(0.0, math.cos(a * 16)) if j == 2 else 1.0)
    obs = [body, shoulder, cap]
    # lay it down along x, front up: built along z (cap at -z) with its front at -y
    xf(obs, rot=(0, 90, 0))           # z -> x
    xf(obs, rot=(-90, 0, 0))          # -y -> +z
    xf(obs, loc=(off - Lt / 2, 0, 0))
    for ob in obs:                       # it rests flattened a little on the worktop
        for v in ob.data.vertices:
            if v.co.z < -R * 0.75:
                v.co.z = -R * 0.75 - (-R * 0.75 - v.co.z) * 0.5
    lo = min(v.co.z for ob in obs for v in ob.data.vertices)
    xf(obs, loc=(0, 0, -lo))
    return obs


def build_sleeve(g, o, mt, dims, lay):
    W, D, H = dims
    c = _c()
    square = o.get('square', 'wonton' in g['id'] or 'square' in g['p'])
    sheet = M('food_%s' % g['id'], o.get('colour', g['raw']), rough=0.7, paint=0.08, scale=60)
    edge = M('food_%s_edge' % g['id'], darker(o.get('colour', g['raw']), 0.08), rough=0.8, paint=0.05)
    obs = []
    hs = H * 0.92
    if not square:
        R = W / 2 - 0.0015
        prof = [(0, 0.0)]
        n = 9
        for k in range(n + 1):
            z = 0.0008 + (hs - 0.0016) * k / n
            prof.append((R * (0.985 + 0.015 * (k % 2)), z))
        prof += [(R * 0.7, hs + 0.0006), (0, hs + 0.0008)]
        stack = lathe('stack', prof, [edge] * (len(prof) - 3) + [sheet, sheet], 32, rmod=lambda a, z, j: 1 + 0.008 * math.sin(a * 5 + j))
        obs.append(stack)
        film = lathe('film', [(0, -0.0003), (R + 0.0008, -0.0003), (R + 0.0012, 0.001), (R + 0.0012, hs - 0.001), (R + 0.0006, hs + 0.0012), (R * 0.5, hs + 0.0014),
                              (0, hs + 0.0015)], mt.glass, 32)
        obs.append(film)
    else:
        A = W / 2 - 0.0015
        rows = []
        n = 9
        rows.append(dict(z=0.0, a=A * 0.97, b=A * 0.97, rc=0.002))
        for k in range(n + 1):
            z = 0.0008 + (hs - 0.0016) * k / n
            rows.append(dict(z=z, a=A * (0.985 + 0.015 * (k % 2)), b=A * (0.985 + 0.015 * ((k + 1) % 2)), rc=0.002))
        rows.append(dict(z=hs + 0.0006, a=A * 0.97, b=A * 0.97, rc=0.002))
        for k, rw in enumerate(rows):
            rw['v'] = k / (len(rows) - 1)
        sect = lambda rw, s: (lambda f, q: (*_rr(f, q, rw['a'], rw['b'], rw['rc']), rw['z']))(*_strip4_face(s, 1, 1)[:2])
        ss = [k / 32 for k in range(32)]
        obs.append(_rows_mesh('stack', rows, ss, sect, lambda s, v: edge if 0.03 < v < 0.97 else sheet, cap0=sheet, cap1=sheet))
        frows = [dict(z=-0.0003, a=A + 0.0008, b=A + 0.0008, rc=0.003, v=0), dict(z=0.001, a=A + 0.0012, b=A + 0.0012, rc=0.003, v=0.1),
                 dict(z=hs - 0.001, a=A + 0.0012, b=A + 0.0012, rc=0.003, v=0.9), dict(z=hs + 0.0014, a=A + 0.0006, b=A + 0.0006, rc=0.003, v=1)]
        obs.append(_rows_mesh('film', frows, ss, sect, lambda s, v: mt.glass, cap0=mt.glass, cap1=mt.glass))
    # the sticker on top
    sw = min(W * 0.72, 0.085)
    sh = sw / 2
    mb = MB('sticker')
    zt = hs + 0.0018
    V = [[mb.v((lerp(-sw / 2, sw / 2, i / 4), lerp(-sh / 2, sh / 2, j / 2), zt)) for j in range(3)] for i in range(5)]
    for i in range(4):
        for j in range(2):
            mb.f((V[i][j], V[i + 1][j], V[i + 1][j + 1], V[i][j + 1]), mt.label, [(i / 4, j / 2), ((i + 1) / 4, j / 2), ((i + 1) / 4, (j + 1) / 2), (i / 4, (j + 1) / 2)])
    obs.append(mb.obj(60))
    return obs


# ================================================================================================ trays and vacuum packs (film over the contents)

class HF:
    """The height of what lies in a pack, from simple shapes: capsules along paths, boxes, ellipsoids."""

    def __init__(self):
        self.caps, self.boxes, self.ells = [], [], []

    def path(self, pts, r):
        for a, b in zip(pts[:-1], pts[1:]):
            self.caps.append((Vector(a), Vector(b), r))

    def box(self, lo, hi, r=0.003):
        self.boxes.append((Vector(lo), Vector(hi), r))

    def ell(self, c, s):
        self.ells.append((Vector(c), Vector(s)))

    def h(self, x, y):
        best = 0.0
        p = Vector((x, y))
        for a, b, r in self.caps:
            ab = (b - a).xy
            L2 = ab.length_squared
            t = clamp((p - a.xy).dot(ab) / L2) if L2 > 1e-12 else 0.0
            q = a.xy + ab * t
            dd = (p - q).length
            if dd < r:
                z = lerp(a.z, b.z, t) + math.sqrt(r * r - dd * dd)
                best = max(best, z)
        for lo, hi, r in self.boxes:
            dx = max(lo.x - x, 0, x - hi.x)
            dy = max(lo.y - y, 0, y - hi.y)
            dd = math.hypot(dx, dy)
            if dd < r:
                best = max(best, hi.z - r + math.sqrt(r * r - dd * dd))
            elif dx == 0 and dy == 0:
                best = max(best, hi.z)
        for c, s in self.ells:
            q = ((x - c.x) / s.x) ** 2 + ((y - c.y) / s.y) ** 2
            if q < 1:
                best = max(best, c.z + s.z * math.sqrt(1 - q))
        return best


def _film(name, X, Y, base_z, hf, gap, mat, nx=34, ny=24, blur=2, edge=0.0, sticker=None, mt=None, crimp=0.0):
    """A film stretched over the pack: at base_z round the edge, lifted over what is under it (and smoothed, as
    stretched film bridges the hollows). Returns (film object, height function)."""
    xs = [lerp(-X, X, i / nx) for i in range(nx + 1)]
    ys = [lerp(-Y, Y, j / ny) for j in range(ny + 1)]
    Z = [[0.0] * (ny + 1) for _ in range(nx + 1)]
    for i, x in enumerate(xs):
        for j, y in enumerate(ys):
            hh = hf.h(x, y)
            Z[i][j] = max(base_z, hh + gap) if hh > 0 else base_z
    for _ in range(blur):
        Z2 = [row[:] for row in Z]
        for i in range(1, nx):
            for j in range(1, ny):
                Z2[i][j] = max(Z[i][j] * 0.4 + 0.15 * (Z[i - 1][j] + Z[i + 1][j] + Z[i][j - 1] + Z[i][j + 1]), base_z)
        Z = Z2
    for i in range(nx + 1):               # the sealed edge
        for j in range(ny + 1):
            if i in (0, nx) or j in (0, ny):
                Z[i][j] = base_z
            elif crimp and (min(i, nx - i) <= 1 or min(j, ny - j) <= 1):
                Z[i][j] = base_z + crimp * ((i + j) % 2)
    mb = MB(name)
    V = [[mb.v((xs[i], ys[j], Z[i][j])) for j in range(ny + 1)] for i in range(nx + 1)]
    for i in range(nx):
        for j in range(ny):
            mb.f((V[i][j], V[i + 1][j], V[i + 1][j + 1], V[i][j + 1]), mat)
    ob = mb.obj(50)

    def zf(x, y):
        fi = clamp((x + X) / (2 * X)) * nx
        fj = clamp((y + Y) / (2 * Y)) * ny
        i, j = min(int(fi), nx - 1), min(int(fj), ny - 1)
        a, b = fi - i, fj - j
        return (Z[i][j] * (1 - a) * (1 - b) + Z[i + 1][j] * a * (1 - b) + Z[i][j + 1] * (1 - a) * b + Z[i + 1][j + 1] * a * b)
    return ob, zf


def _sticker_on(name, zf, cx, cy, sw, sh, mat, lift=0.0004, nx=8, ny=4):
    mb = MB(name)
    V = []
    for i in range(nx + 1):
        row = []
        for j in range(ny + 1):
            x, y = cx + lerp(-sw / 2, sw / 2, i / nx), cy + lerp(-sh / 2, sh / 2, j / ny)
            row.append(mb.v((x, y, zf(x, y) + lift)))
        V.append(row)
    for i in range(nx):
        for j in range(ny):
            mb.f((V[i][j], V[i + 1][j], V[i + 1][j + 1], V[i][j + 1]), mat,
                 [(i / nx, j / ny), ((i + 1) / nx, j / ny), ((i + 1) / nx, (j + 1) / ny), (i / nx, (j + 1) / ny)])
    return mb.obj(60)


def _tray_body(name, A, B, depth, mat, rc=0.008, flange=0.006, ribs=True):
    """A pressed plastic tray: rounded-rectangle walls flaring up to a flat flange with a little lip."""
    prof = [(A * 0.86, B * 0.84, 0.0), (A * 0.88, B * 0.86, 0.0015), (A * 0.97, B * 0.97, depth * 0.92), (A, B, depth), (A + flange, B + flange, depth),
            (A + flange + 0.001, B + flange + 0.001, depth - 0.002), (A + flange - 0.0004, B + flange - 0.0004, depth - 0.0024),
            (A + flange - 0.0012, B + flange - 0.0012, depth - 0.0008), (A - 0.0012, B - 0.0012, depth - 0.0008),
            (A * 0.97 - 0.0012, B * 0.97 - 0.0012, depth * 0.92 - 0.0008), (A * 0.88 - 0.0012, B * 0.86 - 0.0012, 0.0023), (A * 0.86 - 0.0012, B * 0.84 - 0.0012, 0.0008)]
    rows = [dict(a=a, b=b, z=z, rc=min(rc, a * 0.5, b * 0.5), v=k / (len(prof) - 1)) for k, (a, b, z) in enumerate(prof)]
    sect = lambda rw, s: (lambda f, q: (*_rr(f, q, rw['a'], rw['b'], rw['rc']), rw['z']))(*_strip4_face(s, 1, 1)[:2])
    ss = []
    for k in range(4):
        ss += [k / 4 + 0.25 * t for t in (0.0, 0.04, 0.12, 0.3, 0.5, 0.7, 0.88, 0.96)]
    return _rows_mesh(name, rows, ss, sect, lambda s, v: mat, cap0=mat, cap1=mat, smooth=40)


def build_tray(g, o, mt, dims, lay):
    W, D, H = dims
    c = _c()
    kind = o.get('contents') or _default_contents(g)
    tc = o.get('tray', 'clear')
    traym = mt.glass if tc == 'clear' else M('plastic_tray_%s' % tc.lstrip('#'), tc, rough=0.4, paint=0.03)
    fl = 0.006
    A, B = W / 2 - fl, D / 2 - fl
    depth = o.get('depth', min(H * 0.62, 0.035) if kind != 'tofu' else H * 0.9)
    obs = [_tray_body('tray', A, B, depth, traym)]
    hf = HF()
    rng = random.Random(o.get('seed', 11))
    m, m2 = mt.raw, mt.raw2
    fz = 0.0024                            # the tray's floor
    ia, ib = A * 0.84, B * 0.82
    if kind in ('noodles', 'shanghai'):
        thick = 0.0016 if kind == 'noodles' else 0.0024
        mound = tk.blob('mound', (0, 0, fz), (ia * 0.95, ib * 0.92, H * 0.55), mt.fill, c, segs=18, rings=10)
        for v in mound.data.vertices:
            v.co.z = max(fz, v.co.z)
        obs.append(mound)
        hf.ell((0, 0, fz), (ia * 0.95, ib * 0.92, H * 0.55))
        ns = 13 if kind == 'noodles' else 10
        for k in range(ns):
            pts = []
            y0 = lerp(-ib * 0.8, ib * 0.8, k / (ns - 1))
            for i in range(22):
                t = i / 21
                x = lerp(-ia * 0.95, ia * 0.95, t)
                y = y0 + 0.012 * math.sin(t * 9 + k * 1.3) + 0.004 * math.sin(t * 23 + k)
                q = (x / (ia * 0.95)) ** 2 + (y / (ib * 0.92)) ** 2
                z = fz + H * 0.55 * math.sqrt(max(0.0, 1 - q)) + thick * (1 + 0.6 * math.sin(t * 13 + k))
                pts.append((x, y, max(fz + thick, z)))
            obs.append(tk.tube_path('noodle', pts, thick, m, c, segs=4 if kind == 'noodles' else 5))
            hf.path(pts, thick)
    elif kind == 'ramen':
        for k, x in enumerate((-ia * 0.48, ia * 0.48)):
            R = min(ia * 0.5, ib * 0.9)
            p = Vector((x, 0, fz))
            obs += _nest(c, p, R, H * 0.62, rng, m, strands=4, npts=30)
            hf.ell((x, 0, fz), (R, R, H * 0.62))
    elif kind == 'hofun':
        for k in range(3):
            y = lerp(-ib * 0.55, ib * 0.55, k / 2)
            obs.append(_folded_sheet(c, ia * 0.92, ib * 0.42, 0.0045, (0, y, fz + 0.0005 + k * 0.004), m, rng))
            hf.box((-ia * 0.92, y - ib * 0.42, fz), (ia * 0.92, y + ib * 0.42, fz + 0.012 + k * 0.004), 0.004)
    elif kind == 'tofu':
        tw, td, th = ia * 1.7, ib * 1.7, depth * 0.82
        blk = tk.soft('tofu', -tw / 2, -td / 2, fz, tw / 2, td / 2, fz + th, m, c, r=0.004, cuts=4)
        obs.append(blk)
        water = tk.box('water', -A * 0.96, -B * 0.96, fz, A * 0.96, B * 0.96, depth * 0.7, mt.glass, c)
        obs.append(water)
        hf.box((-tw / 2, -td / 2, fz), (tw / 2, td / 2, fz + th), 0.004)
    elif kind == 'green_beans':
        for k in range(30):
            y = rng.uniform(-ib * 0.85, ib * 0.85)
            z = fz + 0.0035 + (k // 10) * 0.005
            x0 = rng.uniform(-ia * 0.95, -ia * 0.6)
            x1 = rng.uniform(ia * 0.6, ia * 0.95)
            pts = [(lerp(x0, x1, t), y + 0.004 * math.sin(t * 5 + k) + rng.uniform(-0.002, 0.002), z + 0.002 * math.sin(t * 3 + k)) for t in [i / 6 for i in range(7)]]
            r = [0.0018, 0.0034, 0.0036, 0.0036, 0.0035, 0.0032, 0.0012]
            obs.append(tk.tube_path('bean', pts, r, m, c, segs=5))
            obs.append(tk.tube_path('tip', [pts[-1], (pts[-1][0] + 0.004, pts[-1][1] + 0.001, pts[-1][2])], [0.0012, 0.0004], m2, c, segs=4))
            hf.path(pts, 0.0036)
    else:
        for k in range(18):
            p = Vector((rng.uniform(-ia * 0.8, ia * 0.8), rng.uniform(-ib * 0.8, ib * 0.8), fz + 0.006))
            obs += _item('pieces', c, p, rng, (m, m2), s=1.4)
            hf.ell(p, (0.011, 0.009, 0.007))
    film, zf = _film('film', A + fl, B + fl, depth + 0.0002, hf, 0.0012, mt.glass, nx=30, ny=22)
    obs.append(film)
    sw = min(W * 0.62, 0.11)
    sh = sw / 2
    obs.append(_sticker_on('sticker', zf, W * 0.08, -D * 0.12, sw, sh, mt.label))
    return obs


def _folded_sheet(c, a, b, t, loc, m, rng):
    """A sheet of fresh flat rice noodle, folded over on itself."""
    mb = MB('sheet')
    nx, ny = 10, 5
    V = {}
    for s in (0, 1):
        for i in range(nx + 1):
            for j in range(ny + 1):
                x = lerp(-a, a, i / nx)
                y = lerp(-b, b, j / ny)
                z = (t if s else 0.0) + 0.004 * math.sin(i / nx * math.pi) * math.cos(j / ny * math.pi * 0.5) + 0.0012 * noise.noise(Vector((x * 80, y * 80, s)))
                V[(s, i, j)] = mb.v((x + loc[0], y + loc[1], z + loc[2]))
    for i in range(nx):
        for j in range(ny):
            mb.f((V[(1, i, j)], V[(1, i + 1, j)], V[(1, i + 1, j + 1)], V[(1, i, j + 1)]), m)
            mb.f((V[(0, i, j + 1)], V[(0, i + 1, j + 1)], V[(0, i + 1, j)], V[(0, i, j)]), m)
    for i in range(nx):
        for j in (0, ny):
            q = (V[(0, i, j)], V[(0, i + 1, j)], V[(1, i + 1, j)], V[(1, i, j)])
            mb.f(q if j == 0 else q[::-1], m)
    for j in range(ny):
        for i in (0, nx):
            q = (V[(0, i, j)], V[(1, i, j)], V[(1, i, j + 1)], V[(0, i, j + 1)])
            mb.f(q if i == 0 else q[::-1], m)
    return mb.obj(50)


def build_vacuum(g, o, mt, dims, lay):
    W, D, H = dims
    c = _c()
    kind = o.get('contents') or _default_contents(g)
    rng = random.Random(o.get('seed', 13))
    m, m2 = mt.raw, mt.raw2
    fl = 0.01
    A, B = W / 2 - fl, D / 2 - fl
    hf = HF()
    obs = []
    z0 = 0.0008
    if kind == 'udon':
        # thick noodles lying side by side on a bed of more of them
        r = min(0.0042, H * 0.22)
        n = int(2 * B / (r * 2.05))
        bed = tk.soft('bed', -A + 0.002, -B + 0.001, z0, A - 0.002, B - 0.001, z0 + r * 1.6, mt.fill, c, r=r * 0.7, cuts=2)
        obs.append(bed)
        hf.box((-A + 0.002, -B + 0.001, z0), (A - 0.002, B - 0.001, z0 + r * 1.6), r * 0.7)
        for k in range(n):
            y = lerp(-B + r, B - r, k / max(1, n - 1))
            z = z0 + r * 1.6 + r * 0.8
            pts = []
            for i in range(8):
                t = i / 7
                x = lerp(-A + 0.004, A - 0.004, t)
                pts.append((x, y + 0.0022 * math.sin(t * 6 + k * 1.1), z + 0.001 * math.sin(t * 5 + k)))
            obs.append(tk.tube_path('udon', pts, r, m, c, segs=6))
            hf.path(pts, r)
    elif kind == 'brick':
        top = H - 0.002
        b = tk.box('brick', -A, -B, z0, A, B, top, mt.fill, c, bevel=0.004, segs=2)
        obs.append(b)
        hf.box((-A, -B, z0), (A, B, top), 0.004)
    elif kind in ('sticks', 'cylinder', 'ring', 'chunks', 'balls'):
        if kind == 'sticks':
            n = 4
            for k in range(n):
                y = lerp(-B * 0.75, B * 0.75, k / (n - 1))
                ob = tk.box('stick', -A * 0.95, y - B * 0.17, z0, A * 0.95, y + B * 0.17, H * 0.8, m, c, bevel=0.003, segs=2)
                obs.append(ob)
                hf.box((-A * 0.95, y - B * 0.17, z0), (A * 0.95, y + B * 0.17, H * 0.8), 0.003)
        elif kind == 'cylinder':
            r = min(B, H * 0.5)
            ob = tk.cyl('sausage', 0, 0, -A, A, r, material=m, coll=c, segs=28)
            xf(ob, rot=(0, 90, 0), loc=(0, 0, z0 + r))
            obs.append(ob)
            hf.path([(-A, 0, z0), (A, 0, z0)], r)
        elif kind == 'ring':
            r = min(H * 0.45, 0.014)
            Rr = min(A, B) - r
            pts = [(Rr * math.cos(TAU * k / 24), Rr * math.sin(TAU * k / 24) * (B / A), z0 + r) for k in range(25)]
            obs.append(tk.tube_path('ring', pts, r, m, c, segs=10))
            hf.path(pts, r)
        else:
            for k in range(9 if kind == 'chunks' else 14):
                p = Vector((rng.uniform(-A * 0.8, A * 0.8), rng.uniform(-B * 0.8, B * 0.8), z0 + H * 0.3))
                s = (rng.uniform(0.012, 0.018), rng.uniform(0.01, 0.014), H * 0.32) if kind == 'chunks' else (0.011, 0.011, 0.01)
                obs.append(tk.blob('piece', p, s, m, c, rz=rng.uniform(0, 180), segs=9, rings=6))
                hf.ell(p, s)
    else:
        for k in range(10):
            p = Vector((rng.uniform(-A * 0.8, A * 0.8), rng.uniform(-B * 0.8, B * 0.8), z0 + 0.006))
            obs += _item('pieces', c, p, rng, (m, m2), s=1.3)
            hf.ell(p, (0.01, 0.008, 0.006))
    clear = o.get('clear', kind not in ('brick',))
    fm = mt.glass if clear else mt.label
    bottom = tk.box('back_film', -A - fl, -B - fl, 0.0, A + fl, B + fl, 0.0003, mt.glass if clear else mt.plain, c)
    obs.append(bottom)
    film, zf = _film('film', A + fl, B + fl, 0.0006, hf, 0.0004, fm, nx=24, ny=16, blur=1, crimp=0.0003)
    if not clear:
        paint(film, lambda cn, n: (mt.label, lambda co: (0.5 + co.x / (2 * (A + fl)), 0.5 + co.y / (2 * (B + fl)))))
    obs.append(film)
    if clear:
        sw = min(W * 0.55, 0.1)
        obs.append(_sticker_on('sticker', zf, -W * 0.12, D * 0.05, sw, sw / 2, mt.label, lift=0.0005))
    return obs


# ================================================================================================ the entry point

class Mats:
    def __init__(self, g, o):
        L = g['label'] or dict(bg='#F2F2EE', ink='#333333')
        gid = g['id']
        self.label = label_mat(g)
        self.plain = M('plastic_%s_plain' % gid, L['bg'], rough=0.45, paint=0.02)
        self.glass = glass_mat()
        col = o.get('colour', g['raw'])
        ck = g.get('cooked')
        col2 = o.get('colour2', ck if (ck and ck != col) else darker(col, 0.25))
        self.raw = M('food_%s' % gid, col, rough=0.6, paint=0.08, scale=40)
        self.raw2 = M('food_%s_2' % gid, col2, rough=0.55, paint=0.06, scale=40)
        self.fill = M('food_%s_fill' % gid, darker(col, 0.12), rough=0.8, paint=0.12, scale=60)
        self.card = M('paper_card_white', '#F2EFE6', rough=0.85, paint=0.03)


BUILD = {'bag_block': build_bag_block, 'bag_crimp': build_bag_crimp, 'pouch': build_pouch, 'packet': build_packet, 'box': build_box,
         'brick': build_brick, 'wrapper': build_wrapper, 'carton': build_carton, 'tin': build_tin, 'tin_flat': build_tin_flat, 'can': build_can,
         'jar': build_jar, 'bottle': build_bottle, 'bottle_oil': build_bottle_oil, 'bottle_pet': build_bottle_pet, 'shaker': build_shaker,
         'tub': build_tub, 'pudding': build_pudding, 'tube': build_tube, 'sleeve': build_sleeve, 'tray': build_tray, 'vacuum': build_vacuum}


def make(tk_, item_id, **options):
    """Build the good item_id ('food_<id>' or '<id>') by its pack kind. See the module docstring for options."""
    g = LB.good(item_id)
    pack = options.pop('pack', g['pack'])
    if pack not in BUILD:
        raise SystemExit('packkit: no builder for pack %r (%s)' % (pack, g['id']))
    gg = dict(g, pack=pack)
    dims = LB.pack_dims(gg, options.get('w'), options.get('d'), options.get('h'))
    lay = LB.layout(gg, dims)
    mt = Mats(g, options)
    obs = BUILD[pack](gg, options, mt, dims, lay)
    n = tris()
    print('[pack] %s: %s %s, %.3f x %.3f x %.3f m, %d triangles before finishing' % (g['id'], pack, lay['kind'], dims[0], dims[1], dims[2], n))
    try:
        if n > K.item()['faces']:
            print('[pack] WARNING %s is over its budget of %d triangles: finish() will decimate it (pass budget= or fewer contents)' % (g['id'], K.item()['faces']))
    except Exception:
        pass
    return obs
