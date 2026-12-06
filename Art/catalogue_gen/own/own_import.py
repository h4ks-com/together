"""Brings the project owner's own models (made for an earlier project of theirs) into the build catalogue.

  blender -b --factory-startup -P own_import.py -- <folder with her .glb files> [peek folder]

Only their own modelling is taken: anything listed under 'skip' for a model is left behind.
Materials become the house's painted kind: screens -> pc_screen (they light up and mirror the TV), RGB parts ->
rgb_glow (they cycle colour), glass -> glass_clear, everything else a flat painted colour of its own.
"""
import bpy, json, os, sys
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..', '..'))
FINAL = os.path.join(ROOT, 'Art', 'catalogue', 'final')
OUT = os.path.join(ROOT, 'Game', 'Assets', 'Art', 'Catalogue')
args = sys.argv[sys.argv.index('--') + 1:]
SRC = args[0]

ITEMS = [
    dict(id='monitor_wall_arm', file='monitor.glb', cat='electronics', name='Ultrawide monitor on a wall arm', budget=14000),
    dict(id='keyboard_rgb', file='rgb.glb', cat='electronics', name='RGB keyboard', budget=30000, keep=lambda c: c.x < 0.25),
    dict(id='mouse_rgb', file='rgb.glb', cat='electronics', name='RGB mouse', budget=8000, keep=lambda c: c.x >= 0.25),
    dict(id='gaming_pc_glass', file='gamer.glb', cat='electronics', name='Gaming PC, glass side', budget=20000, skip=('PCBox', 'PCBoxPower'), scale=0.8),
]


def hex_of(m):
    c = m.diffuse_color
    if m.use_nodes:
        for n in m.node_tree.nodes:
            if n.type == 'BSDF_PRINCIPLED':
                c = n.inputs['Base Color'].default_value
    return '#%02X%02X%02X' % tuple(int(max(0, min(1, x)) ** (1 / 2.2) * 255) for x in c[:3])


def our_name(iid, m):
    n = m.name.split('.')[0]
    low = n.lower()
    if 'screen' in low:
        return 'pc_screen', '#3A4A6B'
    if 'rgb' in low:
        return 'rgb_glow', '#FF7AD9'
    if 'glass' in low:
        return 'glass_clear', '#DDEEFF'
    return 'own_' + low, hex_of(m)


index_path = os.path.join(OUT, 'catalogue.json')
index = {i['id']: i for i in json.load(open(index_path, encoding='utf-8'))['items']}
for it in ITEMS:
    iid, cat = it['id'], it['cat']
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC, it['file']))
    sc, view = bpy.context.scene, bpy.context.view_layer
    meshes = [o for o in sc.objects if o.type == 'MESH']
    for o in sc.objects:
        o.select_set(o in meshes)
    view.objects.active = meshes[0]
    bpy.ops.object.make_single_user(object=True, obdata=True)
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    keep = []
    for o in meshes:
        centre = sum((Vector(c) for c in o.bound_box), Vector()) / 8
        if o.name in it.get('skip', ()) or ('keep' in it and not it['keep'](centre)):
            bpy.data.objects.remove(o, do_unlink=True)
        else:
            keep.append(o)
    for o in list(sc.objects):
        if o.type != 'MESH':
            bpy.data.objects.remove(o, do_unlink=True)
    mats = {}
    for o in keep:
        for slot in o.material_slots:
            if slot.material:
                name, hx = our_name(iid, slot.material)
                m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
                mats[name] = hx
                slot.material = m
    for o in sc.objects:
        o.select_set(o in keep)
    view.objects.active = keep[0]
    if len(keep) > 1:
        bpy.ops.object.join()
    ob = view.objects.active
    ob.name = ob.data.name = iid
    cs = [Vector(c) for c in ob.bound_box]
    lo = Vector([min(c[i] for c in cs) for i in range(3)]); hi = Vector([max(c[i] for c in cs) for i in range(3)])
    s = it.get('scale', 1.0)
    shift = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    for v in ob.data.vertices:
        v.co = (v.co - shift) * s
    ob.data.update()
    dims = [round((hi[i] - lo[i]) * s, 3) for i in range(3)]
    before = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    if before > it['budget']:
        d = ob.modifiers.new('decimate', 'DECIMATE'); d.ratio = it['budget'] / before; d.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=d.name)
    after = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    os.makedirs(os.path.join(OUT, cat), exist_ok=True)
    ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, cat, iid + '.fbx'), use_selection=True, object_types={'MESH'},
                             apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
    # catalogue picture (flat colours shown from the names' colours)
    for name, hx in mats.items():
        h = hx.lstrip('#'); bpy.data.materials[name].diffuse_color = tuple((int(h[i:i + 2], 16) / 255) ** 2.2 for i in (0, 2, 4)) + (1,)
    os.makedirs(os.path.join(FINAL, cat), exist_ok=True)
    centre = Vector((0, 0, dims[2] / 2)); r = max(dims) * 1.6
    shots = [(os.path.join(FINAL, cat, iid + '.png'), Vector((0.7, -0.95, 0.55)), 256)]
    if len(args) > 1:
        shots += [(os.path.join(args[1], iid + '_a.png'), Vector((0.7, -0.95, 0.55)), 512), (os.path.join(args[1], iid + '_b.png'), Vector((-0.9, 0.7, 0.4)), 512)]
    for path, d, res in shots:
        cam = bpy.data.objects.new('thumb', bpy.data.cameras.new('thumb'))
        sc.collection.objects.link(cam); sc.camera = cam
        cam.location = centre + d * r
        cam.rotation_euler = (centre - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.engine = 'BLENDER_WORKBENCH'
        sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'; sc.display.shading.show_cavity = True
        sc.render.film_transparent = True
        sc.render.resolution_x = sc.render.resolution_y = res
        sc.render.filepath = path
        bpy.ops.render.render(write_still=True)
    index[iid] = dict(id=iid, cat=cat, name=it['name'], size=dims, tris=after, materials=mats,
                      fbx='Assets/Art/Catalogue/%s/%s.fbx' % (cat, iid), thumb='Art/catalogue/final/%s/%s.png' % (cat, iid),
                      made_by='the project owner')
    print('[own] %s: %s m, %d triangles (was %d), materials %s' % (iid, dims, after, before, sorted(mats)))
with open(index_path, 'w', encoding='utf-8') as f:
    json.dump({'items': sorted(index.values(), key=lambda i: (i['cat'], i['id']))}, f, indent=1)
print('[own] DONE')
