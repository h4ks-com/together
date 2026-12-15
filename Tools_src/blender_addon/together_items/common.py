"""Small helpers shared by the marks, the check and the export."""
import math
import re

import bmesh
import bpy
from mathutils import Matrix, Vector

MODEL_TYPES = {'MESH', 'CURVE', 'SURFACE', 'META', 'FONT'}
MARKS_COLLECTION = "Together marks"

# the colours marks are drawn in (viewport overlay and the mark empties)
ROLE_COLOURS = {
    'SCREEN': (0.35, 0.75, 1.0, 1.0),
    'MIRROR': (0.8, 0.9, 1.0, 1.0),
    'LIGHT': (1.0, 0.85, 0.35, 1.0),
    'PICTURE': (0.95, 0.55, 0.85, 1.0),
    'RECOLOUR': (0.6, 1.0, 0.6, 1.0),
    'PART': (1.0, 0.55, 0.3, 1.0),
    'SEAT': (0.55, 0.9, 0.55, 1.0),
    'GRIP': (1.0, 0.75, 0.55, 1.0),
    'LIGHTPOINT': (1.0, 0.9, 0.4, 1.0),
    'SURFACE': (0.5, 0.85, 1.0, 1.0),
    'INSIDE': (0.75, 0.6, 1.0, 1.0),
}

ROLE_WORDS = {
    'SCREEN': "Screen", 'MIRROR': "Mirror", 'LIGHT': "Light", 'PICTURE': "Picture", 'RECOLOUR': "Recolourable",
    'PART': "Opening part", 'SEAT': "Seat", 'GRIP': "Hand grip", 'LIGHTPOINT': "Light", 'SURFACE': "Surface",
    'INSIDE': "Inside space",
}


def item(context):
    return context.scene.together


def is_mark(ob):
    """A mark of our own (an empty standing for a seat, grip, light point, surface or inside)."""
    return ob is not None and ob.type == 'EMPTY' and ob.together.role in {'SEAT', 'GRIP', 'LIGHTPOINT', 'SURFACE', 'INSIDE'}


def model_objects(scene):
    """What the item is made of: every visible model object in the scene that isn't one of our marks."""
    out = []
    for ob in scene.objects:
        if ob.type not in MODEL_TYPES or is_mark(ob):
            continue
        try:
            if not ob.visible_get():
                continue
        except RuntimeError:
            pass
        out.append(ob)
    return out


def mark_objects(scene):
    return [ob for ob in scene.objects if is_mark(ob)]


def parts(scene):
    return [ob for ob in model_objects(scene) if ob.together.role == 'PART']


def front_matrix(front):
    """Turns the item so its front faces -Y (how the game's catalogue is made)."""
    angle = {'-Y': 0.0, 'UNSET': 0.0, '+Y': math.pi, '+X': -math.pi / 2, '-X': math.pi / 2}.get(front, 0.0)
    return Matrix.Rotation(angle, 4, 'Z')


def front_vector(front):
    return {'-Y': Vector((0, -1, 0)), '+Y': Vector((0, 1, 0)), '+X': Vector((1, 0, 0)), '-X': Vector((-1, 0, 0))}.get(
        front, Vector((0, -1, 0)))


def world_bounds(objects, depsgraph=None):
    """The box round these objects in the world (with modifiers), or None."""
    lo = Vector((1e18, 1e18, 1e18))
    hi = -lo
    any_ = False
    for ob in objects:
        src = ob.evaluated_get(depsgraph) if depsgraph else ob
        for c in src.bound_box:
            w = ob.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w))
            hi = Vector(map(max, hi, w))
            any_ = True
    return (lo, hi) if any_ else None


def selection_points(context):
    """World positions of what is selected: the selected vertices in Edit Mode, else every corner of the selected
    objects' boxes."""
    pts = []
    if context.mode == 'EDIT_MESH':
        for ob in context.objects_in_mode or [context.edit_object]:
            if ob is None or ob.type != 'MESH':
                continue
            bm = bmesh.from_edit_mesh(ob.data)
            for v in bm.verts:
                if v.select:
                    pts.append(ob.matrix_world @ v.co)
    else:
        for ob in context.selected_objects:
            if ob.type in MODEL_TYPES:
                for c in ob.bound_box:
                    pts.append(ob.matrix_world @ Vector(c))
    return pts


def bounds_of(points):
    if not points:
        return None
    lo = Vector((min(p.x for p in points), min(p.y for p in points), min(p.z for p in points)))
    hi = Vector((max(p.x for p in points), max(p.y for p in points), max(p.z for p in points)))
    return lo, hi


def marks_collection(scene):
    """The collection our mark empties live in (made the first time)."""
    coll = bpy.data.collections.get(MARKS_COLLECTION)
    if coll is None:
        coll = bpy.data.collections.new(MARKS_COLLECTION)
    if coll.name not in scene.collection.children:
        try:
            scene.collection.children.link(coll)
        except RuntimeError:
            pass
    return coll


def slug(text, fallback="item"):
    s = re.sub(r"[^a-z0-9]+", "_", (text or "").lower()).strip("_")
    s = re.sub(r"_+", "_", s)
    return s[:40] or fallback


def unique_name(base, taken):
    name = base
    n = 2
    while name in taken:
        name = "%s_%d" % (base, n)
        n += 1
    taken.add(name)
    return name


def ensure_nodes(mat):
    """Materials always have nodes from Blender 5.0 on; before that they have to be switched on."""
    try:
        if not mat.use_nodes:
            mat.use_nodes = True
    except AttributeError:
        pass
    return mat.node_tree


def principled(mat):
    nt = ensure_nodes(mat)
    if nt is None:
        return None
    for n in nt.nodes:
        if n.type == 'BSDF_PRINCIPLED':
            return n
    bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    out = next((n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'), None) or nt.nodes.new('ShaderNodeOutputMaterial')
    nt.links.new(bsdf.outputs[0], out.inputs[0])
    return bsdf


def set_input(node, names, value):
    """Sets the first of these inputs the node has (socket names changed between Blender versions)."""
    for n in names:
        s = node.inputs.get(n)
        if s is not None:
            try:
                s.default_value = value
                return True
            except (TypeError, ValueError):
                continue
    return False


def hex_to_rgb(h):
    h = h.lstrip('#')
    srgb = [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    # node colours are linear
    return tuple(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in srgb)


def rgb_to_hex(c):
    def to_srgb(x):
        x = max(0.0, min(1.0, x))
        return x * 12.92 if x <= 0.0031308 else 1.055 * x ** (1 / 2.4) - 0.055
    return '#%02X%02X%02X' % tuple(int(round(to_srgb(x) * 255)) for x in c[:3])


def make_material(name, hex_colour, roughness=0.6, metallic=0.0, emission=0.0, role='NONE', recolour=False):
    """A material in the house's naming (fabric_*, wood_*, metal_*...), its colour set so the game paints it so."""
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
    rgb = hex_to_rgb(hex_colour)
    mat.diffuse_color = (*rgb, 1.0)
    bsdf = principled(mat)
    if bsdf is not None:
        set_input(bsdf, ["Base Color"], (*rgb, 1.0))
        set_input(bsdf, ["Roughness"], roughness)
        set_input(bsdf, ["Metallic"], metallic)
        if emission > 0:
            set_input(bsdf, ["Emission Color", "Emission"], (*rgb, 1.0))
            set_input(bsdf, ["Emission Strength"], emission)
    mat.together.role = role
    mat.together.recolour = recolour
    return mat


ROLE_MATERIAL = {
    # role: (material name, colour, roughness, metallic, emission)
    'SCREEN': ("tv_screen", "#0E1116", 0.15, 0.0, 0.0),
    'MIRROR': ("mirror", "#C9D3DA", 0.04, 1.0, 0.0),
    'PICTURE': ("photo_slot", "#E8E2D8", 0.5, 0.0, 0.0),
    'LIGHT': ("lamp_glow", "#FFE2B0", 0.5, 0.0, 2.0),
}


def role_material(role, like=None):
    """The material a face mark gives the faces. A lamp's glowing part keeps its own colour (like)."""
    name, colour, rough, metal, emit = ROLE_MATERIAL[role]
    if role == 'LIGHT' and like is not None and like.together.role == 'NONE':
        name = "lamp_" + slug(like.name, "glow")
        mat = bpy.data.materials.get(name)
        if mat is None:
            mat = like.copy()
            mat.name = name
            mat["tg_was"] = like.name      # (taking the mark off gives the faces their own colour back)
        bsdf = principled(mat)
        if bsdf is not None:
            base = bsdf.inputs.get("Base Color")
            col = tuple(base.default_value) if base is not None else (1, 0.9, 0.7, 1)
            set_input(bsdf, ["Emission Color", "Emission"], col)
            set_input(bsdf, ["Emission Strength"], 2.0)
        mat.together.role = 'LIGHT'
        return mat
    mat = bpy.data.materials.get(name)
    if mat is None or mat.together.role != role:
        mat = make_material(name, colour, rough, metal, emit, role=role)
    return mat


def material_faces(ob, mat):
    """How many faces of this mesh object use the material."""
    if ob.type != 'MESH':
        return 0
    idx = [i for i, s in enumerate(ob.material_slots) if s.material == mat]
    if not idx:
        return 0
    return sum(1 for p in ob.data.polygons if p.material_index in idx)


def tris(ob, depsgraph):
    try:
        ev = ob.evaluated_get(depsgraph)
        me = ev.to_mesh()
    except RuntimeError:
        return 0
    n = sum(len(p.vertices) - 2 for p in me.polygons)
    ev.to_mesh_clear()
    return n


def shade_smooth(ob, angle=40.0):
    """Smooth shading with sharp edges where faces meet at more than `angle` degrees."""
    me = ob.data
    try:
        me.shade_smooth()
    except AttributeError:
        for p in me.polygons:
            p.use_smooth = True
    try:
        me.set_sharp_from_angle(angle=math.radians(angle))
    except (AttributeError, TypeError):
        pass
