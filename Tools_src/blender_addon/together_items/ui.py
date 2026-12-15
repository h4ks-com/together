"""The Together panel in the 3D view's sidebar (N), and exporting."""
import os

import bpy
from bpy.props import BoolProperty

from . import check, common as C, export
from .props import CATEGORIES, prefs


class TOGETHER_OT_export(bpy.types.Operator):
    """Check the item, then write it as one file (and, if asked, put it in the game's Items folder)"""
    bl_idname = "together.export"
    bl_label = "Export"

    send: BoolProperty(default=False, description="Also put it in the game's Items folder")

    def execute(self, context):
        it = C.item(context)
        issues = check.run(context)
        check.store(context, issues)
        errors = [t for lv, t, *_ in issues if lv == 'ERROR']
        if errors:
            self.report({'ERROR'}, "Not exported: " + errors[0] + (" (and %d more: see Check)" % (len(errors) - 1)
                                                                    if len(errors) > 1 else ""))
            return {'CANCELLED'}
        path = os.path.join(export.default_folder(context), export.file_name(context))
        try:
            meta = export.export(context, path)
        except (ValueError, RuntimeError, OSError) as e:
            self.report({'ERROR'}, str(e))
            return {'CANCELLED'}
        it.last_export = path
        said = "Exported %s (%d triangles) to %s." % (meta["name"], meta["tris"], path)
        if self.send:
            try:
                to = export.send_to_game(context, path)
                said += " It is in the game's Items folder: the game picks it up while it runs (build mode, %s)." % \
                        dict((k, n) for k, n, _ in CATEGORIES)[meta["category"]]
                it.last_said = to
                it.last_sent = True
            except (ValueError, OSError) as e:
                it.last_sent = False
                it.last_said = str(e)
                self.report({'ERROR'}, "It is NOT in the game. " + str(e) + " The file was saved as " + path)
                return {'FINISHED'}
        else:
            it.last_sent = False
            it.last_said = ""
        self.report({'INFO'}, said)
        return {'FINISHED'}


class TOGETHER_PT_item(bpy.types.Panel):
    bl_label = "Together item"
    bl_idname = "TOGETHER_PT_item"
    bl_space_type = 'VIEW_3D'
    bl_region_type = 'UI'
    bl_category = "Together"

    def draw(self, context):
        it = C.item(context)
        col = self.layout.column()
        col.prop(it, "name")
        col.prop(it, "category")
        col.prop(it, "placement", text="")
        row = col.row()
        row.alert = it.front == 'UNSET'
        row.prop(it, "front")
        col.prop(it, "about")
        col.separator()
        col.operator_menu_enum("together.template", "kind", text="New from a template", icon='FILE_NEW')


class TOGETHER_PT_marks(bpy.types.Panel):
    bl_label = "Marks"
    bl_idname = "TOGETHER_PT_marks"
    bl_space_type = 'VIEW_3D'
    bl_region_type = 'UI'
    bl_category = "Together"

    def draw(self, context):
        lay = self.layout
        it = C.item(context)
        lay.label(text="Select faces (Edit Mode) or objects, then:" if context.mode == 'EDIT_MESH' or
                  context.selected_objects else "Select faces or objects first, then:")
        box = lay.box()
        box.label(text="Faces that do something")
        g = box.grid_flow(columns=2, even_columns=True, align=True)
        for role, word, icon in (('SCREEN', "Screen", 'DESKTOP'), ('MIRROR', "Mirror", 'MOD_MIRROR'),
                                 ('LIGHT', "Light", 'LIGHT_POINT'), ('PICTURE', "Picture", 'IMAGE_DATA'),
                                 ('RECOLOUR', "Recolourable", 'COLOR')):
            g.operator("together.mark_faces", text=word, icon=icon).role = role
        box = lay.box()
        box.label(text="Places")
        g = box.grid_flow(columns=2, even_columns=True, align=True)
        g.operator("together.mark_point", text="Seat", icon='EVENT_S').role = 'SEAT'
        g.operator("together.mark_point", text="Hand grip", icon='VIEW_PAN').role = 'GRIP'
        g.operator("together.mark_point", text="Light point", icon='LIGHT').role = 'LIGHTPOINT'
        g.operator("together.mark_space", text="Surface", icon='MESH_PLANE').role = 'SURFACE'
        g.operator("together.mark_space", text="Inside", icon='MESH_CUBE').role = 'INSIDE'
        box = lay.box()
        box.label(text="Parts that open")
        g = box.grid_flow(columns=2, even_columns=True, align=True)
        for kind, word, icon in (('door', "Door", 'ARROW_LEFTRIGHT'), ('lid', "Lid", 'TRIA_UP'),
                                 ('flap', "Flap", 'TRIA_DOWN'), ('drawer', "Drawer", 'FORWARD')):
            g.operator("together.mark_part", text=word, icon=icon).kind = kind
        lay.operator("together.unmark", text="Remove marks from the selection", icon='X')

        # the settings of the selected mark
        ob = context.active_object
        if ob is not None:
            t = ob.together
            if t.role == 'PART':
                b = lay.box()
                b.label(text="%s: %s" % (ob.name, t.part_kind), icon='MOD_HUE_SATURATION')
                b.prop(t, "part_kind")
                b.prop(t, "part_name")
                if t.part_kind == 'door':
                    b.prop(t, "hinge", expand=True)
                if t.part_kind == 'drawer':
                    b.prop(t, "slide")
                else:
                    b.prop(t, "angle")
            elif t.role in ('SURFACE', 'INSIDE'):
                b = lay.box()
                b.label(text="%s: scale the box to fit" % C.ROLE_WORDS[t.role], icon='MESH_CUBE')
                b.prop_search(t, "of_part", context.scene, "objects", text="In part")
            elif t.role == 'SEAT':
                lay.box().label(text="Seat: turn the arrow (R Z) the way a sitter faces", icon='EVENT_S')
        mats = {m for o in C.model_objects(context.scene) for m in getattr(o.data, "materials", []) if m}
        if any(m.together.role == 'LIGHT' for m in mats):
            b = lay.box()
            b.label(text="Its light", icon='LIGHT_POINT')
            b.prop(it, "light_colour", text="")
            b.prop(it, "light_range")
            b.prop(it, "light_strength")
            b.prop(it, "light_flicker")

        # every mark, to select or take off
        rows = []
        for o in C.model_objects(context.scene):
            if o.together.role == 'PART':
                rows.append(('object', o.name, "%s (%s)" % (o.name, o.together.part_kind), 'MOD_HUE_SATURATION'))
        for e in C.mark_objects(context.scene):
            rows.append(('object', e.name, "%s: %s" % (C.ROLE_WORDS[e.together.role], e.name), 'EMPTY_AXIS'))
        for m in sorted(mats, key=lambda m: m.name):
            if m.together.role != 'NONE':
                rows.append(('material', m.name, "%s: %s" % (C.ROLE_WORDS[m.together.role], m.name), 'MATERIAL'))
            if m.together.recolour:
                rows.append(('material', m.name, "Recolourable: %s" % m.name, 'COLOR'))
        if rows:
            b = lay.box()
            b.prop(it, "show_marks", text="Every mark (labelled in the view)")
            for kind, name, words, icon in rows:
                r = b.row(align=True)
                if kind == 'object':
                    r.operator("together.select_mark", text=words, icon=icon, emboss=False).name = name
                else:
                    r.label(text=words, icon=icon)
                op = r.operator("together.remove_mark", text="", icon='X')
                op.kind, op.name = kind, name


class TOGETHER_PT_check(bpy.types.Panel):
    bl_label = "Check and export"
    bl_idname = "TOGETHER_PT_check"
    bl_space_type = 'VIEW_3D'
    bl_region_type = 'UI'
    bl_category = "Together"

    def draw(self, context):
        lay = self.layout
        it = C.item(context)
        lay.operator("together.check", icon='CHECKMARK')
        if it.checked:
            icons = {'ERROR': 'ERROR', 'WARNING': 'QUESTION', 'INFO': 'INFO'}
            fixable = False
            for i in it.issues:
                b = lay.box()
                col = b.column(align=True)
                words = i.text
                # wrapped to the panel's width, roughly
                width = max(20, int(context.region.width / 7.5)) if context.region else 40
                first = True
                while words:
                    cut = words if len(words) <= width else words[:words.rfind(' ', 0, width) if ' ' in words[:width] else width]
                    col.label(text=cut, icon=icons.get(i.level, 'INFO') if first else 'BLANK1')
                    words = words[len(cut):].lstrip()
                    first = False
                if i.fix:
                    fixable = True
                    col.operator("together.fix", text=i.fix_label or "Fix").code = i.fix
            if fixable:
                lay.operator("together.fix", text="Fix everything it can", icon='TOOL_SETTINGS').code = '*'
        lay.separator()
        lay.prop(it, "export_dir")
        lay.label(text="File: " + export.file_name(context))
        # where the game is: found by itself once the game has run, or chosen here
        game = export.game_folder(context)
        p = prefs(context)
        if game and os.path.isdir(game):
            lay.label(text="Game: " + game, icon='CHECKMARK')
        else:
            b = lay.box()
            b.label(text="Where is the game?", icon='ERROR')
            b.label(text="Start it once, or choose the folder Together.exe is in:")
            if p:
                b.prop(p, "game_folder", text="")
        row = lay.row()
        row.scale_y = 1.5
        row.operator("together.export", text="Put it in the game", icon='PLAY').send = True
        lay.operator("together.export", text="Only save the file", icon='EXPORT').send = False
        if it.last_export:
            b = lay.box()
            if it.last_sent:
                b.label(text="It is in the game: build mode (B), Your own", icon='CHECKMARK')
            else:
                b.label(text="Saved, but not in the game yet", icon='INFO')
                if it.last_said:
                    b.label(text=it.last_said)
                b.label(text="In the game: build mode (B), Add your own...")
            b.label(text=it.last_export, icon='FILE')


CLASSES = (TOGETHER_OT_export, TOGETHER_PT_item, TOGETHER_PT_marks, TOGETHER_PT_check)
