"""Headless job: drapes everything on the hall rail and writes it to out/rail.blend (and a preview image).
Run:  blender -b apartment.blend -P job_rail.py -- [names...]
It opens the apartment only to borrow the room for the preview; it never saves that file."""
import bpy, sys, os, time, math

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.append(HERE)
import tk, cloth, garments
from garments import Spec

only = [a for a in sys.argv[sys.argv.index('--') + 1:]] if '--' in sys.argv else []
if bpy.context.window:
    bpy.context.window.scene = bpy.data.scenes['Together_Apartment']
sc = bpy.data.scenes['Together_Apartment']
M = tk.mat
V = tk.Vector
c = tk.col('Rail_Out')
old = bpy.data.collections.get('Slice_Hall_Cloth')
if old:
    for o in old.objects:
        o.hide_render = True
for n in ('Coat', 'Coat_Short', 'Bag', 'Scarf', 'CoatRail', 'KeyHooks'):
    o = bpy.data.objects.get(n)
    if o:
        o.hide_render = True

WALL, PEG_Z = 6.08, 1.74
PEGS = {'fleece': 2.05, 'coat': 2.44, 'hoodie': 2.9, 'rain': 3.28, 'denim': 3.64}
T0 = time.time()


def log(msg):
    print('[rail] %5.0fs  %s' % (time.time() - T0, msg), flush=True)


tmp = [cloth.collider(tk.box('tmp_wall', WALL - 0.3, 1.5, 0, WALL + 0.012, 4.4, 2.8, None, c))]
for y in PEGS.values():
    tmp.append(cloth.collider(tk.rod('tmp_peg', (WALL, y, PEG_Z), (WALL + 0.1, y, PEG_Z + 0.028), 0.016, None, c, segs=12), 0.004))
    tmp.append(cloth.collider(tk.blob('tmp_knob', (WALL + 0.108, y, PEG_Z + 0.032), (0.022, 0.022, 0.022), None, c, segs=12, rings=8), 0.004))

MATS = {
    'coat': ('#C98B7A', '#9E6253', '#B77A69', '#F2DCC4'),
    'hoodie': ('#E8B64C', '#C9963A', '#DBA640', '#F6E7C0'),
    'rain': ('#5FA8A0', '#3E7F7A', '#4F958E', '#D9EEE9'),
    'fleece': ('#E9D8BF', '#C9A77E', '#DDC7A6', '#F6EFE2'),
    'denim': ('#5B6FA3', '#F2DCC4', '#4D5E94', '#8E9BC4'),
}
SPECS = {
    # long wool coat with a collar: heavy, holds broad folds
    'coat': Spec(sleeve_slope=1.4, length=0.98, flare=0.1, collar=0.055, pockets='patch', thickness=0.012, mass=0.42, bending=2.6, stiffness=12),
    # pullover hoodie: soft, ribbed cuffs and hem, kangaroo pocket, hung by its hood
    'hoodie': Spec(sleeve_slope=1.4, length=0.64, flare=0.03, hood=0.34, hood_width=0.2, open_front=False, pockets='kangaroo', cuff=0.06, hem=0.06, thickness=0.012, mass=0.33, bending=1.6, stiffness=12),
    # thin rain shell: light and crisp, zip front, hood
    'rain': Spec(sleeve_slope=1.4, length=0.74, flare=0.07, hood=0.33, hood_width=0.2, pockets=None, cuff=0.03, hem=0.03, placket=0.018, thickness=0.005, mass=0.2, bending=1.2, stiffness=14),
    # teddy fleece: thick and short with a big collar
    'fleece': Spec(sleeve_slope=1.4, length=0.62, flare=0.05, collar=0.07, pockets='patch', cuff=0.04, hem=0.04, thickness=0.02, mass=0.45, bending=1.1, stiffness=12, cell=0.018),
    # denim jacket: short and stiff, cream rib collar and cuffs
    'denim': Spec(sleeve_slope=1.4, length=0.56, flare=0.02, collar=0.05, pockets='patch', cuff=0.055, hem=0.055, thickness=0.008, mass=0.45, bending=1.5, stiffness=12),
}
ORDER = ['fleece', 'coat', 'hoodie', 'rain', 'denim']


def mats(name):
    a, b, p, l = MATS[name]
    return [M('jacket_%s' % name, a, paint=0.06, scale=6), M('jacket_%s_trim' % name, b, paint=0.05, scale=6),
            M('jacket_%s_pocket' % name, p, paint=0.05, scale=6)], M('jacket_%s_lining' % name, l, paint=0.04, scale=6)


done = []
for name in ORDER:
    if only and name not in only:
        continue
    s = SPECS[name]
    y = PEGS[name]
    ms, lining = mats(name)
    z = PEG_Z + 0.03 - (s.hood if s.hood else 0.0) + (0.0 if s.hood else 0.0)
    g = garments.cut_and_sew('Jacket_' + name.capitalize(), s, (WALL + 0.07, y, z), (0, 1, 0), (1, 0, 0), c, ms)
    if s.hood:      # hung by the crown of the hood
        n = garments.pin_where(g, lambda fr, u, d: (not fr) and d < -s.hood + 0.08 and abs(u) < 0.06)
    else:           # hung by the loop at the back of the collar
        n = garments.pin_where(g, lambda fr, u, d: (not fr) and abs(u) < 0.065 and 0 <= d < 0.1)
    log('%s: %d verts, %d seams, %d held' % (name, len(g.data.vertices), g['seams'], n))
    garments.drape(g, s, 240)
    # a light copy stays behind as an obstacle for whatever is hung next
    ghost = g.copy()
    ghost.data = g.data.copy()
    ghost.name = 'tmp_ghost_' + name
    c.objects.link(ghost)
    tmp.append(cloth.collider(ghost, s.thickness + 0.004))
    garments.tailor(g, s, lining)
    done.append(g)
    log('%s done: %d polys, came to rest at frame %s, hangs %.2f m' % (name, len(g.data.polygons), g.get('settled_at'), max(v.co.z for v in g.data.vertices) - min(v.co.z for v in g.data.vertices)))

extras = []
if not only or 'scarf' in only:
    sage = M('fabric_sage', '#99BB77', paint=0.07, scale=6)
    cream = M('fabric_cream', '#F2DCC4', paint=0.06, scale=6)
    NU, NV = 12, 100
    y = PEGS['coat']
    scarf = cloth.panel('Scarf', (WALL + 0.085, y, PEG_Z + 0.075), (1, 0, 0), (0, 1, 0), 0.15, 1.55, NU, NV, c,
                        pin=lambda i, j: abs(j - 46) <= 1 and 3 <= i <= 9, material=sage,
                        stripe=lambda i, j: j in (3, 4, 7, 8, NV - 5, NV - 4, NV - 9, NV - 8), stripe_material=cream)
    cloth.simulate([scarf], frames=110, bending=0.12, mass=0.2, stiffness=3.0)
    cloth.finish(scarf, 0.01)
    extras.append(scarf)
    log('scarf done')

if not only or 'tote' in only:
    canvas = M('fabric_canvas', '#EFE3CC', paint=0.05, scale=7)
    ty, tz = PEGS['denim'], 1.2
    tcx = WALL + 0.16
    rings = [((tcx, ty, tz - 0.36), 0.004, 0.14, 0), ((tcx, ty, tz - 0.355), 0.05, 0.165, 0)]
    for i in range(1, 17):
        rings.append(((tcx, ty, tz - 0.355 + 0.355 * i / 16), 0.055, 0.17, 0))
    tote = cloth.tube('Bag', rings, c, n=44, pin_rings=(), material=canvas)
    vg = tote.vertex_groups['pin']
    rim = max(v.co.z for v in tote.data.vertices)
    anchors = []
    for v in tote.data.vertices:
        if abs(v.co.z - rim) < 1e-4 and abs(abs(v.co.y - ty) - 0.085) < 0.012:
            vg.add([v.index], 1.0, 'REPLACE')
            anchors.append(tuple(v.co))
    cloth.simulate([tote], frames=60, bending=1.2, mass=0.35, stiffness=6.0)
    cloth.finish(tote, 0.006)
    tote['anchors'] = [list(a) for a in anchors]
    extras.append(tote)
    log('tote done')

for o in tmp:
    me = o.data
    bpy.data.objects.remove(o, do_unlink=True)
    if me.users == 0:
        bpy.data.meshes.remove(me)

os.makedirs(os.path.join(HERE, 'out'), exist_ok=True)
lib = os.path.join(HERE, 'out', 'rail.blend' if not only else 'rail_%s.blend' % '_'.join(only))
bpy.data.libraries.write(lib, set(done + extras), fake_user=True)
log('wrote ' + lib)
try:
    tk.preview(os.path.join(HERE, '..', 'previews', 'rail_job.png'), (8.1, 3.1, 1.3), (6.15, 2.85, 1.2), lens=26, res=(1500, 900))
    log('preview written')
except Exception as e:
    log('preview failed: %r' % e)
