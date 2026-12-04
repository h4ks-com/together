"""Export the apartment to Unity: Apartment.fbx (hard, lightmapped geometry), Apartment_Soft.fbx (draped cloth, which
is too dense to unwrap and is lit from probes plus its own fold shading), and a JSON manifest."""
import bpy, json, os

OUT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Game", "Assets", "Art", "Apartment"))
os.makedirs(OUT, exist_ok=True)
sc = bpy.data.scenes["Together_Apartment"]
SOFT_COLLECTIONS = ('Slice_Hall_Cloth', 'Slice_Living_Soft', 'Slice_Rest_Soft')
HARD_IN_SOFT = ('CoatRail', 'Curtain_Rings', 'Curtain_Rings_Rest', 'Jacket_Rain_Zip')


def path_of(ob):
    def find(coll, trail):
        if ob.name in coll.objects:
            return trail + [coll.name]
        for ch in coll.children:
            r = find(ch, trail + [coll.name])
            if r:
                return r
        return None
    r = find(sc.collection, [])
    return r[1:] if r else []


objs = [o for o in sc.objects if o.type == 'MESH' and 'PreviewRig' not in path_of(o)]
manifest = {'objects': {}, 'materials': {}}
soft, hard = [], []
for o in objs:
    p = path_of(o)
    is_soft = any(c in p for c in SOFT_COLLECTIONS) and o.name not in HARD_IN_SOFT and '_Buttons' not in o.name and len(o.data.polygons) > 1500
    (soft if is_soft else hard).append(o)
    manifest['objects'][o.name] = {'path': p, 'pivot': list(o.location), 'soft': is_soft}
    for m in o.data.materials:
        if m and m.name not in manifest['materials']:
            manifest['materials'][m.name] = {
                'hex': m.get('tg_hex', '#FFFFFF'), 'paint': m.get('tg_paint', 0.0), 'emit': m.get('tg_emit', ''),
                'emitStrength': m.get('tg_emit_strength', 0.0), 'rough': m.get('tg_rough', 0.9)}
with open(os.path.join(OUT, 'apartment.json'), 'w') as f:
    json.dump(manifest, f, indent=1)


def export(group, name):
    for o in bpy.context.view_layer.objects:
        if o is not None:
            o.select_set(False)
    for o in group:
        o.hide_render = False
        o.select_set(True)
    bpy.context.view_layer.objects.active = group[0]
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, name), use_selection=True, object_types={'MESH'},
        apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        mesh_smooth_type='FACE', use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False, path_mode='STRIP', colors_type='SRGB')
    print('exported %s: %d objects, %d polys' % (name, len(group), sum(len(o.data.polygons) for o in group)))


export(hard, 'Apartment.fbx')
if soft:
    export(soft, 'Apartment_Soft.fbx')
