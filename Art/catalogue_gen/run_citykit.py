"""Builds many citykit ids in one Blender:  blender -b --factory-startup -P run_citykit.py -- <ids or a style name>
Checks each before export (nothing below z = 0, wall parts within x +-1.5 and their height, no loose geometry) and
prints one line per id: CHECK <id> ok|<problems>, then cat_kit's DONE line."""
import os, sys
os.environ['KIT_NOSCALE'] = '1'
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import cat_kit as K
import citykit
import mk_citykit

args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
want = []
for a in args:
    want += [i[0] for i in mk_citykit.ids(a)] if a in mk_citykit.STYLES else [a]


def check(iid):
    probs = []
    lo = [1e9] * 3
    hi = [-1e9] * 3
    loose = 0
    for o in bpy.context.scene.objects:
        if o.type != 'MESH':
            continue
        me = o.data
        used = set()
        for p in me.polygons:
            used.update(p.vertices)
        loose += len(me.vertices) - len(used)
        for v in me.vertices:
            w = o.matrix_world @ v.co
            for i in range(3):
                lo[i] = min(lo[i], w[i]); hi[i] = max(hi[i], w[i])
    part = iid.split('_', 2)[2].replace('_far', '')
    if lo[2] < -1e-4:
        probs.append('below z0 %.3f' % lo[2])
    if loose:
        probs.append('%d loose verts' % loose)
    if part[:2] in ('g_', 'u_') and 'corner' not in part:
        h = 4.0 if part.startswith('g_') else 3.2
        if lo[0] < -1.5001 or hi[0] > 1.5001:
            probs.append('x %.3f..%.3f' % (lo[0], hi[0]))
        if hi[2] > h + 1e-4:
            probs.append('top %.3f' % hi[2])
        if lo[1] < -1.3001 or hi[1] > 0.2501:
            probs.append('y %.3f..%.3f' % (lo[1], hi[1]))
    if 'corner' in part and part != 'top_corner' and (hi[0] > 0.3501 or hi[1] > 0.3501):
        probs.append('corner reach %.3f %.3f' % (hi[0], hi[1]))
    if part.startswith('top') and hi[2] > 1.4001:
        probs.append('top height %.3f' % hi[2])
    print('CHECK %s %s  x %.2f..%.2f y %.2f..%.2f z %.2f..%.2f' % (iid, '; '.join(probs) or 'ok', lo[0], hi[0], lo[1], hi[1], lo[2], hi[2]))


for iid in want:
    try:
        K.start(iid)
        K._MARKS.clear(); K._PARTS.clear(); K._PIECES.clear(); K._INSIDES.clear(); K._CENTRE[0] = None
        citykit.build(iid)
        check(iid)
        K.finish()
    except Exception as e:
        import traceback
        traceback.print_exc()
        print('FAILED', iid, e)
