"""Brings downloaded free (CC0) models into the build catalogue (see cc0_fetch.js and cc0_items.json).

For each one: glTF in -> one object standing on the floor, centred -> triangles kept under a budget -> FBX in
Game/Assets/Art/Catalogue/<cat>/<id>.fbx, its colour picture(s) beside it in tex/, a 256 px catalogue picture in
Art/catalogue/final/<cat>/<id>.png, and its entry in Game/Assets/Art/Catalogue/catalogue.json (with 'textures':
which picture each material uses and how bright that picture is on average, which recolouring needs).

  blender -b --factory-startup -P cc0_import.py -- [category or id]
"""
import bpy, json, math, os, shutil, sys
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..'))
SRC = os.path.join(ROOT, 'Downloads_untrusted', 'polyhaven')
FINAL = os.path.join(ROOT, 'Art', 'catalogue', 'final')
OUT = os.path.join(ROOT, 'Game', 'Assets', 'Art', 'Catalogue')
BUDGET = 16000
spec = json.load(open(os.path.join(HERE, 'cc0_items.json'), encoding='utf-8'))
args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
only = args[0] if args else None

index_path = os.path.join(OUT, 'catalogue.json')
index = {i['id']: i for i in json.load(open(index_path, encoding='utf-8'))['items']} if os.path.exists(index_path) else {}


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def colour_picture(mat):
    """The picture wired into this material's base colour (None if it is a plain colour)."""
    if not mat or not mat.use_nodes:
        return None
    for n in mat.node_tree.nodes:
        if n.type == 'BSDF_PRINCIPLED':
            link = n.inputs['Base Color'].links
            node = link[0].from_node if link else None
            for _ in range(4):          # through any mix/separate nodes
                if node is None or node.type == 'TEX_IMAGE':
                    break
                ins = [i for i in node.inputs if i.links]
                node = ins[0].links[0].from_node if ins else None
            if node is not None and node.type == 'TEX_IMAGE' and node.image:
                return node.image
    return None


def mean_brightness(img):
    """Average brightness of a picture, in linear light (what the game's shader sees)."""
    small = img.copy()
    small.scale(48, 48)
    px = list(small.pixels)
    bpy.data.images.remove(small)
    total = 0.0
    n = len(px) // 4
    for i in range(n):
        r, g, b = (px[i * 4 + k] for k in range(3))
        if img.colorspace_settings.name == 'sRGB' and not img.is_float:
            r, g, b = (c ** 2.2 for c in (r, g, b))
        total += 0.2126 * r + 0.7152 * g + 0.0722 * b
    return max(0.02, total / max(n, 1))


done, failed = 0, []
for it in spec['items']:
    if only and it['cat'] != only and it['id'] != only:
        continue
    iid, cat = it['id'], it['cat']
    folder = os.path.join(SRC, it['src'])
    gltf = os.path.join(folder, it['src'] + '.gltf')
    try:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.gltf(filepath=gltf)
        sc, view = bpy.context.scene, bpy.context.view_layer
        obs = [o for o in sc.objects if o.type == 'MESH']
        if not obs:
            raise RuntimeError('no mesh')
        for o in sc.objects:
            o.select_set(o in obs)
        view.objects.active = obs[0]
        bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        if len(obs) > 1:
            bpy.ops.object.join()
        ob = view.objects.active
        for o in list(sc.objects):
            if o is not ob:
                bpy.data.objects.remove(o, do_unlink=True)
        ob.name = ob.data.name = iid

        cs = [Vector(c) for c in ob.bound_box]
        lo = Vector([min(c[i] for c in cs) for i in range(3)])
        hi = Vector([max(c[i] for c in cs) for i in range(3)])
        scale = float(it.get('scale', 1.0))
        shift = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
        for v in ob.data.vertices:
            v.co = (v.co - shift) * scale
        ob.data.update()
        dims = [round((hi[i] - lo[i]) * scale, 3) for i in range(3)]

        if ob.data.shape_keys:
            ob.shape_key_clear()
        before = tris(ob)
        if before > BUDGET:
            d = ob.modifiers.new('decimate', 'DECIMATE')
            d.ratio = BUDGET / before
            d.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=d.name)
        after = tris(ob)

        # materials: a name of our own, and the picture each one is painted with
        os.makedirs(os.path.join(OUT, cat, 'tex'), exist_ok=True)
        mats, textures = {}, {}
        for n, m in enumerate(ob.data.materials):
            if not m:
                continue
            name = 'cc0_%s_%d' % (iid, n) if len(ob.data.materials) > 1 else 'cc0_' + iid
            img = colour_picture(m)
            m.name = name
            c = m.diffuse_color
            mats[name] = '#FFFFFF' if img else '#%02X%02X%02X' % tuple(int(max(0, min(1, x)) ** (1 / 2.2) * 255) for x in c[:3])
            if img:
                src = bpy.path.abspath(img.filepath)
                ext = os.path.splitext(src)[1].lower() or '.jpg'
                tex = '%s%s%s' % (iid, '_%d' % n if len(ob.data.materials) > 1 else '', ext)
                shutil.copyfile(src, os.path.join(OUT, cat, 'tex', tex))
                textures[name] = dict(tex='Assets/Art/Catalogue/%s/tex/%s' % (cat, tex), lum=round(mean_brightness(img), 4))

        os.makedirs(os.path.join(OUT, cat), exist_ok=True)
        ob.select_set(True)
        bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, cat, iid + '.fbx'), use_selection=True, object_types={'MESH'},
                                 apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                                 mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='STRIP')

        # catalogue picture, in its own colours
        os.makedirs(os.path.join(FINAL, cat), exist_ok=True)
        cam = bpy.data.objects.new('thumb', bpy.data.cameras.new('thumb'))
        sc.collection.objects.link(cam)
        sc.camera = cam
        centre = Vector((0, 0, dims[2] / 2))
        r = max(dims) * 1.6
        cam.location = centre + Vector((r * 0.7, -r * 0.95, r * 0.55))
        cam.rotation_euler = (centre - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.engine = 'BLENDER_WORKBENCH'
        sc.display.shading.light = 'STUDIO'
        sc.display.shading.color_type = 'TEXTURE'
        sc.display.shading.show_cavity = True
        sc.render.film_transparent = True
        sc.render.resolution_x = sc.render.resolution_y = 256
        sc.render.filepath = os.path.join(FINAL, cat, iid + '.png')
        bpy.ops.render.render(write_still=True)

        index[iid] = dict(id=iid, cat=cat, name=it.get('name', iid), size=dims, tris=after, materials=mats, textures=textures,
                          fbx='Assets/Art/Catalogue/%s/%s.fbx' % (cat, iid), thumb='Art/catalogue/final/%s/%s.png' % (cat, iid),
                          source='Poly Haven: %s (CC0), by %s' % (it['src'], it.get('by', '')), recolour=bool(textures))
        if it.get('set'):
            index[iid]['set'] = it['set']
        done += 1
        print('[cc0] %s: %s m, %d triangles (was %d), %d materials, %d pictures' % (iid, dims, after, before, len(mats), len(textures)))
    except Exception as e:
        failed.append(iid)
        print('[cc0] FAILED %s: %s' % (iid, e))

with open(index_path, 'w', encoding='utf-8') as f:
    json.dump({'items': sorted(index.values(), key=lambda i: (i['cat'], i['id']))}, f, indent=1)
print('[cc0] DONE %d items (%d failed: %s), catalogue has %d' % (done, len(failed), ' '.join(failed), len(index)))
