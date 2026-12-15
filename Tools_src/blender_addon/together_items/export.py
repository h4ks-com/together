"""Exporting the item as one .glb the game reads.

Everything is done on copies: each object with its modifiers applied, turned so the item's front faces -Y, its origin
at the bottom centre. The marks become what the game looks for (the same as the game's own catalogue models):
  - opening parts: an object '<item>__<part>' with its origin on the hinge, and an empty '<item>__<part>__open' where
    the part is when open
  - points: empties '<item>__at_seat', '<item>__at_grip', '<item>__at_light' (a seat's empty faces the way a sitter faces)
  - spaces: pairs of empties '<item>__in_<name>__lo' and '__hi' at the corners ('__of_<part>' when in a part)
  - faces: materials whose job is listed in the item's facts (screen, mirror, light, picture), and the recolourable ones
The item's facts (name, category, placement, light, ...) go in the file as the scene's extras, under "together".
The scene itself is never changed.
"""
import json
import math
import os
import shutil
import sys

import bpy
from mathutils import Matrix, Vector

from . import common as C

VERSION = "1.1.0"
MAX_TRIS = 150000


def default_folder(context):
    it = C.item(context)
    if it.export_dir:
        return bpy.path.abspath(it.export_dir)
    if bpy.data.filepath:
        return os.path.dirname(bpy.data.filepath)
    return os.path.join(os.path.expanduser("~"), "Documents", "Together items")


def file_name(context):
    return C.slug(C.item(context).name, "my_thing") + ".glb"


def _pivot_and_turn(kind, hinge, angle, lo, hi, centre):
    """Where a part's hinge is and how it turns when open (in the item's space, front -Y)."""
    mid = (lo + hi) / 2
    if kind == 'drawer':
        return mid, None
    if kind == 'door':
        pivot = Vector((lo.x if hinge == 'LEFT' else hi.x, lo.y, mid.z))
        axis = 'Z'
        score = lambda q: -q.y      # opens towards the front
    elif kind == 'lid':
        pivot = Vector((mid.x, hi.y, hi.z))
        axis = 'X'
        score = lambda q: q.z       # lifts up
    else:      # flap
        pivot = Vector((mid.x, lo.y, lo.z))
        axis = 'X'
        score = lambda q: -q.y      # drops forward
    best = None
    for sign in (1, -1):
        m = Matrix.Rotation(math.radians(angle) * sign, 3, axis)
        q = pivot + m @ (centre - pivot)
        if best is None or score(q) > best[0]:
            best = (score(q), m)
    return pivot, best[1]


def _mesh_bounds(meshes):
    lo = Vector((1e18, 1e18, 1e18))
    hi = -lo
    for me in meshes:
        for v in me.vertices:
            lo = Vector(map(min, lo, v.co))
            hi = Vector(map(max, hi, v.co))
    return lo, hi


def _faces_centre(me, mat_names):
    idx = [i for i, m in enumerate(me.materials) if m is not None and m.name in mat_names]
    if not idx:
        return None, 0.0
    total = Vector()
    area = 0.0
    for p in me.polygons:
        if p.material_index in idx:
            total += p.center * p.area
            area += p.area
    return (total / area if area > 0 else None), area


class Built:
    """The copies made for one export (removed again afterwards)."""

    def __init__(self):
        self.objects = []
        self.meshes = []
        self.meta = {}
        self.size = Vector()
        self.tris = 0


def build(context):
    """Makes the copies and the item's facts. The caller must call clean(built)."""
    scene = context.scene
    it = C.item(context)
    dg = context.evaluated_depsgraph_get()
    R = C.front_matrix(it.front)
    models = C.model_objects(scene)
    b = Built()
    if not models:
        raise ValueError("There is nothing to export: model the thing first, or start from a template.")
    s = C.slug(it.name, "item")
    taken = set()
    pairs = []      # (source object, its new mesh)
    for ob in models:
        ev = ob.evaluated_get(dg)
        try:
            me = bpy.data.meshes.new_from_object(ev, preserve_all_data_layers=True, depsgraph=dg)
        except RuntimeError:
            continue
        b.meshes.append(me)
        mw = R @ ob.matrix_world
        me.transform(mw)
        if mw.determinant() < 0:
            try:
                me.flip_normals()
            except AttributeError:
                pass
        # materials linked to the object rather than its mesh
        for i, slot in enumerate(ob.material_slots):
            if i < len(me.materials) and slot.material is not None:
                me.materials[i] = slot.material
        pairs.append((ob, me))
    if not pairs:
        raise ValueError("Nothing in the scene could be turned into a model.")
    lo, hi = _mesh_bounds([me for _, me in pairs])
    shift = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    T = Matrix.Translation(-shift) @ R
    for _, me in pairs:
        me.transform(Matrix.Translation(-shift))
        me.update()
    lo, hi = lo - shift, hi - shift
    b.size = hi - lo

    def add(name, data=None):
        ob = bpy.data.objects.new(name, data)
        b.objects.append(ob)
        return ob

    def empty(name, loc, rot=None):
        e = add(name)
        e.location = loc
        if rot is not None:
            e.rotation_euler = rot.to_euler()
        e.empty_display_size = 0.03
        return e

    # the body and the opening parts
    part_names = {}      # source object name: part name in the file
    parts_meta = []
    roles = {}
    recolour = set()
    for ob, me in pairs:
        b.tris += sum(len(p.vertices) - 2 for p in me.polygons)
        for m in me.materials:
            if m is None:
                continue
            if m.together.role != 'NONE':
                roles[m.name] = m.together.role.lower()
            if m.together.recolour:
                recolour.add(m.name)
        t = ob.together
        if t.role == 'PART':
            pname = C.unique_name(C.slug(t.part_name or t.part_kind, t.part_kind), taken)
            part_names[ob.name] = pname
            plo, phi = _mesh_bounds([me])
            centre = sum((v.co for v in me.vertices), Vector()) / max(1, len(me.vertices))
            pivot, turn = _pivot_and_turn(t.part_kind, t.hinge, t.angle, plo, phi, centre)
            me.transform(Matrix.Translation(-pivot))
            o = add("%s__%s" % (s, pname), me)
            o.location = pivot
            if t.part_kind == 'drawer':
                slide = t.slide if t.slide > 0 else (phi.y - plo.y) * 0.75
                empty(o.name + "__open", pivot + Vector((0, -slide, 0)))
            else:
                empty(o.name + "__open", pivot, turn)
            parts_meta.append({"name": pname, "kind": t.part_kind})
        else:
            add(C.unique_name("%s_%s" % (s, C.slug(ob.name, "body")), taken), me)

    # the marks
    counts = {}
    seats = 0
    light_at = None
    for e in C.mark_objects(scene):
        role = e.together.role
        mw = e.matrix_world
        if role in ('SEAT', 'GRIP', 'LIGHTPOINT'):
            word = {'SEAT': 'seat', 'GRIP': 'grip', 'LIGHTPOINT': 'light'}[role]
            n = counts[word] = counts.get(word, 0) + 1
            name = "%s__at_%s%s" % (s, word, "" if n == 1 else "_%d" % n)
            p = T @ mw.translation
            if role == 'SEAT':
                f = R.to_3x3() @ (mw.to_3x3() @ Vector((0, 0, 1)))
                f.z = 0
                f = f.normalized() if f.length > 1e-6 else Vector((0, -1, 0))
                empty(name, p, Matrix.Rotation(math.atan2(f.x, -f.y), 3, 'Z'))
                seats += 1
            else:
                empty(name, p)
                if role == 'LIGHTPOINT' and light_at is None:
                    light_at = p
        elif role in ('SURFACE', 'INSIDE'):
            word = 'surface' if role == 'SURFACE' else 'inside'
            n = counts[word] = counts.get(word, 0) + 1
            corners = [T @ (mw @ Vector((x, y, z))) for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]
            clo, chi = C.bounds_of(corners)
            base = "%s__in_%s%s" % (s, word, "" if n == 1 else "_%d" % n)
            of = part_names.get(e.together.of_part)
            if of:
                base += "__of_" + of
            empty(base + "__lo", clo)
            empty(base + "__hi", chi)

    # a lamp shines from the middle of its glowing faces, unless a light point says where
    lights = {k for k, v in roles.items() if v == 'light'}
    if lights and light_at is None:
        total, area = Vector(), 0.0
        for _, me in pairs:
            c, a = _faces_centre(me, lights)
            if c is not None:
                obj = next(o for o in b.objects if o.data == me)
                total += (obj.location + c) * a      # (the copies are only ever moved, never turned)
                area += a
        if area > 0:
            empty("%s__at_light" % s, total / area)

    b.meta = {
        "format": 1,
        "made_with": "Together items " + VERSION,
        "name": it.name.strip()[:60],
        "about": it.about.strip()[:200],
        "category": it.category,
        "placement": it.placement,
        "size": [round(b.size.x, 3), round(b.size.y, 3), round(b.size.z, 3)],
        "tris": b.tris,
        "materials": roles,
        "recolour": sorted(recolour),
        "parts": parts_meta,
        "seats": seats,
    }
    if lights:
        b.meta["light"] = {"colour": C.rgb_to_hex(it.light_colour), "range": round(it.light_range, 2),
                           "strength": round(it.light_strength, 2), "flicker": round(it.light_flicker, 3)}
    return b


def clean(b):
    for ob in b.objects:
        try:
            bpy.data.objects.remove(ob, do_unlink=True)
        except ReferenceError:
            pass
    for me in b.meshes:
        try:
            if me.users == 0:
                bpy.data.meshes.remove(me)
        except ReferenceError:
            pass


def _gltf_args(**wanted):
    """Only the options this Blender's glTF exporter has."""
    try:
        have = set(bpy.ops.export_scene.gltf.get_rna_type().properties.keys())
    except Exception:
        return wanted
    return {k: v for k, v in wanted.items() if k in have}


def export(context, path):
    """Writes the item to path. Returns the facts written."""
    scene = context.scene
    if context.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    view = context.view_layer
    # Exported as a collection of its own: only the copies go in the file, and the file's scene extras are the
    # collection's custom properties (the scene's own, with the add-on's settings and folders, stay out of it).
    coll = bpy.data.collections.new("Together export")
    scene.collection.children.link(coll)
    b = None
    try:
        b = build(context)
        for ob in b.objects:
            coll.objects.link(ob)
        view.update()
        coll["together_item"] = json.dumps(b.meta, ensure_ascii=False)
        os.makedirs(os.path.dirname(path) or ".", exist_ok=True)
        bpy.ops.export_scene.gltf(**_gltf_args(
            filepath=path, export_format='GLB', collection=coll.name, at_collection_center=False,
            use_selection=False, use_visible=False, use_active_collection=False,
            export_extras=True, export_apply=False, export_yup=True, export_animations=False, export_cameras=False,
            export_lights=False, export_skins=False, export_morph=False, export_image_format='AUTO',
            export_materials='EXPORT', export_texcoords=True, export_normals=True))
        return b.meta
    finally:
        if b is not None:
            clean(b)
        bpy.data.collections.remove(coll)


def _note():
    """Where the game writes down the folder it is in, each time it starts."""
    home = os.path.expanduser("~")
    if sys.platform == "win32":
        return os.path.join(home, "AppData", "LocalLow", "Together", "Together", "game_folder.txt")
    if sys.platform == "darwin":
        return os.path.join(home, "Library", "Application Support", "Together", "Together", "game_folder.txt")
    return os.path.join(home, ".config", "unity3d", "Together", "Together", "game_folder.txt")


def game_folder(context):
    """The folder the game is in: the one set in the preferences, or else where it last ran from ("" if neither)."""
    from .props import prefs
    p = prefs(context)
    if p and p.game_folder:
        return bpy.path.abspath(p.game_folder)
    told = os.environ.get("TOGETHER_GAME_FOLDER", "")
    if told:
        return told
    try:
        with open(_note(), encoding="utf-8-sig") as f:
            folder = f.read().strip()
    except (OSError, UnicodeError):
        return ""
    return folder if os.path.isdir(folder) else ""


def send_to_game(context, path):
    """Copies the exported file into the game's Items folder. Returns where it went."""
    folder = game_folder(context)
    if not folder:
        raise ValueError("Blender doesn't know where the game is. Start the game once, or choose its folder in the "
                         "Together tab.")
    if not os.path.isdir(folder):
        raise ValueError("The game folder isn't there: " + folder)
    items = os.path.join(folder, "Items")
    os.makedirs(items, exist_ok=True)
    to = os.path.join(items, os.path.basename(path))
    shutil.copyfile(path, to)
    return to
