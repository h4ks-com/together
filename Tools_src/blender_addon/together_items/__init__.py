"""Together items: make your own things for the game Together.

Model a thing (or start from a template), say what it is and which way its front faces, mark what its parts do
(a screen, a seat, a lamp's glow, a mirror, a door or drawer that opens, room on or in it, where a hand holds it,
where a photo goes, which colours can be changed), check it, and export it as one .glb file. Put the file in the
game's Items folder ("Put it in the game" does that) and it is in build mode's drawer while the game runs.
"""

bl_info = {
    "name": "Together items",
    "author": "Together",
    "version": (1, 1, 0),
    "blender": (4, 2, 0),
    "location": "3D View > Sidebar (N) > Together",
    "description": "Make your own things for the game Together: screens, seats, lamps, mirrors and doors that work",
    "category": "Import-Export",
}

if "bpy" in locals():
    import importlib
    for _m in (props, common, marks, check, export, templates, overlay, ui):      # noqa: F821
        importlib.reload(_m)
else:
    from . import props, common, marks, check, export, templates, overlay, ui

import bpy

_CLASSES = marks.CLASSES + check.CLASSES + templates.CLASSES + ui.CLASSES


def register():
    props.register()
    for c in _CLASSES:
        bpy.utils.register_class(c)
    overlay.register()


def unregister():
    overlay.unregister()
    for c in reversed(_CLASSES):
        bpy.utils.unregister_class(c)
    props.unregister()
