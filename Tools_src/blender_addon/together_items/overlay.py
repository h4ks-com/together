"""Shows the marks in the viewport: a coloured box round each marked part, the way the front faces, and a label on
every mark."""
import blf
import bpy
import gpu
from bpy_extras.view3d_utils import location_3d_to_region_2d
from gpu_extras.batch import batch_for_shader
from mathutils import Vector

from . import common as C

_handles = []
_shader = None


def _box_lines(lo, hi):
    c = [Vector((x, y, z)) for x in (lo.x, hi.x) for y in (lo.y, hi.y) for z in (lo.z, hi.z)]
    pairs = [(0, 1), (2, 3), (4, 5), (6, 7), (0, 2), (1, 3), (4, 6), (5, 7), (0, 4), (1, 5), (2, 6), (3, 7)]
    return [p for a, b in pairs for p in (c[a], c[b])]


def _role_faces(ob):
    """For each face mark on a mesh object: (role word, colour, world box, middle)."""
    out = []
    if ob.type != 'MESH' or ob.mode == 'EDIT':
        return out
    slots = {}
    for i, s in enumerate(ob.material_slots):
        m = s.material
        if m is None:
            continue
        if m.together.role != 'NONE':
            slots.setdefault(m.together.role, set()).add(i)
        if m.together.recolour:
            slots.setdefault('RECOLOUR', set()).add(i)
    if not slots:
        return out
    mw = ob.matrix_world
    verts = ob.data.vertices
    for role, idx in slots.items():
        pts = [mw @ verts[v].co for p in ob.data.polygons if p.material_index in idx for v in p.vertices]
        box = C.bounds_of(pts)
        if box:
            out.append((C.ROLE_WORDS[role], C.ROLE_COLOURS[role], box))
    return out


def _labels():
    """Everything to label: (text, colour, where, box or None)."""
    scene = bpy.context.scene
    if scene is None or not hasattr(scene, "together") or not scene.together.show_marks:
        return []
    out = []
    for ob in C.model_objects(scene):
        if ob.together.role == 'PART':
            t = ob.together
            words = t.part_kind.capitalize()
            if t.part_kind == 'door':
                words += ", hinge %s, opens %d°" % (t.hinge.lower(), t.angle)
            elif t.part_kind in ('lid', 'flap'):
                words += ", opens %d°" % t.angle
            box = C.world_bounds([ob])
            if box:
                out.append((words, C.ROLE_COLOURS['PART'], (box[0] + box[1]) / 2, box))
        for words, colour, box in _role_faces(ob):
            out.append((words, colour, (box[0] + box[1]) / 2, box))
    for e in C.mark_objects(scene):
        role = e.together.role
        words = C.ROLE_WORDS[role]
        if role in ('SURFACE', 'INSIDE') and e.together.of_part:
            words += " (in %s)" % e.together.of_part
        out.append((words, C.ROLE_COLOURS[role], e.matrix_world.translation, None))
    return out


def _draw_view():
    global _shader
    scene = bpy.context.scene
    if scene is None or not hasattr(scene, "together") or not scene.together.show_marks:
        return
    if _shader is None:
        _shader = gpu.shader.from_builtin('POLYLINE_UNIFORM_COLOR')
    gpu.state.blend_set('ALPHA')
    gpu.state.depth_test_set('NONE')
    size = gpu.state.viewport_get()[2:]

    def lines(points, colour, width=2.0):
        if not points:
            return
        batch = batch_for_shader(_shader, 'LINES', {"pos": points})
        _shader.bind()
        _shader.uniform_float("viewportSize", size)
        _shader.uniform_float("lineWidth", width)
        _shader.uniform_float("color", colour)
        batch.draw(_shader)

    for words, colour, at, box in _labels():
        if box is not None:
            lo, hi = box
            pad = Vector((0.004, 0.004, 0.004))
            lines(_box_lines(lo - pad, hi + pad), (colour[0], colour[1], colour[2], 0.8), 1.5)
    # the way the front faces: an arrow on the ground from the middle
    it = scene.together
    if it.front != 'UNSET':
        models = C.model_objects(scene)
        box = C.world_bounds(models) if models else None
        reach = max(0.3, max(box[1] - box[0]) * 0.7) if box else 0.5
        f = C.front_vector(it.front)
        side = Vector((-f.y, f.x, 0))
        o = Vector(((box[0].x + box[1].x) / 2, (box[0].y + box[1].y) / 2, box[0].z)) if box else Vector()
        tip = o + f * reach
        lines([o, tip, tip, tip - f * 0.08 + side * 0.05, tip, tip - f * 0.08 - side * 0.05],
              (1.0, 0.45, 0.75, 0.95), 3.0)
    gpu.state.depth_test_set('LESS_EQUAL')
    gpu.state.blend_set('NONE')


def _draw_text():
    region = bpy.context.region
    rv3d = bpy.context.region_data
    if region is None or rv3d is None:
        return
    font = 0
    blf.size(font, 13)
    blf.enable(font, blf.SHADOW)
    blf.shadow(font, 3, 0, 0, 0, 0.8)
    for words, colour, at, _ in _labels():
        p = location_3d_to_region_2d(region, rv3d, at)
        if p is None:
            continue
        blf.color(font, *colour)
        w, _ = blf.dimensions(font, words)
        blf.position(font, p.x - w / 2, p.y + 8, 0)
        blf.draw(font, words)
    scene = bpy.context.scene
    if scene is not None and hasattr(scene, "together") and scene.together.show_marks and scene.together.front != 'UNSET':
        models = C.model_objects(scene)
        box = C.world_bounds(models) if models else None
        if box:
            reach = max(0.3, max(box[1] - box[0]) * 0.7)
            o = Vector(((box[0].x + box[1].x) / 2, (box[0].y + box[1].y) / 2, box[0].z))
            p = location_3d_to_region_2d(region, rv3d, o + C.front_vector(scene.together.front) * reach)
            if p is not None:
                blf.color(font, 1.0, 0.45, 0.75, 1.0)
                blf.position(font, p.x + 6, p.y + 6, 0)
                blf.draw(font, "Front")
    blf.disable(font, blf.SHADOW)


def register():
    if bpy.app.background:
        return      # (nothing to draw on)
    _handles.append(bpy.types.SpaceView3D.draw_handler_add(_draw_view, (), 'WINDOW', 'POST_VIEW'))
    _handles.append(bpy.types.SpaceView3D.draw_handler_add(_draw_text, (), 'WINDOW', 'POST_PIXEL'))


def unregister():
    while _handles:
        bpy.types.SpaceView3D.draw_handler_remove(_handles.pop(), 'WINDOW')
