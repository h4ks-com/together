"""Renders a finished catalogue model with its moving parts open (to check hinges, slides and what is inside):
   blender -b --factory-startup -P open_view.py -- <cat> <id> [amount 0..1]
Writes Art/catalogue/final/<cat>/closeups/<id>_open.png and prints where each part goes."""
import bpy, sys, os, math
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
args = sys.argv[sys.argv.index('--') + 1:]
cat, iid = args[0], args[1]
amount = float(args[2]) if len(args) > 2 else 1.0
folder = os.path.normpath(os.path.join(HERE, '..', 'catalogue', 'final', cat))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.join(folder, iid + '.glb'))
sc = bpy.context.scene
obs = {o.name: o for o in sc.objects}
for name, o in obs.items():
    if o.type == 'MESH' and '__' in name and (name + '__open') in obs:
        e = obs[name + '__open']
        a = o.matrix_world.copy(); b = e.matrix_world.copy()
        c0 = sum((o.matrix_world @ Vector(c) for c in o.bound_box), Vector()) / 8
        o.matrix_world = a.lerp(b, amount)
        bpy.context.view_layer.update()
        c1 = sum((o.matrix_world @ Vector(c) for c in o.bound_box), Vector()) / 8
        print('[open] %s: its middle goes from (%.2f, %.2f, %.2f) to (%.2f, %.2f, %.2f)' % (name.split('__', 1)[1], *c0, *c1))
for name, o in obs.items():
    if o.type == 'EMPTY' and '__in_' in name and name.endswith('__lo'):
        hi = obs.get(name[:-4] + '__hi')
        if hi:
            print('[open] space %s: %.2f x %.2f x %.2f m' % (name.split('__in_', 1)[1][:-4], *[abs(a - b) for a, b in zip(hi.matrix_world.translation, o.matrix_world.translation)]))
lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
for o in sc.objects:
    if o.type != 'MESH' or '__' in o.name: continue
    for c in o.bound_box:
        w = o.matrix_world @ Vector(c)
        for i in range(3): lo[i] = min(lo[i], w[i]); hi[i] = max(hi[i], w[i])
centre = (lo + hi) / 2; r = max(hi - lo) * 1.5
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
cam.location = centre + Vector((-0.55, -1.0, 0.35)).normalized() * r
cam.rotation_euler = (centre + Vector((0, -0.15, 0)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'; sc.display.shading.show_cavity = True
sc.render.film_transparent = False
sc.render.resolution_x, sc.render.resolution_y = 1000, 1100
out = os.path.join(folder, 'closeups', iid + '_open.png')
sc.render.filepath = out
bpy.ops.render.render(write_still=True)
print('[open] picture', out)
