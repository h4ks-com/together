"""Blender, in the background: tidies one generated model for the game's catalogue.

  blender -b --factory-startup -P post_item.py -- <in.glb|obj> <out folder> <id> <size m> <max faces> <status.json>

Joins it into one object, merges loose vertices, decimates to the face budget (only if it is over), scales its longest
side to the real size, puts the origin at the bottom centre (so it stands on the floor where it is placed), and saves
<id>.glb (textures packed in) and <id>.png (a small picture for the catalogue panel)."""
import bpy, json, os, sys, time
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
src, out_dir, iid, size, max_faces, status_path = argv[0], argv[1], argv[2], float(argv[3]), int(argv[4]), argv[5]
os.makedirs(out_dir, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
if src.lower().endswith(".obj"):
    bpy.ops.wm.obj_import(filepath=src)
else:
    bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
for o in bpy.context.scene.objects:
    o.select_set(o in meshes)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1:
    bpy.ops.object.join()
ob = bpy.context.view_layer.objects.active
bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
for o in list(bpy.context.scene.objects):
    if o != ob:
        bpy.data.objects.remove(o, do_unlink=True)

before = sum(len(p.vertices) - 2 for p in ob.data.polygons)
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.mesh.remove_doubles(threshold=0.0001)
bpy.ops.object.mode_set(mode="OBJECT")
tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
if tris > max_faces:
    d = ob.modifiers.new("decimate", "DECIMATE")
    d.ratio = max(0.01, max_faces / tris)
    d.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=d.name)
after = sum(len(p.vertices) - 2 for p in ob.data.polygons)
for p in ob.data.polygons:
    p.use_smooth = True

# real size, standing on the floor, centred
corners = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
lo = Vector([min(c[i] for c in corners) for i in range(3)])
hi = Vector([max(c[i] for c in corners) for i in range(3)])
longest = max(hi - lo)
s = size / longest if longest > 0 else 1.0
ob.scale = (s, s, s)
bpy.ops.object.transform_apply(scale=True)
corners = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
lo = Vector([min(c[i] for c in corners) for i in range(3)])
hi = Vector([max(c[i] for c in corners) for i in range(3)])
shift = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
for v in ob.data.vertices:
    v.co -= shift
ob.location = (0, 0, 0)
ob.name = iid
ob.data.name = iid
dims = [round(x, 3) for x in (hi - lo)]

glb = os.path.join(out_dir, iid + ".glb")
bpy.ops.export_scene.gltf(filepath=glb, export_format="GLB", use_selection=False, export_apply=True)

# a small picture of it for the catalogue
try:
    sc = bpy.context.scene
    cam_data = bpy.data.cameras.new("thumb")
    cam = bpy.data.objects.new("thumb", cam_data)
    sc.collection.objects.link(cam)
    sc.camera = cam
    centre = Vector((0, 0, dims[2] / 2))
    r = max(dims) * 1.55
    cam.location = centre + Vector((r * 0.75, -r * 0.95, r * 0.55))
    cam.rotation_euler = (centre - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam_data.lens = 50
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "TEXTURE"
    sc.render.film_transparent = True
    sc.render.resolution_x = sc.render.resolution_y = 256
    sc.render.filepath = os.path.join(out_dir, iid + ".png")
    bpy.ops.render.render(write_still=True)
except Exception as e:
    print("thumbnail failed:", e)

# report back
for _ in range(20):
    try:
        with open(status_path, encoding="utf-8") as f:
            status = json.load(f)
        entry = status.get(iid, {})
        entry.update({"state": "posted", "final": glb, "faces": after, "faces_before": before, "size": dims})
        status[iid] = entry
        tmp = status_path + "." + iid + ".tmp"
        with open(tmp, "w", encoding="utf-8") as f:
            json.dump(status, f, indent=1)
        os.replace(tmp, status_path)
        break
    except Exception:
        time.sleep(0.5)
print(f"[post] {iid}: {before} -> {after} triangles, size {dims}")
