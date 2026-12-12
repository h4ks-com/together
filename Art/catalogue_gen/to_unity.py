"""Converts finished catalogue models (Art/catalogue/final/<cat>/<id>.glb) into FBX files the game imports, in
Game/Assets/Art/Catalogue/<cat>/<id>.fbx, with a catalogue.json listing every item (category, size, materials and
their colours) for the game's catalogue and material set-up.

  blender -b --factory-startup -P to_unity.py [-- id1 id2 ...]      (no ids: every finished item)"""
import bpy, json, os, shutil, sys

HERE = os.path.dirname(os.path.abspath(__file__))
LABELS = os.path.join(HERE, 'labels')
FINAL = os.path.normpath(os.path.join(HERE, '..', 'catalogue', 'final'))
OUT = os.path.normpath(os.path.join(HERE, '..', '..', 'Game', 'Assets', 'Art', 'Catalogue'))
ITEMS = {i['id']: i for i in json.load(open(os.path.join(HERE, 'items.json'), encoding='utf-8'))['items']}
want = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []

index_path = os.path.join(OUT, 'catalogue.json')
index = {}
if os.path.exists(index_path):
    index = {i['id']: i for i in json.load(open(index_path, encoding='utf-8'))['items']}

done = 0
for cat in sorted(os.listdir(FINAL)):
    folder = os.path.join(FINAL, cat)
    if not os.path.isdir(folder):
        continue
    for f in sorted(os.listdir(folder)):
        if not f.endswith('.glb'):
            continue
        iid = f[:-4]
        if want and iid not in want:
            continue
        meta_path = os.path.join(folder, iid + '.json')
        meta = json.load(open(meta_path, encoding='utf-8')) if os.path.exists(meta_path) else {}
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.gltf(filepath=os.path.join(folder, f))
        obs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
        if not obs:
            print('[to_unity] nothing in', f)
            continue
        # moving parts ('<id>__door') stay objects of their own, with the empties that say where they open to
        body = [o for o in obs if '__' not in o.name]
        if not body:
            body = obs[:1]
        for o in bpy.context.scene.objects:
            o.select_set(o in body)
        bpy.context.view_layer.objects.active = body[0]
        if len(body) > 1:
            bpy.ops.object.join()
        ob = bpy.context.view_layer.objects.active
        ob.name = ob.data.name = iid
        extra = [o for o in bpy.context.scene.objects if o is not ob and '__' in o.name and o.type in ('MESH', 'EMPTY')]
        for o in bpy.context.scene.objects:
            o.select_set(o is ob or o in extra)
        os.makedirs(os.path.join(OUT, cat), exist_ok=True)
        bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, cat, iid + '.fbx'), use_selection=True, object_types={'MESH', 'EMPTY'},
                                 apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                                 mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
        mats = meta.get('materials') or {}
        # glTF import names materials as they were; keep the colour the kit recorded (base colour as a fallback)
        for m in [m for o in [ob] + [e for e in extra if e.type == 'MESH'] for m in o.data.materials]:
            if m and m.name not in mats:
                c = m.diffuse_color
                mats[m.name] = '#%02X%02X%02X' % tuple(int(max(0, min(1, x)) ** (1 / 2.2) * 255) for x in c[:3])
        it = ITEMS.get(iid, {})
        index[iid] = dict(id=iid, cat=cat, name=it.get('p', iid), size=meta.get('size'), tris=meta.get('tris'),
                          materials=mats, fbx='Assets/Art/Catalogue/%s/%s.fbx' % (cat, iid),
                          thumb='Art/catalogue/final/%s/%s.png' % (cat, iid))     # from the project folder
        if it.get('set'):
            index[iid]['set'] = it['set']      # the collection it belongs to (china, brazil, russia)
        if meta.get('parts'):
            index[iid]['parts'] = meta['parts']
            index[iid]['insides'] = meta.get('insides', [])
        if iid.startswith('curtains_cloth'):
            index[iid]['recolour'] = True      # plain cloth: takes the catalogue's colours
        # printed packaging: a 'label_<x>' material shows labels/<x>.png (copied in beside the model, with its brightness)
        pics = {}
        for name in list(mats):
            if not name.startswith('label_'):
                continue
            src = os.path.join(LABELS, name[6:].split('.')[0] + '.png')
            if not os.path.exists(src):
                print('[to_unity] %s: no picture for %s' % (iid, name))
                continue
            tex_dir = os.path.join(OUT, cat, 'tex')
            os.makedirs(tex_dir, exist_ok=True)
            dst = os.path.join(tex_dir, name + '.png')
            shutil.copyfile(src, dst)
            img = bpy.data.images.load(src, check_existing=False)
            px = list(img.pixels)
            n = len(px) // 4
            step = max(1, n // 4096)
            # (average brightness in linear light, which is what the game's shader sees)
            lum = sum(0.2126 * px[i * 4] ** 2.2 + 0.7152 * px[i * 4 + 1] ** 2.2 + 0.0722 * px[i * 4 + 2] ** 2.2 for i in range(0, n, step)) / max(1, len(range(0, n, step)))
            bpy.data.images.remove(img)
            pics[name] = dict(tex='Assets/Art/Catalogue/%s/tex/%s.png' % (cat, name), lum=round(lum, 4))
            mats[name] = '#FFFFFF'
        if pics:
            index[iid]['textures'] = pics
        done += 1
        print('[to_unity] %s -> %s' % (iid, cat))

os.makedirs(OUT, exist_ok=True)
with open(index_path, 'w', encoding='utf-8') as f:
    json.dump({'items': sorted(index.values(), key=lambda i: (i['cat'], i['id']))}, f, indent=1)
print('[to_unity] DONE %d items, catalogue has %d' % (done, len(index)))
