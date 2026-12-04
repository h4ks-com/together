"""Writes every mesh object's name, collection path and world bounds to a JSON file (no changes made).
Run: blender -b apartment.blend -P tools/dump_objects.py -- out.json"""
import bpy, json, sys
from mathutils import Vector
out = sys.argv[sys.argv.index('--') + 1]
def path_of(ob):
    for c in bpy.data.collections:
        if ob.name in c.objects:
            p = [c.name]
            par = c
            while True:
                up = next((x for x in bpy.data.collections if par.name in x.children), None)
                if not up: break
                p.insert(0, up.name); par = up
            return p
    return []
rows = []
for ob in bpy.data.objects:
    if ob.type != 'MESH' or not ob.users_collection: continue
    if not any(sc for sc in bpy.data.scenes if ob.name in sc.objects): continue
    cs = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    lo = [min(v[i] for v in cs) for i in range(3)]; hi = [max(v[i] for v in cs) for i in range(3)]
    rows.append({'n': ob.name, 'p': path_of(ob), 'lo': [round(x, 3) for x in lo], 'hi': [round(x, 3) for x in hi],
                 'm': [m.name for m in ob.data.materials if m], 'loc': [round(x, 3) for x in ob.location]})
json.dump(rows, open(out, 'w'), indent=0)
print('dumped', len(rows))
