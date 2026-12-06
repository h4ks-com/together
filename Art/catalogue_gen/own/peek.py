import bpy, sys
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]
f, out, skip = a[0], a[1], a[2:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=f)
sc = bpy.context.scene
for o in list(sc.objects):
    if o.type == 'MESH' and any(o.name == s for s in skip):
        bpy.data.objects.remove(o, do_unlink=True)
lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
for o in sc.objects:
    if o.type != 'MESH': continue
    for c in o.bound_box:
        w = o.matrix_world @ Vector(c)
        lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
print('[own] bounds', [round(x, 3) for x in lo], [round(x, 3) for x in hi])
centre = (lo + hi) / 2; r = max(hi - lo) * 1.5
for k, d in enumerate([Vector((0.7, -0.95, 0.5)), Vector((-0.8, 0.9, 0.5))]):
    cam = bpy.data.objects.new('c%d' % k, bpy.data.cameras.new('c%d' % k))
    sc.collection.objects.link(cam); sc.camera = cam
    cam.location = centre + d * r
    cam.rotation_euler = (centre - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'; sc.display.shading.show_cavity = True
    sc.render.resolution_x = sc.render.resolution_y = 512
    sc.render.filepath = '%s_%d.png' % (out, k)
    bpy.ops.render.render(write_still=True)
