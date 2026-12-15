"""Marking parts of the model: select an object (Object Mode) or faces (Edit Mode), press a button."""
import bmesh
import bpy
from bpy.props import EnumProperty, StringProperty
from mathutils import Vector

from . import common as C

FACE_ROLES = [('SCREEN', "Screen", ""), ('MIRROR', "Mirror", ""), ('LIGHT', "Light", ""), ('PICTURE', "Picture", ""),
              ('RECOLOUR', "Recolourable", "")]
POINT_ROLES = [('SEAT', "Seat", ""), ('GRIP', "Hand grip", ""), ('LIGHTPOINT', "Light", "")]
SPACE_ROLES = [('SURFACE', "Surface", ""), ('INSIDE', "Inside", "")]
PART_KINDS = [('door', "Door", ""), ('lid', "Lid", ""), ('flap', "Flap", ""), ('drawer', "Drawer", "")]
DEFAULT_ANGLE = {'door': 100.0, 'lid': 80.0, 'flap': 85.0, 'drawer': 0.0}


def _plain_material():
    mat = bpy.data.materials.get("plastic_plain")
    return mat or C.make_material("plastic_plain", "#D8D2CA")


def _ordinary_slot(ob):
    """The first material slot that isn't a mark (made if there is none)."""
    for i, s in enumerate(ob.material_slots):
        if s.material is not None and s.material.together.role == 'NONE':
            return i
    ob.data.materials.append(_plain_material())
    return len(ob.material_slots) - 1


def _slot_of(ob, mat):
    if len(ob.material_slots) == 0:
        ob.data.materials.append(_plain_material())      # (else every face, all on slot 0, would take the mark)
    for i, s in enumerate(ob.material_slots):
        if s.material == mat:
            return i
    ob.data.materials.append(mat)
    return len(ob.material_slots) - 1


def new_point_mark(scene, role, loc, facing=None):
    """A seat, grip or light point at loc (a seat faces `facing`, a direction)."""
    word = C.ROLE_WORDS[role]
    e = bpy.data.objects.new(word, None)
    C.marks_collection(scene).objects.link(e)
    e.together.role = role
    e.show_in_front = True
    e.color = C.ROLE_COLOURS[role]
    e.location = loc
    if role == 'SEAT':
        e.empty_display_type = 'SINGLE_ARROW'
        e.empty_display_size = 0.35
        f = Vector(facing) if facing is not None else Vector((0, -1, 0))
        e.rotation_euler = Vector((0, 0, 1)).rotation_difference(f).to_euler()
    else:
        e.empty_display_type = 'SPHERE'
        e.empty_display_size = 0.03 if role == 'GRIP' else 0.05
    return e


def new_space_mark(scene, role, lo, hi, owner=None):
    """A surface or inside space: a box from lo to hi (owner: the opening part it belongs to)."""
    word = C.ROLE_WORDS[role]
    e = bpy.data.objects.new(word, None)
    C.marks_collection(scene).objects.link(e)
    e.together.role = role
    e.together.of_part = owner.name if owner is not None else ""
    e.empty_display_type = 'CUBE'
    e.empty_display_size = 1.0
    e.show_in_front = True
    e.color = C.ROLE_COLOURS[role]
    lo, hi = Vector(lo), Vector(hi)
    e.location = (lo + hi) / 2
    e.scale = Vector((max(hi.x - lo.x, 0.02) / 2, max(hi.y - lo.y, 0.02) / 2, max(hi.z - lo.z, 0.02) / 2))
    return e


class TOGETHER_OT_mark_faces(bpy.types.Operator):
    """Mark the selected faces (Edit Mode) or the selected objects (Object Mode)"""
    bl_idname = "together.mark_faces"
    bl_label = "Mark"
    bl_options = {'REGISTER', 'UNDO'}

    role: EnumProperty(items=FACE_ROLES)

    @classmethod
    def description(cls, context, properties):
        return {
            'SCREEN': "Mark the selected faces as a screen: it shows what the TV is showing",
            'MIRROR': "Mark the selected faces as mirror glass: it really reflects",
            'LIGHT': "Mark the selected faces as the part of a lamp that glows (a shade, a bulb, a flame)",
            'PICTURE': "Mark the selected faces as where a printed photo goes",
            'RECOLOUR': "Let the colours of the selected faces be changed in the game's build mode",
        }[properties.role]

    def execute(self, context):
        done = 0
        if context.mode == 'EDIT_MESH':
            for ob in context.objects_in_mode:
                if ob.type != 'MESH':
                    continue
                bm = bmesh.from_edit_mesh(ob.data)
                faces = [f for f in bm.faces if f.select]
                if not faces:
                    continue
                if self.role == 'RECOLOUR':
                    for f in faces:
                        if f.material_index < len(ob.material_slots):
                            m = ob.material_slots[f.material_index].material
                            if m is not None and m.together.role == 'NONE':
                                m.together.recolour = True
                                done += 1
                    continue
                like = None
                if self.role == 'LIGHT' and faces[0].material_index < len(ob.material_slots):
                    like = ob.material_slots[faces[0].material_index].material
                mat = C.role_material(self.role, like)
                idx = _slot_of(ob, mat)
                for f in faces:
                    f.material_index = idx
                bmesh.update_edit_mesh(ob.data)
                done += len(faces)
        else:
            for ob in context.selected_objects:
                if ob.type not in C.MODEL_TYPES or C.is_mark(ob) or not hasattr(ob.data, "materials"):
                    continue
                mats = ob.data.materials
                if self.role == 'RECOLOUR':
                    for m in mats:
                        if m is not None and m.together.role == 'NONE':
                            m.together.recolour = True
                            done += 1
                    continue
                if len(mats) == 0:
                    mats.append(C.role_material(self.role))
                else:
                    for i, m in enumerate(mats):
                        mats[i] = C.role_material(self.role, m)
                done += 1
        if done == 0:
            self.report({'WARNING'}, "Select some faces (Edit Mode) or an object first.")
            return {'CANCELLED'}
        self.report({'INFO'}, "%s: marked." % C.ROLE_WORDS[self.role])
        return {'FINISHED'}


class TOGETHER_OT_mark_point(bpy.types.Operator):
    """Put a mark at the selection"""
    bl_idname = "together.mark_point"
    bl_label = "Mark a point"
    bl_options = {'REGISTER', 'UNDO'}

    role: EnumProperty(items=POINT_ROLES)

    @classmethod
    def description(cls, context, properties):
        return {
            'SEAT': "A seat on top of the selection (select the seat's faces or the cushion). The arrow is the way "
                    "someone sitting there faces: turn it about Z if it should face another way",
            'GRIP': "Where a hand holds it: at the middle of the selection (a handle)",
            'LIGHTPOINT': "Where the lamp's light shines from: the middle of the selection (the bulb)",
        }[properties.role]

    def execute(self, context):
        box = C.bounds_of(C.selection_points(context))
        if box is None:
            self.report({'WARNING'}, "Select some faces (Edit Mode) or an object first.")
            return {'CANCELLED'}
        lo, hi = box
        centre = (lo + hi) / 2
        if context.mode != 'OBJECT':
            bpy.ops.object.mode_set(mode='OBJECT')
        word = C.ROLE_WORDS[self.role]
        if self.role == 'SEAT':
            e = new_point_mark(context.scene, 'SEAT', Vector((centre.x, centre.y, hi.z)),
                               C.front_vector(C.item(context).front))
        else:
            e = new_point_mark(context.scene, self.role, centre)
        for o in context.selected_objects:
            o.select_set(False)
        e.select_set(True)
        context.view_layer.objects.active = e
        self.report({'INFO'}, "%s marked." % word)
        return {'FINISHED'}


class TOGETHER_OT_mark_space(bpy.types.Operator):
    """Mark a space things can be put on or in"""
    bl_idname = "together.mark_space"
    bl_label = "Mark a space"
    bl_options = {'REGISTER', 'UNDO'}

    role: EnumProperty(items=SPACE_ROLES)

    @classmethod
    def description(cls, context, properties):
        return {
            'SURFACE': "Things can be put on the top of the selection (a table top, a shelf)",
            'INSIDE': "Things can be put inside the selection's box (a cupboard's inside, a drawer's tray). "
                      "Scale the box to fit if needed",
        }[properties.role]

    def execute(self, context):
        box = C.bounds_of(C.selection_points(context))
        if box is None:
            self.report({'WARNING'}, "Select some faces (Edit Mode) or an object first.")
            return {'CANCELLED'}
        lo, hi = box
        owner = None
        sel = list(context.objects_in_mode) if context.mode == 'EDIT_MESH' else list(context.selected_objects)
        sel = [o for o in sel if o.type in C.MODEL_TYPES]
        if len(sel) == 1 and sel[0].together.role == 'PART':
            owner = sel[0]
        if context.mode != 'OBJECT':
            bpy.ops.object.mode_set(mode='OBJECT')
        if self.role == 'SURFACE':
            lo = Vector((lo.x, lo.y, hi.z))
            hi = Vector((hi.x, hi.y, hi.z + 0.3))
        elif hi.z - lo.z < 0.03:
            hi = Vector((hi.x, hi.y, lo.z + 0.25))      # (the floor of a space was selected: room above it)
        word = C.ROLE_WORDS[self.role]
        e = new_space_mark(context.scene, self.role, lo, hi, owner)
        for o in context.selected_objects:
            o.select_set(False)
        e.select_set(True)
        context.view_layer.objects.active = e
        self.report({'INFO'}, "%s marked%s." % (word, (" (in " + owner.together.part_name + ")") if owner else ""))
        return {'FINISHED'}


class TOGETHER_OT_mark_part(bpy.types.Operator):
    """Mark the selected object (or faces, which become an object of their own) as a part that opens"""
    bl_idname = "together.mark_part"
    bl_label = "Mark an opening part"
    bl_options = {'REGISTER', 'UNDO'}

    kind: EnumProperty(items=PART_KINDS)

    @classmethod
    def description(cls, context, properties):
        return {
            'door': "A door: swings open on an upright hinge (choose left or right below)",
            'lid': "A lid: lifts up on a hinge along its back edge",
            'flap': "A flap: drops forward on a hinge along its bottom edge, like an oven door",
            'drawer': "A drawer: slides out towards the front",
        }[properties.kind]

    def execute(self, context):
        if context.mode == 'EDIT_MESH':
            before = set(context.scene.objects)
            try:
                bpy.ops.mesh.separate(type='SELECTED')
            except RuntimeError:
                self.report({'WARNING'}, "Select the faces of the part first.")
                return {'CANCELLED'}
            bpy.ops.object.mode_set(mode='OBJECT')
            targets = [o for o in context.scene.objects if o not in before]
        else:
            targets = [o for o in context.selected_objects if o.type in C.MODEL_TYPES and not C.is_mark(o)]
        if not targets:
            self.report({'WARNING'}, "Select the part (an object, or its faces in Edit Mode) first.")
            return {'CANCELLED'}
        taken = {o.together.part_name for o in C.parts(context.scene)}
        for o in targets:
            o.together.role = 'PART'
            o.together.part_kind = self.kind
            o.together.angle = DEFAULT_ANGLE[self.kind] or o.together.angle
            if o.together.part_name in ("",) or o.together.part_name in taken:
                o.together.part_name = C.unique_name(self.kind, taken)
            # a door's hinge on whichever side of the item it is nearer (seen from the front)
            if self.kind == 'door':
                box = C.world_bounds([o])
                every = C.world_bounds(C.model_objects(context.scene))
                if box and every:
                    m = C.front_matrix(C.item(context).front)
                    mid = m @ ((box[0] + box[1]) / 2)
                    whole = m @ ((every[0] + every[1]) / 2)
                    o.together.hinge = 'LEFT' if mid.x < whole.x else 'RIGHT'
        context.view_layer.objects.active = targets[0]
        for o in context.selected_objects:
            o.select_set(o in targets)
        self.report({'INFO'}, "Marked %s as %s." % (", ".join(o.name for o in targets), self.kind))
        return {'FINISHED'}


def _unmark_object(ob, context):
    """Takes this object's marks off. Returns how many were taken off."""
    n = 0
    if C.is_mark(ob):
        bpy.data.objects.remove(ob, do_unlink=True)
        return 1
    if ob.together.role != 'NONE':
        ob.together.role = 'NONE'
        n += 1
    if ob.type in C.MODEL_TYPES and hasattr(ob.data, "materials"):
        mats = ob.data.materials
        for i, m in enumerate(mats):
            if m is None:
                continue
            if m.together.recolour:
                m.together.recolour = False
                n += 1
            if m.together.role != 'NONE':
                was = bpy.data.materials.get(m.get("tg_was", "")) if m.get("tg_was") else None
                mats[i] = was if was is not None and was.together.role == 'NONE' else _plain_material()
                n += 1
    return n


class TOGETHER_OT_unmark(bpy.types.Operator):
    """Take the marks off the selected faces or objects (a mark of its own, like a seat, is deleted)"""
    bl_idname = "together.unmark"
    bl_label = "Remove marks"
    bl_options = {'REGISTER', 'UNDO'}

    def execute(self, context):
        n = 0
        if context.mode == 'EDIT_MESH':
            for ob in context.objects_in_mode:
                if ob.type != 'MESH':
                    continue
                bm = bmesh.from_edit_mesh(ob.data)
                plain = None
                for f in bm.faces:
                    if not f.select or f.material_index >= len(ob.material_slots):
                        continue
                    m = ob.material_slots[f.material_index].material
                    if m is None:
                        continue
                    if m.together.recolour:
                        m.together.recolour = False
                        n += 1
                    if m.together.role != 'NONE':
                        if plain is None:
                            plain = _ordinary_slot(ob)
                        f.material_index = plain
                        n += 1
                bmesh.update_edit_mesh(ob.data)
        else:
            for ob in list(context.selected_objects):
                n += _unmark_object(ob, context)
        self.report({'INFO'} if n else {'WARNING'}, "Took off %d mark%s." % (n, "" if n == 1 else "s") if n else
                    "Nothing selected has a mark.")
        return {'FINISHED'}


class TOGETHER_OT_remove_mark(bpy.types.Operator):
    """Take this mark off"""
    bl_idname = "together.remove_mark"
    bl_label = "Remove this mark"
    bl_options = {'REGISTER', 'UNDO'}

    kind: StringProperty()      # 'object' or 'material'
    name: StringProperty()

    def execute(self, context):
        if self.kind == 'object':
            ob = bpy.data.objects.get(self.name)
            if ob is None:
                return {'CANCELLED'}
            _unmark_object(ob, context) if C.is_mark(ob) else setattr(ob.together, "role", 'NONE')
        else:
            mat = bpy.data.materials.get(self.name)
            if mat is None:
                return {'CANCELLED'}
            if mat.together.role == 'NONE':
                mat.together.recolour = False
            else:
                was = bpy.data.materials.get(mat.get("tg_was", "")) if mat.get("tg_was") else None
                for ob in C.model_objects(context.scene):
                    if not hasattr(ob.data, "materials"):
                        continue
                    for i, m in enumerate(ob.data.materials):
                        if m == mat:
                            ob.data.materials[i] = was if was is not None else _plain_material()
        return {'FINISHED'}


class TOGETHER_OT_select_mark(bpy.types.Operator):
    """Select this mark"""
    bl_idname = "together.select_mark"
    bl_label = "Select"

    name: StringProperty()

    def execute(self, context):
        ob = bpy.data.objects.get(self.name)
        if ob is None:
            return {'CANCELLED'}
        if context.mode != 'OBJECT':
            bpy.ops.object.mode_set(mode='OBJECT')
        for o in context.selected_objects:
            o.select_set(False)
        try:
            ob.select_set(True)
            context.view_layer.objects.active = ob
        except RuntimeError:
            pass
        return {'FINISHED'}


CLASSES = (TOGETHER_OT_mark_faces, TOGETHER_OT_mark_point, TOGETHER_OT_mark_space, TOGETHER_OT_mark_part,
           TOGETHER_OT_unmark, TOGETHER_OT_remove_mark, TOGETHER_OT_select_mark)
