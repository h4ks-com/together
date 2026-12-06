import bpy, sys
from mathutils import Vector
for f in sys.argv[sys.argv.index('--') + 1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=f)
    obs = [o for o in bpy.context.scene.objects]
    lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3); tris = 0
    for o in obs:
        if o.type != 'MESH': continue
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    print('[own] %s: %d objects, %d tris, size %s, lo %s' % (f.split('\\')[-1].split('/')[-1], len(obs), tris, [round(x, 3) for x in hi - lo], [round(x, 3) for x in lo]))
    print('[own]  mats:', sorted({m.name for o in obs if o.type == 'MESH' for m in o.data.materials if m})[:40])
    print('[own]  images:', [(i.name, tuple(i.size)) for i in bpy.data.images][:12])
    print('[own]  tree:', [(o.name, o.parent.name if o.parent else None, o.type) for o in obs][:70])
    print('[own]  anims:', [a.name for a in bpy.data.actions][:10])
