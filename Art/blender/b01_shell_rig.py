"""Apartment shell (room modules) + Blender-only preview light rig. Re-runnable."""
import bpy, math, tk

sc = bpy.data.scenes["Together_Apartment"]
M = tk.mat
WP = dict(paint=0.018, scale=1.2)
cream = M('wall_cream', '#EEE0C9', **WP); pink = M('wall_blush', '#FED8DA', **WP); kcream = M('wall_kitchen', '#F2EBDA', **WP)
tile = M('wall_bath', '#DCEBE6', **WP); hallw = M('wall_hall', '#F0DCC8', **WP); dark = M('wall_locked', '#8A7F86', **WP)
honey = M('floor_honey', '#D9AA74', scale=1.5); redwood = M('floor_redwood', '#A47460', scale=1.5)
kfloor = M('floor_kitchen', '#F1D5B2'); bfloor = M('floor_bath', '#BFD8D2')
ceil = M('ceiling', '#F9F4ED', paint=0.02); pceil = M('ceiling_pink', '#F4EBE7', paint=0.02)
wood = M('trim_wood', '#DEAC79'); ptrim = M('trim_pink', '#EEE0DC'); white = M('trim_white', '#F6F0E8')

for n in ('Living', 'Kitchen', 'Hall', 'Bathroom', 'Locked', 'Bedroom'):
    tk.clear(n)
shell = tk.col('Shell')
D = 2.15
tk.room('Living', 0, 4.5, 8, 10.5, 3.0, cream, honey, ceil, {
    'N': [(1.0, 4.0, 0, 2.4)],
    'S': [(0.6, 1.6, 0, 2.4), (2.8, 2.6, 1.05, 2.3), (6.2, 1.6, 0, 2.4)],
    'E': [(2.5, 1.0, 0, D)]}, wood, white, shell)
tk.room('Kitchen', 0, 0, 6, 4.5, 3.0, kcream, kfloor, ceil, {
    'N': [(0.6, 1.6, 0, 2.4), (2.8, 2.6, 1.05, 2.3)],
    'W': [(1.2, 2.0, 1.05, 2.4)], 'S': [(2.0, 1.6, 1.05, 2.4)]}, wood, white, shell)
tk.room('Hall', 6, 0, 8, 4.5, 2.8, hallw, honey, ceil, {
    'N': [(0.2, 1.6, 0, 2.4)], 'S': [(0.5, 1.0, 0, D)],
    'E': [(0.3, 0.9, 0, 2.1), (2.6, 0.9, 0, 2.1)]}, wood, white, shell)
tk.room('Bathroom', 8, 1.5, 13, 4.5, 2.6, tile, bfloor, ceil, {
    'W': [(1.1, 0.9, 0, 2.1)], 'E': [(1.0, 0.9, 1.5, 2.2)]}, None, None, shell)
tk.room('Locked', 8, 0, 13, 1.5, 2.6, dark, redwood, ceil, {'W': [(0.3, 0.9, 0, 2.1)]}, None, None, shell)
tk.room('Bedroom', 8, 4.5, 13, 10.5, 3.6, pink, redwood, pceil, {
    'W': [(2.5, 1.0, 0, D)], 'N': [(1.2, 2.6, 0.5, 2.5)], 'E': [(2.0, 1.4, 0.8, 2.4)]}, ptrim, white, shell)

# preview light rig (Blender only; Unity gets its own lighting)
w = sc.world or bpy.data.worlds.new('TogetherWorld')
sc.world = w
w.use_nodes = True
bg = w.node_tree.nodes['Background']
bg.inputs[0].default_value = tk.srgb('#E5CABA')
bg.inputs[1].default_value = 0.9
rig = tk.col('PreviewRig')


def light(name, kind, loc, energy, color, size=1.0, rot=None):
    if name in bpy.data.objects:
        return
    l = bpy.data.lights.new(name, kind)
    l.energy = energy
    l.color = tk.srgb(color)[:3]
    if kind == 'AREA':
        l.size = size
    o = bpy.data.objects.new(name, l)
    o.location = loc
    if rot:
        o.rotation_euler = [math.radians(a) for a in rot]
    rig.objects.link(o)


light('sun', 'SUN', (4, 14, 6), 2.5, '#FFDECB', rot=(-62, 0, 20))
light('living_ceiling', 'POINT', (4, 7.6, 2.6), 350, '#FFE9D2')
light('kitchen_ceiling', 'POINT', (3, 2.2, 2.6), 250, '#FFE9D2')
light('bed_ceiling', 'POINT', (10.5, 7.5, 3.4), 350, '#FFE0E0')
light('hall_ceiling', 'POINT', (7, 2.2, 2.4), 120, '#FFE9D2')
light('bath_ceiling', 'POINT', (10.5, 3, 2.3), 150, '#F2FFFA')
sc.view_settings.view_transform = 'Standard'
