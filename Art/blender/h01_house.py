"""Turns the flat into the four-storey house described in house_plan.json.

1. Removes the flat's walls, floors, ceilings, windows and archways (its furniture stays).
2. Moves every piece of furniture into its room in the house. Things that belong together (a sofa with its cushions,
   a table with what is on it, a mirror above its cabinet) move as one; things against a wall stay against the
   matching wall; free-standing things keep their place in the room in proportion to its new size.
3. Builds the storeys: rooms, doors, archways, windows, the staircase from the basement to the attic, the attic
   under its pitched roof, the roof terrace, the outside walls and the garden.
4. Writes house.json (rooms, windows, stairs, spawn point) for Unity and saves the result as house.blend.

Run:  blender -b apartment.blend -P h01_house.py           (apartment.blend itself is left unchanged)
"""
import bpy, bmesh, json, math, os, sys
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.append(HERE)
import tk

M = tk.mat
T = tk.T
PLAN = json.load(open(os.path.join(HERE, 'house_plan.json')))
FW, FH = PLAN['footprint']
STOREYS = {s['id']: s for s in PLAN['storeys']}
LOG = []


def log(*a):
    s = ' '.join(str(x) for x in a)
    LOG.append(s)
    print('[house]', s, flush=True)


sc = bpy.data.scenes['Together_Apartment']
if bpy.context.window:
    bpy.context.window.scene = sc

# ------------------------------------------------------------------ materials
WP = dict(paint=0.018, scale=1.2)
MAT = {
    'wall_cream': M('wall_cream', '#EEE0C9', **WP), 'wall_blush': M('wall_blush', '#FED8DA', **WP),
    'wall_kitchen': M('wall_kitchen', '#F2EBDA', **WP), 'wall_bath': M('wall_bath', '#DCEBE6', **WP),
    'wall_hall': M('wall_hall', '#F0DCC8', **WP), 'wall_locked': M('wall_locked', '#8A7F86', **WP),
    'wall_mint': M('wall_mint', '#DDECDD', **WP), 'wall_lilac': M('wall_lilac', '#E8DEF2', **WP),
    'wall_butter': M('wall_butter', '#F6EBC9', **WP), 'wall_sky': M('wall_sky', '#DAE9F4', **WP),
    'wall_basement': M('wall_basement', '#DED5CB', **WP), 'wall_laundry': M('wall_laundry', '#E2EFF0', **WP),
    'wall_cinema': M('wall_cinema', '#4A3B5E', **WP), 'wall_attic': M('wall_attic', '#F3E7DA', **WP),
    'floor_honey': M('floor_honey', '#D9AA74', scale=1.5), 'floor_redwood': M('floor_redwood', '#A47460', scale=1.5),
    'floor_kitchen': M('floor_kitchen', '#F1D5B2'), 'floor_bath': M('floor_bath', '#BFD8D2'),
    'floor_basement': M('floor_basement', '#BDB2A7', scale=1.5), 'floor_carpet': M('floor_carpet', '#6E5C80', paint=0.06, scale=3),
    'floor_attic': M('floor_attic', '#C99B6E', scale=1.5),
    'ceiling': M('ceiling', '#F9F4ED', paint=0.02), 'ceiling_pink': M('ceiling_pink', '#F4EBE7', paint=0.02),
    'ceiling_dark': M('ceiling_dark', '#3A3046', paint=0.03), 'ceiling_attic': M('ceiling_attic', '#E9D2B4', paint=0.04, scale=2),
}
wood_trim = M('trim_wood', '#DEAC79')
white_trim = M('trim_white', '#F6F0E8')
white = M('paint_white', '#F6F0E8', paint=0.03)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
glass = M('glass_window', '#DDEFF5', rough=0.1, paint=0, emit='#FFF1DC', emit_strength=1.2)
sill_wood = M('wood_honey', '#D9AA74')
caramel = M('wood_caramel', '#B9824F')
stair_wood = M('wood_stair', '#D49A64', paint=0.05, scale=2)
stair_body = M('paint_stair', '#F3E9DE', paint=0.03)
collider = M('collider_only', '#FF00FF', paint=0)
facade = M('facade_render', '#F1DCC6', paint=0.04, scale=0.8)
plinth = M('facade_plinth', '#B79F95', paint=0.05, scale=1.5)
stone = M('facade_stone', '#E9E0D6', paint=0.03)
roof_tiles = M('roof_tiles', '#9E5D63', paint=0.06, scale=1.2)
fascia = M('roof_fascia', '#F4EEE6', paint=0.02)
lawn = M('ground_lawn', '#9FC17C', paint=0.08, scale=0.15)
paving = M('ground_paving', '#D8C6AE', paint=0.05, scale=1)
hedge = M('plant_hedge', '#6E9A5A', paint=0.1, scale=0.6)
deck = M('wood_deck', '#C99A72', paint=0.06, scale=2)
DOORMAT = {'door_cream': M('door_cream', '#F3E3CC', paint=0.03), 'door_blush': M('door_blush', '#F6D6D4', paint=0.03),
           'door_front': M('door_front', '#B9795A', paint=0.05, scale=2), 'door_plum': M('door_plum', '#6E4B6E', paint=0.05, scale=2)}


def mat(name):
    return MAT.get(name) or bpy.data.materials.get(name) or M(name, '#EEDDCC')


# ------------------------------------------------------------------ geometry helpers

def prism_x(name, pts, x0, x1, material, coll):
    """A polygon in the (y, z) plane, extruded from x0 to x1."""
    bm = bmesh.new()
    a = [bm.verts.new((x0, y, z)) for y, z in pts]
    b = [bm.verts.new((x1, y, z)) for y, z in pts]
    caps = [bm.faces.new(list(reversed(a))), bm.faces.new(b)]
    n = len(pts)
    for i in range(n):
        bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bmesh.ops.triangulate(bm, faces=caps)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    me.materials.append(material)
    return ob


def framed_box(name, frame, u0, u1, v0, v1, t0, t1, material, coll, bevel=0.0):
    """A box in a tilted frame (origin, x axis, u axis, normal), for things lying in the roof slope."""
    o, ex, eu, en = frame
    ob = tk.box(name, u0, v0, t0, u1, v1, t1, material, coll, bevel=bevel, segs=2)
    for v in ob.data.vertices:
        c = v.co.copy()
        v.co = o + ex * c.x + eu * c.y + en * c.z
    ob.data.update()
    return ob


def merge_iv(ivs):
    out = []
    for a, b in sorted(ivs):
        if out and a <= out[-1][1] + 1e-6:
            out[-1][1] = max(out[-1][1], b)
        else:
            out.append([a, b])
    return out


def solid_parts(length, zlo, zhi, openings):
    """Splits a wall of this length and height around its openings (a, b, zb, zt). Yields (a, b, z0, z1) solid boxes."""
    cuts = sorted(set([0.0, length] + [min(max(o[0], 0), length) for o in openings] + [min(max(o[1], 0), length) for o in openings]))
    for c0, c1 in zip(cuts, cuts[1:]):
        if c1 - c0 < 1e-4:
            continue
        holes = merge_iv([(max(o[2], zlo), min(o[3], zhi)) for o in openings if o[0] <= c0 + 1e-6 and o[1] >= c1 - 1e-6 and o[3] > zlo and o[2] < zhi])
        z = zlo
        for hb, ht in holes:
            if hb > z + 1e-4:
                yield (c0, c1, z, hb)
            z = max(z, ht)
        if zhi > z + 1e-4:
            yield (c0, c1, z, zhi)


def side_box(side, rect, a, b, z0, z1, depth0, depth1):
    """Coordinates of a box on a room's side: along a..b (from the west / south end), depth0..depth1 inward from the edge."""
    x0, y0, x1, y1 = rect
    if side == 'S':
        return (x0 + a, y0 + depth0, z0, x0 + b, y0 + depth1, z1)
    if side == 'N':
        return (x0 + a, y1 - depth1, z0, x0 + b, y1 - depth0, z1)
    if side == 'W':
        return (x0 + depth0, y0 + a, z0, x0 + depth1, y0 + b, z1)
    return (x1 - depth1, y0 + a, z0, x1 - depth0, y0 + b, z1)


def side_len(side, rect):
    x0, y0, x1, y1 = rect
    return (x1 - x0) if side in 'NS' else (y1 - y0)


def wall(name, side, rect, zlo, zhi, openings, material, coll, skirt=None, crown=None):
    """One side's wall panel, with its openings cut out, plus skirting and cornice where the wall reaches floor or ceiling."""
    parts = []
    for a, b, z0, z1 in solid_parts(side_len(side, rect), zlo, zhi, openings):
        parts.append(tk.box('w', *side_box(side, rect, a, b, z0, z1, 0, T), material, coll))
        if skirt and z0 <= zlo + 1e-4 and z1 >= zlo + 0.11:
            parts.append(tk.box('sk', *side_box(side, rect, a, b, zlo, zlo + 0.11, T, T + 0.02), skirt, coll, bevel=0.006, segs=2))
        if crown and z1 >= zhi - 1e-4 and z0 <= zhi - 0.07:
            parts.append(tk.box('cr', *side_box(side, rect, a, b, zhi - 0.07, zhi, T, T + 0.03), crown, coll, bevel=0.006, segs=2))
    return tk.join(parts, name) if parts else None


def shift(obs, dz):
    for o in obs:
        if o:
            o.location.z += dz


def new_objects(before):
    return [o for o in bpy.data.objects if o.name not in before]


# ------------------------------------------------------------------ 1. clear the flat's shell

DROP = ['Arch_Hall', 'Arch_Kitchen', 'Hatch_Casing', 'Kitchen_CurtainRods', 'Kitchen_Window_S', 'Kitchen_Window_S_Glass',
        'Kitchen_Window_W', 'Kitchen_Window_W_Glass', 'Bedroom_BayWindow', 'Bedroom_BayWindow_Glass', 'Bedroom_CurtainRod_E',
        'Bedroom_Window_E', 'Bedroom_Window_E_Glass', 'Skylight_Frame', 'Skylight_Glass', 'Bath_Window', 'Bath_Window_Glass',
        'Kitchen_Curtain_S1', 'Kitchen_Curtain_S2', 'Kitchen_Curtain_W1', 'Kitchen_Curtain_W2', 'Bedroom_Curtain_E1',
        'Bedroom_Curtain_E2', 'Curtain_Rings_Rest', 'Cube']
for cname in ('Shell', 'House'):
    tk.clear(cname)
for n in DROP:
    o = bpy.data.objects.get(n)
    if o:
        bpy.data.objects.remove(o, do_unlink=True)
for c in list(bpy.data.collections):
    if c.name in ('Collection',) and not c.objects and not c.children:
        bpy.data.collections.remove(c)
log('removed the flat\'s shell and', len(DROP), 'window, curtain and archway pieces')

# ------------------------------------------------------------------ 2. where everything goes

OLD = {'K': ((0, 0, 6, 4.5), 3.0), 'L': ((0, 4.5, 8, 10.5), 3.0), 'H': ((6, 0, 8, 4.5), 2.8),
       'Ba': ((8, 1.5, 13, 4.5), 2.6), 'Lo': ((8, 0, 13, 1.5), 2.6), 'Be': ((8, 4.5, 13, 10.5), 3.6)}
NEW = {'K': ((0, 0, 10, 10.5), 'G'), 'L': ((16, 0, 26, 21), 'G'), 'H': ((10, 0, 16, 8), 'G'),
       'Ba': ((16, 7, 26, 13), 'U'), 'Lo': ((16, 8, 26, 21), 'B'), 'Be': ((16, 13, 26, 21), 'U')}

RIGID = [  # (names, offset): doors and assemblies placed exactly where the plan's openings are
    (['Door_Front_Frame', 'Door_Front_Leaf'], (6, 0, 0)),
    (['Balcony_DoorFrame', 'Balcony_DoorLeaf_1', 'Balcony_DoorLeaf_2', 'Curtain_Rod', 'Curtain_L', 'Curtain_R', 'Curtain_Rings'], (18, 10.5, 0)),
    (['Door_Bedroom_Frame', 'Door_Bedroom_Leaf'], (8, 8.5, 3.3)),
    (['Door_Bathroom_Frame', 'Door_Bathroom_Leaf'], (8, 7.0, 3.3)),
    (['Door_Locked_Frame', 'Door_Locked_Leaf', 'Door_Locked_Charm'], (8, 10.18, -3.3)),
    (['Doormat', 'Sneaker_L', 'Sneaker_R', 'Flat_L', 'Flat_R', 'Eerie_Shoe_1', 'Eerie_Shoe_2'], (6, 0, 0)),     # in front of the front door
    (['CoatRail', 'Jacket_Coat', 'Jacket_Coat_Buttons', 'Jacket_Denim', 'Jacket_Denim_Buttons', 'Jacket_Fleece', 'Jacket_Fleece_Buttons',
      'Jacket_Hoodie', 'Jacket_Hoodie_Strings', 'Jacket_Rain', 'Jacket_Rain_Zip', 'Bag.001', 'Bag_Straps', 'Scarf.001',
      'UmbrellaStand', 'Umbrella', 'Umbrella_2'], (4, 1.0, 0)),                                                   # coat wall of the entrance hall
    (['WashingMachine', 'Laundry_1', 'Laundry_2', 'LaundryBasket_1', 'LaundryBasket_1_Trim', 'LaundryBasket_2',
      'LaundryBasket_2_Trim', 'LaundryRack', 'Laundry_Hung_1', 'Laundry_Hung_2', 'Laundry_Hung_3', 'Laundry_Hung_4'], (13.13, 3.52, -3.3)),
]
GROUPS = [  # sets moved together by a rule of their own
    dict(names=['Counter_Hatch', 'BarCounter', 'BarStool_1', 'BarStool_2', 'BarStool_3', 'Kitchen_Pendant_2', 'Kitchen_Pendant_2_Shade'],
         src='K', leader='Counter_Hatch'),
    dict(names=['DiningTable', 'DiningTable_Mat', 'Rug_Dining', 'Kitchen_Pendant_1', 'Kitchen_Pendant_1_Shade'] + ['DiningChair_%d' % i for i in range(1, 9)],
         centre=(5.0, 15.6, 0.0)),
    dict(names=['TV_Unit', 'TV_Body', 'TV_Screen', 'TV_Shelf', 'TV_IdleScreen'], src='L', dst=((0, 0, 10, 21), 'B')),
]
MIXED = {'Round2', 'Round3', 'Props', 'Slice_Living_Soft', 'Slice_Rest_Soft', 'Slice_Hall_Hard', 'F_Bathroom', 'F_Hall', 'Doors',
         'Collection', 'Frames_Living', 'Kitchen_Lamps', 'Bedroom_Plush', 'F_Balcony', 'Furniture'}
NOT_IN_SET = {'Counter_Hatch', 'FairyLights_Wall_Bulbs', 'FairyLights_Wall_Wire'}
FLAT = ('Rug', 'Runner', 'Doormat', 'BathMat')


def coll_of(ob):
    return ob.users_collection[0].name if ob.users_collection else ''


def bounds(obs):
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    for ob in obs:
        for c in ob.bound_box:
            w = ob.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w))
            hi = Vector(map(max, hi, w))
    return lo, hi


def furniture_objects():
    f = bpy.data.collections.get('Furniture')
    out = []

    def walk(c):
        out.extend(o for o in c.objects if o.type == 'MESH')
        for ch in c.children:
            walk(ch)
    walk(f)
    return out


objs = furniture_objects()
B = {o.name: bounds([o]) for o in objs}
parent = {o.name: o.name for o in objs}


def find(n):
    while parent[n] != n:
        parent[n] = parent[parent[n]]
        n = parent[n]
    return n


TAG = {}       # root -> which named group it belongs to; two different named groups never merge


def union(a, b):
    ra, rb = find(a), find(b)
    if ra == rb:
        return
    ta, tb = TAG.get(ra), TAG.get(rb)
    if ta and tb and ta != tb:
        return
    parent[rb] = ra
    if tb and not ta:
        TAG[ra] = tb


def tag(names, t):
    have = [n for n in names if n in parent]
    for n in have:
        r = find(n)
        TAG[r] = TAG.get(r) or t
    for n in have[1:]:
        union(have[0], n)
    return have


# named groups first, each with its own tag
FIXED_NAMES = set()
for i, (names_, _) in enumerate(RIGID):
    FIXED_NAMES |= set(tag(names_, 'R%d' % i))
for i, g in enumerate(GROUPS):
    g['have'] = tag(g['names'], 'G%d' % i)
balcony = [o.name for o in objs if coll_of(o) == 'F_Balcony']
FIXED_NAMES |= set(tag(balcony, 'BAL'))
# sets: everything in one furniture collection
by_coll = {}
for o in objs:
    c = coll_of(o)
    if c not in MIXED and o.name not in NOT_IN_SET:
        by_coll.setdefault(c, []).append(o.name)
for c, names_ in by_coll.items():
    for n in names_[1:]:
        union(names_[0], n)


def gap(a, b):
    (alo, ahi), (blo, bhi) = B[a], B[b]
    return max(max(alo[i] - bhi[i], blo[i] - ahi[i]) for i in range(3))


def thin(n):
    lo, hi = B[n]
    return min(hi.x - lo.x, hi.y - lo.y) < 0.16


def small(n):
    lo, hi = B[n]
    return max(hi.x - lo.x, hi.y - lo.y, hi.z - lo.z) < 1.2


def old_room_of(n):
    lo, hi = B[n]
    c = (lo + hi) / 2
    for k, (r, _) in OLD.items():
        if r[0] <= c.x <= r[2] and r[1] <= c.y <= r[3]:
            return k
    return None


ROOM_OF = {n: old_room_of(n) for n in parent}
names = [o.name for o in objs if o.name not in FIXED_NAMES]
for i, a in enumerate(names):
    for b in names[i + 1:]:
        if ROOM_OF[a] != ROOM_OF[b]:       # never join things through what used to be a wall
            continue
        g = gap(a, b)
        fa, fb = a.startswith(FLAT), b.startswith(FLAT)
        if g < 0.02:
            if fa != fb:     # a rug joins only what stands on it, not whatever brushes its edge
                flat, other = (a, b) if fa else (b, a)
                (flo, fhi), (olo, ohi) = B[flat], B[other]
                c = (olo + ohi) / 2
                if not (flo.x <= c.x <= fhi.x and flo.y <= c.y <= fhi.y):
                    continue
            union(a, b)
            continue
        if g < 0.3 and small(a) and small(b) and thin(a) and thin(b):     # pictures hung together on one wall
            (alo, ahi), (blo, bhi) = B[a], B[b]
            ax = 'x' if (ahi.x - alo.x) < 0.16 else 'y'
            i_ = 0 if ax == 'x' else 1
            if abs((alo[i_] + ahi[i_]) - (blo[i_] + bhi[i_])) / 2 < 0.1 and abs(B[a][0].z - B[b][0].z) < 1.0:
                union(a, b)
            continue
        (alo, ahi), (blo, bhi) = B[a], B[b]
        xy = alo.x < bhi.x and blo.x < ahi.x and alo.y < bhi.y and blo.y < ahi.y
        if xy and g < 0.5:      # a mirror or picture hung above the cabinet it belongs to
            upper = a if alo.z > blo.z else b
            if thin(upper) and small(upper):
                union(a, b)

clusters = {}
for o in objs:      # every piece, including the doors and the terrace that were kept out of the touching step
    clusters.setdefault(find(o.name), []).append(o.name)
log(len(objs), 'furniture objects in', len(clusters), 'groups')


def old_room(c):
    for k, (r, _) in OLD.items():
        if r[0] <= c.x <= r[2] and r[1] <= c.y <= r[3]:
            return k
    return None


def map_axis(lo, hi, olo, ohi, nlo, nhi, thr=0.6):
    if lo - olo < thr:
        return nlo - olo
    if ohi - hi < thr:
        return nhi - ohi
    c = (lo + hi) / 2
    return nlo + (c - olo) / (ohi - olo) * (nhi - nlo) - c


def room_offset(lo, hi, src, dst_rect, dst_storey, cluster_hi_z=None):
    (orect, oh) = OLD[src]
    st = STOREYS[dst_storey]
    dx = map_axis(lo.x, hi.x, orect[0], orect[2], dst_rect[0], dst_rect[2])
    dy = map_axis(lo.y, hi.y, orect[1], orect[3], dst_rect[1], dst_rect[3])
    dz = st['z']
    if cluster_hi_z is not None and cluster_hi_z >= oh - 0.06:      # hangs from the ceiling: keep it at the new ceiling
        dz += st['h'] - oh
    return Vector((dx, dy, dz))


MOVES = {}       # root -> offset
WHERE = {}       # root -> (storey id, room rect, fixed?)
for root, members in clusters.items():
    lo, hi = bounds([bpy.data.objects[n] for n in members])
    off = None
    fixed = False
    for names_, o in RIGID:
        if any(m in names_ for m in members):
            off, fixed = Vector(o), True
            break
    if off is None and any(m in balcony for m in members):
        off, fixed = Vector((13, 10.5, 0)), True
    if off is None:
        for g in GROUPS:
            if not any(m in g['have'] for m in members):
                continue
            if 'centre' in g:
                c = (lo + hi) / 2
                off = Vector((g['centre'][0] - c.x, g['centre'][1] - c.y, g['centre'][2]))
                fixed = True
            else:
                llo, lhi = (bounds([bpy.data.objects[g['leader']]]) if g.get('leader') else (lo, hi))
                rect, st = g.get('dst') or NEW[g['src']]
                off = room_offset(llo, lhi, g['src'], rect, st, hi.z)
            break
    if off is None:
        src = old_room((lo + hi) / 2)
        if src is None:
            log('  left where it is (outside every room):', members[:4])
            off = Vector((0, 0, 0))
        else:
            rect, st = NEW[src]
            off = room_offset(lo, hi, src, rect, st, hi.z)
    MOVES[root] = off
    for n in members:
        bpy.data.objects[n].location += off
        B[n] = (B[n][0] + off, B[n][1] + off)
    nlo, nhi = lo + off, hi + off
    WHERE[root] = (nlo, nhi, fixed)
bpy.context.view_layer.update()

# ------------------------------------------------------------------ 3. openings (data first, then geometry)

ROOMS = {}
for st in PLAN['storeys']:
    for r in st['rooms']:
        r['storey'] = st['id']
        ROOMS[r['id']] = r
STAIR = PLAN['stair']['rect']


def shared_side(A, Bx):
    if abs(A[2] - Bx[0]) < 1e-6:
        return 'E', 'W'
    if abs(A[0] - Bx[2]) < 1e-6:
        return 'W', 'E'
    if abs(A[3] - Bx[1]) < 1e-6:
        return 'N', 'S'
    if abs(A[1] - Bx[3]) < 1e-6:
        return 'S', 'N'
    raise ValueError('rooms do not share a wall: %s %s' % (A, Bx))


OPEN = {}         # room id -> side -> [(a, b, zb, zt)] in the room's own along-coordinates, absolute z
FACADE = {'N': [], 'S': [], 'E': [], 'W': []}     # (global along a, b, zb, zt)
WINDOWS = []      # for Unity: room, side, centre, size


def add_open(rid, side, ga, gb, zb, zt, kind='window'):
    r = ROOMS[rid]
    x0, y0 = r['rect'][0], r['rect'][1]
    base = x0 if side in 'NS' else y0
    OPEN.setdefault(rid, {}).setdefault(side, []).append((ga - base, gb - base, zb, zt, kind))


def exterior(rid, side):
    x0, y0, x1, y1 = ROOMS[rid]['rect']
    return (side == 'S' and y0 == 0) or (side == 'N' and y1 == FH) or (side == 'W' and x0 == 0) or (side == 'E' and x1 == FW)


DOORS = []
FOLLOW_OPS = set()      # windows placed over a piece of furniture: that furniture is meant to sit under them
for st in PLAN['storeys']:
    z0, h = st['z'], st['h']
    for c in st.get('connections', []):
        A = ROOMS[c['a']]
        zt = c.get('zt', h)
        ga, gb = c['at'] - c['w'] / 2, c['at'] + c['w'] / 2
        if c['b'] == 'OUT':
            sa = c['side']
            add_open(c['a'], sa, ga, gb, z0, z0 + zt)
            FACADE[sa].append((ga, gb, z0, z0 + zt))
        else:
            other = STAIR if c['b'] == 'STAIR' else ROOMS[c['b']]['rect']
            sa, sb = shared_side(A['rect'], other)
            add_open(c['a'], sa, ga, gb, z0, z0 + zt, c['kind'])
            if c['b'] != 'STAIR':
                add_open(c['b'], sb, ga, gb, z0, z0 + zt, c['kind'])
            pos = A['rect'][2] if sa == 'E' else A['rect'][0] if sa == 'W' else A['rect'][3] if sa == 'N' else A['rect'][1]
            DOORS.append((c, 'x' if sa in 'EW' else 'y', pos, ga, gb, z0, zt))

# windows that follow the furniture they belong to (her bay window over the bed nook, the window above her desk)
for st in PLAN['storeys']:
    for w in st.get('windows', []):
        if w.get('follow') and bpy.data.objects.get(w['follow']):
            lo, hi = bounds([bpy.data.objects[w['follow']]])
            if w['side'] in 'NS':
                w['at'] = round((lo.x + hi.x) / 2, 3)
                if w['follow'] == 'BaySill':
                    w['w'] = round(hi.x - lo.x - 0.12, 3)
            else:
                w['at'] = round((lo.y + hi.y) / 2, 3)
            log('window of', w['room'], 'follows', w['follow'], 'to', w['at'])
        ga, gb = w['at'] - w['w'] / 2, w['at'] + w['w'] / 2
        zb, zt = st['z'] + w['zb'], st['z'] + w['zt']
        add_open(w['room'], w['side'], ga, gb, zb, zt)
        if w.get('follow'):
            FOLLOW_OPS.add(OPEN[w['room']][w['side']][-1])
        if exterior(w['room'], w['side']) and st['id'] != 'A':
            FACADE[w['side']].append((ga, gb, zb, zt))
        WINDOWS.append(dict(room=w['room'], side=w['side'], at=w['at'], w=w['w'], zb=zb, zt=zt, mullions=w.get('mullions', 1 if w['w'] >= 1.4 else 0)))

# ------------------------------------------------------------------ 4. keep wall-hung and wall-standing things clear of openings


def room_at(p, storey=None):
    for r in ROOMS.values():
        st = STOREYS[r['storey']]
        if storey and r['storey'] != storey:
            continue
        x0, y0, x1, y1 = r['rect']
        if x0 <= p.x <= x1 and y0 <= p.y <= y1 and st['z'] - 0.1 <= p.z <= st['z'] + st['h'] + 0.05:
            return r
    return None


def storey_of(lo):
    best = None
    for s in PLAN['storeys']:
        if lo.z >= s['z'] - 0.15:
            best = s['id']
    return best


EXTRA_BLOCKS = {'G_Living': {'N': [(18.6 - 16, 23.4 - 16, 0.0, 2.6)]}}      # the terrace door's curtains
moved = 0
def clashes(members, r, side):
    """Pieces of this group standing or hanging within reach of this wall that overlap one of its openings.
    Returns the overlapping (piece's along-range, opening) pairs."""
    x0, y0, x1, y1 = r['rect']
    z0 = STOREYS[r['storey']]['z']
    base = x0 if side in 'NS' else y0
    ops = list(OPEN.get(r['id'], {}).get(side, [])) + [(p[0], p[1], z0 + p[2], z0 + p[3]) for p in EXTRA_BLOCKS.get(r['id'], {}).get(side, [])]
    near_ab, hits = [], []
    for n in members:
        lo, hi = B[n]
        near = {'W': lo.x - (x0 + T), 'E': (x1 - T) - hi.x, 'S': lo.y - (y0 + T), 'N': (y1 - T) - hi.y}[side]
        if near > 0.45:
            continue
        a, b = ((lo.x, hi.x) if side in 'NS' else (lo.y, hi.y))
        a, b = a - base, b - base
        near_ab.append((a, b))
        for o in ops:
            if o in FOLLOW_OPS or (len(o) > 4 and o[4] == 'open'):
                continue
            if o[0] - 0.06 < b and a < o[1] + 0.06 and o[3] > lo.z + 0.02 and o[2] < hi.z - 0.02:
                hits.append(o)
    if not hits:
        return []
    A = min(a for a, _ in near_ab)
    Bm = max(b for _, b in near_ab)
    return [(A, Bm, o) for o in hits]      # the whole run of pieces along this wall moves past the opening together


for root, (lo, hi, fixed) in list(WHERE.items()):
    if fixed:
        continue
    members = clusters[root]
    sid = storey_of(lo)
    r = room_at(Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, STOREYS[sid]['z'] + 0.5)), sid) if sid else None
    if r is None:
        continue
    for side in 'NSEW':
        L = side_len(side, r['rect'])
        base = r['rect'][0] if side in 'NS' else r['rect'][1]
        ga, gb = ((lo.x, hi.x) if side in 'NS' else (lo.y, hi.y))
        ga, gb = ga - base, gb - base
        if gb - ga > 3.0:
            continue
        for _ in range(6):
            hit = clashes(members, r, side)
            if not hit:
                break
            a, b, o = hit[0]
            left, right = (o[0] - 0.1) - b, (o[1] + 0.1) - a
            cands = [d for d in (left, right) if ga + d >= T + 0.02 and gb + d <= L - T - 0.02]
            if not cands:
                log('  could not clear', root, 'from an opening on the', side, 'wall of', r['id'])
                break
            d = min(cands, key=abs)
            log('  slide %s %+.2f along the %s wall of %s (clear of %.2f..%.2f)' % (root, d, side, r['id'], o[0], o[1]))
            ga, gb = ga + d, gb + d
            delta = Vector((d, 0, 0)) if side in 'NS' else Vector((0, d, 0))
            for n in members:
                bpy.data.objects[n].location += delta
                B[n] = (B[n][0] + delta, B[n][1] + delta)
            lo, hi = lo + delta, hi + delta
            moved += 1
    WHERE[root] = (lo, hi, fixed)
bpy.context.view_layer.update()
log('slid', moved, 'times along walls to clear doors and windows')

# checks, by measurement: nothing standing in a doorway, and no two groups standing in each other
blocked = 0
for c, axis, pos, a, b, z0, zt in DOORS:
    zone = ((pos - 0.6, a + 0.05, z0 + 0.05, pos + 0.6, b - 0.05, z0 + 1.8) if axis == 'x' else (a + 0.05, pos - 0.6, z0 + 0.05, b - 0.05, pos + 0.6, z0 + 1.8))
    for n, (lo, hi) in B.items():
        if n.startswith(('Door_', 'Rug', 'Hall_Runner', 'Doormat', 'BathMat', 'Balcony_DoorLeaf', 'Curtain')) or hi.z - lo.z < 0.05:
            continue
        if lo.x < zone[3] and hi.x > zone[0] and lo.y < zone[4] and hi.y > zone[1] and lo.z < zone[5] and hi.z > zone[2]:
            log('  BLOCKS DOORWAY', c.get('name') or c['a'] + '/' + c['b'], ':', n)
            blocked += 1
overlaps = 0
roots = list(WHERE.items())
for i, (ra, (alo, ahi, _)) in enumerate(roots):
    for rb, (blo, bhi, _) in roots[i + 1:]:
        if alo.x < bhi.x - 0.05 and blo.x < ahi.x - 0.05 and alo.y < bhi.y - 0.05 and blo.y < ahi.y - 0.05 and alo.z < bhi.z - 0.05 and blo.z < ahi.z - 0.05:
            # whole-group boxes overlap: see if any real pieces do
            for na in clusters[ra]:
                pa = B[na]
                for nb in clusters[rb]:
                    pb = B[nb]
                    if pa[0].x < pb[1].x - 0.03 and pb[0].x < pa[1].x - 0.03 and pa[0].y < pb[1].y - 0.03 and pb[0].y < pa[1].y - 0.03 and pa[0].z < pb[1].z - 0.03 and pb[0].z < pa[1].z - 0.03:
                        if not (na.startswith(('Rug', 'Hall_Runner')) or nb.startswith(('Rug', 'Hall_Runner'))):
                            log('  OVERLAP', na, 'and', nb)
                            overlaps += 1
log('checks: %d things in doorways, %d overlapping pieces' % (blocked, overlaps))

for root, (lo, hi, fixed) in WHERE.items():
    r = room_at((lo + hi) / 2)
    log('  %-28s -> %-16s x %.2f..%.2f  y %.2f..%.2f  z %.2f..%.2f%s' % (
        root[:28], r['id'] if r else 'outside', lo.x, hi.x, lo.y, hi.y, lo.z, hi.z, '  (fixed)' if fixed else ''))

# ------------------------------------------------------------------ 5. build the rooms

house = tk.col('House')


def storey_coll(sid):
    return tk.col('House_' + STOREYS[sid]['name'], house)


for st in PLAN['storeys']:
    if st['id'] == 'A':
        continue
    z0, h = st['z'], st['h']
    for r in st['rooms']:
        c = tk.col(r['id'], storey_coll(st['id']))
        x0, y0, x1, y1 = r['rect']
        for fx0, fy0, fx1, fy1, fm in (r.get('floors') or [[x0, y0, x1, y1, r['floor']]]):
            tk.box(r['id'] + '_floor', fx0, fy0, z0 - 0.2, fx1, fy1, z0, mat(fm), c)
        tk.box(r['id'] + '_ceiling', x0, y0, z0 + h, x1, y1, z0 + h + 0.1, mat(r['ceil']), c)
        skirt = wood_trim if r.get('trim') else None
        crown = white_trim if r.get('trim') else None
        for side in 'NSEW':
            wall('%s_wall_%s' % (r['id'], side), side, r['rect'], z0, z0 + h, OPEN.get(r['id'], {}).get(side, []), mat(r['wall']), c, skirt, crown)

# doors and archways
dc = tk.col('House_Doors', house)
for c, axis, pos, a, b, z0, zt in DOORS:
    if c['kind'] == 'door':
        before = set(bpy.data.objects.keys())
        leaf = DOORMAT.get(c.get('leaf', 'door_cream'), DOORMAT['door_cream'])
        p = pos + c.get('offset', 0.0)
        tk.door(c['name'], axis, p, a, b, zt, white, leaf, brass, dc, hinge=c.get('hinge', 'a'), panels=2, wall=c.get('wall', 0.16))
        shift(new_objects(before), z0)
    elif c['kind'] == 'arch':
        before = set(bpy.data.objects.keys())
        tk.casing(c['name'], axis, pos, a, b, 0, zt, white, dc)
        shift(new_objects(before), z0)

# windows (attic gable window is built with the gable)
wc = tk.col('House_Windows', house)
for i, w in enumerate(WINDOWS):
    if ROOMS[w['room']]['storey'] == 'A':
        continue
    r = ROOMS[w['room']]['rect']
    pos = {'N': r[3], 'S': r[1], 'E': r[2], 'W': r[0]}[w['side']]
    a, b = w['at'] - w['w'] / 2, w['at'] + w['w'] / 2
    nm = 'Win_%s_%s%d' % (w['room'], w['side'], i)
    tk.window(nm, w['side'], pos, a, b, w['zb'], w['zt'], white, glass, wc, mullions=w['mullions'], transom=True, sill=sill_wood)
    w['name'] = nm
log('built', len(WINDOWS), 'windows and', len(DOORS), 'openings')

# ------------------------------------------------------------------ 6. the staircase, basement to attic

stc = tk.col('House_Stairs', house)
SX0, SY0, SX1, SY1 = STAIR
G = PLAN['stair']['tread']
NR = PLAN['stair']['risers']
K = NR // 2
IX0, IX1, IY1 = SX0 + T, SX1 - T, SY1 - T
YF = SY0 + PLAN['stair']['foyer']
YL = YF + (K - 1) * G
SPINE = (IX0 + IX1) / 2
LA = (IX0, SPINE - 0.07)
LB = (SPINE + 0.07, IX1)
order = ['B', 'G', 'U', 'A']
ztop = STOREYS['A']['z']
RAMPS = []
for si in range(3):
    lower, upper = STOREYS[order[si]], STOREYS[order[si + 1]]
    z0 = lower['z']
    H = upper['z'] - z0
    r = H / NR
    base = si == 0
    cap = 0.035
    # flight 1 (west lane, going north)
    top = [(YF, z0)]
    for i in range(1, K):
        y = YF + (i - 1) * G
        top += [(y, z0 + i * r - cap), (y + G, z0 + i * r - cap)]
    bottom = [(YL, z0)] if base else [(YL, z0 + (K - 1) * r - 0.3), (YF, z0 - 0.3)]
    prism_x('Stair_%s_Flight1' % lower['id'], top + bottom, LA[0], LA[1], stair_body, stc)
    for i in range(1, K):
        y = YF + (i - 1) * G
        tk.box('Stair_%s_Tread1_%d' % (lower['id'], i), LA[0], y - 0.025, z0 + i * r - cap, LA[1], y + G, z0 + i * r, stair_wood, stc, bevel=0.008, segs=2)
    # landing
    zl = z0 + K * r
    tk.box('Stair_%s_Landing' % lower['id'], IX0, YL, z0 if base else zl - 0.35, IX1, IY1, zl - cap, stair_body, stc)
    tk.box('Stair_%s_LandingTop' % lower['id'], IX0, YL - 0.025, zl - cap, IX1, IY1, zl, stair_wood, stc, bevel=0.008, segs=2)
    # flight 2 (east lane, going south)
    top = [(YL, zl)]
    for j in range(1, K):
        y = YL - (j - 1) * G
        top += [(y, zl + j * r - cap), (y - G, zl + j * r - cap)]
    bottom = [(YF, z0 if base else zl + (K - 1) * r - 0.3), (YL, z0 if base else zl - 0.35)]
    prism_x('Stair_%s_Flight2' % lower['id'], top + bottom, LB[0], LB[1], stair_body, stc)
    for j in range(1, K):
        y = YL - (j - 1) * G
        tk.box('Stair_%s_Tread2_%d' % (lower['id'], j), LB[0], y - G, zl + j * r - cap, LB[1], y + 0.025, zl + j * r, stair_wood, stc, bevel=0.008, segs=2)
    # invisible ramps the player walks on (smooth, instead of bumping up each step)
    s = r / G
    for nm, (xa, xb), pts in (
            ('1', LA, [(YF - G / 2, z0), (YL + G / 2, zl)]),
            ('2', LB, [(YL + G / 2, zl), (YF - G / 2, upper['z'])])):
        (ya, za), (yb, zb_) = pts
        poly = [(ya, za), (yb, zb_), (yb, zb_ - 0.12), (ya, za - 0.12)]
        if ya > yb:
            poly = [(yb, zb_), (ya, za), (ya, za - 0.12), (yb, zb_ - 0.12)]
        prism_x('Ramp_%s_%s' % (lower['id'], nm), poly, xa + 0.02, xb - 0.02, collider, stc)
        RAMPS.append('Ramp_%s_%s' % (lower['id'], nm))
    # handrails: on the centre wall and on the outer walls, 0.9 m above the steps
    for nm, x, (ya, za), (yb, zb_) in (
            ('1in', LA[1] - 0.06, (YF, z0 + r), (YL, zl)), ('1out', LA[0] + 0.06, (YF, z0 + r), (YL, zl)),
            ('2in', LB[0] + 0.06, (YL, zl + r), (YF, upper['z'])), ('2out', LB[1] - 0.06, (YL, zl + r), (YF, upper['z']))):
        tk.rod('Stair_%s_Rail%s' % (lower['id'], nm), (x, ya, za + 0.9), (x, yb, zb_ + 0.9), 0.025, caramel, stc, segs=10)
    # foyer floor of the storey above (where you step off, and where the next flight starts)
    tk.box('Stair_%s_Foyer' % upper['id'], IX0, SY0, upper['z'] - 0.3, IX1, YF, upper['z'] - 0.02, stair_body, stc)
    if base:     # nothing comes down into the basement's east lane: an invisible wall stops anyone walking into the stair
        prism_x('Ramp_B_Block', [(YF, z0), (IY1, z0), (IY1, zl), (YF, zl)], LB[0], LB[1], collider, stc)
        RAMPS.append('Ramp_B_Block')
    tk.box('Stair_%s_FoyerTop' % upper['id'], IX0, SY0, upper['z'] - 0.02, IX1, YF, upper['z'], MAT['floor_honey'], stc)
tk.box('Stair_B_Foyer', IX0, SY0, STOREYS['B']['z'] - 0.2, IX1, YF, STOREYS['B']['z'], MAT['floor_basement'], stc)
# the shaft's walls run unbroken from the basement floor to a waist-high wall round the stairwell in the attic
zb_ = STOREYS['B']['z'] - 0.2
zh = ztop + 1.05
tk.box('Stair_Wall_W', SX0, SY0, zb_, IX0, SY1, zh, MAT['wall_hall'], stc)
tk.box('Stair_Wall_E', IX1, SY0, zb_, SX1, SY1, zh, MAT['wall_hall'], stc)
tk.box('Stair_Wall_N', SX0, IY1, zb_, SX1, SY1, zh, MAT['wall_hall'], stc)
tk.box('Stair_Wall_Spine', LA[1], YF, zb_, LB[0], YL, zh, MAT['wall_hall'], stc)
tk.box('Stair_Guard_Attic', LA[0], YF, ztop - 0.3, LA[1], YF + 0.12, zh, MAT['wall_hall'], stc)
for nm, (x0_, y0_, x1_, y1_) in (('W', (SX0 - 0.03, SY0, IX0 + 0.03, SY1)), ('E', (IX1 - 0.03, SY0, SX1 + 0.03, SY1)),
                                 ('N', (SX0 - 0.03, IY1 - 0.03, SX1 + 0.03, SY1 + 0.03)), ('Spine', (LA[1] - 0.03, YF, LB[0] + 0.03, YL)),
                                 ('Guard', (LA[0], YF - 0.03, LA[1], YF + 0.15))):
    tk.box('Stair_Cap_' + nm, x0_, y0_, zh, x1_, y1_, zh + 0.05, caramel, stc, bevel=0.01, segs=2)
log('stairs: 3 flights of', NR, 'steps, foyer to', round(YF, 2), 'landing at', round(YL, 2))

# ------------------------------------------------------------------ 7. the attic and the roof

RF = PLAN['roof']
ac = tk.col('House_Attic', house)
AZ = STOREYS['A']['z']
pitch = math.radians(RF['pitch'])
tn, cs, sn = math.tan(pitch), math.cos(pitch), math.sin(pitch)
KNEE, FLAT_H = RF['knee'], RF['flat']
RX0, RY0, RX1, RY1 = RF['over']
YA = RY0 + T + (FLAT_H - KNEE) / tn
YB = RY1 - T - (FLAT_H - KNEE) / tn
INS = 0.3        # rafters and insulation between the inside of the roof and the tiles


def inner_profile(y):
    return AZ + min(KNEE + (y - RY0 - T) * tn, KNEE + (RY1 - T - y) * tn, FLAT_H)


def outer_profile(y):     # underside of the tiles
    return AZ + min(KNEE + (y - RY0 - T) * tn, KNEE + (RY1 - T - y) * tn) + INS / cs


# floors
for x0_, y0_, x1_, y1_ in ((RX0, RY0, SX0, RY1), (SX1, RY0, RX1, RY1), (SX0, RY0, SX1, SY0), (SX0, SY1, SX1, RY1)):
    tk.box('Attic_floor', x0_, y0_, AZ - 0.2, x1_, y1_, AZ, MAT['floor_attic'], ac)
tk.box('RoofTerrace_Deck', RX1, 0, AZ - 0.2, FW, FH, AZ, deck, ac)
# knee walls
for nm, ya, yb in (('S', RY0, RY0 + T), ('N', RY1 - T, RY1)):
    tk.box('Attic_Knee_' + nm, RX0, ya, AZ, RX1, yb, AZ + KNEE, MAT['wall_attic'], ac)


def profile_wall(name, x0_, x1_, profile, ys, openings, material, coll, zlo):
    """A wall in the plane x = const whose top follows profile(y). openings: (ya, yb, zb, zt) absolute."""
    cuts = sorted(set(ys + [o[0] for o in openings] + [o[1] for o in openings]))
    parts = []
    for ya, yb in zip(cuts, cuts[1:]):
        if yb - ya < 1e-4:
            continue
        ta, tb = profile(ya), profile(yb)
        holes = merge_iv([(o[2], o[3]) for o in openings if o[0] <= ya + 1e-6 and o[1] >= yb - 1e-6])
        z = zlo
        for hb, ht in holes:
            if hb > z + 1e-4:
                parts.append(tk.box('pw', x0_, ya, z, x1_, yb, hb, material, coll))
            z = max(z, ht)
        if min(ta, tb) > z + 1e-4:
            parts.append(prism_x('pw', [(ya, z), (yb, z), (yb, tb), (ya, ta)], x0_, x1_, material, coll))
    return tk.join(parts, name)


ys_in = [RY0, RY0 + T, YA, YB, RY1 - T, RY1]
west_win = [w for w in WINDOWS if w['room'] == 'A_Nook']
gw = [(w['at'] - w['w'] / 2, w['at'] + w['w'] / 2, w['zb'], w['zt']) for w in west_win]
doors_a = {c['name']: (c['at'] - c['w'] / 2, c['at'] + c['w'] / 2, AZ, AZ + c['zt']) for c in STOREYS['A']['connections']}
profile_wall('Attic_Gable_W', RX0, RX0 + T, inner_profile, ys_in, gw, MAT['wall_attic'], ac, AZ)
profile_wall('Attic_Gable_E', RX1 - T, RX1, inner_profile, ys_in, [doors_a['Door_RoofTerrace']], MAT['wall_attic'], ac, AZ)
profile_wall('Attic_Partition', 5 - T, 5 + T, inner_profile, ys_in, [doors_a['Door_Nook']], MAT['wall_attic'], ac, AZ)
for w in west_win:
    tk.window('Win_A_Nook_W', 'W', RX0, w['at'] - w['w'] / 2, w['at'] + w['w'] / 2, w['zb'], w['zt'], white, glass, ac, mullions=1, transom=True, sill=sill_wood)
    w['name'] = 'Win_A_Nook_W'
tk.box('Attic_FlatCeiling', RX0, YA - 0.05, AZ + FLAT_H, RX1, YB + 0.05, AZ + FLAT_H + 0.1, MAT['ceiling_attic'], ac)
tk.box('Attic_Beam', RX0, 10.5 - 0.09, AZ + FLAT_H - 0.18, RX1, 10.5 + 0.09, AZ + FLAT_H, caramel, ac, bevel=0.01, segs=2)

# the two roof slopes: inside lining, roof windows, tiles outside
ROOFWIN = []
for nm, sgn in (('S', 1), ('N', -1)):
    yk = RY0 + T if sgn > 0 else RY1 - T                    # where the slope meets the knee wall
    origin = Vector((RX0, yk, AZ + KNEE))
    ex = Vector((1, 0, 0))
    eu = Vector((0, sgn * cs, sn))
    en = Vector((0, -sgn * sn, cs))
    frame = (origin, ex, eu, en)
    L = (YA - (RY0 + T)) / cs + 0.06
    u_eave = (-RF['eave'] - T + INS * sn) / cs              # the tiles reach out past the wall to the eave
    u_ridge = ((FH / 2) - (RY0 + T) + (INS + 0.12) * sn) / cs + 0.06
    holes = []
    for x in STOREYS['A'].get('roofWindows', []):
        holes.append((x - 0.48 - RX0, x + 0.48 - RX0, 1.0, 2.5))
    # lining inside
    parts = []
    for a, b, u0, u1 in solid_parts(RX1 - RX0, 0, L, holes):
        parts.append(framed_box('rl', frame, a, b, u0, u1, 0, 0.06, MAT['ceiling_attic'], ac))
    tk.join(parts, 'Attic_Slope_' + nm)
    # tiles outside
    parts = []
    for a, b, u0, u1 in solid_parts(RX1 - RX0 + 2 * RF['verge'], u_eave, u_ridge, [(h[0] + RF['verge'], h[1] + RF['verge'], h[2], h[3]) for h in holes]):
        parts.append(framed_box('rt', (origin - ex * RF['verge'], ex, eu, en), a, b, u0, u1, INS, INS + 0.12, roof_tiles, ac))
    tk.join(parts, 'Roof_' + nm)
    tk.join([framed_box('fa', (origin - ex * RF['verge'], ex, eu, en), 0, RX1 - RX0 + 2 * RF['verge'], u_eave - 0.04, u_eave, INS - 0.12, INS + 0.14, fascia, ac)], 'Roof_Fascia_' + nm)
    for side_x in (-RF['verge'] - 0.04, RX1 - RX0 + RF['verge']):
        framed_box('Roof_Barge_%s_%d' % (nm, int(side_x > 0)), frame, side_x, side_x + 0.04, u_eave, u_ridge, INS - 0.1, INS + 0.16, fascia, ac)
    # roof windows: lining tube, frame and glass
    for k, (a, b, u0, u1) in enumerate(holes):
        q = [framed_box('l', frame, a - 0.03, a, u0, u1, 0, INS + 0.12, white, ac), framed_box('l', frame, b, b + 0.03, u0, u1, 0, INS + 0.12, white, ac),
             framed_box('l', frame, a, b, u0 - 0.03, u0, 0, INS + 0.12, white, ac), framed_box('l', frame, a, b, u1, u1 + 0.03, 0, INS + 0.12, white, ac),
             framed_box('f', frame, a - 0.06, b + 0.06, u0 - 0.06, u0 + 0.02, INS + 0.12, INS + 0.2, white, ac),
             framed_box('f', frame, a - 0.06, b + 0.06, u1 - 0.02, u1 + 0.06, INS + 0.12, INS + 0.2, white, ac),
             framed_box('f', frame, a - 0.06, a + 0.02, u0, u1, INS + 0.12, INS + 0.2, white, ac),
             framed_box('f', frame, b - 0.02, b + 0.06, u0, u1, INS + 0.12, INS + 0.2, white, ac)]
        tk.join(q, 'RoofWindow_%s%d' % (nm, k))
        framed_box('RoofWindow_%s%d_Glass' % (nm, k), frame, a + 0.02, b - 0.02, u0 + 0.02, u1 - 0.02, INS + 0.15, INS + 0.16, glass, ac)
        c = origin + ex * ((a + b) / 2) + eu * ((u0 + u1) / 2)
        ROOFWIN.append(dict(name='RoofWindow_%s%d' % (nm, k), centre=[c.x, c.y, c.z], w=b - a, l=u1 - u0, normal=[en.x, en.y, en.z]))
ridge_z = outer_profile(FH / 2) + 0.12 / cs
tk.box('Roof_Ridge', RX0 - RF['verge'], FH / 2 - 0.16, ridge_z - 0.12, RX1 + RF['verge'], FH / 2 + 0.16, ridge_z + 0.1, roof_tiles, ac, bevel=0.03, segs=3)
log('attic: flat ceiling from y %.2f to %.2f, ridge at %.2f m' % (YA, YB, ridge_z))

# ------------------------------------------------------------------ 8. outside: walls, roof terrace parapet, garden

ec = tk.col('House_Outside', house)
FT = 0.25
ZG = -0.2           # the garden is one step below the ground floor
for side in 'NSEW':
    length = FW + 2 * FT if side in 'NS' else FH
    base = -FT if side in 'NS' else 0
    ops = [(a - base, b - base, zb, zt) for a, b, zb, zt in FACADE[side]]
    parts, plinths = [], []

    def top_at(g):    # height of the outside wall at this point along the side
        if side in 'NS':
            return outer_profile(0 if side == 'S' else FH) - 0.02 if g < RX1 + 1e-6 else AZ + 1.0
        if side == 'W':
            return AZ
        return AZ + 1.0
    cuts = sorted(set([0, length, RX1 - base + 1e-4, RX1 - base] if side in 'NS' else [0, length]))
    for c0, c1 in zip(cuts, cuts[1:]):
        if c1 - c0 < 1e-3:
            continue
        sub = [(max(o[0], c0) - c0, min(o[1], c1) - c0, o[2], o[3]) for o in ops if o[1] > c0 and o[0] < c1]
        zt_ = top_at(base + (c0 + c1) / 2)
        for a, b, z0_, z1_ in solid_parts(c1 - c0, ZG - 0.15, zt_, sub):
            a += c0
            b += c0
            g0, g1 = base + a, base + b
            if side == 'S':
                parts.append(tk.box('f', g0, -FT, z0_, g1, 0, z1_, facade, ec))
            elif side == 'N':
                parts.append(tk.box('f', g0, FH, z0_, g1, FH + FT, z1_, facade, ec))
            elif side == 'W':
                parts.append(tk.box('f', -FT, g0, z0_, 0, g1, z1_, facade, ec))
            else:
                parts.append(tk.box('f', FW, g0, z0_, FW + FT, g1, z1_, facade, ec))
        for a, b, z0_, z1_ in solid_parts(c1 - c0, ZG - 0.15, 0.45, sub):     # stone plinth along the bottom
            a += c0
            b += c0
            g0, g1 = base + a, base + b
            box = {'S': (g0, -FT - 0.03, z0_, g1, -FT, z1_), 'N': (g0, FH + FT, z0_, g1, FH + FT + 0.03, z1_),
                   'W': (-FT - 0.03, g0, z0_, -FT, g1, z1_), 'E': (FW + FT, g0, z0_, FW + FT + 0.03, g1, z1_)}[side]
            plinths.append(tk.box('p', *box, plinth, ec))
    tk.join(parts, 'Facade_' + side)
    if plinths:
        tk.join(plinths, 'Facade_Plinth_' + side)
    # a band between the storeys, sills and lintels at the windows
    bands = []
    for zb_band in (STOREYS['U']['z'] - 0.22,):
        box = {'S': (-FT - 0.04, -FT - 0.05, zb_band, FW + FT + 0.04, -FT, zb_band + 0.14),
               'N': (-FT - 0.04, FH + FT, zb_band, FW + FT + 0.04, FH + FT + 0.05, zb_band + 0.14),
               'W': (-FT - 0.05, -FT, zb_band, -FT, FH + FT, zb_band + 0.14), 'E': (FW + FT, -FT, zb_band, FW + FT + 0.05, FH + FT, zb_band + 0.14)}[side]
        bands.append(tk.box('band', *box, stone, ec, bevel=0.01, segs=2))
    for a, b, zb, zt in FACADE[side]:
        if zb > 0.3:
            for z0_, z1_, out in ((zb - 0.07, zb, 0.07), (zt, zt + 0.12, 0.03)):
                box = {'S': (a - 0.08, -FT - out, z0_, b + 0.08, -FT + 0.01, z1_), 'N': (a - 0.08, FH + FT - 0.01, z0_, b + 0.08, FH + FT + out, z1_),
                       'W': (-FT - out, a - 0.08, z0_, -FT + 0.01, b + 0.08, z1_), 'E': (FW + FT - 0.01, a - 0.08, z0_, FW + FT + out, b + 0.08, z1_)}[side]
                bands.append(tk.box('sill', *box, stone, ec, bevel=0.008, segs=2))
    tk.join(bands, 'Facade_Trim_' + side)
# parapet coping round the roof terrace
cop = [tk.box('c', RX1, -FT - 0.03, AZ + 1.0, FW + FT + 0.03, 0.03, AZ + 1.07, stone, ec, bevel=0.01, segs=2),
       tk.box('c', RX1, FH - 0.03, AZ + 1.0, FW + FT + 0.03, FH + FT + 0.03, AZ + 1.07, stone, ec, bevel=0.01, segs=2),
       tk.box('c', FW - 0.03, -FT, AZ + 1.0, FW + FT + 0.03, FH + FT, AZ + 1.07, stone, ec, bevel=0.01, segs=2)]
tk.join(cop, 'RoofTerrace_Coping')
# gable ends outside, closing the roof
ys_out = [-FT, FH / 2, FH + FT]
profile_wall('Facade_Gable_W', -FT, 0, lambda y: outer_profile(min(max(y, 0), FH)) - 0.01, ys_out, gw, facade, ec, AZ)
profile_wall('Facade_Gable_E', RX1, RX1 + FT, lambda y: outer_profile(min(max(y, 0), FH)) - 0.01, ys_out,
             [(doors_a['Door_RoofTerrace'][0], doors_a['Door_RoofTerrace'][1], AZ, AZ + 2.15)], facade, ec, AZ)
# garden: lawn round the house, a path to the front door, a step, a little porch roof, a hedge round the plot
PX0, PY0, PX1, PY1 = -14, -14, 40, 36
for x0_, y0_, x1_, y1_ in ((PX0, PY0, PX1, -FT), (PX0, FH + FT, PX1, PY1), (PX0, -FT, -FT, FH + FT), (FW + FT, -FT, PX1, FH + FT)):
    tk.box('Garden_Lawn', x0_, y0_, ZG - 0.25, x1_, y1_, ZG, lawn, ec)
front = [c for c in STOREYS['G']['connections'] if c.get('name') == 'Door_Front'][0]
fx = front['at']
tk.box('Garden_Path', fx - 0.8, PY0 + 0.8, ZG, fx + 0.8, -FT - 0.9, ZG + 0.02, paving, ec)
tk.box('Garden_Step', fx - 0.9, -FT - 0.9, ZG, fx + 0.9, -FT, -0.01, stone, ec, bevel=0.01, segs=2)
tk.box('Porch_Roof', fx - 1.1, -FT - 1.05, 2.55, fx + 1.1, -FT, 2.66, roof_tiles, ec, bevel=0.02, segs=2)
for sx in (-1, 1):
    tk.rod('Porch_Bracket_%d' % (sx > 0), (fx + sx * 0.95, -FT, 2.0), (fx + sx * 0.95, -FT - 0.9, 2.55), 0.03, white, ec)
hedge_parts = []
for x0_, y0_, x1_, y1_ in ((PX0, PY0, fx - 1.0, PY0 + 0.8), (fx + 1.0, PY0, PX1, PY0 + 0.8), (PX0, PY1 - 0.8, PX1, PY1),
                           (PX0, PY0 + 0.8, PX0 + 0.8, PY1 - 0.8), (PX1 - 0.8, PY0 + 0.8, PX1, PY1 - 0.8)):
    hedge_parts.append(tk.box('h', x0_, y0_, ZG, x1_, y1_, ZG + 1.5, hedge, ec, bevel=0.12, segs=2))
tk.join(hedge_parts, 'Garden_Hedge')

# ------------------------------------------------------------------ 9. what Unity needs to know

rooms_out = []
for r in ROOMS.values():
    st = STOREYS[r['storey']]
    rooms_out.append(dict(id=r['id'], name=r['name'], storey=r['storey'], rect=r['rect'], z=st['z'],
                          h=(FLAT_H if r['storey'] == 'A' else st['h']), kind=r.get('kind', 'room')))
rooms_out.append(dict(id='Stair', name='Stairs', storey='*', rect=STAIR, z=STOREYS['B']['z'], h=ztop + 1.05 - STOREYS['B']['z'], kind='stair'))
rooms_out.append(dict(id='Terrace', name='Terrace', storey='G', rect=[13, 21, 26, 22.85], z=0, h=2.6, kind='outdoor'))
# furniture groups the game lets the host move or remove as one piece (doors, the jacket rail and the terrace stay put)
groups_out = []
for root, (lo, hi, fixed) in WHERE.items():
    if fixed:
        continue
    members = clusters[root]
    # name the group after its biggest piece
    big = max(members, key=lambda n: (B[n][1] - B[n][0]).length)
    groups_out.append(dict(key=root, name=big, members=members))
info = dict(rooms=rooms_out, windows=WINDOWS, roofWindows=ROOFWIN, ramps=RAMPS, spawn=PLAN['spawn'], groups=groups_out,
            storeys=[dict(id=s['id'], name=s['name'], z=s['z'], h=s['h']) for s in PLAN['storeys']],
            plot=[PX0, PY0, PX1, PY1], ground=ZG)
OUT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Game", "Assets", "Art", "Apartment"))
os.makedirs(OUT, exist_ok=True)
with open(os.path.join(OUT, 'house.json'), 'w') as f:
    json.dump(info, f, indent=1)
with open(os.path.join(HERE, 'out', 'house_build.log'), 'w') as f:
    f.write('\n'.join(LOG))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, 'house.blend'), copy=False)
log('saved house.blend')
if '--export' in sys.argv:
    import runpy
    runpy.run_path(os.path.join(HERE, 'export_unity.py'))
