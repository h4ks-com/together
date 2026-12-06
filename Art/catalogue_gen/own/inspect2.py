import bpy, sys
from mathutils import Vector
f = sys.argv[sys.argv.index('--') + 1]
names = sys.argv[sys.argv.index('--') + 2:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=f)
for o in bpy.context.scene.objects:
    if o.type == 'MESH' and (not names or any(o.name.startswith(n) for n in names)):
        cs = [o.matrix_world @ Vector(c) for c in o.bound_box]
        lo = [round(min(c[i] for c in cs), 3) for i in range(3)]; hi = [round(max(c[i] for c in cs), 3) for i in range(3)]
        print('[own]', o.name, lo, hi, [m.name for m in o.data.materials])
