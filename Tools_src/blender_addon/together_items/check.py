"""The check: what would go wrong in the game, in plain words, and fixes for what can be fixed here."""
import os

import bpy
from bpy.props import StringProperty
from mathutils import Matrix, Vector

from . import common as C

MAX_TRIS = 150000         # the game refuses more
GOOD_TRIS = 60000         # more than this is heavy for something in a room
MAX_IMAGES = 32
MAX_IMAGE_SIDE = 4096


def _m(v):
    """A length as people say it: centimetres under a metre."""
    v = abs(v)
    return "%.0f cm" % (v * 100) if v < 1 else "%.2f m" % v


def _images(objects):
    """Every picture the item's materials use: (image, material)."""
    seen = {}
    for ob in objects:
        for slot in getattr(ob, "material_slots", []):
            m = slot.material
            if m is None or not m.node_tree:
                continue
            for n in m.node_tree.nodes:
                if n.type == 'TEX_IMAGE' and n.image is not None and n.image not in seen:
                    seen[n.image] = m
    return list(seen.items())


def _missing(img):
    if img.source not in {'FILE', 'SEQUENCE', 'TILED'} or img.packed_file is not None:
        return False
    path = bpy.path.abspath(img.filepath, library=img.library)
    return not path or not os.path.exists(path)


def _face_normals(objects, role):
    """Area-weighted normals of the faces with a mark's material, in the world: (sum, total area)."""
    total = Vector()
    area = 0.0
    for ob in objects:
        if ob.type != 'MESH':
            continue
        idx = [i for i, s in enumerate(ob.material_slots) if s.material is not None and s.material.together.role == role]
        if not idx:
            continue
        nm = ob.matrix_world.to_3x3().inverted_safe().transposed()
        for p in ob.data.polygons:
            if p.material_index in idx:
                total += (nm @ p.normal).normalized() * p.area
                area += p.area
    return total, area


def run(context):
    """Returns a list of (level, text, fix, fix_label)."""
    scene = context.scene
    it = C.item(context)
    out = []
    say = lambda level, text, fix="", label="": out.append((level, text, fix, label))
    models = C.model_objects(scene)
    if not models:
        say('ERROR', "There is nothing to check: model the thing first, or start from a template.")
        return out
    dg = context.evaluated_depsgraph_get()

    if not it.name.strip():
        say('ERROR', "It has no name yet (Name, above).", 'name', "Name it")
    if it.front == 'UNSET':
        say('ERROR', "Say which way its front faces (Front, above): the game sets it down facing you, hangs it with "
                     "its back to the wall, and lays a screen's picture the right way round by it.",
            'front', "Front is -Y")

    # size, in the game's metres
    box = C.world_bounds(models, dg)
    lo, hi = box
    R = C.front_matrix(it.front)
    corners = [R @ Vector((x, y, z)) for x in (lo.x, hi.x) for y in (lo.y, hi.y) for z in (lo.z, hi.z)]
    flo, fhi = C.bounds_of(corners)
    w, d, h = fhi - flo
    biggest = max(w, d, h)
    if biggest > 30:
        say('ERROR', "It is %s wide, %s deep and %s tall: bigger than a house. It looks modelled in centimetres; "
                     "the game measures in metres (a dining chair is about 0.9 m tall)." % (_m(w), _m(d), _m(h)),
            'scale:0.01', "Shrink it 100 times")
    elif w > 6 or d > 6 or h > 3.5:
        say('ERROR', "It is %s wide, %s deep and %s tall: too big to fit in a room (the game's rooms are about "
                     "2.6 m high)." % (_m(w), _m(d), _m(h)), 'scale:fit', "Make it fit")
    elif biggest < 0.02:
        say('ERROR', "It is only %s at its biggest: too small to see or pick up. Is it modelled in metres as if they "
                     "were centimetres?" % _m(biggest), 'scale:100', "Make it 100 times bigger")
    if it.placement == 'wall' and d > 0.6:
        say('WARNING', "It hangs on a wall but stands out %s from it: is the front right, and is it really a wall "
                       "thing?" % _m(d))

    # triangles
    total = 0
    per = []
    for ob in models:
        n = C.tris(ob, dg)
        per.append((n, ob))
        total += n
    if total > MAX_TRIS:
        say('ERROR', "It has %d triangles: the game takes at most %d (a detailed armchair needs about 20 000)." %
            (total, MAX_TRIS), 'decimate', "Simplify it")
    elif total > GOOD_TRIS:
        say('WARNING', "It has %d triangles: heavy for one thing in a room (under %d is better)." % (total, GOOD_TRIS),
            'decimate', "Simplify it")

    # standing on the ground, at the middle
    if abs(lo.z) > 0.002 or abs((lo.x + hi.x) / 2) > 0.01 or abs((lo.y + hi.y) / 2) > 0.01:
        where = ("floats %s above the ground" % _m(lo.z)) if lo.z > 0.002 else \
            ("sinks %s below the ground" % _m(lo.z)) if lo.z < -0.002 else "is off the middle"
        say('WARNING', "It %s. In the game its lowest point stands on the floor and its middle is where you put it, "
                       "so it is easiest to mark when it stands on the ground at the middle (the origin)." % where,
            'ground', "Stand it there")

    # scale that isn't applied
    for ob in models:
        sc = ob.scale
        if any(abs(s - 1) > 1e-4 for s in sc):
            flipped = sc.x * sc.y * sc.z < 0
            say('WARNING', "'%s' has a scale of (%.2f, %.2f, %.2f) that isn't applied%s: apply it so its bevels and "
                           "marks are what you see." % (ob.name, sc.x, sc.y, sc.z,
                                                        " (and it is mirrored)" if flipped else ""),
                'apply:' + ob.name, "Apply scale")

    # pictures
    imgs = _images(models)
    if len(imgs) > MAX_IMAGES:
        say('ERROR', "It uses %d pictures: the game takes at most %d." % (len(imgs), MAX_IMAGES))
    for img, mat in imgs:
        if _missing(img):
            say('ERROR', "The picture '%s' used by '%s' is missing (it was at %s)." % (img.name, mat.name,
                                                                                    img.filepath or "nowhere"),
                'notex:' + img.name, "Leave it out")
        elif max(img.size[0], img.size[1]) > MAX_IMAGE_SIDE:
            say('WARNING', "The picture '%s' is %d x %d: the game takes at most %d on a side." %
                (img.name, img.size[0], img.size[1], MAX_IMAGE_SIDE), 'shrinktex:' + img.name, "Shrink it")
        elif img.filepath.lower().endswith((".webp", ".exr", ".hdr", ".tif", ".tiff")):
            say('WARNING', "The picture '%s' is a kind the game can't read: it is saved as PNG in the file instead."
                % img.name)

    # materials
    mats = {s.material for ob in models for s in getattr(ob, "material_slots", []) if s.material is not None}
    if len(mats) > 32:
        say('WARNING', "It has %d materials: fewer is better (each is drawn separately)." % len(mats))

    # the marks
    f = C.front_vector(it.front) if it.front != 'UNSET' else None
    n, a = _face_normals(models, 'SCREEN')
    if a > 0 and f is not None and n.normalized().dot(f) < 0.7:
        say('WARNING', "The screen faces don't face the front: the picture is laid on them as seen from the front.")
    n, a = _face_normals(models, 'MIRROR')
    if a > 0 and n.length < a * 0.9:
        say('WARNING', "The mirror faces aren't one flat sheet: a mirror reflects as a flat sheet, so its glass "
                       "should be flat.")
    roles = {m.together.role for m in mats}
    marks = C.mark_objects(scene)
    for p in C.parts(scene):
        if p.type != 'MESH' or len(p.data.polygons) == 0:
            say('ERROR', "The part '%s' has no faces." % p.name)
    if 'LIGHT' in roles and not any(m.together.role == 'LIGHTPOINT' for m in marks):
        say('INFO', "The light shines from the middle of the glowing faces (mark a Light point to choose).")
    if any(m.together.role == 'LIGHTPOINT' for m in marks) and 'LIGHT' not in roles:
        say('INFO', "There is a light point but nothing glows: mark the shade or bulb faces as Light too.")
    if it.category == 'seating' and not any(m.together.role == 'SEAT' for m in marks):
        say('INFO', "No seat is marked: the game will work out where to sit from the shape.")
    for e in marks:
        if e.together.role in ('SURFACE', 'INSIDE') and e.together.of_part and e.together.of_part not in scene.objects:
            say('WARNING', "'%s' belongs to a part that isn't there any more ('%s')." % (e.name, e.together.of_part),
                'unpart:' + e.name, "Make it the body's")
    for ob in scene.objects:
        if ob.type == 'ARMATURE':
            say('INFO', "Armatures and animation are left out: the game shows the thing as it stands.")
            break

    say('INFO', "Size: %s wide, %s deep, %s tall; %d triangles." % (_m(w), _m(d), _m(h), total))
    if not any(lv == 'ERROR' for lv, *_ in out):
        say('INFO', "Ready to export." if not any(lv == 'WARNING' for lv, *_ in out)
            else "It can be exported (the warnings above are worth a look).")
    return out


def store(context, issues):
    it = C.item(context)
    it.issues.clear()
    for level, text, fix, label in issues:
        i = it.issues.add()
        i.level, i.text, i.fix, i.fix_label = level, text, fix, label
    it.checked = True


def apply_fix(context, code):
    """Does what a Fix button says. Returns words for what was done."""
    scene = context.scene
    it = C.item(context)
    models = C.model_objects(scene)
    if context.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    kind, _, arg = code.partition(':')
    roots = [o for o in scene.objects if o.parent is None and (o in models or C.is_mark(o))]
    if kind == 'name':
        base = os.path.splitext(os.path.basename(bpy.data.filepath))[0] if bpy.data.filepath else "My thing"
        it.name = base.replace('_', ' ').strip().capitalize() or "My thing"
        return "Named it %s." % it.name
    if kind == 'front':
        it.front = '-Y'
        return "Its front faces -Y."
    if kind == 'scale':
        lo, hi = C.world_bounds(models, context.evaluated_depsgraph_get())
        if arg == 'fit':
            size = hi - lo
            factor = min(5.5 / max(size.x, size.y, 1e-6), 3.2 / max(size.z, 1e-6))
        else:
            factor = float(arg)
        for o in roots:
            o.location = o.location * factor
            o.scale = o.scale * factor
        return "Scaled it by %g." % factor
    if kind == 'decimate':
        dg = context.evaluated_depsgraph_get()
        per = sorted(((C.tris(o, dg), o) for o in models if o.type == 'MESH'), key=lambda x: -x[0])
        total = sum(n for n, _ in per)
        target = GOOD_TRIS * 0.95
        if total <= target:
            return "It is light enough already."
        ratio = target / total
        for n, o in per:
            if n < 500:
                continue
            mod = o.modifiers.get("Simplify (Together)") or o.modifiers.new("Simplify (Together)", 'DECIMATE')
            mod.ratio = max(0.02, min(1.0, ratio * (mod.ratio if mod.ratio < 1 else 1.0)))
        return "Added a Decimate modifier (Simplify (Together)) to the heaviest parts; change its ratio to taste."
    if kind == 'ground':
        lo, hi = C.world_bounds(models, context.evaluated_depsgraph_get())
        shift = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
        for o in roots:
            o.location = o.location - shift
        return "It stands on the ground at the middle now."
    if kind == 'apply':
        ob = scene.objects.get(arg)
        if ob is None:
            return ""
        for o in context.selected_objects:
            o.select_set(False)
        ob.select_set(True)
        context.view_layer.objects.active = ob
        try:
            bpy.ops.object.transform_apply(location=False, rotation=False, scale=True, isolate_users=True)
        except TypeError:
            bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        return "Applied the scale of %s." % ob.name
    if kind == 'notex':
        img = bpy.data.images.get(arg)
        for m in bpy.data.materials:
            if not m.node_tree:
                continue
            for n in list(m.node_tree.nodes):
                if n.type == 'TEX_IMAGE' and n.image == img:
                    m.node_tree.nodes.remove(n)
        return "Left out the missing picture %s." % arg
    if kind == 'shrinktex':
        img = bpy.data.images.get(arg)
        if img is not None:
            s = MAX_IMAGE_SIDE / max(img.size[0], img.size[1])
            img.scale(max(1, int(img.size[0] * s)), max(1, int(img.size[1] * s)))
            return "Shrank %s to %d x %d." % (arg, img.size[0], img.size[1])
        return ""
    if kind == 'unpart':
        e = scene.objects.get(arg)
        if e is not None:
            e.together.of_part = ""
        return "It belongs to the body now."
    return ""


class TOGETHER_OT_check(bpy.types.Operator):
    """Check the item for anything that would go wrong in the game"""
    bl_idname = "together.check"
    bl_label = "Check"

    def execute(self, context):
        issues = run(context)
        store(context, issues)
        bad = sum(1 for i in issues if i[0] == 'ERROR')
        self.report({'WARNING'} if bad else {'INFO'}, "%d problem%s to fix." % (bad, "" if bad == 1 else "s")
                    if bad else "No problems.")
        return {'FINISHED'}


class TOGETHER_OT_fix(bpy.types.Operator):
    """Fix this"""
    bl_idname = "together.fix"
    bl_label = "Fix"
    bl_options = {'REGISTER', 'UNDO'}

    code: StringProperty()

    def execute(self, context):
        codes = [self.code] if self.code != '*' else [i.fix for i in C.item(context).issues if i.fix]
        said = [s for s in (apply_fix(context, c) for c in codes) if s]
        store(context, run(context))
        if said:
            self.report({'INFO'}, " ".join(said))
        return {'FINISHED'}


CLASSES = (TOGETHER_OT_check, TOGETHER_OT_fix)
