"""Hall slice, assembly: brings in the jackets, scarf and tote draped by job_rail.py, hangs them on the peg rail and
adds what gets sewn on afterwards (buttons, a zip pull, hood drawstrings, tote straps). Then bakes fold shading."""
import bpy, os, re, math, tk, cloth, folds

M = tk.mat
V = tk.Vector
HERE = os.path.dirname(os.path.abspath(__file__))
tk.clear('Slice_Hall_Cloth')
tk.clear('RailTest')
c = tk.col('Slice_Hall_Cloth', tk.col('Furniture'))
for n in ('Coat', 'Coat_Short', 'Bag', 'Scarf', 'CoatRail', 'KeyHooks'):
    o = bpy.data.objects.get(n)
    if o and o.name not in c.objects:
        me = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        if me.users == 0:
            bpy.data.meshes.remove(me)

WALL, PEG_Z = 6.08, 1.74
PEGS = {'fleece': 2.05, 'coat': 2.44, 'hoodie': 2.9, 'rain': 3.28, 'denim': 3.64}

loaded = []
for part in ('fleece', 'coat', 'hoodie', 'rain', 'denim', 'scarf', 'tote'):
    lib = os.path.join(HERE, 'out', 'rail_%s.blend' % part)
    if not os.path.exists(lib):
        print('missing', lib)
        continue
    with bpy.data.libraries.load(lib, link=False) as (src, dst):
        dst.objects = list(src.objects)
    loaded += [o for o in dst.objects if o]
got = {}
for o in loaded:
    if o is None:
        continue
    c.objects.link(o)
    for slot in o.material_slots:
        base = re.sub(r'\.\d{3}$', '', slot.material.name)
        keep = bpy.data.materials.get(base)
        if keep and keep != slot.material:
            dup = slot.material
            slot.material = keep
            if dup.users == 0:
                bpy.data.materials.remove(dup)
    got[re.sub(r'\.\d{3}$', '', o.name)] = o

wood = M('wood_caramel', '#CC9367', scale=2)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
steel = M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03)
horn = M('button_horn', '#7A5646', rough=0.4, paint=0.03)
cream = M('fabric_cream', '#F2DCC4', paint=0.06, scale=6)
strap = M('fabric_strap', '#D98A62', paint=0.05, scale=7)

# ---- the rail: a board with an eased edge and five turned pegs ----
p = [tk.box('board', WALL, 1.88, PEG_Z - 0.065, WALL + 0.028, 3.82, PEG_Z + 0.065, wood, c, bevel=0.012, segs=4)]
peg_profile = [(0.0, 0.0), (0.019, 0.0), (0.021, 0.006), (0.015, 0.014), (0.011, 0.03), (0.011, 0.07), (0.016, 0.082), (0.023, 0.096), (0.02, 0.112), (0.0, 0.118)]
for y in PEGS.values():
    peg = tk.lathe('peg', peg_profile, (WALL + 0.028, y, PEG_Z), wood, c, segs=24, axis='x')
    tk.rot(peg, ry=-16, pivot=(WALL + 0.028, y, PEG_Z))
    p.append(peg)
for y in (1.96, 3.74):
    p.append(tk.lathe('screw', [(0.0, 0.0), (0.008, 0.0), (0.007, 0.003), (0.0, 0.004)], (WALL + 0.028, y, PEG_Z), brass, c, segs=12, axis='x', resample=0))
tk.join(p, 'CoatRail')


def sew_on(name, ob, targets, size, material, lift=0.004):
    """Buttons placed where the cloth actually ended up, lying flat on it."""
    q = []
    for t in targets:
        pos, nrm = cloth.nearest(ob, t)
        b = tk.lathe('b', [(0.0, 0.0), (size, 0.0), (size * 1.08, size * 0.18), (size * 0.8, size * 0.34), (0.0, size * 0.3)], (0, 0, 0), material, c, segs=16, resample=0)
        rotq = V((0, 0, 1)).rotation_difference(nrm)
        for v in b.data.vertices:
            v.co = rotq @ v.co + pos + nrm * lift
        q.append(b)
    return tk.join(q, name) if q else None


def find_front(ob, y, z, reach=0.3):
    """A point on the garment's outer front near height z (the vertex furthest from the wall around (y, z))."""
    best = max((v for v in ob.data.vertices if abs(v.co.y - y) < reach and abs(v.co.z - z) < 0.03), key=lambda v: v.co.x, default=None)
    return tuple(best.co) if best else (WALL + 0.15, y, z)


if 'Jacket_Coat' in got:
    o = got['Jacket_Coat']
    y = PEGS['coat']
    sew_on('Jacket_Coat_Buttons', o, [find_front(o, y, 1.42 - 0.15 * i, 0.12) for i in range(4)], 0.014, horn)
if 'Jacket_Denim' in got:
    o = got['Jacket_Denim']
    y = PEGS['denim']
    sew_on('Jacket_Denim_Buttons', o, [find_front(o, y, 1.5 - 0.1 * i, 0.12) for i in range(4)], 0.009, brass)
if 'Jacket_Fleece' in got:
    o = got['Jacket_Fleece']
    y = PEGS['fleece']
    sew_on('Jacket_Fleece_Buttons', o, [find_front(o, y, 1.48 - 0.13 * i, 0.12) for i in range(3)], 0.016, horn)
if 'Jacket_Rain' in got:      # zip pull hanging at the bottom of the front edge
    o = got['Jacket_Rain']
    lowest = min(o.data.vertices, key=lambda v: v.co.z + abs(v.co.y - PEGS['rain']) * 0.5)
    zp = V(lowest.co) + V((0.012, 0, 0.05))
    q = [tk.box('slider', zp.x - 0.004, zp.y - 0.006, zp.z, zp.x + 0.004, zp.y + 0.006, zp.z + 0.018, steel, c, bevel=0.002, segs=1),
         tk.tube_path('pull', [zp + V((0, 0, 0.002)), zp + V((0.004, 0, -0.012)), zp + V((0.002, 0, -0.03))], 0.0025, steel, c, segs=6)]
    tk.join(q, 'Jacket_Rain_Zip')
if 'Jacket_Hoodie' in got:    # two drawstrings hanging from the hood's edge
    o = got['Jacket_Hoodie']
    y = PEGS['hoodie']
    q = []
    for sy in (-1, 1):
        a = V(find_front(o, y + sy * 0.04, 1.36, 0.05))
        pts = [a + V((0.006, 0, 0)), a + V((0.012, sy * 0.006, -0.08)), a + V((0.01, sy * 0.012, -0.17)), a + V((0.012, sy * 0.01, -0.25))]
        q.append(tk.tube_path('string', tk.densify(pts, 5), 0.0035, cream, c, segs=8))
        q.append(tk.lathe('aglet', [(0.0, 0.0), (0.0045, 0.002), (0.0045, 0.022), (0.0, 0.024)], tuple(pts[-1] - V((0, 0, 0.024))), steel, c, segs=10, resample=0))
    tk.join(q, 'Jacket_Hoodie_Strings')

if 'Bag' in got:
    bag = got['Bag']
    anchors = [V(a) for a in bag.get('anchors', [])]
    peg_pt = V((WALL + 0.1, PEGS['denim'], PEG_Z + 0.03))
    q = []
    for sy in (-1, 1):        # each handle is one loop: rim, up over the peg, back down to the rim
        ends = sorted([a for a in anchors if (a.y - PEGS['denim']) * sy > 0], key=lambda a: a.x)
        if len(ends) >= 2:
            a, b = ends[0], ends[-1]
            top = peg_pt + V((0, sy * 0.012, 0.012))
            q.append(tk.tube_path('handle', tk.densify([a, a.lerp(top, 0.6) + V((0, 0, 0.01)), top, b.lerp(top, 0.6) + V((0, 0, 0.01)), b], 6), 0.007, strap, c, segs=8))
    if q:
        tk.join(q, 'Bag_Straps')

baked = folds.bake([o for o in c.objects if o.type == 'MESH' and (o.name.startswith('Jacket_') and o.name.count('_') == 1 or o.name in ('Scarf', 'Bag'))])
print('hall assembled:', sorted(got), 'fold-shaded', baked)
