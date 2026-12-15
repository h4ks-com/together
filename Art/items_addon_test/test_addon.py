"""Headless test of the Together items add-on (Tools_src/blender_addon/together_items).

  blender --background --factory-startup --python Art/items_addon_test/test_addon.py -- <out folder> [<game folder>]

Makes every template, checks it, exports it, reads the file back and checks what the game will look for is in it;
then marks a plain cube by hand with the operators (faces, a part, a seat, a space), takes marks off again, and
tries the check's fixes. Prints "[addon-test] ok/WRONG: ..." lines and "[addon-test] done: N wrong".
"""
import json
import os
import struct
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "..", "Tools_src", "blender_addon")))
import together_items as T      # noqa: E402
from together_items import check, export, templates  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(HERE, "out")
GAME = argv[1] if len(argv) > 1 else ""
os.makedirs(OUT, exist_ok=True)
if GAME:
    os.environ["TOGETHER_GAME_FOLDER"] = GAME

bad = 0


def say(ok, what):
    global bad
    if not ok:
        bad += 1
    print("[addon-test] %s: %s" % ("ok" if ok else "WRONG", what), flush=True)


def clear():
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    for m in list(bpy.data.meshes):
        bpy.data.meshes.remove(m)
    for m in list(bpy.data.materials):
        bpy.data.materials.remove(m)
    it = bpy.context.scene.together
    it.name = ""
    it.front = 'UNSET'
    it.issues.clear()


def read_glb(path):
    with open(path, "rb") as f:
        data = f.read()
    magic, version, length = struct.unpack_from("<4sII", data, 0)
    assert magic == b"glTF", "not a GLB"
    n, kind = struct.unpack_from("<I4s", data, 12)
    return json.loads(data[20:20 + n].decode("utf-8")), len(data)


T.register()
ctx = bpy.context

EXPECT = {
    'tv': {"roles": {"screen"}, "nodes": [], "placement": "surface"},
    'chair': {"roles": set(), "nodes": ["__at_seat"], "recolour": True, "placement": "floor"},
    'lamp': {"roles": {"light"}, "nodes": ["__at_light"], "light": True, "placement": "surface"},
    'mirror': {"roles": {"mirror"}, "nodes": [], "placement": "wall"},
    'cabinet': {"roles": set(), "nodes": ["__door", "__door__open", "__drawer", "__drawer__open",
                                            "__in_inside__of_drawer__lo", "__in_inside_2__lo", "__in_surface__hi"],
                "parts": 2, "placement": "floor"},
    'frame': {"roles": {"picture"}, "nodes": [], "placement": "surface"},
}

for kind, _, _ in templates.TEMPLATES:
    clear()
    templates.build(ctx, kind)
    issues = check.run(ctx)
    errors = [t for lv, t, *_ in issues if lv == 'ERROR']
    warns = [t for lv, t, *_ in issues if lv == 'WARNING']
    say(not errors, "%s: the check finds no problems%s" % (kind, "" if not errors else ": " + " | ".join(errors)))
    say(not warns, "%s: and no warnings%s" % (kind, "" if not warns else ": " + " | ".join(warns)))
    size_line = [t for lv, t, *_ in issues if t.startswith("Size:")]
    print("[addon-test]   %s %s" % (kind, size_line[0] if size_line else ""))
    before = {o.name for o in bpy.data.objects}
    path = os.path.join(OUT, export.file_name(ctx))
    meta = export.export(ctx, path)
    say({o.name for o in bpy.data.objects} == before, "%s: exporting left the scene as it was" % kind)
    gl, size = read_glb(path)
    names = [n.get("name", "") for n in gl.get("nodes", [])]
    extras = (gl.get("scenes") or [{}])[0].get("extras", {})
    facts = json.loads(extras.get("together_item", "{}"))
    say(facts.get("name") == meta["name"] and facts.get("format") == 1, "%s: the file carries its facts (%s, %s, %s)"
        % (kind, facts.get("name"), facts.get("category"), facts.get("placement")))
    say(facts.get("placement") == EXPECT[kind]["placement"], "%s: placement %s" % (kind, facts.get("placement")))
    say(set(facts.get("materials", {}).values()) == EXPECT[kind]["roles"],
        "%s: marked materials %s" % (kind, facts.get("materials")))
    for want in EXPECT[kind]["nodes"]:
        say(any(n.endswith(want) for n in names), "%s: has a node ending %s" % (kind, want))
    if EXPECT[kind].get("recolour"):
        say(len(facts.get("recolour", [])) > 0, "%s: recolourable %s" % (kind, facts.get("recolour")))
    if EXPECT[kind].get("light"):
        say("light" in facts, "%s: light %s" % (kind, facts.get("light")))
    if EXPECT[kind].get("parts"):
        say(len(facts.get("parts", [])) == EXPECT[kind]["parts"], "%s: parts %s" % (kind, facts.get("parts")))
    text = json.dumps(gl)
    say("export_dir" not in text and "last_export" not in text and OUT.replace("\\", "/") not in text.replace("\\\\", "/"),
        "%s: nothing of this computer (folders, settings) is in the file" % kind)
    say(not any("uri" in b for b in gl.get("buffers", [])) and not any("uri" in i for i in gl.get("images", [])),
        "%s: the file is self-contained" % kind)
    # every node's place is in metres, standing on the ground at the middle (glTF is y-up)
    lo_y = min((n["translation"][1] for n in gl["nodes"] if "translation" in n), default=0)
    say(lo_y > -0.01, "%s: nothing below the ground (lowest node %.3f)" % (kind, lo_y))
    say(size < 4 * 1024 * 1024, "%s: %d KB, %d triangles" % (kind, size // 1024, facts.get("tris", 0)))
    if GAME:
        to = export.send_to_game(ctx, path)
        say(os.path.exists(to), "%s: sent to %s" % (kind, to))

# ---------------------------------------------------------------- marking by hand
clear()
ctx.scene.together.name = "Test box"
bpy.ops.mesh.primitive_cube_add(size=0.5, location=(0, 0, 0.25))
cube = ctx.active_object
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='DESELECT')
bpy.ops.object.mode_set(mode='OBJECT')
front = min(cube.data.polygons, key=lambda p: p.normal.y)
front.select = True
bpy.ops.object.mode_set(mode='EDIT')
r = bpy.ops.together.mark_faces(role='SCREEN')
bpy.ops.object.mode_set(mode='OBJECT')
scr = [p for p in cube.data.polygons if cube.material_slots[p.material_index].material.together.role == 'SCREEN']
say(r == {'FINISHED'} and len(scr) == 1, "marking one face as a screen marks that face (%d)" % len(scr))
# a part from faces: the top face becomes a lid of its own
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='DESELECT')
bpy.ops.object.mode_set(mode='OBJECT')
top = max(cube.data.polygons, key=lambda p: p.normal.z)
top.select = True
bpy.ops.object.mode_set(mode='EDIT')
r = bpy.ops.together.mark_part(kind='lid')
lids = [o for o in bpy.data.objects if o.together.role == 'PART']
say(r == {'FINISHED'} and len(lids) == 1 and lids[0] != cube and lids[0].together.part_kind == 'lid',
    "faces marked as a lid become a part of their own")
# a seat and a space on the selection
for o in ctx.selected_objects:
    o.select_set(False)
cube.select_set(True)
ctx.view_layer.objects.active = cube
r1 = bpy.ops.together.mark_point(role='SEAT')
cube.select_set(True)
ctx.view_layer.objects.active = cube
r2 = bpy.ops.together.mark_space(role='INSIDE')
marks = [o for o in bpy.data.objects if o.type == 'EMPTY' and o.together.role in ('SEAT', 'INSIDE')]
say(r1 == {'FINISHED'} and r2 == {'FINISHED'} and len(marks) == 2, "a seat and an inside space are marked (%d)" % len(marks))
seat = next(o for o in marks if o.together.role == 'SEAT')
say(abs(seat.location.z - 0.5) < 0.01, "the seat is on top of the selection (%.2f)" % seat.location.z)
# the check: no front yet, and a stretched object
cube.scale = (1, 2, 1)
issues = check.run(ctx)
codes = [i[2] for i in issues]
say(any(c == 'front' for c in codes), "the check asks which way is the front")
say(any(c.startswith('apply:') for c in codes), "the check sees the unapplied scale")
cube.location.z += 0.3
issues = check.run(ctx)
say(any(i[2] == 'ground' and "floats" in i[1] for i in issues), "the check sees it floating above the ground")
check.store(ctx, issues)
bpy.ops.together.fix(code='*')
issues = check.run(ctx)
left = [i for i in issues if i[0] in ('ERROR', 'WARNING')]
say(not left, "fixing everything leaves nothing to fix%s" % ("" if not left else ": " + " | ".join(i[1] for i in left)))
# far too big (modelled in centimetres)
for o in [o for o in ctx.scene.objects if o.parent is None]:
    o.location *= 100
    o.scale *= 100
issues = check.run(ctx)
say(any(i[2] == 'scale:0.01' for i in issues), "a thing modelled in centimetres is caught and offered a fix")
check.apply_fix(ctx, 'scale:0.01')
issues = check.run(ctx)
say(not any(i[2].startswith('scale') for i in issues), "after the fix its size is right")
# taking marks off
for o in ctx.selected_objects:
    o.select_set(False)
cube.select_set(True)
seat.select_set(True)
ctx.view_layer.objects.active = cube
bpy.ops.together.unmark()
say(bpy.data.objects.get(seat.name) is None if False else not any(o.together.role == 'SEAT' for o in bpy.data.objects),
    "removing marks deletes the seat mark")
say(not any(cube.material_slots[p.material_index].material.together.role == 'SCREEN' for p in cube.data.polygons),
    "and gives the screen face an ordinary material again")
# exporting the hand-made one too
ctx.scene.together.front = '-Y'
path = os.path.join(OUT, "test_box.glb")
meta = export.export(ctx, path)
gl, _ = read_glb(path)
say(any(n.get("name", "").endswith("__lid__open") for n in gl["nodes"]), "the hand-made lid exports with its open pose")

T.unregister()
print("[addon-test] done: %d wrong" % bad, flush=True)
