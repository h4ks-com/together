"""Starter things to change into your own: each is modelled at real size, standing on the ground, front to -Y, with
its marks made (a TV's screen, a chair's seat, a lamp's glow, a mirror's glass, a cabinet's door and drawer, a frame's
picture)."""
import math

import bmesh
import bpy
from bpy.props import EnumProperty
from mathutils import Matrix, Vector

from . import common as C
from .marks import new_point_mark, new_space_mark

TEMPLATES = [
    ('tv', "TV", "A flat TV on a stand: its screen is marked"),
    ('chair', "Dining chair", "A wooden chair with a cushion: its seat is marked, the cushion can be recoloured"),
    ('lamp', "Table lamp", "A lamp with a fabric shade that glows"),
    ('mirror', "Oval mirror", "A framed mirror that hangs on a wall"),
    ('cabinet', "Bedside cabinet", "A cabinet with a drawer and a door that open, and room inside"),
    ('frame', "Photo frame", "A standing frame: a photo printed on the phone goes in it"),
]


# ---------------------------------------------------------------- building blocks

def _object(name, mats, coll):
    me = bpy.data.meshes.new(name)
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    for m in mats:
        me.materials.append(m)
    return ob, bmesh.new()


def _finish(ob, bm, bevel=0.0, segments=3, smooth=40.0, solidify=0.0):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(ob.data)
    bm.free()
    C.shade_smooth(ob, smooth)
    if solidify > 0:
        s = ob.modifiers.new("Thickness", 'SOLIDIFY')
        s.thickness = solidify
        s.offset = 0.0
    if bevel > 0:
        b = ob.modifiers.new("Rounded edges", 'BEVEL')
        b.width = bevel
        b.segments = segments
        b.limit_method = 'ANGLE'
        b.angle_limit = math.radians(35)
    return ob


def _new_faces(bm, before):
    return [f for f in bm.faces if f not in before]


def _box(bm, lo, hi, mat=0):
    """A box from corner lo to corner hi."""
    lo, hi = Vector(lo), Vector(hi)
    before = set(bm.faces)
    size = hi - lo
    bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation((lo + hi) / 2) @ Matrix.Diagonal((*size, 1.0)))
    faces = _new_faces(bm, before)
    for f in faces:
        f.material_index = mat
    return faces


def _cylinder(bm, base, radius, height, top_radius=None, segments=24, mat=0, caps=True):
    before = set(bm.faces)
    bmesh.ops.create_cone(bm, cap_ends=caps, cap_tris=False, segments=segments, radius1=radius,
                          radius2=radius if top_radius is None else top_radius, depth=height,
                          matrix=Matrix.Translation(Vector(base) + Vector((0, 0, height / 2))))
    faces = _new_faces(bm, before)
    for f in faces:
        f.material_index = mat
    return faces


def _lathe(bm, profile, segments=48, mat=0, centre=(0, 0, 0)):
    """Turns a profile [(radius, height), ...] round the upright axis."""
    before = set(bm.faces)
    c = Vector(centre)
    verts = [bm.verts.new(c + Vector((r, 0, z))) for r, z in profile]
    edges = [bm.edges.new((a, b)) for a, b in zip(verts[:-1], verts[1:])]
    bmesh.ops.spin(bm, geom=verts + edges, cent=c, axis=(0, 0, 1), angle=2 * math.pi, steps=segments,
                   use_duplicate=False)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)
    faces = _new_faces(bm, before)
    for f in faces:
        f.material_index = mat
    return faces


def _outline_slab(bm, outline, y0, y1, mat=0):
    """A slab from a closed outline in the x-z plane, from y0 (its front) back to y1. Returns its front face."""
    front = [bm.verts.new((x, y0, z)) for x, z in outline]
    back = [bm.verts.new((x, y1, z)) for x, z in outline]
    n = len(outline)
    faces = [bm.faces.new(front), bm.faces.new(list(reversed(back)))]
    for i in range(n):
        j = (i + 1) % n
        faces.append(bm.faces.new((front[i], back[i], back[j], front[j])))
    for f in faces:
        f.material_index = mat
    bm.normal_update()
    if faces[0].normal.y > 0:
        faces[0].normal_flip()
    if faces[1].normal.y < 0:
        faces[1].normal_flip()
    return faces[0]


def _ellipse(rx, rz, cz, n=64):
    return [(rx * math.cos(2 * math.pi * i / n), cz + rz * math.sin(2 * math.pi * i / n)) for i in range(n)]


def _rounded_rect(w, h, r, cz, n=6):
    pts = []
    for cx, czz, a0 in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180),
                        (w / 2 - r, -h / 2 + r, 270)):
        for k in range(n + 1):
            a = math.radians(a0 + 90 * k / n)
            pts.append((cx + r * math.cos(a), cz + czz + r * math.sin(a)))
    return pts


def _inset_front(bm, face, border, depth, mat):
    """Insets a front face by `border`, pushing the middle back by `depth`; the middle gets `mat`."""
    bmesh.ops.inset_individual(bm, faces=[face], thickness=border, depth=-depth, use_even_offset=True)
    face.material_index = mat
    return face


# ---------------------------------------------------------------- the things

def _tv(coll):
    black = C.make_material("plastic_black", "#1C1C21", roughness=0.35)
    graphite = C.make_material("metal_graphite", "#3A3B40", roughness=0.4, metallic=0.6)
    screen = C.role_material('SCREEN')
    ob, bm = _object("TV", [black, screen, graphite], coll)
    w, h, d, z0 = 1.12, 0.655, 0.03, 0.085
    faces = _box(bm, (-w / 2, -d / 2, z0), (w / 2, d / 2, z0 + h), 0)
    bm.normal_update()
    front = min(faces, key=lambda f: f.normal.y)
    _inset_front(bm, front, 0.011, 0.002, 1)
    _box(bm, (-0.36, d / 2 - 0.002, z0 + 0.12), (0.36, d / 2 + 0.03, z0 + 0.5), 0)      # the electronics behind
    _finish(ob, bm, bevel=0.004)
    stand, bm = _object("TV stand", [graphite], coll)
    _box(bm, (-0.03, 0.0, 0.012), (0.03, 0.028, z0 + 0.2), 0)
    base_faces = _cylinder(bm, (0, 0.01, 0), 1.0, 0.012, segments=48, mat=0)
    verts = {v for f in base_faces for v in f.verts}
    for v in verts:
        v.co.x *= 0.24
        v.co.y = 0.01 + (v.co.y - 0.01) * 0.13
    _finish(stand, bm, bevel=0.003)
    return {"name": "My TV", "category": 'electronics', "placement": 'surface'}


def _chair(coll):
    oak = C.make_material("wood_oak", "#B48A5E", roughness=0.55)
    linen = C.make_material("fabric_linen", "#D8C9B0", roughness=0.9, recolour=True)
    frame, bm = _object("Chair frame", [oak], coll)
    for x in (-0.195, 0.195):
        for y in (-0.18, 0.18):
            _cylinder(bm, (x, y, 0), 0.016, 0.445, top_radius=0.019, segments=16)
    for x in (-0.195, 0.195):      # the back posts, a little leaning back
        f = _cylinder(bm, (x, 0.18, 0.445), 0.019, 0.46, top_radius=0.016, segments=16)
        for v in {v for face in f for v in face.verts}:
            v.co.y += (v.co.z - 0.445) * 0.12
    _box(bm, (-0.2, -0.2, 0.415), (0.2, 0.2, 0.445))                     # the seat board
    _box(bm, (-0.18, -0.175, 0.36), (0.18, -0.16, 0.415))                # rails under it
    _box(bm, (-0.18, 0.16, 0.36), (0.18, 0.175, 0.415))
    _box(bm, (-0.19, -0.16, 0.36), (-0.175, 0.16, 0.415))
    _box(bm, (0.175, -0.16, 0.36), (0.19, 0.16, 0.415))
    _box(bm, (-0.2, 0.218, 0.82), (0.2, 0.245, 0.89))                    # the top rail
    for x in (-0.09, 0.0, 0.09):                                         # three slats
        _box(bm, (x - 0.018, 0.212, 0.52), (x + 0.018, 0.226, 0.83))
    _box(bm, (-0.18, 0.195, 0.5), (0.18, 0.212, 0.535))                  # the low back rail
    _finish(frame, bm, bevel=0.004)
    cushion, bm = _object("Cushion", [linen], coll)
    _box(bm, (-0.19, -0.19, 0.445), (0.19, 0.185, 0.49))
    _finish(cushion, bm, bevel=0.016, segments=4)
    new_point_mark(bpy.context.scene, 'SEAT', (0, -0.02, 0.49), (0, -1, 0))
    return {"name": "My dining chair", "category": 'seating', "placement": 'floor'}


def _lamp(coll):
    ceramic = C.make_material("ceramic_sage", "#8FB0A0", roughness=0.3, recolour=True)
    brass = C.make_material("metal_brass", "#B8924A", roughness=0.35, metallic=0.8)
    shade_cloth = C.make_material("fabric_shade", "#F1E4CB", roughness=0.9)
    shade_mat = C.role_material('LIGHT', shade_cloth)
    bulb_white = C.make_material("glass_bulb", "#FFF6E0", roughness=0.2)
    bulb_mat = C.role_material('LIGHT', bulb_white)
    base, bm = _object("Lamp base", [ceramic, brass], coll)
    _lathe(bm, [(0.0, 0.0), (0.085, 0.0), (0.09, 0.008), (0.088, 0.018), (0.07, 0.03), (0.058, 0.05),
                (0.07, 0.1), (0.078, 0.15), (0.07, 0.2), (0.045, 0.235), (0.02, 0.252), (0.014, 0.26), (0.0, 0.262)],
           segments=48, mat=0)
    _cylinder(bm, (0, 0, 0.258), 0.006, 0.1, segments=12, mat=1)
    _finish(base, bm)
    shade, bm = _object("Shade", [shade_mat], coll)
    _cylinder(bm, (0, 0, 0.3), 0.155, 0.2, top_radius=0.095, segments=64, caps=False)
    _finish(shade, bm, solidify=0.003)
    bulb, bm = _object("Bulb", [bulb_mat], coll)
    bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=12, radius=0.03,
                              matrix=Matrix.Translation((0, 0, 0.385)))
    _finish(bulb, bm)
    new_point_mark(bpy.context.scene, 'LIGHTPOINT', (0, 0, 0.385))
    return {"name": "My table lamp", "category": 'lights', "placement": 'surface',
            "light": ((1.0, 0.8, 0.55), 4.5, 1.4, 0.0)}


def _mirror(coll):
    brass = C.make_material("metal_brass", "#B8924A", roughness=0.35, metallic=0.8)
    glass = C.role_material('MIRROR')
    ob, bm = _object("Mirror", [brass, glass], coll)
    front = _outline_slab(bm, _ellipse(0.32, 0.45, 0.45), -0.018, 0.018, 0)
    _inset_front(bm, front, 0.045, 0.008, 1)
    _finish(ob, bm, bevel=0.005)
    return {"name": "My oval mirror", "category": 'decor', "placement": 'wall'}


def _cabinet(coll):
    walnut = C.make_material("wood_walnut", "#7A5236", roughness=0.5, recolour=True)
    brass = C.make_material("metal_brass", "#B8924A", roughness=0.35, metallic=0.8)
    W, D, H = 0.45, 0.40, 0.56
    body, bm = _object("Cabinet", [walnut], coll)
    _box(bm, (-W / 2, -D / 2, H - 0.022), (W / 2, D / 2, H))                    # top
    _box(bm, (-W / 2 + 0.018, -D / 2 + 0.02, 0.07), (W / 2 - 0.018, D / 2, 0.088))    # bottom
    for s in (-1, 1):                                                         # sides
        _box(bm, (s * W / 2 - (0.018 if s > 0 else 0), -D / 2, 0.07), (s * W / 2 + (0 if s > 0 else 0.018), D / 2, H - 0.022))
    _box(bm, (-W / 2 + 0.018, D / 2 - 0.01, 0.088), (W / 2 - 0.018, D / 2, H - 0.022))     # back
    _box(bm, (-W / 2 + 0.018, -D / 2 + 0.02, 0.395), (W / 2 - 0.018, D / 2 - 0.01, 0.41))   # shelf under the drawer
    for x in (-W / 2 + 0.03, W / 2 - 0.03):                                    # little tapered feet
        for y in (-D / 2 + 0.03, D / 2 - 0.03):
            _cylinder(bm, (x, y, 0), 0.012, 0.07, top_radius=0.018, segments=16)
    _finish(body, bm, bevel=0.003)

    drawer, bm = _object("Drawer", [walnut, brass], coll)
    fz0, fz1 = 0.413, H - 0.026
    _box(bm, (-W / 2 + 0.02, -D / 2, fz0), (W / 2 - 0.02, -D / 2 + 0.018, fz1))      # its front
    tz0 = fz0 + 0.012
    _box(bm, (-W / 2 + 0.03, -D / 2 + 0.018, tz0), (W / 2 - 0.03, D / 2 - 0.03, tz0 + 0.008))   # tray bottom
    for s in (-1, 1):
        _box(bm, (s * (W / 2 - 0.03) - (0.01 if s > 0 else 0), -D / 2 + 0.018, tz0),
             (s * (W / 2 - 0.03) + (0 if s > 0 else 0.01), D / 2 - 0.03, tz0 + 0.09))
    _box(bm, (-W / 2 + 0.03, D / 2 - 0.04, tz0), (W / 2 - 0.03, D / 2 - 0.03, tz0 + 0.09))
    before = set(bm.faces)
    bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=8, radius=0.014,
                              matrix=Matrix.Translation((0, -D / 2 - 0.012, (fz0 + fz1) / 2)))
    for f in _new_faces(bm, before):
        f.material_index = 1
    _finish(drawer, bm, bevel=0.002)
    drawer.together.role = 'PART'
    drawer.together.part_kind = 'drawer'
    drawer.together.part_name = 'drawer'

    door, bm = _object("Door", [walnut, brass], coll)
    _box(bm, (-W / 2 + 0.02, -D / 2, 0.092), (W / 2 - 0.02, -D / 2 + 0.018, 0.39))
    before = set(bm.faces)
    bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=8, radius=0.014,
                              matrix=Matrix.Translation((W / 2 - 0.06, -D / 2 - 0.012, 0.3)))
    for f in _new_faces(bm, before):
        f.material_index = 1
    _finish(door, bm, bevel=0.002)
    door.together.role = 'PART'
    door.together.part_kind = 'door'
    door.together.part_name = 'door'
    door.together.hinge = 'LEFT'
    door.together.angle = 100

    sc = bpy.context.scene
    new_space_mark(sc, 'INSIDE', (-W / 2 + 0.04, -D / 2 + 0.03, tz0 + 0.008), (W / 2 - 0.04, D / 2 - 0.045, tz0 + 0.085),
                   drawer)
    new_space_mark(sc, 'INSIDE', (-W / 2 + 0.02, -D / 2 + 0.025, 0.088), (W / 2 - 0.02, D / 2 - 0.012, 0.392))
    new_space_mark(sc, 'SURFACE', (-W / 2 + 0.01, -D / 2 + 0.01, H), (W / 2 - 0.01, D / 2 - 0.01, H + 0.3))
    return {"name": "My bedside cabinet", "category": 'storage', "placement": 'floor'}


def _frame(coll):
    ash = C.make_material("wood_ash", "#D9C3A0", roughness=0.5, recolour=True)
    picture = C.role_material('PICTURE')
    ob, bm = _object("Photo frame", [ash, picture], coll)
    lean = math.radians(12)
    front = _outline_slab(bm, _rounded_rect(0.19, 0.24, 0.006, 0.12), -0.009, 0.009, 0)
    _inset_front(bm, front, 0.026, 0.004, 1)
    # leaning back a little on its strut
    for v in bm.verts:
        y, z = v.co.y, v.co.z
        v.co.y = y * math.cos(lean) + z * math.sin(lean)
        v.co.z = -y * math.sin(lean) + z * math.cos(lean)
    lowest = min(v.co.z for v in bm.verts)
    for v in bm.verts:
        v.co.z -= lowest
    _finish(ob, bm, bevel=0.0015)
    strut, bm = _object("Strut", [ash], coll)
    _box(bm, (-0.012, 0.0, 0.0), (0.012, 0.005, 0.16))
    for v in bm.verts:
        y, z = v.co.y, v.co.z
        v.co.y = 0.02 + y * math.cos(-0.45) + z * math.sin(0.45)
        v.co.z = z * math.cos(0.45)
    _finish(strut, bm, bevel=0.001)
    return {"name": "My photo frame", "category": 'frames', "placement": 'surface'}


BUILDERS = {'tv': _tv, 'chair': _chair, 'lamp': _lamp, 'mirror': _mirror, 'cabinet': _cabinet, 'frame': _frame}


def build(context, kind):
    """Makes the template in the current scene (in a collection of its own) and sets the item's settings."""
    scene = context.scene
    coll = bpy.data.collections.new(dict((k, n) for k, n, _ in TEMPLATES)[kind])
    scene.collection.children.link(coll)
    facts = BUILDERS[kind](coll)
    it = C.item(context)
    it.name = facts["name"]
    it.category = facts["category"]
    it.placement = facts["placement"]
    it.front = '-Y'
    if "light" in facts:
        colour, reach, strength, flicker = facts["light"]
        it.light_colour, it.light_range, it.light_strength, it.light_flicker = colour, reach, strength, flicker
    it.issues.clear()
    it.checked = False
    from .check import apply_fix
    apply_fix(context, 'ground')      # standing on the ground at the middle, marks and all
    return coll


class TOGETHER_OT_template(bpy.types.Operator):
    """Start from a ready-made thing, with its marks made, to change into your own"""
    bl_idname = "together.template"
    bl_label = "New from a template"
    bl_options = {'REGISTER', 'UNDO'}

    kind: EnumProperty(items=TEMPLATES)

    def execute(self, context):
        if context.mode != 'OBJECT':
            bpy.ops.object.mode_set(mode='OBJECT')
        # a scene of its own, so nothing already here is mixed into it
        if context.window is not None:
            new = bpy.data.scenes.new("Together: " + dict((k, n) for k, n, _ in TEMPLATES)[self.kind])
            new.unit_settings.system = 'METRIC'
            context.window.scene = new
        build(context, self.kind)
        self.report({'INFO'}, "Made a %s. Change it as you like; its marks are made." %
                    dict((k, n) for k, n, _ in TEMPLATES)[self.kind].lower())
        return {'FINISHED'}


CLASSES = (TOGETHER_OT_template,)
