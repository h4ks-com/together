"""What the add-on keeps: the item's own settings (on the scene), each object's mark, each material's mark."""
import bpy
from bpy.props import (BoolProperty, CollectionProperty, EnumProperty, FloatProperty, FloatVectorProperty,
                       IntProperty, PointerProperty, StringProperty)

# the game's own catalogue categories (build mode's drawer lists things under these)
CATEGORIES = [
    ('own', "Your own", "A category of its own in the game's drawer"),
    ('seating', "Seating", ""),
    ('tables', "Tables", ""),
    ('storage', "Storage", ""),
    ('beds', "Beds", ""),
    ('lights', "Lights", ""),
    ('electronics', "Electronics", ""),
    ('decor', "Decor", ""),
    ('frames', "Frames", ""),
    ('kitchen', "Kitchen", ""),
    ('bathroom', "Bathroom", ""),
    ('plants', "Plants", ""),
    ('games', "Games", ""),
    ('toys', "Toys", ""),
    ('fitness', "Fitness", ""),
    ('outdoor', "Outdoor", ""),
    ('seasonal', "Seasonal", ""),
]

PLACEMENTS = [
    ('floor', "Stands on the floor", "Like a sofa or a wardrobe"),
    ('surface', "Sits on a surface", "Like a lamp on a table or a TV on a cabinet (it can stand on the floor too)"),
    ('wall', "Hangs on a wall", "Like a mirror or a picture: its back goes against the wall"),
    ('ceiling', "Hangs from the ceiling", "Like a lantern: its top goes against the ceiling"),
]

FRONTS = [
    ('UNSET', "Not chosen", "Say which way the front of the thing faces"),
    ('-Y', "-Y (Blender's front view)", "The front faces the way Blender's Front view (numpad 1) looks from"),
    ('+Y', "+Y (Blender's back view)", ""),
    ('+X', "+X (Blender's right view)", ""),
    ('-X', "-X (Blender's left view)", ""),
]

OBJECT_ROLES = [
    ('NONE', "Nothing", ""),
    ('PART', "Opening part", "A door, lid, flap or drawer"),
    ('SEAT', "Seat", "Where someone sits, and which way they face"),
    ('GRIP', "Hand grip", "Where a hand holds it"),
    ('LIGHTPOINT', "Light", "Where the light shines from"),
    ('SURFACE', "Surface", "Things can be put on here"),
    ('INSIDE', "Inside space", "Things can be put in here"),
]

PART_KINDS = [
    ('door', "Door", "Swings open on an upright hinge"),
    ('lid', "Lid", "Lifts up on a hinge along its back edge"),
    ('flap', "Flap", "Drops forward on a hinge along its bottom edge (an oven door)"),
    ('drawer', "Drawer", "Slides out towards the front"),
]

HINGES = [
    ('LEFT', "Left", "Hinge on the left, as seen from the front"),
    ('RIGHT', "Right", "Hinge on the right, as seen from the front"),
]

MATERIAL_ROLES = [
    ('NONE', "Nothing", ""),
    ('SCREEN', "Screen", "Shows what the TV shows"),
    ('MIRROR', "Mirror", "Reflects"),
    ('LIGHT', "Light", "Glows when the lamp is on"),
    ('PICTURE', "Picture", "A photo printed on the phone goes here"),
]


class TG_Issue(bpy.types.PropertyGroup):
    text: StringProperty()
    level: StringProperty()      # 'ERROR', 'WARNING', 'INFO'
    fix: StringProperty()        # what the Fix button does ('' = nothing it can do)
    fix_label: StringProperty()


class TG_Item(bpy.types.PropertyGroup):
    """The item as a whole (one per scene)."""
    name: StringProperty(name="Name", description="What the thing is called in the game", default="")
    about: StringProperty(name="About", description="A few words shown under its picture in the game", default="")
    category: EnumProperty(name="Category", items=CATEGORIES, default='own')
    placement: EnumProperty(name="Placement", items=PLACEMENTS, default='floor')
    front: EnumProperty(name="Front", items=FRONTS, default='UNSET',
                        description="Which way the front of the thing faces")
    light_colour: FloatVectorProperty(name="Light colour", subtype='COLOR', size=3, min=0.0, max=1.0,
                                      default=(1.0, 0.82, 0.6))
    light_range: FloatProperty(name="Reach", description="How far its light reaches (metres)", default=4.0,
                               min=0.5, max=12.0, unit='LENGTH')
    light_strength: FloatProperty(name="Strength", default=1.4, min=0.1, max=4.0)
    light_flicker: FloatProperty(name="Flicker", description="0 for a steady bulb; a little for a flame",
                                 default=0.0, min=0.0, max=0.3)
    export_dir: StringProperty(name="Folder", subtype='DIR_PATH', default="",
                               description="Where the exported file goes (empty: beside the .blend file)")
    show_marks: BoolProperty(name="Show marks", default=True, description="Label every mark in the viewport")
    issues: CollectionProperty(type=TG_Issue)
    checked: BoolProperty(default=False)
    last_export: StringProperty(default="")
    last_said: StringProperty(default="")
    last_sent: BoolProperty(default=False)


class TG_Object(bpy.types.PropertyGroup):
    """One object's mark."""
    role: EnumProperty(name="Mark", items=OBJECT_ROLES, default='NONE')
    part_kind: EnumProperty(name="Kind", items=PART_KINDS, default='door')
    part_name: StringProperty(name="Part name", default="")
    hinge: EnumProperty(name="Hinge", items=HINGES, default='LEFT')
    angle: FloatProperty(name="Opens", description="How far it opens", default=100.0, min=5.0, max=180.0,
                         subtype='NONE')
    slide: FloatProperty(name="Slides out", description="How far a drawer slides out (metres; 0: three quarters "
                         "of its depth)", default=0.0, min=0.0, max=2.0, unit='LENGTH')
    of_part: StringProperty(name="In part", default="",
                            description="The opening part this space belongs to (what is in a drawer goes with it)")


class TG_Material(bpy.types.PropertyGroup):
    role: EnumProperty(name="Mark", items=MATERIAL_ROLES, default='NONE')
    recolour: BoolProperty(name="Recolourable", default=False,
                           description="This colour can be changed in the game's build mode")


class TG_Prefs(bpy.types.AddonPreferences):
    bl_idname = __package__

    game_folder: StringProperty(name="Game folder", subtype='DIR_PATH', default="",
                                description="The folder Together.exe is in (empty: wherever the game last ran from). "
                                            "Exported things are copied into its Items folder, and the game picks "
                                            "them up while it runs")

    def draw(self, context):
        self.layout.prop(self, "game_folder")
        self.layout.label(text="Things sent to the game go into its Items folder, beside Together.exe.")


CLASSES = (TG_Issue, TG_Item, TG_Object, TG_Material, TG_Prefs)


def register():
    for c in CLASSES:
        bpy.utils.register_class(c)
    bpy.types.Scene.together = PointerProperty(type=TG_Item)
    bpy.types.Object.together = PointerProperty(type=TG_Object)
    bpy.types.Material.together = PointerProperty(type=TG_Material)


def unregister():
    del bpy.types.Material.together
    del bpy.types.Object.together
    del bpy.types.Scene.together
    for c in reversed(CLASSES):
        bpy.utils.unregister_class(c)


def prefs(context):
    a = context.preferences.addons.get(__package__)
    return a.preferences if a else None
